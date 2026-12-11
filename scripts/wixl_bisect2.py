#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Бинарный поиск строки-триггера сегфолта: печатаем строки реального wxs,
   затем прогоняем варианты с удалением фрагментов."""
import subprocess
import os

WIXL = "/home/z/my-project/work/msitools/root/usr/bin/wixl"
ENV = dict(os.environ, LD_LIBRARY_PATH="/home/z/my-project/work/msitools/root/usr/lib/x86_64-linux-gnu")
SRC = "/home/z/my-project/installer/installer-wixl.wxs"

def run(content: str, name: str) -> bool:
    p, m = f"/tmp/bs2_{name}.wxs", f"/tmp/bs2_{name}.msi"
    with open(p, "w", encoding="utf-8") as f:
        f.write(content)
    try:
        r = subprocess.run([WIXL, p, "-o", m], env=ENV, capture_output=True, timeout=600)
        ok = r.returncode == 0 and os.path.exists(m)
    except Exception:
        ok = False
    print(f"{name}: {'OK' if ok else 'FAIL'}")
    return ok

src = open(SRC, encoding="utf-8").read()

# тест 1: только Product-заголовок (без тела)
header_end = src.index("<Directory Id=\"TARGETDIR\"")
head = src[:header_end] + "</Product>\n</Wix>\n"
run(head, "header_only")

# тест 2: заголовок + директории (без Component-содержимого)
comp_start = src.index("<Component Id=")
comp_end = src.index("</Component>")
dirs_only = src[:comp_start] + "</Component>".join([src[comp_end:comp_end+20]]) + src[src.index("</Feature>"):]
# проще: убрать всё между <Component ...> и </Component>
import re
no_comp = re.sub(r'(<Component Id="MainExe"[^>]*>).*?(</Component>)', r'\1\2', src, flags=re.S)
run(no_comp, "empty_component")

# тест 3: только File (без Shortcut и Registry)
only_file = re.sub(r'(<Component Id="MainExe"[^>]*>).*?(</Component>)',
                   r'\1<File Id="Heic2JpgExe" Source="/home/z/my-project/work/publish/Heic2Jpg.exe" />\2',
                   src, flags=re.S)
run(only_file, "file_only")

# тест 4: File + Shortcut
file_shortcut = re.sub(r'(<Component Id="MainExe"[^>]*>).*?(</Component>)',
    r'\1<File Id="Heic2JpgExe" Source="/home/z/my-project/work/publish/Heic2Jpg.exe" />'
    r'<Shortcut Id="StartMenuShortcut" Directory="ProgramMenuFolder" Name="Конвертер HEIC-JPG" Advertise="yes" WorkingDirectory="INSTALLFOLDER" />\2',
    src, flags=re.S)
run(file_shortcut, "file_shortcut")
