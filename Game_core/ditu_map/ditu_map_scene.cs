// ditu_map 地图场景
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Map.Data;
using TrueLanguage.Map.Effects;
using TrueLanguage.Map.Hudon;
using TrueLanguage.Map.Tiantixiton;

namespace TrueLanguage.Map
{
    /// <summary>
    /// 星系地图场景
    /// 负责相机控制、鼠标交互、六边形地图渲染
    /// </summary>
    public class GalaxyMapScene : IDisposable
    {
        private readonly GraphicsDeviceManager _graphics;
        private readonly int _rings = 5;   // 星系默认 5 圈
        private readonly float _hexSize = 4f;

        // ===== 数据层 =====
        private HexGridManager _hexGridManager;
        public Dictionary<(int, int), HexData> HexGrid => _hexGridManager?.HexGrid;

        // ===== 渲染层 =====
        private HexRenderer _hexRenderer;
        private CelestialRenderer _celestialRenderer;
        private TrueLanguage.Map.Tiantixiton.Effect.BlackHoleRenderer _blackHoleRenderer;   // 黑洞三吸积盘渲染（星系里的随机天体核心）
        private StarfieldSkybox _skybox;   // 程序生成星空天空盒（恒星点 + 星座连线）
        private BasicEffect _effect;
        private RasterizerState _rasterState;
        private DepthStencilState _depthState;

        // ===== 相机控制器 =====
        private GalaxyCameraController _cameraController;

        // ===== 悬停/点击 =====
        private HexData _hoveredHex;
        private CelestialBodyType? _hoveredBody;
        private PlanetData _hoveredHexData;
        private bool _pendingSingleClick;
        private HexData _pendingSingleClickHex;
        private float _pendingClickTimer;
        private double _lastClickTime;
        private Vector2 _lastClickPos = new Vector2(-1000, -1000);

        // ===== 场景切换防抖 =====
        private float _sceneEnterCooldown = 0.5f; // 进入场景后 0.5 秒内不响应点击

        // ===== UI 渲染 =====
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;
        private Dictionary<string, Texture2D> _textCache = new Dictionary<string, Texture2D>();
        private string _textCacheKey;

        // ===== 顶部按钮栏（与天体系统一致：民事/军事切换 + 各事务占位） =====
        private Microsoft.Xna.Framework.Rectangle[] _topButtonRects;
        private bool[] _topButtonHovered;
        private bool _topButtonClickHandled;

        // 按钮标签（仅保留第0个切换按钮：民事/军事地图）
        private static readonly string[] TopButtonLabels =
        {
            "民事地图",   // 0: 切换按钮（显示当前模式）
        };

        // ===== 回调 =====
        public Action OnBack;
        public Action<HexData> OnEnterCelestialSystem;
        public Action OnQuickEnterCelestial;   // M 键：快速切换回最后选择的星系（天体系统）
        public HexData LastEnteredHex;         // 记录最后进入的星系（M 键切换用）

        // M 键去抖
        private bool _mKeyWasDown;
        private float _mKeyCooldown = 0.1f;   // 返回本场景后短暂不响应 M 键（防止"闪一下"）

        // ===== 地块模式切换（左下角按钮） =====
        private bool _isLinkMode;          // false=六边形模式（默认），true=巨型天体连线模式
        private Microsoft.Xna.Framework.Rectangle _modeBtnRect;
        private bool _modeBtnHovered;
        private bool _modeBtnClickHandled;

        /// <summary>
        /// 构造函数
        /// </summary>
        public GalaxyMapScene(GraphicsDeviceManager graphics, int rings = 10, Action onBack = null, Action<HexData> onEnterCelestialSystem = null)
        {
            _graphics = graphics;
            _rings = Math.Max(1, Math.Min(rings, 182));
            OnBack = onBack;
            OnEnterCelestialSystem = onEnterCelestialSystem;
            _cameraController = new GalaxyCameraController(graphics);
        }

        /// <summary>
        /// 初始化（设置相机初始参数）
        /// </summary>
        public void Initialize()
        {
            _cameraController.Initialize(_rings, _hexSize);
            _cameraController.ResetDragState();
            _sceneEnterCooldown = 0.5f;
            LayoutTopButtons(_graphics.PreferredBackBufferWidth);
        }

        /// <summary>
        /// 顶部按钮栏布局：屏幕正上方从左到右排开（与天体系统一致）
        /// </summary>
        private void LayoutTopButtons(int screenWidth)
        {
            int count = TopButtonLabels.Length;
            int btnW = 160;
            int btnH = 36;
            int spacing = 10;
            int totalW = count * btnW + (count - 1) * spacing;
            int startX = Math.Max(10, (screenWidth - totalW) / 2);
            int y = 12;

            _topButtonRects = new Microsoft.Xna.Framework.Rectangle[count];
            _topButtonHovered = new bool[count];
            for (int i = 0; i < count; i++)
            {
                _topButtonRects[i] = new Microsoft.Xna.Framework.Rectangle(startX + i * (btnW + spacing), y, btnW, btnH);
            }

            // 左下角模式切换按钮（六边形 / 巨型天体连线）
            _modeBtnRect = new Microsoft.Xna.Framework.Rectangle(20,
                _graphics.PreferredBackBufferHeight - 70, 200, 46);
        }

        /// <summary>
        /// 顶部按钮：悬停检测 + 点击处理（第0个为民事/军事地图切换，状态与天体系统共享）
        /// </summary>
        private void UpdateTopButtons()
        {
            if (_topButtonRects == null) return;
            var ms = Mouse.GetState();

            for (int i = 0; i < _topButtonRects.Length; i++)
                _topButtonHovered[i] = _topButtonRects[i].Contains(ms.X, ms.Y);

            if (ms.LeftButton == ButtonState.Released)
                _topButtonClickHandled = false;

            if (ms.LeftButton == ButtonState.Pressed && !_topButtonClickHandled)
            {
                for (int i = 0; i < _topButtonRects.Length; i++)
                {
                    if (_topButtonRects[i].Contains(ms.X, ms.Y))
                    {
                        _topButtonClickHandled = true;
                        if (i == 0)
                        {
                            // 切换民事/军事地图（静态共享状态，与天体系统同步）
                            CelestialSystemScene.IsCivilianMap = !CelestialSystemScene.IsCivilianMap;
                        }
                        break;
                    }
                }
            }

            // 左下角模式切换按钮（六边形 / 巨型天体连线）
            _modeBtnHovered = _modeBtnRect.Contains(ms.X, ms.Y);
            if (ms.LeftButton == ButtonState.Released)
                _modeBtnClickHandled = false;
            if (ms.LeftButton == ButtonState.Pressed && !_modeBtnClickHandled && _modeBtnHovered)
            {
                _modeBtnClickHandled = true;
                _isLinkMode = !_isLinkMode;   // 切换模式
            }
        }

        /// <summary>绘制顶部按钮栏（橙色风格，与主菜单/天体系统一致）</summary>
        private void DrawTopButtons(GraphicsDevice device)
        {
            if (_topButtonRects == null) return;
            for (int i = 0; i < _topButtonRects.Length; i++)
            {
                Microsoft.Xna.Framework.Rectangle rect = _topButtonRects[i];
                bool hover = _topButtonHovered[i];

                string label = TopButtonLabels[i];
                if (i == 0)
                    label = CelestialSystemScene.IsCivilianMap ? "民事地图" : "军事地图";

                Microsoft.Xna.Framework.Color bg = hover ? Microsoft.Xna.Framework.Color.Orange : Microsoft.Xna.Framework.Color.Black;
                Microsoft.Xna.Framework.Color fg = hover ? Microsoft.Xna.Framework.Color.Black : Microsoft.Xna.Framework.Color.Orange;

                _spriteBatch.Draw(_pixelTexture, rect, bg);
                // 橙色边框
                _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X, rect.Y, rect.Width, 2), Microsoft.Xna.Framework.Color.Orange);
                _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X, rect.Y + rect.Height - 2, rect.Width, 2), Microsoft.Xna.Framework.Color.Orange);
                _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X, rect.Y, 2, rect.Height), Microsoft.Xna.Framework.Color.Orange);
                _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X + rect.Width - 2, rect.Y, 2, rect.Height), Microsoft.Xna.Framework.Color.Orange);

                // 文字居中（用纹理实际尺寸）
                // 注意：Draw 用白色着色，让纹理本色（橙色文字）完整显示；
                // 若用 fg 着色会"橙×橙"导致颜色偏红
                var labelTex = GetOrCreateTextTexture(label, fg);
                if (labelTex != null)
                {
                    float tx = rect.X + (rect.Width - labelTex.Width) / 2f;
                    float ty = rect.Y + (rect.Height - labelTex.Height) / 2f;
                    _spriteBatch.Draw(labelTex, new Vector2(tx, ty), Microsoft.Xna.Framework.Color.White);
                }
            }
        }

        /// <summary>
        /// 太阳系标注：中心 hex (0,0) 画金色双环（3D）+ 屏幕文字"太阳系"（醒目可寻）
        /// </summary>
        private void DrawHomeSystemMarker(GraphicsDevice device)
        {
            if (_hexGridManager == null || !_hexGridManager.HexGrid.TryGetValue((0, 0), out var homeHex))
                return;
            Vector3 center = homeHex.Center;

            // 金色双环（3D 线条）
            RenderGoldRing(device, center, _hexSize * 2.2f);
            RenderGoldRing(device, center, _hexSize * 3.0f);

            // 屏幕文字标签（始终朝向相机可见）
            var viewport = device.Viewport;
            Vector3 screen = viewport.Project(center + new Vector3(0f, _hexSize * 3.5f, 0f),
                _cameraController.ProjectionMatrix, _cameraController.ViewMatrix, Microsoft.Xna.Framework.Matrix.Identity);
            if (screen.Z > 0f && screen.Z < 1f)
            {
                _spriteBatch.Begin();
                var label = GetOrCreateTextTexture("★ 太阳系（母星）", Microsoft.Xna.Framework.Color.Gold);
                if (label != null)
                    _spriteBatch.Draw(label, new Vector2(screen.X - label.Width / 4f, screen.Y - label.Height / 4f),
                        new Microsoft.Xna.Framework.Rectangle(0, 0, label.Width / 2, label.Height / 2),
                        Microsoft.Xna.Framework.Color.White);
                _spriteBatch.End();
            }
        }

        // 预建的单位金色圆环（太阳系标注用，避免每帧创建 VertexBuffer）
        private VertexBuffer _goldRingBuffer;
        private int _goldRingSegments;

        /// <summary>构建单位金色圆环（半径1，在 LoadContent 调用一次）</summary>
        private void BuildGoldRing(GraphicsDevice device)
        {
            int segments = 40;
            _goldRingSegments = segments;
            var verts = new VertexPositionColor[segments * 2];
            var gold = new Microsoft.Xna.Framework.Color(255, 215, 0, 220);
            for (int i = 0; i < segments; i++)
            {
                float a1 = i * MathF.PI * 2f / segments;
                float a2 = (i + 1) * MathF.PI * 2f / segments;
                verts[i * 2] = new VertexPositionColor(new Vector3(MathF.Cos(a1), 0f, MathF.Sin(a1)), gold);
                verts[i * 2 + 1] = new VertexPositionColor(new Vector3(MathF.Cos(a2), 0f, MathF.Sin(a2)), gold);
            }
            _goldRingBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Length, BufferUsage.None);
            _goldRingBuffer.SetData(verts);
        }

        /// <summary>画金色圆环（3D 线条，用预建 buffer + world 平移）</summary>
        private void RenderGoldRing(GraphicsDevice device, Vector3 center, float radius)
        {
            if (_goldRingBuffer == null) return;
            _effect.World = Microsoft.Xna.Framework.Matrix.CreateScale(radius) *
                            Microsoft.Xna.Framework.Matrix.CreateTranslation(center + new Vector3(0f, 0.15f, 0f));
            _effect.VertexColorEnabled = true;
            device.SetVertexBuffer(_goldRingBuffer);
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.LineList, 0, _goldRingSegments);
            }
        }

        /// <summary>
        /// 天体连线模式（群星式星图网络）：**每个有天体的地块**连接**紧邻 6 格**中的天体系统地块
        /// （六边形轴向 6 个紧邻，step=1，规则蜂巢网，无跨格长线）。
        /// 所有类型天体都参与：恒星/黑洞/致密星/岩质行星（蓝色地球）互相连通。
        /// 点击仍可进入地块。线宽 0.5 SAU，白色宽线（实心四边形）。
        /// </summary>
        private void DrawLinkMode(GraphicsDevice device)
        {
            if (_hexGridManager == null) return;

            // 收集所有有天体系统的地块（兜底后每个地块都有天体）
            var bodies = new System.Collections.Generic.List<HexData>();
            foreach (var kvp in _hexGridManager.HexGrid)
            {
                var hex = kvp.Value;
                if (hex.Bodies.Count > 0)
                    bodies.Add(hex);
            }
            if (bodies.Count < 2) return;

            // 六边形轴向 6 个紧邻方向（step=1）
            var dirs = new (int q, int r)[]
            {
                (1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1),
            };

            var verts = new System.Collections.Generic.List<VertexPositionColor>();
            var lineColor = Microsoft.Xna.Framework.Color.White;
            float halfWidth = _hexSize * 2f / 3f * 0.25f;   // 0.5 SAU 半宽

            var connected = new System.Collections.Generic.HashSet<(int, int, int, int)>();

            // 每个天体只连紧邻 6 格（有主天体的地块），规则蜂巢网
            foreach (var a in bodies)
            {
                foreach (var (dq, dr) in dirs)
                {
                    if (!_hexGridManager.HexGrid.TryGetValue((a.Q + dq, a.R + dr), out var neighbor)
                        || neighbor.Bodies.Count == 0)
                        continue;

                    // 去重：无向边只画一次
                    var key = (a.Q < neighbor.Q || (a.Q == neighbor.Q && a.R <= neighbor.R))
                        ? (a.Q, a.R, neighbor.Q, neighbor.R)
                        : (neighbor.Q, neighbor.R, a.Q, a.R);
                    if (!connected.Add(key)) continue;

                    AddLinkLine(verts, a.Center, neighbor.Center, halfWidth, lineColor);
                }
            }

            if (verts.Count == 0) return;
            var buf = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            buf.SetData(verts.ToArray());
            _effect.World = Microsoft.Xna.Framework.Matrix.Identity;
            _effect.VertexColorEnabled = true;
            // 强制不剔除（实心四边形所有面都显示）
            device.RasterizerState = RasterizerState.CullNone;
            device.SetVertexBuffer(buf);
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, verts.Count / 3);
            }
            buf.Dispose();
        }

        /// <summary>添加一条宽线（矩形条，2 三角形）到连线顶点列表</summary>
        private static void AddLinkLine(System.Collections.Generic.List<VertexPositionColor> verts,
            Vector3 a, Vector3 b, float halfWidth, Microsoft.Xna.Framework.Color color)
        {
            Vector3 dir = b - a;
            float len = dir.Length();
            if (len < 0.001f) return;
            dir /= len;
            Vector3 normal = Vector3.Normalize(Vector3.Cross(dir, Vector3.Up));
            Vector3 off = normal * halfWidth;
            Vector3 p0 = a - off, p1 = a + off, p2 = b + off, p3 = b - off;
            verts.Add(new VertexPositionColor(p0, color));
            verts.Add(new VertexPositionColor(p1, color));
            verts.Add(new VertexPositionColor(p2, color));
            verts.Add(new VertexPositionColor(p0, color));
            verts.Add(new VertexPositionColor(p2, color));
            verts.Add(new VertexPositionColor(p3, color));
        }

        /// <summary>左下角模式切换按钮（六边形 / 巨型天体连线）</summary>
        private void DrawModeButton(GraphicsDevice device)
        {
            var rect = _modeBtnRect;
            bool hover = _modeBtnHovered;            Microsoft.Xna.Framework.Color bg = _isLinkMode ? (hover ? Microsoft.Xna.Framework.Color.Orange : new Microsoft.Xna.Framework.Color(120, 80, 20))
                                   : (hover ? Microsoft.Xna.Framework.Color.Orange : Microsoft.Xna.Framework.Color.Black);
            Microsoft.Xna.Framework.Color fg = _isLinkMode ? (hover ? Microsoft.Xna.Framework.Color.Black : Microsoft.Xna.Framework.Color.Gold)
                                   : (hover ? Microsoft.Xna.Framework.Color.Black : Microsoft.Xna.Framework.Color.Orange);

            _spriteBatch.Draw(_pixelTexture, rect, bg);
            _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X, rect.Y, rect.Width, 2), Microsoft.Xna.Framework.Color.Orange);
            _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X, rect.Y + rect.Height - 2, rect.Width, 2), Microsoft.Xna.Framework.Color.Orange);
            _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X, rect.Y, 2, rect.Height), Microsoft.Xna.Framework.Color.Orange);
            _spriteBatch.Draw(_pixelTexture, new Microsoft.Xna.Framework.Rectangle(rect.X + rect.Width - 2, rect.Y, 2, rect.Height), Microsoft.Xna.Framework.Color.Orange);

            string label = _isLinkMode ? "巨型天体连线模式" : "六边形模式";
            var labelTex = GetOrCreateTextTexture(label, fg);
            if (labelTex != null)
            {
                float tx = rect.X + (rect.Width - labelTex.Width / 2f) / 2f;
                float ty = rect.Y + (rect.Height - labelTex.Height / 2f) / 2f;
                _spriteBatch.Draw(labelTex,
                    new Microsoft.Xna.Framework.Rectangle((int)tx, (int)ty, labelTex.Width / 2, labelTex.Height / 2), Microsoft.Xna.Framework.Color.White);
            }
        }

        /// <summary>
        /// 加载内容（创建渲染资源并生成地图）
        /// </summary>
        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixelTexture = new Texture2D(device, 1, 1);
            _pixelTexture.SetData(new[] { Microsoft.Xna.Framework.Color.White });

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
                FillMode = Microsoft.Xna.Framework.Graphics.FillMode.Solid,
            };
            // 启用深度缓冲，实现天体球体正确的前后遮挡
            _depthState = new DepthStencilState { DepthBufferEnable = true, DepthBufferWriteEnable = true };

            // 数据层：生成地图
            _hexGridManager = new HexGridManager(_rings);
            _hexGridManager.BuildHexGrid();
            _hexGridManager.GenerateCelestialBodies();

            // 渲染层：构建资源
            _hexRenderer = new HexRenderer(_hexSize);
            _celestialRenderer = new CelestialRenderer(_hexSize, _hexGridManager.MapMaxExtent);

            _hexRenderer.BuildHexLineBuffer(device, _hexGridManager.HexGrid);
            _hexRenderer.BuildHoverHexBuffer(device);
            _hexRenderer.BuildFocusRing(device);

            _celestialRenderer.BuildSphereMesh(device);
            _celestialRenderer.BuildTexturedSphere(device);   // 柏林噪声恒星表面纹理球
            _celestialRenderer.BuildSolarRing(device);
            _celestialRenderer.BuildGlowRing(device);
            _celestialRenderer.BuildCompactRing(device);
            _celestialRenderer.BuildBlackHoleRing(device);
            _celestialRenderer.BuildBeamLines(device);

            // 黑洞渲染器（三吸积盘）
            _blackHoleRenderer = new TrueLanguage.Map.Tiantixiton.Effect.BlackHoleRenderer();
            // 星系地图规范：吸积盘 1–0.4 SAU，事件视界 0.6 SAU
            _blackHoleRenderer.DiskInnerRatio = 0.4f;
            _blackHoleRenderer.EventHorizonRatio = 0.6f;
            _blackHoleRenderer.Build(device);

            // 程序生成星空天空盒（恒星点 + 星座连线，无需贴图）
            _skybox = new StarfieldSkybox();
            _skybox.Build(device, 20260821);

            // 太阳系标注金环（预建，避免每帧创建 buffer）
            BuildGoldRing(device);

            _cameraController.UpdateCameraMatrices();

            // 重置场景切换防抖计时器
            _cameraController.ResetDragState();
            _sceneEnterCooldown = 0.5f;
        }

        /// <summary>
        /// 处理单击（记录待判定单击）
        /// </summary>
        public void HandleClick(int x, int y)
        {
            _pendingSingleClick = true;
            _pendingSingleClickHex = _cameraController.GetHexAtScreenPosition(x, y, _hexGridManager);
            _pendingClickTimer = 0f;
            _lastClickTime = DateTime.UtcNow.TimeOfDay.TotalMilliseconds;
            _lastClickPos = new Vector2(x, y);
        }

        /// <summary>
        /// 单击延迟判定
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
                    LastEnteredHex = _pendingSingleClickHex;   // 记录最后选择的星系（M 键快速切换用）
                    OnEnterCelestialSystem?.Invoke(_pendingSingleClickHex);
                }
                _pendingSingleClickHex = null;
            }
        }

        /// <summary>
        /// 更新（输入处理、相机、悬停、单击延迟判定）
        /// </summary>
        public void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            // 场景切换防抖：进入后短时间内不响应点击
            if (_sceneEnterCooldown > 0f)
            {
                _sceneEnterCooldown -= dt;
            }

            // 顶部按钮栏（民事/军事切换 + 事务占位）
            UpdateTopButtons();

            // 相机控制器处理输入（滚轮缩放、左键旋转、右键/中键平移）
            bool clicked = _cameraController.UpdateInput(gameTime, out int clickX, out int clickY);
            if (clicked && _sceneEnterCooldown <= 0f)
            {
                HandleClick(clickX, clickY);
            }

            // 悬停检测
            if (!_cameraController.IsDragging)
            {
                var mouse = Mouse.GetState();
                _cameraController.UpdateHover(mouse.X, mouse.Y, _hexGridManager, out _hoveredHex, out _hoveredBody, out _hoveredHexData);
            }

            // 单击延迟判定
            HandlePendingClick(dt);

            // ESC 键返回
            if (GalaxyCameraController.IsEscapePressed())
            {
                OnBack?.Invoke();
                return;
            }

            // M 键：快速切换到最后选择的星系（天体系统）
            // 冷却：从天体系统返回后短暂不响应，避免按住 M 时立刻又切过去（"闪一下"）
            if (_mKeyCooldown > 0f)
                _mKeyCooldown -= dt;
            bool mDown = Keyboard.GetState().IsKeyDown(Keys.M);
            if (mDown && !_mKeyWasDown && _mKeyCooldown <= 0f)
            {
                if (LastEnteredHex != null)
                    OnQuickEnterCelestial?.Invoke();
            }
            _mKeyWasDown = mDown;

            _cameraController.UpdateCameraMatrices();
        }

        /// <summary>
        /// 重置场景切换防抖计时器（从其他场景返回时调用）
        /// </summary>
        public void ResetForReentry()
        {
            _cameraController.ResetDragState();
            _sceneEnterCooldown = 0.5f;
            _mKeyCooldown = 0.1f;   // 返回本场景后短暂不响应 M 键
            _mKeyWasDown = Keyboard.GetState().IsKeyDown(Keys.M);
        }

        /// <summary>
        /// 绘制场景
        /// </summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Microsoft.Xna.Framework.Color(6, 10, 24), 1.0f, 0);
            device.DepthStencilState = _depthState;
            device.RasterizerState = _rasterState;

            _effect.View = _cameraController.ViewMatrix;
            _effect.Projection = _cameraController.ProjectionMatrix;
            _effect.World = Microsoft.Xna.Framework.Matrix.Identity;

            // 程序生成星空天空盒（恒星点 + 星座连线；画在场景最底层）
            if (_skybox != null)
            {
                Vector3 camPos = Microsoft.Xna.Framework.Matrix.Invert(_cameraController.ViewMatrix).Translation;
                _skybox.Draw(device, _cameraController.ViewMatrix, _cameraController.ProjectionMatrix, camPos);
            }

            // 绘制六边形网格（连线模式下取消，改为天体连线视图）
            if (!_isLinkMode)
                _hexRenderer?.DrawHexGrid3D(device, _effect, _cameraController.ViewMatrix, _cameraController.ProjectionMatrix);

            // 绘制天体
            _celestialRenderer?.DrawCelestialBodies3D(device, _effect, _hexGridManager.HexGrid);

            // 黑洞（三吸积盘）
            if (_blackHoleRenderer != null)
            {
                foreach (var kvp in _hexGridManager.HexGrid)
                {
                    var hex = kvp.Value;
                    if (hex.Bodies.Count == 0 || !hex.MainBody.IsBlackHole()) continue;
                    float bhRadius = _celestialRenderer.GetCelestialBodyRadius(hex.MainBody);
                    _blackHoleRenderer.Draw(device, _cameraController.ViewMatrix, _cameraController.ProjectionMatrix,
                        hex.Center, bhRadius, _cameraController.TiltAngle);
                }
            }

            // 巨型天体连线模式（左下角按钮切换）：巨型天体与近邻地块连线
            if (_isLinkMode)
                DrawLinkMode(device);

            // 太阳系标注（中心 hex 必定是太阳系：金色双环 + 屏幕文字标签）
            DrawHomeSystemMarker(device);

            // 绘制聚焦环
            if (_hoveredHex != null)
                _hexRenderer?.DrawFocusRing(device, _effect, _hoveredHex);

            // 绘制悬停高亮
            if (_hoveredHex != null)
                _hexRenderer?.DrawHoverHighlight(device, _effect, _hoveredHex);

            // 绘制UI
            DrawUI(device);
        }

        /// <summary>
        /// 绘制UI
        /// </summary>
        private void DrawUI(GraphicsDevice device)
        {
            var viewport = device.Viewport;
            _spriteBatch.Begin();

            // 顶部按钮栏（民事/军事切换 + 事务占位）
            DrawTopButtons(device);

            // 左下角模式切换按钮
            DrawModeButton(device);

            // 显示悬停信息
            if (_hoveredHex != null && _hoveredBody.HasValue)
            {
                string bodyLabel = CelestialColors.GetLabel(_hoveredBody.Value);
                string planetInfo = "";
                if (_hoveredHexData != null)
                {
                    planetInfo = $"\n{CelestialLabels.GetLabel(_hoveredBody.Value)} - {_hoveredHexData.Name}";
                }
                string text = $"[{_hoveredHex.Q}, {_hoveredHex.R}] {bodyLabel}{planetInfo}";
                DrawTextUI(device, text, 20, 60, Microsoft.Xna.Framework.Color.White);
            }

            // 快捷键提示
            string controls = "鼠标左键: 旋转 | 右键/中键: 平移 | 滚轮: 缩放 | M: 切换到上次星系 | ESC: 返回";
            DrawTextUI(device, controls, 20, viewport.Height - 40, new Microsoft.Xna.Framework.Color(180, 180, 180));

            _spriteBatch.End();
        }

        /// <summary>
        /// 天体标签字典（用于UI显示）
        /// </summary>
        private static class CelestialLabels
        {
            public static string GetLabel(CelestialBodyType type) => CelestialColors.GetLabel(type);
        }

        /// <summary>
        /// 绘制文本UI
        /// </summary>
        private void DrawTextUI(GraphicsDevice device, string text, int x, int y, Microsoft.Xna.Framework.Color color)
        {
            var texture = GetOrCreateTextTexture(text, color);
            if (texture != null)
            {
                _spriteBatch.Draw(texture, new Vector2(x, y), color);
            }
        }

        /// <summary>
        /// 创建或获取文本纹理
        /// </summary>
        private Texture2D GetOrCreateTextTexture(string text, Microsoft.Xna.Framework.Color color)
        {
            string cacheKey = text + "_" + color.R + "_" + color.G + "_" + color.B;
            if (_textCache.TryGetValue(cacheKey, out Texture2D cachedTexture))
                return cachedTexture;

            // 防泄漏：星系地图悬停坐标每帧变化会不断产生新纹理，缓存必须设上限
            // （与天体系统一致：超过 300 个删除一半，释放 GPU 纹理与 GDI+ 资源）
            if (_textCache.Count > 300)
            {
                int removeCount = _textCache.Count / 2;
                int removed = 0;
                foreach (var kvp in _textCache)
                {
                    if (removed >= removeCount) break;
                    kvp.Value?.Dispose();
                    _textCache.Remove(kvp.Key);
                    removed++;
                }
            }

            var texture = CreateTextTexture(text, color);
            _textCache[cacheKey] = texture;
            return texture;
        }

        /// <summary>
        /// 使用System.Drawing创建文本纹理
        /// </summary>
        private Texture2D CreateTextTexture(string text, Microsoft.Xna.Framework.Color color)
        {
            var device = _graphics.GraphicsDevice;
            // 防御：空/空白文本直接返回 1x1 纹理，避免 MeasureString 返回 0 宽高 → Bitmap 构造崩
            if (string.IsNullOrWhiteSpace(text)) text = " ";
            try
            {
                System.Drawing.Font font = new System.Drawing.Font("Microsoft YaHei", 16f, System.Drawing.FontStyle.Regular);
                System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(1, 1);
                System.Drawing.Graphics graphics = System.Drawing.Graphics.FromImage(bitmap);
                var size = graphics.MeasureString(text, font);
                // 防御：MeasureString 异常值（NaN/Infinity）在 (int) 转换时可能溢出回绕成超大正数，
                // 用 double 检查 + clamp 到 [1, 4096]。
                double wD = size.Width, hD = size.Height;
                if (double.IsNaN(wD) || double.IsInfinity(wD) || wD < 0) wD = 0;
                if (double.IsNaN(hD) || double.IsInfinity(hD) || hD < 0) hD = 0;
                int width = Math.Max(1, Math.Min(4096, (int)Math.Ceiling(wD) + 4));
                int height = Math.Max(1, Math.Min(4096, (int)Math.Ceiling(hD) + 4));
                graphics.Dispose();
                bitmap.Dispose();

                bitmap = new System.Drawing.Bitmap(width, height);
                graphics = System.Drawing.Graphics.FromImage(bitmap);
                graphics.Clear(System.Drawing.Color.Transparent);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                // 注意：System.Drawing.Color.FromArgb 参数顺序是 (alpha, red, green, blue)，
                // 之前写成 (R,G,B,A) 导致颜色错乱（橙色文字变成紫色/红色）
                var brush = new SolidBrush(System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B));
                graphics.DrawString(text, font, brush, new System.Drawing.PointF(2, 2));
                graphics.Dispose();

                var texture = new Texture2D(device, width, height);
                // 注意：用 XNA Color[] 并手动按 RGBA 分量赋值，避免 int[] ToArgb 的
                // ARGB/RGBA 字节序差异导致颜色通道错乱（橙色文字变蓝/变绿）
                var colors = new Microsoft.Xna.Framework.Color[width * height];
                for (int i = 0; i < width * height; i++)
                {
                    System.Drawing.Color pixel = bitmap.GetPixel(i % width, i / width);
                    colors[i] = new Microsoft.Xna.Framework.Color(pixel.R, pixel.G, pixel.B, pixel.A);
                }
                bitmap.Dispose();
                font.Dispose();

                texture.SetData(colors);
                return texture;
            }
            catch (Exception)
            {
                // GDI+ 失败（字体/尺寸/内存）：返回 1x1 透明占位，防止整帧崩溃
                var fallback = new Texture2D(device, 1, 1);
                fallback.SetData(new[] { new Microsoft.Xna.Framework.Color(0, 0, 0, 0) });
                return fallback;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            _hexRenderer?.Dispose();
            _celestialRenderer?.Dispose();
            _blackHoleRenderer?.Dispose();
            _skybox?.Dispose();
            _effect?.Dispose();
            _spriteBatch?.Dispose();
            _pixelTexture?.Dispose();
            foreach (var kvp in _textCache)
            {
                kvp.Value?.Dispose();
            }
            _textCache.Clear();
        }
    }
}