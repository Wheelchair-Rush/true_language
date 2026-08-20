// dijian 敌舰（测试靶子：无攻击能力）
// 伪物理轨道：敌舰永远在一条圆轨道上运动（解析轨道，无引力积分、永不发散）。
//   世界坐标 = 宿主天体位置 + 半径 × (cosθ·U + sinθ·V)，θ 每帧按角速度推进。
using System;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 敌方舰艇（测试用：只承担伤害，无攻击能力）
    /// 伪物理轨道运动：绕宿主天体（地球）在固定圆轨道上公转。
    /// </summary>
    public class EnemyShip
    {
        /// <summary>世界位置（= 宿主位置 + 轨道偏移，场景每帧更新）</summary>
        public Vector3 Position;

        /// <summary>宿主天体（地球）世界位置</summary>
        public Vector3 HostPosition;

        // 轨道参数（伪物理：解析圆轨道）
        public float OrbitRadius;          // 轨道半径（世界单位）
        public float OrbitAngle;           // 当前相位角（弧度）
        /// <summary>轨道平面法向量（赤道/极地/倾斜）</summary>
        public Vector3 OrbitNormal = Vector3.UnitY;

        /// <summary>上次推进时的游戏绝对时间（小时）</summary>
        public double LastTotalHours;

        public float MaxHp = 10f;
        public float Hp = 10f;
        public string Name;
        public bool Alive => Hp > 0f;

        // ===== 推进系统（与玩家舰同规格：星舰推力，燃料无限） =====
        /// <summary>推力（牛顿）：星舰 Super Heavy ≈ 74.4 MN（33 × Raptor）</summary>
        public float ThrustNewtons = 74.4e6f;

        /// <summary>质量（千克）：约 5,000 吨</summary>
        public float MassKg = 5.0e6f;

        /// <summary>加速度（米/秒²）≈ 14.9 m/s²（≈1.5 g）</summary>
        public float AccelerationMps2 => MassKg > 0 ? ThrustNewtons / MassKg : 0f;

        /// <summary>燃料无限</summary>
        public bool FuelInfinite = true;

        // 兼容字段（旧引力积分逻辑的残留，轨道模式下不使用）
        public Vector3 Velocity = Vector3.Zero;

        public EnemyShip(string name, Vector3 hostPosition)
        {
            Name = name;
            HostPosition = hostPosition;
        }

        /// <summary>
        /// 沿轨道推进（解析圆轨道，按游戏绝对时间：θ += ω × Δ游戏小时）。
        /// 与行星公转同一时间源（TimeSystem.TotalMilliseconds），暂停/加速/变速完全同步。
        /// 角速度由半径决定（内快外慢，与玩家舰同一套 AngularSpeedForRadius）。
        /// </summary>
        public void UpdateOrbit(double totalHours)
        {
            double dt = totalHours - LastTotalHours;
            if (dt > 0)
            {
                OrbitAngle += (float)(ShipOrbit.AngularSpeedForRadius(OrbitRadius) * dt);
                LastTotalHours = totalHours;
            }
            else
            {
                LastTotalHours = totalHours;
            }
            var basis = OrbitBasis.FromNormal(OrbitNormal);
            Position = HostPosition + OrbitRadius * basis.At(OrbitAngle);
        }

        /// <summary>承受伤害，返回是否存活</summary>
        public bool TakeDamage(float damage)
        {
            Hp -= damage;
            if (Hp <= 0f) Hp = 0f;
            return Alive;
        }
    }
}
