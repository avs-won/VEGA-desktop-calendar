using HaruCalendar.Models;
using HaruCalendar.Services;

var testRoot = Path.Combine(Path.GetTempPath(), "VEGA-smoke-tests", Guid.NewGuid().ToString("N"));
var dataDirectory = Path.Combine(testRoot, "data");
var manualDirectory = Path.Combine(testRoot, "manual");
var automaticDirectory = Path.Combine(testRoot, "automatic");
Directory.CreateDirectory(dataDirectory);

try
{
    VerifyAutomaticBackupScheduling();
    Assert(WindowPlacementService.FitToWorkArea(1600, 680, 192, 1280) == 1280 &&
           WindowPlacementService.FitToWorkArea(500, 680, 96, 1920) == 680,
        "작은 작업 영역 또는 고배율 화면에서 창 크기 복원에 실패했습니다.");
    Assert(WindowModeService.IsDesktopHostClassName("Progman"), "Progman 데스크톱 창을 인식하지 못했습니다.");
    Assert(WindowModeService.IsDesktopHostClassName("WorkerW"), "WorkerW 데스크톱 창을 인식하지 못했습니다.");
    Assert(!WindowModeService.IsDesktopHostClassName("Chrome_WidgetWin_1"), "일반 프로그램 창을 데스크톱으로 잘못 인식했습니다.");
    Assert(WindowPlacementService.ShouldCapturePlacement(null, ["DISPLAY1"]), "최초 모니터 배치를 저장하지 못합니다.");
    Assert(WindowPlacementService.ShouldCapturePlacement("DISPLAY2", ["DISPLAY1", "DISPLAY2"]), "연결된 선호 모니터 배치를 저장하지 못합니다.");
    Assert(!WindowPlacementService.ShouldCapturePlacement("DISPLAY2", ["DISPLAY1"]), "분리된 선호 모니터 배치를 임시 모니터 값으로 덮어씁니다.");

    Assert(VegaColorPalette.EventColors[0].Key == "None" && VegaColorPalette.Event(null).Key == "None",
        "새 일정의 기본 색상이 색상 없음이 아닙니다.");
    var noColor = VegaColorPalette.Event("None");
    Assert(noColor.BackgroundBrush.Opacity == 1 &&
           noColor.BackgroundBrush is System.Windows.Media.SolidColorBrush { Color.A: 0 },
        "일정 색상 없음 옵션이 투명하지 않습니다.");
    Assert(!new CalendarEvent
    {
        Id = Guid.NewGuid(),
        Title = "색상 없는 일정",
        StartsAt = DateTime.Today,
        EndsAt = DateTime.Today.AddDays(1),
        IsAllDay = true,
        ColorKey = "None",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    }.HasColor, "색상 없는 일정이 컬러 일정으로 처리됩니다.");
    Assert(!new CalendarEvent
    {
        Id = Guid.NewGuid(),
        Title = "색상 정보가 없는 기존 일정",
        StartsAt = DateTime.Today,
        EndsAt = DateTime.Today.AddDays(1),
        IsAllDay = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    }.HasColor, "색상 정보가 없는 기존 일정에 컬러 표시가 남습니다.");
    var explicitCellAlpha = ((System.Windows.Media.SolidColorBrush)VegaColorPalette.Cell("Rose").BackgroundBrush).Color.A;
    var ambientCellAlpha = ((System.Windows.Media.SolidColorBrush)VegaColorPalette.AmbientCellBackground("Rose")).Color.A;
    Assert(explicitCellAlpha is >= 0x4A and <= 0x70 && ambientCellAlpha < explicitCellAlpha,
        "직접 지정한 날짜와 기본 주말 색상의 농도 차이가 올바르지 않습니다.");
    var sunday = new CalendarDay(new DateTime(2026, 9, 13), true);
    sunday.SetAppearance(null, null, null, "Rose", "Blue");
    Assert(!sunday.HasExplicitCellColor &&
           ((System.Windows.Media.SolidColorBrush)sunday.CellBackgroundBrush).Color.A == ambientCellAlpha,
        "기본 주말 색상이 은은하게 표시되지 않습니다.");
    sunday.SetAppearance(null, null, "Rose", "Rose", "Blue");
    Assert(sunday.HasExplicitCellColor &&
           ((System.Windows.Media.SolidColorBrush)sunday.CellBackgroundBrush).Color.A == explicitCellAlpha,
        "직접 지정한 날짜 색상이 구분되지 않습니다.");
    var stableEvent = new CalendarEvent
    {
        Id = Guid.NewGuid(), Title = "화면 갱신 검사", StartsAt = sunday.Date,
        EndsAt = sunday.Date.AddDays(1), IsAllDay = true,
        CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
    };
    sunday.SetEvents([stableEvent]);
    var stableRows = sunday.VisibleEvents;
    sunday.SetEvents([stableEvent with { }]);
    Assert(ReferenceEquals(stableRows, sunday.VisibleEvents), "내용이 같은 일정의 화면 행을 다시 만들었습니다.");
    sunday.SetEvents([stableEvent with { Title = "변경된 제목", IsCompleted = true }]);
    Assert(sunday.VisibleEvents[0].Title == "변경된 제목" && sunday.VisibleEvents[0].IsCompleted,
        "일정 제목·완료 변경이 화면에 반영되지 않았습니다.");

    CreateLegacyDatabase(Path.Combine(dataDirectory, "data.db"));
    var repository = new CalendarRepository(dataDirectory);
    repository.Initialize();

    var colorOnlyDate = new DateTime(2026, 9, 12);
    repository.SaveDayStyle(colorOnlyDate, "Teal");
    Assert(repository.GetDayStylesForRange(colorOnlyDate, colorOnlyDate.AddDays(1))[colorOnlyDate] == "Teal" &&
           repository.GetForRange(colorOnlyDate, colorOnlyDate.AddDays(1)).Count == 0,
        "일정이 없는 날짜의 셀 색상을 독립적으로 저장하지 못합니다.");

    var eventId = Guid.NewGuid();
    var calendarEvent = new CalendarEvent
    {
        Id = eventId,
        Title = "백업 원본 일정",
        StartsAt = new DateTime(2026, 9, 28),
        EndsAt = new DateTime(2026, 9, 29),
        IsAllDay = true,
        ColorKey = "Blue",
        IsDday = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };
    repository.Save(calendarEvent);
    repository.Save(new CalendarEvent
    {
        Id = eventId,
        Title = calendarEvent.Title,
        StartsAt = calendarEvent.StartsAt,
        EndsAt = calendarEvent.EndsAt,
        IsAllDay = true,
        ColorKey = calendarEvent.ColorKey,
        IsCompleted = true,
        IsDday = true,
        CreatedAt = calendarEvent.CreatedAt,
        UpdatedAt = DateTime.UtcNow
    });
    var completed = repository.GetForRange(new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)).Single();
    Assert(completed.IsCompleted, "일정 완료 여부가 저장되지 않았습니다.");
    Assert(completed.IsDday && repository.GetUpcomingDdayEvents(new DateTime(2026, 9, 28)).Count == 0,
        "완료한 D-DAY 일정이 표시 대상에 남아 있습니다.");
    repository.Save(calendarEvent);
    Assert(repository.GetUpcomingDdayEvents(new DateTime(2026, 9, 28)).Single().Id == eventId &&
           repository.GetUpcomingDdayEvents(new DateTime(2026, 9, 29)).Count == 0,
        "당일 D-DAY가 표시되지 않거나 지난 뒤에도 남아 있습니다.");
    File.WriteAllText(Path.Combine(dataDirectory, "settings.json"), "{\"ThemeMode\":\"Dark\"}");

    var backupService = new BackupService(dataDirectory, manualDirectory, automaticDirectory);
    var manualBackup = backupService.CreateBackup();
    Assert(File.Exists(manualBackup), "수동 ZIP 백업이 생성되지 않았습니다.");
    VerifyRejectedBackups(testRoot, backupService, repository, eventId);
    var sameDay1 = backupService.CreateAutomaticBackup(14, new DateTime(2026, 9, 1, 1, 0, 0));
    var sameDay2 = backupService.CreateAutomaticBackup(14, new DateTime(2026, 9, 1, 2, 0, 0));
    Assert(sameDay1 != sameDay2 && File.Exists(sameDay1) && File.Exists(sameDay2), "같은 날의 자동 백업이 덮어써졌습니다.");
    Assert(backupService.GetLatestAutomaticBackupTime().HasValue, "최근 자동 백업 시간을 찾지 못했습니다.");
    var blockedPath = Path.Combine(testRoot, "not-a-directory");
    File.WriteAllText(blockedPath, "x");
    var settingsService = new SettingsService(blockedPath);
    bool? saveStatus = null;
    settingsService.SaveCompleted += success => saveStatus = success;
    Assert(!settingsService.Save(new AppSettings()) && saveStatus == false, "설정 저장 실패가 보고되지 않았습니다.");
    var settingsDirectory = Path.Combine(testRoot, "settings-test");
    var persistedSettings = new SettingsService(settingsDirectory);
    Assert(persistedSettings.Save(new AppSettings { AutomaticBackupHours = 2 }) &&
           new SettingsService(settingsDirectory).Load().AutomaticBackupHours == 2,
        "자동 백업 주기가 재시작 후 유지되지 않았습니다.");
    File.WriteAllText(Path.Combine(settingsDirectory, "settings.json"), "{}");
    Assert(new SettingsService(settingsDirectory).Load().AutomaticBackupHours == 24,
        "이전 설정에 자동 백업 기본 주기가 적용되지 않았습니다.");

    repository.Delete(eventId);
    Assert(repository.GetForRange(new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)).Count == 0,
        "삭제한 일정이 활성 목록에 남아 있습니다.");
    Assert(repository.GetDeletedSince(DateTime.UtcNow.AddMinutes(-1)).Count == 1,
        "삭제한 일정이 최근 삭제 목록에 없습니다.");
    Assert(repository.GetUpcomingDdayEvents(new DateTime(2026, 9, 28)).Count == 0,
        "삭제한 D-DAY 일정이 표시 대상에 남아 있습니다.");

    repository.Restore(eventId);
    Assert(repository.GetForRange(new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)).Count == 1,
        "삭제 취소로 일정이 복구되지 않았습니다.");

    for (var day = 1; day <= 16; day++)
    {
        backupService.CreateAutomaticBackup(14, new DateTime(2026, 9, day));
    }

    Assert(Directory.GetFiles(automaticDirectory, "VEGA-auto-*.zip").Length == 14,
        "자동 백업이 최근 14개로 순환되지 않았습니다.");

    repository.Save(new CalendarEvent
    {
        Id = eventId,
        Title = "복원 전 변경 일정",
        StartsAt = calendarEvent.StartsAt,
        EndsAt = calendarEvent.EndsAt,
        IsAllDay = true,
        ColorKey = "Rose",
        CreatedAt = calendarEvent.CreatedAt,
        UpdatedAt = DateTime.UtcNow
    });

    var result = backupService.RestoreBackup(manualBackup);
    repository.Initialize();
    var restored = repository.GetForRange(new DateTime(2026, 9, 1), new DateTime(2026, 10, 1));
    Assert(result.DataRestored && result.SettingsRestored, "ZIP 복원 결과가 올바르지 않습니다.");
    Assert(restored.Count == 1 && restored[0].Title == "백업 원본 일정", "백업의 일정이 복원되지 않았습니다.");
    Assert(restored[0].IsDday, "ZIP 백업에서 D-DAY 설정이 복원되지 않았습니다.");
    Assert(File.Exists(Path.Combine(dataDirectory, "settings.restore-pending.json")),
        "복원 설정이 다음 실행용으로 보관되지 않았습니다.");
    Assert(File.Exists(result.SafetyBackupPath), "복원 직전 안전 백업이 생성되지 않았습니다.");

    repository.Delete(eventId);
    repository.PurgeDeletedBefore(DateTime.UtcNow.AddMinutes(1));
    Assert(repository.GetDeletedSince(DateTime.UtcNow.AddDays(-30)).Count == 0,
        "보관 기한이 지난 삭제 항목이 정리되지 않았습니다.");

    var today = new DateTime(2026, 11, 28);
    foreach (var (title, date, isDday, isCompleted) in new[]
    {
        ("내일", today.AddDays(1), true, false),
        ("오늘", today, true, false),
        ("다음 주", today.AddDays(7), true, false),
        ("지난 일정", today.AddDays(-1), true, false),
        ("일반 일정", today.AddDays(2), false, false),
        ("완료 일정", today.AddDays(3), true, true)
    })
    {
        repository.Save(new CalendarEvent
        {
            Id = Guid.NewGuid(),
            Title = title,
            StartsAt = date,
            EndsAt = date.AddDays(1),
            IsAllDay = true,
            IsDday = isDday,
            IsCompleted = isCompleted,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
    }

    var upcoming = repository.GetUpcomingDdayEvents(today);
    Assert(upcoming.Select(item => item.Title).SequenceEqual(["오늘", "내일", "다음 주"]),
        "다가오는 D-DAY 정렬 또는 숨김 조건이 올바르지 않습니다.");
    Assert(new DdayItem(upcoming[0], 0).CountdownLabel == "D-DAY" &&
           new DdayItem(upcoming[1], 1).CountdownLabel == "D-1",
        "D-DAY 카운트다운 레이블이 올바르지 않습니다.");

    Console.WriteLine("VEGA D-DAY, backup, restore, rotation, and delete recovery smoke tests passed.");
}
finally
{
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    if (Directory.Exists(testRoot))
    {
        Directory.Delete(testRoot, true);
    }
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void VerifyAutomaticBackupScheduling()
{
    var now = DateTimeOffset.UtcNow;
    Assert(AutomaticBackupScheduler.GetDelay(TimeSpan.FromHours(2), now.AddHours(-1), now) == TimeSpan.FromHours(1),
        "백업 주기의 남은 시간이 올바르지 않습니다.");
    Assert(AutomaticBackupScheduler.GetDelay(TimeSpan.FromDays(7), now.AddDays(-8), now) <= TimeSpan.FromMilliseconds(1),
        "앱이 꺼져 있는 동안 지난 백업이 즉시 실행되지 않습니다.");

    var attempts = 0;
    var frame = new System.Windows.Threading.DispatcherFrame();
    using var scheduler = new AutomaticBackupScheduler(() =>
    {
        attempts++;
        if (attempts == 2) frame.Continue = false;
        return attempts >= 2;
    }, TimeSpan.FromMilliseconds(30));
    scheduler.Configure(TimeSpan.FromHours(1), now.AddHours(-2));
    scheduler.Configure(null, null);
    var disabledFrame = new System.Windows.Threading.DispatcherFrame();
    var disabledTimeout = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
    disabledTimeout.Tick += (_, _) => disabledFrame.Continue = false;
    disabledTimeout.Start();
    System.Windows.Threading.Dispatcher.PushFrame(disabledFrame);
    disabledTimeout.Stop();
    Assert(attempts == 0, "사용 안 함에서 대기 중인 자동 백업이 실행되었습니다.");
    scheduler.Configure(TimeSpan.FromHours(1), now.AddHours(-2));
    var timeout = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    timeout.Tick += (_, _) => frame.Continue = false;
    timeout.Start();
    System.Windows.Threading.Dispatcher.PushFrame(frame);
    timeout.Stop();
    Assert(attempts == 2, "기한이 지난 자동 백업 또는 실패 후 재시도가 동작하지 않습니다.");
    scheduler.Configure(null, null);
}

static void VerifyRejectedBackups(string root, BackupService service, CalendarRepository repository, Guid originalId)
{
    var stage = Path.Combine(root, "invalid-stage");
    Directory.CreateDirectory(stage);
    var database = Path.Combine(stage, "data.db");
    using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={database};Pooling=False"))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Events (Id TEXT PRIMARY KEY);";
        command.ExecuteNonQuery();
    }
    var manifest = Path.Combine(stage, "manifest.json");
    File.WriteAllText(manifest, "{\"Product\":\"VEGA\",\"FormatVersion\":1}");
    var archive = Path.Combine(root, "bad-schema.zip");
    System.IO.Compression.ZipFile.CreateFromDirectory(stage, archive);
    try { service.RestoreBackup(archive); throw new Exception("불완전한 DB를 복원했습니다."); }
    catch (InvalidDataException) { }
    Assert(repository.GetForRange(new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)).Single().Id == originalId,
        "잘못된 백업으로 기존 DB가 변경되었습니다.");
    File.WriteAllText(manifest, "{\"Product\":\"VEGA\",\"FormatVersion\":\"wrong\"}");
    var malformed = Path.Combine(root, "bad-manifest.zip");
    System.IO.Compression.ZipFile.CreateFromDirectory(stage, malformed);
    try { service.RestoreBackup(malformed); throw new Exception("잘못된 백업 정보를 허용했습니다."); }
    catch (InvalidDataException) { }

    var invalidRowStage = Path.Combine(root, "invalid-row-stage");
    var invalidRepository = new CalendarRepository(invalidRowStage);
    invalidRepository.Initialize();
    using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(invalidRowStage, "data.db")};Pooling=False"))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Events (Id,Title,StartsAt,EndsAt,IsAllDay,CreatedAt,UpdatedAt) VALUES ('invalid','x','invalid','invalid',1,'invalid','invalid');";
        command.ExecuteNonQuery();
    }
    File.WriteAllText(Path.Combine(invalidRowStage, "manifest.json"), "{\"Product\":\"VEGA\",\"FormatVersion\":1}");
    var invalidRowArchive = Path.Combine(root, "bad-row.zip");
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    System.IO.Compression.ZipFile.CreateFromDirectory(invalidRowStage, invalidRowArchive);
    try { service.RestoreBackup(invalidRowArchive); throw new Exception("잘못된 일정 데이터가 복원되었습니다."); }
    catch (InvalidDataException) { }
    Assert(repository.GetForRange(new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)).Single().Id == originalId,
        "잘못된 일정 데이터로 기존 DB가 변경되었습니다.");

    var legacyStage = Path.Combine(root, "legacy-stage");
    Directory.CreateDirectory(legacyStage);
    CreateLegacyDatabase(Path.Combine(legacyStage, "data.db"));
    File.WriteAllText(Path.Combine(legacyStage, "manifest.json"), "{\"Product\":\"VEGA\",\"FormatVersion\":1}");
    var legacyArchive = Path.Combine(root, "legacy.zip");
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    System.IO.Compression.ZipFile.CreateFromDirectory(legacyStage, legacyArchive);
    var legacyData = Path.Combine(root, "legacy-data");
    var legacyRepository = new CalendarRepository(legacyData);
    legacyRepository.Initialize();
    var legacyService = new BackupService(legacyData, Path.Combine(root, "legacy-manual"), Path.Combine(root, "legacy-auto"));
    Assert(legacyService.RestoreBackup(legacyArchive).DataRestored, "이전 버전 백업이 복원되지 않았습니다.");
    legacyRepository.Initialize();
    Assert(legacyRepository.GetForRange(DateTime.Today, DateTime.Today.AddDays(1)).Count == 0,
        "이전 버전 백업을 마이그레이션하지 못했습니다.");
}

static void CreateLegacyDatabase(string path)
{
    using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE Events (
            Id TEXT PRIMARY KEY,
            Title TEXT NOT NULL,
            Notes TEXT NULL,
            StartsAt TEXT NOT NULL,
            EndsAt TEXT NOT NULL,
            IsAllDay INTEGER NOT NULL,
            ColorKey TEXT NULL,
            CreatedAt TEXT NOT NULL,
            UpdatedAt TEXT NOT NULL
        );
        """;
    command.ExecuteNonQuery();
}
