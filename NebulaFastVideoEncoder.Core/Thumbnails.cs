using System.Globalization;

namespace NebulaFastVideoEncoder.Core;

public static class Thumbnails
{
    // Çok dosya eklenince makineyi yormamak için sınırlıdır.
    private static readonly SemaphoreSlim Gate = new(2, 2);

    /// <summary>Kapak resmi veya videonun onda birindeki kare (JPEG). Üretilemezse null.</summary>
    public static async Task<byte[]?> CreateAsync(MediaFile file, CancellationToken ct = default)
    {
        int index = file.CoverIndex >= 0 ? file.CoverIndex : file.Video?.Index ?? -1;
        if (index < 0) return null;
        var seek = file.CoverIndex >= 0 ? 0 : file.Duration.TotalSeconds / 10;
        await Gate.WaitAsync(ct);
        try
        {
            var (output, _, _) = await Ffmpeg.CaptureAsync(["-loglevel", "error",
                "-ss", seek.ToString("0.###", CultureInfo.InvariantCulture), "-i", file.Path, "-map", $"0:{index}",
                "-frames:v", "1", "-vf", "scale=256:-2", "-c:v", "mjpeg", "-pix_fmt", "yuvj420p", "-f", "image2pipe", "-"], ct);
            return output.Length > 0 ? output : null;
        }
        finally { Gate.Release(); }
    }
}
