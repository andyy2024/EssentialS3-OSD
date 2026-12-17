# Builds dist\EssentialS3-OSD.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No Visual Studio or .NET SDK needed:
#   powershell -ExecutionPolicy Bypass -File build.ps1
# With -Installer it also builds dist\EssentialS3-OSD-Setup.exe, which needs Inno Setup 6:
#   winget install JRSoftware.InnoSetup
param([switch]$Installer)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'C# compiler not found. .NET Framework 4.x is required.' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 `
    "/out:$(Join-Path $dist 'EssentialS3-OSD.exe')" `
    "/win32manifest:$(Join-Path $root 'src\app.manifest')" `
    "/win32icon:$(Join-Path $root 'assets\icon.ico')" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)" }
Write-Host "Built $(Join-Path $dist 'EssentialS3-OSD.exe')"

if ($Installer) {
    $iscc = @("$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles) |
        ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 not found. Install it with: winget install JRSoftware.InnoSetup' }
    & $iscc /Qp (Join-Path $root 'installer\setup.iss')
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed (exit code $LASTEXITCODE)" }
    Write-Host "Built $(Join-Path $dist 'EssentialS3-OSD-Setup.exe')"
}
