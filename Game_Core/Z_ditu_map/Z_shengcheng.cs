using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project1.Common;
using Project1.Effects;

namespace Project1.Map
{
    /// <summary>
    /// 星系地图场景：以 3D 六边形网格 + 天体球体呈现银河系
    /// 支持拖拽旋转/平移、滚轮缩放、点击天体进入天体系统、
    /// 顶部资源栏显示国名/行星/宜居/年贸易/国库数据
    /// </summary>
    public class Z_shengcheng : IDisposable
    {
        // ===== 基础引用 =====
        private GraphicsDeviceManager _graphics;
        private Game _game;
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;

        // ===== 相机 =====
        private Vector3 _cameraTarget = Vector3.Zero;
        private float _camDistance = 70f;
        private float _orbitAngle = 0f;
        private float _tiltAngle = 0.45f;
        private Matrix _viewMatrix;
        private Matrix _projectionMatrix;

        // ===== 交互状态 =====
        private bool _panDragging;
        private bool _rotateDragging;
        private bool _clickHandled;
        private bool _mouseWasPressedInScene;
        private int _clickStartX;
        private int _clickStartY;
        private int _lastMouseX;
        private int _lastMouseY;
        private double _lastClickTime;
        private Vector2 _lastClickPos;
        private bool _pendingSingleClick;
        private HexData _pendingSingleClickHex;
        private float _pendingClickTimer;
        private int _lastScrollWheelValue;
        private CelestialBodyType? _hoveredBody;
        private HexData _hoveredHex;
        private PlanetData _hoveredHexData;

        // ===== 六边形网格 =====
        private float _hexSize = 4f;
        private float _hexWidth;
        private float _hexHeight;
        private int _rings;
        private int _totalHexes;
        private float _mapMaxExtent;
        private Dictionary<(int, int), HexData> _hexGrid = new();

        // ===== 天体颜色/标签 =====
        private static readonly Dictionary<CelestialBodyType, Color> CelestialColors = new()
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

        private static readonly Dictionary<CelestialBodyType, string> CelestialLabels = new()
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

        // ===== 文本渲染缓存 =====
        private Dictionary<string, Texture2D> _textCache = new();
        private string _textCacheKey;

        // ===== 3D 渲染资源 =====
        private VertexBuffer _focusRingBuffer;
        private int _focusRingPrimitiveCount;
        private const float FocusRingRadius = 6.5f;
        private BasicEffect _effect;
        private VertexBuffer _hexLineVertexBuffer;
        private int _hexLinePrimitiveCount;
        private VertexBuffer _hoverHexVertexBuffer;
        private const int HoverHexLineCount = 6;
        private VertexBuffer _sphereVertexBuffer;
        private int _spherePrimitiveCount;
        private VertexBuffer _solarRingBuffer;
        private int _solarRingPrimitiveCount;
        private VertexBuffer _glowRingBuffer;
        private int _glowRingPrimitiveCount;
        private VertexBuffer _compactRingBuffer;
        private int _compactRingPrimitiveCount;
        private VertexBuffer _blackHoleRingBuffer;
        private int _blackHoleRingPrimitiveCount;
        private VertexBuffer _beamBuffer;
        private int _beamPrimitiveCount;
        private RasterizerState _rasterState;

        // ===== 天空盒 =====
        private SkyboxRenderer _skybox;

        // ===== 回调 =====
        public Action OnBack;
        public Action<HexData> OnEnterCelestialSystem;

        // ===== 经济数据 =====
        private string _nationName = "";
        private EconomySystem _economySystem;
        private TradeSystem _tradeSystem;
        private int _homeHexQ = -1;
        private int _homeHexR = -1;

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
        /// 构造函数
        /// </summary>
        /// <param name="graphics">图形设备管理器</param>
        /// <param name="game">所属游戏实例</param>
        /// <param name="rings">星系地图圈数（限制 1~182 圈）</param>
        public Z_shengcheng(GraphicsDeviceManager graphics, Game game, int rings)
        {
            _graphics = graphics;
            _game = game;
            _rings = Math.Max(1, Math.Min(rings, 182)); // 限制1-182圈（约十万地块）
        }

        /// <summary>
        /// 注入国名与经济数据（驱动顶部资源栏显示）
        /// </summary>
        public void SetNation(string nationName, EconomySystem economy, TradeSystem tradeSystem)
        {
            _nationName = nationName;
            _economySystem = economy;
            _tradeSystem = tradeSystem;
        }

        /// <summary>
        /// 设置母星标记（用于在星系地图上标注玩家的母星）
        /// </summary>
        public void SetHomeMarker(int q, int r)
        {
            _homeHexQ = q;
            _homeHexR = r;
        }

        /// <summary>
        /// 初始化（设置相机初始参数）
        /// </summary>
        public void Initialize()
        {
            _cameraTarget = Vector3.Zero;
            _camDistance = _rings * _hexSize * 2.2f + 20f;
            _orbitAngle = 0f;
            _tiltAngle = 0.45f;
            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;
        }

        /// <summary>
        /// 加载内容（创建渲染资源并生成地图）
        /// </summary>
        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixelTexture = new Texture2D(device, 1, 1);
            _pixelTexture.SetData(new[] { Color.White });

            _effect = new BasicEffect(device)
            {
                VertexColorEnabled = true,
                LightingEnabled = false,
                TextureEnabled = false,
                FogEnabled = false,
            };

            _rasterState = new RasterizerState
            {
                CullMode = CullMode.None,
                FillMode = FillMode.Solid,
            };

            _skybox = new SkyboxRenderer(device);

            BuildHexGrid();
            GenerateCelestialBodies();
            BuildHexLineBuffer(device);
            BuildHoverHexBuffer(device);
            BuildSphereMesh(device);
            BuildSolarRing(device);
            BuildGlowRing(device);
            BuildCompactRing(device);
            BuildBlackHoleRing(device);
            BuildBeamLines(device);
            BuildFocusRing(device);

            UpdateCameraMatrices();
        }

        /// <summary>
        /// 构建六边形网格（轴向坐标，中心为 0,0）
        /// </summary>
        public void BuildHexGrid()
        {
            _hexWidth = _hexSize * MathF.Sqrt(3f);
            _hexHeight = _hexSize * 2f;
            _totalHexes = 1 + 3 * _rings * (_rings + 1);
            _mapMaxExtent = _rings * _hexWidth + _hexSize;

            for (int q = -_rings; q <= _rings; q++)
            {
                int rMin = Math.Max(-_rings, -q - _rings);
                int rMax = Math.Min(_rings, -q + _rings);
                for (int r = rMin; r <= rMax; r++)
                {
                    var hex = new HexData { Q = q, R = r, Center = HexToPixel3D(q, r) };
                    _hexGrid[(q, r)] = hex;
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
            foreach (var kvp in _hexGrid)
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
        /// <param name="random">随机数生成器</param>
        /// <returns>行星数据列表</returns>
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
        /// <returns>太阳系行星数据</returns>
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
        /// 判断某个地块索引是否为恒星系（有恒星天体）
        /// </summary>
        private bool _isSolarSystemHex(int index)
        {
            return index >= 0 && index < _totalHexes;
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
        /// 四舍五入辅助
        /// </summary>
        public float Round(float value)
        {
            return MathF.Round(value);
        }

        /// <summary>
        /// 世界坐标 → 六边形坐标键
        /// </summary>
        public (int, int) HexToKey(int q, int r)
        {
            return (q, r);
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
        /// 屏幕坐标 → 六边形（射线与 Y=0 平面求交）
        /// </summary>
        public HexData GetHexAtScreenPosition(int screenX, int screenY)
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            Vector3 near = viewport.Unproject(new Vector3(screenX, screenY, 0f), _projectionMatrix, _viewMatrix, Matrix.Identity);
            Vector3 far = viewport.Unproject(new Vector3(screenX, screenY, 1f), _projectionMatrix, _viewMatrix, Matrix.Identity);
            Vector3 dir = far - near;
            if (MathF.Abs(dir.Y) < 1e-6f) return null;

            float t = -near.Y / dir.Y;
            if (t < 0f) return null;

            Vector3 hit = near + dir * t;
            return GetHexAtWorldPosition(hit);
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
            _hexGrid.TryGetValue((q, r), out var hex);
            return hex;
        }

        /// <summary>
        /// 更新相机矩阵
        /// </summary>
        public void UpdateCameraMatrices()
        {
            float camX = _cameraTarget.X + _camDistance * MathF.Cos(_tiltAngle) * MathF.Sin(_orbitAngle);
            float camY = _cameraTarget.Y + _camDistance * MathF.Sin(_tiltAngle);
            float camZ = _cameraTarget.Z + _camDistance * MathF.Cos(_tiltAngle) * MathF.Cos(_orbitAngle);
            Vector3 eye = new Vector3(camX, camY, camZ);
            _viewMatrix = Matrix.CreateLookAt(eye, _cameraTarget, Vector3.Up);

            float aspect = _graphics.GraphicsDevice.Viewport.AspectRatio;
            _projectionMatrix = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, aspect, 0.1f, 20000f);
        }

        /// <summary>
        /// 屏幕位移 → 世界空间平移量
        /// </summary>
        public Vector3 GetScreenToWorldPan(float dx, float dy)
        {
            float scale = _camDistance * 0.0022f;
            Vector3 right = Vector3.Transform(Vector3.Right, Matrix.CreateRotationY(_orbitAngle));
            Vector3 forward = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(_orbitAngle));
            forward.Y = 0f; forward.Normalize();
            right.Y = 0f; right.Normalize();
            return (-right * dx * scale) + (forward * dy * scale);
        }

        /// <summary>
        /// 更新（输入处理、相机、悬停、单击延迟判定）
        /// </summary>
        public void Update(GameTime gameTime)
        {
            var mouse = Mouse.GetState();
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            // 天空盒自转
            _skybox?.Update(dt);

            // 滚轮缩放
            int scrollDelta = mouse.ScrollWheelValue - _lastScrollWheelValue;
            if (scrollDelta != 0)
            {
                _camDistance *= (1f - scrollDelta * 0.0012f);
                _camDistance = MathHelper.Clamp(_camDistance, 5f, 5000f);
                _lastScrollWheelValue = mouse.ScrollWheelValue;
            }

            bool leftDown = mouse.LeftButton == ButtonState.Pressed;
            bool rightDown = mouse.RightButton == ButtonState.Pressed;
            bool middleDown = mouse.MiddleButton == ButtonState.Pressed;

            // 左键：旋转
            if (leftDown)
            {
                if (!_rotateDragging)
                {
                    _rotateDragging = true;
                    _clickStartX = mouse.X;
                    _clickStartY = mouse.Y;
                }
                else
                {
                    int dx = mouse.X - _lastMouseX;
                    int dy = mouse.Y - _lastMouseY;
                    _orbitAngle -= dx * 0.005f;
                    _tiltAngle = MathHelper.Clamp(_tiltAngle + dy * 0.003f, 0.05f, 1.4f);
                }
            }
            else if (_rotateDragging)
            {
                _rotateDragging = false;
                // 检测单击（无拖拽位移）
                int dragDist = Math.Abs(mouse.X - _clickStartX) + Math.Abs(mouse.Y - _clickStartY);
                if (dragDist < 6)
                {
                    HandleClick(mouse.X, mouse.Y);
                }
            }

            // 右键/中键：平移
            if (rightDown || middleDown)
            {
                if (!_panDragging)
                {
                    _panDragging = true;
                }
                else
                {
                    int dx = mouse.X - _lastMouseX;
                    int dy = mouse.Y - _lastMouseY;
                    _cameraTarget += GetScreenToWorldPan(dx, dy);
                }
            }
            else if (_panDragging)
            {
                _panDragging = false;
            }

            _lastMouseX = mouse.X;
            _lastMouseY = mouse.Y;

            // 悬停检测
            if (!_rotateDragging && !_panDragging)
            {
                _hoveredHex = GetHexAtScreenPosition(mouse.X, mouse.Y);
                if (_hoveredHex != null && _hoveredHex.Bodies.Count > 0)
                {
                    _hoveredBody = _hoveredHex.MainBody;
                    _hoveredHexData = _hoveredHex.Planets.Count > 0 ? _hoveredHex.Planets[0] : null;
                }
                else
                {
                    _hoveredBody = null;
                    _hoveredHexData = null;
                }
            }

            // 单击延迟判定（0.25 秒后触发进入天体系统）
            HandlePendingClick(dt);

            // M 键返回
            if (Keyboard.GetState().IsKeyDown(Keys.M))
            {
                OnBack?.Invoke();
                return;
            }

            UpdateCameraMatrices();
        }

        /// <summary>
        /// 处理单击（记录待判定单击）
        /// </summary>
        public void HandleClick(int x, int y)
        {
            _pendingSingleClick = true;
            _pendingSingleClickHex = GetHexAtScreenPosition(x, y);
            _pendingClickTimer = 0f;
            _lastClickTime = DateTime.UtcNow.TimeOfDay.TotalMilliseconds;
            _lastClickPos = new Vector2(x, y);
        }

        /// <summary>
        /// 单击延迟判定：超过阈值且未拖拽时触发进入天体系统
        /// </summary>
        public void HandlePendingClick(float dt)
        {
            if (!_pendingSingleClick) return;
            _pendingClickTimer += dt;
            if (_pendingClickTimer >= 0.25f)
            {
                _pendingSingleClick = false;
                if (_pendingSingleClickHex != null && _pendingSingleClickHex.Bodies.Count > 0)
                {
                    OnEnterCelestialSystem?.Invoke(_pendingSingleClickHex);
                }
                _pendingSingleClickHex = null;
            }
        }

        /// <summary>
        /// 绘制场景（天空盒 + 网格 + 天体 + UI）
        /// </summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(new Color(6, 10, 24));
            device.RasterizerState = _rasterState;

            _effect.View = _viewMatrix;
            _effect.Projection = _projectionMatrix;
            _effect.World = Matrix.Identity;

            DrawHexGrid3D(device);
            DrawCelestialBodies3D(device);
            DrawFocusRing(device);
            DrawHoverHighlight(device);

            DrawUI(device);
        }

        /// <summary>
        /// 带天空盒的绘制（主绘制入口）
        /// </summary>
        public void DrawWithSkybox(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(new Color(4, 6, 16));
            _skybox?.Draw(_viewMatrix, _projectionMatrix);

            device.RasterizerState = _rasterState;
            _effect.View = _viewMatrix;
            _effect.Projection = _projectionMatrix;
            _effect.World = Matrix.Identity;

            DrawHexGrid3D(device);
            DrawCelestialBodies3D(device);
            DrawFocusRing(device);
            DrawHoverHighlight(device);

            DrawUI(device);
        }

        /// <summary>
        /// 绘制六边形网格线框
        /// </summary>
        public void DrawHexGrid3D(GraphicsDevice device)
        {
            if (_hexLineVertexBuffer == null) return;
            _effect.View = _viewMatrix;
            _effect.Projection = _projectionMatrix;
            _effect.World = Matrix.Identity;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_hexLineVertexBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, _hexLinePrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制 3D 天体（球体 + 光环）
        /// </summary>
        public void DrawCelestialBodies3D(GraphicsDevice device)
        {
            foreach (var kvp in _hexGrid)
            {
                var hex = kvp.Value;
                if (hex.Bodies.Count == 0) continue;
                CelestialBodyType type = hex.MainBody;
                Color color = CelestialColors.TryGetValue(type, out var c) ? c : Color.White;
                float radius = GetCelestialBodyRadius(type);
                DrawSphere3D(device, hex.Center, radius, color);

                // 恒星加光环
                if (type.IsStar() && _solarRingBuffer != null)
                {
                    DrawRingEffect(device, hex.Center, _solarRingBuffer, _solarRingPrimitiveCount);
                }
                else if (type.IsBlackHole() && _blackHoleRingBuffer != null)
                {
                    DrawRingEffect(device, hex.Center, _blackHoleRingBuffer, _blackHoleRingPrimitiveCount);
                }
            }
        }

        /// <summary>
        /// 获取天体绘制半径
        /// </summary>
        public float GetCelestialBodyRadius(CelestialBodyType type)
        {
            if (type.IsStar()) return _hexSize * 0.55f;
            if (type.IsBlackHole()) return _hexSize * 0.8f;
            return _hexSize * 0.35f;
        }

        /// <summary>
        /// 判断是否恒星
        /// </summary>
        public bool IsStar(CelestialBodyType type) => type.IsStar();

        /// <summary>
        /// 判断是否巨星
        /// </summary>
        public bool IsGiant(CelestialBodyType type)
        {
            return type == CelestialBodyType.RedGiant || type == CelestialBodyType.BlueGiant;
        }

        /// <summary>
        /// 判断是否黑洞
        /// </summary>
        public bool IsBlackHole(CelestialBodyType type) => type.IsBlackHole();

        /// <summary>
        /// 绘制一个 3D 球体
        /// </summary>
        public void DrawSphere3D(GraphicsDevice device, Vector3 center, float radius, Color color)
        {
            if (_sphereVertexBuffer == null) return;
            Matrix world = Matrix.CreateScale(radius) * Matrix.CreateTranslation(center);
            _effect.World = world;
            _effect.DiffuseColor = color.ToVector3();
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_sphereVertexBuffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _spherePrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制光环效果
        /// </summary>
        public void DrawRingEffect(GraphicsDevice device, Vector3 center, VertexBuffer buffer, int primitiveCount)
        {
            if (buffer == null) return;
            Matrix world = Matrix.CreateTranslation(center);
            _effect.World = world;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(buffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, primitiveCount);
            }
        }

        /// <summary>
        /// 绘制聚焦环（当前悬停地块）
        /// </summary>
        public void DrawFocusRing(GraphicsDevice device)
        {
            if (_focusRingBuffer == null || _hoveredHex == null) return;
            Matrix world = Matrix.CreateTranslation(_hoveredHex.Center);
            _effect.World = world;
            _effect.DiffuseColor = Color.Gold.ToVector3();
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_focusRingBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, _focusRingPrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制悬停高亮
        /// </summary>
        public void DrawHoverHighlight(GraphicsDevice device)
        {
            if (_hoverHexVertexBuffer == null || _hoveredHex == null) return;
            Matrix world = Matrix.CreateTranslation(_hoveredHex.Center);
            _effect.World = world;
            _effect.DiffuseColor = Color.Cyan.ToVector3();
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_hoverHexVertexBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, HoverHexLineCount);
            }
        }

        /// <summary>
        /// 构建六边形线框顶点缓冲
        /// </summary>
        public void BuildHexLineBuffer(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = new Color(70, 110, 170, 120);

            foreach (var kvp in _hexGrid)
            {
                var hex = kvp.Value;
                Vector3 c = hex.Center;
                for (int i = 0; i < 6; i++)
                {
                    float a1 = MathF.PI / 6f + i * MathF.PI / 3f;
                    float a2 = MathF.PI / 6f + (i + 1) * MathF.PI / 3f;
                    Vector3 p1 = c + new Vector3(MathF.Cos(a1) * _hexSize, 0f, MathF.Sin(a1) * _hexSize);
                    Vector3 p2 = c + new Vector3(MathF.Cos(a2) * _hexSize, 0f, MathF.Sin(a2) * _hexSize);
                    verts.Add(new VertexPositionColor(p1, color));
                    verts.Add(new VertexPositionColor(p2, color));
                }
            }

            _hexLineVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _hexLineVertexBuffer.SetData(verts.ToArray());
            _hexLinePrimitiveCount = verts.Count / 2;
        }

        /// <summary>
        /// 构建悬停高亮六边形顶点缓冲
        /// </summary>
        public void BuildHoverHexBuffer(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = Color.Cyan;
            for (int i = 0; i < 6; i++)
            {
                float a1 = MathF.PI / 6f + i * MathF.PI / 3f;
                float a2 = MathF.PI / 6f + (i + 1) * MathF.PI / 3f;
                Vector3 p1 = new Vector3(MathF.Cos(a1) * _hexSize, 0.2f, MathF.Sin(a1) * _hexSize);
                Vector3 p2 = new Vector3(MathF.Cos(a2) * _hexSize, 0.2f, MathF.Sin(a2) * _hexSize);
                verts.Add(new VertexPositionColor(p1, color));
                verts.Add(new VertexPositionColor(p2, color));
            }
            _hoverHexVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _hoverHexVertexBuffer.SetData(verts.ToArray());
        }

        /// <summary>
        /// 构建单位球体网格（细分二十面体）
        /// </summary>
        public void BuildSphereMesh(GraphicsDevice device)
        {
            float t = (1f + MathF.Sqrt(5f)) / 2f;
            var icoVerts = new List<Vector3>
            {
                Vector3.Normalize(new Vector3(-1f, t, 0f)), Vector3.Normalize(new Vector3(1f, t, 0f)),
                Vector3.Normalize(new Vector3(-1f, -t, 0f)), Vector3.Normalize(new Vector3(1f, -t, 0f)),
                Vector3.Normalize(new Vector3(0f, -1f, t)), Vector3.Normalize(new Vector3(0f, 1f, t)),
                Vector3.Normalize(new Vector3(0f, -1f, -t)), Vector3.Normalize(new Vector3(0f, 1f, -t)),
                Vector3.Normalize(new Vector3(t, 0f, -1f)), Vector3.Normalize(new Vector3(t, 0f, 1f)),
                Vector3.Normalize(new Vector3(-t, 0f, -1f)), Vector3.Normalize(new Vector3(-t, 0f, 1f)),
            };

            var faces = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            var midCache = new Dictionary<(int, int), int>();
            for (int sub = 0; sub < 2; sub++)
            {
                var nextFaces = new List<int>();
                for (int f = 0; f < faces.Count / 3; f++)
                {
                    int a = faces[f * 3], b = faces[f * 3 + 1], c = faces[f * 3 + 2];
                    int ab = GetMidpoint(midCache, icoVerts, a, b);
                    int bc = GetMidpoint(midCache, icoVerts, b, c);
                    int ca = GetMidpoint(midCache, icoVerts, c, a);
                    nextFaces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = nextFaces;
            }

            var verts = new VertexPositionColor[faces.Count];
            var white = Color.White;
            for (int i = 0; i < faces.Count; i++)
            {
                verts[i] = new VertexPositionColor(icoVerts[faces[i]], white);
            }
            _sphereVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Length, BufferUsage.None);
            _sphereVertexBuffer.SetData(verts);
            _spherePrimitiveCount = faces.Count / 3;
        }

        /// <summary>
        /// 中点辅助（球体细分）
        /// </summary>
        public int GetMidpoint(Dictionary<(int, int), int> cache, List<Vector3> verts, int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            if (cache.TryGetValue(key, out int mid)) return mid;
            mid = verts.Count;
            verts.Add(Vector3.Normalize((verts[a] + verts[b]) * 0.5f));
            cache[key] = mid;
            return mid;
        }

        /// <summary>
        /// 构建太阳光环（线段环）
        /// </summary>
        public void BuildSolarRing(GraphicsDevice device)
        {
            _solarRingBuffer = BuildCircleBuffer(device, _hexSize * 1.4f, 32, new Color(255, 200, 100));
            _solarRingPrimitiveCount = 32;
        }

        /// <summary>
        /// 构建光晕环
        /// </summary>
        public void BuildGlowRing(GraphicsDevice device)
        {
            _glowRingBuffer = BuildCircleBuffer(device, _hexSize * 1.2f, 24, new Color(150, 200, 255));
            _glowRingPrimitiveCount = 24;
        }

        /// <summary>
        /// 构建紧凑环
        /// </summary>
        public void BuildCompactRing(GraphicsDevice device)
        {
            _compactRingBuffer = BuildCircleBuffer(device, _hexSize * 0.9f, 20, new Color(200, 180, 255));
            _compactRingPrimitiveCount = 20;
        }

        /// <summary>
        /// 构建黑洞环
        /// </summary>
        public void BuildBlackHoleRing(GraphicsDevice device)
        {
            _blackHoleRingBuffer = BuildCircleBuffer(device, _hexSize * 1.6f, 36, new Color(255, 120, 80));
            _blackHoleRingPrimitiveCount = 36;
        }

        /// <summary>
        /// 构建圆环线段缓冲（辅助）
        /// </summary>
        private VertexBuffer BuildCircleBuffer(GraphicsDevice device, float radius, int segments, Color color)
        {
            var verts = new List<VertexPositionColor>();
            for (int i = 0; i < segments; i++)
            {
                float a1 = i * MathF.PI * 2f / segments;
                float a2 = (i + 1) * MathF.PI * 2f / segments;
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a1) * radius, 0.3f, MathF.Sin(a1) * radius), color));
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a2) * radius, 0.3f, MathF.Sin(a2) * radius), color));
            }
            var vb = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            vb.SetData(verts.ToArray());
            return vb;
        }

        /// <summary>
        /// 构建光束（星系中心向外辐射的装饰线）
        /// </summary>
        public void BuildBeamLines(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = new Color(60, 120, 200, 60);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.PI * 2f / 12f;
                Vector3 start = new Vector3(MathF.Cos(angle) * _mapMaxExtent * 0.2f, 0f, MathF.Sin(angle) * _mapMaxExtent * 0.2f);
                Vector3 end = new Vector3(MathF.Cos(angle) * _mapMaxExtent, 0f, MathF.Sin(angle) * _mapMaxExtent);
                verts.Add(new VertexPositionColor(start, color));
                verts.Add(new VertexPositionColor(end, color));
            }
            _beamBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _beamBuffer.SetData(verts.ToArray());
            _beamPrimitiveCount = verts.Count / 2;
        }

        /// <summary>
        /// 构建聚焦环（悬浮高亮环）
        /// </summary>
        public void BuildFocusRing(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = Color.Gold;
            for (int i = 0; i < 40; i++)
            {
                float a1 = i * MathF.PI * 2f / 40f;
                float a2 = (i + 1) * MathF.PI * 2f / 40f;
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a1) * FocusRingRadius, 0.4f, MathF.Sin(a1) * FocusRingRadius), color));
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a2) * FocusRingRadius, 0.4f, MathF.Sin(a2) * FocusRingRadius), color));
            }
            _focusRingBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _focusRingBuffer.SetData(verts.ToArray());
            _focusRingPrimitiveCount = verts.Count / 2;
        }

        /// <summary>
        /// 绘制 UI（资源栏、母星标记、悬停信息、地图信息、快捷键）
        /// </summary>
        public void DrawUI(GraphicsDevice device)
        {
            _spriteBatch.Begin();

            // 顶部资源栏
            if (_tradeSystem != null)
            {
                var summary = _tradeSystem.GetResourceSummary();
                string barText = summary.ToDisplayString(_nationName);
                DrawText(barText, new Vector2(10, 10), 18, true, Color.White);
            }

            // 母星标记
            if (_homeHexQ >= 0 && _homeHexR >= 0 && _hexGrid.TryGetValue((_homeHexQ, _homeHexR), out var homeHex))
            {
                DrawText("★ 母星(地球)", new Vector2(10, 40), 14, false, Color.Gold);
            }

            // 悬停信息
            if (_hoveredHex != null)
            {
                string hoverText = $"{GetHexName(_hoveredHex)} ({_hoveredHex.Q},{_hoveredHex.R})";
                DrawText(hoverText, new Vector2(10, 70), 14, false, Color.White);
            }

            // 地图信息
            DrawText($"地图: {_rings}圈 / 地块: {_totalHexes}", new Vector2(10, 90), 14, false, Color.White);

            // 快捷键提示
            DrawShortcutUI();

            _spriteBatch.End();
        }

        /// <summary>
        /// 获取地块显示名称
        /// </summary>
        private string GetHexName(HexData hex)
        {
            if (hex.Bodies.Count == 0) return "空域";
            if (CelestialLabels.TryGetValue(hex.MainBody, out var label)) return label;
            return hex.MainBody.ToString();
        }

        /// <summary>
        /// 绘制快捷键提示
        /// </summary>
        public void DrawShortcutUI()
        {
            string hints = "左键拖拽: 旋转 | 右键拖拽: 平移 | 滚轮: 缩放 | 单击天体: 进入 | M: 返回";
            DrawText(hints, new Vector2(10, _graphics.GraphicsDevice.Viewport.Height - 34), 14, false, new Color(180, 200, 220));
        }

        /// <summary>
        /// 绘制文本（5 参数版本）
        /// </summary>
        public void DrawText(string text, Vector2 position, int fontSize, bool bold, Color? color = null)
        {
            Color c = color ?? Color.White;
            DrawText(text, position, fontSize, bold, c, false);
        }

        /// <summary>
        /// 绘制文本（6 参数版本，支持居中）
        /// </summary>
        public void DrawText(string text, Vector2 position, int fontSize, bool bold, Color color, bool centered)
        {
            Texture2D tex = CreateTextTexture(text, fontSize, color, bold);
            if (tex == null) return;
            Vector2 origin = centered ? new Vector2(tex.Width / 2f, tex.Height / 2f) : Vector2.Zero;
            _spriteBatch.Draw(tex, position, null, Color.White, 0f, origin, 1f, SpriteEffects.None, 0f);
        }

        /// <summary>
        /// 创建文字纹理（微软雅黑，支持中文），带缓存
        /// </summary>
        public Texture2D CreateTextTexture(string text, int fontSize, Color color, bool bold)
        {
            string key = $"{text}|{fontSize}|{color.PackedValue}|{bold}";
            if (_textCache.TryGetValue(key, out var cached) && cached != null && !cached.IsDisposed)
            {
                return cached;
            }

            if (_graphics == null || _graphics.GraphicsDevice == null) return null;

            try
            {
                using (var font = new System.Drawing.Font("Microsoft YaHei", fontSize, bold ? System.Drawing.FontStyle.Bold : System.Drawing.FontStyle.Regular))
                using (var tempBmp = new System.Drawing.Bitmap(1, 1))
                using (var g = System.Drawing.Graphics.FromImage(tempBmp))
                {
                    var size = g.MeasureString(text, font);
                    int width = Math.Max(1, (int)Math.Ceiling(size.Width) + 2);
                    int height = Math.Max(1, (int)Math.Ceiling(size.Height) + 2);

                    using (var bitmap = new System.Drawing.Bitmap(width, height))
                    using (var g2 = System.Drawing.Graphics.FromImage(bitmap))
                    {
                        g2.Clear(System.Drawing.Color.Transparent);
                        g2.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B)))
                        {
                            g2.DrawString(text, font, brush, 0f, 0f);
                        }

                        var data = new Color[width * height];
                        for (int y = 0; y < height; y++)
                        {
                            for (int x = 0; x < width; x++)
                            {
                                var px = bitmap.GetPixel(x, y);
                                data[y * width + x] = new Color(px.R, px.G, px.B, px.A);
                            }
                        }

                        var tex = new Texture2D(_graphics.GraphicsDevice, width, height);
                        tex.SetData(data);
                        if (_textCache.Count > 200)
                        {
                            _textCache.Clear();
                        }
                        _textCache[key] = tex;
                        return tex;
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            _hexLineVertexBuffer?.Dispose();
            _hoverHexVertexBuffer?.Dispose();
            _sphereVertexBuffer?.Dispose();
            _solarRingBuffer?.Dispose();
            _glowRingBuffer?.Dispose();
            _compactRingBuffer?.Dispose();
            _blackHoleRingBuffer?.Dispose();
            _beamBuffer?.Dispose();
            _focusRingBuffer?.Dispose();
            _effect?.Dispose();
            _pixelTexture?.Dispose();
            _spriteBatch?.Dispose();
            _skybox = null;
            foreach (var tex in _textCache.Values)
            {
                tex?.Dispose();
            }
            _textCache.Clear();
        }
    }
}
