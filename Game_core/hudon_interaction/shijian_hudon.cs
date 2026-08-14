// shijian_hudon 时间显示
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TrueLanguage.Core;

namespace TrueLanguage.Map.Hudon
{
    /// <summary>
    /// 时间 HUD 显示（游戏右上角两个时间）
    /// 自定义时间 = 历法时间（基于玩家设定的起始年份）
    /// 游戏记录时间 = 进度时间（游戏实际运行的累计时间）
    /// 持有 TimeSystem 数据实例，纯显示，不含数据逻辑
    /// </summary>
    public class ShijianHudon : IDisposable
    {
        private readonly TimeSystem _timeSystem;
        private readonly GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;

        // 文本纹理缓存
        private Texture2D _customTimeTexture;
        private string _customTimeCache = "";
        private Texture2D _recordTimeTexture;
        private string _recordTimeCache = "";

        // 右上角绘制位置基准（距右边缘与上边缘的间距）
        private const int RightMargin = 20;
        private const int TopY = 10;

        /// <summary>
        /// 是否可见（可由外部控制开关）
        /// </summary>
        public bool Visible { get; set; } = true;

        /// <summary>
        /// 构造函数：注入时间数据实例与图形设备管理器
        /// </summary>
        /// <param name="timeSystem">时间数据系统</param>
        /// <param name="graphics">图形设备管理器（用于读取窗口尺寸与创建设备）</param>
        public ShijianHudon(TimeSystem timeSystem, GraphicsDeviceManager graphics)
        {
            _timeSystem = timeSystem ?? throw new ArgumentNullException(nameof(timeSystem));
            _graphics = graphics;
        }

        /// <summary>
        /// 加载 UI 资源并初始化绘制工具
        /// </summary>
        /// <param name="device">图形设备</param>
        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
        }

        /// <summary>
        /// 更新时间数据（每帧调用，推进时间系统）
        /// 供互动核心统一调度使用
        /// </summary>
        /// <param name="gameTime">游戏时间</param>
        public void Update(GameTime gameTime)
        {
            _timeSystem.Update(gameTime);
        }

        /// <summary>
        /// 绘制右上角两个时间（自定义时间 + 游戏记录时间）
        /// </summary>
        /// <param name="device">图形设备</param>
        public void Draw(GraphicsDevice device)
        {
            if (!Visible || _spriteBatch == null) return;

            try
            {
                int w = _graphics?.PreferredBackBufferWidth ?? device.Viewport.Width;
                int x = w - RightMargin;

                _spriteBatch.Begin();

                // 第 1 行：自定义时间（历法时间，基于玩家起始年份）
                string customText = _timeSystem.GetCalendarDisplay();
                if (customText != _customTimeCache)
                {
                    _customTimeTexture?.Dispose();
                    _customTimeTexture = CreateTextTexture(customText, 18);
                    _customTimeCache = customText;
                }
                if (_customTimeTexture != null)
                    _spriteBatch.Draw(_customTimeTexture, new Vector2(x - _customTimeTexture.Width, TopY), new Color(200, 220, 255));

                // 第 2 行：游戏记录时间（进度时间，从第1年开始的累计）
                string recordText = _timeSystem.GetProgressDisplay();
                if (recordText != _recordTimeCache)
                {
                    _recordTimeTexture?.Dispose();
                    _recordTimeTexture = CreateTextTexture(recordText, 18);
                    _recordTimeCache = recordText;
                }
                if (_recordTimeTexture != null)
                    _spriteBatch.Draw(_recordTimeTexture, new Vector2(x - _recordTimeTexture.Width, TopY + 28), new Color(180, 200, 220));

                _spriteBatch.End();
            }
            catch
            {
                // 防御性处理：若发生 SpriteBatch 嵌套或纹理生成异常，安全忽略并尝试恢复
                try { _spriteBatch?.End(); } catch { }
            }
        }

        /// <summary>
        /// 使用 System.Drawing 生成文本纹理
        /// </summary>
        /// <param name="text">要绘制的文本</param>
        /// <param name="fontSize">字号</param>
        /// <returns>生成的纹理</returns>
        private Texture2D CreateTextTexture(string text, int fontSize)
        {
            using (var bmp = new System.Drawing.Bitmap(1, 1))
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                var font = new System.Drawing.Font("Microsoft YaHei", fontSize, System.Drawing.FontStyle.Regular);
                var size = g.MeasureString(text, font);
                font.Dispose();

                int w = (int)Math.Ceiling(size.Width);
                int h = (int)Math.Ceiling(size.Height);
                var bmp2 = new System.Drawing.Bitmap(Math.Max(w, 1), Math.Max(h, 1));
                using (var g2 = System.Drawing.Graphics.FromImage(bmp2))
                {
                    g2.Clear(System.Drawing.Color.Transparent);
                    g2.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    var font2 = new System.Drawing.Font("Microsoft YaHei", fontSize, System.Drawing.FontStyle.Regular);
                    var brush = new System.Drawing.SolidBrush(System.Drawing.Color.White);
                    g2.DrawString(text, font2, brush, new System.Drawing.RectangleF(0, 0, bmp2.Width, bmp2.Height));
                    font2.Dispose();
                    brush.Dispose();
                }

                var device = _graphics?.GraphicsDevice ?? _spriteBatch.GraphicsDevice;
                var tex = new Texture2D(device, bmp2.Width, bmp2.Height);
                var data = new Color[bmp2.Width * bmp2.Height];
                for (int y = 0; y < bmp2.Height; y++)
                    for (int xVal = 0; xVal < bmp2.Width; xVal++)
                    {
                        var c = bmp2.GetPixel(xVal, y);
                        data[y * bmp2.Width + xVal] = new Color(c.R, c.G, c.B, c.A);
                    }
                bmp2.Dispose();
                tex.SetData(data);
                return tex;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            _spriteBatch?.Dispose();
            _customTimeTexture?.Dispose();
            _recordTimeTexture?.Dispose();
        }
    }
}
