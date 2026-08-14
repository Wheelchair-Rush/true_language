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

namespace TrueLanguage.Map
{
    /// <summary>
    /// 星系地图场景
    /// 负责相机控制、鼠标交互、六边形地图渲染
    /// </summary>
    public class GalaxyMapScene : IDisposable
    {
        private readonly GraphicsDeviceManager _graphics;
        private readonly int _rings = 10;
        private readonly float _hexSize = 4f;

        // ===== 数据层 =====
        private HexGridManager _hexGridManager;
        public Dictionary<(int, int), HexData> HexGrid => _hexGridManager?.HexGrid;

        // ===== 渲染层 =====
        private HexRenderer _hexRenderer;
        private CelestialRenderer _celestialRenderer;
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

        // ===== 回调 =====
        public Action OnBack;
        public Action<HexData> OnEnterCelestialSystem;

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
            _celestialRenderer.BuildSolarRing(device);
            _celestialRenderer.BuildGlowRing(device);
            _celestialRenderer.BuildCompactRing(device);
            _celestialRenderer.BuildBlackHoleRing(device);
            _celestialRenderer.BuildBeamLines(device);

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

            _cameraController.UpdateCameraMatrices();
        }

        /// <summary>
        /// 重置场景切换防抖计时器（从其他场景返回时调用）
        /// </summary>
        public void ResetForReentry()
        {
            _cameraController.ResetDragState();
            _sceneEnterCooldown = 0.5f;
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

            // 绘制六边形网格
            _hexRenderer?.DrawHexGrid3D(device, _effect, _cameraController.ViewMatrix, _cameraController.ProjectionMatrix);

            // 绘制天体
            _celestialRenderer?.DrawCelestialBodies3D(device, _effect, _hexGridManager.HexGrid);

            // 绘制聚焦环
            if (_hoveredHex != null)
                _hexRenderer?.DrawFocusRing(device, _effect, _hoveredHex);

            // 绘制悬停高亮
            if (_hoveredHex != null)
                _hexRenderer?.DrawHoverHighlight(device, _effect, _hoveredHex);

            // 绘制光束线
            _celestialRenderer?.DrawBeamLines(device, _effect, _cameraController.ViewMatrix, _cameraController.ProjectionMatrix);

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
                DrawTextUI(device, text, 20, 20, Microsoft.Xna.Framework.Color.White);
            }

            // 快捷键提示
            string controls = "鼠标左键: 旋转 | 右键/中键: 平移 | 滚轮: 缩放 | ESC: 返回";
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
            System.Drawing.Font font = new System.Drawing.Font("Microsoft YaHei", 16f, System.Drawing.FontStyle.Regular);
            System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(1, 1);
            System.Drawing.Graphics graphics = System.Drawing.Graphics.FromImage(bitmap);
            var size = graphics.MeasureString(text, font);
            int width = (int)Math.Ceiling(size.Width) + 4;
            int height = (int)Math.Ceiling(size.Height) + 4;
            graphics.Dispose();
            bitmap.Dispose();

            bitmap = new System.Drawing.Bitmap(width, height);
            graphics = System.Drawing.Graphics.FromImage(bitmap);
            graphics.Clear(System.Drawing.Color.Transparent);
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var brush = new SolidBrush(System.Drawing.Color.FromArgb(color.R, color.G, color.B, color.A));
            graphics.DrawString(text, font, brush, new System.Drawing.PointF(2, 2));
            graphics.Dispose();

            var texture = new Texture2D(device, width, height);
            int[] colors = new int[width * height];
            for (int i = 0; i < width * height; i++)
            {
                System.Drawing.Color pixel = bitmap.GetPixel(i % width, i / width);
                colors[i] = pixel.ToArgb();
            }
            bitmap.Dispose();
            font.Dispose();

            texture.SetData(colors);
            return texture;
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            _hexRenderer?.Dispose();
            _celestialRenderer?.Dispose();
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