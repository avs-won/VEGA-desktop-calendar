namespace HaruCalendar.Models;

internal sealed record BackupIntervalOption(int Hours, string Label)
{
    public override string ToString() => Label;
}
