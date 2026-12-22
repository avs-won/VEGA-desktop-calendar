using System.Windows.Threading;

namespace HaruCalendar.Services;

/// <summary>Runs periodic backups only while VEGA is running; overdue work runs on startup.</summary>
internal sealed class AutomaticBackupScheduler : IDisposable
{
    private readonly Func<bool> _createBackup;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private readonly TimeSpan _retryDelay;
    private TimeSpan? _interval;
    private DateTimeOffset? _lastBackup;

    public AutomaticBackupScheduler(Func<bool> createBackup, TimeSpan? retryDelay = null)
    {
        _createBackup = createBackup;
        _retryDelay = retryDelay ?? TimeSpan.FromMinutes(5);
        if (_retryDelay <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(retryDelay));
        _timer.Tick += OnTick;
    }

    public void Configure(TimeSpan? interval, DateTimeOffset? lastBackup)
    {
        if (interval is { } duration && duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval));
        _interval = interval;
        _lastBackup = lastBackup;
        Schedule();
    }

    internal static TimeSpan GetDelay(TimeSpan interval, DateTimeOffset? lastBackup, DateTimeOffset now)
    {
        var delay = lastBackup.HasValue ? lastBackup.Value + interval - now : TimeSpan.Zero;
        return delay <= TimeSpan.Zero ? TimeSpan.FromMilliseconds(1) : delay;
    }

    private void Schedule()
    {
        _timer.Stop();
        if (_interval is not { } interval) return;
        _timer.Interval = GetDelay(interval, _lastBackup, DateTimeOffset.UtcNow);
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _timer.Stop();
        if (_interval is null) return;
        // Clock changes and resume from sleep can make an existing timer fire early.
        var remaining = GetDelay(_interval.Value, _lastBackup, DateTimeOffset.UtcNow);
        if (remaining > TimeSpan.FromMilliseconds(1)) { Schedule(); return; }
        if (_createBackup())
        {
            _lastBackup = DateTimeOffset.UtcNow;
            Schedule();
        }
        else
        {
            _timer.Interval = _retryDelay;
            _timer.Start();
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}
