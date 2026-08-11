using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Project1.Common
{
    /// <summary>
    /// 时间流速档位（每秒对应多少游戏小时）
    /// </summary>
    public enum TimeSpeed
    {
        Pause = 0,
        OneHour = 1,
        SixHours = 6,
        TwelveHours = 12,
        OneDay = 24,
        ThreeDays = 72,
        OneWeek = 168,
        OneMonth = 720
    }

    /// <summary>
    /// 时间系统 - 简洁版
    /// 核心：以小时为最小单位，分为"历法时间"和"进度时间"
    /// </summary>
    public class TimeSystem
    {
        // ==================== 时间常量 ====================
        public const int HoursPerDay = 24;
        public const int DaysPerMonth = 30;
        public const int DaysPerYear = 360;
        public const int HoursPerMonth = HoursPerDay * DaysPerMonth;   // 720
        public const int HoursPerYear = HoursPerDay * DaysPerYear;     // 8640

        // ==================== 核心数据 ====================
        private long _totalHours;           // 存档计时：从0开始累计的总小时数
        private int _calendarStartYear;     // 历法起始年份（玩家自定义）
        private TimeSpeed _speed;           // 当前时间流速
        private double _fractionalHours;    // 小数小时累加器（防止低档位精度丢失）

        // ==================== 公开属性 ====================

        /// <summary>存档计时总小时数（唯一的时间累加基准）</summary>
        public long TotalHours => _totalHours;

        /// <summary>当前时间流速</summary>
        public TimeSpeed Speed => _speed;

        /// <summary>是否暂停</summary>
        public bool IsPaused => _speed == TimeSpeed.Pause;

        /// <summary>历法起始年份</summary>
        public int CalendarStartYear => _calendarStartYear;

        // ==================== 历法时间（基于 _totalHours 计算） ====================

        /// <summary>当前历法年份</summary>
        public int Year
        {
            get
            {
                long yearOffset = _totalHours / HoursPerYear;
                return _calendarStartYear + (int)yearOffset;
            }
        }

        /// <summary>当前历法月份 (1-12)</summary>
        public int Month
        {
            get
            {
                long remainder = _totalHours % HoursPerYear;
                int month = (int)(remainder / HoursPerMonth) + 1;
                return Math.Min(month, 12);
            }
        }

        /// <summary>当前历法日期 (1-30)</summary>
        public int Day
        {
            get
            {
                long remainder = _totalHours % HoursPerMonth;
                int day = (int)(remainder / HoursPerDay) + 1;
                return Math.Min(day, DaysPerMonth);
            }
        }

        /// <summary>当前小时 (0-23)</summary>
        public int Hour
        {
            get
            {
                return (int)(_totalHours % HoursPerDay);
            }
        }

        // ==================== 进度时间（从0开始） ====================

        /// <summary>进度年份</summary>
        public int ProgressYear => (int)(_totalHours / HoursPerYear);

        /// <summary>进度月份 (1-12)</summary>
        public int ProgressMonth
        {
            get
            {
                long rem = _totalHours % HoursPerYear;
                int m = (int)(rem / HoursPerMonth) + 1;
                return Math.Min(m, 12);
            }
        }

        /// <summary>进度日期 (1-30)</summary>
        public int ProgressDay
        {
            get
            {
                long rem = _totalHours % HoursPerMonth;
                int d = (int)(rem / HoursPerDay) + 1;
                return Math.Min(d, DaysPerMonth);
            }
        }

        /// <summary>进度小时 (0-23)</summary>
        public int ProgressHour => (int)(_totalHours % HoursPerDay);

        // ==================== 构造函数与初始化 ====================

        public TimeSystem()
        {
            Reset();
        }

        /// <summary>
        /// 重置时间系统
        /// </summary>
        public void Reset()
        {
            _totalHours = 0;
            _fractionalHours = 0;
            _calendarStartYear = 2000;
            _speed = TimeSpeed.OneDay; // 默认每秒1天
        }

        /// <summary>
        /// 设置历法起始年份
        /// </summary>
        public void SetCalendarYear(int year)
        {
            _calendarStartYear = year;
        }

        // ==================== 时间流速控制 ====================

        /// <summary>
        /// 设置时间流速
        /// </summary>
        public void SetSpeed(TimeSpeed speed)
        {
            _speed = speed;
        }

        /// <summary>
        /// 获取所有流速选项（用于下拉列表）
        /// </summary>
        public static List<TimeSpeed> GetAllSpeeds()
        {
            return new List<TimeSpeed>
            {
                TimeSpeed.Pause,
                TimeSpeed.OneHour,
                TimeSpeed.SixHours,
                TimeSpeed.TwelveHours,
                TimeSpeed.OneDay,
                TimeSpeed.ThreeDays,
                TimeSpeed.OneWeek,
                TimeSpeed.OneMonth
            };
        }

        /// <summary>
        /// 获取流速对应的显示标签
        /// </summary>
        public static string GetSpeedLabel(TimeSpeed speed)
        {
            switch (speed)
            {
                case TimeSpeed.Pause: return "暂停";
                case TimeSpeed.OneHour: return "1小时/秒";
                case TimeSpeed.SixHours: return "6小时/秒";
                case TimeSpeed.TwelveHours: return "12小时/秒";
                case TimeSpeed.OneDay: return "1天/秒";
                case TimeSpeed.ThreeDays: return "3天/秒";
                case TimeSpeed.OneWeek: return "1周/秒";
                case TimeSpeed.OneMonth: return "1月/秒";
                default: return "未知";
            }
        }

        /// <summary>
        /// 获取当前流速的显示标签
        /// </summary>
        public string GetCurrentSpeedLabel()
        {
            return GetSpeedLabel(_speed);
        }

        // ==================== 核心更新逻辑 ====================

        /// <summary>
        /// 更新时间系统（每帧调用）
        /// </summary>
        /// <param name="gameTime">游戏时间</param>
        public void Update(GameTime gameTime)
        {
            if (_speed == TimeSpeed.Pause) return;

            float realSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
            long hoursPerSecond = (long)_speed;
            double hoursToAdd = realSeconds * hoursPerSecond;
            _fractionalHours += hoursToAdd;
            long integralHours = (long)_fractionalHours;
            if (integralHours > 0)
            {
                _totalHours += integralHours;
                _fractionalHours -= integralHours;
            }
        }

        // ==================== 显示字符串（始终完整显示 年/月/日/时） ====================

        /// <summary>
        /// 获取历法时间显示字符串（始终完整显示）
        /// </summary>
        public string GetCalendarDisplay()
        {
            return $"公元{Year}年 {Month}月 {Day}日 {Hour:D2}:00";
        }

        /// <summary>
        /// 获取进度时间显示字符串（始终完整显示）
        /// </summary>
        public string GetProgressDisplay()
        {
            int year = ProgressYear + 1;  // 从第1年开始
            return $"第{year}年 {ProgressMonth}月 {ProgressDay}日 {ProgressHour:D2}:00";
        }

        /// <summary>
        /// 获取完整状态字符串（用于调试或UI）
        /// </summary>
        public string GetFullStatus()
        {
            return $"{GetCalendarDisplay()} | {GetProgressDisplay()} | {GetCurrentSpeedLabel()}";
        }

        // ==================== UI 绘制 ====================

        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;

        private Texture2D _calendarTexture;
        private string _calendarCache = "";
        private Texture2D _progressTexture;
        private string _progressCache = "";

        // 按钮纹理缓存
        private Dictionary<string, Texture2D> _buttonTextureCache = new Dictionary<string, Texture2D>();

        public bool Visible { get; set; } = true;

        // 下拉列表相关
        private bool _dropdownOpen = false;
        private Rectangle _dropdownRect;
        private Rectangle _dropdownButtonRect;
        private List<Rectangle> _optionRects = new List<Rectangle>();
        private int _selectedSpeedIndex = 0;
        private bool _mouseClickHandled = false;

        public void SetGraphicsManager(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
        }

        public void LoadUI(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixelTexture = new Texture2D(device, 1, 1);
            _pixelTexture.SetData(new Color[] { Color.White });

            // 获取所有流速选项
            var speeds = GetAllSpeeds();
            _selectedSpeedIndex = speeds.IndexOf(_speed);
            if (_selectedSpeedIndex < 0) _selectedSpeedIndex = 0;

            // 初始化UI位置
            RecalculateLayout();
        }

        private void RecalculateLayout()
        {
            if (_graphics == null) return;

            int w = _graphics.PreferredBackBufferWidth;
            int x = w - 20;

            // 按钮位置（在时间信息下方）
            int btnWidth = 120;
            int btnHeight = 24;
            int btnX = x - btnWidth;
            int btnY = 90;

            _dropdownButtonRect = new Rectangle(btnX, btnY, btnWidth, btnHeight);

            // 下拉选项位置
            _optionRects.Clear();
            var speeds = GetAllSpeeds();
            for (int i = 0; i < speeds.Count; i++)
            {
                _optionRects.Add(new Rectangle(btnX, btnY + btnHeight + i * btnHeight, btnWidth, btnHeight));
            }

            // 整个下拉区域（用于点击检测）
            int totalHeight = btnHeight + speeds.Count * btnHeight;
            _dropdownRect = new Rectangle(btnX, btnY, btnWidth, totalHeight);
        }

        public void UpdateUI(GameTime gameTime)
        {
            var ms = Mouse.GetState();
            var ks = Keyboard.GetState();

            // 鼠标交互
            int mx = ms.X, my = ms.Y;

            // 点击按钮切换下拉菜单
            if (ms.LeftButton == ButtonState.Pressed && !_mouseClickHandled)
            {
                _mouseClickHandled = true;

                // 检查是否点击了下拉按钮
                if (IsPointInRect(mx, my, _dropdownButtonRect))
                {
                    _dropdownOpen = !_dropdownOpen;
                    ClearCache();
                }
                // 如果下拉菜单打开，检查是否点击了某个选项
                else if (_dropdownOpen)
                {
                    for (int i = 0; i < _optionRects.Count; i++)
                    {
                        if (IsPointInRect(mx, my, _optionRects[i]))
                        {
                            var speeds = GetAllSpeeds();
                            if (i < speeds.Count)
                            {
                                _speed = speeds[i];
                                _selectedSpeedIndex = i;
                                _dropdownOpen = false;
                                ClearCache();
                                RecalculateLayout();
                            }
                            break;
                        }
                    }
                    // 点击下拉菜单外部关闭
                    if (!IsPointInRect(mx, my, _dropdownRect))
                    {
                        _dropdownOpen = false;
                        ClearCache();
                    }
                }
            }
            if (ms.LeftButton == ButtonState.Released)
                _mouseClickHandled = false;
        }

        private bool IsPointInRect(int x, int y, Rectangle r)
        {
            return x >= r.X && x <= r.X + r.Width && y >= r.Y && y <= r.Y + r.Height;
        }

        private void ClearCache()
        {
            _calendarCache = "";
            _progressCache = "";
            foreach (var tex in _buttonTextureCache.Values)
                tex?.Dispose();
            _buttonTextureCache.Clear();
        }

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
                string calText = GetCalendarDisplay();
                if (calText != _calendarCache)
                {
                    _calendarTexture?.Dispose();
                    _calendarTexture = CreateTextTexture(calText, 18);
                    _calendarCache = calText;
                }
                if (_calendarTexture != null)
                    _spriteBatch.Draw(_calendarTexture, new Vector2(x - _calendarTexture.Width, 10), new Color(200, 220, 255));

                // 第二行：进度时间
                string progText = GetProgressDisplay();
                if (progText != _progressCache)
                {
                    _progressTexture?.Dispose();
                    _progressTexture = CreateTextTexture(progText, 18);
                    _progressCache = progText;
                }
                if (_progressTexture != null)
                    _spriteBatch.Draw(_progressTexture, new Vector2(x - _progressTexture.Width, 35), new Color(180, 200, 220));

                // 绘制下拉列表
                DrawDropdown();

                _spriteBatch.End();
            }
            catch
            {
                // 防御性处理：若发生 SpriteBatch 嵌套或纹理生成异常，安全忽略并尝试恢复
                try { _spriteBatch?.End(); } catch { }
            }
        }

        private void DrawDropdown()
        {
            var speeds = GetAllSpeeds();

            // 当前选中的流速显示
            string currentLabel = GetSpeedLabel(_speed);
            Color btnColor = _dropdownOpen ? new Color(60, 60, 160, 220) : new Color(40, 40, 100, 200);
            DrawRoundedButton(_dropdownButtonRect, currentLabel, btnColor);

            // 如果下拉菜单打开，绘制选项列表
            if (_dropdownOpen)
            {
                for (int i = 0; i < speeds.Count; i++)
                {
                    bool isSelected = (i == _selectedSpeedIndex);
                    Color bgColor = isSelected ? new Color(80, 80, 200, 230) : new Color(30, 30, 80, 220);
                    DrawRoundedButton(_optionRects[i], GetSpeedLabel(speeds[i]), bgColor);
                }
            }
        }

        private void DrawRoundedButton(Rectangle rect, string label, Color bgColor)
        {
            // 背景
            _spriteBatch.Draw(_pixelTexture, rect, bgColor);

            // 边框
            Color border = new Color(120, 150, 255, 180);
            int t = 1;
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, rect.Width, t), border);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y + rect.Height - t, rect.Width, t), border);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, t, rect.Height), border);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X + rect.Width - t, rect.Y, t, rect.Height), border);

            // 文字（使用缓存）
            Texture2D tex;
            if (!_buttonTextureCache.TryGetValue(label, out tex))
            {
                tex = CreateTextTexture(label, 12);
                _buttonTextureCache[label] = tex;
            }
            if (tex != null)
            {
                Vector2 pos = new Vector2(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
                _spriteBatch.Draw(tex, pos, null, Color.White, 0f, new Vector2(tex.Width / 2f, tex.Height / 2f), 1f, SpriteEffects.None, 0f);
            }
        }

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

        public void DisposeUI()
        {
            _spriteBatch?.Dispose();
            _pixelTexture?.Dispose();
            _calendarTexture?.Dispose();
            _progressTexture?.Dispose();
            foreach (var tex in _buttonTextureCache.Values)
                tex?.Dispose();
            _buttonTextureCache.Clear();
        }
    }
}