#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Бинарный поиск причины сегфолта wixl: генерирует wxs-варианты и прогоняет wixl."""
import subprocess
import os
import sys

WIXL = "/home/z/my-project/work/msitools/root/usr/bin/wixl"
ENV = dict(os.environ, LD_LIBRARY_PATH="/home/z/my-project/work/msitools/root/usr/lib/x86_64-linux-gnu")

EXE = "/home/z/my-project/work/publish/Heic2Jpg.exe"
PNG = "/home/z/my-project/assets/app_256.png"

def build(name: str, wxs: str) -> bool:
    p = f"/tmp/bs_{name}.wxs"
    m = f"/tmp/bs_{name}.msi"
    with open(p, "w", encoding="utf-8") as f:
        f.write(wxs)
    r = subprocess.run([WIXL, p, "-o", m], env=ENV, capture_output=True, text=True, timeout=600)
    ok = r.returncode == 0 and os.path.exists(m)
    print(f"{name}: {'OK' if ok else 'FAIL'} (rc={r.returncode}, size={os.path.getsize(m) if os.path.exists(m) else '-'})")
    if r.returncode != 0 and r.stderr:
        print("   stderr:", r.stderr.strip()[:200])
    return ok

def wxs_template(file_src: str, extra_inner: str, upgrade: str) -> str:
    return f'''<Wix xmlns="http://schemas.microsoft.com/wix/2006/wi">
  <Product Id="*" Name="Probe" Language="1049" Version="1.0.0" Manufacturer="T"
           UpgradeCode="{upgrade}">
    <Package InstallerVersion="200" Compressed="yes" InstallScope="perUser" />
    <Media Id="1" Cabinet="payload.cab" EmbedCab="yes" />
    <Directory Id="TARGETDIR" Name="SourceDir">
      <Directory Id="LocalAppDataFolder">
        <Directory Id="INSTALLFOLDER" Name="TestApp">
          <Component Id="C1" Guid="{upgrade[:-1]}2">
            <File Id="F1" Source="{file_src}" />
{extra_inner}
          </Component>
        </Directory>
      </Directory>
    </Directory>
    <Feature Id="F" Level="1"><ComponentRef Id="C1" /></Feature>
  </Product>
</Wix>
'''

REG_HEIC_CMD = '<RegistryValue Root="HKCU" Key="Software\\Classes\\SystemFileAssociations\\.heic\\shell\\ConvertToJpg\\command" Type="string" Value="&quot;[INSTALLFOLDER]Heic2Jpg.exe&quot; --convert &quot;%1&quot;" />'
REG_HEIC_ICON = '<RegistryValue Root="HKCU" Key="Software\\Classes\\SystemFileAssociations\\.heic\\shell\\ConvertToJpg" Name="Icon" Type="string" Value="&quot;[INSTALLFOLDER]Heic2Jpg.exe&quot;" />'
SHORTCUT = '<Shortcut Id="S1" Directory="ProgramMenuFolder" Name="HEIC2JPG" Advertise="yes" WorkingDirectory="INSTALLFOLDER" />'

tests = [
    ("d_final_name", wxs_template(PNG, "", "a1b2c3d4-0000-0000-0000-000000000031")
        .replace('Name="Probe"', 'Name="Конвертер HEIC-JPG"')),
    ("d_ru_name", wxs_template(PNG, "", "a1b2c3d4-0000-0000-0000-000000000032")
        .replace('Name="Probe"', 'Name="HEIC в JPG"')),
]

all_ok = True
for name, w in tests:
    all_ok &= build(name, w)
print("ALL OK" if all_ok else "SOME FAILED")
