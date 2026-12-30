using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>Tema, tepsi simgesi ve kapanış davranışı.</summary>
public sealed partial class MainWindow
{
    private TrayIcon _tray = null!;
    private TrayPanel _trayPanel = null!;
    private bool _exiting;

    private void InitializeShell()
    {
        var icon = Path.Combine(AppContext.BaseDirectory, "app.ico");
        AppWindow.SetIcon(icon);
        _trayPanel = new TrayPanel(ShowWindow, InWindow(PickFilesAsync), InWindow(PickFolderAsync), StartProcessing, () => _cts?.Cancel(),
            InWindow(ShowSpeedReportAsync), InWindow(ShowOutputAsync), SetTheme, InWindow(ShowSettingsAsync), () => Run(ExitAsync));
        Action InWindow(Func<Task> action) => () => { ShowWindow(); Run(action); };
        _tray = new TrayIcon(WinRT.Interop.WindowNative.GetWindowHandle(this), icon, BuildInfo.Product, ShowWindow, () => _trayPanel.Toggle(_tray.Bounds));
        UpdateTray(T("Hazır"), null);
        double scale = TrayIcon.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = (int)Math.Min(1280 * scale, work.Width * 0.95), height = (int)Math.Min(860 * scale, work.Height * 0.95);
        AppWindow.MoveAndResize(new(work.X + (work.Width - width) / 2, work.Y + (work.Height - height) / 2, width, height));
        if (AppWindow.Presenter is OverlappedPresenter window)
            (window.PreferredMinimumWidth, window.PreferredMinimumHeight) = ((int)(640 * scale), (int)(560 * scale));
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
        _theme.Show(theme);
        _trayPanel.ApplyTheme(theme);
    }

    private void UpdateTray(string status, double? progress)
    {
        _trayPanel.Update(status, progress);
        _tray.SetTip($"{BuildInfo.Product}\n{status}");
    }

    private void SetLanguage(string language)
    {
        if (language == _settings.Language) return;
        _settings.Language = language;
        _settings.Save();
        Use(language);
        foreach (var i in _items) i.Relocalize();
        _trayPanel.Build();
        BuildView(); // temayı da yeniden uygular
        UpdateTray(T("Hazır"), null);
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
