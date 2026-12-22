using System.Globalization;
using HaruCalendar.Models;

namespace HaruCalendar.Services;

internal sealed class KoreanHolidayService
{
    // 네트워크 API를 호출하지 않는다. 관공서의 공휴일에 관한 규정의 고정일·대체공휴일 규칙,
    // KoreanLunisolarCalendar의 음양력 변환, 중앙선거관리위원회가 공표한 선거일을 로컬에서 조합한다.
    // 임시공휴일과 향후 선거일은 법령·공표 일정이 확정될 때 앱 업데이트로 보완해야 한다.
    private readonly Dictionary<int, IReadOnlyDictionary<DateTime, HolidayInfo>> _cache = [];
    private readonly KoreanLunisolarCalendar _lunarCalendar = new();

    public HolidayInfo? GetHoliday(DateTime date, bool includeSubstituteHolidays = true)
    {
        var normalized = date.Date;
        var holidays = GetYear(normalized.Year);
        var holiday = holidays.GetValueOrDefault(normalized);
        return holiday?.IsSubstitute == true && !includeSubstituteHolidays ? null : holiday;
    }

    private IReadOnlyDictionary<DateTime, HolidayInfo> GetYear(int year)
    {
        if (_cache.TryGetValue(year, out var cached))
        {
            return cached;
        }

        var holidays = new List<HolidayInfo>();
        Add(holidays, new DateTime(year, 1, 1), "신정");
        Add(holidays, new DateTime(year, 3, 1), "삼일절");
        if (year >= 2026)
        {
            Add(holidays, new DateTime(year, 5, 1), "노동절");
        }

        Add(holidays, new DateTime(year, 5, 5), "어린이날");
        Add(holidays, new DateTime(year, 6, 6), "현충일");
        if (year >= 2026)
        {
            Add(holidays, new DateTime(year, 7, 17), "제헌절");
        }

        Add(holidays, new DateTime(year, 8, 15), "광복절");
        Add(holidays, new DateTime(year, 10, 3), "개천절");
        Add(holidays, new DateTime(year, 10, 9), "한글날");
        Add(holidays, new DateTime(year, 12, 25), "성탄절");

        if (year >= _lunarCalendar.MinSupportedDateTime.Year &&
            year <= _lunarCalendar.GetYear(_lunarCalendar.MaxSupportedDateTime))
        {
            AddLunarHolidaySet(holidays, year, 1, 1, "설날");
            AddLunarHoliday(holidays, year, 4, 8, "부처님오신날");
            AddLunarHolidaySet(holidays, year, 8, 15, "추석");
        }
        AddKnownElectionDays(holidays, year);
        AddSubstituteHolidays(holidays, year);

        var result = holidays.GroupBy(item => item.Date).ToDictionary(
            group => group.Key,
            group => new HolidayInfo(group.Key, string.Join(" · ", group.Select(item => item.Name).Distinct()),
                group.All(item => item.IsSubstitute)));
        _cache[year] = result;
        return result;
    }

    private void AddLunarHolidaySet(List<HolidayInfo> holidays, int year, int lunarMonth, int lunarDay, string name)
    {
        var center = LunarToSolar(year, lunarMonth, lunarDay);
        Add(holidays, center.AddDays(-1), $"{name} 연휴");
        Add(holidays, center, name);
        Add(holidays, center.AddDays(1), $"{name} 연휴");
    }

    private void AddLunarHoliday(List<HolidayInfo> holidays, int year, int lunarMonth, int lunarDay, string name) =>
        Add(holidays, LunarToSolar(year, lunarMonth, lunarDay), name);

    private DateTime LunarToSolar(int lunarYear, int lunarMonth, int lunarDay)
    {
        var calendarMonth = lunarMonth;
        var leapMonth = _lunarCalendar.GetLeapMonth(lunarYear);
        if (leapMonth > 0 && calendarMonth >= leapMonth)
        {
            calendarMonth++;
        }

        return _lunarCalendar.ToDateTime(lunarYear, calendarMonth, lunarDay, 0, 0, 0, 0).Date;
    }

    private static void AddKnownElectionDays(List<HolidayInfo> holidays, int year)
    {
        var date = year switch
        {
            2024 => new DateTime(2024, 4, 10),
            2025 => new DateTime(2025, 6, 3),
            2026 => new DateTime(2026, 6, 3),
            _ => (DateTime?)null
        };

        if (date.HasValue)
        {
            Add(holidays, date.Value, "선거일");
        }
    }

    private static void AddSubstituteHolidays(List<HolidayInfo> holidays, int year)
    {
        var original = holidays.ToArray();
        var handledCollisions = new HashSet<DateTime>();
        foreach (var group in original.GroupBy(item => BaseHolidayName(item.Name)))
        {
            var name = group.Key;
            var eligible = name is "설날" or "추석" or "어린이날" ||
                           (year >= 2023 && name is "부처님오신날" or "성탄절") ||
                           (year >= 2021 && name is "삼일절" or "광복절" or "개천절" or "한글날") ||
                           (year >= 2026 && name is "노동절" or "제헌절");
            if (!eligible) continue;

            var trigger = group.FirstOrDefault(item =>
            {
                var weekend = name is "설날" or "추석"
                    ? item.Date.DayOfWeek == DayOfWeek.Sunday
                    : item.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                var collision = original.Any(other => other.Date == item.Date && BaseHolidayName(other.Name) != name)
                                && !handledCollisions.Contains(item.Date);
                return weekend || collision;
            });
            if (trigger is null) continue;
            if (original.Any(other => other.Date == trigger.Date && BaseHolidayName(other.Name) != name))
                handledCollisions.Add(trigger.Date);
            // A multi-day holiday's substitute follows the entire holiday period.
            var substitute = group.Max(item => item.Date).AddDays(1);
            while (substitute.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || holidays.Any(item => item.Date == substitute))
                substitute = substitute.AddDays(1);
            Add(holidays, substitute, $"{name} 대체공휴일", true);
        }
    }

    private static string BaseHolidayName(string name) => name.Replace(" 연휴", string.Empty, StringComparison.Ordinal);

    private static void Add(
        List<HolidayInfo> holidays,
        DateTime date,
        string name,
        bool isSubstitute = false)
    {
        if (date.Year != holidays.FirstOrDefault()?.Date.Year && holidays.Count > 0)
        {
            return;
        }

        holidays.Add(new HolidayInfo(date.Date, name, isSubstitute));
    }
}
