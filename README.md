# Nebula Fast Video Encoder

Windows için medya düzenleyici. Dosyaları mümkün olduğunca **yeniden kodlamadan** düzeltir: taşıyıcı değiştirir, akış seçer,
etiketleri toplu düzenler ve videonun nerede oynayacağını söyler.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/ana-koyu.png">
  <img src="docs/ana-acik.png" alt="Ana pencere: dosya listesi, uyumluluk durumu ve amaç kartları">
</picture>

## Özellikler
- **Uyumluluk:** Her dosyanın durumu ve nedeni (Evrensel uyumlu, Kodlamadan düzelir, Kısmen uyumlu, Encode önerilir); uygun olanlarda **DXVA** ve **Web** etiketi
- **Hazır amaçlar:** Hızlı düzelt, Her yerde oynat, Arşivle, Web için, Yalnızca ses; ayrıca kendi özel biçimlerin
- **Biçimler:** Çıktı olarak MKV, MP4, WebM, M4A, MP3 ve Opus; video için H.264, H.265, AV1 ve VP9
- **Ekran kartıyla kodlama:** NVIDIA NVENC, Intel Quick Sync ve AMD AMF; kart kodlayamazsa işlemciyle tamamlar
- **Hız raporu:** Her kodlamanın fps, süre ve boyutunu saklar; kartları ve ayarları karşılaştırmak için Excel'e kopyalanır
- **Altyazı:** Ayrı parça olarak taşıma; yoğun efektli fansub ve altyazı desteklemeyen oynatıcılar için görüntüye gömme
- **Etiketler:** Toplu düzenleme, MusicBrainz, AcoustID ve TMDB araması, etikete göre dosya adı
- **Arayüz:** Türkçe ve İngilizce; sistem, açık ve koyu tema; dokunmaya uygun; tepside çalışma

| Gelişmiş ayarlar ve kart seçimi | Hız raporu |
|---|---|
| ![Gelişmiş sekmesi: taşıyıcı, videoyu kodlayan ve kalite](docs/gelismis.png) | ![Hız raporu penceresi](docs/hiz-raporu.png) |

Ekran kartıyla kodlama henüz her marka kartta denenmedi. Kartın görünmüyorsa Gelişmiş sekmesindeki **Ekran kartları** bölümü
nedenini yazar; **Ayrıntıyı kopyala** ile alınan metin sorun bildirmek için yeterlidir.

Tasarım kararları [PLAN.md](PLAN.md), yapılacaklar [ROADMAP.md](ROADMAP.md), Nebula uygulamalarının ortak görünümü
[docs/DESIGN.md](docs/DESIGN.md) dosyasındadır.

## Kurulum
Windows 11 (64 bit) gerekir. Program şu iki ortak paketi kullanır, bunları içinde taşımaz:

- [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Windows App Runtime 2.7.2 (x64)](https://aka.ms/windowsappsdk/2.7/2.7.2/windowsappruntimeinstall-x64.exe)

İkisini kurduktan sonra [son sürümün](https://github.com/koyuyesil/nebula-fast-video-encoder/releases/latest) zip dosyasını bir klasöre çıkarıp `NebulaFastVideoEncoder.exe` dosyasını çalıştırın. Paketleri şu komutlarla da kurabilirsiniz:

```powershell
winget install Microsoft.DotNet.DesktopRuntime.10
winget install Microsoft.WindowsAppRuntime.2
```

## Derleme
Windows 11 ve .NET 10 SDK (veya üstü) gerekir.

```powershell
dotnet build NebulaFastVideoEncoder
powershell -ExecutionPolicy Bypass -File tools\get-ffmpeg.ps1   # yalnızca testler için, bir kez
dotnet test NebulaFastVideoEncoder.Tests
dotnet publish NebulaFastVideoEncoder -c Release -o publish
```

Visual Studio 2026'da `NebulaFastVideoEncoder.slnx` açılıp F5'e basılır.
Görünüm `*.Designer.cs` dosyalarındadır. WinUI 3'ün sürükle-bırak tasarımcısı yoktur; bu dosyalar elle düzenlenir.
Uygulama F5 ile (veya `dotnet watch --project NebulaFastVideoEncoder` ile) açıkken Designer dosyasını değiştirip Hot Reload
uygularsanız pencere, listedeki dosyalar korunarak hemen yeni haliyle çizilir.

## Projeler
- `NebulaFastVideoEncoder.Core`: analiz, kurallar, FFmpeg, etiketler, çevrimiçi kaynaklar, dil dosyaları (`lang`)
- `NebulaFastVideoEncoder`: WinUI 3 arayüzü (saf C#)
- `NebulaFastVideoEncoder.Tests`: kural ve uçtan uca testler
- `samples`: her uzantı ve durum için 1080p veya üstü örnek dosya ([liste](samples/README.md))
- `licenses`: kullanılan yazılımların lisans metinleri
- `tools/bootstrapper`: `setup.exe` için Windows App Runtime tanımı; `Microsoft.WindowsAppSDK` paketleri güncellenince bu da güncellenir

Yeni bir dil eklemek için `NebulaFastVideoEncoder.Core/lang/en.json` kopyalanıp çevrilir; uygulama dosyayı kendisi bulur.

Kartları aynı videoyla karşılaştıran testin ölçümlerini görmek için:

```powershell
dotnet test NebulaFastVideoEncoder.Tests --filter "FullyQualifiedName~Every_technique" --logger "console;verbosity=detailed"
```

## Lisans notu
Kullanılan yazılımlar ve lisansları uygulamada **Hakkında** penceresinde ve ilk açılışta gösterilir; metinleri `licenses` klasöründedir.
FFmpeg (GPL 3.0) ayrı bir programdır ve programla birlikte dağıtılmaz: ilk açılışta onayla indirilir (72 MB), SHA256 ile doğrulanır
ve `%LOCALAPPDATA%\NebulaFastVideoEncoder\ffmpeg` klasörüne konur.
Bu ürün TMDB API'sini kullanır, ancak TMDB tarafından onaylanmamış veya sertifikalandırılmamıştır.
