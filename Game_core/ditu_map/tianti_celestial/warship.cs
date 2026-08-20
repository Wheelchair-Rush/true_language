// warship 战舰（数据 + 轨道运动，不含渲染；渲染归效果层）
// 设计（伪物理"铁路系统"）：飞船永远绑定在某条圆轨道上，无自由飞行状态。
//   世界坐标 = 宿主天体位置 + 轨道偏移（ShipOrbit 计算）。
//   变轨 = 改半径/改平面法向量/改顺逆；脱离 = 切换到上级天体参考系并继承其速度。
using System;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 战舰：永远在某条轨道上运动的天体。
    /// 持有 轨道（ShipOrbit）+ 宿主天体参考（每帧由场景更新宿主位置）。
    /// 不负责如何被画出来（画由效果层 CelestialRenderer.DrawShip 负责）。
    /// </summary>
    public class Warship
    {
        // ===== 数据（公开字段，沿用现有行星数据的风格，方便调用方读取） =====
        /// <summary>世界位置（= 宿主天体位置 + 轨道偏移，每帧由场景 Update 后读取）</summary>
        public Vector3 Position;

        /// <summary>当前轨道（飞船永远在这条轨道上）</summary>
        public ShipOrbit Orbit = new ShipOrbit();

        /// <summary>宿主天体世界位置（场景每帧传入：恒星原点 / 行星位置 / 卫星位置）</summary>
        public Vector3 HostPosition;

        public bool Selected;                  // 是否被玩家选中
        public Color Color = new Color(80, 220, 255);

        // ===== 变轨指令（伪物理：不改变速度，只改轨道参数） =====
        /// <summary>目标轨道半径（null = 保持当前半径）</summary>
        public float? TargetRadius;

        /// <summary>目标轨道平面法向量（null = 保持当前平面）</summary>
        public Vector3? TargetNormal;

        /// <summary>
        /// 变轨加速度（世界单位/秒²）。设计值 15 SM/s²：
        /// 飞船 200 SM = 2.0 世界单位 → 1 SM = 0.01 世界单位 → 15 SM/s² = 0.15 世界单位/s²。
        /// 变轨有加速→巡航→刹车的惯性过程，不是瞬间改轨道。
        /// </summary>
        public float RadiusAccel = 0.15f;

        /// <summary>变轨最大半径变化速度（世界单位/秒，巡航上限）</summary>
        public float RadiusMaxVelocity = 2.0f;

        /// <summary>平面旋转速度（弧度/秒，平滑过渡）</summary>
        public float NormalChangeSpeed = 0.3f;

        // ===== 推进系统（星舰 Starship 规格） =====
        /// <summary>
        /// 推力（牛顿）：星舰 Super Heavy 助推器 = 33 × Raptor ≈ 74.4 MN（约 7,590 吨力）。
        /// 燃料视为无限（伪物理轨道下不消耗，注释留档供战术层使用）。
        /// </summary>
        public float ThrustNewtons = 74.4e6f;

        /// <summary>质量（千克）：Starship + Super Heavy 湿质量约 5,000 吨</summary>
        public float MassKg = 5.0e6f;

        /// <summary>加速度（米/秒²）= 推力 / 质量 ≈ 14.9 m/s²（≈1.5 g）</summary>
        public float AccelerationMps2 => MassKg > 0 ? ThrustNewtons / MassKg : 0f;

        /// <summary>燃料无限（伪物理轨道系统不消耗燃料）</summary>
        public bool FuelInfinite = true;

        /// <summary>是否正在变轨（半径或平面未到位）</summary>
        public bool IsManeuvering =>
            (TargetRadius.HasValue && MathF.Abs(Orbit.Radius - TargetRadius.Value) > 0.05f) ||
            (TargetNormal.HasValue && Vector3.Dot(Orbit.Normal, Vector3.Normalize(TargetNormal.Value)) < 0.999f);

        // ===== 兼容字段（旧自由飞行逻辑的残留，轨道模式下恒为稳定状态） =====
        public Vector3 Target;                 // 保留（旧指令语义，轨道模式下不使用）
        public bool HasTarget;                 // 是否有移动指令（轨道模式下 = 是否在变轨）
        public float MaxSpeed = 400f;          // 保留（轨道模式下不使用）
        public float Acceleration = 80f;       // 保留（轨道模式下不使用）
        public Vector3 Velocity = Vector3.Zero;// 保留（轨道模式下不使用）
        public float Speed => Velocity.Length();

        // ===== 从当前位置出发方向（前向，用于朝向目标/朝向运动） =====
        public Vector3 Forward
        {
            get
            {
                // 轨道模式下前向 = 轨道切线方向（相位角增加方向）
                if (Orbit != null && Orbit.Radius > 0.01f)
                {
                    var basis = Orbit.Basis;
                    // 切线方向 = d/dθ (cosθ·U + sinθ·V) = -sinθ·U + cosθ·V
                    float th = Orbit.Theta;
                    Vector3 tangent = -MathF.Sin(th) * basis.U + MathF.Cos(th) * basis.V;
                    tangent *= Orbit.AngularSpeed >= 0f ? 1f : -1f;
                    if (tangent.LengthSquared() > 0.0001f) return Vector3.Normalize(tangent);
                }
                return Vector3.Forward;
            }
        }

        /// <summary>
        /// 下达变轨指令：升高/降低轨道到目标半径。
        /// </summary>
        public void OrderChangeRadius(float radius)
        {
            TargetRadius = Math.Max(radius, 1f);
            HasTarget = true;
        }

        /// <summary>
        /// 下达变轨指令：旋转轨道平面到目标法向量（赤道/极地/倾斜/逆行）。
        /// </summary>
        public void OrderChangeNormal(Vector3 normal)
        {
            if (normal.LengthSquared() < 1e-6f) return;
            TargetNormal = Vector3.Normalize(normal);
            HasTarget = true;
        }

        /// <summary>
        /// 取消变轨（保持当前轨道参数）。
        /// </summary>
        public void Stop()
        {
            TargetRadius = null;
            TargetNormal = null;
            HasTarget = false;
        }

        /// <summary>
        /// 每帧更新：①沿轨道推进（按游戏绝对时间，与行星公转同步）；②执行变轨（平滑逼近目标半径/平面）。
        /// 宿主位置由场景在调用前设置（HostPosition），世界位置 = 宿主 + 轨道偏移。
        /// </summary>
        /// <param name="dt">真实帧间隔（秒）——变轨平滑用真实时间</param>
        /// <param name="totalHours">当前游戏绝对时间（小时，TimeSystem.TotalMilliseconds/3600000）——轨道推进用</param>
        public void Update(float dt, double totalHours)
        {
            // 1) 沿轨道推进（游戏绝对时间：暂停时 totalHours 不变 → 轨道冻结，与行星同步）
            Orbit.Advance(totalHours);

            // 2) 变轨：加速度驱动（真实时间，先加速接近、接近时刹车——惯性手感）
            if (TargetRadius.HasValue)
            {
                if (Orbit.ApproachRadiusAccel(TargetRadius.Value, RadiusAccel, RadiusMaxVelocity, dt))
                    TargetRadius = null;   // 到位
            }
            if (TargetNormal.HasValue)
            {
                float step = NormalChangeSpeed * dt;
                if (Orbit.ApproachNormal(TargetNormal.Value, step))
                    TargetNormal = null;   // 到位
            }
            HasTarget = IsManeuvering;

            // 3) 世界位置 = 宿主天体位置 + 轨道偏移
            Position = Orbit.WorldPosition(HostPosition);
        }
    }
}
