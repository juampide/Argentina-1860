"""Barba como una masa proyectada sobre la mandíbula y las mejillas (no un tubo): sube por las patillas hasta la oreja, rodea la boca (que queda libre) y baja
bajo el mentón. Se le da grosor y relieve. Mismo método que el bigote. Coordenadas locales del cuerpo base: frente = -Y, Z arriba."""
import bpy, bmesh, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from lib import *
from pelo2 import malla_cabeza


def _sstep(a, b, x):
    if a == b: return 0.0
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def barba(cuerpo, mat, loc, largo=0.075, grosor=0.012, nth=44, nv=13, patillas=True):
    """loc: punto medio entre los ojos (coordenadas locales). largo: cuánto baja bajo el mentón (m)."""
    bm0 = malla_cabeza(cuerpo, loc.z - 0.26)
    tree = BVHTree.FromBMesh(bm0)
    eje = Vector((loc.x, loc.y + 0.020, 0.0))
    z_boca = loc.z - 0.067
    z_menton = loc.z - 0.128
    bm = bmesh.new()
    filas = []
    for j in range(nv):
        v = j / (nv - 1)
        fila = []
        for i in range(nth):
            th = math.radians(-112 + 224 * i / (nth - 1))
            a = abs(math.degrees(th))
            # borde de arriba: por debajo del labio al frente, sube hacia las comisuras, las mejillas y las patillas
            z_top = (z_boca - 0.020) + 0.040 * _sstep(8, 38, a) + 0.050 * _sstep(38, 80, a) + (0.040 * _sstep(80, 104, a) if patillas else 0.0)
            # borde de abajo: pasa del mentón al cuello; a los costados queda más arriba
            z_bot = z_menton - largo * (1.0 - 0.55 * _sstep(30, 100, a)) * (1.0 - 0.35 * _sstep(75, 112, a))
            if a > 100:
                z_bot = max(z_bot, z_top - 0.020)
            z = z_top + (z_bot - z_top) * v
            d = Vector((math.sin(th), -math.cos(th), 0.0))
            origen = Vector((eje.x, eje.y, z)) + d * 0.45
            hit = tree.ray_cast(origen, -d)
            if hit[0] is None:
                fila.append(None); continue
            # grosor: máximo en el mentón y la parte baja de la cara; se afina en los bordes
            borde = math.sin(math.pi * min(1.0, max(0.0, 0.10 + 0.90 * v))) ** 0.6
            lateral = 1.0 - 0.75 * _sstep(85, 112, a)
            chin = 1.0 + 0.55 * math.exp(-(a / 28.0) ** 2) * v
            t = 0.0012 + grosor * borde * lateral * chin
            fila.append(bm.verts.new(hit[0] + hit[1] * t))
        filas.append(fila)
    for j in range(nv - 1):
        for i in range(nth - 1):
            vs = (filas[j][i], filas[j][i + 1], filas[j + 1][i + 1], filas[j + 1][i])
            if all(vs):
                bm.faces.new(vs)
    bm0.free()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("barba"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("barba", me); bpy.context.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    sol = ob.modifiers.new("grosor", 'SOLIDIFY'); sol.thickness = 0.005; sol.offset = -1.0; sol.use_rim = True
    sub = ob.modifiers.new("sub", 'SUBSURF'); sub.levels = 2; sub.render_levels = 2
    ob.matrix_world = cuerpo.matrix_world
    return ob
