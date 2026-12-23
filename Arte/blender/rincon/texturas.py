"""Texturas del rincón de muestra (pulpería y patio): paredes, frontón, azotea, vereda, patio, tejas y cuero.
Mezcla materiales CC0 de Poly Haven con manchas, huellas y roturas propias. Relieve sacado de la altura combinada.
Uso (con el Python de Blender, que trae numpy y OpenImageIO):
  python.exe -I texturas.py CARPETA_POLYHAVEN LETRERO.png SALIDA [parte ...]
Medidas en metros, en coordenadas locales de la pulpería (x a la derecha, z hacia el fondo; el frente mira a -z)."""
import sys, os, json
import numpy as np, OpenImageIO as oiio
PH, LETRERO, SAL = sys.argv[1:4]
PARTES = sys.argv[4:] or ["frente", "lateral", "fronton", "azotea", "vereda", "patio", "tejas", "cuero", "mata", "interior"]
F = np.float32

def leer(p, canales=3):
    b = oiio.ImageBuf(p); a = b.get_pixels(oiio.FLOAT)
    if a is None: raise SystemExit("no pude leer " + p)
    return a[..., :canales].astype(F)
def guardar(nombre, a):
    a = np.clip(a, 0, 1).astype(F); b = oiio.ImageBuf(a.copy(order="C")); b.set_write_format(oiio.UINT8)
    if a.shape[2] == 4: b.specmod().attribute("oiio:UnassociatedAlpha", 1)   # si no, aclara los bordes transparentes
    if not b.write(os.path.join(SAL, nombre)): raise SystemExit(b.geterror())
def escalar(a, h, w):
    r = oiio.ImageBufAlgo.resize(oiio.ImageBuf(a.copy(order="C")), roi=oiio.ROI(0, w, 0, h, 0, 1, 0, a.shape[2]))
    return r.get_pixels(oiio.FLOAT).reshape(h, w, -1).astype(F)
def mosaico(nombre, h, w, pph, ppw, metros, dx=0.0, dy=0.0):
    """(color, altura 0..1) del material repetido cada `metros`."""
    th, tw = max(8, round(metros * pph)), max(8, round(metros * ppw)); r = []
    ri = (np.arange(h) + int(dy * pph)) % th; ci = (np.arange(w) + int(dx * ppw)) % tw
    for suf, n in (("diff", 3), ("disp", 1)):
        t = escalar(leer(f"{PH}/{nombre}/{nombre}_{suf}_2k.jpg", n), th, tw); r.append(t[ri][:, ci])
    alt = r[1][..., 0]; lo, hi = np.percentile(alt, [1, 99]); return r[0], np.clip((alt - lo) / (hi - lo + 1e-6), 0, 1)
def ruido(h, w, ch, cw, sem, oct=4, per=0.5):
    """Ruido suave 0..1 con manchas de ch × cw píxeles."""
    g = np.random.default_rng(sem); s = np.zeros((h, w), F); amp = 1.0; tot = 0
    for o in range(oct):
        a, b = max(ch / 2 ** o, 1.01), max(cw / 2 ** o, 1.01); nh, nw = int(h / a) + 3, int(w / b) + 3
        q = g.random((nh, nw), F); y = np.arange(h, dtype=F) / a; x = np.arange(w, dtype=F) / b
        yi, xi = y.astype(int), x.astype(int); fy = y - yi; fx = x - xi; fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
        A = q[yi]; B = q[yi + 1]; f = A * (1 - fy[:, None]) + B * fy[:, None]
        s += amp * (f[:, xi] * (1 - fx) + f[:, xi + 1] * fx); tot += amp; amp *= per
    return s / tot
def paso(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def borroso(a, r):
    r = max(1, int(r))
    for eje in (0, 1):
        for _ in range(2):
            p = [(0, 0)] * a.ndim; p[eje] = (r + 1, r); c = np.cumsum(np.pad(a, p, mode="edge"), axis=eje, dtype=np.float64)
            n = a.shape[eje]; i = np.arange(n); a = ((np.take(c, i + 2 * r + 1, eje) - np.take(c, i, eje)) / (2 * r + 1)).astype(F)
    return a
def mez(a, b, m): m = m[..., None] if a.ndim == 3 and np.ndim(m) == 2 else m; return a * (1 - m) + b * m
def col(*c): return np.array(c, F)
def gris(c): return c @ col(.3, .59, .11)
def desat(c, k): return mez(c, np.repeat(gris(c)[..., None], 3, 2), k)
def relieve(alt, pph, ppw, f=1.0):
    gy, gx = np.gradient(alt); nx = -gx * ppw * f; ny = gy * pph * f; n = 1 / np.sqrt(nx * nx + ny * ny + 1)
    return np.stack([nx * n * .5 + .5, ny * n * .5 + .5, n * .5 + .5], -1)

def pared(nombre, W, H, w, h, sem, pie=True, letras=None, cuanto=0.0, vanos=()):
    """Revoque encalado en tres capas (cal, revoque grueso, ladrillo) con roturas de borde irregular."""
    ph, pw = h / H, w / W
    y = (H - (np.arange(h, dtype=F) + .5) / ph)[:, None]; x = ((np.arange(w, dtype=F) + .5) / pw - W / 2)[None, :]
    lad, hl = mosaico("medieval_red_brick", h, w, ph, pw, 1.9); lad = desat(lad, .18) * col(1.12, 1.02, .94)
    yes, hy = mosaico("worn_plaster_wall", h, w, ph, pw, 2.4, .7)
    grande = ruido(h, w, 1.5 * ph, 1.7 * pw, sem, 6, .56); medio = ruido(h, w, .45 * ph, .5 * pw, sem + 1, 5, .6)
    # dónde se cae: al pie por la humedad, en las esquinas, y manchones sueltos
    peso = grande * .72 + medio * .28 + cuanto
    if pie: peso = peso + .20 * np.exp(-y / .55)
    peso = peso + .10 * np.exp(-(W / 2 - np.abs(x)) / .5)
    for (vx, vy, vw, vh) in vanos:   # en las esquinas de puertas y ventanas también se raja
        d = np.maximum(np.abs(x - vx) - vw / 2, np.abs(y - vy) - vh / 2); peso = peso + .07 * np.exp(-np.abs(d) / .22)
    if letras is not None: peso = peso - .13 * borroso(letras, .10 * ph)   # el cartel se repinta: ahí el revoque aguanta más
    e1 = 1.6 / 100
    sin_cal = paso(.585, .585 + e1, peso); sin_rev = paso(.635, .635 + e1, peso)
    # cal vieja, con manos superpuestas y amarilleada
    m1 = ruido(h, w, .9 * ph, .8 * pw, sem + 2, 5); m2 = ruido(h, w, .12 * ph, .12 * pw, sem + 3, 3)
    cal = mez(np.broadcast_to(col(.80, .765, .69), (h, w, 3)), col(.70, .64, .53), paso(.45, .75, m1)) * (.93 + .12 * m2)[..., None]
    grueso = mez(np.broadcast_to(col(.60, .50, .385), (h, w, 3)), col(.47, .38, .29), m2) * (.88 + .22 * hy)[..., None]
    if letras is not None:
        gast = paso(.72, .54, ruido(h, w, .3 * ph, .35 * pw, sem + 9, 5, .65)) * .82; cal = mez(cal, col(.115, .15, .245), letras * gast)
    c = mez(mez(cal, grueso, sin_cal), lad * .95, sin_rev)
    alt = .004 * hy + .003 * m2 + .005 * (1 - sin_cal) + .020 * (1 - sin_rev) + .010 * hl * sin_rev
    # grietas finas
    g = np.abs(ruido(h, w, 1.1 * ph, .7 * pw, sem + 4, 6, .6) - .5); gr = paso(.0045, .001, g) * paso(.45, .6, m1) * (1 - sin_rev)
    c = c * (1 - .5 * gr)[..., None]; alt = alt - .004 * gr
    # sombra bajo el borde del revoque roto
    bor = np.clip(borroso(1 - sin_rev, .025 * ph) - (1 - sin_rev), 0, 1); c = c * (1 - .55 * bor)[..., None]
    # chorreaduras desde arriba, humedad y barro salpicado al pie
    ch = ruido(h, w, 2.2 * ph, .07 * pw, sem + 5, 3); ch = paso(.56, .8, ch) * np.exp(-(H - y) / (.95 if pie else .8))
    c = mez(c, c * col(.52, .47, .40), ch * .85)
    if pie:
        hum = paso(.95, .15, y + (m1 - .5) * 1.5); c = mez(c, c * col(.62, .60, .47), hum * .75)
        barro = paso(.42, .02, y + (medio - .5) * .55); c = mez(c, col(.30, .235, .165) * (.8 + .4 * m2)[..., None], barro * .72)
    c = mez(c, c * col(.80, .74, .64), paso(.5, .8, ruido(h, w, 2.4 * ph, 3 * pw, sem + 6, 4)) * .55)
    guardar(nombre + "_color.png", c); guardar(nombre + "_relieve.png", relieve(alt, ph, pw)); print(nombre, "roto", float(sin_rev.mean()))

def piso_ladrillo(nombre, W, L, w, h, sem, vereda):
    ph, pw = h / L, w / W
    c, hb = mosaico("short_bricks_floor", h, w, ph, pw, 1.7, .3); c = desat(c, .30) * col(1.05, .98, .90)
    tie, ht = mosaico("dirt_floor", h, w, ph, pw, 2.2); tie = desat(tie, .45) * col(.74, .70, .64)
    g = ruido(h, w, 1.6 * ph, 1.8 * pw, sem, 6, .58); m = ruido(h, w, .3 * ph, .3 * pw, sem + 1, 4)
    y = np.arange(h, dtype=F)[:, None] / ph; x = np.arange(w, dtype=F)[None] / pw   # y=0: arriba de la imagen = +z (fondo)
    borde = np.minimum(np.minimum(x, W - x), np.minimum(y, L - y)) * np.ones((h, w), F)
    c = c * (.78 + .5 * g)[..., None]; alt = .012 * hb
    if vereda:
        tierra = paso(.60, .76, g * .6 + m * .3 + .30 * np.exp(-(L - y) / .45) + .10 * np.exp(-borde / .3) + .14 * (1 - hb))
        c = mez(c, c * 1.18 + .02, paso(.55, .2, np.abs(y / L - .5)) * .5)
    else:
        cal = paso(.60, .64, ruido(h, w, 1.9 * ph, 2.3 * pw, sem + 3, 6, .55)); c = mez(c, col(.56, .52, .455) * (.8 + .35 * m)[..., None], cal * .82); alt = alt * (1 - .75 * cal)
        agua = ruido(h, w, 2.6 * ph, 3.1 * pw, sem + 4, 4); c = mez(c, c * col(.55, .53, .50), paso(.56, .70, agua) * .42)
        musgo = paso(.48, .75, m * .5 + .5 * np.exp(-borde / .55) + .12 * (1 - hb)); c = mez(c, col(.225, .245, .135) * (.7 + .6 * m)[..., None], musgo * .8)
        tierra = paso(.60, .78, g * .55 + m * .25 + .32 * np.exp(-borde / .4)) * .8
    c = mez(c, tie, tierra); alt = mez(alt, .012 + .006 * ht, tierra)
    guardar(nombre + "_color.png", c); guardar(nombre + "_relieve.png", relieve(alt, ph, pw)); print(nombre)

def patio():
    """48 × 40 m delante y alrededor de la pulpería: x -24..24, z 8 (arriba) .. -32 (abajo)."""
    N = 4096; W, L, Z0 = 48., 40., 8.; pw, ph = N / W, N / L; g = np.random.default_rng(1867)
    x = ((np.arange(N, dtype=F) + .5) / pw - W / 2)[None]; z = (Z0 - (np.arange(N, dtype=F) + .5) / ph)[:, None]
    n1 = ruido(N, N, 5 * ph, 5 * pw, 11, 5); n2 = ruido(N, N, .9 * ph, .9 * pw, 12, 5, .6); n3 = ruido(N, N, .12 * ph, .12 * pw, 13, 3)
    def elipse(cx, cz, rx, rz): return 1 - np.sqrt(((x - cx) / rx) ** 2 + ((z - cz) / rz) ** 2)
    def seg(ax, az, bx, bz):
        dx, dz = bx - ax, bz - az; t = np.clip(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz), 0, 1); return np.hypot(x - ax - t * dx, z - az - t * dz)
    def rastro(xx): return -13.2 + 1.5 * np.sin(xx * .13 + .4) - .0016 * xx * xx
    # cuánto está pelado el suelo
    p = np.maximum(elipse(0, -10.5, 16.5, 7.5) * 1.5, elipse(-4, -18, 7.5, 5) * 1.35)
    p = np.maximum(p, elipse(14, -19.5, 5.5, 5.5) * 1.3)
    dv = np.maximum(np.abs(x) - 11.4, np.maximum(z - 4.8, -4.8 - z)); p = np.maximum(p, .55 - np.maximum(dv, 0) / 1.9)
    p = np.maximum(p, .62 - seg(9, -9, 22, -10) / 1.5); p = np.maximum(p, .5 - seg(4, -13, 14, -19) / 1.6)
    dr = z - rastro(x); p = np.maximum(p, .52 - np.maximum(np.abs(dr) - 1.0, 0) / 1.4)
    alfa = paso(.10, .36, p + (n1 - .5) * .75 + (n2 - .5) * .62 + (n3 - .5) * .22)
    marco = np.minimum(24 - np.abs(x), np.minimum(8 - z, z + 32)); alfa *= paso(0, 2.5, marco + (n2 - .5) * 1.5)
    tie, ht = mosaico("dirt_floor", N, N, ph, pw, 3.1); bar, hb = mosaico("brown_mud_dry", N, N, ph, pw, 2.7, .4, .9)
    tie = desat(tie, .42) * col(.80, .755, .68); bar = desat(bar, .22) * col(1.05, 1.0, .93)
    m = paso(.42, .60, n1 * .5 + n2 * .5 + (hb - ht) * .16); c = mez(tie, bar, m); alt = .010 * ht * (1 - m) + .022 * hb * m
    c = c * (.80 + .42 * n2)[..., None]
    piso = paso(.45, .95, p); c = mez(c, c * 1.10 + .012, piso * .6); alt = alt * (1 - .45 * piso)   # muy transitado: más liso y claro
    # surcos de las carretas: tres pasadas que se cruzan
    hue = np.zeros((N, N), F); lomo = np.zeros((N, N), F)
    for k in range(3):
        q = dr - (.55 * np.sin(x * .21 + k * 2.1) + (k - 1) * .28); fz = [1, .75, .5][k]
        for s in (-.93, .93):
            d = np.abs(q - s); hue = np.maximum(hue, fz * paso(.15, .06, d + (n3 - .5) * .05)); lomo = np.maximum(lomo, fz * paso(.09, .0, np.abs(d - .21)))
    vivo = .55 + .45 * paso(.3, .55, n2); hue *= vivo; lomo *= vivo * (.5 + n3); alt = alt - .055 * hue + .022 * lomo; c = mez(c, c * col(.64, .60, .55), hue * .8); c = mez(c, c * 1.14, lomo * .6)
    # pisadas: cascos y botas
    marca = np.zeros((N, N), F)
    def sello(cx, cz, ang, tipo, f):
        r = 11 if tipo == "casco" else 17; px, py = int((cx + W / 2) * pw), int((Z0 - cz) * ph)
        if px < 20 or py < 20 or px > N - 20 or py > N - 20: return
        yy, xx = np.mgrid[-r:r + 1, -r:r + 1].astype(F); u = xx / pw; v = -yy / ph; ca, sa = np.cos(ang), np.sin(ang); a = u * ca + v * sa; b = -u * sa + v * ca
        if tipo == "casco":
            d = np.hypot(a / .062, b / .070); s = paso(1.1, .85, d) * (.45 + .55 * paso(.45, .75, d)) * np.where(b < -.035, .35, 1)
        else:
            s = np.maximum(paso(1.1, .8, np.hypot(a / .048, (b - .05) / .085)), paso(1.1, .8, np.hypot(a / .037, (b + .095) / .045)))
        w = marca[py - r:py + r + 1, px - r:px + r + 1]; np.maximum(w, s * f, out=w)
    for _ in range(1500):
        t = g.random()
        if t < .6: cx, cz = g.normal(-4, 3.2), g.normal(-18.6, 1.9)
        else: cx = g.uniform(-23, 23); cz = rastro(cx) + g.normal(0, 1.0)
        sello(cx, cz, g.uniform(0, 6.28), "casco", g.uniform(.4, 1))
    for (ax, az, bx, bz, n) in ((0, -7.8, -4, -16.5, 90), (0, -8, 13, -18, 110), (3, -8.5, 21, -10, 110), (-8, -8, 8, -8.6, 160), (0, -8, -14, -13, 80)):
        an = np.arctan2(bx - ax, bz - az)
        for _ in range(n):
            t = g.random(); inv = np.pi if g.random() < .5 else 0; sello(ax + (bx - ax) * t + g.normal(0, .45), az + (bz - az) * t + g.normal(0, .45), -an + inv + g.normal(0, .25), "bota", g.uniform(.35, .85))
    alt = alt - .017 * marca; c = mez(c, c * col(.70, .66, .61), marca * .62)
    # barro oscuro junto al bebedero y charcos en la huella
    moj = paso(.25, .8, elipse(3.3, -17.6, 3.0, 1.8) + (n2 - .5) * .9); moj = np.maximum(moj, paso(.62, .74, n1) * hue)
    char = paso(.62, .74, moj * .55 + hue * .35 + (n2 - .5) * .7); c = mez(c, c * col(.52, .47, .42), moj * .9); c = mez(c, col(.17, .155, .13), char * .8); alt = mez(alt, np.full_like(alt, -.03), char)
    # paja suelta y bosta cerca del palenque
    for _ in range(5200):
        t = g.random()
        if t < .72: cx, cz = g.normal(-4, 3.6), g.normal(-18.4, 1.8)
        else: cx, cz = g.uniform(-15, 15), g.uniform(-17, -8)
        a = g.uniform(0, 6.28); l = g.uniform(.05, .16); k = np.linspace(-.5, .5, 14); px = ((cx + k * l * np.cos(a) + W / 2) * pw).astype(int); py = ((Z0 - cz - k * l * np.sin(a)) * ph).astype(int)
        if px.min() < 2 or py.min() < 2 or px.max() > N - 3 or py.max() > N - 3: continue
        c[py, px] = c[py, px] * .35 + col(.60, .50, .29) * g.uniform(.75, 1.1) * .65; alt[py, px] += .004
    for _ in range(26):
        cx, cz = g.normal(-4, 2.8), g.normal(-19.2, 1.0); r = 14; px, py = int((cx + W / 2) * pw), int((Z0 - cz) * ph); yy, xx = np.mgrid[-r:r + 1, -r:r + 1]
        s = paso(1.05, .75, np.hypot(xx, yy) / g.uniform(7, 12) + (n3[py - r:py + r + 1, px - r:px + r + 1] - .5) * .9); w = c[py - r:py + r + 1, px - r:px + r + 1]; w[:] = mez(w, col(.17, .125, .07), s * .9); alt[py - r:py + r + 1, px - r:px + r + 1] += .03 * s
    c = mez(c, c * col(.86, .90, .74), paso(.75, .3, alfa) * .6)   # hacia el borde se mezcla con el verde
    c = np.dstack([c, alfa]); guardar("patio_color.png", c); guardar("patio_relieve.png", relieve(alt, ph, pw, .9))
    br = np.zeros((N // 2, N // 2, 4), F); s = .05 + .28 * moj + .55 * char; br[..., 3] = s[::2, ::2]; guardar("patio_brillo.png", br)
    # dónde van las matas: en el borde del pelado y al pie de las paredes
    m4 = alfa[::32, ::32]; L2 = []
    for _ in range(170000):
        cx, cz = g.uniform(-32, 32), g.uniform(-38, 16)
        if abs(cx) < 11.35 and -8.15 < cz < 4.7: continue
        ix, iz = int((cx + 24) * pw / 32), int((8 - cz) * ph / 32); a = m4[iz, ix] if 0 <= ix < 128 and 0 <= iz < 128 else 0.
        dv = max(abs(cx) - 11.3, max(cz - 4.6, -7.9 - cz)); pie = np.exp(-max(dv, 0) / .22) * (1 if cz > -4.5 else .06)
        lejos = np.hypot(cx, cz + 11) ; pr = .036 * (1 - a) ** 2 * (1 + 4 * np.exp(-((a - .3) / .22) ** 2)) + .13 * pie
        pr *= .1 + 1.9 * float(n1[min(N - 1, max(0, int((8 - cz) * ph))), min(N - 1, max(0, int((cx + 24) * pw)))])
        if abs(cx + 4) < 5 and abs(cz + 18) < 1.4: pr *= .2
        if g.random() < pr: L2.append([round(float(cx), 2), round(float(cz), 2), round(float(max(pie, .0)), 2), round(float(a), 2)])
    json.dump({"matas": [{"x": q[0], "z": q[1], "pie": q[2], "a": q[3]} for q in L2]}, open(os.path.join(SAL, "..", "matas.json"), "w")); print("patio, matas:", len(L2))

def tejas():
    """Paleta de 8 × 4 tejas distintas."""
    h = w = 1024; g = np.random.default_rng(5); c = np.zeros((h, w, 3), F); n = ruido(h, w, 60, 60, 1, 5, .6); f = ruido(h, w, 6, 6, 2, 2); v = ruido(h, w, 200, 14, 3, 3)
    tonos = np.array([(.56, .30, .20), (.62, .36, .24), (.48, .27, .19), (.60, .40, .29), (.42, .25, .185), (.52, .34, .25)], F)
    for i in range(4):
        for j in range(8): c[i * 256:(i + 1) * 256, j * 128:(j + 1) * 128] = tonos[g.integers(6)] * g.uniform(.82, 1.12)
    c *= (.62 + .5 * n + .22 * f)[..., None]; c = mez(c, c * .55, paso(.55, .8, v) * .7)
    liq = paso(.60, .66, ruido(h, w, 40, 40, 7, 5, .65)); c = mez(c, col(.50, .49, .37) * (.7 + .5 * f)[..., None], liq * .75); mus = paso(.64, .72, ruido(h, w, 70, 50, 9, 5)); c = mez(c, col(.20, .22, .12), mus * .7)
    guardar("tejas_color.png", c); guardar("tejas_relieve.png", relieve(.004 * n + .002 * f, 1024 / 1.6, 1024 / 1.6)); print("tejas")

def cuero():
    h = w = 1024; a = ruido(h, w, 330, 330, 21, 5, .5); f = ruido(h, w, 40, 5, 22, 3); c = mez(np.broadcast_to(col(.345, .205, .12), (h, w, 3)), col(.70, .635, .52), paso(.53, .555, a)) * (.78 + .4 * f)[..., None]
    guardar("cuero_color.png", c); guardar("cuero_relieve.png", relieve(.003 * f, 512, 512)); print("cuero")

def mata():
    """Hojas de pasto: 8 columnas de color; abajo la base oscura, arriba la punta más clara y seca."""
    h, w = 256, 256; t = np.linspace(1, 0, h, dtype=F)[:, None]; T = [(.235, .305, .115), (.300, .355, .145), (.375, .390, .180), (.450, .420, .215), (.520, .455, .255), (.590, .505, .305), (.500, .400, .240), (.660, .585, .420)]
    c = np.zeros((h, w, 3), F); n = ruido(h, w, 40, 6, 77, 3)
    for i, q in enumerate(T): c[:, i * 32:(i + 1) * 32] = (mez(np.broadcast_to(col(*q), (h, 32, 3)), col(.60, .52, .31), np.broadcast_to(paso(.70, 1.05, t) * .55, (h, 32))) * (.58 + .52 * paso(0, .5, t))[..., None])
    guardar("mata_color.png", c * (.82 + .36 * n)[..., None]); print("mata")

def piso_tablas():
    """Piso de tablas de 21,2 × 8,2 m, gastado de la puerta al mostrador y engrasado del lado del pulpero."""
    W, L, h, w = 21.2, 8.2, 1536, 4096; ph, pw = h / L, w / W
    c, a = mosaico("weathered_brown_planks", h, w, ph, pw, 2.0); c = desat(c, .15) * col(1.15, 1.02, .88)
    x = ((np.arange(w, dtype=F) + .5) / pw - W / 2)[None]; z = (L / 2 - (np.arange(h, dtype=F) + .5) / ph)[:, None]
    g = ruido(h, w, .9 * ph, 1.4 * pw, 201, 5, .6); f = ruido(h, w, .1 * ph, .3 * pw, 202, 3)
    uso = np.maximum(np.exp(-(x / 1.5) ** 2) * paso(.6, -1.2, z), np.exp(-((z + .1) / .6) ** 2) * paso(6.6, 5, np.abs(x))); uso = np.maximum(uso, .8 * np.exp(-((z - 2.4) / .7) ** 2) * paso(8, 6.5, np.abs(x)))
    uso = np.maximum(uso, .7 * np.exp(-((x - 7.3) / 1.9) ** 2 - ((z + 2) / 1.6) ** 2)); uso = uso * (.6 + .7 * g)
    c = mez(c * (.62 + .45 * g)[..., None], desat(c, .2) * 1.22, np.clip(uso, 0, 1) * .8)
    b = np.minimum(W / 2 - np.abs(x), L / 2 - np.abs(z)); c = c * (1 - .5 * np.exp(-b / .28))[..., None]
    c = mez(c, c * col(.42, .36, .30), paso(.66, .82, ruido(h, w, .5 * ph, .55 * pw, 203, 4)) * .45)   # manchas de vino y grasa
    pol = paso(.52, .75, g * .5 + f * .3 + .35 * np.exp(-((z + 4.1) / .9) ** 2 - (x / 1.4) ** 2)); c = mez(c, col(.40, .33, .25) * (.8 + .4 * f)[..., None], pol * .55)
    guardar("piso_tablas_color.png", c); guardar("piso_tablas_relieve.png", relieve(.008 * a * (1 - .5 * np.clip(uso, 0, 1)), ph, pw)); print("piso_tablas")
def pared_interior():
    """Cal ahumada con zócalo pintado a la almagra y el roce de la gente. 10,6 × 3,6 m."""
    W, H, h, w = 10.6, 3.6, 1024, 2048; ph, pw = h / H, w / W; y = (H - (np.arange(h, dtype=F) + .5) / ph)[:, None] * np.ones((1, w), F)
    _, hy = mosaico("worn_plaster_wall", h, w, ph, pw, 2.4); g = ruido(h, w, 1.1 * ph, 1.2 * pw, 301, 5); f = ruido(h, w, .14 * ph, .14 * pw, 302, 4)
    c = mez(np.broadcast_to(col(.78, .72, .61), (h, w, 3)), col(.66, .57, .43), paso(.4, .75, g)) * (.92 + .14 * f)[..., None]
    z = paso(1.06, 1.045, y + (f - .5) * .03); alm = mez(np.broadcast_to(col(.46, .235, .165), (h, w, 3)), col(.56, .35, .26), f) * (.8 + .35 * g)[..., None]
    gas = paso(.56, .64, f * .55 + g * .3 + .13 * np.exp(-((y - .85) / .22) ** 2) + .10 * np.exp(-y / .2)); c = mez(c, mez(alm, col(.62, .54, .42), gas * .85), z)
    c = mez(c, c * col(.30, .26, .22), paso(1.05, 1.07, y) * paso(1.10, 1.085, y) * .6)
    c = mez(c, c * col(.50, .44, .36), paso(2.3, 3.7, y + (g - .5) * 1.1) * .75)   # humo de los faroles
    c = mez(c, c * col(.55, .48, .40), paso(.40, .0, y + (g - .5) * .3) * .7)
    guardar("pared_interior_color.png", c); guardar("pared_interior_relieve.png", relieve(.004 * hy + .002 * f - .0015 * gas * z, ph, pw)); print("pared_interior")
def mercaderia():
    """Paleta de 8 × 4 colores con desgaste, para toda la mercadería (ver CAL en modelos.py)."""
    T = [(.10, .19, .10), (.36, .19, .06), (.13, .085, .05), (.50, .56, .50), (.62, .54, .42), (.40, .25, .14), (.78, .75, .67), (.20, .28, .40), (.46, .13, .10), (.17, .23, .35), (.72, .65, .50), (.60, .43, .20), (.25, .155, .08), (.34, .19, .11), (.56, .46, .29), (.80, .73, .56),
         (.42, .42, .40), (.24, .31, .47), (.55, .43, .29), (.10, .09, .085), (.18, .26, .17), (.56, .33, .30), (.23, .22, .21), (.55, .40, .18), (.68, .60, .47), (.50, .28, .17), (.30, .13, .10), (.64, .52, .30), (.38, .33, .26), (.70, .69, .64), (.44, .20, .12), (.15, .12, .10)]
    h, w = 512, 1024; c = np.zeros((h, w, 3), F)
    for i, t in enumerate(T): c[(i // 8) * 128:(i // 8 + 1) * 128, (i % 8) * 128:(i % 8 + 1) * 128] = t
    f = ruido(h, w, 14, 14, 401, 4, .6); v = ruido(h, w, 3, 24, 402, 2); c = c * (.70 + .38 * f + .20 * v)[..., None]; c = mez(c, col(.40, .34, .26), paso(.60, .78, f) * .35); guardar("mercaderia_color.png", c); print("mercaderia")

os.makedirs(SAL, exist_ok=True)
VEN = [(vx, 1.85, 1.0, 1.6) for vx in (-9, -5.5, 5.5, 9)] + [(0, 1.25, 1.8, 2.5)]
for q in PARTES:
    if q == "frente": pared("pared_frente", 22.06, 3.6, 4096, 1024, 31, vanos=VEN, cuanto=-.022)
    if q == "lateral": pared("pared_lateral", 9.5, 4.33, 2048, 1024, 57, cuanto=.015)
    if q == "fronton": pared("fronton", 22.5, 2.1, 4096, 512, 83, pie=False, letras=escalar(leer(LETRERO, 1), 512, 4096)[..., 0], cuanto=-.01)
    if q == "azotea": piso_ladrillo("azotea", 22.5, 9.5, 4096, 2048, 101, False)
    if q == "vereda": piso_ladrillo("vereda", 23.0, 3.3, 4096, 512, 131, True)
    if q == "patio": patio()
    if q == "tejas": tejas()
    if q == "cuero": cuero()
    if q == "mata": mata()
    if q == "interior": piso_tablas(); pared_interior(); mercaderia()
