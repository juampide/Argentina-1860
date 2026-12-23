"""Cuerpos de Character Creator (Reallusion; gratis de CGTrader, ver D:/Unity/Descargas/terceros/ropa/LEEME.md) como base de personajes.
Convierte el personaje al esqueleto del juego (51 huesos, mismos nombres que rig.py) para que use todas las animaciones existentes:
1. importa el FBX y lo para (CC trae la malla acostada respecto del esqueleto);
2. baja los brazos a la pose A del juego y hornea esa pose en la malla, conservando los gestos de la cara (shape keys);
3. arma nuestro esqueleto en las articulaciones de CC y junta los pesos de los 101 huesos de CC en los nuestros;
4. opcional: calza ropa de terceros (ropa_terceros.py) y le pasa los pesos del cuerpo; borra la piel que queda tapada;
5. exporta el FBX a Assets/Modelos/Personajes y las texturas a Assets/Resources/Personajes/<nombre>_<material>.png.
Uso: blender -b --factory-startup --disable-autoexec -P cc_base.py -- <hombre|amber> <NombreEnElJuego> [--ropa medieval_hombre | --arriba <paquete> --abajo <paquete>] [--altura 1.75]"""
import sys, os, math, bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(__file__))

FUENTES = {"hombre": "D:/Unity/Descargas/terceros/cc/hombre/Unity/unity.Fbx", "amber": "D:/Unity/Descargas/terceros/cc/amber/Amber.Fbx"}
MODELOS = "D:/Claude Code/Rol Buenos Aires/Assets/Modelos/Personajes"
TEXTURAS = "D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes"
PREVIAS = "D:/Unity/blender/cc"
# piezas de CC que no van al juego: transparencias que el shader del juego no dibuja bien, ropa interior y objetos de la escena de CC
DESCARTAR = ("Dummy", "EyeOcclusion", "TearLine", "Boxers", "Bra", "Underwear", "Shadow", "Plane")
# ropa moderna que trae cada personaje de CC y se saca (Amber: remera, jeans, campera, botas y flequillo moderno)
QUITAR = {"amber": ("Crop_T_Shirt", "Jeans", "Punk_Leather_Jacket", "Boots", "Bang")}
# caras máximas por pieza en el juego: Amber viene en alta (215.000 caras el cuerpo); sus gestos (shape keys) se pierden al reducir
MAX_CARAS = {"CC_Base_Body": 26000, "Hair_Base": 9000, "Bun": 9000, "Real_Hair": 9000, "CC_Base_Teeth": 3000, "CC_Base_Eye": 4000, "CC_Base_Tongue": 600}
DEDOS_CC = {"Index": "Index", "Mid": "Middle", "Ring": "Ring", "Pinky": "Pinky", "Thumb": "Thumb"}

# pose A del juego (rig.py, cuerpo de 1,684 m): dirección hombro->codo y codo->muñeca del lado +X
DIR_BRAZO = Vector((0.10, 0.0, -0.247)).normalized()
DIR_ANTEBRAZO = Vector((0.09, 0.0, -0.230)).normalized()


def importar(fuente):
    quitar = QUITAR.get(fuente, ())
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    bpy.ops.import_scene.fbx(filepath=FUENTES[fuente], use_image_search=True)
    arm = max((o for o in bpy.data.objects if o.type == 'ARMATURE'), key=lambda o: len(o.data.bones))
    arm.animation_data_clear()
    for pb in arm.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    arm.data.pose_position = 'POSE'
    mallas = []
    # algunos FBX de CC traen el esqueleto acostado (Amber): se para con la columna hacia +Z y los pies mirando a -Y
    B = arm.data.bones
    mw = arm.matrix_world
    arriba = (mw @ B["CC_Base_Head"].head_local) - (mw @ B["CC_Base_Hip"].head_local)
    q = arriba.normalized().rotation_difference(Vector((0, 0, 1)))
    adelante = q @ ((mw @ B["CC_Base_L_ToeBase"].head_local) - (mw @ B["CC_Base_L_Foot"].head_local))
    adelante.z = 0
    ang = math.atan2(adelante.x, -adelante.y) if adelante.length > 1e-6 else 0.0      # 0 si ya mira a -Y
    giro = Matrix.Rotation(ang, 4, 'Z') @ q.to_matrix().to_4x4()
    arm.matrix_world = giro @ mw
    bpy.context.view_layer.update()
    for o in list(bpy.data.objects):
        if o == arm: continue
        if o.type != 'MESH' or any(k in o.name for k in DESCARTAR + quitar) or not any(m.type == 'ARMATURE' and m.object == arm for m in o.modifiers):
            bpy.data.objects.remove(o); continue
        o.animation_data_clear()
        if o.data.shape_keys: o.data.shape_keys.animation_data_clear()
        # CC trae la malla girada -90° en X respecto del esqueleto: se la endereza para que coincida con los huesos
        o.matrix_parent_inverse = Matrix.Identity(4)      # (el giro está guardado en la inversa del padre)
        loc, rot, esc = o.matrix_basis.decompose()
        o.matrix_basis = Matrix.LocRotScale(loc, None, esc)
        # pestañas: tarjetas con transparencia que en el juego salen como manchas negras
        idx = [i for i, m in enumerate(o.data.materials) if m and ("Eyelash" in m.name or "Cornea" in m.name)]   # (la córnea opaca tapaba el ojo)
        if idx:
            bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in idx], context='FACES')
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
            bm.to_mesh(o.data); bm.free()
        mallas.append(o)
    bpy.context.view_layer.update()
    return arm, mallas


def _pb(arm, nombre):
    return arm.pose.bones.get(nombre)


def _girar_hacia(arm, nombre, hijo, destino):
    """Gira el hueso (en espacio de armadura) para que la recta cabeza->cabeza del hijo apunte a 'destino'."""
    pb, ph = _pb(arm, nombre), _pb(arm, hijo)
    v = ph.head - pb.head
    q = v.rotation_difference(destino)
    m = Matrix.Translation(pb.head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-pb.head)
    pb.matrix = m @ pb.matrix
    bpy.context.view_layer.update()


def pose_a(arm, brazo=None, antebrazo=None):
    brazo = Vector(brazo).normalized() if brazo else DIR_BRAZO
    antebrazo = Vector(antebrazo).normalized() if antebrazo else (brazo if brazo != DIR_BRAZO else DIR_ANTEBRAZO)
    for lado in ("L", "R"):
        s = 1 if _pb(arm, f"CC_Base_{lado}_Hand").head.x > 0 else -1
        espejo = lambda d: Vector((s * d.x, d.y, d.z))
        _girar_hacia(arm, f"CC_Base_{lado}_Upperarm", f"CC_Base_{lado}_Forearm", espejo(brazo))
        _girar_hacia(arm, f"CC_Base_{lado}_Forearm", f"CC_Base_{lado}_Hand", espejo(antebrazo))
        # la mano sigue al antebrazo, recta
        _girar_hacia(arm, f"CC_Base_{lado}_Hand", f"CC_Base_{lado}_Mid1", espejo(antebrazo))


def recentrar_mangas(nuestro, mangas, cuerpo, paso=0.03, margen=0.010):
    """Centra cada tramo de la manga sobre el eje de su hueso (las mangas de Marvelous no son simétricas y quedaban corridas
    unos centímetros del brazo); cerca del hombro no se mueve, para no separarla del torso. Después empuja afuera de la piel."""
    B = nuestro.data.bones
    for o in mangas:
        nm = {g.index: g.name for g in o.vertex_groups}
        tramos = {}
        for v in o.data.vertices:
            if not v.groups: continue
            h = nm[max(v.groups, key=lambda e: e.weight).group]
            if not h.startswith(("UpperArm", "LowerArm")): continue
            a, b = B[h].head_local, B[h].tail_local
            ab = b - a; L = ab.length; d = ab / L
            t = (v.co - a).dot(d)
            r = (v.co - a) - d * t
            tramos.setdefault((h, int(t // paso)), []).append((v, r, t))
        medias = {k: sum((r for v, r, t in vs), Vector()) / len(vs) for k, vs in tramos.items()}
        for (h, i), vs in tramos.items():
            prom = [medias[k] for k in ((h, i - 1), (h, i), (h, i + 1)) if k in medias]
            corr = -sum(prom, Vector()) / len(prom)
            for v, r, t in vs:
                f = 1.0
                if h.startswith("UpperArm"):
                    f = min(1.0, max(0.0, t / 0.10)); f = f * f * (3 - 2 * f)
                v.co += corr * f
        o.data.update()
    bm = bmesh.new(); bm.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    arbol = BVHTree.FromBMesh(bm); bm.free()
    for o in mangas:
        for v in o.data.vertices:
            loc, n, i, dist = arbol.find_nearest(v.co)
            if loc is None: continue
            h = (v.co - loc).dot(n)
            if h < margen: v.co = loc + n * margen
        o.data.update()


def bajar_brazos(nuestro, piezas):
    """Con la ropa ya puesta y pesada, baja los brazos (cuerpo y ropa juntos) a la pose A del juego y la deja como reposo."""
    for o in piezas:
        o.parent = None
        md = o.modifiers.new("Armature", 'ARMATURE'); md.object = nuestro
    nuestro.data.pose_position = 'POSE'
    for s, lado in ((1, "R"), (-1, "L")):
        espejo = lambda d: Vector((s * d.x, d.y, d.z))
        _girar_hacia(nuestro, f"UpperArm_{lado}", f"LowerArm_{lado}", espejo(DIR_BRAZO))
        _girar_hacia(nuestro, f"LowerArm_{lado}", f"Hand_{lado}", espejo(DIR_ANTEBRAZO))
        _girar_hacia(nuestro, f"Hand_{lado}", f"Middle_1_{lado}", espejo(DIR_ANTEBRAZO))
    for o in piezas: hornear(o, 1.0)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = nuestro; nuestro.select_set(True)
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT'); nuestro.select_set(False)


def hornear(o, escala):
    """Hornea la pose en la malla (con sus shape keys) y deja la malla en metros, en el mundo, sin rotación."""
    me = o.data
    keys = me.shape_keys.key_blocks if me.shape_keys else []
    M = Matrix.Scale(escala, 4) @ o.matrix_world
    dg = bpy.context.evaluated_depsgraph_get()

    def evaluar():
        dg.update()
        ev = o.evaluated_get(dg); m2 = ev.to_mesh()
        cs = [M @ v.co for v in m2.vertices]; ev.to_mesh_clear()
        return cs

    for k in keys: k.value = 0.0
    base = evaluar()
    formas = {}
    for k in list(keys)[1:]:
        k.value = 1.0
        formas[k.name] = evaluar()
        k.value = 0.0
    for m in list(o.modifiers):
        if m.type == 'ARMATURE': o.modifiers.remove(m)
    o.parent = None; o.matrix_world = Matrix.Identity(4)
    for i, v in enumerate(me.vertices): v.co = base[i]
    if keys:
        for i, d in enumerate(keys[0].data): d.co = base[i]
        for k in list(keys)[1:]:
            cs = formas[k.name]
            for i, d in enumerate(k.data): d.co = cs[i]
    me.update()


# gestos de la cara que usa el juego (CaraBlender.cs los combina); los nombres son los de Amber (CC4)
FORMAS_CARA = ["Jaw_Open", "V_Open", "V_Tight_O", "V_Wide", "V_Lip_Open", "V_Explosive"] + [f"{n}_{l}" for l in "LR" for n in (
    "Eye_Blink", "Eye_Squint", "Eye_Wide", "Brow_Raise_Inner", "Brow_Raise_Outer", "Brow_Drop", "Brow_Compress", "Mouth_Smile", "Mouth_Frown", "Mouth_Press", "Cheek_Raise", "Cheek_Suck", "Cheek_Puff", "Nose_Sneer")]


def _guardar_formas(o):
    """Superficie original y corrimientos de cada gesto, para volver a ponerlos en la malla liviana."""
    ks = o.data.shape_keys
    if not ks: return None
    base = [v.co.copy() for v in o.data.vertices]
    tris = [tuple(t.vertices) for t in (o.data.calc_loop_triangles() or o.data.loop_triangles)]
    formas = {k.name: [d.co - base[i] for i, d in enumerate(k.data)] for k in ks.key_blocks if k.name in FORMAS_CARA}
    print("CC gestos", len(formas), "faltan", [f for f in FORMAS_CARA if f not in formas])
    return base, tris, formas


def _pasar_formas(o, base, tris, formas):
    """Cada punto de la malla liviana toma el gesto del lugar de la superficie original donde quedó apoyado.
    El triángulo se elige con la normal parecida, para que el labio de arriba no copie al de abajo."""
    from mathutils.interpolate import poly_3d_calc
    bvh = BVHTree.FromPolygons(base, tris); pegados = []
    for v in o.data.vertices:
        cands = bvh.find_nearest_range(v.co, 0.004) or [bvh.find_nearest(v.co)]
        lugar, _, i, _ = min(cands, key=lambda c: c[3] + 0.002 * (1.0 - c[1].dot(v.normal)))
        pegados.append((tris[i], poly_3d_calc([base[k] for k in tris[i]], lugar)))
    puntos = [v.co.copy() for v in o.data.vertices]
    o.shape_key_add(name="Basis", from_mix=False)
    for nombre, d in formas.items():
        sk = o.shape_key_add(name=nombre, from_mix=False)
        for k, (t, w) in enumerate(pegados): sk.data[k].co = puntos[k] + d[t[0]] * w[0] + d[t[1]] * w[1] + d[t[2]] * w[2]
        sk.value = 0.0


def reducir(o):
    """Baja las caras de las piezas pesadas (sin shape keys: el modificador no las admite)."""
    tope = MAX_CARAS.get(o.name)
    n = len(o.data.polygons)
    if not tope or n <= tope: return
    formas = _guardar_formas(o) if o.name == "CC_Base_Body" else None
    if o.data.shape_keys:
        o.shape_key_clear()
    md = o.modifiers.new("reducir", 'DECIMATE'); md.ratio = tope / n; md.use_collapse_triangulate = True
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
        bpy.ops.object.modifier_apply(modifier=md.name)
    if formas: _pasar_formas(o, *formas)
    print("CC reducido", o.name, n, "->", len(o.data.polygons))


def nuestro_hueso(g):
    """Nombre del hueso del juego para un grupo de CC; lado R = +X (lado L de CC)."""
    n = g.replace("CC_Base_", "")
    suf = None
    if n.startswith("L_"): suf, n = "R", n[2:]
    elif n.startswith("R_"): suf, n = "L", n[2:]
    if suf is None:
        if n in ("Hip", "Pelvis", "Waist"): return "Hips"
        if n == "Spine01": return "Spine"
        if n == "Spine02": return "Chest"
        if n.startswith("NeckTwist"): return "Neck"
        return "Head"            # cabeza, mandíbula, dientes, lengua, cara
    if n in ("Eye",) or n.startswith(("Eye", "Ear", "Brow", "Cheek", "Mouth", "Lip", "Jaw")):
        return "Head"            # ojos y cara de cada lado van con la cabeza (antes caían en Chest y se hundían al animar)
    for cc, nuestro in DEDOS_CC.items():
        if n.startswith(cc) and n[len(cc):len(cc) + 1].isdigit():
            return f"{nuestro}_{n[len(cc)]}_{suf}"
    if "Toe" in n: return f"Toes_{suf}"
    if n.startswith("Thigh") or n.startswith("ThighTwist"): return f"UpperLeg_{suf}"
    if n.startswith("Calf") or n.startswith("KneeShare"): return f"LowerLeg_{suf}"
    if n == "Foot": return f"Foot_{suf}"
    if n.startswith("Clavicle"): return f"Shoulder_{suf}"
    if n.startswith("Upperarm") or n.startswith("ElbowShare"): return f"UpperArm_{suf}"
    if n.startswith("Forearm"): return f"LowerArm_{suf}"
    if n == "Hand": return f"Hand_{suf}"
    if n in ("Breast", "RibsTwist"): return "Chest"
    return "Chest"


def juntar_pesos(o):
    viejos = list(o.vertex_groups)
    acum = {}
    idx = {g.index: nuestro_hueso(g.name) for g in viejos}
    for v in o.data.vertices:
        for ge in v.groups:
            if ge.weight <= 0: continue
            d = acum.setdefault(idx[ge.group], {})
            d[v.index] = d.get(v.index, 0.0) + ge.weight
    for g in viejos: o.vertex_groups.remove(g)
    for n, d in acum.items():
        gn = o.vertex_groups.new(name=n)
        for i, w in d.items(): gn.add([i], min(1.0, w), 'REPLACE')


def esqueleto(arm, escala, nombre):
    """Nuestro esqueleto (nombres de rig.py) en las articulaciones de CC ya en pose A. Devuelve (armadura, {hueso: (cabeza, cola)})."""
    A = Matrix.Scale(escala, 4) @ arm.matrix_world
    P = lambda n: A @ _pb(arm, f"CC_Base_{n}").head
    T = lambda n: A @ _pb(arm, f"CC_Base_{n}").tail
    h = {}
    # columna vertical como en rig.py (las animaciones del juego guardan giros relativos a esos huesos rectos)
    eje = P("Hip")
    V = lambda z, dy=0.0: Vector((eje.x, eje.y + dy, z))
    zs = [P(n).z for n in ("Hip", "Spine01", "Spine02", "NeckTwist01", "Head")]
    h["Hips"] = (None, V(zs[0]), V(zs[1]))
    h["Spine"] = ("Hips", V(zs[1]), V(zs[2]))
    h["Chest"] = ("Spine", V(zs[2]), V(zs[3], 0.005))
    h["Neck"] = ("Chest", V(zs[3], 0.005), V(zs[4], 0.01))
    h["Head"] = ("Neck", V(zs[4], 0.01), V(zs[4] + 0.20, 0.01))
    for cc in ("L", "R"):
        s = "R" if P(f"{cc}_Hand").x > 0 else "L"
        h[f"UpperLeg_{s}"] = ("Hips", P(f"{cc}_Thigh"), P(f"{cc}_Calf"))
        h[f"LowerLeg_{s}"] = (f"UpperLeg_{s}", P(f"{cc}_Calf"), P(f"{cc}_Foot"))
        h[f"Foot_{s}"] = (f"LowerLeg_{s}", P(f"{cc}_Foot"), P(f"{cc}_ToeBase"))
        h[f"Toes_{s}"] = (f"Foot_{s}", P(f"{cc}_ToeBase"), T(f"{cc}_ToeBase"))
        h[f"Shoulder_{s}"] = ("Chest", P(f"{cc}_Clavicle"), P(f"{cc}_Upperarm"))
        h[f"UpperArm_{s}"] = (f"Shoulder_{s}", P(f"{cc}_Upperarm"), P(f"{cc}_Forearm"))
        h[f"LowerArm_{s}"] = (f"UpperArm_{s}", P(f"{cc}_Forearm"), P(f"{cc}_Hand"))
        h[f"Hand_{s}"] = (f"LowerArm_{s}", P(f"{cc}_Hand"), P(f"{cc}_Mid1"))
        for ccd, nd in DEDOS_CC.items():
            padre = f"Hand_{s}"
            for k in (1, 2, 3):
                cab = P(f"{cc}_{ccd}{k}")
                cola = P(f"{cc}_{ccd}{k + 1}") if k < 3 else T(f"{cc}_{ccd}3")
                if (cola - cab).length < 1e-4: cola = cab + (cab - P(f"{cc}_{ccd}{k - 1}" if k > 1 else f"{cc}_Hand")).normalized() * 0.015
                h[f"{nd}_{k}_{s}"] = (padre, cab, cola)
                padre = f"{nd}_{k}_{s}"
    datos = bpy.data.armatures.new(nombre); ob = bpy.data.objects.new(nombre, datos)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for n, (padre, cab, cola) in h.items():
        b = datos.edit_bones.new(n); b.head = cab; b.tail = cola if (cola - cab).length > 1e-4 else cab + Vector((0, 0, 0.02))
    for n, (padre, cab, cola) in h.items():
        if padre: datos.edit_bones[n].parent = datos.edit_bones[padre]
    bpy.ops.object.mode_set(mode='OBJECT'); ob.select_set(False)
    return ob, {n: (c, t) for n, (p, c, t) in h.items()}


def pesos_desde_cuerpo(ropas, cuerpo, radio=0.035):
    """La ropa copia los pesos de la piel cercana y después se promedian entre la tela que está a menos de 'radio' (de todas las
    prendas juntas): así las capas superpuestas (blusa y chaleco, camisa y cinto) se doblan igual y no se cruzan al animar."""
    kd = KDTree(len(cuerpo.data.vertices))
    for i, v in enumerate(cuerpo.data.vertices): kd.insert(v.co, i)
    kd.balance()
    nombres = {g.index: g.name for g in cuerpo.vertex_groups}
    todos = [(r, v) for r in ropas for v in r.data.vertices]
    crudos = []
    for r, v in todos:
        tot = {}
        for co, i, d in kd.find_n(v.co, 6):
            w0 = 1.0 / max(d, 1e-3) ** 2
            for ge in cuerpo.data.vertices[i].groups:
                tot[nombres[ge.group]] = tot.get(nombres[ge.group], 0.0) + ge.weight * w0
        sm = sum(tot.values()) or 1.0
        crudos.append({n: w / sm for n, w in tot.items()})
    kr = KDTree(len(todos))
    for k, (r, v) in enumerate(todos): kr.insert(v.co, k)
    kr.balance()
    for k, (r, v) in enumerate(todos):
        tot = {}
        vecinos = kr.find_range(v.co, radio) or [(v.co, k, 0.0)]
        for co, k2, d in vecinos:
            w0 = 1.0 - d / radio * 0.7
            for n, w in crudos[k2].items(): tot[n] = tot.get(n, 0.0) + w * w0
        mejores = sorted(tot.items(), key=lambda kv: -kv[1])[:4]
        sm = sum(w for n, w in mejores) or 1.0
        for n, w in mejores:
            if w / sm < 0.02: continue
            g = r.vertex_groups.get(n) or r.vertex_groups.new(name=n)
            g.add([v.index], w / sm, 'REPLACE')
    for r in ropas: sin_dedos(r)


def _es_dedo(h):
    return h.split("_")[0] in DEDOS_CC.values()


def sin_dedos(o):
    """La ropa no sigue a los dedos: lo que el puño copió de ellos pasa a la mano (si no, una solapa del puño se mueve con el pulgar)."""
    dedos = {g.index: g.name[-1] for g in o.vertex_groups if _es_dedo(g.name)}
    if not dedos: return
    for lado in set(dedos.values()):
        mano = o.vertex_groups.get("Hand_" + lado) or o.vertex_groups.new(name="Hand_" + lado)
        for v in o.data.vertices:
            w = sum(g.weight for g in v.groups if dedos.get(g.group) == lado)
            if w > 0: mano.add([v.index], w, 'ADD')
    for n in [g.name for g in o.vertex_groups if _es_dedo(g.name)]: o.vertex_groups.remove(o.vertex_groups[n])


SECTORES = 12          # las aberturas (puños, cuello) se miden por gajos alrededor del hueso: así una solapa suelta no engaña


def _gajo(r, u, w):
    return int((math.atan2(r.dot(w), r.dot(u)) + math.pi) / (2 * math.pi) * SECTORES) % SECTORES


def _ejes(d):
    u = d.cross(Vector((0, 1, 0)))
    if u.length < 0.1: u = d.cross(Vector((1, 0, 0)))
    u.normalize()
    return u, d.cross(u)


def aberturas(nuestro, ropas):
    """Hasta dónde llega la tela a lo largo de cada antebrazo y del cuello: {hueso: (origen, dirección, u, w, [largo por gajo])}.
    Un hueso no aparece si la prenda no lo rodea entero (manga corta, escote abierto)."""
    B = nuestro.data.bones
    sal = {}
    for h, radio, desde in (("LowerArm_R", 0.075, 0.5), ("LowerArm_L", 0.075, 0.5), ("Neck", 0.095, -0.5)):
        a, b = B[h].head_local, B[h].tail_local
        L = (b - a).length; d = (b - a) / L
        u, w = _ejes(d)
        tope = [None] * SECTORES
        for o in ropas:
            for v in o.data.vertices:
                t = (v.co - a).dot(d); r = (v.co - a) - d * t
                if r.length > radio or not (desde * L < t < 1.4 * L): continue
                g = _gajo(r, u, w)
                if tope[g] is None or t > tope[g]: tope[g] = t
        if all(t is not None for t in tope): sal[h] = (a.copy(), d, u, w, tope)
    print("CC aberturas", {h: (round(min(x[4]), 3), round(max(x[4]), 3)) for h, x in sal.items()})
    return sal


def acomodar_punos(nuestro, ropas, maximo=1.3):
    """Aplasta contra la muñeca las solapas del puño que quedaron paradas (la tela a más de 'maximo' veces el radio normal de ese tramo)."""
    B = nuestro.data.bones
    n = 0
    for h in ("LowerArm_R", "LowerArm_L"):
        a, b = B[h].head_local, B[h].tail_local
        L = (b - a).length; d = (b - a) / L
        for o in ropas:
            nm = {g.index: g.name for g in o.vertex_groups}
            vs = []
            for v in o.data.vertices:
                if sum(g.weight for g in v.groups if nm[g.group] in (h, "Hand" + h[-2:])) < 0.5: continue
                t = (v.co - a).dot(d)
                if t > 0.7 * L: vs.append((v, t, (v.co - a) - d * t))
            if len(vs) < 20: continue
            rs = sorted(r.length for v, t, r in vs); tope = rs[len(rs) // 2] * maximo
            for v, t, r in vs:
                if r.length > tope: v.co -= r * (1 - (tope + (r.length - tope) * 0.05) / r.length); n += 1
            o.data.update()
    print("CC puños acomodados", n)


def meter_blusa(ropas, hondo=0.035, adentro=0.010):
    """Mete el ruedo de la blusa por dentro de la cintura de la pollera: si no, asoman puntas de tela sobre la pretina."""
    blusa = next((o for o in ropas if o.name.startswith("saco")), None)
    pollera = next((o for o in ropas if o.name.startswith("pollera")), None)
    if blusa is None or pollera is None: return
    alto = max(v.co.z for v in pollera.data.vertices)
    aro = [v.co.copy() for v in pollera.data.vertices if v.co.z > alto - 0.045]
    c = sum(aro, Vector()) / len(aro)
    ang = lambda p: math.atan2(p.y - c.y, p.x - c.x)
    def pretina(p):
        """Radio más chico de la pretina en la dirección de p, y su altura máxima ahí."""
        cerca = [q for q in aro if abs((ang(q) - ang(p) + math.pi) % (2 * math.pi) - math.pi) < 0.12] or aro
        return min(math.hypot(q.x - c.x, q.y - c.y) for q in cerca), max(q.z for q in cerca)
    brazos = {g.index for g in blusa.vertex_groups if g.name.startswith(("UpperArm", "LowerArm", "Hand"))}
    bm = bmesh.new(); bm.from_mesh(blusa.data); capa = bm.verts.layers.deform.active
    borde = {v for e in bm.edges if e.is_boundary for v in e.verts}
    n = 0
    for v in bm.verts:
        if sum(w for g, w in v[capa].items() if g in brazos) > 0.4: continue          # las mangas no
        if v.co.z > alto + 0.012 or math.hypot(v.co.x - c.x, v.co.y - c.y) > 0.21: continue
        r_p, z_p = pretina(v.co)
        if v in borde and v.co.z < z_p + 0.012: v.co.z = z_p - hondo
        elif v.co.z > z_p - 0.002: continue
        r = math.hypot(v.co.x - c.x, v.co.y - c.y); k = min(1.0, (r_p - adentro) / max(r, 1e-4))
        v.co.x = c.x + (v.co.x - c.x) * k; v.co.y = c.y + (v.co.y - c.y) * k; n += 1
    bm.to_mesh(blusa.data); bm.free(); blusa.data.update()
    print("CC blusa metida en la pollera", n)


def tapar_piel(cuerpo, ropas, nuestro, alcance=0.05, bajo_borde=0.035, bajo_pollera=0.30):
    """Borra toda la piel que queda debajo de la ropa, para que no la atraviese al moverse:
    1. la que tiene tela enfrente (rayo hacia afuera);
    2. la de brazos hasta 'bajo_borde' antes del puño, aunque ya hubiera atravesado la manga (el rayo no la detecta);
    3. caderas y muslos debajo de una pollera larga, hasta 'bajo_pollera' por encima del ruedo;
    4. los pedacitos sueltos que quedan sin unir a cabeza, manos o pies (axilas, codos, cintura).
    Al borde del puño y del cuello la piel sigue unos centímetros hacia adentro, apenas afinada, para que no se vea el corte."""
    bm = bmesh.new()
    for r in ropas: bm.from_mesh(r.data)
    arbol = BVHTree.FromBMesh(bm); bm.free()
    bc = bmesh.new(); bc.from_mesh(cuerpo.data)
    bmesh.ops.recalc_face_normals(bc, faces=bc.faces[:])
    nombres = {g.index: g.name for g in cuerpo.vertex_groups}
    capa = bc.verts.layers.deform.active
    def hueso(f):
        tot = {}
        for v in f.verts:
            for gi, w in v[capa].items(): tot[nombres[gi]] = tot.get(nombres[gi], 0) + w
        return max(tot, key=tot.get) if tot else ""
    huesos = {f: hueso(f) for f in bc.faces}
    bocas = aberturas(nuestro, ropas)
    pollera = next((r for r in ropas if not r.name.startswith("manga") and es_falda(r)), None)
    ruedo = min(v.co.z for v in pollera.data.vertices) + bajo_pollera if pollera else None

    def hondura(p, boca):
        """Cuánto falta (metros) para salir por la abertura; negativo si ya está afuera."""
        a, d, u, w, tope = boca
        t = (p - a).dot(d); r = (p - a) - d * t
        return tope[_gajo(r, u, w)] - t, r

    def boca_de(h, p):
        if h.startswith(("LowerArm", "Hand", "UpperArm")): return bocas.get("LowerArm" + h[-2:])
        if h in ("Neck", "Head", "Chest", "Shoulder_R", "Shoulder_L") and "Neck" in bocas:
            return bocas["Neck"] if hondura(p, bocas["Neck"])[1].length < 0.085 else None
        return None

    pantalon = next((r for r in ropas if r.name.startswith("pollera") and not es_falda(r)), None)
    if pantalon:          # el ruedo es desparejo: se toma la altura a la que ya hay tela en casi toda la vuelta
        zs = sorted(v.co.z for v in pantalon.data.vertices); botamanga = zs[len(zs) // 4] + 0.06; cintura = zs[-1] - 0.02
    tapadas, bajo_falda = [], set()
    for f in bc.faces:
        c = f.calc_center_median(); n = f.normal; h = huesos[f]
        if ruedo is not None and h.startswith(("Hips", "UpperLeg", "LowerLeg")) and c.z > ruedo:
            tapadas.append(f)
            if not h.startswith("Hips"): bajo_falda.add(f)
            continue
        if pantalon and h.startswith(("Hips", "UpperLeg")) and botamanga < c.z < cintura: tapadas.append(f); continue
        boca = boca_de(h, c)
        if boca is not None:
            falta = hondura(c, boca)[0]
            if falta <= bajo_borde: continue                              # afuera, o justo detrás del borde: se queda
            if not h.startswith("Head"): tapadas.append(f); continue
        hit = arbol.ray_cast(c + n * 0.001, n, alcance)
        if hit[0] is None: continue
        # en brazos, torso y muslos alcanza con que la tela esté enfrente (las mangas ajustadas no llegan a tapar los rayos en diagonal)
        if h.startswith(("UpperArm", "LowerArm", "Shoulder", "UpperLeg")) or h in ("Chest", "Spine", "Hips"): tapadas.append(f); continue
        # también hacia atrás en diagonal: que esté de verdad rodeada (evita borrar la piel de un hueco del cuello)
        lado = n.cross(Vector((0, 0, 1)))
        if lado.length < 0.1: lado = n.cross(Vector((1, 0, 0)))
        lado.normalize()
        h2 = arbol.ray_cast(c + n * 0.001, (n + lado * 0.6).normalized(), alcance)
        h3 = arbol.ray_cast(c + n * 0.001, (n - lado * 0.6).normalized(), alcance)
        if h2[0] is not None and h3[0] is not None: tapadas.append(f)
    tapadas = set(tapadas)
    # islas: lo que no quedó unido a cabeza, manos o pies
    vistos, sueltas = set(tapadas), []
    firme = lambda h: h.startswith(("Head", "Hand", "Foot", "Toes")) or _es_dedo(h)
    for f in bc.faces:
        if f in vistos: continue
        isla, pila = [], [f]; vistos.add(f)
        while pila:
            g = pila.pop(); isla.append(g)
            for v in g.verts:
                for g2 in v.link_faces:
                    if g2 not in vistos: vistos.add(g2); pila.append(g2)
        if not any(firme(huesos[g]) for g in isla): sueltas += isla
    bc.normal_update()
    forro = forrar(cuerpo, bc, [f for f in list(tapadas) + sueltas if f not in bajo_falda], ropas)
    # la piel que sigue por dentro del puño y del cuello se afina de a poco (hasta 20 %)
    gestos = cuerpo.data.shape_keys.key_blocks if cuerpo.data.shape_keys else []
    if not gestos or "Jaw_Open" in gestos:          # (el cuerpo del hombre ya viene afinado)
        capas = [bc.verts.layers.shape[k.name] for k in gestos if k.name in bc.verts.layers.shape]
        principal = {}
        for v in bc.verts:
            w = v[capa].items()
            if w: principal[v] = nombres[max(w, key=lambda e: e[1])[0]]
        for v, h in principal.items():
            boca = boca_de(h, v.co)
            if boca is None: continue
            falta, r = hondura(v.co, boca)
            if falta > 0:
                d = r * 0.20 * min(1.0, falta / 0.02); v.co -= d
                for c in capas: v[c] = v[c] - d
    bmesh.ops.delete(bc, geom=list(tapadas) + sueltas, context='FACES')
    bmesh.ops.delete(bc, geom=[v for v in bc.verts if not v.link_faces], context='VERTS')
    bc.to_mesh(cuerpo.data); bc.free()
    print("CC piel tapada", len(tapadas), "caras borradas y", len(sueltas), "de pedacitos sueltos")
    return forro


def _suave(x):
    x = min(1.0, max(0.0, x)); return x * x * (3 - 2 * x)


def es_falda(o):
    """Si la prenda es una pollera o un vestido (cerca del ruedo hay tela también en el medio) y no un pantalón."""
    z0 = min(v.co.z for v in o.data.vertices)
    banda = [v.co.x for v in o.data.vertices if v.co.z < z0 + 0.18]
    return z0 < 0.6 and sum(abs(x) < 0.03 for x in banda) > 0.04 * len(banda)


def _componentes(vecinos, elegidos):
    vistos, sal = set(), []
    for i in elegidos:
        if i in vistos: continue
        comp, pila = [], [i]; vistos.add(i)
        while pila:
            j = pila.pop(); comp.append(j)
            for k in vecinos[j]:
                if k in elegidos and k not in vistos: vistos.add(k); pila.append(k)
        sal.append(comp)
    return sal


def uv_tipico(o, indice=0):
    """Punto de la textura con el color más común de la prenda (para los forros, que van de un solo color)."""
    import numpy as np
    me = o.data; uv = me.uv_layers.active.data
    caras = [p for p in me.polygons if p.material_index == indice]
    if not caras: return Vector((0.5, 0.5))
    caras = caras[::max(1, len(caras) // 500)]
    us = [sum((uv[l].uv for l in p.loop_indices), Vector((0.0, 0.0))) / len(p.loop_indices) for p in caras]
    img = next((n.image for n in me.materials[indice].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None)
    if img is None: return us[0]
    w, h = img.size; px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(h, w, 4)
    col = np.array([px[int(u.y % 1 * h) % h, int(u.x % 1 * w) % w, :3] for u in us])
    return us[int(np.abs(col - np.median(col, axis=0)).sum(axis=1).argmin())]


def meter_chaleco(ropas, hasta=0.03):
    """Chaleco con pantalón: los faldones se cortan debajo de la cintura (si no, asoman retazos a través del pantalón) y el borde va adentro."""
    saco = next(o for o in ropas if o.name.startswith("saco")); abajo = next(o for o in ropas if o.name.startswith("pollera"))
    corte = max(v.co.z for v in abajo.data.vertices) - hasta
    bm = bmesh.new(); bm.from_mesh(saco.data)
    fuera = [f for f in bm.faces if f.calc_center_median().z < corte]
    bmesh.ops.delete(bm, geom=fuera, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(saco.data); bm.free(); print("CC faldones cortados", len(fuera))
    meter_blusa(ropas)


def enagua(nuestro, ropas, adentro=0.010):
    """Tela lisa por dentro de una pollera hecha con paños sin coser (medieval_mujer): tapa las ranuras de las costuras."""
    sal = []
    eje = nuestro.data.bones["Hips"].head_local; GA, GZ = 56, 0.03
    for o in ropas:
        if not o.name.startswith("pollera") or not es_falda(o): continue
        me = o.data
        z0 = min(v.co.z for v in me.vertices) + 0.02; z1 = eje.z - 0.02; nz = int((z1 - z0) / GZ)
        celdas = {}
        for p in me.polygons:
            c = p.center; j = round((c.z - z0) / GZ)
            a = int((math.atan2(c.y - eje.y, c.x - eje.x) + math.pi) / (2 * math.pi) * GA) % GA
            celdas.setdefault((a, j), []).append(math.hypot(c.x - eje.x, c.y - eje.y))
        def radio(a, j):
            for n in range(1, 9):          # la tela más metida de la zona; si no hay, se busca más lejos
                q = [x for da in range(-n, n + 1) for dj in range(-1, 2) for x in celdas.get(((a + da) % GA, j + dj), ())]
                if len(q) > 5: return sorted(q)[len(q) // 5]
            return 0.15
        R = {(a, j): radio(a, j) for a in range(GA) for j in range(nz + 1)}
        u = uv_tipico(o)
        bm = bmesh.new(); lu = bm.loops.layers.uv.new("UVMap"); V = {}
        for j in range(nz + 1):
            for a in range(GA):
                r_ = (R[(a - 1) % GA, j] + 2 * R[a, j] + R[(a + 1) % GA, j]) / 4 - adentro; an = (a + 0.5) / GA * 2 * math.pi - math.pi
                V[a, j] = bm.verts.new((eje.x + r_ * math.cos(an), eje.y + r_ * math.sin(an), z0 + j * GZ))
        for j in range(nz):
            for a in range(GA):
                f = bm.faces.new((V[a, j], V[(a + 1) % GA, j], V[(a + 1) % GA, j + 1], V[a, j + 1])); f.smooth = True
                for l in f.loops: l[lu].uv = u
        m2 = bpy.data.meshes.new("forro_ropaabajo"); bm.to_mesh(m2); bm.free(); m2.materials.append(me.materials[0])
        n = bpy.data.objects.new("forro_ropaabajo", m2); bpy.context.collection.objects.link(n); sal.append(n)
        print("CC enagua", len(m2.polygons), "caras")
    return sal


def pesos_de_falda(nuestro, ropas, sigue=1.0):
    """Una pollera no copia la pierna más cercana (se parte al medio y hace picos al caminar): el peso depende solo del lugar.
    Arriba sigue a la cadera y hacia el ruedo acompaña a los muslos, pasando de a poco de una pierna a la otra. Como todas las capas
    usan la misma cuenta, la de abajo no atraviesa a la de arriba. Atrás, el ruedo sigue también a la pantorrilla."""
    B = nuestro.data.bones
    zc = B["Hips"].head_local.z + 0.05; zr = B["LowerLeg_R"].head_local.z; eje = B["Hips"].head_local
    for o in ropas:
        if o.name.startswith("manga") or not es_falda(o): continue
        nm = {g.index: g.name for g in o.vertex_groups}
        vecinos = [[] for _ in o.data.vertices]
        for e in o.data.edges:
            a, b = e.vertices; vecinos[a].append(b); vecinos[b].append(a)
        brazo = lambda v: sum(g.weight for g in v.groups if nm[g.group].startswith(("UpperArm", "LowerArm", "Hand")))
        vs = o.data.vertices; n = 0
        for comp in _componentes(vecinos, {v.index for v in vs if v.co.z < zc}):
            if sum(brazo(vs[i]) for i in comp) > 0.6 * len(comp): continue          # la punta de una manga, no la pollera
            for i in comp:
                v = vs[i]; p = v.co - eje
                baja = (zc - v.co.z) / (zc - zr)
                pierna = sigue * _suave(baja); medio = 0.10 + 0.03 * min(1.5, max(0.0, baja))
                der = _suave((p.x + medio) / (2 * medio))
                pant = _suave(p.y / 0.12 + 0.3) * _suave((zr + 0.05 - v.co.z) / 0.25)
                w = {"Hips": 1 - pierna}
                for lado, k in (("R", der), ("L", 1 - der)):
                    w["UpperLeg_" + lado] = pierna * k * (1 - pant); w["LowerLeg_" + lado] = pierna * k * pant
                mezcla = _suave((zc - v.co.z) / 0.06)
                viejo = {nm[g.group]: g.weight for g in v.groups}
                for h in set(viejo) | set(w):
                    x = viejo.get(h, 0.0) * (1 - mezcla) + w.get(h, 0.0) * mezcla
                    g = o.vertex_groups.get(h)
                    if g is None:
                        g = o.vertex_groups.new(name=h); nm[g.index] = h
                    if x > 0.005: g.add([i], x, 'REPLACE')
                    elif h in viejo: g.remove([i])
                # aire atrás: al dar el paso la pantorrilla empuja el ruedo desde adentro
                v.co.y += 0.045 * _suave(p.y / 0.08) * _suave((zr + 0.12 - v.co.z) / 0.30)
                n += 1
        print("CC pollera", o.name, n, "vértices con peso de pollera")


def encimar(nuestro, ropas, aire=0.008):
    """La prenda de arriba que cuelga por fuera (camisa, chaleco) queda siempre por encima de la pollera o el pantalón."""
    abajo = next((o for o in ropas if o.name.startswith("pollera")), None)
    if abajo is None: return
    eje = nuestro.data.bones["Hips"].head_local; GA, GZ = 48, 0.015
    cel = lambda p: (int((math.atan2(p.y - eje.y, p.x - eje.x) + math.pi) / (2 * math.pi) * GA) % GA, int(p.z // GZ))
    radio = lambda p: math.hypot(p.x - eje.x, p.y - eje.y)
    mas = {}
    for v in abajo.data.vertices:
        k = cel(v.co); mas[k] = max(mas.get(k, 0.0), radio(v.co))
    n = 0
    for o in ropas:
        if o == abajo or o.name.startswith(("manga", "forro")): continue
        nm = {g.index: g.name for g in o.vertex_groups}
        for v in o.data.vertices:
            if sum(g.weight for g in v.groups if nm[g.group].startswith(("UpperArm", "LowerArm", "Hand"))) > 0.4: continue
            a, z = cel(v.co); r = radio(v.co)
            tope = max((mas.get(((a + i) % GA, z + j), 0.0) for i in (-1, 0, 1) for j in (-1, 0, 1)), default=0.0)
            falta = tope + aire + (0.004 if o.name.startswith("cinturon") else 0.0) - r
            if 0 < falta < 0.09:
                k = (r + falta) / r; v.co.x = eje.x + (v.co.x - eje.x) * k; v.co.y = eje.y + (v.co.y - eje.y) * k; n += 1
        o.data.update()
    print("CC tela de arriba encimada", n)


def forrar(cuerpo, bc, caras, ropas, hondo=0.012):
    """Forro: la piel tapada, en vez de dejar un hueco, queda como una tela interior un poco más chica que el cuerpo. Si la prenda tiene
    un agujero o se abre en la axila o el codo, detrás se ve tela del mismo color y no la piel ni el fondo."""
    vs, ps, dato = [], [], []
    mats = []
    for o in ropas:
        if o.name.startswith("cinturon"): continue
        me = o.data; base = len(vs); vs += [v.co.copy() for v in me.vertices]
        tipicos = [uv_tipico(o, i) for i in range(len(me.materials))]
        for p in me.polygons:
            m = me.materials[p.material_index]
            if m not in mats: mats.append(m)
            ps.append([base + i for i in p.vertices]); dato.append((mats.index(m), tipicos[p.material_index]))
    tela = BVHTree.FromPolygons(vs, ps)
    capa = bc.verts.layers.deform.active
    bf = bmesh.new(); lu = bf.loops.layers.uv.new("UVMap"); cd = bf.verts.layers.deform.new()
    mapa = {}
    for f in caras:
        for v in f.verts:
            if v not in mapa:
                w = bf.verts.new(v.co - v.normal * hondo); mapa[v] = w
                for g, x in v[capa].items(): w[cd][g] = x
        try: g = bf.faces.new([mapa[v] for v in f.verts])
        except ValueError: continue
        g.smooth = True
        loc, n, i, d = tela.find_nearest(f.calc_center_median())
        mi, u = dato[i]; g.material_index = mi
        for l in g.loops: l[lu].uv = u
    me = bpy.data.meshes.new("forro_ropamed"); bf.to_mesh(me); bf.free()
    for m in mats: me.materials.append(m)
    o = bpy.data.objects.new("forro_ropamed", me); bpy.context.collection.objects.link(o)
    for g in cuerpo.vertex_groups: o.vertex_groups.new(name=g.name)
    print("CC forro", len(me.polygons), "caras")
    return o


def _cuero(modelo, nombre, color):
    """Textura de bota: el calzado negro de MakeHuman pasado a cuero gastado; los dos cuadros de la media se vuelven caña, con arrugas suaves."""
    import calzado, numpy as np
    img = bpy.data.images.load(f"{calzado.RAIZ}/{modelo}/{modelo}_diffuse.png"); w, h = img.size
    px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(h, w, 4); bpy.data.images.remove(img)
    lum = px[:, :, :3].mean(axis=2); lum = np.clip(lum / max(1e-4, float(np.percentile(lum, 97))), 0, 1)
    k = 0.75 + 0.55 * np.sqrt(lum)
    y, x = np.mgrid[0:h, 0:w]; X, Y = x / w * 2 * np.pi, y / h * 2 * np.pi
    arruga = 1.0 + 0.035 * np.sin(Y * 23 + 1.6 * np.sin(X * 5)) * np.sin(X * 3 + Y * 7) + 0.05 * np.sin(Y * 61 + 2 * np.sin(X * 9 + Y * 4))
    media = (y > 0.79 * h) & (x > 0.2 * w) & (x < 0.85 * w)
    k = np.where(media, arruga, k)
    grano = np.random.default_rng(1867).normal(0, 0.035, (h, w)); k = np.clip(k + grano, 0.3, 1.6)
    px[:, :, :3] = np.clip(k[:, :, None] * np.asarray(color, np.float32), 0, 1); px[:, :, 3] = 1
    im = bpy.data.images.new(f"{nombre}_calzado", w, h, alpha=False); im.pixels.foreach_set(px.astype(np.float32).ravel())
    im.filepath_raw = f"{TEXTURAS}/{nombre}_calzado.png"; im.file_format = 'PNG'; im.save()


def calzar(cuerpo, nuestro, nombre, tipo, color, alto=None):
    """Calzado de MakeHuman (CC0, ver calzado.py) a la medida de los pies de este cuerpo; borra la piel que queda adentro. alto: altura de la caña (m)."""
    import calzado
    modelo = calzado.MODELOS[tipo]
    par = calzado._cargar(modelo); calzado._sin_medias(par, modelo)
    (_cuero if tipo == "bota" else calzado._tenir_textura)(modelo, nombre, color)
    mat = bpy.data.materials.new(f"{nombre}_calzado")
    cx = sum(v.co.x for v in par.data.vertices) / len(par.data.vertices)
    nm = {g.index: g.name for g in cuerpo.vertex_groups}; sal, bocas = [], {}
    for s, lado in ((1, "R"), (-1, "L")):
        B = nuestro.data.bones; d = B["Foot_" + lado].tail_local - B["Foot_" + lado].head_local
        giro = Matrix.Rotation(math.atan2(d.x, -d.y), 3, 'Z')          # hacia dónde apunta el pie
        pie = [giro.inverted() @ v.co for v in cuerpo.data.vertices
               if v.groups and nm[max(v.groups, key=lambda g: g.weight).group] in ("Foot_" + lado, "Toes_" + lado)]
        x0, x1 = min(p.x for p in pie), max(p.x for p in pie); y0, y1 = min(p.y for p in pie), max(p.y for p in pie); z0 = min(p.z for p in pie)
        bm = bmesh.new(); bm.from_mesh(par.data)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if (f.calc_center_median().x - cx) * s < 0], context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        P = [v.co.copy() for v in bm.verts]; zs = sorted(p.z for p in P); zt = zs[int(len(zs) * 0.85)]
        alta = [p.y for p in P if p.z > zt]
        if sum(alta) / len(alta) < sum(p.y for p in P) / len(P):
            for v in bm.verts: v.co.x, v.co.y = -v.co.x, -v.co.y
        X = [v.co.x for v in bm.verts]; Y = [v.co.y for v in bm.verts]; Z = [v.co.z for v in bm.verts]
        k = (y1 - y0 + 0.022) / (max(Y) - min(Y)); kx = max(k, (x1 - x0 + 0.014) / (max(X) - min(X)))
        for v in bm.verts:
            v.co = giro @ Vector(((x0 + x1) / 2 + (v.co.x - (max(X) + min(X)) / 2) * kx, (y0 + y1) / 2 + (v.co.y - (max(Y) + min(Y)) / 2) * k, z0 - 0.004 + (v.co.z - min(Z)) * k))
        techo = max(v.co.z for v in bm.verts); za = z0 + 0.09
        if alto:
            for v in bm.verts:
                if v.co.z > za: v.co.z = za + (v.co.z - za) * (alto - za) / (techo - za)
            techo = alto
        # la caña rodea a la pierna: se centra en el hueso y se abre hasta que la piel entre
        a, b = B["LowerLeg_" + lado].head_local, B["LowerLeg_" + lado].tail_local
        eje = lambda z: a + (b - a) * min(1.0, max(0.0, (z - a.z) / (b.z - a.z)))
        aro = lambda ps, z: [p for p in ps if abs(p.z - z) < 0.02]
        piel = [v.co for v in cuerpo.data.vertices if v.co.x * s > 0 and v.co.z < 0.6]
        orig = [v.co.copy() for v in bm.verts]
        for v, p0 in zip(list(bm.verts), orig):
            t = _suave((p0.z - za) / 0.07)
            if t <= 0: continue
            q, c0 = aro(piel, p0.z), aro(orig, p0.z)
            if len(q) < 5 or len(c0) < 5: continue
            cq = sum(q, Vector()) / len(q); cc = sum(c0, Vector()) / len(c0)
            r = Vector((p0.x - cc.x, p0.y - cc.y)); R = max(math.hypot(p.x - cq.x, p.y - cq.y) for p in q) + 0.010
            r2 = r.normalized() * max(R, min(r.length, R * 1.15))
            v.co.x = p0.x + (cq.x + r2.x - p0.x) * t; v.co.y = p0.y + (cq.y + r2.y - p0.y) * t
        me = bpy.data.meshes.new("zapato"); bm.to_mesh(me); bm.free()
        for p in me.polygons: p.use_smooth = True; p.material_index = 0
        me.materials.clear(); me.materials.append(mat)
        o = bpy.data.objects.new("zapato_der" if s > 0 else "zapato_izq", me); bpy.context.collection.objects.link(o)
        gp, gt, gd = (o.vertex_groups.new(name=h + lado) for h in ("Foot_", "LowerLeg_", "Toes_"))
        zd = B["Toes_" + lado].head_local
        for v in me.vertices:
            w = _suave((v.co.z - z0 - 0.07) / 0.07); dedo = _suave((zd.y - v.co.y) / 0.04 + 0.5) * (1 - w)
            gt.add([v.index], w, 'REPLACE'); gd.add([v.index], dedo, 'REPLACE'); gp.add([v.index], 1 - w - dedo, 'REPLACE')
        bocas[s] = techo; sal.append(o)
    bpy.data.objects.remove(par)
    bm = bmesh.new(); bm.from_mesh(cuerpo.data)
    fuera = [f for f in bm.faces if f.calc_center_median().z < min(bocas.values()) - 0.03]
    bmesh.ops.delete(bm, geom=fuera, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(cuerpo.data); bm.free()
    print("CC calzado", tipo, "caña", round(techo, 3), "piel borrada", len(fuera))
    return sal


def textura_de(mat):
    if not mat or not mat.node_tree: return None
    bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf is None: return None
    for l in bsdf.inputs["Base Color"].links:
        if l.from_node.type == 'TEX_IMAGE' and l.from_node.image: return l.from_node.image
    return None


def alfa_de(mat):
    if not mat or not mat.node_tree: return None
    bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf is None: return None
    for l in bsdf.inputs["Alpha"].links:
        nodo = l.from_node
        if nodo.type == 'TEX_IMAGE' and nodo.image: return nodo.image
    return None


def _cargar(img):
    """Copia editable de la imagen: del disco si existe, o la que viene empaquetada dentro del FBX (Amber)."""
    if img is None: return None
    ruta = bpy.path.abspath(img.filepath) if img.filepath else ""
    if ruta and os.path.exists(ruta): c = bpy.data.images.load(ruta, check_existing=False)
    elif img.packed_file or img.has_data: c = img.copy()
    else: return None
    c.alpha_mode = 'STRAIGHT'
    c.pixels[0:4] = c.pixels[0:4]       # fuerza que la imagen cargue sus píxeles antes de escalar y guardar
    return c


def exportar_texturas(mallas, nombre, lado=2048):
    os.makedirs(TEXTURAS, exist_ok=True)
    for o in mallas:
        for i, m in enumerate(o.data.materials):
            if m is None: continue
            corto = m.name.replace("Std_", "").replace("Ga_", "").replace("Skin_", "piel_").lower().split(".")[0]
            img, alfa = textura_de(m), alfa_de(m)
            transparente = alfa is not None or "Transparency" in m.name
            nuevo = f"{nombre}_cc_{corto}" + ("_alfa" if transparente else "")     # _alfa: Unity recorta por transparencia (pelo, cejas)
            im = _cargar(img)
            if im is not None:
                if max(im.size) > lado: im.scale(lado, lado)
                a = _cargar(alfa) if alfa is not None and alfa != img else None
                if a is not None:
                    import numpy as np
                    if tuple(a.size) != tuple(im.size): a.scale(im.size[0], im.size[1])
                    px = np.empty(im.size[0] * im.size[1] * 4, dtype=np.float32); im.pixels.foreach_get(px)
                    pa = np.empty(a.size[0] * a.size[1] * 4, dtype=np.float32); a.pixels.foreach_get(pa)
                    px[3::4] = pa[0::4]; im.pixels.foreach_set(px)
                im.filepath_raw = f"{TEXTURAS}/{nuevo}.png"; im.file_format = 'PNG'; im.save()
            m.name = nuevo


def exportar(arm, piezas, nombre):
    import afinar_pesos; afinar_pesos.afinar(piezas)
    bpy.ops.object.select_all(action='DESELECT')
    for o in piezas:
        o.parent = arm
        md = o.modifiers.new("Armature", 'ARMATURE'); md.object = arm
        o.select_set(True)
    arm.select_set(True); bpy.context.view_layer.objects.active = arm
    ruta = f"{MODELOS}/{nombre}.fbx"
    bpy.ops.export_scene.fbx(filepath=ruta, use_selection=True, object_types={'ARMATURE', 'MESH'}, global_scale=1.0, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                             use_mesh_modifiers=False, mesh_smooth_type='FACE', add_leaf_bones=False, armature_nodetype='NULL',
                             bake_anim=False, path_mode='COPY', embed_textures=False, use_custom_props=False)
    print("CC EXPORTADO", ruta, {o.name: len(o.data.polygons) for o in piezas}, "huesos", len(arm.data.bones))


def vistas(nombre, centro_x=0.0):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 600; sc.render.resolution_y = 900; sc.render.film_transparent = False
    if sc.world is None: sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True; bg = sc.world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.3, 0.3, 0.32, 1); bg.inputs[1].default_value = 0.8
    for o in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(o)
    for nl, d, e in (("sol", (0.5, 0.8, -0.9), 4.0), ("relleno", (-0.8, 0.4, -0.3), 1.5)):
        l = bpy.data.lights.new(nl, 'SUN'); l.energy = e; ob = bpy.data.objects.new(nl, l); sc.collection.objects.link(ob)
        ob.rotation_euler = Vector(d).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    os.makedirs(PREVIAS, exist_ok=True)
    for vista, pos, mira, lente in (("frente", (0, -3.6, 0.9), (0, 0, 0.88), 50), ("tres", (-2.4, -2.6, 1.0), (0, 0, 0.88), 50),
                                    ("busto", (-0.7, -1.2, 1.5), (0, 0, 1.38), 60), ("atras", (1.2, 3.2, 1.0), (0, 0, 0.88), 50)):
        cam.location = Vector(pos); cam.data.lens = lente
        cam.rotation_euler = (Vector(mira) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{PREVIAS}/{nombre}_{vista}.png"; bpy.ops.render.render(write_still=True)


# cuánto afina cada parte con --delgado 1 (0 = nada): brazos y pecho son lo más inflado del hombre de CC
AFINAR = {"UpperArm": 1.0, "LowerArm": 0.8, "Shoulder": 0.9, "Chest": 0.6, "Spine": 0.5, "Hips": 0.2, "Neck": 0.9,
          "UpperLeg": 0.5, "LowerLeg": 0.4}


def adelgazar(cuerpo, geom, cuanto):
    """Achica el volumen del cuerpo hacia el eje de cada hueso, mezclando por los pesos de la piel (sin costuras entre partes)."""
    nombres = {g.index: g.name for g in cuerpo.vertex_groups}
    mov = 0.0
    def factor(h):
        base = h.rsplit("_", 1)[0] if h.endswith(("_R", "_L")) else h
        return 1.0 - cuanto * AFINAR.get(base, 0.0)
    for v in cuerpo.data.vertices:
        tot, acum = 0.0, Vector()
        for ge in v.groups:
            h = nombres[ge.group]
            if h not in geom or ge.weight <= 0: continue
            a, b = geom[h]
            ab = b - a
            t = max(0.0, min(1.0, (v.co - a).dot(ab) / max(ab.length_squared, 1e-9)))
            eje = a + ab * t
            acum += (eje + (v.co - eje) * factor(h)) * ge.weight; tot += ge.weight
        if tot > 0:
            nuevo = acum / tot; mov += (nuevo - v.co).length
            delta = nuevo - v.co; v.co = nuevo
            # con shape keys lo que se ve es la forma "Basis": se corren todas igual para no perder los gestos
            if cuerpo.data.shape_keys:
                for k in cuerpo.data.shape_keys.key_blocks: k.data[v.index].co += delta
    cuerpo.data.update()
    print("CC adelgazado", cuanto, "movimiento medio", round(mov / len(cuerpo.data.vertices), 4), "grupos", len(nombres), "huesos", len(geom))


CABEZAS = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "humans", "cabezas")


def peinar(cuerpo, nuestro, nombre, de):
    """Pelo y bigote de la cabeza de Humans de otro personaje (Arte/humans/cabezas/<de>_cabeza.blend) llevados a esta cabeza: se estiran
    a su medida y se empujan afuera de la piel. Usa las texturas ya horneadas <de>_hcabello.png y <de>_hbarba.png."""
    with bpy.data.libraries.load(f"{CABEZAS}/{de}_cabeza.blend") as (d0, d1):
        d1.objects = [n for n in d0.objects if n.startswith(("hum_cabeza", "hum_ojos", "hum_cabello", "hum_barba"))]
    ob = {}
    for o in d1.objects:
        if o is None or o.type != 'MESH': continue
        bpy.context.collection.objects.link(o)
        ob[o.name.split(".")[0]] = o
    bpy.context.view_layer.update()
    P = {k: [o.matrix_world @ v.co for v in o.data.vertices] for k, o in ob.items()}
    nm = {g.index: g.name for g in cuerpo.vertex_groups}
    cab = [v.co.copy() for v in cuerpo.data.vertices if v.groups and nm[max(v.groups, key=lambda g: g.weight).group] == "Head"]
    ojo = next(o for o in bpy.data.objects if "Eye" in o.name and o.type == 'MESH')
    zo_n = sum(v.co.z for v in ojo.data.vertices) / len(ojo.data.vertices); zo_v = sum(p.z for p in P["hum_ojos"]) / len(P["hum_ojos"])
    def caja(ps, zo):
        q = [p for p in ps if p.z > zo + 0.01]
        return [(min(p[i] for p in q), max(p[i] for p in q)) for i in range(3)]
    cv, cn = caja(P["hum_cabeza"], zo_v), caja(cab, zo_n)
    def llevar(p):
        q = Vector([cn[i][0] + (p[i] - cv[i][0]) * (cn[i][1] - cn[i][0]) / (cv[i][1] - cv[i][0]) for i in (0, 1)] + [0])
        q.z = zo_n + (p.z - zo_v) * (cn[2][1] - zo_n) / (cv[2][1] - zo_v)
        return q
    bm = bmesh.new(); bm.from_mesh(cuerpo.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); piel = BVHTree.FromBMesh(bm); bm.free()
    # la boca nueva: el punto medio de los dientes; el bigote va justo arriba
    die = next(o for o in bpy.data.objects if "Teeth" in o.name); zb = sum(v.co.z for v in die.data.vertices) / len(die.data.vertices)
    sal = []
    for clave, suf in (("hum_cabello", "hcabello"), ("hum_barba", "hbarba")):
        if clave not in ob: continue
        o = ob[clave]; ps = [llevar(p) for p in P[clave]]
        if clave == "hum_barba":
            dz = zb + BIGOTE - sum(p.z for p in ps) / len(ps); x0 = (cn[0][0] + cn[0][1]) / 2; mx = sum(p.x for p in ps) / len(ps)
            zm = zb + BIGOTE; ym = sum(p.y for p in ps) / len(ps)
            ps = [Vector((x0 + (p.x - mx) * 0.74, ym + (p.y - ym) * 0.74, zm + (p.z + dz - zm) * 0.74)) for p in ps]
            # se apoya contra el labio: distancia al frente de la cara
            c = Vector((x0, min(p.y for p in ps) - 0.2, sum(p.z for p in ps) / len(ps))); hit = piel.ray_cast(c, Vector((0, 1, 0)), 0.5)
            atras = sorted(p.y for p in ps if abs(p.x - x0) < 0.012); dy = hit[0].y + 0.001 - atras[int(len(atras) * 0.8)]
            ps = [Vector((p.x, p.y + dy, p.z)) for p in ps]
        o.parent = None; o.matrix_world = Matrix.Identity(4); o.modifiers.clear(); o.vertex_groups.clear()
        if o.data.shape_keys: o.shape_key_clear()
        for v, p in zip(o.data.vertices, ps):
            loc, n, i, d = piel.find_nearest(p); h = (p - loc).dot(n)
            v.co = loc + n * 0.004 if h < 0.004 else p
        mat = bpy.data.materials.new(f"{de}_{suf}"); o.data.materials.clear(); o.data.materials.append(mat)
        for f in o.data.polygons: f.material_index = 0
        g = o.vertex_groups.new(name="Head"); g.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE'); sal.append(o)
    for k in ("hum_cabeza", "hum_ojos"): bpy.data.objects.remove(ob[k])
    print("CC pelo de", de, [(o.name, len(o.data.polygons)) for o in sal])
    return sal


BIGOTE = 0.012          # cuánto por encima del centro de los dientes va el bigote
_NEGRO, _MARRON, _CUERO = (0.07, 0.06, 0.055), (0.20, 0.12, 0.07), (0.23, 0.14, 0.085)
# calzado: (modelo, color, altura de la caña en metros); pelo: de qué cabeza de Humans sale
ACABADO = {
    "Capataz": dict(calzado=("bota", _CUERO, 0.42), pelo=dict(color=(0.10, 0.075, 0.06), largo=0.062, canas=0.12, bigote=0.027)),
    "Amber": dict(calzado=("bota", _MARRON, 0.27), piel=((0.97, 0.92, 0.88), ("mujer_madura", 0.9, 0.15))),
    "AmberPantalon": dict(calzado=("bota", _CUERO, 0.44), piel=((0.88, 0.79, 0.72), ("mujer_vieja", 0.65, 0.4))),
    "AmberPobre": dict(calzado=("bota", _MARRON, 0.27), piel=((0.86, 0.76, 0.68), ("mujer_vieja", 1.15, 0.7))),
    "AmberVestido": dict(calzado=("bota", _NEGRO, 0.27), piel=((1.06, 1.03, 1.02), ("mujer_madura", 0.6, 0.0))),
}


# personajes con ropa y pelo propios (prendas_propias.py). El soldado lleva la casaca de casaca_soldado.py
PROPIOS = {
    # camisa de puño largo con cinto y bombacha oscura. Antes llevaba la ropa del paquete medieval_hombre: al reducirla se rompían las mangas
    "Capataz": dict(delgado=0.10),
    "Gaucho": dict(calzado=("bota", (0.17, 0.105, 0.065), 0.42), delgado=0.05),
    # mismo gaucho, viejo: canoso, de barba larga y ropa más gastada
    "GauchoViejo": dict(calzado=("bota", (0.13, 0.09, 0.065), 0.42), delgado=0.24, viejo=True),
    "Soldado": dict(calzado=("bota", _NEGRO, 0.31), delgado=0.22),
}


def construir_propio(nombre):
    import prendas_propias as pp, ropa_terceros
    pp.TEXTURAS = TEXTURAS; cfg = PROPIOS[nombre]; soldado = nombre == "Soldado"; viejo = cfg.get("viejo"); capataz = nombre == "Capataz"
    arm, mallas = importar("hombre"); dm = ropa_terceros.PRENDAS["soldado"]["dir_manga"] if soldado else None
    pose_a(arm, dm); cuerpo = next(o for o in mallas if o.name == "CC_Base_Body")
    for o in mallas: hornear(o, 1.0)
    for o in mallas: reducir(o)
    nuestro, geom = esqueleto(arm, 1.0, "Pinky"); bpy.data.objects.remove(arm)
    for o in mallas: juntar_pesos(o)
    adelgazar(cuerpo, geom, cfg["delgado"])
    if soldado:
        ropas = ropa_terceros.vestir(cuerpo, [("soldado", "arriba")], nombre, girar_mangas=False)
        for r in ropas:
            for m in r.data.materials: m.name = f"{nombre}_{m.name}"
        pesos_desde_cuerpo(ropas, cuerpo); bajar_brazos(nuestro, mallas + ropas); acomodar_punos(nuestro, ropas)
        ropas.append(pp.bombacha(cuerpo, nuestro, nombre, (0.42, 0.44, 0.46), z_abajo=0.25, suelta=0.030)); encimar(nuestro, ropas)
    elif capataz:
        ropas = [pp.camisa(cuerpo, nuestro, nombre, (0.62, 0.58, 0.51), manga=0.88, suelta=0.024), pp.bombacha(cuerpo, nuestro, nombre, (0.25, 0.19, 0.145), suelta=0.038)]
        extra = pp.cinto(nuestro, ropas, nombre); ropas.append(tapar_piel(cuerpo, ropas, nuestro)); pp.sin_piernas(cuerpo, 0.38, nuestro.data.bones["Hips"].head_local.z + 0.06)
        exportar_texturas(mallas, nombre); piezas = mallas + ropas + extra + terminar(cuerpo, nuestro, nombre)
        vistas(nombre); exportar(nuestro, piezas, nombre); return
    else:
        ropas = [pp.camisa(cuerpo, nuestro, nombre, (0.60, 0.55, 0.46) if viejo else (0.34, 0.47, 0.57)), pp.bombacha(cuerpo, nuestro, nombre, (0.30, 0.27, 0.24) if viejo else (0.74, 0.70, 0.62))]
    cab = pp.Cabeza(cuerpo)
    if soldado: extra = pp.chapa(ropas, nombre, nuestro.data.bones["Chest"].head_local.z + 0.02)
    else: extra = pp.faja_y_tirador(nuestro, ropas, nombre, (0.17, 0.20, 0.17) if viejo else (0.36, 0.10, 0.09)) + pp.panuelo(nuestro, cuerpo, ropas, nombre, (0.16, 0.17, 0.22) if viejo else (0.40, 0.09, 0.08), nudo=not viejo)
    if soldado:
        pp.facciones(cuerpo, cab, [(0.045, -0.075, 0.025, 0.03, (-0.004, 0, 0)), (0, -0.030, 0.012, 0.012, (0.0015, 0.002, 0)), (0.05, -0.03, 0.02, 0.02, (-0.003, 0.002, 0))])
        gorro, z = pp.kepi(cab, nombre); pelo = pp.melena(cab, nombre, (0.075, 0.055, 0.045), largo=0.045, sombrero_z=z, cantidad=420) + pp.bigote_y_barba(cab, nombre, (0.085, 0.06, 0.045), bigote=0.016)
    elif viejo:
        pp.facciones(cuerpo, cab, [(0.052, -0.045, 0.018, 0.024, (-0.007, 0.004, 0)), (0.034, -0.019, 0.013, 0.005, (0, -0.0022, -0.0005)), (0.034, -0.027, 0.014, 0.004, (0, 0.0022, 0)),      # mejillas hundidas y bolsas
                                   (0.024, -0.048, 0.005, 0.012, (0, 0.0035, 0)), (0.034, -0.050, 0.007, 0.014, (0, -0.0025, -0.002)), (0.066, 0.020, 0.012, 0.018, (-0.004, 0.001, 0)),      # pliegues junto a la boca y sienes
                                   (0.036, 0.020, 0.020, 0.007, (0, -0.002, -0.0035)), (0.050, -0.085, 0.014, 0.012, (0.002, -0.002, -0.004)), (0.050, -0.012, 0.018, 0.012, (0.003, -0.002, 0)), (0.012, -0.036, 0.013, 0.013, (0.003, -0.003, -0.003)), (0.03, 0.022, 0.03, 0.010, (0, -0.004, -0.002))])
        gorro, z = pp.sombrero(cab, nombre, color=(0.20, 0.165, 0.13), ala=0.075, copa=0.082)
        pelo = pp.melena(cab, nombre, (0.37, 0.35, 0.325), largo=0.10, largo_nuca=0.06, canas=0.65, sombrero_z=z, cantidad=460) + pp.barba_larga(cab, nombre, (0.44, 0.42, 0.39), largo=1.25)
    else:
        pp.facciones(cuerpo, cab, [(0.050, -0.085, 0.028, 0.03, (0.005, 0, 0)), (0.012, -0.034, 0.012, 0.012, (0.003, -0.003, 0)), (0, -0.018, 0.010, 0.014, (0, -0.003, 0)), (0.03, 0.022, 0.03, 0.010, (0, -0.003, -0.001))])
        gorro, z = pp.sombrero(cab, nombre); pelo = pp.melena(cab, nombre, (0.06, 0.047, 0.04), largo=0.09, largo_nuca=0.05, sombrero_z=z, cantidad=460) + pp.bigote_y_barba(cab, nombre, (0.125, 0.09, 0.068), bigote=0.026, barba=0.019, canas=0.05, cantidad=1500, hebras=20, fino=1.15) + pp.barba_larga(cab, nombre, (0.135, 0.10, 0.078), largo=0.35, bigote=False, menton=True)
    ropas.append(tapar_piel(cuerpo, ropas, nuestro, bajo_borde=0.07 if soldado else 0.035))
    pp.sin_piernas(cuerpo, 0.27 if soldado else 0.38, nuestro.data.bones["Hips"].head_local.z + 0.06)
    exportar_texturas(mallas, nombre)
    pp.pintar_piel(nombre, *(((0.86, 0.76, 0.68), (0.13, 0.10, 0.085), 0.12) if soldado else ((0.76, 0.62, 0.52), (0.34, 0.32, 0.30), 0.55) if viejo else ((0.80, 0.67, 0.57), (0.16, 0.12, 0.095), 0.20)), cejas=bool(viejo),
                   edad=("madura", 0.55, 0.0) if soldado else ("vieja", 1.5, 1.0) if viejo else ("vieja", 0.75, 0.3))
    piezas = mallas + ropas + extra + gorro + pelo + calzar(cuerpo, nuestro, nombre, *cfg["calzado"])
    exportar(nuestro, piezas, nombre)


def afinar_bajo_falda(nuestro, piezas, cuanto=0.45):
    """Afina la pantorrilla (piel y caña de la bota) en la parte que tapa la pollera, para que no asome por atrás al dar el paso."""
    faldas = [o for o in piezas if "_ropa" in o.name and not o.name.startswith(("manga", "forro")) and es_falda(o)]
    if not faldas: return
    ruedo = min(v.co.z for o in faldas for v in o.data.vertices); B = nuestro.data.bones
    for o in piezas:
        if o.name != "CC_Base_Body" and not o.name.startswith("zapato"): continue
        gestos = o.data.shape_keys.key_blocks if o.data.shape_keys else []
        for v in o.data.vertices:
            k = cuanto * _suave((v.co.z - ruedo - 0.03) / 0.12)
            if k <= 0 or v.co.z > 0.65: continue
            b = B["LowerLeg_R" if v.co.x > 0 else "LowerLeg_L"]; a, c = b.head_local, b.tail_local
            eje = a + (c - a) * min(1.0, max(0.0, (v.co.z - a.z) / (c.z - a.z)))
            dx, dy = (eje.x - v.co.x) * k, (eje.y - 0.012 - v.co.y) * k
            v.co.x += dx; v.co.y += dy
            for g in gestos: g.data[v.index].co.x += dx; g.data[v.index].co.y += dy
        o.data.update()


def terminar(cuerpo, nuestro, nombre):
    """Lo que completa a cada personaje: calzado y pelo (ver ACABADO)."""
    cfg = ACABADO.get(nombre, {}); sal = []
    if "calzado" in cfg: sal += calzar(cuerpo, nuestro, nombre, *cfg["calzado"])
    if "piel" in cfg:          # mujeres: tono de piel y edad
        import prendas_propias as pp
        pp.TEXTURAS = TEXTURAS; pp.pintar_piel(nombre, cfg["piel"][0], ojos=False, edad=cfg["piel"][1]); pp.sin_base_de_cejas(nombre)
    if isinstance(cfg.get("pelo"), dict):          # pelo y bigote en tiras (prendas_propias.py)
        import prendas_propias as pp
        pp.TEXTURAS = TEXTURAS; p = cfg["pelo"]; cab = pp.Cabeza(cuerpo); pp.pintar_piel(nombre, pelo=p["color"], barba=0.35, ojos=False, edad=("vieja", 0.8, 0.35))
        sal += pp.melena(cab, nombre, p["color"], largo=p["largo"], canas=p["canas"], cantidad=1000) + pp.bigote_y_barba(cab, nombre, p["color"], bigote=p["bigote"], canas=p["canas"])
    elif "pelo" in cfg: sal += peinar(cuerpo, nuestro, nombre, cfg["pelo"])
    return sal


def construir(fuente, nombre, ropa=None, altura=None, delgado=0.0):
    """ropa: un paquete entero ("medieval_mujer") o una lista [(paquete, "arriba"), (paquete, "abajo")]."""
    arm, mallas = importar(fuente)
    dir_manga = None
    if ropa:
        import ropa_terceros
        if isinstance(ropa, str): ropa = [(ropa, None)]
        de_arriba = next((p for p, parte in ropa if parte != "abajo"), None)      # las mangas son de la parte de arriba
        dir_manga = ropa_terceros.PRENDAS[de_arriba].get("dir_manga") if de_arriba else None
    pose_a(arm, dir_manga)          # con ropa: brazos al ángulo de la prenda; se bajan después con la ropa puesta
    # altura: la del cuerpo en metros (el modelo de CC mide 1,84 m el hombre y 1,68 m Amber)
    cuerpo = next(o for o in mallas if o.name == "CC_Base_Body")
    dg = bpy.context.evaluated_depsgraph_get(); ev = cuerpo.evaluated_get(dg); me = ev.to_mesh()
    alto = max((cuerpo.matrix_world @ v.co).z for v in me.vertices); ev.to_mesh_clear()
    escala = (altura / alto) if altura else 1.0
    for o in mallas: hornear(o, escala)
    for o in mallas: reducir(o)
    nuestro, geom = esqueleto(arm, escala, "Pinky")       # así se llama la raíz del esqueleto en los clips del juego (Pinky/Hips/...)
    bpy.data.objects.remove(arm)
    for o in mallas: juntar_pesos(o)
    if delgado: adelgazar(next(o for o in mallas if o.name == "CC_Base_Body"), geom, delgado)
    piezas = list(mallas)
    if ropa:
        import ropa_terceros
        nuevas = ropa_terceros.vestir(cuerpo, ropa, nombre, girar_mangas=dir_manga is None)
        for r in nuevas:
            for m in r.data.materials:
                if m and not m.name.startswith(nombre + "_"): m.name = f"{nombre}_{m.name}"   # Unity busca Resources/Personajes/<material>.png
        pesos_desde_cuerpo(nuevas, cuerpo)
        if any(ropa_terceros.PRENDAS[p].get("panos_sueltos") for p, parte in ropa): nuevas += enagua(nuestro, nuevas)
        pesos_de_falda(nuestro, nuevas)
        if dir_manga:
            bajar_brazos(nuestro, mallas + nuevas)
            mangas = [r for r in nuevas if r.name.startswith("manga")] or [r for r in nuevas if r.name.startswith("saco")]
            recentrar_mangas(nuestro, mangas, cuerpo)      # ropa entera: se centra solo lo que pesa en el brazo
        acomodar_punos(nuestro, nuevas)
        if any(ropa_terceros.PRENDAS[p].get("metida") for p, parte in ropa): meter_blusa(nuevas)      # el ruedo va adentro de la pollera
        elif len({p for p, parte in ropa}) > 1 and not any(es_falda(o) for o in nuevas): meter_chaleco(nuevas)
        else: encimar(nuestro, nuevas)                                                              # o cuelga por fuera
        nuevas.append(tapar_piel(cuerpo, nuevas, nuestro))
        piezas += nuevas
    exportar_texturas([o for o in piezas if "_ropa" not in o.name], nombre)
    piezas += terminar(cuerpo, nuestro, nombre)
    if ropa: afinar_bajo_falda(nuestro, piezas)
    vistas(nombre)
    exportar(nuestro, piezas, nombre)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    if args[0] == "propio":
        if args[1] in PROPIOS: construir_propio(args[1])
        else:          # gente de ciudad, estancia y fortin (prendas_ciudad.py)
            import prendas_ciudad; prendas_ciudad.construir(args[1])
        print("CC_OK", args[1]); sys.exit()
    fuente, nombre = args[0], args[1]
    ropa = args[args.index("--ropa") + 1] if "--ropa" in args else None
    # --arriba <paquete> --abajo <paquete>: combina partes (ej. blusa y chaleco de medieval_mujer con pantalón de medieval_hombre)
    if "--arriba" in args or "--abajo" in args:
        ropa = [(args[args.index(f"--{p}") + 1], p) for p in ("arriba", "abajo") if f"--{p}" in args]
    altura = float(args[args.index("--altura") + 1]) if "--altura" in args else None
    delgado = float(args[args.index("--delgado") + 1]) if "--delgado" in args else 0.0
    construir(fuente, nombre, ropa, altura, delgado)
    print("CC_OK", nombre)
