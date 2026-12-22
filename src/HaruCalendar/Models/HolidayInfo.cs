namespace HaruCalendar.Models;

internal sealed record HolidayInfo(DateTime Date, string Name, bool IsSubstitute = false);
