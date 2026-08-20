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

        // ---- Win32 API（窗口最小化：对独占全屏窗口也可靠） ----
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        private const int SW_MINIMIZE = 6;

        // ---- Win32 API（获取工作区：自动排除任务栏） ----
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(int uiAction, int uiParam, ref RECT pvParam, int fWinIni);
        private const int SPI_GETWORKAREA = 0x0030;

        /// <summary>获取 Windows 工作区（排除任务栏），返回 {X,Y,Width,Height}</summary>
        private static System.Drawing.Rectangle GetWorkArea()
        {
            var rect = new RECT();
            SystemParametersInfo(SPI_GETWORKAREA, 0, ref rect, 0);
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 0 || h <= 0) { w = 1920; h = 1040; }   // 兜底
            return new System.Drawing.Rectangle(rect.Left, rect.Top, w, h);
        }

        // ---- Win32 API（获取系统标题栏高度，用于标准窗口客户区高度补偿） ----
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(int uiAction, int uiParam, ref int pvParam, int fWinIni);
        private const int SPI_GETCAPTIONHEIGHT = 0x0004;

        /// <summary>系统标题栏高度（像素）；取不到时兜底 32（Windows 11 默认标题栏高度）</summary>
        private static int GetCaptionHeight()
        {
            int h = 32;
            SystemParametersInfo(SPI_GETCAPTIONHEIGHT, 0, ref h, 0);
            if (h <= 0 || h > 80) h = 32;
            return h;
        }

        /// <summary>
        /// 保存窗口状态到运行目录（位置/尺寸/全屏），退出时调用，下次启动恢复。
        /// 格式：fullscreen=0/1 x=.. y=.. w=.. h=..
        /// </summary>
        private void SaveWindowState()
        {
            try
            {
                var b = Window.ClientBounds;
                bool full = _graphics.IsFullScreen;
                // 全屏时记录屏幕分辨率；窗口模式记录当前客户区
                int w = full ? GraphicsDevice.Viewport.Width : b.Width;
                int h = full ? GraphicsDevice.Viewport.Height : b.Height;
                var pos = Window.Position;
                System.IO.File.WriteAllText(WindowStatePath,
                    $"fullscreen={(full ? 1 : 0)}\nx={pos.X}\ny={pos.Y}\nw={w}\nh={h}\n");
            }
            catch { /* 保存失败忽略 */ }
        }

        /// <summary>恢复上次保存的窗口状态；返回是否成功（无存档则 false → 走默认居中）</summary>
        private bool RestoreWindowState()
        {
            try
            {
                if (!System.IO.File.Exists(WindowStatePath)) return false;
                var lines = System.IO.File.ReadAllLines(WindowStatePath);
                int full = 0, x = 0, y = 0, w = 0, h = 0;
                foreach (var ln in lines)
                {
                    var kv = ln.Split('=');
                    if (kv.Length != 2) continue;
                    int v = 0; int.TryParse(kv[1].Trim(), out v);
                    switch (kv[0].Trim())
                    {
                        case "fullscreen": full = v; break;
                        case "x": x = v; break;
                        case "y": y = v; break;
                        case "w": w = v; break;
                        case "h": h = v; break;
                    }
                }
                if (w <= 0 || h <= 0) return false;

                // 全部用 MonoGame 逻辑像素坐标系（与 Window.Position / DisplayMode 一致），
                // 避免 Win32 物理像素混入导致高 DPI 下位置错乱。
                var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                if (full == 1)
                {
                    // 恢复全屏（独占全屏，遮住任务栏）
                    _graphics.HardwareModeSwitch = true;
                    _graphics.IsFullScreen = true;
                    _graphics.PreferredBackBufferWidth = mode.Width;
                    _graphics.PreferredBackBufferHeight = mode.Height;
                    _graphics.ApplyChanges();
                }
                else
                {
                    // 恢复窗口模式：尺寸钳制到屏幕内（防止存档过期超出屏幕）
                    w = Math.Max(320, Math.Min(w, mode.Width));
                    h = Math.Max(200, Math.Min(h, mode.Height));
                    _graphics.IsFullScreen = false;
                    _graphics.PreferredBackBufferWidth = w;
                    _graphics.PreferredBackBufferHeight = h;
                    _graphics.ApplyChanges();
                    // 位置也钳制在屏幕内（标题栏高度用 MonoGame 方式：位置本身就是窗口左上角）
                    Window.Position = new Point(
                        Math.Max(0, Math.Min(x, mode.Width - w)),
                        Math.Max(0, Math.Min(y, mode.Height - h)));
                }
                return true;
            }
            catch { return false; }
        }

        // 按钮区域：仅保留居中的"启动HTTP框架"按钮（浏览器主菜单入口）
        private Rectangle _httpRect;

        // 场景状态
        private enum SceneState { MainMenu, Chuajian, GalaxyMap, CelestialSystem, Pause }
        private SceneState _sceneBeforePause = SceneState.MainMenu; // 记录进入暂停前的场景，用于「返回继续游戏」
        // 暂停菜单（游戏内按 ESC 弹出）
        private TrueLanguage.Map.Hudon.PauseMenuScene _pauseMenuScene;
        private SceneState _currentScene = SceneState.MainMenu;
        private SubMenuScene _chuajianScene;
        private GalaxyMapScene _galaxyMapScene;
        private CelestialSystemScene _celestialSystemScene;
        private CelestialBodyType _lastEnteredBodyType;
        private HexData _lastEnteredHex;   // 最后选择的星系（M 键快速切换用；未选过则为 null）
        private EventHandler<TextInputEventArgs> _textInputHandler;   // IME 输入转发（天体系统聊天用）
        private TimeSystem _timeSystem;
        // 互动核心：统一调度时间 HUD 等互动组件
        private InteractionCore _interactionCore;

        // 浏览器联动（实验性）：浏览器启动器 + 时间控制 + 前端心跳
        private TrueLanguage.General.BrowserLink _browserLink;
        private bool _browserWarnedMissing;   // 前端缺失提醒去抖（只提示一次/或按需重提示）
        private bool _browserOpenedOnce;      // 本进程是否已打开过一次浏览器（避免重复新开标签页）

        // 窗口状态记忆（保存到运行目录 window_state.txt：退出时记住位置/尺寸/全屏，下次启动恢复）
        private string WindowStatePath => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "window_state.txt");
        private bool _windowStateLoaded;

        // 鼠标状态
        private MouseState _currentMouse;
        private MouseState _previousMouse;
        private bool _mouseClickHandled;
        // 键盘状态（检测 Win 键在按下瞬间最小化窗口）
        private KeyboardState _currentKeyboard;
        private KeyboardState _previousKeyboard;

        // 标题
        private const string TitleText = "TrueLanguage 真实语言";

        public MainMenuGame()
        {
            _graphics = new GraphicsDeviceManager(this);
            // 启用深度缓冲，供星系地图与天体系统的 3D 球体正确遮挡
            _graphics.PreferredDepthStencilFormat = DepthFormat.Depth24;
            // 多重采样抗锯齿（平滑 3D 边缘：球体/轨道线/网格的锯齿）
            // MonoGame 3.8 已移除 PreferredMultiSampleCount，需在 PreparingDeviceSettings 中设置
            _graphics.PreparingDeviceSettings += (s, e) =>
            {
                e.GraphicsDeviceInformation.PresentationParameters.MultiSampleCount = 8;
            };
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.Title = "TrueLanguage 主菜单";

            // 标准窗口（带系统标题栏：最小化/最大化/关闭按钮），方便与浏览器窗口快速切换。
            Window.IsBorderless = false;
            Window.AllowUserResizing = true;

            // 初始尺寸暂用适中窗口（真正的铺满工作区定位在 Initialize 里做——
            // 那时窗口才真正创建，Position 才会生效，避免首帧位置错乱）
            _graphics.PreferredBackBufferWidth = 1280;
            _graphics.PreferredBackBufferHeight = 720;
            _graphics.ApplyChanges();

            // 初始化时间系统
            _timeSystem = new TimeSystem();

            // 退出前保存窗口状态（位置/尺寸/全屏），下次启动恢复
            Exiting += (s, e) => SaveWindowState();
        }

        protected override void Initialize()
        {
            base.Initialize();

            // 窗口最终定位：优先恢复上次保存的状态（位置/尺寸/全屏），否则取屏幕 90% 居中。
            // 注意：必须用 MonoGame 的 DisplayMode（逻辑像素）而非 Win32 GetWorkArea（物理像素）——
            // 高 DPI 缩放下两套坐标不一致，混用会导致窗口位置错乱（偏高/偏上）。
            if (!_windowStateLoaded)
            {
                _windowStateLoaded = true;
                if (!RestoreWindowState())
                {
                    // 默认：屏幕逻辑分辨率的 90%，居中。绝不超出屏幕、不压任务栏。
                    var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                    int w = (int)(mode.Width * 0.9f);
                    int h = (int)(mode.Height * 0.9f);
                    _graphics.PreferredBackBufferWidth = w;
                    _graphics.PreferredBackBufferHeight = h;
                    _graphics.ApplyChanges();
                    Window.Position = new Point((mode.Width - w) / 2, (mode.Height - h) / 2);
                }
            }
            UpdateLayout();

            // 启动浏览器联动服务器（浏览器启动器 + 时间控制 + 心跳检测）
            // 端口 8765：浏览器打开 http://127.0.0.1:8765/ 即可创建并进入游戏
            _browserLink = new TrueLanguage.General.BrowserLink();
            _browserLink.Start();
            // 游戏启动后自动打开浏览器（预设国/启动器界面）
            OpenBrowserLink();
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
                UnsubscribeTextInput();
                _galaxyMapScene?.Dispose();
                _galaxyMapScene = null;
                _celestialSystemScene?.Dispose();
                _celestialSystemScene = null;
                _currentScene = SceneState.MainMenu;
                Window.Title = "TrueLanguage 主菜单";
            };
            _pauseMenuScene.OnExit = () =>
            {
                _browserLink?.Dispose();
                _browserLink = null;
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

            // ---- 居中的"启动HTTP框架"按钮 ----
            int btnW = 240, btnH = 56;
            _httpRect = new Rectangle((w - btnW) / 2, (h - btnH) / 2, btnW, btnH);
        }

        protected override void Update(GameTime gameTime)
        {
            // ===== 浏览器联动：每帧全局处理（无论哪个场景） =====
            if (_browserLink != null)
            {
                // 1) 浏览器启动请求 → 走新游戏链路（与创建界面一致）
                var startReq = _browserLink.ConsumeStartRequest();
                if (startReq != null)
                {
                    StartGameFromBrowser(startReq);
                }
                // 2) 时间快照发布（供浏览器读取当前时间）
                if (_timeSystem != null)
                {
                    _browserLink.PublishTimeSnapshot(_timeSystem);
                    _browserLink.ConsumeTimeCommands(_timeSystem);
                }
                // 3) 前端缺失检测：浏览器 5 秒无心跳 → 提示
                if (!_browserLink.IsFrontendAlive)
                {
                    if (!_browserWarnedMissing)
                    {
                        _browserWarnedMissing = true;
                        Window.Title = "TrueLanguage —— ⚠ 前端窗口缺失（浏览器已关闭）";
                    }
                }
                else
                {
                    _browserWarnedMissing = false;
                }

                // 4) 发布游戏状态（浏览器据此切换"启动器"/"游戏界面"）
                bool inGame = _currentScene == SceneState.GalaxyMap || _currentScene == SceneState.CelestialSystem;
                string sceneName = _currentScene switch
                {
                    SceneState.GalaxyMap => "星系地图",
                    SceneState.CelestialSystem => "天体系统",
                    _ => "",
                };
                _browserLink.PublishGameState(inGame, _lastNationName, sceneName);
            }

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
                if (hWnd != IntPtr.Zero)
                {
                    // 优先用 Win32 ShowWindow 最小化（对独占全屏可靠）；
                    // 若失败退回 SDL_MinimizeWindow。
                    if (!ShowWindow(hWnd, SW_MINIMIZE))
                        SDL_MinimizeWindow(hWnd);
                }
            }

            // F1：打开浏览器界面（快捷键，不依赖按钮位置）
            if (_currentKeyboard.IsKeyDown(Keys.F1) && !_previousKeyboard.IsKeyDown(Keys.F1))
            {
                OpenBrowserLink();
            }

            // ---- 按钮点击处理（按下瞬间）：仅"启动HTTP框架"按钮 ----
            if (_currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                if (_httpRect.Contains(mousePos))
                {
                    OpenBrowserLink();
                }
            }

            base.Update(gameTime);
        }

        // ---- 按钮回调 ----
        private void OnNewGame()
        {
            // 新游戏：彻底重置上一局的场景资源与时间系统，保证二次新游戏从零开始
            UnsubscribeTextInput();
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
        /// 浏览器启动器 → 直接进入游戏（与创建界面同一链路）：
        /// 重置场景与时间系统 → 设置历法年份 → 进入星系地图。
        /// </summary>
        private void StartGameFromBrowser(TrueLanguage.General.BrowserStartRequest req)
        {
            // 与 OnNewGame 相同的场景重置（保证二次启动从零开始）
            UnsubscribeTextInput();
            _galaxyMapScene?.Dispose();
            _galaxyMapScene = null;
            _celestialSystemScene?.Dispose();
            _celestialSystemScene = null;
            _interactionCore?.Dispose();
            _timeSystem = new TimeSystem();
            InitializeInteractionCore();

            // 应用浏览器参数：星系大小（1-182 圈）、初始年份（与创建界面一致）
            _timeSystem?.SetCalendarYear(Math.Max(1, req.Year));
            _lastNationName = string.IsNullOrWhiteSpace(req.Nation) ? "未知文明" : req.Nation;
            OnEnterGalaxyMap(Math.Max(1, Math.Min(req.Rings, 182)));
            Window.Title = $"TrueLanguage —— {_lastNationName}";
        }

        // 浏览器启动的国家名（存字段供标题/后续使用）
        private string _lastNationName = "";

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
                    _lastEnteredHex = hexData;   // 记录最后选择的星系（M 键快速切换用）
                    OnEnterCelestialSystem(hexData?.MainBody ?? CelestialBodyType.YellowStar);
                };
                _galaxyMapScene.OnQuickEnterCelestial = () =>
                {
                    // M 键：切到最后选择的星系；此前没选过则不响应
                    if (_lastEnteredHex != null)
                    {
                        var body = _lastEnteredHex.MainBody;
                        OnEnterCelestialSystem(body != CelestialBodyType.None ? body : CelestialBodyType.YellowStar);
                    }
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

        /// <summary>取消 Window.TextInput 订阅（场景销毁时调用，防止悬挂引用）</summary>
        private void UnsubscribeTextInput()
        {
            if (_textInputHandler != null)
            {
                Window.TextInput -= _textInputHandler;
                _textInputHandler = null;
            }
        }

        private void OnEnterCelestialSystem(CelestialBodyType mainBodyType)
        {
            _lastEnteredBodyType = mainBodyType;
            _currentScene = SceneState.MainMenu;

            _celestialSystemScene = new CelestialSystemScene(_graphics, mainBodyType, _timeSystem);
            _celestialSystemScene.Initialize();
            _celestialSystemScene.LoadContent(GraphicsDevice);

            // 转发 Window.TextInput（IME 中文输入）给天体系统场景（LLM 聊天面板用）
            UnsubscribeTextInput();
            _textInputHandler = (s, e) => _celestialSystemScene?.OnWindowTextInput(e.Character);
            Window.TextInput += _textInputHandler;

            _celestialSystemScene.OnBack = () =>
            {
                // ESC 返回：不再直接回星系地图，而是弹出暂停菜单
                _sceneBeforePause = SceneState.CelestialSystem;
                _currentScene = SceneState.Pause;
                Window.Title = "暂停";
            };
            _celestialSystemScene.OnQuickExit = () =>
            {
                // M 键：直接返回星系地图（不走暂停菜单）
                UnsubscribeTextInput();
                _celestialSystemScene?.Dispose();
                _celestialSystemScene = null;
                _galaxyMapScene?.ResetForReentry();
                _currentScene = SceneState.GalaxyMap;
                Window.Title = "星系地图";
            };

            _currentScene = SceneState.CelestialSystem;
            Window.Title = "天体系统";
        }

        private void OnLoadGame()
        {
            Window.Title = "加载存档...";
            System.Diagnostics.Debug.WriteLine("载入存档被点击");
        }

        /// <summary>
        /// 用系统默认浏览器打开浏览器联动页面（启动器/治国界面）。
        /// Process.Start 打开 http://127.0.0.1:8765/
        /// 防死循环：本进程已打开过一次浏览器、且前端仍存活（页面在心跳）时，不再重复新开标签页。
        /// 否则每次 F1/按钮都会新开标签页 → 旧页面还活着 → 新页面被 single.js 遮挡又无法自关 → 死循环。
        /// </summary>
        private void OpenBrowserLink()
        {
            // 已打开过且前端存活 → 跳过（不新开标签页）
            if (_browserOpenedOnce && _browserLink != null && _browserLink.IsFrontendAlive)
            {
                System.Diagnostics.Debug.WriteLine("[BrowserLink] 前端已存活，不重复打开浏览器");
                return;
            }
            try
            {
                string url = (_browserLink != null) ? _browserLink.Url : "http://127.0.0.1:8765/";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true,   // 用系统默认浏览器打开
                });
                _browserOpenedOnce = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[BrowserLink] 打开浏览器失败: " + ex.Message);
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
            _fontRenderer.DrawString(_spriteBatch, TitleText, titlePos, Color.White);

            // ---- 副标题（居中，提示操作） ----
            string hint = "所有复杂功能已迁移至浏览器，点击下方按钮启动 HTTP 框架";
            Vector2 hintSize = _fontRenderer.MeasureString(hint);
            _fontRenderer.DrawString(_spriteBatch, hint, new Vector2((w - hintSize.X) / 2, 130), new Color(160, 160, 160));

            // ---- 浏览器联动提示 ----
            if (_browserLink != null)
            {
                string addr = "浏览器打开: " + _browserLink.Url;
                Vector2 addrSize = _fontRenderer.MeasureString(addr);
                _fontRenderer.DrawString(_spriteBatch, addr, new Vector2((w - addrSize.X) / 2, h - 60), new Color(120, 120, 120));

                if (!_browserLink.IsFrontendAlive)
                {
                    string warn = "⚠ 前端窗口缺失：浏览器已关闭或未打开，请重新打开 " + _browserLink.Url;
                    Vector2 warnSize = _fontRenderer.MeasureString(warn);
                    _fontRenderer.DrawString(_spriteBatch, warn, new Vector2((w - warnSize.X) / 2, h - 30), new Color(200, 90, 80));
                }
            }

            // ---- 居中的"启动HTTP框架"按钮（黑白扁平风格） ----
            bool hoverHttp = _httpRect.Contains(_currentMouse.X, _currentMouse.Y);
            Color bg = hoverHttp ? new Color(60, 60, 60) : Color.Black;
            Color fg = Color.White;
            _spriteBatch.Draw(_whiteTexture, _httpRect, bg);
            DrawBorder(_httpRect, Color.White, 2);
            string label = "启动HTTP框架";
            Vector2 labelSize = _fontRenderer.MeasureString(label);
            Vector2 labelPos = new Vector2(
                _httpRect.X + (_httpRect.Width - labelSize.X) / 2,
                _httpRect.Y + (_httpRect.Height - labelSize.Y) / 2);
            _fontRenderer.DrawString(_spriteBatch, label, labelPos, fg);

            _spriteBatch.End();

            base.Draw(gameTime);
        }

        // ---- 绘制边框 ----
        private void DrawBorder(Rectangle rect, Color color, int thickness)
        {
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - thickness, rect.Width, thickness), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - thickness, rect.Y, thickness, rect.Height), color);
        }
    }
}
