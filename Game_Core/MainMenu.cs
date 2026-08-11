using TrueLanguage.General;
using TrueLanguage.Menu;
using TrueLanguage.Core;
using TrueLanguage.Map;
using TrueLanguage.Map.Data;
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
        private enum SceneState { MainMenu, Chuajian, GalaxyMap, CelestialSystem }
        private SceneState _currentScene = SceneState.MainMenu;
        private SubMenuScene _chuajianScene;
        private GalaxyMapScene _galaxyMapScene;
        private CelestialSystemScene _celestialSystemScene;
        private CelestialBodyType _lastEnteredBodyType;

        // 退出按钮状态
        private enum ExitButtonState { Normal, Confirm }
        private ExitButtonState _exitState = ExitButtonState.Normal;

        // 鼠标状态
        private MouseState _currentMouse;
        private MouseState _previousMouse;
        private bool _mouseClickHandled;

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
        }

        /// <summary>
        /// 根据当前视口尺寸重新计算按钮位置
        /// </summary>
        private void UpdateLayout()
        {
            var viewport = GraphicsDevice.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;

            // ---- 左下角三个按钮（垂直排列） ----
            int btnW = 200, btnH = 50;
            int spacing = 20;
            int startX = 20;
            int startY = h - (btnH * 3 + spacing * 2) - 20;

            _newGameRect = new Rectangle(startX, startY, btnW, btnH);
            _loadRect = new Rectangle(startX, startY + btnH + spacing, btnW, btnH);
            _exitRect = new Rectangle(startX, startY + (btnH + spacing) * 2, btnW, btnH);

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
            // 如果已进入星系地图场景，交给 GalaxyMapScene 处理
            if (_currentScene == SceneState.GalaxyMap)
            {
                _galaxyMapScene?.Update(gameTime);
                base.Update(gameTime);
                return;
            }

            // 如果已进入天体系统场景，交给 CelestialSystemScene 处理
            if (_currentScene == SceneState.CelestialSystem)
            {
                _celestialSystemScene?.Update(gameTime);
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

            // ---- 按钮点击处理（按下瞬间） ----
            if (_currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                if (_newGameRect.Contains(mousePos))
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
            if (_chuajianScene == null)
            {
                _chuajianScene = new SubMenuScene(this, GraphicsDevice, () =>
                {
                    _currentScene = SceneState.MainMenu;
                    Window.Title = "TrueLanguage 主菜单";
                }, () =>
                {
                    OnEnterGalaxyMap();
                });
            }
            _currentScene = SceneState.Chuajian;
            Window.Title = "创建界面";
        }

        private void OnEnterGalaxyMap()
        {
            if (_galaxyMapScene == null)
            {
                _galaxyMapScene = new GalaxyMapScene(_graphics, 10);
                _galaxyMapScene.Initialize();
                _galaxyMapScene.LoadContent(GraphicsDevice);
                _galaxyMapScene.OnBack = () =>
                {
                    _galaxyMapScene?.Dispose();
                    _galaxyMapScene = null;
                    _currentScene = SceneState.MainMenu;
                    Window.Title = "TrueLanguage 主菜单";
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

            _celestialSystemScene = new CelestialSystemScene(_graphics, mainBodyType);
            _celestialSystemScene.Initialize();
            _celestialSystemScene.LoadContent(GraphicsDevice);
            _celestialSystemScene.OnBack = () =>
            {
                _celestialSystemScene?.Dispose();
                _celestialSystemScene = null;
                // 返回星系地图，重置防抖计时器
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
                base.Draw(gameTime);
                return;
            }

            // 如果已进入天体系统场景，交给 CelestialSystemScene 绘制
            if (_currentScene == SceneState.CelestialSystem)
            {
                _celestialSystemScene?.Draw(gameTime, GraphicsDevice);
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
