// shijian_speed 时间流速
using System;

namespace TrueLanguage.Core
{
    /// <summary>
    /// 时间流速档位标识
    /// 实际每秒游戏小时数由 TimeSystem.SpeedToHoursPerSecond 映射表提供
    /// </summary>
    public enum TimeSpeed
    {
        /// <summary>暂停（0 小时/秒）</summary>
        Pause = 0,
        /// <summary>一秒一年（8640 小时/秒）</summary>
        OneYearPerSecond = 1,
        /// <summary>一秒半年（4320 小时/秒）</summary>
        HalfYearPerSecond = 2,
        /// <summary>一秒一季度（2160 小时/秒）</summary>
        QuarterYearPerSecond = 3,
        /// <summary>一秒一月（720 小时/秒）</summary>
        OneMonth = 4,
        /// <summary>一秒一星期（168 小时/秒）</summary>
        OneWeek = 5,
        /// <summary>一秒三天（72 小时/秒）</summary>
        ThreeDays = 6,
        /// <summary>一秒一天（24 小时/秒）</summary>
        OneDay = 7,
        /// <summary>一秒十二小时（12 小时/秒）</summary>
        TwelveHours = 8,
        /// <summary>一秒六小时（6 小时/秒）</summary>
        SixHours = 9,
        /// <summary>一秒两小时（2 小时/秒）</summary>
        TwoHours = 10,
        /// <summary>一秒一小时（1 小时/秒）</summary>
        OneHour = 11,
        /// <summary>一秒半小时（0.5 小时/秒）</summary>
        HalfHour = 12,
        /// <summary>十分钟一秒（1/6 ≈ 0.1667 小时/秒）</summary>
        TenMinutes = 13,
        /// <summary>一分钟一秒（1/60 ≈ 0.0167 小时/秒）</summary>
        OneMinute = 14,
        /// <summary>一秒一秒（1/3600 ≈ 0.0002778 小时/秒）</summary>
        OneSecond = 15,
        /// <summary>0.1 秒/秒（1/36000 小时/秒，每十分之一秒走一秒）</summary>
        OneTenthSecond = 16,
        /// <summary>1 毫秒/秒（1/3600000 小时/秒，游戏时间以毫秒级缓慢推进）</summary>
        OneMillisecond = 17
    }
}
