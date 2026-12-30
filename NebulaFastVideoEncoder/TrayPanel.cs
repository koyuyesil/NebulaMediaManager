using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NebulaFastVideoEncoder.Core;
using Windows.Foundation;
using Windows.Graphics;

namespace NebulaFastVideoEncoder;

/// <summary>Tepsi simgesine sağ tıklayınca açılan küçük panel. Odak kaybedince gizlenir. Görünüm TrayPanel.Designer.cs içindedir.</summary>
internal sealed partial class TrayPanel : Window
{
    private DateTime _hiddenAt, _shownAt;

    private readonly Action _connect;

    public TrayPanel(Action show, Action addFiles, Action addFolder, Action start, Action cancel, Action speedReport, Action output,
        Action<AppTheme> setTheme, Action settings, Action exit)
    {
        _connect = () =>
        {
            Connect(_show, show);
            Connect(_addFiles, addFiles);
            Connect(_addFolder, addFolder);
            Connect(_start, start);
            Connect(_cancel, cancel);
            Connect(_speedReport, speedReport);
            Connect(_output, output);
            Connect(_settings, settings);
            Connect(_exit, exit);
            _theme.Selected += setTheme;
            TrayLook.HandleKeys(_root, AppWindow.Hide, key => key switch
            {
                '1' => _addFiles, '2' => _addFolder, '3' => _start.Visibility == Visibility.Visible ? _start : _cancel, '4' => _speedReport,
                'G' => _show, 'O' => _output, 'A' => _settings, 'Q' => _exit, _ => null,
            });
        };
        Build();
        var presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(WinRT.Interop.WindowNative.GetWindowHandle(this), 33, ref round, sizeof(int));

        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated) return;
            // Açılırken odak bir an başka pencereye kayabilir; panel hemen kapanmasın, odağı yeniden istesin.
            if (DateTime.UtcNow - _shownAt < TimeSpan.FromMilliseconds(500)) { RetryFocus(); return; }
            _hiddenAt = DateTime.UtcNow;
            AppWindow.Hide();
        };
    }

    /// <summary>Görünümü kurar; dil değişince yeniden çağrılır.</summary>
    public void Build()
    {
        InitializeComponent();
        _connect();
    }

    public void ApplyTheme(AppTheme theme)
    {
        _root.RequestedTheme = (ElementTheme)theme;
        _theme.Show(theme);
    }

    public void Update(string status, double? progress)
    {
        _status.Text = status;
        // İş sürerken pencerede kapalı olan işlemler burada da kapalıdır.
        foreach (var button in new[] { _addFiles, _addFolder, _speedReport, _output, _settings }) button.IsEnabled = progress is null;
        _progress.Visibility = _cancel.Visibility = progress is null ? Visibility.Collapsed : Visibility.Visible;
        _start.Visibility = progress is null ? Visibility.Visible : Visibility.Collapsed;
        _progress.Value = progress ?? 0;
        if (AppWindow.IsVisible) Fit(null);
    }

    public void Toggle(RectInt32? icon)
    {
        // Açıkken simgeye basmak önce odağı düşürüp paneli gizler; aynı tıklama yeniden açmamalı.
        if (AppWindow.IsVisible || DateTime.UtcNow - _hiddenAt < TimeSpan.FromMilliseconds(250)) { AppWindow.Hide(); return; }
        _shownAt = DateTime.UtcNow;
        Fit(icon);
        AppWindow.Show(true);
        Activate();
        Fit(icon); // ilk açılışta ölçüler pencere yüklendikten sonra kesinleşir
        TakeFocus();
        _addFiles.Focus(FocusState.Programmatic);
    }

    private void TakeFocus() => TrayIcon.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));

    private async void RetryFocus()
    {
        await Task.Delay(100);
        if (AppWindow.IsVisible) TakeFocus();
    }

    private void Fit(RectInt32? icon)
    {
        double scale = TrayIcon.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        _panel.Measure(new Size(TrayLook.Width, double.PositiveInfinity));
        int width = (int)Math.Ceiling(TrayLook.Width * scale), height = (int)Math.Ceiling(Math.Max(_panel.DesiredSize.Height, 100) * scale);
        var position = AppWindow.Position;
        var area = icon is { } i ? DisplayArea.GetFromPoint(new PointInt32(i.X, i.Y), DisplayAreaFallback.Nearest)
            : AppWindow.IsVisible ? DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest) : DisplayArea.Primary;
        var work = area.WorkArea;
        int gap = (int)(12 * scale);
        int x = icon is { } c ? c.X + c.Width / 2 - width / 2 : AppWindow.IsVisible ? position.X : work.X + work.Width;
        AppWindow.MoveAndResize(new RectInt32(
            Math.Clamp(x, work.X + gap, Math.Max(work.X + gap, work.X + work.Width - width - gap)),
            icon is { } t && t.Y < work.Y + work.Height / 2 ? work.Y + gap : work.Y + work.Height - height - gap, width, height));
    }

    private void Connect(Button button, Action action) => button.Click += (_, _) =>
    {
        AppWindow.Hide();
        action();
    };

    [System.Runtime.InteropServices.DllImport("dwmapi")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
