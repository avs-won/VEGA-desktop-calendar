using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace HaruCalendar.Models;

internal sealed record ColorOption(
    string Key,
    string Label,
    Brush BackgroundBrush,
    Brush ForegroundBrush,
    Brush AccentBrush)
{
    public override string ToString() => Label;
}

internal static class VegaColorPalette
{
    public static IReadOnlyList<ColorOption> EventColors { get; } =
    [
        Create("None", "색상 없음", "#00000000", "#FFFFFFFF", "#00000000"),
        Create("Blue", "오션 블루", "#D92B6EF3", "#FFFFFFFF", "#FF73A7FF"),
        Create("Indigo", "인디고", "#D95B5CE2", "#FFFFFFFF", "#FFA5A6FF"),
        Create("Teal", "틸", "#D9087F8C", "#FFFFFFFF", "#FF6ED6DF"),
        Create("Green", "그린", "#D9228B5A", "#FFFFFFFF", "#FF82D9AA"),
        Create("Amber", "앰버", "#D9B87800", "#FFFFFFFF", "#FFFFC65A"),
        Create("Coral", "코랄", "#D9C94F45", "#FFFFFFFF", "#FFFF9188"),
        Create("Rose", "로즈", "#D9B83778", "#FFFFFFFF", "#FFFF8FC0"),
        Create("Slate", "슬레이트", "#D9475569", "#FFFFFFFF", "#FF9DAABD")
    ];

    public static IReadOnlyList<ColorOption> CellColors { get; } =
    [
        Create("None", "색상 없음", "#00000000", "#FFFFFFFF", "#00000000"),
        Create("Blue", "블루", "#5C2B6EF3", "#FFFFFFFF", "#FF4D8DFF"),
        Create("Indigo", "인디고", "#5C5B5CE2", "#FFFFFFFF", "#FF8183FF"),
        Create("Teal", "틸", "#5C087F8C", "#FFFFFFFF", "#FF27AAB7"),
        Create("Green", "그린", "#5C228B5A", "#FFFFFFFF", "#FF43AD77"),
        Create("Amber", "앰버", "#5CB87800", "#FFFFFFFF", "#FFE5A120"),
        Create("Coral", "코랄", "#5CC94F45", "#FFFFFFFF", "#FFEF7066"),
        Create("Rose", "로즈", "#5CB83778", "#FFFFFFFF", "#FFE45A98"),
        Create("Slate", "슬레이트", "#5C475569", "#FFFFFFFF", "#FF718096")
    ];

    private static IReadOnlyDictionary<string, Brush> AmbientCellBrushes { get; } =
        CellColors.ToDictionary(option => option.Key, option =>
        {
            var color = ((SolidColorBrush)option.BackgroundBrush).Color;
            if (color.A == 0)
            {
                return option.BackgroundBrush;
            }

            var brush = new SolidColorBrush(Color.FromArgb(0x38, color.R, color.G, color.B));
            brush.Freeze();
            return (Brush)brush;
        }, StringComparer.OrdinalIgnoreCase);

    public static ColorOption Event(string? key) =>
        EventColors.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
        ?? EventColors[0];

    public static ColorOption Cell(string? key) =>
        CellColors.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
        ?? CellColors[0];

    public static Brush AmbientCellBackground(string? key) => AmbientCellBrushes[Cell(key).Key];

    private static ColorOption Create(string key, string label, string background, string foreground, string accent) =>
        new(key, label, CreateBrush(background), CreateBrush(foreground), CreateBrush(accent));

    private static Brush CreateBrush(string value)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        brush.Freeze();
        return brush;
    }
}
