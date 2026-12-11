# ============================================================================
# Локальная сборка HEIC2JPG Converter на Windows: тесты → exe → установщик.
# Требования: .NET SDK 10 (https://dotnet.microsoft.com/download) и NSIS 3.x
# (https://nsis.sourceforge.io — при установке отметьте «Add to PATH» или
# ставьте через Chocolatey: choco install nsis -y).
#
# Запуск: правый клик → «Выполнить с помощью PowerShell», или из терминала:
#   powershell -ExecutionPolicy Bypass -File scripts\build_windows.ps1
# ============================================================================
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot   # корень репозитория
Set-Location $Root

Write-Host "== 1/4 Unit tests ==" -ForegroundColor Cyan
dotnet test src\Heic2Jpg.Core.Tests\Heic2Jpg.Core.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

Write-Host "== 2/4 Publish single-file exe ==" -ForegroundColor Cyan
dotnet publish src\Heic2Jpg.App\Heic2Jpg.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none `
  -o work\publish
if ($LASTEXITCODE -ne 0) { throw "Publish failed" }
if (-not (Test-Path work\publish\Heic2Jpg.exe)) { throw "Heic2Jpg.exe not produced" }
Copy-Item src\Heic2Jpg.App\app.manifest work\publish\ -Force

Write-Host "== 3/4 NSIS installer ==" -ForegroundColor Cyan
$makensis = Get-Command makensis.exe -ErrorAction SilentlyContinue
if (-not $makensis) {
    $fallback = "C:\Program Files (x86)\NSIS\makensis.exe"
    if (Test-Path $fallback) { $makensis = $fallback }
    else { throw "makensis not found. Install NSIS and re-run (choco install nsis -y)." }
}
& $makensis /V2 /INPUTCHARSET UTF8 installer\installer.nsi
if ($LASTEXITCODE -ne 0) { throw "NSIS failed" }
if (-not (Test-Path work\Heic2Jpg-Setup.exe)) { throw "Installer not produced" }

Write-Host "== 4/4 Portable zip ==" -ForegroundColor Cyan
$out = "download\Heic2Jpg"
New-Item -ItemType Directory -Force -Path $out | Out-Null
Copy-Item work\Heic2Jpg-Setup.exe $out -Force
Compress-Archive -Path work\publish\Heic2Jpg.exe, work\publish\app.manifest `
  -DestinationPath "$out\Heic2Jpg-portable.zip" -Force

Write-Host "`nDone. Files:" -ForegroundColor Green
Get-ChildItem $out | Format-Table Name, Length
Write-Host "Если сборка нужна только для себя — готово: установщик и portable лежат в download\Heic2Jpg."
Write-Host "Для релиза на GitHub удобнее не собирать локально, а просто поставить тег (см. README)."
