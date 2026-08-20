// zhandou 战斗系统（炮弹飞行/命中判定/伤害/激光衰减）
// 测试版：敌我交战能力验证。命中率四档：90% / 50% / 10% / 1%。
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>命中率档位</summary>
    public enum HitChanceTier
    {
        Pct90 = 0,
        Pct50 = 1,
        Pct10 = 2,
        Pct1 = 3,
    }

    /// <summary>
    /// 命中率档位 → 实际概率
    /// </summary>
    public static class HitChance
    {
        public static readonly float[] Values = { 0.90f, 0.50f, 0.10f, 0.01f };
        public static readonly string[] Labels = { "90%", "50%", "10%", "1%" };

        public static float Get(HitChanceTier tier) => Values[(int)tier];
    }

    /// <summary>
    /// 飞行中的炮弹（或激光束）
    /// </summary>
    public class Projectile
    {
        public Vector3 Position;
        public Vector3 Velocity;          // 世界单位/秒（含舰船速度加成）
        public Vector3 Accel;             // 世界单位/秒² 方向向量（炮弹持续加速，避免"子弹跑得比船慢"）
        public float Damage;
        public float KillRadius;          // 世界单位（杀伤半径）
        public bool IsLaser;
        public bool IsFriendly;           // 归属（友/敌）
        public int TargetShipIndex;       // 瞄准的目标索引（敌舰队列表）
        public float Age;                 // 飞行时间（秒）
        public bool WillHit;              // 发射时按命中率档位掷骰决定（命中=true/脱靶=false）
        public const float MaxAge = 30f;  // 超时自毁（防无限飞）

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
        public bool[] WeaponFiring = new bool[3];

        /// <summary>各武器是否启用"命中率过低禁射"（默认关闭）</summary>
        public bool[] WeaponHitRateLock = new bool[3];

        /// <summary>各武器的命中率下限（低于此值禁射；仅 WeaponHitRateLock 启用时生效）</summary>
        public float[] WeaponHitRateMin = new float[3] { 0.5f, 0.5f, 0.5f };

        /// <summary>开火/停火切换（武器索引 0=近防炮 1=激光 2=火炮；返回切换后的状态）</summary>
        public bool ToggleWeaponFiring(int index)
        {
            if (index < 0 || index >= WeaponFiring.Length) return false;
            WeaponFiring[index] = !WeaponFiring[index];
            return WeaponFiring[index];
        }

        /// <summary>检查武器是否允许开火（停火 / 命中率低于阈值禁射）</summary>
        public bool CanWeaponFire(int index, HitChanceTier hitTier)
        {
            if (index < 0 || index >= WeaponFiring.Length) return false;
            if (!WeaponFiring[index]) return false;   // 默认停火
            if (WeaponHitRateLock[index])
            {
                float p = HitChance.Get(hitTier);
                if (p < WeaponHitRateMin[index]) return false;   // 命中率过低禁射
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
            Vector3 targetPos, int targetIndex, bool friendly, HitChanceTier hitTier, float shipDamageBonus = 1f)
        {
            // 弹药/能量无限（测试模式）：不做消耗检查，也不扣减。
            // 原逻辑：if (PlayerAmmo < weapon.AmmoCost && friendly) { AddLog("弹药不足"); return false; }
            //         if (PlayerEnergy < weapon.EnergyCost && friendly) { AddLog("能量不足"); return false; }
            //         PlayerAmmo -= (int)weapon.AmmoCost;
            //         PlayerEnergy -= weapon.EnergyCost;

            var proj = new Projectile
            {
                Position = shooterPos,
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
                // 实体炮弹：方向 = 瞄准点 - 发射点，速度 = 舰船速度 + 弹速×方向，加速度持续
                Vector3 dir = targetPos - shooterPos;
                float dist = dir.Length();
                if (dist < 0.01f) return false;
                dir /= dist;
                proj.Velocity = shooterVelocity + dir * weapon.Projectile.SpeedWorld;
                proj.Accel = dir * weapon.Projectile.AccelWorld;   // 加速度沿发射方向（持续加速）
                // 发射时按命中率档位掷骰：决定这发炮弹会不会命中
                proj.WillHit = _random.NextDouble() < HitChance.Get(hitTier);
                Projectiles.Add(proj);
                AddLog($"{weapon.Name} 发射 → 目标{targetIndex + 1} (命中率{HitChance.Get(hitTier):P0})");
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
                    // 激光持续照射：存在 LaserDuration 内，逐帧结算伤害
                    p.LaserDuration += dt;
                    // 目标存活时持续造成伤害（命中率逐帧掷骰，与持续照射一致）
                    if (targetAlive != null && targetAlive(p.TargetShipIndex))
                    {
                        if (_random.NextDouble() < HitChance.Get(_lastHitTier))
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

                // 命中检测：只有发射时判定为"会命中"的炮弹，到达目标附近才造成伤害
                if (targetAlive != null && targetAlive(p.TargetShipIndex))
                {
                    Vector3 tPos = getTargetPos(p.TargetShipIndex);
                    if (Vector3.Distance(p.Position, tPos) < p.KillRadius)
                    {
                        if (p.WillHit)
                        {
                            ApplyDamageToTarget?.Invoke(p.TargetShipIndex, p.Damage);
                            AddLog($"炮弹命中目标{p.TargetShipIndex + 1}！伤害 {p.Damage:F1}");
                        }
                        else
                        {
                            AddLog("炮弹脱靶（飞过目标）");
                        }
                        Projectiles.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>最近一次开火使用的命中率档位（供激光逐帧结算用）</summary>
        public HitChanceTier _lastHitTier = HitChanceTier.Pct90;
    }
}
