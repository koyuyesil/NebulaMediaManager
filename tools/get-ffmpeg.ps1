# Sabit sürüm FFmpeg'i (gyan.dev full, statik GPL) indirir, SHA256 doğrular ve tools\ffmpeg içine koyar.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$version = '9.1'
$sha256 = '1a86f2c8b51b4990ae9a0b0f8bd4f345f5c79389d293ac3fda128a58ec507b16'
$name = "ffmpeg-$version-full_build"
$target = Join-Path $PSScriptRoot 'ffmpeg'
$temp = Join-Path ([IO.Path]::GetTempPath()) ("nebula-ffmpeg-" + [guid]::NewGuid().ToString('N'))

New-Item -ItemType Directory -Force $target, $temp | Out-Null
try {
    $archive = Join-Path $temp "$name.7z"
    Invoke-WebRequest "https://www.gyan.dev/ffmpeg/builds/packages/$name.7z" -OutFile $archive -UseBasicParsing
    $actual = (Get-FileHash $archive -Algorithm SHA256).Hash
    if ($actual -ne $sha256) { throw "SHA256 uyusmuyor: $actual" }
    # Windows 11 ile gelen bsdtar 7z açabilir.
    & "$env:SystemRoot\System32\tar.exe" -xf $archive -C $temp "$name/bin/ffmpeg.exe" "$name/LICENSE"
    if ($LASTEXITCODE -ne 0) { throw 'Arsiv acilamadi.' }
    Copy-Item "$temp\$name\bin\ffmpeg.exe", "$temp\$name\LICENSE" $target -Force
    Write-Host "Hazir: $target\ffmpeg.exe"
}
finally { Remove-Item $temp -Recurse -Force -Confirm:$false }
