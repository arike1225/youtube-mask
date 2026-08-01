using System;
using System.Globalization;

namespace YoutubeMask
{
    /// <summary>
    /// 하루 시청 시간 규칙.
    ///
    ///  ● 하루가 시작되면 기본 10분이 주어집니다.
    ///  ● [+10분] [+30분] [+1시간] 으로 시간을 더할 수 있지만,
    ///    하루에 더할 수 있는 총량은 1시간 30분(90분)을 넘지 못합니다.
    ///  ● 남은 시간이 0이 되면 시청을 막습니다.
    ///      - 아직 오늘 더할 수 있으면 → 시간을 더해 이어서 볼 수 있음
    ///      - 90분을 다 썼으면        → 다음 날 00시 00분까지 차단
    ///  ● 날짜가 바뀌면(자정) 자동으로 다시 10분으로 시작합니다.
    /// </summary>
    internal static class Viewing
    {
        public const int MaxMinutes = 90;       // 하루 최대 1시간 30분
        public const int DefaultMinutes = 10;   // 기본 세팅

        private static readonly string[] Weekdays = { "일", "월", "화", "수", "목", "금", "토" };

        public static string DayKey(DateTime now)
        {
            return now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>날짜가 바뀌었으면 오늘치를 새로 시작합니다. 바뀌었으면 true.</summary>
        public static bool RolloverIfNeeded(Settings s, DateTime now)
        {
            string today = DayKey(now);
            if (s.TimerDay == today) return false;

            s.TimerDay = today;
            s.GrantedMinutes = DefaultMinutes;
            s.RemainingSeconds = DefaultMinutes * 60;
            return true;
        }

        /// <summary>이만큼 더해도 하루 한도를 넘지 않는지.</summary>
        public static bool CanAdd(Settings s, int minutes)
        {
            return s.GrantedMinutes + minutes <= MaxMinutes;
        }

        /// <summary>시간을 더합니다. 한도를 넘으면 아무것도 하지 않고 false.</summary>
        public static bool Add(Settings s, int minutes)
        {
            if (!CanAdd(s, minutes)) return false;
            s.GrantedMinutes += minutes;
            s.RemainingSeconds += minutes * 60;
            return true;
        }

        /// <summary>오늘 아직 더할 수 있는 분.</summary>
        public static int MinutesLeftToGrant(Settings s)
        {
            int left = MaxMinutes - s.GrantedMinutes;
            return left > 0 ? left : 0;
        }

        public static bool TimeUp(Settings s)
        {
            return s.RemainingSeconds <= 0;
        }

        /// <summary>오늘 90분을 다 써서 자정까지 볼 수 없는 상태.</summary>
        public static bool BlockedUntilTomorrow(Settings s)
        {
            return TimeUp(s) && s.GrantedMinutes >= MaxMinutes;
        }

        public static DateTime NextMidnight(DateTime now)
        {
            return now.Date.AddDays(1);
        }

        // ------------------------------------------------------------- 표시용

        /// <summary>남은 시간 → "1:29:59" 또는 "09:58"</summary>
        public static string FormatClock(int seconds)
        {
            if (seconds < 0) seconds = 0;
            int h = seconds / 3600;
            int m = (seconds % 3600) / 60;
            int sec = seconds % 60;

            if (h > 0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, sec);
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", m, sec);
        }

        /// <summary>"8월 2일 (토)"</summary>
        public static string FormatDate(DateTime d)
        {
            return d.Month + "월 " + d.Day + "일 (" + Weekdays[(int)d.DayOfWeek] + ")";
        }

        /// <summary>"4시간 12분" / "45분"</summary>
        public static string FormatSpan(TimeSpan t)
        {
            if (t.TotalSeconds < 0) t = TimeSpan.Zero;

            int hours = (int)t.TotalHours;
            int minutes = t.Minutes;

            if (hours > 0 && minutes > 0) return hours + "시간 " + minutes + "분";
            if (hours > 0) return hours + "시간";
            if (minutes > 0) return minutes + "분";
            return "잠시";
        }

        /// <summary>"30분" / "1시간" / "1시간 30분"</summary>
        public static string FormatMinutes(int minutes)
        {
            return FormatSpan(TimeSpan.FromMinutes(minutes));
        }
    }
}
