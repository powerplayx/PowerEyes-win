#requires -Version 5.0
<#
    Builds the PowerEyes MSI installer.

    By default this first runs build.ps1 (advancing the build number and producing the
    exe + portable zip), then compiles installer\PowerEyes.wxs with WiX Toolset 3.14
    into dist\PowerEyes-<version>-x64.msi and dist\PowerEyes-Setup.msi.

      -SkipAppBuild   package the already-built dist\PowerEyes.exe
      -NoIncrement    when building the app, rebuild the current version instead of advancing

    The MSI is a per-user installer: it installs under LocalAppData\Programs\PowerEyes
    and creates Start Menu and desktop shortcuts, so no administrator rights are needed.
    WiX 3.14 binaries are expected under build\wix; if missing, they are downloaded on
    the first MSI build.
#>
[CmdletBinding()]
param(
    [switch]$SkipAppBuild,
    [switch]$NoIncrement
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    if (-not $SkipAppBuild) {
        Write-Host '--- building application ---'
        & (Join-Path $root 'build.ps1') -NoIncrement:$NoIncrement
    }

    # ---------------------------------------------------------------- version -----
    $versionFile = Join-Path $root 'version.json'
    if (-not (Test-Path -LiteralPath $versionFile)) { throw 'version.json was not found.' }
    $state = Get-Content -LiteralPath $versionFile -Raw | ConvertFrom-Json
    $build = [int]$state.build
    if ($build -lt 0) { throw "version.json build must not be negative (found $build)." }

    # version = 1.2 + build / 100, formatted as major.minor; MSI needs major.minor.build
    $totalHundredths = 120 + $build
    $versionMajor = [int][math]::Floor($totalHundredths / 100)
    $versionMinor = $totalHundredths % 100
    $version = '{0}.{1:00}' -f $versionMajor, $versionMinor
    $msiVersion = '{0}.{1}.0' -f $versionMajor, $versionMinor
    if ($versionMajor -gt 255 -or $versionMinor -gt 255) {
        throw "Version $version cannot be represented in an MSI ProductVersion."
    }
    Write-Host "Packaging PowerEyes $version (build $build, MSI version $msiVersion)"

    $distDir = Join-Path $root 'dist'
    $exe = Join-Path $distDir 'PowerEyes.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'dist\PowerEyes.exe was not found. Build the app first.' }
    $installerDir = Join-Path $root 'installer'
    $assetDir = Join-Path $root 'resources'
    foreach ($required in @('PowerEyes.wxs', 'License.rtf', 'banner.bmp', 'dialog.bmp')) {
        if (-not (Test-Path -LiteralPath (Join-Path $installerDir $required))) { throw "Missing installer asset: installer\$required" }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $assetDir 'powereyes.ico'))) { throw 'Missing installer asset: resources\powereyes.ico' }

    # ------------------------------------------------------------------- WiX -----
    $wix = Join-Path $root 'build\wix'
    $candle = Join-Path $wix 'candle.exe'
    $light = Join-Path $wix 'light.exe'
    if (-not (Test-Path -LiteralPath $candle) -or -not (Test-Path -LiteralPath $light)) {
        $wixZip = Join-Path $root 'build\wix314-binaries.zip'
        if (-not (Test-Path -LiteralPath $wixZip)) {
            New-Item -ItemType Directory -Force -Path (Join-Path $root 'build') | Out-Null
            Write-Host 'Downloading WiX Toolset 3.14 binaries...'
            & curl.exe -L --fail --silent --show-error --max-time 180 -o $wixZip 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip'
            if ($LASTEXITCODE -ne 0) { throw 'WiX Toolset download failed. Place WiX 3.14 binaries under build\wix and retry.' }
        }
        if (Test-Path -LiteralPath $wix) { Remove-Item -LiteralPath $wix -Recurse -Force }
        Expand-Archive -LiteralPath $wixZip -DestinationPath $wix -Force
        if (-not (Test-Path -LiteralPath $candle) -or -not (Test-Path -LiteralPath $light)) {
            throw 'WiX was extracted but candle.exe / light.exe were not found under build\wix.'
        }
    }

    # -------------------------------------------------------------- compile MSI ---
    $work = Join-Path $root 'build\msi'
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    $wixObj = Join-Path $work 'PowerEyes.wixobj'
    $tempMsi = Join-Path $work "PowerEyes-$version-x64.msi"
    if (Test-Path -LiteralPath $wixObj) { Remove-Item -LiteralPath $wixObj -Force }
    if (Test-Path -LiteralPath $tempMsi) { Remove-Item -LiteralPath $tempMsi -Force }

    Write-Host 'Compiling WiX source...'
    & $candle -nologo -arch x64 `
        "-dProductVersion=$msiVersion" `
        "-dSourceDir=$distDir" `
        "-dRootDir=$root" `
        "-dInstallerDir=$installerDir" `
        "-dAssetDir=$assetDir" `
        -out $wixObj (Join-Path $installerDir 'PowerEyes.wxs')
    if ($LASTEXITCODE -ne 0) { throw "WiX candle failed with exit code $LASTEXITCODE." }

    Write-Host 'Linking MSI...'
    $lightExit = 1
    for ($attempt = 1; $attempt -le 2 -and $lightExit -ne 0; $attempt++) {
        & $light -nologo -sval -cultures:en-us -ext WixUIExtension -out $tempMsi $wixObj
        $lightExit = $LASTEXITCODE
        if ($lightExit -ne 0) { Start-Sleep -Seconds 1 }
    }
    if ($lightExit -ne 0) { throw "WiX light failed with exit code $lightExit." }
    if (-not (Test-Path -LiteralPath $tempMsi)) { throw 'WiX reported success but the MSI was not produced.' }

    Copy-Item -LiteralPath $tempMsi -Destination (Join-Path $distDir "PowerEyes-$version-x64.msi") -Force
    Copy-Item -LiteralPath $tempMsi -Destination (Join-Path $distDir 'PowerEyes-Setup.msi') -Force
    $msi = Get-Item (Join-Path $distDir "PowerEyes-$version-x64.msi")
    $setup = Get-Item (Join-Path $distDir 'PowerEyes-Setup.msi')
    Write-Host ("Built {0}  ({1:N0} bytes)" -f $msi.FullName, $msi.Length)
    Write-Host ("Alias {0}  ({1:N0} bytes)" -f $setup.FullName, $setup.Length)
}
finally {
    Pop-Location
}
