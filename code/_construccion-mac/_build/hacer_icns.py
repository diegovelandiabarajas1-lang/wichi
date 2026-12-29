"""Crea Wichi.icns a partir de los PNG de la app (sin dependencias). Uso: python hacer_icns.py <wichi.png 512> <wichi-256.png> <salida.icns>"""
import struct
import sys
import zlib


def leer(path):
    d = open(path, 'rb').read()
    pos, idat = 8, b''
    while pos < len(d):
        n, t = struct.unpack('>I4s', d[pos:pos + 8])
        c = d[pos + 8:pos + 8 + n]
        if t == b'IHDR':
            w, h, bd, ct, _, _, il = struct.unpack('>IIBBBBB', c)
        elif t == b'IDAT':
            idat += c
        pos += 12 + n
    assert bd == 8 and il == 0 and ct in (2, 6), (bd, ct, il)
    bpp = 4 if ct == 6 else 3
    raw = zlib.decompress(idat)
    stride = w * bpp
    rows, prev, p = [], bytearray(stride), 0
    for _ in range(h):
        f = raw[p]; p += 1
        line = bytearray(raw[p:p + stride]); p += stride
        for i in range(stride):
            a = line[i - bpp] if i >= bpp else 0
            b = prev[i]
            c = prev[i - bpp] if i >= bpp else 0
            if f == 1: line[i] = (line[i] + a) & 255
            elif f == 2: line[i] = (line[i] + b) & 255
            elif f == 3: line[i] = (line[i] + ((a + b) >> 1)) & 255
            elif f == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else (b if pb <= pc else c))) & 255
        rows.append(line); prev = line
    px = [[(r[x * bpp], r[x * bpp + 1], r[x * bpp + 2], r[x * bpp + 3] if bpp == 4 else 255) for x in range(w)] for r in rows]
    return w, h, px


def reducir(w, h, px, N):
    k = w / N
    out = []
    for Y in range(N):
        fila = []
        for X in range(N):
            x0, x1, y0, y1 = X * k, (X + 1) * k, Y * k, (Y + 1) * k
            sa = sr = sg = sb = tot = 0.0
            yy = int(y0)
            while yy < y1:
                xx = int(x0)
                while xx < x1:
                    wg = (min(yy + 1, y1) - max(yy, y0)) * (min(xx + 1, x1) - max(xx, x0))
                    r, g, b, a = px[yy][xx]
                    sa += a * wg; sr += r * a * wg; sg += g * a * wg; sb += b * a * wg; tot += wg
                    xx += 1
                yy += 1
            fila.append((int(sr / sa), int(sg / sa), int(sb / sa), int(sa / tot)) if sa > 0 else (0, 0, 0, 0))
        out.append(fila)
    return out


def png(px, N):
    def chunk(t, c):
        return struct.pack('>I', len(c)) + t + c + struct.pack('>I', zlib.crc32(t + c) & 0xffffffff)
    raw = b''.join(b'\x00' + bytes(v for p in fila for v in p) for fila in px)
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', N, N, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')


def main():
    p512, p256, salida = sys.argv[1:4]
    w, h, px = leer(p256)
    assert w == h == 256
    partes = [(b'ic09', open(p512, 'rb').read()), (b'ic08', open(p256, 'rb').read())]
    for tipo, n in ((b'ic07', 128), (b'icp6', 64), (b'icp5', 32), (b'icp4', 16)):
        partes.append((tipo, png(reducir(w, h, px, n), n)))
    cuerpo = b''.join(t + struct.pack('>I', 8 + len(d)) + d for t, d in partes)
    open(salida, 'wb').write(b'icns' + struct.pack('>I', 8 + len(cuerpo)) + cuerpo)
    print('ok', salida, len(cuerpo) + 8, 'bytes;', ', '.join(t.decode() for t, _ in partes))


main()
