namespace NebulaFastVideoEncoder.Core;

/// <param name="File">licenses klasöründeki metin.</param>
public sealed record Component(string Name, string Purpose, string License, string Url, string File)
{
    public string Text => System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "licenses", File));
}

/// <summary>Uygulamanın kullandığı ve dağıttığı bileşenler. Yeni paket eklenince buraya da eklenir.</summary>
public static class Licenses
{
    public static Component[] All =>
    [
        new($"FFmpeg {FfmpegInstaller.Version}", T("Dönüştürme ve kodlama. Ayrı bir programdır; gyan.dev derlemesi ilk açılışta indirilir."), "GPL 3.0", "https://ffmpeg.org", "FFmpeg.txt"),
        new("MediaInfo", T("Dosya bilgilerini okuma"), "BSD 2-Clause, zlib", "https://mediaarea.net/MediaInfo", "MediaInfo.txt"),
        new("curl, OpenSSL, libssh2, Brotli", T("MediaInfo'nun kullandığı kitaplıklar"), "curl, Apache 2.0, BSD 3-Clause, MIT", "https://curl.se", "MediaInfo-bagimliliklari.txt"),
        new("Audio Tools Library", T("Ses etiketleri"), "MIT", "https://github.com/Zeugma440/atldotnet", "ATL.txt"),
        new("Ude.NetStandard", T("Metin kodlamasını tanıma"), "MPL 1.1", "https://github.com/yinyue200/ude", "Ude.txt"),
        new(".NET", T("Çalışma ortamı"), "MIT", "https://dotnet.microsoft.com", "DotNet.txt"),
        new("Windows App SDK (WinUI 3)", T("Arayüz"), T("Microsoft lisansı"), "https://github.com/microsoft/WindowsAppSDK", "WindowsAppSDK.txt"),
        new("WebView2", T("Arayüz bileşeni"), "BSD 3-Clause", "https://aka.ms/webview", "WebView2.txt"),
    ];
}
