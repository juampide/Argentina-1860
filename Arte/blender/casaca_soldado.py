"""Prepara la casaca del soldado (Malay Soldier de avishka1shinwa, Sketchfab, licencia Free Standard) para vestir al Soldado del juego.
Malla nueva y pareja (sin Decimate), se queda solo con la mitad sin el arma y la espeja, y el rojo inglés pasa a azul de línea con cuello y puños colorados.
Uso: blender -b --factory-startup --disable-autoexec -P casaca_soldado.py"""
import bpy, bmesh, numpy as np
from mathutils import Vector
R = "D:/Unity/Descargas/terceros/ropa_juego/malay-soldier-1st-ceylon-regiment-circa-1803/source/model.glb"
D = "D:/Unity/Descargas/terceros/ropa_juego/casaca_soldado_adaptada"
import os; os.makedirs(D, exist_ok=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=R)
o = next(x for x in bpy.data.objects if x.type == 'MESH'); mw = o.matrix_world.copy(); o.parent = None; o.data.transform(mw); o.matrix_world.identity()
z0 = min(v.co.z for v in o.data.vertices)
for v in o.data.vertices: v.co.z -= z0
n = o.copy(); n.data = o.data.copy(); bpy.context.collection.objects.link(n); n.data.materials.clear()
def activar(*obs):
    for x in bpy.data.objects: x.select_set(x in obs)
    bpy.context.view_layer.objects.active = obs[-1]
activar(n); n.data.remesh_voxel_size = 0.0085; bpy.ops.object.voxel_remesh()
sw = n.modifiers.new("s", 'SHRINKWRAP'); sw.target = o; sw.wrap_method = 'NEAREST_SURFACEPOINT'; bpy.ops.object.modifier_apply(modifier="s")

# color original en cada cara
im = next(l.from_node.image for l in next(x for x in o.data.materials[0].node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs["Base Color"].links if l.from_node.type == 'TEX_IMAGE')
w, h = im.size; px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4)
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
arbol = BVHTree.FromPolygons([v.co for v in o.data.vertices], [p.vertices for p in o.data.polygons]); uv = o.data.uv_layers.active.data
def color(p):
    loc, no, i, d = arbol.find_nearest(p); f = o.data.polygons[i]; k = poly_3d_calc([o.data.vertices[j].co for j in f.vertices], loc)
    u = sum(uv[l].uv.x * a for l, a in zip(f.loop_indices, k)); t = sum(uv[l].uv.y * a for l, a in zip(f.loop_indices, k)); return px[int(t * h) % h, int(u * w) % w, :3]
RUEDO = ((-0.123, 1.052), (-0.053, 0.988), (0.025, 0.892), (0.118, 0.848), (0.208, 0.812))          # borde de abajo de la casaca: (y, z)
def ruedo(y): return float(np.interp(y, [a for a, _ in RUEDO], [b for _, b in RUEDO]))
bm = bmesh.new(); bm.from_mesh(n.data); bm.faces.ensure_lookup_table(); fuera = {}
for f in bm.faces:
    c = f.calc_center_median(); q = color(c); r, g, b = map(float, q); lum = (r + g + b) / 3; s = 0
    if c.z < ruedo(c.y) or c.z > 1.605: s = 1          # pantalón
    elif (c.z > 1.50 and abs(c.x) < 0.12 or abs(c.x) > 0.60) and r > g * 1.18 and r < g * 2.1 and g > b * 1.05 and lum > 0.12: s = 1    # piel
    if abs(c.x) > 0.655: s = 1
    fuera[f] = s
for _ in range(6):          # emparejar el borde
    fuera = {f: int(sum(fuera[g] for e in f.edges for g in e.link_faces if g is not f) + fuera[f] * 0.5 > 2.2) for f in bm.faces}
bmesh.ops.delete(bm, geom=[f for f, s in fuera.items() if s], context='FACES')
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_outer=True, dist=1e-5)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
# solo el pedazo grande
vistos, islas = set(), []
for f in bm.faces:
    if f in vistos: continue
    isla, pila = [], [f]; vistos.add(f)
    while pila:
        g = pila.pop(); isla.append(g)
        for e in g.edges:
            for k in e.link_faces:
                if k not in vistos: vistos.add(k); pila.append(k)
    islas.append(isla)
islas.sort(key=len); print("ISLAS", [len(i) for i in islas[-5:]])
bmesh.ops.delete(bm, geom=[f for i in islas[:-1] for f in i], context='FACES')
for _ in range(8):          # borde liso
    nuevo = {}
    for v in bm.verts:
        if not v.is_boundary or abs(v.co.x) < 1e-4: continue
        ve = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
        if len(ve) == 2: nuevo[v] = v.co * 0.5 + (ve[0].co + ve[1].co) * 0.25
    for v, p in nuevo.items(): v.co = p
bm.to_mesh(n.data); bm.free()
activar(n); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')
m = bpy.data.materials.new("casaca"); m.use_nodes = True; n.data.materials.append(m); im2 = bpy.data.images.new("color", 2048, 2048); i = m.node_tree.nodes.new("ShaderNodeTexImage"); i.image = im2; m.node_tree.nodes.active = i
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 1; sc.cycles.device = 'CPU'
nt = o.data.materials[0].node_tree; b = next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'); e = nt.nodes.new("ShaderNodeEmission"); nt.links.new(b.inputs["Base Color"].links[0].from_socket, e.inputs[0]); nt.links.new(e.outputs[0], next(x for x in nt.nodes if x.type == 'OUTPUT_MATERIAL').inputs[0])
activar(o, n); bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.004, max_ray_distance=.012, margin=10)
p = np.empty(2048 * 2048 * 4, np.float32); im2.pixels.foreach_get(p); p = p.reshape(2048, 2048, 4)
c = p[:, :, :3]; mx, mn = c.max(2), c.min(2); rojo = np.clip((c[:, :, 0] - np.maximum(c[:, :, 1], c[:, :, 2]) * 1.35) / 0.10, 0, 1) * (c[:, :, 0] > 0.12)
marron = (c[:, :, 1] > c[:, :, 2] * 1.25) & (c[:, :, 1] > c[:, :, 0] * 0.52); rojo = rojo * np.where(marron, 0.8, 1)
osc = np.clip((0.30 - mx) / 0.08, 0, 1) * (1 - rojo) * (c[:, :, 0] < c[:, :, 1] * 1.25)
lum = c[:, :, 0:1]; azul = lum * np.array([0.27, 0.36, 0.60]) + np.array([0.012, 0.016, 0.03]); col = (c.mean(2, keepdims=True) * 1.5 + 0.16) * np.array([1.0, 0.20, 0.16])
c = c * (1 - rojo[:, :, None]) + azul * rojo[:, :, None]; c = c * (1 - osc[:, :, None]) + col * osc[:, :, None]
p[:, :, :3] = np.clip(c * np.array([0.97, 0.94, 0.88]), 0, 1); p[:, :, 3] = 1; im2.pixels.foreach_set(p.ravel()); im2.filepath_raw = D + "/casaca_azul.png"; im2.file_format = 'PNG'; im2.save()
bpy.data.objects.remove(o); activar(n); mi = n.modifiers.new("m", 'MIRROR'); mi.use_clip = True; mi.merge_threshold = 0.002; bpy.ops.object.modifier_apply(modifier="m"); n.name = "casaca"
for f in n.data.polygons: f.use_smooth = True
bpy.ops.wm.obj_export(filepath=D + "/casaca.obj", export_selected_objects=True, forward_axis='NEGATIVE_Z', up_axis='Y'); print("CASACA_OK", len(n.data.polygons))
