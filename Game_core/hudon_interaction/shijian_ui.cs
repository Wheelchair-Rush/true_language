// shijian_ui 时间界面
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Core;

namespace TrueLanguage.Map.Hudon
{
    /// <summary>
    /// 时间系统 UI 显示与互动（从旧 TimeSystem 拆分而来）
    /// 负责时间显示、流速切换的绘制与鼠标交互
    /// 流速切换：鼠标悬停在右上角时间显示上时滚轮切换
    /// 持有 TimeSystem 数据实例，不含数据逻辑
    /// </summary>
    public class TimeSystemUI
    {
        private TimeSystem _timeSystem;
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;

        private Texture2D _calendarTexture;
        private string _calendarCache = "";
        private Texture2D _progressTexture;
        private string _progressCache = "";
        private Texture2D _speedTexture;
        private string _speedCache = "";

        // 按钮/文本纹理缓存
        private Dictionary<string, Texture2D> _buttonTextureCache = new Dictionary<string, Texture2D>();

        public bool Visible { get; set; } = true;

        // 时间显示区域（右上角，滚轮悬停切换流速）
        private Rectangle _timeHoverRect;
        // 当前流速档位索引
        private int _speedIndex = 0;
        // 记录上次滚轮值（检测变化）
        private int _lastScrollWheelValue = 0;
        // 鼠标是否悬停在时间显示区域（用于绘制高亮提示）
        private bool _hoveringSpeed = false;
        // 鼠标左键上一帧状态（用于点击切换暂停/恢复的按下瞬间检测）
        private MouseState _previousMouse;
        // 暂停前记忆的流速（点击暂停时保存，恢复时还原）
        private TimeSpeed _speedBeforePause = TimeSpeed.OneDay;

        /// <summary>
        /// 构造函数：注入时间数据实例
        /// </summary>
        /// <param name="timeSystem">时间数据系统</param>
        public TimeSystemUI(TimeSystem timeSystem)
        {
            _timeSystem = timeSystem;
        }

        /// <summary>
        /// 设置图形设备管理器（用于读取窗口尺寸）
        /// </summary>
        public void SetGraphicsManager(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
        }

        /// <summary>
        /// 遵循 InteractionCore 反射约定的无参 Initialize（图形设备在 Register 前已注入，此处无需额外初始化）
        /// </summary>
        public void Initialize()
        {
        }

        /// <summary>
        /// 加载 UI 资源并初始化位置
        /// </summary>
        public void LoadUI(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixelTexture = new Texture2D(device, 1, 1);
            _pixelTexture.SetData(new Color[] { Color.White });

            // 获取所有流速选项，定位当前档位索引
            var speeds = TimeSystem.GetAllSpeeds();
            _speedIndex = speeds.IndexOf(_timeSystem.Speed);
            if (_speedIndex < 0) _speedIndex = 0;
            // 记忆当前流速，供暂停后恢复使用
            _speedBeforePause = _timeSystem.Speed;
            _previousMouse = Mouse.GetState();

            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;

            // 初始化UI位置
            RecalculateLayout();
        }

        /// <summary>
        /// 别名：让 InteractionCore 能通过反射调用 LoadContent(GraphicsDevice)
        /// </summary>
        /// <param name="device">图形设备</param>
        public void LoadContent(GraphicsDevice device) => LoadUI(device);

        /// <summary>
        /// 重新计算时间显示区域（右上角）
        /// </summary>
        private void RecalculateLayout()
        {
            if (_graphics == null) return;

            int w = _graphics.PreferredBackBufferWidth;
            int x = w - 20;

            // 时间显示区域（覆盖日历显示横排区，高度 60）
            int width = 300;
            int height = 60;
            _timeHoverRect = new Rectangle(x - width, 0, width, height);
        }

        /// <summary>
        /// 更新 UI 交互（鼠标悬停右上角时间显示时滚轮切换流速）
        /// </summary>
        public void UpdateUI(GameTime gameTime)
        {
            if (!Visible) return;

            var ms = Mouse.GetState();
            int mx = ms.X, my = ms.Y;

            // 检测鼠标是否悬停在时间显示区域
            _hoveringSpeed = IsPointInRect(mx, my, _timeHoverRect);

            // 悬停在时间显示区时声明占用滚轮，防止摄像头同步缩放
            GalaxyCameraController.ScrollWheelBlocked = _hoveringSpeed;

            // 点击时间显示区：暂停/恢复时间（左键按下瞬间触发）
            if (_hoveringSpeed && ms.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released)
            {
                TogglePause();
            }

            // 滚轮切换流速
            int delta = ms.ScrollWheelValue - _lastScrollWheelValue;
            if (_hoveringSpeed && delta != 0)
            {
                var speeds = TimeSystem.GetAllSpeeds();
                if (speeds.Count > 0)
                {
                    // 向上滚（delta>0）切换更快速率，向下滚切换更慢速率
                    // 列表从快到慢：下标越小越快，向上滚下标减小（变快），向下滚下标增大（变慢）
                    // 非循环设计：在 0 ~ 档位总数-1 之间上下限钳制，到顶/到底即停，不再回绕
                    int next = delta > 0 ? _speedIndex - 1 : _speedIndex + 1;
                    _speedIndex = Math.Clamp(next, 0, speeds.Count - 1);
                    _timeSystem.SetSpeed(speeds[_speedIndex]);
                    ClearCache();
                }
            }
            _lastScrollWheelValue = ms.ScrollWheelValue;

            // 更新上一帧鼠标状态（用于下次点击检测）
            _previousMouse = ms;
        }

        /// <summary>
        /// 切换暂停/恢复：若当前未暂停则暂停并记忆原流速；若已暂停则恢复暂停前的流速
        /// </summary>
        private void TogglePause()
        {
            if (_timeSystem.IsPaused)
            {
                // 恢复暂停前的流速
                _timeSystem.SetSpeed(_speedBeforePause);
                // 同步档位索引
                var speeds = TimeSystem.GetAllSpeeds();
                _speedIndex = speeds.IndexOf(_speedBeforePause);
                if (_speedIndex < 0) _speedIndex = 0;
            }
            else
            {
                // 记忆当前流速并暂停
                _speedBeforePause = _timeSystem.Speed;
                _timeSystem.SetSpeed(TimeSpeed.Pause);
                _speedIndex = TimeSystem.GetAllSpeeds().Count - 1; // Pause 是列表最后一位
            }
            ClearCache();
        }

        /// <summary>
        /// 别名：让 InteractionCore 能通过反射调用 Update(GameTime)
        /// </summary>
        /// <param name="gameTime">游戏时间</param>
        public void Update(GameTime gameTime) => UpdateUI(gameTime);

        /// <summary>
        /// 判断点是否在矩形内
        /// </summary>
        private bool IsPointInRect(int x, int y, Rectangle r)
        {
            return x >= r.X && x <= r.X + r.Width && y >= r.Y && y <= r.Y + r.Height;
        }

        /// <summary>
        /// 清空文本与按钮纹理缓存
        /// </summary>
        private void ClearCache()
        {
            _calendarCache = "";
            _progressCache = "";
            _speedCache = "";
            foreach (var tex in _buttonTextureCache.Values)
                tex?.Dispose();
            _buttonTextureCache.Clear();
        }

        /// <summary>
        /// 绘制时间 UI（历法时间、进度时间、当前流速）
        /// </summary>
        public void DrawUI(GraphicsDevice device)
        {
            if (!Visible || _graphics == null) return;

            try
            {
                int w = _graphics.PreferredBackBufferWidth;
                int x = w - 20;

                if (_spriteBatch == null) return;

                _spriteBatch.Begin();

                // 第一行：历法时间
                string calText = _timeSystem.GetCalendarDisplay();
                if (calText != _calendarCache)
                {
                    _calendarTexture?.Dispose();
                    _calendarTexture = CreateTextTexture(calText, 18);
                    _calendarCache = calText;
                }
                if (_calendarTexture != null)
                    _spriteBatch.Draw(_calendarTexture, new Vector2(x - _calendarTexture.Width, 10), new Color(200, 220, 255));

                // 第二行：进度时间
                string progText = _timeSystem.GetProgressDisplay();
                if (progText != _progressCache)
                {
                    _progressTexture?.Dispose();
                    _progressTexture = CreateTextTexture(progText, 18);
                    _progressCache = progText;
                }
                if (_progressTexture != null)
                    _spriteBatch.Draw(_progressTexture, new Vector2(x - _progressTexture.Width, 35), new Color(180, 200, 220));

                // 第三行：当前流速（悬停时高亮提示可滚轮切换）
                string speedText = $"流速: {TimeSystem.GetSpeedLabel(_timeSystem.Speed)}{(_hoveringSpeed ? " ◄滚轮►" : "")}";
                if (speedText != _speedCache)
                {
                    _speedTexture?.Dispose();
                    _speedTexture = CreateTextTexture(speedText, 14);
                    _speedCache = speedText;
                }
                if (_speedTexture != null)
                    _spriteBatch.Draw(_speedTexture, new Vector2(x - _speedTexture.Width, 62),
                        _hoveringSpeed ? new Color(255, 220, 120) : new Color(140, 160, 200));

                _spriteBatch.End();
            }
            catch
            {
                // 防御性处理：若发生 SpriteBatch 嵌套或纹理生成异常，安全忽略并尝试恢复
                try { _spriteBatch?.End(); } catch { }
            }
        }

        /// <summary>
        /// 别名：让 InteractionCore 能通过反射调用 Draw(GraphicsDevice)
        /// </summary>
        /// <param name="device">图形设备</param>
        public void Draw(GraphicsDevice device) => DrawUI(device);

        /// <summary>
        /// 使用 System.Drawing 生成文本纹理
        /// </summary>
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

                var tex = new Texture2D(_graphics.GraphicsDevice, bmp2.Width, bmp2.Height);
                var data = new Color[bmp2.Width * bmp2.Height];
                for (int y = 0; y < bmp2.Height; y++)
                    for (int x = 0; x < bmp2.Width; x++)
                    {
                        var c = bmp2.GetPixel(x, y);
                        data[y * bmp2.Width + x] = new Color(c.R, c.G, c.B, c.A);
                    }
                bmp2.Dispose();
                tex.SetData(data);
                return tex;
            }
        }

        /// <summary>
        /// 释放 UI 资源
        /// </summary>
        public void DisposeUI()
        {
            _spriteBatch?.Dispose();
            _pixelTexture?.Dispose();
            _calendarTexture?.Dispose();
            _progressTexture?.Dispose();
            _speedTexture?.Dispose();
            foreach (var tex in _buttonTextureCache.Values)
                tex?.Dispose();
            _buttonTextureCache.Clear();
        }
    }
}
