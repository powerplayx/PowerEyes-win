#requires -Version 5.0
<#
    Builds dist\PowerEyes.exe from src\*.cs using the C# compiler that ships with
    .NET Framework 4.8 (no Visual Studio, NuGet packages or internet access needed).

    Versioning
      version.json holds the latest successful build number.
      The display/file version is  1.2 + build / 100  formatted with two decimals:
        build 1  -> 1.21
        build 2  -> 1.22
        build 80 -> 2.00
      Every normal build increments the build number after a successful compile.
      Use -NoIncrement to rebuild the version currently recorded in version.json.

    Each successful build also produces dist\PowerEyes-<version>-win64.zip.
#>
[CmdletBinding()]
param(
    [switch]$NoIncrement
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) {
        $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    }
    if (-not (Test-Path $csc)) { throw 'The .NET Framework 4.x C# compiler (csc.exe) was not found on this system.' }
    foreach ($required in @('resources\vendor.tsv.gz', 'resources\powereyes.ico', 'resources\app.manifest', 'version.json')) {
        if (-not (Test-Path $required)) { throw "Missing build input: $required" }
    }
    New-Item -ItemType Directory -Force -Path 'dist', 'artifacts' | Out-Null

    # ---------------------------------------------------------------- version -----
    $versionFile = Join-Path $root 'version.json'
    $lastBuild = 0
    try {
        $state = Get-Content -LiteralPath $versionFile -Raw | ConvertFrom-Json
        if ($null -ne $state.build) { $lastBuild = [int]$state.build }
    }
    catch {
        throw "version.json could not be read: $($_.Exception.Message)"
    }
    if ($lastBuild -lt 0) { throw "version.json build must not be negative (found $lastBuild)." }

    $build = $lastBuild
    if (-not $NoIncrement) { $build = $lastBuild + 1 }

    # version = 1.2 + build / 100, formatted as major.minor (two decimals)
    $totalHundredths = 120 + $build
    $versionMajor = [int][math]::Floor($totalHundredths / 100)
    $versionMinor = $totalHundredths % 100
    $version = '{0}.{1:00}' -f $versionMajor, $versionMinor
    $assemblyVersion = '{0}.{1}.0.0' -f $versionMajor, $versionMinor
    $informationalVersion = "$version (build $build)"

    $versionSource = Join-Path $root 'artifacts\VersionInfo.cs'
    $versionCode = @"
using System.Reflection;
[assembly: AssemblyVersion("$assemblyVersion")]
[assembly: AssemblyFileVersion("$assemblyVersion")]
[assembly: AssemblyInformationalVersion("$informationalVersion")]
namespace PowerEyes
{
    internal static partial class Exporters
    {
        public const string AppVersion = "$version";
        public const int BuildNumber = $build;
    }
}
"@
    Set-Content -Path $versionSource -Value $versionCode -Encoding UTF8

    # Keep the manifest's assembly identity in step with the generated file version.
    $manifest = Get-Content -LiteralPath 'resources\app.manifest' -Raw
    $manifest = $manifest -replace '<assemblyIdentity version="[^"]+"', ('<assemblyIdentity version="' + $assemblyVersion + '"')
    $manifestPath = Join-Path $root 'artifacts\app.manifest'
    Set-Content -Path $manifestPath -Value $manifest -Encoding UTF8

    # ---------------------------------------------------------------- compile -----
    $sources = Get-ChildItem -Path 'src' -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
    $references = @(
        'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Xml.dll'
    )
    $rsp = Join-Path $root 'artifacts\build.rsp'
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('/nologo')
    $lines.Add('/target:winexe')
    $lines.Add('/platform:anycpu')
    $lines.Add('/optimize+')
    $lines.Add('/nowarn:0618')
    $lines.Add('/out:"' + (Join-Path $root 'dist\PowerEyes.exe') + '"')
    $lines.Add('/win32icon:"' + (Join-Path $root 'resources\powereyes.ico') + '"')
    $lines.Add('/win32manifest:"' + $manifestPath + '"')
    $lines.Add('/resource:"' + (Join-Path $root 'resources\vendor.tsv.gz') + '",PowerEyes.Resources.vendor.tsv.gz')
    foreach ($r in $references) { $lines.Add('/reference:' + $r) }
    foreach ($s in $sources) { $lines.Add('"' + $s + '"') }
    $lines.Add('"' + $versionSource + '"')
    Set-Content -Path $rsp -Value $lines -Encoding UTF8

    Write-Host "Compiling PowerEyes $version (build $build)..."
    & $csc ("@" + $rsp)
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit code $LASTEXITCODE); version.json was not changed." }

    # ------------------------------------------------------------ portable zip -----
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipPath = Join-Path $root ("dist\PowerEyes-$version-win64.zip")
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    $archive = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $entries = @(
            @{ Source = 'dist\PowerEyes.exe'; Name = 'PowerEyes.exe' },
            @{ Source = 'README.md'; Name = 'README.md' },
            @{ Source = 'LICENSE'; Name = 'LICENSE' },
            @{ Source = 'docs\screenshot.png'; Name = 'docs/screenshot.png' },
            @{ Source = 'docs\screenshot-light.png'; Name = 'docs/screenshot-light.png' },
            @{ Source = 'docs\icon.png'; Name = 'docs/icon.png' }
        )
        foreach ($entry in $entries) {
            $sourcePath = Join-Path $root $entry.Source
            if (Test-Path -LiteralPath $sourcePath) {
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $archive, $sourcePath, $entry.Name, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        }
    }
    finally {
        $archive.Dispose()
    }

    if (-not $NoIncrement) {
        $stateJson = [pscustomobject]@{ build = $build } | ConvertTo-Json
        [System.IO.File]::WriteAllText($versionFile, $stateJson + [Environment]::NewLine, (New-Object System.Text.UTF8Encoding($false)))
    }

    $exe = Get-Item 'dist\PowerEyes.exe'
    Write-Host ("Built {0}  ({1:N0} bytes)" -f $exe.FullName, $exe.Length)
    Write-Host ("Version {0} (build {1})  -  {2}" -f $version, $build, (Split-Path -Leaf $zipPath))
    if ($NoIncrement) { Write-Host 'version.json was left unchanged (-NoIncrement).' }
}
finally {
    Pop-Location
}
