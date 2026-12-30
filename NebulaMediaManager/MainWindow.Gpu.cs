using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NebulaMediaManager.Core;

namespace NebulaMediaManager;

/// <summary>Ekran kartıyla kodlama: kartı tanır, kullanılabiliyorsa bildirir, işlere uygular.</summary>
public sealed partial class MainWindow
{
    private GpuSupport? _gpu;
    private bool _gpuChecked;

    private async Task DetectGpuAsync()
    {
        _gpu = await GpuEncoder.DetectAsync();
        _gpuChecked = true;
        ApplyGpu();
        Refresh();
    }

    private void ApplyGpu()
    {
        foreach (var i in _items) i.Job.Gpu = _settings.UseGpu ? _gpu : null;
        UpdateQueueText();
    }

    private void ChangeUseGpu()
    {
        if (_loading) return;
        _settings.UseGpu = _useGpu.IsOn;
        _settings.Save();
        ApplyGpu();
        Refresh();
    }

    private void ShowGpu()
    {
        _gpuInfo.Visibility = _useGpu.Visibility = _gpu is null ? Visibility.Collapsed : Visibility.Visible;
        _gpuNone.Visibility = _gpuChecked && _gpu is null ? Visibility.Visible : Visibility.Collapsed;
        if (_gpu is null) return;
        var codecs = string.Join(", ", _gpu.Encoders.Keys.Select(Describe.CodecName));
        _gpuInfo.Message = F($"{_gpu.Name} şu biçimleri hızlı kodlar: {codecs}.");
        _useGpu.IsOn = _settings.UseGpu;
    }

    /// <summary>Özel biçim penceresinde, seçilen video biçimi kartla kodlanabiliyorsa görünen bildirim.</summary>
    private void ShowGpuFor(InfoBar info, VideoCodec codec, Container target)
    {
        if (codec == VideoCodec.Auto) codec = target == Container.WebM ? VideoCodec.Vp9 : VideoCodec.H264;
        bool fast = CanUseGpu(codec);
        info.Visibility = fast ? Visibility.Visible : Visibility.Collapsed;
        if (fast) info.Message = F($"{Describe.CodecName(codec)} bu bilgisayarda {_gpu!.Name} ile hızlı kodlanır.");
    }

    private bool CanUseGpu(VideoCodec codec) => _settings.UseGpu && _gpu?.Encoders.ContainsKey(codec) == true;

    private static InfoBar GpuInfo() => new() { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Success, Title = T("Ekran kartıyla hızlı kodlama yapılabilir") };
}
