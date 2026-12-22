using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using HaruCalendar.Infrastructure;
using HaruCalendar.Models;
using HaruCalendar.Services;
using Microsoft.Data.Sqlite;
using FontFamily = System.Windows.Media.FontFamily;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfSystemFonts = System.Windows.SystemFonts;

namespace HaruCalendar.ViewModels;

internal sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly StartupService _startupService;
    private readonly CalendarRepository _calendarRepository;
    private readonly BackupService _backupService;
    private readonly AutomaticBackupScheduler _automaticBackupScheduler;
    private readonly KoreanHolidayService _holidayService;
    private readonly KoreanObservanceService _observanceService;
    private readonly AppSettings _settings;
    private IReadOnlyList<CalendarEvent> _visibleEvents = [];
    private Dictionary<DateTime, string> _dayStyles = [];
    private DateTime? _loadedStyleRangeStart;
    private DateTime? _loadedStyleRangeEnd;
    private bool _ddayCacheDirty = true;
    private bool _storageReady;
    private DateTime _ddayCacheDate;
    private DateTime _displayMonth;
    private DateTime _selectedDate;
    private FontFamily _selectedFont;
    private FontFamily _selectedMenuFont;
    private FontFamily _selectedCalendarFont;
    private double _menuFontSize;
    private double _calendarDateFontSize;
    private double _calendarEventFontSize;
    private double _calendarLabelFontSize;
    private ThemeOption _selectedTheme;
    private AccentOption _selectedAccent;
    private bool _isSettingsOpen;
    private bool _isEditorOpen;
    private bool _isTrashOpen;
    private bool _isMonthPickerOpen;
    private bool _isDdayListOpen;
    private bool _startWithWindows;
    private bool _desktopMode;
    private bool _isLocked;
    private bool _clickThrough;
    private double _backgroundOpacity;
    private Guid? _editingEventId;
    private DateTime _editingCreatedAt;
    private DateTime _editorDate;
    private string _eventTitle = string.Empty;
    private string _eventNotes = string.Empty;
    private string _eventStartTime = "09:00";
    private string _eventEndTime = "10:00";
    private bool _isAllDay = true;
    private bool _showKoreanHolidays;
    private bool _showSubstituteHolidays;
    private bool _showKoreanObservances;
    private bool _showEventNotes;
    private bool _isEventCompleted;
    private bool _isEventDday;
    private DateTime _lastSeenDate;
    private int _jumpYear;
    private SettingsSectionOption _selectedSettingsSection;
    private ColorOption _selectedEventColor;
    private ColorOption _selectedDayColor;
    private string _editorOriginalDayColorKey = "None";
    private ColorOption _selectedSundayCellColor;
    private ColorOption _selectedSaturdayCellColor;
    private string? _editorMessage;
    private string? _startupMessage;
    private string? _storageMessage;
    private string? _backupMessage;
    private string _automaticBackupStatus = "";
    private string? _settingsSaveMessage;
    private Guid? _undoDeletedEventId;
    private string? _undoDeleteMessage;
    private CancellationTokenSource? _undoDeleteCancellation;
    private bool _fontsLoaded;

    public MainViewModel(
        SettingsService settingsService,
        StartupService startupService,
        CalendarRepository calendarRepository,
        BackupService backupService,
        KoreanHolidayService holidayService,
        KoreanObservanceService observanceService)
    {
        _settingsService = settingsService;
        _settingsService.SaveCompleted += OnSettingsSaveCompleted;
        _startupService = startupService;
        _calendarRepository = calendarRepository;
        _backupService = backupService;
        _automaticBackupScheduler = new AutomaticBackupScheduler(WriteAutomaticBackup);
        _holidayService = holidayService;
        _observanceService = observanceService;
        _settings = settingsService.Load();
        DeletedEvents.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasDeletedEvents));

        EventColorOptions = VegaColorPalette.EventColors;
        CellColorOptions = VegaColorPalette.CellColors;
        _selectedEventColor = EventColorOptions[0];
        _selectedDayColor = CellColorOptions[0];
        _selectedSundayCellColor = VegaColorPalette.Cell(_settings.SundayCellColorKey);
        _selectedSaturdayCellColor = VegaColorPalette.Cell(_settings.SaturdayCellColorKey);
        _showKoreanHolidays = _settings.ShowKoreanHolidays;
        _showSubstituteHolidays = _settings.ShowSubstituteHolidays;
        _showKoreanObservances = _settings.ShowKoreanObservances;
        _showEventNotes = _settings.ShowEventNotes;

        _selectedFont = new FontFamily(string.IsNullOrWhiteSpace(_settings.FontFamily)
            ? "Segoe UI Variable"
            : _settings.FontFamily);
        _selectedMenuFont = new FontFamily(string.IsNullOrWhiteSpace(_settings.MenuFontFamily)
            ? _selectedFont.Source
            : _settings.MenuFontFamily);
        _selectedCalendarFont = new FontFamily(string.IsNullOrWhiteSpace(_settings.CalendarFontFamily)
            ? _selectedFont.Source
            : _settings.CalendarFontFamily);
        _menuFontSize = Math.Clamp(_settings.MenuFontSize, 12, 20);
        _calendarDateFontSize = Math.Clamp(_settings.CalendarDateFontSize, 9, 20);
        _calendarEventFontSize = Math.Clamp(_settings.CalendarEventFontSize, 10, 20);
        _calendarLabelFontSize = Math.Clamp(_settings.CalendarLabelFontSize, 8, 16);
        AddInitialFont(_selectedFont);
        AddInitialFont(_selectedMenuFont);
        AddInitialFont(_selectedCalendarFont);

        ThemeOptions =
        [
            new ThemeOption("System", "시스템 설정"),
            new ThemeOption("Light", "라이트"),
            new ThemeOption("Dark", "다크")
        ];
        _selectedTheme = ThemeOptions.FirstOrDefault(option =>
                string.Equals(option.Key, _settings.ThemeMode, StringComparison.OrdinalIgnoreCase))
            ?? ThemeOptions[0];
        _settings.ThemeMode = _selectedTheme.Key;
        AccentOptions = AccentPalette.Options;
        _selectedAccent = AccentPalette.Find(_settings.AccentColorKey);
        _settings.AccentColorKey = _selectedAccent.Key;

        _settings.FontFamily = _selectedFont.Source;
        _settings.MenuFontFamily = _selectedMenuFont.Source;
        _settings.CalendarFontFamily = _selectedCalendarFont.Source;
        _settings.MenuFontSize = _menuFontSize;
        _settings.CalendarDateFontSize = _calendarDateFontSize;
        _settings.CalendarEventFontSize = _calendarEventFontSize;
        _settings.CalendarLabelFontSize = _calendarLabelFontSize;
        _startWithWindows = _startupService.IsEnabled();
        _settings.StartWithWindows = _startWithWindows;
        _backgroundOpacity = Math.Clamp(_settings.BackgroundOpacity, 0.35, 1.0);
        _desktopMode = _settings.DesktopMode;
        _isLocked = _settings.DesktopMode || _settings.IsLocked || _settings.ClickThrough;
        _clickThrough = _settings.DesktopMode || _settings.ClickThrough;
        _settings.IsLocked = _isLocked;
        _settings.ClickThrough = _clickThrough;

        _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _selectedDate = DateTime.Today;
        _lastSeenDate = DateTime.Today;
        _editorDate = _selectedDate;
        _jumpYear = _displayMonth.Year;

        MonthOptions = Enumerable.Range(1, 12)
            .Select(month => new MonthOption(month, $"{month}월"))
            .ToArray();
        SettingsSections =
        [
            new SettingsSectionOption("Appearance", "화면", "\uE771"),
            new SettingsSectionOption("Calendar", "달력", "\uE787"),
            new SettingsSectionOption("Widget", "위젯", "\uE7F4"),
            new SettingsSectionOption("Data", "데이터", "\uE8B7")
        ];
        _selectedSettingsSection = SettingsSections[0];
        if (!BackupIntervalOptions.Any(option => option.Hours == _settings.AutomaticBackupHours))
            _settings.AutomaticBackupHours = 24;

        PreviousMonthCommand = new RelayCommand(_ => ChangeMonth(-1));
        NextMonthCommand = new RelayCommand(_ => ChangeMonth(1));
        GoToTodayCommand = new RelayCommand(_ => GoToToday());
        SelectDayCommand = new RelayCommand(SelectDay);
        OpenEventEditorCommand = new RelayCommand(OpenEventEditor);
        CloseEventEditorCommand = new RelayCommand(_ => CloseEventEditor());
        EditEventCommand = new RelayCommand(EditEvent);
        SaveEventCommand = new RelayCommand(_ => SaveEvent());
        SaveDayColorOnlyCommand = new RelayCommand(_ => SaveDayColorOnly());
        DeleteEventCommand = new RelayCommand(_ => DeleteEvent());
        ToggleSettingsCommand = new RelayCommand(_ => ToggleSettings());
        TogglePlacementModeCommand = new RelayCommand(_ => TogglePlacementMode());
        CreateBackupCommand = new RelayCommand(_ => CreateBackup());
        RestoreBackupCommand = new RelayCommand(_ => ChooseAndRestoreBackup());
        OpenTrashCommand = new RelayCommand(_ => OpenTrash());
        CloseTrashCommand = new RelayCommand(_ => CloseTrash());
        RestoreDeletedEventCommand = new RelayCommand(RestoreDeletedEvent);
        UndoDeleteCommand = new RelayCommand(_ => UndoDelete());
        ToggleMonthPickerCommand = new RelayCommand(_ => ToggleMonthPicker());
        ChangeJumpYearCommand = new RelayCommand(ChangeJumpYear);
        SelectJumpMonthCommand = new RelayCommand(SelectJumpMonth);
        ToggleEventCompletionCommand = new RelayCommand(ToggleEventCompletion);
        ToggleDdayListCommand = new RelayCommand(_ => ToggleDdayList());
        CloseDdayListCommand = new RelayCommand(_ => CloseDdayList());
        OpenDdayEventCommand = new RelayCommand(OpenDdayEvent);

        TryInitializeStorage();
        BuildCalendar();
        ConfigureAutomaticBackup();
    }

    public ObservableCollection<CalendarDay> Days { get; } = [];

    public ObservableCollection<CalendarEvent> SelectedDateEvents { get; } = [];

    public ObservableCollection<CalendarEvent> DeletedEvents { get; } = [];

    public ObservableCollection<DdayItem> UpcomingDdays { get; } = [];

    public ObservableCollection<FontFamily> InstalledFonts { get; } = [];

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public IReadOnlyList<AccentOption> AccentOptions { get; }

    public IReadOnlyList<ColorOption> EventColorOptions { get; }

    public IReadOnlyList<ColorOption> CellColorOptions { get; }

    public IReadOnlyList<MonthOption> MonthOptions { get; }

    public IReadOnlyList<SettingsSectionOption> SettingsSections { get; }

    public IReadOnlyList<BackupIntervalOption> BackupIntervalOptions { get; } =
    [new(0, "사용 안 함"), new(1, "1시간"), new(2, "2시간"), new(6, "6시간"),
     new(12, "12시간"), new(24, "1일"), new(168, "1주")];

    public int AutomaticBackupHours
    {
        get => _settings.AutomaticBackupHours;
        set
        {
            if (_settings.AutomaticBackupHours == value || !BackupIntervalOptions.Any(option => option.Hours == value)) return;
            _settings.AutomaticBackupHours = value;
            OnPropertyChanged();
            _settingsService.Save(_settings);
            ConfigureAutomaticBackup();
        }
    }

    public string AutomaticBackupStatus
    {
        get => _automaticBackupStatus;
        private set { _automaticBackupStatus = value; OnPropertyChanged(); }
    }

    public string? SettingsSaveMessage
    {
        get => _settingsSaveMessage;
        private set { _settingsSaveMessage = value; OnPropertyChanged(); }
    }

    private void OnSettingsSaveCompleted(bool succeeded)
    {
        SettingsSaveMessage = succeeded ? null : "설정을 저장하지 못했습니다. 저장 공간과 권한을 확인해 주세요.";
        if (!succeeded) BackupMessage = SettingsSaveMessage;
        else if (BackupMessage == "설정을 저장하지 못했습니다. 저장 공간과 권한을 확인해 주세요.") BackupMessage = null;
    }

    public ICommand PreviousMonthCommand { get; }

    public ICommand NextMonthCommand { get; }

    public ICommand GoToTodayCommand { get; }

    public ICommand SelectDayCommand { get; }

    public ICommand OpenEventEditorCommand { get; }

    public ICommand CloseEventEditorCommand { get; }

    public ICommand EditEventCommand { get; }

    public ICommand SaveEventCommand { get; }

    public ICommand SaveDayColorOnlyCommand { get; }

    public ICommand DeleteEventCommand { get; }

    public ICommand ToggleSettingsCommand { get; }

    public ICommand TogglePlacementModeCommand { get; }

    public ICommand CreateBackupCommand { get; }

    public ICommand RestoreBackupCommand { get; }

    public ICommand OpenTrashCommand { get; }

    public ICommand CloseTrashCommand { get; }

    public ICommand RestoreDeletedEventCommand { get; }

    public ICommand UndoDeleteCommand { get; }

    public ICommand ToggleMonthPickerCommand { get; }

    public ICommand ChangeJumpYearCommand { get; }

    public ICommand SelectJumpMonthCommand { get; }

    public ICommand ToggleEventCompletionCommand { get; }

    public ICommand ToggleDdayListCommand { get; }

    public ICommand CloseDdayListCommand { get; }

    public ICommand OpenDdayEventCommand { get; }

    public string MonthTitle => _displayMonth.ToString("yyyy년 M월", CultureInfo.GetCultureInfo("ko-KR"));

    public string MonthSubtitle => _displayMonth.ToString("MMMM", CultureInfo.GetCultureInfo("en-US")).ToUpperInvariant();

    public string SelectedDateTitle => _selectedDate.ToString("M월 d일 dddd", CultureInfo.GetCultureInfo("ko-KR"));

    public string HeaderDateTitle => _selectedDate.ToString("yyyy년 M월 d일 dddd", CultureInfo.GetCultureInfo("ko-KR"));

    public bool IsDisplayingCurrentMonth =>
        _displayMonth.Year == DateTime.Today.Year && _displayMonth.Month == DateTime.Today.Month;

    public DdayItem? NearestDday => UpcomingDdays.FirstOrDefault();

    public bool HasUpcomingDdays => UpcomingDdays.Count > 0;

    public string AdditionalDdayLabel => UpcomingDdays.Count > 1 ? $"+{UpcomingDdays.Count - 1}" : string.Empty;

    public string EditorHeading => IsEditingExisting ? "일정 수정" : "새 일정";

    public bool IsEditingExisting => _editingEventId.HasValue;

    public FontFamily SelectedFont
    {
        get => _selectedFont;
        set
        {
            if (value is null || _selectedFont.Source == value.Source)
            {
                return;
            }

            _selectedFont = value;
            _settings.FontFamily = value.Source;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public FontFamily SelectedMenuFont
    {
        get => _selectedMenuFont;
        set
        {
            if (value is null || _selectedMenuFont.Source == value.Source)
            {
                return;
            }

            _selectedMenuFont = value;
            _settings.MenuFontFamily = value.Source;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public FontFamily SelectedCalendarFont
    {
        get => _selectedCalendarFont;
        set
        {
            if (value is null || _selectedCalendarFont.Source == value.Source)
            {
                return;
            }

            _selectedCalendarFont = value;
            _settings.CalendarFontFamily = value.Source;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public double MenuFontSize
    {
        get => _menuFontSize;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 12, 20));
            if (Math.Abs(_menuFontSize - normalized) < 0.01)
            {
                return;
            }

            _menuFontSize = normalized;
            _settings.MenuFontSize = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MenuFontSizeLabel));
            _settingsService.Save(_settings);
        }
    }

    public string MenuFontSizeLabel => $"{MenuFontSize:0}px";

    public double CalendarDateFontSize
    {
        get => _calendarDateFontSize;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 9, 20));
            if (Math.Abs(_calendarDateFontSize - normalized) < 0.01)
            {
                return;
            }

            _calendarDateFontSize = normalized;
            _settings.CalendarDateFontSize = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CalendarDateFontSizeLabel));
            _settingsService.Save(_settings);
        }
    }

    public string CalendarDateFontSizeLabel => $"{CalendarDateFontSize:0}px";

    public double CalendarEventFontSize
    {
        get => _calendarEventFontSize;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 10, 20));
            if (Math.Abs(_calendarEventFontSize - normalized) < 0.01)
            {
                return;
            }

            _calendarEventFontSize = normalized;
            _settings.CalendarEventFontSize = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CalendarEventFontSizeLabel));
            _settingsService.Save(_settings);
        }
    }

    public string CalendarEventFontSizeLabel => $"{CalendarEventFontSize:0}px";

    public double CalendarLabelFontSize
    {
        get => _calendarLabelFontSize;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 8, 16));
            if (Math.Abs(_calendarLabelFontSize - normalized) < 0.01)
            {
                return;
            }

            _calendarLabelFontSize = normalized;
            _settings.CalendarLabelFontSize = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CalendarLabelFontSizeLabel));
            _settingsService.Save(_settings);
        }
    }

    public string CalendarLabelFontSizeLabel => $"{CalendarLabelFontSize:0}px";

    public bool IsMonthPickerOpen
    {
        get => _isMonthPickerOpen;
        set
        {
            if (_isMonthPickerOpen == value)
            {
                return;
            }

            _isMonthPickerOpen = value;
            OnPropertyChanged();
        }
    }

    public bool IsDdayListOpen
    {
        get => _isDdayListOpen;
        set
        {
            if (_isDdayListOpen == value)
            {
                return;
            }

            _isDdayListOpen = value;
            OnPropertyChanged();
        }
    }

    public int JumpYear
    {
        get => _jumpYear;
        set
        {
            var normalized = Math.Clamp(value, 1900, 2100);
            if (_jumpYear == normalized)
            {
                return;
            }

            _jumpYear = normalized;
            OnPropertyChanged();
        }
    }

    public SettingsSectionOption SelectedSettingsSection
    {
        get => _selectedSettingsSection;
        set
        {
            if (value is null || _selectedSettingsSection.Key == value.Key)
            {
                return;
            }

            _selectedSettingsSection = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAppearanceSettings));
            OnPropertyChanged(nameof(IsCalendarSettings));
            OnPropertyChanged(nameof(IsWidgetSettings));
            OnPropertyChanged(nameof(IsDataSettings));
        }
    }

    public bool IsAppearanceSettings => SelectedSettingsSection.Key == "Appearance";

    public bool IsCalendarSettings => SelectedSettingsSection.Key == "Calendar";

    public bool IsWidgetSettings => SelectedSettingsSection.Key == "Widget";

    public bool IsDataSettings => SelectedSettingsSection.Key == "Data";

    public ThemeOption SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (value is null || _selectedTheme.Key == value.Key)
            {
                return;
            }

            _selectedTheme = value;
            _settings.ThemeMode = value.Key;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public AccentOption SelectedAccent
    {
        get => _selectedAccent;
        set
        {
            if (value is null || _selectedAccent.Key == value.Key)
            {
                return;
            }

            _selectedAccent = value;
            _settings.AccentColorKey = value.Key;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public double BackgroundOpacity
    {
        get => _backgroundOpacity;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 0.35, 1.0), 2);
            if (Math.Abs(_backgroundOpacity - normalized) < 0.001)
            {
                return;
            }

            _backgroundOpacity = normalized;
            _settings.BackgroundOpacity = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BackgroundOpacityLabel));
            _settingsService.Save(_settings);
        }
    }

    public string BackgroundOpacityLabel => $"{BackgroundOpacity:P0}";

    public string PlacementModeLabel => IsLocked ? "고정" : "이동";

    public string PlacementModeIcon => IsLocked ? "\uE72E" : "\uE7C2";

    public string PlacementModeToolTip => IsLocked
        ? "고정 모드 · 클릭하면 위치와 크기를 바꿀 수 있습니다."
        : "이동 모드 · 위치와 크기를 정한 뒤 클릭하여 고정합니다.";

    public ColorOption SelectedEventColor
    {
        get => _selectedEventColor;
        set
        {
            if (value is null || _selectedEventColor.Key == value.Key)
            {
                return;
            }

            _selectedEventColor = value;
            OnPropertyChanged();
        }
    }

    public ColorOption SelectedDayColor
    {
        get => _selectedDayColor;
        set
        {
            if (value is null || _selectedDayColor.Key == value.Key)
            {
                return;
            }

            _selectedDayColor = value;
            OnPropertyChanged();
        }
    }

    public ColorOption SelectedSundayCellColor
    {
        get => _selectedSundayCellColor;
        set
        {
            if (value is null || _selectedSundayCellColor.Key == value.Key)
            {
                return;
            }

            _selectedSundayCellColor = value;
            _settings.SundayCellColorKey = value.Key;
            OnPropertyChanged();
            _settingsService.Save(_settings);
            RefreshDayAppearances();
        }
    }

    public ColorOption SelectedSaturdayCellColor
    {
        get => _selectedSaturdayCellColor;
        set
        {
            if (value is null || _selectedSaturdayCellColor.Key == value.Key)
            {
                return;
            }

            _selectedSaturdayCellColor = value;
            _settings.SaturdayCellColorKey = value.Key;
            OnPropertyChanged();
            _settingsService.Save(_settings);
            RefreshDayAppearances();
        }
    }

    public bool ShowKoreanHolidays
    {
        get => _showKoreanHolidays;
        set
        {
            if (_showKoreanHolidays == value)
            {
                return;
            }

            _showKoreanHolidays = value;
            _settings.ShowKoreanHolidays = value;
            OnPropertyChanged();
            _settingsService.Save(_settings);
            RefreshDayAppearances();
        }
    }

    public bool ShowSubstituteHolidays
    {
        get => _showSubstituteHolidays;
        set
        {
            if (_showSubstituteHolidays == value)
            {
                return;
            }

            _showSubstituteHolidays = value;
            _settings.ShowSubstituteHolidays = value;
            OnPropertyChanged();
            _settingsService.Save(_settings);
            RefreshDayAppearances();
        }
    }

    public bool ShowKoreanObservances
    {
        get => _showKoreanObservances;
        set
        {
            if (_showKoreanObservances == value)
            {
                return;
            }

            _showKoreanObservances = value;
            _settings.ShowKoreanObservances = value;
            OnPropertyChanged();
            _settingsService.Save(_settings);
            RefreshDayAppearances();
        }
    }

    public bool ShowEventNotes
    {
        get => _showEventNotes;
        set
        {
            if (_showEventNotes == value)
            {
                return;
            }

            _showEventNotes = value;
            _settings.ShowEventNotes = value;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public bool IsEventCompleted
    {
        get => _isEventCompleted;
        set
        {
            if (_isEventCompleted == value)
            {
                return;
            }

            _isEventCompleted = value;
            OnPropertyChanged();
        }
    }

    public bool IsEventDday
    {
        get => _isEventDday;
        set
        {
            if (_isEventDday == value)
            {
                return;
            }

            _isEventDday = value;
            OnPropertyChanged();
        }
    }

    public bool DesktopMode
    {
        get => _desktopMode;
        set
        {
            if (_desktopMode == value)
            {
                return;
            }

            _desktopMode = value;
            _settings.DesktopMode = value;
            if (value)
            {
                _isLocked = true;
                _clickThrough = true;
                _settings.IsLocked = true;
                _settings.ClickThrough = true;
                IsEditorOpen = false;
                IsSettingsOpen = false;
                IsTrashOpen = false;
                IsDdayListOpen = false;
                OnPropertyChanged(nameof(IsLocked));
                OnPropertyChanged(nameof(ClickThrough));
                NotifyPlacementModeChanged();
            }
            OnPropertyChanged();
            NotifyPlacementModeChanged();
            _settingsService.Save(_settings);
        }
    }

    public bool IsLocked
    {
        get => _isLocked;
        set
        {
            if (_isLocked == value)
            {
                return;
            }

            _isLocked = value;
            _settings.IsLocked = value;
            if (!value && _clickThrough)
            {
                _clickThrough = false;
                _settings.ClickThrough = false;
                OnPropertyChanged(nameof(ClickThrough));
            }

            OnPropertyChanged();
            NotifyPlacementModeChanged();
            _settingsService.Save(_settings);
        }
    }

    public bool ClickThrough
    {
        get => _clickThrough;
        set
        {
            if (_clickThrough == value)
            {
                return;
            }

            _clickThrough = value;
            _settings.ClickThrough = value;
            if (value)
            {
                _isLocked = true;
                _settings.IsLocked = true;
                IsEditorOpen = false;
                IsSettingsOpen = false;
                IsTrashOpen = false;
                IsDdayListOpen = false;
                OnPropertyChanged(nameof(IsLocked));
                NotifyPlacementModeChanged();
            }

            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        set
        {
            if (_isSettingsOpen == value)
            {
                return;
            }

            _isSettingsOpen = value;
            OnPropertyChanged();
        }
    }

    public bool IsEditorOpen
    {
        get => _isEditorOpen;
        set
        {
            if (_isEditorOpen == value)
            {
                return;
            }

            _isEditorOpen = value;
            OnPropertyChanged();
        }
    }

    public bool IsTrashOpen
    {
        get => _isTrashOpen;
        private set
        {
            if (_isTrashOpen == value)
            {
                return;
            }

            _isTrashOpen = value;
            OnPropertyChanged();
        }
    }

    public DateTime EditorDate
    {
        get => _editorDate;
        set
        {
            _editorDate = value.Date;
            OnPropertyChanged();
            UpdateEditorDayColor();
        }
    }

    public string EventTitle
    {
        get => _eventTitle;
        set
        {
            _eventTitle = value;
            EditorMessage = null;
            OnPropertyChanged();
        }
    }

    public string EventNotes
    {
        get => _eventNotes;
        set
        {
            _eventNotes = value;
            OnPropertyChanged();
        }
    }

    public string EventStartTime
    {
        get => _eventStartTime;
        set
        {
            _eventStartTime = value;
            EditorMessage = null;
            OnPropertyChanged();
        }
    }

    public string EventEndTime
    {
        get => _eventEndTime;
        set
        {
            _eventEndTime = value;
            EditorMessage = null;
            OnPropertyChanged();
        }
    }

    public bool IsAllDay
    {
        get => _isAllDay;
        set
        {
            _isAllDay = value;
            OnPropertyChanged();
        }
    }

    public string? EditorMessage
    {
        get => _editorMessage;
        private set
        {
            _editorMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasEditorMessage));
        }
    }

    public bool HasEditorMessage => !string.IsNullOrWhiteSpace(EditorMessage);

    public string? StorageMessage
    {
        get => _storageMessage;
        private set
        {
            _storageMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasStorageMessage));
        }
    }

    public bool HasStorageMessage => !string.IsNullOrWhiteSpace(StorageMessage);

    public string? BackupMessage
    {
        get => _backupMessage;
        private set
        {
            _backupMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasBackupMessage));
        }
    }

    public bool HasBackupMessage => !string.IsNullOrWhiteSpace(BackupMessage);

    public string? UndoDeleteMessage
    {
        get => _undoDeleteMessage;
        private set
        {
            _undoDeleteMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasUndoDelete));
        }
    }

    public bool HasUndoDelete => _undoDeletedEventId.HasValue && !string.IsNullOrWhiteSpace(UndoDeleteMessage);

    public bool HasDeletedEvents => DeletedEvents.Count > 0;

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (_startWithWindows == value)
            {
                return;
            }

            if (!_startupService.TrySetEnabled(value))
            {
                StartupMessage = "Windows 시작 설정을 변경하지 못했습니다.";
                OnPropertyChanged();
                return;
            }

            _startWithWindows = value;
            _settings.StartWithWindows = value;
            StartupMessage = value ? "Windows 시작 시 자동으로 실행됩니다." : null;
            OnPropertyChanged();
            _settingsService.Save(_settings);
        }
    }

    public string? StartupMessage
    {
        get => _startupMessage;
        private set
        {
            _startupMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasStartupMessage));
        }
    }

    public bool HasStartupMessage => !string.IsNullOrWhiteSpace(StartupMessage);

    public AppSettings Settings => _settings;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void SaveWindowBounds(double left, double top, double width, double height)
    {
        _settings.WindowLeft = left;
        _settings.WindowTop = top;
        _settings.WindowWidth = width;
        _settings.WindowHeight = height;
        _settingsService.Save(_settings);
    }

    public bool PersistSettings() => _settingsService.Save(_settings);

    public void Dispose()
    {
        _automaticBackupScheduler.Dispose();
        _settingsService.SaveCompleted -= OnSettingsSaveCompleted;
        _undoDeleteCancellation?.Cancel();
        _undoDeleteCancellation?.Dispose();
        _undoDeleteCancellation = null;
    }

    public void OpenEditorForDay(CalendarDay day)
    {
        SelectDay(day);
        OpenEventEditor(day);
    }

    public void OpenEditorForSelectedDate() => OpenEventEditor(null);

    public void RefreshForToday()
    {
        var today = DateTime.Today;
        if (_lastSeenDate == today)
        {
            return;
        }

        _lastSeenDate = today;
        OnPropertyChanged(nameof(IsDisplayingCurrentMonth));
        BuildCalendar();
    }

    public void EnterInteractionMode()
    {
        ClickThrough = false;
        IsLocked = false;
    }

    public void ToggleClickThrough() => ClickThrough = !ClickThrough;

    private void CloseEventEditor()
    {
        IsEditorOpen = false;
        RestoreDesktopIdleMode();
    }

    private void ToggleDdayList()
    {
        var willOpen = !IsDdayListOpen && HasUpcomingDdays;
        if (willOpen && (ClickThrough || IsLocked))
        {
            EnterInteractionMode();
        }

        IsEditorOpen = false;
        IsSettingsOpen = false;
        IsTrashOpen = false;
        IsMonthPickerOpen = false;
        IsDdayListOpen = willOpen;
        if (!willOpen)
        {
            RestoreDesktopIdleMode();
        }
    }

    private void CloseDdayList()
    {
        IsDdayListOpen = false;
        RestoreDesktopIdleMode();
    }

    private void OpenDdayEvent(object? parameter)
    {
        if (parameter is not DdayItem item)
        {
            return;
        }

        if (ClickThrough || IsLocked)
        {
            EnterInteractionMode();
        }

        IsDdayListOpen = false;
        var date = item.Event.StartsAt.Date;
        _displayMonth = new DateTime(date.Year, date.Month, 1);
        _selectedDate = date;
        OnPropertyChanged(nameof(MonthTitle));
        OnPropertyChanged(nameof(MonthSubtitle));
        OnPropertyChanged(nameof(SelectedDateTitle));
        OnPropertyChanged(nameof(HeaderDateTitle));
        OnPropertyChanged(nameof(IsDisplayingCurrentMonth));
        BuildCalendar();
        EditEvent(item.Event);
        IsEditorOpen = true;
    }

    private void RestoreDesktopIdleMode()
    {
        if (!DesktopMode)
        {
            return;
        }

        IsLocked = true;
        ClickThrough = true;
    }

    private void TryInitializeStorage()
    {
        try
        {
            _calendarRepository.Initialize();
            _calendarRepository.PurgeDeletedBefore(DateTime.UtcNow.AddDays(-30));
            _storageReady = true;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            StorageMessage = "로컬 일정 저장소를 열지 못했습니다.";
        }
    }

    private void ChangeMonth(int offset)
    {
        _displayMonth = _displayMonth.AddMonths(offset);
        _selectedDate = _displayMonth;
        IsMonthPickerOpen = false;
        OnPropertyChanged(nameof(MonthTitle));
        OnPropertyChanged(nameof(MonthSubtitle));
        OnPropertyChanged(nameof(SelectedDateTitle));
        OnPropertyChanged(nameof(HeaderDateTitle));
        OnPropertyChanged(nameof(IsDisplayingCurrentMonth));
        BuildCalendar();
    }

    private void GoToToday()
    {
        _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _selectedDate = DateTime.Today;
        IsMonthPickerOpen = false;
        OnPropertyChanged(nameof(MonthTitle));
        OnPropertyChanged(nameof(MonthSubtitle));
        OnPropertyChanged(nameof(SelectedDateTitle));
        OnPropertyChanged(nameof(HeaderDateTitle));
        OnPropertyChanged(nameof(IsDisplayingCurrentMonth));
        BuildCalendar();
    }

    private void SelectDay(object? parameter)
    {
        if (parameter is not CalendarDay day)
        {
            return;
        }

        _selectedDate = day.Date;
        foreach (var calendarDay in Days)
        {
            calendarDay.IsSelected = calendarDay.Date == _selectedDate;
        }

        OnPropertyChanged(nameof(SelectedDateTitle));
        OnPropertyChanged(nameof(HeaderDateTitle));
        RefreshSelectedDateEvents();
    }

    private void OpenEventEditor(object? parameter)
    {
        if (ClickThrough || IsLocked)
        {
            EnterInteractionMode();
        }

        if (parameter is CalendarDay day)
        {
            SelectDay(day);
        }

        IsSettingsOpen = false;
        IsTrashOpen = false;
        IsMonthPickerOpen = false;
        IsDdayListOpen = false;
        BeginNewEvent();
        IsEditorOpen = true;
    }

    private void BeginNewEvent()
    {
        _editingEventId = null;
        _editingCreatedAt = default;
        EditorDate = _selectedDate;
        EventTitle = string.Empty;
        EventNotes = string.Empty;
        EventStartTime = "09:00";
        EventEndTime = "10:00";
        IsAllDay = true;
        IsEventCompleted = false;
        IsEventDday = false;
        _selectedEventColor = EventColorOptions[0];
        OnPropertyChanged(nameof(SelectedEventColor));
        UpdateEditorDayColor();
        EditorMessage = null;
        OnPropertyChanged(nameof(IsEditingExisting));
        OnPropertyChanged(nameof(EditorHeading));
    }

    private void EditEvent(object? parameter)
    {
        if (parameter is not CalendarEvent calendarEvent)
        {
            return;
        }

        _editingEventId = calendarEvent.Id;
        _editingCreatedAt = calendarEvent.CreatedAt;
        EditorDate = calendarEvent.StartsAt.Date;
        EventTitle = calendarEvent.Title;
        EventNotes = calendarEvent.Notes ?? string.Empty;
        EventStartTime = calendarEvent.StartsAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        EventEndTime = calendarEvent.EndsAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        IsAllDay = calendarEvent.IsAllDay;
        IsEventCompleted = calendarEvent.IsCompleted;
        IsEventDday = calendarEvent.IsDday;
        _selectedEventColor = VegaColorPalette.Event(calendarEvent.ColorKey);
        OnPropertyChanged(nameof(SelectedEventColor));
        UpdateEditorDayColor();
        EditorMessage = null;
        OnPropertyChanged(nameof(IsEditingExisting));
        OnPropertyChanged(nameof(EditorHeading));
    }

    private void SaveEvent()
    {
        var title = EventTitle.Trim();
        if (title.Length == 0)
        {
            EditorMessage = "일정 제목을 입력해 주세요.";
            return;
        }

        var startsAt = EditorDate.Date;
        var endsAt = startsAt.AddDays(1);

        var now = DateTime.UtcNow;
        var calendarEvent = new CalendarEvent
        {
            Id = _editingEventId ?? Guid.NewGuid(),
            Title = title,
            Notes = ShowEventNotes || _editingEventId.HasValue
                ? string.IsNullOrWhiteSpace(EventNotes) ? null : EventNotes.Trim()
                : null,
            StartsAt = startsAt,
            EndsAt = endsAt,
            IsAllDay = true,
            ColorKey = SelectedEventColor.Key,
            IsCompleted = IsEventCompleted,
            IsDday = IsEventDday,
            CreatedAt = _editingEventId.HasValue ? _editingCreatedAt : now,
            UpdatedAt = now
        };

        try
        {
            PersistSelectedDayColor();
            _calendarRepository.Save(calendarEvent);
            _selectedDate = EditorDate.Date;
            LoadCalendarEvents();
            IsEditorOpen = false;
            RestoreDesktopIdleMode();
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            EditorMessage = "일정을 저장하지 못했습니다.";
        }
    }

    private void DeleteEvent()
    {
        if (_editingEventId is not Guid id)
        {
            return;
        }

        try
        {
            _calendarRepository.Delete(id);
            LoadCalendarEvents();
            IsEditorOpen = false;
            StartUndoDelete(id, EventTitle.Trim());
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            EditorMessage = "일정을 삭제하지 못했습니다.";
        }
    }

    private void SaveDayColorOnly()
    {
        try
        {
            PersistSelectedDayColor();
            IsEditorOpen = false;
            RestoreDesktopIdleMode();
            StorageMessage = null;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            EditorMessage = "날짜 셀 색상을 저장하지 못했습니다.";
        }
    }

    private void StartUndoDelete(Guid eventId, string title)
    {
        _undoDeleteCancellation?.Cancel();
        _undoDeleteCancellation?.Dispose();
        _undoDeleteCancellation = new CancellationTokenSource();
        _undoDeletedEventId = eventId;
        UndoDeleteMessage = $"'{title}' 삭제됨";
        _ = ExpireUndoDeleteAsync(_undoDeleteCancellation.Token);
    }

    private async Task ExpireUndoDeleteAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(8), cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        _undoDeletedEventId = null;
        UndoDeleteMessage = null;
        if (!IsEditorOpen && !IsSettingsOpen && !IsTrashOpen)
        {
            RestoreDesktopIdleMode();
        }
    }

    private void UndoDelete()
    {
        if (_undoDeletedEventId is not Guid eventId)
        {
            return;
        }

        try
        {
            _calendarRepository.Restore(eventId);
            _undoDeleteCancellation?.Cancel();
            _undoDeletedEventId = null;
            UndoDeleteMessage = null;
            LoadCalendarEvents();
            if (!IsEditorOpen && !IsSettingsOpen && !IsTrashOpen)
            {
                RestoreDesktopIdleMode();
            }
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            BackupMessage = "삭제한 일정을 복구하지 못했습니다.";
            _ = ClearBackupMessageLaterAsync(BackupMessage);
        }
    }

    private void ToggleSettings()
    {
        var willOpen = !IsSettingsOpen;
        if (willOpen && (ClickThrough || IsLocked))
        {
            EnterInteractionMode();
        }

        IsEditorOpen = false;
        IsTrashOpen = false;
        IsMonthPickerOpen = false;
        IsDdayListOpen = false;
        IsSettingsOpen = willOpen;
        if (willOpen)
        {
            LoadInstalledFonts();
        }

        if (!willOpen)
        {
            RestoreDesktopIdleMode();
        }
    }

    private void OpenTrash()
    {
        if (ClickThrough || IsLocked)
        {
            EnterInteractionMode();
        }

        IsEditorOpen = false;
        IsSettingsOpen = false;
        IsMonthPickerOpen = false;
        IsDdayListOpen = false;
        LoadDeletedEvents();
        IsTrashOpen = true;
    }

    private void CloseTrash()
    {
        IsTrashOpen = false;
        RestoreDesktopIdleMode();
    }

    private void LoadDeletedEvents()
    {
        DeletedEvents.Clear();
        try
        {
            foreach (var calendarEvent in _calendarRepository.GetDeletedSince(DateTime.UtcNow.AddDays(-30)))
            {
                DeletedEvents.Add(calendarEvent);
            }

            StorageMessage = null;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            StorageMessage = "최근 삭제 항목을 불러오지 못했습니다.";
        }

        OnPropertyChanged(nameof(HasDeletedEvents));
    }

    private void RestoreDeletedEvent(object? parameter)
    {
        if (parameter is not CalendarEvent calendarEvent)
        {
            return;
        }

        try
        {
            _calendarRepository.Restore(calendarEvent.Id);
            DeletedEvents.Remove(calendarEvent);
            OnPropertyChanged(nameof(HasDeletedEvents));
            LoadCalendarEvents();
            BackupMessage = "일정을 복구했습니다.";
            _ = ClearBackupMessageLaterAsync(BackupMessage);
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            BackupMessage = "일정을 복구하지 못했습니다.";
            _ = ClearBackupMessageLaterAsync(BackupMessage);
        }
    }

    private void TogglePlacementMode()
    {
        if (IsLocked)
        {
            EnterInteractionMode();
            return;
        }

        IsLocked = true;
        if (DesktopMode)
        {
            ClickThrough = true;
        }
    }

    private void CreateBackup()
    {
        try
        {
            if (!_storageReady || !_settingsService.Save(_settings)) throw new IOException("저장소 또는 설정에 접근할 수 없습니다.");
            var backupPath = _backupService.CreateBackup();
            BackupMessage = $"백업 완료 · {Path.GetFileName(backupPath)}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException)
        {
            BackupMessage = "백업을 만들지 못했습니다. 문서 폴더 권한을 확인해 주세요.";
        }

        _ = ClearBackupMessageLaterAsync(BackupMessage);
    }

    private void ChooseAndRestoreBackup()
    {
        var dialog = new WpfOpenFileDialog
        {
            Title = "VEGA 백업 복원",
            Filter = "VEGA 백업 (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var result = _backupService.RestoreBackup(dialog.FileName);
            _calendarRepository.Initialize();
            _calendarRepository.PurgeDeletedBefore(DateTime.UtcNow.AddDays(-30));
            _storageReady = true;
            LoadCalendarEvents();
            IsSettingsOpen = false;
            BackupMessage = result.SettingsRestored
                ? "복원 완료 · 설정은 VEGA를 다시 열면 적용됩니다."
                : "일정 복원이 완료되었습니다.";
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or InvalidDataException
                                           or JsonException
                                           or SqliteException)
        {
            BackupMessage = "복원하지 못했습니다. 올바른 VEGA 백업인지 확인해 주세요.";
        }

        _ = ClearBackupMessageLaterAsync(BackupMessage, TimeSpan.FromSeconds(7));
    }

    private void ConfigureAutomaticBackup()
    {
        try
        {
            if (AutomaticBackupHours == 0)
            {
                _automaticBackupScheduler.Configure(null, null);
                if (BackupMessage == "자동 백업에 실패했습니다. 5분 후 다시 시도합니다.") BackupMessage = null;
                AutomaticBackupStatus = "자동 백업 사용 안 함";
                return;
            }
            var last = _backupService.GetLatestAutomaticBackupTime();
            _automaticBackupScheduler.Configure(TimeSpan.FromHours(AutomaticBackupHours), last);
            AutomaticBackupStatus = last.HasValue
                ? $"최근 자동 백업: {last.Value.ToLocalTime():yyyy-MM-dd HH:mm}" : "자동 백업 대기 중";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _automaticBackupScheduler.Configure(AutomaticBackupHours == 0 ? null : TimeSpan.FromHours(AutomaticBackupHours), null);
            AutomaticBackupStatus = "자동 백업 상태를 확인하지 못했습니다.";
            BackupMessage = AutomaticBackupStatus;
        }
    }

    private bool WriteAutomaticBackup()
    {
        try
        {
            if (!_storageReady)
            {
                TryInitializeStorage();
                if (_storageReady) LoadCalendarEvents();
            }
            if (!_storageReady || !_settingsService.Save(_settings)) throw new IOException("저장소 또는 설정에 접근할 수 없습니다.");
            _backupService.CreateAutomaticBackup();
            AutomaticBackupStatus = $"최근 자동 백업: {DateTime.Now:yyyy-MM-dd HH:mm}";
            if (BackupMessage == "자동 백업에 실패했습니다. 5분 후 다시 시도합니다.") BackupMessage = null;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException)
        {
            AutomaticBackupStatus = "자동 백업에 실패했습니다. 5분 후 다시 시도합니다.";
            BackupMessage = AutomaticBackupStatus;
            return false;
        }
    }

    private async Task ClearBackupMessageLaterAsync(string? currentMessage, TimeSpan? delay = null)
    {
        await Task.Delay(delay ?? TimeSpan.FromSeconds(4));
        if (BackupMessage == currentMessage)
        {
            BackupMessage = null;
        }
    }

    private void LoadInstalledFonts()
    {
        if (_fontsLoaded)
        {
            return;
        }

        var fonts = Fonts.SystemFontFamilies
            .OrderBy(font => font.Source, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        var installedSelection = ResolveInstalledFont(fonts, _selectedFont.Source);
        var installedMenuSelection = ResolveInstalledFont(fonts, _selectedMenuFont.Source);
        var installedCalendarSelection = ResolveInstalledFont(fonts, _selectedCalendarFont.Source);

        InstalledFonts.Clear();
        foreach (var font in fonts)
        {
            InstalledFonts.Add(font);
        }

        _fontsLoaded = true;
        _selectedFont = installedSelection;
        _selectedMenuFont = installedMenuSelection;
        _selectedCalendarFont = installedCalendarSelection;
        _settings.FontFamily = installedSelection.Source;
        _settings.MenuFontFamily = installedMenuSelection.Source;
        _settings.CalendarFontFamily = installedCalendarSelection.Source;
        OnPropertyChanged(nameof(SelectedFont));
        OnPropertyChanged(nameof(SelectedMenuFont));
        OnPropertyChanged(nameof(SelectedCalendarFont));
        _settingsService.Save(_settings);
    }

    private void AddInitialFont(FontFamily font)
    {
        if (InstalledFonts.All(item => !string.Equals(item.Source, font.Source, StringComparison.OrdinalIgnoreCase)))
        {
            InstalledFonts.Add(font);
        }
    }

    private static FontFamily ResolveInstalledFont(IEnumerable<FontFamily> fonts, string source) =>
        fonts.FirstOrDefault(font => string.Equals(font.Source, source, StringComparison.OrdinalIgnoreCase))
        ?? fonts.FirstOrDefault(font => font.Source == "Segoe UI Variable")
        ?? fonts.FirstOrDefault(font => font.Source == "Segoe UI")
        ?? WpfSystemFonts.MessageFontFamily;

    private void BuildCalendar()
    {
        Days.Clear();

        var offsetFromSunday = (int)_displayMonth.DayOfWeek;
        var firstVisibleDate = _displayMonth.AddDays(-offsetFromSunday);

        for (var index = 0; index < 42; index++)
        {
            var date = firstVisibleDate.AddDays(index);
            Days.Add(new CalendarDay(date, date.Month == _displayMonth.Month)
            {
                IsSelected = date == _selectedDate
            });
        }

        LoadCalendarEvents(invalidateDdays: false);
    }

    private void LoadCalendarEvents(bool invalidateDdays = true)
    {
        _ddayCacheDirty |= invalidateDdays;
        if (Days.Count == 0)
        {
            return;
        }

        try
        {
            if (!_storageReady)
            {
                _calendarRepository.Initialize();
                _calendarRepository.PurgeDeletedBefore(DateTime.UtcNow.AddDays(-30));
                _storageReady = true;
            }
            var rangeStart = Days[0].Date;
            var rangeEnd = Days[^1].Date.AddDays(1);
            _visibleEvents = _calendarRepository.GetForRange(rangeStart, rangeEnd);
            _dayStyles = new Dictionary<DateTime, string>(
                _calendarRepository.GetDayStylesForRange(rangeStart, rangeEnd));
            _loadedStyleRangeStart = rangeStart;
            _loadedStyleRangeEnd = rangeEnd;

            RefreshDayAppearances();

            foreach (var day in Days)
            {
                var dayEnd = day.Date.AddDays(1);
                day.SetEvents(_visibleEvents.Where(item => item.StartsAt < dayEnd && item.EndsAt > day.Date));
            }

            RefreshSelectedDateEvents();
            RefreshUpcomingDdays();
            StorageMessage = null;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            _ddayCacheDirty = true;
            SetUpcomingDdays([]);
            StorageMessage = "저장된 일정을 불러오지 못했습니다.";
        }
    }

    private void RefreshUpcomingDdays()
    {
        var today = DateTime.Today;
        if (!_ddayCacheDirty && _ddayCacheDate == today)
        {
            return;
        }

        SetUpcomingDdays(_calendarRepository.GetUpcomingDdayEvents(today));
        _ddayCacheDate = today;
        _ddayCacheDirty = false;
    }

    private void SetUpcomingDdays(IReadOnlyList<CalendarEvent> calendarEvents)
    {
        UpcomingDdays.Clear();
        var today = DateTime.Today;
        foreach (var calendarEvent in calendarEvents)
        {
            UpcomingDdays.Add(new DdayItem(calendarEvent, (calendarEvent.StartsAt.Date - today).Days));
        }

        if (UpcomingDdays.Count == 0)
        {
            IsDdayListOpen = false;
        }

        OnPropertyChanged(nameof(NearestDday));
        OnPropertyChanged(nameof(HasUpcomingDdays));
        OnPropertyChanged(nameof(AdditionalDdayLabel));
    }

    private void RefreshSelectedDateEvents()
    {
        var selectedDateEnd = _selectedDate.AddDays(1);
        var index = 0;
        foreach (var calendarEvent in _visibleEvents
                     .Where(item => item.StartsAt < selectedDateEnd && item.EndsAt > _selectedDate)
                     .OrderBy(item => item.IsCompleted ? 1 : 0)
                     .ThenBy(item => item.StartsAt)
                     .ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            if (index >= SelectedDateEvents.Count || SelectedDateEvents[index].Id != calendarEvent.Id)
            {
                var existingIndex = -1;
                for (var candidate = index + 1; candidate < SelectedDateEvents.Count; candidate++)
                {
                    if (SelectedDateEvents[candidate].Id == calendarEvent.Id)
                    {
                        existingIndex = candidate;
                        break;
                    }
                }

                if (existingIndex >= 0)
                {
                    SelectedDateEvents.Move(existingIndex, index);
                }
                else
                {
                    SelectedDateEvents.Insert(index, calendarEvent);
                }
            }

            if (SelectedDateEvents[index] != calendarEvent)
            {
                SelectedDateEvents[index] = calendarEvent;
            }
            index++;
        }
        while (SelectedDateEvents.Count > index)
        {
            SelectedDateEvents.RemoveAt(SelectedDateEvents.Count - 1);
        }
    }

    private void RefreshDayAppearances()
    {
        foreach (var day in Days)
        {
            var holiday = ShowKoreanHolidays
                ? _holidayService.GetHoliday(day.Date, ShowSubstituteHolidays)
                : null;
            var observance = ShowKoreanObservances ? _observanceService.GetObservance(day.Date) : null;
            _dayStyles.TryGetValue(day.Date, out var customColorKey);
            day.SetAppearance(
                holiday,
                observance,
                customColorKey,
                SelectedSundayCellColor.Key,
                SelectedSaturdayCellColor.Key);
        }
    }

    private void ToggleMonthPicker()
    {
        if (ClickThrough || IsLocked)
        {
            EnterInteractionMode();
        }

        JumpYear = _displayMonth.Year;
        IsEditorOpen = false;
        IsSettingsOpen = false;
        IsTrashOpen = false;
        IsDdayListOpen = false;
        IsMonthPickerOpen = !IsMonthPickerOpen;
    }

    private void ChangeJumpYear(object? parameter)
    {
        if (parameter is int offset)
        {
            JumpYear += offset;
            return;
        }

        if (int.TryParse(parameter?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            JumpYear += parsed;
        }
    }

    private void SelectJumpMonth(object? parameter)
    {
        var month = parameter switch
        {
            MonthOption option => option.Number,
            int value => value,
            _ when int.TryParse(parameter?.ToString(), out var parsed) => parsed,
            _ => 0
        };

        if (month is < 1 or > 12)
        {
            return;
        }

        _displayMonth = new DateTime(JumpYear, month, 1);
        _selectedDate = _displayMonth;
        IsMonthPickerOpen = false;
        OnPropertyChanged(nameof(MonthTitle));
        OnPropertyChanged(nameof(MonthSubtitle));
        OnPropertyChanged(nameof(SelectedDateTitle));
        OnPropertyChanged(nameof(HeaderDateTitle));
        OnPropertyChanged(nameof(IsDisplayingCurrentMonth));
        BuildCalendar();
    }

    private void ToggleEventCompletion(object? parameter)
    {
        if (parameter is not CalendarEvent calendarEvent)
        {
            return;
        }

        try
        {
            _calendarRepository.Save(new CalendarEvent
            {
                Id = calendarEvent.Id,
                Title = calendarEvent.Title,
                Notes = calendarEvent.Notes,
                StartsAt = calendarEvent.StartsAt,
                EndsAt = calendarEvent.EndsAt,
                IsAllDay = calendarEvent.IsAllDay,
                ColorKey = calendarEvent.ColorKey,
                IsCompleted = !calendarEvent.IsCompleted,
                IsDday = calendarEvent.IsDday,
                CreatedAt = calendarEvent.CreatedAt,
                UpdatedAt = DateTime.UtcNow
            });
            LoadCalendarEvents();
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            EditorMessage = "완료 상태를 저장하지 못했습니다.";
        }
    }

    private void UpdateEditorDayColor()
    {
        var date = EditorDate.Date;
        var isInLoadedRange = _loadedStyleRangeStart.HasValue &&
                              _loadedStyleRangeEnd.HasValue &&
                              date >= _loadedStyleRangeStart.Value &&
                              date < _loadedStyleRangeEnd.Value;
        if (!_dayStyles.TryGetValue(date, out var colorKey) && !isInLoadedRange)
        {
            try
            {
                colorKey = _calendarRepository
                    .GetDayStylesForRange(EditorDate.Date, EditorDate.Date.AddDays(1))
                    .GetValueOrDefault(EditorDate.Date);
            }
            catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
            {
                colorKey = null;
            }
        }

        _selectedDayColor = VegaColorPalette.Cell(colorKey);
        _editorOriginalDayColorKey = _selectedDayColor.Key;
        OnPropertyChanged(nameof(SelectedDayColor));
    }

    private void PersistSelectedDayColor()
    {
        var colorKey = SelectedDayColor.Key;
        if (string.Equals(colorKey, _editorOriginalDayColorKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _calendarRepository.SaveDayStyle(EditorDate, colorKey);
        if (string.Equals(colorKey, "None", StringComparison.OrdinalIgnoreCase))
        {
            _dayStyles.Remove(EditorDate.Date);
        }
        else
        {
            _dayStyles[EditorDate.Date] = colorKey;
        }

        _editorOriginalDayColorKey = colorKey;
        RefreshDayAppearances();
    }

    private static bool TryParseTime(string value, out TimeSpan result)
    {
        if (TimeSpan.TryParse(value, CultureInfo.CurrentCulture, out result) &&
            result >= TimeSpan.Zero &&
            result < TimeSpan.FromDays(1))
        {
            return true;
        }

        result = default;
        return false;
    }

    private void NotifyPlacementModeChanged()
    {
        OnPropertyChanged(nameof(PlacementModeLabel));
        OnPropertyChanged(nameof(PlacementModeIcon));
        OnPropertyChanged(nameof(PlacementModeToolTip));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
