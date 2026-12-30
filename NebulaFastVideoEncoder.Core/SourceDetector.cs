using System.Globalization;
using System.Text.RegularExpressions;

namespace NebulaFastVideoEncoder.Core;

/// <param name="Flat">Neredeyse düz bölgelerin oranı (0-1).</param>
/// <param name="Repeats">Hareketli örneklerde tekrar eden kare oranı (0-1).</param>
/// <param name="Noise">Düz bölgelerdeki gürültü (8-bit standart sapma).</param>
public sealed record SourceGuess(Tune Tune, string Reason, double Flat, double Repeats, double Noise);

/// <summary>x264 tune önerisi. Basit bir sezgiseldir; kesin sonuç vermez.</summary>
public static partial class SourceDetector
{
    private const int W = 320, H = 176, Block = 8, Samples = 5, Frames = 24;

    [GeneratedRegex(@"^\[[^\]]+\].*|\banime\b|\[[0-9A-F]{8}\]", RegexOptions.IgnoreCase)]
    private static partial Regex AnimeName();

    public static async Task<SourceGuess> DetectAsync(MediaFile file, CancellationToken ct = default)
    {
        var video = file.Video ?? throw new InvalidOperationException(T("Dosyada video yok."));
        // x264 ayarları dosyada yazıyorsa kullanılan tune deblock değerinden anlaşılır.
        if (video.EncoderSettings.Contains("deblock=1:1:1")) return new(Tune.Animation, T("x264 kaydı: animation"), 0, 0, 0);
        if (video.EncoderSettings.Contains("deblock=1:-2:-2")) return new(Tune.Grain, T("x264 kaydı: grain"), 0, 0, 0);

        var flat = new List<double>();
        var noise = new List<double>();
        int repeated = 0, compared = 0;
        for (int i = 0; i < Samples; i++)
        {
            var at = file.Duration.TotalSeconds * (i + 1) / (Samples + 1);
            // Gren kaybolmasın diye küçültmek yerine ortadan özgün boyutta kesilir.
            var (raw, _, _) = await Ffmpeg.CaptureAsync(["-loglevel", "error",
                "-ss", at.ToString("0.###", CultureInfo.InvariantCulture), "-i", file.Path,
                "-map", $"0:{video.Index}", "-frames:v", Frames.ToString(), "-vf",
                $"scale='max(iw,{W})':'max(ih,{H})',crop={W}:{H},format=gray", "-f", "rawvideo", "-"], ct);
            Measure(raw, flat, noise, ref repeated, ref compared);
        }
        if (flat.Count == 0) return new(Tune.None, T("Örnek kare okunamadı"), 0, 0, 0);
        return Classify(file.Name, flat.Average(), compared == 0 ? 0 : (double)repeated / compared, noise.Average());
    }

    public static SourceGuess Classify(string fileName, double flat, double repeats, double noise)
    {
        int anime = (AnimeName().IsMatch(fileName) ? 2 : 0) + (flat > 0.5 && noise < 1 ? 1 : 0) + (repeats > 0.25 ? 1 : 0);
        var numbers = F($"düz alan %{flat * 100:0}, tekrar %{repeats * 100:0}, gren {noise:0.0}");
        var (tune, label) = anime >= 2 ? (Tune.Animation, T("Animasyon"))
            : noise > 3.5 ? (Tune.Grain, T("Grenli film")) : (Tune.Film, T("Film/canlı çekim"));
        return new(tune, $"{label} ({numbers})", flat, repeats, noise);
    }

    private static void Measure(byte[] raw, List<double> flat, List<double> noise, ref int repeated, ref int compared)
    {
        const int size = W * H;
        int frames = raw.Length / size;
        int same = 0;
        for (int f = 0; f < frames; f++)
        {
            var frame = raw.AsSpan(f * size, size);
            if (f % 8 == 0)
            {
                var deviations = BlockDeviations(frame);
                flat.Add(deviations.Count(d => d < 1.5) / (double)deviations.Length);
                noise.Add(deviations[deviations.Length / 5]); // en düz %20'lik dilim: ayrıntı değil gürültü
            }
            if (f == 0) continue;
            var previous = raw.AsSpan((f - 1) * size, size);
            long difference = 0;
            for (int p = 0; p < size; p++) difference += Math.Abs(frame[p] - previous[p]);
            if (difference / (double)size < 0.3) same++;
        }
        // Tamamen durağan sahne animasyon belirtisi değildir.
        if (frames > 1 && same < frames - 1) { repeated += same; compared += frames - 1; }
    }

    private static double[] BlockDeviations(ReadOnlySpan<byte> frame)
    {
        var result = new double[W / Block * (H / Block)];
        int n = 0;
        for (int y = 0; y < H; y += Block)
            for (int x = 0; x < W; x += Block)
            {
                int sum = 0, squares = 0;
                for (int j = 0; j < Block; j++)
                    for (int i = 0; i < Block; i++)
                    {
                        int v = frame[(y + j) * W + x + i];
                        sum += v; squares += v * v;
                    }
                const double count = Block * Block;
                double mean = sum / count;
                result[n++] = Math.Sqrt(Math.Max(0, squares / count - mean * mean));
            }
        Array.Sort(result);
        return result;
    }
}
