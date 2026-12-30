using System.Runtime.InteropServices;
using System.Text.Json;

namespace NebulaFastVideoEncoder.Core;

/// <summary>libmediainfo.dll için en küçük sarmalayıcı: dosyayı açar, JSON raporunu döndürür.</summary>
internal static partial class MediaInfoNative
{
    private const string Dll = "libmediainfo";

    [LibraryImport(Dll)] private static partial nint MediaInfo_New();
    [LibraryImport(Dll)] private static partial void MediaInfo_Delete(nint handle);
    [LibraryImport(Dll, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nuint MediaInfo_Open(nint handle, string path);
    [LibraryImport(Dll)] private static partial void MediaInfo_Close(nint handle);
    [LibraryImport(Dll, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint MediaInfo_Option(nint handle, string option, string value);
    [LibraryImport(Dll)] private static partial nint MediaInfo_Inform(nint handle, nuint reserved);

    // "Output" ayarı kitaplık genelinde olduğundan çağrılar sıraya alınır.
    private static readonly Lock Gate = new();

    /// <summary>Her parça için alan adı → değer sözlüğü.</summary>
    public static List<Dictionary<string, string>> ReadTracks(string path)
    {
        lock (Gate)
        {
            var handle = MediaInfo_New();
            if (handle == 0) throw new InvalidOperationException(T("MediaInfo başlatılamadı."));
            try
            {
                MediaInfo_Option(handle, "Output", "JSON");
                if (MediaInfo_Open(handle, path) == 0) throw new IOException(F($"Dosya açılamadı: {path}"));
                var json = Marshal.PtrToStringUni(MediaInfo_Inform(handle, 0)) ?? "";
                MediaInfo_Close(handle);
                return Parse(json);
            }
            finally { MediaInfo_Delete(handle); }
        }
    }

    private static List<Dictionary<string, string>> Parse(string json)
    {
        var result = new List<Dictionary<string, string>>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("media", out var media) || media.ValueKind != JsonValueKind.Object ||
            !media.TryGetProperty("track", out var tracks)) return result;
        foreach (var track in tracks.EnumerateArray())
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in track.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String) fields[p.Name] = p.Value.GetString()!;
            result.Add(fields);
        }
        return result;
    }
}
