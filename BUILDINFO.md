# Build info planı

Program adı, firma, site ve derleme bilgisi tek yerden gelir; pencere başlığı, Hakkında penceresi ve `.exe` özellikleri aynı şeyi yazar.
Üretimi `Directory.Build.targets` yapar. Dosya geneldir: başka projelere hiçbir şeyi değiştirilmeden kopyalanır.

## Başlık düzeni

```
Program adı - KoyuMavi Teknoloji - aerospace.tr - v1.0.0.21 (2026-12-30, abc1234)
```

Örnek: `Nebula Fast Video Encoder - KoyuMavi Teknoloji - aerospace.tr - v1.0.0.21 (2026-12-30, abc1234)`

- **Program adı:** Proje adından gelir ve sözcüklere ayrılır: `NebulaFastVideoEncoder` → Nebula Fast Video Encoder.
- **Sürüm:** `VersionPrefix` ve commit sayısı. İlk üç sayıyı siz değiştirirsiniz, dördüncü her commit'te kendiliğinden artar.
- **Commit:** Sonundaki `*`, commit edilmemiş değişiklikle derlendiğini gösterir.
- **Debug:** Release dışındaki derlemelerde sona yapılandırma adı eklenir.

## Başka projeye ekleme

1. `Directory.Build.targets` dosyasını çözüm klasörüne kopyalayın. Klasörde bu adda bir dosya varsa bunu `BuildInfo.targets`
   adıyla kopyalayıp oradan `<Import Project="BuildInfo.targets" />` ile çağırın.
2. Pencerede kullanın:

```csharp
Title = BuildInfo.Title;   // WinUI, WPF
Text = BuildInfo.Title;    // WinForms
```

`.csproj` değişmez. Farklı bir değer gerekirse `.csproj` içine yazılan geçerli olur:

```xml
<Product>Farklı Program Adı</Product>
<Company>Farklı Firma</Company>
<Website>ornek.com</Website>
<VersionPrefix>2.0.0</VersionPrefix>
```

Sınıf, projenin `RootNamespace` ad alanında oluşur; başka bir ad alanı için `BuildInfoNamespace` yazılır.
Yalnızca çalıştırılabilir C# projelerinde (`Exe`, `WinExe`) üretilir.

| Değer | Örnek |
|---|---|
| `BuildInfo.Title` | Ad ve derleme bilgisi (pencere başlığı) |
| `BuildInfo.Name` | `Program Adı - KoyuMavi Teknoloji - aerospace.tr` |
| `BuildInfo.Build` | `v1.0.0.21 (2026-12-30, abc1234)` |
| `Product`, `Company`, `Website`, `Version`, `Date`, `Commit`, `Configuration` | Tek tek değerler |

## Kararlar

- Dosya her derlemede `obj` içine üretilir, depoya girmez. İçerik değişmediyse yeniden derleme olmaz; bu yüzden saat değil gün yazılır.
- Git yoksa derleme durmaz: numara 0 olur, commit yazılmaz.
- Commit sayısı dala göre değişir ve `git clone --depth 1` ile eksik çıkar; yayınlar tam kopyadan alınmalıdır.
- Yayın, commit'ten sonra alınır; önce alınırsa sürümde `*` görünür.
- Dar pencerede üst çubuk yalnızca program adını gösterir; görev çubuğunda tamamı kalır.
