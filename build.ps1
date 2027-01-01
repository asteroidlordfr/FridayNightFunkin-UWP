$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -prerelease -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild not found. Install the UWP workload in Visual Studio.' }

$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq 'CN=FNF' -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=FNF' -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
}

$manifest = Join-Path $PSScriptRoot 'Package.appxmanifest'
$text = [IO.File]::ReadAllText($manifest)
$m = [regex]::Match($text, '<Identity [^>]*?Version="(\d+)\.(\d+)\.(\d+)\.(\d+)"')
if (-not $m.Success) { throw 'No version found in Package.appxmanifest.' }
$version = '{0}.{1}.{2}.0' -f $m.Groups[1].Value, $m.Groups[2].Value, ([int]$m.Groups[3].Value + 1)
$start = $m.Groups[1].Index
$length = $m.Groups[4].Index + $m.Groups[4].Length - $start
[IO.File]::WriteAllText($manifest, $text.Remove($start, $length).Insert($start, $version))
Write-Host "Building version $version"

foreach ($old in 'bin\x64', 'obj\x64') { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }

function Build-Shaders {
    $out = Join-Path $PSScriptRoot 'assets\shaders'
    New-Item -ItemType Directory -Force $out | Out-Null
    $old = @(Get-ChildItem (Join-Path $PSScriptRoot 'shaders') -Filter '*.fx' | Where-Object {
        $made = Join-Path $out "$($_.BaseName).mgfx"
        -not (Test-Path $made) -or (Get-Item $made).LastWriteTime -lt $_.LastWriteTime
    })
    if (-not $old) { return }
    $tools = Join-Path $env:LOCALAPPDATA 'fnf-mgfxc'
    $mgfxc = Join-Path $tools 'mgfxc.exe'
    if (-not (Test-Path $mgfxc)) { dotnet tool install dotnet-mgfxc --version 3.8.0.1641 --tool-path $tools }
    $env:DOTNET_ROLL_FORWARD = 'Major'
    foreach ($fx in $old) {
        $made = Join-Path $out "$($fx.BaseName).mgfx"
        & $mgfxc $fx.FullName $made /Profile:DirectX_11
        if ($LASTEXITCODE) { Remove-Item $made -Force -ErrorAction SilentlyContinue; Write-Host "Shader $($fx.Name) was skipped, the build goes on without it." }
        else { Write-Host "Shader $($fx.Name) compiled." }
    }
}
try { Build-Shaders } catch { Write-Host "Shaders were skipped: $_" }

$common = @('FNF.csproj', '/p:Configuration=Release', '/p:Platform=x64', '/v:minimal', '/nologo')
& $msbuild @common /t:Restore
if ($LASTEXITCODE) { throw 'Package restore failed.' }
& $msbuild @common /t:Build /p:GenerateAppxPackageOnBuild=true /p:UapAppxPackageBuildMode=SideloadOnly `
    /p:AppxPackageSigningEnabled=true /p:PackageCertificateThumbprint=$($cert.Thumbprint) /p:AppxPackageDir=AppPackages\
if ($LASTEXITCODE) { throw 'Build failed.' }
$runtime = Get-ChildItem ".\AppPackages\FNF_${version}_x64_Test\Dependencies\x64" -Filter '*CoreRuntime*' -ErrorAction SilentlyContinue
if (-not $runtime) { throw 'The package was made without the .NET runtime, so it would not start on the Xbox.' }
Write-Host "Includes $($runtime.Name -join ', ')"
Rename-Item ".\AppPackages\FNF_${version}_x64_Test" "Release_FNF_${version}_x64"
Write-Host "BUILD SUCCEEDED. Package is in AppPackages\Release_FNF_${version}_x64"

Get-ChildItem .\AppPackages -Directory -Filter '*FNF_*' | Where-Object { $_.Name -ne "Release_FNF_${version}_x64" } | Remove-Item -Recurse -Force
