"""Hoja de revisión de un personaje exportado: cuerpo entero, cara, brazo doblado y paso, con las texturas del juego.
Uso: blender -b --factory-startup --disable-autoexec -P revisar.py -- <Nombre> [solo=pieza,pieza]"""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
RAIZ = "D:/Claude Code/Rol Buenos Aires/"
a = sys.argv[sys.argv.index("--") + 1:]; N = a[0]; solo = next((x[5:].split(",") for x in a if x.startswith("solo=")), None)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.fbx(filepath=f"{RAIZ}Assets/Modelos/Personajes/{N}.fbx")
T = RAIZ + "Assets/Resources/Personajes/"; hechos = set(); faltan = set()
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    cs = [v.co for v in o.data.vertices]; print("OBJ", o.name, len(o.data.polygons), [m.name for m in o.data.materials if m])
    if solo and not any(s in o.name for s in solo): o.hide_render = True
    for m in o.data.materials:
        if not m or m.name in hechos: continue
        hechos.add(m.name); n = m.name.split(".")[0]
        if not os.path.exists(T + n + ".png"): faltan.add(n); continue
        m.use_nodes = True; nt = m.node_tree; b = next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'); i = nt.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(T + n + ".png")
        nt.links.new(i.outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = 0.8
        if n.endswith("_alfa"):
            mt = nt.nodes.new("ShaderNodeMath"); mt.operation = 'GREATER_THAN'; mt.inputs[1].default_value = 0.35; nt.links.new(i.outputs[1], mt.inputs[0]); nt.links.new(mt.outputs[0], b.inputs["Alpha"])
print("SIN TEXTURA", faltan)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); P = arm.pose.bones
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x, sc.render.resolution_y = 480, 760; sc.eevee.taa_render_samples = 16
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.42, .42, .44, 1)
sol = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sol.data.energy = 3; sc.collection.objects.link(sol)
c = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(c); sc.camera = c; fotos = []
def foto(p, mira, lente):
    p, mira = Vector(p), Vector(mira); c.location = p; c.data.lens = lente; c.rotation_euler = (mira - p).to_track_quat('-Z', 'Y').to_euler()
    sol.rotation_euler = (mira - p + Vector((0.9 * (1 if p.y < 0 else -1), 0, -1.8))).to_track_quat('-Z', 'Y').to_euler()
    f = f"{bpy.app.tempdir}{len(fotos)}.png"; sc.render.filepath = f; bpy.ops.render.render(write_still=True); i = bpy.data.images.load(f); q = np.empty(i.size[0] * i.size[1] * 4, np.float32); i.pixels.foreach_get(q); fotos.append(q.reshape(i.size[1], i.size[0], 4))
def girar(h, g, eje='X'):
    b = P[h]; h0 = b.head.copy(); m = Matrix.Translation(h0) @ (arm.matrix_world.to_3x3().normalized().inverted() @ Matrix.Rotation(math.radians(g), 3, eje) @ arm.matrix_world.to_3x3().normalized()).to_4x4() @ Matrix.Translation(-h0); b.matrix = m @ b.matrix; bpy.context.view_layer.update()
m = (0, 0, .92); h = arm.matrix_world @ P["Head"].head; hc = (h.x, h.y - .03, h.z + .04)
foto((0, -4.0, 1.0), m, 62); foto((-2.2, -3.3, 1.15), m, 62); foto((1.3, 3.8, 1.1), m, 62); foto((-.12, -1.7, h.z + .05), hc, 100); foto((-1.15, -1.3, h.z + .1), hc, 100)
girar("UpperLeg_R", -28); girar("UpperLeg_L", 22); girar("LowerLeg_L", 35); girar("LowerLeg_R", 8); girar("UpperArm_R", -55); girar("LowerArm_R", -65); girar("UpperArm_L", 25); girar("LowerArm_L", -40)
foto((-2.2, -3.3, 1.15), m, 62); foto((3.2, -2.2, 1.1), m, 62); foto((1.3, 3.8, 1.1), m, 62)
hoja = np.vstack([np.hstack(fotos[4:]), np.hstack(fotos[:4])]); im = bpy.data.images.new("h", hoja.shape[1], hoja.shape[0]); im.pixels.foreach_set(hoja.ravel()); im.filepath_raw = f"{RAIZ}Library/CapturasMCP/vestuario/{N}{'_solo' if solo else ''}.png"; im.file_format = 'PNG'; im.save(); print("REVISADO", N)
