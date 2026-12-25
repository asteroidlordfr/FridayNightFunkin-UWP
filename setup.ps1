$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot 'assets'
if (Test-Path (Join-Path $dest '.done')) { Write-Host 'Assets already unpacked.'; return }
$zipPath = Get-ChildItem $PSScriptRoot, (Join-Path $env:USERPROFILE 'Downloads') -Filter 'funkin.assets-*.zip' | Select-Object -First 1
if (-not $zipPath) { throw 'Put funkin.assets-....zip in your Downloads folder.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($zipPath.FullName)
try {
    foreach ($entry in $zip.Entries) {
        $relative = $entry.FullName -replace '^[^/]+/', ''
        if ($relative -notmatch '^(images|data|music|sounds|fonts)/' -or $relative -match '(\.mp3|/)$' -or $relative -match '\.\.') { continue }
        $out = Join-Path $dest $relative
        New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $out, $true)
    }
} finally { $zip.Dispose() }
New-Item -ItemType File -Force (Join-Path $dest '.done') | Out-Null
Write-Host 'Assets unpacked.'
