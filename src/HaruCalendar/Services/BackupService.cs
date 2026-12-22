using System.IO;
using System.IO.Compression;
using System.Text.Json;
using HaruCalendar.Models;
using Microsoft.Data.Sqlite;

namespace HaruCalendar.Services;

internal sealed class BackupService
{
    private const int CurrentFormatVersion = 1;
    private static readonly string[] ArchiveFileNames = ["data.db", "settings.json", "manifest.json"];

    private readonly string _dataDirectory;
    private readonly string _manualBackupDirectory;
    private readonly string _automaticBackupDirectory;

    public BackupService(
        string? dataDirectory = null,
        string? manualBackupDirectory = null,
        string? automaticBackupDirectory = null)
    {
        _dataDirectory = dataDirectory ?? VegaPaths.DataDirectory;

        var documentsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documentsDirectory))
        {
            documentsDirectory = _dataDirectory;
        }

        _manualBackupDirectory = manualBackupDirectory ?? Path.Combine(documentsDirectory, "VEGA Backups");
        _automaticBackupDirectory = automaticBackupDirectory ?? Path.Combine(_dataDirectory, "Backups", "Automatic");
    }

    public string CreateBackup()
    {
        Directory.CreateDirectory(_manualBackupDirectory);
        var backupPath = Path.Combine(
            _manualBackupDirectory,
            $"VEGA-backup-{DateTime.Now:yyyyMMdd-HHmmss-fff}.zip");
        CreateArchive(backupPath, "manual");
        return backupPath;
    }

    public string CreateAutomaticBackup(int retentionCount = 14, DateTime? now = null)
    {
        if (retentionCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(retentionCount));
        }

        var timestamp = now ?? DateTime.Now;
        Directory.CreateDirectory(_automaticBackupDirectory);
        var backupPath = Path.Combine(_automaticBackupDirectory, $"VEGA-auto-{timestamp:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.zip");
        CreateArchive(backupPath, "automatic");
        PruneArchives(_automaticBackupDirectory, "VEGA-auto-*.zip", retentionCount);
        return backupPath;
    }

    public DateTimeOffset? GetLatestAutomaticBackupTime()
    {
        if (!Directory.Exists(_automaticBackupDirectory)) return null;
        var paths = Directory.GetFiles(_automaticBackupDirectory, "VEGA-auto-*.zip");
        return paths.Length == 0 ? null : paths.Max(path => new DateTimeOffset(File.GetLastWriteTimeUtc(path)));
    }

    public BackupRestoreResult RestoreBackup(string archivePath)
    {
        if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
        {
            throw new FileNotFoundException("복원할 VEGA 백업 파일을 찾을 수 없습니다.", archivePath);
        }

        var restoreDirectory = CreateTemporaryDirectory("restore");
        try
        {
            ExtractAndValidateArchive(archivePath, restoreDirectory);

            var databaseSource = Path.Combine(restoreDirectory, "data.db");
            var settingsSource = Path.Combine(restoreDirectory, "settings.json");
            var hasDatabase = File.Exists(databaseSource);
            var hasSettings = File.Exists(settingsSource);
            if (!hasDatabase)
            {
                throw new InvalidDataException("일정 데이터가 없는 VEGA 백업입니다.");
            }

            ValidateDatabase(databaseSource);
            try
            {
                var stagedRepository = new CalendarRepository(restoreDirectory);
                stagedRepository.Initialize();
                stagedRepository.ValidateRestoredData();
            }
            catch (Exception exception) when (exception is SqliteException or FormatException or InvalidOperationException or InvalidCastException or OverflowException or ArgumentException)
            {
                throw new InvalidDataException("백업의 일정 데이터 형식이 올바르지 않습니다.", exception);
            }
            finally { SqliteConnection.ClearAllPools(); }
            if (hasSettings)
            {
                ValidateJson(settingsSource);
            }

            var safetyBackupPath = CreateSafetyBackup();
            RestoreFiles(databaseSource, hasSettings ? settingsSource : null);
            return new BackupRestoreResult(true, hasSettings, safetyBackupPath);
        }
        finally
        {
            TryDeleteDirectory(restoreDirectory);
        }
    }

    private string CreateSafetyBackup()
    {
        var safetyDirectory = Path.Combine(_dataDirectory, "Backups", "BeforeRestore");
        Directory.CreateDirectory(safetyDirectory);
        var path = Path.Combine(safetyDirectory, $"VEGA-before-restore-{DateTime.Now:yyyyMMdd-HHmmss-fff}.zip");
        CreateArchive(path, "before-restore");
        PruneArchives(safetyDirectory, "VEGA-before-restore-*.zip", 3);
        return path;
    }

    private void CreateArchive(string destinationPath, string kind)
    {
        var stagingDirectory = CreateTemporaryDirectory("backup");
        var temporaryArchive = destinationPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            var databasePath = Path.Combine(_dataDirectory, "data.db");
            if (File.Exists(databasePath))
            {
                CreateDatabaseSnapshot(databasePath, Path.Combine(stagingDirectory, "data.db"));
            }

            CopyIfPresent(
                Path.Combine(_dataDirectory, "settings.json"),
                Path.Combine(stagingDirectory, "settings.json"));

            var manifest = new
            {
                Product = "VEGA - Visual Event & Guidance Assistant",
                FormatVersion = CurrentFormatVersion,
                Kind = kind,
                CreatedAt = DateTimeOffset.Now
            };
            File.WriteAllText(
                Path.Combine(stagingDirectory, "manifest.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            ZipFile.CreateFromDirectory(stagingDirectory, temporaryArchive, CompressionLevel.Fastest, false);
            File.Move(temporaryArchive, destinationPath, true);
        }
        finally
        {
            TryDeleteFile(temporaryArchive);
            TryDeleteDirectory(stagingDirectory);
        }
    }

    private static void ExtractAndValidateArchive(string archivePath, string destinationDirectory)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        var extractedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            if (!string.Equals(entry.FullName, entry.Name, StringComparison.Ordinal) ||
                !ArchiveFileNames.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) ||
                !extractedNames.Add(entry.Name))
            {
                throw new InvalidDataException("지원하지 않는 파일이 포함된 VEGA 백업입니다.");
            }

            entry.ExtractToFile(Path.Combine(destinationDirectory, entry.Name), true);
        }

        var manifestPath = Path.Combine(destinationDirectory, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            throw new InvalidDataException("VEGA 백업 정보가 없습니다.");
        }

        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("Product", out var productNode) || productNode.ValueKind != JsonValueKind.String ||
            !root.TryGetProperty("FormatVersion", out var versionNode) || versionNode.ValueKind != JsonValueKind.Number || !versionNode.TryGetInt32(out var version))
        {
            throw new InvalidDataException("VEGA 백업 정보가 올바르지 않습니다.");
        }
        var product = productNode.GetString();
        if (product is null || !product.StartsWith("VEGA", StringComparison.Ordinal) || version != CurrentFormatVersion)
        {
            throw new InvalidDataException("호환되지 않는 백업 형식입니다.");
        }
    }

    private static void ValidateDatabase(string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var integrityCommand = connection.CreateCommand();
        integrityCommand.CommandText = "PRAGMA quick_check;";
        if (!string.Equals(integrityCommand.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("백업의 일정 데이터가 손상되었습니다.");
        }

        using var schemaCommand = connection.CreateCommand();
        schemaCommand.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Events';";
        if (Convert.ToInt32(schemaCommand.ExecuteScalar()) != 1)
        {
            throw new InvalidDataException("VEGA 일정 데이터가 아닌 파일입니다.");
        }
    }

    private static void ValidateJson(string settingsPath)
    {
        var json = File.ReadAllText(settingsPath);
        _ = JsonSerializer.Deserialize<AppSettings>(json)
            ?? throw new InvalidDataException("백업의 설정 데이터가 손상되었습니다.");
    }

    private void RestoreFiles(string databaseSource, string? settingsSource)
    {
        SqliteConnection.ClearAllPools();
        Directory.CreateDirectory(_dataDirectory);
        var rollbackDirectory = CreateTemporaryDirectory("rollback");
        var databaseTarget = Path.Combine(_dataDirectory, "data.db");
        var settingsTarget = Path.Combine(_dataDirectory, "settings.restore-pending.json");
        var databaseExisted = File.Exists(databaseTarget);
        var settingsExisted = File.Exists(settingsTarget);

        try
        {
            CopyIfPresent(databaseTarget, Path.Combine(rollbackDirectory, "data.db"));
            CopyIfPresent(settingsTarget, Path.Combine(rollbackDirectory, "settings.restore-pending.json"));

            CopyAtomic(databaseSource, databaseTarget);
            if (settingsSource is not null)
            {
                CopyAtomic(settingsSource, settingsTarget);
            }
            else if (File.Exists(settingsTarget))
            {
                File.Delete(settingsTarget);
            }

            TryDeleteFile(databaseTarget + "-wal");
            TryDeleteFile(databaseTarget + "-shm");
        }
        catch
        {
            RestoreOriginal(Path.Combine(rollbackDirectory, "data.db"), databaseTarget, databaseExisted);
            RestoreOriginal(Path.Combine(rollbackDirectory, "settings.restore-pending.json"), settingsTarget, settingsExisted);
            throw;
        }
        finally
        {
            TryDeleteDirectory(rollbackDirectory);
        }
    }

    private static void RestoreOriginal(string rollbackPath, string targetPath, bool existed)
    {
        if (existed && File.Exists(rollbackPath))
        {
            CopyAtomic(rollbackPath, targetPath);
        }
        else if (!existed)
        {
            TryDeleteFile(targetPath);
        }
    }

    private static void CopyAtomic(string source, string destination)
    {
        var temporaryPath = destination + $".{Guid.NewGuid():N}.restore.tmp";
        try
        {
            File.Copy(source, temporaryPath, true);
            File.Move(temporaryPath, destination, true);
        }
        finally
        {
            TryDeleteFile(temporaryPath);
        }
    }

    private static void CreateDatabaseSnapshot(string sourcePath, string destinationPath)
    {
        var sourceConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
        var destinationConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        using var source = new SqliteConnection(sourceConnectionString);
        using var destination = new SqliteConnection(destinationConnectionString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static void PruneArchives(string directory, string pattern, int keepCount)
    {
        foreach (var path in Directory
                     .EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly)
                     .OrderByDescending(File.GetLastWriteTimeUtc)
                     .Skip(keepCount))
        {
            TryDeleteFile(path);
        }
    }

    private static string CreateTemporaryDirectory(string prefix)
    {
        var path = Path.Combine(Path.GetTempPath(), "VEGA", $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void CopyIfPresent(string source, string destination)
    {
        if (File.Exists(source))
        {
            File.Copy(source, destination, true);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

internal sealed record BackupRestoreResult(
    bool DataRestored,
    bool SettingsRestored,
    string SafetyBackupPath);
