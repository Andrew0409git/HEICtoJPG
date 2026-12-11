# -*- coding: utf-8 -*-
"""Sanity-тест: HEIC реально кодируется и декодируется в RGB градиент.
Использует libheif (как и наше приложение, только через pillow-heif)."""
import os
from PIL import Image
import pillow_heif

pillow_heif.register_heif_opener()

os.makedirs('/home/z/my-project/work', exist_ok=True)
path = '/home/z/my-project/work/test.heic'

src = Image.new('RGB', (160, 120))
px = src.load()
for y in range(120):
    for x in range(160):
        px[x, y] = (x * 255 // 159, y * 255 // 119, 128)
src.save(path, quality=90)
print('encoded bytes', os.path.getsize(path))

img = Image.open(path)
print('format', img.format, 'size', img.size, 'mode', img.mode)
rgb = img.convert('RGB')
c1, c2 = rgb.getpixel((0, 0)), rgb.getpixel((159, 119))
ok = abs(c1[0] - 0) <= 8 and abs(c1[1] - 0) <= 8 and abs(c1[2] - 128) <= 8 \
     and abs(c2[0] - 255) <= 8 and abs(c2[1] - 255) <= 8
print('corner1', c1, 'corner2', c2)
print('decode_ok', ok)
