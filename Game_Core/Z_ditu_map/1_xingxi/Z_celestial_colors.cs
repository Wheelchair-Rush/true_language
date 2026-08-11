using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Data
{
    /// <summary>
    /// 天体颜色与标签映射表
    /// </summary>
    public static class CelestialColors
    {
        public static readonly Dictionary<CelestialBodyType, Color> Colors = new Dictionary<CelestialBodyType, Color>
        {
            { CelestialBodyType.RedStar, new Color(255, 120, 100) },
            { CelestialBodyType.YellowStar, new Color(255, 230, 120) },
            { CelestialBodyType.BlueStar, new Color(130, 170, 255) },
            { CelestialBodyType.WhiteStar, new Color(240, 240, 255) },
            { CelestialBodyType.RedGiant, new Color(255, 90, 70) },
            { CelestialBodyType.BlueGiant, new Color(110, 140, 255) },
            { CelestialBodyType.BrownDwarf, new Color(160, 110, 60) },
            { CelestialBodyType.WhiteDwarf, new Color(220, 225, 255) },
            { CelestialBodyType.NeutronStar, new Color(180, 255, 255) },
            { CelestialBodyType.Pulsar, new Color(255, 140, 255) },
            { CelestialBodyType.StrangeStar, new Color(160, 255, 160) },
            { CelestialBodyType.BlackHoleOrange, new Color(255, 150, 60) },
            { CelestialBodyType.BlackHoleWhite, new Color(210, 210, 255) },
            { CelestialBodyType.Earth, new Color(80, 150, 255) },
        };

        public static readonly Dictionary<CelestialBodyType, string> Labels = new Dictionary<CelestialBodyType, string>
        {
            { CelestialBodyType.RedStar, "红矮星" },
            { CelestialBodyType.YellowStar, "黄矮星" },
            { CelestialBodyType.BlueStar, "蓝巨星" },
            { CelestialBodyType.WhiteStar, "白星" },
            { CelestialBodyType.RedGiant, "红巨星" },
            { CelestialBodyType.BlueGiant, "蓝巨星" },
            { CelestialBodyType.BrownDwarf, "褐矮星" },
            { CelestialBodyType.WhiteDwarf, "白矮星" },
            { CelestialBodyType.NeutronStar, "中子星" },
            { CelestialBodyType.Pulsar, "脉冲星" },
            { CelestialBodyType.StrangeStar, "奇异星" },
            { CelestialBodyType.BlackHoleOrange, "黑洞" },
            { CelestialBodyType.BlackHoleWhite, "白洞" },
            { CelestialBodyType.Earth, "地球" },
        };

        public static Color GetColor(CelestialBodyType type)
        {
            return Colors.TryGetValue(type, out var c) ? c : Color.White;
        }

        public static string GetLabel(CelestialBodyType type)
        {
            return Labels.TryGetValue(type, out var label) ? label : type.ToString();
        }
    }
}