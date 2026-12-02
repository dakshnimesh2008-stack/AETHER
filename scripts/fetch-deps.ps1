# Downloads a LGPL FFmpeg build (thumbnails only) into src/Aether/ffmpeg. Run before publishing.
$ErrorActionPreference = "Stop"
$dest = Join-Path $PSScriptRoot "..\src\Aether\ffmpeg"
if (Test-Path (Join-Path $dest "ffmpeg.exe")) { Write-Host "ffmpeg already present"; exit 0 }
New-Item -ItemType Directory -Force $dest | Out-Null
$zip = Join-Path $env:TEMP "ffmpeg-lgpl.zip"
Invoke-WebRequest "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl.zip" -OutFile $zip
$tmp = Join-Path $env:TEMP "ffmpeg-lgpl"; if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
Expand-Archive $zip $tmp
Copy-Item (Get-ChildItem $tmp -Recurse -Filter ffmpeg.exe | Select-Object -First 1).FullName $dest
Copy-Item (Get-ChildItem $tmp -Recurse -Filter LICENSE.txt | Select-Object -First 1).FullName (Join-Path $dest "FFMPEG-LICENSE.txt") -ErrorAction SilentlyContinue
Write-Host "ffmpeg installed to $dest"
