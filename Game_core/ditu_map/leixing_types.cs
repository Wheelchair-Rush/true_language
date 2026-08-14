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
        /// 判断是否为恒星
        /// </summary>
        public static bool IsStar(this CelestialBodyType type)
        {
            return type == CelestialBodyType.RedStar ||
                   type == CelestialBodyType.YellowStar ||
                   type == CelestialBodyType.BlueStar ||
                   type == CelestialBodyType.WhiteStar ||
                   type == CelestialBodyType.RedGiant ||
                   type == CelestialBodyType.BlueGiant;
        }

        /// <summary>
        /// 判断是否为黑洞
        /// </summary>
        public static bool IsBlackHole(this CelestialBodyType type)
        {
            return type == CelestialBodyType.BlackHoleOrange ||
                   type == CelestialBodyType.BlackHoleWhite;
        }
    }
}