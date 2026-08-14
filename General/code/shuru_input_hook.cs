// shuru 输入钩子（通用文本编辑组件：中文输入法 IME + 复制粘贴 + 光标编辑 + 回车提交）
using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace TrueLanguage.General
{
    /// <summary>
    /// 通用文本编辑输入组件（系统A，无历史）
    /// 负责文本编辑、光标移动、复制粘贴、IME 输入、回车提交，不承担绘制（绘制由调用方场景负责）
    /// 通过事件回调与具体场景解耦
    /// </summary>
    /// <remarks>
    /// IME 接入方式（MonoGame DesktopGL）：
    /// 采用 MonoGame 官方暴露的 Window.TextInput 事件，其内部监听 SDL 的 SDL_TEXTINPUT 事件，
    /// 在用户提交中文/外语字符合成后触发，TextInputEventArgs.Character 即最终提交的字符。
    /// 调用方在场景中订阅该事件，将 e.Character 传给 CommitText()：
    ///   _inputHook = new InputHook();
    ///   Window.TextInput += (s, e) => _inputHook.CommitText(e.Character.ToString());
    /// 复制粘贴使用 Win32 剪贴板 API（不依赖 Windows Forms / WPF 框架）。
    /// </remarks>
    public class InputHook : IDisposable
    {
        // ===== 事件回调 =====
        /// <summary>IME 提交的字符或普通键盘字符输入</summary>
        public event Action<string> OnTextCommitted;
        /// <summary>粘贴的文本</summary>
        public event Action<string> OnPaste;
        /// <summary>复制触发</summary>
        public event Action OnCopy;
        /// <summary>退格删除触发（键盘 Backspace 按下瞬间）</summary>
        public event Action OnBackspace;
        /// <summary>回车提交触发（携带当前完整文本）</summary>
        public event Action<string> OnSubmit;

        // ===== 文本与光标状态 =====
        /// <summary>
        /// 当前编辑的文本
        /// </summary>
        public string Text { get; private set; } = "";

        /// <summary>
        /// 当前文本长度
        /// </summary>
        public int TextLength => Text.Length;

        /// <summary>
        /// 光标位置（0 到 TextLength）
        /// </summary>
        public int CaretIndex { get; private set; } = 0;

        /// <summary>
        /// 最大长度限制（0 表示不限）
        /// </summary>
        public int MaxLength { get; set; } = 0;

        /// <summary>
        /// 字符过滤回调（返回 false 的字符将被拒绝插入，可实现「只接受数字」等约束）
        /// </summary>
        public Func<char, bool> CharFilter { get; set; }

        // ===== 状态 =====
        private bool _isActive;
        private bool _disposed;
        private Rectangle _textInputRect;

        // 剪贴板读取失败时的兜底缓冲（系统剪贴板被占用时使用）
        private string _clipboardFallback = "";
        // 按键瞬间检测（防止 Ctrl+C/Ctrl+V 长按重复触发）
        private KeyboardState _previousKeyboard;
        private KeyboardState _currentKeyboard;
        // 退格长按重复计时（实现长按连续删除）
        private double _backspaceHoldTime;
        private bool _backspaceWasDown;
        // 退格长按：初始延迟（秒）与重复间隔（秒）
        private const double BackspaceInitialDelay = 0.45;
        private const double BackspaceRepeatInterval = 0.06;

        /// <summary>
        /// 构造函数
        /// </summary>
        public InputHook()
        {
        }

        /// <summary>
        /// 激活文本输入（用于 IME 候选框）
        /// </summary>
        public void StartTextInput()
        {
            _isActive = true;
        }

        /// <summary>
        /// 停止文本输入
        /// </summary>
        public void StopTextInput()
        {
            _isActive = false;
        }

        /// <summary>
        /// 是否已激活输入
        /// </summary>
        public bool IsActive => _isActive;

        /// <summary>
        /// 设置 IME 候选框位置（屏幕坐标矩形）
        /// 预留：MonoGame DesktopGL 下可通过 SDL_SetTextInputRect 设置候选框位置
        /// </summary>
        public Rectangle TextInputRect => _textInputRect;

        /// <summary>
        /// 记录 IME 候选框位置
        /// </summary>
        /// <param name="rect">屏幕坐标矩形</param>
        public void SetTextInputRect(Rectangle rect)
        {
            _textInputRect = rect;
        }

        // ==================== 光标操作 ====================

        /// <summary>
        /// 光标左移一格
        /// </summary>
        public void MoveCaretLeft()
        {
            if (CaretIndex > 0) CaretIndex--;
        }

        /// <summary>
        /// 光标右移一格
        /// </summary>
        public void MoveCaretRight()
        {
            if (CaretIndex < Text.Length) CaretIndex++;
        }

        /// <summary>
        /// 光标移到文本开头
        /// </summary>
        public void MoveCaretToStart()
        {
            CaretIndex = 0;
        }

        /// <summary>
        /// 光标移到文本末尾
        /// </summary>
        public void MoveCaretToEnd()
        {
            CaretIndex = Text.Length;
        }

        // ==================== 编辑操作 ====================

        /// <summary>
        /// 在光标处插入文本（受 MaxLength 限制，插满截止）
        /// </summary>
        /// <param name="text">要插入的文本</param>
        public void InsertText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            var sb = new StringBuilder(Text);
            int insertIndex = Math.Min(CaretIndex, sb.Length);
            foreach (char c in text)
            {
                // 字符过滤：若调用方设置了过滤规则，不符合的字符跳过（如年份框只接受数字）
                if (CharFilter != null && !CharFilter(c)) continue;
                if (MaxLength > 0 && sb.Length >= MaxLength) break;
                sb.Insert(insertIndex, c);
                insertIndex++;
            }
            Text = sb.ToString();
            CaretIndex = insertIndex;
        }

        /// <summary>
        /// 删除光标前一个字符（退格）
        /// 注意：不触发 OnBackspace 事件，仅执行删除操作本身，
        /// 避免与场景订阅的 OnBackspace 事件造成「一次按键两次删除」。
        /// </summary>
        public void Backspace()
        {
            if (CaretIndex > 0 && Text.Length > 0)
            {
                int idx = CaretIndex - 1;
                Text = Text.Remove(idx, 1);
                CaretIndex = idx;
            }
        }

        /// <summary>
        /// 删除光标后一个字符（Delete 键）
        /// </summary>
        public void DeleteAtCaret()
        {
            if (CaretIndex < Text.Length)
            {
                Text = Text.Remove(CaretIndex, 1);
            }
        }

        /// <summary>
        /// 清空文本，光标回到开头
        /// </summary>
        public void Clear()
        {
            Text = "";
            CaretIndex = 0;
        }

        /// <summary>
        /// 设置初始文本并移动光标到末尾（用于预填值，如年份输入框默认 "2000"）
        /// </summary>
        /// <param name="text">要设置的初始文本</param>
        public void SetText(string text)
        {
            Text = text ?? "";
            CaretIndex = Text.Length;
        }

        // ==================== 对外接口 ====================

        /// <summary>
        /// 提交外部字符（由场景订阅 MonoGame Window.TextInput 事件后调用）
        /// 在光标处插入字符
        /// 注意：不触发 OnTextCommitted 事件，仅执行插入操作本身，
        /// 避免与场景订阅的 OnTextCommitted 回调造成「每个字符插入两次」。
        /// </summary>
        /// <param name="text">IME 提交的中文/外语字符或普通字符文本</param>
        public void CommitText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            InsertText(text);
            // 注意：不再触发 OnTextCommitted，避免「每个字符插入两次」。
            // 插入操作已在上面 InsertText 完成；复制粘贴由 OnPaste、复制由 OnCopy 单独通知。
        }

        /// <summary>
        /// 复制文本到系统剪贴板
        /// </summary>
        /// <param name="text">要复制的文本</param>
        public void Copy(string text)
        {
            SetClipboardText(text);
            OnCopy?.Invoke();
        }

        /// <summary>
        /// 从系统剪贴板读取文本并在光标处插入（触发粘贴事件）
        /// </summary>
        public void Paste()
        {
            var text = GetClipboardText();
            if (!string.IsNullOrEmpty(text))
            {
                InsertText(text);
                OnPaste?.Invoke(text);
            }
        }

        /// <summary>
        /// 每帧更新：检测编辑快捷键（回车、方向键、退格、Delete、Home/End、Ctrl+C、Ctrl+V）
        /// 需在场景的 Update 中每帧调用
        /// </summary>
        /// <param name="gameTime">游戏时间</param>
        public void Update(GameTime gameTime)
        {
            _previousKeyboard = _currentKeyboard;
            _currentKeyboard = Keyboard.GetState();

            bool ctrl = _currentKeyboard.IsKeyDown(Keys.LeftControl) || _currentKeyboard.IsKeyDown(Keys.RightControl);

            // Ctrl+C：复制（由场景监听 OnCopy 提供待复制内容）
            if (ctrl && WasKeyPressed(Keys.C))
            {
                OnCopy?.Invoke();
            }
            // Ctrl+V：粘贴到光标处
            else if (ctrl && WasKeyPressed(Keys.V))
            {
                Paste();
            }
            // Ctrl+A：全选（仅触发事件，场景自行处理选中）
            else if (ctrl && WasKeyPressed(Keys.A))
            {
                OnSelectAll?.Invoke();
            }
            // 回车：提交
            else if (WasKeyPressed(Keys.Enter))
            {
                OnSubmit?.Invoke(Text);
            }
            // Delete：删除光标后字符
            else if (WasKeyPressed(Keys.Delete))
            {
                DeleteAtCaret();
            }
            // 方向键左：光标左移
            else if (WasKeyPressed(Keys.Left))
            {
                MoveCaretLeft();
                OnCaretMoved?.Invoke();
            }
            // 方向键右：光标右移
            else if (WasKeyPressed(Keys.Right))
            {
                MoveCaretRight();
                OnCaretMoved?.Invoke();
            }
            // Home：光标到开头
            else if (WasKeyPressed(Keys.Home))
            {
                MoveCaretToStart();
                OnCaretMoved?.Invoke();
            }
            // End：光标到末尾
            else if (WasKeyPressed(Keys.End))
            {
                MoveCaretToEnd();
                OnCaretMoved?.Invoke();
            }

            // ---- 退格：支持长按连续删除（按下瞬间删一次，按住后按固定间隔重复） ----
            HandleBackspaceRepeat(gameTime);
        }

        /// <summary>
        /// 全选触发（Ctrl+A）
        /// </summary>
        public event Action OnSelectAll;

        /// <summary>
        /// 光标位置变化触发（方向键/Home/End 移动后）
        /// </summary>
        public event Action OnCaretMoved;

        /// <summary>
        /// 判断某个键是否在「按下瞬间」触发（上一帧未按下）
        /// </summary>
        private bool WasKeyPressed(Keys key)
        {
            return _currentKeyboard.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);
        }

        /// <summary>
        /// 处理退格：按下瞬间立即删一次（单点退格），
        /// 按住超过初始延迟后每隔固定间隔连续删除（长按退格）。
        /// </summary>
        /// <param name="gameTime">游戏时间（用于推进长按时长）</param>
        private void HandleBackspaceRepeat(GameTime gameTime)
        {
            bool backDown = _currentKeyboard.IsKeyDown(Keys.Back);
            if (backDown)
            {
                _backspaceHoldTime += gameTime.ElapsedGameTime.TotalSeconds;
                // 首次按下瞬间：立即删除一次，实现单点退格
                if (!_backspaceWasDown)
                {
                    Backspace();
                    _backspaceHoldTime = 0.0;
                }
                // 按住超过初始延迟后，每隔重复间隔删一次
                else if (_backspaceHoldTime >= BackspaceInitialDelay)
                {
                    Backspace();
                    // 重置计时，使后续按固定间隔触发（每 BackspaceRepeatInterval 秒删一次）
                    _backspaceHoldTime -= BackspaceRepeatInterval;
                }
                _backspaceWasDown = true;
            }
            else
            {
                _backspaceHoldTime = 0.0;
                _backspaceWasDown = false;
            }
        }

        // ==================== Win32 剪贴板 ====================

        [DllImport("user32.dll")]
        private static extern bool OpenClipboard(IntPtr hWndNewOwner);
        [DllImport("user32.dll")]
        private static extern bool CloseClipboard();
        [DllImport("user32.dll")]
        private static extern bool EmptyClipboard();
        [DllImport("user32.dll")]
        private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
        [DllImport("user32.dll")]
        private static extern IntPtr GetClipboardData(uint uFormat);
        [DllImport("user32.dll")]
        private static extern bool IsClipboardFormatAvailable(uint uFormat);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll")]
        private static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern UIntPtr GlobalSize(IntPtr hMem);

        private const uint CF_UNICODETEXT = 13;
        private const uint GMEM_MOVEABLE = 0x0002;

        /// <summary>
        /// 向系统剪贴板写入文本（Win32 API，UTF-16）
        /// </summary>
        private void SetClipboardText(string text)
        {
            _clipboardFallback = text ?? "";
            if (text == null) text = "";
            try
            {
                byte[] bytes = Encoding.Unicode.GetBytes(text + "\0"); // 以空字符结尾
                IntPtr hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes.Length);
                if (hMem == IntPtr.Zero) return;
                IntPtr dest = GlobalLock(hMem);
                if (dest == IntPtr.Zero) { GlobalUnlock(hMem); return; }
                Marshal.Copy(bytes, 0, dest, bytes.Length);
                GlobalUnlock(hMem);

                if (OpenClipboard(IntPtr.Zero))
                {
                    EmptyClipboard();
                    SetClipboardData(CF_UNICODETEXT, hMem); // 所有权移交给系统
                    CloseClipboard();
                }
                else
                {
                    GlobalUnlock(hMem);
                }
            }
            catch
            {
                // 兜底：内部缓冲已在开头保存
            }
        }

        /// <summary>
        /// 从系统剪贴板读取文本（Win32 API）
        /// </summary>
        private string GetClipboardText()
        {
            try
            {
                if (!IsClipboardFormatAvailable(CF_UNICODETEXT))
                    return _clipboardFallback;
                if (!OpenClipboard(IntPtr.Zero))
                    return _clipboardFallback;
                try
                {
                    IntPtr hMem = GetClipboardData(CF_UNICODETEXT);
                    if (hMem == IntPtr.Zero) return _clipboardFallback;
                    IntPtr src = GlobalLock(hMem);
                    if (src == IntPtr.Zero) return _clipboardFallback;
                    UIntPtr size = GlobalSize(hMem);
                    int byteCount = (int)size;
                    if (byteCount <= 2) { GlobalUnlock(hMem); return _clipboardFallback; }
                    byte[] bytes = new byte[byteCount];
                    Marshal.Copy(src, bytes, 0, byteCount);
                    GlobalUnlock(hMem);
                    string result = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
                    _clipboardFallback = result;
                    return result;
                }
                finally
                {
                    CloseClipboard();
                }
            }
            catch
            {
                return _clipboardFallback;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
        }
    }
}
