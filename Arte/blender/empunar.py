"""Empuñadura: pone la mano izquierda del esqueleto (Hand_L = mano derecha del personaje) en puño, con las mismas curvaturas que el animador
de Unity (AnimPersonaje.POSES[Empunar]), y dibuja la espada/cuchillo con el mismo armado que Luchador.cs para ver cómo queda.
Uso: blender -b -P empunar.py -- A B C [curv_dedos] [arma]
  A: metros desde la muñeca hacia los dedos; B: metros hacia el lado de la palma; C: metros a lo largo de la hoja (corrimiento del mango).
Imprime el resultado en el marco de la mano (dedos, filo, hoja) para llevarlo a Unity."""
import sys, os, math, bpy
sys.path.insert(0, os.path.dirname(__file__))
from lib import *
from mathutils import Vector, Quaternion, Matrix

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
A = float(args[0]) if len(args) > 0 else 0.075
B = float(args[1]) if len(args) > 1 else 0.0
C = float(args[2]) if len(args) > 2 else 0.0
CURV = [float(x) for x in args[3].split(",")] if len(args) > 3 else [0.60, 0.80, 0.82, 0.84, 0.86]
ARMA = args[4] if len(args) > 4 else "espada"
SALIDA = os.environ.get("SALIDA", "D:/Unity/blender/empunar")

limpiar()
bpy.ops.import_scene.fbx(filepath="D:/Claude Code/Rol Buenos Aires/Assets/Modelos/Personajes/Obregon.fbx")
escena(); bpy.context.scene.render.film_transparent = False
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
M = arm.matrix_world.to_3x3()
MAX_DEDO = (80, 95, 70); MAX_PULGAR = (20, 30, 25)

def flexionar(nombre, grados):
    pb = arm.pose.bones[nombre]
    b = pb.bone
    d = (M @ (b.tail_local - b.head_local)).normalized()
    x = (M @ b.head_local).x
    palma = Vector((-1, 0, 0)) if x > 0 else Vector((1, 0, 0))
    eje_mundo = d.cross(palma).normalized()
    eje_arm = (M.inverted() @ eje_mundo).normalized()
    delta = Quaternion(eje_arm, math.radians(grados))
    rest = b.matrix_local.to_quaternion()
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = rest.inverted() @ delta @ rest

def cabeza(nombre): return arm.matrix_world @ arm.pose.bones[nombre].head
def cola(nombre): return arm.matrix_world @ arm.pose.bones[nombre].tail

# base en reposo (antes de cerrar la mano): marco de la mano
bpy.context.view_layer.update()
muneca = cabeza("Hand_L")
dedos = (cabeza("Middle_1_L") - muneca).normalized()
hoja = (cabeza("Index_1_L") - cabeza("Pinky_1_L"))
hoja = (hoja - dedos * hoja.dot(dedos)).normalized()
palma_n = Vector((1, 0, 0))                    # la palma mira al cuerpo (mano izquierda: x < 0)
filo = (-palma_n - hoja * (-palma_n).dot(hoja) - dedos * (-palma_n).dot(dedos)).normalized()   # dorso de la mano
# como en la referencia: el travesaño (y el filo) quedan en el eje de los dedos, y la hoja sube unos grados sobre la horizontal
INCL = math.radians(float(os.environ.get("INCL", "12")))
palma_dir = -filo
filo = dedos.copy()
hoja = (hoja * math.cos(INCL) - dedos * math.sin(INCL)).normalized()
filo = (filo - hoja * filo.dot(hoja)).normalized()
print("MARCO dedos", tuple(round(v, 3) for v in dedos), "hoja", tuple(round(v, 3) for v in hoja), "filo", tuple(round(v, 3) for v in filo))

for j, dedo in enumerate(("Thumb", "Index", "Middle", "Ring", "Pinky")):
    for k in (1, 2, 3):
        mx = (MAX_PULGAR if dedo == "Thumb" else MAX_DEDO)[k - 1]
        flexionar(f"{dedo}_{k}_L", CURV[j] * mx)
bpy.context.view_layer.update()

def en_marco(p):
    v = p - muneca
    return (round(v.dot(dedos), 3), round(v.dot(-filo), 3), round(v.dot(hoja), 3))   # (hacia dedos, hacia la palma, hacia el pulgar)
for n in ("Index_1_L", "Index_2_L", "Index_3_L", "Middle_1_L", "Middle_2_L", "Middle_3_L", "Pinky_1_L", "Pinky_2_L", "Thumb_1_L", "Thumb_2_L", "Thumb_3_L"):
    print("DEDO", n, "cabeza", en_marco(cabeza(n)), "cola", en_marco(cola(n)))

# arma en la mano: el centro del mango en P
P = muneca + dedos * A + palma_dir * B + hoja * C
bas = Matrix(((filo.x, (hoja.cross(filo)).x, hoja.x), (filo.y, (hoja.cross(filo)).y, hoja.y), (filo.z, (hoja.cross(filo)).z, hoja.z)))
origen = P - hoja * 0.02
def pieza(pos, esc, color):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.object
    o.scale = esc
    o.matrix_world = Matrix.Translation(origen) @ bas.to_4x4() @ Matrix.Translation(pos) @ Matrix.Diagonal((*esc, 1))
    o.data.materials.append(material("m" + str(len(bpy.data.materials)), color))
    return o
if ARMA == "cuchillo":
    pieza(Vector((0, 0, 0.02)), (0.03, 0.035, 0.13), (0.29, 0.19, 0.12))
    pieza(Vector((0, 0, 0.095)), (0.06, 0.012, 0.016), (0.69, 0.54, 0.25))
    pieza(Vector((0, 0, 0.215)), (0.022, 0.008, 0.24), (0.77, 0.79, 0.81))
else:
    pieza(Vector((0, 0, 0.02)), (0.035, 0.04, 0.17), (0.29, 0.19, 0.12))
    pieza(Vector((0, 0, 0.115)), (0.21, 0.02, 0.03), (0.69, 0.54, 0.25))
    pieza(Vector((0, 0, 0.58)), (0.045, 0.012, 0.93), (0.77, 0.79, 0.81))

c = muneca + dedos * 0.06
luces(centro=tuple(c), escala=0.45)
def foto(n, desde):
    render(f"{SALIDA}_{n}.png", camara(tuple(c + Vector(desde)), tuple(c), 70), 700, 700, 10)
foto("frente", (-0.1, -0.5, 0.05))
foto("lado", (-0.55, 0.0, 0.05))
foto("arriba", (-0.15, -0.15, 0.5))
foto("palma", (0.45, -0.25, 0.0))
foto("abajo", (-0.2, -0.35, -0.45))
print("OK")
