// chuangjian 创建子菜单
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
    /// 国名输入支持中文/外语（通过 InputHook 接入 IME 输入法、复制粘贴、光标编辑与回车提交）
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
        // 继续回调（用于通知主菜单切换到星系地图，携带星系大小、国名与历法初始年份）
        private Action<int, string, int> _onContinue;

        // 星系大小（右侧滚轮调节，1-182 圈）
        private int _mapSizeRings = 10;
        // 历法初始年份（中间键盘输入，默认 2000，上限 int.MaxValue）
        private int _calendarStartYear = 2000;
        // 年份输入文本缓冲（用于显示与编辑）
        private string _calendarYearText = "2000";
        // 年份输入光标位置（在 _calendarYearText 内）
        private int _calendarYearCaret = 4;
        // 年份输入焦点状态
        private bool _calendarInputFocused;
        // 国名最大长度（左侧文本框输入，文本与光标由 InputHook 管理）
        private const int NationNameMaxLength = 20;
        // 文本框焦点与光标
        private bool _nameInputFocused;
        private double _cursorTimer;
        private bool _cursorVisible;
        // 键盘状态（检测按下瞬间）
        private KeyboardState _currentKeyboard;
        private KeyboardState _previousKeyboard;
        // 滚轮状态
        private int _lastScrollWheelValue;
        // 左右两侧控件区域
        private Rectangle _nameInputRect;   // 左侧：国名输入框
        private Rectangle _sizeDisplayRect; // 右侧：星系大小显示区
        private Rectangle _calendarRect;    // 中间：历法初始年份调节区

        // 字符宽度估计（用于横向滚动偏移计算）
        private const int CharWidthPx = 16;

        // 输入钩子（IME 中文输入 + 复制粘贴 + 光标编辑 + 回车提交）
        private InputHook _inputHook;
        // 年份数字输入钩子（复用 InputHook，仅接受数字 0-9）
        private InputHook _calendarInputHook;

        // 标题文字
        private const string TitleText = "— 国家创建 —";

        /// <summary>
        /// 构造函数：传入主游戏和显卡设备
        /// </summary>
        /// <param name="onContinue">继续按钮回调（可选，携带星系大小、国名与历法初始年份）</param>
        public SubMenuScene(Game game, GraphicsDevice graphicsDevice, Action onBack = null, Action<int, string, int> onContinue = null)
        {
            _game = game;
            _graphics = graphicsDevice;
            _onBack = onBack;
            _onContinue = onContinue;

            // 初始化画笔和字体（和主菜单用的一样）
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _fontRenderer = new SkiaFontRenderer("Microsoft YaHei", 16);
            _fontRenderer.Initialize(graphicsDevice);

            // 创建1x1白图（用于画按钮背景和边框）
            _whiteTexture = new Texture2D(graphicsDevice, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });

            // 根据当前窗口大小计算按钮位置
            UpdateLayout();
            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;

            // 初始化输入钩子（支持中文 IME 输入、复制粘贴、光标编辑与回车提交）
            _inputHook = new InputHook { MaxLength = NationNameMaxLength };
            _inputHook.OnTextCommitted += OnInputTextCommitted;
            _inputHook.OnPaste += OnInputPaste;
            _inputHook.OnBackspace += OnInputBackspace;
            _inputHook.OnSubmit += OnInputSubmit;       // 回车 = 继续
            _inputHook.OnCopy += OnInputCopy;           // Ctrl+C 复制全部国名
            // 年份数字输入钩子（复用 InputHook，仅接受数字 0-9，最大 10 位以容纳 int.MaxValue）
            _calendarInputHook = new InputHook
            {
                MaxLength = 10,
                CharFilter = c => c >= '0' && c <= '9'
            };
            _calendarInputHook.SetText("2000");
            // 订阅 MonoGame 窗口文本输入事件（IME 合成提交的字符通过此事件送达）
            if (_game.Window != null)
            {
                _game.Window.TextInput += OnWindowTextInput;
            }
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

            // 左侧：国名输入框
            _nameInputRect = new Rectangle(margin, 160, 300, 40);
            // 右侧：星系大小显示区
            _sizeDisplayRect = new Rectangle(w - 300 - margin, 160, 300, 40);
            // 中间：历法初始年份调节区
            int calW = 200, calH = 40;
            int calX = (w - calW) / 2;
            _calendarRect = new Rectangle(calX, 160, calW, calH);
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

            // 记录键盘状态（用于按下瞬间检测）
            _previousKeyboard = _currentKeyboard;
            _currentKeyboard = Keyboard.GetState();

            // ---- 滚轮调节星系大小（右侧区域） ----
            int scrollDelta = _currentMouse.ScrollWheelValue - _lastScrollWheelValue;
            if (scrollDelta != 0 && _sizeDisplayRect.Contains(mousePos))
            {
                _mapSizeRings = Math.Clamp(_mapSizeRings + (scrollDelta > 0 ? 1 : -1), 1, 182);
            }
            _lastScrollWheelValue = _currentMouse.ScrollWheelValue;

            // ---- 光标闪烁计时 ----
            _cursorTimer += gameTime.ElapsedGameTime.TotalSeconds;
            if (_cursorTimer >= 0.5)
            {
                _cursorTimer = 0;
                _cursorVisible = !_cursorVisible;
            }

            // ---- 检测鼠标左键按下瞬间，切换输入框焦点 ----
            if (_currentMouse.LeftButton == ButtonState.Pressed &&
                _previousMouse.LeftButton == ButtonState.Released)
            {
                // 点击国名输入框：聚焦；点击其他区域：失焦国名（保持焦点直到点击别处）
                _nameInputFocused = _nameInputRect.Contains(mousePos);

                // 点击年份框切换焦点
                _calendarInputFocused = _calendarRect.Contains(mousePos);
                // 点击其他区域时失焦年份，提交当前年份文本
                if (!_calendarInputFocused && !_nameInputRect.Contains(mousePos))
                {
                    UpdateCalendarYearFromHook();
                }
            }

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
                // 如果点击了空白区域，且返回处于“确认”状态，自动重置
                else
                {
                    if (_backState == BackButtonState.Confirm)
                    {
                        _backState = BackButtonState.Normal;
                    }
                }
            }

            // ---- 如果鼠标离开返回按钮，自动取消“确认”状态 ----
            if (_backState == BackButtonState.Confirm && !_backRect.Contains(mousePos))
            {
                _backState = BackButtonState.Normal;
            }

            // ---- 输入钩子每帧更新（检测复制粘贴、方向键、回车等快捷键，并将焦点类型绑定到场景） ----
            if (_nameInputFocused)
            {
                // 设置 IME 候选框位置到输入框，激活文本输入
                _inputHook.SetTextInputRect(_nameInputRect);
                _inputHook.StartTextInput();
                // 仅国名框聚焦时才处理键盘（退格/方向键/回车等），避免与年份框的退格输入冲突
                _inputHook.Update(gameTime);
            }
            else
            {
                _inputHook.StopTextInput();
            }

            // ---- 年份键盘输入（年份框聚焦时接受数字与退格） ----
            if (_calendarInputFocused)
            {
                _calendarInputHook.SetTextInputRect(_calendarRect);
                _calendarInputHook.StartTextInput();
                _calendarInputHook.Update(gameTime);
            }
            else
            {
                _calendarInputHook.StopTextInput();
            }
        }

        /// <summary>
        /// MonoGame 窗口文本输入事件（IME 合成提交的字符或普通键盘字符）
        /// </summary>
        private void OnWindowTextInput(object sender, TextInputEventArgs e)
        {
            char c = e.Character;
            // 过滤控制字符、退格、回车、制表符等不可见字符，避免插入黑框字符
            if (c == 0 || char.IsControl(c) || char.IsWhiteSpace(c)) return;
            if (_nameInputFocused)
                _inputHook.CommitText(c.ToString());
            else if (_calendarInputFocused)
                _calendarInputHook.CommitText(c.ToString());
        }

        /// <summary>
        /// IME 提交的中文/外语字符在光标处插入国名（受 NationNameMaxLength 限制）
        /// </summary>
        private void OnInputTextCommitted(string text)
        {
            if (!_nameInputFocused || string.IsNullOrEmpty(text)) return;
            _inputHook.InsertText(text);
        }

        /// <summary>
        /// 粘贴的文本在光标处插入国名
        /// </summary>
        private void OnInputPaste(string text)
        {
            if (!_nameInputFocused || string.IsNullOrEmpty(text)) return;
            _inputHook.InsertText(text);
        }

        /// <summary>
        /// 退格删除光标前一个字符
        /// </summary>
        private void OnInputBackspace()
        {
            if (!_nameInputFocused) return;
            _inputHook.Backspace();
        }

        /// <summary>
        /// 回车提交：回调「继续」，回车等价于点击「继续」按钮
        /// </summary>
        private void OnInputSubmit(string text)
        {
            if (!_nameInputFocused) return;
            OnContinueClicked();
        }

        /// <summary>
        /// 复制触发：将当前全部国名复制到系统剪贴板
        /// </summary>
        private void OnInputCopy()
        {
            if (!_nameInputFocused) return;
            _inputHook.Copy(_inputHook.Text);
        }

        /// <summary>
        /// “继续”按钮点击事件（携带星系大小、国名与历法初始年份）
        /// </summary>
        private void OnContinueClicked()
        {
            System.Diagnostics.Debug.WriteLine("继续按钮被点击");
            // 提交年份：从数字输入钩子解析最终年份
            UpdateCalendarYearFromHook();
            // 通知主菜单切换到星系地图场景（携带星系大小、国名与历法初始年份）
            _onContinue?.Invoke(_mapSizeRings, _inputHook.Text, _calendarStartYear);
        }

        /// <summary>
        /// 从年份数字输入钩子解析最终年份，更新 _calendarStartYear（处理 int 溢出与空值兜底）
        /// </summary>
        private void UpdateCalendarYearFromHook()
        {
            string text = _calendarInputHook.Text;
            if (long.TryParse(text, out long yearLong))
            {
                // 超过 int.MaxValue 自动改为最大值并锁死
                if (yearLong > int.MaxValue)
                {
                    _calendarStartYear = int.MaxValue;
                    _calendarInputHook.SetText(int.MaxValue.ToString());
                }
                else
                {
                    _calendarStartYear = (int)yearLong;
                }
            }
            else if (string.IsNullOrEmpty(text))
            {
                // 空文本时最小为 1
                _calendarStartYear = 1;
                _calendarInputHook.SetText("1");
            }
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

            // ---- 左侧：国家名输入框 ----
            _fontRenderer.DrawString(_spriteBatch, "国家名（支持中文）", new Vector2(_nameInputRect.X, _nameInputRect.Y - 28), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, _nameInputRect, _nameInputFocused ? new Color(50, 40, 40) : new Color(30, 30, 30));
            DrawBorder(_nameInputRect, _nameInputFocused ? Color.Orange : new Color(120, 120, 120), 1);

            // 绘制国名文本，光标插入到 CaretIndex 处，并处理超宽横向滚动
            string text = _inputHook.Text;
            int caret = _inputHook.CaretIndex;
            // 计算可显示的最大字符数（容纳框宽减两侧内边距）
            int maxChars = Math.Max(1, (_nameInputRect.Width - 12) / CharWidthPx);
            int visibleStart = 0;
            // 若光标超出可视区，则平移可视起点，使光标始终可见
            if (caret > maxChars)
            {
                visibleStart = caret - maxChars;
            }
            // 截取可视文本
            string visible;
            if (text.Length - visibleStart > maxChars)
                visible = text.Substring(visibleStart, text.Length - visibleStart > maxChars ? maxChars : text.Length - visibleStart);
            else
                visible = text.Substring(visibleStart);
            // 在可视文本内定位光标（相对位置）
            int visibleCaret = caret - visibleStart;
            // 插入光标竖线
            string display = visible.Insert(visibleCaret, (_nameInputFocused && _cursorVisible) ? "|" : "");
            float drawX = _nameInputRect.X + 6;
            // 若文本超宽，向左传入偏移量（由于已截取文本，偏移即从起点开始绘制）
            _fontRenderer.DrawString(_spriteBatch, display, new Vector2(drawX, _nameInputRect.Y + 12), Color.White);

            // ---- 右侧：星系大小（滚轮调节） ----
            _fontRenderer.DrawString(_spriteBatch, "星系大小（滚轮调节）", new Vector2(_sizeDisplayRect.X, _sizeDisplayRect.Y - 28), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, _sizeDisplayRect, new Color(30, 30, 50));
            DrawBorder(_sizeDisplayRect, new Color(120, 120, 160), 1);
            int totalHexes = 1 + 3 * _mapSizeRings * (_mapSizeRings + 1);
            string sizeText = $"半径: {_mapSizeRings} 圈 | 地块: {totalHexes}";
            _fontRenderer.DrawString(_spriteBatch, sizeText, new Vector2(_sizeDisplayRect.X + 6, _sizeDisplayRect.Y + 12), Color.White);

            // ---- 中间：历法初始年份（键盘输入数字） ----
            _fontRenderer.DrawString(_spriteBatch, "初始年份（键盘输入）", new Vector2(_calendarRect.X, _calendarRect.Y - 28), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, _calendarRect, _calendarInputFocused ? new Color(50, 50, 40) : new Color(30, 30, 50));
            DrawBorder(_calendarRect, _calendarInputFocused ? Color.Orange : new Color(120, 120, 160), 1);
            // 显示输入中的年份文本，聚焦时在光标位置追加闪烁光标
            string calText = _calendarInputHook.Text;
            int calCaret = _calendarInputHook.CaretIndex;
            string calDisplay = calText;
            if (_calendarInputFocused && _cursorVisible)
            {
                // 在光标位置插入闪烁竖线
                if (calCaret >= calText.Length)
                    calDisplay = calText + "|";
                else
                    calDisplay = calText.Insert(calCaret, "|");
            }
            _fontRenderer.DrawString(_spriteBatch, calDisplay, new Vector2(_calendarRect.X + 6, _calendarRect.Y + 12), Color.White);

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

        // ---- 下面的绘制辅助方法和主菜单一模一样 ----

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
