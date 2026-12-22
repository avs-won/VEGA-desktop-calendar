using System.Windows;
using HaruCalendar.Models;

namespace HaruCalendar.Views;

public partial class SettingsPanel : System.Windows.Controls.UserControl
{
    public SettingsPanel()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (Window.GetWindow(this) is not MainWindow window) return;
            ShowShortcuts(window.Shortcuts);
            ShortcutMessage.Text = window.ShortcutStatus;
        };
    }

    private void ShowShortcuts(ShortcutSettings shortcuts)
    {
        NewEventKey.Text = shortcuts.NewEvent;
        TodayKey.Text = shortcuts.Today;
        SettingsKey.Text = shortcuts.Settings;
        ActivateKey.Text = shortcuts.Activate;
    }

    private void ApplyShortcuts_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var shortcuts = new ShortcutSettings
        {
            NewEvent = NewEventKey.Text, Today = TodayKey.Text,
            Settings = SettingsKey.Text, Activate = ActivateKey.Text
        };
        if (window.ApplyShortcuts(shortcuts, out var message)) ShowShortcuts(window.Shortcuts);
        ShortcutMessage.Text = message;
    }

    private void ResetShortcuts_Click(object sender, RoutedEventArgs e)
    {
        ShowShortcuts(new ShortcutSettings());
        ShortcutMessage.Text = "기본값을 불러왔습니다. 저장하려면 단축키 적용을 누르세요.";
    }
}
