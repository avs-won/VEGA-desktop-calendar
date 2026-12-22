using System.IO;
using System.Text.Json;
using HaruCalendar.Models;

namespace HaruCalendar.Services;

internal sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _settingsPath;
    private string? _lastSavedJson;

    public SettingsService(string? dataDirectory = null)
    {
        _settingsPath = Path.Combine(dataDirectory ?? VegaPaths.DataDirectory, "settings.json");
    }

    private string PendingRestorePath => Path.Combine(
        Path.GetDirectoryName(_settingsPath)!,
        "settings.restore-pending.json");

    public AppSettings Load()
    {
        try
        {
            ApplyPendingRestore();
        }
        catch (JsonException)
        {
            // 현재 설정은 유지하고 손상된 복원 설정은 적용하지 않는다.
        }
        catch (IOException)
        {
            // 다음 실행에서 다시 적용할 수 있도록 보류 파일을 남긴다.
        }
        catch (UnauthorizedAccessException)
        {
            // 회사 PC 정책으로 교체가 제한되면 현재 설정으로 계속 실행한다.
        }

        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            _lastSavedJson = JsonSerializer.Serialize(settings, JsonOptions);
            return settings;
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public event Action<bool>? SaveCompleted;

    public bool Save(AppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            if (string.Equals(json, _lastSavedJson, StringComparison.Ordinal))
            {
                return true;
            }

            var directory = Path.GetDirectoryName(_settingsPath)!;
            Directory.CreateDirectory(directory);

            var temporaryPath = _settingsPath + ".tmp";
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _settingsPath, true);
            _lastSavedJson = json;
            SaveCompleted?.Invoke(true);
            return true;
        }
        catch (IOException)
        {
            SaveCompleted?.Invoke(false);
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            SaveCompleted?.Invoke(false);
            return false;
        }
    }

    private void ApplyPendingRestore()
    {
        if (!File.Exists(PendingRestorePath))
        {
            return;
        }

        var json = File.ReadAllText(PendingRestorePath);
        _ = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
            ?? throw new JsonException("복원 설정을 읽을 수 없습니다.");
        File.Move(PendingRestorePath, _settingsPath, true);
    }
}
