"""Modelos del rincón de muestra (pulpería). Escribe un .obj por pieza, en metros y en coordenadas locales de la pulpería
en Unity (x a la derecha, y arriba, z hacia el fondo; el frente mira a -z). Uso: python.exe -I modelos.py SALIDA"""
import sys, os, math
import numpy as np
SAL = sys.argv[1]; os.makedirs(SAL, exist_ok=True); G = np.random.default_rng(1867)
W, L, H, T = 22., 9., 3.6, .4
V = lambda *a: np.array(a, float)

class Malla:
    def __init__(s): s.t = {}
    def tri(s, m, p, uv, n=None):
        p = [np.asarray(q, float) for q in p]
        if n is None:
            k = np.cross(p[1] - p[0], p[2] - p[0]); l = np.linalg.norm(k)
            if l < 1e-10: return
            n = [k / l] * 3
        s.t.setdefault(m, []).append((p, uv, n))
    def quad(s, m, a, b, c, d, ua=(0, 0), ub=(0, 1), uc=(1, 1), ud=(1, 0), n=None):
        """Horario visto desde afuera (convención de Unity)."""
        n = n or [None] * 4
        s.tri(m, (a, b, c), (ua, ub, uc), None if n[0] is None else (n[0], n[1], n[2])); s.tri(m, (a, c, d), (ua, uc, ud), None if n[0] is None else (n[0], n[2], n[3]))
    def caja(s, m, c, t, R=np.eye(3), e=1.5, saltar=""):
        c = np.asarray(c, float); h = np.asarray(t, float) / 2
        for nom, w, u, v in (("+x", 0, V(0, 0, 1), V(0, 1, 0)), ("-x", 0, V(0, 0, -1), V(0, 1, 0)), ("+y", 1, V(1, 0, 0), V(0, 0, 1)), ("-y", 1, V(1, 0, 0), V(0, 0, -1)), ("+z", 2, V(-1, 0, 0), V(0, 1, 0)), ("-z", 2, V(1, 0, 0), V(0, 1, 0))):
            if nom in saltar.split(): continue
            n = V(0, 0, 0); n[w] = 1 if nom[0] == "+" else -1; du, dv = abs(u) @ h, abs(v) @ h; o = n * h[w]
            q = [c + R @ (o + u * a * du + v * b * dv) for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))]; off = (c[0] * .37 + c[2] * .53 + c[1] * .29) / e
            s.quad(m, *q, *[(off + a * du / e, off + b * dv / e) for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))])
    def cil(s, m, a, b, ra, rb=None, seg=10, e=1., tapas=None, chueco=0.):
        a, b = np.asarray(a, float), np.asarray(b, float); rb = ra if rb is None else rb; d = b - a; l = np.linalg.norm(d); d /= l
        u = np.cross(d, V(0, 1, 0) if abs(d[1]) < .9 else V(1, 0, 0)); u /= np.linalg.norm(u); w = np.cross(d, u); k = 1 + G.uniform(-chueco, chueco, seg); off = G.random()
        P = [[(p + (u * math.cos(t) + w * math.sin(t)) * r * k[i % seg], u * math.cos(t) + w * math.sin(t)) for i in range(seg + 1) for t in [i / seg * math.tau]] for p, r in ((a, ra), (b, rb))]
        for i in range(seg):
            q = [P[0][i], P[0][i + 1], P[1][i + 1], P[1][i]]; per = math.tau * max(ra, rb) / e; f = [(off + i / seg * per, 0), (off + (i + 1) / seg * per, 0), (off + (i + 1) / seg * per, l / e), (off + i / seg * per, l / e)]
            s._fuera(m, [x[0] for x in q], f, [x[1] for x in q])
        for p, r, n, F in ((a, ra, -d, P[0]), (b, rb, d, P[1])):
            for i in range(seg):
                x = [p, F[i][0], F[i + 1][0]]; f = [(.5 + (z - p) @ u * .5 / .15 * .15, .5 + (z - p) @ w * .5) for z in x]; s._fuera(tapas or m, x, f, [n] * 3)
    def _fuera(s, m, q, f, n):
        k = np.cross(q[1] - q[0], q[2] - q[0])
        if k @ (n[0] + n[1] + n[2]) < 0: q, f, n = q[::-1], f[::-1], n[::-1]
        for i in range(1, len(q) - 1): s.tri(m, (q[0], q[i], q[i + 1]), (f[0], f[i], f[i + 1]), (n[0], n[i], n[i + 1]))
    def malla(s, m, P, uv, cerrar=False, afuera=None):
        """Rejilla de puntos con normales suaves, hacia afuera de su eje (afuera=None) o hacia el lado indicado."""
        P = np.asarray(P, float); du = np.gradient(P, axis=1); dv = np.gradient(P, axis=0)
        if cerrar: du[:, 0] = du[:, -1] = P[:, 1] - P[:, -2]
        N = np.cross(dv, du); D = P - P.mean(axis=1, keepdims=True) if afuera is None else np.asarray(afuera, float); N = N * (1 if (N * D).sum() > 0 else -1); N /= np.linalg.norm(N, axis=-1, keepdims=True) + 1e-9
        for j in range(P.shape[0] - 1):
            for i in range(P.shape[1] - 1):
                k = [(j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1)]; s._fuera(m, [P[a] for a in k], [uv(*a) for a in k], [N[a] for a in k])
    def guardar(s, nom):
        iv, it, ino = {}, {}, {}; cab, cue = [], []
        def idx(d, pre, v):
            k = pre + " " + " ".join(f"{q:.4f}" for q in v)
            if k not in d: d[k] = len(d) + 1; cab.append(k)
            return d[k]
        tot = 0
        for m, l in s.t.items():
            cue.append("usemtl " + m); tot += len(l)
            for p, uv, n in l: cue.append("f " + " ".join(f"{idx(iv, 'v', (-q[0], q[1], q[2]))}/{idx(it, 'vt', u)}/{idx(ino, 'vn', (-k[0], k[1], k[2]))}" for q, u, k in list(zip(p, uv, n))[::-1]))
        open(os.path.join(SAL, nom + ".obj"), "w").write(f"mtllib rincon.mtl\no {nom}\n" + "\n".join(cab) + "\n" + "\n".join(cue) + "\n"); print(nom, tot, "triángulos")
def rot(x=0, y=0, z=0):
    x, y, z = map(math.radians, (x, y, z)); c, s = math.cos, math.sin
    return np.array([[c(y), 0, s(y)], [0, 1, 0], [-s(y), 0, c(y)]]) @ np.array([[1, 0, 0], [0, c(x), -s(x)], [0, s(x), c(x)]]) @ np.array([[c(z), -s(z), 0], [s(z), c(z), 0], [0, 0, 1]])

def piel_x(M, mat, z, x0, x1, y0, y1, X, Y, frente=True):
    """Paño en un plano z constante; X e Y dan el rango de la textura."""
    f = lambda x, y: ((x - X[0]) / (X[1] - X[0]), (y - Y[0]) / (Y[1] - Y[0])); q = [(x0, y0), (x0, y1), (x1, y1), (x1, y0)]
    if not frente: q = q[::-1]
    M.quad(mat, *[V(x, y, z) for x, y in q], *[f(x, y) for x, y in q])

# ---------- paredes: un paño por delante del revoque viejo (3 cm), con el hueco de la puerta ----------
m = Malla(); z = -(T / 2 + .03); X, Y = (-11.03, 11.03), (0, 3.6)
for a in ((-11.03, -.97, 0, 3.6), (.97, 11.03, 0, 3.6), (-.97, .97, 2.6, 3.6)): piel_x(m, "pared_frente", z, *a, X, Y)
m.guardar("piel_frente")
m = Malla(); piel_x(m, "pared_frente", T / 2 + .03, -11.03, 11.03, 0, 3.6, X, Y, False); m.guardar("piel_fondo")
for nom, sx in (("piel_izq", -1), ("piel_der", 1)):
    m = Malla(); x = sx * (T / 2 + .03); q = [(-4.53, 0), (-4.53, 3.6), (4.53, 3.6), (4.53, 0)]
    if sx < 0: q = q[::-1]
    m.quad("pared_lateral", *[V(x, y, w) for w, y in q], *[((w + 4.75) / 9.5, y / 4.33) for w, y in q]); m.guardar(nom)

# ---------- techo: azotea de ladrillo, pretiles, frontón con cornisa y pilastras, gárgolas y chimenea ----------
m = Malla(); R = "revoque"; ya = H + .25
m.quad("azotea", V(-11.25, ya, -4.75), V(-11.25, ya, 4.75), V(11.25, ya, 4.75), V(11.25, ya, -4.75))
m.caja(R, (0, H + .1, 0), (W + .5, .298, L + .5), saltar="+y")
m.caja(R, (0, H + .5, 4.62), (W + .52, .62, .28)); m.caja("ladrillo", (0, H + .84, 4.62), (W + .6, .07, .36))
for sx in (-1, 1): m.caja(R, (sx * 11.12, H + .5, 0), (.28, .62, L + .5)); m.caja("ladrillo", (sx * 11.12, H + .84, .1), (.36, .07, L + .4))
for sx in (-1, 1):   # el costado sigue la textura de la pared
    q = [(-4.75, 3.58), (-4.75, 4.40), (4.75, 4.40), (4.75, 3.58)]; x = sx * 11.27
    if sx < 0: q = q[::-1]
    m.quad("pared_lateral", *[V(x, y, w) for w, y in q], *[((w + 4.75) / 9.5, min(1, y / 4.33)) for w, y in q])
m.caja(R, (0, H + 1.1, -4.6), (W + .5, 2.1, .34), saltar="-z"); piel_x(m, "fronton", -4.775, -11.25, 11.25, H + .05, H + 2.15, (-11.25, 11.25), (H + .05, H + 2.15))
for k, (a, b, c) in enumerate(((.02, .50, .09), (.10, .64, .07), (.17, .80, .08))): m.caja(R, (0, H + a, -4.6), (W + .5 + b - .34, c, b))
for a, b, c in ((2.10, .46, .07), (2.17, .60, .07), (2.245, .76, .09)): m.caja(R, (0, H + a, -4.6), (W + .5 + b - .34, c, b))
m.caja("ladrillo", (0, H + 2.32, -4.6), (W + .7, .06, .5))
for x in (-10.95, -7.0, 7.0, 10.95):
    m.caja(R, (x, H + 1.12, -4.80), (.55, 1.9, .10)); m.caja(R, (x, H + 1.98, -4.82), (.68, .12, .16)); m.caja(R, (x, H + .34, -4.82), (.66, .20, .15))
    m.caja(R, (x, H + 2.42, -4.6), (.62, .22, .5)); m.caja(R, (x, H + 2.56, -4.6), (.72, .06, .6))
    pr = [(.02, .10), (.07, .08), (.12, .05), (.20, .09), (.34, .17), (.44, .19), (.52, .15), (.56, .10), (.60, .13), (.63, .13)]   # jarrón de remate
    P = [[(x + r * math.cos(t), H + 2.57 + h, -4.6 + r * math.sin(t)) for t in np.linspace(0, math.tau, 13)] for h, r in pr] + [[(x, H + 2.57 + .60, -4.6)] * 13]; m.malla(R, P, lambda j, i: (i / 12, j / 6), True)
for x in np.arange(-10.6, 10.7, .42): m.caja(R, (x, H + 2.03, -4.80), (.16, .12, .09))   # dentículos
for x in (-9.2, -4, 1.5, 6.5): m.cil("barro_cocido", (x, H + .33, 4.55), (x, H + .27, 5.12), .075, .07, 10)
for sx in (-1, 1):
    for zz in (-2.2, 2.4): m.cil("barro_cocido", (sx * 11.0, H + .33, zz), (sx * 11.62, H + .27, zz), .075, .07, 10)
cx, cz = 7.6, 2.9
m.caja("ladrillo", (cx, H + .85, cz), (.95, 1.25, .8)); m.caja(R, (cx, H + .37, cz), (1.08, .26, .93)); m.caja("ladrillo", (cx, H + 1.50, cz), (1.12, .08, .97)); m.caja("ladrillo", (cx, H + 1.58, cz), (1.02, .08, .87)); m.caja("hollin", (cx, H + 1.63, cz), (.62, .03, .5))
for dx in (-.42, .42): m.caja("ladrillo", (cx + dx, H + 1.74, cz), (.12, .24, .8))
m.caja("ladrillo", (cx, H + 1.90, cz), (1.1, .07, .92))
m.caja(R, (-7.8, H + .40, 1.8), (1.5, .30, 1.2)); m.caja("madera", (-7.8, H + .60, 1.8), (1.36, .07, 1.06), rot(0, 0, 0)); [m.caja("madera", (-7.8 + d, H + .65, 1.8), (.1, .04, 1.06)) for d in (-.45, .45)]   # tapa de la escalera
m.cil("hierro", (0, H + .3, -4.8), (0, H + .3, -5.35), .02, .02, 6)
m.guardar("techo")

# ---------- alero: tejas coloniales de media caña, una por una ----------
m = Malla(); paso, fil = .235, 8; zi, zf = -4.42, -7.36; yi = 3.4 + .05 - (-zi - 5.85) * math.tan(.134); yf = 3.4 + .05 - (-zf - 5.85) * math.tan(.134); nc = int(22.8 / paso)
for i in range(nc):
    x0 = -11.4 + (i + .5) * 22.8 / nc
    for tapa in (0, 1):
        for f in range(fil):
            a0, a1 = f / fil, min((f + 1.18) / fil, 1.012); z0, z1 = zi + (zf - zi) * a0, zi + (zf - zi) * a1; y0, y1 = yi + (yf - yi) * a0, yi + (yf - yi) * a1
            j = G.uniform(-.010, .010, 3); g = G.uniform(-.018, .018); cu, cv = G.integers(8), G.integers(4); xc = x0 + (paso / 2 if not tapa else 0) + j[0]; r0, r1 = (.074, .092) if tapa else (.088, .076); alz = .012
            if tapa and G.random() < .012: continue
            ang = np.linspace(math.radians(8), math.radians(172), 7); P = []
            for q, (zz, yy, r) in enumerate(((z0, y0, r0), (z1 + j[1], y1 + alz + j[2] * .4, r1))):
                P.append([(xc + g * q - r * math.cos(t), yy + (.030 + r * math.sin(t) * .88 if tapa else .055 - r * math.sin(t) * .55), zz) for t in ang])
            m.malla("tejas", P, lambda b, c, cu=cu, cv=cv: ((cu + .08 + .84 * c / 6) / 8, (cv + .05 + .9 * (1 - b)) / 4), afuera=(0, 1, 0))
            if tapa:   # el canto de adelante, con su espesor
                A, B = P[1], [(p[0] * .86 + xc * .14 + g * .14, p[1] - .017, p[2] + .002) for p in P[1]]
                for c in range(6): m._fuera("tejas", [V(*A[c]), V(*A[c + 1]), V(*B[c + 1]), V(*B[c])], [((cu + .1 + .1 * c) / 8, (cv + .06) / 4)] * 4, [V(0, 0, -1)] * 4)
m.caja("madera", (0, yf - .06, zf + .03), (22.86, .10, .035), rot(-7.7))
m.guardar("tejas")
m = Malla(); m.quad("vereda", V(-11.5, .052, -7.76), V(-11.5, .052, -4.5), V(11.5, .052, -4.5), V(11.5, .052, -7.76)); m.caja("ladrillo", (0, -.02, -7.80), (23, .15, .10)); [m.caja("ladrillo", (s * 11.54, -.02, -6.15), (.10, .15, 3.35)) for s in (-1, 1)]; m.guardar("vereda")
m = Malla(); T0 = .02   # apenas sobre el terreno, que es plano en toda la posta
m.quad("patio", V(-24, T0, -32), V(-24, T0, 8), V(24, T0, 8), V(24, T0, -32)); m.guardar("patio")

# ---------- cosas sueltas (origen en el piso) ----------
m = Malla()   # leña apilada
y = .07; fila = 0
while fila < 7:
    n = 15 - fila * (fila > 3) ; xx = -1.35 + (.09 if fila % 2 else 0) + .09 * max(0, fila - 3)
    for i in range(n):
        r = G.uniform(.062, .095); lz = G.uniform(.38, .5); a = G.uniform(-.03, .03, 2); m.cil("corteza", (xx + i * .185, y + a[0], -lz), (xx + i * .185 + a[1], y, lz), r, r * G.uniform(.85, 1.1), 8, .8, "madera_corte", .13)
    y += .155; fila += 1
for sx in (-1.52, 1.5): m.cil("madera", (sx, -.05, -.2), (sx * 1.02, 1.35, -.2), .045, .035, 7); m.cil("madera", (sx, -.05, .25), (sx * 1.02, 1.3, .25), .045, .035, 7)
m.guardar("lena")
def varal(m, x0, x1, alto):
    for x in (x0, x1): m.cil("madera", (x, -.1, 0), (x + .04, alto + .15, .02), .055, .04, 7, chueco=.1); m.cil("madera", (x, -.1, .5), (x + .02, alto * .75, 0), .035, .03, 6)
m = Malla(); varal(m, -1.7, 1.7, 1.95); ns = 24; soga = [V(-1.7 + 3.4 * i / ns, 1.95 - .13 * math.sin(math.pi * i / ns), 0) for i in range(ns + 1)]
for a, b in zip(soga, soga[1:]): m.cil("soga", a, b, .010, .010, 5)
for i in range(2, 23):   # tiras de charque
    if i in (9, 16): continue
    p = soga[i]; an, la = G.uniform(.09, .15), G.uniform(.45, .85); f = G.uniform(0, 6)
    P = [[(p[0] + an * (u - .5) * (1 - .25 * v) + .012 * math.sin(f + v * 5), p[1] + .008 - la * v, .016 * math.sin(f + 4 * v + 3 * u)) for u in np.linspace(0, 1, 4)] for v in np.linspace(0, 1, 7)]
    m.malla("charque", P, lambda j, i: (i / 3 * .3, j / 6), afuera=(0, 0, -1)); Q = [[(q[0], q[1], q[2] + .014) for q in r] for r in P]; m.malla("charque", Q, lambda j, i: (i / 3 * .3, j / 6), afuera=(0, 0, 1))
m.guardar("charque")
m = Malla()   # cuero vacuno estaqueado en el suelo
t = np.linspace(0, math.tau, 65)[:-1]; pat = lambda a: 1 + .30 * sum(math.exp(-((math.remainder(a - q, math.tau)) / .17) ** 2) for q in (.62, 2.52, 3.86, 5.56)) + .22 * math.exp(-(math.remainder(a - math.pi / 2, math.tau) / .22) ** 2) + .05 * math.sin(a * 7)
K = [[(.72 * r * pat(a) * math.cos(a), .055 + .07 * r ** 2 + .012 * math.sin(a * 9) * r, .95 * r * pat(a) * math.sin(a)) for a in np.append(t, t[0])] for r in (0.02, .35, .65, .85, 1)]
m.malla("cuero", K, lambda j, i: (K[j][i][0] / 2.4 + .5, K[j][i][2] / 2.8 + .5), True, (0, 1, 0))
for q in (.62, 2.52, 3.86, 5.56, math.pi / 2, 0, math.pi, 4.71):
    p = V(.72 * pat(q) * math.cos(q), .11, .95 * pat(q) * math.sin(q)); o = p * 1.16; m.cil("madera", (o[0], -.08, o[2]), (o[0] * 1.03, .24, o[2] * 1.03), .022, .016, 6); m.cil("soga", p, (o[0] * 1.02, .17, o[2] * 1.02), .007, .007, 4)
m.guardar("cuero")
m = Malla()   # bebedero de tablones con agua
for dz in (-.36, .36): m.caja("madera", (0, .30, dz), (2.7, .46, .06), rot(-6 if dz < 0 else 6))
for dx in (-1.32, 1.32): m.caja("madera", (dx, .30, 0), (.06, .44, .68))
m.caja("madera", (0, .10, 0), (2.6, .05, .62)); m.quad("agua", V(-1.29, .42, -.36), V(-1.29, .42, .36), V(1.29, .42, .36), V(1.29, .42, -.36))
for dx in (-.95, .95): m.caja("madera", (dx, .04, 0), (.12, .12, .95)); m.caja("madera", (dx, .30, -.43), (.10, .56, .06), rot(-6)); m.caja("madera", (dx, .30, .43), (.10, .56, .06), rot(6))
m.guardar("bebedero")
m = Malla(); R0, n = .82, 14   # rueda de carreta, en el plano xy, apoyada en y=0
for i in range(56):
    a, b = i / 56 * math.tau, (i + 1) / 56 * math.tau
    for (r0, r1, zz, mat) in ((R0 - .13, R0 - .015, .055, "madera"), (R0 - .015, R0, .058, "hierro")):
        q = lambda r, t, z: V(r * math.cos(t), R0 + r * math.sin(t), z); c = V(math.cos((a + b) / 2), math.sin((a + b) / 2), 0)
        for pts, nn in (([q(r1, a, -zz), q(r1, b, -zz), q(r1, b, zz), q(r1, a, zz)], c), ([q(r0, a, -zz), q(r0, b, -zz), q(r0, b, zz), q(r0, a, zz)], -c), ([q(r0, a, -zz), q(r0, b, -zz), q(r1, b, -zz), q(r1, a, -zz)], V(0, 0, -1)), ([q(r0, a, zz), q(r0, b, zz), q(r1, b, zz), q(r1, a, zz)], V(0, 0, 1))): m._fuera(mat, pts, [(a, 0), (b, 0), (b, .1), (a, .1)], [nn] * 4)
for i in range(n): a = i / n * math.tau; m.cil("madera", (.12 * math.cos(a), R0 + .12 * math.sin(a), 0), ((R0 - .1) * math.cos(a), R0 + (R0 - .1) * math.sin(a), 0), .034, .026, 6)
m.cil("madera", (0, R0, -.19), (0, R0, .19), .15, .15, 14); [m.cil("hierro", (0, R0, z - .02), (0, R0, z + .02), .156, .156, 14) for z in (-.15, .15)]; m.cil("hierro", (0, R0, -.23), (0, R0, .23), .05, .05, 10); m.guardar("rueda")
for k in range(2):   # bolsas de arpillera cosidas, llenas: la 1 parada, la 2 acostada
    m = Malla(); G = np.random.default_rng(40 + k); fa = G.uniform(0, 6, 6); E = np.sin(np.linspace(-1, 1, 21) * math.pi / 2)
    for lado in (1, -1):
        P = []
        for b in E:
            fila_ = []
            for a in E:
                g = ((1 - a ** 4) * (1 - b ** 4)) ** .5; pl = g * (.010 * math.sin(9 * a + 5 * b + fa[0]) + .007 * math.sin(17 * b - 6 * a + fa[1]) + .006 * math.sin(23 * a * b + fa[2])); u = 1 - .07 * (1 - a * a) * (abs(b) ** 6); w = 1 - .07 * (1 - b * b) * (abs(a) ** 6)
                if k == 0: v = (b + 1) / 2; fila_.append((a * .27 * w * (1.1 - .16 * v) + .03 * v * v, max(0, .86 * v * u - .07) + .01 * math.sin(4 * a + fa[3]) * v, lado * ((.205 - .07 * v) * g + pl) - .02 * v))
                else: fila_.append((a * .41 * w, max(0, .125 + lado * (.14 * g + pl) + .02 * math.sin(3 * a + fa[4]) * g), b * .26 * u))
            P.append(fila_)
        m.malla("arpillera", P, lambda j, i: (i / 20 * .7, j / 20 * .9), afuera=(0, 0, lado) if k == 0 else (0, lado, 0))
    m.guardar(f"bolsa_{k + 1}")
m = Malla()   # escalera de mano, apoyada en la pared del costado: de (0,0,0) a (1,1; 4,5)
for dz in (-.24, .24): m.cil("madera", (0, 0, dz), (1.05, 4.75, dz * .85), .04, .034, 8, chueco=.06)
for i in range(1, 14): q = i / 14; m.cil("madera", (1.05 * q, 4.75 * q, -.30), (1.05 * q, 4.75 * q, .30), .022, .022, 6, chueco=.1)
m.guardar("escalera")
# ---------- matas de hojas finas (la textura tiene 8 columnas de color, del verde al seco) ----------
def mata(nom, hojas, radio, alto, ancho, caida, columnas, sem, espigas=0):
    m = Malla(); g = np.random.default_rng(sem)
    for k in range(hojas + espigas):
        esp = k >= hojas; a = g.uniform(0, math.tau); r = radio * math.sqrt(g.random()) * (.5 if esp else 1); h = g.uniform(*alto) * (1.35 if esp else 1); w = ancho * g.uniform(.7, 1.2) * (.45 if esp else 1)
        d = V(math.cos(a), 0, math.sin(a)); fu = a + g.uniform(-.9, .9); f = V(math.cos(fu), 0, math.sin(fu)); lado = V(-f[2], 0, f[0]); cur = caida * g.uniform(.4, 1.5) * h * (.5 if esp else 1); u = (g.choice(columnas) + .5) / 8 if not esp else 7.5 / 8
        pts = []
        for t in (0, .35, .7, 1.0): c = d * r + f * cur * t * t + V(0, h * (t - .22 * caida * t * t), 0); pts.append((c, w * ((1 - t ** 2.2) if not esp else (1 if t < .65 else 3.2 * (1.12 - t) / .4)), t))
        for (c0, w0, t0), (c1, w1, t1) in zip(pts, pts[1:]):
            n0 = V(0, 1, 0) * .8 + d * .45; n0 /= np.linalg.norm(n0); q = [c0 - lado * w0, c1 - lado * w1, c1 + lado * w1, c0 + lado * w0]
            for i in ((0, 1, 2), (0, 2, 3)): m.tri("mata", [q[j] for j in i], [(u, (t0, t1, t1, t0)[j] * .96 + .02) for j in i], [n0] * 3)
    m.guardar(nom)
mata("mata_corta", 46, .17, (.10, .24), .0065, .55, [0, 0, 1, 1, 2, 3], 1)
mata("mata_media", 54, .20, (.22, .46), .0070, .60, [0, 1, 1, 2, 3, 4], 2, 4)
mata("mata_seca", 56, .20, (.28, .58), .0065, .70, [2, 3, 4, 4, 5, 6], 3, 8)
mata("mata_alta", 64, .22, (.45, .95), .0075, .62, [1, 2, 3, 4, 5], 4, 12)
# ---------- interior: paredes por dentro, con el corte de ladrillo arriba para cuando no está el techo ----------
def por_dentro(nom, largo, huecos, eje, s):
    """Paño del lado de adentro de una pared; eje 'z' (frente y fondo) o 'x' (costados); s = hacia dónde mira."""
    m = Malla(); d = s * (T / 2 + .006); P = (lambda u, y, q=d: V(u, y, q)) if eje == "z" else (lambda u, y, q=d: V(q, y, u)); n = V(0, 0, s) if eje == "z" else V(s, 0, 0)
    for a, b, y0, y1 in huecos: m._fuera("pared_interior", [P(a, y0), P(a, y1), P(b, y1), P(b, y0)], [((u + 5.3) / 10.6, y / 3.6) for u, y in ((a, y0), (a, y1), (b, y1), (b, y0))], [n] * 4)
    q = T / 2 + .03; m._fuera("ladrillo", [P(-largo / 2, 3.603, -q), P(-largo / 2, 3.603, q), P(largo / 2, 3.603, q), P(largo / 2, 3.603, -q)], [(-largo / 3.8, 0), (-largo / 3.8, .24), (largo / 3.8, .24), (largo / 3.8, 0)], [V(0, 1, 0)] * 4); return m, d
m, d = por_dentro("frente", 22.06, ((-10.6, -.97, 0, 3.6), (.97, 10.6, 0, 3.6), (-.97, .97, 2.6, 3.6)), "z", 1)
for vx in (-9, -5.5, 5.5, 9):   # ventanas cerradas por dentro, con sus postigos
    for b in (-.27, .27): m.caja("tabla_oscura", (vx + b, 1.85, d + .03), (.50, 1.6, .05)); [m.caja("tabla_oscura", (vx + b, yy, d + .065), (.46, .10, .03)) for yy in (1.3, 2.4)]
    for t, c in (((1.32, .12, .16), (vx, 2.72, d + .04)), ((1.36, .08, .24), (vx, 1.0, d + .08)), ((.10, 1.7, .12), (vx - .6, 1.85, d + .04)), ((.10, 1.7, .12), (vx + .6, 1.85, d + .04))): m.caja("tabla_oscura", c, t)
    m.caja("hierro", (vx, 1.85, d + .085), (.7, .035, .02))
m.guardar("adentro_frente")
por_dentro("fondo", 22.06, ((-10.6, 10.6, 0, 3.6),), "z", -1)[0].guardar("adentro_fondo")
por_dentro("izq", 9.06, ((-4.1, 4.1, 0, 3.6),), "x", 1)[0].guardar("adentro_izq"); por_dentro("der", 9.06, ((-4.1, 4.1, 0, 3.6),), "x", -1)[0].guardar("adentro_der")

CAL = {n: i for i, n in enumerate("verde ambar oscuro claro gres gres_marron loza azul rojo azul_noche crudo ocre tabaco cuero soga vela lata papel_azul papel fieltro verde_oscuro rosa carbon bronce lana ladrillo_t vino paja_c gris hueso teja_c negro".split())}
def tono(c, u=.5, v=.5): i = CAL[c]; return ((i % 8 + .1 + .8 * (u % 1.0001)) / 8, 1 - (i // 8 + .1 + .8 * (v % 1.0001)) / 4)
class Tienda(Malla):
    """Malla con formas de mercadería; todas usan la misma paleta (mate o vidriada)."""
    def torno(s, c, o, perfil, R=None, seg=12, br=False, ov=1.):
        R = np.eye(3) if R is None else R; o = np.asarray(o, float); u = G.random()
        P = [[o + R @ V(r * math.cos(t), h, r * math.sin(t) * ov) for t in np.linspace(0, math.tau, seg + 1)] for r, h in perfil]
        s.malla("vidriado" if br else "mercaderia", P, lambda j, i: tono(c, .1 + .8 * i / seg, j / len(perfil)), True)
    def bulto(s, c, o, t, R=None, br=False):
        k = "vidriado" if br else "mercaderia"; R = np.eye(3) if R is None else R; n0 = len(s.t.get(k, [])); s.caja(k, o, t, R)
        for q in range(n0, len(s.t[k])): p, uv, n = s.t[k][q]; s.t[k][q] = (p, [tono(c, a * .7 % 1, b * .7 % 1) for a, b in uv], n)
    def palo(s, c, a, b, r, r2=None, seg=7):
        n0 = len(s.t.get("mercaderia", [])); s.cil("mercaderia", a, b, r, r2, seg)
        for q in range(n0, len(s.t["mercaderia"])): p, uv, n = s.t["mercaderia"][q]; s.t["mercaderia"][q] = (p, [tono(c, a_ % 1, b_ % 1) for a_, b_ in uv], n)
    def aro(s, c, o, R1, r, R=None, seg=20, vueltas=1):
        R = np.eye(3) if R is None else R; o = np.asarray(o, float)
        for k in range(vueltas):
            dr, dy = G.uniform(-.018, .018), (k - vueltas / 2) * r * 1.3
            P = [[o + R @ V((R1 + dr + r * math.cos(b)) * math.cos(a), dy + r * math.sin(b), (R1 + dr + r * math.cos(b)) * math.sin(a)) for b in np.linspace(0, math.tau, 6)] for a in np.linspace(0, math.tau, seg + 1)]
            P = np.asarray(P); s.malla("mercaderia", P, lambda j, i: tono(c, j / seg * 3 % 1, i / 5), True)
def botella(m, x, y, z, e=1.): m.torno(G.choice(["verde", "verde", "ambar", "oscuro", "claro"]), (x, y, z), [(0, 0), (.036 * e, 0), (.038 * e, .01), (.038 * e, .17 * e), (.030 * e, .205 * e), (.014 * e, .235 * e), (.013 * e, .29 * e), (.016 * e, .295 * e), (.016 * e, .305 * e), (0, .305 * e)], seg=10, br=True)
def porron(m, x, y, z): m.torno(G.choice(["gres", "gres", "gres_marron"]), (x, y, z), [(0, 0), (.042, 0), (.044, .01), (.044, .20), (.034, .235), (.016, .25), (.015, .275), (.02, .28), (.02, .295), (0, .295)], seg=11, br=True); m.aro("gres_marron", (x + .026, y + .245, z), .018, .005, rot(90), 8)
def damajuana(m, x, y, z, e=1.): m.torno("paja_c", (x, y, z), [(0, 0), (.13 * e, 0), (.155 * e, .05 * e), (.16 * e, .20 * e), (.13 * e, .30 * e), (.08 * e, .34 * e)], seg=14); m.torno("verde", (x, y, z), [(.09 * e, .32 * e), (.05 * e, .38 * e), (.025 * e, .42 * e), (.024 * e, .48 * e), (.03 * e, .485 * e), (.03 * e, .5 * e), (0, .5 * e)], seg=12, br=True); [m.aro("tabaco", (x, y + h * e, z), .16 * e, .006, None, 16) for h in (.08, .19)]
def azucar(m, x, y, z): h = G.uniform(.26, .36); m.torno("papel_azul", (x, y, z), [(0, 0), (.075, 0), (.078, .02), (.055, h * .55), (.026, h * .93), (.012, h), (0, h)], seg=9); m.aro("soga", (x, y + h * .5, z), .058, .004, None, 10)
def frasco(m, x, y, z): c = G.choice(["claro", "loza", "azul", "ambar"]); r = G.uniform(.05, .07); h = G.uniform(.15, .22); m.torno(c, (x, y, z), [(0, 0), (r, 0), (r, h), (r * .7, h + .02), (r * .7, h + .035)], seg=11, br=True); m.torno(G.choice(["tabaco", "lata"]), (x, y, z), [(r * .8, h + .03), (r * .8, h + .06), (0, h + .065)], seg=11)
def telas(m, x, y, z, a, n):
    for k in range(n): t = G.uniform(.035, .06); m.bulto(G.choice(["rojo", "azul_noche", "crudo", "ocre", "verde_oscuro", "rosa", "gris", "vino", "azul", "lana"]), (x + G.uniform(-.012, .012), y + t / 2, z + G.uniform(-.015, .015)), (a, t * .96, G.uniform(.27, .33)), rot(0, G.uniform(-3, 3))); y += t
def rollo(m, x, y, z, largo): c = G.choice(["rojo", "azul_noche", "crudo", "ocre", "rosa", "lana", "vino"]); r = G.uniform(.055, .08); m.torno(c, (x, y + r, z + .17), [(0, 0), (r * .3, .003), (r, 0), (r, largo), (0, largo)], rot(-90, 0, 0), 11)
def latas(m, x, y, z):
    for k in range(G.integers(1, 4)): c = G.choice(["papel", "ocre", "verde_oscuro", "ladrillo_t", "azul", "crudo"]); a, h, f = G.uniform(.12, .2), G.uniform(.06, .13), G.uniform(.14, .24); m.bulto(c, (x, y + h / 2, z), (a, h, f), rot(0, G.uniform(-8, 8))); m.bulto("papel", (x, y + h / 2, z - f / 2), (a * .55, h * .5, .012), rot(0, G.uniform(-3, 3))); y += h
def sombrero(m, x, y, z): m.torno(G.choice(["fieltro", "tabaco", "gris", "paja_c"]), (x, y, z), [(.09, .012), (.17, .02), (.175, .028), (.10, .024), (.092, .05), (.085, .12), (.06, .14), (0, .132)], seg=14, ov=1.12)
def velas(m, x, y, z):
    for k in range(9): a = k * 2.4; q = .012 * math.sqrt(k); m.palo("vela", (x + q * math.cos(a), y, z + q * math.sin(a)), (x + q * math.cos(a), y - .24, z + q * math.sin(a)), .010, seg=5)
    m.palo("soga", (x, y + .06, z), (x, y - .01, z), .004, seg=4)
def loza(m, x, y, z):
    if G.random() < .5: m.torno("loza", (x, y, z), [(0, 0)] + [(q, h * .012) for h in range(9) for q in (.07, .115)] + [(0, .10)], seg=14, br=True)
    else: [m.torno("loza", (x + dx, y, z + dz), [(0, .01), (.025, 0), (.04, .035), (.045, .07), (.041, .07), (.034, .03), (0, .015)], seg=10, br=True) for dx, dz in ((-.06, .04), (.05, .05), (0, -.05))]
def soga_rollo(m, x, y, z): m.aro("soga", (x, y + .06, z), G.uniform(.09, .12), .013, None, 16, 5)

G = np.random.default_rng(1851); m = Tienda(); zf = 3.82   # estantería del fondo
m.caja("tabla_oscura", (0, 1.7, 4.06), (16.5, 3.4, .05), e=1.8)
NIV = (1.0, 1.52, 2.04, 2.54, 3.0)
for yy in NIV: m.caja("tabla", (0, yy, zf), (16.2, .045, .46), e=1.8); m.caja("tabla", (0, yy - .03, zf - .225), (16.2, .06, .025), e=1.8)
for x in np.arange(-8.1, 8.2, 1.62): m.caja("tabla", (x, 1.7, zf), (.055, 3.4, .46), e=1.8)
for a, b, c in ((3.38, .56, .06), (3.44, .64, .06), (3.50, .72, .05)): m.caja("tabla_oscura", (0, a, 4.1 - b / 2), (16.4 + b - .4, c, b), e=1.8)
m.caja("tabla", (0, .95, zf - .04), (16.4, .06, .56), e=1.8); m.caja("tabla_oscura", (0, .48, zf), (16.2, .90, .44), e=1.8); m.caja("tabla_oscura", (0, .06, zf - .03), (16.3, .12, .46), e=1.8)
for i in range(30):   # cajoneras de abajo
    x = -7.85 + i * .5414
    for yy in (.28, .52, .76): m.caja("tabla", (x, yy, zf - .235), (.49, .21, .03), e=.9); m.torno("bronce", (x, yy, zf - .25), [(0, 0), (.012, 0), (.018, .012), (.012, .024), (0, .026)], rot(-90, 0, 0), 7, True)
for k, yy in enumerate(NIV):
    for b in range(10):
        x0 = -8.1 + b * 1.62 + .10; x1 = x0 + 1.42; x = x0; y = yy + .024; clase = G.choice(["telas", "telas", "botellas", "botellas", "porrones", "latas", "azucar", "loza", "frascos"]) if k < 3 else G.choice(["damajuanas", "sombreros", "rollos", "sogas", "latas"] if k == 4 else ["porrones", "latas", "rollos", "frascos", "sombreros"])
        if b < 3 and k < 3: clase = G.choice(["telas", "telas", "rollos"])
        while x < x1:
            z = zf + G.uniform(-.03, .03)
            if G.random() < .07: x += .16; continue
            if clase == "telas": a = G.uniform(.30, .38); telas(m, x + a / 2, y, z, a, G.integers(3, 8)); x += a + .03
            elif clase == "rollos": rollo(m, x + .08, y, z, .36); x += .17
            elif clase == "botellas": botella(m, x + .05, y, z - .10); (G.random() < .8) and botella(m, x + .06, y, z + .07); x += .105
            elif clase == "porrones": porron(m, x + .06, y, z - .08); (G.random() < .7) and porron(m, x + .06, y, z + .08); x += .12
            elif clase == "latas": latas(m, x + .11, y, z); x += .25
            elif clase == "azucar": azucar(m, x + .09, y, z); x += .18
            elif clase == "loza": loza(m, x + .13, y, z); x += .27
            elif clase == "frascos": frasco(m, x + .08, y, z); x += .165
            elif clase == "damajuanas": damajuana(m, x + .17, y, z, .74); x += .30
            elif clase == "sombreros": [sombrero(m, x + .19, y + .05 * q, z) for q in range(G.integers(1, 5))]; x += .40
            else: soga_rollo(m, x + .15, y, z); x += .31
for x in np.arange(-7.3, 7.6, 1.62): [velas(m, x + d, 2.96, 3.50) for d in ((-.2, .15) if G.random() < .6 else ())]
for x in (-6, 0, 6):   # escuadras de hierro de los faroles
    m.cil("hierro", (x, 2.95, 3.58), (x, 3.32, 3.58), .011, seg=6); m.cil("hierro", (x, 3.27, 3.58), (x, 3.27, 3.33), .010, seg=6); m.cil("hierro", (x, 3.02, 3.58), (x, 3.26, 3.42), .007, seg=5); m.cil("hierro", (x, 3.27, 3.36), (x, 3.12, 3.36), .006, seg=5)
m.guardar("estanteria")

m = Tienda(); cz = .9   # mostrador con reja
m.caja("tabla_oscura", (0, .55, cz), (11.9, 1.0, .82), e=1.8); m.caja("tabla", (0, 1.075, cz), (12.2, .07, 1.08), e=1.8); m.caja("tabla", (0, 1.03, cz), (12.05, .035, .96), e=1.8); m.caja("tabla_oscura", (0, .08, cz), (12.05, .16, .92), e=1.8)
for i in range(9):
    x = -5.28 + i * 1.32; [m.caja("tabla", (x, yy, cz - .425), (1.26, .09, .04), e=1.) for yy in (.22, .95)]; [m.caja("tabla", (x + d, .585, cz - .425), (.09, .64, .04), e=1.) for d in (-.585, .585)]
    for q in range(4): m.caja("tabla_oscura", (x - .39 + q * .26, .585, cz - .415), (.245, .64, .02), e=1.)
for s in (-1, 1):   # reja de hierro: el pulpero despacha por el hueco del medio
    m.caja("tabla_oscura", (s * 3.45, 2.24, cz), (4.96, .09, .12)); m.caja("tabla_oscura", (s * 3.45, 1.13, cz), (4.96, .05, .10)); [m.caja("tabla_oscura", (s * x, 1.67, cz), (.10, 1.14, .10)) for x in (1.0, 5.92)]
    for x in np.arange(1.14, 5.86, .165): m.cil("hierro", (s * x, 1.12, cz), (s * x, 2.22, cz), .011, seg=6)
    m.cil("hierro", (s * 1.0, 1.68, cz), (s * 5.9, 1.68, cz), .010, seg=6)
bx = -.62; by = 1.11   # balanza de bronce de dos platos, en el hueco
m.torno("bronce", (bx, by, cz + .22), [(0, 0), (.11, 0), (.11, .02), (.05, .04), (.022, .07), (.018, .40), (.03, .43), (.012, .46), (0, .50)], seg=14, br=True); m.palo("bronce", (bx - .26, by + .42, cz + .22), (bx + .26, by + .42, cz + .22), .008)
for s in (-1, 1): m.torno("bronce", (bx + s * .25, by + .10, cz + .22), [(0, 0), (.05, .004), (.095, .03), (.098, .034), (.05, .012), (0, .008)], seg=14, br=True); [m.palo("bronce", (bx + s * .25 + .09 * math.cos(a), by + .13, cz + .22 + .09 * math.sin(a)), (bx + s * .25, by + .42, cz + .22), .0025, seg=3) for a in (0, 2.1, 4.2)]
for k, x in enumerate((.1, .17, .235, .29)): m.torno("bronce", (x, by, cz + .28), [(0, 0), (.028 - .005 * k, 0), (.028 - .005 * k, .05 - .008 * k), (.008, .055 - .008 * k), (.012, .07 - .008 * k), (0, .075 - .008 * k)], seg=9, br=True)
[porron(m, .55 + .1 * i, by, cz + .25 - .06 * (i % 2)) for i in range(3)]; [m.torno("claro", (x, by, z), [(0, .008), (.022, 0), (.030, .075), (.027, .075), (.020, .012), (0, .012)], seg=9, br=True) for x, z in ((.42, .75), (.30, .68), (-.18, .70))]
m.bulto("papel", (.72, by + .012, .72), (.30, .024, .22), rot(0, 12)); m.palo("hueso", (.70, by + .03, .70), (.82, by + .035, .78), .004)   # libreta del fiado
vx = 3.5   # vitrina
for a in (-.9, .9): [m.caja("tabla_oscura", (vx + a, by + .25, cz + b + .02), (.04, .5, .04)) for b in (-.32, .32)]
for yy in (.02, .50): [m.caja("tabla_oscura", (vx, by + yy, cz + b + .02), (1.84, .04, .05)) for b in (-.33, .33)]; [m.caja("tabla_oscura", (vx + a, by + yy, cz + .02), (.05, .04, .7)) for a in (-.9, .9)]
m.caja("vidrio", (vx, by + .26, cz + .02), (1.78, .44, .62)); m.bulto("vino", (vx, by + .035, cz + .02), (1.72, .02, .58))
for i in range(6): x = vx - .7 + i * .28; m.bulto("lata", (x, by + .055, cz - .05), (.022, .008, .26), rot(0, 18), True); m.bulto("cuero", (x + .055, by + .06, cz + .12), (.030, .022, .12), rot(0, 18))
[m.torno("lata", (vx - .6 + i * .3, by + .05, cz + .24), [(0, 0), (.03, 0), (.035, .05), (.022, .07), (.026, .09), (.022, .092), (0, .03)], seg=9, br=True) for i in range(5)]
m.guardar("mostrador")

m = Tienda()   # paredes de los costados: lazos, ponchos, boleadoras, reloj; y el recado en su caballete
xi = -10.57
for z0, z1 in ((-3.6, -.6), (.4, 2.4)): m.caja("tabla_oscura", (xi + .02, 2.28, (z0 + z1) / 2), (.05, .14, z1 - z0), e=1.2); [m.cil("madera", (xi + .02, 2.28, z), (xi + .17, 2.33, z), .014, seg=6) for z in np.arange(z0 + .25, z1, .5)]
for z, c, e in ((-3.35, "tabaco", .20), (-1.85, "cuero", .23), (.65, "soga", .19), (2.15, "tabaco", .21)): m.aro(c, (xi + .09, 2.30 - e, z), e, .010, rot(0, 0, 90), 22, 6)
for z, cs in ((-2.6, ("rojo", "azul_noche", "crudo")), (1.4, ("ocre", "tabaco", "vino"))):   # ponchos colgados, con franjas
    for q in (0, 1):
        P = [[(xi + .10 + .05 * q + .022 * math.sin(u * 17 + v * 2) * (.3 + v), 2.32 - 1.15 * v - .05 * math.sin(u * math.pi) * (1 - v), z - .42 * (.55 + .45 * v ** .5) + .84 * u * (.55 + .45 * v ** .5)) for u in np.linspace(0, 1, 19)] for v in np.linspace(0, 1, 10)]
        def f(j, i, cs=cs): return tono(cs[0 if 3 < i < 15 and i not in (5, 13) else 1 if i in (0, 1, 17, 18, 5, 13) else 2], (i * .37) % 1, (j / 9))
        m.malla("mercaderia", P, f, afuera=(1, 0, 0))
m.guardar("colgado_izq"); m = Tienda()
m.bulto("tabaco", (10.53, 2.30, -.2), (.12, .78, .36)); m.bulto("tabaco", (10.52, 2.72, -.2), (.16, .06, .44)); m.torno("loza", (10.468, 2.48, -.2), [(0, .004), (.13, 0), (.13, -.01)], rot(0, 0, 90), 20, True); m.aro("bronce", (10.465, 2.48, -.2), .135, .010, rot(0, 0, 90), 20)
m.bulto("negro", (10.455, 2.52, -.2), (.006, .09, .010)); m.bulto("negro", (10.455, 2.48, -.155), (.006, .010, .10)); m.torno("bronce", (10.465, 2.10, -.2), [(0, 0), (.045, 0), (.045, .01), (0, .01)], rot(0, 0, 90), 12, True)
m.guardar("colgado_der"); m = Tienda()
ax, az = -4.4, -3.6   # recado
for s in (-.8, .8): [m.cil("madera", (ax + s, 0, az + q), (ax + s * .97, .98, az), .035, .03, 7) for q in (-.24, .24)]
m.cil("madera", (ax - .95, 1.0, az), (ax + .95, 1.0, az), .07, seg=10)
for k, (c, an, r, ca) in enumerate((("gris", 1.05, .20, .62), ("rojo", .92, .215, .50), ("cuero", .80, .23, .46), ("lana", .62, .26, .34), ("tabaco", .26, .275, .44))):
    A = np.linspace(-1, 1, 15); P = []
    for u in np.linspace(-.5, .5, 7):
        fila_ = []
        for a in A: t = abs(a); ang = a * math.pi / 2 * min(1, 1); arco = math.radians(100); q = t * (r * arco + ca); fila_.append((ax + u * an, 1.0 + r * math.cos(q / r) if q < r * arco else 1.0 + r * math.cos(arco) - (q - r * arco), az + math.copysign(r * math.sin(min(q / r, arco)), a) + (G.uniform(-.008, .008) if c == "lana" else 0)))
        P.append(fila_)
    m.malla("mercaderia", P, lambda j, i, c=c: tono(c, j / 6, i / 14), afuera=(0, 1, 0))
for s in (-.13, .13): m.palo("cuero", (ax - .27, 1.31, az + s), (ax + .27, 1.31, az + s), .058, seg=10)
for s in (-1, 1): m.palo("cuero", (ax + .05, 1.02, az + s * .30), (ax + .05, .52, az + s * .33), .010, seg=5); m.aro("lata", (ax + .05, .45, az + s * .33), .06, .009, rot(0, 0, 90) @ rot(0, 0, 0), 12)
m.guardar("recado")

for nom, k in (("mesa_juego", 0), ("mesa_mate", 1)):   # lo que hay sobre cada mesa (origen en la tabla)
    m = Tienda(); vaso = [(0, .008), (.022, 0), (.030, .075), (.027, .075), (.020, .012), (0, .012)]
    [m.torno("claro", (x, 0, z), vaso, seg=9, br=True) for x, z in (((-.5, .2), (.48, -.18)) if k == 0 else ((.35, .2),))]
    if k == 0:   # truco: naipes, porotos y la ginebra
        for i in range(9): m.bulto("hueso", (G.uniform(-.3, .3), .003 + .0015 * i, G.uniform(-.2, .2)), (.058, .0015, .092), rot(0, G.uniform(0, 180)))
        m.bulto("hueso", (.02, .012, .02), (.058, .022, .092), rot(0, 20)); [m.torno("tabaco", (-.15 + G.uniform(-.07, .07), 0, -.28 + G.uniform(-.05, .05)), [(0, 0), (.007, .003), (0, .008)], seg=5) for _ in range(14)]; porron(m, .15, 0, .30); botella(m, -.25, 0, .33)
    else:   # mate, pava y galleta
        m.torno("tabaco", (-.2, 0, -.1), [(0, 0), (.025, .003), (.042, .035), (.036, .075), (.024, .09), (.020, .088), (0, .07)], seg=11, br=True); m.palo("lata", (-.2, .07, -.1), (-.24, .17, -.13), .004)
        m.torno("carbon", (.05, 0, .08), [(0, 0), (.09, 0), (.105, .04), (.09, .12), (.045, .15), (.02, .16), (0, .175)], seg=14, br=True); m.palo("carbon", (-.04, .08, .08), (-.15, .15, .08), .016, .009); [m.torno("ocre", (x, 0, z), [(0, 0), (.05, .004), (.055, .02), (.035, .035), (0, .038)], seg=9) for x, z in ((.45, -.15), (.36, -.22), (.52, -.26))]
        m.aro("carbon", (.05, .17, .08), .075, .006, rot(90), 14)
    m.guardar(nom)
m = Malla(); m.quad("piso_tablas", V(-10.6, .047, -4.1), V(-10.6, .047, 4.1), V(10.6, .047, 4.1), V(10.6, .047, -4.1)); m.caja("tabla", (0, .03, -4.32), (1.9, .06, .46)); m.guardar("piso_adentro")
open(os.path.join(SAL, "rincon.mtl"), "w").write("".join(f"newmtl {n}\nKd 1 1 1\n" for n in "pared_frente pared_lateral fronton azotea vereda tejas cuero ladrillo revoque madera madera_corte corteza arpillera barro_cocido hierro hollin soga charque agua patio mata pared_interior tabla tabla_oscura mercaderia vidriado vidrio piso_tablas".split()))
