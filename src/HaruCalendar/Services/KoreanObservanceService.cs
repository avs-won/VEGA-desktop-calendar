using HaruCalendar.Models;

namespace HaruCalendar.Services;

/// <summary>
/// 행정안전부의 '각종 기념일 등에 관한 규정'에 따른 정부 기념일을 로컬에서 계산한다.
/// 공휴일과 겹치는 근로자의 날, 어린이날, 현충일은 공휴일 서비스가 표시하므로 제외한다.
/// </summary>
internal sealed class KoreanObservanceService
{
    private readonly Dictionary<int, IReadOnlyDictionary<DateTime, string>> _cache = [];

    public string? GetObservance(DateTime date) => GetYear(date.Year).GetValueOrDefault(date.Date);

    private IReadOnlyDictionary<DateTime, string> GetYear(int year)
    {
        if (_cache.TryGetValue(year, out var cached))
        {
            return cached;
        }

        var values = new Dictionary<DateTime, List<string>>();
        Add(values, year, 2, 28, "2·28민주운동 기념일");
        Add(values, year, 3, 3, "납세자의 날");
        Add(values, year, 3, 8, "3·8민주의거 기념일");
        Add(values, year, 3, 15, "3·15의거 기념일");
        Add(values, NthWeekday(year, 3, DayOfWeek.Wednesday, 3), "상공의 날");
        Add(values, NthWeekday(year, 3, DayOfWeek.Friday, 4), "서해수호의 날");
        Add(values, year, 4, 3, "4·3희생자 추념일");
        Add(values, NthWeekday(year, 4, DayOfWeek.Friday, 1), "예비군의 날");
        Add(values, year, 4, 5, "식목일");
        Add(values, year, 4, 7, "보건의 날");
        Add(values, year, 4, 11, "대한민국 임시정부 수립 기념일");
        Add(values, year, 4, 19, "4·19혁명 기념일");
        Add(values, year, 4, 20, "장애인의 날");
        Add(values, year, 4, 21, "과학의 날");
        Add(values, year, 4, 22, "정보통신의 날");
        Add(values, year, 4, 25, "법의 날");
        Add(values, year, 4, 28, "충무공 이순신 탄신일");
        Add(values, NthWeekday(year, 4, DayOfWeek.Friday, 4), "순직의무군경의 날");
        Add(values, year, 5, 8, "어버이 날");
        Add(values, year, 5, 11, "동학농민혁명 기념일");
        Add(values, year, 5, 15, "스승의 날");
        Add(values, year, 5, 15, "세종대왕 나신 날");
        Add(values, year, 5, 18, "5·18민주화운동 기념일");
        Add(values, year, 5, 21, "부부의 날");
        Add(values, NthWeekday(year, 5, DayOfWeek.Monday, 3), "성년의 날");
        Add(values, year, 5, 27, "우주항공의 날");
        Add(values, year, 5, 31, "바다의 날");
        Add(values, year, 6, 1, "의병의 날");
        Add(values, year, 6, 5, "환경의 날");
        Add(values, year, 6, 10, "6·10민주항쟁 기념일");
        Add(values, year, 6, 10, "6·10만세운동 기념일");
        Add(values, year, 6, 25, "6·25전쟁일");
        Add(values, year, 6, 28, "철도의 날");
        Add(values, NthWeekday(year, 7, DayOfWeek.Wednesday, 2), "정보보호의 날");
        Add(values, year, 7, 14, "북한이탈주민의 날");
        Add(values, year, 9, 7, "푸른하늘의 날");
        Add(values, year, 10, 1, "국군의 날");
        Add(values, year, 10, 2, "노인의 날");
        Add(values, year, 10, 5, "세계 한인의 날");
        Add(values, year, 10, 8, "재향군인의 날");
        Add(values, year, 10, 15, "스포츠의 날");
        Add(values, year, 10, 16, "부마 민주항쟁 기념일");
        Add(values, NthWeekday(year, 10, DayOfWeek.Saturday, 3), "문화의 날");
        Add(values, year, 10, 21, "경찰의 날");
        Add(values, year, 10, 24, "국제연합일");
        Add(values, year, 10, 28, "교정의 날");
        Add(values, year, 10, 29, "지방자치 및 균형발전의 날");
        Add(values, LastWeekday(year, 10, DayOfWeek.Tuesday), "금융의 날");
        Add(values, year, 11, 3, "학생독립운동 기념일");
        Add(values, year, 11, 11, "농업인의 날");
        Add(values, year, 11, 17, "순국선열의 날");
        Add(values, year, 12, 3, "소비자의 날");
        Add(values, year, 12, 5, "무역의 날");
        Add(values, year, 12, 27, "원자력의 날");

        var result = values.ToDictionary(item => item.Key, item => string.Join(" · ", item.Value));
        _cache[year] = result;
        return result;
    }

    private static DateTime NthWeekday(int year, int month, DayOfWeek weekday, int occurrence)
    {
        var first = new DateTime(year, month, 1);
        var offset = ((int)weekday - (int)first.DayOfWeek + 7) % 7;
        return first.AddDays(offset + ((occurrence - 1) * 7));
    }

    private static DateTime LastWeekday(int year, int month, DayOfWeek weekday)
    {
        var last = new DateTime(year, month, DateTime.DaysInMonth(year, month));
        var offset = ((int)last.DayOfWeek - (int)weekday + 7) % 7;
        return last.AddDays(-offset);
    }

    private static void Add(Dictionary<DateTime, List<string>> values, int year, int month, int day, string name) =>
        Add(values, new DateTime(year, month, day), name);

    private static void Add(Dictionary<DateTime, List<string>> values, DateTime date, string name)
    {
        if (!values.TryGetValue(date.Date, out var names))
        {
            names = [];
            values[date.Date] = names;
        }

        names.Add(name);
    }
}
