namespace HaruCalendar.Services;

internal sealed class TrayIconService : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.ToolStripMenuItem _clickThroughItem;
    private readonly System.Drawing.Icon? _appIcon;

    public TrayIconService(Action enterInteractionMode, Action toggleClickThrough, Action exit)
    {
        var openItem = new System.Windows.Forms.ToolStripMenuItem("VEGA 열기 / 조작 모드");
        openItem.Click += (_, _) => enterInteractionMode();

        _clickThroughItem = new System.Windows.Forms.ToolStripMenuItem("클릭 통과");
        _clickThroughItem.Click += (_, _) => toggleClickThrough();

        var exitItem = new System.Windows.Forms.ToolStripMenuItem("VEGA 종료");
        exitItem.Click += (_, _) => exit();

        var contextMenu = new System.Windows.Forms.ContextMenuStrip();
        contextMenu.Items.Add(openItem);
        contextMenu.Items.Add(_clickThroughItem);
        contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        contextMenu.Items.Add(exitItem);

        _appIcon = LoadApplicationIcon();
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "VEGA - Visual Event & Guidance Assistant",
            Icon = _appIcon ?? System.Drawing.SystemIcons.Application,
            ContextMenuStrip = contextMenu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => enterInteractionMode();
    }

    public void SetClickThroughChecked(bool enabled) => _clickThroughItem.Checked = enabled;

    public void RefreshIcon()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Visible = true;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _appIcon?.Dispose();
    }

    private static System.Drawing.Icon? LoadApplicationIcon()
    {
        var executablePath = Environment.ProcessPath;
        return string.IsNullOrWhiteSpace(executablePath)
            ? null
            : System.Drawing.Icon.ExtractAssociatedIcon(executablePath);
    }
}
