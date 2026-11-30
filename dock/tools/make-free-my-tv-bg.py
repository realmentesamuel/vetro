"""Generate the small, opaque Free My TV backdrop used by EFL and the preview."""
import math
from pathlib import Path
import struct
import zlib


def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))


def generate():
    width, height = 480, 270
    light = ((0.04, 0.05, 0.62, 0.61, (7, 18, 31)),
             (0.96, 0.17, 0.57, 0.62, (5, 13, 29)),
             (0.48, 0.96, 0.68, 0.44, (3, 7, 13)))
    rows = bytearray()
    for y in range(height):
        rows.append(0)
        for x in range(width):
            weights = [math.exp(-((x / width - cx) / sx) ** 2 - ((y / height - cy) / sy) ** 2)
                       for cx, cy, sx, sy, _ in light]
            for i, base in enumerate((6, 10, 16)):
                value = base + sum(w * item[-1][i] for w, item in zip(weights, light))
                rows.append(round(value))
    header = struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)
    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header) + chunk(b'IDAT', zlib.compress(rows, 9)) + chunk(b'IEND', b'')
    (Path(__file__).resolve().parents[1] / 'res' / 'free-my-tv-bg.png').write_bytes(png)


if __name__ == '__main__':
    generate()
