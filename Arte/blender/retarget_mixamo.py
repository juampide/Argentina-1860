"""Pasa una animación de Mixamo (esqueleto estándar mixamorig:) al esqueleto de Obregón y exporta un FBX con la animación.
Uso: blender -b -P retarget_mixamo.py -- <animacion_mixamo.fbx> <nombre_clip> <salida.fbx>
Método: por cada hueso se toma la DIRECCIÓN del hueso equivalente de Mixamo y se gira el nuestro para apuntar igual (swing), sin depender de que
los reposos (brazos caídos vs T) coincidan. La cadera copia el movimiento escalado a la altura de Obregón.
Nuestros lados están espejados respecto de Mixamo: _R de Obregón queda del lado +X, igual que LeftXxx de Mixamo."""
import sys, bpy, os, math
from mathutils import Vector, Matrix, Quaternion

OBREGON = "D:/Claude Code/Rol Buenos Aires/Assets/Modelos/Personajes/Obregon.fbx"
argv = sys.argv[sys.argv.index("--") + 1:]
ANIM_FBX, CLIP, SALIDA = argv[0], argv[1], argv[2]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=OBREGON)
tgt = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
antes = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=ANIM_FBX)
nuevos = set(bpy.data.objects) - antes
src = [o for o in nuevos if o.type == 'ARMATURE'][0]
nombres_nuevos = [o.name for o in nuevos]
for o in list(nuevos):
    if o.type == 'MESH': bpy.data.objects.remove(o, do_unlink=True)

def mapa():
    m = {"Hips": "Hips", "Spine": "Spine1", "Chest": "Spine2", "Neck": "Neck", "Head": "Head"}
    for lado, mix in (("R", "Left"), ("L", "Right")):
        m[f"Shoulder_{lado}"] = f"{mix}Shoulder"; m[f"UpperArm_{lado}"] = f"{mix}Arm"
        m[f"LowerArm_{lado}"] = f"{mix}ForeArm"; m[f"Hand_{lado}"] = f"{mix}Hand"
        # los dedos no se pasan: los maneja el juego (AnimPersonaje.Mano); girar cada falange solo por dirección los dobla mal
        m[f"UpperLeg_{lado}"] = f"{mix}UpLeg"; m[f"LowerLeg_{lado}"] = f"{mix}Leg"
        m[f"Foot_{lado}"] = f"{mix}Foot"; m[f"Toes_{lado}"] = f"{mix}ToeBase"
    return {k: "mixamorig:" + v for k, v in m.items()}
MAPA = mapa()

# orden: padres antes que hijos
def profundidad(b):
    n = 0
    while b.parent: b = b.parent; n += 1
    return n
orden = sorted([b for b in tgt.data.bones if b.name in MAPA], key=profundidad)
faltan = [b.name for b in tgt.data.bones if b.name not in MAPA]
print("SIN MAPEAR:", faltan)

sc = bpy.context.scene
f0, f1 = int(bpy.data.actions[-1].frame_range[0]), int(bpy.data.actions[-1].frame_range[1])
# la animación de Mixamo es la que se acaba de importar
accion_src = [a for a in bpy.data.actions if a.users][-1]
sc.frame_set(f0)
src_h0 = (src.matrix_world @ src.pose.bones["mixamorig:Hips"].head)
if "H0Z" in os.environ: src_h0 = Vector((src_h0.x, src_h0.y, float(os.environ["H0Z"])))
escala = tgt.pose.bones["Hips"].head.z / max(1e-6, src_h0.z)
if "ESCALA" in os.environ: escala = float(os.environ["ESCALA"])      # la carrera arranca agachada: su escala sale 17% mayor que la de la caminata (0,451), mismo esqueleto de Mixamo
hips_rest = tgt.pose.bones["Hips"].head.copy()
# H0Z: altura de cadera de Mixamo DE PIE (metros de la escena). Sin esto la cadera del primer cuadro queda siempre a la altura de pie y los clips agachados
# flotan; con esto, agachado = cadera baja de verdad, y las transiciones (agacharse/levantarse) encajan con agachado reposo.
sc.frame_set(f1); _h1 = (src.matrix_world @ src.pose.bones["mixamorig:Hips"].head); sc.frame_set(f0)
_z_final = _h1.z
print("ESCALA", escala, "frames", f0, f1, "HIPS_SRC f0", tuple(round(c, 3) for c in src_h0), "f1", tuple(round(c, 3) for c in _h1))

# huesos propios: acción nueva
for pb in tgt.pose.bones: pb.rotation_mode = 'QUATERNION'
tgt.animation_data_create()
nueva = bpy.data.actions.new(CLIP)
tgt.animation_data.action = nueva
tgt.animation_data.action.use_fake_user = True

def dir_mundo_src(nombre):
    pb = src.pose.bones[nombre]
    return (src.matrix_world.to_3x3() @ (pb.tail - pb.head)).normalized()

rest_mat = {b.name: tgt.matrix_world @ b.matrix_local for b in tgt.data.bones}
rest_dir = {n: (m.to_3x3() @ Vector((0, 1, 0))).normalized() for n, m in rest_mat.items()}

import os, math
def dz_ajuste(f):
    # ZFIN: altura de cadera (origen Mixamo) con la que debe terminar el clip, para que empalme con el siguiente; se llega suave en el último cuarto
    if "ZFIN" not in os.environ or f1 == f0: return 0.0
    u = (f - f0) / (f1 - f0); u = min(1.0, max(0.0, (u - 0.75) / 0.25)); u = u * u * (3 - 2 * u)
    return (float(os.environ["ZFIN"]) - _z_final) * u
grabado = {}
altura_pie, cadera_x = {}, {}
for f in range(f0, f1 + 1):
    sc.frame_set(f)
    posadas = {}
    for b in orden:
        s = MAPA[b.name]
        d = dir_mundo_src(s)
        # piernas: Mixamo camina con las piernas casi verticales y el cuerpo de la fábrica nace con ellas abiertas (pose A): sin ayuda quedan las rodillas juntas
        # y las puntas de los pies para afuera. ABRIR/ABRIR2 abren muslo y pantorrilla (grados); PIE_DENTRO gira los pies hacia adelante.
        _lado = 1 if b.name.endswith("_R") else (-1 if b.name.endswith("_L") else 0)
        if _lado:
            if b.name.startswith("UpperLeg"): d = Matrix.Rotation(-_lado * math.radians(float(os.environ.get("ABRIR", "0"))), 3, 'Y') @ d
            if b.name.startswith("LowerLeg"): d = Matrix.Rotation(-_lado * math.radians(float(os.environ.get("ABRIR2", "0"))), 3, 'Y') @ d
            if b.name.startswith(("Foot", "Toes")): d = Matrix.Rotation(-_lado * math.radians(float(os.environ.get("PIE_DENTRO", "0"))), 3, 'Z') @ d
        # ERGUIR (grados): el tronco, el cuello y la cabeza se levantan hacia atrás (la caminata y sobre todo la carrera de Mixamo vienen muy inclinadas hacia adelante)
        if b.name in ("Spine", "Chest", "Neck", "Head") and os.environ.get("ERGUIR"):
            d = Matrix.Rotation(-math.radians(float(os.environ["ERGUIR"])), 3, 'X') @ d
        R = rest_dir[b.name].rotation_difference(d).to_matrix()
        rot = R @ rest_mat[b.name].to_3x3()
        if b.parent is None or b.parent.name not in posadas:
            if b.name == "Hips":
                pos_s = src.matrix_world @ src.pose.bones[s].head
                pos = hips_rest + Vector(((pos_s.x - src_h0.x) * escala, (pos_s.y - src_h0.y) * escala, (pos_s.z + dz_ajuste(f) - src_h0.z) * escala))
                if os.environ.get("NOXY"): pos.x = hips_rest.x; pos.y = hips_rest.y
                if os.environ.get("NOZ"): pos.z = hips_rest.z
            else:
                pos = rest_mat[b.name].translation
        else:
            padre = posadas[b.parent.name]
            local = b.parent.matrix_local.inverted() @ b.matrix_local
            pos = (padre @ Matrix.Translation(local.translation)).translation if False else (padre @ local).translation
        M = Matrix.Translation(pos) @ rot.to_4x4()
        posadas[b.name] = M
        tgt.pose.bones[b.name].matrix = tgt.matrix_world.inverted() @ M
        if not os.environ.get("SIN_ACTUALIZAR"):
            # sin esto el hueso hijo se calcula contra la pose VIEJA de su padre (la del cuadro anterior): los primeros cuadros salían descolgados (cabeza y brazos girando 150°)
            bpy.context.view_layer.update()
    grabado[f] = {pb.name: (pb.rotation_quaternion.copy(), pb.location.copy()) for pb in tgt.pose.bones if pb.name in MAPA}
    altura_pie[f] = min(posadas["Foot_R"].translation.z, posadas["Foot_L"].translation.z)
    cadera_x[f] = posadas["Hips"].translation.x
    bpy.context.view_layer.update()

# bucle sin salto: los últimos cuadros se funden hacia la pose del primero (si no, al repetir el clip el personaje da un tirón)
SIN_BUCLE = len(argv) > 4 and argv[4] == "sinbucle"      # ataques, golpes y muertes: se hacen una vez, no cierran el ciclo
import os, math
# CIERRE: cuánto difiere la última pose de la primera (suma de ángulos de los huesos, en grados): ~0 = el ciclo ya cierra solo
_cierre = 0.0
for n, (q, loc) in grabado[f1].items():
    _cierre += math.degrees((q.rotation_difference(grabado[f0][n][0])).angle)
_mejor = []
_minlen = int(os.environ.get("CICLO_MIN", "0"))
if _minlen:
    for _a in range(f0, f1 + 1):
        for _b in range(_a + _minlen, f1 + 1):
            # distancia de pose entre _a y _b, más la de sus vecinos (misma velocidad al cerrar)
            _d = sum(math.degrees(grabado[_a][n][0].rotation_difference(grabado[_b][n][0]).angle) for n in grabado[_a])
            if _a > f0 and _b < f1:
                _d += 0.5 * sum(math.degrees(grabado[_a + 1][n][0].rotation_difference(grabado[_b + 1][n][0]).angle) for n in grabado[_a])
            _mejor.append((_d, _a, _b))
    _mejor.sort()
    print("MEJOR_CICLO", [(round(d), a_, b_) for d, a_, b_ in _mejor[:6]])
    if "CORTE" not in os.environ:
        pass
for _n in ("Head", "UpperArm_R"):
    print("PASOS", _n, [round(math.degrees(grabado[_f][_n][0].rotation_difference(grabado[_f + 1][_n][0]).angle)) for _f in range(f0, f1)])
O0, O1 = f0, f1          # rango completo grabado (sirve de margen para el empalme)
if "CORTE" in os.environ:
    f0, f1 = [int(x) for x in os.environ["CORTE"].split(",")]
if os.environ.get("DETREND"):
    # la caminata trae el avance de la cadera: se le resta la deriva lineal (a TODOS los cuadros, también los de margen) para que el ciclo no se desplace
    _h0, _h1 = grabado[f0]["Hips"][1].copy(), grabado[f1]["Hips"][1].copy()
    for _f in range(O0, O1 + 1):
        _q, _l = grabado[_f]["Hips"]
        _dl = (_h1 - _h0) * ((_f - f0) / max(1, f1 - f0))
        grabado[_f]["Hips"] = (_q, _l - _dl)
        _dw = rest_mat["Hips"].to_3x3() @ _dl            # lo mismo en el mundo: se resta también de la altura de los pies y de la posición lateral
        altura_pie[_f] -= _dw.z; cadera_x[_f] -= _dw.x
if os.environ.get("CENTRAR"):
    # la cadera se centra de lado a lado y se sube lo justo para que el pie más bajo del ciclo pise donde pisa en reposo (si no, el personaje se hunde en el piso)
    _mx = sum(cadera_x[_f] for _f in range(f0, f1 + 1)) / (f1 - f0 + 1)
    _dz = rest_mat["Foot_R"].translation.z - min(altura_pie[_f] for _f in range(f0, f1 + 1))
    _loc = rest_mat["Hips"].to_3x3().inverted() @ Vector((-_mx, 0.0, _dz))
    print("CENTRAR x", round(-_mx, 3), "subir", round(_dz, 3))
    for _f in range(O0, O1 + 1):
        _q, _l = grabado[_f]["Hips"]
        grabado[_f]["Hips"] = (_q, _l + _loc)
if os.environ.get("CIERRE_ROT") and not SIN_BUCLE:
    # cierra el ciclo repartiendo el desajuste entre el último y el primer cuadro a lo largo de TODO el ciclo (cada hueso gira de a poco de más):
    # el cierre pasa a ser exacto y no hay tirón ni pausa; la corrección por cuadro es de apenas uno o dos grados. El último cuadro (= primero) se descarta.
    N = f1 - f0
    for f in range(f0, f1 + 1):
        t = (f - f0) / N
        for n, (q, loc) in list(grabado[f].items()):
            if n == "Hips": continue
            d = grabado[f1][n][0].inverted() @ grabado[f0][n][0]
            if d.w < 0: d.negate()          # camino corto: si no, a mitad de ciclo el hueso (la cabeza sobre todo) da la vuelta larga y se va al cielo
            grabado[f][n] = (q @ Quaternion().slerp(d, t), loc)
    f1 -= 1
XF = int(os.environ.get("XF", "0"))
if XF > 0 and not SIN_BUCLE:
    # empalme por solapamiento: los primeros XF cuadros se funden desde la continuación REAL del movimiento (los cuadros que siguen al último),
    # así el cierre del ciclo es la misma caminata sin tirón ni pausa. El último cuadro (igual al primero) se descarta.
    N = f1 - f0
    nuevo = {}
    for f in range(f0, f1):
        if f < f0 + XF and f + N <= O1:
            w = (f - f0 + 1) / (XF + 1); w = w * w * (3 - 2 * w)
            nuevo[f] = {n: (grabado[f + N][n][0].slerp(grabado[f][n][0], w), grabado[f + N][n][1].lerp(grabado[f][n][1], w)) for n in grabado[f]}
        elif f >= f1 - XF and f - N >= O0:
            w = (f - (f1 - XF) + 1) / (XF + 1); w = w * w * (3 - 2 * w)
            nuevo[f] = {n: (grabado[f][n][0].slerp(grabado[f - N][n][0], w), grabado[f][n][1].lerp(grabado[f - N][n][1], w)) for n in grabado[f]}
        else:
            nuevo[f] = grabado[f]
    print("XF", XF, "margen antes", f0 - O0, "después", O1 - f1)
    for f in range(f0, f1): grabado[f] = nuevo[f]
    f1 -= 1
_curva = []
for _f in range(f0, f1 + 1):
    _curva.append((_f, round(sum(math.degrees(q.rotation_difference(grabado[f0 + 1][n][0]).angle) for n, (q, loc) in grabado[_f].items()), 0)))
print("CURVA", _curva)
_dif = sorted(((math.degrees((q.rotation_difference(grabado[f0][n][0])).angle), n) for n, (q, loc) in grabado[f1].items()), reverse=True)[:6]
print("CIERRE peores:", [(n, round(a_, 1)) for a_, n in _dif], "hips loc f0", [round(c, 3) for c in grabado[f0]["Hips"][1]], "f1", [round(c, 3) for c in grabado[f1]["Hips"][1]])
print("CIERRE", round(_cierre, 1), "grados en total;", "cadera dif", round((grabado[f1]["Hips"][1] - grabado[f0]["Hips"][1]).length, 4), "m")
K = 0 if SIN_BUCLE else min(24, (f1 - f0) // 3)
if "K_BUCLE" in os.environ: K = int(os.environ["K_BUCLE"])      # empalme manual (las caminatas ya cierran casi solas: poco o nada)
if K > 0:
    for f in range(f1 - K, f1 + 1):
        w = (f - (f1 - K)) / K; w = w * w * (3 - 2 * w)
        for n, (q, loc) in grabado[f].items():
            q0, l0 = grabado[f0][n]
            grabado[f][n] = (q.slerp(q0, w), loc.lerp(l0, w))
_BRAZOS = ("Shoulder", "UpperArm", "LowerArm", "Hand")
if os.environ.get("VOLCAR_BRAZOS"):
    # guarda la pose de brazos del primer cuadro de este clip (en JSON) para usarla en otro con BRAZOS_DE
    import json
    json.dump({n: list(q) for n, (q, loc) in grabado[f0].items() if n.startswith(_BRAZOS)}, open(os.environ["VOLCAR_BRAZOS"], "w"))
if os.environ.get("BRAZOS_DE"):
    # los brazos quedan fijos en la pose de otro clip (por ejemplo, agachado quieto): evita los brazos estirados hacia adelante de la caminata agachada
    import json
    _b = json.load(open(os.environ["BRAZOS_DE"]))
    for f in range(f0, f1 + 1):
        for n, q in _b.items():
            if n in grabado[f]: grabado[f][n] = (Quaternion(q), grabado[f][n][1])
if os.environ.get('QUITAR_ULTIMO'): f1 -= 1     # el último cuadro repite al primero: al repetir el clip se vería un tropiezo
for f in range(f0, f1 + 1):
    for n, (q, loc) in grabado[f].items():
        pb = tgt.pose.bones[n]; pb.rotation_quaternion = q
        # solo la cadera se mueve de lugar; el resto de los huesos NO se desplaza (si no, al hornear la animación los brazos y piernas salen estirados)
        pb.location = loc if n == "Hips" else (0.0, 0.0, 0.0)
        pb.keyframe_insert("rotation_quaternion", frame=f)
        if n == "Hips": pb.keyframe_insert("location", frame=f)

# FBX: la armadura de Obregón con sus mallas y la animación horneada
sc.frame_start, sc.frame_end = f0, f1
sc.render.fps = 30
# afuera todo lo de Mixamo
for n in nombres_nuevos:
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
bpy.ops.object.select_all(action='SELECT')
SOLO_HUESOS = len(argv) > 3 and argv[3] == "huesos"
if SOLO_HUESOS:
    for o in list(bpy.data.objects):
        if o.type == 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='SELECT')
LIGERO = len(argv) > 3 and argv[3] == "ligero"
if LIGERO:
    # sin las 25 mallas del personaje (pesan 10 MB), pero con UNA pieza mínima: sin ninguna malla el FBX sale con otra orientación (el personaje queda acostado)
    mallas = sorted([o for o in bpy.data.objects if o.type == 'MESH'], key=lambda o: len(o.data.vertices))
    for o in mallas[1:]: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=SALIDA, use_selection=True, object_types={'ARMATURE'} if SOLO_HUESOS else {'ARMATURE', 'MESH'}, global_scale=1.0, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                         use_mesh_modifiers=False, mesh_smooth_type='FACE', add_leaf_bones=False, armature_nodetype='NULL',
                         bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         bake_anim_simplify_factor=0.0, path_mode='COPY', embed_textures=False)
print("EXPORTADO", SALIDA)
