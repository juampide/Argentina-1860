"""Caballo criollo: escultura por volúmenes (músculos y huesos como elipsoides y huesos cónicos que se funden) sobre el esqueleto
del caballo de Quaternius (CC0), así sirven sus animaciones. Salida: caballo.json (malla, pesos por hueso, UV) y mapas de posición y oclusión.
Uso: blender -b --factory-startup --disable-autoexec -P caballo.py -- HORSE.FBX SALIDA CARPETA_TRABAJO"""
import bpy, sys, math, json, os
import numpy as np
from mathutils import Vector
FBX, SAL, TMP = sys.argv[sys.argv.index("--") + 1:][:3]; os.makedirs(SAL, exist_ok=True); V = lambda *a: np.array(a, float); un = lambda a: a / (np.linalg.norm(a, axis=-1, keepdims=True) + 1e-9)
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=FBX); sc = bpy.context.scene
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); vieja = next(o for o in bpy.data.objects if o.type == "MESH"); arm.data.pose_position = "REST"; bpy.context.view_layer.update()

# ---------- volúmenes: (tipo, datos, fusión). x = costado (se espeja), y = hacia la cola, z = alto. Unidades del modelo (1 u = 0,34 m) ----------
E, C = [], []   # elipsoides (centro, radios, giro en x) y conos redondeados (a, b, ra, rb, aplaste en x)
def eli(x, y, z, rx, ry, rz, g=0, k=.16): E.append((V(x, y, z), V(rx, ry, rz), math.radians(-g), k))
def con(a, b, ra, rb, ax=1., k=.10): C.append((V(*a), V(*b), ra, rb, ax, k))
# tronco: costillar, vientre, cruz, lomo, grupa
eli(0, -.72, 2.42, .50, .92, .70, 4); eli(0, .10, 2.36, .555, .95, .66); eli(0, .75, 2.52, .47, .70, .56, -6); eli(0, -.98, 3.00, .20, .52, .32, 12, .22); eli(0, -.35, 2.92, .27, .75, .17); eli(0, .45, 2.99, .28, .75, .17)
eli(.17, 1.10, 2.84, .36, .60, .42, -14); eli(.23, 1.42, 2.62, .27, .36, .48, 6); eli(0, 1.40, 2.98, .15, .34, .17, -30); eli(.33, .95, 2.42, .19, .42, .55, 18)
# paleta, encuentro, pecho
eli(.30, -1.16, 2.58, .20, .30, .62, -17); eli(.29, -1.46, 2.32, .20, .25, .28, -10, .20); eli(0, -1.50, 2.30, .30, .26, .42, 12, .20); eli(.35, -1.10, 2.10, .16, .34, .26, 24)
# cuello: base ancha y profunda, crinera angosta, garganta
con((0, -1.10, 2.72), (0, -1.80, 3.40), .47, .32, .60, .20); con((0, -1.80, 3.40), (0, -2.36, 3.96), .325, .235, .58, .14); con((0, -1.02, 3.12), (0, -1.78, 3.82), .17, .13, .72, .16); con((0, -1.78, 3.82), (0, -2.34, 4.24), .13, .11, .75, .12); con((0, -1.50, 2.62), (0, -2.22, 3.62), .24, .14, .8, .16)
# cabeza: cuña de perfil recto; frente plana, carretilla profunda, ollares
con((0, -2.49, 4.13), (0, -3.10, 3.655), .165, .098, .92, .05); con((.055, -2.52, 4.02), (.03, -3.02, 3.62), .135, .085, .9, .06); con((.055, -2.48, 3.88), (.02, -2.96, 3.58), .165, .066, .52, .06); eli(.075, -2.46, 3.90, .075, .20, .20, 0, .06); eli(0, -3.13, 3.60, .098, .105, .105, 40, .05); eli(0, -3.075, 3.505, .062, .090, .050, 40, .04); eli(.060, -3.165, 3.655, .046, .060, .046, 42, .03)
eli(.142, -2.665, 4.095, .040, .100, .050, 42, .04); eli(.120, -2.78, 3.93, .026, .17, .020, 42, .04)   # arco del ojo y hueso de la cara
# mano: codo, antebrazo, rodilla, caña, nudo, cuartilla
con((.38, -1.27, 2.10), (.415, -1.40, 1.50), .215, .125, .82, .12); con((.415, -1.40, 1.50), (.42, -1.415, 1.20), .125, .098, .95, .05); eli(.42, -1.435, 1.17, .098, .108, .135, 0, .05); con((.42, -1.40, 1.05), (.42, -1.335, .52), .072, .066, .9, .05); con((.42, -1.335, 1.05), (.42, -1.255, .50), .040, .044, .9, .04); eli(.42, -1.315, .42, .082, .098, .098, 0, .04); con((.42, -1.335, .40), (.42, -1.43, .20), .070, .078, 1., .04)
# pata: muslo, pierna, garrón, caña
con((.35, 1.18, 2.35), (.41, 1.38, 1.80), .33, .19, .66, .14); con((.41, 1.35, 1.86), (.42, 1.72, 1.40), .175, .095, .78, .08); eli(.27, 1.50, 2.30, .21, .24, .46, 8); con((.41, 1.50, 1.92), (.42, 1.90, 1.42), .085, .046, .8, .08); eli(.42, 1.80, 1.30, .088, .125, .150, -12, .05); con((.42, 1.90, 1.46), (.42, 1.87, 1.18), .050, .046, 1., .04); con((.42, 1.79, 1.20), (.42, 1.785, .52), .076, .070, .88, .05); con((.42, 1.875, 1.15), (.42, 1.865, .50), .042, .046, .9, .04); eli(.42, 1.81, .42, .085, .100, .100, 0, .04); con((.42, 1.79, .40), (.42, 1.70, .20), .072, .080, 1., .04)
con((0, 1.45, 3.02), (0, 1.76, 3.00), .11, .080, 1., .10); con((0, 1.76, 3.00), (0, 1.92, 2.72), .080, .055, 1., .06)   # maslo de la cola

def campo(P):
    P = P.copy(); P[:, 0] = np.abs(P[:, 0]); D = np.full(len(P), 9., np.float32); A = np.zeros(len(P), np.float32)
    def une(d, k): nonlocal D; h = np.clip(.5 + .5 * (D - d) / k, 0, 1); D = D * (1 - h) + d * h - k * h * (1 - h)
    for c, r, g, k in E:
        q = P - c; cs, sn = math.cos(g), math.sin(g); q = np.stack([q[:, 0], q[:, 1] * cs - q[:, 2] * sn, q[:, 1] * sn + q[:, 2] * cs], 1); a = np.linalg.norm(q / r, axis=1); b = np.linalg.norm(q / (r * r), axis=1) + 1e-6; une((a * (a - 1) / b).astype(np.float32), k)
    for a, b, ra, rb, ax, k in C:
        q = P - a; ba = b - a; t = np.clip(q @ ba / (ba @ ba), 0, 1); w = q - t[:, None] * ba; w[:, 0] /= ax; une(((np.linalg.norm(w, axis=1) - (ra + (rb - ra) * t)) * min(1, ax + .1)).astype(np.float32), k)
    # surcos: ollares, boca, ojo, canaleta de la oreja, línea del lomo
    def saca(c, r, k): nonlocal D; d = r - np.linalg.norm(P - V(*c), axis=1); h = np.clip(.5 - .5 * (D + -d) / k, 0, 1); D = np.maximum(D, d + 0) * h * 0 + np.where(d > D, D * 0 + np.maximum(D, d), D)
    saca((.078, -3.225, 3.665), .024, .02)
    return D
paso = .034; ej = [np.arange(a, b, paso, np.float32) for a, b in ((-1.0, 1.0), (-3.5, 2.3), (.10, 4.85))]; G = np.stack(np.meshgrid(*ej, indexing="ij"), -1).reshape(-1, 3); D = np.concatenate([campo(G[i:i + 400000]) for i in range(0, len(G), 400000)]).reshape([len(e) for e in ej])

# superficie: redes de superficie (un vértice por celda cruzada)
S = D < 0; nx, ny, nz = D.shape; off = np.array([(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]); val = np.stack([D[i:nx - 1 + i, j:ny - 1 + j, k:nz - 1 + k] for i, j, k in off], -1); cr = (val < 0).any(-1) & (val >= 0).any(-1); idx = -np.ones(cr.shape, int); cel = np.argwhere(cr); idx[cr] = np.arange(len(cel)); v8 = val[cr]; sm = np.zeros((len(cel), 3)); ct = np.zeros(len(cel))
for a in range(8):
    for b in range(a + 1, 8):
        if abs(off[a] - off[b]).sum() != 1: continue
        m = (v8[:, a] < 0) != (v8[:, b] < 0); t = v8[m, a] / (v8[m, a] - v8[m, b]); sm[m] += off[a] + (off[b] - off[a]) * t[:, None]; ct[m] += 1
ver = (cel + sm / ct[:, None]) * paso + [e[0] for e in ej]; car = []
for ax in range(3):
    b, c = [q for q in range(3) if q != ax]; s0 = np.take(S, range(S.shape[ax] - 1), ax); s1 = np.take(S, range(1, S.shape[ax]), ax)
    for p in np.argwhere(s0 != s1):
        if p[b] == 0 or p[c] == 0 or p[b] >= idx.shape[b] or p[c] >= idx.shape[c]: continue
        q = []
        for db, dc in ((1, 1), (0, 1), (0, 0), (1, 0)): u = p.copy(); u[b] -= db; u[c] -= dc; q.append(idx[tuple(u)])
        if min(q) < 0: continue
        car.append(q if (s0[tuple(p)] ^ (ax == 1)) else q[::-1])
print("red", len(ver), len(car))
me = bpy.data.meshes.new("caballo"); me.from_pydata(ver.tolist(), [], car); me.validate(); ob = bpy.data.objects.new("caballo", me); sc.collection.objects.link(ob); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
import bmesh
bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for _ in range(2): bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=.4, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bm.to_mesh(me); bm.free()
alta = np.array([v.co for v in me.vertices]); print("volumen esculpido", len(me.vertices), "vértices")
bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
me.remesh_voxel_size = .026; bpy.ops.object.voxel_remesh(); ob.data.transform(__import__('mathutils').Matrix.Scale(100, 4)); r = bpy.ops.object.quadriflow_remesh(target_faces=6600, use_mesh_symmetry=False, use_preserve_sharp=False, use_preserve_boundary=False); me = ob.data; me.transform(__import__('mathutils').Matrix.Scale(.01, 4)); print("remalla", r, len(me.vertices), len(me.polygons))
# vuelve a apoyar los puntos en la escultura
def proy(P, n=5):
    for _ in range(n):
        e = .01; d = campo(P); g = np.stack([campo(P + V(*(e * (i == j) for j in range(3)))) - campo(P - V(*(e * (i == j) for j in range(3)))) for i in range(3)], 1) / (2 * e); P = P - g * (d / np.maximum((g * g).sum(1), .3))[:, None] * .8
    return P
P = proy(np.array([v.co for v in me.vertices], float)); me.vertices.foreach_set("co", P.astype(np.float32).ravel()); me.update()

# ---------- cascos, ojos, crin y cola, y apero: piezas con su material ----------
piezas = {}   # nombre -> [verts, caras, uv por vértice, hueso fijo o None]
def pieza(m, v, f, uv, h=None): l = piezas.setdefault(m, [[], [], [], []]); b = len(l[0]); l[0] += [tuple(q) for q in v]; l[1] += [tuple(b + i for i in q) for q in f]; l[2] += [tuple(q) for q in uv]; l[3] += [h if not isinstance(h, list) else None] * len(v) if not isinstance(h, list) else h
def torno(m, an, seg, h=None):   # an: [(centro, ejeX, ejeY, u)]
    v, f, uv = [], [], []
    for i, (c, a, b, t) in enumerate(an):
        for j in range(seg + 1): w = j / seg * math.tau; v.append(c + a * math.cos(w) + b * math.sin(w)); uv.append((j / seg, t))
    for i in range(len(an) - 1):
        for j in range(seg): q = i * (seg + 1) + j; f.append((q, q + 1, q + seg + 2, q + seg + 1))
    pieza(m, v, f, uv, h)
for s in (-1, 1):
    for y, hue in ((-1.44, "FF"), (1.69, "FFB")):
        an = [(V(s * .42, y + .035, .235), V(.090, 0, 0), V(0, .098, .01), 1), (V(s * .42, y + .012, .20), V(.100, 0, 0), V(0, .112, .01), .85), (V(s * .42, y - .035, .02), V(.122, 0, 0), V(0, .148, 0), .1), (V(s * .42, y - .035, .0), V(.116, 0, 0), V(0, .140, 0), .02), (V(s * .42, y - .035, .01), V(.001, 0, 0), V(0, .001, 0), 0)]
        torno("casco", an, 14, hue + (".L" if s > 0 else ".R"))
    X = np.linspace(.4, .02, 200); q = X[int(np.argmax(campo(np.stack([X, np.full(200, -2.675), np.full(200, 4.085)], 1)) < 0))]; c = V(s * (q - .024), -2.675, 4.085)
    torno("ojo", [(c + V(s * .036 * math.sin(a), 0, 0), V(0, .044, -.036) * max(.01, math.cos(a)), V(0, .024, .030) * max(.01, math.cos(a)), .5 + a / math.pi) for a in np.linspace(-.3, math.pi / 2, 6)], 12, "Head")
    an = []   # oreja: cartucho abierto hacia adelante y afuera
    ba, pu = V(s * .100, -2.40, 4.26), V(s * .150, -2.50, 4.70); fr = un(V(s * .45, -1, .1)); la = un(np.cross(pu - ba, fr)); v, f, uv = [], [], []
    for i in range(9):
        t = i / 8; w = .078 * math.sin(math.pi * min(1, .20 + .80 * t) ** 1.15) ** .75 + .003; o = ba * (1 - t) + pu * t - fr * .035 * math.sin(math.pi * t)
        for capa in (0, 1):
            for j in range(7): a = (j / 6 - .5) * math.radians(250 - 130 * t); v.append(o + la * math.sin(a) * w * (1 - .16 * capa) - fr * (math.cos(a) * w * (1 - .16 * capa) * .8)); uv.append((.25 + .5 * capa, t))
    for i in range(8):
        for j in range(6): a = i * 14 + j; f += [(a, a + 1, a + 15, a + 14), (a + 8, a + 7, a + 21, a + 22)]
        a = i * 14; f += [(a + 7, a, a + 14, a + 21), (a + 6, a + 13, a + 27, a + 20)]
    if s < 0: f = [q[::-1] for q in f]
    pieza("oreja", v, f, uv, "Head")
g = np.random.default_rng(1867)
def mecha(raiz, d0, largo, ancho, cae, m="crin", grueso=.35, n=6, lado=None, hue=None, onda=.05):
    """Mechón: cinta gruesa que nace en la raíz, se curva por el peso y termina en punta."""
    p = raiz.copy(); d = un(d0); an = []; f1, f2 = g.uniform(0, 6, 2); hs = []
    for i in range(n + 1):
        t = i / n; w = ancho * (.65 + .9 * t * (1 - t) * 1.6) * (1 - t ** 3.5) + .003; dd = campo(p[None])[0]
        if m == "crin" and dd < ancho * grueso + .012 and p[1] < 1.2: gr_ = un(np.array([campo((p + V(*(.01 * (k == j) for j in range(3))))[None])[0] - campo((p - V(*(.01 * (k == j) for j in range(3))))[None])[0] for k in range(3)])); p = p + gr_ * (ancho * grueso + .012 - dd)
        e = un(np.cross(d, lado if lado is not None else V(1, 0, 0))); q = un(np.cross(e, d)); an.append((p.copy(), e * w, q * w * grueso, t)); hs.append(p.copy())
        d = un(d + V(0, 0, -cae) / n + V(math.sin(f1 + t * 5), math.cos(f2 + t * 4), 0) * onda); p = p + d * largo / n
    torno(m, an, 6, None if hue is None else hue)
cr = [V(0, -1.12, 3.24), V(0, -1.45, 3.55), V(0, -1.80, 3.90), V(0, -2.10, 4.17), V(0, -2.36, 4.33)]   # filo de la crinera
def filo(t): q = min(3, int(t * 4)); f = t * 4 - q; return cr[q] * (1 - f) + cr[q + 1] * f
for i in range(84):   # crin volcada a la derecha, con algún mechón del otro lado
    t = (i + g.uniform(-.3, .3)) / 83; t = min(1, max(0, t)); s = -1 if g.random() < .66 else 1; r_ = proy(filo(t)[None])[0] + V(0, .01, -.035); mecha(r_, V(s * .85, .12 + .1 * g.normal(), .55), g.uniform(.52, .78) * (1 - .25 * abs(t - .5)), g.uniform(.070, .100), 3.6, lado=V(0, 1, .3), grueso=.42)
for i in range(7): r_ = proy(V(g.uniform(-.06, .06), -2.44, 4.33)[None])[0] - V(0, 0, .02); mecha(r_, V(g.uniform(-.25, .25), -1, .45), g.uniform(.34, .50), g.uniform(.035, .05), 2.6, lado=V(1, 0, 0), grueso=.5)   # tuse
for i in range(46):   # cola
    t = g.random() ** 1.2; r_ = V(0, 1.64, 3.03) * (1 - t) + V(0, 1.91, 2.76) * t + V(*g.uniform(-.055, .055, 3)); a = g.uniform(0, math.tau); mecha(r_, V(.30 * math.cos(a), .75 + .2 * math.sin(a), .25 - .6 * t), g.uniform(1.75, 2.35) - .3 * t, g.uniform(.060, .095), 5.0, lado=V(math.sin(a), math.cos(a) * .3, 0), grueso=.5, n=9, onda=.035)
# cabezada y cabestro (cuero crudo), y recado completo
def cinta(P, w, gr, m="cuero", cerr=False, hue=None, nor=None):
    """Tira de cuero apoyada en el cuerpo."""
    P = np.array(P, float); v, f, uv = [], [], []; L = 0
    for i, p in enumerate(P):
        a = P[(i + 1) % len(P)] if cerr or i < len(P) - 1 else p; b = P[i - 1] if cerr or i > 0 else p; t = un(a - b); e = .01; n = np.array([campo((p + V(*(e * (k == j) for j in range(3))))[None])[0] - campo((p - V(*(e * (k == j) for j in range(3))))[None])[0] for k in range(3)]); n = un(n) if nor is None else nor; z = un(np.cross(t, n)); L += np.linalg.norm(p - b)
        for q, h in ((-1, 0), (-1, 1), (1, 1), (1, 0)): v.append(p + z * w * q + n * (gr * h)); uv.append((q * .5 + .5, L * 2))
    m_ = len(P); 
    for i in range(m_ if cerr else m_ - 1):
        for k in range(4): a, b = i * 4 + k, i * 4 + (k + 1) % 4; c, d = ((i + 1) % m_) * 4 + (k + 1) % 4, ((i + 1) % m_) * 4 + k; f.append((a, b, c, d))
    pieza(m, v, f, uv, hue)
def vuelta(c, n, R, k=22, sal=.006, arr=0.):   # corte del cuerpo por un plano: busca la piel desde el centro
    n = un(V(*n)); u = un(np.cross(n, V(0, 1, 0) if abs(n[1]) < .8 else V(0, 0, 1))); w = np.cross(n, u); out = []
    for i in range(k):
        d = u * math.cos(i / k * math.tau) + w * math.sin(i / k * math.tau); T = np.linspace(R, .02, 90)[:, None]; s = campo(V(*c) + T * d); j = int(np.argmax(s < 0)); out.append(V(*c) + d * (T[j, 0] + sal + arr * max(0, d[2]) ** .7))
    return out
cinta(vuelta((0, -2.93, 3.74), (0, -.75, -.66), .30), .017, .014, cerr=True, hue="Head"); cinta(vuelta((0, -2.50, 4.05), (0, -.80, -.45), .5), .016, .014, cerr=True, hue="Head")
for s in (-1, 1):
    a, b = V(s * .02, -2.93, 3.74), V(s * .02, -2.56, 3.98); P_ = []
    for t in np.linspace(0, 1, 7): c = a * (1 - t) + b * t; T = np.linspace(.4, .02, 90)[:, None]; k = campo(c + T * V(s, 0, 0)); P_.append(c + V(s, 0, 0) * (T[int(np.argmax(k < 0)), 0] + .006))
    cinta(P_, .015, .013, hue="Head")
torno("metal", [(V(0, -2.86, 3.545) + V(0, math.cos(a), math.sin(a)) * .042, V(.008, 0, 0), V(0, math.cos(a), math.sin(a)) * .008, a) for a in np.linspace(0, math.tau, 11)], 5, "Head")
def manta(m, y0, y1, baja, sal, gr, col, nu=16, nv=26, ondul=0.):   # paño tendido sobre el lomo
    v, f, uv = [], [], []; A = np.linspace(-1, 1, nv)
    for i, y in enumerate(np.linspace(y0, y1, nu)):
        for j, a in enumerate(A):
            ang = a * baja; d = V(math.sin(ang), 0, math.cos(ang)); c = V(0, y, 2.45); T = np.linspace(1.1, .1, 70)[:, None]; k = campo(c + T * d); rr = T[int(np.argmax(k < 0)), 0]; bor = 1 - (max(abs(a), abs(2 * i / (nu - 1) - 1))) ** 8; v.append(c + d * (rr + sal + (.115 * math.exp(-(ang / .42) ** 2) if m == "cojinillo" else 0) + gr * bor + ondul * g.normal())); uv.append((i / (nu - 1), j / (nv - 1)))
    for i in range(nu - 1):
        for j in range(nv - 1): q = i * nv + j; f.append((q, q + nv, q + nv + 1, q + 1))
    pieza(m, v, f, uv)
manta("manta", -1.02, .52, 1.75, .012, .020, 0); manta("carona", -.90, .38, 1.50, .035, .035, 0); manta("cojinillo", -.80, .26, 1.22, .075, .075, 0, 15, 24, .008)
def alto_en(x, y): z = np.linspace(3.7, 2.4, 260); return z[int(np.argmax(campo(np.stack([np.full(260, x), np.full(260, y), z], 1)) < 0))]
for s in (-1, 1): torno("carona", [(V(s * .15, y, alto_en(.15, y) + .085), V(.090 * q, 0, -s * .035 * q), V(0, 0, .070 * q), y) for y, q in ((-.86, .15), (-.84, .8), (-.65, 1), (-.27, 1), (.10, 1), (.30, .8), (.32, .15))], 10)   # bastos
cinta(vuelta((0, -.30, 2.45), (0, 1, 0), 1.2, 30, .012, .20), .075, .015, "cuero", True); cinta(vuelta((0, -.72, 2.40), (0, 1, 0), 1.2, 30, .012, .06), .060, .018, "cuero", True)
for s in (-1, 1):
    P_ = [V(s * .67, -.45, 2.95 - q * .125) + V(s * .02 * math.sin(q), 0, 0) for q in range(8)]; cinta(P_, .024, .014, nor=V(s, 0, 0)); c = V(s * .68, -.45, 1.985)   # corto: la rodilla del jinete queda doblada
    torno("madera", [(c + V(0, math.cos(a) * .10, math.sin(a) * .115), V(.034, 0, 0), V(0, math.cos(a), math.sin(a)) * .018, a) for a in np.linspace(0, math.tau, 15)], 6)

# ---------- pesos: el hueso rígido de cada pieza, o la mezcla de la malla vieja (por superficie más cercana) ----------
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
mv = vieja.data; mv.calc_loop_triangles(); W = vieja.matrix_world; vv = [W @ v.co for v in mv.vertices]; tri = [tuple(t.vertices) for t in mv.loop_triangles]; bv = BVHTree.FromPolygons(vv, tri); gn = {q.index: q.name for q in vieja.vertex_groups}; pes = [{gn[q.group]: q.weight for q in v.groups if q.weight > 1e-4} for v in mv.vertices]
hueso = {b.name: (np.array(arm.matrix_world @ b.head_local), np.array(arm.matrix_world @ b.tail_local)) for b in arm.data.bones}
def peso(p):
    c, n, i, d = bv.find_nearest(Vector(p)); t = tri[i]; b = barycentric_transform(c, *(vv[k] for k in t), Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))); o = {}
    for k, w in zip(t, b):
        for h, q in pes[k].items(): o[h] = o.get(h, 0) + max(0, w) * q
    return o
def cola(p, _=0): H = [f"Tail{i}" for i in range(1, 8)]; d = np.array([min(np.linalg.norm(p - (hueso[h][0] * (1 - t) + hueso[h][1] * t)) for t in (0, .5, 1)) for h in H]); w = np.exp(-(d - d.min()) / .12); return dict(zip(H, w / w.sum()))
def suaviza(L, car, n, veces):
    hs = sorted({h for l in L for h in l}); ih = {h: i for i, h in enumerate(hs)}; M = np.zeros((n, len(hs)))
    for i, l in enumerate(L):
        for h, w in l.items(): M[i, ih[h]] = w
    ar = np.array([(a, b) for f in car for a, b in zip(f, tuple(f[1:]) + (f[0],))]); gr = np.bincount(ar.ravel(), minlength=n)[:, None]
    for _ in range(veces): S_ = np.zeros_like(M); np.add.at(S_, ar[:, 0], M[ar[:, 1]]); np.add.at(S_, ar[:, 1], M[ar[:, 0]]); M = M * .5 + S_ / np.maximum(gr, 1) * .5
    return [{hs[j]: float(M[i, j]) for j in np.argsort(-M[i])[:4] if M[i, j] > .01} for i in range(n)]

# UV del cuerpo y horneado de posición y oclusión
bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
for p in me.polygons: p.use_smooth = True
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=.006, area_weight=.3); bpy.ops.object.mode_set(mode="OBJECT")
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.render.bake.margin = 8; vieja.hide_render = True
def hornea(nom, tipo, mu, lado=1024):
    im = bpy.data.images.new(nom, lado, lado, float_buffer=True, is_data=True); m = bpy.data.materials.new(nom); m.use_nodes = True; nt = m.node_tree; sal = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"); em = nt.nodes.new("ShaderNodeEmission"); t = nt.nodes.new("ShaderNodeTexImage"); t.image = im
    if tipo == "pos": q = nt.nodes.new("ShaderNodeNewGeometry"); nt.links.new(q.outputs["Position"], em.inputs[0])
    else: q = nt.nodes.new("ShaderNodeAmbientOcclusion"); q.samples = 16; q.inputs["Distance"].default_value = 1.1; nt.links.new(q.outputs["AO"], em.inputs[0])
    nt.links.new(em.outputs[0], sal.inputs[0]); nt.nodes.active = t; me.materials.clear(); me.materials.append(m); sc.cycles.samples = mu; bpy.ops.object.bake(type="EMIT"); a = np.empty(lado * lado * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(lado, lado, 4)[..., :3]
np.savez_compressed(os.path.join(TMP, "caballo_mapas.npz"), pos=hornea("pos", "pos", 1, 2048).astype(np.float32), ao=hornea("ao", "ao", 12)[..., 0].astype(np.float32))

# ---------- salida ----------
sal = {"nombres": list(hueso), "puntos": [round(float(x), 5) for a, b in hueso.values() for x in a], "partes": []}
def parte(nom, ve, no, uv, caras, L): 
    hs = sorted({h for l in L for h in l}); B = []; Q = []
    for l in L: o = sorted(l.items(), key=lambda q: -q[1])[:4]; t = sum(w for _, w in o); o += [(o[0][0], 0)] * (4 - len(o)); B += [hs.index(h) for h, _ in o]; Q += [round(w / t, 4) for _, w in o]
    sal["partes"].append(dict(nombre=nom, huesos=hs, v=[round(float(x), 5) for q in ve for x in q], n=[round(float(x), 4) for q in no for x in q], uv=[round(float(x), 5) for q in uv for x in q], t=[int(i) for f in caras for i in f], b=B, w=Q)); print(nom, len(ve), "vértices", len(caras), "triángulos")
P = np.array([v.co for v in me.vertices]); car = [tuple(p.vertices) for p in me.polygons]
L = [cola(p) if p[1] > 1.72 and p[2] > 2.5 else peso(p) for p in P]; L = suaviza(L, car, len(P), 5); me.calc_loop_triangles(); uvl = me.uv_layers.active.data; ma = {}; ve, no, uv, tt = [], [], [], []; Lw = []
for t in me.loop_triangles:
    f = []
    for l, i in zip(t.loops, t.vertices):
        k = (i, round(uvl[l].uv[0], 5), round(uvl[l].uv[1], 5))
        if k not in ma: ma[k] = len(ve); ve.append(P[i]); no.append(me.vertices[i].normal); uv.append(uvl[l].uv[:]); Lw.append(L[i])
        f.append(ma[k])
    tt.append(f)
parte("cuerpo", ve, no, uv, tt, Lw)
for nom, (v, f, u, h) in piezas.items():
    v = np.array(v); m = bpy.data.meshes.new(nom); m.from_pydata(v.tolist(), [], f); m.update(); N = np.zeros_like(v); K = {}
    m.calc_loop_triangles(); T = np.array([t.vertices[:] for t in m.loop_triangles]); fn = np.cross(v[T[:, 1]] - v[T[:, 0]], v[T[:, 2]] - v[T[:, 0]])
    for i, p in enumerate(np.round(v, 4)): K.setdefault(tuple(p), []).append(i)
    for q in range(3): np.add.at(N, T[:, q], fn)
    for l in K.values(): N[l] = N[l].sum(0)
    if nom == "cuero": L = [{h_: 1.} if h_ else peso(p) for h_, p in zip(h, v)]
    elif nom == "crin": L = [cola(p) if p[1] > 1.2 else None for p in v]; k7 = 7 * 7
    else: L = [{h_: 1.} if h_ else None for h_ in h]
    if nom == "crin":   # la crin sigue al cuello según dónde nace cada mechón
        H = ["Torso3", "Neck1", "Neck2", "Neck3", "Head"]; i = 0
        while i < len(v):
            j = i + (70 if v[i][1] > 1.2 else 49); rz = v[i:i + 7].mean(0)
            if v[i][1] <= 1.2:
                a = rz[1]; w = np.array([max(0, 1 - abs(a - c) / .40) for c in (-1.15, -1.62, -1.98, -2.32, -2.62)]) + 1e-4; w = w / w.sum(); L[i:j] = [dict(zip(H, map(float, w)))] * (j - i)
            i = j
    L = [l if l else {"Torso": .5, "Torso2": .5} for l in L]
    if nom in ("manta", "carona", "cojinillo"): L = [(lambda t: {"Torso": 1 - t, "Torso2": t})(float(np.clip((.1 - p[1]) / .8, 0, 1))) for p in v]
    if nom in ("cuero", "madera"): L = [l if any(q in l for q in ("Head",)) and len(l) == 1 else {"Torso": .4, "Torso2": .6} for l in L]
    parte(nom, v, un(N), u, T, L)
json.dump(sal, open(os.path.join(SAL, "caballo.json"), "w"), separators=(",", ":"))
# foto de control
me.materials.clear(); COL = dict(oreja=(.30, .13, .055), crin=(.03, .02, .015), casco=(.05, .04, .03), ojo=(.01, .006, .004), cuero=(.16, .08, .04), metal=(.4, .4, .4), manta=(.35, .05, .04), carona=(.12, .06, .03), cojinillo=(.55, .48, .36), madera=(.2, .11, .05))
def mt(c): m = bpy.data.materials.new("c"); m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs[0].default_value = (*c, 1); b.inputs["Roughness"].default_value = .55; return m
me.materials.append(mt((.30, .13, .055)))
for q in sal["partes"][1:]:
    m = bpy.data.meshes.new(q["nombre"]); m.from_pydata(np.array(q["v"]).reshape(-1, 3).tolist(), [], np.array(q["t"]).reshape(-1, 3).tolist()); m.normals_split_custom_set_from_vertices(np.array(q["n"]).reshape(-1, 3).tolist()); m.materials.append(mt(COL[q["nombre"]])); sc.collection.objects.link(bpy.data.objects.new(q["nombre"], m))
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"; su = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); su.data.energy = 4; su.rotation_euler = (.7, .45, .4); sc.collection.objects.link(su); w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .6, .68, 1)
sc.render.engine = "BLENDER_EEVEE"; sc.render.resolution_x = 900; sc.render.resolution_y = 760; sc.eevee.taa_render_samples = 16
def foto(n, d, c, e): d = Vector(d).normalized(); cam.data.ortho_scale = e; cam.location = Vector(c) + d * 20; cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = os.path.join(TMP, f"cab_{n}.png"); bpy.ops.render.render(write_still=True)
foto("apero", (.85, -.6, .5), (0, -.4, 2.4), 6.6)
for o in sc.objects:
    if o.name.split(".")[0] in ("cuero", "metal", "manta", "carona", "cojinillo", "madera"): o.hide_render = True
foto("lado", (1, 0, .04), (0, -.4, 2.4), 6.6); foto("tres", (.75, -1, .35), (0, -.4, 2.4), 6.2); foto("cara", (.8, -.75, .15), (0, -2.4, 3.8), 2.2)
