// shijian_data 时间数据
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TrueLanguage.Core
{
    /// <summary>
    /// 时间系统 - 简洁版
    /// 核心：以小时为最小单位，分为"历法时间"和"进度时间"
    /// 纯数据逻辑，不含任何 UI 绘制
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
        private TimeSpeed _maxSpeed;        // 允许的最大流速（其他组件可限制）
        private double _fractionalHours;    // 小数小时累加器（防止低档位精度丢失）

        // ==================== 公开属性 ====================

        /// <summary>存档计时总小时数（唯一的时间累加基准）</summary>
        public long TotalHours => _totalHours;

        /// <summary>累计总毫秒数（时间推进的精确基准，供天体运动等需要细粒度时间依据的组件使用）</summary>
        public long TotalMilliseconds => _totalHours * 3600000L + (long)(_fractionalHours * 3600000.0);

        /// <summary>当前时间流速</summary>
        public TimeSpeed Speed => _speed;

        /// <summary>允许的最大流速（速率上限，其他组件可调用 SetMaxSpeed 限制）</summary>
        public TimeSpeed MaxSpeed => _maxSpeed;

        /// <summary>是否暂停</summary>
        public bool IsPaused => _speed == TimeSpeed.Pause;

        /// <summary>历法起始年份</summary>
        public int CalendarStartYear => _calendarStartYear;

        /// <summary>
        /// 流速档位 → 每秒游戏小时数（double，支持非整数如 0.5 小时/秒）
        /// </summary>
        public static readonly Dictionary<TimeSpeed, double> SpeedToHoursPerSecond =
            new Dictionary<TimeSpeed, double>
            {
                { TimeSpeed.Pause, 0.0 },                          // 停止
                { TimeSpeed.OneYearPerSecond, HoursPerYear },      // 一秒一年 = 8640
                { TimeSpeed.HalfYearPerSecond, HoursPerYear / 2.0 },// 一秒半年 = 4320
                { TimeSpeed.QuarterYearPerSecond, HoursPerYear / 4.0 }, // 一秒一季度 = 2160
                { TimeSpeed.OneMonth, HoursPerMonth },             // 720
                { TimeSpeed.OneWeek, 168.0 },
                { TimeSpeed.ThreeDays, 72.0 },
                { TimeSpeed.OneDay, 24.0 },
                { TimeSpeed.TwelveHours, 12.0 },
                { TimeSpeed.SixHours, 6.0 },
                { TimeSpeed.TwoHours, 2.0 },
                { TimeSpeed.OneHour, 1.0 },
                { TimeSpeed.HalfHour, 0.5 },
                { TimeSpeed.TenMinutes, 1.0 / 6.0 },              // ≈0.1667
                { TimeSpeed.OneMinute, 1.0 / 60.0 },              // ≈0.0167
                { TimeSpeed.OneSecond, 1.0 / 3600.0 },            // ≈0.0002778（每秒走 1 秒）
                { TimeSpeed.OneTenthSecond, 1.0 / 36000.0 },      // ≈0.00002778（每秒走 0.1 秒，比「每秒一秒」慢 10 倍）
                { TimeSpeed.OneMillisecond, 1.0 / 3600000.0 }     // ≈0.0000002778（每秒走 1 毫秒）
            };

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

        /// <summary>当前分钟 (0-59)，由不足 1 小时的小数累加器推算</summary>
        public int Minute => (int)(_fractionalHours * 60.0) % 60;

        /// <summary>当前秒 (0-59)，由不足 1 小时的小数累加器推算</summary>
        public int Second => (int)(_fractionalHours * 3600.0) % 60;

        /// <summary>当前毫秒 (0-999)，由不足 1 小时的小数累加器推算</summary>
        public int Millisecond => (int)(_fractionalHours * 3600000.0) % 1000;

        // ==================== 进度时间（从0年算起） ====================

        /// <summary>进度年份（从0开始的天文历年）</summary>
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
            _maxSpeed = TimeSpeed.OneYearPerSecond; // 默认允许最高速
            _speed = TimeSpeed.OneHour;             // 默认每秒 1 小时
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
        /// 设置时间流速（若超过允许的最大流速，则钳制到最大流速）
        /// </summary>
        public void SetSpeed(TimeSpeed speed)
        {
            _speed = speed;
            ClampSpeed();
        }

        /// <summary>
        /// 设置允许的最大流速上限（供其他组件限制时间不能过快推进）
        /// </summary>
        /// <param name="max">最大允许流速</param>
        public void SetMaxSpeed(TimeSpeed max)
        {
            _maxSpeed = max;
            ClampSpeed();
        }

        /// <summary>
        /// 钳制当前流速到允许的最大流速以内（不能超过 MaxSpeed）
        /// </summary>
        private void ClampSpeed()
        {
            double cur = GetHoursPerSecond(_speed);
            double max = GetHoursPerSecond(_maxSpeed);
            if (cur > max)
                _speed = _maxSpeed;
        }

        /// <summary>
        /// 获取某档位对应的每秒游戏小时数
        /// </summary>
        public static double GetHoursPerSecond(TimeSpeed speed)
        {
            if (SpeedToHoursPerSecond.TryGetValue(speed, out double v))
                return v;
            return 0.0;
        }

        /// <summary>
        /// 获取所有流速选项（用于滚轮/下拉显示，从快到慢）
        /// </summary>
        public static List<TimeSpeed> GetAllSpeeds()
        {
            return new List<TimeSpeed>
            {
                TimeSpeed.OneYearPerSecond,
                TimeSpeed.HalfYearPerSecond,
                TimeSpeed.QuarterYearPerSecond,
                TimeSpeed.OneMonth,
                TimeSpeed.OneWeek,
                TimeSpeed.ThreeDays,
                TimeSpeed.OneDay,
                TimeSpeed.TwelveHours,
                TimeSpeed.SixHours,
                TimeSpeed.TwoHours,
                TimeSpeed.OneHour,
                TimeSpeed.HalfHour,
                TimeSpeed.TenMinutes,
                TimeSpeed.OneMinute,
                TimeSpeed.OneSecond,
                TimeSpeed.OneTenthSecond,
                TimeSpeed.OneMillisecond,
                TimeSpeed.Pause
            };
        }

        /// <summary>
        /// 获取流速对应的显示标签（中文）
        /// </summary>
        public static string GetSpeedLabel(TimeSpeed speed)
        {
            switch (speed)
            {
                case TimeSpeed.Pause: return "时间停止";
                case TimeSpeed.OneYearPerSecond: return "一秒一年";
                case TimeSpeed.HalfYearPerSecond: return "一秒半年";
                case TimeSpeed.QuarterYearPerSecond: return "一秒一季度";
                case TimeSpeed.OneMonth: return "一月/秒";
                case TimeSpeed.OneWeek: return "一星期/秒";
                case TimeSpeed.ThreeDays: return "三天/秒";
                case TimeSpeed.OneDay: return "一天/秒";
                case TimeSpeed.TwelveHours: return "十二小时/秒";
                case TimeSpeed.SixHours: return "六小时/秒";
                case TimeSpeed.TwoHours: return "两小时/秒";
                case TimeSpeed.OneHour: return "一小时/秒";
                case TimeSpeed.HalfHour: return "三十分钟/秒";
                case TimeSpeed.TenMinutes: return "十分钟/秒";
                case TimeSpeed.OneMinute: return "一分钟/秒";
                case TimeSpeed.OneSecond: return "一秒/秒";
                case TimeSpeed.OneTenthSecond: return "0.1秒/秒";
                case TimeSpeed.OneMillisecond: return "1毫秒/秒";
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
            double hoursPerSecond = GetHoursPerSecond(_speed);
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
            return $"公元{Year}年 {Month:D2}月 {Day:D2}日 {Hour:D2}:{Minute:D2}:{Second:D2}.{Millisecond:D3}";
        }

        /// <summary>
        /// 获取进度时间显示字符串（计时器/天文历年，从0年开始）
        /// </summary>
        public string GetProgressDisplay()
        {
            int year = ProgressYear;  // 从0年开始（天文历年计时器语义）
            return $"第{year:D2}年 {ProgressMonth:D2}月 {ProgressDay:D2}日 {ProgressHour:D2}:{Minute:D2}:{Second:D2}.{Millisecond:D3}";
        }

        /// <summary>
        /// 获取完整状态字符串（用于调试或UI）
        /// </summary>
        public string GetFullStatus()
        {
            return $"{GetCalendarDisplay()} | {GetProgressDisplay()} | {GetCurrentSpeedLabel()}";
        }
    }
}
