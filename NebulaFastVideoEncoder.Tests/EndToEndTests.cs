using System.Text;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder.Tests;

/// <summary>Gerçek ffmpeg ve MediaInfo ile, üretilen kısa videolar üzerinde çalışır.</summary>
public abstract class MediaTest : IDisposable
{
    // Klasör adı bilerek filtre ve kabuk için zor karakterler içerir.
    protected readonly string _dir = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"nebula test's [ç,ş]; {Guid.NewGuid():N}")).FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    protected string P(string name) => Path.Combine(_dir, name);

    protected const string Video = "testsrc2=s=320x240:r=24:d=4";
    protected const string Audio = "sine=f=440:d=4";
    protected const string Srt = "1\n00:00:00,500 --> 00:00:03,500\nŞu çığ öğüdü\n";

    protected static Task Ff(params string[] args) => Ffmpeg.RunAsync(["-y", .. args], TimeSpan.Zero);

    protected async Task<MediaFile> SourceMkv(params string[] videoArgs)
    {
        File.WriteAllText(P("s.srt"), Srt);
        File.WriteAllText(P("font.ttf"), "sahte");
        File.WriteAllText(P("ch.txt"), ";FFMETADATA1\n[CHAPTER]\nTIMEBASE=1/1000\nSTART=0\nEND=2000\ntitle=Bir\n[CHAPTER]\nTIMEBASE=1/1000\nSTART=2000\nEND=4000\ntitle=Iki\n");
        await Ff("-f", "lavfi", "-i", "color=red:s=64x64:d=1", "-frames:v", "1", "-update", "1", P("k.jpg"));
        if (videoArgs.Length == 0) videoArgs = ["-c:v", "libx264", "-pix_fmt", "yuv420p"];
        await Ff(["-f", "lavfi", "-i", Video, "-f", "lavfi", "-i", Audio, "-i", P("s.srt"), "-i", P("ch.txt"),
            "-map", "0", "-map", "1", "-map", "1", "-map", "2", "-map", "2", "-map_metadata", "3", .. videoArgs,
            "-c:a:0", "aac", "-c:a:1", "ac3", "-c:s:0", "ass", "-c:s:1", "srt",
            "-metadata", "title=Film", "-metadata", "comment=www.reklam.example", "-metadata", "REKLAM=evet",
            "-metadata:s:a:0", "language=tur", "-metadata:s:a:1", "language=eng", "-metadata:s:a:1", "title=Reklam Ses",
            "-metadata:s:s:0", "language=tur", "-disposition:s:1", "forced",
            "-attach", P("font.ttf"), "-metadata:s:t:0", "mimetype=font/ttf",
            "-attach", P("k.jpg"), "-metadata:s:t:1", "mimetype=image/jpeg", "-metadata:s:t:1", "filename=cover.jpg", P("film.mkv")]);
        return await MediaAnalyzer.AnalyzeAsync(P("film.mkv"));
    }

    protected static async Task<string> VideoHash(string path) =>
        Encoding.ASCII.GetString((await Ffmpeg.CaptureAsync(["-loglevel", "error", "-i", path, "-map", "0:V:0", "-f", "md5", "-"])).Output);

    protected static async Task<string> AudioHash(string path) =>
        Encoding.ASCII.GetString((await Ffmpeg.CaptureAsync(["-loglevel", "error", "-i", path, "-map", "0:a", "-c", "copy", "-f", "md5", "-"])).Output);

    protected sealed class SyncProgress(Action<double> action) : IProgress<double> { public void Report(double value) => action(value); }
}

public sealed class RemuxTests : MediaTest
{
    [Fact]
    public async Task Analysis_reads_everything()
    {
        File.WriteAllText(P("film.tr.forced.srt"), Srt);
        var f = await SourceMkv();
        Assert.Equal(["AVC", "AAC", "AC-3", "ASS", "SubRip", "SubRip"], f.Streams.Select(s => s.Format));
        Assert.Equal([0, 1, 2, 3, 4], f.Streams.Take(5).Select(s => s.Index));
        Assert.Equal(["tur", "eng"], f.Of(StreamType.Audio).Select(s => s.Language));
        Assert.True(f.Streams[4].Forced);
        Assert.Equal("tur", f.Streams[5].Language); Assert.True(f.Streams[5].Forced); Assert.NotNull(f.Streams[5].ExternalPath);
        Assert.Equal("Film", f.Tags["title"]);
        Assert.True(f.HasChapters); Assert.True(f.CoverIndex > 0); Assert.Equal(1, f.AttachmentCount);
        Assert.InRange(f.Duration.TotalSeconds, 3.9, 4.2);
    }

    [Fact]
    public async Task Remux_to_mp4_keeps_video_and_cleans_tags()
    {
        File.WriteAllText(P("film.tr.srt"), Srt);
        var f = await SourceMkv();
        var job = new Job(f) { Target = Container.Mp4 };
        job.Choices[2].Selected = false;
        job.Choices[1].Title = "Türkçe";
        job.Tags["title"] = "Yeni Ad"; job.Tags.Remove("comment");
        var progress = new List<double>();
        var path = await JobRunner.RunAsync(job, null, false, new SyncProgress(progress.Add));
        var o = await MediaAnalyzer.AnalyzeAsync(path);
        Assert.Equal(await VideoHash(f.Path), await VideoHash(path));
        Assert.Equal(3, o.Of(StreamType.Subtitle).Count(s => s.ExternalPath is null));
        Assert.Equal("Yeni Ad", o.Tags["title"]); Assert.False(o.Tags.ContainsKey("comment"));
        Assert.Equal("tur", o.Streams[1].Language); Assert.Equal("Türkçe", o.Streams[1].Title);
        Assert.Equal(2, o.ChapterCount); Assert.True(o.CoverIndex > 0);
        Assert.Contains("Iki", (await Ffmpeg.CaptureAsync(["-i", path])).Log);
        Assert.Equal(CompatibilityStatus.Universal, CompatibilityChecker.Check(o).Status);
        Assert.Contains(progress, p => p > 0.9);
        Assert.Empty(Directory.GetFiles(_dir, ".nebula-*"));
    }

    [Fact]
    public async Task Overwrite_mkv_keeps_fonts_cover_and_ass()
    {
        var f = await SourceMkv();
        var path = await JobRunner.RunAsync(new Job(f) { Target = Container.Mkv }, null, overwrite: true);
        Assert.Equal(f.Path, path);
        var o = await MediaAnalyzer.AnalyzeAsync(path);
        Assert.Equal(f.Streams.Select(s => s.Format), o.Streams.Select(s => s.Format));
        Assert.Equal(1, o.AttachmentCount); Assert.True(o.CoverIndex > 0); Assert.True(o.Streams[4].Forced);
        var log = (await Ffmpeg.CaptureAsync(["-i", path])).Log;
        Assert.DoesNotContain("REKLAM", log); Assert.Contains("Iki", log); Assert.Contains("font.ttf", log);
    }

    [Fact]
    public async Task Dropping_metadata_removes_all()
    {
        var o = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(
            new Job(await SourceMkv()) { Target = Container.Mkv, KeepTags = false, KeepChapters = false, KeepCover = false }, P("out"), false));
        Assert.Empty(o.Tags); Assert.False(o.HasChapters); Assert.Equal(-1, o.CoverIndex);
    }
}

public sealed class EncodeTests : MediaTest
{
    [Fact]
    public async Task Hi10p_is_encoded_with_burned_subtitle()
    {
        var f = await SourceMkv("-c:v", "libx264", "-pix_fmt", "yuv420p10le");
        Assert.Equal(CompatibilityStatus.EncodeRecommended, CompatibilityChecker.Check(f).Status);
        var plain = new Job(f) { Mode = EncodeMode.IfRecommended };
        var burned = new Job(f) { Mode = EncodeMode.IfRecommended, BurnSubtitle = f.Streams[3] };
        var a = await JobRunner.RunAsync(plain, P("a"), false);
        var b = await JobRunner.RunAsync(burned, P("b"), false);
        Assert.Equal(CompatibilityStatus.Universal, CompatibilityChecker.Check(await MediaAnalyzer.AnalyzeAsync(a)).Status);
        // Altyazı alt bölgeyi değiştirmeli, üst bölgeyi neredeyse aynı bırakmalı.
        double top = await Psnr(a, b, "0"), bottom = await Psnr(a, b, "2*ih/3");
        Assert.True(top - bottom > 8, $"üst {top:0.0} dB, alt {bottom:0.0} dB");
    }

    private static async Task<double> Psnr(string a, string b, string y)
    {
        var part = $"trim=1:3,crop=iw:ih/3:0:{y}";
        var log = (await Ffmpeg.CaptureAsync(["-i", a, "-i", b, "-lavfi",
            $"[0:V:0]{part}[x];[1:V:0]{part}[z];[x][z]psnr", "-f", "null", "-"])).Log;
        return double.Parse(log.Split("average:")[1].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task External_ansi_subtitle_is_burned_and_muxed()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        File.WriteAllBytes(P("film.srt"), Encoding.GetEncoding(1254).GetBytes(Srt));
        var f = await SourceMkv();
        var external = f.Streams.Single(s => s.ExternalPath is not null);
        var path = await JobRunner.RunAsync(new Job(f) { Target = Container.Mkv, BurnSubtitle = external }, P("o"), false);
        var srt = (await Ffmpeg.CaptureAsync(["-loglevel", "error", "-i", path, "-map", "0:s:2", "-f", "srt", "-"])).Output;
        Assert.Contains("Şu çığ öğüdü", Encoding.UTF8.GetString(srt));
    }

    [Fact]
    public async Task Level_label_is_fixed_without_encoding()
    {
        var f = await SourceMkv("-c:v", "libx264", "-pix_fmt", "yuv420p", "-bsf:v", "h264_metadata=level=5.1");
        Assert.True(CompatibilityChecker.Check(f).FixLevel);
        var path = await JobRunner.RunAsync(new Job(f), null, false);
        Assert.Equal(4.1, (await MediaAnalyzer.AnalyzeAsync(path)).Video!.Level);
        Assert.Equal(await VideoHash(f.Path), await VideoHash(path));
    }

    [Fact]
    public async Task Webm_and_opus_targets()
    {
        await Ff("-f", "lavfi", "-i", Video, "-f", "lavfi", "-i", "anoisesrc=d=4:a=0.1,aformat=channel_layouts=5.1(side)", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "ac3", P("a.mkv"));
        var f = await MediaAnalyzer.AnalyzeAsync(P("a.mkv"));
        var webm = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(new Job(f) { Target = Container.WebM }, null, false));
        Assert.Equal(["VP9", "Opus"], webm.Streams.Select(s => s.Format));
        Assert.Equal(6, webm.Streams[1].Channels);
        // WebM'deki Opus yeniden kodlanmadan çıkarılır.
        var opusJob = new Job(webm) { Target = Container.Opus };
        Assert.Equal("copy", FfmpegCommandBuilder.Select(opusJob, CompatibilityChecker.Check(webm)).Single().Plan.Codec);
        var opus = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(opusJob, null, false));
        Assert.Equal("Opus", Assert.Single(opus.Streams).Format);
    }

    [Fact]
    public async Task Existing_output_is_never_overwritten_and_cancel_leaves_nothing()
    {
        var f = await SourceMkv();
        File.WriteAllText(P("film.mp4"), "dokunma");
        Assert.Equal(P("film (1).mp4"), await JobRunner.RunAsync(new Job(f), null, overwrite: true));
        Assert.Equal("dokunma", File.ReadAllText(P("film.mp4")));
        var before = Directory.GetFiles(_dir).Length;
        using var cts = new CancellationTokenSource(); // süreyle değil ilk ilerlemede iptal: bilgisayar yoğunken de aynı sonuç
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => JobRunner.RunAsync(
            new Job(f) { Mode = EncodeMode.Always, Preset = "veryslow" }, null, false, new SyncProgress(_ => cts.Cancel()), cts.Token));
        Assert.Equal(before, Directory.GetFiles(_dir).Length);
    }
}

public sealed class AudioAndDetectionTests : MediaTest
{
    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task Mp3_has_single_tag_format(bool id3v1)
    {
        await Ff("-f", "lavfi", "-i", Audio, "-c:a", "libmp3lame", "-write_id3v1", "1", "-write_apetag", "1", "-metadata", "title=Eski", "-metadata", "REKLAM=evet", P("a.mp3"));
        var hash = await AudioHash(P("a.mp3"));
        AudioTagger.Write(P("a.mp3"), new Dictionary<string, string> { ["title"] = "Şarkı", ["artist"] = "Sanatçı", ["date"] = "1999", ["track"] = "3" }, id3v1, clean: true);
        var bytes = File.ReadAllBytes(P("a.mp3"));
        Assert.Equal("ID3", Encoding.ASCII.GetString(bytes, 0, 3)); Assert.Equal(3, bytes[3]);
        Assert.Equal(id3v1, Encoding.ASCII.GetString(bytes, bytes.Length - 128, 3) == "TAG");
        Assert.DoesNotContain("REKLAM", Encoding.Latin1.GetString(bytes).Replace("\0", ""));
        Assert.DoesNotContain("TSSE", Encoding.Latin1.GetString(bytes));
        Assert.DoesNotContain("APETAGEX", Encoding.Latin1.GetString(bytes));
        var f = await MediaAnalyzer.AnalyzeAsync(P("a.mp3"));
        Assert.Equal("Şarkı", f.Tags["title"]); Assert.Equal("Sanatçı", f.Tags["artist"]); Assert.StartsWith("1999", f.Tags["date"]);
        Assert.Equal(hash, await AudioHash(P("a.mp3")));
        AudioTagger.Clear(P("a.mp3"));
        Assert.Empty((await MediaAnalyzer.AnalyzeAsync(P("a.mp3"))).Tags);
        Assert.Equal(hash, await AudioHash(P("a.mp3")));
    }

    [Theory] [InlineData("a.opus", "libopus")] [InlineData("a.m4a", "aac")]
    public async Task Opus_and_m4a_tags(string name, string codec)
    {
        await Ff("-f", "lavfi", "-i", Audio, "-c:a", codec, "-metadata", "title=Eski", P(name));
        var hash = await AudioHash(P(name));
        AudioTagger.Write(P(name), new Dictionary<string, string> { ["title"] = "Şarkı", ["album"] = "Albüm" }, false);
        var tags = (await MediaAnalyzer.AnalyzeAsync(P(name))).Tags;
        Assert.Equal("Şarkı", tags["title"]); Assert.Equal("Albüm", tags["album"]);
        AudioTagger.Clear(P(name));
        Assert.False((await MediaAnalyzer.AnalyzeAsync(P(name))).Tags.ContainsKey("title"));
        Assert.Equal(hash, await AudioHash(P(name)));
    }

    [Fact]
    public async Task Detects_synthetic_grain_and_flat_animation()
    {
        await Ff("-f", "lavfi", "-i", "color=gray:s=640x360:r=24:d=4,noise=alls=25:allf=t", "-c:v", "libx264", "-crf", "8", P("g.mkv"));
        Assert.Equal(Tune.Grain, (await SourceDetector.DetectAsync(await MediaAnalyzer.AnalyzeAsync(P("g.mkv")))).Tune);
        // Düz renk zemin üzerinde her iki karede bir hareket eden kutu
        await Ff("-f", "lavfi", "-i", "color=0x4080c0:s=640x360:r=12:d=4,drawbox=x=200:y=120:w=80:h=80:color=white:t=fill,scroll=h=0.02,fps=24", "-c:v", "libx264", "-crf", "12", P("c.mkv"));
        Assert.Equal(Tune.Animation, (await SourceDetector.DetectAsync(await MediaAnalyzer.AnalyzeAsync(P("c.mkv")))).Tune);
    }

    [Fact]
    public async Task Thumbnail_from_frame_and_cover()
    {
        var mkv = await SourceMkv("-c:v", "libx264", "-pix_fmt", "yuv420p10le");
        foreach (var f in new[] { mkv, mkv with { CoverIndex = -1 } })
            Assert.Equal([0xFF, 0xD8], (await Thumbnails.CreateAsync(f))!.Take(2));
        await Ff("-f", "lavfi", "-i", Audio, P("a.wav"));
        Assert.Null(await Thumbnails.CreateAsync(await MediaAnalyzer.AnalyzeAsync(P("a.wav"))));
    }

    [Fact]
    public async Task Fingerprint_is_generated()
    {
        await Ff("-f", "lavfi", "-i", "anoisesrc=d=15", P("f.wav"));
        Assert.True((await OnlineMetadata.FingerprintAsync(P("f.wav"))).Length > 50);
    }
}
