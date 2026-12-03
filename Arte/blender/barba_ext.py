"""Barba de una malla libre (MakeHuman, pack bodyparts05, CC0) ajustada a la cabeza del personaje. La forma de la barba la da la transparencia de su textura,
así que se conserva la imagen con su canal alfa, teñida con el color del pelo; en Unity se dibuja con corte por alfa (_Corte del shader del personaje).
Las mallas vienen en decímetros, con el frente hacia -Y y Z arriba (igual que nuestros cuerpos)."""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector
from pelo2 import malla_cabeza

BASE = "D:/Unity/Descargas/barbas/extraido/clothes/"
ESTILOS = {
    "sigmund": ("grinsegold_beard_sigmund_wip/beard_sigmund.obj", "grinsegold_beard_sigmund_wip/Material_Diffuse_Color1_d.png"),
    "viking": ("rehmanpolanski_beard_viking/beardviking.obj", "rehmanpolanski_beard_viking/BeardViking.png"),
    "scruffy": ("wdg_scruffy_beard/scruffy_beard.obj", "wdg_scruffy_beard/beard2_texture-SMUDGE2.png"),
    "faun": ("culturalibre_faun_beard/faun_beard.obj", "culturalibre_faun_beard/brown.png"),
}


def _textura_teñida(ruta_origen, color, ruta_salida):
    im = bpy.data.images.load(ruta_origen)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], 4)
    lum = a[..., :3].mean(axis=2)
    media = max(1e-4, float((lum * a[..., 3]).sum() / max(1e-4, a[..., 3].sum())))
    k = np.clip(lum / media, 0.25, 2.2)[..., None]               # el dibujo de mechones, normalizado, con el color del pelo
    col_srgb = np.power(np.clip(np.array(color, dtype=np.float32), 1e-4, 1), 1 / 2.2)
    rgb = np.clip(col_srgb[None, None, :] * k, 0, 1)
    out = np.concatenate([rgb, a[..., 3:4]], axis=2)
    ni = bpy.data.images.new("barba_teñida", im.size[0], im.size[1], alpha=True)
    ni.pixels = out.flatten().tolist()
    os.makedirs(os.path.dirname(ruta_salida), exist_ok=True)
    ni.filepath_raw = ruta_salida; ni.file_format = 'PNG'; ni.save()
    return ni


def colocar(cuerpo, loc, estilo, color_pelo, ruta_png, desplazamiento_z=0.0, escala=1.0):
    """color_pelo: rgb (0-1, como el color del pelo del preset). Devuelve el objeto de la barba."""
    obj_ruta, tex_ruta = ESTILOS[estilo]
    previos = set(bpy.data.objects)
    bpy.ops.wm.obj_import(filepath=BASE + obj_ruta)
    o = [x for x in bpy.data.objects if x not in previos and x.type == 'MESH'][0]
    o.name = "barba"
    for c in list(o.users_collection): c.objects.unlink(o)          # la colección activa del paquete puede estar oculta al renderizar: va con el cuerpo
    cuerpo.users_collection[0].objects.link(o)
    me = o.data
    for v in me.vertices:
        v.co = v.co * 0.1                                         # decímetros a metros
    vs = [v.co.copy() for v in me.vertices]
    bx = (min(v.x for v in vs), max(v.x for v in vs)); by = (min(v.y for v in vs), max(v.y for v in vs)); bz = (min(v.z for v in vs), max(v.z for v in vs))

    # medidas de la cabeza del personaje (zona de la boca y la mandíbula)
    bm0 = malla_cabeza(cuerpo, loc.z - 0.26)
    jaw = [v.co for v in bm0.verts if loc.z - 0.115 < v.co.z < loc.z - 0.065]
    ancho = (max(p.x for p in jaw) - min(p.x for p in jaw)) if jaw else 0.14
    frente = [v.co.y for v in bm0.verts if abs(v.co.x) < 0.02 and loc.z - 0.095 < v.co.z < loc.z - 0.05]
    y_frente = min(frente) if frente else loc.y - 0.08
    s = (ancho + 0.012) / max(1e-4, bx[1] - bx[0]) * escala
    # ubicación: centrada en x; la parte de arriba de la barba (patillas) un poco bajo el nivel de los ojos; el frente apoyado en la cara
    cx = (bx[0] + bx[1]) / 2
    for v in me.vertices:
        p = v.co
        v.co = Vector(((p.x - cx) * s + loc.x, (p.y - by[0]) * s + (y_frente - 0.003), (p.z - bz[1]) * s + (loc.z - 0.040 + desplazamiento_z)))
    # se pega a la cabeza: cada vértice va al punto más cercano de la superficie, unos milímetros por encima
    from mathutils.bvhtree import BVHTree
    arbol = BVHTree.FromBMesh(bm0)
    for v in me.vertices:
        hit = arbol.find_nearest(v.co)
        if hit[0] is not None:
            v.co = hit[0] + hit[1] * 0.0035
    bm0.free()
    for p in me.polygons: p.use_smooth = True
    o.matrix_world = cuerpo.matrix_world          # las coordenadas de arriba son locales del cuerpo

    vv = [v.co for v in me.vertices]
    print("BARBA bbox x", round(min(p.x for p in vv),3), round(max(p.x for p in vv),3), "y", round(min(p.y for p in vv),3), round(max(p.y for p in vv),3), "z", round(min(p.z for p in vv),3), round(max(p.z for p in vv),3), "| ojos", tuple(round(c,3) for c in loc), "ancho mandibula", round(ancho,3), "y_frente", round(y_frente,3), "escala", round(s,3), "loc obj", tuple(round(c,3) for c in o.location), "mw", tuple(round(c,3) for c in o.matrix_world.translation))
    print("BARBA coleccion", [c.name for c in o.users_collection], "hide_render", o.hide_render, "hide_viewport", o.hide_viewport, "visible", o.visible_get(), "cuerpo en", [c.name for c in cuerpo.users_collection], "ctx", bpy.context.collection.name, "parent", o.parent)
    print("BARBA polys", len(me.polygons), "verts", len(me.vertices), "dims", tuple(round(d,3) for d in o.dimensions), "mods", [m.type for m in o.modifiers], "en escena", o.name in bpy.context.scene.objects, "uv", len(me.uv_layers))
    # material: textura teñida con alfa
    img = _textura_teñida(BASE + tex_ruta, color_pelo, ruta_png)
    m = bpy.data.materials.new("barba_ext"); m.use_nodes = True
    nt = m.node_tree; pr = nt.nodes["Principled BSDF"]
    tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = img
    nt.links.new(tx.outputs["Color"], pr.inputs["Base Color"]); nt.links.new(tx.outputs["Alpha"], pr.inputs["Alpha"])
    pr.inputs["Roughness"].default_value = 0.6
    try: m.blend_method = 'HASHED'
    except Exception: pass
    if os.environ.get("BARBA_DEBUG") == "rojo":
        pr.inputs["Base Color"].default_value = (1, 0, 0, 1)
        for l in list(nt.links): nt.links.remove(l)
    o.data.materials.clear(); o.data.materials.append(m)
    if os.environ.get("BARBA_DEBUG"):
        bpy.context.view_layer.update()
        wv = [o.matrix_world @ v.co for v in me.vertices]
        print("BARBA mundo", [round(min(p[i] for p in wv),3) for i in range(3)], [round(max(p[i] for p in wv),3) for i in range(3)], "escala obj", tuple(o.scale), "cuerpo mw", [tuple(round(c,3) for c in r) for r in cuerpo.matrix_world])
        from lib import escena, luces, camara, render
        bpy.context.view_layer.update()
        escena()
        c = cuerpo.matrix_world @ Vector((loc.x, loc.y - 0.05, loc.z - 0.06))
        luces(centro=tuple(c), escala=0.4)
        dx = 0.0 if os.environ.get("BARBA_CAM") == "frente" else 0.25
        cam = camara((c.x + dx, c.y - 0.45, c.z + 0.05), tuple(c), 60)
        render(os.environ.get("BARBA_SALIDA", "D:/Unity/blender/_barba_debug.png"), cam, 500, 500, 8)
    return o
