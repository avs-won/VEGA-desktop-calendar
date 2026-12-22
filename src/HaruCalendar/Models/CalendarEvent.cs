using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;

namespace HaruCalendar.Models;

internal sealed record CalendarEvent
{
    public Guid Id { get; init; }

    public required string Title { get; init; }

    public string? Notes { get; init; }

    public DateTime StartsAt { get; init; }

    public DateTime EndsAt { get; init; }

    public bool IsAllDay { get; init; }

    public string? ColorKey { get; init; }

    public bool IsCompleted { get; init; }

    public bool IsDday { get; init; }

    public Brush BackgroundBrush => VegaColorPalette.Event(ColorKey).BackgroundBrush;

    public Brush ForegroundBrush => VegaColorPalette.Event(ColorKey).ForegroundBrush;

    public Brush AccentBrush => VegaColorPalette.Event(ColorKey).AccentBrush;

    public bool HasColor => VegaColorPalette.Event(ColorKey).Key != "None";

    public double DisplayOpacity => IsCompleted ? 0.46 : 1.0;

    public TextDecorationCollection? TitleDecorations => IsCompleted ? TextDecorations.Strikethrough : null;

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; init; }

    public DateTime? DeletedAt { get; init; }

    public string DateLabel => StartsAt.ToString("yyyy. M. d.", CultureInfo.GetCultureInfo("ko-KR"));

    public string DeletedAtLabel => DeletedAt?.ToLocalTime().ToString("M월 d일 HH:mm", CultureInfo.GetCultureInfo("ko-KR")) ?? string.Empty;

    public string TimeLabel => IsAllDay
        ? "하루 종일"
        : StartsAt.ToString("HH:mm", CultureInfo.InvariantCulture);
}
