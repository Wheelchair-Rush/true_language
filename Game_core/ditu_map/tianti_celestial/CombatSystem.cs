// zhandou 战斗系统（炮弹飞行/命中判定/伤害/激光衰减）
// 测试版：敌我交战能力验证。命中率四档：90% / 50% / 10% / 1%。
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 命中率档位（旧测试逻辑：四档人为概率，将被火控实时命中率取代）
    /// </summary>
    public enum HitChanceTier
    {
        Pct90 = 0,
        Pct50 = 1,
        Pct10 = 2,
        Pct1 = 3,
    }

    /// <summary>
    /// 命中率档位 → 实际概率（旧测试逻辑保留，火控命中率计算替代后不再使用）
    /// </summary>
    public static class HitChance
    {
        public static readonly float[] Values = { 0.90f, 0.50f, 0.10f, 0.01f };
        public static readonly string[] Labels = { "90%", "50%", "10%", "1%" };

        public static float Get(HitChanceTier tier) => Values[(int)tier];
    }

    /// <summary>
    /// 火控命中率计算（军事逻辑，非人为概率）：
    /// 1. 静对静：双方不动（排队枪毙），武器角精度散布 vs 目标杀伤圈 → 基础命中率。
    ///    散布圆半径 = tan(角精度) × 距离；目标杀伤圈半径 = 杀伤直径/2。
    ///    散布圆完全在杀伤圈内 → 100%；散布圆超出杀伤圈 → 按面积比衰减。
    /// 2. 动对动：目标在轨道上移动，炮弹飞行需时间 → 火控预测目标未来位置。
    ///    预测误差随"飞行时间 × 目标速度"增大 → 命中率按 预测误差 vs 杀伤圈 衰减。
    ///    即使目标匀速（轨道曲线 ≠ 火控直线预测）也有误差，所以不可能 100%。
    /// </summary>
    public static class FireControl
    {
        /// <summary>计算静对静命中率（0~1）</summary>
        /// <param name="angularAccuracyDeg">武器角精度（度）</param>
        /// <param name="distToTarget">目标距离（世界单位）</param>
        /// <param name="killRadius">目标杀伤半径（世界单位，杀伤直径/2）</param>
        public static float ComputeStaticHitChance(float angularAccuracyDeg, float distToTarget, float killRadius)
        {
            // 激光：无散布 → 直线必中（只要在射程内）
            if (angularAccuracyDeg <= 0.0001f) return 1f;
            if (distToTarget <= 0.001f || killRadius <= 0.001f) return 1f;

            // 散布圆半径 = tan(角精度) × 距离 ≈ 角精度(rad) × 距离（小角近似）
            float theta = angularAccuracyDeg * MathF.PI / 180f;
            float spreadRadius = theta * distToTarget;

            // 命中概率 = 杀伤圈面积 / 散布圆面积（均匀散布），封顶 99%——
            // 散布是连续分布，总存在尾部偏差脱靶概率，不存在"散布小就一定中"
            float areaRatio = (killRadius * killRadius) / (spreadRadius * spreadRadius);
            return MathHelper.Clamp(areaRatio, 0f, 0.99f);
        }

        /// <summary>
        /// 动对动命中率：静对静命中率 × 火控预测修正。
        /// 火控预测目标未来位置，但轨道是曲线、火控用直线外推 → 有预测误差。
        /// 预测误差 ≈ 目标速度 × 飞行时间（目标在炮弹飞行期间走出的弧长偏离弦长）。
        /// 误差 vs 杀伤圈 → 命中率衰减；误差越大越难中。
        /// </summary>
        /// <param name="staticHit">静对静命中率</param>
        /// <param name="targetSpeed">目标速度（世界单位/秒，轨道线速度）</param>
        /// <param name="distToTarget">目标距离</param>
        /// <param name="projectileSpeed">炮弹速度（世界单位/秒；激光 = 巨大值 → 飞行时间≈0 → 修正≈1）</param>
        /// <param name="killRadius">目标杀伤半径</param>
        public static float ComputeDynamicHitChance(float staticHit, float targetSpeed,
            float distToTarget, float projectileSpeed, float killRadius)
        {
            // 飞行时间 = 距离 / 炮弹速度（激光视为光速 → 飞行时间≈0）
            float flightTime = distToTarget / Math.Max(1f, projectileSpeed);
            // 预测误差：目标在飞行时间内走出的弧线偏离直线预测的量（简化：速度×时间×轨道弯曲系数）
            // 轨道弯曲系数：目标绕行弧度 ≈ 角速度×飞行时间，弧-弦差 ≈ 0.5×R×θ²
            float predictedError = targetSpeed * flightTime * 0.35f;   // 经验系数：预测误差占比

            // 误差 vs 杀伤圈：误差远超杀伤圈 → 命中率骤降；误差远小于杀伤圈 → 保持静对静
            float errorFactor = killRadius / Math.Max(killRadius, predictedError);
            errorFactor = MathHelper.Clamp(errorFactor, 0f, 1f);

            return staticHit * errorFactor;
        }

        /// <summary>每次发射的实际弹道偏差角（弧度）：在 ±角精度内随机（军事散布）</summary>
        public static float RollSpreadRad(float angularAccuracyDeg, Random rng)
        {
            if (angularAccuracyDeg <= 0.0001f) return 0f;
            float theta = angularAccuracyDeg * MathF.PI / 180f;
            // 均匀分布在 ±θ 内（可改正态分布，先均匀）
            return (float)((rng.NextDouble() * 2.0 - 1.0) * theta);
        }
    }

    /// <summary>
    /// 飞行中的炮弹（或激光束）
    /// </summary>
    public class Projectile
    {
        public Vector3 Position;
        public Vector3 PrevPosition;     // 上一帧位置（命中判定用线段检测，防高速跳穿目标）
        public Vector3 Velocity;          // 世界单位/秒（含舰船速度加成）
        public Vector3 Accel;             // 世界单位/秒² 方向向量（炮弹持续加速，避免"子弹跑得比船慢"）
        public float Damage;
        public float KillRadius;          // 世界单位（杀伤半径）
        public bool IsLaser;
        public bool IsFriendly;           // 归属（友/敌）
        public int TargetShipIndex;       // 瞄准的目标索引（敌舰队列表）
        public float Age;                 // 飞行时间（秒）
        public bool WillHit;              // 发射时按命中率档位掷骰决定（命中=true/脱靶=false）
        public const float MaxAge = 5f;   // 超时自毁（炮弹 2~4 秒到达，5 秒足够）

        // 激光：持续照射（记录发射位置与目标位置用于绘制；多帧存在，持续结算）
        public Vector3 LaserOrigin;
        public Vector3 LaserTarget;
        public float LaserDuration;       // 激光已照射时间（秒）
        public const float LaserMaxDuration = 0.25f;   // 单次照射持续时间（秒）
        public float LaserDamageTick;     // 每帧结算的伤害（含距离衰减）
    }

    /// <summary>
    /// 战斗系统：管理炮弹、命中判定、伤害、开火/停火、命中率禁射。
    /// 由场景每帧 Update 驱动；炮弹渲染由场景负责。
    /// </summary>
    public class CombatSystem
    {
        private readonly Random _random = new Random();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        public int PlayerAmmo = 100;      // 弹药（测试：充足）
        public float PlayerEnergy = 50f;  // 能量（测试：足够）

        // ===== 开火/停火状态（每武器独立）=====
        /// <summary>各武器是否在开火（true=开火中，false=停火）。默认全部停火。</summary>
        public bool[] WeaponFiring = new bool[5];

        /// <summary>
        /// 授权开火命中率下拉档位（百分比）：不限 / 90% / 50% / 20% / 10% / 1%。
        /// 玩家为每个武器选择"预计命中率低于此值时禁止开火"。
        /// </summary>
        public static readonly int[] AuthorizeFireOptionsPct = { 0, 90, 50, 20, 10, 1 };

        /// <summary>各武器当前选择的授权开火档位（索引到 AuthorizeFireOptionsPct）</summary>
        public int[] WeaponAuthFireIdx = new int[5];

        /// <summary>各武器是否启用授权开火（默认关闭 = 不限）</summary>
        public bool[] WeaponHitRateLock = new bool[5];

        /// <summary>各武器剩余装填时间（游戏小时，与 gameDt 同单位；≤0 = 可开火）</summary>
        public float[] WeaponReloadLeft = new float[5];

        /// <summary>
        /// 各武器的射速（游戏小时/发，与 gameDt 同单位）。
        /// 游戏时间体系：1x 流速 = 1 秒实时 = 1 游戏小时 → README 的射速"秒"数值直接复用
        /// （近防炮 10s → 10 游戏小时 → 1x 下每 10 实时秒 1 发）。
        /// 时间加速时 gameDt 变大 → 射速同步变快；低速档 gameDt 变小 → 射速变慢。
        /// </summary>
        public float[] WeaponReloadTime = new float[5]
            { WeaponLibrary.ChemPD.ReloadSeconds, WeaponLibrary.LaserPD.ReloadSeconds,
              WeaponLibrary.ChemGun.ReloadSeconds, WeaponLibrary.RailPD.ReloadSeconds,
              WeaponLibrary.RailGun.ReloadSeconds };

        /// <summary>
        /// 每帧推进武器装填计时（游戏时间驱动：时间加速时射速同步变快，暂停时冻结）。
        /// </summary>
        public void UpdateReload(float gameDt)
        {
            for (int i = 0; i < WeaponReloadLeft.Length; i++)
                if (WeaponReloadLeft[i] > 0f)
                    WeaponReloadLeft[i] = Math.Max(0f, WeaponReloadLeft[i] - gameDt);
        }

        /// <summary>开火时扣除装填计时，返回是否允许本次开火</summary>
        public bool TryConsumeReload(int index)
        {
            if (index < 0 || index >= WeaponReloadLeft.Length) return false;
            if (WeaponReloadLeft[index] > 0f) return false;   // 还在装填
            WeaponReloadLeft[index] = WeaponReloadTime[index]; // 开始装填
            return true;
        }

        /// <summary>开火/停火切换（武器索引 0=近防炮 1=激光 2=火炮；返回切换后的状态）</summary>
        public bool ToggleWeaponFiring(int index)
        {
            if (index < 0 || index >= WeaponFiring.Length) return false;
            WeaponFiring[index] = !WeaponFiring[index];
            return WeaponFiring[index];
        }

        /// <summary>
        /// 检查武器是否允许开火（停火 / 命中率低于阈值禁射）。
        /// </summary>
        /// <param name="index">武器索引</param>
        /// <param name="currentHitRate">火控实时命中率（0~1，非人为概率）</param>
        public bool CanWeaponFire(int index, float currentHitRate)
        {
            if (index < 0 || index >= WeaponFiring.Length) return false;
            if (!WeaponFiring[index]) return false;   // 默认停火
            if (WeaponHitRateLock[index])
            {
                // 授权开火命中率：当前下拉档位（0 = 不限）
                int idx = MathHelper.Clamp(WeaponAuthFireIdx[index], 0, AuthorizeFireOptionsPct.Length - 1);
                float threshold = AuthorizeFireOptionsPct[idx] / 100f;
                if (threshold > 0f && currentHitRate < threshold) return false;   // 预计命中率低于授权 → 禁射
            }
            return true;
        }

        // 战斗日志（UI 显示最近几条）
        public readonly List<string> Log = new List<string>();
        private const int MaxLog = 8;

        public void AddLog(string msg)
        {
            Log.Add(msg);
            if (Log.Count > MaxLog) Log.RemoveAt(0);
        }

        /// <summary>
        /// 发射：从 shooter 位置向目标发射，炮弹速度 = 舰船速度 + 抛射体速度×方向。
        /// </summary>
        /// <param name="weapon">武器规格</param>
        /// <param name="shooterPos">射击舰位置</param>
        /// <param name="shooterVelocity">射击舰当前速度向量（世界单位/秒）</param>
        /// <param name="targetPos">目标当前位置</param>
        /// <param name="targetIndex">目标在敌舰队中的索引</param>
        /// <param name="friendly">是否友方炮弹</param>
        /// <param name="hitTier">命中率档位</param>
        /// <param name="shipDamageBonus">舰船对伤害的加成（暂为1）</param>
        /// <returns>是否成功发射（弹药/能量充足）</returns>
        public bool Fire(WeaponSpec weapon, Vector3 shooterPos, Vector3 shooterVelocity,
            Vector3 targetPos, Vector3 targetVelocity, int targetIndex, bool friendly, float shipDamageBonus = 1f)
        {
            // 弹药/能量无限（测试模式）：不做消耗检查，也不扣减。
            // 原逻辑：if (PlayerAmmo < weapon.AmmoCost && friendly) { AddLog("弹药不足"); return false; }
            //         if (PlayerEnergy < weapon.EnergyCost && friendly) { AddLog("能量不足"); return false; }
            //         PlayerAmmo -= (int)weapon.AmmoCost;
            //         PlayerEnergy -= weapon.EnergyCost;

            var proj = new Projectile
            {
                Position = shooterPos,
                PrevPosition = shooterPos,
                Damage = weapon.Projectile.Damage * shipDamageBonus,
                KillRadius = weapon.Projectile.KillRadiusWorld,
                IsLaser = weapon.Projectile.IsLaser,
                IsFriendly = friendly,
                TargetShipIndex = targetIndex,
                Age = 0f,
            };

            if (weapon.Projectile.IsLaser)
            {
                // 激光：持续照射——创建光束对象，多帧存在（LaserDuration 内），逐帧结算伤害。
                // 命中判定在持续照射期间逐帧掷骰（命中率档位），持续照射 = 持续伤害。
                proj.LaserOrigin = shooterPos;
                proj.LaserTarget = targetPos;
                proj.LaserDuration = 0f;
                // 预结算单帧伤害（含距离衰减），供 Update 逐帧累加
                float dist = Vector3.Distance(shooterPos, targetPos);
                proj.LaserDamageTick = proj.Damage * LaserFalloff(dist);
                Projectiles.Add(proj);
                AddLog($"激光开火 → 目标{targetIndex + 1} (持续照射)");
            }
            else
            {
                // 实体炮弹（军事散布逻辑）：
                // 1) 火控提前量（动对动）：目标在轨道上移动，炮弹飞行需时间。
                //    预测目标位置 = 目标当前位置 + 目标速度 × 飞行时间（迭代 2 次收敛）。
                // 2) 散布（每次发射随机）：实际弹道在 ±角精度内随机偏转，距离越远散布圆越大。
                Vector3 aimPos = targetPos;
                for (int iter = 0; iter < 2; iter++)
                {
                    float aimDist = Vector3.Distance(shooterPos, aimPos);
                    float flightTime = aimDist / Math.Max(1f, weapon.Projectile.SpeedWorld);
                    aimPos = targetPos + targetVelocity * flightTime;
                }

                Vector3 dir = aimPos - shooterPos;
                float dist = dir.Length();
                if (dist < 0.01f) return false;
                dir /= dist;

                // 弹道散布：绕一个随机垂直轴旋转 ±角精度弧度
                float spreadRad = FireControl.RollSpreadRad(weapon.AngularAccuracyDeg, _random);
                if (MathF.Abs(spreadRad) > 0.000001f)
                {
                    // 随机旋转轴（垂直于发射方向）
                    Vector3 rotAxis = Vector3.Cross(dir, Vector3.UnitY);
                    if (rotAxis.LengthSquared() < 1e-6f) rotAxis = Vector3.Cross(dir, Vector3.UnitX);
                    rotAxis = Vector3.Normalize(rotAxis);
                    // 再绕 dir 随机转一圈，让散布在三维锥内均匀分布
                    float rollAngle = (float)(_random.NextDouble() * MathHelper.TwoPi);
                    Matrix rot1 = Matrix.CreateFromAxisAngle(rotAxis, spreadRad);
                    Matrix rot2 = Matrix.CreateFromAxisAngle(dir, rollAngle);
                    dir = Vector3.TransformNormal(dir, rot1 * rot2);
                    dir = Vector3.Normalize(dir);
                }

                proj.Velocity = shooterVelocity + dir * weapon.Projectile.SpeedWorld;
                proj.Accel = dir * weapon.Projectile.AccelWorld;   // 加速度沿发射方向（持续加速）
                // 命中判定不再用发射时掷骰：由实际散布落点 vs 目标位置决定（见 Update）
                proj.WillHit = true;
                Projectiles.Add(proj);
                AddLog($"{weapon.Name} 发射 → 目标{targetIndex + 1} (散布±{weapon.AngularAccuracyDeg:F4}°)");
            }
            return true;
        }

        /// <summary>
        /// 激光伤害衰减（约等于现实）：5MW 绿激光（λ≈532nm）聚焦光斑直径 1sm，
        /// 高斯光束光斑半径随距离增大 w(r)=w0√(1+(r/Rd)²)，功率密度∝1/w²，
        /// 伤害衰减因子 = 1 / (1 + (r/Rd)²)。
        /// Rd（瑞利距离）= π·w0²/λ。当 w0=0.5m、λ=532nm → Rd≈1.48×10⁶ m ≈ 1480 km。
        /// 注：当前尺度 1sm=1世界单位，为让衰减在场景内可见，Rd 取 500（世界单位），
        /// 物理公式结构保持真实，参数可调。
        /// </summary>
        public static float LaserFalloff(float distance, float w0 = 0.5f, float lambdaNm = 532f, float rdOverride = 500f)
        {
            // 物理：Rd = π·w0²/λ（λ 需换算为米）。此处用 rdOverride 便于场景内测试。
            float rd = rdOverride > 0 ? rdOverride : (float)(Math.PI * w0 * w0 / (lambdaNm * 1e-9));
            float t = distance / rd;
            return 1f / (1f + t * t);
        }

        /// <summary>对目标舰艇施加伤害（由场景通过回调注入敌舰列表）</summary>
        public Func<int, float, bool> ApplyDamageToTarget;   // (index, damage) → 是否存活

        /// <summary>每帧更新炮弹飞行 / 激光持续照射</summary>
        public void Update(float dt, Func<int, Vector3> getTargetPos, Func<int, bool> targetAlive)
        {
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                var p = Projectiles[i];
                p.Age += dt;
                if (p.Age > Projectile.MaxAge)
                {
                    Projectiles.RemoveAt(i);
                    continue;
                }

                if (p.IsLaser)
                {
                    // 激光持续照射：存在 LaserDuration 内，逐帧结算伤害。
                    // 命中判定：火控实时命中率（静对静，目标机动修正），非人为概率。
                    p.LaserDuration += dt;
                    if (targetAlive != null && targetAlive(p.TargetShipIndex))
                    {
                        float hitChance = FireControl.ComputeStaticHitChance(0f, 0f, 0f);   // 激光 100%
                        if (_random.NextDouble() < hitChance)
                        {
                            ApplyDamageToTarget?.Invoke(p.TargetShipIndex, p.LaserDamageTick * dt);
                        }
                    }
                    if (p.LaserDuration >= Projectile.LaserMaxDuration)
                        Projectiles.RemoveAt(i);   // 照射结束
                    continue;
                }

                // 实体炮弹：持续加速（Velocity += Accel·dt），位置积分
                p.Velocity += p.Accel * dt;
                p.Position += p.Velocity * dt;

                // 命中检测：线段检测（PrevPosition → Position）vs 目标位置（杀伤球）。
                // 高速炮弹每帧位移可能大于杀伤直径（跳穿），必须检查线段与目标球的最短距离。
                if (targetAlive != null && targetAlive(p.TargetShipIndex))
                {
                    Vector3 tPos = getTargetPos(p.TargetShipIndex);
                    if (SegmentToPointDistance(p.PrevPosition, p.Position, tPos) < p.KillRadius)
                    {
                        ApplyDamageToTarget?.Invoke(p.TargetShipIndex, p.Damage);
                        AddLog($"炮弹命中目标{p.TargetShipIndex + 1}！伤害 {p.Damage:F1}");
                        Projectiles.RemoveAt(i);
                    }
                }
                p.PrevPosition = p.Position;
            }
        }

        /// <summary>点到线段的最短距离（三维）</summary>
        public static float SegmentToPointDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq < 1e-9f) return Vector3.Distance(a, p);
            float t = MathHelper.Clamp(Vector3.Dot(p - a, ab) / lenSq, 0f, 1f);
            Vector3 closest = a + ab * t;
            return Vector3.Distance(closest, p);
        }
    }
}
