using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using TrueLanguage.General;

namespace TrueLanguage.Menu
{
    /// <summary>
    /// 子菜单界面（独立于主菜单，可随时切换）
    /// 风格：与主菜单完全一致的黑底橙字电致发光风
    /// 布局：右下“继续”，左下“返回”（带二次确认）
    /// </summary>
    public class SubMenuScene
    {
        // 核心引用
        private Game _game;
        private GraphicsDevice _graphics;
        private SpriteBatch _spriteBatch;
        private SkiaFontRenderer _fontRenderer;
        private Texture2D _whiteTexture;

        // 按钮区域
        private Rectangle _continueRect;   // 右下
        private Rectangle _backRect;       // 左下

        // 返回按钮的双重确认状态
        private enum BackButtonState { Normal, Confirm }
        private BackButtonState _backState = BackButtonState.Normal;

        // 鼠标状态（防连点）
        private MouseState _currentMouse;
        private MouseState _previousMouse;

        // 返回回调（用于通知主菜单切回）
        private Action _onBack;

        // 标题文字（随便写一个，占位）
        private const string TitleText = "— 国家创建 —";

        /// <summary>
        /// 构造函数：传入主游戏和显卡设备
        /// </summary>
        public SubMenuScene(Game game, GraphicsDevice graphicsDevice, Action onBack = null)
        {
            _game = game;
            _graphics = graphicsDevice;
            _onBack = onBack;

            // 初始化画笔和字体（和主菜单用的一样）
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _fontRenderer = new SkiaFontRenderer("Microsoft YaHei", 16);
            _fontRenderer.Initialize(graphicsDevice);

            // 创建1x1白图（用于画按钮背景和边框）
            _whiteTexture = new Texture2D(graphicsDevice, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });

            // 根据当前窗口大小计算按钮位置
            UpdateLayout();
        }

        /// <summary>
        /// 根据视口大小重新计算按钮位置（窗口拉伸时调用）
        /// </summary>
        private void UpdateLayout()
        {
            var viewport = _graphics.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;

            int btnW = 200, btnH = 50;
            int margin = 20;

            // 右下角“继续”按钮
            _continueRect = new Rectangle(
                w - btnW - margin,
                h - btnH - margin,
                btnW,
                btnH
            );

            // 左下角“返回”按钮
            _backRect = new Rectangle(
                margin,
                h - btnH - margin,
                btnW,
                btnH
            );
        }

        /// <summary>
        /// 每帧更新（由主游戏调用）
        /// </summary>
        public void Update(GameTime gameTime)
        {
            // 记录鼠标状态
            _previousMouse = _currentMouse;
            _currentMouse = Mouse.GetState();
            Point mousePos = new Point(_currentMouse.X, _currentMouse.Y);

            // ---- 检测鼠标左键按下瞬间 ----
            if (_currentMouse.LeftButton == ButtonState.Pressed &&
                _previousMouse.LeftButton == ButtonState.Released)
            {
                // 点击“继续”按钮（直接执行，无需确认）
                if (_continueRect.Contains(mousePos))
                {
                    OnContinueClicked();
                }
                // 点击“返回”按钮（带双重确认）
                else if (_backRect.Contains(mousePos))
                {
                    OnBackClicked();
                }
                // 如果点击了空白区域，且返回处于“确认”状态，自动重置（防止误触后无法取消）
                else
                {
                    if (_backState == BackButtonState.Confirm)
                    {
                        _backState = BackButtonState.Normal;
                    }
                }
            }

            // ---- 如果鼠标离开返回按钮，自动取消“确认”状态（和主菜单退出按钮逻辑一致） ----
            if (_backState == BackButtonState.Confirm && !_backRect.Contains(mousePos))
            {
                _backState = BackButtonState.Normal;
            }
        }

        /// <summary>
        /// “继续”按钮点击事件
        /// </summary>
        private void OnContinueClicked()
        {
            // 这里写你真正想做的事，比如：
            // 1. 关闭这个子菜单，回到游戏
            // 2. 或者保存当前设置
            // 因为是演示，我们只改一下窗口标题让你看到效果
            _game.Window.Title = "已点击“继续”";

            // 如果你想让这个子菜单消失，你可以通知主游戏切换场景：
            // 假设主游戏里有一个 public Scene CurrentScene 属性
            // 你可以写： ((MainGame)_game).CurrentScene = 之前的游戏场景;
            System.Diagnostics.Debug.WriteLine("继续按钮被点击");
        }

        /// <summary>
        /// “返回”按钮点击事件（带双重确认）
        /// </summary>
       	private void OnBackClicked()
        {
            if (_backState == BackButtonState.Normal)
            {
                // 第一次点击：进入确认状态
                _backState = BackButtonState.Confirm;
            }
            else // 已经是 Confirm 状态，第二次点击
            {
                // 真正执行返回操作 — 调用回调通知主菜单切回
                _backState = BackButtonState.Normal;
                _onBack?.Invoke();
                System.Diagnostics.Debug.WriteLine("返回主菜单（二次确认通过）");
            }
        }

        /// <summary>
        /// 绘制界面（由主游戏调用）
        /// </summary>
        public void Draw(GameTime gameTime)
        {
            // 清屏为黑色（与主菜单背景一致）
            _graphics.Clear(Color.Black);

            _spriteBatch.Begin();

            var viewport = _graphics.Viewport;
            int w = viewport.Width;
            int h = viewport.Height;

            // ---- 绘制标题（居中） ----
            Vector2 titleSize = _fontRenderer.MeasureString(TitleText);
            Vector2 titlePos = new Vector2((w - titleSize.X) / 2, 80);
            _fontRenderer.DrawString(_spriteBatch, TitleText, titlePos, Color.Orange);

            // ---- 绘制“继续”按钮（右下） ----
            bool hoverContinue = _continueRect.Contains(_currentMouse.X, _currentMouse.Y);
            DrawButton(_continueRect, "继续", hoverContinue);

            // ---- 绘制“返回”按钮（左下，带确认状态） ----
            bool hoverBack = _backRect.Contains(_currentMouse.X, _currentMouse.Y);
            string backLabel = (_backState == BackButtonState.Confirm) ? "确认返回？" : "返回";

            // 如果是确认状态，强制变成橙色背景黑色文字（警告样式）
            if (_backState == BackButtonState.Confirm)
            {
                DrawButton(_backRect, backLabel, true, Color.Orange, Color.Black);
            }
            else
            {
                DrawButton(_backRect, backLabel, hoverBack);
            }

            _spriteBatch.End();
        }

        // ---- 下面的绘制辅助方法和主菜单一模一样（我直接搬过来） ----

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
            Vector2 pos = new Vector2(
                rect.X + (rect.Width - size.X) / 2,
                rect.Y + (rect.Height - size.Y) / 2
            );
            _fontRenderer.DrawString(_spriteBatch, text, pos, fg);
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