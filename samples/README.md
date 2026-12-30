# Örnek dosyalar

Uygulamanın tanıdığı her uzantı ve durum için bir dosya. Adı içeriğini söyler: `video-ses-çözünürlük.uzantı`.
Bütün videolar en az 1080p'dir. Görüntü ve ses FFmpeg'in test üreteçlerinden gelir, telif içermez.

| Dosya | Neyi gösterir |
|---|---|
| `h264-8bit-aac-1080p.*` | Aynı video, farklı taşıyıcı: mp4, m4v, mkv, mov, ts |
| `h264-8bit-ac3-1080p.m2ts` | AC-3 sesli m2ts |
| `h265-8bit-aac-1080p.mp4`, `h265-10bit-hdr-aac-1080p.mkv` | H.265, 10-bit HDR |
| `av1-opus-1080p.mp4`, `vp9-opus-1080p.webm` | Web biçimleri |
| `mpeg4-mp3-1080p.avi`, `mpeg2-mp2-1080p.mpg`, `wmv2-wma-1080p.wmv` | Eski biçimler |
| `h264-10bit-iki-ses-iki-altyazi-1080p.mkv` ve yanındaki `.srt` | "Encode önerilir", çoklu ses ve altyazı |
| `h264-yanlis-level-1080p.mp4` | Kodlamadan düzelen level etiketi |
| `h264-taramali-1080i.ts`, `h264-4k-2160p.mp4` | Taramalı görüntü, 4K |
| `ses-*` | mp3, m4a, opus, ogg, flac, mka |
| `karsilastirma-kaynak-*` | Karşılaştırma testinin kaynağı |
| `karsilastirma-h264-*`, `karsilastirma-h265-*` | Aynı kaynağın her teknikle kodlanmış hâli: işlemci, nvidia, intel, amd |

Yeniden üretmek için: `powershell -ExecutionPolicy Bypass -File tools\make-samples.ps1` (yaklaşık bir dakika)

Ekran kartı çıktıları yalnızca o kart çalışıyorsa oluşur; depoda şimdilik işlemci çıktıları var.
Denemeden önce klasörü başka bir yere kopyalayın; testler özgün dosyaları kullanır.
