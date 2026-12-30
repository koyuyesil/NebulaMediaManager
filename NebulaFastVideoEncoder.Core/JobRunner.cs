using System.Diagnostics;
using System.Text;

namespace NebulaFastVideoEncoder.Core;

/// <summary>Tek işi güvenle çalıştırır: geçici dosyaya yazar, doğrular, sonra yerine taşır.</summary>
public static class JobRunner
{
    /// <returns>Oluşan dosyanın yolu. Ekran kartı kodlayamadıysa job.Gpu null olur.</returns>
    public static async Task<string> RunAsync(Job job, string? outputFolder, bool overwrite,
        IProgress<double>? progress = null, CancellationToken ct = default, NameFormat? name = null, int number = 1, int total = 1)
    {
        var source = job.File.Path;
        var extension = ContainerRules.Extension(job.Target);
        var final = Path.Combine(outputFolder ?? Path.GetDirectoryName(source)!, OutputName.Build(job, name ??= new(), number, total) + extension);
        var folder = Path.GetDirectoryName(final)!; // kalıp alt klasör açmış olabilir
        Directory.CreateDirectory(folder);
        bool replacesSource = string.Equals(final, source, StringComparison.OrdinalIgnoreCase);
        // "Üzerine yaz" yalnızca kaynağın kendisini değiştirir; ilgisiz bir dosyayı ezmez (aşağıda Unique).

        var partial = Path.Combine(folder, $".nebula-{Guid.NewGuid():N}{extension}");
        var temp = Directory.CreateTempSubdirectory("nebula-");
        try
        {
            var cover = job.KeepCover ? await ExtractCoverAsync(job.File, temp.FullName, ct) : null;
            var subtitles = PrepareSubtitles(job, temp.FullName);
            (job.Speed, job.GpuProblem) = (null, "");
            try { await EncodeAsync(); }
            catch (FfmpegException e) when (JobSummary.Of(job).OnGpu)
            {
                // Kart bu boyutu veya 10-bit'i kabul etmeyebilir, sürücü meşgul olabilir; iş yarım kalmaz, işlemciye geçilir.
                job.Gpu = null;
                job.GpuProblem = GpuEncoder.Explain(string.Join('\n', e.Message.Split('\n').Skip(1)));
                await EncodeAsync();
            }
            if (OutputName.UsesCrc(OutputName.Choose(job, name)))
            {
                var crc = await OutputName.Crc32Async(partial, ct);
                final = Path.Combine(folder, Path.GetFileName(OutputName.Build(job, name, number, total, crc)) + extension);
                replacesSource = false;
            }
            if (!(overwrite && replacesSource)) final = Unique(final);
            File.Move(partial, final, overwrite: overwrite && replacesSource);
            return final;

            async Task EncodeAsync()
            {
                var clock = Stopwatch.StartNew();
                await Ffmpeg.RunAsync(FfmpegCommandBuilder.Build(job, partial, cover, subtitles), job.File.Duration, progress, ct);
                clock.Stop();
                if (job.Target == Container.Opus && cover is not null) AudioTagger.SetCover(partial, cover);
                var result = await VerifyAsync(job, partial, ct);
                var encoder = FfmpegCommandBuilder.Select(job, CompatibilityChecker.Check(job.File))
                    .FirstOrDefault(s => s.Choice.Source.Type == StreamType.Video && s.Plan.Action == StreamAction.Encode).Plan?.Codec;
                if (encoder is not null && result.Video is { } v)
                    job.Speed = new(DateTime.Now, job.File.Name, encoder, v.Width, v.Height, v.Fps, result.Duration.TotalSeconds, clock.Elapsed.TotalSeconds,
                        job.Crf, job.Preset, new FileInfo(source).Length, new FileInfo(partial).Length);
            }
        }
        finally
        {
            if (File.Exists(partial)) File.Delete(partial);
            temp.Delete(recursive: true);
        }
    }

    private static async Task<string?> ExtractCoverAsync(MediaFile file, string folder, CancellationToken ct)
    {
        if (file.CoverIndex < 0) return null;
        var path = Path.Combine(folder, file.CoverIsPng ? "cover.png" : "cover.jpg");
        await Ffmpeg.RunAsync(["-y", "-i", file.Path, "-map", $"0:{file.CoverIndex}", "-c", "copy",
            "-frames:v", "1", "-update", "1", "-f", "image2", path], TimeSpan.Zero, null, ct);
        return path;
    }

    private static Dictionary<string, string> PrepareSubtitles(Job job, string folder)
    {
        var map = new Dictionary<string, string>();
        var paths = job.Choices.Where(c => c.Selected).Select(c => c.Source.ExternalPath)
            .Append(job.BurnSubtitle?.ExternalPath).OfType<string>().Distinct();
        foreach (var path in paths)
        {
            var copy = Path.Combine(folder, $"sub{map.Count}{Path.GetExtension(path)}");
            File.WriteAllText(copy, SubtitleText.Decode(File.ReadAllBytes(path)), new UTF8Encoding(false));
            map[path] = copy;
        }
        return map;
    }

    private static async Task<MediaFile> VerifyAsync(Job job, string output, CancellationToken ct)
    {
        var result = await MediaAnalyzer.AnalyzeAsync(output, ct);
        var expected = FfmpegCommandBuilder.Select(job, CompatibilityChecker.Check(job.File));
        foreach (var type in Enum.GetValues<StreamType>())
        {
            int want = expected.Count(e => e.Choice.Source.Type == type), got = result.Of(type).Count();
            var name = type switch { StreamType.Video => T("Video"), StreamType.Audio => T("Ses"), _ => T("Altyazı") };
            if (want != got) throw new FfmpegException(F($"Doğrulama başarısız. {name}: {want} akış beklenirken {got} bulundu."));
        }
        // Altyazı sürenin sonunu uzatabilir; yalnızca kısalma hatadır.
        var tolerance = TimeSpan.FromSeconds(Math.Max(2, job.File.Duration.TotalSeconds * 0.02));
        bool allMain = job.Choices.Where(c => c.Source.Type != StreamType.Subtitle).All(c => c.Selected);
        if (allMain && !job.Target.IsAudio() && result.Duration + tolerance < job.File.Duration)
            throw new FfmpegException(F($"Doğrulama başarısız: süre {job.File.Duration:g} yerine {result.Duration:g}."));
        return result;
    }

    /// <summary>Dönüştürmeden, dosyayı bulunduğu klasörde düzene göre yeniden adlandırır.</summary>
    public static async Task<string> RenameAsync(Job job, NameFormat name, int number, int total, CancellationToken ct = default)
    {
        var source = job.File.Path;
        var crc = OutputName.UsesCrc(OutputName.Choose(job, name)) ? await OutputName.Crc32Async(source, ct) : "";
        var final = Path.Combine(Path.GetDirectoryName(source)!, OutputName.Build(job, name, number, total, crc, inPlace: true) + Path.GetExtension(source));
        if (final == source) return source;
        Directory.CreateDirectory(Path.GetDirectoryName(final)!);
        // Yalnızca büyük/küçük harf değişiyorsa hedef zaten kaynağın kendisidir.
        if (!final.Equals(source, StringComparison.OrdinalIgnoreCase)) final = Unique(final);
        File.Move(source, final);
        return final;
    }

    private static string Unique(string path)
    {
        var candidate = path;
        for (int i = 1; File.Exists(candidate); i++)
            candidate = Path.Combine(Path.GetDirectoryName(path)!, $"{Path.GetFileNameWithoutExtension(path)} ({i}){Path.GetExtension(path)}");
        return candidate;
    }
}
