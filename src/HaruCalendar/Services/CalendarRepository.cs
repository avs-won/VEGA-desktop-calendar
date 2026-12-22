using System.Globalization;
using System.IO;
using HaruCalendar.Models;
using Microsoft.Data.Sqlite;

namespace HaruCalendar.Services;

internal sealed class CalendarRepository
{
    private readonly string _connectionString;

    public CalendarRepository(string? dataDirectory = null)
    {
        dataDirectory ??= VegaPaths.DataDirectory;

        Directory.CreateDirectory(dataDirectory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "data.db"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public void Initialize()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Events (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                Notes TEXT NULL,
                StartsAt TEXT NOT NULL,
                EndsAt TEXT NOT NULL,
                IsAllDay INTEGER NOT NULL,
                ColorKey TEXT NULL,
                IsCompleted INTEGER NOT NULL DEFAULT 0,
                IsDday INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL,
                DeletedAt TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Events_DateRange
            ON Events (StartsAt, EndsAt);

            CREATE TABLE IF NOT EXISTS DayStyles (
                Date TEXT PRIMARY KEY,
                ColorKey TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();

        EnsureDeletedAtColumn(connection);
        EnsureIsCompletedColumn(connection);
        EnsureIsDdayColumn(connection);

        using var indexCommand = connection.CreateCommand();
        indexCommand.CommandText = """
            CREATE INDEX IF NOT EXISTS IX_Events_DeletedAt ON Events (DeletedAt);
            CREATE INDEX IF NOT EXISTS IX_Events_UpcomingDday ON Events (StartsAt, Title)
            WHERE DeletedAt IS NULL AND IsDday = 1 AND IsCompleted = 0;
            """;
        indexCommand.ExecuteNonQuery();
    }

    public IReadOnlyList<CalendarEvent> GetForRange(DateTime rangeStart, DateTime rangeEnd)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Title, Notes, StartsAt, EndsAt, IsAllDay, ColorKey, IsCompleted, CreatedAt, UpdatedAt, DeletedAt, IsDday
            FROM Events
            WHERE DeletedAt IS NULL AND StartsAt < $rangeEnd AND EndsAt > $rangeStart
            ORDER BY StartsAt, Title;
            """;
        command.Parameters.AddWithValue("$rangeStart", ToDatabaseValue(rangeStart));
        command.Parameters.AddWithValue("$rangeEnd", ToDatabaseValue(rangeEnd));

        using var reader = command.ExecuteReader();
        var events = new List<CalendarEvent>();
        while (reader.Read())
        {
            events.Add(ReadEvent(reader));
        }

        return events;
    }

    public IReadOnlyList<CalendarEvent> GetUpcomingDdayEvents(DateTime today)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Title, Notes, StartsAt, EndsAt, IsAllDay, ColorKey, IsCompleted, CreatedAt, UpdatedAt, DeletedAt, IsDday
            FROM Events
            WHERE DeletedAt IS NULL AND IsDday = 1 AND IsCompleted = 0
              AND StartsAt >= $today
            ORDER BY StartsAt, Title;
            """;
        command.Parameters.AddWithValue("$today", ToDatabaseValue(today.Date));

        using var reader = command.ExecuteReader();
        var events = new List<CalendarEvent>();
        while (reader.Read())
        {
            events.Add(ReadEvent(reader));
        }

        return events;
    }

    public void Save(CalendarEvent calendarEvent)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Events (Id, Title, Notes, StartsAt, EndsAt, IsAllDay, ColorKey, IsCompleted, IsDday, CreatedAt, UpdatedAt)
            VALUES ($id, $title, $notes, $startsAt, $endsAt, $isAllDay, $colorKey, $isCompleted, $isDday, $createdAt, $updatedAt)
            ON CONFLICT(Id) DO UPDATE SET
                Title = excluded.Title,
                Notes = excluded.Notes,
                StartsAt = excluded.StartsAt,
                EndsAt = excluded.EndsAt,
                IsAllDay = excluded.IsAllDay,
                ColorKey = excluded.ColorKey,
                IsCompleted = excluded.IsCompleted,
                IsDday = excluded.IsDday,
                UpdatedAt = excluded.UpdatedAt;
            """;
        command.Parameters.AddWithValue("$id", calendarEvent.Id.ToString("D"));
        command.Parameters.AddWithValue("$title", calendarEvent.Title);
        command.Parameters.AddWithValue("$notes", (object?)calendarEvent.Notes ?? DBNull.Value);
        command.Parameters.AddWithValue("$startsAt", ToDatabaseValue(calendarEvent.StartsAt));
        command.Parameters.AddWithValue("$endsAt", ToDatabaseValue(calendarEvent.EndsAt));
        command.Parameters.AddWithValue("$isAllDay", calendarEvent.IsAllDay ? 1 : 0);
        command.Parameters.AddWithValue("$colorKey", (object?)calendarEvent.ColorKey ?? DBNull.Value);
        command.Parameters.AddWithValue("$isCompleted", calendarEvent.IsCompleted ? 1 : 0);
        command.Parameters.AddWithValue("$isDday", calendarEvent.IsDday ? 1 : 0);
        command.Parameters.AddWithValue("$createdAt", ToDatabaseValue(calendarEvent.CreatedAt));
        command.Parameters.AddWithValue("$updatedAt", ToDatabaseValue(calendarEvent.UpdatedAt));
        command.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Events
            SET DeletedAt = $deletedAt, UpdatedAt = $deletedAt
            WHERE Id = $id AND DeletedAt IS NULL;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$deletedAt", ToDatabaseValue(DateTime.UtcNow));
        command.ExecuteNonQuery();
    }

    public void Restore(Guid id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Events
            SET DeletedAt = NULL, UpdatedAt = $updatedAt
            WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$updatedAt", ToDatabaseValue(DateTime.UtcNow));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<CalendarEvent> GetDeletedSince(DateTime deletedAfterUtc)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Title, Notes, StartsAt, EndsAt, IsAllDay, ColorKey, IsCompleted, CreatedAt, UpdatedAt, DeletedAt, IsDday
            FROM Events
            WHERE DeletedAt IS NOT NULL AND DeletedAt >= $deletedAfter
            ORDER BY DeletedAt DESC;
            """;
        command.Parameters.AddWithValue("$deletedAfter", ToDatabaseValue(deletedAfterUtc));

        using var reader = command.ExecuteReader();
        var events = new List<CalendarEvent>();
        while (reader.Read())
        {
            events.Add(ReadEvent(reader));
        }

        return events;
    }

    public void PurgeDeletedBefore(DateTime deletedBeforeUtc)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Events WHERE DeletedAt IS NOT NULL AND DeletedAt < $deletedBefore;";
        command.Parameters.AddWithValue("$deletedBefore", ToDatabaseValue(deletedBeforeUtc));
        command.ExecuteNonQuery();
    }

    public IReadOnlyDictionary<DateTime, string> GetDayStylesForRange(DateTime rangeStart, DateTime rangeEnd)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Date, ColorKey
            FROM DayStyles
            WHERE Date >= $rangeStart AND Date < $rangeEnd;
            """;
        command.Parameters.AddWithValue("$rangeStart", rangeStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$rangeEnd", rangeEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        using var reader = command.ExecuteReader();
        var styles = new Dictionary<DateTime, string>();
        while (reader.Read())
        {
            styles[DateTime.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture)] = reader.GetString(1);
        }

        return styles;
    }

    public void SaveDayStyle(DateTime date, string? colorKey)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        if (string.IsNullOrWhiteSpace(colorKey) || string.Equals(colorKey, "None", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = "DELETE FROM DayStyles WHERE Date = $date;";
            command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        else
        {
            command.CommandText = """
                INSERT INTO DayStyles (Date, ColorKey, UpdatedAt)
                VALUES ($date, $colorKey, $updatedAt)
                ON CONFLICT(Date) DO UPDATE SET
                    ColorKey = excluded.ColorKey,
                    UpdatedAt = excluded.UpdatedAt;
                """;
            command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$colorKey", colorKey);
            command.Parameters.AddWithValue("$updatedAt", ToDatabaseValue(DateTime.UtcNow));
        }

        command.ExecuteNonQuery();
    }

    // Validate every row while the restored database is still in staging.
    public void ValidateRestoredData()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Title, Notes, StartsAt, EndsAt, IsAllDay, ColorKey, IsCompleted, CreatedAt, UpdatedAt, DeletedAt, IsDday FROM Events;";
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read()) _ = ReadEvent(reader);
        }
        command.CommandText = "SELECT Date, ColorKey, UpdatedAt FROM DayStyles;";
        using var styles = command.ExecuteReader();
        while (styles.Read())
        {
            _ = DateTime.ParseExact(styles.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            _ = styles.GetString(1);
            _ = FromDatabaseValue(styles.GetString(2));
        }
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static void EnsureDeletedAtColumn(SqliteConnection connection)
    {
        using var schemaCommand = connection.CreateCommand();
        schemaCommand.CommandText = "PRAGMA table_info(Events);";
        using var reader = schemaCommand.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), "DeletedAt", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        reader.Close();
        using var migrationCommand = connection.CreateCommand();
        migrationCommand.CommandText = "ALTER TABLE Events ADD COLUMN DeletedAt TEXT NULL;";
        migrationCommand.ExecuteNonQuery();
    }

    private static void EnsureIsCompletedColumn(SqliteConnection connection)
    {
        using var schemaCommand = connection.CreateCommand();
        schemaCommand.CommandText = "PRAGMA table_info(Events);";
        using var reader = schemaCommand.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), "IsCompleted", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        reader.Close();
        using var migrationCommand = connection.CreateCommand();
        migrationCommand.CommandText = "ALTER TABLE Events ADD COLUMN IsCompleted INTEGER NOT NULL DEFAULT 0;";
        migrationCommand.ExecuteNonQuery();
    }

    private static void EnsureIsDdayColumn(SqliteConnection connection)
    {
        using var schemaCommand = connection.CreateCommand();
        schemaCommand.CommandText = "PRAGMA table_info(Events);";
        using var reader = schemaCommand.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), "IsDday", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        reader.Close();
        using var migrationCommand = connection.CreateCommand();
        migrationCommand.CommandText = "ALTER TABLE Events ADD COLUMN IsDday INTEGER NOT NULL DEFAULT 0;";
        migrationCommand.ExecuteNonQuery();
    }

    private static CalendarEvent ReadEvent(SqliteDataReader reader) => new()
    {
        Id = Guid.Parse(reader.GetString(0)),
        Title = reader.GetString(1),
        Notes = reader.IsDBNull(2) ? null : reader.GetString(2),
        StartsAt = FromDatabaseValue(reader.GetString(3)),
        EndsAt = FromDatabaseValue(reader.GetString(4)),
        IsAllDay = reader.GetInt32(5) == 1,
        ColorKey = reader.IsDBNull(6) ? null : reader.GetString(6),
        IsCompleted = reader.GetInt32(7) == 1,
        CreatedAt = FromDatabaseValue(reader.GetString(8)),
        UpdatedAt = FromDatabaseValue(reader.GetString(9)),
        DeletedAt = reader.IsDBNull(10) ? null : FromDatabaseValue(reader.GetString(10)),
        IsDday = reader.GetInt32(11) == 1
    };

    private static string ToDatabaseValue(DateTime value) =>
        value.ToString("O", CultureInfo.InvariantCulture);

    private static DateTime FromDatabaseValue(string value) =>
        DateTime.ParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
