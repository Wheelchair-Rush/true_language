using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Map.Data;
using TrueLanguage.Map.Tiantixiton.Data;
using TrueLanguage.Map.Tiantixiton.Effect;
using TrueLanguage.Map.Hudon;

namespace TrueLanguage.Map.Tiantixiton
{
    /// <summary>
    /// 天体系统场景
    /// 负责相机控制、行星运动、主天体特效渲染、UI
    /// </summary>
    public class CelestialSystemScene : IDisposable
    {
        private readonly GraphicsDeviceManager _graphics;
        private readonly Random _random = new Random();

        // 渲染
        private CelestialRenderer _celestialRenderer;
        private SpriteBatch _spriteBatch;
        private Texture2D _whiteTexture;
        private RasterizerState _rasterState;

        // 相机
        private GalaxyCameraController _cameraController;

        // 天体数据
        private readonly CelestialBodyType _mainBodyType;
        private readonly List<CelestialPlanet> _planets = new List<CelestialPlanet>();

        // 时间
        private float _elapsedTime;

        // 文本缓存
        private readonly Dictionary<string, Texture2D> _textCache = new Dictionary<string, Texture2D>();

        // 悬停/交互
        private CelestialPlanet _hoveredPlanet;
        private Vector2 _hoveredPlanetScreen;

        // 返回回调
        public Action OnBack;

        /// <summary>
        /// 创建天体系统场景
        /// </summary>
        /// <param name="mainBody">主天体类型</param>
        public CelestialSystemScene(GraphicsDeviceManager graphics, CelestialBodyType mainBody)
        {
            _graphics = graphics;
            _mainBodyType = mainBody;
            _cameraController = new GalaxyCameraController(graphics);
            // 天体系统默认较近的相机距离
            _cameraController.CameraDistance = 300f;
            _cameraController.TiltAngle = 0.3f;
        }

        /// <summary>初始化资源</summary>
        public void Initialize()
        {
            _rasterState = new RasterizerState { CullMode = CullMode.None };
        }

        /// <summary>加载内容（随机生成行星）</summary>
        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _whiteTexture = new Texture2D(device, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });

            _celestialRenderer = new CelestialRenderer(_graphics);
            _celestialRenderer.InitializeEffect();
            _celestialRenderer.BuildSphereMesh();
            _celestialRenderer.BuildFocusRing();

            // 随机生成行星
            _planets.Clear();
            var generated = CelestialGenerator.GeneratePlanets(_random);
            _planets.AddRange(generated);
            _celestialRenderer.BuildOrbitLines(_planets);
        }

        /// <summary>更新</summary>
        public void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _elapsedTime += dt;

            // 相机输入
            _cameraController.UpdateInput(gameTime, out _, out _);

            // 更新行星位置（基于时间推进）
            long curHours = (long)(_elapsedTime * 10);  // 加速时间流逝
            foreach (var planet in _planets)
            {
                float angle = planet.StartAngle;
                if (planet.OrbitPeriodDays > 0f)
                    angle += (curHours / 24f) / planet.OrbitPeriodDays * MathHelper.TwoPi;
                planet.OrbitAngle = angle;
                float orbitWorld = planet.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                planet.Position = new Vector3(
                    MathF.Cos(angle) * orbitWorld,
                    MathF.Sin(angle) * orbitWorld,
                    0f
                );

                // 卫星
                foreach (var moon in planet.Moons)
                {
                    float moonAngle = moon.StartAngle;
                    if (moon.OrbitPeriodDays > 0f)
                        moonAngle += (curHours / 24f) / moon.OrbitPeriodDays * MathHelper.TwoPi;
                    moon.OrbitAngle = moonAngle;
                    float moonWorld = moon.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                    moon.Position = planet.Position + new Vector3(
                        MathF.Cos(moonAngle) * moonWorld,
                        MathF.Sin(moonAngle) * moonWorld,
                        0f
                    );
                }
            }

            // LOD 缩放
            _celestialRenderer.CurrentScale = CelestialConstants.GetScaleLevel(_cameraController.CameraDistance);

            // 悬停检测
            _hoveredPlanet = null;
            if (!_cameraController.IsDragging)
            {
                var ms = Mouse.GetState();
                float hitRadius = 30f / _celestialRenderer.CurrentScale;
                foreach (var planet in _planets)
                {
                    Vector3? screenPos = WorldToScreen(planet.Position);
                    if (screenPos != null)
                    {
                        Vector2 sp = new Vector2(screenPos.Value.X, screenPos.Value.Y);
                        float dist = Vector2.Distance(new Vector2(ms.X, ms.Y), sp);
                        if (dist < hitRadius)
                        {
                            _hoveredPlanet = planet;
                            _hoveredPlanetScreen = sp;
                            break;
                        }
                    }
                }
            }

            // ESC 返回
            if (GalaxyCameraController.IsEscapePressed())
            {
                OnBack?.Invoke();
                return;
            }

            _cameraController.UpdateCameraMatrices();
        }

        /// <summary>绘制</summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(new Color(6, 10, 24));
            device.RasterizerState = _rasterState;

            _celestialRenderer.Effect.View = _cameraController.ViewMatrix;
            _celestialRenderer.Effect.Projection = _cameraController.ProjectionMatrix;
            _celestialRenderer.Effect.World = Matrix.Identity;

            // 轨道线
            _celestialRenderer.DrawOrbitLines(device);

            // 聚焦环
            _celestialRenderer.DrawFocusRing(device, Vector3.Zero);

            // 主天体特效
            DrawMainBody(device);

            // 卫星轨道 + 卫星
            foreach (var planet in _planets)
            {
                _celestialRenderer.DrawMoonOrbitLines(device, planet);
                foreach (var moon in planet.Moons)
                    _celestialRenderer.DrawSphere(device, moon.Position, moon.Radius, moon.Color);
            }

            // 行星
            foreach (var planet in _planets)
                _celestialRenderer.DrawSphere(device, planet.Position, planet.Radius, planet.Color);

            // UI
            DrawUI(device);
        }

        /// <summary>绘制主天体特效</summary>
        private void DrawMainBody(GraphicsDevice device)
        {
            float radius = GetMainBodyRadius();
            Color mainColor = GetMainBodyColor();
            Vector3 pos = Vector3.Zero;

            // 恒星光晕
            if (IsStar(_mainBodyType))
            {
                float glowScale = IsGiant(_mainBodyType) ? 1.5f : 1f;
                for (int i = 3; i >= 1; i--)
                {
                    float glowR = radius * (1f + i * 0.5f) * glowScale;
                    Color glowColor = GetGlowColor();
                    _celestialRenderer.DrawSphere(device, pos, glowR, new Color(glowColor, 30));
                }
            }

            // 黑洞吸积盘
            if (IsBlackHole(_mainBodyType))
                DrawAccretionDisk(device, pos, radius);

            // 中子星磁场环
            if (_mainBodyType == CelestialBodyType.NeutronStar)
                DrawMagneticRing(device, pos, radius);

            // 脉冲星射线
            if (_mainBodyType == CelestialBodyType.Pulsar)
            {
                DrawPulsarBeams(device, pos, radius);
                DrawMagneticRing(device, pos, radius);
            }

            // 白矮星微弱光晕
            if (_mainBodyType == CelestialBodyType.WhiteDwarf)
            {
                for (int i = 2; i >= 1; i--)
                    _celestialRenderer.DrawSphere(device, pos, radius * (1f + i * 0.3f), new Color(230, 235, 255, 20));
            }

            // 主天体球体
            _celestialRenderer.DrawSphere(device, pos, radius, mainColor);
        }

        private float GetMainBodyRadius()
        {
            if (IsGiant(_mainBodyType)) return 5f;
            if (IsBlackHole(_mainBodyType)) return 3f;
            if (_mainBodyType == CelestialBodyType.NeutronStar ||
                _mainBodyType == CelestialBodyType.Pulsar ||
                _mainBodyType == CelestialBodyType.WhiteDwarf ||
                _mainBodyType == CelestialBodyType.StrangeStar) return 2f;
            return 3.5f;
        }

        private Color GetMainBodyColor()
        {
            var bodyLabel = GetBodyLabel();
            if (bodyLabel.Contains("红")) return new Color(255, 80, 50);
            if (bodyLabel.Contains("蓝")) return new Color(100, 150, 255);
            if (bodyLabel.Contains("白")) return new Color(240, 240, 255);
            if (bodyLabel.Contains("褐")) return new Color(150, 100, 70);
            if (bodyLabel.Contains("黑")) return Color.Black;
            return new Color(255, 220, 80);
        }

        private Color GetGlowColor()
        {
            switch (_mainBodyType)
            {
                case CelestialBodyType.RedStar:
                case CelestialBodyType.RedGiant: return new Color(255, 100, 50);
                case CelestialBodyType.BlueStar:
                case CelestialBodyType.BlueGiant: return new Color(100, 150, 255);
                case CelestialBodyType.WhiteStar: return new Color(240, 240, 255);
                case CelestialBodyType.BrownDwarf: return new Color(150, 100, 70);
                default: return new Color(255, 200, 50);
            }
        }

        private string GetBodyLabel()
        {
            switch (_mainBodyType)
            {
                case CelestialBodyType.RedStar: return "红矮星";
                case CelestialBodyType.YellowStar: return "黄矮星";
                case CelestialBodyType.BlueStar: return "蓝矮星";
                case CelestialBodyType.WhiteStar: return "白矮星";
                case CelestialBodyType.RedGiant: return "红巨星";
                case CelestialBodyType.BlueGiant: return "蓝巨星";
                case CelestialBodyType.BrownDwarf: return "褐矮星";
                case CelestialBodyType.NeutronStar: return "中子星";
                case CelestialBodyType.Pulsar: return "脉冲星";
                case CelestialBodyType.WhiteDwarf: return "白矮星";
                case CelestialBodyType.StrangeStar: return "奇异星";
                case CelestialBodyType.BlackHoleOrange: return "黑洞(橙)";
                case CelestialBodyType.BlackHoleWhite: return "黑洞(白)";
                default: return "天体";
            }
        }

        private bool IsStar(CelestialBodyType type)
        {
            return type is CelestialBodyType.RedStar or CelestialBodyType.YellowStar or
                   CelestialBodyType.BlueStar or CelestialBodyType.WhiteStar or
                   CelestialBodyType.RedGiant or CelestialBodyType.BlueGiant or
                   CelestialBodyType.BrownDwarf;
        }

        private bool IsGiant(CelestialBodyType type)
        {
            return type is CelestialBodyType.RedGiant or CelestialBodyType.BlueGiant;
        }

        private bool IsBlackHole(CelestialBodyType type)
        {
            return type is CelestialBodyType.BlackHoleOrange or CelestialBodyType.BlackHoleWhite;
        }

        /// <summary>黑洞吸积盘</summary>
        private void DrawAccretionDisk(GraphicsDevice device, Vector3 center, float coreRadius)
        {
            int segments = 48;
            var verts = new VertexPositionColor[segments * 2];
            float innerR = coreRadius * 2f;
            float outerR = coreRadius * 3f;
            for (int i = 0; i < segments; i++)
            {
                float t = (float)i / segments;
                float a1 = (float)i / segments * MathF.PI * 2f + _elapsedTime * 0.5f;
                float a2 = (float)(i + 1) / segments * MathF.PI * 2f + _elapsedTime * 0.5f;
                float r = innerR + (outerR - innerR) * t;
                Color c = new Color(
                    (byte)(200 + 55 * MathF.Sin(t * MathF.PI * 4f + _elapsedTime)),
                    (byte)(80 + 70 * MathF.Sin(t * MathF.PI * 4f + _elapsedTime)),
                    (byte)(20 + 30 * MathF.Sin(t * MathF.PI * 4f + _elapsedTime)),
                    (byte)(120 + 60 * (1f - t)));
                verts[i * 2] = new VertexPositionColor(
                    center + new Vector3(MathF.Cos(a1) * r, MathF.Sin(a1) * r, 0f), c);
                verts[i * 2 + 1] = new VertexPositionColor(
                    center + new Vector3(MathF.Cos(a2) * r, MathF.Sin(a2) * r, 0f), c);
            }
            RenderLineList(device, verts, segments);
        }

        /// <summary>磁场环</summary>
        private void DrawMagneticRing(GraphicsDevice device, Vector3 center, float radius)
        {
            int segments = 24;
            var verts = new VertexPositionColor[segments * 2];
            float r = radius * 1.8f;
            for (int i = 0; i < segments; i++)
            {
                float a1 = (float)i / segments * MathF.PI * 2f;
                float a2 = (float)(i + 1) / segments * MathF.PI * 2f;
                Color c = new Color(100, 200, 255, 100);
                verts[i * 2] = new VertexPositionColor(
                    center + new Vector3(MathF.Cos(a1) * r, MathF.Sin(a1) * r, 0f), c);
                verts[i * 2 + 1] = new VertexPositionColor(
                    center + new Vector3(MathF.Cos(a2) * r, MathF.Sin(a2) * r, 0f), c);
            }
            RenderLineList(device, verts, segments);
        }

        /// <summary>脉冲星射线</summary>
        private void DrawPulsarBeams(GraphicsDevice device, Vector3 center, float radius)
        {
            float beamLength = radius * 4f;
            float beamAngle = _elapsedTime * 2f;
            float dx = MathF.Cos(beamAngle) * beamLength;
            float dy = MathF.Sin(beamAngle) * beamLength;
            var verts = new VertexPositionColor[]
            {
                new VertexPositionColor(center, new Color(150, 200, 255, 180)),
                new VertexPositionColor(center + new Vector3(dx * 0.3f, dy * 0.3f, beamLength), new Color(150, 200, 255, 30)),
                new VertexPositionColor(center, new Color(150, 200, 255, 180)),
                new VertexPositionColor(center + new Vector3(dx * 0.3f, dy * 0.3f, -beamLength), new Color(150, 200, 255, 30)),
            };
            RenderLineList(device, verts, 2);
        }

        /// <summary>LineList渲染辅助</summary>
        private void RenderLineList(GraphicsDevice device, VertexPositionColor[] verts, int count)
        {
            var buf = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Length, BufferUsage.None);
            buf.SetData(verts);
            device.SetVertexBuffer(buf);
            _celestialRenderer.Effect.VertexColorEnabled = true;
            _celestialRenderer.Effect.LightingEnabled = false;
            device.RasterizerState = _rasterState;
            foreach (var pass in _celestialRenderer.Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.LineList, 0, count);
            }
            buf.Dispose();
            _celestialRenderer.Effect.VertexColorEnabled = false;
        }

        /// <summary>世界坐标→屏幕坐标</summary>
        private Vector3? WorldToScreen(Vector3 worldPos)
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            Vector3 projected = viewport.Project(worldPos,
                _cameraController.ProjectionMatrix,
                _cameraController.ViewMatrix,
                Matrix.Identity);
            // MonoGame viewport.Project already returns normalized coordinates
            return projected;
        }

        /// <summary>UI绘制</summary>
        private void DrawUI(GraphicsDevice device)
        {
            var viewport = device.Viewport;
            _spriteBatch.Begin();

            // 主天体名称（左上角）
            string title = $"{GetBodyLabel()} - {_planets.Count} 颗行星";
            DrawTextUI(device, title, 20, 20, Color.White);

            // 悬停行星信息
            if (_hoveredPlanet != null)
            {
                string info = $"{_hoveredPlanet.Name}";
                info += $"\n宜居: {( _hoveredPlanet.IsHabitable ? "是" : "否")}";
                info += $"\n卫星: {_hoveredPlanet.Moons.Count}";
                DrawTextUI(device, info, _hoveredPlanetScreen.X + 15, _hoveredPlanetScreen.Y + 15,
                    new Color(200, 220, 255));
            }

            // 快捷键提示
            string controls = "左键: 旋转 | 右键/中键: 平移 | 滚轮: 缩放 | ESC: 返回星系地图";
            DrawTextUI(device, controls, 20, viewport.Height - 40, new Color(180, 180, 180));

            _spriteBatch.End();
        }

        private void DrawTextUI(GraphicsDevice device, string text, float x, float y, Color color)
        {
            var texture = GetOrCreateTextTexture(text, color);
            if (texture != null)
                _spriteBatch.Draw(texture, new Vector2(x, y), color);
        }

        private Texture2D GetOrCreateTextTexture(string text, Color color)
        {
            string key = text + "_" + color.R + "_" + color.G + "_" + color.B;
            if (_textCache.TryGetValue(key, out Texture2D cached)) return cached;
            var texture = CreateTextTexture(text, color);
            _textCache[key] = texture;
            return texture;
        }

        private Texture2D CreateTextTexture(string text, Color color)
        {
            var device = _graphics.GraphicsDevice;
            using (var font = new System.Drawing.Font("Microsoft YaHei", 16f, System.Drawing.FontStyle.Regular))
            using (var bitmap = new System.Drawing.Bitmap(1, 1))
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                var size = graphics.MeasureString(text, font);
                int width = (int)Math.Ceiling(size.Width) + 4;
                int height = (int)Math.Ceiling(size.Height) + 4;

                using (var bmp = new System.Drawing.Bitmap(width, height))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Transparent);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font2 = new System.Drawing.Font("Microsoft YaHei", 16f))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, color.R, color.G, color.B)))
                        g.DrawString(text, font2, brush, 2, 2);

                    var texture = new Texture2D(device, bmp.Width, bmp.Height);
                    var colorData = new Color[bmp.Width * bmp.Height];
                    for (int y = 0; y < bmp.Height; y++)
                        for (int x = 0; x < bmp.Width; x++)
                        {
                            var c = bmp.GetPixel(x, y);
                            colorData[y * bmp.Width + x] = new Color(c.R, c.G, c.B, c.A);
                        }
                    texture.SetData(colorData);
                    return texture;
                }
            }
        }

        /// <summary>释放资源</summary>
        public void Dispose()
        {
            _celestialRenderer?.Dispose();
            _spriteBatch?.Dispose();
            _whiteTexture?.Dispose();
            _rasterState?.Dispose();
            foreach (var tex in _textCache.Values) tex?.Dispose();
            _textCache.Clear();
        }
    }
}