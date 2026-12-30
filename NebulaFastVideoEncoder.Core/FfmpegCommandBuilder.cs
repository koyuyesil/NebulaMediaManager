using System.Globalization;

namespace NebulaFastVideoEncoder.Core;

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
        if (streams.Count == 0) throw new InvalidOperationException(T("Hedefe taşınacak akış seçilmedi."));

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
        bool coverAsStream = coverPath is not null && (job.Target is Container.Mp4 or Container.M4a or Container.Mp3);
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
                else AddAudioEncoder(args, spec, choice.Source, plan.Codec, job);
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

        // Eski çalarlar ID3v2.3 okur; ffmpeg varsayılanı 2.4'tür.
        if (job.Target == Container.Mp3) args.AddRange(["-id3v2_version", "3", "-write_id3v1", job.WriteId3v1 && job.KeepTags ? "1" : "0"]);
        if (job.Target is Container.Mp4 or Container.M4a) args.AddRange(["-movflags", "+faststart"]);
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
        return job.Target.IsAudio() ? list.Take(1).ToList() : list;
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

        var (width, height) = OutputSize(s, job, codec);
        if (height < s.Height - 1) filters.Add($"scale={width}:{height}");
        else if (s.Width % 2 != 0 || s.Height % 2 != 0) filters.Add("crop=trunc(iw/2)*2:trunc(ih/2)*2");

        // H.265 ve AV1 10-bit kaynağı (HDR dahil) olduğu gibi taşıyabilir.
        var format = Formats.CodecOf(codec);
        bool tenBit = s.BitDepth > 8 && format is (VideoCodec.H265 or VideoCodec.Av1);
        if (format == VideoCodec.H264)
        {
            var output = s with { Width = width, Height = height };
            double fps = s.Fps;
            while (output.Macroblocks * fps > CompatibilityChecker.MaxMacroblocksPerSecond) fps /= 2;
            if (fps != s.Fps) filters.Add($"fps={fps.ToString("0.#####", CultureInfo.InvariantCulture)}");
        }
        if (format == VideoCodec.H265 && job.Target == Container.Mp4) args.AddRange([$"-tag:{spec}", "hvc1"]);
        if (filters.Count > 0) args.AddRange([$"-filter:{spec}", string.Join(',', filters)]);
        if (GpuEncoder.Is(codec)) { args.AddRange(GpuEncoder.Arguments(spec, codec, job.Crf, job.Preset, tenBit, job.Gpu?.Basic.Contains(codec) == true)); return; }

        // Aynı görsel kalite için her kodlayıcının CRF ölçeği kaydırılır.
        switch (codec)
        {
            case "libvpx-vp9":
                args.AddRange([$"-crf:{spec}", (job.Crf + 11).ToString(), $"-b:{spec}", "0", "-row-mt", "1",
                    "-deadline", "good", "-cpu-used", "3"]);
                break;
            case "libsvtav1":
                var speed = job.Preset switch { "veryfast" => "10", "fast" => "8", "slow" => "5", "slower" => "4", _ => "6" };
                args.AddRange([$"-crf:{spec}", (job.Crf + 10).ToString(), $"-preset:{spec}", speed]);
                break;
            case "libx265":
                args.AddRange([$"-crf:{spec}", (job.Crf + 2).ToString(), $"-preset:{spec}", job.Preset]);
                // x265'te "film" ayarı yoktur.
                if (job.Tune is Tune.Animation or Tune.Grain) args.AddRange([$"-tune:{spec}", job.Tune.ToString().ToLowerInvariant()]);
                break;
            default:
                var output = s with { Width = width, Height = height };
                args.AddRange([$"-preset:{spec}", job.Preset, $"-crf:{spec}", job.Crf.ToString(),
                    $"-profile:{spec}", "high", $"-level:{spec}", "4.1",
                    $"-refs:{spec}", Math.Min(CompatibilityChecker.MaxRefs(output), 5).ToString(),
                    $"-maxrate:{spec}", "50M", $"-bufsize:{spec}", "62500k"]);
                if (job.Tune != Tune.None) args.AddRange([$"-tune:{spec}", job.Tune.ToString().ToLowerInvariant()]);
                break;
        }
        args.AddRange([$"-pix_fmt:{spec}", tenBit ? "yuv420p10le" : "yuv420p"]);
    }

    /// <summary>Kodlanan görüntünün boyutu. Hiçbir zaman büyütmez; H.264'te level 4.1 sınırını aşmaz.</summary>
    public static (int Width, int Height) OutputSize(MediaStream s, Job job, string codec)
    {
        double scale = job.MaxHeight > 0 && s.Height > job.MaxHeight ? (double)job.MaxHeight / s.Height : 1;
        var size = Even(scale);
        if (Formats.CodecOf(codec) == VideoCodec.H264 && (s with { Width = size.Width, Height = size.Height }).Macroblocks > CompatibilityChecker.MaxFrameMacroblocks)
            size = Even(Math.Min(1920.0 / s.Width, 1080.0 / s.Height));
        return size;

        (int Width, int Height) Even(double k) => ((int)Math.Round(s.Width * k / 2 - 0.01) * 2, (int)Math.Round(s.Height * k / 2 - 0.01) * 2);
    }

    public static int OutputChannels(MediaStream s, Job job, string codec) =>
        Math.Min(s.Channels == 0 ? 2 : s.Channels, job.Stereo || codec == "libmp3lame" ? 2 : codec == "ac3" ? 6 : 8);

    private static void AddAudioEncoder(List<string> args, string spec, MediaStream s, string codec, Job job)
    {
        int source = s.Channels == 0 ? 2 : s.Channels, channels = OutputChannels(s, job, codec);
        if (codec != "flac")
        {
            int kbps = job.AudioKbps > 0 ? job.AudioKbps : codec switch
            {
                "libopus" => channels * 64,
                "ac3" when channels > 2 => 448,
                _ => channels <= 2 ? 192 : channels * 64,
            };
            int limit = codec switch { "libopus" => Math.Min(channels * 256, 510), "libmp3lame" => 320, "ac3" => 640, _ => 512 };
            args.AddRange([$"-b:{spec}", $"{Math.Min(kbps, limit)}k"]);
        }
        // Kodlayıcılar DTS/AC-3'ün "5.1(side)" düzenini doğrudan kabul etmeyebilir.
        if (source > 2) args.AddRange([$"-filter:{spec}", "aformat=channel_layouts=" +
            (channels <= 2 ? "stereo" : codec == "ac3" ? "5.1|stereo" : "7.1|5.1|stereo")]);
    }

    /// <summary>Filtre değeri iki kez çözümlenir: önce seçenek, sonra filtre zinciri düzeyinde.</summary>
    public static string EscapeFilter(string path)
    {
        return Escape(Escape(path.Replace('\\', '/'), "\\':"), "\\'[],;");

        static string Escape(string text, string special) =>
            string.Concat(text.Select(c => special.Contains(c) ? "\\" + c : c.ToString()));
    }
}
