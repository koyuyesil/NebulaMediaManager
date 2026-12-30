# Yol haritası

## Aşama 1 – Temel
- [x] Eski kod ve ikili dosyaların temizliği
- [x] Proje iskeleti, `tools/get-ffmpeg.ps1`
- [x] MediaInfo analizi ve uyumluluk kuralları

## Aşama 2 – Kodlamadan işleme
- [x] Akış ağacı ve taşıyıcı kuralları
- [x] Remux, metaveri temizleme, harici altyazı
- [x] Kuyruk, ilerleme, iptal

## Aşama 3 – Encode
- [x] x264 High@4.1, Opus/AAC
- [x] Kaynak tespiti
- [x] libass ile altyazı gömme

## Aşama 4 – Metaveri
- [x] Toplu düzenleme
- [x] Ses etiketi (ID3v1 seçeneğiyle)
- [x] MusicBrainz, AcoustID, TMDB

## Aşama 5 – Arayüz ve doğrulama
- [x] WinUI 3 arayüzü
- [x] Uçtan uca testler
- [x] Yayın klasörü

## Aşama 6 – Tema ve tepsi
- [x] Sistem/açık/koyu tema
- [x] Temaya uyan tepsi paneli
- [x] Tek kopya çalışma

## Aşama 7 – Yeni arayüz
- [x] Amaç kartları, işlem özeti ve öneriyi tek dokunuşla uygulama
- [x] Küçük resimli dosya kartları, süzgeç, sağ tık menüsü
- [x] Dar pencere düzeni, klavye kısayolları, kalan süre
- [x] Hot Reload ile canlı görünüm

## Aşama 8 – Özel biçim ve adlandırma
- [x] Tümünü seç
- [x] Özel biçim oluşturma, düzenleme, silme
- [x] AAC (varsayılan), MP3 ve Opus ses çıktısı
- [x] Çıktı klasörü ve etikete göre dosya adı, etiketsiz dosyaya yedek düzen
- [x] Her uzantı için örnek dosya

## Aşama 9 – Etiketler, ekran kartı ve diller
- [x] "Evrensel uyumlu" durumu, DXVA ve Web etiketleri
- [x] Ekran kartıyla kodlama (NVENC, Quick Sync, AMF) ve işlemciye geri dönüş
- [x] Kart durumu ve nedeni, kart seçimi, hız raporu
- [x] Aynı videoyu her teknikle kodlayıp karşılaştıran test (olmayan kart atlanır)
- [ ] Ekran kartı kodlamasının gerçek NVIDIA, Intel ve AMD kartlarında denenmesi
- [x] Türkçe ve İngilizce arayüz
- [x] Renkli görünüm, kaydırmalı tema düğmesi
- [x] Hakkında penceresi ve lisanslar, FFmpeg'in ilk açılışta uygulama içinden indirilmesi
- [x] Her türe ayrı, adı içeriğini söyleyen 1080p örnekler

## Kilometre taşı (karar verilmedi) – Web siteleri için kodlama API'si
Eklenip eklenmeyeceği belli değil. Hedef: aynı Windows bilgisayardaki PHP sitelerine yüklenen videoları
paralel kodlayıp tek biçime (WebM: VP9 + Opus) çeviren, `Core`'u kullanan ayrı bir servis (`NebulaFastVideoEncoder.Server`).

Akış: PHP dosyayı `move_uploaded_file()` ile `inbox` klasörüne taşır (tmp dosyası istek bitince silinir) →
`POST /v1/jobs` → SQLite kuyruk → paralel işçiler → çıktı klasörü ve siteye imzalı webhook.

- [ ] Core: web ön ayarı (tek video ve ses, stereo, en fazla 1080p, etiketsiz), HDR ton eşleme, anahtar kare ve WebM dizini, poster
- [ ] Core: iş parçacığı sınırı, düşük öncelik, ffmpeg protokol ve biçim beyaz listesi
- [ ] Server: iş açma, durum, iptal ve sağlık uçları; yalnızca `127.0.0.1`; yeniden başlayınca yarım işi sürdürme
- [ ] Server: kaynak yerel yol ya da klasöre eşlenen site URL'si; sembolik bağ çözüldükten sonra izinli klasör denetimi
- [ ] Çoklu site: ayrı anahtar, klasör ve kota, adil sıra, webhook yeniden denemesi, süre/boyut/çözünürlük sınırı
- [ ] PHP istemcisi ve örnek yükleme sayfası
- [ ] Windows servisi kurulumu ve eski dosya temizliği

Kapsam dışı (sonra değerlendirilir): HLS, GPU kodlama, Linux, eski iPhone'lar için H.264 MP4 yedeği.

## Sonraki fikirler
- Discogs
- Microsoft.UI.Reactor'a geçiş (kararlı sürüm çıkınca)
