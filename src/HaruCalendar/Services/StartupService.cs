using System.IO;
using Microsoft.Win32;

namespace HaruCalendar.Services;

internal sealed class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "VEGA";
    private const string LegacyValueName = "HaruCalendar";

    public bool IsEnabled()
    {
        if (VegaPaths.IsIsolated) return false;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (key.GetValue(ValueName) is string)
            {
                return true;
            }

            if (key.GetValue(LegacyValueName) is not string)
            {
                return false;
            }

            key.SetValue(ValueName, $"\"{GetExecutablePath()}\"");
            key.DeleteValue(LegacyValueName, false);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public bool TrySetEnabled(bool enabled)
    {
        if (VegaPaths.IsIsolated) return false;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (enabled)
            {
                key.SetValue(ValueName, $"\"{GetExecutablePath()}\"");
                key.DeleteValue(LegacyValueName, false);
            }
            else
            {
                key.DeleteValue(ValueName, false);
                key.DeleteValue(LegacyValueName, false);
            }

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static string GetExecutablePath() => Path.Combine(AppContext.BaseDirectory, "VEGA.exe");
}
