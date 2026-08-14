// zanting_menu 暂停菜单（游戏内按 ESC 弹出）
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.General;

namespace TrueLanguage.Map.Hudon
{
    /// <summary>
    /// 游戏暂停菜单：按 ESC 弹出，提供「返回继续游戏 / 存档 / 读取存档 / 返回主菜单 / 关闭游戏」按钮
    /// 「返回主菜单」「关闭游戏」两个危险按钮需二次点击确认（与主菜单退出风格一致）
    /// 黑底橙字电致发光风格，与主菜单保持一致
    /// </summary>
    public class PauseMenuScene
    {
        // ===== 按钮回调 =====
        /// <summary>返回继续游戏</summary>
        public Action OnResume;
        /// <summary>存档</summary>
        public Action OnSave;
        /// <summary>读取存档</summary>
        public Action OnLoad;
        /// <summary>返回主菜单（二次确认后触发）</summary>
        public Action OnMainMenu;
        /// <summary>关闭游戏（二次确认后触发）</summary>
        public Action OnExit;

        // ===== 渲染资源 =====
        private GraphicsDevice _graphicsDevice;
        private SpriteBatch _spriteBatch;
        private SkiaFontRenderer _fontRenderer;
        private Texture2D _whiteTexture;

        // ===== 按钮区域 =====
        private Rectangle _resumeRect;
        private Rectangle _saveRect;
        private Rectangle _loadRect;
        private Rectangle _mainMenuRect;
        private Rectangle _exitRect;

        // ===== 鼠标状态 =====
        private MouseState _currentMouse;
        private MouseState _previousMouse;

        // ===== 二次确认状态 =====
        private enum ConfirmState { None, ConfirmMainMenu, ConfirmExit }
        private ConfirmState _confirmState = ConfirmState.None;

        // ===== 布局常量 =====
        private const int ButtonWidth = 260;
        private const int ButtonHeight = 50;
        private const int Spacing = 20;
        private const string PauseTitle = "— 暂停 —";

        /// <summary>
        /// 构造函数：创建暂停菜单所需渲染资源
        /// </summary>
        /// <param name="graphicsDevice">图形设备</param>
        public PauseMenuScene(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _fontRenderer = new SkiaFontRenderer("Microsoft YaHei", 16);
            _fontRenderer.Initialize(graphicsDevice);
            _whiteTexture = new Texture2D(graphicsDevice, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });
            UpdateLayout();
        }

        /// <summary>
        /// 根据视口尺寸重新计算按钮位置
        /// </summary>
        public void UpdateLayout()
        {
            var viewport = _graphicsDevice.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;
            int startX = (w - ButtonWidth) / 2;
            int totalH = ButtonHeight * 5 + Spacing * 4;
            int startY = (h - totalH) / 2 - 20;

            _resumeRect = new Rectangle(startX, startY, ButtonWidth, ButtonHeight);
            _saveRect = new Rectangle(startX, startY + ButtonHeight + Spacing, ButtonWidth, ButtonHeight);
            _loadRect = new Rectangle(startX, startY + (ButtonHeight + Spacing) * 2, ButtonWidth, ButtonHeight);
            _mainMenuRect = new Rectangle(startX, startY + (ButtonHeight + Spacing) * 3, ButtonWidth, ButtonHeight);
            _exitRect = new Rectangle(startX, startY + (ButtonHeight + Spacing) * 4, ButtonWidth, ButtonHeight);
        }

        /// <summary>
        /// 每帧更新：检测按钮点击与二次确认逻辑
        /// </summary>
        /// <param name="gameTime">游戏时间（未使用，保留签名兼容）</param>
        public void Update(GameTime gameTime)
        {
            _previousMouse = _currentMouse;
            _currentMouse = Mouse.GetState();
            Point mousePos = new Point(_currentMouse.X, _currentMouse.Y);

            // 按下瞬间检测
            if (_currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                if (_resumeRect.Contains(mousePos))
                {
                    _confirmState = ConfirmState.None;
                    OnResume?.Invoke();
                }
                else if (_saveRect.Contains(mousePos))
                {
                    _confirmState = ConfirmState.None;
                    OnSave?.Invoke();
                }
                else if (_loadRect.Contains(mousePos))
                {
                    _confirmState = ConfirmState.None;
                    OnLoad?.Invoke();
                }
                else if (_mainMenuRect.Contains(mousePos) || _exitRect.Contains(mousePos))
                {
                    // 返回主菜单 / 关闭游戏：二次确认
                    if (IsDangerButton(mousePos) == ConfirmState.ConfirmMainMenu)
                    {
                        if (_confirmState == ConfirmState.ConfirmMainMenu)
                        {
                            _confirmState = ConfirmState.None;
                            OnMainMenu?.Invoke();
                        }
                        else
                        {
                            _confirmState = ConfirmState.ConfirmMainMenu;
                        }
                    }
                    else if (IsDangerButton(mousePos) == ConfirmState.ConfirmExit)
                    {
                        if (_confirmState == ConfirmState.ConfirmExit)
                        {
                            _confirmState = ConfirmState.None;
                            OnExit?.Invoke();
                        }
                        else
                        {
                            _confirmState = ConfirmState.ConfirmExit;
                        }
                    }
                }
                else
                {
                    // 点击其他区域可撤销确认状态
                    _confirmState = ConfirmState.None;
                }
            }

            // 鼠标移出危险按钮时撤销确认（若当前确认与该按钮不符）
            if (_confirmState == ConfirmState.ConfirmMainMenu && !_mainMenuRect.Contains(mousePos))
                _confirmState = ConfirmState.None;
            if (_confirmState == ConfirmState.ConfirmExit && !_exitRect.Contains(mousePos))
                _confirmState = ConfirmState.None;
        }

        /// <summary>
        /// 判断鼠标位置命中的危险按钮（返回主菜单 / 关闭游戏）
        /// </summary>
        /// <param name="pos">鼠标位置</param>
        /// <returns>命中的确认状态；若未命中危险按钮返回 ConfirmState.None</returns>
        private ConfirmState IsDangerButton(Point pos)
        {
            if (_mainMenuRect.Contains(pos)) return ConfirmState.ConfirmMainMenu;
            if (_exitRect.Contains(pos)) return ConfirmState.ConfirmExit;
            return ConfirmState.None;
        }

        /// <summary>
        /// 绘制暂停菜单（覆盖在半透明黑底上）
        /// </summary>
        /// <param name="gameTime">游戏时间（未使用，保留签名兼容）</param>
        public void Draw(GameTime gameTime)
        {
            var viewport = _graphicsDevice.Viewport;

            // 半透明黑色遮罩，突出暂停菜单
            _spriteBatch.Begin();
            _spriteBatch.Draw(_whiteTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), new Color(0, 0, 0, 180));

            // 标题
            Vector2 titleSize = _fontRenderer.MeasureString(PauseTitle);
            _fontRenderer.DrawString(_spriteBatch, PauseTitle,
                new Vector2((viewport.Width - titleSize.X) / 2, _resumeRect.Y - 55), Color.Orange);

            // 普通按钮
            DrawButton(_resumeRect, "返回继续游戏", false);
            DrawButton(_saveRect, "存档", false);
            DrawButton(_loadRect, "读取存档", false);

            // 危险按钮（带二次确认样式）
            DrawDangerButton(_mainMenuRect, "返回主菜单", _confirmState == ConfirmState.ConfirmMainMenu);
            DrawDangerButton(_exitRect, "关闭游戏", _confirmState == ConfirmState.ConfirmExit);

            _spriteBatch.End();
        }

        /// <summary>
        /// 绘制普通按钮（黑底橙字，悬停时反色）
        /// </summary>
        private void DrawButton(Rectangle rect, string text, bool hover)
        {
            Color bg = hover ? Color.Orange : Color.Black;
            Color fg = hover ? Color.Black : Color.Orange;
            _spriteBatch.Draw(_whiteTexture, rect, bg);
            DrawBorder(rect, Color.Orange, 2);
            Vector2 size = _fontRenderer.MeasureString(text);
            Vector2 pos = new Vector2(rect.X + (rect.Width - size.X) / 2, rect.Y + (rect.Height - size.Y) / 2);
            _fontRenderer.DrawString(_spriteBatch, text, pos, fg);
        }

        /// <summary>
        /// 绘制危险按钮（二次确认时转为橙色背景黑字警告样式）
        /// </summary>
        private void DrawDangerButton(Rectangle rect, string text, bool confirming)
        {
            bool hover = rect.Contains(_currentMouse.X, _currentMouse.Y);
            string label = confirming ? "确认？" : text;
            Color bg, fg;
            if (confirming)
            {
                bg = Color.Orange;
                fg = Color.Black;
            }
            else
            {
                bg = hover ? Color.Orange : Color.Black;
                fg = hover ? Color.Black : Color.Orange;
            }
            _spriteBatch.Draw(_whiteTexture, rect, bg);
            DrawBorder(rect, Color.Orange, 2);
            Vector2 size = _fontRenderer.MeasureString(label);
            Vector2 pos = new Vector2(rect.X + (rect.Width - size.X) / 2, rect.Y + (rect.Height - size.Y) / 2);
            _fontRenderer.DrawString(_spriteBatch, label, pos, fg);
        }

        /// <summary>
        /// 绘制矩形边框
        /// </summary>
        private void DrawBorder(Rectangle rect, Color color, int thickness)
        {
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - thickness, rect.Width, thickness), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - thickness, rect.Y, thickness, rect.Height), color);
        }

        /// <summary>
        /// 释放渲染资源
        /// </summary>
        public void Dispose()
        {
            _spriteBatch?.Dispose();
            _fontRenderer?.Dispose();
            _whiteTexture?.Dispose();
        }
    }
}
