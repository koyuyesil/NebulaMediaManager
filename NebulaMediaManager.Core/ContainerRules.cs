namespace NebulaMediaManager.Core;

public enum StreamAction { Copy, Convert, Encode, Unsupported }

/// <param name="Codec">FFmpeg kodlayıcı adı; kopyalamada "copy".</param>
public sealed record StreamPlan(StreamAction Action, string Codec, string Note);

/// <summary>Hangi akışın hangi taşıyıcıya nasıl gireceğini belirler.</summary>
public static class ContainerRules
{
    private static readonly StreamPlan Copy = new(StreamAction.Copy, "copy", "kopyalanır");

    public static string Extension(Container c) => c switch
        { Container.Mkv => ".mkv", Container.Mp4 => ".mp4", Container.WebM => ".webm", _ => ".opus" };

    public static StreamPlan Plan(MediaStream s, Job job, Compatibility compatibility) => s.Type switch
    {
        StreamType.Video => Video(s, job, compatibility),
        StreamType.Audio => Audio(s, job),
        _ => Subtitle(s, job.Target),
    };

    private static StreamPlan Video(MediaStream s, Job job, Compatibility compatibility)
    {
        if (job.Target == Container.Opus) return No("Opus dosyası video taşımaz");
        bool fits = job.Target switch
        {
            Container.WebM => s.Format is "VP8" or "VP9" or "AV1",
            Container.Mp4 => s.Format is "AVC" or "HEVC" or "AV1" or "VP9" or "MPEG-4 Visual",
            _ => true,
        };
        bool burn = job.BurnSubtitle is not null;
        bool encode = !fits || burn || job.Mode == EncodeMode.Always ||
            job.Mode == EncodeMode.IfRecommended && compatibility.EncodeVideo;
        if (!encode) return compatibility.FixLevel ? Copy with { Note = "kopyalanır, level etiketi 4.1 yapılır" } : Copy;

        var why = burn ? "altyazı gömüleceği için" : !fits ? $"{s.Format} bu taşıyıcıya girmediği için" : "";
        return job.Target == Container.WebM
            ? new(StreamAction.Encode, "libvpx-vp9", $"{why} VP9'a kodlanır".Trim())
            : new(StreamAction.Encode, "libx264", $"{why} H.264 High@4.1'e kodlanır".Trim());
    }

    private static StreamPlan Audio(MediaStream s, Job job)
    {
        bool fits = job.Target switch
        {
            Container.Mp4 => s.Format is "AAC" or "AC-3" or "E-AC-3" or "MP3" or "Opus" or "ALAC",
            Container.WebM => s.Format is "Opus" or "Vorbis",
            Container.Opus => s.Format == "Opus",
            _ => true,
        };
        if (fits && job.Mode != EncodeMode.OnlyIfContainerRequires && job.Target == Container.Mp4 && s.Format != "AAC") fits = false;
        if (fits) return Copy;
        return job.Target is Container.WebM or Container.Opus
            ? new(StreamAction.Encode, "libopus", "Opus'a kodlanır")
            : new(StreamAction.Encode, "aac", "AAC'ye kodlanır");
    }

    private static StreamPlan Subtitle(MediaStream s, Container target)
    {
        if (target == Container.Opus) return No("Opus dosyası altyazı taşımaz");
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
