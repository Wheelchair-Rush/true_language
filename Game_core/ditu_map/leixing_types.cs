// leixing 类型
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map
{
    /// <summary>
    /// 天体类型枚举
    /// </summary>
    public enum CelestialBodyType
    {
        None,
        RedStar,
        YellowStar,
        BlueStar,
        WhiteStar,
        RedGiant,
        BlueGiant,
        BrownDwarf,
        WhiteDwarf,
        NeutronStar,
        Pulsar,
        StrangeStar,
        BlackHoleOrange,
        BlackHoleWhite,
        Earth
    }

    /// <summary>
    /// 天体系统类型枚举
    /// </summary>
    public enum CelestialSystemType
    {
        None,
        Single,
        Binary,
        Trinary
    }

    /// <summary>
    /// 天体类型扩展方法
    /// </summary>
    public static class CelestialBodyExtensions
    {
        /// <summary>
        /// 判断是否为恒星（含褐矮星——它是恒星类天体）
        /// </summary>
        public static bool IsStar(this CelestialBodyType type)
        {
            return type == CelestialBodyType.RedStar ||
                   type == CelestialBodyType.YellowStar ||
                   type == CelestialBodyType.BlueStar ||
                   type == CelestialBodyType.WhiteStar ||
                   type == CelestialBodyType.RedGiant ||
                   type == CelestialBodyType.BlueGiant ||
                   type == CelestialBodyType.BrownDwarf;
        }

        /// <summary>
        /// 判断是否为黑洞
        /// </summary>
        public static bool IsBlackHole(this CelestialBodyType type)
        {
            return type == CelestialBodyType.BlackHoleOrange ||
                   type == CelestialBodyType.BlackHoleWhite;
        }

        /// <summary>
        /// 判断是否为致密星（中子星/脉冲星/奇异星/白矮星）
        /// </summary>
        public static bool IsCompactStar(this CelestialBodyType type)
        {
            return type == CelestialBodyType.NeutronStar ||
                   type == CelestialBodyType.Pulsar ||
                   type == CelestialBodyType.StrangeStar ||
                   type == CelestialBodyType.WhiteDwarf;
        }

        /// <summary>
        /// 统一分类：巨型天体 = 恒星 / 黑洞 / 致密星（连线模式、星图网络用）
        /// </summary>
        public static bool IsGiantBody(this CelestialBodyType type)
        {
            return type.IsStar() || type.IsBlackHole() || type.IsCompactStar();
        }
    }
}