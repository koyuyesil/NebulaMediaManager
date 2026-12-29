using System.Globalization;

namespace NebulaMediaManager.Core;

/// <summary>Job → FFmpeg argümanları. Dosya sistemi ve süreçle ilgilenmez.</summary>
public static class FfmpegCommandBuilder
{
    /// <param name="coverPath">Önceden ayıklanmış kapak resmi veya null.</param>
    /// <param name="subtitlePaths">Yandaki altyazının UTF-8 kopyası: özgün yol → kopya yol.</param>
    public static List<string> Build(Job job, string output, string? coverPath = null,
        IReadOnlyDictionary<string, string>? subtitlePaths = null)
    {
        var file = job.File;
        var compatibility = CompatibilityChecker.Check(file);
        var streams = Select(job, compatibility);
        if (streams.Count == 0) throw new InvalidOperationException("Hedefe taşınacak akış seçilmedi.");

        var args = new List<string> { "-y" };
        if (file.ContainerFormat is "AVI" or "MPEG-TS" or "MPEG-PS") args.AddRange(["-fflags", "+genpts"]);
        args.AddRange(["-i", file.Path]);

        string Local(string path) => subtitlePaths?.GetValueOrDefault(path) ?? path;
        var inputs = new Dictionary<string, int>();
        foreach (var path in streams.Select(s => s.Choice.Source.ExternalPath).OfType<string>().Distinct())
        {
            inputs[path] = inputs.Count + 1;
            args.AddRange(["-i", Local(path)]);
        }
        bool coverAsStream = coverPath is not null && job.Target == Container.Mp4;
        if (coverAsStream) args.AddRange(["-i", coverPath!]);

        foreach (var (choice, _) in streams)
        {
            var s = choice.Source;
            args.AddRange(["-map", s.ExternalPath is null ? $"0:{s.Index}" : $"{inputs[s.ExternalPath]}:0"]);
        }
        if (coverAsStream) args.AddRange(["-map", $"{inputs.Count + 1}:0"]);

        bool attachments = job.Target == Container.Mkv && job.KeepAttachments && file.AttachmentCount > 0;
        if (attachments) args.AddRange(["-map", "0:t", "-c:t", "copy"]);

        AddMetadata(args, job, attachments);

        int video = 0, audio = 0, subtitle = 0;
        foreach (var (choice, plan) in streams)
        {
            var spec = choice.Source.Type switch
            {
                StreamType.Video => $"v:{video++}",
                StreamType.Audio => $"a:{audio++}",
                _ => $"s:{subtitle++}",
            };
            args.AddRange([$"-c:{spec}", plan.Codec]);
            if (plan.Action == StreamAction.Encode)
            {
                if (choice.Source.Type == StreamType.Video) AddVideoEncoder(args, spec, choice.Source, plan.Codec, job, Local);
                else AddAudioEncoder(args, spec, choice.Source, plan.Codec);
            }
            else if (choice.Source.Type == StreamType.Video) AddVideoCopyFixes(args, spec, choice.Source, job, compatibility);

            args.AddRange([$"-metadata:s:{spec}", $"title={choice.Title}"]);
            args.AddRange([$"-metadata:s:{spec}", $"language={(choice.Language == "" ? "und" : choice.Language)}"]);
            var flags = (choice.Default ? "+default" : "") + (choice.Forced ? "+forced" : "");
            args.AddRange([$"-disposition:{spec}", flags == "" ? "0" : flags]);
        }

        if (coverAsStream) args.AddRange([$"-c:v:{video}", "copy", $"-disposition:v:{video}", "attached_pic"]);
        else if (coverPath is not null && job.Target == Container.Mkv)
        {
            int n = attachments ? file.AttachmentCount : 0;
            args.AddRange(["-attach", coverPath,
                $"-metadata:s:t:{n}", $"mimetype={(file.CoverIsPng ? "image/png" : "image/jpeg")}",
                $"-metadata:s:t:{n}", $"filename=cover{Path.GetExtension(coverPath)}"]);
        }

        if (job.Target == Container.Mp4) args.AddRange(["-movflags", "+faststart"]);
        if (job.CleanTags || !job.KeepTags) args.AddRange(["-fflags", "+bitexact"]);
        args.Add(output);
        return args;
    }

    /// <summary>İşaretli ve hedefin desteklediği akışlar; video, ses, altyazı sırasıyla.</summary>
    public static List<(StreamChoice Choice, StreamPlan Plan)> Select(Job job, Compatibility compatibility)
    {
        var list = job.Choices.Where(c => c.Selected)
            .Select(c => (Choice: c, Plan: ContainerRules.Plan(c.Source, job, compatibility)))
            .Where(x => x.Plan.Action != StreamAction.Unsupported)
            .OrderBy(x => x.Choice.Source.Type).ToList();
        return job.Target == Container.Opus ? list.Take(1).ToList() : list;
    }

    private static void AddMetadata(List<string> args, Job job, bool attachments)
    {
        bool clean = job.CleanTags || !job.KeepTags;
        if (clean)
        {
            // Kısa yazım ("-map_metadata -1") bölüm adlarını da sildiği için kullanılmaz.
            args.AddRange(["-map_metadata:g", "-1", "-map_metadata:s", "-1"]);
            // Yazı tiplerinin adı ve türü de akış etiketidir; onlar korunmalı.
            if (attachments)
                for (int i = 0; i < job.File.AttachmentCount; i++)
                    args.AddRange([$"-map_metadata:s:t:{i}", $"0:s:t:{i}"]);
        }
        args.AddRange(["-map_chapters", job.KeepChapters ? "0" : "-1"]);
        if (!job.KeepTags) return;
        // Boş değer etiketi siler.
        foreach (var key in job.Tags.Keys.Union(job.File.Tags.Keys, StringComparer.OrdinalIgnoreCase))
            args.AddRange(["-metadata", $"{key}={job.Tags.GetValueOrDefault(key, "")}"]);
    }

    private static void AddVideoCopyFixes(List<string> args, string spec, MediaStream s, Job job, Compatibility c)
    {
        if (s.Format == "AVC" && c.FixLevel) args.AddRange([$"-bsf:{spec}", "h264_metadata=level=4.1"]);
        if (s.Format == "MPEG-4 Visual" && job.File.ContainerFormat == "AVI")
            args.AddRange([$"-bsf:{spec}", "mpeg4_unpack_bframes"]);
        if (s.Format == "HEVC" && job.Target == Container.Mp4) args.AddRange([$"-tag:{spec}", "hvc1"]);
    }

    private static void AddVideoEncoder(List<string> args, string spec, MediaStream s, string codec, Job job,
        Func<string, string> local)
    {
        var filters = new List<string>();
        if (s.Interlaced) filters.Add("bwdif=mode=send_frame");
        if (job.BurnSubtitle is { } sub)
            filters.Add($"subtitles=filename={EscapeFilter(sub.ExternalPath is { } p ? local(p) : job.File.Path)}" +
                (sub.ExternalPath is null ? $":si={sub.TypeIndex}" : ""));

        if (codec == "libvpx-vp9")
        {
            args.AddRange([$"-crf:{spec}", (job.Crf + 11).ToString(), $"-b:{spec}", "0", "-row-mt", "1",
                "-deadline", "good", "-cpu-used", "3"]);
        }
        else
        {
            var output = s;
            if (s.Macroblocks > CompatibilityChecker.MaxFrameMacroblocks)
            {
                filters.Add("scale=1920:1080:force_original_aspect_ratio=decrease:force_divisible_by=2");
                output = s with { Width = 1920, Height = 1080 };
            }
            else if (s.Width % 2 != 0 || s.Height % 2 != 0) filters.Add("crop=trunc(iw/2)*2:trunc(ih/2)*2");

            double fps = s.Fps;
            while (output.Macroblocks * fps > CompatibilityChecker.MaxMacroblocksPerSecond) fps /= 2;
            if (fps != s.Fps) filters.Add($"fps={fps.ToString("0.#####", CultureInfo.InvariantCulture)}");

            args.AddRange([$"-preset:{spec}", job.Preset, $"-crf:{spec}", job.Crf.ToString(),
                $"-profile:{spec}", "high", $"-level:{spec}", "4.1",
                $"-refs:{spec}", Math.Min(CompatibilityChecker.MaxRefs(output), 5).ToString(),
                $"-maxrate:{spec}", "50M", $"-bufsize:{spec}", "62500k"]);
            if (job.Tune != Tune.None) args.AddRange([$"-tune:{spec}", job.Tune.ToString().ToLowerInvariant()]);
        }
        args.AddRange([$"-pix_fmt:{spec}", "yuv420p"]);
        if (filters.Count > 0) args.AddRange([$"-filter:{spec}", string.Join(',', filters)]);
    }

    private static void AddAudioEncoder(List<string> args, string spec, MediaStream s, string codec)
    {
        int channels = s.Channels == 0 ? 2 : s.Channels;
        int kbps = codec == "libopus" ? Math.Min(channels * 64, 450) : channels <= 2 ? 192 : Math.Min(channels * 64, 512);
        args.AddRange([$"-b:{spec}", $"{kbps}k"]);
        // libopus ve aac, DTS/AC-3'ün "5.1(side)" düzenini doğrudan kabul etmeyebilir.
        if (channels > 2) args.AddRange([$"-filter:{spec}", "aformat=channel_layouts=7.1|5.1|stereo"]);
    }

    /// <summary>Filtre değeri iki kez çözümlenir: önce seçenek, sonra filtre zinciri düzeyinde.</summary>
    public static string EscapeFilter(string path)
    {
        return Escape(Escape(path.Replace('\\', '/'), "\\':"), "\\'[],;");

        static string Escape(string text, string special) =>
            string.Concat(text.Select(c => special.Contains(c) ? "\\" + c : c.ToString()));
    }
}
