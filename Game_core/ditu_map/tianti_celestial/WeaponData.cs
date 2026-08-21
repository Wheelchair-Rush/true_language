// wuqi 武器数据（按 README 武器设计：化学能近防炮/激光近防器/化学能火炮 + 抛射体）
using System;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 单位换算（用户设计尺度）
    /// 1 S-AU = 地球直径 = 12,742,000 米
    /// 1 S-M  = 0.0000001 S-AU ≈ 1.2742 米
    /// 1 S-LY = 742,500,000 S-AU
    /// 天体系统场景：1 S-AU = SAU_TO_WORLD(4) 世界单位
    /// </summary>
    public static class UnitScale
    {
        /// <summary>1 S-AU 对应的世界单位（与 CelestialConstants.SAU_TO_WORLD 一致）</summary>
        public const float AU_TO_WORLD = 4f;
        /// <summary>1 S-M 对应的 S-AU</summary>
        public const float M_TO_AU = 0.0000001f;
        /// <summary>1 S-LY 对应的 S-AU</summary>
        public const float LY_TO_AU = 742500000f;
        /// <summary>1 S-M 对应的世界单位（真实换算 = 4e-7，轨道尺度下炮弹几乎不动）</summary>
        public const float M_TO_WORLD_REAL = AU_TO_WORLD * M_TO_AU;

        /// <summary>
        /// 测试缩放：真实 SM→世界单位换算在轨道尺度下炮弹要飞千万秒，不可玩。
        /// 当前测试阶段临时用 1 SM = 1 世界单位（保留武器间相对速度关系），
        /// 等"战术层"（战舰级交战尺度）实现后改用 M_TO_WORLD_REAL。
        /// </summary>
        public const bool UseTestScale = true;
        public static float SMToWorld(float sm) => UseTestScale ? sm : sm * M_TO_WORLD_REAL;

        /// <summary>
        /// 战术层缩放（战舰级交战尺度专用）：
        /// 轨道尺度下 1 SM = 1 世界单位 = 3185.5 km，炮弹 1000 SM/s 会一帧飞过整个战场，
        /// 肉眼不可见且无法命中。战术层把 SM 视觉缩放到"战场尺度"：
        /// 飞船-敌舰距离约 53 世界单位，炮弹要在 2~4 秒内飞越（可见可追）→ 缩放取 1/40。
        /// 仅用于炮弹速度/杀伤直径（战术交战），不影响轨道/天体尺度。
        /// </summary>
        public const float TacticalScale = 1f / 40f;
        public static float SMToWorldTactical(float sm) => sm * TacticalScale;
    }

    /// <summary>
    /// 抛射体（炮弹/激光）数据
    /// </summary>
    public class ProjectileSpec
    {
        public string Name;
        public float SpeedSM;        // 初速度（SM/秒）；0 = 直达（激光）
        public float AccelSM;        // 加速度（SM/秒²）：炮弹持续加速，避免"子弹跑得比船慢"
        public float Damage;         // 伤害
        public float KillRadiusSM;   // 杀伤直径（SM）
        public bool IsLaser;         // 激光：直达 + 伤害衰减

        public float SpeedWorld => UnitScale.SMToWorldTactical(SpeedSM);   // 战术缩放（战场可见/可命中）
        public float AccelWorld => UnitScale.SMToWorldTactical(AccelSM);   // 战术缩放
        // 杀伤直径保持测试缩放（1 SM = 1 世界单位）：代表目标被击中的范围，
        // 用战术缩放会缩到 0.005 世界单位 → 永远打不中
        public float KillRadiusWorld => UnitScale.SMToWorld(KillRadiusSM) / 2f;   // 直径→半径
    }

    /// <summary>
    /// 武器数据
    /// </summary>
    public class WeaponSpec
    {
        public string Name;
        public float ReloadSeconds;    // 射速（秒/发）
        public float AmmoCost;         // 弹药消耗
        public float EnergyCost;       // 能量消耗
        public float HeatCost;         // 废热
        public float AngularAccuracyDeg;   // 角精度（度）—— 影响命中（越大越不准）
        public ProjectileSpec Projectile;
    }

    /// <summary>
    /// 武器库：按 README 定义三种测试武器（化学能近防炮 / 激光近防器 / 化学能火炮）
    /// </summary>
    public static class WeaponLibrary
    {
        // 化学能近防炮抛射体
        public static readonly ProjectileSpec ChemPDProjectile = new ProjectileSpec
        {
            Name = "近防炮通用抛射体",
            SpeedSM = 1000f,        // 初速 1000 SM/s（README 设计）
            AccelSM = 2000f,        // 加速度：2 秒从 0 到巡航（持续加速，不减速）
            Damage = 1f,
            KillRadiusSM = 1f,
            IsLaser = false,
        };

        // 激光近防器（抛射体即激光束：直达 + 持续照射）
        public static readonly ProjectileSpec LaserPDProjectile = new ProjectileSpec
        {
            Name = "激光近防器_抛射体",
            SpeedSM = 0f,          // 直达
            AccelSM = 0f,
            Damage = 1f,
            KillRadiusSM = 1f,
            IsLaser = true,
        };

        // 化学能火炮抛射体
        public static readonly ProjectileSpec ChemGunProjectile = new ProjectileSpec
        {
            Name = "化学能火炮抛射体",
            SpeedSM = 2000f,        // 初速 2000 SM/s（README 设计）
            AccelSM = 4000f,        // 加速度：2 秒从 0 到巡航
            Damage = 1f,
            KillRadiusSM = 0.1f,
            IsLaser = false,
        };

        /// <summary>化学能近防炮</summary>
        public static readonly WeaponSpec ChemPD = new WeaponSpec
        {
            Name = "化学能近防炮",
            ReloadSeconds = 10f,
            AmmoCost = 1f,
            EnergyCost = 0f,
            HeatCost = 0f,
            AngularAccuracyDeg = 0.135f,
            Projectile = ChemPDProjectile,
        };

        /// <summary>激光近防器</summary>
        public static readonly WeaponSpec LaserPD = new WeaponSpec
        {
            Name = "激光近防器",
            ReloadSeconds = 1f,
            AmmoCost = 0f,
            EnergyCost = 3f,
            HeatCost = 3f,
            AngularAccuracyDeg = 0f,   // 散布角 0
            Projectile = LaserPDProjectile,
        };

        /// <summary>化学能火炮</summary>
        public static readonly WeaponSpec ChemGun = new WeaponSpec
        {
            Name = "化学能火炮",
            ReloadSeconds = 60f,
            AmmoCost = 1f,
            EnergyCost = 2f,
            HeatCost = 2f,
            AngularAccuracyDeg = 0.0675f,
            Projectile = ChemGunProjectile,
        };

        // ===== 磁轨武器（README 设定：角精度更高）=====

        /// <summary>磁轨近防炮抛射体（初速 2000 SM/s，伤害 2，杀伤直径 1 SM）</summary>
        public static readonly ProjectileSpec RailPDProjectile = new ProjectileSpec
        {
            Name = "磁轨近防炮抛射体",
            SpeedSM = 2000f,
            AccelSM = 4000f,
            Damage = 2f,
            KillRadiusSM = 1f,
            IsLaser = false,
        };

        /// <summary>磁轨近防炮（角精度 0.0675°，README 设定）</summary>
        public static readonly WeaponSpec RailPD = new WeaponSpec
        {
            Name = "磁轨近防炮",
            ReloadSeconds = 10f,
            AmmoCost = 0.25f,
            EnergyCost = 1f,
            HeatCost = 1f,
            AngularAccuracyDeg = 0.0675f,
            Projectile = RailPDProjectile,
        };

        /// <summary>磁轨火炮抛射体（初速 4000 SM/s，杀伤直径 0.1 SM）</summary>
        public static readonly ProjectileSpec RailGunProjectile = new ProjectileSpec
        {
            Name = "磁轨火炮抛射体",
            SpeedSM = 4000f,
            AccelSM = 8000f,
            Damage = 1f,
            KillRadiusSM = 0.1f,
            IsLaser = false,
        };

        /// <summary>磁轨火炮（角精度 0.0337°，README 设定）</summary>
        public static readonly WeaponSpec RailGun = new WeaponSpec
        {
            Name = "磁轨火炮",
            ReloadSeconds = 60f,
            AmmoCost = 1f,
            EnergyCost = 2f,
            HeatCost = 2f,
            AngularAccuracyDeg = 0.0337f,
            Projectile = RailGunProjectile,
        };
    }
}
