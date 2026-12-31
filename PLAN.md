# Nebula Fast Video Encoder – Plan

## Amaç
Medya dosyalarının metaverisini toplu düzenlemek, gereksiz akışları kaldırmak ve **mümkün olduğunca yeniden
kodlamadan** taşıyıcı değiştirmek. Encode yalnızca gerçekten gerekiyorsa önerilir.

## Teknoloji
| Konu | Karar |
|---|---|
| Çalışma zamanı | .NET 10 (`net10.0-windows`), x64, Windows 11 |
| Arayüz | WinUI 3 (Windows App SDK), saf C#, XAML yok, standart denetimler |
| Analiz | MediaInfo 26.12 (`MediaInfo.Core.Native`) + küçük P/Invoke sınıfı |
| İşleme | FFmpeg 9.1, gyan.dev **full** statik build, ayrı `ffmpeg.exe` |
| Ses etiketi | ATL (`z440.atl.core`) |
| Çevrimiçi metaveri | MusicBrainz, AcoustID (chromaprint), TMDB; doğrudan `HttpClient` ile |

İş mantığı (`Core`) arayüze bağımlı değildir. Microsoft.UI.Reactor kararlı olursa yalnızca arayüz değişir.

## Uyumluluk durumları
| Durum | Koşul | Öneri |
|---|---|---|
| Evrensel uyumlu | MP4, H.264 8-bit 4:2:0, High ve altı, level ≤ 4.1, AAC-LC | İşlem yok |
| Kodlamadan düzeltilebilir | Akışlar uygun; taşıyıcı veya level etiketi yanlış | Remux |
| Kısmen uyumlu | HEVC, VP9, AV1, AC3 vb. | Yalnızca ses kodlama / isteğe bağlı encode |
| Encode önerilir | Hi10P, 4:2:2/4:4:4, sınırı aşan ref/fps/bitrate, interlaced, eski codec | x264 High@4.1 |

DXVA referans sınırı: `min(16, 32768 / kare başına makroblok)` (1080p'de 4, 720p'de 9).

Durumun yanında iki ayrı etiket gösterilir:
- **DXVA:** H.264 8-bit 4:2:0, level 4.1 sınırları içinde ve level etiketi doğru. Taşıyıcı ve ses önemsizdir.
- **Web:** Güncel tarayıcılarda doğrudan oynar. MP4 (H.264 8-bit, VP9, AV1 + AAC, MP3, Opus), WebM ve yaygın ses dosyaları. HEVC, MKV ve MOV sayılmaz.

## Akış ağacı
Video, Sesler, Altyazılar (dosya içindeki ve yanındaki), Metaveri. İşaretli olanlar hedef taşıyıcıya taşınır.

| Hedef | Video | Ses | Softsub |
|---|---|---|---|
| MKV | Neredeyse hepsi | Neredeyse hepsi | Aynen, fontlar dahil |
| MP4 | H.264, HEVC, AV1 | AAC, AC3, MP3, Opus | `mov_text`; PGS/VobSub taşınmaz |
| WebM | VP8, VP9, AV1 | Opus, Vorbis | WebVTT; PGS/VobSub taşınmaz |
| Opus | Yok | Tek parça | Yok |
| M4A | Yok | Tek parça AAC veya ALAC (varsayılan ses çıktısı) | Yok |
| MP3 | Yok | Tek parça, en çok stereo | Yok |

Altyazıyı görüntüye gömme ayrı seçenektir (libass); yalnızca yoğun efektli fansub ve altyazı desteklemeyen oynatıcılar içindir.

## Ekran kartıyla kodlama
- NVIDIA NVENC, Intel Quick Sync ve AMD AMF açılışta birkaç karelik gerçek bir denemeyle aranır; yalnızca çalışan kodlayıcılar kullanılır.
- Varsa olumlu bildirim gösterilir ve kodlama varsayılan olarak kartla yapılır; Gelişmiş sekmesinden Otomatik, İşlemci, NVIDIA, Intel veya AMD seçilir.
- Aynı sekmede her kartın adı, sürücüsü ve kodlayamıyorsa nedeni yazar; ayrıntı kopyalanabilir.
- Tam seçenekleri kabul etmeyen eski kartlar yalın seçeneklerle bir kez daha denenir.
- Her video kodlamasının hızı (fps, süre, boyut) saklanır; Hız raporu son kayıtları gösterir ve Excel'e kopyalar.
- Kart bir dosyayı kodlayamazsa aynı iş kendiliğinden işlemciyle yapılır ve sonuçta yazar.

## Ses metaverisi
Ses verisine dokunulmaz, yalnızca silinir veya tek formatta güncellenir.
- MP3: ID3v2.3 (varsayılan) veya uyumluluk için **ID3v2.3 + ID3v1**. APE silinir.
- Opus: Vorbis Comment. M4A: MP4 etiketi.

## Kaynak tespiti
Dosya adı ipuçları ve kısa örneklerden ölçüm (düz alan, tekrar eden kare, gren) ile x264 `animation`, `film`
veya `grain` önerilir. Tahmindir, elle değiştirilebilir.

## Arayüz ilkeleri
- **Önce amaç, sonra teknik:** Hızlı düzelt, Her yerde oynat, Arşivle, Web için, Yalnızca ses. Teknik ayarlar Gelişmiş sekmesinde.
- **Sürpriz yok:** Her akışın başına ne geleceği ve videonun yeniden kodlanıp kodlanmayacağı işlemden önce yazar.
- **Seçmek değiştirmek değildir:** Dosyayı yalnızca seçmek onu asla değiştirmez.
- Durumlar renkle birlikte yazıyla da belirtilir. Düğmeler dokunmaya uygundur (en az 40 px); dar pencerede liste üste geçer.
- Kısayollar: Ctrl+O, Ctrl+Shift+O, Ctrl+Enter, Esc, Delete, Ctrl+virgül.

## Özel biçim ve çıktı adı
- **Özel biçim:** Dosya türü, video ve ses kodlayıcısı, en büyük çözünürlük, kalite ve bit hızı adlandırılıp saklanır. Zaten uyan akış kopyalanır.
- **Dosya adı:** `{sanatçı} - {başlık}` gibi düzenler etiketlerden doldurulur; mp3tag yazımı (`%artist%`) da geçerlidir.
- **Etiket yoksa** yedek düzen kullanılır: mevcut ad, `{sıra}`, `{crc}`, `{çözünürlük}`, `{video}`, `{ses}`. Başlık istenip bulunamazsa da yedeğe geçilir.
- Var olan bir dosyanın üzerine asla yazılmaz; ad doluysa sonuna numara eklenir.

## Tema ve tepsi
- Tema: Sistem, Açık, Koyu. Ana pencerede ve tepside aynı kaydırmalı düğmeyle seçilir. Ana pencere, iletişim kutuları ve tepsi paneli aynı temayı kullanır.
- Tepsi paneli (Laravel Herd benzeri): durum ve ilerleme, göster, dosya ekle, işle/iptal, tema, ayarlar, çıkış.
- Pencere kapatılınca uygulama tepside kalır (Ayarlar'dan kapatılabilir). İkinci açılış var olan pencereye yönlenir.

## Diller
- Türkçe ve İngilizce. Varsayılan Windows'un dilidir, Ayarlar'dan değişir ve yeniden başlatma gerektirmez.
- Kodda Türkçe metin `T("...")` ve `F($"...")` ile yazılır; çevirisi `NebulaFastVideoEncoder.Core/lang/en.json` içindedir.
- Yeni dil için `lang` klasörüne `de.json` gibi bir dosya eklemek yeterlidir. Eksik çeviriyi testler yakalar.

## Güvenlik
- Varsayılan olarak yeni dosya yazılır. "Üzerine yaz" önce geçici dosya üretip doğrular.
- Çevrimiçi eşleşmeler kullanıcı onayı olmadan yazılmaz.
- API anahtarları repoya değil `%LOCALAPPDATA%\Nebula\FastVideoEncoder\settings.json` dosyasına yazılır.
