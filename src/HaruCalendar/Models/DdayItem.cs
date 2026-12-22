using System.Globalization;

namespace HaruCalendar.Models;

internal sealed record DdayItem(CalendarEvent Event, int DaysRemaining)
{
    public string Title => Event.Title;

    public string CountdownLabel => DaysRemaining == 0 ? "D-DAY" : $"D-{DaysRemaining}";

    public string DateLabel => Event.StartsAt.ToString("M월 d일", CultureInfo.GetCultureInfo("ko-KR"));

    public string Description => $"{Title} · {DateLabel} · {CountdownLabel}";
}
