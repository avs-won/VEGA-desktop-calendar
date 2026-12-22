using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HaruCalendar.Models;
using HaruCalendar.Services;
using HaruCalendar.ViewModels;

namespace HaruCalendar;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private WindowModeService? _windowModeService;
    private TrayIconService? _trayIconService;
    private DispatcherTimer? _midnightTimer;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel(
            new SettingsService(),
            new StartupService(),
            new CalendarRepository(),
            new BackupService(),
            new KoreanHolidayService(),
            new KoreanObservanceService());
        DataContext = _viewModel;
        ApplyTheme();

        _viewModel.PropertyChanged += ViewModel_OnPropertyChanged;
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
        Deactivated += OnDeactivated;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _windowModeService = new WindowModeService(
            this,
            EnterInteractionMode,
            OnDesktopDoubleClick,
            OnShellOrDisplayChanged,
            () => _trayIconService?.RefreshIcon());
        var shortcuts = _viewModel.Settings.Shortcuts;
        if (shortcuts is null || !shortcuts.TryParse(out var gestures, out _))
        {
            shortcuts = new ShortcutSettings();
            shortcuts.TryParse(out gestures, out _);
            _viewModel.Settings.Shortcuts = shortcuts;
        }
        BindLocalShortcuts(gestures);
        if (!_windowModeService.TrySetActivationShortcut(gestures[3]))
            ShortcutStatus = "전역 단축키를 등록할 수 없습니다. 알림 영역의 VEGA 메뉴에서 조작 모드를 열 수 있습니다.";
        _trayIconService = new TrayIconService(
            () => Dispatcher.BeginInvoke(EnterInteractionMode),
            () => Dispatcher.BeginInvoke(_viewModel.ToggleClickThrough),
            () => Dispatcher.BeginInvoke(Close));
        ApplyWindowModes();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        WindowPlacementService.Restore(this, _viewModel.Settings);
        ApplyWindowModes();
        _midnightTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
        _midnightTimer.Tick += OnMidnightTick;
        ScheduleNextDayRefresh();
    }

    internal ShortcutSettings Shortcuts => _viewModel.Settings.Shortcuts;
    internal string ShortcutStatus { get; private set; } = "";

    internal bool ApplyShortcuts(ShortcutSettings shortcuts, out string message)
    {
        if (!shortcuts.TryParse(out var gestures, out message)) return false;
        if (_windowModeService?.TrySetActivationShortcut(gestures[3]) != true)
        {
            message = "Windows에서 이 전역 단축키를 등록할 수 없습니다. 다른 조합을 입력해 주세요.";
            return false;
        }
        BindLocalShortcuts(gestures);
        _viewModel.Settings.Shortcuts = new ShortcutSettings
        {
            NewEvent = gestures[0].DisplayString, Today = gestures[1].DisplayString,
            Settings = gestures[2].DisplayString, Activate = gestures[3].DisplayString
        };
        ShortcutStatus = _viewModel.PersistSettings() ? "단축키를 저장했습니다." : "이번 실행에 적용했습니다. 설정 파일을 저장할 수 없습니다.";
        message = ShortcutStatus;
        return true;
    }

    private void BindLocalShortcuts(KeyGesture[] gestures)
    {
        InputBindings.Clear();
        InputBindings.Add(new KeyBinding(_viewModel.OpenEventEditorCommand, gestures[0]));
        InputBindings.Add(new KeyBinding(_viewModel.GoToTodayCommand, gestures[1]));
        InputBindings.Add(new KeyBinding(_viewModel.ToggleSettingsCommand, gestures[2]));
        NewEventButton.ToolTip = $"새 일정 ({gestures[0].DisplayString})";
        TodayButton.ToolTip = $"오늘로 이동 ({gestures[1].DisplayString})";
        SettingsButton.ToolTip = $"설정 ({gestures[2].DisplayString})";
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        WindowPlacementService.Capture(this, _viewModel.Settings);
        _viewModel.PersistSettings();
        _viewModel.Dispose();
        if (_midnightTimer is not null)
        {
            _midnightTimer.Stop();
            _midnightTimer.Tick -= OnMidnightTick;
        }
        _viewModel.PropertyChanged -= ViewModel_OnPropertyChanged;
        _trayIconService?.Dispose();
        _windowModeService?.Dispose();
    }

    private void TitleBar_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.IsLocked)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        DragMove();
    }

    private void MinimizeButton_OnClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();

    private void DayButton_OnPreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CalendarDay day })
        {
            _viewModel.OpenEditorForDay(day);
            e.Handled = true;
        }
    }

    private void ViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.DesktopMode)
            or nameof(MainViewModel.IsLocked)
            or nameof(MainViewModel.ClickThrough))
        {
            ApplyWindowModes();
            if (e.PropertyName == nameof(MainViewModel.IsLocked) && _viewModel.IsLocked)
            {
                WindowPlacementService.Capture(this, _viewModel.Settings);
                _viewModel.PersistSettings();
            }
        }
        else if (e.PropertyName is nameof(MainViewModel.SelectedTheme)
                 or nameof(MainViewModel.SelectedAccent))
        {
            ApplyTheme();
        }
        else if (e.PropertyName == nameof(MainViewModel.IsSettingsOpen))
        {
            // 설정을 열 때만 컨트롤을 만들고 닫으면 폰트 목록 컨테이너까지 해제한다.
            SettingsHost.Content = _viewModel.IsSettingsOpen ? new Views.SettingsPanel() : null;
        }
        else if (e.PropertyName == nameof(MainViewModel.IsEditorOpen) && _viewModel.IsEditorOpen)
        {
            // 자주 쓰는 편집기는 첫 사용까지 생성하지 않고, 이후 입력 컨트롤은 재사용한다.
            if (EventEditorHost.Content is null)
            {
                EventEditorHost.ContentTemplate = (DataTemplate)EventEditorOverlay.Resources["EventEditorContentTemplate"];
                EventEditorHost.Content = _viewModel;
            }
        }
    }

    private void ApplyTheme() => ThemeService.Apply(
        Resources,
        _viewModel.Settings.ThemeMode,
        _viewModel.Settings.AccentColorKey);

    private void ApplyWindowModes()
    {
        ResizeMode = _viewModel.IsLocked ? ResizeMode.NoResize : ResizeMode.CanResize;
        VegaWindowChrome.CaptionHeight = _viewModel.IsLocked ? 0 : 42;
        VegaWindowChrome.ResizeBorderThickness = _viewModel.IsLocked ? new Thickness(0) : new Thickness(6);
        TitleBarRow.Height = new GridLength(42);
        ShowInTaskbar = !_viewModel.DesktopMode;

        _windowModeService?.SetDesktopMode(_viewModel.DesktopMode);
        _windowModeService?.SetClickThrough(_viewModel.ClickThrough);
        _trayIconService?.SetClickThroughChecked(_viewModel.ClickThrough);
    }

    private void OnDeactivated(object? sender, EventArgs e) =>
        _windowModeService?.RefreshDesktopPosition();

    private void OnShellOrDisplayChanged()
    {
        WindowPlacementService.EnsureVisible(this, _viewModel.Settings);
        _viewModel.RefreshForToday();
        ScheduleNextDayRefresh();
        if (_viewModel.Settings.ThemeMode == "System")
        {
            ApplyTheme();
        }

        ApplyWindowModes();
    }

    private void OnMidnightTick(object? sender, EventArgs e)
    {
        _viewModel.RefreshForToday();
        ScheduleNextDayRefresh();
    }

    private void ScheduleNextDayRefresh()
    {
        if (_midnightTimer is null)
        {
            return;
        }

        _midnightTimer.Stop();
        var now = DateTime.Now;
        _midnightTimer.Interval = now.Date.AddDays(1).AddSeconds(1) - now;
        _midnightTimer.Start();
    }

    private void OnDesktopDoubleClick(System.Windows.Point screenPoint)
    {
        EnterInteractionMode();

        CalendarDay? clickedDay = null;
        var windowPoint = PointFromScreen(screenPoint);
        if (InputHitTest(windowPoint) is DependencyObject hit)
        {
            for (var current = hit; current is not null; current = VisualTreeHelper.GetParent(current))
            {
                if (current is FrameworkElement { DataContext: CalendarDay day })
                {
                    clickedDay = day;
                    break;
                }
            }
        }

        if (clickedDay is not null)
        {
            _viewModel.OpenEditorForDay(clickedDay);
        }
        else
        {
            _viewModel.OpenEditorForSelectedDate();
        }
    }

    public void EnterInteractionMode()
    {
        _viewModel.EnterInteractionMode();
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }
}
