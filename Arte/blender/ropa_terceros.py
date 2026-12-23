"""Ropa de terceros (prendas de Marvelous Designer bajadas gratis de CGTrader, licencia Royalty Free) calzada sobre el cuerpo base del juego.
Reemplaza a los tubos de civil.py: camisa con cordones, bombacha, cinto. Se escala por la altura de los hombros, se gira de frente, las mangas
bajan al ángulo de los brazos del juego, se empuja afuera la tela que queda dentro del cuerpo y se reduce la malla para el juego.
Las piezas salen con nombres que exportar_unity.py entiende (grupo "ropamed": un solo material con la textura del paquete, que se copia a
Assets/Resources/Personajes/<Personaje>_ropamed.png para que Unity la use).
Licencia y origen: D:/Unity/Descargas/terceros/ropa/LEEME.md."""
import math, os, shutil, bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

TELAS = "D:/Unity/Descargas/terceros/telas_polyhaven/"          # Poly Haven, CC0

PRENDAS = {
    "medieval_hombre": dict(obj="D:/Unity/Descargas/terceros/ropa/medieval_hombre/Medival.obj",
                            textura="D:/Unity/Descargas/terceros/ropa/medieval_hombre/Textures/16_DefaultMaterial_BaseColor.png",
                            # pieza del paquete -> nombre en el juego (None = se descarta: los zapatos medievales se cambian por las botas del juego)
                            piezas={"shirt": "saco_ropamed", "pants": "pierna_ropamed", "bend": "cinturon_ropamed", "boots": None},
                            reduccion={"shirt": 0.13, "pants": 0.10, "bend": 0.06}, eje_desde_hombro=True, capas=True,
                            partes={"shirt": "arriba", "bend": "arriba", "pants": "abajo"},
                            dir_manga=(0.68, -0.05, -0.72)),      # ángulo de los brazos del maniquí de la prenda (lado +X)
    # blusa con volados, chaleco y pollera larga en una sola pieza (en centímetros)
    "medieval_mujer": dict(obj="D:/Unity/Descargas/terceros/ropa/medieval_girl/medieval-girl-outfit/Obj-thick.obj",
                           textura="D:/Unity/Descargas/terceros/ropa/medieval_girl/medieval-girl-outfit/textures/textures/Obj-thick_FABRIC_1_FRONT_3226_BaseColor.png",
                           piezas={"obj-thick": "saco_ropamed"}, principal="obj-thick", reduccion={"obj-thick": 0.10}, hombros_cm=True,
                           girar=False, eje_desde_hombro=True, capas=True, por_altura=True, panos_sueltos=True, dir_manga=(0.53, 0.0, -0.85)),        # ya mira a -Y
    # ropa hecha para juegos (Sketchfab, CC-BY): liviana y de una sola capa; no se reduce ni se le borran capas
    "victoriano": dict(obj="D:/Unity/Descargas/terceros/ropa_juego/victorian-dress/source/extraido/VictorianDress/VictorianDress.FBX",
                       textura="D:/Unity/Descargas/terceros/ropa_juego/victorian-dress/source/extraido/VictorianDress/Victorian_mat_Base_color.png",
                       piezas={"victoriandress": "saco_ropamed"}, principal="victoriandress", reduccion={"victoriandress": 1.0},
                       girar=False, eje_desde_hombro=True, dir_manga=(0.38, 0.01, -0.92), entera=True),
    # casaca de línea: la prepara casaca_soldado.py a partir del soldado de avishka1shinwa (Sketchfab, licencia Free Standard)
    "soldado": dict(obj="D:/Unity/Descargas/terceros/ropa_juego/casaca_soldado_adaptada/casaca.obj",
                    textura="D:/Unity/Descargas/terceros/ropa_juego/casaca_soldado_adaptada/casaca_azul.png",
                    piezas={"casaca": "saco_ropamed"}, partes={"casaca": "arriba"}, principal="casaca", reduccion={"casaca": 1.0},
                    girar=False, eje_desde_hombro=True, entera=True, centrar=True, dir_manga=(0.95, 0.0, -0.31)),
    # blusa y pollera (con paño violeta encima) de Tijerín Art Studio; trae un maniquí que se descarta
    "pobre": dict(obj="D:/Unity/Descargas/terceros/ropa_juego/dress-of-a-poor-woman-victorian-era/source/Dress.fbx",
                  textura="D:/Unity/Descargas/terceros/ropa_juego/dress-of-a-poor-woman-victorian-era/textures/Boulton_ropa_camistea_BaseColor.png",
                  # textura de cada material de cada pieza, en orden
                  texturas={"definitive": ["D:/Unity/Descargas/terceros/ropa_juego/dress-of-a-poor-woman-victorian-era/textures/Boulton_ropa_camistea_BaseColor.png"],
                            "faldaa": ["D:/Unity/Descargas/terceros/ropa_juego/dress-of-a-poor-woman-victorian-era/textures/Boulton_ropa_Falda_tubo_BaseColor.png", "D:/Unity/Descargas/terceros/ropa_juego/dress-of-a-poor-woman-victorian-era/textures/Boulton_ropa_Falda_violeta_BaseColor.png"]},
                  # trama de tela real encima de la blusa (ver _tejer): (archivo, repeticiones, contraste, tinte)
                  telas={"camistea": (TELAS + "rough_linen_Diffuse_1k.png", 3, 0.7, (0.97, 0.94, 0.88))},
                  piezas={"definitive": "saco_ropamed", "faldaa": "pollera_ropamed", "_group": None},
                  partes={"definitive": "arriba", "faldaa": "abajo"},
                  principal="definitive", reduccion={"definitive": 1.0, "faldaa": 1.0}, metida=True,
                  girar=False, eje_desde_hombro=True, entera=True, dir_manga=(0.85, 0.0, -0.52)),
}


def _eje(pts):
    """Dirección del brazo (de arriba hacia abajo) y su punto alto: promedio del tercio superior y del inferior."""
    pts = sorted(pts, key=lambda p: p.z)
    k = max(1, len(pts) // 3)
    abajo = sum(pts[:k], Vector()) / k; arriba = sum(pts[-k:], Vector()) / k
    return (abajo - arriba).normalized(), arriba


def _hombro_z(pts, cx):
    return max(p.z for p in pts if 0.14 < abs(p.x - cx) < 0.19 and p.z > 1.2)


def _parte(nombre_hueso):
    """Torso, brazo o pierna de cada lado, según el hueso del juego."""
    if nombre_hueso.startswith(("UpperArm", "LowerArm", "Hand")) or nombre_hueso.split("_")[0] in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
        return "brazo_" + nombre_hueso[-1]
    if nombre_hueso.startswith(("UpperLeg", "LowerLeg", "Foot", "Toes")):
        return "pierna_" + nombre_hueso[-1]
    if nombre_hueso in ("Hips", "Spine", "Chest", "Shoulder_R", "Shoulder_L"):
        return "torso"
    return None


def holgura(cuerpo, cme, piezas, aire=0.014, paso=0.025):
    """Agranda la ropa por cortes a lo largo de cada parte (torso, brazos, piernas) hasta que envuelva al cuerpo con 'aire' de holgura.
    Sirve cuando el cuerpo es más grueso que el maniquí para el que se hizo la prenda: sin esto, el empuje final la deja pegada a la piel."""
    from mathutils.kdtree import KDTree
    nombres = {g.index: g.name for g in cuerpo.vertex_groups}
    parte_v = []
    for v in cme.vertices:
        g = max(v.groups, key=lambda e: e.weight, default=None)
        parte_v.append(_parte(nombres[g.group]) if g else None)
    kd = KDTree(len(cme.vertices))
    for i, v in enumerate(cme.vertices): kd.insert(v.co, i)
    kd.balance()
    partes = {}
    for i, v in enumerate(cme.vertices):
        if parte_v[i]: partes.setdefault(parte_v[i], []).append(v.co.copy())
    for nombre, pts in partes.items():
        # eje de la parte: recta de mínimos cuadrados (dirección principal) por sus puntos
        c = sum(pts, Vector()) / len(pts)
        if nombre == "torso": d = Vector((0, 0, 1))
        else:
            ab = sorted(pts, key=lambda p: p.z); k = max(1, len(ab) // 4)
            d = (sum(ab[-k:], Vector()) / k - sum(ab[:k], Vector()) / k).normalized()
        t_c = [(p - c).dot(d) for p in pts]
        cortes = {}
        for p, t in zip(pts, t_c): cortes.setdefault(int(t // paso), []).append(p)
        radio_c, centro_c = {}, {}
        for b, ps in cortes.items():
            cc = sum(ps, Vector()) / len(ps); centro_c[b] = cc
            radio_c[b] = max(((p - cc) - d * (p - cc).dot(d)).length for p in ps)
        for o in piezas:
            sel = []
            for v in o.data.vertices:
                co, i, dist = kd.find(v.co)
                if parte_v[i] == nombre: sel.append(v)
            if not sel: continue
            por_corte = {}
            for v in sel: por_corte.setdefault(int((v.co - c).dot(d) // paso), []).append(v)
            ks = {}
            for b, vs in por_corte.items():
                if b not in centro_c: continue
                cc = centro_c[b]
                rs = sorted(((v.co - cc) - d * (v.co - cc).dot(d)).length for v in vs)
                r_ropa = rs[len(rs) // 3]          # el tercio más ajustado de la tela en ese corte
                ks[b] = max(1.0, (radio_c[b] + aire) / max(r_ropa, 1e-3))
            # suaviza entre cortes vecinos para que no queden escalones
            ks2 = {b: max(ks.get(b + j, 1.0) for j in (-1, 0, 1)) for b in ks}
            for b, vs in por_corte.items():
                if b not in ks2: continue
                cc = centro_c[b]; k = min(ks2[b], 1.6)
                for v in vs:
                    r = (v.co - cc) - d * (v.co - cc).dot(d)
                    v.co = v.co + r * (k - 1.0)
            o.data.update()
        print("HOLGURA", nombre, "cortes", len(cortes))


SUFIJO = {None: "ropamed", "arriba": "ropamed", "abajo": "ropaabajo"}      # material y textura de cada parte en Unity


def _islas(bm):
    """Pedazos sueltos de tela (cada molde de Marvelous es una isla)."""
    vistos, islas = set(), []
    for f in bm.faces:
        if f.index in vistos: continue
        isla, pila = [], [f]; vistos.add(f.index)
        while pila:
            g = pila.pop(); isla.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in vistos: vistos.add(h.index); pila.append(h)
        islas.append(isla)
    return islas


def _calzar(prenda, parte, x0, yc, Sb, cintura):
    """Importa un paquete, lo escala y centra sobre el cuerpo y se queda solo con la parte pedida."""
    cfg = PRENDAS[prenda]
    antes = set(bpy.data.objects)
    if cfg["obj"].lower().endswith(".fbx"): bpy.ops.import_scene.fbx(filepath=cfg["obj"])
    else: bpy.ops.wm.obj_import(filepath=cfg["obj"])
    for o in set(bpy.data.objects) - antes:
        if o.type == 'MESH': o.data = o.data.copy(); o.parent and o.parent.type != 'MESH' and None
    dgi = bpy.context.evaluated_depsgraph_get()
    for o in [o for o in set(bpy.data.objects) - antes if o.type == 'MESH']:
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw; o.modifiers.clear()
    for o in [o for o in set(bpy.data.objects) - antes if o.type != 'MESH']: bpy.data.objects.remove(o)
    importados = [o for o in set(bpy.data.objects) - antes if o.type == 'MESH']
    if cfg.get("entera"):
        # ropa de juego: las costuras (manga con cuerpo) vienen como vértices duplicados; se cosen para que se muevan juntas
        for o in importados:
            bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0008 if not cfg.get("hombros_cm") else 0.08)
            bm.to_mesh(o.data); bm.free()
    piezas = {}
    for o in importados:
        clave = next((k for k in cfg["piezas"] if o.name.lower().startswith(k)), None)
        if clave is None or cfg["piezas"][clave] is None:
            bpy.data.objects.remove(o); continue
        # la ropa de Marvelous mira a +Y y el cuerpo a -Y: media vuelta
        esc = Matrix.Scale(0.01, 4) if cfg.get("hombros_cm") else Matrix.Identity(4)
        giro = Matrix.Rotation(math.pi, 4, 'Z') if cfg.get("girar", True) else Matrix.Identity(4)
        o.data.transform(giro @ esc @ o.matrix_world); o.matrix_world = Matrix.Identity(4)
        piezas[clave] = o
    camisa = piezas[cfg.get("principal", "shirt")]
    cv = [v.co for v in camisa.data.vertices]
    So = _hombro_z(cv, 0.0); s = Sb / So
    banda = []
    for alto in (0.80, 0.84, 0.88, 0.76):          # la blusa corta (metida en la pollera) no llega al 80 %
        banda = [p.y for p in cv if abs(p.z - So * alto) < 0.02 and abs(p.x) < 0.10]
        if banda: break
    yo = (min(banda) + max(banda)) / 2
    T = Matrix.Translation((x0, yc - yo * s, 0)) @ Matrix.Scale(s, 4)
    for o in piezas.values(): o.data.transform(T)
    if parte:
        for k in list(piezas):
            o = piezas[k]
            if cfg.get("partes"):
                if cfg["partes"].get(k) != parte: bpy.data.objects.remove(o); del piezas[k]
                continue
            # una sola malla con todo: cada isla de tela (cada molde) va arriba o abajo según la altura de su centro
            bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
            fuera = []
            for isla in _islas(bm):
                zc = sum(f.calc_center_median().z for f in isla) / len(isla)
                if (zc > cintura - 0.12) != (parte == "arriba"): fuera += isla      # el ruedo del chaleco baja hasta la cadera
            bmesh.ops.delete(bm, geom=fuera, context='FACES')
            bm.to_mesh(o.data); bm.free()
            print("PARTE", prenda, parte, k, "quedan", len(o.data.polygons))

    return piezas


def _centrar_mangas(prenda, vs, x0, paso=0.03):
    """Con los brazos abiertos: corre cada tramo de la manga para que quede centrado en el brazo, de a poco desde el hombro."""
    def centros(ps, s):
        b = {}
        for p in ps:
            d = s * (p.x - x0)
            if d > 0.20 and p.z > 1.0: b.setdefault(int(d // paso), []).append(p)
        return {k: ((min(p.y for p in q) + max(p.y for p in q)) / 2, (min(p.z for p in q) + max(p.z for p in q)) / 2) for k, q in b.items() if len(q) > 5}
    me = prenda.data
    for s in (-1, 1):
        a, b = centros([v.co for v in me.vertices], s), centros(vs, s); ks = sorted(set(a) & set(b))
        if not ks: continue
        dif = {k: Vector((0, b[k][0] - a[k][0], b[k][1] - a[k][1])) for k in ks}
        for _ in range(4): dif = {k: (dif.get(k - 1, dif[k]) + dif[k] * 2 + dif.get(k + 1, dif[k])) / 4 for k in ks}
        print("MANGA centrada", s, "corrimiento mayor (cm)", round(max(d.length for d in dif.values()) * 100, 1))
        for v in me.vertices:
            d = s * (v.co.x - x0); w = min(1.0, max(0.0, (d - 0.15) / 0.12)); w = w * w * (3 - 2 * w)
            if w <= 0 or v.co.z < 1.0: continue
            t = min(max(d / paso - 0.5, ks[0]), ks[-1]); k = int(t); u = dif.get(k, dif[ks[-1]]).lerp(dif.get(k + 1, dif[ks[-1]]), t - k); v.co += u * w
    me.update()


def vestir(cuerpo, conjunto="medieval_hombre", nombre=None, girar_mangas=True):
    """Calza la ropa en coordenadas locales del cuerpo. 'conjunto' es un paquete entero o una lista de (paquete, parte),
    con parte "arriba" (blusa, chaleco, camisa, cinto) o "abajo" (pollera, pantalón): así se combina la parte de arriba
    de un paquete con la de abajo de otro. Devuelve las piezas creadas."""
    if isinstance(conjunto, str): conjunto = [(conjunto, None)]
    dg = bpy.context.evaluated_depsgraph_get()
    cme = cuerpo.evaluated_get(dg).to_mesh()
    vs = [v.co.copy() for v in cme.vertices]
    x0 = sum(p.x for p in vs) / len(vs)
    Sb = _hombro_z(vs, x0)
    cb = [p.y for p in vs if abs(p.z - Sb * 0.80) < 0.02 and abs(p.x - x0) < 0.10]
    yc = (min(cb) + max(cb)) / 2
    brazo = {s: _eje([p for p in vs if s * (p.x - x0) > 0.25 and 0.85 < p.z < Sb - 0.12]) for s in (-1, 1)}
    cintura = Sb * 0.72          # debajo no hay mangas
    piezas = {}
    camisa = cfg = None
    for prenda, parte in conjunto:
        for k, o in _calzar(prenda, parte, x0, yc, Sb, cintura).items(): piezas[(prenda, parte, k)] = o
        c_ = PRENDAS[prenda]; pk = (prenda, parte, c_.get("principal", "shirt"))
        if parte != "abajo" and pk in piezas: camisa, cfg = piezas[pk], c_
    cfg = cfg or PRENDAS[conjunto[0][0]]

    # mangas: giro en 3D alrededor del hombro hasta el eje del brazo del juego (de a poco desde la sisa)
    cintura = Sb * 0.72
    # sin girar_mangas: el cuerpo ya tiene los brazos al ángulo de la prenda (cc_base.py los baja después, con la ropa puesta)
    for sd in ((-1, 1) if girar_mangas and camisa else ()):
        cv = [v.co for v in camisa.data.vertices]
        d_r, a_r = _eje([p for p in cv if sd * (p.x - x0) > 0.30 and cintura < p.z < Sb - 0.12])
        if cfg.get("eje_desde_hombro"):
            # volados del puño cuelgan y engañan al promedio: eje desde el hombro hasta el centro de lo más lejano de la manga
            hombro = Vector((x0 + sd * 0.17, 0, Sb - 0.06))
            pts = [p for p in cv if sd * (p.x - x0) > 0.25 and p.z > cintura]
            hombro.y = sum(p.y for p in pts) / len(pts)
            pts.sort(key=lambda p: (p - hombro).length); k = max(1, len(pts) // 4)
            d_r = (sum(pts[-k:], Vector()) / k - hombro).normalized()
        d_c, a_c = brazo[sd]
        q = d_r.rotation_difference(d_c)
        print("MANGA", sd, "ropa", tuple(round(c, 2) for c in d_r), "brazo", tuple(round(c, 2) for c in d_c), "grados", round(math.degrees(q.angle), 1))
        piv = Vector((x0 + sd * 0.17, a_c.y, Sb - 0.06))
        R = q.to_matrix()
        for v in camisa.data.vertices:
            d = sd * (v.co.x - x0)
            w = min(1.0, max(0.0, (d - 0.13) / 0.12)); w = w * w * (3 - 2 * w)
            wz = min(1.0, max(0.0, (v.co.z - (cintura - 0.10)) / 0.10)); w *= wz * wz * (3 - 2 * wz)
            if w <= 0: continue
            v.co = v.co.lerp(piv + R @ (v.co - piv), w)

    if camisa and cfg.get("centrar"): _centrar_mangas(camisa, vs, x0)
    # empujar afuera del cuerpo lo que quedó adentro (normales recalculadas: la base trae caras invertidas)
    bmc = bmesh.new(); bmc.from_mesh(cme)
    bmesh.ops.recalc_face_normals(bmc, faces=bmc.faces[:])
    arbol = BVHTree.FromBMesh(bmc)
    for clave, o in piezas.items():
        margen = 0.011
        # 1) cuánto hay que correr cada vértice; 2) se suaviza ese corrimiento sobre la tela para que la prenda se ensanche pareja
        #    (si no, la tela se pega a la forma del músculo); 3) empuje final por si algo quedó adentro
        me = o.data
        desp = [Vector() for _ in me.vertices]
        for v in me.vertices:
            loc, n, i, dist = arbol.find_nearest(v.co)
            if loc is None: continue
            h = (v.co - loc).dot(n)
            if h < margen: desp[v.index] = n * (margen - h)
        vecinos = [[] for _ in me.vertices]
        for e in me.edges:
            a_, b_ = e.vertices; vecinos[a_].append(b_); vecinos[b_].append(a_)
        for _ in range(25):
            nuevo = []
            for i, d in enumerate(desp):
                if not vecinos[i]: nuevo.append(d); continue
                prom = sum((desp[j] for j in vecinos[i]), Vector()) / len(vecinos[i])
                nuevo.append(prom if prom.length > d.length else d.lerp(prom, 0.5))
            desp = nuevo
        # capas superpuestas (blusa bajo chaleco): cada vértice toma el corrimiento mayor de lo que tiene a menos de 2,5 cm,
        # así la capa de afuera acompaña a la de adentro y no queda atravesada
        from mathutils.kdtree import KDTree
        kd = KDTree(len(me.vertices))
        for v in me.vertices: kd.insert(v.co, v.index)
        kd.balance()
        desp = [max((desp[j] for co, j, dd in kd.find_range(v.co, 0.025)), key=lambda d: d.length, default=desp[v.index])
                for v in me.vertices]
        for v in me.vertices: v.co = v.co + desp[v.index]
        for v in me.vertices:
            loc, n, i, dist = arbol.find_nearest(v.co)
            if loc is None: continue
            h = (v.co - loc).dot(n)
            if h < margen: v.co = loc + n * margen
        me.update()
    if cfg.get("capas"):
        # Una sola capa de tela: de cada prenda queda solo lo que se ve desde afuera. Para cada cara se tira un rayo desde
        # 1,5 cm afuera (solo capas pegadas; más lejos agarraba la otra pierna o el torso); si antes choca con otra tela (chaleco sobre blusa, cinto sobre camisa, la cara
        # de afuera de la tela gruesa), esa cara está tapada y se borra. Así no queda nada abajo que pueda asomar al animar.
        bms = {k: bmesh.new() for k in piezas}
        verts, polis, quien = [], [], []
        for k, o in piezas.items():
            bm = bms[k]; bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
            base = len(verts); verts += [v.co.copy() for v in bm.verts]
            for f in bm.faces:
                polis.append([base + v.index for v in f.verts]); quien.append((k, f.index))
        toda = BVHTree.FromPolygons(verts, polis)
        borrar = {k: [] for k in piezas}
        for k, bm in bms.items():
            for f in bm.faces:
                c = f.calc_center_median()
                loc, n, i2, dist = arbol.find_nearest(c)
                if loc is None: continue
                hit = toda.ray_cast(c + n * 0.015, -n, 0.016)
                if hit[0] is not None and quien[hit[2]] != (k, f.index) and (hit[0] - c).length > 0.001:
                    borrar[k].append(f)
        for k, o in piezas.items():
            bm = bms[k]
            bmesh.ops.delete(bm, geom=borrar[k], context='FACES')
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
            # toda la tela que queda mira hacia afuera: las caras dadas vuelta se veían como manchas más claras con la luz del juego
            bm.normal_update(); vueltas = 0
            for f in bm.faces:
                loc, n, i2, dist = arbol.find_nearest(f.calc_center_median())
                if loc is not None and f.normal.dot(n) < 0: f.normal_flip(); vueltas += 1
            print("NORMALES", k, "dadas vuelta", vueltas)
            quedan = len(bm.faces); bm.to_mesh(o.data); bm.free()
            print("CAPAS", k, "tapadas borradas", len(borrar[k]), "quedan", quedan)
    bmc.free()
    cuerpo.evaluated_get(dg).to_mesh_clear()

    # reducir para el juego y nombrar como entiende exportar_unity.py
    texturas_usadas = {}          # nombre del material -> archivo de textura (se copian a Unity con ese nombre)

    def material(nombre_mat, textura):
        if nombre_mat in texturas_usadas: return bpy.data.materials[nombre_mat]
        mat = bpy.data.materials.new(nombre_mat); mat.use_nodes = True       # con la textura, para las vistas previas de Blender
        mat.name = nombre_mat
        nt = mat.node_tree; img = nt.nodes.new("ShaderNodeTexImage"); img.image = bpy.data.images.load(textura)
        nt.links.new(img.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"])
        texturas_usadas[mat.name] = textura
        return mat
    creadas = []
    for llave, o in piezas.items():
        prenda, parte, clave = llave; c_ = PRENDAS[prenda]
        lista = c_.get("texturas", {}).get(clave) or [c_["textura"]]
        mats_pieza = [material(SUFIJO[parte] + ("" if i == 0 else str(i + 1)), t) for i, t in enumerate(lista)]
        mat = mats_pieza[0]
        if c_["reduccion"].get(clave, 0.1) < 1.0:
            dec = o.modifiers.new("reducir", 'DECIMATE'); dec.ratio = c_["reduccion"].get(clave, 0.1); dec.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = o
        dg2 = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg2), depsgraph=dg2)
        indices = [p_.material_index for p_ in me.polygons]      # clear() los pone todos en 0
        me.materials.clear()
        for m_ in mats_pieza: me.materials.append(m_)
        for p_, i_ in zip(me.polygons, indices): p_.material_index = min(i_, len(mats_pieza) - 1)
        for p in me.polygons: p.use_smooth = True
        nom = c_["piezas"][clave] if parte != "abajo" else "pollera_ropamed"
        nom = nom.replace("ropamed", SUFIJO[parte])
        nuevo = bpy.data.objects.new(nom, me); bpy.context.collection.objects.link(nuevo)
        bpy.data.objects.remove(o)
        creadas.append(nuevo)
    # la camisa se parte en torso y mangas: las mangas siguen a los brazos, el torso al pecho (ver PERMITIDOS en exportar_unity.py)
    cam = next((o for o in creadas if o.name.startswith("saco_ropamed")), None)
    if cam is None or cfg.get("entera"):          # ropa de juego: va entera, sin separar las mangas
        if nombre: _copiar_texturas(texturas_usadas, nombre)
        return creadas
    mat = cam.data.materials[0]
    bm = bmesh.new(); bm.from_mesh(cam.data)
    es_manga = lambda c: abs(c.x - x0) > 0.19 and c.z > 0.95 * Sb / 1.40      # (las polleras anchas no son mangas)
    mangas = [f for f in bm.faces if es_manga(f.calc_center_median())]
    bm2 = bm.copy()
    bmesh.ops.delete(bm, geom=mangas, context='FACES')
    bmesh.ops.delete(bm2, geom=[f for f in bm2.faces if not es_manga(f.calc_center_median())], context='FACES')
    bm.to_mesh(cam.data); bm.free()
    mm = bpy.data.meshes.new("manga_ropamed"); bm2.to_mesh(mm); bm2.free()
    mm.materials.append(mat)
    om = bpy.data.objects.new("manga_ropamed", mm); bpy.context.collection.objects.link(om); creadas.append(om)
    print("ROPA_TERCEROS", conjunto, {o.name: len(o.data.polygons) for o in creadas})
    if nombre: _copiar_texturas(texturas_usadas, nombre)
    return creadas


def _pixeles(ruta):
    import numpy as np
    im = bpy.data.images.load(ruta, check_existing=False)
    w, h = im.size
    px = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(px)
    bpy.data.images.remove(im)
    return px.reshape(h, w, 4)


def _tejer(textura, destino, tela, repeticiones, contraste, tinte):
    """Suma la trama de una tela real (solo su claro/oscuro) sobre la textura de la prenda, sin perder pliegues ni costuras."""
    import numpy as np
    base, trama = _pixeles(textura), _pixeles(tela)
    luz = trama[:, :, :3].mean(axis=2)
    h, w = base.shape[:2]; th, tw = luz.shape
    f = np.arange(h) * repeticiones * th // h % th; c = np.arange(w) * repeticiones * tw // w % tw
    k = 1.0 + (luz[np.ix_(f, c)] / luz.mean() - 1.0) * contraste
    for i in range(3): base[:, :, i] *= k * tinte[i]
    np.clip(base, 0.0, 1.0, out=base)
    im = bpy.data.images.new("tejida", w, h, alpha=True)
    im.pixels.foreach_set(base.ravel()); im.filepath_raw = destino; im.file_format = 'PNG'; im.save()
    bpy.data.images.remove(im)
    print("TELA", destino.rsplit("/", 1)[-1], tela.rsplit("/", 1)[-1])


def _tela_de(textura):
    for cfg in PRENDAS.values():
        for clave, tela in cfg.get("telas", {}).items():
            if clave in textura.rsplit("/", 1)[-1]: return tela
    return None


def _copiar_texturas(texturas_usadas, nombre, carpeta="D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes"):
    for nombre_mat, textura in texturas_usadas.items():
        destino = f"{carpeta}/{nombre}_{nombre_mat}.png"
        tela = _tela_de(textura)
        if tela and os.path.exists(tela[0]): _tejer(textura, destino, *tela)
        else: shutil.copyfile(textura, destino)
