"""Pinta las láminas de hojas de los árboles pampeanos (ramitas con hojas, con transparencia).
Cada lámina tiene 4 × 2 celdas: arriba 4 ramitas a la luz; abajo 2 a la sombra y 2 con flor (o a la luz si la especie no lleva).
Uso: python -I hojas.py SALIDA"""
import sys, os, math, random
from PIL import Image, ImageDraw, ImageFilter
SAL = sys.argv[1]; os.makedirs(SAL, exist_ok=True); C = 1024   # celda al doble; se reduce a la mitad

def mez(a, b, t): return tuple(int(x + (y - x) * t) for x, y in zip(a, b))
def luz(c, k): return tuple(max(0, min(255, int(x * k))) for x in c)

def hoja(d, x, y, a, largo, ancho, col, forma="oval", r=random):
    """Hoja con nervadura: media lámina más clara que la otra."""
    dx, dy = math.sin(a), -math.cos(a); nx, ny = -dy, dx; n = 9
    def borde(s):
        P = []
        for i in range(n + 1):
            t = i / n
            w = {"oval": math.sin(math.pi * t ** .8), "punta": math.sin(math.pi * t ** .62) * (1 - .25 * t), "lanza": math.sin(math.pi * t ** .7) ** .9, "obov": math.sin(math.pi * t ** 1.35)}[forma]
            if forma == "punta": w *= 1 + .10 * math.sin(t * 34)
            curva = .10 * largo * math.sin(t * math.pi) * d_curva; P.append((x + dx * largo * t + nx * (s * w * ancho / 2 + curva), y + dy * largo * t + ny * (s * w * ancho / 2 + curva)))
        return P
    d_curva = r.uniform(-1, 1); A, B = borde(1), borde(-1); eje = [((p[0] + q[0]) / 2, (p[1] + q[1]) / 2) for p, q in zip(A, B)]
    k = r.uniform(.94, 1.12); d.polygon(A + eje[::-1], fill=luz(col, k) + (255,)); d.polygon(B + eje[::-1], fill=luz(col, k * .80) + (255,)); d.line(eje, fill=luz(col, 1.35) + (255,), width=max(1, int(ancho * .07)))

def tallo(d, P, w, col): d.line(P, fill=col + (255,), width=int(w), joint="curve")

def rama(r, x, y, a, largo, n=14, doblez=.5, cae=0.):
    P = [(x, y)]; b = r.uniform(-doblez, doblez) / n
    for _ in range(n): a += b + r.uniform(-.05, .05) + cae * math.sin(math.pi - a) / n; x += math.sin(a) * largo / n; y -= math.cos(a) * largo / n; P.append((x, y))
    return P

ESP = {   # colores de hoja (joven, media, vieja), madera de la ramita
    "ombu": ((122, 146, 74), (84, 116, 52), (62, 92, 44), (122, 112, 92)), "tala": ((140, 156, 78), (106, 128, 58), (84, 106, 50), (112, 104, 90)),
    "espinillo": ((142, 152, 84), (112, 126, 66), (90, 106, 58), (74, 62, 52)), "coronillo": ((92, 116, 58), (60, 84, 42), (44, 66, 36), (84, 66, 54)),
    "sauce": ((166, 176, 104), (134, 150, 84), (110, 130, 74), (134, 116, 70)), "ceibo": ((126, 152, 70), (92, 124, 54), (72, 102, 46), (120, 108, 86))}

def ramita(esp, r, flor):
    fon = mez(ESP[esp][1], ESP[esp][2], .4); im = Image.new("RGBA", (C, C), fon + (0,)); d = ImageDraw.Draw(im); jov, med, vie, mad = ESP[esp]
    def col(t=None): t = r.random() if t is None else t; c = mez(vie, med, t * 2) if t < .5 else mez(med, jov, t * 2 - 1); return mez(c, (158, 140, 70), r.random() * .35 if r.random() < .10 else 0)
    ramas = []; largo = {"sauce": .93, "espinillo": .86}.get(esp, .84) * C; prin = rama(r, C / 2, C * .985, r.uniform(-.08, .08), largo, doblez=.35); ramas.append((prin, 1.))
    lat = {"ombu": 6, "tala": 9, "espinillo": 9, "coronillo": 9, "sauce": 7, "ceibo": 5}[esp]
    for i in range(lat):
        t = .10 + .80 * (i + .5 * r.random()) / lat; p = prin[int(t * (len(prin) - 1))]; s = 1 if i % 2 else -1
        ab = {"sauce": .38, "tala": 1.05, "coronillo": .85, "espinillo": 1.0}.get(esp, .9); l = C * {"sauce": .50, "ombu": .36, "ceibo": .34}.get(esp, .42) * (1 - .45 * t) * r.uniform(.85, 1.1)
        ramas.append((rama(r, *p, s * ab * r.uniform(.8, 1.2), l, 9, .7), .55))
    for P, w in ramas: tallo(d, P, 13 * w, luz(mad, r.uniform(.8, 1.1)))
    H = []
    for k, (P, w) in enumerate(ramas):
        L = sum(math.dist(a, b) for a, b in zip(P, P[1:])); paso = {"ombu": 62, "tala": 34, "espinillo": 50, "coronillo": 27, "sauce": 30, "ceibo": 92}[esp]; m = max(3, int(L / paso))
        for i in range(m + 1):
            t = (.18 if k == 0 else .06) + (.82 if k == 0 else .94) * i / m; q = min(len(P) - 2, int(t * (len(P) - 1))); f = t * (len(P) - 1) - q
            x = P[q][0] + (P[q + 1][0] - P[q][0]) * f; y = P[q][1] + (P[q + 1][1] - P[q][1]) * f; a = math.atan2(P[q + 1][0] - P[q][0], -(P[q + 1][1] - P[q][1])); H.append((r.random(), x, y, a, 1 if i % 2 else -1, t, i == m))
    H.sort()
    for _, x, y, a, s, t, fin in H:
        b = a + (0 if fin else s * r.uniform(.55, 1.15)); c = col()
        if esp == "ombu": hoja(d, x, y, b, r.uniform(120, 165), r.uniform(52, 70), c, "oval", r)
        elif esp == "tala": hoja(d, x, y, b, r.uniform(58, 84), r.uniform(30, 42), c, "punta", r)
        elif esp == "coronillo": hoja(d, x, y, b, r.uniform(48, 66), r.uniform(24, 32), c, "obov", r)
        elif esp == "sauce": hoja(d, x, y, a + (0 if fin else s * r.uniform(.25, .6)), r.uniform(105, 150), r.uniform(13, 19), c, "lanza", r)
        elif esp == "ceibo":
            for q, l in ((-1.0, .85), (1.0, .85), (0, 1.)): px, py = x + math.sin(b) * 42, y - math.cos(b) * 42; hoja(d, px, py, b + q, r.uniform(84, 108) * l, r.uniform(48, 60) * l, luz(c, r.uniform(.92, 1.08)), "oval", r)
            tallo(d, [(x, y), (x + math.sin(b) * 42, y - math.cos(b) * 42)], 4, mad)
        else:   # espinillo: hoja compuesta, plumita de folíolos
            l = r.uniform(95, 130); E = rama(r, x, y, b, l, 8, .5); tallo(d, E, 3, c)
            for j in range(1, 9):
                aa = math.atan2(E[j][0] - E[j - 1][0], -(E[j][1] - E[j - 1][1]))
                for z in (-1, 1): hoja(d, *E[j], aa + z * 1.1, 30 * (1 - .06 * abs(j - 4)), 9, luz(c, r.uniform(.9, 1.12)), "lanza", r)
    if flor and esp == "espinillo":
        for _, x, y, a, s, t, fin in H[::2]:
            R = r.uniform(17, 25); x += r.uniform(-30, 30); y += r.uniform(-30, 30); d.ellipse((x - R, y - R, x + R, y + R), fill=(206, 148, 24, 255)); d.ellipse((x - R * .8, y - R * .95, x + R * .6, y + R * .45), fill=(240, 190, 46, 255))
            for _ in range(26): u = r.random() * math.tau; d.line((x + math.cos(u) * R * .7, y + math.sin(u) * R * .7, x + math.cos(u) * R * 1.22, y + math.sin(u) * R * 1.22), fill=(236, 188, 60, 255), width=3)
    if flor and esp == "ceibo":   # racimos rojos en las puntas
        for P, w in ramas:
            for j in range(15):
                t = 1 - j / 24; q = min(len(P) - 2, int(t * (len(P) - 1))); x, y = P[q + 1]; b = r.uniform(-2.2, 2.2); x += r.uniform(-16, 16); y += r.uniform(-16, 16); k = r.uniform(.75, 1.15); hoja(d, x, y, b, r.uniform(62, 88), r.uniform(26, 36), luz((176, 26, 24), k), "obov", r)
    return im

for e, esp in enumerate(ESP):
    r = random.Random(1867 + e); L = Image.new("RGBA", (C * 2, C)); con = esp in ("espinillo", "ceibo")
    for i in range(8):
        im = ramita(esp, r, con and i >= 6)
        if i in (4, 5): R, Gn, B, A = im.split(); im = Image.merge("RGBA", (R.point(lambda v: int(v * .50)), Gn.point(lambda v: int(v * .56)), B.point(lambda v: int(v * .60)), A))
        im = im.resize((C // 2, C // 2), Image.BOX); A = im.getchannel("A"); m = Image.new("L", A.size, 0); m.paste(A.crop((3, 3, C // 2 - 3, C // 2 - 1)), (3, 3)); im.putalpha(m); L.paste(im, ((i % 4) * C // 2, (i // 4) * C // 2))
    L.save(os.path.join(SAL, f"hojas_{esp}_color.png")); print(esp, L.size)
