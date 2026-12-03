"""Calzado de MakeHuman (CC0, paquete "MakeHuman system assets") adaptado a los pies de la fábrica de personajes.

Origen: https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip (clothes/shoesNN/), CC0.
Carpeta de trabajo: D:/Unity/Descargas/terceros/mh_system/x/clothes. Cada modelo es un par (los dos pies en un solo obj, en decímetros) y trae medias:
las medias se descartan mirando el color de la textura (blancas) y el resto se escala al largo del pie, se apoya en el suelo y se pone en su lugar.

colocar(cuerpo, nombre, modelo, color, alto_caña): crea los objetos zapato_der / zapato_izq (el exportador los ata al hueso Foot_R / Foot_L) y la textura
Assets/Resources/Personajes/<nombre>_calzado.png teñida con `color` (multiplicador RGB). Devuelve la lista de objetos."""
import bpy, bmesh, os, math
import numpy as np
from mathutils import Vector

RAIZ = "D:/Unity/Descargas/terceros/mh_system/x/clothes"
RUTA_TEX = "D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes"
CLAVES_VIEJAS = ("cana", "empeine", "puntera", "suela", "tacon", "zapato")
# huella del pie de la base (coordenadas del cuerpo): dedo, talón, centro en x de cada pie, suela
PIE_Y0, PIE_Y1, PIE_X, PIE_Z = -0.161, 0.117, 0.187, -0.003
CORTE_TOBILLO = {"bota": 0.085, "botin": 0.075, "zapato": 0.075}      # altura (sobre la suela) a la que se corta el zapato
MODELOS = {"bota": "shoes03", "botin": "shoes01", "zapato": "shoes04"}


def quitar_viejos(previos):
    """Borra el calzado viejo (tubos y esferas) que armó la ropa."""
    for o in list(set(bpy.data.objects) - previos):
        if any(k in o.name for k in CLAVES_VIEJAS):
            bpy.data.objects.remove(o, do_unlink=True)


def _cargar(modelo):
    antes = set(bpy.data.objects)
    bpy.ops.wm.obj_import(filepath=f"{RAIZ}/{modelo}/{modelo}.obj")
    ob = next(iter(set(bpy.data.objects) - antes))
    ob.scale = (0.1, 0.1, 0.1)           # decímetros -> metros
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return ob


def _sin_medias(ob, modelo):
    """Quita las caras de color casi blanco (las medias) de la textura."""
    img = bpy.data.images.load(f"{RAIZ}/{modelo}/{modelo}_diffuse.png")
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    uv = bm.loops.layers.uv.active
    malas = []
    for f in bm.faces:
        u = sum(lp[uv].uv.x for lp in f.loops) / len(f.loops)
        v = sum(lp[uv].uv.y for lp in f.loops) / len(f.loops)
        c = px[min(h - 1, max(0, int(v * h))), min(w - 1, max(0, int(u * w))), :3]
        if c.min() > 0.55 and (c.max() - c.min()) < 0.18:
            malas.append(f)
    bmesh.ops.delete(bm, geom=malas, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(ob.data)
    bm.free()
    bpy.data.images.remove(img)


def _tenir_textura(modelo, nombre, color):
    img = bpy.data.images.load(f"{RAIZ}/{modelo}/{modelo}_diffuse.png")
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    lum = (px[:, 0] * 0.3 + px[:, 1] * 0.59 + px[:, 2] * 0.11)[:, None]
    # cuero de época: se conserva la luminosidad (costuras, desgaste) y se pasa al color pedido
    px[:, :3] = np.clip(lum / max(1e-4, float(lum.mean())) * np.asarray(color, np.float32)[None, :], 0, 1)
    out = bpy.data.images.new(f"{nombre}_calzado", w, h, alpha=False)
    out.pixels.foreach_set(px.ravel())
    os.makedirs(RUTA_TEX, exist_ok=True)
    out.filepath_raw = f"{RUTA_TEX}/{nombre}_calzado.png"
    out.file_format = 'PNG'
    out.save()
    return out


def colocar(cuerpo, nombre, tipo="bota", color=(0.16, 0.11, 0.08), alto_cana=None, piernas=()):
    """tipo: 'bota' | 'botin' | 'zapato'. alto_cana: si se da (m), estira la caña de la bota hasta esa altura (botas altas de montar)."""
    modelo = MODELOS[tipo]
    par = _cargar(modelo)
    _sin_medias(par, modelo)
    _tenir_textura(modelo, nombre, color)
    mat = bpy.data.materials.new(f"{nombre}_calzado")
    mat.use_nodes = True
    # separa el par en dos pies por el signo de x
    bm = bmesh.new()
    bm.from_mesh(par.data)
    cx = sum(v.co.x for v in bm.verts) / len(bm.verts)
    objs = []
    for lado, nom in ((1, "zapato_der"), (-1, "zapato_izq")):
        b2 = bm.copy()
        b2.verts.ensure_lookup_table()
        malos = [f for f in b2.faces if (sum(v.co.x for v in f.verts) / len(f.verts) - cx) * lado < 0]
        bmesh.ops.delete(b2, geom=malos, context='FACES')
        bmesh.ops.delete(b2, geom=[v for v in b2.verts if not v.link_faces], context='VERTS')
        P = np.array([v.co[:] for v in b2.verts])
        # punta hacia -y: la caña (zona alta) queda del lado del talón; si no, se gira 180° alrededor de z
        alta = P[P[:, 2] > np.percentile(P[:, 2], 85)]
        if alta[:, 1].mean() < P[:, 1].mean():
            for v in b2.verts:
                v.co.x = 2 * (P[:, 0].min() + P[:, 0].max()) / 2 - v.co.x
                v.co.y = 2 * (P[:, 1].min() + P[:, 1].max()) / 2 - v.co.y
            P = np.array([v.co[:] for v in b2.verts])
        largo = P[:, 1].max() - P[:, 1].min()
        k = (PIE_Y1 - PIE_Y0) / largo
        cxm = (P[:, 0].min() + P[:, 0].max()) / 2
        for v in b2.verts:
            v.co.x = lado * PIE_X + (v.co.x - cxm) * k
            v.co.y = PIE_Y0 + (v.co.y - P[:, 1].min()) * k
            v.co.z = PIE_Z + (v.co.z - P[:, 2].min()) * k
        if not alto_cana:
            # el zapato NO se deforma: se traslada entero en x e y para que su caña quede centrada bajo la pierna del pantalón
            cx_p, cy_p = None, None
            # el borde de abajo del pantalón (sea largo hasta el tobillo o corto hasta la rodilla): ahí tiene que quedar centrada la boca de la bota
            pv_lado = [v.co for pg in piernas for v in pg.data.vertices if lado * v.co.x > 0.0]
            if len(pv_lado) > 4:
                zmin = min(c.z for c in pv_lado)
                aro = [c for c in pv_lado if c.z < zmin + 0.02]
                cx_p = sum(c.x for c in aro) / len(aro); cy_p = sum(c.y for c in aro) / len(aro)
            if cx_p is not None:
                zc = max(v.co.z for v in b2.verts) - 0.03     # la boca de la bota
                sh = [v.co for v in b2.verts if v.co.z > zc]
                if sh:
                    dx = cx_p - sum(c.x for c in sh) / len(sh)
                    dy = cy_p - sum(c.y for c in sh) / len(sh)
                    for v in b2.verts:
                        v.co.x += dx
                        v.co.y += dy
                    # que la caña quede toda dentro de la pierna (si es más profunda, se corre hacia adelante lo justo)
                    pv = aro
                    sh2 = [v.co for v in b2.verts if v.co.z > zc]
                    if pv and sh2:
                        exceso = max(c.y for c in sh2) - (max(c.y for c in pv) - 0.012)
                        if exceso > 0:
                            for v in b2.verts:
                                v.co.y -= exceso
        if alto_cana:
            zt = max(v.co.z for v in b2.verts)
            za = PIE_Z + 0.09
            f = (alto_cana - za) / max(1e-6, zt - za)
            for v in b2.verts:
                if v.co.z > za:
                    v.co.z = za + (v.co.z - za) * f
        # pantorrilla: el pantalón corto deja un hueco entre su borde y la boca de la bota (la piel del cuerpo se descarta); se tapa con un tubo de piel
        pv_l = [v.co for pg in piernas for v in pg.data.vertices if lado * v.co.x > 0.0]
        tope = max(v.co.z for v in b2.verts)
        if len(pv_l) > 4:
            zh = min(c.z for c in pv_l)
            if zh > tope - 0.10:
                aro2 = [c for c in pv_l if c.z < zh + 0.02]
                tx, ty = sum(c.x for c in aro2) / len(aro2), sum(c.y for c in aro2) / len(aro2)
                boca = [v.co for v in b2.verts if v.co.z > tope - 0.03]
                bx, by = sum(c.x for c in boca) / len(boca), sum(c.y for c in boca) / len(boca)
                z_arriba, z_abajo = zh + 0.04, tope - 0.05
                bt = bmesh.new()
                anillos = []
                n_a, lados_t = 8, 18
                for i in range(n_a + 1):
                    u = i / n_a
                    z = z_arriba + (z_abajo - z_arriba) * u
                    cx2, cy2 = tx + (bx - tx) * u, ty + (by - ty) * u
                    r = 0.052 + (0.045 - 0.052) * u
                    anillos.append([bt.verts.new((cx2 + r * math.cos(2 * math.pi * k / lados_t), cy2 + r * math.sin(2 * math.pi * k / lados_t), z)) for k in range(lados_t)])
                for i in range(n_a):
                    for k in range(lados_t):
                        bt.faces.new((anillos[i][k], anillos[i][(k + 1) % lados_t], anillos[i + 1][(k + 1) % lados_t], anillos[i + 1][k]))
                bmesh.ops.recalc_face_normals(bt, faces=bt.faces[:])
                mt = bpy.data.meshes.new("pantorrilla_" + nom)
                bt.to_mesh(mt); bt.free()
                for p in mt.polygons: p.use_smooth = True
                ot = bpy.data.objects.new("pantorrilla_" + ("der" if lado > 0 else "izq"), mt)
                bpy.context.collection.objects.link(ot)
                objs.append(ot)
        me = bpy.data.meshes.new(nom)
        b2.to_mesh(me)
        b2.free()
        for p in me.polygons:
            p.use_smooth = True
        me.materials.append(mat)
        o = bpy.data.objects.new(nom, me)
        bpy.context.collection.objects.link(o)
        objs.append(o)
    bm.free()
    bpy.data.objects.remove(par, do_unlink=True)
    return objs
