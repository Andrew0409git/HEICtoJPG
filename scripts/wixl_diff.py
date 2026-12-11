#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Диф-тест installer-wixl.wxs vs known-good: добавляем атрибуты по одному."""
import subprocess
import os

WIXL = "/home/z/my-project/work/msitools/root/usr/bin/wixl"
ENV = dict(os.environ, LD_LIBRARY_PATH="/home/z/my-project/work/msitools/root/usr/lib/x86_64-linux-gnu")

base = open("/tmp/bs_big_4reg_sc.wxs", encoding="utf-8").read()

variants = {
    "version4": base.replace('Version="1.0.0"', 'Version="1.0.0.0"'),
    "manufacturer": base.replace('Manufacturer="T"', 'Manufacturer="Heic2Jpg Project"'),
    "feature_title": base.replace('<Feature Id="F" Level="1">',
                                  '<Feature Id="F" Title="Конвертер HEIC-JPG" Level="1">'),
    "description": base.replace('InstallScope="perUser" />',
                                'InstallScope="perUser" Description="Конвертер HEIC в JPG для Windows" />'),
    "language": base.replace('Language="1033"', 'Language="1049"'),
    "product_name_ru": base.replace('Name="Probe"', 'Name="Конвертер HEIC-JPG"'),
}

for name, content in variants.items():
    p = f"/tmp/f_{name}.wxs"
    m = f"/tmp/f_{name}.msi"
    with open(p, "w", encoding="utf-8") as f:
        f.write(content)
    r = subprocess.run([WIXL, p, "-o", m], env=ENV, capture_output=True, timeout=600)
    ok = r.returncode == 0
    print(f"{name}: {'OK' if ok else 'FAIL(rc=%d)' % r.returncode}")
