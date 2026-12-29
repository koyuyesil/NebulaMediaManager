# Örnek dosyalar

Uygulamanın açabildiği her uzantı için 2 saniyelik küçük bir dosya. Görüntü ve ses FFmpeg'in test üreteçlerinden gelir, telif içermez.

- `video.*`: mkv, mp4, m4v, mov, webm, avi, ts, m2ts, wmv, mpg
- `ses.*`: mp3, m4a, opus, ogg, flac, mka
- `10bit-altyazili.mkv` ve yanındaki `.srt`: "Encode önerilir", çoklu ses ve altyazı denemesi

Yeniden üretmek için: `powershell -ExecutionPolicy Bypass -File tools\make-samples.ps1`

Denemeden önce klasörü başka bir yere kopyalayın; testler özgün dosyaları kullanır.
