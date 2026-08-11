using System;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 天体系统共享常量
    /// </summary>
    public static class CelestialConstants
    {
        public const float SAU_TO_WORLD = 4f;

        // LOD 距离线性缩放
        public const float LOD_CHARACTERISTIC = 500f;
        public const float LOD_MAX_SCALE = 300f;

        public static float GetScaleLevel(float cameraDistance)
        {
            if (cameraDistance <= LOD_CHARACTERISTIC) return 1f;
            return Math.Min(cameraDistance / LOD_CHARACTERISTIC, LOD_MAX_SCALE);
        }

        // 公转周期
        public const float FirstPlanetPeriodDays = 90f;
        public const float FirstMoonPeriodDays = 30f;
        public const float PeriodDecayPerRing = 1.43f;

        public static float GetPlanetPeriodDays(int index)
        {
            return FirstPlanetPeriodDays * (float)Math.Pow(PeriodDecayPerRing, index);
        }

        public static float GetMoonPeriodDays(int index)
        {
            return FirstMoonPeriodDays * (float)Math.Pow(PeriodDecayPerRing, index);
        }

        // 宜居性
        public const float HabitableChance = 0.4f;
        public static readonly Color HabitableColor = new Color(60, 200, 80);
        public static readonly Color NonHabitableColor = new Color(200, 60, 60);
        public static readonly Color MoonColor = new Color(220, 220, 225);

        // 名称词库
        public static readonly string[] PlanetNamePrefix = { "阿尔法", "贝塔", "伽马", "德尔塔", "埃普西隆", "泽塔", "艾塔", "西塔", "伊奥塔", "卡帕" };
        public static readonly string[] PlanetNameSuffix = { "星", "卫", "界", "域" };
        public static readonly string[] MoonNamePrefix = { "月", "卫", "伴", "星" };
    }
}