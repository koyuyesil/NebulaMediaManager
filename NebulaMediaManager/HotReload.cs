[assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(NebulaMediaManager.HotReload))]

namespace NebulaMediaManager;

/// <summary>Kod değişikliği çalışan uygulamaya uygulanınca pencereyi yeniden çizdirir. Yalnızca geliştirme sırasında çağrılır.</summary>
internal static class HotReload
{
    public static event Action? Updated;
    internal static void UpdateApplication(Type[]? _) => Updated?.Invoke();
}
