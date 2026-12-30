using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NebulaFastVideoEncoder.Core;
using static NebulaFastVideoEncoder.Core.Loc;

namespace NebulaFastVideoEncoder.Tests;

public sealed class LabelTests : SampleTest
{
    [Theory]
    [InlineData("h264-8bit-aac-1080p.mp4", true, true)] [InlineData("h264-8bit-aac-1080p.m4v", true, true)]
    [InlineData("h264-8bit-aac-1080p.mkv", true, false)] [InlineData("h264-8bit-aac-1080p.mov", true, false)] // aynı video, tarayıcının açmadığı taşıyıcı
    [InlineData("vp9-opus-1080p.webm", false, true)] [InlineData("h264-10bit-iki-ses-iki-altyazi-1080p.mkv", false, false)] [InlineData("mpeg4-mp3-1080p.avi", false, false)]
    [InlineData("ses-mp3.mp3", false, true)] [InlineData("ses-aac.m4a", false, true)] [InlineData("ses-opus.opus", false, true)] [InlineData("ses-ac3.mka", false, false)]
    [InlineData("h265-8bit-aac-1080p.mp4", false, false)] [InlineData("h265-10bit-hdr-aac-1080p.mkv", false, false)] [InlineData("av1-opus-1080p.mp4", false, true)]
    [InlineData("h264-yanlis-level-1080p.mp4", false, true)] [InlineData("h264-4k-2160p.mp4", false, true)] [InlineData("h264-taramali-1080i.ts", true, false)]
    public async Task Dxva_and_web(string name, bool dxva, bool web)
    {
        var c = CompatibilityChecker.Check(await MediaAnalyzer.AnalyzeAsync(Sample(name)));
        Assert.Equal((dxva, web), (c.Dxva, c.Web));
    }

    [Fact] public void Video_details_decide_the_labels()
    {
        var avc = new MediaStream { Type = StreamType.Video, Format = "AVC", Profile = "High", Level = 4.1, BitDepth = 8, Chroma = "4:2:0", Width = 1920, Height = 1080, Fps = 24, Refs = 4 };
        (bool, bool) For(MediaStream v, string audio = "AAC") => CompatibilityChecker.Check(new MediaFile
            { Path = "a.mp4", ContainerFormat = "MPEG-4", Streams = [v, new() { Type = StreamType.Audio, Format = audio }] }) is var c ? (c.Dxva, c.Web) : default;
        Assert.Equal((true, true), For(avc));
        Assert.Equal((true, false), For(avc with { Interlaced = true }));
        Assert.Equal((false, true), For(avc with { Level = 5.1 }));                  // oynatıcı etikete bakıp DXVA'yı kapatabilir
        Assert.Equal((false, true), For(avc with { Width = 3840, Height = 2160 }));
        Assert.Equal((false, false), For(avc with { BitDepth = 10, Profile = "High 10" }));
        Assert.Equal((false, false), For(avc with { Format = "HEVC" }));
        Assert.Equal((true, false), For(avc, "AC-3"));
    }
}

public sealed class GpuTests(Xunit.Abstractions.ITestOutputHelper output) : SampleTest
{
    private static GpuSupport Card(string suffix) => new("Test", new Dictionary<VideoCodec, string>
        { [VideoCodec.H264] = "h264" + suffix, [VideoCodec.H265] = "hevc" + suffix, [VideoCodec.Av1] = "av1" + suffix });

    [Theory] [InlineData("_nvenc")] [InlineData("_qsv")] [InlineData("_amf")]
    public async Task Ffmpeg_accepts_the_options(string suffix)
    {
        foreach (var encoder in new[] { "h264", "hevc", "av1" }.Concat(suffix == "_qsv" ? ["vp9"] : []).Select(c => c + suffix))
            foreach (var preset in new[] { "veryfast", "fast", "medium", "slow", "slower", "yalın" })
            {
                // Kart yoksa kodlayıcı açılmaz, ama yanlış seçenek ondan önce ayrı bir hatayla reddedilir.
                bool tenBit = preset == "slow" && !encoder.StartsWith("h264");
                var log = (await Ffmpeg.CaptureAsync(["-loglevel", "warning", "-f", "lavfi", "-i", "testsrc2=s=640x360:r=24", "-frames:v", "2",
                    "-c:v:0", encoder, .. GpuEncoder.Arguments("v:0", encoder, 28, preset, tenBit, basic: preset == "yalın"), "-f", "null", "-"])).Log;
                Assert.DoesNotMatch("(?i)option not found|unrecognized option|unable to parse|error (setting|applying|parsing)|undefined constant|out of range|unknown encoder|has not been used|incompatible pixel", log);
            }
    }

    [Fact] public async Task Card_is_used_only_for_what_it_supports()
    {
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("h264-8bit-aac-1080p.mkv"))) { Gpu = Card("_nvenc"), Mode = EncodeMode.OnlyIfContainerRequires };
        Assert.False(JobSummary.Of(job).OnGpu); // kopyalanan video için gerekmez
        job.Mode = EncodeMode.Always;
        Assert.True(JobSummary.Of(job).OnGpu);
        Assert.Contains("h264_nvenc", FfmpegCommandBuilder.Build(job, "a.mp4"));
        Assert.Equal("h264-8bit-aac-1080p [1080p H.264 8bit]", OutputName.Build(job, new("{ad} [{res} {video} {bit}]")));
        job.Target = Container.WebM;
        Assert.False(JobSummary.Of(job).OnGpu); // bu kart VP9 kodlamaz
        Assert.Contains("libvpx-vp9", FfmpegCommandBuilder.Build(job, "a.webm"));
    }

    [Fact] public async Task Falls_back_to_the_processor()
    {
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("h264-8bit-aac-1080p.mkv"))) { Gpu = Card("_olmayan_nvenc"), Mode = EncodeMode.Always };
        var o = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(job, _dir, false));
        Assert.Equal("AVC", o.Video!.Format); Assert.Null(job.Gpu);
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact] public async Task Every_vendor_gets_a_state_and_a_reason()
    {
        var found = await GpuEncoder.DetectAsync();
        Assert.Equal(Enum.GetValues<GpuVendor>(), found.Select(s => s.Vendor));
        foreach (var s in found)
        {
            output.WriteLine($"{s.Vendor}: {s.Card} · {(s.Support is null ? s.Problem : string.Join(", ", s.Support.Encoders.Values))}\n{s.Log}");
            Assert.Equal(s.Support is null, s.Problem != "");
        }
    }

    /// <summary>Aynı video, çalışan her teknikle aynı biçime kodlanır: hepsi DXVA uyumlu olmalı. Olmayan kart atlanır.</summary>
    [Theory] [InlineData(VideoCodec.H264)] [InlineData(VideoCodec.H265)]
    public async Task Every_technique_makes_the_same_kind_of_file(VideoCodec codec)
    {
        var file = await MediaAnalyzer.AnalyzeAsync(Sample("karsilastirma-kaynak-mpeg4-1080p.mkv"));
        var found = await GpuEncoder.DetectAsync();
        var results = new List<SpeedEntry>();
        foreach (var on in Enum.GetValues<EncodeOn>().Where(o => o == EncodeOn.Processor || found.Any(s => s.Support?.Encoders.ContainsKey(codec) == true && s.Vendor == GpuEncoder.VendorOf(o))))
        {
            var job = new Job(file) { Target = Container.Mp4, Video = codec, Mode = EncodeMode.Always, Gpu = GpuEncoder.Pick(found, on) };
            var o = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(job, _dir, false, name: new($"{on}")));
            Assert.Equal(on == EncodeOn.Processor, job.Gpu is null); // kart sessizce işlemciye dönmemeli
            Assert.Equal(Formats.FormatName(codec), o.Video!.Format);
            Assert.Equal((1920, 1080), (o.Video.Width, o.Video.Height));
            Assert.InRange(o.Duration.TotalSeconds, 3.8, 4.2);
            Assert.Equal(codec == VideoCodec.H264, CompatibilityChecker.Check(o).Dxva);
            Assert.Equal(on == EncodeOn.Processor, !GpuEncoder.Is(job.Speed!.Encoder));
            Assert.True(job.Speed.Seconds > 0 && job.Speed.OutputBytes > 0);
            results.Add(job.Speed);
        }
        output.WriteLine(SpeedLog.Table(results));
    }

    [Fact] public async Task Copied_video_has_no_speed()
    {
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("h264-8bit-aac-1080p.mkv"))) { Target = Container.Mp4 };
        await JobRunner.RunAsync(job, _dir, false);
        Assert.Null(job.Speed);
    }

    [Fact] public void Chosen_card_is_used()
    {
        static GpuSupport Of(string name, string suffix, params VideoCodec[] codecs) =>
            new(name, codecs.ToDictionary(c => c, c => (c == VideoCodec.H264 ? "h264" : c == VideoCodec.H265 ? "hevc" : "av1") + suffix));
        GpuStatus[] found = [new(GpuVendor.Nvidia, null, Of("N", "_nvenc", VideoCodec.H264)),
            new(GpuVendor.Intel, null, Of("I", "_qsv", VideoCodec.H264, VideoCodec.H265)), new(GpuVendor.Amd, null, null, "yok")];
        var auto = GpuEncoder.Pick(found, EncodeOn.Auto)!;
        Assert.Equal(("N + I", "h264_nvenc", "hevc_qsv"), (auto.Name, auto.Encoders[VideoCodec.H264], auto.Encoders[VideoCodec.H265]));
        Assert.Equal("h264_qsv", GpuEncoder.Pick(found, EncodeOn.Intel)!.Encoders[VideoCodec.H264]);
        Assert.Null(GpuEncoder.Pick(found, EncodeOn.Amd)); Assert.Null(GpuEncoder.Pick(found, EncodeOn.Processor));
    }

    [Theory]
    [InlineData("[h264_nvenc @ 01] Driver does not support the required nvenc API version. Required: 13.0 Found: 12.1\n[h264_nvenc @ 01] The minimum required Nvidia driver for nvenc is 570.0 or newer", "sürücü eski; en az 570.0 gerekli")]
    [InlineData("[h264_nvenc @ 01] Cannot load nvcuda.dll", "sürücü eksik ya da kart video kodlamak için çok eski")]
    [InlineData("[h264_nvenc @ 01] No capable devices found", "kart video kodlamayı desteklemiyor")]
    [InlineData("[vost#0:0/h264_qsv @ 02] [enc:h264_qsv @ 03] Genel\n[h264_qsv @ 01] Asıl neden", "Asıl neden")]
    public void Reason_is_readable(string log, string expected) => Assert.Equal(expected, GpuEncoder.Explain(log));

    [Fact] public void Nvidia_driver_is_written_as_on_its_site()
    {
        Assert.Equal("572.83", GraphicsCards.DriverText(GpuVendor.Nvidia, 32L << 48 | 15L << 16 | 7283));
        Assert.Equal("31.0.101.2111", GraphicsCards.DriverText(GpuVendor.Intel, 31L << 48 | 101L << 16 | 2111));
    }

    [Fact] public void Old_switch_still_means_processor()
    {
        Assert.Equal(EncodeOn.Processor, JsonSerializer.Deserialize<Settings>("""{"UseGpu":false}""")!.EncodeOn);
        Assert.Equal(EncodeOn.Auto, JsonSerializer.Deserialize<Settings>("""{"UseGpu":true}""")!.EncodeOn);
        Assert.DoesNotContain("UseGpu", JsonSerializer.Serialize(new Settings()));
    }
}

public sealed class ImportTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nebula-import").FullName;
    public void Dispose() => Directory.Delete(_root, true);
    private string P(params string[] parts) => Path.Combine([_root, .. parts]);

    [Fact] public void Old_settings_are_copied_once_and_kept()
    {
        Directory.CreateDirectory(P("Old", "ffmpeg"));
        File.WriteAllText(P("Old", "settings.json"), "eski");
        File.WriteAllText(P("Old", "ffmpeg", "ffmpeg.exe"), "x");
        Assert.Equal(P("New"), Settings.ImportOld(_root, "Old", "New"));
        Assert.True(File.Exists(P("New", "ffmpeg", "ffmpeg.exe")));
        Assert.True(File.Exists(P("Old", "settings.json")));
        File.WriteAllText(P("New", "settings.json"), "yeni");
        Settings.ImportOld(_root, "Old", "New");
        Assert.Equal("yeni", File.ReadAllText(P("New", "settings.json")));
    }

    [Fact] public void Nothing_is_created_without_old_settings()
    {
        Settings.ImportOld(_root, "Old", "New");
        Assert.Empty(Directory.GetFileSystemEntries(_root));
    }
}

/// <summary>Dil bütün uygulama için ortaktır; diğer testler Türkçe metin beklediğinden bunlar tek başına çalışır.</summary>
[CollectionDefinition("Dil", DisableParallelization = true)] public sealed class LanguageCollection;

[Collection("Dil")]
public sealed partial class LanguageTests : IDisposable
{
    public LanguageTests() => Loc.Use("tr");
    public void Dispose() => Loc.Use("tr");

    [GeneratedRegex(@"\b[TF]\((\$?)""((?:[^""\\]|\\.)*)""")] private static partial Regex Call();
    [GeneratedRegex(@"\{(\d+)[^{}]*\}")] private static partial Regex Hole();

    private static IEnumerable<string> Files([CallerFilePath] string here = "") => new[] { "NebulaFastVideoEncoder", "NebulaFastVideoEncoder.Core" }
        .SelectMany(p => Directory.GetFiles(Path.Combine(Path.GetDirectoryName(here)!, "..", p), "*.cs"));

    /// <summary>Koddaki $"{count:0} dosya" → sözlük anahtarı "{0:0} dosya".</summary>
    private static string Key(Match m)
    {
        int n = 0;
        var text = m.Groups[1].Value == "" ? m.Groups[2].Value
            : Regex.Replace(m.Groups[2].Value, @"\{([^{}]*)\}", h => "{" + n++ + Regex.Match(h.Groups[1].Value, @"(?<!:):[^:?]+$").Value + "}");
        return Regex.Unescape(text);
    }

    [Fact] public void Every_text_is_translated()
    {
        foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "lang"), "*.json"))
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
            var keys = Files().SelectMany(File.ReadLines).Where(l => !l.TrimStart().StartsWith("//")).SelectMany(l => Call().Matches(l)).Select(Key)
                .Concat(OutputName.Tokens.Select(t => t.Meaning)).Distinct().ToList();
            Assert.True(keys.Count > 300);
            Assert.Empty(keys.Except(texts.Keys));
            foreach (var (tr, other) in texts)
                Assert.Equal(Hole().Matches(tr).Select(m => m.Value).Order(), Hole().Matches(other).Select(m => m.Value).Order());
        }
    }

    [Fact] public void Switching_changes_texts_plurals_language_names_and_fields()
    {
        int one = 1, two = 2;
        Assert.Equal("Türkçe", System.Globalization.CultureInfo.GetCultureInfo("tur").DisplayName);
        Assert.Equal("2 dosya hazır", F($"{two} dosya hazır"));
        Loc.Use("en");
        Assert.Equal("Turkish", System.Globalization.CultureInfo.GetCultureInfo("tur").DisplayName);
        Assert.Equal("1 file ready", F($"{one} dosya hazır")); Assert.Equal("2 files ready", F($"{two} dosya hazır"));
        Assert.Equal("Settings", T("Ayarlar")); Assert.Equal("Çevrilmemiş", T("Çevrilmemiş"));
        const string saved = @"{sanatçı}\{ad} [{çözünürlük} {crc}] %title%";
        Assert.Equal(@"{artist}\{filename} [{res} {crc}] %title%", OutputName.Localize(saved));
        Assert.Equal(saved, OutputName.Normalize(OutputName.Localize(saved)));
        foreach (var (token, _) in OutputName.Tokens) Assert.Equal(token, OutputName.Normalize(OutputName.Localize(token)));
        Loc.Use("tr");
        Assert.Equal("Ayarlar", T("Ayarlar")); Assert.Equal(saved, OutputName.Localize(saved));
    }
}
