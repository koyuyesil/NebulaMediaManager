using System.Text.RegularExpressions;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder.Tests;

/// <summary>samples klasöründeki her dosya açılabilmeli ve her hedefe dönüşebilmeli.</summary>
public abstract class SampleTest : MediaTest
{
    protected static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "samples", name);

    protected async Task ConvertAll(Container target)
    {
        foreach (var path in Directory.GetFiles(Sample("")).Where(f => Formats.Extensions.Contains(Path.GetExtension(f)) && !Path.GetFileName(f).StartsWith("karsilastirma-")))
        {
            var file = await MediaAnalyzer.AnalyzeAsync(path);
            if (file.Video is null && !target.IsAudio()) continue;
            var output = await JobRunner.RunAsync(new Job(file) { Target = target, MaxHeight = target == Container.WebM ? 180 : 0 }, _dir, false, name: new("{format} {ad} {ses}"));
            var o = await MediaAnalyzer.AnalyzeAsync(output);
            Assert.Equal(target.IsAudio(), o.Video is null);
            if (target.IsAudio()) Assert.Equal(target switch { Container.M4a => "AAC", Container.Mp3 => "MP3", _ => "Opus" }, Assert.Single(o.Streams).Format);
            Assert.InRange(o.Duration.TotalSeconds, 1.8, 2.4);
        }
    }
}

public sealed class SampleVideoTests : SampleTest
{
    [Fact] public async Task Samples_are_at_least_1080p_and_say_what_they_are()
    {
        foreach (var path in Directory.GetFiles(Sample("")).Where(f => Formats.Extensions.Contains(Path.GetExtension(f))))
        {
            if ((await MediaAnalyzer.AnalyzeAsync(path)).Video is not { } v) continue;
            var name = Path.GetFileName(path);
            if (!Regex.IsMatch(name, "^(h26|vp9|av1|mpeg|wmv|karsilastirma)")) continue; // klasöre konmuş başka dosyalar
            Assert.True(v.Height >= 1080, name);
            Assert.Contains($"{v.Height}{(v.Interlaced ? "i" : "p")}", name);
            var format = v.Format switch { "AVC" => "h264", "HEVC" => "h265", "VP9" => "vp9", "AV1" => "av1", "MPEG-4 Visual" => "mpeg4", "MPEG Video" => "mpeg2", _ => "wmv2" };
            Assert.Contains(format, name);
            if (name.Contains("hdr")) Assert.True(v.Hdr);
        }
    }

    [Fact] public void Every_supported_extension_has_a_sample() => Assert.Empty(
        Formats.Extensions.Except(Directory.GetFiles(Sample("")).Select(Path.GetExtension)));

    [Theory] [InlineData(Container.Mkv)] [InlineData(Container.Mp4)] [InlineData(Container.WebM)]
    public Task Samples_convert(Container target) => ConvertAll(target);
}

public sealed class SampleAudioTests : SampleTest
{
    [Theory] [InlineData(Container.M4a)] [InlineData(Container.Mp3)] [InlineData(Container.Opus)]
    public Task Samples_convert(Container target) => ConvertAll(target);

    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task Mp3_from_video_has_cover_tags_and_optional_id3v1(bool id3v1)
    {
        var job = new Job(await SourceMkv()) { WriteId3v1 = id3v1, KeepChapters = false };
        job.Tags["artist"] = "Sanatçı";
        Profiles.Apply(job, Profile.AudioOnly);
        Assert.Equal(Container.M4a, job.Target); // varsayılan AAC
        foreach (var target in new[] { Container.M4a, Container.Mp3 })
        {
            job.Target = target;
            var path = await JobRunner.RunAsync(job, P("out"), false, name: new(@"{sanatçı}\{başlık}"));
            Assert.Equal(Path.Combine(P("out"), "Sanatçı", "Film" + ContainerRules.Extension(target)), path);
            var o = await MediaAnalyzer.AnalyzeAsync(path);
            Assert.Equal("Film", o.Tags["title"]); Assert.Equal("Sanatçı", o.Tags["artist"]); Assert.True(o.CoverIndex >= 0);
            if (target != Container.Mp3) continue;
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(3, bytes[3]);
            Assert.Equal(id3v1, System.Text.Encoding.ASCII.GetString(bytes, bytes.Length - 128, 3) == "TAG");
        }
    }
}

public sealed class NamingTests : SampleTest
{
    [Fact]
    public async Task Crc_in_name_matches_the_file()
    {
        // Etiketi olmayan dosya yedek düzeni kullanır.
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("h264-8bit-aac-1080p.mkv")));
        job.Tags.Clear();
        var path = await JobRunner.RunAsync(job, _dir, false, name: new("{sanatçı} - {başlık}", "{ad} - {sıra} [{res} {vcodec} {acodec}] [{crc}]"), number: 7, total: 120);
        Assert.Equal($"h264-8bit-aac-1080p - 007 [1080p H.264 AAC] [{await OutputName.Crc32Async(path)}].mp4", Path.GetFileName(path));
        File.WriteAllText(P("c.txt"), "123456789");
        Assert.Equal("CBF43926", await OutputName.Crc32Async(P("c.txt"))); // CRC-32 standart denetim değeri
    }

    [Fact]
    public async Task Renames_audio_in_place_without_touching_other_files()
    {
        File.Copy(Sample("ses-mp3.mp3"), P("a.mp3"));
        File.WriteAllText(P("Nebula - Deneme.mp3"), "dokunma");
        var before = File.ReadAllBytes(P("a.mp3"));
        var path = await JobRunner.RenameAsync(new Job(await MediaAnalyzer.AnalyzeAsync(P("a.mp3"))), new("%artist% - %title%"), 1, 1);
        Assert.Equal(P("Nebula - Deneme (1).mp3"), path);
        Assert.Equal(before, File.ReadAllBytes(path)); Assert.False(File.Exists(P("a.mp3")));
        Assert.Equal("dokunma", File.ReadAllText(P("Nebula - Deneme.mp3")));
    }
}

public sealed class CustomFormatTests : SampleTest
{
    [Theory]
    [InlineData(Container.Mp4, VideoCodec.H265, AudioCodec.Mp3, "HEVC", "MP3")]
    [InlineData(Container.Mkv, VideoCodec.Av1, AudioCodec.Flac, "AV1", "FLAC")]
    [InlineData(Container.Mkv, VideoCodec.Vp9, AudioCodec.Ac3, "VP9", "AC-3")]
    [InlineData(Container.WebM, VideoCodec.Av1, AudioCodec.Auto, "AV1", "Opus")]
    [InlineData(Container.Mp4, VideoCodec.H264, AudioCodec.Opus, "AVC", "Opus")]
    public async Task Codecs_and_size(Container target, VideoCodec video, AudioCodec audio, string videoFormat, string audioFormat)
    {
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("h264-10bit-iki-ses-iki-altyazi-1080p.mkv")));
        new CustomFormat { Name = "x", Target = target, Video = video, Audio = audio, MaxHeight = 120, AudioKbps = 96, Preset = "veryfast" }.Apply(job);
        var o = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(job, _dir, false));
        Assert.Equal(videoFormat, o.Video!.Format); Assert.Equal(120, o.Video.Height);
        Assert.Equal(video is VideoCodec.H265 or VideoCodec.Av1 ? 10 : 8, o.Video.BitDepth);
        Assert.All(o.Of(StreamType.Audio), a => Assert.Equal(audioFormat, a.Format));
    }
}
