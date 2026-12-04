"""Etapa B del empalme: incorpora al cuerpo de la fábrica la cabeza hecha con Humans (Arte/humans/cabeza.py, Blender 4.5).

injertar(cuerpo, nombre, oL, oR, z_corte) trae los objetos hum_cabeza, hum_ojos, hum_cabello, hum_barba y hum_cejas del .blend de la cabeza,
los alinea por los ojos (cuerpo y cabeza miden igual de los ojos a la coronilla: escala 1), esconde la cabeza vieja del cuerpo
(un modificador Mask corta por encima de z_corte) y los ojos viejos. Devuelve dict con el tono de piel y el color de cejas."""
import bpy, os
from mathutils import Vector

CABEZAS = "D:/Claude Code/Rol Buenos Aires/Arte/humans/cabezas"


def injertar(cuerpo, nombre, oL, oR, z_corte=1.436, dy=0.0, dz=0.0, mascara=False):
    ruta = f"{CABEZAS}/{nombre}_cabeza.blend"
    with bpy.data.libraries.load(ruta, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith("hum_")]
    objs = [o for o in dst.objects if o is not None]
    for o in objs:
        bpy.context.scene.collection.objects.link(o)
    ojos = next(o for o in objs if o.name.startswith("hum_ojos"))
    # centro de los dos globos oculares en el espacio de la cabeza
    pts = [v.co for v in ojos.data.vertices]
    e_h = sum(pts, Vector()) / len(pts)
    e_c = (oL.matrix_world.translation + oR.matrix_world.translation) / 2          # ojo del cuerpo, en el mundo
    desp = e_c - e_h + Vector((0.0, dy, dz))
    for o in objs:
        o.location = desp
    cab0 = next(o for o in objs if o.name.startswith("hum_cabeza"))
    alargar_cuello(cab0, (z_corte - 0.045) - desp.z)
    # el cuerpo sin la cabeza vieja: al exportar, exportar_unity corta en z_corte y tapa el cuello (CORTE_CABEZA).
    # mascara=True: además la esconde en la vista previa de Blender con un modificador Mask (corte irregular, solo para mirar).
    import exportar_unity
    exportar_unity.CORTE_CABEZA = z_corte
    exportar_unity.EXPRESIONES = False
    exportar_unity.PIEL_OCULTA_Z = z_corte + 0.012      # toda la piel lisa del cuello se descarta: el cuello es de la cabeza (sin costura)
    if mascara:
        vg = cuerpo.vertex_groups.get("cabeza_hum") or cuerpo.vertex_groups.new(name="cabeza_hum")
        vg.add([v.index for v in cuerpo.data.vertices if v.co.z > z_corte], 1.0, 'REPLACE')
        mod = cuerpo.modifiers.new("sin_cabeza", 'MASK')
        mod.vertex_group = "cabeza_hum"
        mod.invert_vertex_group = True
        mod.threshold = 0.5
    for o in (oL, oR):
        o.hide_render = True
        o.hide_viewport = True
    bpy.context.view_layer.update()
    cab = next(o for o in objs if o.name.startswith("hum_cabeza"))
    return dict(tono=tuple(cab.get("tono_srgb", (0.8, 0.6, 0.5))), cejas=tuple(cab.get("cejas_srgb", (0.1, 0.07, 0.05))), objetos=objs)


def alargar_cuello(cab, z_destino):
    """El borde inferior del cuello de Humans está inclinado (más alto atrás). Se prolonga hacia abajo hasta un plano parejo
    (z_destino, en coordenadas de la cabeza), conservando la UV, para que se meta dentro del cuello de la ropa."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(cab.data)
    uvl = bm.loops.layers.uv.active
    # lazos de borde abierto
    bordes = [e for e in bm.edges if e.is_boundary]
    vistos, lazos = set(), []
    adj = {}
    for e in bordes:
        for v in e.verts:
            adj.setdefault(v.index, []).append(e)
    for e in bordes:
        if e.index in vistos:
            continue
        pila, comp = [e], []
        vistos.add(e.index)
        while pila:
            x = pila.pop()
            comp.append(x)
            for v in x.verts:
                for y in adj[v.index]:
                    if y.index not in vistos:
                        vistos.add(y.index)
                        pila.append(y)
        lazos.append(comp)
    def zmedio(comp):
        vs = {v.index: v for e in comp for v in e.verts}
        return sum(v.co.z for v in vs.values()) / len(vs), len(vs)
    cuello = min((c for c in lazos if zmedio(c)[1] >= 16), key=lambda c: zmedio(c)[0])
    # UV por arista: cada arista del borde recuerda la UV de SU cara (así la costura de la nuca no se estira)
    uv_arista = {}
    for e in cuello:
        f = e.link_faces[0]
        uv_arista[e.index] = {tuple(round(c, 6) for c in lp.vert.co): lp[uvl].uv.copy() for lp in f.loops if lp.vert in e.verts}
    res = bmesh.ops.extrude_edge_only(bm, edges=cuello)
    nuevos = {v for v in res["geom"] if isinstance(v, bmesh.types.BMVert)}
    antiguos = {tuple(round(c, 6) for c in v.co): None for e in cuello for v in e.verts}
    for f in [g for g in res["geom"] if isinstance(g, bmesh.types.BMFace)]:
        # la arista vieja de esta cara: la que sigue en el lazo original
        vs_viejos = [lp.vert for lp in f.loops if tuple(round(c, 6) for c in lp.vert.co) in antiguos and lp.vert not in nuevos]
        mapa = {}
        for e in cuello:
            if all(v in vs_viejos for v in e.verts):
                mapa = uv_arista[e.index]
                break
        for lp in f.loops:
            # un vértice nuevo copia la UV del vértice viejo que está justo encima (mismo x,y)
            pos = tuple(round(c, 6) for c in lp.vert.co)
            if pos in mapa:
                lp[uvl].uv = mapa[pos]
            else:
                for k, uv in mapa.items():
                    if abs(k[0] - lp.vert.co.x) < 1e-5 and abs(k[1] - lp.vert.co.y) < 1e-5:
                        lp[uvl].uv = uv
    for v in nuevos:
        v.co.z = min(v.co.z, z_destino)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(cab.data)
    bm.free()


def material_vista(objs, nombre):
    """Materiales con las texturas horneadas, solo para la vista previa de Blender (en Unity los pone MaterialesBlender)."""
    RT = "D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes"
    mapa = {"hum_cabeza": "hcabeza", "hum_ojos": "hojos", "hum_cabello": "hcabello", "hum_barba": "hbarba"}
    for o in objs:
        base = o.name.split(".")[0]
        suf = mapa.get(base)
        m = bpy.data.materials.new(f"vista_{base}")
        m.use_nodes = True
        p = m.node_tree.nodes["Principled BSDF"]
        ruta = f"{RT}/{nombre}_{suf}.png" if suf else None
        if ruta and os.path.exists(ruta):
            t = m.node_tree.nodes.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(ruta)
            m.node_tree.links.new(t.outputs["Color"], p.inputs["Base Color"])
        else:
            c = o.get("cejas_srgb") or (0.1, 0.07, 0.05)
            p.inputs["Base Color"].default_value = (c[0] ** 2.2, c[1] ** 2.2, c[2] ** 2.2, 1)
        p.inputs["Roughness"].default_value = 0.6
        o.data.materials.clear()
        o.data.materials.append(m)


BLENDER45 = "D:/Unity/Descargas/terceros/blender45/blender-4.5.17-windows-x64/blender.exe"
CABEZA_PY = "D:/Claude Code/Rol Buenos Aires/Arte/humans/cabeza.py"


def generar(nombre, spec):
    """Etapa A: llama a Blender 4.5 (con MPFB) para armar la cabeza de este personaje. spec: dict de hum_epoca.cara_epoca."""
    import subprocess
    sp = "dict(" + ", ".join(f"{k}={v!r}" for k, v in spec.items()) + ")"
    r = subprocess.run([BLENDER45, "-b", "-P", CABEZA_PY, "--", nombre, sp], capture_output=True, text=True)
    if "CABEZA_OK" not in r.stdout:
        raise RuntimeError("falló la cabeza de Humans: " + r.stdout[-1500:] + r.stderr[-800:])
    return os.path.join(CABEZAS, f"{nombre}_cabeza.blend")


def vista_previa(cuerpo, info, nombre, z_corte=1.436):
    """Para el render de la fábrica: texturas en la cabeza nueva, piel lisa en el cuerpo y la cabeza vieja escondida con una máscara.
    Hacerlo DESPUÉS de exportar (la máscara deja un corte irregular que el exportador no necesita)."""
    material_vista(info["objetos"], nombre)
    tn = info["tono"]
    mp = bpy.data.materials.new("piel_lisa")
    mp.use_nodes = True
    p = mp.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (tn[0] ** 2.2, tn[1] ** 2.2, tn[2] ** 2.2, 1)
    p.inputs["Roughness"].default_value = 0.6
    cuerpo.data.materials.clear()
    cuerpo.data.materials.append(mp)
    vg = cuerpo.vertex_groups.get("cabeza_hum") or cuerpo.vertex_groups.new(name="cabeza_hum")
    # como en el exportador: la piel del cuello y del pecho se descarta (la ropa la tapa), así no asoma el borde irregular del cuerpo
    vg.add([v.index for v in cuerpo.data.vertices if v.co.z > z_corte or (v.co.z > 1.20 and abs(v.co.x) < 0.14)], 1.0, 'REPLACE')
    mod = cuerpo.modifiers.new("sin_cabeza", 'MASK')
    mod.vertex_group = "cabeza_hum"
    mod.invert_vertex_group = True
    mod.threshold = 0.5
