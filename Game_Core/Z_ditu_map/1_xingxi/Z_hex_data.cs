using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Data
{
    /// <summary>
    /// 六边形地块数据（一个恒星系/空域）
    /// </summary>
    public class HexData
    {
        public int Q;
        public int R;
        public Vector3 Center;
        public List<CelestialBodyType> Bodies = new List<CelestialBodyType>();
        public CelestialSystemType SystemType;
        public List<PlanetData> Planets = new List<PlanetData>();

        /// <summary>
        /// 主天体（Bodies 中的第一个）
        /// </summary>
        public CelestialBodyType MainBody
        {
            get { return Bodies.Count > 0 ? Bodies[0] : CelestialBodyType.None; }
        }
    }

    /// <summary>
    /// 行星数据（用于恒星系内部渲染）
    /// </summary>
    public class PlanetData
    {
        public string Name;
        public float OrbitRadiusSAU;
        public float OrbitAngle;
        public float OrbitSpeed;
        public float Radius;
        public bool IsHabitable;
        public Color Color;
        public List<MoonData> Moons = new List<MoonData>();
    }

    /// <summary>
    /// 卫星数据
    /// </summary>
    public class MoonData
    {
        public string Name;
        public float OrbitRadiusSAU;
        public float OrbitAngle;
        public float OrbitSpeed;
        public float Radius;
        public bool IsHabitable;
        public Color Color;
    }
}