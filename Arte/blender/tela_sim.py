"""Ropa simulada: reemplaza los tubos lisos de civil.py por tela que cae con su peso (simulación de tela de Blender).
Cada pieza se ablanda (sin las ondas dibujadas), se agranda donde la tela sobra, se fija donde la prenda se sujeta
(cintura, hombros, puños, tobillos) y se deja caer sobre el cuerpo. La malla resultante vuelve al mismo objeto, con el mismo
nombre y material, así exportar_unity.py la pesa y la reparte en huesos como antes.
Base: la prueba de la levita (tela3) que Juan aprobó el 2026-12-01.
Uso desde fabrica.py: preset con simular=True, o el argumento --simular."""
import math, bpy, bmesh
from mathutils import Vector


def _sin_ondas(ob):
    """Quita los pliegues dibujados por código: el loft ya los horneó, así que se suaviza la malla hacia su elipse."""
    for m in ob.modifiers:
        if m.type == 'SOLIDIFY':
            m.show_viewport = False; m.show_render = False
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg)
    bm = bmesh.new(); bm.from_mesh(me)
    for _ in range(6):
        bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=False)
    bm.to_mesh(me); bm.free()
    return me


def _simular(ob, fijar, holgura=None, cuadros=90, rigidez=10.0, masa=0.3, colision=0.006, sc=None):
    """fijar(co) -> peso de sujeción 0..1; holgura(v, cx, cy): agranda la pieza donde sobra tela antes de dejarla caer."""
    sc = sc or bpy.context.scene
    me = _sin_ondas(ob)
    bm = bmesh.new(); bm.from_mesh(me)
    if holgura:
        cx = sum(v.co.x for v in bm.verts) / len(bm.verts); cy = sum(v.co.y for v in bm.verts) / len(bm.verts)
        for v in bm.verts: holgura(v, cx, cy)
    bm.to_mesh(me); bm.free()
    sim = bpy.data.objects.new(ob.name + "_sim", me); sc.collection.objects.link(sim); sim.matrix_world = ob.matrix_world
    g = sim.vertex_groups.new(name="pin")
    for v in sim.data.vertices:
        w = fijar(v.co)
        if w > 0: g.add([v.index], min(1.0, w), 'REPLACE')
    cl = sim.modifiers.new("Cloth", 'CLOTH'); s = cl.settings
    s.quality = 10; s.mass = masa; s.tension_stiffness = 40; s.compression_stiffness = 40; s.shear_stiffness = 25; s.bending_stiffness = rigidez
    s.air_damping = 1.0; s.vertex_group_mass = "pin"; s.pin_stiffness = 1.0
    cs = cl.collision_settings; cs.use_collision = True; cs.distance_min = colision; cs.collision_quality = 4; cs.use_self_collision = False
    cl.point_cache.frame_start = 1; cl.point_cache.frame_end = cuadros
    sc.frame_start = 1; sc.frame_end = cuadros
    for f in range(1, cuadros + 1): sc.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    fin = bpy.data.meshes.new_from_object(sim.evaluated_get(dg), depsgraph=dg)
    bpy.data.objects.remove(sim)
    sc.frame_set(1)
    # vuelve al objeto original: mismo nombre, material y grosor
    mats = list(ob.data.materials)
    fin.materials.clear()
    for m in mats: fin.materials.append(m)
    for p in fin.polygons: p.use_smooth = True
    ob.data = fin
    for m in list(ob.modifiers):
        if m.type == 'SOLIDIFY':
            m.show_viewport = True; m.show_render = True
        else:
            ob.modifiers.remove(m)          # la subdivisión ya está horneada en la malla simulada
    return ob


def _radial(k_de_z):
    """Holgura que agranda la sección alrededor del centro de la pieza según la altura."""
    def f(v, cx, cy):
        k = k_de_z(v.co.z)
        v.co.x = cx + (v.co.x - cx) * k; v.co.y = cy + (v.co.y - cy) * k
    return f


def _banda(z, z0, z1, borde=0.012):
    """1 dentro de [z0, z1], cae a 0 en 'borde' metros fuera."""
    if z0 <= z <= z1: return 1.0
    d = (z0 - z) if z < z0 else (z - z1)
    return max(0.0, 1.0 - d / borde)


def preparar_colisiones(cuerpo, piso_z=0.012):
    if not any(m.type == 'COLLISION' for m in cuerpo.modifiers):
        cuerpo.modifiers.new("col", 'COLLISION')
    cuerpo.collision.thickness_outer = 0.004
    bpy.ops.mesh.primitive_plane_add(size=4, location=(cuerpo.matrix_world.translation.x, cuerpo.matrix_world.translation.y, piso_z))
    piso = bpy.context.active_object; piso.name = "piso_colision_sim"; piso.modifiers.new("col", 'COLLISION')
    piso.hide_render = True
    return piso


def simular_civil(cuerpo, nuevos, estilo):
    """nuevos: objetos que creó vestir_civil. Por ahora: peón y paisano (bombacha, camisa y mangas)."""
    if estilo not in ("peon", "paisano"):
        print("tela_sim: estilo sin simulación todavía:", estilo); return
    piso = preparar_colisiones(cuerpo)
    piezas = lambda pref: [o for o in nuevos if o.type == 'MESH' and o.name.startswith(pref)]
    # la faja (o el cinto) también sujeta: la camisa y la bombacha chocan con ella
    for o in piezas("faja"):
        c = o.modifiers.new("col", 'COLLISION'); o.collision.thickness_outer = 0.003

    # bombacha: sujeta a la cintura (bajo la faja) y fruncida al tobillo; sobra tela en muslo y pantorrilla, que cae en pliegues
    for o in piezas("pierna"):
        zs = [v.co.z for v in o.data.vertices]; zmax, zmin = max(zs), min(zs)
        _simular(o, lambda c, a=zmax, b=zmin: 1.0 if c.z > a - 0.06 else (0.85 if c.z < b + 0.025 else 0.0),
                 holgura=_radial(lambda z: 1.0 + 0.10 * math.exp(-((z - 0.42) / 0.16) ** 2)), cuadros=80, rigidez=6.0)
    for o in piezas("cadera"):
        zmax = max(v.co.z for v in o.data.vertices)
        _simular(o, lambda c, a=zmax: 1.0 if c.z > a - 0.05 else 0.0, cuadros=60, rigidez=8.0)

    # camisa: fija en hombros y cuello, metida en la faja (z 0.98); blusea entre la faja y el pecho
    for o in piezas("saco"):
        _simular(o, lambda c: 1.0 if c.z > 1.33 else _banda(c.z, 0.0, 1.0, 0.02),
                 holgura=_radial(lambda z: 1.0 + 0.11 * math.exp(-((z - 1.10) / 0.09) ** 2)), cuadros=70, rigidez=5.0, masa=0.2)
    # mangas: fijas al hombro y al puño, sueltas en el medio (en pose A la tela cuelga hacia abajo del brazo)
    for o in piezas("manga"):
        zs = [v.co.z for v in o.data.vertices]; zmax, zmin = max(zs), min(zs)
        _simular(o, lambda c, a=zmax, b=zmin: 1.0 if c.z > a - 0.07 else (1.0 if c.z < b + 0.03 else 0.0),
                 holgura=_radial(lambda z, a=zmax, b=zmin: 1.0 + 0.12 * math.sin(math.pi * min(1.0, max(0.0, (z - b) / max(0.01, a - b))))), cuadros=60, rigidez=4.0, masa=0.15)
    for o in piezas("faja"):
        for m in list(o.modifiers):
            if m.type == 'COLLISION': o.modifiers.remove(m)
    bpy.data.objects.remove(piso)
    for m in list(cuerpo.modifiers):
        if m.type == 'COLLISION': cuerpo.modifiers.remove(m)
