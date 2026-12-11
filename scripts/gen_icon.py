# -*- coding: utf-8 -*-
"""Генерация иконки приложения HEIC->JPG (минимализм, Fluent-стиль).
Рисуем в суперсэмпле 1024, уменьшаем до 256 и пакуем .ico со всеми размерами."""
import math
from PIL import Image, ImageDraw

S = 1024  # холст суперсэмплинга

img = Image.new('RGBA', (S, S), (0, 0, 0, 0))

# --- градиентный фон в скруглённом квадрате ---
top = (58, 146, 246)    # светлый синий сверху
bot = (0, 95, 184)      # глубокий синий снизу
grad = Image.new('RGBA', (S, S))
gd = ImageDraw.Draw(grad)
for y in range(S):
    t = y / (S - 1)
    c = tuple(int(top[i] + (bot[i] - top[i]) * t) for i in range(3)) + (255,)
    gd.line([(0, y), (S, y)], fill=c)

mask = Image.new('L', (S, S), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle([40, 40, S - 40, S - 40], radius=230, fill=255)
img = Image.composite(grad, img, mask)

d = ImageDraw.Draw(img)
white = (255, 255, 255, 255)

# --- рамка «фотографии» ---
d.rounded_rectangle([250, 250, S - 250, S - 250], radius=60, outline=white, width=34)
# солнце
d.ellipse([330, 330, 450, 450], fill=white)
# горы
d.polygon([(320, 700), (520, 480), (610, 590), (690, 500), (770, 700)], fill=white)

# --- круглый бейдж с «циклическими стрелками» (конвертация) ---
cx, cy, r = 760, 760, 195
d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=white)

blue = (0, 95, 184, 255)
ar = 118  # радиус дуг
aw = 42   # толщина дуг


def polar(cx, cy, r, deg):
    a = math.radians(deg)
    return (cx + r * math.cos(a), cy + r * math.sin(a))


def arrowhead(p, tang, size=34, halfw=26):
    tip = (p[0] + tang[0] * size, p[1] + tang[1] * size)
    n = (-tang[1], tang[0])
    b1 = (p[0] + n[0] * halfw, p[1] + n[1] * halfw)
    b2 = (p[0] - n[0] * halfw, p[1] - n[1] * halfw)
    return [tip, b1, b2]


def tangent(deg):
    """Касательная по часовой стрелке в экранных координатах (ось y вниз)."""
    a = math.radians(deg)
    return (-math.sin(a), math.cos(a))


# верхняя дуга: 200° -> 340° (по часовой, через верх)
d.arc([cx - ar, cy - ar, cx + ar, cy + ar], 200, 340, fill=blue, width=aw)
p_end = polar(cx, cy, ar, 340)
d.polygon(arrowhead(p_end, tangent(340)), fill=blue)

# нижняя дуга: 20° -> 160° (по часовой, через низ)
d.arc([cx - ar, cy - ar, cx + ar, cy + ar], 20, 160, fill=blue, width=aw)
p_end = polar(cx, cy, ar, 160)
d.polygon(arrowhead(p_end, tangent(160)), fill=blue)

# --- упаковка ---
icon = img.resize((256, 256), Image.LANCZOS)
out_dir = '/home/z/my-project/assets'
import os
os.makedirs(out_dir, exist_ok=True)
icon.save(os.path.join(out_dir, 'app.ico'),
          sizes=[(256, 256), (64, 64), (48, 48), (32, 32), (16, 16)])
icon.save(os.path.join(out_dir, 'app_256.png'))

# самопроверка: не пустое ли изображение
small = icon.convert('L')
hist = small.histogram()
print('size', icon.size, 'non-white ratio', round(1 - hist[255] / sum(hist), 4))
print('ICO bytes', os.path.getsize(os.path.join(out_dir, 'app.ico')))
