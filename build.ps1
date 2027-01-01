param([switch]$NoMods)
$ErrorActionPreference = 'Stop'
$prefix = if ($NoMods) { 'Release_' } else { '' }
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

$common = @('FNF.csproj', '/p:Configuration=Release', '/p:Platform=x64', '/v:minimal', '/nologo', "/p:NoMods=$NoMods")
& $msbuild @common /t:Restore
if ($LASTEXITCODE) { throw 'Package restore failed.' }
& $msbuild @common /t:Build /p:GenerateAppxPackageOnBuild=true /p:UapAppxPackageBuildMode=SideloadOnly `
    /p:AppxPackageSigningEnabled=true /p:PackageCertificateThumbprint=$($cert.Thumbprint) /p:AppxPackageDir=AppPackages\
if ($LASTEXITCODE) { throw 'Build failed.' }
$runtime = Get-ChildItem ".\AppPackages\FNF_${version}_x64_Test\Dependencies\x64" -Filter '*CoreRuntime*' -ErrorAction SilentlyContinue
if (-not $runtime) { throw 'The package was made without the .NET runtime, so it would not start on the Xbox.' }
Write-Host "Includes $($runtime.Name -join ', ')"
Rename-Item ".\AppPackages\FNF_${version}_x64_Test" "${prefix}FNF_${version}_x64"
Write-Host "BUILD SUCCEEDED. Package is in AppPackages\${prefix}FNF_${version}_x64"

Get-ChildItem .\AppPackages -Directory -Filter "${prefix}FNF_*" | Where-Object { $_.Name -notlike "${prefix}FNF_${version}_*" } | Remove-Item -Recurse -Force
