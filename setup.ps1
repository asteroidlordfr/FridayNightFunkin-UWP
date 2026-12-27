$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot 'assets'
$packs = @(Get-ChildItem (Join-Path $PSScriptRoot 'ModAssets') -Filter '*.zip' -ErrorAction SilentlyContinue)
$marks = @($packs | ForEach-Object { Join-Path $dest ".mod-$($_.BaseName)-$($_.Length)" })
if ($marks | Where-Object { -not (Test-Path $_) }) {
    Remove-Item (Join-Path $dest '.mod-*') -Force -ErrorAction SilentlyContinue
    foreach ($kind in 'data', 'images', 'music', 'sounds') { Remove-Item (Join-Path $dest "$kind\mods") -Recurse -Force -ErrorAction SilentlyContinue }
    foreach ($pack in $packs) { Expand-Archive $pack.FullName $dest -Force; Write-Host "Unpacked $($pack.Name)" }
    $marks | ForEach-Object { New-Item -ItemType File -Force $_ | Out-Null }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

function Open-Week7Zip {
    foreach ($file in Get-ChildItem $PSScriptRoot, (Join-Path $env:USERPROFILE 'Downloads') -Filter 'funkin*.zip') {
        $try = [IO.Compression.ZipFile]::OpenRead($file.FullName)
        if ($try.Entries | Where-Object { $_.FullName -like '*/week7/images/tankSky.png' } | Select-Object -First 1) { return $try }
        $try.Dispose()
    }
}

$names = (Get-Culture).TextInfo
function Get-Target($path) {
    if ($path -match '\.\.' -or $path -match '(\.mp3|\.fla|\.json\.bak|/)$') { return }
    switch -Regex ($path) {
        '^preload/music/(ugh|guns|stress)Cutscene\.mp4$' { return "videos/$($Matches[1])Cutscene.mp4" }
        '^songs/([^/]+)/(Inst|Voices)\.ogg$' { return "music/$($names.ToTitleCase($Matches[1]))_$($Matches[2]).ogg" }
        '^preload/(data/.+\.(json|txt))$' { return $Matches[1] }
        '^preload/(images/((icons|storymenu)/)?[^/]+\.(png|xml))$' { return $Matches[1] }
        '^shared/images/characters/((bfChristmas|gfChristmas|monsterChristmas|mom_dad_christmas_assets)\.(png|xml))$' { return "images/christmas/$($Matches[1])" }
        '^shared/images/characters/((bfPixel|bfPixelsDEAD|gfPixel|senpai|spirit)\.(png|xml|txt))$' { return "images/weeb/$($Matches[1])" }
        '^shared/images/(characters/)?([^/]+\.(png|xml))$' { return "images/$($Matches[2])" }
        '^week7/images/(.+)$' { return "images/week7/$($Matches[1])" }
        '^week7/sounds/(jeffGameover/.+)$' { return "sounds/week7/$($Matches[1])" }
        '^week[1-6]/(images/.+)$' { return $Matches[1] }
        '^(preload|shared|week[1-6])/((music|sounds)/[^/]+\.ogg)$' { return $Matches[2] }
    }
}

$done = @('.done', '.week7') | ForEach-Object { Join-Path $dest $_ }
$videos = @('ugh', 'guns', 'stress' | ForEach-Object { Join-Path $dest "videos/${_}Cutscene.mp4" })
$full = [bool]($done | Where-Object { -not (Test-Path $_) })
if (-not $full -and -not ($videos | Where-Object { -not (Test-Path $_) })) { Write-Host 'Assets already unpacked.'; return }
$zip = Open-Week7Zip
if (-not $zip) { throw 'Put funkin.assets-6e5f52f1b4dad2588d64b4af8229a6e90de66ea4.zip in your Downloads folder.' }
Write-Host 'Unpacking assets...'
try {
    foreach ($entry in $zip.Entries) {
        $target = Get-Target ($entry.FullName -replace '^[^/]+/', '')
        if (-not $target -or (-not $full -and $target -notlike 'videos/*')) { continue }
        $out = Join-Path $dest $target
        New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $out, $true)
    }
} finally { $zip.Dispose() }
$done | ForEach-Object { New-Item -ItemType File -Force $_ | Out-Null }
Write-Host 'Assets unpacked.'
