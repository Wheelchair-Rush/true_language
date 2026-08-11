using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace TrueLanguage.Map.Tiantixiton.Data
{
    /// <summary>
    /// 行星数据
    /// </summary>
    public class CelestialPlanet
    {
        public string Name;
        public Vector3 Position;
        public float OrbitRadiusSAU;
        public float OrbitAngle;
        public float OrbitPeriodDays;
        public float StartAngle;
        public float Radius = 1f;
        public bool IsHabitable;
        public Color Color;
        public List<CelestialMoon> Moons = new List<CelestialMoon>();
    }

    /// <summary>
    /// 卫星数据
    /// </summary>
    public class CelestialMoon
    {
        public string Name;
        public Vector3 Position;
        public float OrbitRadiusSAU;
        public float OrbitAngle;
        public float OrbitPeriodDays;
        public float StartAngle;
        public float Radius = 0.5f;
        public bool IsHabitable;
        public Color Color;
    }
}