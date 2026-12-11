#!/bin/bash
# Полная сборка поставки Heic2Jpg: publish → MSI → portable zip → src zip → download/
set -e
source /home/z/my-project/scripts/env.sh

ROOT=/home/z/my-project
PUB=$ROOT/work/publish
MSI=$ROOT/work/Heic2Jpg-Setup.msi
OUT=$ROOT/download/Heic2Jpg
export LD_LIBRARY_PATH=$ROOT/work/msitools/root/usr/lib/x86_64-linux-gnu
MBIN=$ROOT/work/msitools/root/usr/bin

echo "== 1/5 dotnet publish =="
cd $ROOT/src/Heic2Jpg.App
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none \
  -o $PUB | grep -E "error|warn HE" || true
test -f $PUB/Heic2Jpg.exe

echo "== 2/5 MSI (wixl) =="
cd $ROOT/installer
$MBIN/wixl installer-wixl.wxs -o $MSI
$MBIN/msibuild $MSI -s "Installation Database" "Heic2Jpg Project" "Intel;1049"

echo "== 3/5 verify MSI payload =="
VRF=$(mktemp -d)
$MBIN/msiextract -C $VRF $MSI >/dev/null
cmp $VRF/Programs/Heic2Jpg/Heic2Jpg.exe $PUB/Heic2Jpg.exe
rm -rf $VRF
echo "payload OK"

echo "== 4/5 zips =="
mkdir -p $OUT
cp $MSI $OUT/Heic2Jpg-Setup.msi
rm -f $OUT/Heic2Jpg-portable.zip
(cd $PUB && zip -q -9 $OUT/Heic2Jpg-portable.zip Heic2Jpg.exe app.manifest)
rm -f $OUT/Heic2Jpg-src.zip
rm -rf $ROOT/src/*/bin $ROOT/src/*/obj
(cd $ROOT && zip -q -r -9 $OUT/Heic2Jpg-src.zip src/ installer/ scripts/ assets/app.ico -x "*/bin/*" "*/obj/*")

echo "== 5/5 result =="
ls -la $OUT
