using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace HaruCalendar.Models;

internal sealed record AccentOption(
    string Key,
    string Label,
    string LightColor,
    string DarkColor,
    Brush PreviewBrush)
{
    public override string ToString() => Label;
}

internal static class AccentPalette
{
    public static IReadOnlyList<AccentOption> Options { get; } =
    [
        Create("White", "스노우 화이트", "#5A6475", "#F4F7FF"),
        Create("Black", "퓨어 블랙", "#20242C", "#090B10"),
        Create("Slate", "슬레이트", "#566274", "#8B98AC"),
        Create("Blue", "오션 블루", "#0381FE", "#3E91FF"),
        Create("Navy", "딥 네이비", "#244C9A", "#527CD1"),
        Create("Cyan", "시안", "#087DA4", "#39B6DD"),
        Create("Indigo", "인디고", "#5154D9", "#7D80FF"),
        Create("Violet", "바이올렛", "#7547D8", "#9E72F2"),
        Create("Teal", "틸", "#087F8C", "#2EA9B5"),
        Create("Mint", "민트", "#16896F", "#43C5A0"),
        Create("Green", "그린", "#228B5A", "#45AD78"),
        Create("Lime", "라임", "#668821", "#9FCB45"),
        Create("Amber", "앰버", "#B36D08", "#EDA92F"),
        Create("Orange", "오렌지", "#C15318", "#F07C3C"),
        Create("Red", "레드", "#BB3845", "#EF6470"),
        Create("Rose", "로즈", "#B83778", "#DD629A"),
        Create("Pink", "핑크", "#B43E9A", "#E06BC4"),
        Create("Brown", "브라운", "#80614A", "#B58B6A")
    ];

    public static AccentOption Find(string? key) =>
        Options.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
        ?? Options[0];

    private static AccentOption Create(string key, string label, string lightColor, string darkColor) =>
        new(key, label, lightColor, darkColor, CreateBrush(darkColor));

    private static Brush CreateBrush(string value)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        brush.Freeze();
        return brush;
    }
}
