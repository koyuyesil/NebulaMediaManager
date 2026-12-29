# Sabit sürüm FFmpeg'i (gyan.dev full, statik GPL) indirir, SHA256 doğrular ve tools\ffmpeg içine koyar.
# Yaklaşık 75 MB iner. Yarıda kesilirse yeniden çalıştırın: indirme kaldığı yerden sürer.
$ErrorActionPreference = 'Stop'
$version = '9.1'
$sha256 = '1a86f2c8b51b4990ae9a0b0f8bd4f345f5c79389d293ac3fda128a58ec507b16'
$name = "ffmpeg-$version-full_build"
$target = Join-Path $PSScriptRoot 'ffmpeg'
$archive = Join-Path $target "$name.7z"
$temp = Join-Path ([IO.Path]::GetTempPath()) ("nebula-ffmpeg-" + [guid]::NewGuid().ToString('N'))

function Test-Archive { (Test-Path $archive) -and (Get-FileHash $archive -Algorithm SHA256).Hash -eq $sha256 }

New-Item -ItemType Directory -Force $target, $temp | Out-Null
try {
    if (-not (Test-Archive)) {
        Write-Host "FFmpeg $version indiriliyor (yaklasik 75 MB, sunucu yavas olabilir)..."
        & "$env:SystemRoot\System32\curl.exe" -fL --retry 5 --connect-timeout 30 -C - -o $archive "https://www.gyan.dev/ffmpeg/builds/packages/$name.7z"
        if ($LASTEXITCODE -ne 0) { throw "Indirilemedi (curl $LASTEXITCODE). Yeniden calistirinca kaldigi yerden surer." }
        if (-not (Test-Archive)) {
            Remove-Item $archive -Force -Confirm:$false
            throw 'SHA256 uyusmuyor. Bozuk dosya silindi, yeniden calistirin.'
        }
    }
    # Windows 11 ile gelen bsdtar 7z açabilir.
    & "$env:SystemRoot\System32\tar.exe" -xf $archive -C $temp "$name/bin/ffmpeg.exe" "$name/LICENSE"
    if ($LASTEXITCODE -ne 0) { throw 'Arsiv acilamadi.' }
    Copy-Item "$temp\$name\bin\ffmpeg.exe", "$temp\$name\LICENSE" $target -Force
    Remove-Item $archive -Force -Confirm:$false
    Write-Host "Hazir: $target\ffmpeg.exe"
}
finally { Remove-Item $temp -Recurse -Force -Confirm:$false }
