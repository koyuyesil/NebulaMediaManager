namespace NebulaFastVideoEncoder.Core;

public enum VideoCodec { Auto, H264, H265, Av1, Vp9 }
public enum AudioCodec { Auto, Aac, Mp3, Opus, Ac3, Flac }

/// <summary>Kullanıcının adlandırıp sakladığı çıktı biçimi.</summary>
public sealed record CustomFormat
{
    public string Name { get; init; } = "";
    public Container Target { get; init; } = Container.Mp4;
    public VideoCodec Video { get; init; }
    /// <summary>0: özgün boyut. Küçük videolar büyütülmez.</summary>
    public int MaxHeight { get; init; }
    public int Crf { get; init; } = Job.DefaultCrf;
    public string Preset { get; init; } = Job.DefaultPreset;
    public AudioCodec Audio { get; init; }
    /// <summary>0: kanal sayısına göre seçilir.</summary>
    public int AudioKbps { get; init; }
    public bool Stereo { get; init; }

    public void Apply(Job job)
    {
        (job.CustomName, job.Target, job.Mode) = (Name, Target, EncodeMode.OnlyIfContainerRequires);
        (job.Video, job.MaxHeight, job.Crf, job.Preset) = (Video, MaxHeight, Crf, Preset);
        (job.Audio, job.AudioKbps, job.Stereo) = (Audio, AudioKbps, Stereo);
    }
}

/// <summary>Uzantılar ve hangi taşıyıcının hangi kodlayıcıyı kabul ettiği.</summary>
public static class Formats
{
    /// <summary>Listeye eklenebilen dosyalar.</summary>
    public static readonly string[] Extensions =
        [".mkv", ".mp4", ".m4v", ".mov", ".webm", ".avi", ".ts", ".m2ts", ".wmv", ".mpg", ".opus", ".mp3", ".m4a", ".ogg", ".flac", ".mka"];

    public static bool IsAudio(this Container c) => c is Container.Opus or Container.M4a or Container.Mp3;

    public static IReadOnlyList<VideoCodec> VideoCodecs(Container c) => c switch
    {
        _ when c.IsAudio() => [],
        Container.WebM => [VideoCodec.Auto, VideoCodec.Vp9, VideoCodec.Av1],
        _ => [VideoCodec.Auto, VideoCodec.H264, VideoCodec.H265, VideoCodec.Av1, VideoCodec.Vp9],
    };

    public static IReadOnlyList<AudioCodec> AudioCodecs(Container c) => c switch
    {
        Container.Mkv => [AudioCodec.Auto, AudioCodec.Aac, AudioCodec.Mp3, AudioCodec.Opus, AudioCodec.Ac3, AudioCodec.Flac],
        Container.Mp4 => [AudioCodec.Auto, AudioCodec.Aac, AudioCodec.Mp3, AudioCodec.Opus, AudioCodec.Ac3],
        _ => [AudioCodec.Auto], // bu taşıyıcıların tek uygun ses biçimi vardır
    };

    /// <summary>FFmpeg kodlayıcısının ürettiği biçim; kopyalamada null.</summary>
    public static VideoCodec? CodecOf(string encoder) => encoder switch
    {
        "libx264" => VideoCodec.H264, "libx265" => VideoCodec.H265, "libsvtav1" => VideoCodec.Av1, "libvpx-vp9" => VideoCodec.Vp9,
        _ when !GpuEncoder.Is(encoder) => null,
        _ => encoder[..encoder.IndexOf('_')] switch { "h264" => VideoCodec.H264, "hevc" => VideoCodec.H265, "av1" => VideoCodec.Av1, _ => VideoCodec.Vp9 },
    };

    /// <summary>MediaInfo'daki adı.</summary>
    public static string FormatName(VideoCodec c) => c switch
        { VideoCodec.H265 => "HEVC", VideoCodec.Av1 => "AV1", VideoCodec.Vp9 => "VP9", _ => "AVC" };

    public static string FormatName(AudioCodec c) => c switch
        { AudioCodec.Mp3 => "MP3", AudioCodec.Opus => "Opus", AudioCodec.Ac3 => "AC-3", AudioCodec.Flac => "FLAC", _ => "AAC" };
}
