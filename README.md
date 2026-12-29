# Nebula Media Manager

Medya dosyalarını mümkün olduğunca **yeniden kodlamadan** düzenler: taşıyıcı değiştirme, akış seçme, toplu metaveri,
softsub/hardsub altyazı ve gerektiğinde x264 High@4.1 encode. Ayrıntılar: [PLAN.md](PLAN.md), [ROADMAP.md](ROADMAP.md).

## Derleme
Windows 11 ve .NET 10 SDK (veya üstü) gerekir.

```powershell
powershell -ExecutionPolicy Bypass -File tools\get-ffmpeg.ps1   # bir kez
dotnet build NebulaMediaManager
dotnet test NebulaMediaManager.Tests
dotnet publish NebulaMediaManager -c Release -o publish
```

## Projeler
- `NebulaMediaManager.Core`: analiz, kurallar, FFmpeg, etiketler, çevrimiçi kaynaklar
- `NebulaMediaManager`: WinUI 3 arayüzü (saf C#)
- `NebulaMediaManager.Tests`: kural ve uçtan uca testler

## Lisans notu
`ffmpeg.exe` GPL lisanslı ayrı bir programdır; dağıtımda `ffmpeg-LICENSE.txt` ile birlikte verilmelidir.
Bu ürün TMDB API'sini kullanır, ancak TMDB tarafından onaylanmamış veya sertifikalandırılmamıştır.
