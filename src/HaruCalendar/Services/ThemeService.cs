using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;
using HaruCalendar.Models;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfPoint = System.Windows.Point;
using WpfSystemColors = System.Windows.SystemColors;

namespace HaruCalendar.Services;

internal static class ThemeService
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static void Apply(ResourceDictionary resources, string themeMode, string accentColorKey)
    {
        if (SystemParameters.HighContrast)
        {
            resources["AccentBrush"] = WpfSystemColors.HighlightBrush;
            resources["AccentSoftBrush"] = Brush(WpfColor.FromArgb(48, 0, 120, 215));
            resources["ForegroundBrush"] = WpfSystemColors.WindowTextBrush;
            resources["MutedTextBrush"] = WpfSystemColors.GrayTextBrush;
            resources["PanelBrush"] = WpfSystemColors.WindowBrush;
            resources["FieldBrush"] = WpfSystemColors.ControlBrush;
            resources["LineBrush"] = WpfSystemColors.ControlDarkBrush;
            resources["HoverBrush"] = WpfSystemColors.ControlLightBrush;
            resources["SecondaryBrush"] = WpfSystemColors.ControlBrush;
            resources["GlassBackgroundBrush"] = WpfSystemColors.WindowBrush;
            resources["CalendarSurfaceBrush"] = WpfSystemColors.WindowBrush;
            resources["CalendarCellBrush"] = WpfSystemColors.WindowBrush;
            resources["WeekHeaderBrush"] = WpfSystemColors.ControlBrush;
            return;
        }

        var accentOption = AccentPalette.Find(accentColorKey);
        var useDarkTheme = accentOption.Key == "Black" ||
                           (accentOption.Key != "White" &&
                            (themeMode == "Dark" || (themeMode == "System" && IsSystemDarkTheme())));
        var accent = accentOption.Key switch
        {
            "Black" => Color("#FFB9C1CE"),
            "White" => Color("#FF586476"),
            _ => Color(useDarkTheme ? accentOption.DarkColor : accentOption.LightColor)
        };
        ApplyAccent(resources, accent, useDarkTheme);
        if (useDarkTheme)
        {
            resources["ForegroundBrush"] = Brush("#FFF6F8FF");
            resources["MutedTextBrush"] = Brush("#B8B7C5DA");
            resources["PanelBrush"] = Brush("#FF0F1828");
            resources["FieldBrush"] = Brush("#FF17243A");
            resources["LineBrush"] = Brush("#465D79A3");
            resources["SecondaryBrush"] = Brush("#28FFFFFF");
            resources["GlassBackgroundBrush"] = Gradient(
                Tint(Color("#FF101827"), accent, accentOption.Key == "Black" ? 0.01 : 0.18),
                Tint(Color("#FF0B1422"), accent, accentOption.Key == "Black" ? 0.01 : 0.13),
                Tint(Color("#FF080B12"), accent, accentOption.Key == "Black" ? 0.01 : 0.09));
            resources["CalendarSurfaceBrush"] = Brush(accentOption.Key == "Black" ? "#18000000" : "#180A1423");
            resources["CalendarCellBrush"] = Brush(Tint(Color("#26101828"), accent, accentOption.Key == "Black" ? 0.01 : 0.15));
            resources["WeekHeaderBrush"] = Brush(Tint(Color("#34152031"), accent, accentOption.Key == "Black" ? 0.01 : 0.20));
        }
        else
        {
            resources["ForegroundBrush"] = Brush("#FF121826");
            resources["MutedTextBrush"] = Brush("#A04A5870");
            resources["PanelBrush"] = Brush("#FFF8FBFF");
            resources["FieldBrush"] = Brush("#FFF0F5FF");
            resources["LineBrush"] = Brush("#30496086");
            resources["SecondaryBrush"] = Brush("#1834425F");
            resources["GlassBackgroundBrush"] = Gradient(
                Tint(Color("#FFF7F9FC"), accent, accentOption.Key == "White" ? 0.01 : 0.14),
                Tint(Color("#FFF0F4FA"), accent, accentOption.Key == "White" ? 0.01 : 0.18),
                Tint(Color("#FFE7EDF6"), accent, accentOption.Key == "White" ? 0.01 : 0.21));
            resources["CalendarSurfaceBrush"] = Brush(accentOption.Key == "White" ? "#18FFFFFF" : "#18F6F9FD");
            resources["CalendarCellBrush"] = Brush(Tint(Color("#2AF8FAFD"), accent, accentOption.Key == "White" ? 0.01 : 0.12));
            resources["WeekHeaderBrush"] = Brush(Tint(Color("#38F4F7FB"), accent, accentOption.Key == "White" ? 0.01 : 0.16));
        }
    }

    private static void ApplyAccent(ResourceDictionary resources, WpfColor accent, bool useDarkTheme)
    {
        resources["AccentBrush"] = Brush(accent);
        resources["AccentSoftBrush"] = Brush(WpfColor.FromArgb(useDarkTheme ? (byte)0x34 : (byte)0x26, accent.R, accent.G, accent.B));
        resources["HoverBrush"] = Brush(WpfColor.FromArgb(useDarkTheme ? (byte)0x2A : (byte)0x1B, accent.R, accent.G, accent.B));
    }

    private static bool IsSystemDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, false);
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }

    private static SolidColorBrush Brush(string color) => Brush(Color(color));

    private static SolidColorBrush Brush(WpfColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static WpfColor Color(string color) =>
        (WpfColor)WpfColorConverter.ConvertFromString(color);

    private static LinearGradientBrush Gradient(WpfColor start, WpfColor middle, WpfColor end)
    {
        var brush = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
        brush.GradientStops.Add(new GradientStop(start, 0));
        brush.GradientStops.Add(new GradientStop(middle, 0.52));
        brush.GradientStops.Add(new GradientStop(end, 1));
        brush.Freeze();
        return brush;
    }

    private static WpfColor Tint(WpfColor background, WpfColor accent, double amount)
    {
        static byte Mix(byte from, byte to, double ratio) =>
            (byte)Math.Round(from + ((to - from) * ratio));

        return WpfColor.FromArgb(
            background.A,
            Mix(background.R, accent.R, amount),
            Mix(background.G, accent.G, amount),
            Mix(background.B, accent.B, amount));
    }
}
