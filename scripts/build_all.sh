#!/bin/bash
# Полная локальная сборка поставки Heic2Jpg (Linux/macOS, кросс-компиляция в Windows):
#   tests → publish → NSIS-установщик → portable zip → src zip → download/Heic2Jpg/
# На GitHub тот же конвейент описан в .github/workflows/build.yml.
# Скрипт портабельный: использует только пути относительно самого себя.
set -e
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$ROOT/scripts/env.sh"
PUB="$ROOT/work/publish"
OUT="$ROOT/download/Heic2Jpg"
NSIS_ROOT="$ROOT/work/nsis-root"   # локальная копия NSIS для песочницы; на Windows не нужна

echo "== 1/6 tests =="
cd "$ROOT/src/Heic2Jpg.Core.Tests"
dotnet test -c Release | tail -2

echo "== 2/6 dotnet publish (win-x64 self-contained single-file) =="
cd "$ROOT/src/Heic2Jpg.App"
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none \
  -o "$PUB" | grep -E "error|warn HE" || true
test -f "$PUB/Heic2Jpg.exe"
test -f "$PUB/app.manifest" || cp "$ROOT/src/Heic2Jpg.App/app.manifest" "$PUB/"

echo "== 3/6 NSIS installer =="
cd "$ROOT/installer"
if [ -x "$NSIS_ROOT/usr/bin/makensis" ]; then
  NSISDIR="$NSIS_ROOT/usr/share/nsis" "$NSIS_ROOT/usr/bin/makensis" -V2 /INPUTCHARSET UTF8 installer.nsi
else
  makensis -V2 /INPUTCHARSET UTF8 installer.nsi   # обычная установка NSIS (Linux: apt install nsis)
fi
test -f "$ROOT/work/Heic2Jpg-Setup.exe"

echo "== 4/6 sanity: exe is a Windows PE =="
head -c 2 "$PUB/Heic2Jpg.exe" | od -An -tx1 | grep -q "4d 5a" && echo "MZ header OK"

echo "== 5/6 zips =="
mkdir -p "$OUT"
cp "$ROOT/work/Heic2Jpg-Setup.exe" "$OUT/Heic2Jpg-Setup.exe"
rm -f "$OUT/Heic2Jpg-portable.zip"
(cd "$PUB" && zip -q -9 "$OUT/Heic2Jpg-portable.zip" Heic2Jpg.exe app.manifest)
rm -f "$OUT/Heic2Jpg-src.zip"
rm -rf "$ROOT"/src/*/bin "$ROOT"/src/*/obj
(cd "$ROOT" && zip -q -r -9 "$OUT/Heic2Jpg-src.zip" \
   src/ installer/ scripts/ fixtures/ assets/ .github/ README.md README.en.md LICENSE \
   -x "*/bin/*" "*/obj/*")

echo "== 6/6 result =="
ls -la "$OUT"
