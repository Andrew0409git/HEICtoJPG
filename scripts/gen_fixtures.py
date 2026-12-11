# -*- coding: utf-8 -*-
"""Тестовые HEIC-фикстуры: квадраты из 4 сплошных цветов + EXIF orientation.
Ожидаемые «правильные» PNG считаются через PIL-транспонирование."""
import os
import piexif
from PIL import Image
import pillow_heif

pillow_heif.register_heif_opener()

FIX = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'fixtures')
os.makedirs(FIX, exist_ok=True)

W, H = 320, 240
RED = (224, 32, 48)
GRN = (40, 176, 72)
BLU = (40, 96, 224)
YEL = (236, 208, 56)


def quadrant(w, h, ul, ur, ll, lr):
    img = Image.new('RGB', (w, h))
    px = img.load()
    hw, hh = w // 2, h // 2
    for y in range(h):
        for x in range(w):
            if x < hw and y < hh:
                c = ul
            elif x >= hw and y < hh:
                c = ur
            elif x < hw:
                c = ll
            else:
                c = lr
            px[x, y] = c
    return img


# как ориентация EXIF разворачивает СОХРАННЁННЫЕ пиксели в ВИДИМЫЕ
ORIENT_TO_PIL = {
    2: Image.Transpose.FLIP_LEFT_RIGHT,
    3: Image.Transpose.ROTATE_180,
    5: Image.Transpose.TRANSPOSE,
    6: Image.Transpose.ROTATE_270,     # 270° CCW == 90° CW
    7: Image.Transpose.TRANSVERSE,
    8: Image.Transpose.ROTATE_90,      # 90° CCW == 270° CW
}

base = quadrant(W, H, RED, GRN, BLU, YEL)
base.save(os.path.join(FIX, 'quad_noexif.heic'), quality=90)
base.save(os.path.join(FIX, 'expected_noexif.png'))

for orient in (2, 3, 5, 6, 7, 8):
    exif_bytes = piexif.dump({'0th': {piexif.ImageIFD.Orientation: orient}})
    p = os.path.join(FIX, f'quad_orient{orient}.heic')
    base.save(p, quality=90, exif=exif_bytes)
    # визуально-правильное изображение = сохранённое, развёрнутое по ориентации
    base.transpose(ORIENT_TO_PIL[orient]).save(
        os.path.join(FIX, f'expected_orient{orient}.png'))
    print(f'orient{orient}: heic={os.path.getsize(p)} bytes')

# битый файл
with open(os.path.join(FIX, 'corrupt.heic'), 'wb') as f:
    f.write(b'\x00\x00\x00\x18ftypheic' + b'\xff' * 64)
print('corrupt.heic written')
print('ALL FIXTURES OK:', sorted(os.listdir(FIX)))
