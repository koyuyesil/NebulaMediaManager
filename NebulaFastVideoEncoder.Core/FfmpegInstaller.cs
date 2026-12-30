using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace NebulaFastVideoEncoder.Core;

/// <summary>
/// FFmpeg'i uygulama içinden indirir. Programla birlikte dağıtılmaz; sabit bir sürüm iner ve SHA256 ile doğrulanır.
/// Sürüm değişirse tools\get-ffmpeg.ps1 içindeki değerler de değişmelidir.
/// </summary>
public static class FfmpegInstaller
{
    public const string Version = "9.1";
    public const long Size = 75452955;
    private const string Sha256 = "1a86f2c8b51b4990ae9a0b0f8bd4f345f5c79389d293ac3fda128a58ec507b16";
    private const string Name = $"ffmpeg-{Version}-full_build";
    /// <summary>Aynı dosyanın iki kaynağı; ilki yanıt vermezse ikincisi denenir.</summary>
    private static readonly string[] Sources =
        [$"https://github.com/GyanD/codexffmpeg/releases/download/{Version}/{Name}.7z", $"https://www.gyan.dev/ffmpeg/builds/packages/{Name}.7z"];

    public static string Folder => Path.Combine(Settings.Folder, "ffmpeg");
    public static bool IsInstalled => File.Exists(Ffmpeg.ExePath);

    public static async Task InstallAsync(HttpClient http, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Folder);
        // Yarıda kalan indirme burada durur ve bir sonraki denemede kaldığı yerden sürer.
        var archive = Path.Combine(Folder, Name + ".7z");
        for (int i = 0; ; i++)
        {
            try { await DownloadAsync(http, Sources[i], archive, Size, progress, ct); break; }
            catch (Exception e) when (i < Sources.Length - 1 && !ct.IsCancellationRequested && e is HttpRequestException or IOException or TaskCanceledException) { }
        }
        await VerifyAsync(archive, Sha256, ct);
        ct.ThrowIfCancellationRequested();
        await ExtractAsync(archive);
        File.Delete(archive);
    }

    public static async Task DownloadAsync(HttpClient http, string url, string path, long size, IProgress<double>? progress, CancellationToken ct)
    {
        await using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write);
        if (file.Length > size) file.SetLength(0);
        if (file.Length == size) return;
        file.Seek(0, SeekOrigin.End);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (file.Length > 0) request.Headers.Range = new RangeHeaderValue(file.Length, null);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.PartialContent) file.SetLength(0); // sunucu baştan gönderiyor
        await using var body = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[1 << 16];
        while (true)
        {
            // Bağlantı sessizce donarsa sonsuza dek beklenmez.
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stall.CancelAfter(TimeSpan.FromSeconds(30));
            int read;
            try { read = await body.ReadAsync(buffer, stall.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new IOException(T("İndirme durdu. Yeniden denersen kaldığı yerden sürer.")); }
            if (read == 0) break;
            await file.WriteAsync(buffer.AsMemory(0, read), ct);
            progress?.Report(Math.Min(1, (double)file.Length / size));
        }
        if (file.Length < size) throw new IOException(T("İndirme durdu. Yeniden denersen kaldığı yerden sürer."));
    }

    public static async Task VerifyAsync(string path, string sha256, CancellationToken ct)
    {
        string actual;
        await using (var file = File.OpenRead(path)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct));
        if (actual == sha256) return;
        File.Delete(path);
        throw new InvalidDataException(T("İnen dosya doğrulanamadı ve silindi. Yeniden dene."));
    }

    private static async Task ExtractAsync(string archive)
    {
        var temp = Directory.CreateDirectory(Path.Combine(Folder, "yeni")).FullName;
        try
        {
            // Windows 11 ile gelen tar 7z açabilir; tam yol, başka bir tar'ın çalışmasını önler.
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe")) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "-xf", archive, "-C", temp, "--strip-components=1", $"{Name}/bin/ffmpeg.exe", $"{Name}/LICENSE" }) info.ArgumentList.Add(a);
            using var process = Process.Start(info)!;
            await process.WaitForExitAsync();
            if (process.ExitCode != 0) throw new InvalidDataException(T("FFmpeg arşivi açılamadı."));
            File.Move(Path.Combine(temp, "LICENSE"), Path.Combine(Folder, "LICENSE.txt"), true);
            // En son taşınır: ffmpeg.exe varsa kurulum tamamlanmış demektir.
            File.Move(Path.Combine(temp, "bin", "ffmpeg.exe"), Path.Combine(Folder, "ffmpeg.exe"), true);
        }
        finally { Directory.Delete(temp, true); }
    }
}
