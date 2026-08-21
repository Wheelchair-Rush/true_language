// tianti 天体核心代码（常量/创建面板/天体场景/生成器/数据）
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Map.Data;
using TrueLanguage.Map.Tech;
using TrueLanguage.Map.Tiantixiton.Data;
using TrueLanguage.Map.Tiantixiton.Effect;
using TrueLanguage.Map.Hudon;
using TrueLanguage.Core;
using TrueLanguage.General;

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
            // 防御：空/空白文本直接返回 1x1 纹理，避免 MeasureString 返回 0 宽高 → Bitmap 构造崩
            if (string.IsNullOrWhiteSpace(text)) text = " ";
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
        private BlackHoleRenderer _blackHoleRenderer;      // 黑洞三吸积盘（主天体为黑洞时）
        private GoldbergPlanetRenderer _gazeRenderer;      // 多面体行星渲染器（凝视状态）
        private GoldbergPlanetRenderer _moonGazeRenderer;  // 多面体卫星渲染器（T=40，近距离显示地表网格）
        private TrueLanguage.Map.Effects.StarfieldSkybox _skybox;          // 程序生成星空天空盒（恒星点 + 星座连线）
        private SpriteBatch _spriteBatch;
        private Texture2D _whiteTexture;
        private RasterizerState _rasterState;

        // 互动（相机控制 + 行星悬停检测）
        private TiantixitonInteraction _interaction;

        // 天体数据
        private readonly CelestialBodyType _mainBodyType;
        private readonly List<CelestialPlanet> _planets = new List<CelestialPlanet>();

        // 战舰（RTS 受控单位）：进入天体系统时自动在首颗行星旁刷新一艘
        private Warship _ship;
        // SVG 旗帜纹理（美国旗，用于测试矢量图渲染）
        private Texture2D _flagTexture;

        // ===== 战斗测试（敌我交战） =====
        private CombatSystem _combat;
        private readonly List<EnemyShip> _enemies = new List<EnemyShip>();   // 第二轨道敌舰（靶子）
        private int _targetIndex = 0;                                        // 当前瞄准的敌舰
        private bool _combatUIVisible = true;                                // 战斗 UI 开关（T 键）
        private Rectangle[] _weaponRects;                                    // 武器按钮（开火/停火）
        private Rectangle[] _enemyRects;                                     // 敌舰列表按钮
        private Rectangle[] _weaponLockRects;                                // 授权开火命中率开关按钮
        private bool _combatClickHandled;
        private bool _tKeyWasDown;   // 战斗 UI 开关键（T）去抖
        // 攻击模式：true=手动锁敌（点敌舰列表锁定目标）；false=自由射击（自动选最近活敌舰）
        private bool _manualTargeting = true;
        // 自动锁敌缓存（自由射击模式自动选目标用）
        private float _autoTargetTimer;
        private float _playerOrbitRadius = 54f;   // 玩家舰初始轨道半径（世界单位）
        private float _playerOrbitAngle = 0f;     // 玩家舰初始轨道相位角（弧度）
        // 船只选中/指令相关
        private Vector3 _moveTarget;
        private bool _showMoveTarget;
        private bool _shipSelected;
        private bool _hintMoveNeedsSelect;

        // 选中调试：记录"这次左键点击是否被收到、打中没、坐标是多少"
        private bool _dbgLeftClickReceived;
        private bool _dbgHitResult;
        private int _dbgClickX, _dbgClickY;
        private string _dbgLastClickState = "尚未左键点击";
        private Texture2D _dbgTexture;         // 降频后的调试文本纹理（防卡顿）
        private float _dbgTextTimer;

        // 当前缩放倍率（UI 显示用；基准距离 3000 = 1x，拉远 >1x，拉近 <1x）
        private float _currentZoomScale = 1f;

        // 时间系统引用（行星/卫星运动的时间依据，暂停时停止运动）
        private readonly TimeSystem _timeSystem;

        // 文本缓存
        private readonly Dictionary<string, Texture2D> _textCache = new Dictionary<string, Texture2D>();

        // 悬停/交互
        private CelestialPlanet _hoveredPlanet;
        private Vector2 _hoveredPlanetScreen;

        // 天体跟随模式（右侧菜单/点击天体 → 锁定跟随；任何方向操作 → 脱离）
        private enum FollowKind { None, MainBody, Planet, Moon }
        private FollowKind _followKind = FollowKind.None;
        private CelestialPlanet _followPlanet;   // 跟随的行星
        private CelestialMoon _followMoon;       // 跟随的卫星
        private string _followName = "";         // 跟随目标名称（菜单高亮用）

        // ===== 右侧天体菜单（仅天体系统显示） =====
        private Rectangle[] _sideMenuRects;
        private bool[] _sideMenuHovered;
        private string[] _sideMenuLabels;
        private bool _sideMenuClickHandled;
        private const int SideMenuWidth = 180;

        // ===== 科技树界面（顶部"科学技术事务"按钮打开） =====
        private TechTreeRenderer _techTree;
        private TechTreeData _techTreeData;

        // ===== LLM 聊天测试面板（L 键开关） =====
        private LLMChatPanel _chatPanel;
        private bool _lKeyWasDown;

        // ===== 变轨快捷键去抖（Q/E 升降轨道、C/V 换平面、R 复位） =====
        private bool _keyQWasDown, _keyEWasDown, _keyCWasDown, _keyVWasDown, _keyRWasDown;

        // ===== 顶部按钮栏（民事/军事地图切换 + 各事务占位按钮） =====
        private Rectangle[] _topButtonRects;
        private bool[] _topButtonHovered;
        private bool _topButtonClickHandled;   // 点击去抖
        // 民事/军事地图模式（静态共享：星系地图与天体系统共用同一状态）
        // false=默认军事地图（军队可操控），true=民事地图（禁军队）
        public static bool IsCivilianMap = false;

        // 按钮标签（仅保留第0个切换按钮：民事/军事地图）
        private static readonly string[] TopButtonLabels =
        {
            "民事地图",   // 0: 切换按钮（显示当前模式）
        };

        // 返回回调
        public Action OnBack;
        public Action OnQuickExit;   // M 键：直接返回星系地图（不走暂停菜单）

        // M 键去抖
        private bool _mKeyWasDown;
        private float _mKeyCooldown = 0.1f;   // 进入场景后短暂不响应 M 键（防止"闪一下"）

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
            // 初始相机距离：恒星半径 100 SAU = 400 世界单位，第一行星轨道 4500 SAU = 18000 世界单位，
            // 默认距离取能同时看到恒星与内圈轨道的适中值（3000 世界单位）
            _interaction.Initialize(3000f, 0.3f);
        }

        /// <summary>初始化资源</summary>
        public void Initialize()
        {
            _rasterState = new RasterizerState { CullMode = CullMode.None };
            LayoutTopButtons(_graphics.PreferredBackBufferWidth);
        }

        /// <summary>
        /// 顶部按钮栏布局：屏幕正上方从左到右排开（等宽、间距一致）
        /// </summary>
        private void LayoutTopButtons(int screenWidth)
        {
            int count = TopButtonLabels.Length;
            int btnW = 160;
            int btnH = 36;
            int spacing = 10;
            int totalW = count * btnW + (count - 1) * spacing;
            int startX = Math.Max(10, (screenWidth - totalW) / 2);   // 水平居中
            int y = 12;

            _topButtonRects = new Rectangle[count];
            _topButtonHovered = new bool[count];
            for (int i = 0; i < count; i++)
            {
                _topButtonRects[i] = new Rectangle(startX + i * (btnW + spacing), y, btnW, btnH);
            }
        }

        /// <summary>
        /// 顶部按钮：悬停检测 + 点击处理（第0个为民事/军事地图切换）
        /// </summary>
        private void UpdateTopButtons()
        {
            if (_topButtonRects == null) return;
            var ms = Mouse.GetState();

            // 悬停
            for (int i = 0; i < _topButtonRects.Length; i++)
                _topButtonHovered[i] = _topButtonRects[i].Contains(ms.X, ms.Y);

            // 点击去抖：松开才允许下一次点击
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
                            // 切换民事/军事地图
                            IsCivilianMap = !IsCivilianMap;
                            // 切换时取消战舰选中（防止民事/军事切换后残留选择）
                            _shipSelected = false;
                            if (_ship != null) _ship.Selected = false;
                            // 切到民事地图：清空炮弹，关闭战斗 UI（武器/目标系统只在军事地图运行）
                            if (IsCivilianMap)
                            {
                                _combat?.Projectiles.Clear();
                                _combatUIVisible = false;
                                _targetIndex = 0;
                            }
                        }
                        // 原"科学技术事务"等按钮已移除：顶部仅保留民事/军事地图切换
                        // （复杂功能将移植到浏览器端）
                        break;
                    }
                }
            }
        }

        // ==================== 天体跟随 + 右侧菜单 ====================

        /// <summary>跟随目标的世界位置（行星/卫星随轨道运动）</summary>
        private Vector3 GetFollowTargetPosition()
        {
            if (_followKind == FollowKind.Planet && _followPlanet != null)
                return _followPlanet.Position;
            if (_followKind == FollowKind.Moon && _followMoon != null)
                return _followMoon.Position;
            return Vector3.Zero;   // 主天体在原点
        }

        /// <summary>跟随一颗行星</summary>
        private void FollowPlanet(CelestialPlanet planet)
        {
            _followKind = FollowKind.Planet;
            _followPlanet = planet;
            _followMoon = null;
            _followName = planet.Name;
            _interaction.SetCameraTargetDirect(planet.Position);
        }

        /// <summary>跟随一颗卫星</summary>
        private void FollowMoon(CelestialMoon moon)
        {
            _followKind = FollowKind.Moon;
            _followPlanet = null;
            _followMoon = moon;
            _followName = moon.Name;
            _interaction.SetCameraTargetDirect(moon.Position);
        }

        /// <summary>跟随主天体（恒星/黑洞，在原点）</summary>
        private void FollowMainBody()
        {
            _followKind = FollowKind.MainBody;
            _followPlanet = null;
            _followMoon = null;
            _followName = GetBodyLabel();
            _interaction.SetCameraTargetDirect(Vector3.Zero);
        }

        /// <summary>构建右侧天体菜单列表（主天体 + 行星 + 卫星）</summary>
        private void BuildSideMenu()
        {
            var labels = new List<string>();
            // 主天体
            labels.Add(GetBodyLabel());
            // 行星 + 卫星
            foreach (var planet in _planets)
            {
                labels.Add(planet.Name);
                foreach (var moon in planet.Moons)
                    labels.Add($"  {moon.Name}");
            }
            _sideMenuLabels = labels.ToArray();

            int btnH = 28;
            int spacing = 4;
            int startX = _graphics.PreferredBackBufferWidth - SideMenuWidth - 12;
            int startY = 100;
            _sideMenuRects = new Rectangle[labels.Count];
            _sideMenuHovered = new bool[labels.Count];
            for (int i = 0; i < labels.Count; i++)
            {
                _sideMenuRects[i] = new Rectangle(startX, startY + i * (btnH + spacing), SideMenuWidth, btnH);
            }
        }

        /// <summary>右侧菜单：悬停 + 点击（点击天体 → 跟随）</summary>
        private void UpdateSideMenu()
        {
            if (_sideMenuRects == null) BuildSideMenu();
            if (_sideMenuRects == null) return;

            var ms = Mouse.GetState();
            for (int i = 0; i < _sideMenuRects.Length; i++)
                _sideMenuHovered[i] = _sideMenuRects[i].Contains(ms.X, ms.Y);

            if (ms.LeftButton == ButtonState.Released)
                _sideMenuClickHandled = false;

            if (ms.LeftButton == ButtonState.Pressed && !_sideMenuClickHandled)
            {
                for (int i = 0; i < _sideMenuRects.Length; i++)
                {
                    if (_sideMenuRects[i].Contains(ms.X, ms.Y))
                    {
                        _sideMenuClickHandled = true;
                        SelectSideMenuTarget(i);
                        break;
                    }
                }
            }
        }

        /// <summary>点击菜单项 → 跟随对应天体</summary>
        private void SelectSideMenuTarget(int index)
        {
            if (index < 0 || _sideMenuLabels == null || index >= _sideMenuLabels.Length) return;
            if (index == 0)
            {
                FollowMainBody();
                return;
            }
            // 行星/卫星（卫星标签以两个空格开头）
            int planetIdx = index - 1;
            int moonCountBefore = 0;
            for (int p = 0; p < _planets.Count; p++)
            {
                if (planetIdx == 0) { FollowPlanet(_planets[p]); return; }
                planetIdx--;
                int moonCount = _planets[p].Moons.Count;
                if (planetIdx < moonCount)
                {
                    FollowMoon(_planets[p].Moons[planetIdx]);
                    return;
                }
                planetIdx -= moonCount;
            }
        }

        /// <summary>点是否在右侧菜单内</summary>
        private bool IsPointInSideMenu(int x, int y)
        {
            if (_sideMenuRects == null) return false;
            foreach (var r in _sideMenuRects)
                if (r.Contains(x, y)) return true;
            return false;
        }

        /// <summary>绘制右侧天体菜单</summary>
        private void DrawSideMenu(GraphicsDevice device)
        {
            if (_sideMenuRects == null) return;
            // 菜单背景（半透明）
            int menuBottom = _sideMenuRects.Length > 0 ? _sideMenuRects[_sideMenuRects.Length - 1].Bottom + 8 : 0;
            _spriteBatch.Draw(_whiteTexture,
                new Rectangle(_sideMenuRects[0].X - 6, _sideMenuRects[0].Y - 6, SideMenuWidth + 12, menuBottom - _sideMenuRects[0].Y + 12),
                new Color(0, 0, 0, 160));

            for (int i = 0; i < _sideMenuRects.Length; i++)
            {
                Rectangle rect = _sideMenuRects[i];
                bool hover = _sideMenuHovered[i];
                // 当前跟随目标高亮
                bool isFollowed = IsFollowedByIndex(i);

                Color bg = hover ? Color.Orange : (isFollowed ? new Color(120, 80, 20) : new Color(30, 30, 30));
                Color fg = hover ? Color.Black : Color.White;

                _spriteBatch.Draw(_whiteTexture, rect, bg);
                // 边框
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, 1), Color.Orange);
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - 1, rect.Width, 1), Color.Orange);
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, 1, rect.Height), Color.Orange);
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - 1, rect.Y, 1, rect.Height), Color.Orange);

                // 文字（左对齐，卫星缩进；纹理 2x 超采样，绘制缩回一半）
                var labelTex = GetOrCreateTextTexture(_sideMenuLabels[i], fg);
                if (labelTex != null)
                    _spriteBatch.Draw(labelTex,
                        new Rectangle(rect.X + 6, rect.Y + (rect.Height - labelTex.Height / 2) / 2,
                            labelTex.Width / 2, labelTex.Height / 2),
                        Color.White);
            }
        }

        /// <summary>菜单项 i 是否当前被跟随</summary>
        private bool IsFollowedByIndex(int index)
        {
            if (_followKind == FollowKind.None) return false;
            if (index == 0) return _followKind == FollowKind.MainBody;
            // 行星/卫星
            int planetIdx = index - 1;
            for (int p = 0; p < _planets.Count; p++)
            {
                if (planetIdx == 0) return _followKind == FollowKind.Planet && _followPlanet == _planets[p];
                planetIdx--;
                int moonCount = _planets[p].Moons.Count;
                if (planetIdx < moonCount)
                    return _followKind == FollowKind.Moon && _followMoon == _planets[p].Moons[planetIdx];
                planetIdx -= moonCount;
            }
            return false;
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

            // 黑洞主天体：三吸积盘渲染器
            if (IsBlackHole(_mainBodyType))
            {
                _blackHoleRenderer = new BlackHoleRenderer();
                _blackHoleRenderer.Build(device);
            }

            // 程序生成星空天空盒（恒星点 + 星座连线，无需贴图）
            _skybox = new TrueLanguage.Map.Effects.StarfieldSkybox();
            _skybox.Build(device, 20260821);

            // 凝视渲染器：Goldberg 多面体行星（点击行星后进入凝视状态使用）
            // 固定 T 频率：行星 148（面 219,042）、卫星 40（面 16,002）
            // 先 SetFrequency 再 LoadContent：避免先用默认 7 构建一份再重建 148（浪费 + 卡顿）
            _gazeRenderer = new GoldbergPlanetRenderer();
            _gazeRenderer.SetFrequency(148, device);
            _gazeRenderer.LoadContent(device);
            _gazeRenderer.SurfaceLodDistance = 15f;

            _moonGazeRenderer = new GoldbergPlanetRenderer();
            _moonGazeRenderer.SetFrequency(40, device);
            _moonGazeRenderer.LoadContent(device);
            _moonGazeRenderer.SurfaceLodDistance = 6f;   // 卫星更小，贴地阈值更近

            // 构建 10 SAU 网格（间距 40 世界单位，范围覆盖星系）
            BuildGrid10SAU(device);

            // 刷新一艘战舰。
            // 注意：LoadContent 时行星还没经过 Update 移动，Position 还是默认值(0,0,0)，
            // 所以不能拿 _planets[0].Position 当锚点。改为把船固定在镜头默认能看到的、
            // 离开主恒星光晕的明确位置（XZ 平面，偏离原点一段距离）。
            _celestialRenderer.BuildShipMesh();
            _ship = new Warship();
            _ship.Selected = false;
            _showMoveTarget = false;

            // ===== 战斗系统初始化：敌舰在地球周围生成（无攻击能力靶子，10 艘） =====
            _combat = new CombatSystem();
            _enemies.Clear();
            // 地球真实位置：LoadContent 时行星还没经过 Update（Position 还是零点），
            // 必须按轨道公式计算（与 UpdatePlanetPositions 一致），否则飞船生成在原点、
            // 离地球数千单位远，引力抓不住 → 飞船被"稳定甩出"。
            Vector3 earthPos = Vector3.Zero;
            if (_planets.Count > 0)
            {
                var earthPlanet = _planets[0];
                float orbitWorld = earthPlanet.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                earthPos = new Vector3(
                    MathF.Cos(earthPlanet.StartAngle) * orbitWorld,
                    0f,
                    MathF.Sin(earthPlanet.StartAngle) * orbitWorld
                );
                earthPlanet.Position = earthPos;   // 同步，防止首帧地球还在原点
            }
            int enemyCount = 10;   // 10 艘敌舰
            // 初始轨道：GEO 同步轨道（距地心 42,164 km → 世界单位 = 42164 × 4 / 6371 ≈ 26.47）
            float enemyOrbit = 26.47f;
            // 轨道推进的绝对时间基准（当前游戏时间，小时）——防止首帧 Δ 过大跳变
            double initTotalHours = _timeSystem.TotalMilliseconds / 3600000.0;
            for (int i = 0; i < enemyCount; i++)
            {
                float angle = i * MathHelper.TwoPi / enemyCount;
                var enemy = new EnemyShip($"敌舰{i + 1}", earthPos);
                enemy.OrbitRadius = enemyOrbit;
                enemy.OrbitAngle = angle;
                enemy.OrbitNormal = Vector3.UnitY;   // 赤道轨道
                enemy.HostPosition = earthPos;
                enemy.LastTotalHours = initTotalHours;
                _enemies.Add(enemy);
            }
            // 玩家舰初始绑定：GEO 同步轨道（赤道平面，半径 = GEO 26.47 世界单位）
            _ship.HostPosition = earthPos;
            _ship.Orbit.Radius = enemyOrbit;
            _ship.Orbit.Normal = Vector3.UnitY;
            _ship.Orbit.Theta = 0f;
            // 初始保持卫星公转速度（GEO 轨道角速度：锚定卫星1 r=120→30天 的公式）
            _ship.Orbit.AngularSpeed = ShipOrbit.AngularSpeedForRadius(_ship.Orbit.Radius);
            _ship.Orbit.LastTotalHours = initTotalHours;
            _ship.Position = _ship.Orbit.WorldPosition(earthPos);
            _playerOrbitRadius = enemyOrbit;
            _playerOrbitAngle = 0f;
            // 伤害回调：按索引对敌舰造成伤害
            _combat.ApplyDamageToTarget = (idx, dmg) =>
            {
                if (idx >= 0 && idx < _enemies.Count)
                {
                    bool alive = _enemies[idx].TakeDamage(dmg);
                    if (!alive) _combat.AddLog($"目标{idx + 1} 被击毁！");
                    return alive;
                }
                return false;
            };

            // 加载美国旗 SVG 纹理（测试矢量图渲染管线）
            _flagTexture = SvgLoader.Load(device, "us.svg");
            if (_flagTexture == null)
                System.Diagnostics.Debug.WriteLine("[flag] us.svg 加载失败");

            // 科技树：创建渲染器 + 加载数据（优先读运行目录的 tech_tree.json，失败用内置示例）
            _techTree = new TechTreeRenderer(_graphics);
            _techTree.LoadContent(device);
            _techTreeData = LoadTechTreeData();
            _techTree.LoadData(_techTreeData);

            // LLM 聊天测试面板（L 键开关）
            _chatPanel = new LLMChatPanel(_graphics);
            _chatPanel.LoadContent(device);
            _chatPanel.RequestClose += () => { if (_chatPanel != null) _chatPanel.IsOpen = false; };
        }

        /// <summary>
        /// 加载科技树数据：优先运行目录的 tech_tree.json（网页编辑器保存的），
        /// 找不到则用内置示例数据。
        /// </summary>
        private TechTreeData LoadTechTreeData()
        {
            string[] candidates =
            {
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tech_tree.json"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content_Game", "tech_tree.json"),
            };
            foreach (var path in candidates)
            {
                try
                {
                    if (System.IO.File.Exists(path))
                    {
                        string json = System.IO.File.ReadAllText(path);
                        var data = TechTreeData.FromJson(json);
                        if (data.Techs.Count > 0) return data;
                    }
                }
                catch { }
            }
            // 内置示例（与网页编辑器演示一致，无研究成本——研发由 AI/国力决定）
            var demo = new TechTreeData();
            demo.Techs.Add(new TechNode { Id = 1, Name = "基础物理学", Desc = "解锁基础研究", X = -450, Y = 80, });
            demo.Techs.Add(new TechNode { Id = 2, Name = "化学推进", Desc = "化学火箭引擎", X = -300, Y = 200, });
            demo.Techs.Add(new TechNode { Id = 3, Name = "核热推进", Desc = "核热火箭引擎", X = -150, Y = 200, });
            demo.Techs.Add(new TechNode { Id = 4, Name = "聚变推进", Desc = "聚变引擎", X = 50, Y = 320, });
            demo.Techs.Add(new TechNode { Id = 5, Name = "反物质推进", Desc = "反物质引擎", X = 200, Y = 320, });
            demo.Techs.Add(new TechNode { Id = 6, Name = "亚光速航行", Desc = "跨星系航行", X = 350, Y = 440, });
            demo.Prereqs.Add(new TechPrereq { Tech = 2, Requires = 1 });
            demo.Prereqs.Add(new TechPrereq { Tech = 3, Requires = 1 });
            demo.Prereqs.Add(new TechPrereq { Tech = 4, Requires = 2 });
            demo.Prereqs.Add(new TechPrereq { Tech = 4, Requires = 3 });
            demo.Prereqs.Add(new TechPrereq { Tech = 5, Requires = 4 });
            demo.Prereqs.Add(new TechPrereq { Tech = 6, Requires = 5 });
            return demo;
        }

        /// <summary>由主菜单转发 Window.TextInput 事件（IME 中文输入 → 聊天面板）</summary>
        public void OnWindowTextInput(char c)
        {
            if (_chatPanel != null && _chatPanel.IsOpen)
                _chatPanel.OnTextInput(c);
        }

        /// <summary>更新</summary>
        public void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            // ============ 科技树界面：打开时独占处理 ============
            if (_techTree != null && _techTree.IsOpen)
            {
                _techTree.Update(gameTime);
                return;
            }

            // ============ LLM 聊天面板：打开时独占处理 ============
            if (_chatPanel != null && _chatPanel.IsOpen)
            {
                _chatPanel.Update(gameTime);
                // ESC 关闭聊天（InputHook 内部用回车提交，ESC 不冲突）
                if (Keyboard.GetState().IsKeyDown(Keys.Escape))
                {
                    _chatPanel.IsOpen = false;
                }
                return;
            }

            // ============ L 键开关聊天面板 ============
            if (Keyboard.GetState().IsKeyDown(Keys.L) && !_lKeyWasDown)
            {
                if (_chatPanel != null)
                    _chatPanel.IsOpen = !_chatPanel.IsOpen;
            }
            _lKeyWasDown = Keyboard.GetState().IsKeyDown(Keys.L);

            // ============ 变轨快捷键（选中战舰时；伪物理：改轨道参数，不改速度） ============
            // Q/E: 升高/降低轨道半径 | C: 转极地轨道 | V: 转赤道轨道 | R: 复位（顺行赤道）
            if (_ship != null && _shipSelected && !IsCivilianMap)
            {
                var kbs = Keyboard.GetState();
                if (kbs.IsKeyDown(Keys.Q) && !_keyQWasDown) { _ship.OrderChangeRadius(_ship.Orbit.Radius + 20f); _keyQWasDown = true; }
                else if (!kbs.IsKeyDown(Keys.Q)) _keyQWasDown = false;
                if (kbs.IsKeyDown(Keys.E) && !_keyEWasDown) { _ship.OrderChangeRadius(Math.Max(5f, _ship.Orbit.Radius - 20f)); _keyEWasDown = true; }
                else if (!kbs.IsKeyDown(Keys.E)) _keyEWasDown = false;
                if (kbs.IsKeyDown(Keys.C) && !_keyCWasDown) { _ship.OrderChangeNormal(Vector3.UnitX); _keyCWasDown = true; }   // 极地（从"头上"飞过）
                else if (!kbs.IsKeyDown(Keys.C)) _keyCWasDown = false;
                if (kbs.IsKeyDown(Keys.V) && !_keyVWasDown) { _ship.OrderChangeNormal(Vector3.UnitY); _keyVWasDown = true; }   // 赤道
                else if (!kbs.IsKeyDown(Keys.V)) _keyVWasDown = false;
                if (kbs.IsKeyDown(Keys.R) && !_keyRWasDown) { _ship.Stop(); _keyRWasDown = true; }                              // 复位（取消变轨）
                else if (!kbs.IsKeyDown(Keys.R)) _keyRWasDown = false;
            }

            // ============ 行星跟随模式（无缝 LOD，同一世界） ============
            // 相机输入（互动层）
            _interaction.UpdateInput(gameTime);

            // ============ 顶部按钮栏：悬停 + 点击 ============
            UpdateTopButtons();

            // ============ 战斗 UI：点击（命中率/武器/目标）+ T 键开关 ============
            // 仅军事地图启用武器与目标系统（民事地图不运行战斗逻辑）
            if (!IsCivilianMap)
                HandleCombatUIClicks(dt);

            // 更新行星位置（基于时间系统的累计毫秒，暂停时时间系统不推进 → 行星停止）
            UpdatePlanetPositions(gameTime);

            // ===== 引力牵引：敌舰 + 玩家舰（无指令时）绕地球旋转 =====
            UpdateOrbitGravity(dt);

            // ===== 战斗：炮弹飞行 / 命中判定 / 伤害 =====
            // 时间挂钩：炮弹用游戏时间 dt（时间加速时炮弹更快飞完，暂停时不动），
            // 与行星公转、飞船机动同一时间轴。仅军事地图启用。
            if (_combat != null && !IsCivilianMap)
            {
                float gameDt = _timeSystem.IsPaused ? 0f : GetTimeScaledDt(dt);
                // 武器装填计时（游戏时间驱动：时间加速射速变快，暂停冻结）
                _combat.UpdateReload(gameDt);
                _combat.Update(gameDt,
                    idx => (idx >= 0 && idx < _enemies.Count) ? _enemies[idx].Position : Vector3.Zero,
                    idx => (idx >= 0 && idx < _enemies.Count) && _enemies[idx].Alive);
                // 持续开火（开火状态 + 装填完成 + 命中率禁射检查）
                UpdateWeaponFire(dt);
                UpdateCombatUI();
            }

            // 地表控制：[ / ] 调整多面体 T 频率（统一世界模式下随时可用）
            _gazeRenderer?.UpdateSurfaceControls(_graphics.GraphicsDevice);

            // 右侧天体菜单：悬停 + 点击（构建列表并检测）
            UpdateSideMenu();

            // 跟随中：相机焦点每帧锁定到目标位置（行星/卫星随轨道运动，每帧更新）
            if (_followKind != FollowKind.None)
            {
                Vector3 target = GetFollowTargetPosition();
                _interaction.SetCameraTargetDirect(target);

                // 移动（左/中键拖拽平移）→ 脱离跟随；右键拖拽（调整角度）不脱离。
                // 点击菜单/天体的瞬间不算拖拽。
                if (_interaction.DraggedPanThisFrame || TiantixitonInteraction.IsEscapePressed())
                {
                    _followKind = FollowKind.None;
                }
            }

            // 天体渲染不再随缩放放大/缩小（真实尺寸）：CurrentScale 固定 1。
            // 缩放倍率仅用于 UI 显示（GetScaleLevel 语义改为：基准距离 3000 = 1x，拉远 >1x，拉近 <1x）。
            _celestialRenderer.CurrentScale = 1f;
            _currentZoomScale = CelestialConstants.GetScaleLevel(_interaction.CameraDistance);

            // 行星悬停检测（互动层）
            _hoveredPlanet = null;
            if (_interaction.UpdateHoverPlanet(_planets, _celestialRenderer.CurrentScale, out var hoveredPlanet, out var hoveredPlanetScreen))
            {
                _hoveredPlanet = hoveredPlanet;
                _hoveredPlanetScreen = hoveredPlanetScreen;
            }

            // ============ 战舰：更新移动 / 选中 / 下达指令 ============
            bool clickedShipThisFrame = false;   // 本帧左键是否点中了战舰（用于决定是否触发行星跟随）
            if (_ship != null)
            {
                // 1) 移动逻辑（民事地图下军队不可操控，船不移动）
                if (IsCivilianMap)
                {
                    _ship.Stop();   // 取消指令，军队冻结
                    _showMoveTarget = false;
                }
                // 非民事地图：飞船轨道推进 + 变轨已由 UpdateOrbitGravity 每帧统一处理，
                // 这里不再单独调用 _ship.Update（避免重复推进轨道）。

                // 2) 右键短按 → 变轨指令：升高/降低轨道半径（民事地图禁用）
                //    伪物理语义：不改速度矢量，只改轨道半径（轨道变大 = 向外，变小 = 向内）
                if (_interaction.ConsumeRightClick() && !IsCivilianMap)
                {
                    if (_shipSelected)   // 用统一的选中标志（_shipSelected），而非 _ship.Selected
                    {
                        var ms = Mouse.GetState();
                        var target = _interaction.ScreenToWorldY0(ms.X, ms.Y);
                        if (target != null)
                        {
                            // 目标点到地球的距离 → 目标轨道半径（clamp 到合理范围）
                            Vector3 earth = _planets.Count > 0 ? _planets[0].Position : Vector3.Zero;
                            float distToEarth = Vector3.Distance(target.Value, earth);
                            float newRadius = MathHelper.Clamp(distToEarth, 5f, 200f);
                            _moveTarget = target.Value;
                            _showMoveTarget = true;
                            _ship.OrderChangeRadius(newRadius);
                        }
                    }
                    else
                    {
                        _hintMoveNeedsSelect = true;   // 提示：需先左键点选战舰
                    }
                }

                // 3) 左键短按 → 选中/取消选中战舰（民事地图禁用军队操控）
                if (_interaction.ConsumeLeftClick(out int cx, out int cy))
                {
                    _dbgLeftClickReceived = true;
                    _dbgClickX = cx;
                    _dbgClickY = cy;
                    _shipSelected = !IsCivilianMap && ShipHitTest(cx, cy);
                    _dbgHitResult = _shipSelected;
                    // 记录船的屏幕投影位置，方便对比"你点的地方 vs 船在哪"
                    var sp = _interaction.ProjectToScreen(_ship.Position);
                    string shipScreen = sp != null ? $"(屏幕{sp.Value.X:F0},{sp.Value.Y:F0})" : "(投影失败)";
                    float pxDist = sp != null ? Vector2.Distance(new Vector2(cx, cy), new Vector2(sp.Value.X, sp.Value.Y)) : -1f;
                    _dbgLastClickState = $"左键收到({cx},{cy}) 打中={(_shipSelected ? "是" : "否")} | 船投影{shipScreen} | 距离{pxDist:F0}px";
                    _ship.Selected = _shipSelected;
                    _hintMoveNeedsSelect = _shipSelected ? false : _hintMoveNeedsSelect;
                    clickedShipThisFrame = _shipSelected;
                }

                // (M 键已改为"返回星系地图"快捷切换，见 Update 末尾)
            }

            // ============ 点击行星 → 锁定跟随（仅当本帧没点中战舰、且为民事地图时） ============
            // 军事地图下禁行星建设（无法进入行星地表/建设操作）
            // 点击空处 → 脱离跟随（"任何其他方向的操作都会脱离跟随"）
            if (!clickedShipThisFrame && IsCivilianMap)
            {
                if (_interaction.ConsumeLeftClick(out int gazeCx, out int gazeCy))
                {
                    if (_hoveredPlanet != null && !_interaction.IsDragging)
                    {
                        FollowPlanet(_hoveredPlanet);
                    }
                    else if (!_interaction.IsDragging && !IsPointInSideMenu(gazeCx, gazeCy))
                    {
                        // 点击空处：脱离跟随
                        _followKind = FollowKind.None;
                    }
                }
            }

            // M 键：直接返回星系地图（快速切换）
            // 冷却：进入场景后短暂不响应，避免从星系地图按 M 进来时立刻触发返回（"闪一下"）
            if (_mKeyCooldown > 0f)
                _mKeyCooldown -= dt;
            bool mDown = Keyboard.GetState().IsKeyDown(Keys.M);
            if (mDown && !_mKeyWasDown && _mKeyCooldown <= 0f)
            {
                OnQuickExit?.Invoke();
            }
            _mKeyWasDown = mDown;

            // ESC 返回
            if (TiantixitonInteraction.IsEscapePressed())
            {
                OnBack?.Invoke();
                return;
            }

            // 相机矩阵已由互动层 UpdateInput 内部更新
        }

        /// <summary>
        /// 更新所有行星/卫星的轨道位置（基于时间系统累计时间）。
        /// 场景总览与凝视状态共用。
        /// </summary>
        private void UpdatePlanetPositions(GameTime gameTime)
        {
            long totalMs = _timeSystem.TotalMilliseconds;            double totalDays = totalMs / (24.0 * 3600000.0);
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
        }

        // 引力常量（旧真引力积分已移除，保留常量仅作参考：圆轨道速度 v = sqrt(GM/r)）
        private const float GravityGM = 900f;

        /// <summary>
        /// 时间系统缩放：以"一小时/秒"为 1x 基准；暂停时返回 0（飞船停止）。
        /// 注意：飞船物理运动现在**不**用这个缩放（见 UpdateOrbitGravity/Warship.Update），
        /// 时间加速只影响行星公转等世界状态，不影响飞船物理速度——否则位置被放大导致"加速飞出"。
        /// </summary>
        private float GetTimeScaledDt(float realDt)
        {
            double baseHoursPerSec = TimeSystem.GetHoursPerSecond(TimeSpeed.OneHour);
            double curHoursPerSec = TimeSystem.GetHoursPerSecond(_timeSystem.Speed);
            float timeScale = (float)(curHoursPerSec / baseHoursPerSec);
            timeScale = Math.Min(timeScale, 60f);
            return realDt * timeScale;
        }

        /// <summary>
        /// 轨道驱动（伪物理"铁路系统"）：飞船/敌舰永远在轨道上，不做任何引力积分。
        /// - 敌舰：绕地球（_planets[0]）在解析圆轨道上公转（内快外慢）。
        /// - 玩家舰：绑定在地球轨道层；有变轨指令时由 Warship.Update 平滑变轨，
        ///   无指令时照常沿轨道推进。世界坐标 = 宿主位置 + 轨道偏移。
        /// 时间挂钩：轨道推进用游戏绝对时间（TimeSystem.TotalMilliseconds），
        /// 与行星公转同一时间源——暂停时 totalHours 不变 → 轨道冻结；时间加速 → 同步加速。
        /// </summary>
        private void UpdateOrbitGravity(float dt)
        {
            if (_planets.Count == 0) return;
            if (_timeSystem.IsPaused) return;   // 暂停：轨道冻结（行星公转同由时间系统冻结）

            // 游戏绝对时间（小时）——与 UpdatePlanetPositions 的行星公转同一时间源
            double totalHours = _timeSystem.TotalMilliseconds / 3600000.0;
            Vector3 earth = _planets[0].Position;

            // 敌舰：解析圆轨道公转（绕地球）
            if (!IsCivilianMap)
            {
                foreach (var enemy in _enemies)
                {
                    if (!enemy.Alive) continue;
                    enemy.HostPosition = earth;
                    enemy.UpdateOrbit(totalHours);
                }
            }

            // 玩家舰：轨道推进 + 变轨（无论有无指令都沿轨道走）
            if (_ship != null)
            {
                _ship.HostPosition = earth;
                _ship.Update(dt, totalHours);
            }
        }

        /// <summary>
        /// 战斗 UI：武器开火/停火按钮（中下方）+ 命中率档位 + 禁射开关 + 敌舰列表
        /// 布局：武器按钮横排居中在屏幕中下方；命中率/敌舰在其上/下方，避免与右侧行星菜单遮挡
        /// </summary>
        private void UpdateCombatUI()
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            int w = 220, h = 30, gap = 6;
            int centerX = viewport.Width / 2;

            // 武器按钮：中下方横排（5 门武器并排，居中）
            int weaponCount = WeaponCount;
            int totalW = weaponCount * w + (weaponCount - 1) * gap;
            int wx = centerX - totalW / 2;
            int wy = viewport.Height - 130;   // 中下方
            _weaponRects = new Rectangle[weaponCount];
            for (int i = 0; i < weaponCount; i++)
                _weaponRects[i] = new Rectangle(wx + i * (w + gap), wy, w, h);

            // 授权开火命中率开关：武器按钮上方一行（五按钮，对应五武器）
            _weaponLockRects = new Rectangle[weaponCount];
            int lockW = 120;
            int ly = wy - h - gap - 8;
            for (int i = 0; i < weaponCount; i++)
                _weaponLockRects[i] = new Rectangle(wx + i * (w + gap), ly, w, h);

            // 敌舰列表：屏幕右侧下方（行星菜单左侧避开）——放右侧但偏下
            int ex = viewport.Width - 240;
            int ey = viewport.Height - 400;
            _enemyRects = new Rectangle[_enemies.Count];
            for (int i = 0; i < _enemies.Count; i++)
                _enemyRects[i] = new Rectangle(ex, ey + i * (h + gap), w, h);
        }

        /// <summary>
        /// 战斗 UI 点击：命中率档位切换 / 武器开火 / 敌舰选目标；T 键开关面板
        /// </summary>
        private void HandleCombatUIClicks(float dt)
        {
            // T 键开关战斗 UI
            if (Keyboard.GetState().IsKeyDown(Keys.T) && !_tKeyWasDown)
                _combatUIVisible = !_combatUIVisible;
            _tKeyWasDown = Keyboard.GetState().IsKeyDown(Keys.T);

            if (!_combatUIVisible || _combat == null || _ship == null) return;
            var ms = Mouse.GetState();

            // 点击去抖：按下时处理一次，松开后复位（用"按下瞬间"而非"按住"）
            if (ms.LeftButton == ButtonState.Released)
                _combatClickHandled = false;

            if (ms.LeftButton == ButtonState.Pressed && !_combatClickHandled)
            {
                _combatClickHandled = true;
                var mousePos = new Microsoft.Xna.Framework.Point(ms.X, ms.Y);

                // 授权开火命中率下拉（五武器）：点击循环切换档位（不限→90→50→20→10→1→不限）
                if (_weaponLockRects != null)
                {
                    for (int i = 0; i < _weaponLockRects.Length; i++)
                    {
                        if (_weaponLockRects[i].Contains(mousePos))
                        {
                            CycleAuthorizeFire(i);
                            return;
                        }
                    }
                }

                // 武器开火/停火切换（点击切换状态；开火状态由 CombatSystem 每帧持续开火）
                if (_weaponRects != null)
                {
                    for (int i = 0; i < _weaponRects.Length; i++)
                    {
                        if (_weaponRects[i].Contains(mousePos))
                        {
                            bool firing = _combat.ToggleWeaponFiring(i);
                            _combat.AddLog($"武器{i + 1} {(firing ? "开火" : "停火")}");
                            return;
                        }
                    }
                }

                // 敌舰列表：手动锁敌（点击敌舰锁定为目标；点击已锁定目标 = 解除锁定）
                if (_enemyRects != null)
                {
                    for (int i = 0; i < _enemyRects.Length; i++)
                    {
                        if (_enemyRects[i].Contains(mousePos) && _enemies[i].Alive)
                        {
                            if (_targetIndex == i)
                            {
                                _manualTargeting = false;   // 点击已锁定目标 → 转自由射击
                                _combat.AddLog("解除锁定 → 自由射击");
                            }
                            else
                            {
                                _targetIndex = i;
                                _manualTargeting = true;    // 手动锁敌
                                _combat.AddLog($"锁定 目标{i + 1}");
                            }
                            return;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 每帧持续开火：对每个处于"开火"状态的武器检查命中率禁射、锁定目标后发射。
        /// 手动锁敌 = 用 _targetIndex；自由射击 = 自动选最近活敌舰。
        /// </summary>
        private void UpdateWeaponFire(float dt)
        {
            if (_ship == null || _enemies.Count == 0 || _combat == null) return;
            // 开火与 UI 可见性解耦：WeaponFiring 状态独立，UI 隐藏时武器照常射击

            // 自由射击：自动选择最近的活敌舰（每 0.5 秒重新选）
            if (!_manualTargeting)
            {
                _autoTargetTimer -= dt;
                if (_autoTargetTimer <= 0f)
                {
                    _autoTargetTimer = 0.5f;
                    int best = -1; float bestDist = float.MaxValue;
                    for (int i = 0; i < _enemies.Count; i++)
                    {
                        if (!_enemies[i].Alive) continue;
                        float d = Vector3.Distance(_ship.Position, _enemies[i].Position);
                        if (d < bestDist) { bestDist = d; best = i; }
                    }
                    if (best >= 0) _targetIndex = best;
                }
            }

            // 手动锁敌：目标已毁 → 转自由射击
            if (_manualTargeting && (_targetIndex >= _enemies.Count || !_enemies[_targetIndex].Alive))
            {
                _manualTargeting = false;
                _combat.AddLog("锁定目标已毁 → 自由射击");
            }

            for (int i = 0; i < WeaponCount; i++)
            {
                // 实时命中率（静对静 × 动对动）→ 低于阈值禁射
                float hitRate = ComputeHitRate(i, _targetIndex);
                if (!_combat.CanWeaponFire(i, hitRate)) continue;   // 停火 或 命中率禁射
                // 装填检查：射速（ReloadSeconds）用游戏时间驱动，装填未完成不发射
                if (!_combat.TryConsumeReload(i)) continue;
                FireWeapon(i);
            }
            // ===== 临时调试：每秒打印开火链路状态（定位"不发射"问题）=====
            _dbgFireT -= dt;
            if (_dbgFireT <= 0f)
            {
                _dbgFireT = 1f;
                var status = new System.Text.StringBuilder();
                status.Append($"目标{_targetIndex}(活:{(_targetIndex < _enemies.Count && _enemies[_targetIndex].Alive)}) ");
                for (int i = 0; i < WeaponCount; i++)
                    status.Append($"[{i}:{( _combat.WeaponFiring[i] ? "开" : "停")}装{_combat.WeaponReloadLeft[i]:F1}]");
                System.Diagnostics.Debug.WriteLine("[Combat] " + status);
            }
        }

        /// <summary>发射链路调试定时器</summary>
        private float _dbgFireT;

        /// <summary>武器规格表（索引 0-4：化学近防炮/激光近防器/化学火炮/磁轨近防炮/磁轨火炮）</summary>
        private static WeaponSpec GetWeaponSpec(int index) => index switch
        {
            0 => WeaponLibrary.ChemPD,
            1 => WeaponLibrary.LaserPD,
            2 => WeaponLibrary.ChemGun,
            3 => WeaponLibrary.RailPD,
            _ => WeaponLibrary.RailGun,
        };

        /// <summary>武器显示名（与 GetWeaponSpec 对应）</summary>
        private static string GetWeaponName(int index) => index switch
        {
            0 => "近防炮",
            1 => "激光器",
            2 => "火炮",
            3 => "磁轨近防炮",
            _ => "磁轨火炮",
        };

        /// <summary>武器数量</summary>
        private const int WeaponCount = 5;

        /// <summary>
        /// 循环切换武器 i 的授权开火命中率档位（下拉列表：不限→90→50→20→10→1→不限）。
        /// 档位 0（不限）时视为关闭授权开火。
        /// </summary>
        private void CycleAuthorizeFire(int weaponIndex)
        {
            var options = CombatSystem.AuthorizeFireOptionsPct;
            int cur = _combat.WeaponAuthFireIdx[weaponIndex];
            int next = (cur + 1) % options.Length;
            _combat.WeaponAuthFireIdx[weaponIndex] = next;
            // 档位 0 = 不限 → 关闭授权开火；其他档位启用
            _combat.WeaponHitRateLock[weaponIndex] = options[next] > 0;
            int pct = options[next];
            _combat.AddLog($"武器{weaponIndex + 1} 授权开火: {(pct > 0 ? $"预计命中≥{pct}%" : "不限")}");
        }

        /// <summary>获取武器 i 当前授权开火的显示文本</summary>
        private string GetAuthorizeFireLabel(int weaponIndex)
        {
            var options = CombatSystem.AuthorizeFireOptionsPct;
            int idx = MathHelper.Clamp(_combat.WeaponAuthFireIdx[weaponIndex], 0, options.Length - 1);
            int pct = options[idx];
            return pct > 0 ? $"授权开火 ≥{pct}%" : "授权开火 不限";
        }

        /// <summary>
        /// 实时命中率（军事逻辑）：武器 i 对敌舰 enemyIndex 的当前预计命中率。
        /// 静对静（角精度散布 vs 杀伤圈）× 动对动（火控预测误差 vs 杀伤圈）。
        /// 目标在轨道上匀速运动也有预测误差（轨道曲线 ≠ 直线外推）→ 不可能 100%。
        /// </summary>
        private float ComputeHitRate(int weaponIndex, int enemyIndex)
        {
            if (_ship == null || enemyIndex < 0 || enemyIndex >= _enemies.Count) return 0f;
            var enemy = _enemies[enemyIndex];
            if (!enemy.Alive) return 0f;
            WeaponSpec weapon = GetWeaponSpec(weaponIndex);
            float dist = Vector3.Distance(_ship.Position, enemy.Position);

            // 目标杀伤半径（杀伤直径 / 2；1 SM = 1 世界单位测试缩放 → 0.5）
            float killRadius = weapon.Projectile.KillRadiusWorld;   // 直径→半径

            // 静对静命中率（散布圆 vs 杀伤圈）
            float staticHit = FireControl.ComputeStaticHitChance(weapon.AngularAccuracyDeg, dist, killRadius);

            // 动对动：目标轨道速度（线速度 = 角速度 × 半径）。
            // AngularSpeedForRadius 返回 弧度/游戏小时，须换算成 世界单位/秒（÷3600），
            // 与炮弹速度（世界单位/秒）同单位，否则目标速度被低估 3600 倍 → 命中率虚高。
            float targetSpeed = 0f;
            if (enemy.OrbitRadius > 0f)
                targetSpeed = MathF.Abs(ShipOrbit.AngularSpeedForRadius(enemy.OrbitRadius)) * enemy.OrbitRadius / 3600f;

            // 炮弹速度（世界单位/秒）：激光视为巨大 → 飞行时间≈0 → 动对动修正≈1
            float projSpeed = weapon.Projectile.IsLaser ? 1e9f : weapon.Projectile.SpeedWorld;

            return FireControl.ComputeDynamicHitChance(staticHit, targetSpeed, dist, projSpeed, killRadius);
        }

        /// <summary>发射指定武器（0=化学能近防炮 1=激光近防器 2=化学能火炮）</summary>
        private void FireWeapon(int weaponIndex)
        {
            if (_ship == null || _enemies.Count == 0) return;
            if (_targetIndex >= _enemies.Count || !_enemies[_targetIndex].Alive)
            {
                return;   // 目标无效：自由射击逻辑会自动换目标
            }
            WeaponSpec weapon = GetWeaponSpec(weaponIndex);
            // 舰船速度向量（用于炮弹速度加成）：伪物理轨道下 = 轨道切线方向 × 线速度
            // 线速度 = 角速度 × 半径；切线方向 = 相位角增加方向（顺/逆行由角速度符号决定）
            Vector3 shipVel = Vector3.Zero;
            if (_ship != null && _ship.Orbit != null && _ship.Orbit.Radius > 0.01f)
            {
                var basis = _ship.Orbit.Basis;
                float th = _ship.Orbit.Theta;
                Vector3 tangent = -MathF.Sin(th) * basis.U + MathF.Cos(th) * basis.V;
                tangent *= _ship.Orbit.AngularSpeed >= 0f ? 1f : -1f;
                float linearSpeed = MathF.Abs(_ship.Orbit.AngularSpeed) * _ship.Orbit.Radius;
                shipVel = tangent * linearSpeed;
            }

            // 敌舰速度向量（动对动提前量）：轨道切线方向 × 线速度（弧度/游戏小时 → 世界单位/秒）
            Vector3 targetVel = Vector3.Zero;
            var enemy = _enemies[_targetIndex];
            if (enemy.OrbitRadius > 0f)
            {
                var eBasis = OrbitBasis.FromNormal(enemy.OrbitNormal);
                Vector3 tangent = -MathF.Sin(enemy.OrbitAngle) * eBasis.U + MathF.Cos(enemy.OrbitAngle) * eBasis.V;
                float eSpeed = MathF.Abs(ShipOrbit.AngularSpeedForRadius(enemy.OrbitRadius)) * enemy.OrbitRadius / 3600f;
                targetVel = tangent * eSpeed;
            }

            _combat.Fire(weapon, _ship.Position, shipVel,
                enemy.Position, targetVel, _targetIndex, true);
            System.Diagnostics.Debug.WriteLine($"[Combat] 武器{weaponIndex} 发射 目标{_targetIndex} 距离{Vector3.Distance(_ship.Position, enemy.Position):F1}");
        }

        /// <summary>
        /// 判定鼠标是否点到战舰（屏幕投影距离判定，与行星悬停思路一致）
        /// </summary>
        private bool ShipHitTest(int screenX, int screenY)
        {
            if (_ship == null) return false;
            // 用"把船投到屏幕 + 像素距离"判定，与行星悬停同一套方法（已被验证可用、可靠）。
            var sp = _interaction.ProjectToScreen(_ship.Position);
            if (sp == null) return false;
            float pxDist = Vector2.Distance(new Vector2(screenX, screenY), new Vector2(sp.Value.X, sp.Value.Y));
            // 命中半径给大一点(45px)，船体小+相机可能较远,适当放宽更易点中
            bool hit = pxDist < 45f;
            return hit;
        }

        /// <summary>绘制</summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(6, 10, 24), 1.0f, 0);
            device.RasterizerState = _rasterState;

            // 科技树界面：独占绘制
            if (_techTree != null && _techTree.IsOpen)
            {
                _techTree.Draw(device);
                return;
            }

            // LLM 聊天面板：独占绘制
            if (_chatPanel != null && _chatPanel.IsOpen)
            {
                _chatPanel.Draw(device);
                return;
            }

            _celestialRenderer.Effect.View = _interaction.ViewMatrix;
            _celestialRenderer.Effect.Projection = _interaction.ProjectionMatrix;
            _celestialRenderer.Effect.World = Matrix.Identity;

            // 程序生成星空天空盒（恒星点 + 星座连线；画在场景最底层）
            if (_skybox != null)
            {
                Vector3 camPos = Matrix.Invert(_interaction.ViewMatrix).Translation;
                _skybox.Draw(device, _interaction.ViewMatrix, _interaction.ProjectionMatrix, camPos);
            }

            // 10 SAU 网格铺地（间距 10 SAU = 40 世界单位）
            DrawGrid10SAU(device);

            // XYZ 六条方向线（LOD：拉远 100 SAU 宽，拉近 1 SAU 宽）
            DrawAxisLines(device);

            // 轨道线
            _celestialRenderer.DrawOrbitLines(device);

            // 聚焦环
            _celestialRenderer.DrawFocusRing(device, Vector3.Zero);

            // 主天体特效
            DrawMainBody(device);

            // 卫星（无缝 LOD：相机接近的卫星用多面体渲染 T=40，远的用普通球）
            Vector3 camEye = Matrix.Invert(_interaction.ViewMatrix).Translation;
            foreach (var planet in _planets)
            {
                _celestialRenderer.DrawMoonOrbitLines(device, planet);
                foreach (var moon in planet.Moons)
                {
                    float moonDist = Vector3.Distance(camEye, moon.Position);
                    if (_moonGazeRenderer != null && moonDist < _moonGazeRenderer.SurfaceLodDistance * 3f)
                    {
                        _moonGazeRenderer.DrawWithView(device, _interaction.ViewMatrix, _interaction.ProjectionMatrix,
                            moon.Position, moon.Radius);
                    }
                    else
                    {
                        _celestialRenderer.DrawSphere(device, moon.Position, moon.Radius, moon.Color);
                    }
                }
            }

            // 行星（无缝 LOD：相机接近的行星用多面体渲染，远的用普通球）
            foreach (var planet in _planets)
            {
                float dist = Vector3.Distance(camEye, planet.Position);
                if (_gazeRenderer != null && dist < _gazeRenderer.SurfaceLodDistance * 3f)
                {
                    _gazeRenderer.DrawWithView(device, _interaction.ViewMatrix, _interaction.ProjectionMatrix,
                        planet.Position, planet.Radius);
                }
                else
                {
                    _celestialRenderer.DrawSphere(device, planet.Position, planet.Radius, planet.Color);
                }
            }

            // ============ 战舰 + 敌舰 + 弹道：批量线条绘制（一次 SetData，避免每帧多次分配卡顿） ============
            // 收集所有线条顶点到复用数组，最后一次性 RenderLineList
            var lines = _batchLineVerts;
            int lineCount = 0;

            // ===== 行星星座连线（把行星按轨道顺序连接，像星座图案） =====
            // 视觉：极淡的蓝线，仅提供"星座感"轮廓，不喧宾夺主
            if (_planets.Count >= 2)
            {
                var constellationColor = new Color(140, 170, 255, 40);
                for (int i = 0; i < _planets.Count - 1; i++)
                {
                    lineCount = AddLine(lines, lineCount,
                        _planets[i].Position, _planets[i + 1].Position, constellationColor);
                }
                // 首尾闭合（形成完整星座环）
                lineCount = AddLine(lines, lineCount,
                    _planets[_planets.Count - 1].Position, _planets[0].Position, constellationColor);
            }

            // ===== 轨道带标注（地球 LEO/MEO/GEO/HEO + 月球轨道带，换算自真实 km） =====
            // 换算公式：1 世界单位 = 地球半径 6371 km / 4 → 轨道半径(世界单位) = 距地心km × 4 / 6371
            if (_planets.Count > 0)
            {
                Vector3 earth = _planets[0].Position;
                // 地球轨道带（赤道平面，Y=0）：LEO/MEO/GEO/HEO
                DrawOrbitBandRing(lines, ref lineCount, earth, 4.10f, 5.25f, new Color(120, 220, 255, 90));   // LEO
                DrawOrbitBandRing(lines, ref lineCount, earth, 5.25f, 26.47f, new Color(150, 200, 255, 70));  // MEO
                DrawOrbitBandRing(lines, ref lineCount, earth, 26.47f, 26.47f, new Color(255, 220, 120, 160)); // GEO（单环高亮）
                DrawOrbitBandRing(lines, ref lineCount, earth, 26.47f, 52.95f, new Color(220, 180, 255, 60));  // HEO

                // 月球轨道带（绕各自卫星，按月球半径 1737 km = 1 世界单位换算）
                foreach (var planet in _planets)
                {
                    foreach (var moon in planet.Moons)
                    {
                        // 月球轨道半径(世界单位) = 距月心km / 1737
                        DrawOrbitBandRing(lines, ref lineCount, moon.Position, 1.03f, 1.12f, new Color(200, 220, 255, 70));  // LLO
                        DrawOrbitBandRing(lines, ref lineCount, moon.Position, 1.12f, 1.58f, new Color(180, 200, 255, 55));  // 中月
                        DrawOrbitBandRing(lines, ref lineCount, moon.Position, 1.58f, 3.15f, new Color(220, 180, 255, 45));  // 高月
                    }
                }
            }

            if (_ship != null)
            {
                Color shipColor = _shipSelected ? Color.Yellow : new Color(80, 220, 255);

                // 领航旗（细线，随船体比例缩小）
                lineCount = AddLine(lines, lineCount, _ship.Position, _ship.Position + new Vector3(0f, 1.2f, 0f),
                    _shipSelected ? Color.Yellow : Color.Orange);

                // 船体（100:1:1 细长星舰）
                _celestialRenderer.DrawShip(device, _ship.Position, 2.0f, shipColor);

                // SVG 旗帜（船顶，随船体比例缩小：宽 = 船长的 1/4）
                if (_flagTexture != null)
                {
                    Vector3 flagBase = _ship.Position + new Vector3(0f, 0.5f, 0f);
                    _celestialRenderer.DrawTexturedQuad(device, _flagTexture, flagBase, 0.5f, 0.26f);
                }

                // 选中：选择圈（32 段圆环）
                if (_shipSelected)
                {
                    const int ringSegs = 32;
                    float r = 3.2f;
                    var ringColor = new Color(255, 220, 80);
                    for (int i = 0; i < ringSegs; i++)
                    {
                        float a1 = i * MathF.PI * 2f / ringSegs;
                        float a2 = (i + 1) * MathF.PI * 2f / ringSegs;
                        lineCount = AddLine(lines, lineCount,
                            _ship.Position + new Vector3(MathF.Cos(a1) * r, 0.1f, MathF.Sin(a1) * r),
                            _ship.Position + new Vector3(MathF.Cos(a2) * r, 0.1f, MathF.Sin(a2) * r),
                            ringColor);
                    }

                    // 变轨目标指示（伪物理：目标是轨道参数，不是世界坐标点）
                    if (_showMoveTarget && _ship != null && _ship.TargetRadius.HasValue)
                    {
                        // 从宿主中心到目标半径方向画一条参考线（沿当前轨道平面 U 方向）
                        var basis = _ship.Orbit.Basis;
                        Vector3 host = _ship.HostPosition;
                        Vector3 refDir = basis.U;
                        Vector3 targetPos = host + refDir * _ship.TargetRadius.Value;
                        lineCount = AddLine(lines, lineCount, host, targetPos, new Color(255, 220, 80, 180));
                        float mr = 3f;
                        var mc = new Color(255, 220, 80, 220);
                        lineCount = AddLine(lines, lineCount, targetPos + new Vector3(-mr, 0.3f, 0f), targetPos + new Vector3(mr, 0.3f, 0f), mc);
                        lineCount = AddLine(lines, lineCount, targetPos + new Vector3(0f, 0.3f, -mr), targetPos + new Vector3(0f, 0.3f, mr), mc);
                    }
                }
            }

            // 敌舰（船体 + 血条）——仅军事地图显示（民事地图无敌人）
            if (!IsCivilianMap)
            {
                foreach (var enemy in _enemies)
                {
                    if (!enemy.Alive) continue;
                    _celestialRenderer.DrawShip(device, enemy.Position, 1.6f, new Color(255, 90, 90));
                    // 血条（随新船体比例缩小）：灰色底 + 绿色血
                    float w = 1.5f;
                    float ratio = Math.Clamp(enemy.Hp / enemy.MaxHp, 0f, 1f);
                    Vector3 basePos = enemy.Position + new Vector3(0f, 1.2f, 0f);
                    lineCount = AddLine(lines, lineCount, basePos, basePos + new Vector3(w, 0f, 0f), new Color(60, 60, 60));
                    if (ratio > 0f)
                        lineCount = AddLine(lines, lineCount, basePos, basePos + new Vector3(w * ratio, 0f, 0f), new Color(60, 200, 80));
                }
            }

            // 炮弹 / 激光——仅军事地图显示
            if (_combat != null && !IsCivilianMap)
            {
                foreach (var proj in _combat.Projectiles)
                {
                    if (proj.IsLaser)
                    {
                        // 持续激光束：主线（亮绿）+ 外发光（更宽淡绿双线）
                        lineCount = AddLine(lines, lineCount, proj.LaserOrigin, proj.LaserTarget, new Color(120, 255, 180, 240));
                        // 激光亮度随照射进度闪烁（持续照射感）
                        float pulse = 0.6f + 0.4f * MathF.Sin(proj.LaserDuration * 60f);
                        lineCount = AddLine(lines, lineCount,
                            proj.LaserOrigin + new Vector3(0f, 0.06f, 0f), proj.LaserTarget + new Vector3(0f, 0.06f, 0f),
                            new Color(60, 200, 120, (int)(140 * pulse)));
                    }
                    else
                    {
                        // 实体炮弹：放大绘制（战场尺度下清晰可见；杀伤判定用真实 KillRadius）
                        float drawR = 1.2f;
                        _celestialRenderer.DrawSphere(device, proj.Position, drawR, new Color(255, 220, 120));
                    }
                }
            }

            // ===== 飞船轨道预览（伪物理"铁路"：画出飞船当前轨道 + 目标轨道，3D 任意平面） =====
            if (_ship != null && !IsCivilianMap)
            {
                Vector3 host = _ship.HostPosition;
                DrawOrbitPreviewRing(lines, ref lineCount, host, _ship.Orbit.Radius, _ship.Orbit.Normal,
                    _ship.Selected ? new Color(120, 220, 255) : new Color(60, 120, 160), 48);
                // 变轨目标轨道（虚线感：用更亮颜色 + 较少段数）
                if (_ship.TargetRadius.HasValue && MathF.Abs(_ship.TargetRadius.Value - _ship.Orbit.Radius) > 0.5f)
                    DrawOrbitPreviewRing(lines, ref lineCount, host, _ship.TargetRadius.Value, _ship.Orbit.Normal,
                        new Color(255, 200, 80), 36);
                if (_ship.TargetNormal.HasValue)
                    DrawOrbitPreviewRing(lines, ref lineCount, host, _ship.Orbit.Radius, _ship.TargetNormal.Value,
                        new Color(255, 160, 120), 36);
            }

            // 一次性批量绘制所有线条
            if (lineCount > 0)
                RenderLineList(device, lines, lineCount);

            // UI
            DrawUI(device, (float)gameTime.ElapsedGameTime.TotalSeconds);
        }

        /// <summary>向批量线条数组追加一条线，返回新计数（超容量时忽略）</summary>
        private static int AddLine(VertexPositionColor[] buffer, int count, Vector3 a, Vector3 b, Color color)
        {
            if (count + 2 > buffer.Length) return count;   // 超出容量丢弃（防御）
            buffer[count] = new VertexPositionColor(a, color);
            buffer[count + 1] = new VertexPositionColor(b, color);
            return count + 2;
        }

        /// <summary>
        /// 画一条圆轨道预览线（3D 任意平面：由法向量 + 中心 + 半径定义）。
        /// 用批量线条数组，中心天体位置 host，法向量 normal，半径 radius，segmentCount 段。
        /// </summary>
        private static void DrawOrbitPreviewRing(VertexPositionColor[] buffer, ref int count,
            Vector3 host, float radius, Vector3 normal, Color color, int segmentCount)
        {
            if (radius <= 0.1f || segmentCount < 8) return;
            var basis = OrbitBasis.FromNormal(normal);
            for (int i = 0; i < segmentCount; i++)
            {
                float a0 = i * MathHelper.TwoPi / segmentCount;
                float a1 = (i + 1) * MathHelper.TwoPi / segmentCount;
                Vector3 p0 = host + radius * basis.At(a0);
                Vector3 p1 = host + radius * basis.At(a1);
                count = AddLine(buffer, count, p0, p1, color);
            }
        }

        /// <summary>
        /// 画轨道带（圆环）：innerRadius → outerRadius 两条同心圆（赤道平面，Y=0）。
        /// 用于标注 LEO/MEO/GEO/HEO 及月球轨道带（换算自真实 km）。
        /// </summary>
        private static void DrawOrbitBandRing(VertexPositionColor[] buffer, ref int count,
            Vector3 center, float innerRadius, float outerRadius, Color color)
        {
            const int segments = 48;
            if (innerRadius <= 0.05f) return;
            // 内环 + 外环（各画一个圆）
            DrawOrbitPreviewRing(buffer, ref count, center, innerRadius, Vector3.UnitY, color, segments);
            if (outerRadius > innerRadius + 0.05f)
                DrawOrbitPreviewRing(buffer, ref count, center, outerRadius, Vector3.UnitY, color, segments);
        }

        /// <summary>
        /// 构建天体系统网格：地块 = 100 SAU（400 世界单位）。
        /// 范围 = 最远轨道 + 一个轨道间距。
        /// 实心四边形宽线（1 SAU 宽，白色）：每条网格线是一个矩形条（2 三角形），
        /// 绕序统一，绘制时强制 CullNone 保证所有区域显示、无镂空。
        /// </summary>
        private void BuildGrid10SAU(GraphicsDevice device)
        {
            float spacing = 100f * CelestialConstants.SAU_TO_WORLD;   // 100 SAU = 400 世界单位
            float farthestOrbitSAU = 4500f + 4500f * Math.Max(0, _planets.Count - 1);
            float extent = (farthestOrbitSAU + 4500f) * CelestialConstants.SAU_TO_WORLD;
            // 关键修复：网格线与 XYZ 轴对齐——extent 必须向上取整到间距整数倍，
            // 否则最外网格线停在 -extent+(perDir-1)*spacing（比 extent 短），
            // 而轴画到 ±extent，两端差 88 单位导致网格与轴错位。
            extent = MathF.Ceiling(extent / spacing) * spacing;
            float halfW = CelestialConstants.SAU_TO_WORLD * 0.5f;    // 半宽 0.5 SAU
            // 关键修复：perDir 必须覆盖 -extent..+extent 完整范围（2*extent/spacing+1），
            // 之前 (extent/spacing)+1 导致最后一条线 pos≤0，正半轴（东南区域）完全没有网格线。
            int perDir = (int)(2f * extent / spacing) + 1;
            var c = Color.White;

            var verts = new System.Collections.Generic.List<VertexPositionColor>();
            for (int i = 0; i < perDir; i++)
            {
                float pos = -extent + i * spacing;   // 从 -extent 到 +extent 完整覆盖
                // X 方向线（Z 固定）：实心宽线
                AddSolidLine(verts, new Vector3(-extent, 0f, pos), new Vector3(extent, 0f, pos), halfW, c);
                // Z 方向线（X 固定）：实心宽线
                AddSolidLine(verts, new Vector3(pos, 0f, -extent), new Vector3(pos, 0f, extent), halfW, c);
            }

            // XYZ 六条方向线 + 三色圆环 → 独立 buffer（每帧按相机距离曲线重建宽度），不占网格 buffer。
            // 初始按近景宽度构建一次（首次绘制时会按当前距离重建）。
            RebuildAxisRing(device, halfW);

            _gridBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _gridBuffer.SetData(verts.ToArray());
            _gridLineCount = verts.Count / 3;   // TriangleList
        }

        /// <summary>
        /// 构建 XYZ 六条方向线 + 三色圆环到 _axisRingBuffer（半宽 halfW 参数化，供 LOD 曲线重建）。
        /// 六条方向线：±X/±Y/±Z 从原点出发到 ±extent；三色圆环：黄(XZ)/青(YZ)/品红(XY)，半径 = extent。
        /// </summary>
        private void RebuildAxisRing(GraphicsDevice device, float halfW)
        {
            if (device == null) return;
            float spacing = 100f * CelestialConstants.SAU_TO_WORLD;
            float farthestOrbitSAU = 4500f + 4500f * Math.Max(0, _planets.Count - 1);
            float extent = (farthestOrbitSAU + 4500f) * CelestialConstants.SAU_TO_WORLD;
            extent = MathF.Ceiling(extent / spacing) * spacing;

            var verts = _axisRingVerts;   // 复用列表，避免每帧 GC
            verts.Clear();

            // ===== XYZ 六条方向线 =====
            // 方位：X 轴（红）= 东/西（+X 东，-X 西）；Z 轴（蓝）= 北/南（-Z 北，+Z 南）；
            //       Y 轴（绿）= 信/炬（+Y 信，-Y 炬）
            var axisDirs = new (Vector3 dir, Color col)[]
            {
                (new Vector3(1f, 0f, 0f),  new Color(255, 70, 70)),   // +X 红 东
                (new Vector3(-1f, 0f, 0f), new Color(255, 70, 70)),   // -X 红 西
                (new Vector3(0f, 0f, -1f), new Color(70, 130, 255)),  // -Z 蓝 北
                (new Vector3(0f, 0f, 1f),  new Color(70, 130, 255)),  // +Z 蓝 南
                (new Vector3(0f, 1f, 0f),  new Color(70, 255, 70)),   // +Y 绿 信
                (new Vector3(0f, -1f, 0f), new Color(70, 255, 70)),   // -Y 绿 炬
            };
            foreach (var (dir, col) in axisDirs)
                AddSolidBox(verts, Vector3.Zero, dir * extent, halfW, col);

            // ===== 三色大圆环 =====
            int ringSegments = 64;
            float ringR = extent;
            // 黄色：XZ 平面（Y=0）
            for (int i = 0; i < ringSegments; i++)
            {
                float a1 = i * MathHelper.TwoPi / ringSegments;
                float a2 = (i + 1) * MathHelper.TwoPi / ringSegments;
                Vector3 p1 = new Vector3(MathF.Cos(a1) * ringR, 0f, MathF.Sin(a1) * ringR);
                Vector3 p2 = new Vector3(MathF.Cos(a2) * ringR, 0f, MathF.Sin(a2) * ringR);
                AddSolidBox(verts, p1, p2, halfW, new Color(255, 255, 0));
            }
            // 青色：YZ 平面（X=0）
            for (int i = 0; i < ringSegments; i++)
            {
                float a1 = i * MathHelper.TwoPi / ringSegments;
                float a2 = (i + 1) * MathHelper.TwoPi / ringSegments;
                Vector3 p1 = new Vector3(0f, MathF.Cos(a1) * ringR, MathF.Sin(a1) * ringR);
                Vector3 p2 = new Vector3(0f, MathF.Cos(a2) * ringR, MathF.Sin(a2) * ringR);
                AddSolidBox(verts, p1, p2, halfW, new Color(0, 255, 255));
            }
            // 品红：XY 平面（Z=0）
            for (int i = 0; i < ringSegments; i++)
            {
                float a1 = i * MathHelper.TwoPi / ringSegments;
                float a2 = (i + 1) * MathHelper.TwoPi / ringSegments;
                Vector3 p1 = new Vector3(MathF.Cos(a1) * ringR, MathF.Sin(a1) * ringR, 0f);
                Vector3 p2 = new Vector3(MathF.Cos(a2) * ringR, MathF.Sin(a2) * ringR, 0f);
                AddSolidBox(verts, p1, p2, halfW, new Color(255, 0, 255));
            }

            // 复用 buffer：容量不足才重建，否则 SetData 覆盖
            if (_axisRingBuffer == null || _axisRingCapacity < verts.Count)
            {
                _axisRingBuffer?.Dispose();
                _axisRingBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
                _axisRingCapacity = verts.Count;
            }
            _axisRingBuffer.SetData(verts.ToArray());
            _axisRingLineCount = verts.Count / 3;   // TriangleList
        }

        /// <summary>
        /// 立体方柱：线段 a→b 展开成正方形截面的方柱（4 个侧面 × 2 三角形 = 12 三角形）。
        /// 用于 XYZ 坐标轴：任意方向（含垂直 Y 轴）都可用，法线自动选择。
        /// 半宽 halfW 为截面边长的一半（截面 = 2*halfW 的正方形）。
        /// </summary>
        private static void AddSolidBox(System.Collections.Generic.List<VertexPositionColor> verts,
            Vector3 a, Vector3 b, float halfWidth, Color color)
        {
            Vector3 dir = b - a;
            float len = dir.Length();
            if (len < 0.001f) return;
            dir /= len;
            // 选一个与 dir 不平行的参考轴（dir 竖直时用 Right），保证 cross 有效
            Vector3 refAxis = Math.Abs(dir.Y) < 0.9f ? Vector3.Up : Vector3.Right;
            Vector3 n1 = Vector3.Normalize(Vector3.Cross(dir, refAxis));
            Vector3 n2 = Vector3.Normalize(Vector3.Cross(dir, n1));
            Vector3 o1 = n1 * halfWidth;
            Vector3 o2 = n2 * halfWidth;

            // 端点 a 的 4 角（逆时针）：(-o1-o2, +o1-o2, +o1+o2, -o1+o2)
            Vector3 a0 = a - o1 - o2;
            Vector3 a1 = a + o1 - o2;
            Vector3 a2 = a + o1 + o2;
            Vector3 a3 = a - o1 + o2;
            // 端点 b 的 4 角
            Vector3 b0 = b - o1 - o2;
            Vector3 b1 = b + o1 - o2;
            Vector3 b2 = b + o1 + o2;
            Vector3 b3 = b - o1 + o2;

            // 4 个侧面（每个 2 三角形；CullNone 下绕序无碍）
            AddQuad(verts, a0, a1, b1, b0, color);
            AddQuad(verts, a1, a2, b2, b1, color);
            AddQuad(verts, a2, a3, b3, b2, color);
            AddQuad(verts, a3, a0, b0, b3, color);
        }

        /// <summary>四边形（2 三角形）辅助：p0→p1→p2→p3 顺序</summary>
        private static void AddQuad(System.Collections.Generic.List<VertexPositionColor> verts,
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color color)
        {
            verts.Add(new VertexPositionColor(p0, color));
            verts.Add(new VertexPositionColor(p1, color));
            verts.Add(new VertexPositionColor(p2, color));
            verts.Add(new VertexPositionColor(p0, color));
            verts.Add(new VertexPositionColor(p2, color));
            verts.Add(new VertexPositionColor(p3, color));
        }

        /// <summary>实心宽线：线段 a→b 展开成矩形条（2 三角形，绕序一致）</summary>
        private static void AddSolidLine(System.Collections.Generic.List<VertexPositionColor> verts,
            Vector3 a, Vector3 b, float halfWidth, Color color)
        {
            Vector3 dir = b - a;
            float len = dir.Length();
            if (len < 0.001f) return;
            dir /= len;
            Vector3 normal = Vector3.Normalize(Vector3.Cross(dir, Vector3.Up));
            Vector3 off = normal * halfWidth;
            Vector3 p0 = a - off, p1 = a + off, p2 = b + off, p3 = b - off;
            // 统一绕序（逆时针）：p0→p1→p2 和 p0→p2→p3
            verts.Add(new VertexPositionColor(p0, color));
            verts.Add(new VertexPositionColor(p1, color));
            verts.Add(new VertexPositionColor(p2, color));
            verts.Add(new VertexPositionColor(p0, color));
            verts.Add(new VertexPositionColor(p2, color));
            verts.Add(new VertexPositionColor(p3, color));
        }

        /// <summary>绘制天体系统网格（TriangleList 实心宽线，CullNone 保证全显示）</summary>
        private void DrawGrid10SAU(GraphicsDevice device)
        {
            if (_gridBuffer == null) return;
            _celestialRenderer.Effect.World = Matrix.Identity;
            _celestialRenderer.Effect.VertexColorEnabled = true;
            device.RasterizerState = RasterizerState.CullNone;   // 强制不剔除，所有区域/面都显示
            device.SetVertexBuffer(_gridBuffer);
            foreach (var pass in _celestialRenderer.Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _gridLineCount);
            }
        }

        /// <summary>
        /// 绘制 XYZ 六条方向线 + 三色圆环，带曲线 LOD：
        /// 相机距离 ≤ AxisNearDist → 宽度 1 SAU；≥ AxisFarDist → 宽度 10 SAU；
        /// 中间用 smoothstep 曲线平滑过渡（宽度只随距离缓慢变化，避免跳变）。
        /// </summary>
        private void DrawAxisLines(GraphicsDevice device)
        {
            if (_axisRingBuffer == null) return;

            // 宽度曲线：距离 → [0,1] → smoothstep → 宽度（SAU）
            float dist = _interaction.CameraDistance;
            float t = MathHelper.Clamp((dist - AxisNearDist) / (AxisFarDist - AxisNearDist), 0f, 1f);
            float smooth = t * t * (3f - 2f * t);   // smoothstep 曲线
            float widthSAU = AxisNearWidthSAU + (AxisFarWidthSAU - AxisNearWidthSAU) * smooth;
            float halfW = widthSAU * CelestialConstants.SAU_TO_WORLD * 0.5f;

            // 宽度变化超过阈值才重建（避免每帧 SetData 卡顿）
            if (Math.Abs(halfW - _lastAxisWidth) > 0.02f)
            {
                RebuildAxisRing(device, halfW);
                _lastAxisWidth = halfW;
            }

            _celestialRenderer.Effect.World = Matrix.Identity;
            _celestialRenderer.Effect.VertexColorEnabled = true;
            device.RasterizerState = RasterizerState.CullNone;
            device.SetVertexBuffer(_axisRingBuffer);
            foreach (var pass in _celestialRenderer.Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _axisRingLineCount);
            }
        }

        /// <summary>
        /// 六个天寰标签（北/南/西/东/信上/炬下）：
        /// 3D 位置 = 轴尽头（extent）再远一个轨道间距（4500 SAU），投影到屏幕 billboard 绘制（始终朝向相机）。
        /// 字号 = 300 SAU 世界尺寸投影（1 SAU 太小不可见，300 SAU 随距离缩放、拉远拉近都清晰）。
        /// </summary>
        private void DrawAxisLabels(GraphicsDevice device)
        {
            if (_axisRingBuffer == null) return;   // 用轴 buffer 是否构建过作标记
            // 轴尽头（与 BuildGrid10SAU 的 extent 一致：最远轨道 + 一个轨道间距，已对齐间距）
            float spacing = 100f * CelestialConstants.SAU_TO_WORLD;
            float farthestOrbitSAU = 4500f + 4500f * Math.Max(0, _planets.Count - 1);
            float extent = (farthestOrbitSAU + 4500f) * CelestialConstants.SAU_TO_WORLD;
            extent = MathF.Ceiling(extent / spacing) * spacing;
            // 再远一个轨道间距（729 SAU）
            float labelDist = extent + 4500f * CelestialConstants.SAU_TO_WORLD;
            // 字号的世界长度：300 SAU（字体在 3D 世界里占据 300 SAU）
            float fontWorld = 300f * CelestialConstants.SAU_TO_WORLD;

            foreach (var (name, dir, color) in AxisLabels)
            {
                Vector3 pos = dir * labelDist;
                var screen = _interaction.ProjectToScreen(pos);
                if (screen == null) continue;
                // 字号的屏幕像素：pos 与 pos+dir*fontWorld 两点的投影距离
                var screenFar = _interaction.ProjectToScreen(pos + dir * fontWorld);
                if (screenFar == null) continue;
                float fontSize = Vector2.Distance(new Vector2(screen.Value.X, screen.Value.Y),
                                                  new Vector2(screenFar.Value.X, screenFar.Value.Y));
                if (fontSize < 2f) continue;   // 太远/在背后，跳过
                // 纹理 2x 超采样：创建时字号×2，绘制时缩回一半 → 这里以 fontSize 作为目标高度
                var tex = GetOrCreateTextTexture(name, color);
                if (tex == null) continue;
                int drawH = Math.Max(12, (int)fontSize);   // 最小 12px，保证可见
                int drawW = Math.Max(1, (int)(tex.Width * (float)drawH / Math.Max(1, tex.Height)));
                _spriteBatch.Draw(tex,
                    new Rectangle((int)screen.Value.X - drawW / 2, (int)screen.Value.Y - drawH / 2, drawW, drawH),
                    Color.White);
            }
        }

        /// <summary>绘制主天体特效</summary>
        private void DrawMainBody(GraphicsDevice device)
        {
            float radius = GetMainBodyRadius();
            Color mainColor = GetMainBodyColor();
            Vector3 pos = Vector3.Zero;

            // 恒星光晕（更真实：加法混合发光 + 亮内核 + 星芒，不画实心白球）
            if (IsStar(_mainBodyType))
            {
                float glowScale = IsGiant(_mainBodyType) ? 1.5f : 1f;
                Color glowColor = GetGlowColor();
                // 外层光晕：加法混合（真正的发光感，不是实心球）
                device.BlendState = BlendState.Additive;
                for (int i = 3; i >= 1; i--)
                {
                    float glowR = radius * (1f + i * 0.5f) * glowScale;
                    _celestialRenderer.DrawSphere(device, pos, glowR, new Color(glowColor, 24));
                }
                // 中层紧贴光晕（更亮）
                _celestialRenderer.DrawSphere(device, pos, radius * 1.15f * glowScale, new Color(glowColor, 55));
                device.BlendState = BlendState.Opaque;
                // 表面主体（主色，不透明）
                _celestialRenderer.DrawSphere(device, pos, radius, mainColor);
                // 亮内核（叠加，亮而不实——不是白球）
                device.BlendState = BlendState.Additive;
                _celestialRenderer.DrawSphere(device, pos, radius * 0.5f, new Color(255, 255, 240, 180));
                device.BlendState = BlendState.Opaque;
                // 星芒（十字亮线，恒星标志）
                DrawStarCross(device, pos, radius * 1.8f, glowColor);
            }
            // 非恒星主体球体（黑洞不画：事件视界已由 BlackHoleRenderer 绘制）
            else if (!IsBlackHole(_mainBodyType))
            {
                _celestialRenderer.DrawSphere(device, pos, radius, mainColor);
            }

            // 黑洞吸积盘（三吸积盘引力透镜效果）
            if (IsBlackHole(_mainBodyType))
            {
                if (_blackHoleRenderer != null)
                {
                    _blackHoleRenderer.Draw(device, _interaction.ViewMatrix, _interaction.ProjectionMatrix,
                        pos, radius, _interaction.CameraTiltAngle);
                }
                else
                {
                    DrawAccretionDisk(device, pos, radius);   // 兜底：未构建时用旧的线框吸积盘
                }
            }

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

            // 主天体球体已在恒星分支/非恒星分支绘制（黑洞不画：事件视界已由 BlackHoleRenderer 绘制）
        }

        private float GetMainBodyRadius()
        {
            // 半径比例：恒星 100 SAU = 400 世界单位（1 SAU = 4 世界单位）
            if (IsGiant(_mainBodyType)) return 100f * CelestialConstants.SAU_TO_WORLD;
            if (IsBlackHole(_mainBodyType)) return 3f;   // 黑洞：事件视界极小（半径不按恒星比例，吸积盘才是主体）
            // 中子星/脉冲星等致密星：大小与太阳一致（100 SAU）
            // （用户设定：中子星、脉冲星大小和太阳一致）
            if (_mainBodyType == CelestialBodyType.NeutronStar ||
                _mainBodyType == CelestialBodyType.Pulsar ||
                _mainBodyType == CelestialBodyType.WhiteDwarf ||
                _mainBodyType == CelestialBodyType.StrangeStar) return 100f * CelestialConstants.SAU_TO_WORLD;
            return 100f * CelestialConstants.SAU_TO_WORLD;   // 普通恒星同比例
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

        /// <summary>
        /// 恒星十字星芒（四向亮线，从中心向外放射，模拟星光衍射）。
        /// 中心亮、末端淡，加法混合观感。
        /// </summary>
        private void DrawStarCross(GraphicsDevice device, Vector3 center, float halfLen, Color color)
        {
            // 四条射线（±X、±Z 平面内；+Y 方向也来一条 → 十字 + 竖线更立体）
            var verts = new VertexPositionColor[12];
            Color bright = new Color(color, 220);
            Color fade = new Color(color, 20);
            // X 轴双向
            verts[0] = new VertexPositionColor(center + new Vector3(-halfLen, 0f, 0f), fade);
            verts[1] = new VertexPositionColor(center, bright);
            verts[2] = new VertexPositionColor(center, bright);
            verts[3] = new VertexPositionColor(center + new Vector3(halfLen, 0f, 0f), fade);
            // Z 轴双向
            verts[4] = new VertexPositionColor(center + new Vector3(0f, 0f, -halfLen), fade);
            verts[5] = new VertexPositionColor(center, bright);
            verts[6] = new VertexPositionColor(center, bright);
            verts[7] = new VertexPositionColor(center + new Vector3(0f, 0f, halfLen), fade);
            // Y 轴双向（竖直）
            verts[8] = new VertexPositionColor(center + new Vector3(0f, -halfLen, 0f), fade);
            verts[9] = new VertexPositionColor(center, bright);
            verts[10] = new VertexPositionColor(center, bright);
            verts[11] = new VertexPositionColor(center + new Vector3(0f, halfLen, 0f), fade);
            RenderLineList(device, verts, 6);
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
        // 复用线条 buffer（避免每帧 new/Dispose VertexBuffer 导致卡顿）
        private VertexBuffer _lineBuffer;
        private int _lineBufferCapacity;

        // 批量线条顶点池（每帧收集所有线条，一次 SetData）
        private readonly VertexPositionColor[] _batchLineVerts = new VertexPositionColor[512];

        // 10 SAU 网格（预建 buffer）
        private VertexBuffer _gridBuffer;
        private int _gridLineCount;

        // XYZ 六条方向线 + 三色圆环（合并 buffer，每帧按相机距离用曲线平滑重建宽度：
        // 近景 1 SAU → 远景 10 SAU，smoothstep 过渡）
        private VertexBuffer _axisRingBuffer;
        private int _axisRingCapacity;
        private int _axisRingLineCount;
        private float _lastAxisWidth = -1f;   // 上次构建的宽度，变化超过阈值才重建（避免每帧 SetData）
        // 宽度曲线参数（相机距离，世界单位）
        private const float AxisNearDist = 2000f;   // 距离 ≤ 此值：宽度 = 1 SAU
        private const float AxisFarDist = 8000f;    // 距离 ≥ 此值：宽度 = 10 SAU
        private const float AxisNearWidthSAU = 1f;
        private const float AxisFarWidthSAU = 10f;
        // 复用顶点列表（避免每帧 GC 分配）
        private readonly System.Collections.Generic.List<VertexPositionColor> _axisRingVerts =
            new System.Collections.Generic.List<VertexPositionColor>();

        // XYZ 六方向天寰标签（3D 位置，投影到屏幕 billboard 绘制）
        // 方位分配（默认相机在 +Z 高处看向原点：屏幕右=+X 东，屏幕上方=远处=-Z 北）：
        //   X 轴（红）= 东/西；Z 轴（蓝）= 北/南（-Z 北，+Z 南）；Y 轴（绿）= 信/炬
        private static readonly (string Name, Vector3 Dir, Color Color)[] AxisLabels = new[]
        {
            ("东天寰", new Vector3(1f, 0f, 0f),  new Color(255, 70, 70)),    // +X 红 东（屏幕右）
            ("西天寰", new Vector3(-1f, 0f, 0f), new Color(255, 70, 70)),    // -X 红 西（屏幕左）
            ("北天寰", new Vector3(0f, 0f, -1f), new Color(70, 130, 255)),   // -Z 蓝 北（屏幕上方/远处）
            ("南天寰", new Vector3(0f, 0f, 1f),  new Color(70, 130, 255)),   // +Z 蓝 南（屏幕下方/近处）
            ("信天寰", new Vector3(0f, 1f, 0f),  new Color(70, 255, 70)),    // +Y 绿 信
            ("炬天寰", new Vector3(0f, -1f, 0f), new Color(70, 255, 70)),    // -Y 绿 炬
        };

        private void RenderLineList(GraphicsDevice device, VertexPositionColor[] verts, int count)
        {
            // 复用 buffer：容量不足才重建，否则直接 SetData 覆盖（大幅减少 GPU 分配）
            if (_lineBuffer == null || _lineBufferCapacity < verts.Length)
            {
                _lineBuffer?.Dispose();
                _lineBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Length, BufferUsage.None);
                _lineBufferCapacity = verts.Length;
            }
            _lineBuffer.SetData(verts);
            device.SetVertexBuffer(_lineBuffer);
            _celestialRenderer.Effect.VertexColorEnabled = true;
            _celestialRenderer.Effect.LightingEnabled = false;
            // 关键修复：线条顶点已经是世界坐标，必须把 World 强制设为 Identity。
            // 之前没设，导致画线时用了上一次 DrawSphere/DrawShip 残留的世界矩阵，
            // 线(黄圈/目标线/*号)全被错误缩放/平移，飘到和实际位置不符的地方。
            _celestialRenderer.Effect.World = Matrix.Identity;
            device.RasterizerState = _rasterState;
            foreach (var pass in _celestialRenderer.Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.LineList, 0, count);
            }
            _celestialRenderer.Effect.VertexColorEnabled = false;
        }

        /// <summary>UI绘制</summary>
        /// <summary>绘制顶部按钮栏（橙色风格，与主菜单一致）</summary>
        private void DrawTopButtons(GraphicsDevice device)
        {
            if (_topButtonRects == null) return;
            for (int i = 0; i < _topButtonRects.Length; i++)
            {
                Rectangle rect = _topButtonRects[i];
                bool hover = _topButtonHovered[i];

                // 第0个按钮：切换按钮，当前模式高亮（民事=民事地图，军事=军事地图）
                string label = TopButtonLabels[i];
                if (i == 0)
                    label = IsCivilianMap ? "民事地图" : "军事地图";

                Color bg, fg;
                if (i == 0)
                {
                    // 切换按钮：当前激活的模式用橙色底，否则黑底橙边
                    bool active = (i == 0);   // 切换按钮总是"激活"态（显示当前模式）
                    bg = hover || active ? Color.Orange : Color.Black;
                    fg = hover || active ? Color.Black : Color.Orange;
                }
                else
                {
                    bg = hover ? Color.Orange : Color.Black;
                    fg = hover ? Color.Black : Color.Orange;
                }

                _spriteBatch.Draw(_whiteTexture, rect, bg);
                // 橙色边框
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, 2), Color.Orange);
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - 2, rect.Width, 2), Color.Orange);
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, 2, rect.Height), Color.Orange);
                _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - 2, rect.Y, 2, rect.Height), Color.Orange);

                // 文字居中（用纹理实际尺寸计算偏移，保证水平/垂直都居中）
                // Draw 用白色着色，让纹理本色（橙色文字）完整显示；用 fg 会"橙×橙"偏红
                // 纹理是 2x 超采样，绘制缩回一半
                var labelTex = GetOrCreateTextTexture(label, fg);
                if (labelTex != null)
                {
                    float tx = rect.X + (rect.Width - labelTex.Width / 2f) / 2f;
                    float ty = rect.Y + (rect.Height - labelTex.Height / 2f) / 2f;
                    _spriteBatch.Draw(labelTex,
                        new Rectangle((int)tx, (int)ty, labelTex.Width / 2, labelTex.Height / 2),
                        Color.White);
                }
            }
        }

        /// <summary>战斗测试 UI：命中率档位/武器/目标/日志</summary>
        private void DrawCombatUI(GraphicsDevice device)
        {
            if (_combat == null) return;
            var viewport = device.Viewport;

            // 标题（含锁敌模式）
            string mode = _manualTargeting ? "手动锁敌" : "自由射击";
            DrawTextUI(device, $"⚔ 战斗 (T: 开关) | {mode}", viewport.Width / 2 - 140, viewport.Height - 175, Color.Orange);

            // 授权开火命中率下拉（五武器，武器按钮上方横排）
            if (_weaponLockRects != null)
            {
                for (int i = 0; i < _weaponLockRects.Length; i++)
                {
                    bool on = _combat.WeaponHitRateLock[i];
                    string label = GetAuthorizeFireLabel(i);
                    DrawCombatButton(device, _weaponLockRects[i], label, on, false);
                }
            }

            // 武器（5 门）——开火/停火状态 + 预计命中率
            if (_weaponRects != null)
            {
                for (int i = 0; i < _weaponRects.Length; i++)
                {
                    bool firing = _combat.WeaponFiring[i];
                    // 实时预计命中率（对当前锁定目标，火控计算）
                    float hitRate = ComputeHitRate(i, _targetIndex);
                    string label = firing
                        ? $"● {GetWeaponName(i)} 预计命中 {hitRate * 100f:F0}%"
                        : $"○ {GetWeaponName(i)} 预计命中 {hitRate * 100f:F0}%";
                    DrawCombatButton(device, _weaponRects[i], label, firing, false);
                }
            }

            // 敌舰列表（含血条，手动锁敌时高亮当前目标）
            if (_enemyRects != null)
            {
                for (int i = 0; i < _enemyRects.Length && i < _enemies.Count; i++)
                {
                    bool selected = _manualTargeting && i == _targetIndex;
                    string label = _enemies[i].Alive
                        ? $"{_enemies[i].Name} HP {_enemies[i].Hp:F0}/{_enemies[i].MaxHp:F0}"
                        : $"{_enemies[i].Name} 已毁";
                    DrawCombatButton(device, _enemyRects[i], label, selected, !_enemies[i].Alive);
                }
            }

            // 战斗日志（右下角）
            int ly = viewport.Height - 40 - _combat.Log.Count * 18;
            for (int i = 0; i < _combat.Log.Count; i++)
                DrawTextUI(device, _combat.Log[i], 20, ly + i * 18, new Color(200, 220, 255));
        }

        /// <summary>绘制战斗面板按钮（选中金色、禁用灰色）</summary>
        private void DrawCombatButton(GraphicsDevice device, Rectangle rect, string label, bool selected, bool disabled)
        {
            Color bg = disabled ? new Color(40, 40, 45) : (selected ? new Color(120, 90, 20) : new Color(25, 32, 52));
            Color border = disabled ? new Color(70, 70, 70) : (selected ? Color.Gold : Color.Orange);
            _spriteBatch.Draw(_whiteTexture, rect, bg);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, 1), border);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - 1, rect.Width, 1), border);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, 1, rect.Height), border);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - 1, rect.Y, 1, rect.Height), border);
            Color fg = disabled ? new Color(120, 120, 120) : (selected ? Color.Gold : Color.White);
            DrawTextUI(device, label, rect.X + 8, rect.Y + 5, fg);
        }

        private void DrawUI(GraphicsDevice device, float dt)
        {
            var viewport = device.Viewport;
            _spriteBatch.Begin();

            // 顶部按钮栏
            DrawTopButtons(device);

            // 右侧天体菜单（显示星系内所有天体，点击跟随）
            DrawSideMenu(device);

            // 战斗测试 UI（T 键开关）——仅军事地图显示武器/目标系统
            if (_combatUIVisible && !IsCivilianMap)
                DrawCombatUI(device);

            // 主天体名称（左上角，按钮栏下方）
            string title = $"{GetBodyLabel()} - {_planets.Count} 颗行星 | 缩放 {_currentZoomScale:F2}x";
            DrawTextUI(device, title, 20, 60, Color.White);

            // 多面体 T 频率 + 六边形几何信息（左中侧显示）
            // T = 频率²，面数 = 10T+2（五边形固定 12 + 六边形 10T-10），顶点数 = 10T+4
            // 现实尺寸换算：假设行星半径为地球半径（6371 km = 4 世界单位）
            //   边长(米) = AvgEdgeArc × 6,371,000；面积(米²) = AvgFaceArea × 6,371,000²
            if (_gazeRenderer != null || _moonGazeRenderer != null)
            {
                const double EarthRadiusM = 6371000.0;
                string tInfo = "";
                if (_gazeRenderer != null)
                {
                    double pEdgeM = _gazeRenderer.AvgEdgeArc * EarthRadiusM;
                    double pEdgeCm = pEdgeM * 100.0;
                    double pAreaM2 = _gazeRenderer.AvgFaceArea * EarthRadiusM * EarthRadiusM;
                    double pAreaCm2 = pAreaM2 * 10000.0;
                    tInfo += $"行星 T: {_gazeRenderer.Frequency}  ( T={_gazeRenderer.TValue}, 面={_gazeRenderer.FaceCount}, 点={_gazeRenderer.VertexCount} )";
                    tInfo += $"\n六边形每边 ≈ {Sci(pEdgeM)} m  ( {Sci(pEdgeCm)} cm )";
                    tInfo += $"\n六边形面积 ≈ {Sci(pAreaM2)} m² ( {Sci(pAreaCm2)} cm² )";
                }
                if (_moonGazeRenderer != null)
                {
                    double mEdgeM = _moonGazeRenderer.AvgEdgeArc * EarthRadiusM;
                    double mEdgeCm = mEdgeM * 100.0;
                    double mAreaM2 = _moonGazeRenderer.AvgFaceArea * EarthRadiusM * EarthRadiusM;
                    double mAreaCm2 = mAreaM2 * 10000.0;
                    tInfo += $"\n卫星 T: {_moonGazeRenderer.Frequency}  ( T={_moonGazeRenderer.TValue}, 面={_moonGazeRenderer.FaceCount}, 点={_moonGazeRenderer.VertexCount} )";
                    tInfo += $"\n六边形每边 ≈ {Sci(mEdgeM)} m  ( {Sci(mEdgeCm)} cm )";
                    tInfo += $"\n六边形面积 ≈ {Sci(mAreaM2)} m² ( {Sci(mAreaCm2)} cm² )";
                }
                tInfo += $"\n按地球半径 (6371 km) 估算";
                DrawTextUI(device, tInfo, 20, viewport.Height * 0.35f, new Color(150, 200, 255));
            }

            // XYZ 六方向天寰标签（billboard 朝向相机，位置 = 轴尽头 + 一个轨道间距）
            DrawAxisLabels(device);

            // ===== 战舰调试信息（始终显示，方便定位"船动不动"）======
            // 性能：速度/位置每帧变会导致每帧重新生成文字纹理（GDI+ 极慢）——降频到 0.2 秒刷新一次
            if (_ship != null)
            {
                _dbgTextTimer -= dt;
                if (_dbgTextTimer <= 0f)
                {
                    _dbgTextTimer = 1.0f;   // 每 1 秒刷新一次（GDI+ 生成纹理慢，避免移动时周期性卡顿）
                    string dbg = $"船: 选中={(_shipSelected ? "是" : "否")} 变轨中={(_ship.IsManeuvering ? "是" : "否")}";
                    dbg += $"\n轨道半径={_ship.Orbit.Radius:F1}  相位={_ship.Orbit.Theta * 57.2958f:F1}°";
                    dbg += $"\n平面法线=({_ship.Orbit.Normal.X:F2},{_ship.Orbit.Normal.Y:F2},{_ship.Orbit.Normal.Z:F2})";
                    dbg += $"\n位置=({_ship.Position.X:F1},{_ship.Position.Y:F1},{_ship.Position.Z:F1})";
                    dbg += $"\n{_dbgLastClickState}";
                    _dbgTexture = GetOrCreateTextTexture(dbg, new Color(255, 220, 120));
                }
                if (_dbgTexture != null)
                    _spriteBatch.Draw(_dbgTexture,
                        new Rectangle(20, 50, _dbgTexture.Width / 2, _dbgTexture.Height / 2),
                        new Color(255, 220, 120));

                // ===== 逻辑位置投影标记：在屏幕上画一个品红十字，标出"判定用的位置"在哪 =====
                // 如果这个十字和你看到的盒体船不重合 → 渲染位置 ≠ 逻辑位置（位置脱节的真凶）
                var lp = _interaction.ProjectToScreen(_ship.Position);
                if (lp != null)
                {
                    float sx = lp.Value.X, sy = lp.Value.Y;
                    var mc = new Color(255, 0, 255);
                    // 横线 + 竖线（用白色小方块拼）
                    _spriteBatch.Draw(_whiteTexture, new Rectangle((int)sx - 8, (int)sy - 1, 16, 2), mc);
                    _spriteBatch.Draw(_whiteTexture, new Rectangle((int)sx - 1, (int)sy - 8, 2, 16), mc);
                    DrawTextUI(device, "逻辑位置", sx + 10, sy - 8, mc);
                }
            }

            // 选中战舰的状态提示（右上提示“如何让船动”）
            if (_shipSelected && _ship != null)
            {
                if (!_ship.HasTarget)
                    DrawTextUI(device, "已选中 - 请右键点远一点的地方下达移动", viewport.Width - 360, 20, new Color(255, 220, 120));
            }
            else if (_hintMoveNeedsSelect)
            {
                DrawTextUI(device, "请先用左键点选战舰", viewport.Width - 360, 20, new Color(255, 120, 120));
            }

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
            string controls = "左键: 选中战舰 | 右键: 变轨(目标半径) | Q/E: 升降轨道 | C/V: 极地/赤道 | R: 复位 | 滚轮: 缩放 | ESC: 返回";
            DrawTextUI(device, controls, 20, viewport.Height - 40, new Color(180, 180, 180));

            _spriteBatch.End();
        }

        private void DrawTextUI(GraphicsDevice device, string text, float x, float y, Color color)
        {
            var texture = GetOrCreateTextTexture(text, color);
            if (texture != null)
            {
                // 纹理是 2x 超采样，绘制时缩回一半（平滑抗锯齿）
                _spriteBatch.Draw(texture,
                    new Rectangle((int)x, (int)y, texture.Width / 2, texture.Height / 2),
                    color);
            }
        }

        /// <summary>
        /// 科学计数法格式化（大数字友好显示）：12345 → "1.23×10⁴"；< 10 万直接用千位分隔整数。
        /// </summary>
        private static string Sci(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "—";
            double abs = Math.Abs(v);
            if (abs < 1e-9) return "0";
            // 小于 10 亿：千位分隔整数（如 632,000 / 63,200,000）；更大：标准科学计数法
            if (abs < 1000000000) return v.ToString("N0");
            int exp = (int)Math.Floor(Math.Log10(abs));
            double mant = v / Math.Pow(10, exp);
            string mantStr = mant >= 100 ? mant.ToString("F0") : (mant >= 10 ? mant.ToString("F1") : mant.ToString("F2"));
            return mantStr + "×10" + Sup(exp);
        }

        /// <summary>整数 → 上标数字（⁰¹²³⁴⁵⁶⁷⁸⁹）</summary>
        private static string Sup(int n)
        {
            string s = n.ToString();
            string sup = "";
            foreach (char c in s)
            {
                sup += c switch
                {
                    '0' => "⁰", '1' => "¹", '2' => "²", '3' => "³", '4' => "⁴",
                    '5' => "⁵", '6' => "⁶", '7' => "⁷", '8' => "⁸", '9' => "⁹",
                    _ => c.ToString(),
                };
            }
            return sup;
        }

        private Texture2D GetOrCreateTextTexture(string text, Color color)
        {
            string key = text + "_" + color.R + "_" + color.G + "_" + color.B;
            if (_textCache.TryGetValue(key, out Texture2D cached)) return cached;

            // 防卡顿：动态文本（战斗日志/状态）会不断产生新纹理，缓存上限防止无限增长
            if (_textCache.Count > 300)
            {
                int removeCount = _textCache.Count / 2;
                int removed = 0;
                foreach (var kvp in _textCache)
                {
                    if (removed >= removeCount) break;
                    kvp.Value?.Dispose();
                    removed++;
                }
                // 移除最早插入的一半（Dictionary 无序，这里只做数量控制）
                var keys = new List<string>(_textCache.Keys);
                for (int i = 0; i < keys.Count && i < removeCount; i++)
                    _textCache.Remove(keys[i]);
            }

            var texture = CreateTextTexture(text, color);
            _textCache[key] = texture;
            return texture;
        }

        private Texture2D CreateTextTexture(string text, Color color)
        {
            var device = _graphics.GraphicsDevice;
            // 防御：空/空白文本直接返回 1x1 纹理，避免 MeasureString 返回 0 宽高 → Bitmap 构造崩
            if (string.IsNullOrWhiteSpace(text)) text = " ";
            // 2x 超采样：用 2 倍字号生成位图，绘制时缩回一半 → 文字边缘平滑（抗锯齿）
            const int scale = 2;
            using (var font = new System.Drawing.Font("Microsoft YaHei", 16f * scale, System.Drawing.FontStyle.Regular))
            using (var bitmap = new System.Drawing.Bitmap(1, 1))
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                var size = graphics.MeasureString(text, font);
                // 防御：MeasureString 在字体缺失/异常时可能返回 NaN/Infinity/0，
                // (int)NaN 会得到未定义值（负值）导致 Bitmap 构造崩。
                // 用 double 中间量 + clamp 到 [1, 4096] 安全范围。
                double wD = size.Width;
                double hD = size.Height;
                if (double.IsNaN(wD) || double.IsInfinity(wD) || wD < 0) wD = 0;
                if (double.IsNaN(hD) || double.IsInfinity(hD) || hD < 0) hD = 0;
                int width = Math.Max(1, Math.Min(4096, (int)Math.Ceiling(wD) + 4 * scale));
                int height = Math.Max(1, Math.Min(4096, (int)Math.Ceiling(hD) + 4 * scale));

                // 终极防御：Bitmap/绘制任何一步失败都返回 1x1 占位纹理，绝不崩
                try
                {
                using (var bmp = new System.Drawing.Bitmap(width, height))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Transparent);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font2 = new System.Drawing.Font("Microsoft YaHei", 16f * scale))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, color.R, color.G, color.B)))
                        g.DrawString(text, font2, brush, 2 * scale, 2 * scale);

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
                catch (Exception)
                {
                    // GDI+ 失败（字体/尺寸/内存）：返回 1x1 透明占位，防止整帧崩溃
                    var fallback = new Texture2D(device, 1, 1);
                    fallback.SetData(new[] { new Color(0, 0, 0, 0) });
                    return fallback;
                }
            }
        }

        /// <summary>释放资源</summary>
        public void Dispose()
        {
            _celestialRenderer?.Dispose();
            _blackHoleRenderer?.Dispose();
            _gazeRenderer?.Dispose();
            _moonGazeRenderer?.Dispose();
            _techTree?.Dispose();
            _chatPanel?.Dispose();
            _spriteBatch?.Dispose();
            _whiteTexture?.Dispose();
            _rasterState?.Dispose();
            _gridBuffer?.Dispose();
            _axisRingBuffer?.Dispose();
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

        // 缩放倍率（UI 显示用）：基准距离 = 默认相机距离 3000 世界单位 → 1x
        // 拉远（距离变大）→ 倍率 >1；拉近 → 倍率 <1。不再用于天体放大/缩小。
        public const float ZOOM_BASE_DISTANCE = 3000f;
        public const float ZOOM_MAX_SCALE = 100f;

        public static float GetScaleLevel(float cameraDistance)
        {
            if (cameraDistance <= 0f) return 1f;
            return Math.Min(cameraDistance / ZOOM_BASE_DISTANCE, ZOOM_MAX_SCALE);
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
        /// 第一轨道 4，第二 4*0.8，第三 4*0.8*0.8，依此类推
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
        /// 第一轨道卫星公转速度（度/天）= 12，周期 = 360/12 = 30 天。
        /// 卫星衰减规律（依据木星伽利略卫星实测）：每往外一轨，公转速度减半（×0.5）。
        ///   木卫一→二→三 周期精确 ×2（速度减半），四颗伽利略卫星验证成立。
        /// </summary>
        public const float FirstMoonOrbitSpeed = 12f;   // 周期 30 天（360/12）
        /// <summary>卫星每轨道速度衰减系数：×0.5（每轨道慢一半，伽利略卫星规律）</summary>
        public const float MoonOrbitSpeedDecay = 0.5f;
        /// <summary>
        /// 获取第 index 轨道卫星的公转速度（度/天）
        /// 第一轨道 12（周期 30 天），第二 12×0.5=6（60 天），第三 3（120 天），依此类推
        /// </summary>
        public static float GetMoonOrbitSpeed(int index)
        {
            return FirstMoonOrbitSpeed * MathF.Pow(MoonOrbitSpeedDecay, index);
        }
        /// <summary>
        /// 获取第 index 轨道卫星的公转周期（天）
        /// 周期 = 360 / 速度，第二/第三轨道随衰减变慢
        /// </summary>
        public static float GetMoonPeriodDays(int index)
        {
            float speed = GetMoonOrbitSpeed(index);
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
        public float Radius = 1f * CelestialConstants.SAU_TO_WORLD;   // 行星 1 SAU = 4 世界单位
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
        public float Radius = 0.25f * CelestialConstants.SAU_TO_WORLD;   // 卫星 0.25 SAU = 1 世界单位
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
            float orbitRadius = 4500f;  // 恒星-行星轨道线间距 4500 SAU（4500 个地球直径）

            for (int i = 0; i < planetCount; i++)
            {
                var planet = new CelestialPlanet();
                if (i == 0)
                {
                    // 第一颗行星必定是"地球"（战斗测试锚点：玩家舰/敌舰都在其周围）
                    planet.Name = "地球";
                    planet.OrbitRadiusSAU = orbitRadius;
                    planet.StartAngle = 0f;
                    planet.OrbitPeriodDays = CelestialConstants.GetPlanetPeriodDays(0);
                    planet.Radius = 1f * CelestialConstants.SAU_TO_WORLD;   // 行星 1 SAU = 4 世界单位
                    planet.IsHabitable = true;
                    planet.Color = new Color(80, 150, 255);
                }
                else
                {
                    planet.Name = CelestialConstants.PlanetNamePrefix[random.Next(CelestialConstants.PlanetNamePrefix.Length)]
                               + CelestialConstants.PlanetNameSuffix[random.Next(CelestialConstants.PlanetNameSuffix.Length)];
                    planet.OrbitRadiusSAU = orbitRadius;
                    planet.StartAngle = (float)random.NextDouble() * MathF.PI * 2f;
                    planet.OrbitPeriodDays = CelestialConstants.GetPlanetPeriodDays(i);
                    planet.Radius = 1f * CelestialConstants.SAU_TO_WORLD;   // 行星 1 SAU = 4 世界单位
                    planet.IsHabitable = random.NextDouble() < CelestialConstants.HabitableChance;
                    planet.Color = planet.IsHabitable
                        ? CelestialConstants.HabitableColor
                        : CelestialConstants.NonHabitableColor;
                }

                int moonCount = random.Next(4);
                float moonOrbit = 30f;  // 卫星轨道线间距 30 SAU（与行星绕恒星的轨道线模式一致）
                for (int j = 0; j < moonCount; j++)
                {
                    var moon = new CelestialMoon();
                    moon.Name = planet.Name + CelestialConstants.MoonNamePrefix[random.Next(CelestialConstants.MoonNamePrefix.Length)] + (j + 1);
                    moon.OrbitRadiusSAU = moonOrbit;
                    moon.StartAngle = (float)random.NextDouble() * MathF.PI * 2f;
                    moon.OrbitPeriodDays = CelestialConstants.GetMoonPeriodDays(j);
                    moon.Radius = 0.25f * CelestialConstants.SAU_TO_WORLD;   // 卫星 0.25 SAU = 1 世界单位
                    moon.IsHabitable = false;
                    moon.Color = CelestialConstants.MoonColor;
                    planet.Moons.Add(moon);
                    moonOrbit += 30f;
                }

                planets.Add(planet);
                orbitRadius += 4500f;
            }

            return planets;
        }
    }
}
