using System.Text.Json.Serialization;

namespace HaruCalendar.Models;

internal sealed class AppSettings
{
    public ShortcutSettings Shortcuts { get; set; } = new();

    public string FontFamily { get; set; } = "Segoe UI Variable";

    public string MenuFontFamily { get; set; } = "Segoe UI Variable";

    public string CalendarFontFamily { get; set; } = "Segoe UI Variable";

    public double MenuFontSize { get; set; } = 15;

    public double CalendarDateFontSize { get; set; } = 12;

    public double CalendarEventFontSize { get; set; } = 13;

    public double CalendarLabelFontSize { get; set; } = 10;

    public bool StartWithWindows { get; set; }

    public int AutomaticBackupHours { get; set; } = 24;

    public double BackgroundOpacity { get; set; } = 0.92;

    public bool DesktopMode { get; set; }

    public bool IsLocked { get; set; }

    public bool ClickThrough { get; set; }

    public string ThemeMode { get; set; } = "System";

    public string AccentColorKey { get; set; } = "Blue";

    public bool ShowKoreanHolidays { get; set; } = true;

    public bool ShowSubstituteHolidays { get; set; } = true;

    public bool ShowKoreanObservances { get; set; } = true;

    public bool ShowEventNotes { get; set; }

    public string SundayCellColorKey { get; set; } = "Rose";

    public string SaturdayCellColorKey { get; set; } = "Blue";

    public string? MonitorDeviceName { get; set; }

    public int? MonitorOffsetX { get; set; }

    public int? MonitorOffsetY { get; set; }

    public int? WindowWidthPx { get; set; }

    public int? WindowHeightPx { get; set; }

    public uint MonitorDpi { get; set; } = 96;

    [JsonIgnore]
    public bool IsUsingTemporaryMonitorFallback { get; set; }

    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    public double WindowWidth { get; set; } = 840;

    public double WindowHeight { get; set; } = 700;
}
