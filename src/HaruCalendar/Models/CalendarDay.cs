using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace HaruCalendar.Models;

internal sealed class CalendarDay(DateTime date, bool isCurrentMonth) : INotifyPropertyChanged
{
    private bool _isSelected;
    private IReadOnlyList<CalendarEvent> _visibleEvents = [];
    private string _moreEventsText = string.Empty;
    private Brush _cellBackgroundBrush = Brushes.Transparent;

    public DateTime Date { get; } = date.Date;

    public int DayNumber => Date.Day;

    public bool IsCurrentMonth { get; } = isCurrentMonth;

    public bool IsToday => Date == DateTime.Today;

    public bool IsWeekend => Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public bool IsSunday => Date.DayOfWeek == DayOfWeek.Sunday;

    public bool IsSaturday => Date.DayOfWeek == DayOfWeek.Saturday;

    public bool IsHoliday { get; private set; }

    public string HolidayName { get; private set; } = string.Empty;

    public bool HasHoliday => IsHoliday;

    public bool IsObservance { get; private set; }

    public string CalendarLabel { get; private set; } = string.Empty;

    public bool HasCalendarLabel => !string.IsNullOrWhiteSpace(CalendarLabel);

    public string? CustomColorKey { get; private set; }

    public bool HasExplicitCellColor { get; private set; }

    public Brush CellBackgroundBrush
    {
        get => _cellBackgroundBrush;
        private set
        {
            if (ReferenceEquals(_cellBackgroundBrush, value)) return;
            _cellBackgroundBrush = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<CalendarEvent> VisibleEvents
    {
        get => _visibleEvents;
        private set
        {
            if (_visibleEvents.SequenceEqual(value)) return;
            _visibleEvents = value;
            OnPropertyChanged();
        }
    }

    public string MoreEventsText
    {
        get => _moreEventsText;
        private set
        {
            if (_moreEventsText == value) return;
            _moreEventsText = value;
            OnPropertyChanged();
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public void SetEvents(IEnumerable<CalendarEvent> events)
    {
        var items = events
            .OrderBy(item => item.IsCompleted ? 1 : 0)
            .ThenBy(item => item.IsAllDay ? 0 : 1)
            .ThenBy(item => item.StartsAt)
            .ToArray();

        VisibleEvents = items.Take(5).ToArray();
        MoreEventsText = items.Length > 5 ? $"+{items.Length - 5}개 더보기" : string.Empty;
    }

    public void SetAppearance(
        HolidayInfo? holiday,
        string? observanceName,
        string? customColorKey,
        string sundayColorKey,
        string saturdayColorKey)
    {
        var isHoliday = holiday is not null;
        var holidayName = holiday?.Name ?? string.Empty;
        var isObservance = holiday is null && !string.IsNullOrWhiteSpace(observanceName);
        var calendarLabel = holiday?.Name ?? observanceName ?? string.Empty;
        var colorKey = !string.IsNullOrWhiteSpace(customColorKey)
            ? customColorKey
            : isHoliday || IsSunday
                ? sundayColorKey
                : IsSaturday
                    ? saturdayColorKey
                    : "None";
        var selectedColor = VegaColorPalette.Cell(colorKey);
        var hasExplicitCellColor = !string.IsNullOrWhiteSpace(customColorKey) && selectedColor.Key != "None";
        var background = hasExplicitCellColor
            ? selectedColor.BackgroundBrush
            : VegaColorPalette.AmbientCellBackground(colorKey);
        if (IsHoliday == isHoliday && HolidayName == holidayName && IsObservance == isObservance &&
            CalendarLabel == calendarLabel && CustomColorKey == customColorKey &&
            HasExplicitCellColor == hasExplicitCellColor && ReferenceEquals(CellBackgroundBrush, background))
        {
            return;
        }

        IsHoliday = isHoliday;
        HolidayName = holidayName;
        IsObservance = isObservance;
        CalendarLabel = calendarLabel;
        CustomColorKey = customColorKey;
        HasExplicitCellColor = hasExplicitCellColor;
        CellBackgroundBrush = background;
        OnPropertyChanged(nameof(IsHoliday));
        OnPropertyChanged(nameof(HolidayName));
        OnPropertyChanged(nameof(HasHoliday));
        OnPropertyChanged(nameof(IsObservance));
        OnPropertyChanged(nameof(CalendarLabel));
        OnPropertyChanged(nameof(HasCalendarLabel));
        OnPropertyChanged(nameof(CustomColorKey));
        OnPropertyChanged(nameof(HasExplicitCellColor));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
