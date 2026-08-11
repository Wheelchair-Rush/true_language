using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 行星生成器：随机生成行星和卫星
    /// </summary>
    public static class CelestialGenerator
    {
        /// <summary>
        /// 随机生成行星和卫星
        /// 行星数量: 3-8个，每个行星0-3个卫星
        /// </summary>
        public static List<CelestialPlanet> GeneratePlanets(Random random)
        {
            var planets = new List<CelestialPlanet>();
            int planetCount = 3 + random.Next(6);
            float orbitRadius = 729f;  // 9*9*9 = 729 SAU

            for (int i = 0; i < planetCount; i++)
            {
                var planet = new CelestialPlanet();
                planet.Name = CelestialConstants.PlanetNamePrefix[random.Next(CelestialConstants.PlanetNamePrefix.Length)]
                           + CelestialConstants.PlanetNameSuffix[random.Next(CelestialConstants.PlanetNameSuffix.Length)];
                planet.OrbitRadiusSAU = orbitRadius;
                planet.StartAngle = (float)random.NextDouble() * MathF.PI * 2f;
                planet.OrbitPeriodDays = CelestialConstants.GetPlanetPeriodDays(i);
                planet.Radius = 1f;
                planet.IsHabitable = random.NextDouble() < CelestialConstants.HabitableChance;
                planet.Color = planet.IsHabitable
                    ? CelestialConstants.HabitableColor
                    : CelestialConstants.NonHabitableColor;

                int moonCount = random.Next(4);
                float moonOrbit = 81f;  // 3*3*3*3 = 81 SAU
                for (int j = 0; j < moonCount; j++)
                {
                    var moon = new CelestialMoon();
                    moon.Name = planet.Name + CelestialConstants.MoonNamePrefix[random.Next(CelestialConstants.MoonNamePrefix.Length)] + (j + 1);
                    moon.OrbitRadiusSAU = moonOrbit;
                    moon.StartAngle = (float)random.NextDouble() * MathF.PI * 2f;
                    moon.OrbitPeriodDays = CelestialConstants.GetMoonPeriodDays(j);
                    moon.Radius = 0.5f;
                    moon.IsHabitable = false;
                    moon.Color = CelestialConstants.MoonColor;
                    planet.Moons.Add(moon);
                    moonOrbit += 81f;
                }

                planets.Add(planet);
                orbitRadius += 729f;
            }

            return planets;
        }
    }
}