// zhucaidan 主菜单
using TrueLanguage.General;
using TrueLanguage.Menu;
using TrueLanguage.Core;
using TrueLanguage.Map;
using TrueLanguage.Map.Data;
using TrueLanguage.Map.Hudon;
using TrueLanguage.Map.Tiantixiton;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace TrueLanguage.MainMenu
{
    /// <summary>
    /// 主菜单游戏类，风格与启动器一致（电致发光风格）
    /// </summary>
    public class MainMenuGame : Game
    {
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private SkiaFontRenderer _fontRenderer;
        private Texture2D _whiteTexture;

        // ---- SDL2 API（窗口最小化） ----
        private const string SDL2Lib = "SDL2.dll";
        [System.Runtime.InteropServices.DllImport(SDL2Lib, CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
        private static extern void SDL_MinimizeWindow(IntPtr window);

        // 按钮区域
        private Rectangle _newGameRect;
        private Rectangle _loadRect;
        private Rectangle _exitRect;
        private Rectangle _settingsRect;      // 画质设置按钮（右上角）

        // 下拉列表
        private bool _dropdownOpen;
        private List<Rectangle> _optionRects;
        private int _selectedResolutionIndex;

        // 场景状态
        private Rectangle _campaignRect;      // 剧本战役按钮（新的游戏上方）
        private enum SceneState { MainMenu, Chuajian, GalaxyMap, CelestialSystem, Pause }
        private SceneState _sceneBeforePause = SceneState.MainMenu; // 记录进入暂停前的场景，用于「返回继续游戏」
        // 暂停菜单（游戏内按 ESC 弹出）
        private TrueLanguage.Map.Hudon.PauseMenuScene _pauseMenuScene;
        private SceneState _currentScene = SceneState.MainMenu;
        private SubMenuScene _chuajianScene;
        private GalaxyMapScene _galaxyMapScene;
        private CelestialSystemScene _celestialSystemScene;
        private CelestialBodyType _lastEnteredBodyType;
        private TimeSystem _timeSystem;
        // 互动核心：统一调度时间 HUD 等互动组件
        private InteractionCore _interactionCore;

        // 退出按钮状态
        private enum ExitButtonState { Normal, Confirm }
        private ExitButtonState _exitState = ExitButtonState.Normal;

        // 鼠标状态
        private MouseState _currentMouse;
        private MouseState _previousMouse;
        private bool _mouseClickHandled;
        // 键盘状态（检测 Win 键在按下瞬间最小化窗口）
        private KeyboardState _currentKeyboard;
        private KeyboardState _previousKeyboard;

        // 分辨率选项
        private readonly List<(string label, int width, int height)> _resolutionOptions = new List<(string, int, int)>
        {
            ("1920×1080", 1920, 1080),
            ("2560×1440", 2560, 1440),
            ("3840×2160", 3840, 2160)
        };

        // 当前分辨率索引
        private int _currentResolutionIndex = 0;

        // 标题
        private const string TitleText = "TrueLanguage 真实语言";

        public MainMenuGame()
        {
            _graphics = new GraphicsDeviceManager(this);
            // 启用深度缓冲，供星系地图与天体系统的 3D 球体正确遮挡
            _graphics.PreferredDepthStencilFormat = DepthFormat.Depth24;
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.Title = "TrueLanguage 主菜单";

            // 无边框窗口（风格统一）
            Window.IsBorderless = true;
            Window.AllowUserResizing = false;

            // 初始分辨率（默认全屏？为了演示设为窗口化，但后面可全屏）
            _graphics.PreferredBackBufferWidth = 1920;
            _graphics.PreferredBackBufferHeight = 1080;
            _graphics.ApplyChanges();

            // 初始化时间系统
            _timeSystem = new TimeSystem();
        }

        protected override void Initialize()
        {
            base.Initialize();
            _optionRects = new List<Rectangle>();
            _selectedResolutionIndex = 0;
            _currentResolutionIndex = 0;
            UpdateLayout();
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);
            _fontRenderer = new SkiaFontRenderer("Microsoft YaHei", 16);
            _fontRenderer.Initialize(GraphicsDevice);
            _whiteTexture = new Texture2D(GraphicsDevice, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });

            // 初始化互动核心：统一调度时间 HUD 等互动组件
            InitializeInteractionCore();

            // 初始化暂停菜单（游戏内按 ESC 弹出，包含存档/读档/返回主菜单/退出）
            _pauseMenuScene = new PauseMenuScene(GraphicsDevice);
            _pauseMenuScene.OnResume = () =>
            {
                // 返回继续游戏：恢复进入暂停前的场景
                _currentScene = _sceneBeforePause;
                Window.Title = (_sceneBeforePause == SceneState.CelestialSystem) ? "天体系统" : "星系地图";
            };
            _pauseMenuScene.OnSave = () =>
            {
                System.Diagnostics.Debug.WriteLine("保存进度被点击");
            };
            _pauseMenuScene.OnLoad = () =>
            {
                OnLoadGame();
            };
            _pauseMenuScene.OnMainMenu = () =>
            {
                // 返回主菜单（二次确认后）：释放所有游戏场景资源
                _galaxyMapScene?.Dispose();
                _galaxyMapScene = null;
                _celestialSystemScene?.Dispose();
                _celestialSystemScene = null;
                _currentScene = SceneState.MainMenu;
                Window.Title = "TrueLanguage 主菜单";
            };
            _pauseMenuScene.OnExit = () =>
            {
                Exit();
            };
        }

        /// <summary>
        /// 初始化互动核心并注册互动组件（时间 HUD）
        /// </summary>
        private void InitializeInteractionCore()
        {
            _interactionCore = new InteractionCore(_graphics);
            // 注册右上角两个时间显示（自定义时间 + 游戏记录时间）
            _interactionCore.RegisterComponent(new ShijianHudon(_timeSystem, _graphics));
            // 注册时间速率切换 UI（鼠标悬停在右上角时间显示上时滚轮切换流速）
            var speedUI = new TimeSystemUI(_timeSystem);
            speedUI.SetGraphicsManager(_graphics);
            _interactionCore.RegisterComponent(speedUI);
            _interactionCore.Initialize();
            _interactionCore.LoadContent(GraphicsDevice);
        }

        /// <summary>
        /// 根据当前视口尺寸重新计算按钮位置
        /// </summary>
        private void UpdateLayout()
        {
            var viewport = GraphicsDevice.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;

            // ---- 左下角四个按钮（垂直排列，剧本战役在最上方） ----
            int btnW = 200, btnH = 50;
            int spacing = 20;
            int startX = 20;
            int startY = h - (btnH * 4 + spacing * 3) - 20;

            _campaignRect = new Rectangle(startX, startY, btnW, btnH);
            _newGameRect = new Rectangle(startX, startY + btnH + spacing, btnW, btnH);
            _loadRect = new Rectangle(startX, startY + (btnH + spacing) * 2, btnW, btnH);
            _exitRect = new Rectangle(startX, startY + (btnH + spacing) * 3, btnW, btnH);

            // ---- 右上角画质设置按钮 ----
            int size = 40, margin = 12, top = 12;
            int rightX = w - margin - size;
            _settingsRect = new Rectangle(rightX, top, size, size);

            // ---- 下拉选项（在按钮下方展开） ----
            _optionRects.Clear();
            int optW = 180, optH = 30;
            int optX = rightX - (optW - size) / 2;  // 与按钮左对齐
            int optY = top + size + 4;
            for (int i = 0; i < _resolutionOptions.Count; i++)
            {
                _optionRects.Add(new Rectangle(optX, optY + i * optH, optW, optH));
            }
        }

        protected override void Update(GameTime gameTime)
        {
            // 如果处于暂停菜单，交给 PauseMenuScene 处理
            if (_currentScene == SceneState.Pause)
            {
                _pauseMenuScene?.Update(gameTime);
                base.Update(gameTime);
                return;
            }

            // 如果已进入星系地图场景，交给 GalaxyMapScene 处理
            if (_currentScene == SceneState.GalaxyMap)
            {
                _galaxyMapScene?.Update(gameTime);
                // 互动核心：推进时间并更新互动组件（右上角时间 HUD）
                _interactionCore?.Update(gameTime);
                base.Update(gameTime);
                return;
            }

            // 如果已进入天体系统场景，交给 CelestialSystemScene 处理
            if (_currentScene == SceneState.CelestialSystem)
            {
                _celestialSystemScene?.Update(gameTime);
                // 互动核心：推进时间并更新互动组件（右上角时间 HUD）
                _interactionCore?.Update(gameTime);
                base.Update(gameTime);
                return;
            }

            // 如果已进入创建场景，交给 SubMenuScene 处理
            if (_currentScene == SceneState.Chuajian)
            {
                _chuajianScene?.Update(gameTime);
                base.Update(gameTime);
                return;
            }

            _previousMouse = _currentMouse;
            _currentMouse = Mouse.GetState();
            Point mousePos = new Point(_currentMouse.X, _currentMouse.Y);

            // 维护键盘状态（检测 Win 键在按下瞬间最小化窗口）
            _previousKeyboard = _currentKeyboard;
            _currentKeyboard = Keyboard.GetState();
            bool winPressed = (_currentKeyboard.IsKeyDown(Keys.LeftWindows) || _currentKeyboard.IsKeyDown(Keys.RightWindows))
                && !(_previousKeyboard.IsKeyDown(Keys.LeftWindows) || _previousKeyboard.IsKeyDown(Keys.RightWindows));
            if (winPressed)
            {
                IntPtr hWnd = Window.Handle;
                if (hWnd != IntPtr.Zero) SDL_MinimizeWindow(hWnd);
            }

            // ---- 按钮点击处理（按下瞬间） ----
            if (_currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                if (_campaignRect.Contains(mousePos))
                {
                    OnCampaign();
                }
                else if (_newGameRect.Contains(mousePos))
                {
                    OnNewGame();
                }
                else if (_loadRect.Contains(mousePos))
                {
                    OnLoadGame();
                }
                else if (_exitRect.Contains(mousePos))
                {
                    OnExitClick();
                }
                else if (_settingsRect.Contains(mousePos))
                {
                    _dropdownOpen = !_dropdownOpen; // 切换下拉菜单
                }
                else if (_dropdownOpen)
                {
                    // 点击下拉选项
                    for (int i = 0; i < _optionRects.Count; i++)
                    {
                        if (_optionRects[i].Contains(mousePos))
                        {
                            _selectedResolutionIndex = i;
                            ChangeResolution(i);
                            _dropdownOpen = false;
                            break;
                        }
                    }
                    // 点击下拉菜单外部关闭
                    if (!_settingsRect.Contains(mousePos) && !IsPointInAnyOption(mousePos))
                        _dropdownOpen = false;
                }
            }

            // ---- 鼠标离开退出按钮时重置状态 ----
            if (_exitState == ExitButtonState.Confirm && !_exitRect.Contains(mousePos))
            {
                _exitState = ExitButtonState.Normal;
            }

            base.Update(gameTime);
        }

        private bool IsPointInAnyOption(Point p)
        {
            foreach (var rect in _optionRects)
                if (rect.Contains(p)) return true;
            return false;
        }

        private void ChangeResolution(int index)
        {
            var opt = _resolutionOptions[index];
            _graphics.PreferredBackBufferWidth = opt.width;
            _graphics.PreferredBackBufferHeight = opt.height;
            _graphics.ApplyChanges();
            // 布局需要重新计算（因为视口尺寸变了）
            UpdateLayout();
        }

        // ---- 按钮回调 ----
        private void OnNewGame()
        {
            // 新游戏：彻底重置上一局的场景资源与时间系统，保证二次新游戏从零开始
            _galaxyMapScene?.Dispose();
            _galaxyMapScene = null;
            _celestialSystemScene?.Dispose();
            _celestialSystemScene = null;
            _interactionCore?.Dispose();
            _timeSystem = new TimeSystem();
            InitializeInteractionCore();

            if (_chuajianScene == null)
            {
                _chuajianScene = new SubMenuScene(this, GraphicsDevice, () =>
                {
                    _currentScene = SceneState.MainMenu;
                    Window.Title = "TrueLanguage 主菜单";
                }, (rings, nationName, calendarYear) =>
                {
                    // 从创建界面带回星系大小、国名与历法初始年份，进入星系地图
                    // 将玩家自定义的历法初始年份写入时间系统
                    _timeSystem?.SetCalendarYear(calendarYear);
                    OnEnterGalaxyMap(rings);
                });
            }
            _currentScene = SceneState.Chuajian;
            Window.Title = "创建界面";
        }

        /// <summary>
        /// 剧本战役按钮点击：目前占位，后续扩展战役模式
        /// </summary>
        private void OnCampaign()
        {
            System.Diagnostics.Debug.WriteLine("剧本战役被点击");
        }

        private void OnEnterGalaxyMap(int rings)
        {
            if (_galaxyMapScene == null)
            {
                _galaxyMapScene = new GalaxyMapScene(_graphics, Math.Max(1, Math.Min(rings, 182)));
                _galaxyMapScene.Initialize();
                _galaxyMapScene.LoadContent(GraphicsDevice);
                _galaxyMapScene.OnBack = () =>
                {
                    // ESC 返回：不再直接回主菜单，而是弹出暂停菜单
                    _sceneBeforePause = SceneState.GalaxyMap;
                    _currentScene = SceneState.Pause;
                    Window.Title = "暂停";
                };
                _galaxyMapScene.OnEnterCelestialSystem = (hexData) =>
                {
                    OnEnterCelestialSystem(hexData?.MainBody ?? CelestialBodyType.YellowStar);
                };
            }
            else
            {
                // 从其他场景返回时重置防抖计时器
                _galaxyMapScene.ResetForReentry();
            }
            _currentScene = SceneState.GalaxyMap;
            Window.Title = "星系地图";
        }

        private void OnEnterCelestialSystem(CelestialBodyType mainBodyType)
        {
            _lastEnteredBodyType = mainBodyType;
            _currentScene = SceneState.MainMenu;

            _celestialSystemScene = new CelestialSystemScene(_graphics, mainBodyType, _timeSystem);
            _celestialSystemScene.Initialize();
            _celestialSystemScene.LoadContent(GraphicsDevice);
            _celestialSystemScene.OnBack = () =>
            {
                // ESC 返回：不再直接回星系地图，而是弹出暂停菜单
                _sceneBeforePause = SceneState.CelestialSystem;
                _currentScene = SceneState.Pause;
                Window.Title = "暂停";
            };

            _currentScene = SceneState.CelestialSystem;
            Window.Title = "天体系统";
        }

        private void OnLoadGame()
        {
            Window.Title = "加载存档...";
            System.Diagnostics.Debug.WriteLine("载入存档被点击");
        }

        private void OnExitClick()
        {
            if (_exitState == ExitButtonState.Normal)
            {
                _exitState = ExitButtonState.Confirm;
            }
            else // Confirm
            {
                Exit();
            }
        }

        protected override void Draw(GameTime gameTime)
        {
            // 如果已进入星系地图场景，交给 GalaxyMapScene 绘制
            if (_currentScene == SceneState.GalaxyMap)
            {
                _galaxyMapScene?.Draw(gameTime, GraphicsDevice);
                // 互动核心：绘制时间 HUD（右上角两个时间）到 3D 场景之上
                _interactionCore?.Draw(GraphicsDevice);
                base.Draw(gameTime);
                return;
            }

            // 如果已进入天体系统场景，交给 CelestialSystemScene 绘制
            if (_currentScene == SceneState.CelestialSystem)
            {
                _celestialSystemScene?.Draw(gameTime, GraphicsDevice);
                // 互动核心：绘制时间 HUD（右上角两个时间）到 3D 场景之上
                _interactionCore?.Draw(GraphicsDevice);
                base.Draw(gameTime);
                return;
            }

            // 如果已进入创建场景，交给 SubMenuScene 绘制
            if (_currentScene == SceneState.Chuajian)
            {
                _chuajianScene?.Draw(gameTime);
                base.Draw(gameTime);
                return;
            }

            // 如果处于暂停菜单，由 PauseMenuScene 绘制（覆盖在场景之上）
            if (_currentScene == SceneState.Pause)
            {
                _pauseMenuScene?.Draw(gameTime);
                base.Draw(gameTime);
                return;
            }

            GraphicsDevice.Clear(Color.Black);

            _spriteBatch.Begin();

            var viewport = GraphicsDevice.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;

            // ---- 标题（居中） ----
            Vector2 titleSize = _fontRenderer.MeasureString(TitleText);
            Vector2 titlePos = new Vector2((w - titleSize.X) / 2, 80);
            _fontRenderer.DrawString(_spriteBatch, TitleText, titlePos, Color.Orange);

            // ---- 左下角三个按钮 ----
            bool hoverCampaign = _campaignRect.Contains(_currentMouse.X, _currentMouse.Y);
            DrawButton(_campaignRect, "剧本战役", hoverCampaign);
            bool hoverNew = _newGameRect.Contains(_currentMouse.X, _currentMouse.Y);
            bool hoverLoad = _loadRect.Contains(_currentMouse.X, _currentMouse.Y);
            bool hoverExit = _exitRect.Contains(_currentMouse.X, _currentMouse.Y);

            DrawButton(_newGameRect, "新的游戏", hoverNew);
            DrawButton(_loadRect, "载入存档", hoverLoad);

            // 退出按钮特殊处理（双击确认）
            string exitLabel = (_exitState == ExitButtonState.Confirm) ? "确认退出游戏？" : "退出游戏";
            Color exitBg = hoverExit ? (Color.Orange) : Color.Black;
            Color exitFg = hoverExit ? Color.Black : Color.Orange;
            // 如果是确认状态，强制背景橙色文字黑色
            if (_exitState == ExitButtonState.Confirm)
            {
                exitBg = Color.Orange;
                exitFg = Color.Black;
            }
            DrawButton(_exitRect, exitLabel, hoverExit, exitBg, exitFg);

            // ---- 右上角画质设置按钮 ----
            bool hoverSettings = _settingsRect.Contains(_currentMouse.X, _currentMouse.Y);
            DrawSysButton(_settingsRect, "⚙", hoverSettings);

            // ---- 下拉选项（如果打开） ----
            if (_dropdownOpen)
            {
                for (int i = 0; i < _resolutionOptions.Count; i++)
                {
                    var opt = _resolutionOptions[i];
                    bool hoverOpt = _optionRects[i].Contains(_currentMouse.X, _currentMouse.Y);
                    Color bg = (i == _selectedResolutionIndex) ? new Color(80, 80, 200) : new Color(30, 30, 80);
                    if (hoverOpt) bg = new Color(120, 120, 255);
                    // 绘制选项背景
                    _spriteBatch.Draw(_whiteTexture, _optionRects[i], bg);
                    // 边框
                    DrawBorder(_optionRects[i], Color.Orange, 1);
                    // 文字居中
                    string label = opt.label;
                    Vector2 size = _fontRenderer.MeasureString(label);
                    Vector2 pos = new Vector2(
                        _optionRects[i].X + (_optionRects[i].Width - size.X) / 2,
                        _optionRects[i].Y + (_optionRects[i].Height - size.Y) / 2
                    );
                    _fontRenderer.DrawString(_spriteBatch, label, pos, Color.White);
                }
            }

            _spriteBatch.End();

            base.Draw(gameTime);
        }

        // ---- 绘制辅助方法 ----
        private void DrawButton(Rectangle rect, string text, bool hover)
        {
            Color bg = hover ? Color.Orange : Color.Black;
            Color fg = hover ? Color.Black : Color.Orange;
            DrawButton(rect, text, hover, bg, fg);
        }

        private void DrawButton(Rectangle rect, string text, bool hover, Color bg, Color fg)
        {
            _spriteBatch.Draw(_whiteTexture, rect, bg);
            DrawBorder(rect, Color.Orange, 2);
            Vector2 size = _fontRenderer.MeasureString(text);
            Vector2 pos = new Vector2(rect.X + (rect.Width - size.X) / 2, rect.Y + (rect.Height - size.Y) / 2);
            _fontRenderer.DrawString(_spriteBatch, text, pos, fg);
        }

        private void DrawSysButton(Rectangle rect, string symbol, bool hover)
        {
            Color bg = hover ? Color.Orange : Color.Black;
            Color fg = hover ? Color.Black : Color.Orange;
            _spriteBatch.Draw(_whiteTexture, rect, bg);
            DrawBorder(rect, Color.Orange, 2);
            Vector2 size = _fontRenderer.MeasureString(symbol);
            Vector2 pos = new Vector2(rect.X + (rect.Width - size.X) / 2, rect.Y + (rect.Height - size.Y) / 2);
            _fontRenderer.DrawString(_spriteBatch, symbol, pos, fg);
        }

        private void DrawBorder(Rectangle rect, Color color, int thickness)
        {
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - thickness, rect.Width, thickness), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - thickness, rect.Y, thickness, rect.Height), color);
        }
    }
}
