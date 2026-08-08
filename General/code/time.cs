using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace tl.Common  // 你可以根据新项目调整命名空间
{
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

    public class TimeSystem
    {
        public const int HoursPerDay = 24;
        public const int DaysPerMonth = 30;
        public const int DaysPerYear = 360;
        public const int HoursPerMonth = HoursPerDay * DaysPerMonth;
        public const int HoursPerYear = HoursPerDay * DaysPerYear;

        private long _totalHours;
        private int _calendarStartYear;
        private TimeSpeed _speed;
        private double _fractionalHours;

        public long TotalHours => _totalHours;
        public TimeSpeed Speed => _speed;
        public bool IsPaused => _speed == TimeSpeed.Pause;
        public int CalendarStartYear => _calendarStartYear;

        public int Year => _calendarStartYear + (int)(_totalHours / HoursPerYear);
        public int Month
        {
            get
            {
                long rem = _totalHours % HoursPerYear;
                int m = (int)(rem / HoursPerMonth) + 1;
                return Math.Min(m, 12);
            }
        }
        public int Day
        {
            get
            {
                long rem = _totalHours % HoursPerMonth;
                int d = (int)(rem / HoursPerDay) + 1;
                return Math.Min(d, DaysPerMonth);
            }
        }
        public int Hour => (int)(_totalHours % HoursPerDay);

        public int ProgressYear => (int)(_totalHours / HoursPerYear);
        public int ProgressMonth
        {
            get
            {
                long rem = _totalHours % HoursPerYear;
                int m = (int)(rem / HoursPerMonth) + 1;
                return Math.Min(m, 12);
            }
        }
        public int ProgressDay
        {
            get
            {
                long rem = _totalHours % HoursPerMonth;
                int d = (int)(rem / HoursPerDay) + 1;
                return Math.Min(d, DaysPerMonth);
            }
        }
        public int ProgressHour => (int)(_totalHours % HoursPerDay);

        public TimeSystem() => Reset();

        public void Reset()
        {
            _totalHours = 0;
            _fractionalHours = 0;
            _calendarStartYear = 2000;
            _speed = TimeSpeed.OneDay;
        }

        public void SetCalendarYear(int year) => _calendarStartYear = year;
        public void SetSpeed(TimeSpeed speed) => _speed = speed;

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

        public static List<TimeSpeed> GetAllSpeeds() => new List<TimeSpeed>
        {
            TimeSpeed.Pause, TimeSpeed.OneHour, TimeSpeed.SixHours, TimeSpeed.TwelveHours,
            TimeSpeed.OneDay, TimeSpeed.ThreeDays, TimeSpeed.OneWeek, TimeSpeed.OneMonth
        };

        public static string GetSpeedLabel(TimeSpeed speed)
        {
            return speed switch
            {
                TimeSpeed.Pause => "暂停",
                TimeSpeed.OneHour => "1小时/秒",
                TimeSpeed.SixHours => "6小时/秒",
                TimeSpeed.TwelveHours => "12小时/秒",
                TimeSpeed.OneDay => "1天/秒",
                TimeSpeed.ThreeDays => "3天/秒",
                TimeSpeed.OneWeek => "1周/秒",
                TimeSpeed.OneMonth => "1月/秒",
                _ => "未知"
            };
        }

        public string GetCurrentSpeedLabel() => GetSpeedLabel(_speed);

        public string GetCalendarDisplay() => $"公元{Year}年 {Month}月 {Day}日 {Hour:D2}:00";
        public string GetProgressDisplay() => $"第{ProgressYear + 1}年 {ProgressMonth}月 {ProgressDay}日 {ProgressHour:D2}:00";
        public string GetFullStatus() => $"{GetCalendarDisplay()} | {GetProgressDisplay()} | {GetCurrentSpeedLabel()}";
    }
}