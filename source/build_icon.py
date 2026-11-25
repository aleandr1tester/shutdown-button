"""Сборка многоразмерной icon.ico из icon-source.webp (исходник пользователя, 512x512 RGBA)."""

import struct
from PIL import Image

BASE = r"C:\Users\quasiroot\Documents\deepseek-harness\default-workspace\shutdown-button"
SRC = BASE + r"\icon-source.webp"
DST = BASE + r"\icon.ico"

SIZES = [16, 24, 32, 48, 64, 128, 256]

im = Image.open(SRC).convert("RGBA")

# Обрезка прозрачных полей и приведение к квадрату с отступом 6 процентов
alpha = im.getchannel("A")
bbox = alpha.point(lambda v: 255 if v > 8 else 0).getbbox()
print("bbox:", bbox, "size:", im.size)
content = im.crop(bbox)
cw, ch = content.size
side = max(cw, ch)
# отступ: содержимое занимает 88 процентов стороны
side = int(round(side / 0.88))
square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
square.paste(content, ((side - cw) // 2, (side - ch) // 2), content)

# Мастер 256 через последовательное уменьшение вдвое (меньше шума при ресемплинге)
master = square
while master.size[0] > 256:
    half = max(256, master.size[0] // 2)
    master = master.resize((half, half), Image.LANCZOS)
if master.size[0] != 256:
    master = master.resize((256, 256), Image.LANCZOS)


def render(size):
    """Пошаговое уменьшение от 256 к целевому размеру для гладкого результата."""
    img = master
    current = 256
    while current // 2 >= size and current // 2 >= 16:
        current //= 2
        img = img.resize((current, current), Image.LANCZOS)
        if current == size:
            return img
    if img.size[0] != size:
        img = img.resize((size, size), Image.LANCZOS)
    return img


entries = []
for size in SIZES:
    frame = render(size)
    import io

    buf = io.BytesIO()
    frame.save(buf, format="PNG", optimize=True)
    data = buf.getvalue()
    entries.append((size, data))
    frame.save(BASE + r"\check-%d.png" % size)
    print("size %3d -> %5d bytes" % (size, len(data)))

# Контейнер ICO: 6 байт заголовка + по 16 байт на элемент + данные
out = bytearray()
out += struct.pack("<HHH", 0, 1, len(entries))
offset = 6 + 16 * len(entries)
for size, data in entries:
    dim = 0 if size >= 256 else size
    out += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
for _, data in entries:
    out += data

with open(DST, "wb") as f:
    f.write(bytes(out))

print("written:", DST, len(out), "bytes")
