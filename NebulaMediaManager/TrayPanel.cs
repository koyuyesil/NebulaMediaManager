using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NebulaMediaManager.Core;
using Windows.Foundation;
using Windows.Graphics;

namespace NebulaMediaManager;

/// <summary>Tepsi simgesine tıklayınca açılan küçük panel. Odak kaybedince gizlenir.</summary>
internal sealed partial class TrayPanel : Window
{
    private const int PanelWidth = 300;
    private readonly StackPanel _panel = new() { Width = PanelWidth, Padding = new Thickness(8), Spacing = 2 };
    private readonly Grid _root = new() { VerticalAlignment = VerticalAlignment.Stretch };
    private readonly TextBlock _status = new() { Opacity = 0.7, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly ProgressBar _progress = new() { Maximum = 1, Margin = new Thickness(8, 4, 8, 4) };
    private readonly Button _start, _cancel;
    private readonly RadioButton[] _themes = new[] { "Sistem", "Açık", "Koyu" }
        .Select(t => new RadioButton { Content = t, GroupName = "tema", MinWidth = 0 }).ToArray();
    private bool _loading;
    private DateTime _hiddenAt;

    public TrayPanel(Action show, Action addFiles, Action start, Action cancel, Action<AppTheme> setTheme, Action settings, Action exit)
    {
        Title = "Nebula tepsi menüsü";
        var presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        SystemBackdrop = new DesktopAcrylicBackdrop();

        var header = new StackPanel { Margin = new Thickness(12, 6, 12, 6), Spacing = 2 };
        header.Children.Add(new TextBlock { Text = "Nebula Media Manager", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        header.Children.Add(_status);
        _panel.Children.Add(header);
        _panel.Children.Add(_progress);
        Line();
        Item("Pencereyi göster", Symbol.NewWindow, show);
        Item("Dosya ekle", Symbol.OpenFile, addFiles);
        _start = Item("İşle", Symbol.Play, start);
        _cancel = Item("İptal", Symbol.Cancel, cancel);
        Line();
        var themes = new Grid { Margin = new Thickness(12, 4, 0, 4) };
        for (int i = 0; i < _themes.Length; i++)
        {
            var theme = (AppTheme)i;
            themes.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_themes[i], i);
            _themes[i].Checked += (_, _) => { if (!_loading) setTheme(theme); };
            themes.Children.Add(_themes[i]);
        }
        _panel.Children.Add(themes);
        Line();
        Item("Ayarlar", Symbol.Setting, settings);
        Item("Çıkış", Symbol.Cancel, exit);
        _root.Children.Add(_panel);
        Content = _root;

        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated) return;
            _hiddenAt = DateTime.UtcNow;
            AppWindow.Hide();
        };
    }

    public void ApplyTheme(AppTheme theme)
    {
        _loading = true;
        _root.RequestedTheme = (ElementTheme)theme;
        _themes[(int)theme].IsChecked = true;
        _loading = false;
    }

    public void Update(string status, double? progress)
    {
        _status.Text = status;
        _progress.Visibility = _cancel.Visibility = progress is null ? Visibility.Collapsed : Visibility.Visible;
        _start.Visibility = progress is null ? Visibility.Visible : Visibility.Collapsed;
        _progress.Value = progress ?? 0;
        if (AppWindow.IsVisible) Fit(null);
    }

    public void Toggle(RectInt32? icon)
    {
        // Açıkken simgeye basmak önce odağı düşürüp paneli gizler; aynı tıklama yeniden açmamalı.
        if (AppWindow.IsVisible || DateTime.UtcNow - _hiddenAt < TimeSpan.FromMilliseconds(250)) { AppWindow.Hide(); return; }
        Fit(icon);
        AppWindow.Show(true);
        Activate();
        Fit(icon); // ilk açılışta ölçüler pencere yüklendikten sonra kesinleşir
        TrayIcon.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    private void Fit(RectInt32? icon)
    {
        double scale = TrayIcon.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        _panel.Measure(new Size(PanelWidth, double.PositiveInfinity));
        int width = (int)Math.Ceiling(PanelWidth * scale), height = (int)Math.Ceiling(Math.Max(_panel.DesiredSize.Height, 100) * scale);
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

    private Button Item(string text, Symbol symbol, Action action)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        content.Children.Add(new SymbolIcon(symbol));
        content.Children.Add(new TextBlock { Text = text });
        var button = new Button
        {
            Content = content, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0), MinHeight = 40,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, text);
        button.Click += (_, _) => { AppWindow.Hide(); action(); };
        _panel.Children.Add(button);
        return button;
    }

    private void Line() => _panel.Children.Add(new MenuFlyoutSeparator());
}
