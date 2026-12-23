"""Pinta los pelajes criollos sobre el mapa de posiciones que hornea caballo.py.
El pelo se dibuja peinado: cada pelo sigue la dirección del cuerpo (lomo hacia atrás, patas hacia abajo) y sale también como relieve.
Base de pelo corto, corderito y cuero: Poly Haven (CC0).
Uso: python.exe -I pelajes.py caballo_mapas.npz SALIDA CARPETA_POLYHAVEN"""
import sys, os
import numpy as np, OpenImageIO as oiio
Z = np.load(sys.argv[1]); SAL, PH = sys.argv[2:4]; PM = Z["pos"].astype(np.float32); LA = PM.shape[0]; hay = np.abs(PM).sum(-1) > 1e-6; P = PM[hay]; aom = Z["ao"]; e_ = LA // aom.shape[0]; iy, ix = np.nonzero(hay)
def lee(im, fy, fx): h, w = im.shape[:2]; y0, x0 = np.floor(fy).astype(int), np.floor(fx).astype(int); a, b = (fy - y0), (fx - x0); g = lambda q, p: im[q % h, p % w]; return (g(y0, x0) * (1 - b) + g(y0, x0 + 1) * b) * (1 - a) + (g(y0 + 1, x0) * (1 - b) + g(y0 + 1, x0 + 1) * b) * a
ao = lee(aom, (iy + .5) / e_ - .5, (ix + .5) / e_ - .5); x, y, z = P[:, 0], P[:, 1], P[:, 2]; ax = np.abs(x)
def foto(n): i = oiio.ImageInput.open(next(r for r in (f"{PH}/{n}/{n}_diff_2k.jpg", f"{PH}/{n}/{n}_albedo_2k.jpg") if os.path.exists(r))); a = i.read_image("float"); i.close(); m = min(a.shape[:2]) // 2 * 2; return a[:m, :m, :3]
def paso(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def hash3(i, s): i = i.astype(np.int64); h = (i[..., 0] * 73856093) ^ (i[..., 1] * 19349663) ^ (i[..., 2] * 83492791) ^ (s * 2654435761); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535.
def ruido(p, s):
    i = np.floor(p); f = p - i; f = f * f * (3 - 2 * f); r = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): r = r + hash3(i + np.array([a, b, c]), s) * (f[..., 0] if a else 1 - f[..., 0]) * (f[..., 1] if b else 1 - f[..., 1]) * (f[..., 2] if c else 1 - f[..., 2])
    return r
def fbm(e, s, o=4): return sum(ruido(P * e * 2 ** k, s + k) * .5 ** k for k in range(o)) / sum(.5 ** k for k in range(o))
def celdas(e, s):   # rodado del tordillo
    p = P * e; i = np.floor(p); m = np.full(x.shape, 9.)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1): q = i + np.array([a, b, c]); o = np.stack([hash3(q, s), hash3(q, s + 7), hash3(q, s + 13)], -1); m = np.minimum(m, np.linalg.norm(q + o - p, axis=-1))
    return m
n1, n2 = fbm(1.4, 1), fbm(5, 9)
# normal de la superficie y largo de cada texel, sacados del mapa de posiciones
du = np.roll(PM, -1, 1) - np.roll(PM, 1, 1); dv = np.roll(PM, -1, 0) - np.roll(PM, 1, 0); lu = np.linalg.norm(du, axis=-1); lv = np.linalg.norm(dv, axis=-1); bien = hay & (lu > 1e-5) & (lv > 1e-5) & (lu < .06) & (lv < .06); N = np.cross(du, dv)[hay]; N /= np.linalg.norm(N, axis=-1, keepdims=True) + 1e-12
# hacia dónde peina el pelo
def mz(a, b, t): return a + (b - a) * t[:, None]
D = np.stack([np.zeros_like(x), np.full_like(x, .9), -.15 - .75 * paso(3.0, 2.0, z)], 1); D = mz(D, np.array([0, .25, -1.]), 1 - paso(1.6, 2.1, z)); cu = paso(-1.15, -1.55, y) * paso(2.6, 2.95, z); D = mz(D, np.array([0, .75, -.75]), cu); D = mz(D, np.array([0, -.78, -.62]), paso(-2.42, -2.62, y) * paso(3.4, 3.6, z))
D += np.stack([ruido(P * 2.2, 50) - .5, ruido(P * 2.2, 51) - .5, ruido(P * 2.2, 52) - .5], 1) * .55; D -= N * (D * N).sum(1, keepdims=True); D /= np.linalg.norm(D, axis=1, keepdims=True) + 1e-9
def peinado(cel, largo, s, n=14):   # ruido arrastrado a lo largo del pelo
    t = np.zeros(len(P), np.float32)
    for q in np.linspace(-.5, .5, n): t += hash3(np.floor((P + D * (q * largo)) / cel), s) * (1 - abs(q))
    t = (t - t.mean()) / t.std(); return np.clip(.5 + t * .22, 0, 1)
fino, mechon, manto = peinado(.0095, .075, 30), peinado(.022, .13, 31), peinado(.16, .45, 32)
vel = foto("velour_velvet"); vel = vel.mean(-1); vel = vel / vel.mean(); W = np.abs(N) ** 3; W /= W.sum(1, keepdims=True) + 1e-9; h_ = vel.shape[0]; q_ = P * h_ / 2.6; sie = lee(vel, q_[:, 2], q_[:, 1]) * W[:, 0] + lee(vel, q_[:, 2], q_[:, 0]) * W[:, 1] + lee(vel, q_[:, 1], q_[:, 0]) * W[:, 2]   # pelo corto fotografiado, de tres lados
alt = fino * .55 + mechon * .45 + manto * .15; H_ = np.zeros((LA, LA), np.float32); H_[hay] = alt; gu = (np.roll(H_, -1, 1) - np.roll(H_, 1, 1)) / np.maximum(lu, 1e-5); gv = (np.roll(H_, -1, 0) - np.roll(H_, 1, 0)) / np.maximum(lv, 1e-5); ve = bien & np.roll(hay, 1, 0) & np.roll(hay, -1, 0) & np.roll(hay, 1, 1) & np.roll(hay, -1, 1); F = .0055; R_ = np.stack([np.where(ve, -gu * F, 0), np.where(ve, -gv * F, 0), np.ones_like(gu)], -1); R_ /= np.linalg.norm(R_, axis=-1, keepdims=True)
def graba(ru, C): C = np.clip(C, 0, 1).astype(np.float32); o = oiio.ImageOutput.create(ru); o.open(ru, oiio.ImageSpec(C.shape[1], C.shape[0], 3, "uint8")); o.write_image(np.ascontiguousarray(C)); o.close()
graba(os.path.join(SAL, "caballo_relieve.png"), (R_ * .5 + .5)[::-1])
borde = (mechon - .5) * .05 + (fino - .5) * .04
pata = 1 - paso(1.15, 1.75, z + (n2 - .5) * .35); cana = 1 - paso(.55, .75, z + (n2 - .5) * .15); hoc = paso(-2.80, -3.05, y) * paso(3.3, 3.5, z); vien = (1 - paso(1.95, 2.35, z)) * paso(1.55, 1.8, z); lomo = paso(.10, .03, ax) * paso(2.75, 2.9, z) * paso(-1.1, -.9, y); ent = (1 - paso(.18, .34, ax)) * paso(.95, 1.6, z) * (1 - paso(1.95, 2.25, z))
frente = paso(.075, .035, ax + (n2 - .5) * .06 + borde * .5) * paso(-2.62, -2.70, y) * paso(-3.16, -3.10, y) * paso(-.02, .06, z - (4.05 + (y + 2.6) * .78))
c = lambda *a: np.array(a, np.float32) / 255; mez = lambda a, b, t: a + (b - a) * t[..., None]
DE = {   # base, zona clara (vientre, entrepierna), puntas (patas y hocico), manchas
    "zaino": (c(92, 50, 28), c(128, 80, 48), c(26, 20, 18)), "alazan": (c(140, 74, 36), c(172, 108, 62), c(122, 66, 36)), "oscuro": (c(38, 31, 28), c(60, 46, 38), c(20, 17, 17)),
    "gateado": (c(166, 124, 72), c(196, 160, 110), c(40, 30, 25)), "tordillo": (c(158, 154, 148), c(196, 192, 184), c(74, 70, 70)), "overo": (c(130, 68, 36), c(160, 98, 58), c(110, 58, 34))}
for nom, (ba, cl, pu) in DE.items():
    C = mez(np.broadcast_to(ba, P.shape), cl, np.clip(vien * .75 + ent * .5, 0, 1)); C = C * (.80 + .40 * n1)[..., None]; C = mez(C, ba * .62, np.clip(paso(2.75, 3.05, z) * .30 * (n1 + .3), 0, 1))
    if nom == "tordillo": m = celdas(4.2, 5); C = mez(C, c(92, 90, 92), paso(.38, .72, m) * .75 * paso(1.6, 2.1, z) * (1 - paso(3.3, 3.8, z))); C = mez(C, pu, pata * .8)
    elif nom not in ("alazan", "overo"): C = mez(C, pu, pata * .96)
    if nom == "gateado": ce = paso(.62, .82, .5 + .5 * np.sin(z * 34 + (n2 - .5) * 9)) * paso(1.15, 1.35, z) * (1 - paso(1.75, 2.05, z)); C = mez(C, pu, ce * .8); C = mez(C, pu, lomo * .9)
    C = mez(C, mez(np.broadcast_to(pu * .8, P.shape), c(120, 88, 78), np.full(x.shape, .25)), hoc * (.75 if nom not in ("alazan", "overo") else .5))
    bl = c(196, 184, 164)
    if nom == "overo": m = fbm(.95, 77, 3); C = mez(C, bl, paso(.505, .525, m + (n2 - .5) * .03 + borde * .5) * (1 - paso(3.75, 4.0, z) * .9)); C = mez(C, bl, cana)
    if nom == "alazan": C = mez(C, bl, np.maximum(frente, cana * (y > 0) * paso(-.02, .02, x)))
    if nom == "zaino": C = mez(C, bl, frente * paso(-2.86, -2.80, y))   # lucero
    if nom == "overo": C = mez(C, bl, frente)
    C = mez(C, c(124, 98, 68), np.clip((1 - paso(.25, 1.1, z)) * .40 * n2 + paso(.55, .80, n1) * .22 + vien * .10, 0, 1))   # tierra
    C = C * (1 + (fino - .5) * .40 + (mechon - .5) * .26 + (manto - .5) * .30)[..., None] * np.clip(sie, .55, 1.4)[..., None] ** .8
    C = mez(C, C * 1.28 + .03, paso(.62, .92, mechon) * .18)   # puntas aclaradas por el sol
    C = C * (.42 + .58 * paso(.05, .85, ao))[..., None]; I = np.empty((LA, LA, 3), np.float32); I[:] = C.mean(0); I[hay] = C; graba(os.path.join(SAL, f"caballo_{nom}_color.png"), I[::-1]); print(nom)

# ---------- crin, matra, cojinillo y suela ----------
def guarda(n, C): ru = os.path.join(SAL, n); C = np.clip(C, 0, 1).astype(np.float32); o = oiio.ImageOutput.create(ru); o.open(ru, oiio.ImageSpec(C.shape[1], C.shape[0], 3, "uint8")); o.write_image(np.ascontiguousarray(C)); o.close(); print(n)
g = np.random.default_rng(1867)
def tela(h, w, eh, ew, s): a = g.random((h // eh + 2, w // ew + 2)); Y, X = np.mgrid[0:h, 0:w]; y, x_ = Y / eh, X / ew; i, j = y.astype(int), x_.astype(int); f, q = y - i, x_ - j; f, q = f * f * (3 - 2 * f), q * q * (3 - 2 * q); return (a[i, j] * (1 - q) + a[i, j + 1] * q) * (1 - f) + (a[i + 1, j] * (1 - q) + a[i + 1, j + 1] * q) * f
k = .62 + .5 * (tela(256, 256, 64, 3, 0) * .6 + tela(256, 256, 40, 9, 0) * .4); k *= np.linspace(1.12, .66, 256)[:, None]; guarda("crin_color.png", np.repeat(k[..., None], 3, 2) * .95)
# matra: tejido pampa, franjas con escalonado y flecos oscuros. u = a lo largo del caballo, v = de un costado al otro
H, W = 1024, 512; Y, X = np.mgrid[0:H, 0:W]; C = np.broadcast_to(c(112, 28, 24), (H, W, 3)).copy(); b = np.minimum(X, W - 1 - X); esc = np.abs(((Y // 10) % 12) - 6) * 6
for lo, hi, col in ((0, 14, c(34, 26, 24)), (22, 30, c(206, 190, 158)), (108, 116, c(206, 190, 158)), (122, 132, c(34, 26, 24))): C[(b >= lo) & (b < hi)] = col
C[(b >= 36) & (b < 102) & (np.abs(b - 69) < 33 - esc)] = c(206, 190, 158); C[(b >= 36) & (b < 102) & (np.abs(b - 69) < 21 - esc)] = c(34, 26, 24)
C *= (.72 + .30 * ((X // 2 + Y // 3) % 2) * .5 + .30 * tela(H, W, 5, 40, 0) + .12 * tela(H, W, 120, 90, 0))[..., None]; guarda("matra_color.png", C)
t = foto("curly_teddy_natural")[::2, ::2]; t = t / t.mean((0, 1)); m = len(t); k = tela(m, m, 120, 80, 0); guarda("cojinillo_color.png", c(182, 164, 132) * t ** 1.5 * (.7 + .5 * k)[..., None])
k = tela(256, 256, 40, 40, 0) * .5 + tela(256, 256, 7, 7, 0) * .3 + tela(256, 256, 2, 2, 0) * .2; t = foto("brown_leather")[::2, ::2]; t = t / t.mean((0, 1)); guarda("suela_color.png", c(112, 66, 36) * t ** 1.4)
