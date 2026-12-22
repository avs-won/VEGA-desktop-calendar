using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HaruCalendar;

namespace VegaPerformance;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var reportPath = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        var testRoot = Path.Combine(Path.GetTempPath(), "VEGA-performance", Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("VEGA_TEST_DATA_DIRECTORY", testRoot);
        SeedDatabase(testRoot);

        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var startup = Stopwatch.StartNew();
        var window = new MainWindow { ShowActivated = false };
        var started = false;
        window.ContentRendered += async (_, _) =>
        {
            if (started) return;
            started = true;
            startup.Stop();
            window.Left = -10000;
            window.Top = -10000;
            window.Width = 1360;
            window.Height = 760;
            try
            {
                await Measure(window, testRoot, reportPath, startup.Elapsed.TotalMilliseconds);
                window.Close();
                application.Shutdown();
            }
            catch (Exception exception)
            {
                File.WriteAllText(reportPath, JsonSerializer.Serialize(new { Error = exception.ToString() }));
                application.Shutdown(1);
            }
        };
        window.Show();
        application.Run();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(testRoot, true);
    }

    private static async Task Measure(Window window, string dataDirectory, string reportPath, double startupMs)
    {
        await Task.Delay(2000);
        using var process = Process.GetCurrentProcess();
        var initial = Memory(process);
        File.WriteAllText(reportPath + ".ready", process.Id.ToString());
        var idleCpu = process.TotalProcessorTime.TotalMilliseconds;
        var idle = Stopwatch.StartNew();
        await Task.Delay(8000);
        idle.Stop();
        process.Refresh();
        var idleCpuMs = process.TotalProcessorTime.TotalMilliseconds - idleCpu;
        var viewModel = window.DataContext;
        var type = viewModel.GetType();
        var settings = Command(type, viewModel, "ToggleSettingsCommand");
        settings.Execute(null);
        await Task.Delay(250);
        foreach (var combo in VisualChildren<ComboBox>(window).Where(combo => combo.IsVisible && combo.Items.Count > 20))
        {
            combo.IsDropDownOpen = true;
            await Task.Delay(150);
            combo.IsDropDownOpen = false;
        }
        var settingsVisuals = VisualChildren<DependencyObject>(window).Count();
        settings.Execute(null);
        await Task.Delay(2000);
        var afterSettings = Memory(process);

        var openEditor = Command(type, viewModel, "OpenEventEditorCommand");
        var save = Command(type, viewModel, "SaveEventCommand");
        // 실제 사용처럼 편집기가 한 번 표시된 뒤 저장 비용을 측정한다.
        // 첫 사용까지 생성을 미루는 최적화가 저장 비용 측정을 왜곡하지 않도록 한다.
        openEditor.Execute(null);
        window.UpdateLayout();
        await Task.Delay(150);
        Command(type, viewModel, "CloseEventEditorCommand").Execute(null);
        var allocationsBefore = GC.GetTotalAllocatedBytes();
        process.Refresh();
        var burstCpuBefore = process.TotalProcessorTime.TotalMilliseconds;
        var burst = Stopwatch.StartNew();
        for (var index = 0; index < 20; index++)
        {
            openEditor.Execute(null);
            type.GetProperty("EventTitle")!.SetValue(viewModel, $"연속 저장 성능 검사 {index:00}");
            save.Execute(null);
        }
        burst.Stop();
        process.Refresh();
        var burstCpuMs = process.TotalProcessorTime.TotalMilliseconds - burstCpuBefore;
        var burstAllocated = GC.GetTotalAllocatedBytes() - allocationsBefore;
        // 지연된 자동 백업이 있다면 완료될 시간을 준다. 유휴 리소스 측정에는 포함하지 않는다.
        await Task.Delay(4000);
        var afterBurst = Memory(process);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            ProcessId = process.Id,
            LogicalProcessors = Environment.ProcessorCount,
            Window = "1360x760, 화면 밖 표시, 개인 데이터와 격리",
            SyntheticEvents = 1800,
            EditorPreparedBeforeBurst = true,
            StartupToContentRenderedMs = Math.Round(startupMs, 2),
            IdleCpuOneCorePercent = Math.Round(idleCpuMs / idle.Elapsed.TotalMilliseconds * 100, 4),
            IdleCpuNormalizedPercent = Math.Round(idleCpuMs / idle.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100, 4),
            Initial = initial,
            SettingsVisuals = settingsVisuals,
            AfterSettings = afterSettings,
            SaveBurst20 = new { ElapsedMs = Math.Round(burst.Elapsed.TotalMilliseconds, 2), CpuMs = burstCpuMs, AllocatedBytes = burstAllocated },
            AfterBurst = afterBurst,
            AutomaticBackupCount = Directory.Exists(Path.Combine(dataDirectory, "Backups", "Automatic"))
                ? Directory.GetFiles(Path.Combine(dataDirectory, "Backups", "Automatic"), "*.zip").Length : 0
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static object Memory(Process process)
    {
        process.Refresh();
        return new
        {
            TotalWorkingSetMB = Math.Round(process.WorkingSet64 / 1048576d, 2),
            PrivateCommitMB = Math.Round(process.PrivateMemorySize64 / 1048576d, 2),
            ManagedHeapMB = Math.Round(GC.GetTotalMemory(false) / 1048576d, 2),
            VisualElements = Application.Current.MainWindow is { } window ? VisualChildren<DependencyObject>(window).Count() : 0
        };
    }

    private static ICommand Command(Type type, object instance, string name) =>
        (ICommand)(type.GetProperty(name)?.GetValue(instance) ?? throw new InvalidOperationException(name));

    private static IEnumerable<T> VisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) yield return match;
            foreach (var descendant in VisualChildren<T>(child)) yield return descendant;
        }
    }

    private static void SeedDatabase(string directory)
    {
        Directory.CreateDirectory(directory);
        var assembly = typeof(MainWindow).Assembly;
        var repositoryType = assembly.GetType("HaruCalendar.Services.CalendarRepository")!;
        var eventType = assembly.GetType("HaruCalendar.Models.CalendarEvent")!;
        var repository = Activator.CreateInstance(repositoryType, [directory])!;
        repositoryType.GetMethod("Initialize")!.Invoke(repository, null);
        var save = repositoryType.GetMethod("Save")!;
        for (var index = 0; index < 1800; index++)
        {
            var date = DateTime.Today.AddDays(index / 6 - 150);
            var item = Activator.CreateInstance(eventType)!;
            eventType.GetProperty("Id")!.SetValue(item, Guid.NewGuid());
            eventType.GetProperty("Title")!.SetValue(item, $"성능 검사 일정 {index:0000}");
            eventType.GetProperty("StartsAt")!.SetValue(item, date);
            eventType.GetProperty("EndsAt")!.SetValue(item, date.AddDays(1));
            eventType.GetProperty("IsAllDay")!.SetValue(item, true);
            eventType.GetProperty("ColorKey")!.SetValue(item, "None");
            eventType.GetProperty("IsDday")!.SetValue(item, index % 100 == 0);
            eventType.GetProperty("CreatedAt")!.SetValue(item, DateTime.UtcNow);
            eventType.GetProperty("UpdatedAt")!.SetValue(item, DateTime.UtcNow);
            save.Invoke(repository, [item]);
        }
    }
}
