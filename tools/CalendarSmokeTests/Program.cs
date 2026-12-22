using HaruCalendar.Services;

var service = new KoreanHolidayService();
var expected = new Dictionary<DateTime, string>
{
    [new DateTime(2026, 1, 1)] = "신정",
    [new DateTime(2026, 2, 16)] = "설날 연휴",
    [new DateTime(2026, 2, 17)] = "설날",
    [new DateTime(2026, 2, 18)] = "설날 연휴",
    [new DateTime(2026, 3, 2)] = "삼일절 대체공휴일",
    [new DateTime(2026, 5, 1)] = "노동절",
    [new DateTime(2026, 6, 3)] = "선거일",
    [new DateTime(2026, 7, 17)] = "제헌절",
    [new DateTime(2026, 8, 17)] = "광복절 대체공휴일",
    [new DateTime(2026, 9, 25)] = "추석",
    [new DateTime(2026, 10, 5)] = "개천절 대체공휴일",
    [new DateTime(2026, 10, 9)] = "한글날",
    [new DateTime(2026, 12, 25)] = "성탄절"
};

foreach (var item in expected)
{
    var actual = service.GetHoliday(item.Key)?.Name;
    if (!string.Equals(actual, item.Value, StringComparison.Ordinal))
    {
        throw new InvalidOperationException($"{item.Key:yyyy-MM-dd}: expected '{item.Value}', actual '{actual ?? "(none)"}'");
    }
}

if (service.GetHoliday(new DateTime(2026, 3, 2), includeSubstituteHolidays: false) is not null)
{
    throw new InvalidOperationException("대체공휴일 OFF 필터가 적용되지 않았습니다.");
}

var overlap = service.GetHoliday(new DateTime(2025, 5, 5))?.Name;
if (overlap is null || !overlap.Contains("어린이날") || !overlap.Contains("부처님오신날") ||
    service.GetHoliday(new DateTime(2025, 5, 6))?.IsSubstitute != true)
    throw new InvalidOperationException("겹치는 공휴일 또는 대체공휴일이 누락되었습니다.");
if (service.GetHoliday(new DateTime(2025, 5, 6), false) is not null)
    throw new InvalidOperationException("겹치는 공휴일의 대체공휴일 필터가 적용되지 않았습니다.");
_ = service.GetHoliday(new DateTime(2051, 1, 1));
_ = service.GetHoliday(new DateTime(2100, 12, 31));

var observances = new KoreanObservanceService();
var expectedObservances = new Dictionary<DateTime, string>
{
    [new DateTime(2026, 4, 5)] = "식목일",
    [new DateTime(2026, 5, 15)] = "스승의 날 · 세종대왕 나신 날",
    [new DateTime(2026, 7, 8)] = "정보보호의 날",
    [new DateTime(2026, 10, 27)] = "금융의 날",
    [new DateTime(2026, 11, 11)] = "농업인의 날"
};

foreach (var item in expectedObservances)
{
    var actual = observances.GetObservance(item.Key);
    if (!string.Equals(actual, item.Value, StringComparison.Ordinal))
    {
        throw new InvalidOperationException($"{item.Key:yyyy-MM-dd}: expected '{item.Value}', actual '{actual ?? "(none)"}'");
    }
}

Console.WriteLine($"Korean calendar smoke test passed: {expected.Count} holidays, {expectedObservances.Count} observances");
