using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace TrueLanguage.Map.Tiantixiton
{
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
}
