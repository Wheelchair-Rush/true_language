using TrueLanguage.General;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Runtime.InteropServices;

namespace TrueLanguage.Launcher_Core
{
    public enum ResizeEdge
    {
        None,
        Left,
        Right,
        Top,
        Bottom,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }

    public class LauncherScene
    {
        // ---- SDL2 API ----
        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_MinimizeWindow(IntPtr window);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_RestoreWindow(IntPtr window);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_SetWindowFullscreen(IntPtr window, uint flags);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SDL_GetWindowFlags(IntPtr window);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SDL_GetGlobalMouseState(out int x, out int y);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_GetWindowSize(IntPtr window, out int w, out int h);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_SetWindowSize(IntPtr window, int w, int h);

        [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_GetWindowPosition(IntPtr window, out int x, out int y);

        private const uint SDL_WINDOW_FULLSCREEN_DESKTOP = 0x00001001;
        private const uint SDL_WINDOW_MINIMIZED = 0x00000020;
        private const uint SDL_BUTTON_LMASK = 0x00000001;

        private const int ResizeEdgeSize = 8;
        private const int MinWindowWidth = 400;
        private const int MinWindowHeight = 300;
        private const int ButtonMargin = 20;

        private readonly Game _game;
        private readonly GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private SkiaFontRenderer _fontRenderer;
        private Texture2D _whiteTexture;

        // ---- UI 元素 ----
        private Rectangle _newGameRect;
        private Rectangle _closeRect;
        private Rectangle _fullscreenRect;
        private Rectangle _minimizeRect;

        // ---- 新增：五个测试按钮 ----
        private Rectangle[] _testRects;          // 存放五个按钮的矩形区域
        private readonly string[] _testLabels = { "测试1", "测试2", "测试3", "测试4", "测试5" };

        // ---- 窗口交互状态 ----
        private bool _isDragging;
        private Point _dragOffset;
        private bool _isResizing;
        private ResizeEdge _resizeEdge;
        private Rectangle _resizeStartRect;
        private Point _resizeStartMouse;
        private Rectangle _windowedRect;
        private MouseCursor _currentCursor;

        // ---- 尺寸守卫 ----
        private Point _lastWindowSize;
        private bool _allowSizeChange;

        // ---- 文本 ----
        private const string NewGameText = "新游戏";
        private const string CloseSymbol = "X";
        private const string FullscreenText = "全屏";
        private const string RestoreText = "还原";
        private const string MinimizeSymbol = "-";
        private const string TitleText = "TrueLanguage 真实语言";

        private MouseState _currentMouse;
        private MouseState _previousMouse;
        private bool _altEnterPressed;

        public bool IsReady { get; private set; }

        public LauncherScene(Game game, GraphicsDeviceManager graphics)
        {
            _game = game;
            _graphics = graphics;
            _currentCursor = MouseCursor.Arrow;
            _allowSizeChange = false;
            _testRects = new Rectangle[5]; // 初始化数组
        }

        public void LoadContent(ContentManager content)
        {
            _spriteBatch = new SpriteBatch(_game.GraphicsDevice);
            _fontRenderer = new SkiaFontRenderer("Microsoft YaHei", 16);
            _fontRenderer.Initialize(_game.GraphicsDevice);
            _whiteTexture = new Texture2D(_game.GraphicsDevice, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });
            UpdateLayout();
            IsReady = true;
        }

        public void UpdateLayout()
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;

            // ---- 左下角“新游戏” ----
            int btnW = 200, btnH = 50;
            _newGameRect = new Rectangle(ButtonMargin, h - btnH - ButtonMargin, btnW, btnH);

            // ---- 右上角系统按钮 ----
            int size = 40, margin = 12, top = 12;
            int rightX = w - margin - size;
            _closeRect = new Rectangle(rightX, top, size, size);
            _fullscreenRect = new Rectangle(rightX - size - 6, top, size, size);
            _minimizeRect = new Rectangle(rightX - 2 * (size + 6), top, size, size);

            // ---- 新增：五个测试按钮（右下角垂直向上排列） ----
            int testBtnW = 200;
            int testBtnH = 30;
            int spacing = 5;
            int startX = w - testBtnW - ButtonMargin;
            int startY = h - testBtnH - ButtonMargin; // 最下面一个按钮的位置

            for (int i = 0; i < 5; i++)
            {
                // 从下往上：第0个在最下面，第4个在最上面
                int y = startY - i * (testBtnH + spacing);
                _testRects[i] = new Rectangle(startX, y, testBtnW, testBtnH);
            }

            // 更新记录的窗口尺寸
            IntPtr hWnd = _game.Window.Handle;
            if (hWnd != IntPtr.Zero)
            {
                SDL_GetWindowSize(hWnd, out int curW, out int curH);
                _lastWindowSize = new Point(curW, curH);
            }
        }

        public void Update(GameTime gameTime)
        {
            _previousMouse = _currentMouse;
            _currentMouse = Mouse.GetState();
            Point mousePos = new Point(_currentMouse.X, _currentMouse.Y);

            var viewport = _game.GraphicsDevice.Viewport;
            int vw = viewport.Width;
            int vh = viewport.Height;
            Rectangle titleArea = new Rectangle(0, 0, vw, 50);
            bool inTitle = titleArea.Contains(mousePos);
            bool onSysBtn = _closeRect.Contains(mousePos) || _fullscreenRect.Contains(mousePos) || _minimizeRect.Contains(mousePos);

            // ---- 尺寸守卫 ----
            IntPtr hWnd = _game.Window.Handle;
            if (hWnd != IntPtr.Zero && !IsFullscreenNow())
            {
                SDL_GetWindowSize(hWnd, out int curW, out int curH);
                Point curSize = new Point(curW, curH);
                if (curSize != _lastWindowSize && !_allowSizeChange)
                {
                    SDL_SetWindowSize(hWnd, _lastWindowSize.X, _lastWindowSize.Y);
                    SyncBackBufferToWindow();
                    UpdateLayout();
                }
            }

            // ---- 鼠标光标 ----
            UpdateCursor(mousePos, vw, vh);

            // ---- 按下处理 ----
            if (_currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                if (onSysBtn)
                {
                    // 系统按钮点击在下方统一处理
                }
                else if (!IsFullscreenNow())
                {
                    _resizeEdge = GetResizeEdge(mousePos, vw, vh);
                    if (_resizeEdge != ResizeEdge.None)
                    {
                        _allowSizeChange = true;
                        SDL_GetWindowPosition(hWnd, out int wx, out int wy);
                        SDL_GetWindowSize(hWnd, out int ww, out int wh);
                        _resizeStartRect = new Rectangle(wx, wy, ww, wh);
                        SDL_GetGlobalMouseState(out _resizeStartMouse.X, out _resizeStartMouse.Y);
                        _isResizing = true;
                    }
                    else if (inTitle)
                    {
                        _isDragging = true;
                        _dragOffset = new Point(mousePos.X, mousePos.Y);
                    }
                }
            }

            // ---- 拖动窗口 ----
            if (_isDragging)
            {
                uint buttons = SDL_GetGlobalMouseState(out int gx, out int gy);
                if ((buttons & SDL_BUTTON_LMASK) != 0)
                {
                    _game.Window.Position = new Point(gx - _dragOffset.X, gy - _dragOffset.Y);
                }
                else
                {
                    _isDragging = false;
                }
            }

            // ---- 调整尺寸 ----
            if (_isResizing)
            {
                uint buttons = SDL_GetGlobalMouseState(out int gx, out int gy);
                if ((buttons & SDL_BUTTON_LMASK) != 0)
                {
                    ApplyResize(gx, gy);
                }
                else
                {
                    _isResizing = false;
                    _allowSizeChange = false;
                    SDL_GetWindowSize(hWnd, out int finalW, out int finalH);
                    _lastWindowSize = new Point(finalW, finalH);
                    SyncBackBufferToWindow();
                    UpdateLayout();
                }
            }

            // ---- Alt+Enter 全屏 ----
            var keyState = Keyboard.GetState();
            bool altDown = keyState.IsKeyDown(Keys.LeftAlt) || keyState.IsKeyDown(Keys.RightAlt);
            bool enterDown = keyState.IsKeyDown(Keys.Enter);
            if (altDown && enterDown && !_altEnterPressed)
            {
                _altEnterPressed = true;
                ToggleFullscreen();
            }
            else if (!altDown || !enterDown)
                _altEnterPressed = false;

            // ---- 按钮点击 ----
            if (_currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                if (_newGameRect.Contains(mousePos))
                    OnNewGame();
                else if (_closeRect.Contains(mousePos))
                    _game.Exit();
                else if (_fullscreenRect.Contains(mousePos))
                    ToggleFullscreen();
                else if (_minimizeRect.Contains(mousePos))
                    MinimizeWindow();
                else
                {
                    // 检测五个测试按钮
                    for (int i = 0; i < _testRects.Length; i++)
                    {
                        if (_testRects[i].Contains(mousePos))
                        {
                            OnTestButtonClicked(i);
                            break;
                        }
                    }
                }
            }
        }

        // ---- 新增：测试按钮点击处理 ----
        private void OnTestButtonClicked(int index)
        {
            string msg = $"你点击了 {_testLabels[index]}";
            _game.Window.Title = msg;
            System.Diagnostics.Debug.WriteLine(msg);
            // 这里你可以替换成任何你想要的功能，比如打开调试面板等
        }

        // ---- 光标更新 ----
        private void UpdateCursor(Point mousePos, int vw, int vh)
        {
            MouseCursor cursor;
            if (IsFullscreenNow() || _isDragging || _isResizing)
                cursor = MouseCursor.Arrow;
            else
            {
                switch (GetResizeEdge(mousePos, vw, vh))
                {
                    case ResizeEdge.Left:
                    case ResizeEdge.Right:
                        cursor = MouseCursor.SizeWE;
                        break;
                    case ResizeEdge.Top:
                    case ResizeEdge.Bottom:
                        cursor = MouseCursor.SizeNS;
                        break;
                    case ResizeEdge.TopLeft:
                    case ResizeEdge.BottomRight:
                        cursor = MouseCursor.SizeNWSE;
                        break;
                    case ResizeEdge.TopRight:
                    case ResizeEdge.BottomLeft:
                        cursor = MouseCursor.SizeNESW;
                        break;
                    default:
                        cursor = MouseCursor.Arrow;
                        break;
                }
            }
            if (_currentCursor != cursor)
            {
                Mouse.SetCursor(cursor);
                _currentCursor = cursor;
            }
        }

        // ---- 获取边缘热区 ----
        private ResizeEdge GetResizeEdge(Point p, int w, int h)
        {
            if (w <= 0 || h <= 0) return ResizeEdge.None;
            bool left = p.X <= ResizeEdgeSize;
            bool right = p.X >= w - ResizeEdgeSize;
            bool top = p.Y <= ResizeEdgeSize;
            bool bottom = p.Y >= h - ResizeEdgeSize;

            if (left && top) return ResizeEdge.TopLeft;
            if (right && top) return ResizeEdge.TopRight;
            if (left && bottom) return ResizeEdge.BottomLeft;
            if (right && bottom) return ResizeEdge.BottomRight;
            if (left) return ResizeEdge.Left;
            if (right) return ResizeEdge.Right;
            if (top) return ResizeEdge.Top;
            if (bottom) return ResizeEdge.Bottom;
            return ResizeEdge.None;
        }

        // ---- 应用尺寸调整 ----
        private void ApplyResize(int gx, int gy)
        {
            int dx = gx - _resizeStartMouse.X;
            int dy = gy - _resizeStartMouse.Y;
            int x = _resizeStartRect.X, y = _resizeStartRect.Y;
            int w = _resizeStartRect.Width, h = _resizeStartRect.Height;

            switch (_resizeEdge)
            {
                case ResizeEdge.Left: x += dx; w -= dx; break;
                case ResizeEdge.Right: w += dx; break;
                case ResizeEdge.Top: y += dy; h -= dy; break;
                case ResizeEdge.Bottom: h += dy; break;
                case ResizeEdge.TopLeft: x += dx; w -= dx; y += dy; h -= dy; break;
                case ResizeEdge.TopRight: w += dx; y += dy; h -= dy; break;
                case ResizeEdge.BottomLeft: x += dx; w -= dx; h += dy; break;
                case ResizeEdge.BottomRight: w += dx; h += dy; break;
            }

            if (w < MinWindowWidth)
            {
                if (IsLeftEdge(_resizeEdge))
                    x = _resizeStartRect.Right - MinWindowWidth;
                w = MinWindowWidth;
            }
            if (h < MinWindowHeight)
            {
                if (IsTopEdge(_resizeEdge))
                    y = _resizeStartRect.Bottom - MinWindowHeight;
                h = MinWindowHeight;
            }

            IntPtr hWnd = _game.Window.Handle;
            _game.Window.Position = new Point(x, y);
            SDL_SetWindowSize(hWnd, w, h);
        }

        private static bool IsLeftEdge(ResizeEdge edge) =>
            edge == ResizeEdge.Left || edge == ResizeEdge.TopLeft || edge == ResizeEdge.BottomLeft;
        private static bool IsTopEdge(ResizeEdge edge) =>
            edge == ResizeEdge.Top || edge == ResizeEdge.TopLeft || edge == ResizeEdge.TopRight;

        // ---- 全屏切换 ----
        private void ToggleFullscreen()
        {
            IntPtr hWnd = _game.Window.Handle;
            if (hWnd == IntPtr.Zero)
                return;

            _isDragging = false;
            _isResizing = false;
            _allowSizeChange = true;

            if (IsFullscreenNow())
            {
                SDL_SetWindowFullscreen(hWnd, 0);
                if (_windowedRect.Width > 0 && _windowedRect.Height > 0)
                {
                    SDL_SetWindowSize(hWnd, _windowedRect.Width, _windowedRect.Height);
                    _game.Window.Position = new Point(_windowedRect.X, _windowedRect.Y);
                }
            }
            else
            {
                SDL_GetWindowPosition(hWnd, out int wx, out int wy);
                SDL_GetWindowSize(hWnd, out int ww, out int wh);
                _windowedRect = new Rectangle(wx, wy, ww, wh);
                SDL_SetWindowFullscreen(hWnd, SDL_WINDOW_FULLSCREEN_DESKTOP);
            }

            SyncBackBufferToWindow();
            UpdateLayout();
            _allowSizeChange = false;

            SDL_GetWindowSize(hWnd, out int finalW, out int finalH);
            _lastWindowSize = new Point(finalW, finalH);
        }

        // ---- 最小化 / 恢复 ----
        private void MinimizeWindow()
        {
            IntPtr hWnd = _game.Window.Handle;
            if (hWnd == IntPtr.Zero) return;
            if (IsWindowMinimized())
                SDL_RestoreWindow(hWnd);
            else
                SDL_MinimizeWindow(hWnd);
        }

        private bool IsFullscreenNow()
        {
            IntPtr hWnd = _game.Window.Handle;
            return hWnd != IntPtr.Zero && (SDL_GetWindowFlags(hWnd) & SDL_WINDOW_FULLSCREEN_DESKTOP) != 0;
        }

        private bool IsWindowMinimized()
        {
            IntPtr hWnd = _game.Window.Handle;
            return hWnd != IntPtr.Zero && (SDL_GetWindowFlags(hWnd) & SDL_WINDOW_MINIMIZED) != 0;
        }

        private void SyncBackBufferToWindow()
        {
            IntPtr hWnd = _game.Window.Handle;
            if (hWnd == IntPtr.Zero) return;
            SDL_GetWindowSize(hWnd, out int w, out int h);
            if (_graphics.PreferredBackBufferWidth != w || _graphics.PreferredBackBufferHeight != h)
            {
                _graphics.PreferredBackBufferWidth = w;
                _graphics.PreferredBackBufferHeight = h;
                _graphics.ApplyChanges();
            }
        }

        private void OnNewGame()
        {
            string gamePath = LocateGameExecutable();
            if (string.IsNullOrEmpty(gamePath))
            {
                _game.Window.Title = "未找到游戏主菜单程序，请确认 TrueLanguage_Game 已构建";
                System.Diagnostics.Debug.WriteLine("未找到游戏主菜单程序（TrueLanguage_Game.exe）");
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(gamePath);
            }
            catch (Exception ex)
            {
                _game.Window.Title = "启动游戏失败：" + ex.Message;
                System.Diagnostics.Debug.WriteLine($"启动游戏失败：{ex}");
            }
        }

        private string LocateGameExecutable()
        {
            const string gameExeName = "TrueLanguage_Game.exe";
            string baseDir = AppContext.BaseDirectory.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);

            string parentDir = System.IO.Path.GetDirectoryName(baseDir) ?? baseDir;
            string debugCandidate = System.IO.Path.Combine(parentDir, "Game", "net9.0", gameExeName);
            if (System.IO.File.Exists(debugCandidate))
                return debugCandidate;

            string sameDirCandidate = System.IO.Path.Combine(baseDir, gameExeName);
            if (System.IO.File.Exists(sameDirCandidate))
                return sameDirCandidate;

            return null;
        }

        // ---- 绘制 ----
        public void Draw(GameTime gameTime)
        {
            _game.GraphicsDevice.Clear(Color.Black);
            _spriteBatch.Begin();

            var viewport = _game.GraphicsDevice.Viewport;
            int w = viewport.Width;

            // 标题
            Vector2 titleSize = _fontRenderer.MeasureString(TitleText);
            Vector2 titlePos = new Vector2((w - titleSize.X) / 2, 80);
            _fontRenderer.DrawString(_spriteBatch, TitleText, titlePos, Color.Orange);

            // 左下角“新游戏”
            bool hoverNew = _newGameRect.Contains(_currentMouse.X, _currentMouse.Y);
            DrawButton(_newGameRect, NewGameText, hoverNew, withBorder: false);

            // 右上角系统按钮
            bool hoverClose = _closeRect.Contains(_currentMouse.X, _currentMouse.Y);
            bool hoverFull = _fullscreenRect.Contains(_currentMouse.X, _currentMouse.Y);
            bool hoverMin = _minimizeRect.Contains(_currentMouse.X, _currentMouse.Y);
            string fullSymbol = IsFullscreenNow() ? RestoreText : FullscreenText;
            DrawSysButton(_closeRect, CloseSymbol, hoverClose);
            DrawSysButton(_fullscreenRect, fullSymbol, hoverFull);
            DrawSysButton(_minimizeRect, MinimizeSymbol, hoverMin);

            // ---- 绘制五个测试按钮（无边框，与新游戏一致） ----
            for (int i = 0; i < _testRects.Length; i++)
            {
                bool hover = _testRects[i].Contains(_currentMouse.X, _currentMouse.Y);
                DrawButton(_testRects[i], _testLabels[i], hover, withBorder: false);
            }

            _spriteBatch.End();
        }

        // ---- 绘制主按钮（无边框） ----
        private void DrawButton(Rectangle rect, string text, bool hover, bool withBorder = false)
        {
            Color bg = hover ? Color.Orange : Color.Black;
            Color fg = hover ? Color.Black : Color.Orange;
            _spriteBatch.Draw(_whiteTexture, rect, bg);
            if (withBorder)
                DrawBorder(rect, Color.Orange, 2);
            Vector2 size = _fontRenderer.MeasureString(text);
            Vector2 pos = new Vector2(rect.X + (rect.Width - size.X) / 2, rect.Y + (rect.Height - size.Y) / 2);
            _fontRenderer.DrawString(_spriteBatch, text, pos, fg);
        }

        // ---- 绘制系统按钮（带边框） ----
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