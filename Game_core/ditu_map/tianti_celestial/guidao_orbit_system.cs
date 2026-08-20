// guidao_xitong 轨道系统（伪物理：飞船永远在轨道上，无自由飞行）
// 设计（与策划确认的"铁路系统"）：飞船永远绑定在某条圆轨道上。
//   轨道 = 中心天体 + 半径 × (cosθ·U + sinθ·V)，U/V 是轨道平面内正交基，由法向量 N 决定。
//   N=Y → 赤道轨道；N=X/Z → 极地轨道（"从头上飞过"）；N 任意 → 倾斜轨道；N 取反 → 逆行。
// 变轨 = 改半径/改法向量/改相位（不是改速度）；脱离 = 切换到上级天体参考系并继承其速度。
// 天体之间固定运动互不影响；飞船轨道叠加在宿主天体的运动之上。
// 世界坐标 = 宿主天体世界位置 + 飞船相对宿主轨道的偏移。
using System;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 轨道平面基（U、V 正交单位向量，位于轨道平面内）。
    /// 由法向量 N 生成：N=Y → 赤道；N=X/Z → 极地；任意 N → 倾斜。
    /// </summary>
    public struct OrbitBasis
    {
        public Vector3 U;
        public Vector3 V;

        /// <summary>由轨道平面法向量生成正交基（任意方向，3D 全向支持）</summary>
        public static OrbitBasis FromNormal(Vector3 normal)
        {
            Vector3 n = Vector3.Normalize(normal);
            // 找一个与 n 不平行的参考轴（优先 Y，若 n 接近 Y 则用 X）→ 叉积得平面内 U
            Vector3 refAxis = (MathF.Abs(n.Y) < 0.9f) ? Vector3.UnitY : Vector3.UnitX;
            Vector3 u = Vector3.Normalize(Vector3.Cross(refAxis, n));
            Vector3 v = Vector3.Cross(n, u);
            return new OrbitBasis { U = u, V = v };
        }

        /// <summary>轨道上相位角 θ 处的方向偏移（半径 1）</summary>
        public Vector3 At(float theta)
        {
            return MathF.Cos(theta) * U + MathF.Sin(theta) * V;
        }
    }

    /// <summary>
    /// 一条圆轨道（伪物理：飞船永远在这条轨道上运动，无自由飞行状态）。
    /// 轨道参数 = 半径 + 平面法向量 + 相位角；角速度由半径决定（内快外慢，模拟开普勒观感）。
    /// </summary>
    public class ShipOrbit
    {
        /// <summary>轨道半径（世界单位）</summary>
        public float Radius;

        /// <summary>轨道平面法向量（单位向量，3D 任意方向）</summary>
        public Vector3 Normal = Vector3.UnitY;

        /// <summary>当前相位角（弧度，轨道平面内角度）</summary>
        public float Theta;

        /// <summary>当前相位角的角速度（弧度/游戏小时；正值=顺行，负值=逆行）</summary>
        public float AngularSpeed;

        /// <summary>上次推进时的游戏绝对时间（小时，TimeSystem.TotalMilliseconds/3600000）</summary>
        public double LastTotalHours;

        /// <summary>轨道平面正交基（随 Normal 自动更新）</summary>
        public OrbitBasis Basis => OrbitBasis.FromNormal(Normal);

        /// <summary>
        /// 由轨道半径推算角速度（弧度/游戏小时）：内圈快外圈慢（开普勒观感 r^-1.5）。
        /// 基准锚定策划设定：卫星第一轨道 r=120 世界单位（30 SAU × 4）绕行星周期 = 30 天 = 720 游戏小时。
        ///   ω(120) = 2π/720 ≈ 0.008727 rad/游戏小时
        ///   ω(r) = ω(120) × (120/r)^1.5
        /// 验证：r=120（卫星）→ 30 天；r=54（玩家舰）→ ≈9 天；r=30（敌舰）→ ≈3.8 天。
        /// 注：时间单位是"游戏小时"——调用方传入 gameDt（GetTimeScaledDt，1x = 一小时/秒）。
        /// </summary>
        public static float AngularSpeedForRadius(float radius)
        {
            if (radius <= 0.1f) return 0f;
            double w120 = (2.0 * Math.PI) / 720.0;   // 2π 弧度 / 30 天(=720 小时)
            return (float)(w120 * Math.Pow(120.0 / radius, 1.5));
        }

        /// <summary>
        /// 按游戏绝对时间推进轨道：Theta += 角速度 × (当前游戏小时 − 上次游戏小时)。
        /// 与行星/卫星公转同一时间源（TimeSystem.TotalMilliseconds），
        /// 暂停/变速档/时间加速完全同步、无跳变、无增量漂移。
        /// </summary>
        /// <param name="totalHours">当前游戏绝对时间（小时）</param>
        public void Advance(double totalHours)
        {
            double dt = totalHours - LastTotalHours;
            if (dt <= 0) { LastTotalHours = totalHours; return; }
            Theta += (float)(AngularSpeed * dt);
            LastTotalHours = totalHours;
        }

        /// <summary>轨道上某相位角处的偏移（相对宿主天体中心，世界单位）</summary>
        public Vector3 OffsetAt(float theta)
        {
            return Radius * Basis.At(theta);
        }

        /// <summary>当前相对宿主天体的偏移</summary>
        public Vector3 CurrentOffset => OffsetAt(Theta);

        /// <summary>
        /// 飞船在宿主天体世界位置 center 下的世界坐标。
        /// （宿主天体的运动由外层系统负责，这里只算"叠加在宿主上的轨道偏移"）
        /// </summary>
        public Vector3 WorldPosition(Vector3 center)
        {
            return center + CurrentOffset;
        }

        /// <summary>
        /// 变轨：把半径平滑逼近目标值（每次调用向 target 靠近 maxStep）。
        /// 返回是否已到达目标。
        /// </summary>
        public bool ApproachRadius(float target, float maxStep)
        {
            float diff = target - Radius;
            if (MathF.Abs(diff) <= maxStep)
            {
                Radius = target;
                RecomputeAngularSpeed();
                return true;
            }
            Radius += MathF.Sign(diff) * maxStep;
            RecomputeAngularSpeed();
            return false;
        }

        /// <summary>变轨时半径的变化速度（世界单位/秒），由加速度驱动（加速→巡航→刹车）</summary>
        public float RadiusVelocity;

        /// <summary>
        /// 变轨：用加速度驱动半径逼近目标（先加速、接近时刹车、到位停止）。
        /// 与自由飞行的"惯性移动"同一手感：不是瞬间改半径，而是有加减速过程。
        /// </summary>
        /// <param name="target">目标半径（世界单位）</param>
        /// <param name="accel">变轨加速度（世界单位/秒²）</param>
        /// <param name="maxVelocity">最大半径变化速度（世界单位/秒，巡航上限）</param>
        /// <param name="dt">真实时间步（秒）</param>
        /// <returns>是否已到位</returns>
        public bool ApproachRadiusAccel(float target, float accel, float maxVelocity, float dt)
        {
            float dist = target - Radius;
            float absDist = MathF.Abs(dist);
            float dir = MathF.Sign(dist);

            // 到位判定
            if (absDist <= 0.05f)
            {
                Radius = target;
                RadiusVelocity = 0f;
                RecomputeAngularSpeed();
                return true;
            }

            // 刹车距离：v²/(2a) —— 剩余距离不足时开始减速，避免冲过头
            float brakeDist = (RadiusVelocity * RadiusVelocity) / Math.Max(0.001f, 2f * accel);
            if (absDist <= brakeDist)
            {
                // 刹车段：向 0 减速（符号与运动方向相反）
                float dec = accel * dt;
                if (MathF.Abs(RadiusVelocity) <= dec) RadiusVelocity = 0f;
                else RadiusVelocity -= dir * dec;
            }
            else
            {
                // 加速段：向 maxVelocity 加速
                RadiusVelocity += dir * accel * dt;
                if (MathF.Abs(RadiusVelocity) > maxVelocity)
                    RadiusVelocity = dir * maxVelocity;
            }

            // 积分半径
            Radius += RadiusVelocity * dt;
            RecomputeAngularSpeed();
            return false;
        }

        /// <summary>
        /// 变轨：把平面法向量平滑旋转到目标方向（每次调用向 target 靠近 maxAngle 弧度）。
        /// 返回是否已到达。
        /// </summary>
        public bool ApproachNormal(Vector3 targetNormal, float maxAngle)
        {
            Vector3 target = Vector3.Normalize(targetNormal);
            Vector3 cur = Vector3.Normalize(Normal);
            float dot = MathHelper.Clamp(Vector3.Dot(cur, target), -1f, 1f);
            float angle = MathF.Acos(dot);
            if (angle <= maxAngle || angle < 0.0001f)
            {
                Normal = target;
                return true;
            }
            // 绕叉积轴旋转一小步
            Vector3 axis = Vector3.Cross(cur, target);
            if (axis.LengthSquared() < 1e-6f) { Normal = target; return true; }
            axis = Vector3.Normalize(axis);
            Normal = Vector3.Normalize(Vector3.Transform(cur, Matrix.CreateFromAxisAngle(axis, maxAngle)));
            return false;
        }

        /// <summary>重算角速度（半径变化后调用）</summary>
        private void RecomputeAngularSpeed()
        {
            float sign = AngularSpeed >= 0f ? 1f : -1f;
            AngularSpeed = sign * MathF.Abs(AngularSpeedForRadius(Radius));
        }
    }
}
