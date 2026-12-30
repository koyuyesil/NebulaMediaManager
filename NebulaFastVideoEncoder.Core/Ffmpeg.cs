using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace NebulaFastVideoEncoder.Core;

public sealed class FfmpegException(string message) : Exception(message);

public static class Ffmpeg
{
    /// <summary>Programın yanındaki kopya önceliklidir (testler, taşınabilir kullanım); yoksa uygulamanın indirdiği.</summary>
    public static string ExePath => Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe") is var local && File.Exists(local)
        ? local : Path.Combine(FfmpegInstaller.Folder, "ffmpeg.exe");

    private static Process Start(IEnumerable<string> args)
    {
        if (!FfmpegInstaller.IsInstalled) throw new FfmpegException(T("FFmpeg kurulu değil."));
        var info = new ProcessStartInfo(ExePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("-hide_banner");
        info.ArgumentList.Add("-nostdin");
        foreach (var a in args) info.ArgumentList.Add(a);
        return Process.Start(info) ?? throw new FfmpegException(T("ffmpeg başlatılamadı."));
    }

    /// <summary>Çalıştırır; stdout baytlarını, stderr metnini ve çıkış kodunu döndürür.</summary>
    public static async Task<(byte[] Output, string Log, int ExitCode)> CaptureAsync(
        IEnumerable<string> args, CancellationToken ct = default)
    {
        using var process = Start(args);
        using var kill = ct.Register(() => Kill(process));
        using var output = new MemoryStream();
        var log = process.StandardError.ReadToEndAsync(CancellationToken.None);
        await process.StandardOutput.BaseStream.CopyToAsync(output, CancellationToken.None);
        await process.WaitForExitAsync(CancellationToken.None);
        ct.ThrowIfCancellationRequested();
        return (output.ToArray(), await log, process.ExitCode);
    }

    /// <summary>Dönüştürme çalıştırır ve 0-1 arası ilerleme bildirir. Uyarı günlüğünü döndürür.</summary>
    public static async Task<string> RunAsync(IEnumerable<string> args, TimeSpan duration,
        IProgress<double>? progress = null, CancellationToken ct = default)
    {
        using var process = Start(new[] { "-loglevel", "warning", "-nostats", "-progress", "pipe:1" }.Concat(args));
        using var kill = ct.Register(() => Kill(process));
        var log = ReadTailAsync(process.StandardError);
        while (await process.StandardOutput.ReadLineAsync(CancellationToken.None) is { } line)
        {
            if (duration > TimeSpan.Zero && line.StartsWith("out_time_us=") &&
                long.TryParse(line.AsSpan(12), CultureInfo.InvariantCulture, out var us))
                progress?.Report(Math.Clamp(us / duration.TotalMicroseconds, 0, 1));
        }
        await process.WaitForExitAsync(CancellationToken.None);
        ct.ThrowIfCancellationRequested();
        var text = await log;
        if (process.ExitCode != 0) throw new FfmpegException(F($"ffmpeg hata kodu {process.ExitCode}") + "\n" + text);
        return text;
    }

    private static async Task<string> ReadTailAsync(StreamReader reader)
    {
        var lines = new Queue<string>();
        while (await reader.ReadLineAsync() is { } line)
        {
            lines.Enqueue(line);
            if (lines.Count > 60) lines.Dequeue();
        }
        return string.Join('\n', lines);
    }

    private static void Kill(Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { /* zaten bitmiş */ }
    }
}
