using ATL;
using ATL.AudioData;
using static ATL.AudioData.MetaDataIOFactory;

namespace NebulaFastVideoEncoder.Core;

/// <summary>Ses verisine dokunmadan etiketleri tek biçimde günceller veya siler.</summary>
public static class AudioTagger
{
    // ID3v2.3 eski cihazlar dahil en yaygın okunan sürümdür.
    private static readonly ReadWriteOptions Options = new() { ID3v2_tagSubVersion = 3, UseFileNameWhenNoTitle = false };

    public static bool Supports(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".m4a" or ".opus" or ".ogg" or ".flac";

    /// <param name="clean">Düzenlenebilir alanlar dışındaki etiketleri de siler.</param>
    public static void Write(string path, IReadOnlyDictionary<string, string> tags, bool id3v1,
        bool clean = false, bool keepCover = true) => Modify(path, copy =>
    {
        var track = new Track(copy, Options);
        track.Title = tags.GetValueOrDefault("title", "");
        track.Artist = tags.GetValueOrDefault("artist", "");
        track.Album = tags.GetValueOrDefault("album", "");
        track.Genre = tags.GetValueOrDefault("genre", "");
        track.Comment = tags.GetValueOrDefault("comment", "");
        track.TrackNumberStr = tags.GetValueOrDefault("track", "");
        var date = tags.GetValueOrDefault("date", "");
        if (DateTime.TryParse(date, System.Globalization.CultureInfo.InvariantCulture, out var full) && date.Length > 7) track.Date = full;
        else track.Year = date.Length >= 4 && int.TryParse(date.AsSpan(0, 4), out var year) ? year : 0;

        if (clean)
        {
            track.AdditionalFields.Clear();
            track.Encoder = "";
        }
        if (!keepCover) track.EmbeddedPictures.Clear();

        if (!IsMp3(copy)) { Check(track.Save(null, Options)); return; }
        Check(track.Save(TagType.ID3V2, null, Options));
        RemoveIfPresent(copy, TagType.APE);
        RemoveIfPresent(copy, TagType.ID3V1);
        if (id3v1) Check(new Track(copy, Options).Save(TagType.ID3V1, null, Options));
    });

    public static void Clear(string path) => Modify(path, copy => Check(new Track(copy, Options).Remove(TagType.ANY, null, Options)));

    public static void SetCover(string path, string imagePath)
    {
        var track = new Track(path, Options);
        track.EmbeddedPictures.Clear();
        track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(File.ReadAllBytes(imagePath), PictureInfo.PIC_TYPE.Front));
        Check(track.Save(null, Options));
    }

    private static bool IsMp3(string path) => Path.GetExtension(path).Equals(".mp3", StringComparison.OrdinalIgnoreCase);

    private static void RemoveIfPresent(string path, TagType type) => new Track(path, Options).Remove(type, null, Options);

    private static void Check(bool ok) { if (!ok) throw new IOException(T("Etiket yazılamadı.")); }

    /// <summary>Özgün dosya, kopyadaki işlem başarıyla bitince değişir.</summary>
    private static void Modify(string path, Action<string> action)
    {
        var copy = Path.Combine(Path.GetDirectoryName(path)!, $".nebula-{Guid.NewGuid():N}{Path.GetExtension(path)}");
        try
        {
            File.Copy(path, copy);
            action(copy);
            File.Move(copy, path, overwrite: true);
        }
        finally { if (File.Exists(copy)) File.Delete(copy); }
    }
}
