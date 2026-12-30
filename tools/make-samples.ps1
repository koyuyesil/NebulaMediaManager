# samples klasöründeki deneme dosyalarını üretir (telifsiz test görüntüsü ve sesi). Her dosya ayrı bir türdür, adı içeriğini söyler.
# Kullanım: powershell -ExecutionPolicy Bypass -File tools\make-samples.ps1
$ErrorActionPreference = 'Stop'
$ffmpeg = Join-Path $PSScriptRoot 'ffmpeg\ffmpeg.exe'
$out = Join-Path (Split-Path $PSScriptRoot) 'samples'
New-Item -ItemType Directory -Force $out | Out-Null

$video = '-f lavfi -i testsrc2=s=1920x1080:r=24:d=2'
$audio = '-f lavfi -i sine=f=440:r=48000:d=2'
$tags = '-metadata title=Deneme -metadata artist=Nebula -metadata album=Samples -metadata date=2026 -metadata track=1'
$h264 = '-c:v libx264 -crf 32 -pix_fmt yuv420p -profile:v high -level 4.1'
$aac = '-c:a aac -b:a 64k'

# bitexact çıktı seçeneğidir: betik yeniden çalışınca dosyalar değişmez, git'te fark görünmez.
function Test-Encode([string]$Name, [string]$Arguments) {
    $all = "-y -loglevel error $Arguments $tags -fflags +bitexact `"$out\$Name`""
    $p = Start-Process $ffmpeg -ArgumentList $all -NoNewWindow -Wait -PassThru -RedirectStandardError "$env:TEMP\nebula-samples.log"
    $p.ExitCode -eq 0
}
function New-Sample([string]$Name, [string]$Arguments) {
    if (-not (Test-Encode $Name $Arguments)) { throw "$Name olusturulamadi: $(Get-Content "$env:TEMP\nebula-samples.log" -Raw)" }
}

# Aynı video, farklı taşıyıcılar
New-Sample 'h264-8bit-aac-1080p.mp4' "$video $audio $h264 $aac"
New-Sample 'h264-8bit-aac-1080p.m4v' "$video $audio $h264 $aac"
New-Sample 'h264-8bit-aac-1080p.mkv' "$video $audio $h264 $aac"
New-Sample 'h264-8bit-aac-1080p.mov' "$video $audio $h264 $aac"
New-Sample 'h264-8bit-aac-1080p.ts' "$video $audio $h264 $aac"
New-Sample 'h264-8bit-ac3-1080p.m2ts' "$video $audio $h264 -c:a ac3 -b:a 96k"
# Diğer video biçimleri
New-Sample 'h265-8bit-aac-1080p.mp4' "$video $audio -c:v libx265 -x265-params log-level=error -crf 34 -pix_fmt yuv420p -tag:v hvc1 $aac"
New-Sample 'h265-10bit-hdr-aac-1080p.mkv' "$video $audio -c:v libx265 -x265-params log-level=error:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc -crf 34 -pix_fmt yuv420p10le $aac"
New-Sample 'av1-opus-1080p.mp4' "$video $audio -c:v libsvtav1 -preset 10 -crf 45 -pix_fmt yuv420p -c:a libopus -b:a 48k"
New-Sample 'vp9-opus-1080p.webm' "$video $audio -c:v libvpx-vp9 -crf 45 -b:v 0 -deadline good -cpu-used 5 -row-mt 1 -c:a libopus -b:a 48k"
New-Sample 'mpeg4-mp3-1080p.avi' "$video $audio -c:v mpeg4 -q:v 12 -c:a libmp3lame -b:a 64k"
New-Sample 'mpeg2-mp2-1080p.mpg' "$video $audio -c:v mpeg2video -q:v 14 -c:a mp2 -b:a 64k"
New-Sample 'wmv2-wma-1080p.wmv' "$video $audio -c:v wmv2 -q:v 12 -c:a wmav2 -b:a 64k"
# Uyumluluk durumları
New-Sample 'h264-yanlis-level-1080p.mp4' "$video $audio -c:v libx264 -crf 32 -pix_fmt yuv420p -profile:v high -level 5.1 $aac"
New-Sample 'h264-taramali-1080i.ts' "-f lavfi -i testsrc2=s=1920x1080:r=50:d=2 $audio -vf tinterlace=interleave_top,fieldorder=tff $h264 -flags +ilme+ildct $aac"
New-Sample 'h264-4k-2160p.mp4' "-f lavfi -i testsrc2=s=3840x2160:r=24:d=2 $audio -c:v libx264 -crf 34 -pix_fmt yuv420p $aac"
$srt = Join-Path $out 'h264-10bit-iki-ses-iki-altyazi-1080p.en.srt'
[IO.File]::WriteAllText($srt, "1`n00:00:00,200 --> 00:00:01,800`nHello from the side file`n")
New-Sample 'h264-10bit-iki-ses-iki-altyazi-1080p.mkv' "$video $audio -i `"$srt`" -map 0 -map 1 -map 1 -map 2 -c:v libx264 -crf 32 -pix_fmt yuv420p10le -c:a:0 aac -b:a:0 64k -c:a:1 ac3 -b:a:1 96k -c:s ass -metadata:s:a:0 language=tur -metadata:s:a:1 language=eng -metadata:s:s:0 language=tur"
# Ses
New-Sample 'ses-mp3.mp3' "$audio -c:a libmp3lame -b:a 64k"
New-Sample 'ses-aac.m4a' "$audio $aac"
New-Sample 'ses-opus.opus' "$audio -c:a libopus -b:a 48k"
New-Sample 'ses-vorbis.ogg' "$audio -c:a libvorbis -q:a 1"
New-Sample 'ses-flac.flac' "$audio -c:a flac"
New-Sample 'ses-ac3.mka' "$audio -c:a ac3 -b:a 96k"

# Karşılaştırma: aynı kaynak her teknikle aynı biçime kodlanır. Bu bilgisayarda çalışmayan kart atlanır.
New-Sample 'karsilastirma-kaynak-mpeg4-1080p.mkv' '-f lavfi -i testsrc2=s=1920x1080:r=30:d=4 -c:v mpeg4 -q:v 10'
$source = "-i `"$out\karsilastirma-kaynak-mpeg4-1080p.mkv`""
$common = '-profile:v high -level 4.1 -pix_fmt yuv420p'
New-Sample 'karsilastirma-h264-islemci-1080p.mp4' "$source -c:v libx264 -crf 30 $common"
New-Sample 'karsilastirma-h265-islemci-1080p.mp4' "$source -c:v libx265 -x265-params log-level=error -crf 32 -pix_fmt yuv420p -tag:v hvc1"
$cards = @(
    @('nvidia', 'nvenc', '-preset p5 -tune hq -rc vbr -cq {0} -b:v 0', '4.1'),
    @('intel', 'qsv', '-preset medium -global_quality {0}', '41'),
    @('amd', 'amf', '-quality balanced -rc cqp -qp_i {0} -qp_p {0}', '4.1'))
foreach ($c in $cards) {
    foreach ($f in @(@('h264', 'h264', 30, "-profile:v high -level $($c[3])"), @('h265', 'hevc', 32, '-profile:v main -tag:v hvc1'))) {
        $name = "karsilastirma-$($f[0])-$($c[0])-1080p.mp4"
        if (-not (Test-Encode $name "$source -c:v $($f[1])_$($c[1]) $($c[2] -f $f[2]) $($f[3]) -pix_fmt nv12")) {
            Remove-Item "$out\$name" -ErrorAction SilentlyContinue
            "$name atlandi: bu bilgisayarda $($c[0]) ile kodlanamiyor"
        }
    }
}
Remove-Item "$env:TEMP\nebula-samples.log" -ErrorAction SilentlyContinue
Get-ChildItem $out | Select-Object Name, Length
