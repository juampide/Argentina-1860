"""Etapa A del empalme (Blender 4.5 + MPFB 2.0.17): arma la cabeza de UN personaje con Humans y la deja lista para la fábrica.

Uso: blender45 -b -P cabeza.py -- <Nombre> "<dict de cara_epoca>" [<base.blend>]
  base.blend = el .blend que arma pruebas/construir.py (cabeza + todos los peinados y barbas); por defecto humans_epoca.blend.

Salida:
  Assets/Resources/Personajes/<Nombre>_hcabeza.png  piel de la cara, horneada (UV de la cabeza de Humans)
                                         _hojos.png     ojos
                                         _hcabello.png  pelo (la textura de hebras teñida con el color)
                                         _hbarba.png    barba y bigote
  Arte/humans/cabezas/<Nombre>_cabeza.blend  con los objetos hum_cabeza, hum_ojos, hum_cabello, hum_barba, hum_cejas
                                         (la forma de la cara ya aplicada, sin shape keys), en las coordenadas de Humans
                                         (el cuerpo de la fábrica queda a la misma escala: de los ojos a la coronilla miden igual)
La fábrica (Blender 5.3) los incorpora con cabeza_humans.injertar()."""
import sys, os, math, ast, bpy
import numpy as np

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "src"))
RUTA_TEX = "D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes"
SALIDA = os.path.join(AQUI, "cabezas")
BASE_DEF = "D:/Unity/Descargas/terceros/humans_out/humans_epoca.blend"


def srgb_oetf(c):
    c = np.clip(np.asarray(c, float), 0.0, 1.0)
    return np.where(c <= 0.0031308, 12.92 * c, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def hornear(ob, mat, nombre, tam, margen=8):
    """Hornea el color de un material del objeto en una imagen (con su UV) y la guarda en RUTA_TEX."""
    img = bpy.data.images.new(nombre, tam, tam, alpha=False)
    nt = mat.node_tree
    nodo = nt.nodes.new("ShaderNodeTexImage")
    nodo.image = img
    for n in nt.nodes:
        n.select = False
    nodo.select = True
    nt.nodes.active = nodo
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, margin=margen, use_clear=True)
    ruta = f"{RUTA_TEX}/{nombre}.png"
    os.makedirs(RUTA_TEX, exist_ok=True)
    img.filepath_raw = ruta
    img.file_format = 'PNG'
    img.save()
    nt.nodes.remove(nodo)
    return ruta


def textura_teñida(ob_pelo, color_lineal, nombre):
    """Textura de hebras de Humans multiplicada por el color del pelo (el shader del autor hace c = color * hebras.r)."""
    mat = ob_pelo.data.materials[0]
    tex = next(n.image for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image is not None)
    w, h = tex.size
    px = np.empty(w * h * 4, np.float32)
    tex.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    out = np.empty_like(px)
    root = srgb_oetf(color_lineal)
    out[:, :3] = px[:, :3] * root[None, :]
    out[:, 3] = 1.0
    img = bpy.data.images.new(nombre, w, h, alpha=False)
    img.pixels.foreach_set(out.ravel())
    img.filepath_raw = f"{RUTA_TEX}/{nombre}.png"
    img.file_format = 'PNG'
    img.save()
    return img.filepath_raw


def malla_evaluada(ob, nombre, dg, indices_material=None):
    """Copia la malla evaluada (forma de la cara aplicada) como objeto nuevo, sin shape keys, solo con la UV 'UVMap'."""
    import bmesh
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    bm = bmesh.new()
    bm.from_mesh(me)
    if indices_material is not None:
        malos = [f for f in bm.faces if f.material_index not in indices_material]
        bmesh.ops.delete(bm, geom=malos, context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    for capa in list(bm.loops.layers.uv.keys()):
        if capa != "UVMap":
            bm.loops.layers.uv.remove(bm.loops.layers.uv[capa])
    bm.to_mesh(me)
    bm.free()
    me.name = nombre
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new(nombre, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def unir(objs, nombre, dg):
    """Une varias mallas evaluadas en un solo objeto."""
    import bmesh
    bm = bmesh.new()
    for ob in objs:
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    for capa in list(bm.loops.layers.uv.keys()):
        if capa != "UVMap":
            bm.loops.layers.uv.remove(bm.loops.layers.uv[capa])
    res = bpy.data.meshes.new(nombre)
    bm.to_mesh(res)
    bm.free()
    for p in res.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new(nombre, res)
    bpy.context.scene.collection.objects.link(o)
    return o


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    nombre = args[0]
    spec = eval(args[1], {"__builtins__": {}}, {"dict": dict})      # "dict(seed=3, anc=(0.05, 0.1, 0.85), ...)"
    base = args[2] if len(args) > 2 else BASE_DEF
    bpy.ops.wm.open_mainfile(filepath=base)
    import hum_build, hum_faces, hum_epoca
    sc = hum_build.scene()
    bpy.context.window.scene = sc
    head = bpy.data.objects["Head"]
    face = hum_epoca.cara_epoca(**spec)
    hum_epoca.aplicar(head, face)
    bpy.context.view_layer.update()

    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 4
    sc.cycles.device = 'CPU'
    mat_piel, mat_ojo = head.data.materials[0], head.data.materials[1]
    # horneado del color con la forma de la cara ya aplicada (los materiales leen las propiedades del objeto Head)
    r_piel = hornear(head, mat_piel, f"{nombre}_hcabeza", 2048)
    r_ojo = hornear(head, mat_ojo, f"{nombre}_hojos", 512)

    dg = bpy.context.evaluated_depsgraph_get()
    visibles = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_render and not o.hide_get()]
    pelos = [o for o in visibles if o.name.startswith("Hair_")]
    barbas = [o for o in visibles if o.name.startswith("Beard_")]
    cejas = [o for o in visibles if o.name.startswith("Brows_")]

    nuevos = [malla_evaluada(head, "hum_cabeza", dg, {0}), malla_evaluada(head, "hum_ojos", dg, {1})]
    if pelos:
        nuevos.append(unir(pelos, "hum_cabello", dg))
        textura_teñida(pelos[0], face["hair_colors"]["root"], f"{nombre}_hcabello")
    if barbas:
        nuevos.append(unir(barbas, "hum_barba", dg))
        textura_teñida(barbas[0], face["beard_colors"]["root"], f"{nombre}_hbarba")
    if cejas:
        nuevos.append(unir(cejas, "hum_cejas", dg))
    # datos para la fábrica: color de la piel (para el cuello liso) y del pelo de las cejas
    tono = face["props"]["tone"]
    nuevos[0]["tono_srgb"] = [float(v) for v in srgb_oetf(tono)]
    nuevos[0]["cejas_srgb"] = [float(v) for v in srgb_oetf(face["brow_colors"]["root"])]

    # el .blend de salida lleva solo los objetos nuevos
    for o in list(bpy.data.objects):
        if o not in nuevos:
            bpy.data.objects.remove(o, do_unlink=True)
    os.makedirs(SALIDA, exist_ok=True)
    destino = os.path.join(SALIDA, f"{nombre}_cabeza.blend")
    bpy.ops.wm.save_as_mainfile(filepath=destino, compress=True)
    print("CABEZA_OK", destino, r_piel, r_ojo)


main()
