// xingxi 星系核心代码（六边形数据/网格/颜色）
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Data
{
    // ==== 星系数据 ====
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

    // ==== 星系网格 ====
    /// <summary>
    /// 六边形网格管理器
    /// 负责网格数据生成、天体生成、坐标转换
    /// 仅提供数据，不包含任何渲染逻辑
    /// </summary>
    public class HexGridManager
    {
        private float _hexSize = 4f;
        private float _hexWidth;
        private float _hexHeight;
        private int _rings;
        public int TotalHexes { get; private set; }
        public float MapMaxExtent { get; private set; }

        /// <summary>
        /// 六边形网格数据（轴向坐标 -> HexData）
        /// </summary>
        public Dictionary<(int Q, int R), HexData> HexGrid { get; private set; } = new Dictionary<(int, int), HexData>();

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="rings">地图圈数（1-182）</param>
        public HexGridManager(int rings)
        {
            _rings = Math.Max(1, Math.Min(rings, 182));
        }

        /// <summary>
        /// 构建六边形网格（轴向坐标，中心为 0,0）
        /// </summary>
        public void BuildHexGrid()
        {
            _hexWidth = _hexSize * MathF.Sqrt(3f);
            _hexHeight = _hexSize * 2f;
            TotalHexes = 1 + 3 * _rings * (_rings + 1);
            MapMaxExtent = _rings * _hexWidth + _hexSize;

            for (int q = -_rings; q <= _rings; q++)
            {
                int rMin = Math.Max(-_rings, -q - _rings);
                int rMax = Math.Min(_rings, -q + _rings);
                for (int r = rMin; r <= rMax; r++)
                {
                    var hex = new HexData
                    {
                        Q = q,
                        R = r,
                        Center = HexToPixel3D(q, r)
                    };
                    HexGrid[(q, r)] = hex;
                }
            }
        }

        /// <summary>
        /// 生成天体（每个地块按概率生成恒星/行星/黑洞）
        /// 中心地块固定为太阳系（黄矮星）
        /// </summary>
        public void GenerateCelestialBodies()
        {
            var random = new Random(20260803);
            foreach (var kvp in HexGrid)
            {
                var hex = kvp.Value;
                int dist = Math.Max(Math.Abs(hex.Q), Math.Abs(hex.R));

                if (hex.Q == 0 && hex.R == 0)
                {
                    // 母星太阳系
                    hex.Bodies.Add(CelestialBodyType.YellowStar);
                    hex.SystemType = CelestialSystemType.Single;
                    hex.Planets = GenerateSolarSystemPlanets();
                    continue;
                }

                // 默认每个地块都有天体系统（不再有空域）
                // 按距离递减概率生成天体，概率总和覆盖 100%，剩余情况兜底为岩质行星
                double chance = random.NextDouble();
                double starChance = 0.30 * (1.0 - 0.75 * dist / (double)_rings) + 0.02;

                if (chance < starChance)
                {
                    // 随机恒星类型
                    CelestialBodyType star = PickRandomStar(random);
                    hex.Bodies.Add(star);
                    hex.SystemType = CelestialSystemType.Single;
                    if (star.IsStar() && random.Next(100) < 70)
                    {
                        hex.Planets = GeneratePlanetsForHex(random);
                    }
                }
                else if (chance < starChance + 0.06)
                {
                    // 黑洞（罕见）
                    hex.Bodies.Add(random.Next(2) == 0 ? CelestialBodyType.BlackHoleOrange : CelestialBodyType.BlackHoleWhite);
                    hex.SystemType = CelestialSystemType.Single;
                }
                else
                {
                    // 兜底：岩质行星，保证每个地块都有天体系统（去掉空域）
                    hex.Bodies.Add(CelestialBodyType.Earth);
                    hex.SystemType = CelestialSystemType.Single;
                    hex.Planets = GeneratePlanetsForHex(random);
                }
            }
        }

        /// <summary>
        /// 随机选取恒星类型
        /// </summary>
        private CelestialBodyType PickRandomStar(Random random)
        {
            int roll = random.Next(100);
            if (roll < 40) return CelestialBodyType.RedStar;
            if (roll < 65) return CelestialBodyType.YellowStar;
            if (roll < 80) return CelestialBodyType.WhiteStar;
            if (roll < 90) return CelestialBodyType.BlueStar;
            if (roll < 95) return CelestialBodyType.RedGiant;
            if (roll < 97) return CelestialBodyType.WhiteDwarf;
            if (roll < 98) return CelestialBodyType.NeutronStar;
            if (roll < 99) return CelestialBodyType.Pulsar;
            return CelestialBodyType.StrangeStar;
        }

        /// <summary>
        /// 为某个恒星系生成随机行星列表
        /// </summary>
        public List<PlanetData> GeneratePlanetsForHex(Random random)
        {
            var planets = new List<PlanetData>();
            int count = 1 + random.Next(6);
            for (int i = 0; i < count; i++)
            {
                var p = new PlanetData
                {
                    Name = $"行星{i + 1}",
                    OrbitRadiusSAU = 0.5f + i * 0.9f + (float)random.NextDouble() * 0.4f,
                    OrbitAngle = (float)(random.NextDouble() * Math.PI * 2),
                    // 轨道速度遵循统一减速机制：第一轨道基准速度，后续每轨道衰减 20%
                    // 语义与天体系统 CelestialConstants.GetOrbitSpeed(index) 一致（外轨道更慢）
                    OrbitSpeed = 1.6f * MathF.Pow(0.8f, i),
                    IsHabitable = random.Next(100) < 25,
                    Color = PickPlanetColor(random),
                };
                // 10% 概率带卫星
                if (random.Next(100) < 10)
                {
                    p.Moons.Add(new MoonData
                    {
                        Name = $"{p.Name}卫星1",
                        OrbitRadiusSAU = 0.15f,
                        OrbitAngle = 0f,
                        OrbitSpeed = 2f,
                        Radius = 0.1f,
                        IsHabitable = false,
                        Color = Color.Gray,
                    });
                }
                planets.Add(p);
            }
            return planets;
        }

        /// <summary>
        /// 随机行星颜色
        /// </summary>
        private Color PickPlanetColor(Random random)
        {
            var colors = new[]
            {
                Color.SandyBrown, Color.DodgerBlue, Color.ForestGreen,
                Color.IndianRed, Color.LightGoldenrodYellow, Color.LightSteelBlue,
                Color.Orange, Color.PaleVioletRed,
            };
            return colors[random.Next(colors.Length)];
        }

        /// <summary>
        /// 生成太阳系行星列表（母星系统固定内容）
        /// </summary>
        public List<PlanetData> GenerateSolarSystemPlanets()
        {
            return new List<PlanetData>
            {
                new PlanetData { Name = "水星", OrbitRadiusSAU = 0.4f, OrbitAngle = 0f, OrbitSpeed = 1.6f, Radius = 0.35f, IsHabitable = false, Color = Color.Gray },
                new PlanetData { Name = "金星", OrbitRadiusSAU = 0.7f, OrbitAngle = 1f, OrbitSpeed = 1.2f, Radius = 0.85f, IsHabitable = false, Color = Color.Khaki },
                new PlanetData { Name = "地球", OrbitRadiusSAU = 1.0f, OrbitAngle = 2f, OrbitSpeed = 1.0f, Radius = 0.9f, IsHabitable = true, Color = new Color(80, 150, 255) },
                new PlanetData { Name = "火星", OrbitRadiusSAU = 1.5f, OrbitAngle = 3f, OrbitSpeed = 0.8f, Radius = 0.55f, IsHabitable = false, Color = Color.IndianRed },
                new PlanetData { Name = "木星", OrbitRadiusSAU = 2.5f, OrbitAngle = 4f, OrbitSpeed = 0.5f, Radius = 2.0f, IsHabitable = false, Color = Color.SandyBrown },
                new PlanetData { Name = "土星", OrbitRadiusSAU = 3.5f, OrbitAngle = 5f, OrbitSpeed = 0.35f, Radius = 1.7f, IsHabitable = false, Color = Color.Goldenrod },
                new PlanetData { Name = "天王星", OrbitRadiusSAU = 4.5f, OrbitAngle = 0.5f, OrbitSpeed = 0.2f, Radius = 1.4f, IsHabitable = false, Color = Color.LightSteelBlue },
                new PlanetData { Name = "海王星", OrbitRadiusSAU = 5.5f, OrbitAngle = 1.5f, OrbitSpeed = 0.15f, Radius = 1.3f, IsHabitable = false, Color = Color.RoyalBlue },
            };
        }

        /// <summary>
        /// 轴向坐标 → 3D 世界坐标（六边形网格在 XZ 平面）
        /// </summary>
        public Vector3 HexToPixel3D(int q, int r)
        {
            float x = _hexSize * MathF.Sqrt(3f) * (q + r * 0.5f);
            float z = _hexSize * 1.5f * r;
            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// 世界坐标 → 最近的六边形
        /// </summary>
        public HexData GetHexAtWorldPosition(Vector3 worldPos)
        {
            float qf = (worldPos.X * MathF.Sqrt(3f) / 3f - worldPos.Z / 3f) / _hexSize;
            float rf = worldPos.Z * 2f / 3f / _hexSize;
            return GetHexAtAxial(qf, rf);
        }

        /// <summary>
        /// 轴向浮点坐标 → 最近 hex
        /// </summary>
        private HexData GetHexAtAxial(float qf, float rf)
        {
            float sf = -qf - rf;
            int q = (int)MathF.Round(qf);
            int r = (int)MathF.Round(rf);
            int s = (int)MathF.Round(sf);
            float qDiff = MathF.Abs(q - qf);
            float rDiff = MathF.Abs(r - rf);
            float sDiff = MathF.Abs(s - sf);
            if (qDiff > rDiff && qDiff > sDiff) q = -r - s;
            else if (rDiff > sDiff) r = -q - s;
            HexGrid.TryGetValue((q, r), out var hex);
            return hex;
        }
    }

    // ==== 天体颜色 ====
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
            { CelestialBodyType.BlackHoleWhite, new Color(20, 20, 30) },   // 事件视界应为深色，避免白色球盖住吸积盘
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
            { CelestialBodyType.BlackHoleWhite, "黑洞(白)" },   // 也是黑洞，不是白洞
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
