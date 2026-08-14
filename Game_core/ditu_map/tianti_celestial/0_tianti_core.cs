// tianti 天体核心代码（常量/创建面板/天体场景/生成器/数据）
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Map.Data;
using TrueLanguage.Map.Tiantixiton.Data;
using TrueLanguage.Map.Tiantixiton.Effect;
using TrueLanguage.Map.Hudon;
using TrueLanguage.Core;

namespace TrueLanguage.Map.Tiantixiton
{
    // ==== 创建面板 ====
    /// <summary>
    /// 恒星系创建面板：左下角返回，右下角创建
    /// </summary>
    public class tiantixiton_shengcheng
    {
        private GraphicsDeviceManager _graphics;
        private Game _game;
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;

        private Rectangle _backRect;
        private Rectangle _createRect;
        private bool _backHovered;
        private bool _createHovered;
        private bool _mouseClickHandled;

        // 地图大小滑块
        private Rectangle _sliderRect;       // 滑块轨道
        private Rectangle _sliderHandleRect; // 滑块手柄
        private int _mapSizeRings = 5;       // 地图圈数 (1-182, 约10万地块)
        private bool _sliderDragging;
        private bool _sliderHovered;
        private Rectangle _plusRect;         // 加号按钮
        private Rectangle _minusRect;        // 减号按钮
        private bool _plusHovered;
        private bool _minusHovered;

        public int MapSizeRings => _mapSizeRings;
        public Action OnBack;
        public Action OnCreate;

        public tiantixiton_shengcheng(GraphicsDeviceManager graphics, Game game)
        {
            _graphics = graphics;
            _game = game;
        }

        public void Initialize()
        {
            int btnWidth = 180;
            int btnHeight = 56;
            int btnY = _graphics.PreferredBackBufferHeight - 80;

            _backRect = new Rectangle(40, btnY, btnWidth, btnHeight);
            _createRect = new Rectangle(_graphics.PreferredBackBufferWidth - btnWidth - 40, btnY, btnWidth, btnHeight);

            // 滑块参数
            int sliderWidth = 400;
            int sliderY = 220;
            int sliderX = (_graphics.PreferredBackBufferWidth - sliderWidth) / 2;
            _sliderRect = new Rectangle(sliderX, sliderY, sliderWidth, 6);
            _plusRect = new Rectangle(sliderX + sliderWidth + 10, sliderY - 16, 32, 38);
            _minusRect = new Rectangle(sliderX - 42, sliderY - 16, 32, 38);
            UpdateSliderHandle();

            // 防止场景切换时鼠标仍按下导致误触
            if (Mouse.GetState().LeftButton == ButtonState.Pressed)
                _mouseClickHandled = true;
        }

        private void UpdateSliderHandle()
        {
            float t = (_mapSizeRings - 1f) / 181f; // 1-182 范围
            int handleX = _sliderRect.X + (int)(t * (_sliderRect.Width - 12));
            _sliderHandleRect = new Rectangle(handleX, _sliderRect.Y - 8, 12, 22);
        }

        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixelTexture = new Texture2D(device, 1, 1);
            _pixelTexture.SetData(new Color[] { Color.White });
        }

        public void Update(GameTime gameTime)
        {
            var ms = Mouse.GetState();

            _backHovered = IsPointInRect(ms.X, ms.Y, _backRect);
            _createHovered = IsPointInRect(ms.X, ms.Y, _createRect);
            _plusHovered = IsPointInRect(ms.X, ms.Y, _plusRect);
            _minusHovered = IsPointInRect(ms.X, ms.Y, _minusRect);

            // 滑块交互
            _sliderHovered = IsPointInRect(ms.X, ms.Y, _sliderHandleRect);
            if (ms.LeftButton == ButtonState.Pressed && !_mouseClickHandled)
            {
                _mouseClickHandled = true;
                if (_sliderHovered)
                {
                    _sliderDragging = true;
                }
                else if (_backHovered)
                    OnBack?.Invoke();
                else if (_createHovered)
                    OnCreate?.Invoke();
                else if (_plusHovered)
                    _mapSizeRings = Math.Min(182, _mapSizeRings + 1);
                else if (_minusHovered)
                    _mapSizeRings = Math.Max(1, _mapSizeRings - 1);
            }
            if (_sliderDragging)
            {
                float t = (float)(ms.X - _sliderRect.X) / _sliderRect.Width;
                _mapSizeRings = (int)Math.Clamp(1 + t * 181, 1, 182);
                UpdateSliderHandle();
            }
            if (ms.LeftButton == ButtonState.Released)
            {
                _mouseClickHandled = false;
                _sliderDragging = false;
            }

            // 始终更新滑块手柄位置（确保与当前值同步）
            UpdateSliderHandle();
        }

        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(new Color(12, 12, 28, 255));
            _spriteBatch.Begin();

            // 标题
            DrawText("创建恒星系", new Vector2(_graphics.PreferredBackBufferWidth / 2f, 120), 48, true);

            // 星系大小设置
            int totalHexes = 1 + 3 * _mapSizeRings * (_mapSizeRings + 1);
            DrawText($"星系半径: {_mapSizeRings} 圈  |  地块数: {totalHexes}", new Vector2(_graphics.PreferredBackBufferWidth / 2f, 180), 22, true, new Color(180, 200, 255));

            // 滑块轨道
            _spriteBatch.Draw(_pixelTexture, _sliderRect, new Color(40, 50, 80, 200));

            // 滑块已填充部分
            float t = (_mapSizeRings - 1f) / 181f;
            int filledWidth = (int)(_sliderRect.Width * t);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(_sliderRect.X, _sliderRect.Y, filledWidth, _sliderRect.Height), new Color(80, 120, 200, 220));

            // 滑块手柄
            Color handleColor = _sliderHovered ? new Color(120, 180, 255) : new Color(80, 140, 220);
            _spriteBatch.Draw(_pixelTexture, _sliderHandleRect, handleColor);

            // +/- 按钮
            DrawSmallButton(_plusRect, "+", _plusHovered);
            DrawSmallButton(_minusRect, "-", _minusHovered);

            // 返回按钮
            DrawButton(_backRect, "返回", _backHovered, true);
            // 创建按钮
            DrawButton(_createRect, "创建", _createHovered, false);

            _spriteBatch.End();
        }

        private void DrawButton(Rectangle rect, string label, bool hovered, bool isBack)
        {
            Color bgColor, borderColor, textColor;

            if (isBack)
            {
                bgColor = hovered ? new Color(80, 40, 40, 200) : new Color(50, 25, 25, 180);
                borderColor = hovered ? new Color(200, 80, 80) : new Color(120, 50, 50);
                textColor = hovered ? Color.White : new Color(220, 120, 120);
            }
            else
            {
                bgColor = hovered ? new Color(50, 50, 120, 220) : new Color(30, 30, 80, 180);
                borderColor = hovered ? new Color(100, 140, 255) : new Color(60, 80, 160);
                textColor = hovered ? Color.White : new Color(180, 200, 255);
            }

            _spriteBatch.Draw(_pixelTexture, rect, bgColor);

            int t = 2;
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, rect.Width, t), borderColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y + rect.Height - t, rect.Width, t), borderColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, t, rect.Height), borderColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X + rect.Width - t, rect.Y, t, rect.Height), borderColor);

            DrawText(label, new Vector2(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f), 24, true, textColor);
        }

        private void DrawSmallButton(Rectangle rect, string label, bool hovered)
        {
            Color bgColor = hovered ? new Color(50, 50, 120, 220) : new Color(30, 30, 80, 180);
            Color borderColor = hovered ? new Color(100, 140, 255) : new Color(60, 80, 160);
            _spriteBatch.Draw(_pixelTexture, rect, bgColor);
            int t = 2;
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, rect.Width, t), borderColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y + rect.Height - t, rect.Width, t), borderColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, t, rect.Height), borderColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X + rect.Width - t, rect.Y, t, rect.Height), borderColor);
            DrawText(label, new Vector2(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f), 24, true, hovered ? Color.White : new Color(180, 200, 255));
        }

        private bool IsPointInRect(int x, int y, Rectangle rect)
        {
            return x >= rect.X && x <= rect.X + rect.Width &&
                   y >= rect.Y && y <= rect.Y + rect.Height;
        }

        private Texture2D _textCache;
        private string _textCacheKey = "";

        private void DrawText(string text, Vector2 position, int fontSize, bool centered, Color? color = null)
        {
            Color textColor = color ?? Color.White;
            string cacheKey = text + fontSize + color + centered;
            if (_textCache != null && cacheKey == _textCacheKey)
            {
                Vector2 origin = centered ? new Vector2(_textCache.Width / 2f, _textCache.Height / 2f) : Vector2.Zero;
                _spriteBatch.Draw(_textCache, position, null, textColor, 0f, origin, 1f, SpriteEffects.None, 0f);
                return;
            }
            _textCache = CreateTextTexture(text, fontSize, color ?? Color.White, centered);
            _textCacheKey = cacheKey;
            Vector2 org = centered ? new Vector2(_textCache.Width / 2f, _textCache.Height / 2f) : Vector2.Zero;
            _spriteBatch.Draw(_textCache, position, null, textColor, 0f, org, 1f, SpriteEffects.None, 0f);
        }

        private Texture2D CreateTextTexture(string text, int fontSize, Color fontColor, bool centered)
        {
            using (var bitmap = new System.Drawing.Bitmap(1, 1))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                {
                    var font = new System.Drawing.Font("Microsoft YaHei", fontSize, System.Drawing.FontStyle.Regular);
                    var size = graphics.MeasureString(text, font);
                    int width = (int)Math.Ceiling(size.Width);
                    int height = (int)Math.Ceiling(size.Height);
                    font.Dispose();
                    bitmap.Dispose();

                    var bmp = new System.Drawing.Bitmap(Math.Max(width, 1), Math.Max(height, 1));
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.Clear(System.Drawing.Color.Transparent);
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        var font2 = new System.Drawing.Font("Microsoft YaHei", fontSize, System.Drawing.FontStyle.Regular);
                        var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, fontColor.R, fontColor.G, fontColor.B));
                        if (centered)
                        {
                            var format = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center, LineAlignment = System.Drawing.StringAlignment.Center };
                            g.DrawString(text, font2, brush, new System.Drawing.RectangleF(0, 0, width, height), format);
                            format.Dispose();
                        }
                        else
                        {
                            g.DrawString(text, font2, brush, 0, 0);
                        }
                        font2.Dispose();
                        brush.Dispose();
                    }

                    var texture = new Texture2D(_game.GraphicsDevice, bmp.Width, bmp.Height);
                    var colorData = new Color[bmp.Width * bmp.Height];
                    for (int y = 0; y < bmp.Height; y++)
                        for (int x = 0; x < bmp.Width; x++)
                        {
                            var c = bmp.GetPixel(x, y);
                            colorData[y * bmp.Width + x] = new Microsoft.Xna.Framework.Color(c.R, c.G, c.B, c.A);
                        }
                    bmp.Dispose();
                    texture.SetData(colorData);
                    return texture;
                }
            }
        }

        public void Dispose()
        {
            _spriteBatch?.Dispose();
            _pixelTexture?.Dispose();
            _textCache?.Dispose();
        }
    }

    // ==== 天体场景 ====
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

        // 互动（相机控制 + 行星悬停检测）
        private TiantixitonInteraction _interaction;

        // 天体数据
        private readonly CelestialBodyType _mainBodyType;
        private readonly List<CelestialPlanet> _planets = new List<CelestialPlanet>();

        // 时间系统引用（行星/卫星运动的时间依据，暂停时停止运动）
        private readonly TimeSystem _timeSystem;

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
        /// <param name="graphics">图形设备管理器</param>
        /// <param name="timeSystem">时间系统（驱动行星/卫星运动，暂停即停）</param>
        public CelestialSystemScene(GraphicsDeviceManager graphics, CelestialBodyType mainBody, TimeSystem timeSystem)
        {
            _graphics = graphics;
            _mainBodyType = mainBody;
            _timeSystem = timeSystem;
            _interaction = new TiantixitonInteraction(graphics);
            // 天体系统默认较近的相机距离
            _interaction.Initialize(300f, 0.3f);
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
            // 相机输入（互动层）
            _interaction.UpdateInput(gameTime);

            // 更新行星位置（基于时间系统的累计毫秒，暂停时时间系统不推进 → 行星停止）
            // 1 天 = 24 * 3600000 毫秒，将累计毫秒换算为「天」后除以轨道周期得到圈数
            long totalMs = _timeSystem.TotalMilliseconds;
            double totalDays = totalMs / (24.0 * 3600000.0);
            foreach (var planet in _planets)
            {
                float angle = planet.StartAngle;
                if (planet.OrbitPeriodDays > 0f)
                    angle += (float)(totalDays / planet.OrbitPeriodDays) * MathHelper.TwoPi;
                planet.OrbitAngle = angle;
                float orbitWorld = planet.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                planet.Position = new Vector3(
                    MathF.Cos(angle) * orbitWorld,
                    0f,
                    MathF.Sin(angle) * orbitWorld
                );

                // 卫星
                foreach (var moon in planet.Moons)
                {
                    float moonAngle = moon.StartAngle;
                    if (moon.OrbitPeriodDays > 0f)
                        moonAngle += (float)(totalDays / moon.OrbitPeriodDays) * MathHelper.TwoPi;
                    moon.OrbitAngle = moonAngle;
                    float moonWorld = moon.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                    moon.Position = planet.Position + new Vector3(
                        MathF.Cos(moonAngle) * moonWorld,
                        0f,
                        MathF.Sin(moonAngle) * moonWorld
                    );
                }
            }

            // LOD 缩放
            _celestialRenderer.CurrentScale = CelestialConstants.GetScaleLevel(_interaction.CameraDistance);

            // 行星悬停检测（互动层）
            _hoveredPlanet = null;
            if (_interaction.UpdateHoverPlanet(_planets, _celestialRenderer.CurrentScale, out var hoveredPlanet, out var hoveredPlanetScreen))
            {
                _hoveredPlanet = hoveredPlanet;
                _hoveredPlanetScreen = hoveredPlanetScreen;
            }

            // ESC 返回
            if (TiantixitonInteraction.IsEscapePressed())
            {
                OnBack?.Invoke();
                return;
            }

            // 相机矩阵已由互动层 UpdateInput 内部更新
        }

        /// <summary>绘制</summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(6, 10, 24), 1.0f, 0);
            device.RasterizerState = _rasterState;

            _celestialRenderer.Effect.View = _interaction.ViewMatrix;
            _celestialRenderer.Effect.Projection = _interaction.ProjectionMatrix;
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
            // 用时间系统累计时间驱动吸积盘旋转动画（暂停时时间不推进 → 动画停止）
            float animTime = (float)(_timeSystem.TotalMilliseconds / 1000.0);
            for (int i = 0; i < segments; i++)
            {
                float t = (float)i / segments;
                float a1 = (float)i / segments * MathF.PI * 2f + animTime * 0.5f;
                float a2 = (float)(i + 1) / segments * MathF.PI * 2f + animTime * 0.5f;
                float r = innerR + (outerR - innerR) * t;
                Color c = new Color(
                    (byte)(200 + 55 * MathF.Sin(t * MathF.PI * 4f + animTime)),
                    (byte)(80 + 70 * MathF.Sin(t * MathF.PI * 4f + animTime)),
                    (byte)(20 + 30 * MathF.Sin(t * MathF.PI * 4f + animTime)),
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
                    center + new Vector3(MathF.Cos(a1) * r, 0f, MathF.Sin(a1) * r), c);
                verts[i * 2 + 1] = new VertexPositionColor(
                    center + new Vector3(MathF.Cos(a2) * r, 0f, MathF.Sin(a2) * r), c);
            }
            RenderLineList(device, verts, segments);
        }

        /// <summary>脉冲星射线</summary>
        private void DrawPulsarBeams(GraphicsDevice device, Vector3 center, float radius)
        {
            float beamLength = radius * 4f;
            // 用时间系统累计时间驱动脉冲星射线旋转（暂停即停）
            float beamAngle = (float)(_timeSystem.TotalMilliseconds / 1000.0) * 2f;
            float dx = MathF.Cos(beamAngle) * beamLength;
            float dz = MathF.Sin(beamAngle) * beamLength;
            var verts = new VertexPositionColor[]
            {
                new VertexPositionColor(center, new Color(150, 200, 255, 180)),
                new VertexPositionColor(center + new Vector3(dx * 0.3f, 0f, dz * 0.3f), new Color(150, 200, 255, 30)),
                new VertexPositionColor(center, new Color(150, 200, 255, 180)),
                new VertexPositionColor(center + new Vector3(dx * 0.3f, 0f, -dz * 0.3f), new Color(150, 200, 255, 30)),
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

namespace TrueLanguage.Map.Tiantixiton.Data
{
    // ==== 天体常量 ====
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

        // ===== 公转速度机制（统一语义：速度 = 度/天，周期 = 360 / 速度 天） =====
        /// <summary>第一轨道公转速度（度/天），使最内围公转周期 = 360/4 = 90 天</summary>
        public const float FirstOrbitSpeed = 4f;
        /// <summary>每往下一轨道，公转速度衰减 20%（0.8 倍）</summary>
        public const float OrbitSpeedDecay = 0.8f;
        /// <summary>一年总天数（360 = 12月 × 30天），用于速度与周期换算</summary>
        public const float DaysPerYear_Orbit = 360f;
        /// <summary>
        /// 获取第 index 轨道的公转速度（度/天）
        /// 第一轨道 90，第二 90*0.8，第三 90*0.8*0.8，依此类推
        /// </summary>
        public static float GetOrbitSpeed(int index)
        {
            return FirstOrbitSpeed * MathF.Pow(OrbitSpeedDecay, index);
        }
        /// <summary>
        /// 获取第 index 轨道的公转周期（天）
        /// 周期 = 360 / 速度，轨道越靠外速度越慢、周期越长，防止天体飞离或被吸入
        /// </summary>
        public static float GetPlanetPeriodDays(int index)
        {
            float speed = GetOrbitSpeed(index);
            return speed > 0f ? DaysPerYear_Orbit / speed : float.PositiveInfinity;
        }
        /// <summary>
        /// 获取第 index 轨道卫星的公转周期（天）
        /// 卫星同样遵循减速机制（基准速度取第一轨道行星速度）
        /// </summary>
        public static float GetMoonPeriodDays(int index)
        {
            // 卫星基准速度 = 90 * 6 视作高频快速公转，仍按衰减
            float speed = FirstOrbitSpeed * 6f * MathF.Pow(OrbitSpeedDecay, index);
            return speed > 0f ? DaysPerYear_Orbit / speed : float.PositiveInfinity;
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

    // ==== 天体数据 ====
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

    // ==== 天体生成 ====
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
