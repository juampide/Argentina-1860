"""Árboles pampeanos: la copa se llena de puntos y las ramas crecen buscándolos (colonización del espacio), como en un árbol real.
Escribe arbol_<especie>_<n>.obj con materiales corteza_<especie> y hojas_<especie>, en metros, pie en el origen.
Uso: python.exe -I arboles.py SALIDA [especie...]"""
import sys, os, math
import numpy as np
SAL = sys.argv[1]; os.makedirs(SAL, exist_ok=True); V = lambda *a: np.array(a, float); un = lambda a: a / (np.linalg.norm(a, axis=-1, keepdims=True) + 1e-9)

# alto y radio de copa; base = altura donde arranca; troncos; rt = radio del tronco al pie; hoja = tamaño de la lámina (ancho, largo); n = láminas; cae = caída de las puntas
ESP = {
    "ombu":      dict(alto=8.6, copa=6.3, base=2.3, troncos=3, rt=.62, hoja=(1.15, 1.25), n=1500, cae=.15, chato=.75, torcido=.25, raiz=1.9, puntos=520),
    "tala":      dict(alto=5.0, copa=2.7, base=1.35, troncos=1, rt=.19, hoja=(.72, .80), n=900, cae=.35, chato=.95, torcido=.55, raiz=.5, puntos=420),
    "espinillo": dict(alto=4.3, copa=3.0, base=1.7, troncos=3, rt=.13, hoja=(.78, .78), n=820, cae=.10, chato=.50, torcido=.50, raiz=.4, puntos=420),
    "coronillo": dict(alto=6.0, copa=2.5, base=1.5, troncos=1, rt=.24, hoja=(.70, .80), n=1100, cae=.05, chato=1.15, torcido=.35, raiz=.5, puntos=460),
    "sauce":     dict(alto=7.4, copa=3.3, base=1.7, troncos=2, rt=.30, hoja=(.50, .95), n=1900, cae=.95, chato=1.0, torcido=.50, raiz=.6, puntos=560),
    "ceibo":     dict(alto=5.6, copa=2.9, base=1.7, troncos=2, rt=.26, hoja=(.92, 1.0), n=720, cae=.15, chato=.9, torcido=.65, raiz=.7, puntos=360)}

def crecer(c, g):
    H, R, B = c["alto"], c["copa"], c["base"]; ce = V(0, B + (H - B) * .46, 0); ej = V(R, (H - B) * .56, R); pts = []
    lob = [(un(V(math.cos(a), g.uniform(-.1, .75), math.sin(a))) * g.uniform(.42, .60), g.uniform(.44, .62)) for a in np.arange(7) * 2.4 + g.uniform(0, 6)] + [(V(g.uniform(-.15, .15), .45, g.uniform(-.15, .15)), .58)]   # la copa es un racimo de lóbulos, no una pelota
    while len(pts) < c["puntos"]:
        p = g.uniform(-1, 1, 3); r = np.linalg.norm(p)
        if r > 1 or r < .25 or p[1] < -.75 or min(np.linalg.norm(p - q) / s for q, s in lob) > 1: continue
        if g.random() < .35 + .65 * r: pts.append(ce + p * ej)
    pts = np.array(pts); N = []; pad = []
    paso = .055 * H ** .8 + .10
    for k in range(c["troncos"]):
        a = k * math.tau / c["troncos"] + g.uniform(0, .8); ab = 0 if c["troncos"] == 1 else 1; p = V(math.cos(a), 0, math.sin(a)) * c["rt"] * .75 * ab; d = un(V(math.cos(a) * .55 * ab + g.uniform(-.15, .15), 1, math.sin(a) * .55 * ab + g.uniform(-.15, .15))); u = -1
        while p[1] < B * .95:
            N.append(p); pad.append(u); u = len(N) - 1; d = un(d + g.normal(0, .16 * c["torcido"] * 2, 3) + V(0, .12, 0)); p = p + d * paso
    vivos = np.ones(len(pts), bool); alcance, mata = 9 * paso, 1.6 * paso
    for _ in range(170):
        A = np.array(N); q = pts[vivos]
        if len(q) == 0 or len(N) > 1500: break
        D = np.linalg.norm(q[:, None] - A[None], axis=2); i = D.argmin(1); dm = D[np.arange(len(q)), i]; ok = dm < max(alcance, dm.min() + .01); nue = {}
        for j in np.where(ok)[0]: nue.setdefault(i[j], []).append((q[j] - A[i[j]]) / dm[j])
        for j, l in nue.items():
            d = un(np.sum(l, 0) + g.normal(0, c["torcido"] * .55, 3) + V(0, .15, 0)); N.append(A[j] + d * paso); pad.append(j)
        A = np.array(N); D = np.linalg.norm(pts[:, None] - A[None], axis=2).min(1); vivos &= D > mata
    return np.array(N), np.array(pad), paso, ce, ej

def arbol(esp, k):
    c = ESP[esp]; g = np.random.default_rng(1867 + k * 101 + sum(map(ord, esp))); N, pad, paso, ce, ej = crecer(c, g); n = len(N); hijos = [[] for _ in range(n)]
    for i, p in enumerate(pad):
        if p >= 0: hijos[p].append(i)
    pun = np.zeros(n); r0 = .013 if esp != "ombu" else .022; tron = [i for i in range(n) if pad[i] < 0]
    for i in range(n - 1, -1, -1): pun[i] = sum(pun[j] for j in hijos[i]) if hijos[i] else 1   # cuántas puntas lleva cada nudo
    rt = c["rt"] * (1 if c["troncos"] == 1 else .85); r = r0 * pun ** (math.log(rt / r0) / math.log(max(3, np.mean(pun[tron]))))
    for _ in range(2):   # suaviza los codos
        M = N.copy()
        for i in range(n):
            if pad[i] >= 0 and hijos[i]: j = max(hijos[i], key=lambda q: r[q]); M[i] = N[i] * .5 + (N[pad[i]] + N[j]) * .25
        N = M
    vs, vt, vn, F = [], [], [], {"corteza": [], "hojas": []}
    def anillo(p, d, u, rr, seg, v, suelo, vuelta):
        w = np.cross(d, u); base = len(vs)
        for i in range(seg + 1):
            t = i / seg * math.tau; o = u * math.cos(t) + w * math.sin(t); q = rr
            if suelo is not None:   # raíces que se abren al pie
                h = max(0, p[1]); f = math.exp(-h / (.34 * c["rt"] * 3 + .12)); q = rr * (1 + c["raiz"] * f * (.35 + .65 * max(0, math.cos(t * suelo[0] + suelo[1])) ** 1.5) + .07 * math.sin(3 * t + p[1] * 2.2 + suelo[1]))
            vs.append(p + o * q); vn.append(o); vt.append((i / seg * vuelta, v))
        return base
    hechos = set(); rmin = .017 if esp != "ombu" else .026
    for ini in sorted(range(n), key=lambda i: -r[i]):   # cada rama sigue por su hijo más grueso
        if ini in hechos or r[ini] < rmin: continue
        cad = [ini]; hechos.add(ini)
        while True:
            l = [j for j in hijos[cad[-1]] if j not in hechos and r[j] >= rmin * .75]
            if not l: break
            j = max(l, key=lambda q: r[q]); cad.append(j); hechos.add(j)
        P = [N[i] for i in cad]; Rr = [r[i] for i in cad]; pie = pad[ini] < 0
        if not pie: P.insert(0, N[pad[ini]]); Rr.insert(0, min(r[ini] * 1.15, r[pad[ini]]))
        else: P[0] = P[0] - V(0, .25, 0); P.insert(1, P[0] + (P[1] - P[0]) * .45); Rr.insert(1, Rr[0]); P.insert(2, P[1] + (P[2] - P[1]) * .4); Rr.insert(2, Rr[0])
        if len(P) < 2: continue
        P = np.array(P); rg = Rr[0]; seg = (14 if esp == "ombu" else 11) if pie else 7 if rg > .09 else 5 if rg > .04 else 3
        if not pie and len(P) > 5 and rg < .06: s = [0] + list(range(2, len(P) - 1, 2)) + [len(P) - 1]; P = P[s]; Rr = [Rr[q] for q in s]
        D = un(np.gradient(P, axis=0)); u = un(np.cross(D[0], V(1, 0, .3))); v = g.random(); ant = None; vuelta = max(1, round(math.tau * rg / .9)); su = (g.integers(3, 6), g.uniform(0, 6)) if pie else None
        for q in range(len(P)):
            u = un(u - D[q] * (u @ D[q])); b = anillo(P[q], D[q], u, Rr[q] if q < len(P) - 1 or r[cad[-1]] > .03 else Rr[q] * .4, seg, v, su, vuelta)
            if ant is not None:
                for i in range(seg): F["corteza"] += [(ant + i, b + i, b + i + 1), (ant + i, b + i + 1, ant + i + 1)]
            ant = b
            if q < len(P) - 1: v += np.linalg.norm(P[q + 1] - P[q]) / .9 * (1 if vuelta > 1 or rg > .1 else 1.6)
    # láminas de hojas en las ramitas, con las normales abiertas desde el centro de la copa: así la luz la modela como un volumen
    fina = np.array([i for i in range(n) if pun[i] <= (12 if esp == "sauce" else 5) and N[i][1] > c["base"] * .8]); peso = np.array([(2.4 if not hijos[i] else 1.) * (1 + 1.1 * max(0, (N[i][1] - ce[1]) / ej[1])) for i in fina]); el = g.choice(fina, c["n"], p=peso / peso.sum()); flor = esp in ("ceibo", "espinillo") and k != 1
    for i in el:
        d = N[i] - N[pad[i]] if pad[i] >= 0 else V(0, 1, 0); f = (N[i] - ce) / ej; rad = min(1.15, np.linalg.norm(f)); d = un(un(d) * .7 + un(f) * .55 + g.normal(0, .42, 3) + V(0, .55 * max(0, f[1]) if c["cae"] < .9 else 0, 0) - V(0, c["cae"] * (.15 + .95 * min(1, math.hypot(f[0], f[2]))) * (1 if f[1] < .45 else .55), 0))
        if esp == "sauce": fh = V(f[0], 0, f[2]); d = un(un(d) * .25 + fh * .45 + g.normal(0, .20, 3) - V(0, .35 + .9 * np.linalg.norm(fh), 0))
        w, l = np.array(c["hoja"]) * g.uniform(.72, 1.18)
        fue = un(f + V(0, .35, 0)); lado = un(np.cross(d, fue + g.normal(0, .55, 3))); nor = np.cross(lado, d); nor *= 1 if nor @ fue > 0 else -1; lado = np.cross(d, nor)
        som = rad < .60 or (f[1] < -.25 and g.random() < .7) or (rad < .8 and g.random() < .35); cel = g.integers(4, 6) if som else (g.integers(6, 8) if (flor and f[1] > -.1 and rad > .7 and g.random() < (.34 if esp == "ceibo" else .5)) or (esp not in ("ceibo", "espinillo") and g.random() < .3) else g.integers(0, 4)); x0, y0 = (cel % 4) / 4, 1 - (cel // 4 + 1) / 2
        o = N[i] - d * l * .12; b = len(vs); com = -V(0, 1, 0) * l * (.10 + .10 * c["cae"]) + nor * l * .06; m = 2; s = 1 if g.random() < .5 else -1
        for q in range(m + 1):
            t = q / m; p = o + d * l * t + com * t * t
            for z in (-1, 1): vs.append(p + lado * z * w / 2 - nor * .07 * w); vt.append((x0 + (.5 + .5 * z * s) / 4, y0 + t / 2)); vn.append(un(un((p + lado * z * w * .5 - ce) / ej ** 1.2) * 1.0 + nor * .30 + V(0, .28, 0)))
        for q in range(m): a = b + q * 2; F["hojas"] += [(a, a + 1, a + 3), (a, a + 3, a + 2)]
    vs, vn, vt = map(np.array, (vs, vn, vt)); alto = vs[:, 1].max(); T = [f"mtllib arboles.mtl\no arbol_{esp}_{k}"] + [f"v {-x:.4f} {y:.4f} {z:.4f}" for x, y, z in vs] + [f"vt {x:.4f} {y:.4f}" for x, y in vt] + [f"vn {-x:.3f} {y:.3f} {z:.3f}" for x, y, z in un(vn)]
    for m, l in F.items():
        T.append(f"usemtl {m}_{esp}")
        for a, b, d in l:
            K = np.cross(vs[b] - vs[a], vs[d] - vs[a]);
            if K @ (vn[a] + vn[b] + vn[d]) < 0: b, d = d, b
            a, b, d = a + 1, b + 1, d + 1; T.append(f"f {d}/{d}/{d} {b}/{b}/{b} {a}/{a}/{a}")
    open(os.path.join(SAL, f"arbol_{esp}_{k}.obj"), "w").write("\n".join(T) + "\n"); print(esp, k, "nudos", n, "triángulos", len(F["corteza"]), "+", len(F["hojas"]), "alto", round(alto, 1), "ancho", round(np.ptp(vs[:, 0]), 1))
open(os.path.join(SAL, "arboles.mtl"), "w").write("".join(f"newmtl {m}_{e}\nKd 1 1 1\n" for e in ESP for m in ("corteza", "hojas")))
for e in sys.argv[2:] or ESP:
    for k in range(3): arbol(e, k)
