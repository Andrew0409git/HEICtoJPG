#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Пост-обработка MSI: wixl (msitools) теряет кириллицу в значениях Registry-таблицы.
Экспортируем Registry.idt, подставляем «Преобразовать в JPG», импортируем обратно msibuild-ом."""
import subprocess
import sys

MSI = "/home/z/my-project/work/Heic2Jpg-Setup.msi"
BIN = "/home/z/my-project/work/msitools/root/usr/bin"
ENV = {"LD_LIBRARY_PATH": "/home/z/my-project/work/msitools/root/usr/lib/x86_64-linux-gnu",
       "PATH": "/usr/bin:/bin"}

LABEL = "Преобразовать в JPG"


def run(args, **kw):
    return subprocess.run(args, env=ENV, capture_output=True, text=True, **kw)


def main():
    # 1) экспорт текущей таблицы Registry
    r = run([f"{BIN}/msiinfo", "export", MSI, "Registry"])
    if r.returncode != 0:
        print("export failed:", r.stderr)
        return 1
    idt = r.stdout
    lines = idt.replace("\r\n", "\n").split("\n")
    fixed = 0
    out = []
    for line in lines:
        cols = line.split("\t")
        # строки данных: 6 колонок, Value (index 4) пустой, Key заканчивается на ConvertToJpg
        if len(cols) == 6 and cols[2].endswith("shell\\ConvertToJpg") and cols[4] == "":
            cols[4] = LABEL
            line = "\t".join(cols)
            fixed += 1
        out.append(line)
    print(f"исправлено строк: {fixed}")
    if fixed == 0:
        print("нечего исправлять")
        return 1
    idt_fixed = "\r\n".join(out)

    # 2) запись во временный файл (UTF-8 без BOM)
    with open("/tmp/Registry_fixed.idt", "w", encoding="utf-8", newline="") as f:
        f.write(idt_fixed)

    # 3) импорт обратно в MSI
    r = run([f"{BIN}/msibuild", MSI, "-i", "/tmp/Registry_fixed.idt"])
    if r.returncode != 0:
        print("import failed:", r.stdout, r.stderr)
        return 1
    print("import OK")

    # 4) контрольный экспорт
    r = run([f"{BIN}/msiinfo", "export", MSI, "Registry"])
    ok = LABEL in r.stdout
    print("verify:", "OK — кириллица в таблице" if ok else "FAIL")
    print(r.stdout)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
