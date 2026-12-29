using System.Text;

namespace NebulaMediaManager.Core;

/// <summary>Tek işi güvenle çalıştırır: geçici dosyaya yazar, doğrular, sonra yerine taşır.</summary>
public static class JobRunner
{
    /// <returns>Oluşan dosyanın yolu.</returns>
    public static async Task<string> RunAsync(Job job, string? outputFolder, bool overwrite,
        IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var source = job.File.Path;
        var folder = outputFolder ?? Path.GetDirectoryName(source)!;
        Directory.CreateDirectory(folder);
        var extension = ContainerRules.Extension(job.Target);
        var final = Path.Combine(folder, Path.GetFileNameWithoutExtension(source) + extension);
        bool replacesSource = string.Equals(final, source, StringComparison.OrdinalIgnoreCase);
        // "Üzerine yaz" yalnızca kaynağın kendisini değiştirir; ilgisiz bir dosyayı ezmez.
        if (!(overwrite && replacesSource)) final = Unique(final);

        var partial = Path.Combine(folder, $".nebula-{Guid.NewGuid():N}{extension}");
        var temp = Directory.CreateTempSubdirectory("nebula-");
        try
        {
            var cover = job.KeepCover ? await ExtractCoverAsync(job.File, temp.FullName, ct) : null;
            var subtitles = PrepareSubtitles(job, temp.FullName);
            var args = FfmpegCommandBuilder.Build(job, partial, cover, subtitles);
            await Ffmpeg.RunAsync(args, job.File.Duration, progress, ct);
            if (job.Target == Container.Opus && cover is not null) AudioTagger.SetCover(partial, cover);
            await VerifyAsync(job, partial, ct);
            File.Move(partial, final, overwrite: overwrite && replacesSource);
            return final;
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

    private static async Task VerifyAsync(Job job, string output, CancellationToken ct)
    {
        var result = await MediaAnalyzer.AnalyzeAsync(output, ct);
        var expected = FfmpegCommandBuilder.Select(job, CompatibilityChecker.Check(job.File));
        foreach (var type in Enum.GetValues<StreamType>())
        {
            int want = expected.Count(e => e.Choice.Source.Type == type), got = result.Of(type).Count();
            if (want != got) throw new FfmpegException($"Doğrulama başarısız: {want} {type} akışı beklenirken {got} bulundu.");
        }
        // Altyazı sürenin sonunu uzatabilir; yalnızca kısalma hatadır.
        var tolerance = TimeSpan.FromSeconds(Math.Max(2, job.File.Duration.TotalSeconds * 0.02));
        bool allMain = job.Choices.Where(c => c.Source.Type != StreamType.Subtitle).All(c => c.Selected);
        if (allMain && job.Target != Container.Opus && result.Duration + tolerance < job.File.Duration)
            throw new FfmpegException($"Doğrulama başarısız: süre {job.File.Duration:g} yerine {result.Duration:g}.");
    }

    private static string Unique(string path)
    {
        var candidate = path;
        for (int i = 1; File.Exists(candidate); i++)
            candidate = Path.Combine(Path.GetDirectoryName(path)!, $"{Path.GetFileNameWithoutExtension(path)} ({i}){Path.GetExtension(path)}");
        return candidate;
    }
}
