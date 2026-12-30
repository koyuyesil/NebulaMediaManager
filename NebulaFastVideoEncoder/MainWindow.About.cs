using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>Hakkında, lisanslar ve ilk açılışta FFmpeg'in indirilmesi.</summary>
public sealed partial class MainWindow
{
    /// <summary>İlk açılışta lisansları gösterir; FFmpeg yoksa sonraki açılışlarda da indirmeyi önerir.</summary>
    private async Task StartAsync(string[] files)
    {
        if (FfmpegInstaller.IsInstalled) Run(DetectGpuAsync);
        if (!_settings.LicensesShown || !FfmpegInstaller.IsInstalled) await ShowWelcomeAsync();
        if (files.Length > 0 && FfmpegInstaller.IsInstalled) await AddAsync(files);
    }

    private async Task ShowWelcomeAsync()
    {
        bool install = !FfmpegInstaller.IsInstalled;
        var bar = new ProgressBar { Maximum = 1, Visibility = Visibility.Collapsed };
        var state = Ui.Secondary();
        var panel = Ui.Column(12);
        if (install)
        {
            panel.Children.Add(Ui.Text(T("Videoları dönüştürmek için FFmpeg gerekir. Programla birlikte gelmez; ffmpeg.org'un bağlantı verdiği gyan.dev derlemesi indirilir.")));
            panel.Children.Add(Ui.Secondary(F($"FFmpeg {FfmpegInstaller.Version} · {Describe.Size(FfmpegInstaller.Size)} · GPL 3.0 · bir kez iner")));
            panel.Children.Add(bar);
            panel.Children.Add(state);
        }
        panel.Children.Add(Ui.Text(T("Kullanılan açık kaynak yazılımlar ve lisansları"), "BodyStrong"));
        panel.Children.Add(LicenseList());

        using var cts = new CancellationTokenSource();
        bool installed = false;
        await Dialog(_settings.LicensesShown ? T("FFmpeg gerekli") : F($"{BuildInfo.Product} programına hoş geldin"), panel, install ? T("Kabul et ve indir") : T("Tamam"), d =>
        {
            d.CloseButtonText = install ? T("Şimdi değil") : "";
            d.Closing += (_, _) => cts.Cancel();
            d.PrimaryButtonClick += async (_, e) =>
            {
                if (!install) return;
                e.Cancel = true; // pencere, indirme bitene kadar açık kalır
                d.IsPrimaryButtonEnabled = false;
                d.CloseButtonText = T("Vazgeç");
                bar.Visibility = Visibility.Visible;
                try
                {
                    await FfmpegInstaller.InstallAsync(_http, new Progress<double>(v =>
                    {
                        bar.Value = v;
                        if (!installed) state.Text = v < 1 ? F($"İndiriliyor: {Describe.Percent(v)}") : T("Doğrulanıyor ve açılıyor…");
                    }), cts.Token);
                    installed = true;
                    d.Hide();
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
                catch (Exception error)
                {
                    state.Text = F($"FFmpeg indirilemedi: {error.Message}");
                    d.IsPrimaryButtonEnabled = true;
                }
            };
        });
        _settings.LicensesShown = true;
        _settings.Save();
        if (!installed) return;
        Show(T("FFmpeg hazır."), InfoBarSeverity.Success);
        Run(DetectGpuAsync);
    }

    private const string Repository = "https://github.com/koyuyesil/nebula-fast-video-encoder";

    private static HyperlinkButton Link(string text, string address) => new() { Content = text, NavigateUri = new Uri(address) };

    private async Task ShowAboutAsync()
    {
        var icon = new Image { Width = 48, Height = 48, Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "app.ico"))) };
        var panel = Ui.Column(12,
            Ui.Columns(16, (icon, 0), (Ui.Column(2, Ui.Text(BuildInfo.Product, "Subtitle"), Ui.Secondary($"{BuildInfo.Company} · {BuildInfo.Website}"), Ui.Secondary(BuildInfo.Build)), 1)),
            Ui.Text(T("Medya dosyalarını mümkün olduğunca yeniden kodlamadan düzenler.")),
            Ui.Row(Link(T("Kaynak kodu"), Repository), Link(T("Sorun bildir"), Repository + "/issues"), Link(T("Web sitesi"), "https://" + BuildInfo.Website)),
            Ui.Secondary(FfmpegInstaller.IsInstalled ? F($"FFmpeg: {Ffmpeg.ExePath}") : T("FFmpeg kurulu değil.")),
            Ui.Text(T("Kullanılan açık kaynak yazılımlar ve lisansları"), "BodyStrong"),
            LicenseList());
        await Dialog(T("Hakkında"), panel, T("Kapat"), d => d.CloseButtonText = "");
    }

    /// <summary>Her bileşen açılır satırdır; uzun lisans metni yalnızca satır açılınca okunur.</summary>
    private static StackPanel LicenseList()
    {
        var list = Ui.Column(4);
        foreach (var c in Licenses.All)
        {
            var row = new Expander
            {
                Header = Ui.Column(0, Ui.Text($"{c.Name} · {c.License}"), Ui.Secondary(c.Purpose)),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, $"{c.Name}, {c.License}");
            row.Expanding += (_, _) => row.Content ??= Ui.Column(8,
                new HyperlinkButton { Content = c.Url, NavigateUri = new Uri(c.Url), Padding = new Thickness(0) },
                new TextBlock { Text = c.Text, TextWrapping = TextWrapping.Wrap, FontSize = 12, IsTextSelectionEnabled = true });
            list.Children.Add(row);
        }
        return list;
    }
}
