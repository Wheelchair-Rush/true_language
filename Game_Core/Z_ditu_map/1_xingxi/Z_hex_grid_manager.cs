using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Map.Data
{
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

                // 按距离递减概率生成天体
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
                else if (chance < starChance + 0.06 + 0.10)
                {
                    // 岩质行星（无恒星系，单独天体）
                    hex.Bodies.Add(CelestialBodyType.Earth);
                    hex.SystemType = CelestialSystemType.Single;
                }
                else
                {
                    // 空域
                    hex.SystemType = CelestialSystemType.Single;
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
                    OrbitSpeed = 0.2f + (float)random.NextDouble() * 0.8f,
                    Radius = 0.3f + (float)random.NextDouble() * 0.9f,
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
}