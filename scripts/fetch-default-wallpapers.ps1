# Downloads the bundled wallpapers listed in assets/wallpapers.manifest.json into src/Aether/Assets/Wallpapers,
# verifying SHA-256. Only add entries whose license you have verified (CC0 / explicit redistribution permission).
$ErrorActionPreference = "Stop"
$manifest = Get-Content (Join-Path $PSScriptRoot "..\assets\wallpapers.manifest.json") -Raw | ConvertFrom-Json
$dest = Join-Path $PSScriptRoot "..\src\Aether\Assets\Wallpapers"
foreach ($i in $manifest.items) {
  $out = Join-Path $dest $i.file
  if (Test-Path $out) { continue }
  Invoke-WebRequest $i.url -OutFile $out
  $h = (Get-FileHash $out -Algorithm SHA256).Hash
  if ($h -ne $i.sha256.ToUpper()) { Remove-Item $out; throw "Checksum mismatch for $($i.file)" }
  Write-Host "Fetched $($i.file) ($($i.license))"
}
