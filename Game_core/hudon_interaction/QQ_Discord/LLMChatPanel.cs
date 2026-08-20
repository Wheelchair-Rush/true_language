// llm_chat 聊天测试面板（LLM 对话界面）
// 用 InputHook 支持中文输入；异步请求 LLM，回复到达后追加显示。
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace TrueLanguage.General
{
    /// <summary>
    /// LLM 聊天测试面板：显示历史消息 + 输入框 + 发送。
    /// 由场景驱动 Update/Draw；ESC 关闭（由调用方处理或本类处理）。
    /// </summary>
    public class LLMChatPanel : IDisposable
    {
        private readonly GraphicsDeviceManager _graphics;
        private LLMClient _client;
        private InputHook _input;

        // 历史消息（渲染用）
        private readonly List<(string role, string text)> _messages = new List<(string, string)>();

        // 输入框矩形
        private Rectangle _inputRect;
        private bool _inputFocused = true;
        private bool _sendClickHandled;
        private bool _backspaceWasDown;   // 退格兜底：上一帧退格键状态
        private bool _pendingSend;         // 按钮待触发（按下记录，松开执行）
        private bool _pendingClear;
        private bool _pendingClose;

        private SpriteBatch _spriteBatch;
        private Texture2D _whiteTexture;
        private readonly Dictionary<string, Texture2D> _textCache = new Dictionary<string, Texture2D>();

        public bool IsOpen { get; set; }

        /// <summary>请求关闭聊天（关闭按钮触发，由调用方置 IsOpen=false）</summary>
        public event Action RequestClose;

        public LLMChatPanel(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
            _client = new LLMClient();
            _input = new InputHook();
            // InputHook 自己维护 Text；OnSubmit 在回车时触发（携带完整文本）
            _input.OnSubmit += OnSubmit;
        }

        /// <summary>由场景转发 Window.TextInput 事件（IME 中文输入）</summary>
        public void OnTextInput(char c)
        {
            if (_inputFocused)
                _input.CommitText(c.ToString());
        }

        private void OnSubmit(string fullText)
        {
            if (string.IsNullOrWhiteSpace(fullText)) return;
            SendMessage(fullText);
        }

        /// <summary>发送一条消息</summary>
        private void SendMessage(string text)
        {
            _messages.Add(("user", text));
            _input.Clear();
            _client.Send(text);
        }

        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _whiteTexture = new Texture2D(device, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });
        }

        /// <summary>更新：输入、发送按钮、回复收取</summary>
        public void Update(GameTime gameTime)
        {
            var ms = Mouse.GetState();
            var ks = Keyboard.GetState();

            // InputHook：回车提交/粘贴/方向键等按键处理
            _input.Update(gameTime);

            // 退格兜底：IME/输入法可能吃掉 Backspace，这里手动检测按下瞬间（不依赖 InputHook 内部）
            if (ks.IsKeyDown(Keys.Back) && !_backspaceWasDown)
            {
                _input.Backspace();
            }
            _backspaceWasDown = ks.IsKeyDown(Keys.Back);

            // 收取回复
            if (_client.TryGetReply(out string reply))
            {
                _messages.Add(("assistant", reply));
            }

            // 按钮：按下瞬间在按钮内 → 记录待触发；松开时执行（避免按下瞬间被其它逻辑干扰）
            if (ms.LeftButton == ButtonState.Pressed && !_sendClickHandled)
            {
                _sendClickHandled = true;
                _pendingClose = CloseButtonRect().Contains(ms.X, ms.Y);
                _pendingSend = !_pendingClose && SendButtonRect().Contains(ms.X, ms.Y);
                _pendingClear = !_pendingClose && !_pendingSend && ClearButtonRect().Contains(ms.X, ms.Y);
            }
            if (ms.LeftButton == ButtonState.Released)
            {
                if (_sendClickHandled)
                {
                    if (_pendingClose)
                    {
                        RequestClose?.Invoke();
                    }
                    else if (_pendingSend)
                    {
                        if (!string.IsNullOrWhiteSpace(_input.Text))
                            SendMessage(_input.Text);
                    }
                    else if (_pendingClear)
                    {
                        _messages.Clear();
                        _client.ClearHistory();
                        _input.Clear();
                    }
                }
                _sendClickHandled = false;
                _pendingSend = false;
                _pendingClear = false;
                _pendingClose = false;
            }

            // 输入框焦点：点击输入框获得焦点；点别处失去
            if (ms.LeftButton == ButtonState.Pressed)
            {
                _inputFocused = _inputRect.Contains(ms.X, ms.Y);
            }

            // 输入框激活状态（IME）
            if (_inputFocused) _input.StartTextInput();
            else _input.StopTextInput();

            // 布局（跟随视口）
            var viewport = _graphics.GraphicsDevice.Viewport;
            _inputRect = new Rectangle(30, viewport.Height - 80, viewport.Width - 300, 44);
        }

        /// <summary>关闭按钮位置（右上角）</summary>
        private Rectangle CloseButtonRect()
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            return new Rectangle(viewport.Width - 120, 12, 100, 40);
        }

        /// <summary>发送按钮位置（视口底部输入框右侧）</summary>
        private Rectangle SendButtonRect()
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            return new Rectangle(viewport.Width - 250, viewport.Height - 80, 90, 44);
        }

        private Rectangle ClearButtonRect()
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            return new Rectangle(viewport.Width - 150, viewport.Height - 80, 100, 44);
        }

        /// <summary>绘制聊天面板</summary>
        public void Draw(GraphicsDevice device)
        {
            var viewport = device.Viewport;
            _spriteBatch.Begin();

            // 半透明背景
            _spriteBatch.Draw(_whiteTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), new Color(6, 10, 24, 230));

            // 标题 + 服务商状态
            string title = $"LLM 聊天测试  [服务商: {_client.ProviderName}]  [状态: {(_client.IsBusy ? "回复中..." : "空闲")}]";
            DrawText(title, 30, 20, Color.Orange, 20);
            DrawText("ESC: 关闭 | 点击输入框后可用中文输入法 | 回车发送", 30, 50, new Color(150, 160, 180), 14);

            // 关闭按钮（右上角）
            DrawButton(CloseButtonRect(), "✕ 关闭", _sendClickHandled);

            // 消息历史（从下往上最多显示 20 条）
            int y = viewport.Height - 110;
            int lineH = 22;
            int start = Math.Max(0, _messages.Count - 20);
            for (int i = _messages.Count - 1; i >= start; i--)
            {
                var (role, text) = _messages[i];
                string prefix = role == "user" ? "玩家: " : "AI: ";
                Color color = role == "user" ? new Color(255, 220, 120) : new Color(140, 220, 160);
                y -= lineH;
                if (y < 70) break;
                DrawText(prefix + text, 30, y, color, 14);
            }

            // 输入框
            _spriteBatch.Draw(_whiteTexture, _inputRect, _inputFocused ? new Color(40, 50, 80) : new Color(30, 35, 55));
            // 边框
            _spriteBatch.Draw(_whiteTexture, new Rectangle(_inputRect.X, _inputRect.Y, _inputRect.Width, 2), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(_inputRect.X, _inputRect.Y + _inputRect.Height - 2, _inputRect.Width, 2), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(_inputRect.X, _inputRect.Y, 2, _inputRect.Height), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(_inputRect.X + _inputRect.Width - 2, _inputRect.Y, 2, _inputRect.Height), Color.Orange);

            string display = _input.Text.Length > 60 ? _input.Text.Substring(0, 60) + "…" : _input.Text;
            DrawText(display + (_inputFocused ? "|" : ""), _inputRect.X + 10, _inputRect.Y + 10, Color.White, 16);

            // 发送/清空按钮
            DrawButton(SendButtonRect(), "发送", _sendClickHandled);
            DrawButton(ClearButtonRect(), "清空", _sendClickHandled);

            _spriteBatch.End();
        }

        private void DrawButton(Rectangle rect, string label, bool handled)
        {
            _spriteBatch.Draw(_whiteTexture, rect, new Color(30, 40, 70));
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, 2), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - 2, rect.Width, 2), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, 2, rect.Height), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - 2, rect.Y, 2, rect.Height), Color.Orange);
            DrawText(label, rect.X + 15, rect.Y + 12, Color.White, 16);
        }

        // ===== 文字渲染 =====
        private void DrawText(string text, float x, float y, Color color, int fontSize)
        {
            var tex = GetOrCreateTextTexture(text, color, fontSize);
            if (tex != null)
                _spriteBatch.Draw(tex, new Rectangle((int)x, (int)y, tex.Width / 2, tex.Height / 2), Color.White);
        }

        private Texture2D GetOrCreateTextTexture(string text, Color color, int fontSize)
        {
            string key = text + "_" + fontSize + "_" + color.R + "_" + color.G + "_" + color.B;
            if (_textCache.TryGetValue(key, out Texture2D cached)) return cached;

            // 防泄漏：聊天内容动态增长会不断产生新纹理，缓存设上限（超 300 删一半）
            if (_textCache.Count > 300)
            {
                int removeCount = _textCache.Count / 2;
                var keys = new List<string>(_textCache.Keys);
                for (int i = 0; i < keys.Count && i < removeCount; i++)
                {
                    _textCache[keys[i]]?.Dispose();
                    _textCache.Remove(keys[i]);
                }
            }

            var texture = CreateTextTexture(text, color, fontSize);
            _textCache[key] = texture;
            return texture;
        }

        private Texture2D CreateTextTexture(string text, Color color, int fontSize)
        {
            var device = _graphics.GraphicsDevice;
            // 防御：空/空白文本直接返回 1x1 纹理，避免 MeasureString 返回 0 宽高 → Bitmap 构造崩
            if (string.IsNullOrWhiteSpace(text)) text = " ";
            const int scale = 2;
            using (var font = new System.Drawing.Font("Microsoft YaHei", fontSize * scale, System.Drawing.FontStyle.Regular))
            using (var bitmap = new System.Drawing.Bitmap(1, 1))
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                var size = graphics.MeasureString(text, font);
                // 防御：宽高最小 1（Math.Max），杜绝 Bitmap(width,height) 参数非法
                int width = Math.Max(1, (int)Math.Ceiling(size.Width) + 6 * scale);
                int height = Math.Max(1, (int)Math.Ceiling(size.Height) + 6 * scale);

                using (var bmp = new System.Drawing.Bitmap(width, height))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Transparent);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font2 = new System.Drawing.Font("Microsoft YaHei", fontSize * scale))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B)))
                        g.DrawString(text, font2, brush, 3 * scale, 3 * scale);

                    var texture = new Texture2D(device, width, height);
                    var colorData = new Color[width * height];
                    for (int yy = 0; yy < height; yy++)
                        for (int xx = 0; xx < width; xx++)
                        {
                            var c = bmp.GetPixel(xx, yy);
                            colorData[yy * width + xx] = new Color(c.R, c.G, c.B, c.A);
                        }
                    texture.SetData(colorData);
                    return texture;
                }
            }
        }

        public void Dispose()
        {
            _client?.Dispose();
            _input?.Dispose();
            _spriteBatch?.Dispose();
            _whiteTexture?.Dispose();
            foreach (var tex in _textCache.Values) tex?.Dispose();
            _textCache.Clear();
        }
    }
}
