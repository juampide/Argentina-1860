"""Vestuario de ciudad, estancia y fortín, hecho por código sobre los mismos cuerpos y con las mismas herramientas de prendas_propias.py:
levita, chaleco, corbata, pantalón recto, chaquetilla de oficial, sotana, miriñaque (liso o con volados), delantal y pañuelo de cabeza.
Personajes: Gallego, Senor, Oficial, Cura, Trabajador, Senora, SenoraVolados, Vendedora.
Uso: blender -b --factory-startup --disable-autoexec -P cc_base.py -- propio <Nombre>
Colores que tiñe el juego por el nombre del material: _ropamed (saco, camisa o corpiño), _ropaabajo (pantalón o pollera), _faja (chaleco, faja, cinta o delantal),
_panuelo (pañuelo o corbata), _kepi."""
import math, random, bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
import prendas_propias as pp
from prendas_propias import _s, _pieza, _unir, _cuero, _metal, tela, rigido, pesos_cercanos, _pesos_copia

DEDOS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
BRAZO = ("UpperArm", "LowerArm", "Hand") + DEDOS


def _arbol(obs, sin_brazos=False):
    vs, ps = [], []
    for o in obs:
        nm = {g.index: g.name for g in o.vertex_groups}; b0 = len(vs); vs += [v.co.copy() for v in o.data.vertices]
        br = [sin_brazos and sum(g.weight for g in v.groups if nm[g.group].startswith(BRAZO)) > 0.5 for v in o.data.vertices]
        ps += [[b0 + i for i in p.vertices] for p in o.data.polygons if not (sin_brazos and any(br[i] for i in p.vertices))]
    return BVHTree.FromPolygons(vs, ps)


def _delante(arbol, x, z, atras=False, si_no=None):
    h = arbol.ray_cast(Vector((x, 0.8 if atras else -0.8, z)), Vector((0, -1 if atras else 1, 0)))
    return h[0].y if h[0] else si_no


def _cuello(cuerpo, nuestro):
    n0 = nuestro.data.bones["Neck"].head_local; cu = [v.co for v in cuerpo.data.vertices if n0.z < v.co.z < n0.z + 0.07 and abs(v.co.x) < 0.09]
    x0, x1, y0, y1 = min(p.x for p in cu), max(p.x for p in cu), min(p.y for p in cu), max(p.y for p in cu)
    return Vector(((x0 + x1) / 2, (y0 + y1) / 2, n0.z)), (x1 - x0) / 2, (y1 - y0) / 2


def _garganta(cuerpo, nuestro):
    """Medida del cuello más arriba, donde es angosto (la de _cuello toma el arranque de los hombros)."""
    n0 = nuestro.data.bones["Neck"].head_local; q = [v.co for v in cuerpo.data.vertices if n0.z + 0.035 < v.co.z < n0.z + 0.06 and abs(v.co.x) < 0.09 and v.co.y > n0.y - 0.085]
    x0, x1, y0, y1 = min(p.x for p in q), max(p.x for p in q), min(p.y for p in q), max(p.y for p in q); return Vector(((x0 + x1) / 2, (y0 + y1) / 2, n0.z)), (x1 - x0) / 2, (y1 - y0) / 2


def cenir(o, cuerpo, nuestro, aire=0.010):
    """Acerca a la garganta la parte de arriba de un cuello, que si no queda parado lejos de la piel."""
    c, rx, ry = _cuello(cuerpo, nuestro); d, sx, sy = _garganta(cuerpo, nuestro)
    for v in o.data.vertices:
        e = math.hypot((v.co.x - c.x) / (rx + 0.075), (v.co.y - c.y) / (ry + 0.075))
        if e > 1 or v.co.z < c.z - 0.02: continue
        k = _s((v.co.z - c.z - 0.002 - 0.022 * (v.co.y - c.y) / max(1e-4, math.hypot(v.co.x - c.x, v.co.y - c.y))) / 0.026); v.co.x += (d.x + (v.co.x - c.x) * (sx + aire) / (rx + 0.008) - v.co.x) * k; v.co.y += (d.y + (v.co.y - c.y) * (sy + aire) / (ry + 0.008) - v.co.y) * k
    return o


def isla_cuello(o, zc):
    """Vértices del cuello volcado (pieza suelta) de la camisa."""
    ve = [[] for _ in o.data.vertices]
    for e in o.data.edges: a, b = e.vertices; ve[a].append(b); ve[b].append(a)
    vis = set(); sal = set()
    for i in range(len(ve)):
        if i in vis: continue
        pila, isla = [i], []; vis.add(i)
        while pila:
            j = pila.pop(); isla.append(j)
            for k in ve[j]:
                if k not in vis: vis.add(k); pila.append(k)
        zs = [o.data.vertices[j].co.z for j in isla]
        if max(zs) > zc + 0.02 and min(zs) > zc - 0.10 and len(isla) > 100: sal |= set(isla)
    return sal


def sin_vertices(o, fuera):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in fuera], context='VERTS'); bm.to_mesh(o.data); bm.free(); return o


def sacar_tapado(o, encima, margen=0.018, z_min=None):
    """Borra de una prenda lo que ya tapa la de encima (menos una franja junto a sus bordes): así no puede asomar al moverse."""
    ar = _arbol([encima]); bm = bmesh.new(); bm.from_mesh(encima.data); bo = [v.co.copy() for v in bm.verts if v.is_boundary]
    if not bo:          # con espesor no hay bordes sueltos: son las aristas vivas del canto
        bm.normal_update(); bo = [v.co.copy() for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 1.0 for v in e.verts]
    bm.free(); kd = KDTree(max(1, len(bo)))
    for i, q in enumerate(bo): kd.insert(q, i)
    kd.balance(); bm = bmesh.new(); bm.from_mesh(o.data); bm.normal_update(); tap = set(); nm = {g.index: g.name for g in o.vertex_groups}; capa = bm.verts.layers.deform.active
    for v in bm.verts:
        if capa and sum(w for g, w in v[capa].items() if nm[g].startswith(BRAZO)) > 0.4: continue          # la manga no se toca
        h = ar.ray_cast(v.co - v.normal * 0.004, v.normal, 0.06)
        if h[0] and (not bo or kd.find(h[0])[2] > margen) or (z_min is not None and v.co.z < z_min): tap.add(v)
    f = [f for f in bm.faces if all(v in tap for v in f.verts)]; bmesh.ops.delete(bm, geom=f, context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(o.data); bm.free(); print("CIUDAD tapado", o.name, len(f), "bordes", len(bo)); return o


def por_fuera(bc, normales, arbol, aire, elegidos):
    """Lleva hacia afuera los puntos que quedaron adentro de la prenda de abajo, repartiendo el empuje entre los vecinos."""
    emp = {}
    for v in elegidos:
        n = normales[v]; h = arbol.ray_cast(v.co + n * 0.06, -n, 0.06 + aire)
        if h[0]: emp[v] = max(0.0, (h[0] + n * aire - v.co).dot(n))
    base = dict(emp)
    for _ in range(8): emp = {v: max(base.get(v, 0), sum(emp.get(e.other_vert(v), 0) for e in v.link_edges) / max(1, len(v.link_edges))) for v in elegidos}
    for v, k in emp.items(): v.co += normales[v] * k


def _alisar_bordes(bc, cual, veces=16):
    for _ in range(veces):
        nue = {}
        for v in bc.verts:
            if v.is_boundary and cual(v):
                ve = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
                if len(ve) == 2: nue[v] = v.co * 0.4 + (ve[0].co + ve[1].co) * 0.3
        for v, q in nue.items(): v.co = q


def cascara(cuerpo, nuestro, mat, nombre="saco_ropamed", manga=0.97, z_abajo=None, aire=0.030, brazo_aire=0.018, brazos=True, abertura=None, cuello_aire=0.020, grosor=0.0035, talle=0.0, arruga=1.0, pecho=True, sobre=None, sobre_aire=0.006):
    """Prenda de torso (y mangas) que sale del propio cuerpo: alisada, separada de la piel y con los bordes parejos. abertura: función z -> medio ancho del frente abierto."""
    B = nuestro.data.bones; zc = z_abajo if z_abajo is not None else B["Hips"].head_local.z + 0.075; zn = B["Neck"].head_local.z + 0.022
    nm = {g.index: g.name for g in cuerpo.vertex_groups}; ys = B["Spine"].head_local.y
    bc = bmesh.new(); bc.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bc, faces=bc.faces[:]); capa = bc.verts.layers.deform.active
    def antebrazo(p):
        b = B["LowerArm_" + ("R" if p.x > 0 else "L")]; d = b.tail_local - b.head_local; return (p - b.head_local).dot(d) / d.length_squared
    def va(f):
        c = f.calc_center_median(); w = {}
        for v in f.verts:
            for g, x in v[capa].items(): w[nm[g]] = w.get(nm[g], 0) + x
        if not w: return False
        h = max(w, key=w.get)
        if h.startswith(("Head", "LowerLeg", "Foot", "Toes")): return False
        if h.startswith("Hand") or h.startswith(DEDOS): return False
        if h.startswith("LowerArm"): return brazos and antebrazo(c) < manga
        if h.startswith("UpperArm"): return brazos
        if not brazos and sum(x for h2, x in w.items() if h2.startswith("UpperArm")) > 0.22 * sum(w.values()): return False
        return zc < c.z < zn + 0.10 * max(0, c.y - B["Neck"].head_local.y)
    bmesh.ops.delete(bc, geom=[f for f in bc.faces if not va(f)], context='FACES'); bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS')
    bmesh.ops.remove_doubles(bc, verts=bc.verts[:], dist=0.0005); _alisar_bordes(bc, lambda v: True, 16 if brazos else 40)
    if len(bc.faces) < 6000: bmesh.ops.subdivide_edges(bc, edges=bc.edges[:], cuts=1, use_grid_fill=True, smooth=0.6)
    for _ in range(34): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    suma = lambda v, k: sum(x for g, x in v[capa].items() if nm[g].startswith(k))
    if pecho:          # la tela cuelga recta desde el pecho (ver camisa)
        for lado, y_ok in ((1, lambda y: y < ys - 0.03), (-1, lambda y: y > ys + 0.04)):
            fr = sorted((v for v in bc.verts if suma(v, ("UpperArm", "LowerArm", "Shoulder")) < 0.25 and y_ok(v.co.y)), key=lambda v: -v.co.z)
            if not fr: continue
            kf = KDTree(len(fr)); y0 = [v.co.y * lado for v in fr]
            for i, v in enumerate(fr): kf.insert(Vector((v.co.x * 0.45, 0, v.co.z)), i)
            kf.balance(); k = 1.0 if lado > 0 else 0.55
            for v, y in zip(fr, y0):
                ce = [y0[i] + 0.30 * d for c_, i, d in kf.find_range(Vector((v.co.x * 0.45, 0, v.co.z)), 0.14) if fr[i].co.z > v.co.z - 0.03]
                v.co.y = lado * (y + (min(ce + [y]) - y) * k * _s((0.15 - abs(v.co.x)) / 0.04) * _s((zn - 0.03 - v.co.z) / 0.05))
            for _ in range(6): bmesh.ops.smooth_vert(bc, verts=[v for v in fr if not v.is_boundary], factor=0.5, use_axis_x=False, use_axis_y=True, use_axis_z=False)
    bc.normal_update(); nue = {}
    for v in bc.verts:
        p = v.co; br = suma(v, ("UpperArm", "LowerArm")); an = math.atan2(p.y - ys, p.x); cin = math.exp(-((p.z - zc - 0.06) / 0.10) ** 2)
        r = aire * (1 - br) + brazo_aire * br; r -= talle * cin * (1 - br); r *= 1 - 0.35 * _s((p.z - zn + 0.06) / 0.05) * (1 - br)
        pli = (0.6 * math.sin(an * 9 + p.z * 7) + 0.4 * math.sin(an * 19 - p.z * 12)) * 0.0022 * (1 - br)
        if br > 0:
            t = antebrazo(p); codo = math.exp(-(t / 0.25) ** 2); pli += br * (0.0012 + 0.0040 * codo) * math.sin(p.z * 85 + 3 * math.sin(p.y * 35)); r += 0.004 * codo * br - 0.004 * br * _s((t - 0.6) / 0.35)
        nue[v] = p + v.normal * (r + pli * arruga)
    for v, q in nue.items(): v.co = q
    for _ in range(3): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    c, rx, ry = _cuello(cuerpo, nuestro); rx += cuello_aire; ry += cuello_aire
    borde = [v for v in bc.verts if v.is_boundary and v.co.z > zn - 0.06 and abs(v.co.x - c.x) < 0.14]
    for v in borde: a = math.atan2((v.co.y - c.y) / ry, (v.co.x - c.x) / rx); v.co = Vector((c.x + rx * math.cos(a), c.y + ry * math.sin(a), c.z - 0.002 + 0.022 * math.sin(a)))
    abajo = [v for v in bc.verts if v.is_boundary and v.co.z < zc + 0.05 and suma(v, BRAZO) < 0.4]
    for v in abajo: v.co.z = zc
    if brazos:          # puño parejo
        for v in bc.verts:
            if v.is_boundary and suma(v, ("LowerArm", "Hand")) > 0.6: b = B["LowerArm_" + ("R" if v.co.x > 0 else "L")]; d = b.tail_local - b.head_local; v.co += d * (manga - antebrazo(v.co))
    ce = set(borde)
    for _ in range(5): ce |= {e.other_vert(v) for v in ce for e in v.link_edges}
    for _ in range(10): bmesh.ops.smooth_vert(bc, verts=[v for v in ce if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    if sobre:
        bc.normal_update(); por_fuera(bc, {v: v.normal.copy() for v in bc.verts}, sobre if isinstance(sobre, BVHTree) else _arbol(sobre, True), sobre_aire + grosor, [v for v in bc.verts if not brazos or suma(v, BRAZO) < 0.35])
        if not brazos: _alisar_bordes(bc, lambda v: v.co.z > zc + 0.03, 12)
        for v in abajo: v.co.z = zc
    if abertura:
        en = lambda p: p.y < c.y + 0.0 and abs(p.x - c.x) < abertura(p.z)
        # se borra lo de adentro y después el borde se corre a la línea exacta
        fuera = [f for f in bc.faces if f.calc_center_median().y < c.y and sum(en(v.co) for v in f.verts) * 2 > len(f.verts)]
        bmesh.ops.delete(bc, geom=fuera, context='FACES'); bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS')
        fil = [v for v in bc.verts if v.is_boundary and v.co.y < c.y and abs(v.co.x - c.x) < abertura(v.co.z) + 0.022 and suma(v, ("UpperArm", "LowerArm")) < 0.3 and v.co.z > zc + 1e-4]
        for _ in range(4):
            for v in fil: v.co.x = c.x + math.copysign(abertura(v.co.z), v.co.x - c.x)
            _alisar_bordes(bc, lambda v, q=set(fil): v in q, 1)
        for v in fil: v.co.x = c.x + math.copysign(abertura(v.co.z), v.co.x - c.x)
        for v in abajo:
            if v.is_valid and v.is_boundary: v.co.z = zc
    lu = bc.loops.layers.uv.active or bc.loops.layers.uv.new("UVMap"); bc.normal_update()
    for f in bc.faces:
        f.smooth = True; f.material_index = 0; n = f.normal; k = 1.6
        for l in f.loops: q = l.vert.co; l[lu].uv = (q.y * k, q.z * k) if abs(n.x) > abs(n.y) else (q.x * k + 0.37, q.z * k)
    me = bpy.data.meshes.new(nombre); bc.to_mesh(me); bc.free(); me.materials.clear(); me.materials.append(mat)
    o = bpy.data.objects.new(nombre, me); bpy.context.collection.objects.link(o)
    for g in cuerpo.vertex_groups: o.vertex_groups.new(name=g.name)
    if grosor:
        s = o.modifiers.new("g", 'SOLIDIFY'); s.thickness = grosor; s.offset = 1.0 if False else -1.0; s.use_rim = True
        with bpy.context.temp_override(object=o, active_object=o): bpy.ops.object.modifier_apply(modifier="g")
    print("CIUDAD", nombre, len(o.data.polygons)); return o


def pantalon(cuerpo, nuestro, nombre, color, ruedo=0.075, boca=0.093, mugre=0.3, z_arriba=0.11):
    """Pantalón recto de paño: tubo derecho desde el muslo, que cae sobre el zapato."""
    B = nuestro.data.bones; zc = B["Hips"].head_local.z + z_arriba; zk = B["LowerLeg_R"].head_local.z; ze = B["UpperLeg_R"].head_local.z - 0.09; xm = B["Hips"].head_local.x
    nm = {g.index: g.name for g in cuerpo.vertex_groups}; bc = bmesh.new(); bc.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bc, faces=bc.faces[:]); capa = bc.verts.layers.deform.active
    corte = B["LowerLeg_R"].tail_local.z + 0.035          # del tobillo para abajo la tela se arma aparte
    pierna = lambda v: sum(w for g, w in v[capa].items() if nm[g].startswith(("Hips", "UpperLeg", "LowerLeg", "Spine", "Foot"))) > 0.5
    bmesh.ops.delete(bc, geom=[f for f in bc.faces if not all(pierna(v) for v in f.verts) or not corte < f.calc_center_median().z < zc], context='FACES'); bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS')
    bmesh.ops.remove_doubles(bc, verts=bc.verts[:], dist=0.0005)
    if len(bc.faces) < 6000: bmesh.ops.subdivide_edges(bc, edges=bc.edges[:], cuts=1, use_grid_fill=True, smooth=0.6)
    for _ in range(22): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True)
    bc.normal_update(); nue = {}
    zmin = min(v.co.z for v in bc.verts)
    for v in bc.verts:
        z = v.co.z; s = 1 if v.co.x > xm else -1; L = "R" if s > 0 else "L"; b = B["UpperLeg_" + L] if z > zk else B["LowerLeg_" + L]; a, c = b.head_local, b.tail_local
        eje = a + (c - a) * min(1, max(0, (z - a.z) / (c.z - a.z))); eje = eje + Vector((0, 0.012 * _s((zk - z) / 0.2), 0)); d = Vector((v.co.x - eje.x, v.co.y - eje.y, 0)); r0 = d.length; d = d / max(r0, 1e-5); an = math.atan2(d.y, d.x)
        n = Vector((v.normal.x, v.normal.y, v.normal.z * 0.3)); n = n.normalized() if n.length > 0.1 else v.normal
        alto = v.co + n * (0.015 + 0.006 * _s((zc - 0.04 - z) / 0.2)); t = _s((ze - 0.02 - z) / 0.16)
        R = max(r0 + 0.012, 0.084 + (boca - 0.084) * _s((zk + 0.10 - z) / 0.42)); R += (0.55 * math.sin(an * 5 + z * 6) + 0.45 * math.sin(an * 9 - z * 9 + s)) * 0.0045
        R += 0.0035 * math.exp(-((z - zk) / 0.07) ** 2) * math.sin(z * 100 + 2 * math.sin(an * 2)) + 0.005 * math.exp(-((z - corte - 0.03) / 0.06) ** 2) * math.sin(z * 90 + 2.4 * math.sin(an + s))
        p = alto.lerp(Vector((eje.x, eje.y, z)) + d * R, t)
        if z < ze: p.x = xm + s * max((p.x - xm) * s, 0.004)
        nue[v] = p
    for v, p in nue.items(): v.co = p
    for _ in range(3): bmesh.ops.smooth_vert(bc, verts=[v for v in bc.verts if not v.is_boundary], factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    for v in bc.verts:
        if v.is_boundary and v.co.z > zc - 0.05: v.co.z = zc
        elif v.is_boundary and v.co.z < corte + 0.05: v.co.z = corte
    # la botamanga: dos aros más hasta el ruedo, más largo atrás
    bajos = [e for e in bc.edges if e.is_boundary and max(v.co.z for v in e.verts) < corte + 0.01]
    for h, k in (((corte + ruedo) / 2, 1.02), (ruedo, 1.05), (ruedo + 0.004, 0.97)):
        g = bmesh.ops.extrude_edge_only(bc, edges=bajos)["geom"]; vs = [x for x in g if isinstance(x, bmesh.types.BMVert)]; bajos = [x for x in g if isinstance(x, bmesh.types.BMEdge) and x.is_boundary]
        for s in (-1, 1):
            q = [v for v in vs if (v.co.x - xm) * s > 0]; m = sum((v.co for v in q), Vector()) / len(q)
            for v in q: v.co = Vector((m.x + (v.co.x - m.x) * k, m.y + (v.co.y - m.y) * k, h - (0.020 * _s((v.co.y - m.y) / 0.08 + 0.3) if h < corte - 0.02 or k < 1 else 0)))
    bmesh.ops.recalc_face_normals(bc, faces=bc.faces[:]); lu = bc.loops.layers.uv.active or bc.loops.layers.uv.new("UVMap")
    for f in bc.faces:
        f.smooth = True; f.material_index = 0; cx = f.calc_center_median(); s = 1 if cx.x > 0 else -1; u0 = math.atan2(cx.y, cx.x - s * 0.1) / (2 * math.pi) + 0.5
        for l in f.loops:
            u = math.atan2(l.vert.co.y, l.vert.co.x - s * 0.1) / (2 * math.pi) + 0.5; u -= round(u - u0); l[lu].uv = (u, l.vert.co.z)
    me = bpy.data.meshes.new("pollera_ropaabajo"); bc.to_mesh(me); bc.free(); me.materials.clear(); me.materials.append(tela(f"{nombre}_ropaabajo", color, semilla=13, mugre=mugre, trama=0.45, repite=4))
    o = bpy.data.objects.new("pollera_ropaabajo", me); bpy.context.collection.objects.link(o)
    for g in cuerpo.vertex_groups: o.vertex_groups.new(name=g.name)
    for lado in ("R", "L"):          # el ruedo sigue a la pantorrilla, no al pie
        f, t, d = (o.vertex_groups[h + lado] for h in ("Foot_", "LowerLeg_", "Toes_"))
        for v in me.vertices:
            w = sum(g.weight for g in v.groups if g.group in (f.index, d.index))
            if w > 0: t.add([v.index], w, 'ADD'); f.remove([v.index]); d.remove([v.index])
    print("CIUDAD pantalón", len(me.polygons)); return o


def pesos_faldon(o, nuestro, sigue=0.8, pant=0.0, medio=0.09):
    """Peso de lo que cuelga de la cintura: arriba cadera, abajo muslos, pasando de a poco de una pierna a la otra."""
    B = nuestro.data.bones; zc = B["Hips"].head_local.z + 0.05; zr = B["LowerLeg_R"].head_local.z; e = B["Hips"].head_local; o.vertex_groups.clear()
    g = {h: o.vertex_groups.new(name=h) for h in ("Hips", "Spine", "UpperLeg_R", "UpperLeg_L", "LowerLeg_R", "LowerLeg_L")}
    for v in o.data.vertices:
        baja = (zc - v.co.z) / (zc - zr); k = sigue * _s(baja); m = medio + 0.03 * min(1.5, max(0, baja)); der = _s((v.co.x - e.x + m) / (2 * m)); arr = 0.4 * _s((v.co.z - zc) / 0.10)
        pa = pant * _s((zr + 0.05 - v.co.z) / 0.3)
        for h, w in (("Hips", (1 - k) * (1 - arr)), ("Spine", (1 - k) * arr), ("UpperLeg_R", k * der * (1 - pa)), ("UpperLeg_L", k * (1 - der) * (1 - pa)), ("LowerLeg_R", k * der * pa), ("LowerLeg_L", k * (1 - der) * pa)):
            if w > 0.004: g[h].add([v.index], w, 'REPLACE')
    return o


def faldon(nuestro, arriba, debajo, mat, z0, z1, vuelo=0.09, abierto=True, nombre="faldon_ropamed", aire=0.016, n=72, filas=22, x_borde=(0.05, 0.085), pliegues=1.0, grosor=0.003):
    """Faldones de la levita (abiertos adelante) o falda de la sotana (cerrada): de la costura de la cintura para abajo."""
    ta, td = _arbol(arriba, True), _arbol(debajo, True); eje = nuestro.data.bones["Spine"].head_local
    def rad(ar, a, z, falta=0.0):
        d = Vector((math.cos(a), math.sin(a), 0)); o = Vector((eje.x, eje.y, z)); h = ar.ray_cast(o + d * 0.6, -d, 0.6); return (h[0] - o).length if h[0] else falta
    F = []; R0 = []
    for j in range(filas):
        t = j / (filas - 1); z = z0 + (z1 - z0) * t; fila = []
        for i in range(n if not abierto else n + 1):
            if abierto:
                xb = x_borde[0] + (x_borde[1] - x_borde[0]) * t; rb = max(0.12, abs(eje.y + 0.13)); d = math.asin(min(0.9, xb / 0.16)); a = -math.pi / 2 + d + (2 * math.pi - 2 * d) * i / n
            else: a = -math.pi / 2 + 2 * math.pi * i / n
            if j == 0: R0.append(rad(ta, a, z0 + 0.006, 0.13) - 0.002)
            tras = _s(math.sin(a) * 0.9 + 0.35)
            r = R0[i] + vuelo * t ** 0.85 * (0.75 + 0.5 * tras); r = max(r, rad(td, a, z) + aire * _s(t / 0.06))
            r += (0.6 * math.sin(a * 8 + 1) + 0.4 * math.sin(a * 13 - z * 3)) * 0.013 * t * pliegues * (0.4 + 0.8 * tras)
            fila.append((a, r, z))
        F.append(fila)
    m = len(F[0])
    for _ in range(4):          # suaviza sin meterse adentro
        for j in range(1, filas):
            r = [q[1] for q in F[j]]; F[j] = [(a, max(x, (r[(i - 1) % m if not abierto else max(0, i - 1)] + x + r[(i + 1) % m if not abierto else min(m - 1, i + 1)]) / 3), z) for i, (a, x, z) in enumerate(F[j])]
        for i in range(m):          # y nunca se angosta hacia abajo
            for j in range(1, filas): a, r, z = F[j][i]; F[j][i] = (a, max(r, F[j - 1][i][1] - 0.002), z)
    o = _pieza(nombre, [[Vector((eje.x + r * math.cos(a), eje.y + r * math.sin(a), z)) for a, r, z in f] for f in F], mat, cerrada=not abierto, grosor=grosor, uv=(2.6, (z0 - z1) * 1.6))
    return pesos_faldon(o, nuestro, 0.95, 0.0, 0.055)


def solapas(cuerpo, nuestro, saco, mat, ab, z_boton, ancho=0.055, cuello=True):
    """Solapas volcadas y cuello de la levita, apoyados sobre el saco."""
    ar = _arbol([saco], True); c, rx, ry = _cuello(cuerpo, nuestro); zt = c.z - 0.045; sal = []
    for s in (-1, 1):
        F = []; ult = None
        for j in range(19):
            t = j / 18; z = z_boton + (zt - z_boton) * t; an = 0.004 + ancho * _s(t / 0.75) ** 0.8 * (1 - 0.10 * _s((t - 0.85) / 0.15)); fila = []
            for u, e in ((-0.004, -0.006), (0.0, 0.002), (0.10, 0.007), (0.4, 0.009), (0.75, 0.008), (0.96, 0.006), (1.0, 0.001)):
                x = c.x + s * (ab(z) + an * u); y = _delante(ar, x + s * 0.002, z, si_no=ult) or -0.1; ult = y; fila.append(Vector((x, y - e, z + 0.012 * u * t)))
            F.append(fila)
        sal.append(_pieza("solapa", F, mat, cerrada=False, uv=(0.15, 0.6)))
    if cuello:
        F = []
        for e, z, k in ((0.020, -0.010, 0), (0.028, 0.012, 0), (0.034, 0.028, 0), (0.040, 0.030, 0), (0.048, 0.022, 0.15), (0.060, 0.004, 0.6), (0.070, -0.014, 1), (0.068, -0.016, 1)):
            fila = []
            for i in range(41):
                a = -math.pi / 2 + 0.50 + (2 * math.pi - 1.0) * i / 40; at = math.sin(a); punta = _s((abs(i - 20) - 12) / 8)
                fila.append(Vector((c.x + (rx + e + 0.006 * k * punta) * math.cos(a), c.y + (ry + e + 0.012 * k * punta) * at, c.z + z + 0.022 * at - 0.040 * punta * (0.55 + 0.45 * k))))
            F.append(fila)
        for fila in F:          # no se hunde en el hombro
            for p in fila:
                h = ar.ray_cast(Vector((p.x, p.y, p.z + 0.25)), Vector((0, 0, -1)), 0.30)
                if h[0] and p.z < h[0].z + 0.004 and abs(p.x - c.x) > 0.06: p.z = h[0].z + 0.004
        sal.append(cenir(_pieza("solapa", F, mat, cerrada=False, uv=(0.8, 0.15)), cuerpo, nuestro, 0.016))
    for o in sal: pesos_cercanos(o, [saco], 4)
    return sal


def botones(arbol, puntos, mat, r=0.0085, h=0.004, alto=1.0, atras=False):
    sal = []
    for x, z in puntos:
        y = _delante(arbol, x, z, atras)
        if y is None: continue
        s = 1 if atras else -1; p = Vector((x, y, z)); an = lambda k, e: [p + Vector((k * math.cos(q), s * e, k * alto * math.sin(q))) for q in (2 * math.pi * j / 12 for j in range(12))]
        sal.append(_pieza("boton", [an(r, -0.002), an(r, h * 0.6), an(r * 0.75, h), an(0.0004, h * 1.05)], mat))
    return sal


def pecho_camisa(cuerpo, nuestro, nombre, color=(0.80, 0.77, 0.70), desde=0.14):
    """Pechera y cuello de la camisa blanca que se ven por el escote del chaleco. Devuelve (camisa entera para apoyar lo de arriba, pechera recortada)."""
    antes = pp.TEXTURAS; o = pp.camisa(cuerpo, nuestro, nombre + "_tmp", color, manga=0.42, suelta=0.004)
    m = tela(f"{nombre}_camisa", color, semilla=17, mugre=0.12, trama=0.35); o.data.materials[0] = m
    import os
    for k in ("ropamed", "boton"):
        f = f"{pp.TEXTURAS}/{nombre}_tmp_{k}.png"
        if os.path.exists(f): os.remove(f)
    for i, x in enumerate(o.data.materials):
        if "boton" in x.name: o.data.materials[i] = _metal(f"{nombre}_nacar", (0.72, 0.70, 0.64))
    c, rx, ry = _cuello(cuerpo, nuestro); sin_vertices(o, isla_cuello(o, c.z)); pa = cuello_parado(cuerpo, nuestro, m, alto=0.036, aire=0.008, abre=0.16)[0]; r = o.copy(); r.data = o.data.copy(); r.name = "camisa_pechera"; bpy.context.collection.objects.link(r)
    bm = bmesh.new(); bm.from_mesh(r.data)
    f = [f for f in bm.faces if not ((abs((q := f.calc_center_median()).x - c.x) < 0.085 and q.y < c.y - 0.02 and q.z > c.z - desde - 0.08) or (q.z > c.z - 0.012 and abs(q.x - c.x) < rx + 0.07 and q.z > c.z - 0.012))]
    bmesh.ops.delete(bm, geom=f, context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(r.data); bm.free(); r = _unir([r, pa], "camisa_pechera")
    return o, r


def chaleco(cuerpo, nuestro, camisa, nombre, color, aire=0.007, zv=0.15, z_abajo=None, reloj=True, ancho=0.165):
    """Frente del chaleco con escote en V, botones, bolsillos y leontina."""
    ar = _arbol([camisa], True); c, rx, ry = _cuello(cuerpo, nuestro); zc = z_abajo or nuestro.data.bones["Hips"].head_local.z + 0.035; mat = tela(f"{nombre}_faja", color, semilla=23, mugre=0.12, trama=0.5, repite=5); F = []; n = 34; m = 26
    zV = c.z - zv
    for j in range(m):
        t = j / (m - 1); fila = []
        for i in range(n + 1):
            x = (i / n - 0.5) * 2 * ancho; ax = abs(x); z0 = zc - 0.022 * _s(1 - abs(ax - 0.028) / 0.05) + 0.03 * ax / ancho; z1 = min(zV + max(0, ax - 0.012) * 1.75, c.z - 0.015); z = z0 + (z1 - z0) * t
            y = _delante(ar, c.x + x, z); fila.append([c.x + x, y if y is not None else 0.0, z, y is not None])
        F.append(fila)
    Y = np.array([[p[1] for p in f] for f in F]); 
    for _ in range(3): Q = np.pad(Y, 1, mode='edge'); Y = np.minimum(Y, (Q[:-2, 1:-1] + Q[2:, 1:-1] + Q[1:-1, :-2] + Q[1:-1, 2:]) / 4)
    P = [[Vector((p[0], Y[j][i] - aire - 0.0015 * (i >= n // 2), p[2])) for i, p in enumerate(f)] for j, f in enumerate(F)]
    P.append([p + Vector((0, 0.006, 0.0)) for p in P[-1]]); P.insert(0, [p + Vector((0, 0.008, 0.001)) for p in P[0]])
    o = _pieza("chaleco", P, mat, cerrada=False, uv=(0.5, 0.7)); sal = [o]; ac = _arbol([o]); oro = _metal(f"{nombre}_bronce", (0.60, 0.45, 0.20))
    sal += botones(ac, [(c.x + 0.004, zV - 0.018 - k * (zV - 0.018 - zc - 0.03) / 5) for k in range(6)], oro, 0.0065, 0.004)
    for s in (-1, 1):          # bolsillo: vivo de la misma tela
        F = [[Vector((c.x + s * (0.055 + 0.055 * u), (_delante(ac, c.x + s * (0.055 + 0.055 * u), zc + 0.075 + 0.008 * u) or -0.1) - e, zc + 0.075 + 0.008 * u + h)) for u in (0, .33, .66, 1)] for h, e in ((-0.008, 0), (-0.007, 0.004), (0.007, 0.004), (0.008, 0))]; sal.append(_pieza("vivo", F, mat, cerrada=False, uv=(0.1, 0.03)))
    if reloj:          # leontina: del ojal al bolsillo
        a, b = (c.x + 0.004, zc + 0.115), (c.x - 0.085, zc + 0.083); cur = []
        for i in range(19): t = i / 18; x = a[0] + (b[0] - a[0]) * t; z = a[1] + (b[1] - a[1]) * t - 0.030 * math.sin(math.pi * t); cur.append(Vector((x, (_delante(ac, x, z) or -0.1) - 0.0035, z)))
        sal.append(_pieza("leontina", [[p + Vector((0, 0.0024 * math.sin(q), (0.0024 + 0.0008 * (i % 2)) * math.cos(q))) for q in (2 * math.pi * k / 6 for k in range(6))] for i, p in enumerate(cur)], oro))
    o = _unir(sal, "chaleco_propio"); pesos_cercanos(o, [camisa], 6); print("CIUDAD chaleco"); return o


def corbata(cuerpo, nuestro, camisa, nombre, color=(0.05, 0.045, 0.05), moño=True):
    """Corbata de seda anudada en moño sobre el cuello de la camisa."""
    c, rx, ry = _cuello(cuerpo, nuestro); mat = tela(f"{nombre}_panuelo", color, trama=0.25, mugre=0.05, semilla=21, repite=3); z = c.z - 0.014
    F = [[Vector((c.x + (rx + e) * math.cos(a), c.y + (ry + e) * math.sin(a), c.z + 0.006 + h + 0.020 * math.sin(a))) for a in (2 * math.pi * i / 40 for i in range(40))] for e, h in ((0.012, -0.012), (0.019, -0.010), (0.021, 0), (0.019, 0.010), (0.012, 0.012))]
    sal = [cenir(_pieza("cinta", F, mat, uv=(2, 0.1)), cuerpo, nuestro, 0.013)]; p = Vector((c.x, min(v.co.y for v in sal[0].data.vertices) - 0.002, z))
    y = _delante(_arbol([camisa]), c.x, z); p.y = min(p.y, (y if y is not None else p.y) - 0.006)
    sal.append(_pieza("nudo", [[p + Vector((0.010 * math.sin(b) * math.cos(a), 0.009 * math.sin(b) * math.sin(a), 0.013 * math.cos(b))) for a in (2 * math.pi * i / 12 for i in range(12))] for b in (0.05 + (math.pi - 0.1) * j / 7 for j in range(8))], mat, uv=(0.2, 0.1)))
    for s in (-1, 1):
        for largo, caida, h0 in ((0.050, 0.004, 0.018), (0.058, 0.030, 0.012)):
            F = []
            for j in range(9):
                t = j / 8; q = p + Vector((s * (0.006 + largo * t), 0.004 + 0.016 * t * t, -caida * t)); h = h0 * (0.45 + 0.75 * _s(t * 1.4)) * (1 - 0.25 * _s((t - 0.85) / 0.15)); F.append([q + Vector((0, -0.005 * math.sin(a) * (1 - 0.4 * t) - 0.002 * math.sin(a * 3 + 1), h * math.cos(a))) for a in (2 * math.pi * k / 10 for k in range(10))])
            sal.append(_pieza("ala", F, mat, uv=(0.2, 0.2)))
    o = _unir(sal, "panuelo_corbata"); pesos_cercanos(o, [cuerpo, camisa], 6); return o


def puños(cuerpo, nuestro, sobre, mat, t0, t1, aire, nombre="puno", vuelo=0.0, pliegue=0.0, lados=32, tope=9.0):
    """Aro alrededor de cada antebrazo entre t0 y t1 (fracción del hueso), separado 'aire' de lo que haya debajo."""
    ar = _arbol([sobre]); sal = []
    for L in ("R", "L"):
        b = nuestro.data.bones["LowerArm_" + L]; d = b.tail_local - b.head_local; d1 = d.normalized(); u = d1.cross(Vector((0, 1, 0))).normalized(); w = d1.cross(u); F = []
        def R_(t, q):
            dr = u * math.cos(q) + w * math.sin(q); o = b.head_local + d * t; h = ar.ray_cast(o + dr * 0.10, -dr, 0.10); return (h[0] - o).length if h[0] else 0.032
        for t, e in ((0, -0.004), (0, aire), (0.12, aire + 0.0015), (0.5, aire + vuelo * 0.35), (0.88, aire + vuelo * 0.85), (1, aire + vuelo), (1.0, aire + vuelo - 0.003), (0.75, max(0.001, aire + vuelo * 0.7 - 0.005))):
            fila = []
            for i in range(lados):
                q = 2 * math.pi * i / lados; dr = u * math.cos(q) + w * math.sin(q); fila.append((dr, R_(min(t0 + (t1 - t0) * t, tope), q)))
            rs = [x[1] for x in fila]; rs = [max(x, (rs[k - 1] + rs[(k + 1) % lados]) / 2) for k, x in enumerate(rs)]; fila = [b.head_local + d * (t0 + (t1 - t0) * t) + dr * (x + e + pliegue * t * math.sin(k * 2 * math.pi / lados * 9)) for k, ((dr, _), x) in enumerate(zip(fila, rs))]
            F.append(fila)
        o = _pieza(nombre, F, mat, uv=(0.5, 0.1)); _pesos_copia(o, sobre); sal.append(o)
    return sal


def cuello_parado(cuerpo, nuestro, mat, alto=0.045, aire=0.014, abre=0.10, vivo=None, nombre="cuello"):
    c, rx, ry = _cuello(cuerpo, nuestro); sal = []
    def aro(perfil, m):
        F = []
        for e, h in perfil:
            F.append([Vector((c.x + (rx + e) * math.cos(a), c.y + (ry + e) * math.sin(a), c.z + h + 0.022 * math.sin(a))) for a in (-math.pi / 2 + abre + (2 * math.pi - 2 * abre) * i / 44 for i in range(45))])
        return cenir(_pieza(nombre, F, m, cerrada=False, uv=(0.9, 0.1)), cuerpo, nuestro, 0.012)
    sal.append(aro(((aire + 0.007, -0.012), (aire + 0.004, 0.004), (aire + 0.002, alto * 0.6), (aire + 0.001, alto), (aire - 0.003, alto + 0.001), (aire - 0.004, 0.0)), mat))
    if vivo: sal.append(aro(((aire + 0.000, alto - 0.007), (aire + 0.0035, alto - 0.006), (aire + 0.0035, alto + 0.001), (aire - 0.004, alto + 0.0025)), vivo))
    for o in sal: pesos_cercanos(o, [cuerpo], 8)
    return sal


def correa(nuestro, sobre, mat, hombro=(0.085, None), cadera=(-0.17, None), ancho=0.045, aire=0.005):
    """Bandolera: da la vuelta al torso en un plano inclinado, del hombro a la cadera contraria."""
    ar = _arbol(sobre, True); B = nuestro.data.bones; y0 = B["Spine"].head_local.y; zh = hombro[1] or B["Neck"].head_local.z + 0.02; zk = cadera[1] or B["Hips"].head_local.z + 0.05
    a, b = Vector((hombro[0], y0, zh)), Vector((cadera[0], y0, zk)); e1 = (a - b).normalized(); nor = e1.cross(Vector((0, 1, 0))).normalized(); cen = (a + b) / 2; n = 72; R = []
    for i in range(n):
        q = 2 * math.pi * i / n; dr = e1 * math.cos(q) + Vector((0, 1, 0)) * math.sin(q); m = 0
        for k in (-0.5, 0, 0.5): h = ar.ray_cast(cen + nor * ancho * k + dr * 0.5, -dr, 0.5); m = max(m, (h[0] - cen - nor * ancho * k).length if h[0] else 0)
        R.append(m)
    for _ in range(6): R = [max(r, (R[i - 1] + R[(i + 1) % n]) / 2) for i, r in enumerate(R)]
    for _ in range(2): R = [max(r, (R[i - 1] + r + R[(i + 1) % n]) / 3) for i, r in enumerate(R)]
    F = [[cen + nor * ancho * k + (e1 * math.cos(2 * math.pi * i / n) + Vector((0, 1, 0)) * math.sin(2 * math.pi * i / n)) * (R[i] + e) for i in range(n)] for k, e in ((-0.5, aire - 0.006), (-0.5, aire), (-0.2, aire + 0.0015), (0.2, aire + 0.0015), (0.5, aire), (0.5, aire - 0.006))]
    o = _pieza("correa", F, mat, uv=(6, 0.2)); return pesos_cercanos(o, sobre, 6)


def tirador_ancho(nuestro, ropas, nombre):
    """Tirador del Gallego: cinto muy ancho de cuero, con guardas repujadas, dos hileras de monedas y una hebilla grande de plata."""
    c = pp.Contorno(nuestro, ropas); z = nuestro.data.bones["Hips"].head_local.z + 0.072; alto = 0.105; cuero = _cuero(f"{nombre}_cuero", (0.27, 0.145, 0.075)); osc = _cuero(f"{nombre}_cuero2", (0.14, 0.08, 0.05)); pl = _metal(f"{nombre}_plata", (0.70, 0.68, 0.62)); sal = []
    perf = ((-0.02, -0.012), (0, 0.002), (0.05, 0.006), (0.35, 0.0085), (0.65, 0.0085), (0.95, 0.006), (1, 0.002), (1.02, -0.012)); ani = lambda P, m, uv: _pieza("tir", [c.anillo(z - alto / 2 + alto * t, e) for t, e in P], m, uv=uv)
    sal.append(ani(perf, cuero, (5, 0.8)))
    for t0 in (0.07, 0.86): sal.append(ani(((t0, 0.004), (t0, 0.0105), (t0 + 0.07, 0.0105), (t0 + 0.07, 0.004)), osc, (6, 0.1)))
    fr = c.na // 4; en = lambda a, dz, e: c.punto(a + 0.5, z + dz, max(c.radio(int(math.floor(a)) % c.na + i if 0 <= int(math.floor(a)) + i < c.na else 0, z) for i in (-1, 0, 1)) + e)
    def disco(p, n, r, g, lados=18, k=1.0):
        u = n.cross(Vector((0, 0, 1))).normalized(); w = n.cross(u); an = lambda q, h: [p + (u * math.cos(t) * k + w * math.sin(t)) * r * q + n * h for t in (2 * math.pi * i / lados for i in range(lados))]
        return _pieza("moneda", [an(1, -0.003), an(1, g * .6), an(.92, g), an(.80, g), an(.74, g * .55), an(.42, g * .6), an(.34, g * 1.25), an(.02, g * 1.4)], pl)
    for d in range(8, 27, 3):
        for s in (-1, 1): p = en(fr + s * d, 0, 0.0085); n = Vector((p.x - c.eje.x, p.y - c.eje.y, 0)).normalized(); sal.append(disco(p, n, 0.0145, 0.004))
    # hebilla: placa ovalada con roseta, y dos rosetas menores unidas por cadenas
    p0 = en(fr, 0, 0.012); p0.y -= 0.002; F = []
    for r, e in ((1.0, -0.004), (1.0, 0.004), (0.94, 0.007), (0.84, 0.007), (0.80, 0.0045), (0.55, 0.005), (0.50, 0.0085), (0.30, 0.010), (0.26, 0.0075), (0.02, 0.012)):
        F.append([p0 + Vector((math.cos(a) * 0.060 * r * (1 + (0.03 * math.cos(a * 16) if 0.8 < r else 0)), -e, math.sin(a) * 0.046 * r * (1 + (0.03 * math.cos(a * 16) if 0.8 < r else 0)))) for a in (2 * math.pi * i / 64 for i in range(64))])
    sal.append(_pieza("hebilla", F, pl))
    for k in range(8): a = 2 * math.pi * k / 8; sal.append(disco(p0 + Vector((0.041 * math.cos(a), -0.0045, 0.031 * math.sin(a))), Vector((0, -1, 0)), 0.0055, 0.0035, 8))
    for o in sal: rigido(o, "Hips")
    for o in sal[:3]:
        o.vertex_groups.clear(); hs, sp = o.vertex_groups.new(name="Hips"), o.vertex_groups.new(name="Spine")
        for v in o.data.vertices: k = _s((v.co.z - z - 0.02) / 0.08) * 0.5; hs.add([v.index], 1 - k, 'REPLACE'); sp.add([v.index], k, 'REPLACE')
    return _unir(sal, "cinto_propio")


# ---------- mujeres ----------
def mirinaque(nuestro, corpiño, nombre, color, volados=False, largo=0.03, color2=None):
    """Pollera acampanada sobre miriñaque: óvalo con más vuelo atrás. Con volados: tres hileras de tela fruncida con su cinta."""
    B = nuestro.data.bones; e = B["Hips"].head_local; zc = B["Spine"].head_local.z + 0.030; c = pp.Contorno(nuestro, corpiño); mat = tela(f"{nombre}_ropaabajo", color, semilla=29, mugre=0.08, trama=0.35, repite=3)
    n = 120; Hz = zc - largo; r0 = [c.radio(int((a / n) * c.na), zc) for a in range(n)]
    for _ in range(6): r0 = [(r0[i - 1] + 2 * r + r0[(i + 1) % n]) / 4 for i, r in enumerate(r0)]
    def punto(i, t, sal=0.0, z=None, frunce=1.0):
        a = 2 * math.pi * i / n - math.pi; ce = _s(math.sin(a) * 0.5 + 0.5); per = (1 - (1 - min(1, t * 1.02)) ** 2.3) ** 0.62          # campana: se abre enseguida y cae casi recta
        rx = 0.50; ry = 0.44 + 0.18 * ce; R = 1 / math.sqrt((math.cos(a) / rx) ** 2 + (math.sin(a) / ry) ** 2); base = r0[i % n] + 0.006; r = base + (R - base) * per
        onda = (0.55 * math.sin(a * 17 + 0.5) + 0.45 * math.sin(a * 29 + 2)) * (0.004 + 0.010 * t) * frunce * _s(t / 0.05); r += onda + sal
        return Vector((e.x + r * math.cos(a), e.y + r * math.sin(a), (zc - Hz * t) if z is None else z))
    T = [0, 0.012, 0.03, 0.055, 0.085, 0.12, 0.16, 0.21, 0.27, 0.34, 0.42, 0.50, 0.58, 0.66, 0.74, 0.82, 0.90, 0.96, 1.0]
    F = [[punto(i, t) for i in range(n)] for t in T] + [[punto(i, 0.985, -0.012) for i in range(n)]]; ob = [_pieza("mirinaque_ropaabajo", F, mat, uv=(5, 1.4))]
    cinta = tela(f"{nombre}_faja", color2 or tuple(x * 0.45 for x in color), semilla=31, mugre=0.05, trama=0.2, repite=3)
    def fruncido(t0, t1, vuelo, m):
        k = 4; N = n * k; filas = []
        for j, (u, s) in enumerate(((0, 0.004), (0.03, 0.012), (0.25, 0.5), (0.5, 0.8), (0.8, 1.0), (1.0, 1.08))):
            t = t0 + (t1 - t0) * u; fila = []
            for i in range(N):
                p = punto(i // k, t); q = punto(i // k + 1, t); p = p.lerp(q, (i % k) / k); a = 2 * math.pi * i / N; d = Vector((p.x - e.x, p.y - e.y, 0)).normalized()
                on = math.sin(i * 2 * math.pi / 8 + 0.8 * math.sin(a * 11)) * 0.010 * u; fila.append(p + d * (0.004 + vuelo * s * (u > 0) + on) + Vector((0, 0, 0.004 * math.sin(a * 23) * u)))
            filas.append(fila)
        return _pieza("volado", filas, m, uv=(14, 0.25))
    def tira(t, alto, m, sal=0.010): return _pieza("cinta", [[punto(i, t + d, s) for i in range(n)] for d, s in ((-alto, 0.002), (-alto, sal), (0, sal + 0.001), (alto, sal), (alto, 0.002))], m, uv=(8, 0.05))
    if volados:
        for t0, t1 in ((0.33, 0.57), (0.55, 0.79), (0.77, 0.995)): ob += [fruncido(t0, t1, 0.030, mat), tira(t0 + 0.004, 0.009, cinta, 0.014)]
    else: ob += [tira(0.86, 0.016, cinta), tira(0.80, 0.006, cinta)]
    for o in ob: pesos_faldon(o, nuestro, sigue=0.32)
    o = _unir(ob, "pollera_ropaabajo"); o["mirinaque"] = 1
    # cinto de tela sobre la costura
    ci = _pieza("cinto", [[punto(i, 0, s, zc + h) + Vector((0, 0, 0.0)) for i in range(n)] for h, s in ((-0.012, 0.0), (-0.012, 0.006), (0.0, 0.007), (0.022, 0.006), (0.022, 0.0))], cinta, uv=(4, 0.1)); pesos_faldon(ci, nuestro, 0.1)
    print("CIUDAD miriñaque", len(o.data.polygons)); return [o, _unir([ci], "cinto_propio")]


def cortar_abajo(o, z, brazos=True):
    """Saca de una prenda entera todo lo que cuelga por debajo de z (menos las mangas)."""
    nm = {g.index: g.name for g in o.vertex_groups}; bm = bmesh.new(); bm.from_mesh(o.data); capa = bm.verts.layers.deform.active
    es = lambda f: sum(w for v in f.verts for g, w in v[capa].items() if nm[g].startswith(("UpperArm", "LowerArm", "Hand"))) / len(f.verts) > 0.4
    f = [f for f in bm.faces if f.calc_center_median().z < z and not es(f)]; bmesh.ops.delete(bm, geom=f, context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(o.data); bm.free(); print("CIUDAD recorte", len(f), "caras")


def encaje(cuerpo, nuestro, sobre, nombre, camafeo=True):
    """Cuellito de encaje volcado con camafeo, y volado de encaje en los puños."""
    mat = tela(f"{nombre}_encaje", (0.86, 0.83, 0.76), trama=0.7, mugre=0.05, semilla=37, repite=6); c, rx, ry = _cuello(cuerpo, nuestro); F = []; ar = _arbol([sobre], True)
    for e, h, k in ((0.010, 0.006, 0), (0.014, 0.022, 0), (0.020, 0.030, 0), (0.028, 0.026, 0.2), (0.042, 0.008, 0.7), (0.054, -0.010, 1)):
        F.append([Vector((c.x + (rx + e + 0.005 * k * math.cos(i * math.pi / 2)) * math.cos(a), c.y + (ry + e + 0.005 * k * math.cos(i * math.pi / 2)) * math.sin(a), c.z + h + 0.020 * math.sin(a) - 0.012 * k * max(0, -math.sin(a)))) for i, a in ((i, -math.pi / 2 + 0.06 + (2 * math.pi - 0.12) * i / 96) for i in range(97))])
    for f in F:
        for p in f:
            h = ar.ray_cast(Vector((p.x, p.y, p.z + 0.2)), Vector((0, 0, -1)), 0.25)
            if h[0] and abs(p.x - c.x) > 0.05 and p.z < h[0].z + 0.004: p.z = h[0].z + 0.004
            y = _delante(ar, p.x, p.z)
            if y is not None and p.y < c.y - 0.02 and p.y > y - 0.004: p.y = y - 0.004
    sal = [_pieza("encaje", F, mat, cerrada=False, uv=(3, 0.2))]
    if camafeo:
        p = Vector((c.x, min(q.y for f in F for q in f if abs(q.x - c.x) < 0.02) - 0.002, c.z - 0.020)); oro = _metal(f"{nombre}_oro", (0.68, 0.52, 0.24)); nac = _metal(f"{nombre}_nacar", (0.80, 0.70, 0.62))
        an = lambda k, e: [p + Vector((0.013 * k * math.cos(q), -e, 0.017 * k * math.sin(q))) for q in (2 * math.pi * j / 20 for j in range(20))]
        sal += [_pieza("camafeo", [an(1, -0.004), an(1, 0.003), an(0.86, 0.0045), an(0.80, 0.003)], oro), _pieza("camafeo", [an(0.82, 0.003), an(0.5, 0.006), an(0.02, 0.007)], nac)]
    for o in sal: pesos_cercanos(o, [cuerpo, sobre], 6)
    return _unir(sal, "adorno_encaje")


def delantal(nuestro, pollera, saco, nombre, color=(0.78, 0.74, 0.66)):
    """Delantal de lino atado a la cintura, con bolsillo y moño atrás."""
    ar = _arbol([pollera, saco], True); zc = nuestro.data.bones["Spine"].head_local.z + 0.02; z1 = 0.34; mat = tela(f"{nombre}_faja", color, semilla=33, mugre=0.35, trama=0.7, repite=3); F = []; n = 34; m = 34; x0 = nuestro.data.bones["Hips"].head_local.x
    Y = np.zeros((m, n + 1)); X = np.zeros((m, n + 1)); Z = np.zeros((m, n + 1))
    for j in range(m):
        t = j / (m - 1)
        for i in range(n + 1):
            u = (i / n - 0.5) * 2; X[j, i] = x0 + u * (0.115 + 0.085 * _s(t * 1.3)); Z[j, i] = zc + (z1 - zc) * t + 0.025 * abs(u) ** 6 * _s((t - .8) / .2) + 0.004 * math.sin(u * 14); y = _delante(ar, X[j, i], Z[j, i]); Y[j, i] = y if y is not None else Y[j - 1, i]
    for _ in range(12): Q = np.pad(Y, 1, mode='edge'); Y = np.minimum(Y, (Q[:-2, 1:-1] + Q[2:, 1:-1] + Q[1:-1, :-2] + Q[1:-1, 2:]) / 4)
    for j in range(m):
        t = j / (m - 1); F.append([Vector((X[j, i], Y[j, i] - 0.012 - 0.014 * t - 0.005 * _s(t * 3) * math.sin(i / n * 22 + 1) * (1 - 0.3 * t), Z[j, i])) for i in range(n + 1)])
    sal = [_pieza("delantal", F, mat, cerrada=False, grosor=0.0025, uv=(0.8, 1.3))]; c = pp.Contorno(nuestro, [pollera, saco]); z = zc
    sal.append(_pieza("cinta", [c.anillo(z + h, e) for h, e in ((-0.016, 0.0), (-0.016, 0.006), (0.0, 0.012), (0.016, 0.006), (0.016, 0.0))], mat, uv=(4, 0.05)))
    p = c.punto(c.na * 3 // 4 + 0.5, z, c.radio(c.na * 3 // 4, z) + 0.016)
    for s in (-1, 1):
        sal.append(_pieza("lazo", [[p + Vector((s * (0.005 + 0.06 * math.sin(q) ** 2 + 0.004 * k), 0.006 + 0.012 * math.sin(q), 0.028 * math.sin(2 * q) - 0.010 * math.sin(q) ** 2 + h)) for q in (math.pi * i / 20 for i in range(21))] for k, h in ((0, -0.010), (1, 0.010))], mat, cerrada=False, grosor=0.002, uv=(0.3, 0.05)))
        G = []
        for i in range(12): t = i / 11; zz = p.z - 0.27 * t; y = _delante(ar, p.x + s * (0.012 + 0.03 * t), zz, True, p.y) + 0.010; G.append([Vector((p.x + s * (0.012 + 0.03 * t) + d, max(y, p.y - 0.004), zz)) for d in (-0.014, 0, 0.014)])
        sal.append(_pieza("lazo", G, mat, cerrada=False, grosor=0.002, uv=(0.1, 0.5)))
    o = _unir(sal, "cinto_delantal"); pesos_cercanos(o, [pollera, saco], 6); return o


def panuelo_cabeza(cab, nombre, color):
    """Pañuelo atado en la nuca: tapa el pelo desde la frente, por detrás de las orejas."""
    mat = tela(f"{nombre}_panuelo", color, trama=0.5, mugre=0.2, semilla=45, repite=2); F = []; n = 56; c = cab.c
    def borde(a): g = abs(math.degrees(a)); return cab.ojo.z + (0.062 - 0.012 * _s(g / 60) - 0.075 * _s((g - 55) / 60) - 0.028 * _s((g - 120) / 50))          # a = 0 adelante
    def piel(a, el):
        d = Vector((math.sin(a) * math.cos(el), -math.cos(a) * math.cos(el), math.sin(el))); p, no = cab.piel(d); return p, d
    for a in [2 * math.pi * i / n - math.pi for i in range(n)]:
        zb = borde(a); lo, hi = -1.2, 1.2
        for _ in range(18):
            m = (lo + hi) / 2; p, d = piel(a, m)
            if p is None or p.z < zb: lo = m
            else: hi = m
        F.append([lo + (math.pi / 2 - 0.01 - lo) * (j / 15) for j in range(16)])
    G = []
    for j in range(16):
        fila = []
        for i in range(n):
            a = 2 * math.pi * i / n - math.pi; p, d = piel(a, F[i][j]); t = j / 15; e = 0.006 + 0.012 * _s(t / 0.25) + 0.010 * _s(abs(a) / 2.6 - 0.35) * _s(t / 0.2) + 0.0028 * math.sin(a * 13 + t * 6) * (1 - t); fila.append((p if p is not None else c + d * 0.1) + d * e)
        G.append(fila)
    for _ in range(3): G = [G[0]] + [[(G[j][i - 1] + G[j][(i + 1) % n] + G[j - 1][i] + G[min(15, j + 1)][i] + G[j][i] * 2) / 6 for i in range(n)] for j in range(1, 16)]
    G.insert(0, [p + (c - p).normalized() * 0.010 for p in G[0]]); sal = [_pieza("tela", G, mat, uv=(2, 1))]
    p = G[1][0] + Vector((0, 0.010, 0.004)); sal.append(_pieza("nudo", [[p + Vector((0.017 * math.sin(b) * math.cos(a), 0.012 * math.sin(b) * math.sin(a), 0.014 * math.cos(b))) for a in (2 * math.pi * i / 12 for i in range(12))] for b in (0.05 + (math.pi - 0.1) * j / 7 for j in range(8))], mat, uv=(0.2, 0.1)))
    for s in (-1, 1): sal.append(_pieza("punta", [[p + Vector((s * (0.008 + 0.045 * t) + u * (0.010 + 0.034 * _s(t * 1.5) * (1 - 0.8 * _s((t - .6) / .4))), 0.006 + 0.010 * t + 0.004 * math.cos(u * 6), -0.085 * t)) for u in (-1, -.5, 0, .5, 1)] for t in (i / 8 for i in range(9))], mat, cerrada=False, grosor=0.002, uv=(0.3, 0.4)))
    return rigido(_unir(sal, "sombrero_panuelo"), "Head")


# ---------- personajes ----------
NEGRO, MARRON = (0.06, 0.052, 0.048), (0.17, 0.105, 0.065)
HOMBRES = {
    "Gallego": dict(delgado=0.08, calzado=("bota", (0.19, 0.115, 0.07), 0.44), tono=(0.92, 0.80, 0.71), edad=("madura", 0.7, 0.05), pelo=(0.115, 0.075, 0.05), raices=0.45),
    "Senor": dict(delgado=0.10, calzado=("zapato", NEGRO, None), tono=(0.98, 0.88, 0.80), edad=("vieja", 0.85, 0.35), pelo=(0.20, 0.17, 0.145), raices=0.15),
    "Oficial": dict(delgado=0.30, calzado=("zapato", NEGRO, None), tono=(0.90, 0.80, 0.72), edad=("vieja", 0.95, 0.2), pelo=(0.095, 0.07, 0.055), raices=0.30),
    "Cura": dict(delgado=0.16, calzado=("bota", NEGRO, 0.42), tono=(1.0, 0.92, 0.86), edad=("vieja", 0.9, 0.3), pelo=(0.24, 0.22, 0.20), raices=0.10),
    "Trabajador": dict(delgado=0.20, calzado=("zapato", (0.20, 0.15, 0.10), None), tono=(0.82, 0.69, 0.59), edad=("madura", 0.8, 0.15), pelo=(0.085, 0.062, 0.05), raices=0.40),
}
MUJERES = {
    "Senora": dict(ropa="victoriano", calzado=("bota", NEGRO, 0.27), piel=((1.05, 1.01, 0.98), ("mujer_madura", 0.8, 0.05)), color=(0.36, 0.43, 0.36)),
    "SenoraVolados": dict(ropa="victoriano", calzado=("bota", NEGRO, 0.27), piel=((1.10, 1.06, 1.04), ("mujer_madura", 0.25, 0.0)), color=(0.74, 0.44, 0.52), volados=True),
    "Vendedora": dict(ropa=[("pobre", "arriba"), ("pobre", "abajo")], calzado=("bota", MARRON, 0.27), piel=((0.84, 0.73, 0.65), ("mujer_vieja", 0.8, 0.4))),
}


def construir(nombre):
    import cc_base as cb
    pp.TEXTURAS = cb.TEXTURAS
    if nombre in MUJERES: return _mujer(cb, nombre, MUJERES[nombre])
    cfg = HOMBRES[nombre]; arm, mallas = cb.importar("hombre"); cb.pose_a(arm); cuerpo = next(o for o in mallas if o.name == "CC_Base_Body")
    for o in mallas: cb.hornear(o, 1.0)
    for o in mallas: cb.reducir(o)
    nuestro, geom = cb.esqueleto(arm, 1.0, "Pinky"); bpy.data.objects.remove(arm)
    for o in mallas: cb.juntar_pesos(o)
    cb.adelgazar(cuerpo, geom, cfg["delgado"]); B = nuestro.data.bones; cab = pp.Cabeza(cuerpo); c, rx, ry = _cuello(cuerpo, nuestro); zh = B["Hips"].head_local.z; extra = []; pelo = []; pc = cfg["pelo"]
    if nombre == "Gallego":
        ropas = [pp.camisa(cuerpo, nuestro, nombre, (0.80, 0.77, 0.70), manga=0.62, suelta=0.030), pp.bombacha(cuerpo, nuestro, nombre, (0.31, 0.265, 0.215), z_abajo=0.375, suelta=0.045)]; cenir(ropas[0], cuerpo, nuestro)
        extra = [tirador_ancho(nuestro, ropas, nombre)] + pp.panuelo(nuestro, cuerpo, ropas, nombre, (0.42, 0.085, 0.07)); piel = (0.40, zh + 0.06); tapa = dict()
        pp.facciones(cuerpo, cab, [(0.052, -0.085, 0.026, 0.03, (0.004, 0, 0)), (0, -0.018, 0.010, 0.014, (0, -0.003, 0)), (0.03, 0.022, 0.03, 0.010, (0, -0.002, -0.001))])
        pelo = pp.melena(cab, nombre, pc, largo=0.085, largo_nuca=0.035, cantidad=1100) + pp.bigote_y_barba(cab, nombre, tuple(x * 1.35 for x in pc), bigote=0.028, barba=0.021, canas=0.02, cantidad=1700, hebras=20, fino=1.15) + pp.barba_larga(cab, nombre, tuple(x * 1.4 for x in pc), largo=0.30, bigote=False, menton=True)
    elif nombre == "Senor":
        ent, pech = pecho_camisa(cuerpo, nuestro, nombre); pan = pantalon(cuerpo, nuestro, nombre, (0.24, 0.23, 0.225)); cha = chaleco(cuerpo, nuestro, ent, nombre, (0.72, 0.67, 0.56)); cor = corbata(cuerpo, nuestro, pech, nombre)
        zc = zh + 0.075; zb = zc + 0.10; ab = lambda z: 0.052 + 0.022 * _s((z - zc) / 0.18) - 0.012 * _s((z - c.z + 0.09) / 0.07); paño = tela(f"{nombre}_ropamed", (0.115, 0.115, 0.135), semilla=17, mugre=0.12, trama=0.35, repite=4)
        saco = cascara(cuerpo, nuestro, paño, aire=0.030, manga=0.95, z_abajo=zc, abertura=ab, cuello_aire=0.030, talle=0.004, sobre=[cha, pan])
        fal = faldon(nuestro, [saco], [pan], paño, zc + 0.004, B["LowerLeg_R"].head_local.z + 0.01, vuelo=0.10, x_borde=(ab(zc), 0.095)); sol = solapas(cuerpo, nuestro, saco, paño, ab, zb - 0.05); arS = _arbol([saco], True); ne = _metal(f"{nombre}_boton", (0.10, 0.09, 0.09))
        bo = botones(arS, [(c.x + s * (ab(z) + 0.022), z) for s in (-1, 1) for z in (zc + 0.03, zc + 0.10)], ne, 0.010, 0.004) + botones(arS, [(c.x + s * 0.035, zc + 0.012) for s in (-1, 1)], ne, 0.010, 0.004, atras=True)
        for o in bo: pesos_cercanos(o, [saco], 4)
        cu = puños(cuerpo, nuestro, cuerpo, pech.data.materials[0], 0.86, 1.00, 0.007, "camisa_puno", tope=0.97); vu = puños(cuerpo, nuestro, saco, paño, 0.78, 0.945, 0.003, "vuelta", tope=0.92)
        saco = _unir([saco] + sol + vu, "saco_ropamed"); bpy.data.objects.remove(ent); ropas = [saco, fal, pan]; extra = [pech, cha, cor, _unir(bo, "botones")] + [_unir(cu, "camisa_punos")]; piel = (0.12, zh + 0.10); tapa = dict(tapan=[pech, cha])
        pp.facciones(cuerpo, cab, [(0.052, -0.070, 0.026, 0.03, (0.006, -0.002, -0.001)), (0.034, -0.019, 0.013, 0.005, (0, -0.0018, -0.0005)), (0.012, -0.034, 0.012, 0.012, (0.002, -0.002, 0)), (0, -0.112, 0.03, 0.018, (0, -0.002, -0.003))])
        pelo = pp.melena(cab, nombre, pc, largo=0.060, canas=0.30, cantidad=1000) + pp.bigote_y_barba(cab, nombre, pc, bigote=0.030, canas=0.30)
    elif nombre == "Oficial":
        pan = pantalon(cuerpo, nuestro, nombre, (0.33, 0.34, 0.37), mugre=0.45); zc = zh + 0.025; azul = tela(f"{nombre}_ropamed", (0.115, 0.155, 0.27), semilla=17, mugre=0.35, trama=0.5, repite=4); rojo = tela(f"{nombre}_vivo", (0.40, 0.065, 0.055), semilla=18, mugre=0.25, trama=0.4); oro = _metal(f"{nombre}_oro", (0.62, 0.47, 0.20)); cue = _cuero(f"{nombre}_cuero", (0.075, 0.062, 0.055)); bla = _cuero(f"{nombre}_correaje", (0.60, 0.55, 0.46))
        saco = cascara(cuerpo, nuestro, azul, aire=0.024, manga=0.95, z_abajo=zc, cuello_aire=0.012, talle=0.004, sobre=[pan]); arS = _arbol([saco], True); arT = _arbol([saco])
        ad = cuello_parado(cuerpo, nuestro, rojo, vivo=oro) + puños(cuerpo, nuestro, saco, rojo, 0.72, 0.955, 0.003, "vuelta", tope=0.93) + puños(cuerpo, nuestro, saco, oro, 0.700, 0.722, 0.0045, "galon") + puños(cuerpo, nuestro, saco, oro, 0.665, 0.680, 0.004, "galon")
        bo = botones(arS, [(c.x, c.z - 0.050 - k * (c.z - 0.050 - zc - 0.05) / 7) for k in range(8)], oro, 0.0085, 0.005)
        F = [[Vector((c.x + x, (_delante(arS, c.x + x, z) or -0.1) - e, z)) for x, e in ((-0.024, 0.0002), (-0.022, 0.003), (0.022, 0.003), (0.024, 0.0002))] for z in (c.z - 0.028 - (c.z - 0.030 - zc) * i / 26 for i in range(27))]; ad.append(_pieza("tapeta", F, azul, cerrada=False, uv=(0.08, 0.7)))
        for s in (-1, 1):          # charreteras: tabla de paño con galón
            top = lambda x, y: (lambda h: h[0].z if h[0] else c.z)(arT.ray_cast(Vector((x, y, c.z + 0.3)), Vector((0, 0, -1)), 0.6)); y0 = c.y + 0.004
            for an, e, m, x0, x1 in ((0.026, 0.004, rojo, 0.092, 0.178), (0.019, 0.0065, oro, 0.099, 0.172)):
                F = [[Vector((c.x + s * x, y0 + an * u, top(c.x + s * x, y0) + e2 - 0.0012 * abs(u))) for u, e2 in ((-1.02, -0.012), (-1, e), (0, e + 0.001), (1, e), (1.02, -0.012))] for x in (x0 + (x1 - x0) * i / 8 for i in range(9))]; ad.append(_pieza("charretera", F, m, cerrada=False, uv=(0.1, 0.3)))
        for o in ad + bo:
            if not o.name.startswith(("vuelta", "galon", "cuello")): pesos_cercanos(o, [saco], 6) if not o.name.startswith("charretera") else _pesos_copia(o, saco)
        ropas = [saco, pan]; ci = pp.cinto(nuestro, ropas, nombre, color=(0.075, 0.062, 0.055), z=zh + 0.085)
        co = correa(nuestro, [saco], bla, hombro=(c.x + 0.112, c.z + 0.002), cadera=(c.x - 0.18, zh + 0.05)); cartu = []
        cn = pp.Contorno(nuestro, [saco]); a = cn.na * 5 // 8 + 2          # cartuchera al costado, atrás
        for k in (0,):
            p = cn.punto(3, zh + 0.03, cn.radio(3, zh + 0.05) + 0.026); n = Vector((p.x - cn.eje.x, p.y - cn.eje.y, 0)).normalized(); u = Vector((-n.y, n.x, 0))
            F = [[p + u * 0.055 * w * (abs(math.cos(q)) ** 0.4 * math.copysign(1, math.cos(q))) + n * 0.022 * w * (abs(math.sin(q)) ** 0.4 * math.copysign(1, math.sin(q))) + Vector((0, 0, h)) for q in (2 * math.pi * i / 24 for i in range(24))] for h, w in ((-0.050, 0.02), (-0.050, 0.90), (-0.046, 0.97), (0.0, 1.0), (0.036, 1.0), (0.037, 1.07), (0.046, 1.07), (0.052, 0.95), (0.053, 0.02))]; cartu.append(rigido(_pieza("cartuchera", F, cue, uv=(1, 0.5)), "Hips"))
        ropas = [saco, pan]; extra = [_unir(ad + bo, "adornos_oficial"), _unir([ci[0], co] + cartu, "cinto_propio")]; piel = (0.12, zh + 0.10); tapa = dict()
        pp.facciones(cuerpo, cab, [(0.048, -0.060, 0.022, 0.030, (-0.007, 0.004, 0)), (0.034, -0.020, 0.013, 0.005, (0, -0.002, -0.0005)), (0.034, -0.028, 0.014, 0.004, (0, 0.002, 0)), (0.050, -0.012, 0.018, 0.012, (0.002, -0.002, 0)), (0.03, 0.022, 0.03, 0.010, (0, -0.003, -0.002)), (0, -0.112, 0.022, 0.016, (0, -0.002, -0.003))])
        gorro, z = pp.kepi(cab, nombre, azul=(0.10, 0.135, 0.235)); gal = [pp._lathe(cab, [(1, 0.0075, h - 0.004, 0), (1, 0.0112, h - 0.003, 0), (1, 0.0112, h + 0.003, 0), (1, 0.0075, h + 0.004, 0)], oro, "galon_k", 0, z) for h in (0.031, 0.003)]
        for o in gal:
            for v in o.data.vertices: t = _s((v.co.z - z - 0.03) / 0.07); v.co.z += 0.018 * t * (v.co.y - cab.c.y) / 0.1; v.co.y -= 0.010 * t
            rigido(o, "Head")
        extra.append(_unir(gorro + gal, "kepi_propio")); pelo = pp.melena(cab, nombre, pc, largo=0.05, canas=0.10, sombrero_z=z, cantidad=420) + pp.bigote_y_barba(cab, nombre, pc, bigote=0.028, canas=0.08)
    elif nombre == "Cura":
        negro = tela(f"{nombre}_ropamed", (0.062, 0.058, 0.062), semilla=17, mugre=0.18, trama=0.4, repite=4); zc = zh + 0.075; bl = tela(f"{nombre}_camisa", (0.84, 0.82, 0.77), semilla=19, mugre=0.05, trama=0.3)
        saco = cascara(cuerpo, nuestro, negro, aire=0.022, manga=0.96, z_abajo=zc, cuello_aire=0.018, talle=0.0); fal = faldon(nuestro, [saco], [cuerpo], negro, zc + 0.004, 0.075, vuelo=0.17, abierto=False, filas=30, n=88, pliegues=1.4)
        pesos_faldon(fal, nuestro, sigue=0.85, pant=0.45); arS = _arbol([saco], True); arF = _arbol([fal]); bo = botones(arS, [(c.x, c.z - 0.045 - 0.032 * k) for k in range(int((c.z - 0.045 - zc - 0.04) / 0.032))], negro, 0.007, 0.0045)
        for o in bo: pesos_cercanos(o, [saco], 4)
        b2 = botones(arF, [(c.x, z / 1000) for z in range(int((zc - 0.05) * 1000), 250, -45)], negro, 0.007, 0.0045)
        for o in b2: _pesos_copia(o, fal, 3)
        cu = cuello_parado(cuerpo, nuestro, negro, alto=0.030, aire=0.016) + cuello_parado(cuerpo, nuestro, bl, alto=0.038, aire=0.0075, abre=0.0, nombre="alzacuello")
        fa = tela(f"{nombre}_faja", (0.05, 0.046, 0.05), semilla=24, mugre=0.05, trama=0.2); cn = pp.Contorno(nuestro, [saco]); ej = B["Spine"].head_local
        def aro(z, e, n=64):
            R = []
            for k in range(n):
                d = Vector((math.cos(2 * math.pi * k / n), math.sin(2 * math.pi * k / n), 0)); o = Vector((ej.x, ej.y, z)); R.append(max([(h[0] - o).length for h in (arS.ray_cast(o + d * 0.5 + Vector((0, 0, w)), -d, 0.5) for w in (-0.008, 0, 0.008)) if h[0]] or [0.13]))
            return [Vector((ej.x + (R[k - 1] + 2 * R[k] + R[(k + 1) % n]) / 4 * math.cos(2 * math.pi * k / n) + e * math.cos(2 * math.pi * k / n), ej.y + (R[k - 1] + 2 * R[k] + R[(k + 1) % n]) / 4 * math.sin(2 * math.pi * k / n) + e * math.sin(2 * math.pi * k / n), z)) for k in range(n)]
        fj = [_pieza("faja", [aro(zc + 0.045 + h, e) for h, e in ((-0.050, -0.004), (-0.048, 0.006), (-0.020, 0.009), (0.02, 0.009), (0.048, 0.006), (0.050, -0.004))], fa, uv=(4, 0.3))]
        G = []
        for i in range(22): t = i / 21; z = zc - 0.005 - 0.42 * t; G.append([Vector((c.x + 0.10 + 0.012 * t + d, (_delante(arF, c.x + 0.10 + d, z) or -0.15) - 0.007, z)) for d in (-0.030, -0.010, 0.012, 0.032)])
        cae = _pieza("faja", G, fa, cerrada=False, grosor=0.002, uv=(0.2, 1)); pesos_cercanos(fj[0], [saco], 4); _pesos_copia(cae, fal, 3)
        ropas = [_unir([saco] + cu[:-1], "saco_ropamed"), fal]; extra = [_unir(bo + b2, "botones"), _unir(fj + [cae], "cinto_propio"), _unir(cu[-1:], "alzacuello")]; piel = (0.36, zh + 0.10); tapa = dict()
        pp.facciones(cuerpo, cab, [(0.050, -0.065, 0.024, 0.03, (0.003, 0, -0.001)), (0.034, -0.019, 0.013, 0.005, (0, -0.0018, -0.0005))]); pelo = pp.melena(cab, nombre, pc, largo=0.050, canas=0.45, cantidad=900)
    else:          # Trabajador
        cam = pp.camisa(cuerpo, nuestro, nombre, (0.66, 0.61, 0.52), manga=0.45, suelta=0.014); cenir(cam, cuerpo, nuestro); pan = pantalon(cuerpo, nuestro, nombre, (0.33, 0.28, 0.225), ruedo=0.095, boca=0.096, mugre=0.55); zc = zh + 0.045; ab = lambda z: 0.030 + 0.045 * _s((z - zc - 0.16) / 0.24)
        lana = tela(f"{nombre}_faja", (0.27, 0.215, 0.165), semilla=23, mugre=0.45, trama=0.7, repite=5); cu = isla_cuello(cam, c.z); cuerpo_cam = cam.copy(); cuerpo_cam.data = cam.data.copy(); bpy.context.collection.objects.link(cuerpo_cam); sin_vertices(cuerpo_cam, cu); cl = cascara(cuerpo, nuestro, lana, "chaleco_propio", brazos=False, z_abajo=zc, aire=0.034, abertura=ab, cuello_aire=0.030, sobre=[cuerpo_cam, pan], sobre_aire=0.008); bpy.data.objects.remove(cuerpo_cam); arS = _arbol([cl]); ne = _metal(f"{nombre}_hueso", (0.42, 0.35, 0.26))
        # el cuello de la camisa va volcado por encima del chaleco: el chaleco se mete por debajo
        solo = cam.copy(); solo.data = cam.data.copy(); bpy.context.collection.objects.link(solo); sin_vertices(solo, set(range(len(cam.data.vertices))) - cu); arC = _arbol([solo]); bpy.data.objects.remove(solo)
        for v in cl.data.vertices:
            h = None
            for dx, dy in ((0, 0), (0.008, 0), (-0.008, 0), (0, 0.008), (0, -0.008)):
                q = arC.ray_cast(Vector((v.co.x + dx, v.co.y + dy, v.co.z - 0.05)), Vector((0, 0, 1)), 0.09)
                if q[0]: h = min(h, q[0].z) if h is not None else q[0].z
            if h is not None and v.co.z > c.z - 0.06 and v.co.z > h - 0.007: v.co.z = max(h - 0.007, v.co.z - 0.05)
        arS = _arbol([cl])
        for i in cu:
            v = cam.data.vertices[i]
            y = _delante(arS, v.co.x, v.co.z)
            if y is not None and v.co.y < c.y - 0.03 and v.co.y > y - 0.005: v.co.y = y - 0.005
        bo = botones(arS, [(c.x + ab(z) + 0.014, z) for z in (zc + 0.04, zc + 0.09, zc + 0.14, zc + 0.19)], ne, 0.0085, 0.004)
        for o in bo: pesos_cercanos(o, [cl], 4)
        pesos_cercanos_todo(cl, cam); cl_tapa = cl.copy(); cl_tapa.data = cl.data.copy(); bpy.context.collection.objects.link(cl_tapa); ropas = [cam, pan]; extra = [_unir([cl] + bo, "chaleco_propio")]; piel = (0.15, zh + 0.10); tapa = dict()
        pp.facciones(cuerpo, cab, [(0.050, -0.055, 0.022, 0.030, (-0.004, 0.002, 0)), (0.012, -0.034, 0.012, 0.012, (0.003, -0.002, 0)), (0.05, -0.085, 0.02, 0.02, (0.003, 0, 0))]); pelo = pp.melena(cab, nombre, pc, largo=0.055, cantidad=950) + pp.bigote_y_barba(cab, nombre, tuple(x * 1.3 for x in pc), bigote=0.018)
    forro = cb.tapar_piel(cuerpo, ropas + tapa.get("tapan", []), nuestro)
    if nombre == "Trabajador": sacar_tapado(cam, cl_tapa, z_min=zc + 0.02); bpy.data.objects.remove(cl_tapa)
    if nombre in ("Senor", "Cura"): bpy.data.objects.remove(forro)          # debajo de la levita asomaría por la abertura
    else:
        sin_vertices(forro, [v.index for v in forro.data.vertices if v.co.z > c.z - 0.035 and math.hypot(v.co.x - c.x, v.co.y - c.y) < 0.10]); ropas.append(forro)
    pp.sin_piernas(cuerpo, *piel); cb.exportar_texturas(mallas, nombre)
    pp.pintar_piel(nombre, cfg["tono"], pc, cfg["raices"], edad=cfg["edad"])
    piezas = mallas + ropas + extra + pelo + cb.calzar(cuerpo, nuestro, nombre, *cfg["calzado"])
    for o in piezas:          # sin materiales repetidos (.001): Unity busca la textura por el nombre exacto
        for r in o.material_slots:
            b = bpy.data.materials.get(r.material.name.split(".")[0]) if r.material else None
            if b and b != r.material: r.material = b
    cb.exportar(nuestro, piezas, nombre)


def pesos_cercanos_todo(o, fuente):
    """Como pesos_cercanos, pero con los pesos de brazo y hombro: el chaleco se mueve igual que la camisa de abajo."""
    o.vertex_groups.clear(); _pesos_copia(o, fuente)


def _mujer(cb, nombre, cfg):
    import ropa_terceros as rt
    arm, mallas = cb.importar("amber"); cb.pose_a(arm, rt.PRENDAS[cfg["ropa"] if isinstance(cfg["ropa"], str) else cfg["ropa"][0][0]].get("dir_manga")); cuerpo = next(o for o in mallas if o.name == "CC_Base_Body")
    for o in mallas: cb.hornear(o, 1.0)
    for o in mallas: cb.reducir(o)
    nuestro, geom = cb.esqueleto(arm, 1.0, "Pinky"); bpy.data.objects.remove(arm)
    for o in mallas: cb.juntar_pesos(o)
    ropas = rt.vestir(cuerpo, cfg["ropa"], nombre, girar_mangas=False)
    for r in ropas:
        for m in r.data.materials:
            if m and not m.name.startswith(nombre + "_"): m.name = f"{nombre}_{m.name}"
    cb.pesos_desde_cuerpo(ropas, cuerpo); cb.pesos_de_falda(nuestro, ropas); cb.bajar_brazos(nuestro, mallas + ropas)
    cb.recentrar_mangas(nuestro, [r for r in ropas if r.name.startswith("manga")] or [r for r in ropas if r.name.startswith("saco")], cuerpo); cb.acomodar_punos(nuestro, ropas); extra = []; zh = nuestro.data.bones["Hips"].head_local.z
    if nombre == "Vendedora":
        cb.meter_blusa(ropas); forro = cb.tapar_piel(cuerpo, ropas, nuestro); saco = next(r for r in ropas if r.name.startswith("saco")); po = next(r for r in ropas if r.name.startswith("pollera")); extra.append(delantal(nuestro, po, saco, nombre)); ropas.append(forro)
        for o in [o for o in mallas if o.name in ("Bun", "Real_Hair")]: mallas.remove(o); bpy.data.objects.remove(o)
        cab = pp.Cabeza(cuerpo); pa = panuelo_cabeza(cab, nombre, (0.45, 0.10, 0.08)); extra.append(pa); ar = _arbol([pa]); cc = cab.c
        for o in [o for o in mallas if o.name.startswith("Hair")]:          # el pelo de adelante queda metido debajo del pañuelo
            for v in o.data.vertices:
                d = v.co - cc; l = d.length; d.normalize(); h = ar.ray_cast(cc + d * 0.30, -d, 0.30)
                if h[0] and l > (h[0] - cc).length - 0.009: v.co = cc + d * ((h[0] - cc).length - 0.009)
                elif not h[0] and d.z > 0.85: v.co = cc + d * min(l, max(q.co.z for q in pa.data.vertices) - cc.z - 0.014)          # la coronilla
                elif not h[0] and v.co.z < cab.ojo.z + 0.02 and v.co.y > cab.ojo.y + 0.03: v.co = cc + d * min(l, 0.05)          # mechones sueltos
    else:
        recoger_pelo(nuestro, mallas); saco = ropas[0]; zcorte = nuestro.data.bones["Spine"].head_local.z + 0.030; cortar_abajo(saco, zcorte - 0.004); extra.append(encaje(cuerpo, nuestro, saco, nombre)); nuevas = mirinaque(nuestro, [saco], nombre, cfg["color"], cfg.get("volados", False)); ropas.append(nuevas[0]); extra.append(nuevas[1])
        rec = _recolorear(saco, nombre, cfg["color"]); forro = cb.tapar_piel(cuerpo, [saco], nuestro); ropas.append(forro); pp.sin_piernas(cuerpo, 0.24, zh + 0.12)
    cb.exportar_texturas([o for o in mallas], nombre); piezas = mallas + ropas + extra + cb.calzar(cuerpo, nuestro, nombre, *cfg["calzado"])
    pp.pintar_piel(nombre, cfg["piel"][0], ojos=False, edad=cfg["piel"][1]); pp.sin_base_de_cejas(nombre)
    sin_cejas_de_tarjeta(nombre); cb.afinar_bajo_falda(nuestro, piezas)
    cb.exportar(nuestro, piezas, nombre)


def sin_cejas_de_tarjeta(nombre):
    """Las cejas de Amber son tarjetas gruesas que se leen como un bloque: se apagan y queda la ceja pintada en la piel."""
    ruta = f"{pp.TEXTURAS}/{nombre}_cc_female_brow_transparency_alfa.png"; im = bpy.data.images.load(ruta, check_existing=False); w, h = im.size; p = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(p); p[3::4] = 0
    im.pixels.foreach_set(p); im.filepath_raw = ruta; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)


def recoger_pelo(nuestro, mallas):
    """Los mechones sueltos de Amber se juntan en un rodete bajo sobre la nuca, como se usaba en 1867."""
    hs = [o for o in mallas if o.name in ("Bun", "Real_Hair")]; H = nuestro.data.bones["Head"].head_local; pelo = next((o for o in hs if o.name == "Real_Hair"), None)
    if pelo is None: print("CIUDAD sin pelo", [o.name for o in mallas]); return
    atras = max(v.co.y for v in pelo.data.vertices if abs(v.co.x - H.x) < 0.04 and abs(v.co.z - H.z - 0.05) < 0.02); P = Vector((H.x, atras + 0.004, H.z + 0.035)); zt = H.z + 0.085
    for v in pelo.data.vertices:
        k = _s((zt - v.co.z) / 0.075)
        if k <= 0: continue
        largo = max(0, P.z - v.co.z); an = v.co.x * 60 + largo * 45; q = P + Vector(((v.co.x - H.x) * 0.30 + 0.020 * math.sin(an), (v.co.y - atras) * 0.10 + 0.014 * math.cos(an), 0.020 * math.sin(largo * 30 + v.co.x * 40)))
        v.co = v.co.lerp(q, k)
    rigido(pelo, "Head"); print("CIUDAD rodete")


def _recolorear(o, nombre, color):
    """La textura del corpiño pasa al color del vestido: conserva costuras y sombras; los botones y el encaje quedan claros."""
    for m in o.data.materials:
        im = next((n.image for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None) if m and m.node_tree else None
        ruta = f"{pp.TEXTURAS}/{m.name}.png"
        import os
        if os.path.exists(ruta): im = bpy.data.images.load(ruta, check_existing=False)
        if im is None: print("CIUDAD sin textura", m.name); continue
        w, h = im.size; p = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(p); p = p.reshape(h, w, 4); l = p[:, :, :3].mean(2); vis = l > 0.02; med = float(np.median(l[vis])); k = np.clip(l / max(med, 1e-3), 0.35, 1.8)[..., None]
        claro = np.clip((l / med - 1.9) / 0.5, 0, 1)[..., None]; p[:, :, :3] = np.clip(np.asarray(color) * k * (1 - claro) + p[:, :, :3] * 1.0 * claro, 0, 1); im.pixels.foreach_set(p.ravel()); im.filepath_raw = ruta; im.file_format = 'PNG'; im.save()
