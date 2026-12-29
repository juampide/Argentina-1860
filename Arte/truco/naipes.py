# Baraja española de 40 naipes y su dorso, dibujada por código (sin imágenes de terceros).
# Aire de grabado en madera del siglo XIX: línea negra gruesa, cuatro tintas planas y papel manoseado.
# Uso: python Arte/truco/naipes.py  → Assets/Resources/Truco/naipes.png (10 columnas x 5 filas; la última fila es el dorso)
import math, os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
W, H, S = 200, 312, 4
ROJO, AZUL, ORO, VERDE, NEGRO, PAPEL, PIEL = (166, 44, 30), (44, 74, 112), (214, 160, 52), (74, 104, 52), (34, 27, 22), (236, 224, 196), (222, 180, 142)
BLANCO = (240, 232, 212)
random.seed(7)

class Lienzo:
    """Dibuja en un sistema propio (centro, escala, giro, espejo) sobre la carta agrandada."""
    def __init__(s, d, cx, cy, e, giro=0, flip=1): s.d, s.cx, s.cy, s.e, s.a, s.f = d, cx, cy, e, math.radians(giro), flip
    def p(s, x, y): x *= s.f; c, n = math.cos(s.a), math.sin(s.a); return ((s.cx + (x * c - y * n) * s.e) * S, (s.cy + (x * n + y * c) * s.e) * S)
    def poli(s, pts, col, l=.035):
        q = [s.p(*a) for a in pts]; s.d.polygon(q, fill=col)
        if l: s.linea(pts + pts[:2], l)
    def linea(s, pts, l=.035, col=NEGRO): s.d.line([s.p(*a) for a in pts], fill=col, width=max(3, int(l * s.e * S)), joint="curve")
    def elip(s, x, y, rx, ry, col, l=.035, a0=0, a1=360):
        s.poli([(x + rx * math.cos(math.radians(a0 + (a1 - a0) * i / 40)), y + ry * math.sin(math.radians(a0 + (a1 - a0) * i / 40))) for i in range(41)], col, l)

def oro(L):
    L.elip(0, 0, .5, .5, ORO, .05); L.elip(0, 0, .40, .40, ROJO, .025); L.elip(0, 0, .31, .31, ORO, .03)
    for i in range(12):
        a = i * math.pi / 6; L.poli([(.29 * math.cos(a + .2), .29 * math.sin(a + .2)), (.29 * math.cos(a - .2), .29 * math.sin(a - .2)), (.13 * math.cos(a), .13 * math.sin(a))], NEGRO, 0)
    L.elip(0, 0, .13, .13, BLANCO, .025)
    for i in range(24): a = i * math.pi / 12; L.linea([(.42 * math.cos(a), .42 * math.sin(a)), (.47 * math.cos(a), .47 * math.sin(a))], .022)

def copa(L):
    L.poli([(-.30, .5), (.30, .5), (.24, .40), (.09, .34), (.07, .16), (-.07, .16), (-.09, .34), (-.24, .40)], ORO)
    L.elip(0, .2, .13, .06, ROJO, .025)
    c = [(-.36, -.34)] + [(-.36 * math.cos(t * math.pi / 2 / 8) , -.1 + .28 * math.sin(t * math.pi / 2 / 8)) for t in range(9)] + [(.36 * math.sin(t * math.pi / 2 / 8), -.1 + .28 * math.cos(t * math.pi / 2 / 8)) for t in range(9)] + [(.36, -.34)]
    L.poli(c, ORO); L.poli([(-.36, -.22), (.36, -.22), (.36, -.08), (-.36, -.08)], ROJO, .025)
    for x in (-.24, -.08, .08, .24): L.poli([(x, -.21), (x + .05, -.15), (x, -.09), (x - .05, -.15)], BLANCO, 0)
    L.elip(0, -.35, .36, .10, AZUL, .04); [L.linea([(x, .0), (x * .55, .13)], .02) for x in (-.18, -.06, .06, .18)]

def espada(L):
    L.poli([(-.065, .20), (-.055, -.40), (0, -.52), (.055, -.40), (.065, .20)], AZUL); L.linea([(0, .18), (0, -.40)], .02, BLANCO)
    L.poli([(-.045, .27), (.045, .27), (.04, .44), (-.04, .44)], ROJO, .03); [L.linea([(-.04, y), (.04, y)], .016) for y in (.31, .35, .39)]
    L.poli([(-.23, .17), (-.19, .22), (.19, .22), (.23, .17), (.25, .25), (.19, .29), (-.19, .29), (-.25, .25)], ORO, .03); L.elip(0, .475, .055, .05, ORO, .03)

def basto(L):
    L.poli([(-.10, -.47), (.03, -.52), (.14, -.44), (.15, -.30), (.22, -.24), (.15, -.18), (.12, .0), (.10, .12), (.07, .46), (-.02, .50), (-.08, .45), (-.09, .20), (-.17, .14), (-.10, .08), (-.13, -.14), (-.21, -.22), (-.14, -.28)], VERDE)
    L.elip(.02, -.45, .085, .045, ROJO, .025); L.elip(-.01, .46, .055, .03, ROJO, .02); L.elip(.17, -.24, .035, .035, ORO, .02); L.elip(-.16, -.22, .032, .032, ORO, .02); L.elip(-.13, .14, .028, .028, ORO, .02)
    for pts in ([(-.05, -.34), (-.04, -.05)], [(.06, -.30), (.05, -.02)], [(.0, .04), (.0, .34)], [(-.05, .24), (-.03, .38)]): L.linea(pts, .022)

PALOS = (oro, copa, espada, basto)
LUGAR = {2: [(0, -.5), (0, .5)], 3: [(0, -.64), (0, 0), (0, .64)], 4: [(-.5, -.55), (.5, -.55), (-.5, .55), (.5, .55)], 5: [(-.52, -.6), (.52, -.6), (0, 0), (-.52, .6), (.52, .6)],
         6: [(-.5, -.63), (.5, -.63), (-.5, 0), (.5, 0), (-.5, .63), (.5, .63)], 7: [(-.54, -.66), (.54, -.66), (0, -.40), (-.54, .0), (.54, .0), (-.54, .66), (.54, .66)]}
TAM = {2: 98, 3: 74, 4: 72, 5: 64, 6: 64, 7: 58}
EXTRA = (1, 1.06, 1.34, 1.22)   # espadas y bastos son angostos: van un poco más grandes

def cara(L, x, y, r, barba=False, pelo=NEGRO):
    L.poli([(x - r * 1.12, y - r * .3), (x - r * 1.2, y + r * .9), (x + r * 1.0, y + r * .95), (x + r * 1.05, y - r * .3)], pelo, .02)
    L.elip(x, y, r * .9, r, PIEL, .025)
    for s in (-.38, .38): L.elip(x + s * r, y - r * .08, r * .13, r * .09, NEGRO, 0); L.linea([(x + s * r - r * .2, y - r * .32), (x + s * r + r * .2, y - r * .30)], .018)
    L.linea([(x + r * .02, y - r * .05), (x + r * .12, y + r * .28), (x - r * .05, y + r * .30)], .016)
    if barba:
        L.poli([(x - r * .85, y + r * .25), (x - r * .35, y + r * .45), (x + r * .35, y + r * .45), (x + r * .85, y + r * .25), (x + r * .55, y + r * 1.35), (x, y + r * 1.75), (x - r * .55, y + r * 1.35)], (150, 138, 120), .022)
        [L.linea([(x + q * r, y + r * .8), (x + q * r * .7, y + r * 1.4)], .014) for q in (-.35, 0, .35)]
    L.linea([(x - r * .28, y + r * .55), (x + r * .28, y + r * .55)], .02, ROJO)

def rey(L):
    L.poli([(-.30, -.36), (-.52, .30), (-.56, .84), (.56, .84), (.50, .28), (.30, -.36)], AZUL)       # manto
    L.poli([(-.20, -.38), (-.28, .84), (.28, .84), (.20, -.38)], ROJO); L.poli([(-.07, -.30), (-.10, .84), (.10, .84), (.07, -.30)], ORO, .025)
    for y in (-.1, .12, .34, .56, .76): L.poli([(0, y - .06), (.05, y), (0, y + .06), (-.05, y)], ROJO, .015)
    for i in range(7): L.elip(-.54 + i * .18, .84, .085, .055, BLANCO, .02); L.elip(-.54 + i * .18, .845, .018, .02, NEGRO, 0)
    L.poli([(-.36, -.40), (.36, -.40), (.44, -.18), (.16, -.24), (0, -.10), (-.16, -.24), (-.44, -.18)], BLANCO, .03); [L.elip(x, y, .016, .022, NEGRO, 0) for x, y in ((-.3, -.3), (-.17, -.32), (.17, -.32), (.3, -.3), (0, -.2))]
    cara(L, 0, -.58, .17, True, (120, 108, 92))
    L.poli([(-.21, -.70), (-.25, -.98), (-.12, -.84), (0, -1.02), (.12, -.84), (.25, -.98), (.21, -.70)], ORO); [L.elip(x, y, .03, .03, ROJO, .015) for x, y in ((-.25, -.98), (0, -1.02), (.25, -.98))]; L.linea([(-.21, -.755), (.21, -.755)], .02)
    L.poli([(-.44, -.10), (-.34, .16), (-.12, .14), (-.13, .04), (-.27, .02), (-.30, -.14)], AZUL, .03); L.elip(-.09, .09, .06, .05, PIEL, .025)
    L.poli([(.36, -.20), (.60, .02), (.54, .12), (.28, -.02)], AZUL, .03); L.elip(.60, .04, .06, .05, PIEL, .025)

def sota(L):
    for x, c in ((-.15, ROJO), (.15, AZUL)): L.poli([(x - .09, .30), (x + .09, .30), (x + .07, .78), (x - .07, .78)], c); L.poli([(x - .08, .76), (x + .08, .76), (x + .20, .87), (x - .08, .87)], NEGRO, .01)
    L.poli([(-.24, -.38), (-.22, -.02), (-.40, .40), (.40, .40), (.22, -.02), (.24, -.38)], VERDE)
    for i in range(5): L.poli([(-.36 + i * .16, .40), (-.27 + i * .16, .50), (-.20 + i * .16, .40)], ORO, .02)
    [L.linea([(x * .5, .02), (x, .38)], .022) for x in (-.26, -.09, .09, .26)]
    L.poli([(-.23, -.05), (.23, -.05), (.24, .04), (-.24, .04)], ORO, .03); L.poli([(0, -.36), (-.10, -.36), (-.05, -.05), (.05, -.05), (.10, -.36)], ROJO, .025)
    L.poli([(-.24, -.36), (-.42, -.06), (-.24, .10), (-.17, .02), (-.27, -.06), (-.18, -.24)], ROJO, .03); L.elip(-.19, .06, .055, .05, PIEL, .025)
    L.poli([(.22, -.36), (.52, -.16), (.60, .0), (.50, .04), (.40, -.08), (.20, -.20)], ROJO, .03); L.elip(.57, .03, .055, .05, PIEL, .025)
    L.poli([(-.15, -.42), (.15, -.42), (.22, -.34), (0, -.28), (-.22, -.34)], BLANCO, .025); cara(L, 0, -.57, .16)
    L.poli([(-.30, -.68), (.27, -.72), (.20, -.86), (-.10, -.92), (-.26, -.82)], AZUL); L.poli([(-.22, -.84), (-.42, -1.02), (-.50, -.86), (-.36, -.76)], ROJO, .025); L.linea([(-.29, -.70), (.26, -.74)], .03, ORO)

def caballo(L):
    marron = (150, 98, 62)
    for pts in ([(-.40, .28), (-.50, .52), (-.44, .80), (-.36, .80), (-.36, .54), (-.26, .34)], [(-.24, .32), (-.22, .56), (-.26, .82), (-.16, .82), (-.12, .54), (-.10, .32)], [(.10, .32), (.14, .56), (.10, .82), (.20, .82), (.24, .54), (.24, .30)], [(.22, .26), (.42, .40), (.36, .60), (.44, .62), (.53, .38), (.34, .16)]):
        L.poli(pts, marron, .028)
    L.poli([(-.44, .06), (-.58, .16), (-.62, .46), (-.52, .56), (-.52, .30)], NEGRO, .01)
    L.poli([(-.46, .10), (-.36, .0), (.16, .0), (.26, -.18), (.34, -.40), (.44, -.46), (.47, -.38), (.66, -.16), (.62, -.05), (.50, -.08), (.42, .10), (.34, .30), (.10, .40), (-.30, .40), (-.46, .30)], marron)
    L.poli([(.35, -.42), (.22, -.26), (.12, .0), (.22, .0), (.30, -.18), (.40, -.34)], NEGRO, .01); L.elip(.50, -.26, .022, .022, NEGRO, 0); L.linea([(.60, -.10), (.44, -.18), (.42, -.34)], .025, ROJO); L.linea([(.52, -.10), (.20, -.10), (.02, -.14)], .022, ROJO)
    L.poli([(-.28, -.02), (.16, -.02), (.20, .18), (-.32, .18)], ORO, .03); [L.linea([(-.28 + i * .08, .18), (-.28 + i * .08, .25)], .025, ROJO) for i in range(6)]
    L.poli([(-.16, -.06), (.10, -.06), (.14, .22), (.12, .40), (.02, .40), (.02, .22)], AZUL, .03); L.poli([(.00, .38), (.14, .38), (.24, .47), (.0, .47)], NEGRO, .01)
    L.poli([(-.24, -.46), (.10, -.46), (.12, -.04), (-.22, -.04)], ROJO); L.poli([(-.24, -.46), (-.44, -.02), (-.34, .14), (-.18, -.10)], AZUL, .03); L.poli([(-.22, -.13), (.12, -.13), (.12, -.05), (-.22, -.05)], ORO, .025)
    L.poli([(.06, -.42), (.24, -.24), (.22, -.12), (.10, -.18)], ROJO, .03); L.elip(.23, -.15, .05, .045, PIEL, .025)
    L.poli([(-.18, -.50), (.06, -.50), (.12, -.42), (-.06, -.36), (-.24, -.42)], BLANCO, .025); cara(L, -.06, -.63, .145)
    L.poli([(-.36, -.72), (.22, -.76), (.10, -.80), (.08, -.92), (-.20, -.92), (-.24, -.79)], VERDE); L.linea([(-.23, -.80), (.09, -.82)], .04, ORO)

def fuente(t):
    for n in ("georgiab.ttf", "pala.ttf", "timesbd.ttf"):
        r = os.path.join("C:/Windows/Fonts", n)
        if os.path.exists(r): return ImageFont.truetype(r, t)
    return ImageFont.load_default()
FN = fuente(27 * S)

def papel(base=PAPEL):
    im = Image.new("RGB", (W * S, H * S), base); r = random.Random(random.random())
    man = Image.new("L", (W // 4, H // 4), 128); px = man.load()
    for y in range(H // 4):
        for x in range(W // 4): px[x, y] = int(128 + r.gauss(0, 34))
    man = man.filter(ImageFilter.GaussianBlur(2.2)).resize(im.size, Image.BICUBIC)
    return im, man

def envejecer(im, man, r):
    # manchas suaves, bordes tostados por los dedos y tinta un poco gastada
    im = ImageChops.multiply(im, Image.merge("RGB", [man.point(lambda v, k=k: max(0, min(255, int(255 - k * abs(v - 128)))))for k in (1.6, 2.2, 3.2)]))
    b = Image.new("L", im.size, 0); ImageDraw.Draw(b).rounded_rectangle([9 * S, 9 * S, (W - 9) * S, (H - 9) * S], 14 * S, fill=255); b = b.filter(ImageFilter.GaussianBlur(9 * S))
    im = Image.composite(im, ImageChops.multiply(im, Image.new("RGB", im.size, (214, 190, 150))), b)
    g = Image.effect_noise(im.size, 38).point(lambda v: 255 if v > 58 else 205); im = ImageChops.multiply(im, Image.merge("RGB", (g, g, g)).filter(ImageFilter.GaussianBlur(S * .5)))
    m = Image.new("L", im.size, 0); ImageDraw.Draw(m).rounded_rectangle([S, S, (W - 1) * S, (H - 1) * S], 13 * S, fill=255)
    im = im.convert("RGBA"); im.putalpha(m)
    return im.resize((W, H), Image.LANCZOS)

def carta(num, k):
    im, man = papel(); d = ImageDraw.Draw(im); f = PALOS[k]
    x0, y0, x1, y1 = 15, 15, W - 15, H - 15; g = 2.4 * S
    # la "pinta": el recuadro se corta 0, 1, 2 o 3 veces según el palo (oro, copa, espada, basto)
    d.rectangle([x0 * S, y0 * S, x1 * S, y1 * S], outline=NEGRO, width=int(g))
    for i in range(k):
        cx = W / 2 + (i - (k - 1) / 2) * 34
        for y in (y0, y1): d.rectangle([(cx - 7) * S, (y - 4) * S, (cx + 7) * S, (y + 4) * S], fill=PAPEL)
    if num == 1: f(Lienzo(d, W / 2, H / 2, 132 if k == 0 else 150 if k == 1 else 215))
    elif num <= 7:
        for x, y in LUGAR[num]: f(Lienzo(d, W / 2 + x * 80, H / 2 + y * 126, TAM[num] * (EXTRA[k] if num != 3 else 1 + (EXTRA[k] - 1) * .3)))
    else:
        {10: sota, 11: caballo, 12: rey}[num](Lienzo(d, W / 2 - 9, H / 2 + 14, 112))
        f(Lienzo(d, W - 39, 54, 44 * EXTRA[k]))
    n = Image.new("L", (44 * S, 34 * S), 0); ImageDraw.Draw(n).text((0, 0), str(num), font=FN, fill=255); caja = n.getbbox(); n = n.crop(caja)
    for giro in (0, 1):
        q = n.rotate(180) if giro else n; x, y = (22 * S, 23 * S) if not giro else (W * S - 22 * S - q.width, H * S - 23 * S - q.height)
        d.rectangle([x - 3 * S, y - 3 * S, x + q.width + 3 * S, y + q.height + 3 * S], fill=PAPEL); im.paste(NEGRO, (x, y), q)
    return envejecer(im, man, random)

def dorso():
    im, man = papel(); d = ImageDraw.Draw(im); d.rectangle([13 * S, 13 * S, (W - 13) * S, (H - 13) * S], fill=(120, 40, 32))
    p = 17
    for j in range(-1, H // p + 2):
        for i in range(-1, W // p + 2):
            x, y = i * p + (p / 2 if j % 2 else 0), j * p; L = Lienzo(d, x, y, p); L.poli([(0, -.42), (.30, 0), (0, .42), (-.30, 0)], PAPEL, 0); L.elip(0, 0, .09, .09, (120, 40, 32), 0)
    m = Image.new("L", im.size, 0); ImageDraw.Draw(m).rectangle([13 * S, 13 * S, (W - 13) * S, (H - 13) * S], fill=255); base = Image.new("RGB", im.size, PAPEL); im = Image.composite(im, base, m)
    ImageDraw.Draw(im).rectangle([13 * S, 13 * S, (W - 13) * S, (H - 13) * S], outline=NEGRO, width=2 * S)
    return envejecer(im, man, random)

a = Image.new("RGBA", (W * 10, H * 5), (0, 0, 0, 0))
for k in range(4):
    for i, n in enumerate((1, 2, 3, 4, 5, 6, 7, 10, 11, 12)): a.paste(carta(n, k), (i * W, k * H))
a.paste(dorso(), (0, 4 * H))
sal = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Truco", "naipes.png"); a.save(sal); print(a.size, os.path.getsize(sal))
