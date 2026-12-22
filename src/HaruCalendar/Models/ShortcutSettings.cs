using System.Windows.Input;

namespace HaruCalendar.Models;

internal sealed record ShortcutSettings
{
    public string NewEvent { get; init; } = "Ctrl+N";
    public string Today { get; init; } = "Ctrl+T";
    public string Settings { get; init; } = "Ctrl+,";
    public string Activate { get; init; } = "Ctrl+Alt+V";

    public bool TryParse(out KeyGesture[] gestures, out string message)
    {
        var parsed = new List<KeyGesture>();
        foreach (var (label, value) in new[] { ("새 일정", NewEvent), ("오늘", Today), ("설정", Settings), ("조작 모드", Activate) })
        {
            var gesture = ParseGesture(value);
            if (gesture is null || parsed.Any(other => other.Key == gesture.Key && other.Modifiers == gesture.Modifiers))
            {
                gestures = [];
                message = gesture is null ? $"{label} 단축키의 입력 형식을 확인해 주세요." : $"{label} 단축키가 다른 동작과 겹칩니다.";
                return false;
            }
            parsed.Add(gesture);
        }
        gestures = parsed.ToArray();
        message = "";
        return true;
    }

    private static KeyGesture? ParseGesture(string? value)
    {
        var parts = value?.ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries);
        if (parts is null || parts.Length < 2) return null;
        var modifiers = ModifierKeys.None;
        foreach (var part in parts[..^1])
        {
            var flag = part switch
            {
                "CTRL" or "CONTROL" => ModifierKeys.Control,
                "ALT" => ModifierKeys.Alt,
                "SHIFT" => ModifierKeys.Shift,
                _ => ModifierKeys.None
            };
            if (flag == ModifierKeys.None || modifiers.HasFlag(flag)) return null;
            modifiers |= flag;
        }
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0 || parts[^1].Length != 1) return null;
        var character = parts[^1][0];
        var key = character switch
        {
            >= 'A' and <= 'Z' => Key.A + (character - 'A'),
            >= '0' and <= '9' => Key.D0 + (character - '0'),
            ',' => Key.OemComma,
            '.' => Key.OemPeriod,
            _ => Key.None
        };
        if (key == Key.None) return null;
        var display = (modifiers.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") +
                      (modifiers.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") +
                      (modifiers.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + character;
        return new KeyGesture(key, modifiers, display);
    }
}
