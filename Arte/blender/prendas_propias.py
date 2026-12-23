"""Prendas y pelo propios (hechos por código, sin nada de terceros salvo tramas CC0 de Poly Haven) para los personajes de cc_base.py:
bombacha, faja, tirador, facón, pañuelo, sombrero de ala, kepí, y pelo, bigote y barba en tiras con transparencia.
Cada función devuelve las piezas ya pesadas; las texturas van a Assets/Resources/Personajes/<Nombre>_<pieza>.png."""
import math, random, bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree

TELA = "D:/Unity/Descargas/terceros/telas_polyhaven/rough_linen_Diffuse_1k.png"
TEXTURAS = "D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes"


def _s(x):
    x = min(1.0, max(0.0, x)); return x * x * (3 - 2 * x)


# ---------- texturas ----------
def _guardar(px, nombre):
    h, w = px.shape[:2]
    im = bpy.data.images.new(nombre, w, h, alpha=True); im.alpha_mode = 'STRAIGHT'
    im.pixels.foreach_set(np.clip(px, 0, 1).astype(np.float32).ravel())
    im.filepath_raw = f"{TEXTURAS}/{nombre}.png"; im.file_format = 'PNG'; im.save()
    return im


def _material(nombre, px):
    m = bpy.data.materials.new(nombre); m.use_nodes = True; nt = m.node_tree
    i = nt.nodes.new("ShaderNodeTexImage"); i.image = _guardar(px, nombre)
    nt.links.new(i.outputs[0], next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED').inputs["Base Color"])
    return m


def _ruido(lado, celdas, semilla):
    """Ruido suave que se repite, entre 0 y 1."""
    g = np.random.default_rng(semilla).random((celdas, celdas))
    t = np.arange(lado) * celdas / lado; i = t.astype(int); f = t - i; f = f * f * (3 - 2 * f); j = (i + 1) % celdas
    a = g[np.ix_(i, i)] * (1 - f)[None] + g[np.ix_(i, j)] * f[None]; b = g[np.ix_(j, i)] * (1 - f)[None] + g[np.ix_(j, j)] * f[None]
    return a * (1 - f)[:, None] + b * f[:, None]


def tela(nombre, color, lado=1024, trama=0.6, mugre=0.35, repite=3, franjas=None, semilla=1):
    """Tela gastada: trama de lino real, manchas y desteñido. franjas: [(v0, v1, color)] a lo largo de la prenda."""
    im = bpy.data.images.load(TELA, check_existing=True); w, h = im.size
    p = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(p); luz = p.reshape(h, w, 4)[:, :, :3].mean(axis=2); luz /= luz.mean()
    ix = np.arange(lado) * repite * w // lado % w
    k = 1 + (luz[np.ix_(ix, ix)] - 1) * trama
    base = np.ones((lado, lado, 3), np.float32) * np.asarray(color, np.float32)
    for v0, v1, c in franjas or (): base[int(v0 * lado):int(v1 * lado)] = c
    m = _ruido(lado, 5, semilla) * 0.6 + _ruido(lado, 17, semilla + 1) * 0.4
    sucio = np.clip((m - 0.5) * 2.4, 0, 1)[:, :, None] * mugre
    base = base * (1 - sucio) + base.mean() * np.array([0.72, 0.58, 0.42]) * sucio
    px = np.ones((lado, lado, 4), np.float32); px[:, :, :3] = base * k[:, :, None] * (0.88 + 0.24 * _ruido(lado, 9, semilla + 2))[:, :, None]
    return _material(nombre, px)


# ---------- mallas ----------
def _pieza(nombre, filas, mat, cerrada=True, grosor=0.0, uv=(1.0, 1.0)):
    """Malla de una grilla de puntos (filas de igual largo), con uv de 0 a 1."""
    bm = bmesh.new(); lu = bm.loops.layers.uv.new("UVMap")
    V = [[bm.verts.new(p) for p in f] for f in filas]; n = len(V[0]); m = len(V)
    for j in range(m - 1):
        for i in range(n if cerrada else n - 1):
            k = (i + 1) % n
            f = bm.faces.new((V[j][i], V[j][k], V[j + 1][k], V[j + 1][i])); f.smooth = True
            for l, (a, b) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))): l[lu].uv = (a / n * uv[0], b / (m - 1) * uv[1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(nombre); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(nombre, me); bpy.context.collection.objects.link(o)
    if grosor:
        s = o.modifiers.new("g", 'SOLIDIFY'); s.thickness = grosor; s.offset = 1.0
        with bpy.context.temp_override(object=o, active_object=o): bpy.ops.object.modifier_apply(modifier="g")
    return o


def rigido(o, hueso):
    o.vertex_groups.clear(); o.vertex_groups.new(name=hueso).add(list(range(len(o.data.vertices))), 1.0, 'REPLACE'); return o


def pesos_cercanos(o, fuentes, vecinos=8):
    """Copia los pesos de la ropa o la piel más cercana (sin brazos ni manos)."""
    pts = [(f, v) for f in fuentes for v in f.data.vertices if v.groups]
    kd = KDTree(len(pts))
    for i, (f, v) in enumerate(pts): kd.insert(v.co, i)
    kd.balance(); nm = {f: {g.index: g.name for g in f.vertex_groups} for f in fuentes}
    for v in o.data.vertices:
        t = {}
        for co, i, d in kd.find_n(v.co, vecinos):
            f, w = pts[i]
            for g in w.groups:
                h = nm[f][g.group]
                if h.startswith(("UpperArm", "LowerArm", "Hand", "Thumb", "Index", "Middle", "Ring", "Pinky")): h = "Chest"
                t[h] = t.get(h, 0) + g.weight / (d + 0.01)
        t = sorted(t.items(), key=lambda e: -e[1])[:4]; s = sum(x for _, x in t)
        for h, x in t: (o.vertex_groups.get(h) or o.vertex_groups.new(name=h)).add([v.index], x / s, 'REPLACE')
    return o


def camisa(cuerpo, nuestro, nombre, color, manga=0.42, suelta=0.020):
    """Camisa de trabajo arremangada: sale del torso y los brazos del propio cuerpo, alisada y separada de la piel, metida en la faja.
    Con cuello volcado, tapeta con botones y vuelta en el puño. manga: hasta qué parte del antebrazo llega."""
    B = nuestro.data.bones; zc = B["Hips"].head_local.z + 0.045; zn = B["Neck"].head_local.z + 0.022
    nm = {g.index: g.name for g in cuerpo.vertex_groups}
    bc = bmesh.new(); bc.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bc, faces=bc.faces[:]); capa = bc.verts.layers.deform.active
    def antebrazo(p):
        s = "R" if p.x > 0 else "L"; b = B["LowerArm_" + s]; d = b.tail_local - b.head_local; return (p - b.head_local).dot(d) / d.length_squared
    def va(f):
        c = f.calc_center_median(); w = {}
        for v in f.verts:
            for g, x in v[capa].items(): w[nm[g]] = w.get(nm[g], 0) + x
        if not w: return False
        h = max(w, key=w.get)
        if h.startswith(("Hand", "Head", "UpperLeg", "LowerLeg", "Foot", "Toes", "Thumb", "Index", "Middle", "Ring", "Pinky")): return False
        if h.startswith("LowerArm"): return antebrazo(c) < manga
        if h.startswith("UpperArm"): return True
        return zc < c.z < zn + 0.10 * max(0, c.y - B["Neck"].head_local.y)
    bmesh.ops.delete(bc, geom=[f for f in bc.faces if not va(f)], context='FACES'); bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS')
    bmesh.ops.remove_doubles(bc, verts=bc.verts[:], dist=0.0005)
    for _ in range(14):          # el borde del cuello queda parejo, sin dientes
        nue = {}
        for v in bc.verts:
            if v.is_boundary and v.co.z > zn - 0.06:
                ve = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
                if len(ve) == 2: nue[v] = v.co * 0.4 + (ve[0].co + ve[1].co) * 0.3
        for v, q in nue.items(): v.co = q
    if len(bc.faces) < 6000: bmesh.ops.subdivide_edges(bc, edges=bc.edges[:], cuts=1, use_grid_fill=True, smooth=0.6)
    for _ in range(34): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)      # sin músculos
    # la tela cuelga recta desde el pecho: no sigue el hueco de abajo de los pectorales ni el del esternón
    torso = lambda v: sum(x for g, x in v[capa].items() if nm[g].startswith(("UpperArm", "LowerArm", "Shoulder"))) < 0.25
    frente = sorted((v for v in bc.verts if torso(v) and v.co.y < B["Spine"].head_local.y - 0.03), key=lambda v: -v.co.z); kf = KDTree(len(frente)); y0f = [v.co.y for v in frente]
    for i, v in enumerate(frente): kf.insert(Vector((v.co.x * 0.45, 0, v.co.z)), i)
    kf.balance()
    for v, y in zip(frente, y0f):
        cerca = [y0f[i] + 0.30 * d for c_, i, d in kf.find_range(Vector((v.co.x * 0.45, 0, v.co.z)), 0.14) if frente[i].co.z > v.co.z - 0.03]
        borde = _s((0.15 - abs(v.co.x)) / 0.04) * _s((zn - 0.03 - v.co.z) / 0.05); v.co.y = y + (min(cerca + [y]) - y) * borde
    for _ in range(6): bmesh.ops.smooth_vert(bc, verts=[v for v in frente if not v.is_boundary], factor=0.5, use_axis_x=False, use_axis_y=True, use_axis_z=False)
    bc.normal_update(); nuevas = {}; ys = B["Spine"].head_local.y
    for v in bc.verts:
        p = v.co; s = 1 if p.x > 0 else -1; L = "R" if s > 0 else "L"
        brazo = sum(x for g, x in v[capa].items() if nm[g].startswith(("UpperArm", "LowerArm")))
        an = math.atan2(p.y - ys, p.x); baja = _s((zc + 0.22 - p.z) / 0.20) * (1 - _s((zc + 0.045 - p.z) / 0.04))
        r = 0.016 + suelta * (0.5 + 0.9 * baja) * (1 - 0.5 * _s((p.z - zn + 0.06) / 0.05))
        pli = (0.6 * math.sin(an * 11 + p.z * 9) + 0.4 * math.sin(an * 23 - p.z * 14)) * 0.0065 * (0.35 + baja) * (1 - brazo)
        if brazo > 0:
            t = antebrazo(p); codo = math.exp(-(t / 0.28) ** 2); r += (0.004 * codo - suelta * 0.25) * brazo
            pli += brazo * (0.0025 + 0.003 * codo) * math.sin(p.z * 120 + 3 * math.sin(p.y * 40 + s)) + brazo * 0.003 * math.sin(p.y * 90 + p.z * 25)
        q = p + v.normal * (r + pli); q.z -= 0.022 * baja * (1 - brazo); nuevas[v] = q
    for v, q in nuevas.items(): v.co = q
    for _ in range(2): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.3, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    # el borde del escote se cose a la base del cuello volcado: sin dientes y sin luz entre la camisa y el cuello
    n0 = B["Neck"].head_local; cu = [v.co for v in cuerpo.data.vertices if n0.z < v.co.z < n0.z + 0.07 and abs(v.co.x) < 0.09]
    x0, x1, y0, y1 = min(p.x for p in cu), max(p.x for p in cu), min(p.y for p in cu), max(p.y for p in cu); cn = Vector(((x0 + x1) / 2, (y0 + y1) / 2, n0.z)); rn = ((x1 - x0) / 2 + 0.014, (y1 - y0) / 2 + 0.014)
    borde = [v for v in bc.verts if v.is_boundary and v.co.z > zn - 0.06 and abs(v.co.x - cn.x) < 0.14]
    for v in borde: a = math.atan2((v.co.y - cn.y) / rn[1], (v.co.x - cn.x) / rn[0]); v.co = Vector((cn.x + rn[0] * math.cos(a), cn.y + rn[1] * math.sin(a), cn.z - 0.004 + 0.022 * math.sin(a)))
    cerca = set(borde)
    for _ in range(5): cerca |= {e.other_vert(v) for v in cerca for e in v.link_edges}
    for _ in range(10): bmesh.ops.smooth_vert(bc, verts=[v for v in cerca if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    lu = bc.loops.layers.uv.active or bc.loops.layers.uv.new("UVMap"); bc.normal_update()
    for f in bc.faces:
        f.smooth = True; f.material_index = 0; n = f.normal; k = 1.6
        for l in f.loops: c = l.vert.co; l[lu].uv = (c.y * k, c.z * k) if abs(n.x) > abs(n.y) else (c.x * k + 0.37, c.z * k)
    me = bpy.data.meshes.new("saco_ropamed"); bc.to_mesh(me); bc.free(); me.materials.clear(); mat = tela(f"{nombre}_ropamed", color, semilla=17, mugre=0.4); me.materials.append(mat)
    o = bpy.data.objects.new("saco_ropamed", me); bpy.context.collection.objects.link(o)
    for g in cuerpo.vertex_groups: o.vertex_groups.new(name=g.name)
    bm = bmesh.new(); bm.from_mesh(me); arbol = BVHTree.FromBMesh(bm); bm.free(); extra = []
    # vuelta del puño
    for L, s in (("R", 1), ("L", -1)):
        b = B["LowerArm_" + L]; d = b.tail_local - b.head_local; d1 = d.normalized(); u = d1.cross(Vector((0, 1, 0))).normalized(); w = d1.cross(u); filas = []
        for t, e in ((manga - 0.20, 0.001), (manga - 0.19, 0.005), (manga - 0.12, 0.007), (manga - 0.02, 0.006), (manga + 0.01, 0.004), (manga + 0.005, -0.004), (manga - 0.06, -0.006)):
            c = b.head_local + d * t; fila = []
            for i in range(28):
                q = 2 * math.pi * i / 28; dr = u * math.cos(q) + w * math.sin(q); c1 = b.head_local + d * (manga - 0.09); h = arbol.ray_cast(c1, dr, 0.15); R = (h[0] - c1).length if h[0] else 0.05
                fila.append(c + dr * (R + e + 0.0015 * math.sin(q * 5 + t * 40)))
            filas.append(fila)
        extra.append(_pieza("puno", filas, mat, uv=(0.5, 0.15)))
    # cuello volcado
    n0 = B["Neck"].head_local; cu = [v.co for v in cuerpo.data.vertices if n0.z < v.co.z < n0.z + 0.07 and abs(v.co.x) < 0.09]
    x0, x1, y0, y1 = min(p.x for p in cu), max(p.x for p in cu), min(p.y for p in cu), max(p.y for p in cu); c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, n0.z)); rx, ry = (x1 - x0) / 2, (y1 - y0) / 2
    filas = []
    for e, z, k in ((0.012, -0.012, 0), (0.022, 0.006, 0), (0.030, 0.024, 0), (0.034, 0.028, 0), (0.039, 0.025, 0.2), (0.049, 0.010, 0.6), (0.059, -0.008, 1)):
        fila = []
        for i in range(41):
            a = -math.pi / 2 + 0.30 + (2 * math.pi - 0.60) * i / 40; at = math.sin(a); punta = _s((abs(i - 20) - 14) / 6)
            fila.append(Vector((c.x + (rx + e + 0.022 * k * punta) * math.cos(a) , c.y + (ry + e + 0.012 * k * punta) * at, c.z + z + 0.022 * at - 0.045 * k * punta)))
        filas.append(fila)
    extra.append(_pieza("cuello", filas, mat, cerrada=False, uv=(0.8, 0.12)))
    # tapeta y botones
    filas = []; bot = _metal(f"{nombre}_boton", (0.50, 0.45, 0.36)); zs = [zn - 0.03 - (zn - 0.03 - zc - 0.05) * i / 24 for i in range(25)]
    for z in zs:
        fila = []
        for x, e in ((-0.016, 0.0005), (-0.014, 0.003), (0, 0.0035), (0.014, 0.003), (0.016, 0.0005)):
            h = arbol.ray_cast(Vector((c.x + x, -0.7, z)), Vector((0, 1, 0))); fila.append(Vector((c.x + x, (h[0].y if h[0] else -0.1) - e, z)))
        filas.append(fila)
    extra.append(_pieza("tapeta", filas, mat, cerrada=False, uv=(0.05, 0.6)))
    for i in range(3, 25, 5):
        p = filas[i][2]; an = lambda r, h: [p + Vector((r * math.cos(q), -h, r * math.sin(q))) for q in (2 * math.pi * j / 10 for j in range(10))]
        extra.append(_pieza("boton", [an(0.0055, 0), an(0.0055, 0.0025), an(0.0005, 0.003)], bot))
    for e in extra: pesos_cercanos(e, [o], 4) if e.name[:4] != "puno" else _pesos_copia(e, o)
    print("PROPIA camisa", len(me.polygons)); return _unir([o] + extra, "saco_ropamed")


def _pesos_copia(o, fuente, vecinos=6):
    kd = KDTree(len(fuente.data.vertices)); nm = {g.index: g.name for g in fuente.vertex_groups}
    for v in fuente.data.vertices: kd.insert(v.co, v.index)
    kd.balance()
    for v in o.data.vertices:
        t = {}
        for co, i, d in kd.find_n(v.co, vecinos):
            for g in fuente.data.vertices[i].groups: t[nm[g.group]] = t.get(nm[g.group], 0) + g.weight
        t = sorted(t.items(), key=lambda e: -e[1])[:4]; s = sum(x for _, x in t)
        for h, x in t: (o.vertex_groups.get(h) or o.vertex_groups.new(name=h)).add([v.index], x / s, 'REPLACE')


def chapa(ropas, nombre, z, y_lado=-1):
    """Chapa de bronce donde se cruzan los correajes."""
    bm = bmesh.new()
    for o in ropas: bm.from_mesh(o.data)
    arbol = BVHTree.FromBMesh(bm); bm.free(); h = arbol.ray_cast(Vector((0, y_lado * 0.7, z)), Vector((0, -y_lado, 0)))
    if h[0] is None: return []
    p = h[0]; m = _metal(f"{nombre}_bronce", (0.58, 0.44, 0.20)); an = lambda k, e: [p + Vector((0.026 * k * math.cos(q), y_lado * e, 0.036 * k * math.sin(q))) for q in (2 * math.pi * j / 24 for j in range(24))]
    o = _pieza("chapa_propia", [an(1, -0.004), an(1, 0.004), an(0.88, 0.0055), an(0.84, 0.004), an(0.4, 0.0065), an(0.01, 0.007)], m); return [pesos_cercanos(o, ropas)]


def facciones(cuerpo, cab, golpes):
    """Cambia la cara sin tocar los ojos. golpes: [(x, z desde el ojo, radio x, radio z, empuje (x afuera, y, z))] solo sobre la cabeza, simétrico."""
    nm = {g.index: g.name for g in cuerpo.vertex_groups}
    for v in cuerpo.data.vertices:
        if not v.groups or nm[max(v.groups, key=lambda g: g.weight).group] not in ("Head", "Neck") or v.co.y > cab.c.y + 0.03: continue
        x = v.co.x - cab.c.x; z = v.co.z - cab.ojo.z; s = 1 if x > 0 else -1; d = Vector()
        ojos = 1 - math.exp(-(((abs(x) - 0.032) / 0.022) ** 2 + (z / 0.014) ** 2))
        for gx, gz, sx, sz, (ex, ey, ez) in golpes:
            k = math.exp(-(((abs(x) - gx) / sx) ** 2 + ((z - gz) / sz) ** 2)); d += Vector((s * ex * min(1, abs(x) / 0.006), ey, ez)) * k
        v.co += d * ojos * _s((cab.c.y + 0.03 - v.co.y) / 0.05)
    cuerpo.data.update()


class Contorno:
    """Radio exterior del torso vestido, por ángulo y altura."""
    def __init__(self, nuestro, piezas, na=64, dz=0.012):
        self.eje = nuestro.data.bones["Spine"].head_local.copy(); self.na, self.dz, self.m = na, dz, {}
        for o in piezas:
            nm = {g.index: g.name for g in o.vertex_groups}
            for v in o.data.vertices:
                if sum(g.weight for g in v.groups if nm[g.group].startswith(("UpperArm", "LowerArm", "Hand", "Shoulder"))) > 0.3: continue
                a, r = self.polar(v.co); k = (a, int(v.co.z // dz)); self.m[k] = max(self.m.get(k, 0), r)
    def polar(self, p):
        x, y = p.x - self.eje.x, p.y - self.eje.y
        return int((math.atan2(y, x) + math.pi) / (2 * math.pi) * self.na) % self.na, math.hypot(x, y)
    def radio(self, a, z):
        k = int(z // self.dz)
        return max((self.m.get(((a + i) % self.na, k + j), 0) for i in (-2, -1, 0, 1, 2) for j in (-1, 0, 1)), default=0) or 0.15
    def anillo(self, z, aire, ancho=0):
        R = [self.radio(a, z) for a in range(self.na)]
        for _ in range(3): R = [max(R[a], (R[a - 1] + R[a] + R[(a + 1) % self.na]) / 3) for a in range(self.na)]
        return [self.punto(a + 0.5, z, R[a] + aire) for a in range(self.na)]
    def punto(self, a, z, r):
        t = a / self.na * 2 * math.pi - math.pi
        return Vector((self.eje.x + r * math.cos(t), self.eje.y + r * math.sin(t), z))


def bombacha(cuerpo, nuestro, nombre, color, z_abajo=0.36, suelta=0.045):
    """Bombacha de campo: sale de las piernas del propio cuerpo, separada de la piel, abolsada en la rodilla y fruncida dentro de la bota."""
    B = nuestro.data.bones; zc = B["Hips"].head_local.z + 0.11; zk = B["LowerLeg_R"].head_local.z; ze = B["UpperLeg_R"].head_local.z - 0.09
    nm = {g.index: g.name for g in cuerpo.vertex_groups}; xm = B["Hips"].head_local.x
    bc = bmesh.new(); bc.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bc, faces=bc.faces[:])
    capa = bc.verts.layers.deform.active
    pierna = lambda v: sum(w for g, w in v[capa].items() if nm[g].startswith(("Hips", "UpperLeg", "LowerLeg", "Spine", "Foot"))) > 0.5
    bmesh.ops.delete(bc, geom=[f for f in bc.faces if not all(pierna(v) for v in f.verts) or not z_abajo < f.calc_center_median().z < zc], context='FACES')
    bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS')
    bmesh.ops.remove_doubles(bc, verts=bc.verts[:], dist=0.0005)
    if len(bc.faces) < 6000: bmesh.ops.subdivide_edges(bc, edges=bc.edges[:], cuts=1, use_grid_fill=True, smooth=0.6)
    bc.normal_update()
    lu = bc.loops.layers.uv.active or bc.loops.layers.uv.new("UVMap")
    for _ in range(22): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True)
    bc.normal_update(); nuevas = {}
    for v in bc.verts:
        z = v.co.z; s = 1 if v.co.x > xm else -1
        b = B["UpperLeg_R" if s > 0 else "UpperLeg_L"] if z > zk else B["LowerLeg_R" if s > 0 else "LowerLeg_L"]
        a, c = b.head_local, b.tail_local; eje = a + (c - a) * min(1, max(0, (z - a.z) / (c.z - a.z)))
        an = math.atan2(v.co.y - eje.y, v.co.x - eje.x)
        baja = _s((zc - 0.03 - z) / 0.22); bolsa = math.exp(-((z - (zk - 0.015)) / 0.13) ** 2)
        junta = _s((z_abajo + 0.045 - z) / 0.045)
        r = 0.017 + (suelta * 0.55 * baja + suelta * 0.75 * bolsa) * (1 - junta)
        pliegue = (math.sin(an * 7 + z * 5) * 0.5 + math.sin(an * 13 - z * 11 + s) * 0.3) * 0.010 * max(baja * 0.6, bolsa)
        horiz = math.sin(z * 95 + math.sin(an * 2) * 2.0) * 0.004 * bolsa
        n = Vector((v.normal.x, v.normal.y, v.normal.z * 0.3)); n = n.normalized() if n.length > 0.1 else v.normal
        p = v.co + n * (r + pliegue + horiz)
        # abolsada: la tela de encima de la bota cae
        p.z -= 0.020 * bolsa * (1 - junta)
        if z < ze: p.x = xm + s * max((p.x - xm) * s, 0.004)          # las dos piernas no se cruzan
        nuevas[v] = p
    for v, p in nuevas.items(): v.co = p
    for _ in range(3): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    for f in bc.faces:
        f.smooth = True; f.material_index = 0; cx = f.calc_center_median(); s = 1 if cx.x > 0 else -1
        for l in f.loops:
            u = math.atan2(l.vert.co.y, l.vert.co.x - s * 0.1) / (2 * math.pi) + 0.5
            u0 = math.atan2(cx.y, cx.x - s * 0.1) / (2 * math.pi) + 0.5
            if u - u0 > 0.5: u -= 1
            elif u0 - u > 0.5: u += 1
            l[lu].uv = (u, l.vert.co.z)
    me = bpy.data.meshes.new("pollera_ropaabajo"); bc.to_mesh(me); bc.free(); me.materials.clear()
    me.materials.append(tela(f"{nombre}_ropaabajo", color, semilla=11, mugre=0.45))
    o = bpy.data.objects.new("pollera_ropaabajo", me); bpy.context.collection.objects.link(o)
    for g in cuerpo.vertex_groups: o.vertex_groups.new(name=g.name)          # los pesos de la piel vienen con la malla
    print("PROPIA bombacha", len(me.polygons)); return o


def faja_y_tirador(nuestro, ropas, nombre, color, z=None):
    """Faja de lana dando vueltas, tirador de cuero con monedas y hebilla, y el facón atravesado atrás."""
    c = Contorno(nuestro, ropas); z = z or nuestro.data.bones["Hips"].head_local.z + 0.075; sal = []
    alto = 0.115; nz = 14
    filas = [c.anillo(z - alto / 2 + alto * j / (nz - 1), 0.007 + 0.0035 * math.sin(j / (nz - 1) * math.pi * 6) + 0.004 * math.sin(j / (nz - 1) * math.pi)) for j in range(nz)]
    base = Contorno(nuestro, ropas)
    filas = [c.anillo(z - alto / 2 - 0.006, 0.001)] + filas + [c.anillo(z + alto / 2 + 0.006, 0.001)]
    sal.append(_pieza("faja_p", filas, tela(f"{nombre}_faja", color, trama=0.9, repite=4, mugre=0.25, semilla=5), uv=(3, 0.5)))
    cuero = _cuero(f"{nombre}_cuero", (0.24, 0.14, 0.08)); plata = _metal(f"{nombre}_plata", (0.62, 0.60, 0.55))
    ct = 0.056
    filas = [c.anillo(z - ct / 2 + ct * j / 3, a) for j, a in enumerate((0.014, 0.0175, 0.0175, 0.014))]
    sal.append(_pieza("tirador_p", filas, cuero, uv=(4, 0.3)))
    frente = c.na // 4          # -Y
    R = lambda a, zz, e: c.punto(a + 0.5, zz, max(c.radio(int(a + i) % c.na, zz) for i in (-1, 0, 1)) + e)
    def disco(cen, nor, radio, gr=0.003, lados=14, mat=plata, nom="moneda"):
        u = nor.cross(Vector((0, 0, 1))).normalized(); w = nor.cross(u)
        an = lambda r, h: [cen + (u * math.cos(t) + w * math.sin(t)) * r + nor * h for t in (2 * math.pi * i / lados for i in range(lados))]
        return _pieza(nom, [an(radio, 0), an(radio, gr), an(radio * 0.75, gr * 1.5), an(0.0005, gr * 1.3)], mat)
    for d in (-13, -10.5, -8, -5.5, 5.5, 8, 10.5, 13):
        p = R(frente + d, z, 0.017); n = Vector((p.x - c.eje.x, p.y - c.eje.y, 0)).normalized(); sal.append(disco(p, n, 0.0125))
    p = R(frente, z, 0.018); n = Vector((0, -1, 0)); sal.append(disco(p, n, 0.030, 0.005, 20, nom="rastra"))
    for s in (-1, 1): sal.append(disco(R(frente + s * 3, z, 0.017), Vector((s * 0.25, -1, 0)).normalized(), 0.016))
    # facón: atravesado en la espalda, con el cabo hacia la mano derecha
    atras = c.na * 3 // 4; q = R(atras, z, 0.030); d = Vector((0.93, 0, 0.36)).normalized()
    def vaina(a0, a1, r0, r1, mat, nom):
        filas = []
        for j in range(9):
            t = j / 8; k = a0 + (a1 - a0) * t; r = r0 + (r1 - r0) * t; cen = q + d * k + Vector((0, 0.018 - 0.9 * k * k, 0)); w = d.cross(Vector((0, 1, 0)))
            filas.append([cen + w * math.cos(x) * r + Vector((0, 1, 0)) * math.sin(x) * r * 0.42 for x in (2 * math.pi * i / 12 for i in range(12))])
        filas = [[sum(filas[0], Vector()) / 12 for _ in range(12)]] + filas + [[sum(filas[-1], Vector()) / 12 for _ in range(12)]]
        filas[0] = [p0 + (x - p0) * 0.02 for p0, x in zip(filas[0], filas[1])]; filas[-1] = [p0 + (x - p0) * 0.02 for p0, x in zip(filas[-1], filas[-2])]
        return _pieza(nom, filas, mat)
    sal += [vaina(-0.17, 0.045, 0.010, 0.019, cuero, "vaina"), vaina(-0.19, -0.155, 0.0095, 0.012, plata, "puntera_v"),
            vaina(0.045, 0.060, 0.023, 0.023, plata, "guarda"), vaina(0.060, 0.155, 0.012, 0.015, plata, "cabo")]
    # cada pieza rígida sigue al punto del cinto donde está prendida
    for o in sal[:2]: pesos_cercanos(o, ropas)
    for o in sal[2:]: rigido(o, "Hips")
    for o in sal[:2]:
        o.vertex_groups.clear(); hs, sp = o.vertex_groups.new(name="Hips"), o.vertex_groups.new(name="Spine")
        for v in o.data.vertices:
            k = _s((v.co.z - z - 0.02) / 0.08) * 0.6; hs.add([v.index], 1 - k, 'REPLACE'); sp.add([v.index], k, 'REPLACE')
    print("PROPIA faja, tirador y facón"); return [_unir(sal, "cinto_propio")]


def cinto(nuestro, ropas, nombre, color=(0.20, 0.115, 0.065), z=None):
    """Cinto de cuero liso con hebilla de hierro y la punta que sobra pasada por la presilla."""
    c = Contorno(nuestro, ropas); z = z or nuestro.data.bones["Hips"].head_local.z + 0.062; sal = []
    cuero = _cuero(f"{nombre}_cuero", color); hierro = _metal(f"{nombre}_plata", (0.40, 0.37, 0.32)); alto = 0.046
    filas = [c.anillo(z - alto / 2 + alto * t, e) for t, e in ((-0.02, -0.014), (0, 0.001), (0.10, 0.0035), (0.5, 0.0045), (0.90, 0.0035), (1, 0.001), (1.02, -0.014))]
    sal.append(_pieza("cinto_p", filas, cuero, uv=(4, 0.3)))
    frente = c.na // 4          # -Y
    def en(a, dz, e): return c.punto(a, z + dz, max(c.radio(int(a + i) % c.na, z) for i in (-1, 0, 1)) + e)
    p0 = en(frente + 0.5, 0, 0.009); filas = []
    for r, e in ((1.0, 0.0), (1.0, 0.005), (0.74, 0.005), (0.74, 0.0)):          # marco de la hebilla, de esquinas redondas
        fila = []
        for i in range(32):
            a = 2 * math.pi * i / 32; co, se = math.cos(a), math.sin(a); k = (abs(co) ** 5 + abs(se) ** 5) ** (-1 / 5)
            fila.append(p0 + Vector((co * k * (0.030 - (1 - r) * 0.026), -e, se * k * (0.032 - (1 - r) * 0.030))))
        filas.append(fila)
    sal.append(_pieza("hebilla", filas, hierro))
    pasador = [[p0 + Vector((x, -0.004 - 0.0022 * math.sin(q), 0.0024 * math.cos(q))) for q in (2 * math.pi * j / 8 for j in range(8))] for x in (-0.024, 0, 0.026)]
    sal.append(_pieza("hebilla", pasador, hierro))
    pasos = [frente + 1.2 + 0.5 * i for i in range(17)]          # la punta que sobra, encima del cinto
    filas = [[en(a, dz * (1 if i < 15 else 0.75 if i == 15 else 0.3), e) for i, a in enumerate(pasos)] for dz, e in ((-0.019, 0.004), (-0.018, 0.0085), (0.018, 0.0085), (0.019, 0.004))]
    sal.append(_pieza("cinto_p", filas, cuero, cerrada=False, uv=(0.8, 0.3)))
    for o in sal: rigido(o, "Hips")
    return [_unir(sal, "cinto_propio")]


def _unir(obs, nombre):
    with bpy.context.temp_override(object=obs[0], active_object=obs[0], selected_objects=obs, selected_editable_objects=obs): bpy.ops.object.join()
    obs[0].name = nombre; return obs[0]


def _cuero(nombre, color):
    n = 512; k = 0.75 + 0.35 * _ruido(n, 7, 3) + 0.18 * (_ruido(n, 60, 4) - 0.5) + 0.12 * (_ruido(n, 128, 6) - 0.5)
    px = np.ones((n, n, 4), np.float32); px[:, :, :3] = k[:, :, None] * np.asarray(color); return _material(nombre, px)


def _metal(nombre, color):
    n = 128; k = 0.7 + 0.5 * _ruido(n, 6, 8); px = np.ones((n, n, 4), np.float32); px[:, :, :3] = k[:, :, None] * np.asarray(color); return _material(nombre, px)


def panuelo(nuestro, cuerpo, ropas, nombre, color, nudo=True):
    """Pañuelo anudado al cuello: rollo alrededor, nudo adelante y dos puntas que caen sobre el pecho."""
    B = nuestro.data.bones; n0, n1 = B["Neck"].head_local, B["Neck"].tail_local
    mat = tela(f"{nombre}_panuelo", color, trama=0.5, mugre=0.15, semilla=21, repite=2)
    bm = bmesh.new()
    for o in [cuerpo] + ropas: bm.from_mesh(o.data)
    arbol = BVHTree.FromBMesh(bm); bm.free()
    nm = {g.index: g.name for g in cuerpo.vertex_groups}
    cu = [v.co for v in cuerpo.data.vertices if v.groups and nm[max(v.groups, key=lambda g: g.weight).group] in ("Neck", "Head", "Chest") and n0.z < v.co.z < n0.z + 0.07 and abs(v.co.x) < 0.09]
    c = Vector(((min(p.x for p in cu) + max(p.x for p in cu)) / 2, (min(p.y for p in cu) + max(p.y for p in cu)) / 2, n0.z + 0.035))
    rx, ry = (max(p.x for p in cu) - min(p.x for p in cu)) / 2, (max(p.y for p in cu) - min(p.y for p in cu)) / 2
    na, nr = 40, 12; filas = []
    for j in range(nr):
        t = 2 * math.pi * j / nr; fila = []
        for i in range(na):
            a = 2 * math.pi * i / na; frente = max(0.0, -math.sin(a)); g = 0.0135 + 0.002 * math.sin(a * 9 + j); e = 0.008 + g * math.cos(t) * 0.75
            fila.append(Vector((c.x + (rx + e) * math.cos(a), c.y + (ry + e) * math.sin(a) + (-0.012 if nudo else 0.022) * frente ** 2, c.z + 0.008 - (0.064 if nudo else 0.078) * frente ** 1.5 + 0.012 * max(0, math.sin(a)) + g * 1.25 * math.sin(t))))
        filas.append(fila)
    sal = [_pieza("rollo", filas + [filas[0]], mat, uv=(2, 0.4))]
    p = Vector((c.x, c.y - ry - 0.034, c.z - 0.062)); h = arbol.ray_cast(Vector((p.x, -0.6, p.z)), Vector((0, 1, 0)))
    if h[0]: p.y = min(p.y, h[0].y - 0.010)          # el nudo va bajo, para no tocar el mentón al agachar la cabeza
    esf = lambda cen, r: [[cen + Vector((r[0] * math.sin(b) * math.cos(a), r[1] * math.sin(b) * math.sin(a), r[2] * math.cos(b))) for a in (2 * math.pi * i / 14 for i in range(14))] for b in (0.05 + (math.pi - 0.1) * j / 8 for j in range(9))]
    if nudo: sal.append(_pieza("nudo", esf(p, (0.021, 0.017, 0.019)), mat, uv=(0.3, 0.2)))
    for s, largo, ab in ((-1, 0.15, 0.20), (1, 0.19, 0.10)):
        filas = []
        for j in range(12):
            t = j / 11; z = p.z - 0.008 - largo * t; an = 0.012 + 0.027 * _s(t * 1.6) * (1 - 0.92 * _s((t - 0.72) / 0.28)); xc = p.x + s * (0.010 + ab * largo * t)
            fila = []
            for i in range(7):
                u = i / 6 - 0.5; x = xc + u * 2 * an; hit = arbol.ray_cast(Vector((x, -0.6, z)), Vector((0, 1, 0)))
                y = (hit[0].y if hit[0] else p.y + 0.02) - 0.008 - 0.004 * math.cos(u * 9 + j * 0.5 + s) - (0.012 if s > 0 else 0.004)
                fila.append(Vector((x, min(y, p.y + 0.012 + 0.10 * t), z)))
            filas.append(fila)
        sal.append(_pieza("punta", filas, mat, cerrada=False, grosor=0.002, uv=(0.4, 0.6)))
    o = _unir(sal, "panuelo_propio"); pesos_cercanos(o, [cuerpo] + ropas); print("PROPIA pañuelo"); return [o]


class Cabeza:
    """Medidas de la cabeza: ojos, boca, caja del cráneo y árbol de la piel."""
    def __init__(self, cuerpo):
        nm = {g.index: g.name for g in cuerpo.vertex_groups}
        self.pts = [v.co.copy() for v in cuerpo.data.vertices if v.groups and nm[max(v.groups, key=lambda g: g.weight).group] == "Head"]
        med = lambda clave: (lambda o: sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices))(next(o for o in bpy.data.objects if clave in o.name and o.type == 'MESH'))
        self.ojo, self.boca = med("Eye"), med("Teeth")
        alto = [p for p in self.pts if p.z > self.ojo.z + 0.03]
        self.x0, self.x1 = min(p.x for p in alto), max(p.x for p in alto); self.y0, self.y1 = min(p.y for p in alto), max(p.y for p in alto); self.z1 = max(p.z for p in alto)
        self.c = Vector(((self.x0 + self.x1) / 2, (self.y0 + self.y1) / 2, self.ojo.z + 0.025))
        bm = bmesh.new(); bm.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); self.arbol = BVHTree.FromBMesh(bm); bm.free()
        print("PROPIA cabeza ojo", [round(x, 3) for x in self.ojo], "boca", [round(x, 3) for x in self.boca], "alto", round(self.z1, 3), "x", round(self.x0, 3), round(self.x1, 3), "y", round(self.y0, 3), round(self.y1, 3))
    def piel(self, d):
        """Punto de la piel y normal, mirando desde lejos hacia el centro en la dirección d."""
        d = d.normalized(); h = self.arbol.ray_cast(self.c + d * 0.4, -d, 0.5)
        return (h[0], h[1]) if h[0] else (None, None)


def _lathe(cab, perfil, mat, nombre, incl=0.0, z=0.0, uv=(2, 1), lados=48):
    """perfil: [(k, dz)] k = factor sobre el semieje de la cabeza + metros. Óvalo a la medida del cráneo."""
    rx, ry = (cab.x1 - cab.x0) / 2, (cab.y1 - cab.y0) / 2; R = Matrix.Rotation(incl, 3, 'X'); c = Vector((cab.c.x, cab.c.y, z))
    return _pieza(nombre, [[c + R @ Vector(((rx * k + e) * math.cos(a), (ry * k + e) * math.sin(a), h + cv * abs(math.cos(a)) ** 2)) for a in (2 * math.pi * i / lados for i in range(lados))] for k, e, h, cv in perfil], mat, uv=uv)


def sombrero(cab, nombre, color=(0.075, 0.068, 0.062), ala=0.088, copa=0.088):
    """Sombrero de fieltro de copa baja y ala ancha casi plana, con cinta."""
    z = cab.ojo.z + 0.062; f = tela(f"{nombre}_sombrero", color, trama=0.25, mugre=0.5, semilla=31, repite=2); b = _cuero(f"{nombre}_cinta", (0.13, 0.08, 0.05))
    a = 0.010; g = 0.004
    p = [(1, a - 0.004, -0.004, 0), (1, a + 0.03, -0.007, 0.004), (1, a + ala * 0.7, -0.010, 0.012), (1, a + ala, -0.006, 0.022), (1, a + ala + 0.003, -0.003, 0.022), (1, a + ala, 0, 0.022), (1, a + ala * 0.7, -0.010 + g, 0.012), (1, a + 0.022, -0.006 + g, 0.004),
         (1, a + 0.006, 0.002, 0), (1, a + 0.004, 0.02, 0), (1, a - 0.001, copa * 0.55, 0), (1, a - 0.006, copa * 0.9, 0), (1, a - 0.012, copa, 0), (0.8, a - 0.012, copa + 0.002, 0), (0.45, 0, copa - 0.006, 0), (0.02, 0, copa - 0.007, 0)]
    c = [(1, a + 0.0045, 0.002, 0), (1, a + 0.0075, 0.004, 0), (1, a + 0.0062, 0.021, 0), (1, a + 0.002, 0.023, 0)]
    o = _unir([_lathe(cab, p, f, "s", -0.05, z), _lathe(cab, c, b, "c", -0.05, z, uv=(4, 0.2))], "sombrero_propio"); print("PROPIA sombrero"); return [rigido(o, "Head")], z


def kepi(cab, nombre, azul=(0.10, 0.135, 0.24), rojo=(0.42, 0.07, 0.06)):
    """Kepí de tropa: copa azul que baja hacia adelante, cinta colorada, vivos y visera de cuero."""
    z = cab.ojo.z + 0.060; a = 0.009; az = tela(f"{nombre}_kepi", azul, trama=0.4, semilla=41, repite=2); ro = tela(f"{nombre}_kepi_rojo", rojo, trama=0.4, semilla=42, repite=2); ne = _cuero(f"{nombre}_visera", (0.055, 0.05, 0.045))
    pr = [(1, a - 0.003, -0.004, 0), (1, a, -0.002, 0), (1, a, 0.030, 0), (1, a - 0.001, 0.032, 0)]
    pa = [(1, a - 0.002, 0.030, 0), (1, a - 0.003, 0.055, 0), (1, a - 0.008, 0.085, 0), (1, a - 0.014, 0.098, 0), (0.86, a - 0.014, 0.102, 0), (0.5, 0, 0.097, 0), (0.02, 0, 0.096, 0)]
    vi = [(1, a - 0.013, 0.096, 0), (1, a - 0.0095, 0.099, 0), (1, a - 0.013, 0.103, 0), (0.95, a - 0.014, 0.1025, 0)]
    obs = [_lathe(cab, pr, ro, "r", 0, z), _lathe(cab, pa, az, "k", 0, z), _lathe(cab, vi, ro, "v", 0, z)]
    # el frente baja: la copa se inclina hacia adelante
    for o in obs:
        for v in o.data.vertices:
            t = _s((v.co.z - z - 0.03) / 0.07); at = (v.co.y - cab.c.y) / 0.1; v.co.z += 0.018 * t * at; v.co.y -= 0.010 * t
    rx, ry = (cab.x1 - cab.x0) / 2 + a, (cab.y1 - cab.y0) / 2 + a; filas = []
    for j in range(6):
        t = j / 5; filas.append([Vector((cab.c.x + rx * math.cos(q) * (1 + 0.03 * t), cab.c.y + ry * math.sin(q) - 0.048 * t * (-math.sin(q)) ** 0.7, z + 0.001 - 0.020 * t * (-math.sin(q)) - 0.004 * t)) for q in (math.pi * (1.10 + 0.80 * i / 24) for i in range(25))])
    obs.append(_pieza("vis", filas, ne, cerrada=False, grosor=0.003))
    o = _unir(obs, "kepi_propio"); print("PROPIA kepí"); return [rigido(o, "Head")], z


# ---------- pelo ----------
def _textura_pelo(nombre, color, canas=0.0, semilla=7, hebras=230, fino=1.0):
    """Ocho mechones uno al lado del otro: hebras finas, raíz tupida y puntas ralas (transparencia en el alfa). v=0 es la raíz."""
    W, H, N = 1024, 1024, 8; r = np.random.default_rng(semilla); col = np.zeros((H, W, 3), np.float32); alfa = np.zeros((H, W), np.float32)
    v = np.linspace(0, 1, H); X = np.arange(W); fondo = np.asarray(color, np.float32)
    col[:] = fondo * (0.55 if hebras > 60 else 1.1)
    an = W / N
    for m in range(N):
        c0 = (m + 0.5) * an
        for h in range(hebras):
            u = r.normal(0, 0.21); u = max(-0.46, min(0.46, u)); ini = r.uniform(0, 0.16); fin = 0.97 if abs(u) < 0.10 and h % 3 == 0 else min(0.98, r.uniform(0.45, 1.0) * (1.05 - abs(u) * 0.7))
            x = c0 + an * (u * (1 - 0.35 * v ** 1.5) + 0.028 * np.sin(v * r.uniform(2, 6) + r.uniform(0, 6)) * v); g = fino * r.uniform(1.2, 2.6) * np.clip((fin - v) / 0.25, 0.25, 1)
            tono = r.uniform(0.7, 2.1) if hebras > 60 else r.choice((0.55, 0.9, 1.3, 1.9, 2.4)); cc = np.array([0.55, 0.53, 0.50]) * r.uniform(0.7, 1.1) if r.random() < canas else fondo * tono
            for d in (-2, -1, 0, 1, 2):
                xi = np.round(x).astype(int) + d; ok = (v < fin) & (v > ini) & (xi >= m * an + 2) & (xi < (m + 1) * an - 2); f = np.clip(g - np.abs(xi - x), 0, 1) * ok
                y = np.nonzero(f > 0)[0]; ff = f[y][:, None]
                col[y, xi[y]] = col[y, xi[y]] * (1 - ff) + cc * (0.72 + 0.28 * np.sin(v[y] * 9 + h))[:, None] * ff; alfa[y, xi[y]] = np.maximum(alfa[y, xi[y]], f[y])
    px = np.dstack([col, alfa]); return _material_alfa(nombre + "_alfa", px)


def _material_alfa(nombre, px):
    m = _material(nombre, px); nt = m.node_tree; i = next(n for n in nt.nodes if n.type == 'TEX_IMAGE'); b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); nt.links.new(i.outputs[1], b.inputs["Alpha"]); return m


def _tiras(nombre, mechones, mat, cab):
    """mechones: listas de (punto, normal, ancho). Cada una es una tira con uno de los ocho mechones de la textura; las normales son las de la piel."""
    vs, fs, uvs, ns = [], [], [], []; r = random.Random(3)
    for m in mechones:
        if len(m) < 3: continue
        k = r.randrange(8); b0 = len(vs); n = len(m); giro = r.uniform(-0.25, 0.25)
        for j, (p, nor, an) in enumerate(m):
            t = (m[min(j + 1, n - 1)][0] - m[max(j - 1, 0)][0]).normalized(); l = t.cross(nor).normalized(); l = (l + nor * giro).normalized()
            comba = nor * an * 0.18
            for q, c in ((-0.5, 0), (0, 1), (0.5, 0)): vs.append(p + l * an * q + comba * c); ns.append((nor + l * q * 0.7).normalized()); uvs.append(((k + 0.5 + q * 0.94) / 8, j / (n - 1) * 0.985 + 0.005))
        for j in range(n - 1):
            for q in (0, 1): a = b0 + j * 3 + q; fs.append((a, a + 1, a + 4, a + 3))
    me = bpy.data.meshes.new(nombre); me.from_pydata(vs, [], fs); lu = me.uv_layers.new(name="UVMap").data
    for p in me.polygons:
        p.use_smooth = True
        for l in p.loop_indices: lu[l].uv = uvs[me.loops[l].vertex_index]
    me.normals_split_custom_set_from_vertices(ns); me.materials.append(mat)
    o = bpy.data.objects.new(nombre, me); bpy.context.collection.objects.link(o); print("PROPIA", nombre, len(mechones), "tiras", len(fs), "caras"); return rigido(o, "Head")


def _peinar(cab, p, n, dire, largo, alza, ancho, pasos=6, cae=0.0):
    """Mechón que sale de p y avanza pegado a la piel siguiendo dire(p, n), separado 'alza'."""
    m = []; q = p.copy(); nor = n.copy(); d = None
    for j in range(pasos + 1):
        t = j / pasos; e = alza * (0.25 + 0.75 * math.sin(min(1, t * 1.25) * math.pi / 2)); m.append((q + nor * e, nor.copy(), ancho * (0.8 + 0.35 * math.sin(t * math.pi)) * (1 - 0.35 * t)))
        v = dire(q, nor); v = v - nor * v.dot(nor)
        if v.length < 1e-5: break
        v.normalize(); d = v if d is None else (d * 0.5 + v * 0.5).normalized()
        q2 = q + d * largo / pasos + Vector((0, 0, -cae * t * largo / pasos))
        loc, n2, i, dist = cab.arbol.find_nearest(q2)
        if loc is None: break
        q = loc if (q2 - loc).dot(n2) < 0.02 else q2; nor = (nor * 0.4 + n2 * 0.6).normalized()
    return m


def linea_del_pelo(cab, d):
    """Altura (z sobre los ojos) donde empieza el pelo según el lado: frente alta, patillas delante de la oreja y nuca abajo."""
    a = abs(math.degrees(math.atan2(d.x, -d.y)))          # 0 = frente, 180 = nuca
    P = ((0, 0.066), (28, 0.070), (48, 0.056), (62, 0.030), (74, 0.000), (86, -0.012), (98, 0.018), (112, 0.012), (128, -0.045), (180, -0.070))
    for (a0, z0), (a1, z1) in zip(P, P[1:]):
        if a <= a1: return z0 + (z1 - z0) * _s((a - a0) / (a1 - a0))
    return P[-1][1]


def melena(cab, nombre, color, largo=0.075, canas=0.0, sombrero_z=None, cantidad=620, largo_nuca=0.0, raya=0.025):
    """Pelo peinado hacia atrás y a los costados desde una raya. Con sombrero, solo lo que asoma por debajo."""
    r = random.Random(sum(map(ord, nombre))); mat = _textura_pelo(f"{nombre}_pelo", color, canas); mech = []; intentos = 0
    centro = cab.c
    def dire(p, n):
        s = 1 if p.x > centro.x + raya else -1; arriba = _s((p.z - cab.ojo.z - 0.045) / 0.05)
        if _s((centro.y - 0.015 - p.y) / 0.04) * arriba > 0.3: return Vector((s * 0.45 * min(1, abs(p.x - centro.x - raya) / 0.03), 1.0, 0.35))      # la frente va para atrás
        return Vector((s * 0.75 * arriba + 0.10 * s, 0.85 * (0.5 + 0.5 * arriba), -1.0 + 0.55 * arriba))
    for capa, (parte, alza, k) in enumerate(((0.45, 0.003, 1.0), (0.33, 0.008, 1.0), (0.22, 0.013, 0.9))):
        n0 = int(cantidad * parte); hechos = 0
        while hechos < n0 and intentos < 60000:
            intentos += 1
            z = r.uniform(-0.45, 1.0); a = r.uniform(-math.pi, math.pi); s = math.sqrt(1 - z * z); d = Vector((s * math.cos(a), s * math.sin(a), z)); p, n = cab.piel(d)
            if p is None: continue
            h = p.z - cab.ojo.z; lim = linea_del_pelo(cab, Vector((p.x - centro.x, p.y - centro.y, 0)))
            if h < lim + 0.004 * capa: continue
            if sombrero_z is not None and p.z > sombrero_z + 0.004: continue
            atras = _s((p.y - centro.y + 0.02) / 0.08); L = largo * r.uniform(0.75, 1.2) * k * (1 if h > 0.03 else 0.55 + 0.45 * atras) + largo_nuca * atras * _s((0.05 - h) / 0.05)
            m = _peinar(cab, p, n, dire, L, alza * r.uniform(0.8, 1.2), r.uniform(0.016, 0.026), cae=0.25)
            if sombrero_z is not None: m = [(q if q.z < sombrero_z else Vector((q.x, q.y, q.z)), no, an) for q, no, an in m]
            mech.append(m); hechos += 1
    return [_tiras("pelo_propio", mech, mat, cab)]


def bigote_y_barba(cab, nombre, color, bigote=0.032, barba=0.0, canas=0.0, cantidad=900, hebras=95, fino=1.0):
    """bigote: largo de las puntas (m), 0 = no lleva. barba: largo (m), 0 = afeitado."""
    r = random.Random(1 + sum(map(ord, nombre))); mat = _textura_pelo(f"{nombre}_barba", color, canas, semilla=9, hebras=hebras, fino=fino); mech = []
    frente = lambda x, z: cab.arbol.ray_cast(Vector((cab.boca.x + x, cab.c.y - 0.4, z)), Vector((0, 1, 0)), 0.6)
    zl = cab.boca.z + LABIO; xb = cab.boca.x
    if bigote:
        for i in range(170 if hebras > 60 else 300):
            s = 1 if i % 2 else -1; u = r.random(); x = s * (-0.002 + 0.0245 * u); z = zl + 0.0035 + r.uniform(0, 0.0085) * (1 - 0.35 * u); h = frente(x, z)
            if h[0] is None: continue
            dire = lambda p, n, s=s, u=u: Vector((s * (0.9 - 0.3 * _s((abs(p.x - xb) - 0.02) / 0.015)), 0.0, -0.45 - 0.55 * _s((abs(p.x - xb) - 0.018) / 0.015)))
            mech.append(_peinar(cab, h[0], h[1], dire, bigote * r.uniform(0.6, 1.0) * (0.75 + 0.35 * u), r.uniform(0.0025, 0.007), r.uniform(0.006, 0.010), pasos=5))
    if barba:
        n = 0; intentos = 0
        while n < cantidad and intentos < 40000:
            intentos += 1
            a = r.uniform(-100, 100); t = math.radians(a); z = cab.boca.z + r.uniform(-0.062, 0.062); o = Vector((cab.c.x + 0.4 * math.sin(t), cab.c.y + 0.02 - 0.4 * math.cos(t), z)); h = cab.arbol.ray_cast(o, Vector((-math.sin(t), math.cos(t), 0)), 0.5)
            if h[0] is None: continue
            p = h[0]; x = abs(p.x - xb); dz = p.z - cab.boca.z; ab = abs(a)
            # contorno: patillas junto a la oreja, mejilla en diagonal, libre alrededor de la boca
            tope = -0.004 + 0.075 * _s((ab - 40) / 45)
            if dz > tope or (x < 0.030 and dz > -0.017 and dz < 0.02) or ab > 88: continue
            if x < 0.012 and -0.024 < dz: continue
            if hebras < 60 and (dz < -0.046 or (ab > 58 and dz < -0.034)): continue          # el cuello va limpio
            de = r.gauss(0, 0.28) if hebras < 60 else 0.0          # pelo fino: cada mechón se tuerce un poco para su lado
            dire = lambda p, n, de=de: Vector((0.15 * (1 if p.x > xb else -1) + de, -0.35, -1.0))
            L = barba * r.uniform(0.75, 1.3) * (0.6 + 0.4 * _s((60 - ab) / 45)); mech.append(_peinar(cab, p, h[1], dire, L, 0.0015 + 0.0055 * r.random(), r.uniform(0.010, 0.017), pasos=6 if hebras > 60 else 4, cae=0.25)); n += 1
    return [_tiras("barba_propia", mech, mat, cab)]


MH_BARBAS = "D:/Unity/Descargas/terceros/mh_bodyparts05/x/clothes/"          # pack bodyparts05 de MakeHuman; solo las dos piezas de Rehman Polanski (CC0)


def barba_larga(cab, nombre, color, bigote=True, ancho=1.0, largo=1.0, menton=False):
    """Barba larga y bigote de MakeHuman llevados a esta cara: se escalan al ancho de la cabeza, se apoyan en la piel y se tiñen."""
    k = 0.1 * (cab.x1 - cab.x0) / 1.50 * 1.02 / 0.1; sal = []; xb, zl = cab.boca.x, cab.boca.z + LABIO + 0.007
    h = cab.arbol.ray_cast(Vector((xb, cab.c.y - 0.4, zl)), Vector((0, 1, 0)), 0.6); yl = h[0].y
    for clave, obj, tex in (("barba", "rehmanpolanski_beard_viking/beardviking.obj", "BeardViking.png"), ("bigote", "rehmanpolanski_moustache_viking/moustacheviking.obj", "MoustacheViking.png")):
        if clave == "bigote" and not bigote: continue
        antes = set(bpy.data.objects); bpy.ops.wm.obj_import(filepath=MH_BARBAS + obj); o = next(iter(set(bpy.data.objects) - antes)); o.data.transform(o.matrix_world); o.matrix_world.identity()
        im = bpy.data.images.load(MH_BARBAS + obj.split("/")[0] + "/" + tex); w, h_ = im.size; px = np.empty(w * h_ * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h_, w, 4)
        lum = px[:, :, :3].mean(2); vis = px[:, :, 3] > 0.3; lum = np.clip(lum / max(1e-3, float(np.median(lum[vis]))), 0.35, 1.7)
        px[:, :, :3] = lum[:, :, None] * np.asarray(color); px[:, :, 3] = np.clip(px[:, :, 3], 0, 1) ** 0.55
        o.data.materials.clear(); o.data.materials.append(_material_alfa(f"{nombre}_{clave}_larga_alfa", px)); ns = []
        for v in o.data.vertices:
            p = Vector((xb + v.co.x * k * ancho, yl + (v.co.y + 1.52) * k, zl + (v.co.z - 7.57) * k))
            if clave == "bigote":          # no pisa la nariz: se achata hacia el labio
                p.z = min(p.z, zl + 0.004) - 0.003
            if clave == "barba" and p.z < cab.boca.z - 0.045: p.z = cab.boca.z - 0.045 + (p.z - cab.boca.z + 0.045) * largo
            if clave == "barba": p.y -= 0.030 * _s((cab.boca.z - 0.040 - p.z) / 0.045) * _s((cab.c.y - 0.01 - p.y) / 0.04)      # cae por delante del pañuelo
            loc, n, i, d = cab.arbol.find_nearest(p); e = (p - loc).dot(n)
            if e < 0.003 and d < 0.05: p = loc + n * 0.003
            v.co = p; ns.append((n * 0.6 + (p - Vector((cab.c.x, cab.c.y, p.z))).normalized() * 0.4).normalized())
        for f in o.data.polygons: f.use_smooth = True; f.material_index = 0
        if menton and clave == "barba":          # solo el mentón y la quijada: las patillas de esta pieza terminan en cuadrado
            bm = bmesh.new(); bm.from_mesh(o.data); vi = set(); fuera = []
            for f in bm.faces:
                if f in vi: continue
                isla, pila = [], [f]; vi.add(f)
                while pila:
                    q = pila.pop(); isla.append(q)
                    for e in q.edges:
                        for u in e.link_faces:
                            if u not in vi: vi.add(u); pila.append(u)
                if max(v.co.z for q in isla for v in q.verts) > cab.boca.z - 0.004 or min(abs(v.co.x - xb) for q in isla for v in q.verts) > 0.040: fuera += isla
            print("PROPIA mentón: tiras sacadas", len(fuera), "de", len(bm.faces)); bmesh.ops.delete(bm, geom=fuera, context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(o.data); bm.free()
            ns = [((lambda r_: (r_[1] * 0.6 + (v.co - Vector((cab.c.x, cab.c.y, v.co.z))).normalized() * 0.4).normalized())(cab.arbol.find_nearest(v.co))) for v in o.data.vertices]
        o.data.normals_split_custom_set_from_vertices(ns); o.name = clave + "_larga"
        if clave == "barba":          # segunda capa apenas más chica y corrida, para que quede tupida
            o2 = o.copy(); o2.data = o.data.copy(); bpy.context.collection.objects.link(o2)
            for v, q in zip(o2.data.vertices, ns): v.co = Vector((xb + (v.co.x - xb) * 0.95 + 0.0035, v.co.y + 0.004, v.co.z - 0.003))
            for v in o2.data.vertices:
                loc, n, i, d = cab.arbol.find_nearest(v.co)
                if (v.co - loc).dot(n) < 0.0015 and d < 0.05: v.co = loc + n * 0.0015
            _unir([o, o2], "barba_larga")
        print("PROPIA", o.name, len(o.data.polygons), "caras"); sal.append(rigido(o, "Head"))
        if clave == "barba":          # la punta se apoya en el pecho: al agachar la cabeza no se clava en la ropa
            g, q = o.vertex_groups["Head"], o.vertex_groups.new(name="Chest"); z0 = cab.boca.z - 0.055
            for v in o.data.vertices:
                w = 0.65 * _s((z0 - v.co.z) / 0.075)
                if w > 0.01: g.add([v.index], 1 - w, 'REPLACE'); q.add([v.index], w, 'REPLACE')
    return sal


LABIO = 0.008          # del centro de los dientes al borde de arriba del labio


def sin_piernas(cuerpo, z0, z1):
    """Borra la piel de las piernas tapada por la bombacha y la bota."""
    nm = {g.index: g.name for g in cuerpo.vertex_groups}; bc = bmesh.new(); bc.from_mesh(cuerpo.data); capa = bc.verts.layers.deform.active
    es = lambda v: any(nm[g].startswith(("Hips", "UpperLeg", "LowerLeg")) and w > 0.3 for g, w in v[capa].items())
    f = [f for f in bc.faces if z0 < f.calc_center_median().z < z1 and all(es(v) for v in f.verts)]
    bmesh.ops.delete(bc, geom=f, context='FACES'); bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS'); bc.to_mesh(cuerpo.data); bc.free(); print("PROPIA piernas tapadas", len(f))


MH_PIELES = "D:/Unity/Descargas/terceros/mh_system/x/skins/"          # pieles fotográficas de MakeHuman (CC0): young, middleage y old
EDADES = {"madura": "middleage_caucasian_male/middleage_lightskinned_male_diffuse.png", "vieja": "old_caucasian_male/old_lightskinned_male_diffuse.png",
          "mujer_madura": "middleage_caucasian_female/middleage_lightskinned_female_diffuse.png", "mujer_vieja": "old_caucasian_female/old_lightskinned_female_diffuse.png"}
# los mismos puntos de la cara en las dos texturas de 2048: (x, y) en la de MakeHuman girada y en la de Character Creator; el lado izquierdo es el espejo
PUNTOS = (((989, 1560), (1024, 400)), ((989, 1640), (1024, 580)), ((989, 1690), (1024, 680)), ((989, 1712), (1024, 740)), ((989, 1780), (1024, 870)), ((989, 1838), (1024, 1003)), ((989, 1858), (1024, 1050)),
          ((989, 1880), (1024, 1100)), ((989, 1903), (1024, 1150)), ((989, 1955), (1024, 1245)), ((989, 2030), (1024, 1450)), ((902, 1717), (795, 748)), ((922, 1711), (868, 744)), ((948, 1717), (945, 748)),
          ((915, 1688), (860, 660)), ((972, 1798), (975, 920)), ((952, 1787), (928, 908)), ((951, 1857), (914, 1048)), ((708, 1738), (487, 852)), ((850, 1930), (750, 1215)), ((880, 1600), (780, 500)), ((760, 1900), (600, 1230)))

# la cara de Amber (mujer de Character Creator) tiene otra plantilla
PUNTOS_MUJER = (((989, 1575), (1024, 420)), ((989, 1650), (1024, 580)), ((989, 1690), (1024, 685)), ((989, 1712), (1024, 740)), ((989, 1780), (1024, 870)), ((989, 1838), (1024, 1000)), ((989, 1858), (1024, 1050)),
                ((989, 1885), (1024, 1103)), ((989, 1903), (1024, 1140)), ((989, 1955), (1024, 1240)), ((989, 2030), (1024, 1430)), ((902, 1717), (785, 738)), ((922, 1711), (855, 735)), ((948, 1717), (920, 742)),
                ((915, 1682), (865, 652)), ((972, 1798), (974, 921)), ((952, 1787), (908, 905)), ((951, 1857), (912, 1048)), ((708, 1738), (490, 880)), ((850, 1930), (740, 1200)), ((880, 1600), (780, 500)), ((760, 1900), (600, 1190)))


def _borroso(a, s):
    """Desenfoque gaussiano por filas y columnas (numpy)."""
    r = int(s * 2.5); k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2); k /= k.sum()
    for e in (0, 1):
        q = np.pad(a, [(r, r) if i == e else (0, 0) for i in range(a.ndim)], mode='edge'); n = a.shape[e]; sal = np.zeros_like(a)
        for i, w in enumerate(k): sal += w * (q[i:i + n] if e == 0 else q[:, i:i + n])
        a = sal
    return a


def curtir(p, edad, fuerza=1.0, manchas=0.0, semilla=1):
    """Envejece la textura de la cabeza (H, W, 4; primera fila abajo, como la da Blender): lleva las arrugas y poros de una piel real, encajados
    por los puntos de la cara, y suma manchas de sol y piel colorada en nariz y pómulos."""
    mujer = edad.startswith("mujer"); PUNTOS = PUNTOS_MUJER if mujer else globals()["PUNTOS"]
    H, W = p.shape[:2]; im = bpy.data.images.load(MH_PIELES + EDADES[edad], check_existing=False); w0, h0 = im.size
    q = np.empty(w0 * h0 * 4, np.float32); im.pixels.foreach_get(q); q = q.reshape(h0, w0, 4)[::-1, :, :3]; bpy.data.images.remove(im)
    q = np.rot90(q, -1)[1450:2048, 560:1420].copy(); oy, ox = 1450, 560
    fondo = _borroso(q, 16); det = np.clip(q / np.maximum(fondo, 0.02), 0.45, 1.5); lum = det.mean(2, keepdims=True); det = lum * 0.75 + det * 0.25
    A = np.array([a for a, b in PUNTOS] + [(1978 - a[0], a[1]) for a, b in PUNTOS if a[0] != 989], float); C = np.array([b for a, b in PUNTOS] + [(2048 - b[0], b[1]) for a, b in PUNTOS if a[0] != 989], float)
    U = lambda d2: np.where(d2 > 0, d2 * np.log(np.maximum(d2, 1e-9)), 0) * 0.5; C1 = C / 1000; n = len(C)
    K = U(((C1[:, None] - C1[None]) ** 2).sum(2)) + np.eye(n) * 1e-4; P = np.hstack([np.ones((n, 1)), C1]); L = np.block([[K, P], [P.T, np.zeros((3, 3))]]); co = np.linalg.solve(L, np.vstack([A, np.zeros((3, 2))]))
    m = 256; g = (np.arange(m) + 0.5) * 2.048 / m; X, Y = np.meshgrid(g, g); pt = np.stack([X.ravel(), Y.ravel()], 1)
    M = (U(((pt[:, None] - C1[None]) ** 2).sum(2)) @ co[:n] + np.hstack([np.ones((len(pt), 1)), pt]) @ co[n:]).reshape(m, m, 2)
    def lee(a, y, x):
        y = np.clip(y, 0, a.shape[0] - 1.001); x = np.clip(x, 0, a.shape[1] - 1.001); i, j = y.astype(int), x.astype(int); f, g_ = (y - i)[..., None], (x - j)[..., None]
        return (a[i, j] * (1 - g_) + a[i, j + 1] * g_) * (1 - f) + (a[i + 1, j] * (1 - g_) + a[i + 1, j + 1] * g_) * f
    s = np.arange(H) * m / H - 0.5; yy, xx = np.meshgrid(s, np.arange(W) * m / W - 0.5, indexing='ij'); M = lee(M, yy, xx); d = lee(det, M[..., 1] - oy, M[..., 0] - ox)
    x = np.abs((np.arange(W) + 0.5) / W * 2048 - 1024)[None]; y = ((np.arange(H) + 0.5) / H * 2048)[:, None]; sm = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
    el = lambda cx, cy, rx, ry, b=0.35: sm((np.hypot((x - cx) / rx, (y - cy) / ry) - 1) / b)          # 0 adentro del óvalo
    z = sm((y - 330) / 120) * sm((1480 - y) / 160) * sm((560 - x) / 90) * (1 - sm((x - 300) / 50) * sm((800 - y) / 60)) * el(156, 744, 92, 24) * el(0, 1050, 118, 52) * el(49, 920, 26, 20)
    z = z * (1 - sm((y - (1330 - 0.3 * x)) / 50))          # abajo de la mandíbula se corta la piel de MakeHuman
    k = np.clip(d, 0.4, 1.6) ** (fuerza * z[..., None]); c0 = p[::-1, :, :3].copy()
    if mujer:          # viene maquillada: se sacan la sombra de los ojos y el rubor, y quedan los poros
        tez = np.median(c0[int(H * .264):int(H * .293), int(W * .469):int(W * .532)].reshape(-1, 3), 0); l0 = c0.mean(2, keepdims=True); suave = _borroso(c0[::4, ::4], 12)
        suave = np.repeat(np.repeat(suave, 4, 0), 4, 1); limpio = np.clip(c0 / np.maximum(suave, 0.02), 0.6, 1.3) * tez
        rub = (1 - el(235, 900, 110, 80, 1.0))[..., None] * 0.6; c0 = c0 * (1 - rub) + limpio * rub
        som = (1 - el(172, 722, 86, 34, 0.55))[..., None] * 0.80; c0 = c0 * (1 - som) + tez * np.array([0.90, 0.84, 0.82]) * np.clip(0.80 + l0 * 0.45, 0.8, 1.05) * som
    c = c0 * k
    # labios: del rojo de labial a un tono de piel
    rojo = sm((c[..., 0] - c[..., 1] - 0.22) / 0.12) * (1 - el(0, 1050, 128, 62)); piel = np.median(c[int(H * .44):int(H * .47), int(W * .36):int(W * .40)].reshape(-1, 3), 0)
    if mujer: piel = tez
    lu = c.mean(2, keepdims=True) / max(1e-3, float(c[int(H * .512), int(W * .5)].mean())); lab = np.clip(lu, 0.4, 1.12 if mujer else 1.35) * piel * np.array([0.70, 0.54, 0.54] if mujer else [0.74, 0.60, 0.58]); fl = 0.88 if mujer else 0.72; c = c * (1 - fl * rojo[..., None]) + lab * fl * rojo[..., None]
    # sol: nariz, pómulos y frente
    sol = (1 - el(0, 880, 60, 90, 1.2)) * 0.8 + (1 - el(250, 860, 90, 70, 1.2)) * 0.6 + (1 - el(0, 560, 220, 60, 1.0)) * 0.35; c = c * (1 - np.clip(sol, 0, 1)[..., None] * np.array([0.02, 0.13, 0.14]) * min(1, fuerza))
    if manchas:
        r = np.random.default_rng(semilla); T = np.zeros((H, W), np.float32)
        for _ in range(int(150 * manchas)):
            cx, cy = r.uniform(400, 1650), r.uniform(380, 1300); rr = r.uniform(3, 7) if r.random() < 0.75 else r.uniform(8, 17); R = int(rr * 2.8 * W / 2048) + 2; i, j = int(cy * H / 2048), int(cx * W / 2048)
            if min(i, j) < R or i + R >= H or j + R >= W: continue
            a, b = np.mgrid[-R:R + 1, -R:R + 1] * 2048 / W; an = np.arctan2(a, b); f = np.hypot(a * r.uniform(0.8, 1.3), b) / (rr * (1 + 0.10 * np.sin(an * 2 + r.uniform(0, 6)) + 0.05 * np.sin(an * 3 + r.uniform(0, 6))))
            T[i - R:i + R + 1, j - R:j + R + 1] = np.maximum(T[i - R:i + R + 1, j - R:j + R + 1], sm((1.6 - f) / 1.2) * r.uniform(0.15, 0.55))
        T *= np.minimum(el(156, 744, 80, 22), el(0, 1050, 125, 58)); c = c * (1 - T[..., None] * np.array([0.30, 0.44, 0.52]))
    p[:, :, :3] = np.clip(c, 0, 1)[::-1]; print("PROPIA piel", edad, "fuerza", fuerza); return p



def sin_base_de_cejas(nombre):
    """Las cejas de Amber traen abajo una tarjeta de color piel que no toma el tono nuevo: se hace transparente (la ceja ya está pintada en la cara)."""
    ruta = f"{TEXTURAS}/{nombre}_cc_female_brow_base_transparency_alfa.png"; im = bpy.data.images.load(ruta, check_existing=False)
    p = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(p); p[3::4] = 0
    im.pixels.foreach_set(p); im.filepath_raw = ruta; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)


def curtir_manos(p, fuerza, semilla=2):
    """Brazos y manos: moteado de sol, sequedad y manchas."""
    H, W = p.shape[:2]; m = _ruido(W, 90, semilla) * 0.5 + _ruido(W, 256, semilla + 1) * 0.5; v = _ruido(W, 12, semilla + 2); pec = np.clip((_ruido(W, 128, semilla + 3) - 0.78) / 0.12, 0, 1) * np.clip(v * 1.6 - 0.3, 0, 1)
    p[:, :, :3] *= (1 + (m - 0.5) * 0.30 * fuerza)[..., None] * (1 - v[..., None] * np.array([0.03, 0.10, 0.11]) * fuerza) * (1 - pec[..., None] * np.array([0.25, 0.38, 0.45]) * fuerza); return p


def pintar_piel(nombre, tono=(1, 1, 1), pelo=None, barba=0.0, ojos=True, cejas=False, edad=None):
    """Tono de piel, y sombra de raíces en el cuero cabelludo y la barba, sobre las texturas de piel ya exportadas del hombre de Character Creator."""
    for parte in ("head", "body", "arm", "leg"):
        ruta = f"{TEXTURAS}/{nombre}_cc_piel_{parte}.png"; im = bpy.data.images.load(ruta, check_existing=False); w, h = im.size
        p = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(p); p = p.reshape(h, w, 4)
        if edad and parte == "head": curtir(p, *edad)
        elif edad and h == w: curtir_manos(p, edad[1])
        p[:, :, :3] *= np.asarray(tono, np.float32)
        if parte == "head" and pelo is not None:
            y, x = np.mgrid[0:h, 0:w]; X = np.abs(x / w - 0.5) * 500; Y = (1 - y / h) * 500; sm = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1)); ru = _ruido(w, 40, 2) * 10 - 5
            corte = 98 + 62 * sm((X - 62) / 60) + 95 * sm((X - 158) / 45)
            cu = sm((corte + ru - Y) / 14) * 0.85 * (1 - sm((22 - np.hypot(X - 140, Y - 196)) / 10))
            ba = sm((np.minimum(Y - (232 - 70 * sm((X - 55) / 55)), 318 - Y) + ru) / 16) * sm((128 - X) / 12) * (1 - sm((1.25 - np.hypot(X / 31, (Y - 256) / 15)) / 0.25))
            bi = sm((1.2 - np.hypot(X / 34, (Y - 236) / 9)) / 0.5)
            a = np.clip(cu + np.maximum(ba, bi) * barba, 0, 0.9)[:, :, None] * (0.8 + 0.4 * np.random.default_rng(5).random((h, w)))[:, :, None]
            if cejas:          # cejas del color del pelo
                l = p[:, :, :3].mean(2); piel = float(np.median(l[(X < 60) & (Y > 110) & (Y < 145)])); zona = sm((X - 14) / 6) * sm((68 - X) / 6) * sm((Y - 146) / 6) * sm((182 - Y) / 6)
                q = (np.clip((piel * 0.92 - l) / (piel * 0.35), 0, 1) * zona)[:, :, None]; p[:, :, :3] = p[:, :, :3] * (1 - q) + np.asarray(pelo, np.float32) * 1.25 * q
            p[:, :, :3] = p[:, :, :3] * (1 - a) + np.asarray(pelo, np.float32) * 0.9 * a
        im.pixels.foreach_set(np.clip(p, 0, 1).ravel()); im.filepath_raw = ruta; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
    # ojos marrones: el celeste del iris pasa a castaño
    import glob
    for ruta in glob.glob(f"{TEXTURAS}/{nombre}_cc_*eye*.png") if ojos else ():
        if "lash" in ruta or "piel" in ruta: continue
        im = bpy.data.images.load(ruta, check_existing=False); w, h = im.size; p = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(p); p = p.reshape(h, w, 4); c = p[:, :, :3]
        k = np.clip((c[:, :, 2] - c[:, :, 0] + 0.01) / 0.05, 0, 1)[:, :, None]; l = c.mean(2, keepdims=True); p[:, :, :3] = c * (1 - k) + l * np.array([0.95, 0.58, 0.32]) * k
        im.pixels.foreach_set(np.clip(p, 0, 1).ravel()); im.filepath_raw = ruta; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im); print("PROPIA ojos", ruta.rsplit("/", 1)[-1])
    print("PROPIA piel pintada", nombre)
