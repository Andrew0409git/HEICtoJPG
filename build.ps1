$ErrorActionPreference = "Stop"

Write-Host "Проверка .NET SDK..."
dotnet --version
if ($LASTEXITCODE -ne 0) {
    throw ".NET 10 SDK не найден. Установите .NET 10 SDK и повторите запуск."
}

Write-Host "Восстановление пакетов..."
dotnet restore .\HeicToJpg.csproj

Write-Host "Публикация автономного EXE для Windows x64..."
dotnet publish .\HeicToJpg.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true

Write-Host ""
Write-Host "Готово. EXE:"
Write-Host ".\bin\Release\net10.0-windows\win-x64\publish\HeicToJpg.exe"
