using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NebulaMediaManager.Core;

namespace NebulaMediaManager;

/// <summary>Tema, tepsi simgesi ve kapanış davranışı.</summary>
public sealed partial class MainWindow
{
    private readonly RadioMenuFlyoutItem[] _themeItems = new[] { "Sistem", "Açık", "Koyu" }
        .Select(t => new RadioMenuFlyoutItem { Text = t, GroupName = "tema" }).ToArray();
    private TrayIcon _tray = null!;
    private TrayPanel _trayPanel = null!;
    private bool _exiting;

    private AppBarButton BuildThemeButton()
    {
        var menu = new MenuFlyout();
        for (int i = 0; i < _themeItems.Length; i++)
        {
            var theme = (AppTheme)i;
            _themeItems[i].Click += (_, _) => SetTheme(theme);
            menu.Items.Add(_themeItems[i]);
        }
        return new AppBarButton { Label = "Tema", Icon = new FontIcon { Glyph = "\uE793" }, Flyout = menu };
    }

    private void InitializeShell()
    {
        var icon = Path.Combine(AppContext.BaseDirectory, "app.ico");
        AppWindow.SetIcon(icon);
        _trayPanel = new TrayPanel(ShowWindow, () => { ShowWindow(); Run(PickFilesAsync); }, StartProcessing, () => _cts?.Cancel(),
            SetTheme, () => { ShowWindow(); Run(ShowSettingsAsync); }, () => Run(ExitAsync));
        _tray = new TrayIcon(WinRT.Interop.WindowNative.GetWindowHandle(this), icon, Title, () => _trayPanel.Toggle(_tray.Bounds));
        ApplyTheme();
        UpdateTray("Hazır", null);
        AppWindow.Closing += (_, e) =>
        {
            if (_exiting) return;
            e.Cancel = true;
            if (_settings.CloseToTray) AppWindow.Hide();
            else Run(ExitAsync);
        };
    }

    private void SetTheme(AppTheme theme)
    {
        _settings.Theme = theme;
        _settings.Save();
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        var theme = _settings.Theme;
        _root.RequestedTheme = (ElementTheme)theme;
        AppWindow.TitleBar.PreferredTheme = theme switch
            { AppTheme.Light => TitleBarTheme.Light, AppTheme.Dark => TitleBarTheme.Dark, _ => TitleBarTheme.UseDefaultAppMode };
        for (int i = 0; i < _themeItems.Length; i++) _themeItems[i].IsChecked = i == (int)theme;
        _trayPanel.ApplyTheme(theme);
    }

    private void UpdateTray(string status, double? progress)
    {
        _trayPanel.Update(status, progress);
        _tray.SetTip($"{Title}\n{status}");
    }

    /// <summary>Pencereyi tepsiden geri getirir; ikinci kez açılan uygulama da buraya yönlenir.</summary>
    public void ShowWindow()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } p) p.Restore();
        TrayIcon.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    public void Open(IEnumerable<string> files)
    {
        ShowWindow();
        Run(() => AddAsync(files));
    }

    private async Task ExitAsync()
    {
        // Yarım dosyanın silinmesi beklenir.
        _cts?.Cancel();
        if (_running is { IsCompleted: false } running) await running;
        _exiting = true;
        _tray.Dispose();
        _trayPanel.Close();
        Application.Current.Exit();
    }
}
