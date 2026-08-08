using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SkiaSharp;

namespace TrueLanguage.General
{
    /// <summary>
    /// 使用 SkiaSharp 进行运行时字体渲染，替代 MonoGame SpriteFont（避免编译时烘焙大字符集导致的内存溢出）
    /// 注意：本文件为 TL（启动器）专属副本，与 TLgame 的 General\code\SkiaFontRenderer.cs 各自独立维护，
    /// 修改任一方不影响另一方编译。
    /// </summary>
    public class SkiaFontRenderer : IDisposable
    {
        private readonly SKFont _skiaFont;
        private readonly float _fontSize;
        private GraphicsDevice _graphicsDevice;

        private readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, Vector2> _sizeCache = new Dictionary<string, Vector2>();

        public SkiaFontRenderer(string fontName, int fontSize)
        {
            _fontSize = fontSize;
            var typeface = SKTypeface.FromFamilyName(fontName, SKFontStyle.Normal);
            if (typeface == null)
                typeface = SKTypeface.Default;
            _skiaFont = new SKFont(typeface) { Size = fontSize };
        }

        public void Initialize(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            ClearCache();
        }

        public Vector2 MeasureString(string text)
        {
            if (string.IsNullOrEmpty(text))
                return Vector2.Zero;

            if (_sizeCache.TryGetValue(text, out var cachedSize))
                return cachedSize;

            float width = _skiaFont.MeasureText(text);
            _skiaFont.MeasureText(text, out SKRect bounds);
            float height = Math.Abs(bounds.Bottom - bounds.Top);

            var size = new Vector2(width, height);
            _sizeCache[text] = size;
            return size;
        }

        public Texture2D GetTextTexture(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;

            if (_textureCache.TryGetValue(text, out var cachedTexture))
                return cachedTexture;

            float width = _skiaFont.MeasureText(text);
            _skiaFont.MeasureText(text, out SKRect bounds);
            float height = Math.Abs(bounds.Bottom - bounds.Top);

            int textureWidth = (int)Math.Ceiling(width) + 2;
            int textureHeight = (int)Math.Ceiling(height) + 2;

            if (textureWidth <= 0 || textureHeight <= 0)
                return null;

            var imageInfo = new SKImageInfo(textureWidth, textureHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var surface = SKSurface.Create(imageInfo))
            {
                var canvas = surface.Canvas;
                canvas.Clear(SKColors.Transparent);

                var paint = new SKPaint
                {
                    IsAntialias = true,
                    Color = SKColors.White
                };
                float offsetY = textureHeight - 1 - (float)bounds.Bottom;
                canvas.DrawText(text, 1, offsetY, _skiaFont, paint);
                surface.Flush();

                using (var snapshot = surface.Snapshot())
                using (var encoded = snapshot.Encode(SKEncodedImageFormat.Png, 100))
                {
                    var bytes = encoded.ToArray();
                    using (var ms = new MemoryStream(bytes))
                    using (var bmp = new Bitmap(ms))
                    {
                        var texture = new Texture2D(_graphicsDevice, textureWidth, textureHeight);
                        var colors = new Microsoft.Xna.Framework.Color[textureWidth * textureHeight];

                        for (int y = 0; y < textureHeight; y++)
                        {
                            for (int x = 0; x < textureWidth; x++)
                            {
                                var px = bmp.GetPixel(x, y);
                                colors[y * textureWidth + x] = new Microsoft.Xna.Framework.Color(px.R, px.G, px.B, px.A);
                            }
                        }

                        texture.SetData(colors);
                        _textureCache[text] = texture;
                        return texture;
                    }
                }
            }
        }

        public void DrawString(SpriteBatch spriteBatch, string text, Vector2 position, Microsoft.Xna.Framework.Color color)
        {
            if (string.IsNullOrEmpty(text))
                return;

            Texture2D texture = GetTextTexture(text);
            if (texture == null)
                return;

            spriteBatch.Draw(texture, position, color);
        }

        public void ClearCache()
        {
            foreach (var texture in _textureCache.Values)
                texture?.Dispose();
            _textureCache.Clear();
            _sizeCache.Clear();
        }

        public void Dispose()
        {
            ClearCache();
            _skiaFont?.Dispose();
        }
    }
}
