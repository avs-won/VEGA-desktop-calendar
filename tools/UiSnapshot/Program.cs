using System.IO;
using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HaruCalendar;
using HaruCalendar.Models;
using HaruCalendar.Services;

namespace UiSnapshot;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var outputDirectory = args.Length > 0 ? args[0] : Environment.CurrentDirectory;
        Directory.CreateDirectory(outputDirectory);
        var isolatedDataDirectory = Path.Combine(Path.GetTempPath(), "VEGA-ui-snapshot", Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("VEGA_TEST_DATA_DIRECTORY", isolatedDataDirectory);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                if (Directory.Exists(isolatedDataDirectory))
                {
                    Directory.Delete(isolatedDataDirectory, true);
                }
            }
            catch
            {
                // 격리된 스냅샷 데이터는 운영 데이터가 아니므로 정리 실패를 무시한다.
            }
        };

        var readmePreview = args.Length == 2 && args[1] == "--readme";
        if (readmePreview)
        {
            SeedReadmeCalendar(isolatedDataDirectory);
        }

        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new MainWindow
        {
            Width = 1360,
            Height = 760,
            ShowActivated = false
        };

        window.Show();
        window.Left = -10000;
        window.Top = -10000;
        window.Width = 1360;
        window.Height = 760;

        if (readmePreview)
        {
            Render(window, Path.Combine(outputDirectory, "calendar-preview.png"));
            window.Close();
            application.Shutdown();
            return;
        }

        if (FindVisualChild<HaruCalendar.Views.SettingsPanel>(window) is not null ||
            FindVisualChild<DatePicker>(window) is not null)
        {
            throw new InvalidOperationException("첫 화면에서 미사용 설정창·일정 편집기를 생성했습니다.");
        }
        VerifyCachedInputRegions(window);

        VerifyTodayNavigation(window.DataContext);
        var storageMessage = window.DataContext.GetType().GetProperty("StorageMessage")!;
        storageMessage.SetValue(window.DataContext, "일시적인 읽기 오류");
        ((ICommand)window.DataContext.GetType().GetProperty("NextMonthCommand")!.GetValue(window.DataContext)!).Execute(null);
        if (storageMessage.GetValue(window.DataContext) is not null)
            throw new InvalidOperationException("저장소 읽기 오류 후 재조회하지 못했습니다.");
        ((ICommand)window.DataContext.GetType().GetProperty("GoToTodayCommand")!.GetValue(window.DataContext)!).Execute(null);
        VerifyColorOnlyEditor(window.DataContext);
        AddDemoEvents(window.DataContext);
        window.DataContext.GetType().GetProperty("EditorDate")?.SetValue(window.DataContext, DateTime.Today);

        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v2.png"));

        var editorProperty = window.DataContext.GetType().GetProperty(
            "IsEditorOpen",
            BindingFlags.Instance | BindingFlags.Public);
        editorProperty?.SetValue(window.DataContext, true);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v7-light-no-color-editor.png"));
        editorProperty?.SetValue(window.DataContext, false);

        var themeService = typeof(MainWindow).Assembly.GetType("HaruCalendar.Services.ThemeService");
        var applyTheme = themeService?.GetMethod("Apply", BindingFlags.Static | BindingFlags.Public);
        applyTheme?.Invoke(null, [window.Resources, "Dark", "Blue"]);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v2-dark.png"));
        VerifyAndRenderAccentVariant(window, Path.Combine(outputDirectory, "VEGA-ui-v5-dark-rose-theme.png"));
        applyTheme?.Invoke(null, [window.Resources, "Dark", "Blue"]);

        editorProperty?.SetValue(window.DataContext, true);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v3-dark-editor.png"));
        window.Width = 720;
        window.Height = 500;
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v4-dark-editor-small.png"));
        window.Width = 1360;
        window.Height = 760;
        VerifyAndRenderDatePicker(window, Path.Combine(outputDirectory, "VEGA-ui-v3-dark-date-picker.png"));
        editorProperty?.SetValue(window.DataContext, false);

        VerifyAndRenderDday(window, Path.Combine(outputDirectory, "VEGA-ui-v8-dark-dday.png"),
            Path.Combine(outputDirectory, "VEGA-ui-v8-dark-dday-list.png"));

        var lockedField = window.DataContext.GetType().GetField(
            "_isLocked",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var notifyPlacement = window.DataContext.GetType().GetMethod(
            "NotifyPlacementModeChanged",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var originalLocked = lockedField?.GetValue(window.DataContext);
        lockedField?.SetValue(window.DataContext, false);
        notifyPlacement?.Invoke(window.DataContext, null);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v3-dark-move-mode.png"));
        lockedField?.SetValue(window.DataContext, true);
        notifyPlacement?.Invoke(window.DataContext, null);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v3-dark-locked-mode.png"));
        if (originalLocked is not null)
        {
            lockedField?.SetValue(window.DataContext, originalLocked);
            notifyPlacement?.Invoke(window.DataContext, null);
        }

        var settingsProperty = window.DataContext.GetType().GetProperty(
            "IsSettingsOpen",
            BindingFlags.Instance | BindingFlags.Public);
        settingsProperty?.SetValue(window.DataContext, true);
        VerifySettingsFontVirtualization(window);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v2-dark-settings.png"));
        SelectSettingsSection(window.DataContext, "Calendar");
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v6-dark-settings-calendar.png"));
        SelectSettingsSection(window.DataContext, "Data");
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-data-settings.png"));
        var interval = window.DataContext.GetType().GetProperty("AutomaticBackupHours")!;
        var intervalCombo = FindVisualChildren<ComboBox>(window).Single(combo => combo.IsVisible && combo.SelectedValuePath == "Hours");
        if (intervalCombo.SelectedItem?.ToString() != "1일")
            throw new InvalidOperationException("자동 백업 주기가 올바르게 표시되지 않습니다.");
        intervalCombo.SelectedValue = 2;
        if ((int)interval.GetValue(window.DataContext)! != 2 ||
            !File.ReadAllText(Path.Combine(isolatedDataDirectory, "settings.json")).Contains("\"AutomaticBackupHours\": 2"))
            throw new InvalidOperationException("자동 백업 주기를 선택하고 저장하지 못했습니다.");
        var storageReady = window.DataContext.GetType().GetField("_storageReady", BindingFlags.Instance | BindingFlags.NonPublic)!;
        storageReady.SetValue(window.DataContext, false);
        var writeBackup = window.DataContext.GetType().GetMethod("WriteAutomaticBackup", BindingFlags.Instance | BindingFlags.NonPublic)!;
        if (!(bool)writeBackup.Invoke(window.DataContext, null)! || !(bool)storageReady.GetValue(window.DataContext)!)
            throw new InvalidOperationException("자동 백업 재시도에서 저장소를 복구하지 못했습니다.");
        SelectSettingsSection(window.DataContext, "Appearance");
        var settingsScrollViewer = FindVisualChildren<ScrollViewer>(window)
            .FirstOrDefault(viewer => viewer.IsVisible && viewer.ScrollableHeight > 0);
        settingsScrollViewer?.ScrollToEnd();
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v4-dark-settings-fonts.png"));

        settingsProperty?.SetValue(window.DataContext, false);
        var monthPickerProperty = window.DataContext.GetType().GetProperty(
            "IsMonthPickerOpen",
            BindingFlags.Instance | BindingFlags.Public);
        monthPickerProperty?.SetValue(window.DataContext, true);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v6-dark-month-picker.png"));
        monthPickerProperty?.SetValue(window.DataContext, false);
        AddDemoDeletedEvents(window.DataContext);
        var trashProperty = window.DataContext.GetType().GetProperty(
            "IsTrashOpen",
            BindingFlags.Instance | BindingFlags.Public);
        trashProperty?.SetValue(window.DataContext, true);
        Render(window, Path.Combine(outputDirectory, "VEGA-ui-v2-dark-trash.png"));

        VerifyCustomShortcuts(window, isolatedDataDirectory);
        window.Close();
        var reopened = new MainWindow { ShowActivated = false };
        reopened.Show();
        if (reopened.InputBindings[0] is not KeyBinding { Key: Key.B } binding ||
            binding.Modifiers != (ModifierKeys.Control | ModifierKeys.Shift) ||
            reopened.ShortcutStatus.Length != 0)
            throw new InvalidOperationException("재실행 후 단축키가 복구되지 않았습니다.");
        reopened.Close();
        application.Shutdown();
    }

    private static void VerifyCustomShortcuts(MainWindow window, string directory)
    {
        var custom = new ShortcutSettings { NewEvent = "Ctrl+Shift+B", Activate = "Ctrl+Alt+Shift+9" };
        if (!window.ApplyShortcuts(custom, out var message)) throw new InvalidOperationException(message);
        if (window.InputBindings[0] is not KeyBinding { Key: Key.B } ||
            !Equals(new SettingsService(directory).Load().Shortcuts, custom))
            throw new InvalidOperationException("단축키 변경이 창 또는 설정에 반영되지 않았습니다.");
        if (window.ApplyShortcuts(custom with { Today = "shift+control+b" }, out _) ||
            window.ApplyShortcuts(custom with { Activate = "Shift+A" }, out _) ||
            window.Shortcuts != custom)
            throw new InvalidOperationException("잘못된 조합이 기존 단축키를 덮어썼습니다.");

        // A second HWND cannot take the first window's registered global shortcut.
        var second = new MainWindow { ShowActivated = false };
        second.Show();
        if (second.ApplyShortcuts(custom, out _))
            throw new InvalidOperationException("이미 등록된 전역 단축키의 충돌을 감지하지 못했습니다.");
        second.Close();
    }

    private static void SeedReadmeCalendar(string directory)
    {
        var repository = new CalendarRepository(directory);
        repository.Initialize();
        new SettingsService(directory).Save(new AppSettings { ThemeMode = "Light", BackgroundOpacity = 1 });
        var today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        var examples = new (DateTime Date, string Title, string Color)[]
        {
            (month.AddDays(2), "도서관 책 반납", "Teal"),
            (month.AddDays(5), "전시 보러 가기", "Rose"),
            (month.AddDays(9), "디자인 리뷰", "Blue"),
            (month.AddDays(9), "산책 모임", "Green"),
            (month.AddDays(15), "독서 모임", "Teal"),
            (month.AddDays(20), "주간 회고", "Blue"),
            (month.AddDays(26), "사진 정리", "Indigo"),
            (today.AddDays(2), "주말 여행", "Amber")
        };
        foreach (var (date, title, color) in examples)
        {
            repository.Save(new CalendarEvent
            {
                Id = Guid.NewGuid(), Title = title, ColorKey = color,
                StartsAt = date, EndsAt = date.AddDays(1), IsAllDay = true,
                IsDday = title == "주말 여행", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
            });
        }
    }

    private static void Render(Window window, string path)
    {
        var size = new Size(window.Width, window.Height);
        window.Measure(size);
        window.Arrange(new Rect(size));
        window.UpdateLayout();

        var bitmap = new RenderTargetBitmap(
            (int)window.Width,
            (int)window.Height,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(window);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void VerifyAndRenderDatePicker(Window window, string path)
    {
        var datePicker = FindVisualChild<DatePicker>(window)
            ?? throw new InvalidOperationException("일정 편집기의 날짜 선택기를 찾지 못했습니다.");
        datePicker.ApplyTemplate();
        datePicker.IsDropDownOpen = true;
        window.UpdateLayout();

        var popup = datePicker.Template.FindName("PART_Popup", datePicker) as System.Windows.Controls.Primitives.Popup
            ?? throw new InvalidOperationException("날짜 선택 팝업을 찾지 못했습니다.");
        var calendar = popup.Child as Calendar
            ?? (popup.Child is null ? null : FindVisualChild<Calendar>(popup.Child))
            ?? throw new InvalidOperationException("실제 날짜 선택 달력을 찾지 못했습니다.");
        if (!ReferenceEquals(calendar.Style, datePicker.CalendarStyle))
        {
            throw new InvalidOperationException("날짜 선택기에 VEGA 캘린더 스타일이 적용되지 않았습니다.");
        }
        var originalDate = datePicker.SelectedDate ?? DateTime.Today;
        calendar.Measure(new Size(320, 320));
        calendar.Arrange(new Rect(new Size(320, 320)));
        calendar.UpdateLayout();
        var bitmap = new RenderTargetBitmap(320, 320, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(calendar);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);

        var verificationDate = originalDate.AddDays(1);
        calendar.SelectedDate = verificationDate;
        if (datePicker.SelectedDate?.Date != verificationDate.Date)
        {
            throw new InvalidOperationException("날짜 선택 결과가 일정 편집기에 반영되지 않았습니다.");
        }

        datePicker.SelectedDate = originalDate;
        datePicker.IsDropDownOpen = false;
    }

    private static void VerifySettingsFontVirtualization(Window window)
    {
        var viewModel = window.DataContext;
        var type = viewModel.GetType();
        var settings = type.GetProperty("IsSettingsOpen")!;
        settings.SetValue(viewModel, false);
        window.UpdateLayout();
        if (FindVisualChild<HaruCalendar.Views.SettingsPanel>(window) is not null)
        {
            throw new InvalidOperationException("설정창을 닫은 후 컨트롤이 해제되지 않았습니다.");
        }

        (type.GetProperty("ToggleSettingsCommand")?.GetValue(viewModel) as ICommand)?.Execute(null);
        window.UpdateLayout();
        var fontCombo = FindVisualChildren<ComboBox>(window).FirstOrDefault(combo => combo.Items.Count > 20)
            ?? throw new InvalidOperationException("시스템 글꼴 선택 목록을 찾지 못했습니다.");
        var selection = fontCombo.SelectedItem;
        fontCombo.ApplyTemplate();
        fontCombo.IsDropDownOpen = true;
        window.UpdateLayout();
        var popup = fontCombo.Template.FindName("PART_Popup", fontCombo) as System.Windows.Controls.Primitives.Popup;
        if (popup?.Child is { } popupRoot)
        {
            popupRoot.Measure(new Size(Math.Max(fontCombo.ActualWidth, 240), 280));
            popupRoot.Arrange(new Rect(popupRoot.DesiredSize));
            popupRoot.UpdateLayout();
        }
        var realized = popup?.Child is { } child ? FindVisualChildren<ComboBoxItem>(child).Count() : 0;
        if (realized == 0 || realized >= fontCombo.Items.Count)
        {
            throw new InvalidOperationException($"글꼴 가상화 검사 실패: generated={realized}, total={fontCombo.Items.Count}, popup={popup?.IsOpen}");
        }
        fontCombo.IsDropDownOpen = false;
        if (!Equals(selection, fontCombo.SelectedItem))
        {
            throw new InvalidOperationException("글꼴 목록 가상화 후 선택값이 바뀌었습니다.");
        }
    }

    private static void VerifyCachedInputRegions(Window window)
    {
        var service = typeof(MainWindow).GetField("_windowModeService", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(window)!;
        var type = service.GetType();
        var rectField = type.GetField("_windowRect", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var topBarTest = type.GetMethod("IsInteractiveTopBarPoint", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var bodyTest = type.GetMethod("IsCalendarBodyPoint", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var originalLeft = window.Left;
        var originalWidth = window.Width;
        for (var index = 0; index < 2; index++)
        {
            var rect = rectField.GetValue(service)!;
            var left = (int)rect.GetType().GetField("Left")!.GetValue(rect)!;
            var top = (int)rect.GetType().GetField("Top")!.GetValue(rect)!;
            var pointType = bodyTest.GetParameters()[0].ParameterType;
            var point = Activator.CreateInstance(pointType)!;
            pointType.GetField("X")!.SetValue(point, left + 20);
            pointType.GetField("Y")!.SetValue(point, top + 100);
            if (topBarTest.Invoke(service, [left + 20, top + 10]) is not true ||
                topBarTest.Invoke(service, [left + 20, top + 100]) is not false ||
                bodyTest.Invoke(service, [point]) is not true)
            {
                throw new InvalidOperationException("캐시된 상단바·달력 본문 입력 영역이 잘못되었습니다.");
            }
            window.Left -= 100;
            window.Width -= 100;
            window.UpdateLayout();
            var movedRect = rectField.GetValue(service)!;
            if ((int)movedRect.GetType().GetField("Left")!.GetValue(movedRect)! == left)
            {
                throw new InvalidOperationException("창 이동 후 입력 영역 캐시가 갱신되지 않았습니다.");
            }
        }
        window.Left = originalLeft;
        window.Width = originalWidth;
    }

    private static void VerifyAndRenderDday(Window window, string headerPath, string listPath)
    {
        var viewModel = window.DataContext;
        var type = viewModel.GetType();
        var days = type.GetProperty("Days")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("D-DAY 검사에 필요한 날짜 목록이 없습니다.");
        var today = days.Cast<object>().First(item =>
            item.GetType().GetProperty("Date")?.GetValue(item) is DateTime date && date.Date == DateTime.Today);
        var openEditor = type.GetMethod("OpenEditorForDay")
            ?? throw new InvalidOperationException("일정 편집기를 열지 못했습니다.");
        var saveEvent = type.GetProperty("SaveEventCommand")?.GetValue(viewModel) as ICommand
            ?? throw new InvalidOperationException("일정 저장 명령이 없습니다.");
        foreach (var (title, offset) in new[] { ("VEGA 배포 점검", 0), ("중요한 일정", 5) })
        {
            openEditor.Invoke(viewModel, [today]);
            type.GetProperty("EditorDate")?.SetValue(viewModel, DateTime.Today.AddDays(offset));
            type.GetProperty("EventTitle")?.SetValue(viewModel, title);
            type.GetProperty("IsEventDday")?.SetValue(viewModel, true);
            saveEvent.Execute(null);
            if (type.GetProperty("IsEditorOpen")?.GetValue(viewModel) is not false)
            {
                throw new InvalidOperationException("D-DAY 일정 저장 후 편집기가 닫히지 않았습니다.");
            }
        }

        var upcoming = type.GetProperty("UpcomingDdays")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("다가오는 D-DAY 목록이 없습니다.");
        if (upcoming.Cast<object>().Count() != 2 ||
            type.GetProperty("AdditionalDdayLabel")?.GetValue(viewModel) as string != "+1")
        {
            throw new InvalidOperationException("상단바 D-DAY 집계가 올바르지 않습니다.");
        }

        var originalNearest = upcoming.Cast<object>().First();
        (type.GetProperty("NextMonthCommand")?.GetValue(viewModel) as ICommand)?.Execute(null);
        if (!ReferenceEquals(originalNearest, upcoming.Cast<object>().First()))
        {
            throw new InvalidOperationException("달 이동만으로 D-DAY 목록을 다시 만들었습니다.");
        }
        (type.GetProperty("GoToTodayCommand")?.GetValue(viewModel) as ICommand)?.Execute(null);
        var nearestEvent = originalNearest.GetType().GetProperty("Event")!.GetValue(originalNearest);
        var complete = type.GetProperty("ToggleEventCompletionCommand")?.GetValue(viewModel) as ICommand;
        complete?.Execute(nearestEvent);
        if (upcoming.Cast<object>().Count() != 1)
        {
            throw new InvalidOperationException("완료한 D-DAY가 캐시에서 갱신되지 않았습니다.");
        }
        var repository = type.GetField("_calendarRepository", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(viewModel)!;
        var todaysEvents = (IEnumerable)repository.GetType().GetMethod("GetForRange")!.Invoke(repository, [DateTime.Today, DateTime.Today.AddDays(1)])!;
        var completedEvent = todaysEvents.Cast<object>().Single(item =>
            item.GetType().GetProperty("Title")?.GetValue(item) as string == "VEGA 배포 점검");
        complete?.Execute(completedEvent);
        if (upcoming.Cast<object>().Count() != 2)
        {
            throw new InvalidOperationException("완료 해제 후 D-DAY가 다시 표시되지 않았습니다.");
        }

        Render(window, headerPath);
        var themeService = typeof(MainWindow).Assembly.GetType("HaruCalendar.Services.ThemeService");
        var applyTheme = themeService?.GetMethod("Apply", BindingFlags.Static | BindingFlags.Public)
            ?? throw new InvalidOperationException("테마 적용 함수를 찾지 못했습니다.");
        applyTheme.Invoke(null, [window.Resources, "Light", "White"]);
        Render(window, Path.Combine(Path.GetDirectoryName(headerPath)!, "VEGA-ui-v9-light-white-dday.png"));
        applyTheme.Invoke(null, [window.Resources, "Dark", "Blue"]);
        var toggleList = type.GetProperty("ToggleDdayListCommand")?.GetValue(viewModel) as ICommand
            ?? throw new InvalidOperationException("D-DAY 목록 명령이 없습니다.");
        toggleList.Execute(null);
        if (type.GetProperty("IsDdayListOpen")?.GetValue(viewModel) is not true)
        {
            throw new InvalidOperationException("D-DAY 목록이 열리지 않았습니다.");
        }
        Render(window, listPath);
        window.Width = 720;
        window.Height = 500;
        Render(window, Path.Combine(Path.GetDirectoryName(listPath)!, "VEGA-ui-v8-dark-dday-list-small.png"));
        window.Width = 1360;
        window.Height = 760;
        var openDdayEvent = type.GetProperty("OpenDdayEventCommand")?.GetValue(viewModel) as ICommand
            ?? throw new InvalidOperationException("D-DAY 일정 열기 명령이 없습니다.");
        openDdayEvent.Execute(upcoming.Cast<object>().First());
        if (type.GetProperty("IsEditorOpen")?.GetValue(viewModel) is not true ||
            type.GetProperty("IsEventDday")?.GetValue(viewModel) is not true ||
            type.GetProperty("EventTitle")?.GetValue(viewModel) as string != "VEGA 배포 점검")
        {
            throw new InvalidOperationException("D-DAY 목록에서 일정 편집기를 열지 못했습니다.");
        }
        (type.GetProperty("CloseEventEditorCommand")?.GetValue(viewModel) as ICommand)?.Execute(null);
    }

    private static T? FindVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                return match;
            }

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in FindVisualChildren<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static void VerifyTodayNavigation(object viewModel)
    {
        var viewModelType = viewModel.GetType();
        var isCurrentMonth = viewModelType.GetProperty("IsDisplayingCurrentMonth")
            ?? throw new InvalidOperationException("현재 달 표시 상태를 찾지 못했습니다.");
        var nextMonth = viewModelType.GetProperty("NextMonthCommand")?.GetValue(viewModel) as ICommand
            ?? throw new InvalidOperationException("다음 달 명령을 찾지 못했습니다.");
        var goToToday = viewModelType.GetProperty("GoToTodayCommand")?.GetValue(viewModel) as ICommand
            ?? throw new InvalidOperationException("오늘 이동 명령을 찾지 못했습니다.");

        if (isCurrentMonth.GetValue(viewModel) is not true)
        {
            throw new InvalidOperationException("시작 달에서 오늘 버튼 상태가 활성화되지 않았습니다.");
        }

        nextMonth.Execute(null);
        if (isCurrentMonth.GetValue(viewModel) is not false)
        {
            throw new InvalidOperationException("다른 달에서 오늘 버튼 상태가 비활성화되지 않았습니다.");
        }

        goToToday.Execute(null);
        if (isCurrentMonth.GetValue(viewModel) is not true)
        {
            throw new InvalidOperationException("오늘로 돌아온 뒤 오늘 버튼 상태가 복원되지 않았습니다.");
        }
    }

    private static void VerifyColorOnlyEditor(object viewModel)
    {
        var viewModelType = viewModel.GetType();
        var days = viewModelType.GetProperty("Days")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("달력 날짜를 찾지 못했습니다.");
        var day = days.Cast<object>().FirstOrDefault(item =>
            item.GetType().GetProperty("Date")?.GetValue(item) is DateTime date &&
            date.Year == DateTime.Today.Year && date.Month == DateTime.Today.Month && date.Day == 15)
            ?? throw new InvalidOperationException("색상 단독 저장을 검사할 날짜를 찾지 못했습니다.");
        viewModelType.GetMethod("OpenEditorForDay")?.Invoke(viewModel, [day]);

        var options = viewModelType.GetProperty("CellColorOptions")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("날짜 셀 색상 옵션을 찾지 못했습니다.");
        var green = options.Cast<object>().First(option =>
            string.Equals(option.GetType().GetProperty("Key")?.GetValue(option) as string, "Green", StringComparison.Ordinal));
        viewModelType.GetProperty("SelectedDayColor")?.SetValue(viewModel, green);
        var saveColor = viewModelType.GetProperty("SaveDayColorOnlyCommand")?.GetValue(viewModel) as ICommand
            ?? throw new InvalidOperationException("날짜 색상만 저장하는 명령을 찾지 못했습니다.");
        saveColor.Execute(null);

        if (viewModelType.GetProperty("IsEditorOpen")?.GetValue(viewModel) is not false)
        {
            throw new InvalidOperationException("날짜 색상만 저장한 뒤 편집 창이 닫히지 않았습니다.");
        }

        (viewModelType.GetProperty("GoToTodayCommand")?.GetValue(viewModel) as ICommand)?.Execute(null);
        var refreshedDays = viewModelType.GetProperty("Days")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("저장 후 달력 날짜를 찾지 못했습니다.");
        var refreshedDay = refreshedDays.Cast<object>().First(item =>
            item.GetType().GetProperty("Date")?.GetValue(item) is DateTime date && date.Date == DateTime.Today.AddDays(15 - DateTime.Today.Day).Date);
        var customColor = refreshedDay.GetType().GetProperty("CustomColorKey")?.GetValue(refreshedDay) as string;
        var events = refreshedDay.GetType().GetProperty("VisibleEvents")?.GetValue(refreshedDay) as IEnumerable;
        if (customColor != "Green" || events?.Cast<object>().Any() != false)
        {
            throw new InvalidOperationException("일정 없이 날짜 셀 색상이 유지되지 않았습니다.");
        }
    }

    private static void VerifyAndRenderAccentVariant(Window window, string path)
    {
        var viewModel = window.DataContext;
        var viewModelType = viewModel.GetType();
        var options = viewModelType.GetProperty("AccentOptions")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("강조색 옵션을 찾지 못했습니다.");
        var selectedAccent = viewModelType.GetProperty("SelectedAccent")
            ?? throw new InvalidOperationException("선택 강조색을 찾지 못했습니다.");
        var themes = viewModelType.GetProperty("ThemeOptions")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("화면 테마 옵션을 찾지 못했습니다.");
        var selectedTheme = viewModelType.GetProperty("SelectedTheme")
            ?? throw new InvalidOperationException("선택 화면 테마를 찾지 못했습니다.");
        var original = selectedAccent.GetValue(viewModel);
        var originalTheme = selectedTheme.GetValue(viewModel);
        var darkTheme = themes.Cast<object>().FirstOrDefault(option =>
            string.Equals(option.GetType().GetProperty("Key")?.GetValue(option) as string, "Dark", StringComparison.Ordinal));
        var rose = options.Cast<object>().FirstOrDefault(option =>
            string.Equals(option.GetType().GetProperty("Key")?.GetValue(option) as string, "Rose", StringComparison.Ordinal));
        if (rose is null || darkTheme is null)
        {
            throw new InvalidOperationException("다크 테마 또는 로즈 강조색 옵션을 찾지 못했습니다.");
        }

        selectedTheme.SetValue(viewModel, darkTheme);
        selectedAccent.SetValue(viewModel, rose);
        Render(window, path);
        selectedAccent.SetValue(viewModel, original);
        selectedTheme.SetValue(viewModel, originalTheme);

        var eventColors = viewModelType.GetProperty("EventColorOptions")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("일정 색상 옵션을 찾지 못했습니다.");
        var hasNoColor = eventColors.Cast<object>().Any(option =>
            string.Equals(option.GetType().GetProperty("Key")?.GetValue(option) as string, "None", StringComparison.Ordinal));
        if (!hasNoColor)
        {
            throw new InvalidOperationException("일정 색상 없음 옵션이 없습니다.");
        }
    }

    private static void AddDemoEvents(object viewModel)
    {
        if (viewModel.GetType().GetProperty("Days")?.GetValue(viewModel) is not IEnumerable days)
        {
            return;
        }

        var eventType = typeof(MainWindow).Assembly.GetType("HaruCalendar.Models.CalendarEvent");
        if (eventType is null)
        {
            return;
        }

        foreach (var day in days)
        {
            var date = (DateTime?)day?.GetType().GetProperty("Date")?.GetValue(day);
            if (date?.Day != 29 || date.Value.Month != DateTime.Today.Month)
            {
                continue;
            }

            var events = Array.CreateInstance(eventType, 3);
            events.SetValue(CreateEvent(eventType, date.Value, "디자인 리뷰", "Blue"), 0);
            events.SetValue(CreateEvent(eventType, date.Value, "프로젝트 일정 정리", "Teal"), 1);
            events.SetValue(CreateEvent(eventType, date.Value, "VEGA 배포 확인", "None", true), 2);
            day?.GetType().GetMethod("SetEvents")?.Invoke(day, [events]);
            if (viewModel.GetType().GetProperty("SelectedDateEvents")?.GetValue(viewModel) is IList selectedEvents)
            {
                foreach (var item in events)
                {
                    selectedEvents.Add(item);
                }
            }
            break;
        }
    }

    private static object CreateEvent(Type eventType, DateTime date, string title, string colorKey, bool isCompleted = false)
    {
        var item = Activator.CreateInstance(eventType) ?? throw new InvalidOperationException();
        eventType.GetProperty("Id")?.SetValue(item, Guid.NewGuid());
        eventType.GetProperty("Title")?.SetValue(item, title);
        eventType.GetProperty("StartsAt")?.SetValue(item, date.Date);
        eventType.GetProperty("EndsAt")?.SetValue(item, date.Date.AddDays(1));
        eventType.GetProperty("IsAllDay")?.SetValue(item, true);
        eventType.GetProperty("ColorKey")?.SetValue(item, colorKey);
        eventType.GetProperty("IsCompleted")?.SetValue(item, isCompleted);
        eventType.GetProperty("CreatedAt")?.SetValue(item, DateTime.UtcNow);
        eventType.GetProperty("UpdatedAt")?.SetValue(item, DateTime.UtcNow);
        return item;
    }

    private static void SelectSettingsSection(object viewModel, string key)
    {
        var type = viewModel.GetType();
        var sections = type.GetProperty("SettingsSections")?.GetValue(viewModel) as IEnumerable
            ?? throw new InvalidOperationException("설정 메뉴 목록을 찾지 못했습니다.");
        var section = sections.Cast<object>().FirstOrDefault(item =>
            string.Equals(item.GetType().GetProperty("Key")?.GetValue(item) as string, key, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"'{key}' 설정 메뉴를 찾지 못했습니다.");
        type.GetProperty("SelectedSettingsSection")?.SetValue(viewModel, section);
    }

    private static void AddDemoDeletedEvents(object viewModel)
    {
        if (viewModel.GetType().GetProperty("DeletedEvents")?.GetValue(viewModel) is not IList deletedEvents)
        {
            return;
        }

        var eventType = typeof(MainWindow).Assembly.GetType("HaruCalendar.Models.CalendarEvent");
        if (eventType is null)
        {
            return;
        }

        var first = CreateEvent(eventType, DateTime.Today.AddDays(-2), "완료 보고서 제출", "Blue");
        eventType.GetProperty("DeletedAt")?.SetValue(first, DateTime.UtcNow.AddMinutes(-5));
        deletedEvents.Add(first);

        var second = CreateEvent(eventType, DateTime.Today.AddDays(3), "팀 회의", "Teal");
        eventType.GetProperty("DeletedAt")?.SetValue(second, DateTime.UtcNow.AddDays(-1));
        deletedEvents.Add(second);
    }
}
