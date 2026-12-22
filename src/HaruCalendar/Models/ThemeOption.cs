namespace HaruCalendar.Models;

internal sealed record ThemeOption(string Key, string Label)
{
    public override string ToString() => Label;
}
