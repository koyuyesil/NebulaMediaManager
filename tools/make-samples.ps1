# samples klasöründeki küçük deneme dosyalarını üretir (2 saniye, telifsiz test görüntüsü ve sesi).
# Kullanım: powershell -ExecutionPolicy Bypass -File tools\make-samples.ps1
$ErrorActionPreference = 'Stop'
$ffmpeg = Join-Path $PSScriptRoot 'ffmpeg\ffmpeg.exe'
$out = Join-Path (Split-Path $PSScriptRoot) 'samples'
New-Item -ItemType Directory -Force $out | Out-Null

$video = '-f lavfi -i testsrc2=s=320x180:r=24:d=2'
$audio = '-f lavfi -i sine=f=440:r=48000:d=2'
$tags = '-metadata title=Deneme -metadata artist=Nebula -metadata album=Samples -metadata date=2026 -metadata track=1'
$h264 = '-c:v libx264 -crf 30 -pix_fmt yuv420p'
$aac = '-c:a aac -b:a 64k'

function New-Sample([string]$Name, [string]$Arguments) {
    $all = "-y -loglevel error -fflags +bitexact $Arguments $tags `"$out\$Name`""
    $p = Start-Process $ffmpeg -ArgumentList $all -NoNewWindow -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "$Name olusturulamadi" }
}

# Video
New-Sample 'video.mkv'  "$video $audio $h264 $aac"
New-Sample 'video.mp4'  "$video $audio $h264 $aac"
New-Sample 'video.m4v'  "$video $audio $h264 $aac"
New-Sample 'video.mov'  "$video $audio $h264 $aac"
New-Sample 'video.webm' "$video $audio -c:v libvpx-vp9 -crf 45 -b:v 0 -c:a libopus -b:a 48k"
New-Sample 'video.avi'  "$video $audio -c:v mpeg4 -q:v 10 -c:a libmp3lame -b:a 64k"
New-Sample 'video.ts'   "$video $audio $h264 $aac"
New-Sample 'video.m2ts' "$video $audio $h264 -c:a ac3 -b:a 96k"
New-Sample 'video.wmv'  "$video $audio -c:v wmv2 -q:v 10 -c:a wmav2 -b:a 64k"
New-Sample 'video.mpg'  "$video $audio -c:v mpeg2video -q:v 12 -c:a mp2 -b:a 64k"
# Ses
New-Sample 'ses.mp3'  "$audio -c:a libmp3lame -b:a 64k"
New-Sample 'ses.m4a'  "$audio $aac"
New-Sample 'ses.opus' "$audio -c:a libopus -b:a 48k"
New-Sample 'ses.ogg'  "$audio -c:a libvorbis -q:a 1"
New-Sample 'ses.flac' "$audio -c:a flac"
New-Sample 'ses.mka'  "$audio -c:a ac3 -b:a 96k"
# Ozel durum: 10-bit video, iki ses, iki altyazi. "Encode onerilir" gorunur.
$srt = Join-Path $out '10bit-altyazili.en.srt'
[IO.File]::WriteAllText($srt, "1`n00:00:00,200 --> 00:00:01,800`nHello from the side file`n")
New-Sample '10bit-altyazili.mkv' "$video $audio -i `"$srt`" -map 0 -map 1 -map 1 -map 2 -c:v libx264 -crf 30 -pix_fmt yuv420p10le -c:a:0 aac -b:a:0 64k -c:a:1 ac3 -b:a:1 96k -c:s ass -metadata:s:a:0 language=tur -metadata:s:a:1 language=eng -metadata:s:s:0 language=tur"
Get-ChildItem $out | Select-Object Name, Length
