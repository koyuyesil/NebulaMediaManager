using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NebulaFastVideoEncoder.Core;
using Windows.ApplicationModel.DataTransfer;

namespace NebulaFastVideoEncoder;

/// <summary>Ekran kartıyla kodlama: kartları dener, durumlarını gösterir, seçileni işlere uygular. Hız raporu da buradadır.</summary>
public sealed partial class MainWindow
{
    private IReadOnlyList<GpuStatus> _cards = [];
    /// <summary>Seçime göre kullanılacak kart; null ise işlemci.</summary>
    private GpuSupport? _gpu;
    private bool _gpuChecked;

    private async Task DetectGpuAsync()
    {
        _gpuChecked = false;
        ShowGpu();
        try { _cards = await GpuEncoder.DetectAsync(); }
        finally
        {
            _gpuChecked = true;
            ApplyGpu();
            Refresh();
        }
    }

    private void ApplyGpu()
    {
        _gpu = GpuEncoder.Pick(_cards, _settings.EncodeOn);
        foreach (var i in _items) i.Job.Gpu = _gpu;
        UpdateQueueText();
    }

    private void ChangeEncodeOn()
    {
        if (_loading || (_encodeOn.SelectedItem as ComboBoxItem)?.Tag is not EncodeOn choice || choice == _settings.EncodeOn) return;
        _settings.EncodeOn = choice;
        _settings.Save();
        ApplyGpu();
        Refresh();
    }

    /// <summary>Durum çubuğunun sağında videoyu neyin kodlayacağı yazar.</summary>
    private void ShowEncoder() => _encoderText.Text = _gpu?.Name ?? (_gpuChecked || !FfmpegInstaller.IsInstalled ? T("İşlemci") : T("Ekran kartları deneniyor…"));

    private void ShowGpu()
    {
        ShowEncoder();
        bool wasLoading = _loading;
        _loading = true;
        var choices = Enum.GetValues<EncodeOn>().Select(c => (ChoiceText(c), (object?)c)).ToList();
        FillChoices(_encodeOn, choices, (int)_settings.EncodeOn);
        _loading = wasLoading;

        _gpuInfo.Visibility = _gpu is null ? Visibility.Collapsed : Visibility.Visible;
        if (_gpu is not null) _gpuInfo.Message = F($"{_gpu.Name} şu biçimleri hızlı kodlar: {Codecs(_gpu)}.");
        _gpuNone.Text = _settings.EncodeOn switch
        {
            EncodeOn.Processor => T("İşlemci yavaş kodlar ama aynı kalitede daha küçük dosya verir."),
            _ when !_gpuChecked => T("Ekran kartları deneniyor…"),
            EncodeOn.Auto => T("Bu bilgisayarın ekran kartı video kodlayamıyor; işlemci kullanılır."),
            _ => T("Seçtiğin kart şu an kullanılamıyor; işlemci kullanılır. Nedeni aşağıda yazar."),
        };
        _gpuNone.Visibility = _gpu is null ? Visibility.Visible : Visibility.Collapsed;

        _gpuRetry.IsEnabled = _gpuCopy.IsEnabled = _gpuChecked;
        _gpuStates.Children.Clear();
        if (!_gpuChecked) _gpuStates.Children.Add(Ui.Secondary(T("Ekran kartları deneniyor…")));
        else foreach (var s in _cards) _gpuStates.Children.Add(Ui.Column(4,
            Ui.Row(Ui.Text(GpuEncoder.NameOf(s.Vendor)), s.Support is not null ? Ui.Chip(T("Hazır"), Tone.Success)
                : s.Card is null ? Ui.Chip(T("Yok"), Tone.Neutral) : Ui.Chip(T("Kullanılamıyor"), Tone.Caution)),
            Ui.Secondary(StateText(s))));
    }

    private string ChoiceText(EncodeOn choice)
    {
        if (choice == EncodeOn.Auto) return T("Otomatik (önce ekran kartı)");
        if (GpuEncoder.VendorOf(choice) is not { } vendor) return T("İşlemci");
        var name = GpuEncoder.NameOf(vendor);
        return _gpuChecked && _cards.All(s => s.Vendor != vendor || s.Support is null) ? F($"{name} (şu an kullanılamıyor)") : name;
    }

    private static string Codecs(GpuSupport s) => string.Join(", ", s.Encoders.Keys.Select(Describe.CodecName));

    private static string StateText(GpuStatus s) => string.Join(" · ", new[]
    {
        s.Card?.Name ?? "", s.Card is { Driver: not "" } c ? F($"sürücü {c.Driver}") : "", s.Support is null ? s.Problem : Codecs(s.Support),
        s.Support is { Basic.Count: > 0 } ? T("eski kart, yalın ayarlarla") : "",
    }.Where(p => p != ""));

    /// <summary>Sorun bildirmek için: kartlar ve FFmpeg'in hata metni. Dosya adı veya kişisel bilgi içermez.</summary>
    private void CopyGpuReport()
    {
        Copy(string.Join("\r\n\r\n", _cards.Select(s => $"{GpuEncoder.NameOf(s.Vendor)}: {StateText(s)}\r\n{s.Log}".Trim())));
        Show(T("Ekran kartı ayrıntıları panoya kopyalandı."), InfoBarSeverity.Success);
    }

    private static void Copy(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
    }

    /// <summary>Rapor yazılamasa da kodlama başarılıdır; dosya hatalı gösterilmez.</summary>
    private static void SaveSpeed(SpeedEntry entry)
    {
        try { SpeedLog.Add(entry); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private async Task ShowSpeedReportAsync()
    {
        var entries = SpeedLog.Load();
        entries.Reverse();
        if (entries.Count == 0) { Show(T("Henüz ölçüm yok. Bir video kodlanınca hızı buraya yazılır."), InfoBarSeverity.Informational); return; }
        var list = Ui.Column(12);
        foreach (var e in entries.Take(50))
            list.Children.Add(Ui.Column(2, Ui.Text(Describe.Speed(e), "BodyStrong"), Ui.Secondary(string.Join(" · ", e.File,
                $"{e.Width}×{e.Height} {Describe.CodecName(Formats.CodecOf(e.Encoder) ?? VideoCodec.H264)}", $"CRF {e.Crf}",
                Array.IndexOf(Presets, e.Preset) is >= 0 and var p ? PresetNames[p] : e.Preset, $"{Describe.Size(e.SourceBytes)} → {Describe.Size(e.OutputBytes)}", $"{e.Time:g}"))));
        var answer = await Dialog(T("Hız raporu"), list, T("Tabloyu kopyala"), d => (d.SecondaryButtonText, d.CloseButtonText) = (T("Kayıtları sil"), T("Kapat")));
        if (answer == ContentDialogResult.Primary)
        {
            Copy(SpeedLog.Table(entries));
            Show(T("Tablo panoya kopyalandı; Excel'e yapıştırabilirsin."), InfoBarSeverity.Success);
        }
        else if (answer == ContentDialogResult.Secondary) SpeedLog.Clear();
    }

    /// <summary>Özel biçim penceresinde, seçilen video biçimi kartla kodlanabiliyorsa görünen bildirim.</summary>
    private void ShowGpuFor(InfoBar info, VideoCodec codec, Container target)
    {
        if (codec == VideoCodec.Auto) codec = target == Container.WebM ? VideoCodec.Vp9 : VideoCodec.H264;
        bool fast = CanUseGpu(codec);
        info.Visibility = fast ? Visibility.Visible : Visibility.Collapsed;
        if (fast) info.Message = F($"{Describe.CodecName(codec)} bu bilgisayarda {_gpu!.Name} ile hızlı kodlanır.");
    }

    private bool CanUseGpu(VideoCodec codec) => _gpu?.Encoders.ContainsKey(codec) == true;

    private static InfoBar GpuInfo() => new() { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Success, Title = T("Ekran kartıyla hızlı kodlama yapılabilir") };
}
