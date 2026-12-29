namespace NebulaMediaManager.Core;

public enum StreamAction { Copy, Convert, Encode, Unsupported }

/// <param name="Codec">FFmpeg kodlayıcı adı; kopyalamada "copy".</param>
public sealed record StreamPlan(StreamAction Action, string Codec, string Note);

/// <summary>Hangi akışın hangi taşıyıcıya nasıl gireceğini belirler.</summary>
public static class ContainerRules
{
    private static readonly StreamPlan Copy = new(StreamAction.Copy, "copy", "kopyalanır");

    public static string Extension(Container c) => c switch
        { Container.Mkv => ".mkv", Container.Mp4 => ".mp4", Container.WebM => ".webm", Container.M4a => ".m4a", Container.Mp3 => ".mp3", _ => ".opus" };

    public static StreamPlan Plan(MediaStream s, Job job, Compatibility compatibility) => s.Type switch
    {
        StreamType.Video => Video(s, job, compatibility),
        StreamType.Audio => Audio(s, job),
        _ => Subtitle(s, job.Target),
    };

    private static StreamPlan Video(MediaStream s, Job job, Compatibility compatibility)
    {
        if (job.Target.IsAudio()) return No("Ses dosyası video taşımaz");
        var codec = Formats.VideoCodecs(job.Target).Contains(job.Video) ? job.Video : VideoCodec.Auto;
        bool fits = job.Target switch
        {
            Container.WebM => s.Format is "VP8" or "VP9" or "AV1",
            Container.Mp4 => s.Format is "AVC" or "HEVC" or "AV1" or "VP9" or "MPEG-4 Visual",
            _ => true,
        };
        bool wanted = codec == VideoCodec.Auto || s.Format == Formats.FormatName(codec);
        bool shrink = job.MaxHeight > 0 && s.Height > job.MaxHeight;
        bool burn = job.BurnSubtitle is not null;
        bool encode = !fits || !wanted || shrink || burn || job.Mode == EncodeMode.Always ||
            job.Mode == EncodeMode.IfRecommended && compatibility.EncodeVideo;
        if (!encode) return compatibility.FixLevel ? Copy with { Note = "kopyalanır, level etiketi 4.1 yapılır" } : Copy;

        var why = burn ? "altyazı gömüleceği için" : !fits ? $"{s.Format} bu taşıyıcıya girmediği için" : shrink ? $"{job.MaxHeight}p'ye küçültülüp" : "";
        if (codec == VideoCodec.Auto) codec = job.Target == Container.WebM ? VideoCodec.Vp9 : VideoCodec.H264;
        var (encoder, text) = codec switch
        {
            VideoCodec.H265 => ("libx265", "H.265'e"), VideoCodec.Av1 => ("libsvtav1", "AV1'e"),
            VideoCodec.Vp9 => ("libvpx-vp9", "VP9'a"), _ => ("libx264", "H.264 High@4.1'e"),
        };
        return new(StreamAction.Encode, encoder, $"{why} {text} kodlanır".Trim());
    }

    private static StreamPlan Audio(MediaStream s, Job job)
    {
        bool fits = job.Target switch
        {
            Container.Mp4 => s.Format is "AAC" or "AC-3" or "E-AC-3" or "MP3" or "Opus" or "ALAC",
            Container.WebM => s.Format is "Opus" or "Vorbis",
            Container.Opus => s.Format == "Opus",
            Container.M4a => s.Format is "AAC" or "ALAC",
            Container.Mp3 => s.Format == "MP3",
            _ => true,
        };
        var codec = Formats.AudioCodecs(job.Target).Contains(job.Audio) ? job.Audio : AudioCodec.Auto;
        if (codec != AudioCodec.Auto) fits = s.Format == Formats.FormatName(codec);
        // İstenen bit hızından düşük kaynak yeniden kodlanmaz; dosya büyür, kalite artmaz.
        if (job.AudioKbps > 0 && codec != AudioCodec.Flac && s.BitRate > job.AudioKbps * 1100L) fits = false;
        if (job.Stereo && s.Channels > 2) fits = false;
        if (codec == AudioCodec.Auto && fits && job.Mode != EncodeMode.OnlyIfContainerRequires && job.Target == Container.Mp4 && s.Format != "AAC") fits = false;
        if (fits) return Copy;
        if (codec == AudioCodec.Auto) codec = job.Target switch
            { Container.WebM or Container.Opus => AudioCodec.Opus, Container.Mp3 => AudioCodec.Mp3, _ => AudioCodec.Aac };
        var (encoder, text) = codec switch
        {
            AudioCodec.Opus => ("libopus", "Opus'a"), AudioCodec.Mp3 => ("libmp3lame", "MP3'e"),
            AudioCodec.Ac3 => ("ac3", "AC-3'e"), AudioCodec.Flac => ("flac", "FLAC'a"), _ => ("aac", "AAC'ye"),
        };
        return new(StreamAction.Encode, encoder, $"{text} kodlanır");
    }

    private static StreamPlan Subtitle(MediaStream s, Container target)
    {
        if (target.IsAudio()) return No("Ses dosyası altyazı taşımaz");
        if (target == Container.Mkv)
            return s.Format is "Timed Text" or "tx3g" ? new(StreamAction.Convert, "srt", "SRT'ye dönüşür") : Copy;
        if (s.IsImageSubtitle) return No($"{s.Format} bu taşıyıcıya taşınamaz, MKV seçin");
        var note = s.Format is "ASS" or "SSA" ? "metne dönüşür, stil kaybolur" : "metne dönüşür";
        if (target == Container.WebM)
            return s.Format == "WebVTT" ? Copy : new(StreamAction.Convert, "webvtt", note);
        return s.Format is "Timed Text" or "tx3g" ? Copy : new(StreamAction.Convert, "mov_text", note);
    }

    private static StreamPlan No(string note) => new(StreamAction.Unsupported, "", note);
}
