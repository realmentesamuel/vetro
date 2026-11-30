"""Generate the small, opaque Free My TV backdrop used by EFL and the preview."""
import math
from pathlib import Path
import struct
import zlib


def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))


def generate():
    width, height = 480, 270
    light = ((0.10, 0.12, 0.48, 0.64, (13, 44, 73)),
             (0.78, 0.04, 0.43, 0.49, (19, 32, 83)),
             (0.94, 0.76, 0.41, 0.64, (20, 28, 64)),
             (0.28, 0.82, 0.31, 0.23, (4, 15, 30)))
    rows = bytearray()
    for y in range(height):
        rows.append(0)
        for x in range(width):
            weights = [math.exp(-((x / width - cx) / sx) ** 2 - ((y / height - cy) / sy) ** 2)
                       for cx, cy, sx, sy, _ in light]
            for i, base in enumerate((7, 12, 24)):
                value = base + sum(w * item[-1][i] for w, item in zip(weights, light))
                rows.append(round(value))
    header = struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)
    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header) + chunk(b'IDAT', zlib.compress(rows, 9)) + chunk(b'IEND', b'')
    (Path(__file__).resolve().parents[1] / 'res' / 'free-my-tv-bg.png').write_bytes(png)


if __name__ == '__main__':
    generate()
