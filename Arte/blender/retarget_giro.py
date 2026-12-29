"""Pasa animaciones de Mixamo al esqueleto de Obregón conservando el GIRO de cada hueso (muñeca, antebrazo).
Uso: blender -b --factory-startup -P retarget_giro.py -- <carpeta_salida> <origen.fbx>=<Nombre> [...]
Reemplaza a retarget_mixamo.py para golpes: aquél copia solo la dirección del hueso (la muñeca no gira) y además usaba la pose
del cuadro anterior para los padres, de ahí los saltos de 70 a 180 grados en los codos. Acá las poses se calculan todas a mano, sin depender del refresco.
Nuestro _L es el derecho de Mixamo (los lados están espejados)."""
import sys, os, math, bpy
from mathutils import Vector, Matrix
OBREGON = "D:/Claude Code/Rol Buenos Aires/Assets/Modelos/Personajes/Obregon.fbx"
a = sys.argv[sys.argv.index("--") + 1:]; DEST = a[0]
MAPA = {"Hips": "Hips", "Spine": "Spine1", "Chest": "Spine2", "Neck": "Neck", "Head": "Head"}
for l, m in (("R", "Left"), ("L", "Right")):
    for k, v in (("Shoulder", "Shoulder"), ("UpperArm", "Arm"), ("LowerArm", "ForeArm"), ("Hand", "Hand"), ("UpperLeg", "UpLeg"),
                 ("LowerLeg", "Leg"), ("Foot", "Foot"), ("Toes", "ToeBase")): MAPA[f"{k}_{l}"] = m + v

def uno(origen, nombre):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    bpy.ops.import_scene.fbx(filepath=OBREGON); tgt = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    antes = set(bpy.data.objects); acc = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=origen); nuevos = [o for o in bpy.data.objects if o not in antes]
    src = next(o for o in nuevos if o.type == 'ARMATURE')
    act = src.animation_data.action; f0, f1 = map(int, act.frame_range)
    pre = "mixamorig:" if "mixamorig:Hips" in src.pose.bones else ""
    TW, SW = tgt.matrix_world, src.matrix_world
    ori = lambda M: M.to_3x3().normalized()
    rT = {n: ori(TW @ tgt.data.bones[n].matrix_local) for n in MAPA}
    rS = {n: ori(SW @ src.data.bones[pre + s].matrix_local) for n, s in MAPA.items()}
    Y = Vector((0, 1, 0))
    # C: gira el reposo nuestro hasta apuntar como el reposo de Mixamo (T); desde ahí se aplica el giro completo de Mixamo
    C = {n: (rT[n] @ Y).rotation_difference(rS[n] @ Y).to_matrix() for n in MAPA}
    print("## T de origen:", nombre, {n: tuple(round(c, 2) for c in rS[n] @ Y) for n in ("UpperArm_L", "LowerArm_L", "Hand_L", "UpperLeg_L", "Foot_L")})
    orden = [b for b in tgt.data.bones if b.name in MAPA]; orden.sort(key=lambda b: len(b.parent_recursive))
    hT = TW @ tgt.data.bones["Hips"].head_local; hS = SW @ src.data.bones[pre + "Hips"].head_local
    largo = lambda o, W, p, q: (W @ o.data.bones[p].head_local - W @ o.data.bones[q].head_local).length
    esc = (largo(tgt, TW, "UpperLeg_L", "LowerLeg_L") + largo(tgt, TW, "LowerLeg_L", "Foot_L")) / (largo(src, SW, pre + "RightUpLeg", pre + "RightLeg") + largo(src, SW, pre + "RightLeg", pre + "RightFoot"))
    G = {}
    for f in range(f0, f1 + 1):
        sc.frame_set(f); M = {}
        for b in orden:
            n = b.name; R = ori(SW @ src.pose.bones[pre + MAPA[n]].matrix) @ rS[n].transposed() @ C[n] @ rT[n]
            if n == "Hips":
                p = SW @ src.pose.bones[pre + "Hips"].head
                if f == f0: p0 = p.copy()
                pos = Vector((hT.x + (p.x - p0.x) * esc, hT.y + (p.y - p0.y) * esc, p.z * esc))
            else:
                # el padre real puede no estar en el mapa: se arrastra desde el ancestro que sí
                q = b.parent
                while q.name not in M: q = q.parent
                pos = M[q.name] @ (tgt.data.bones[q.name].matrix_local.inverted() @ b.head_local)
            s = TW.to_scale().x; M[n] = Matrix.Translation(pos) @ (R.to_4x4()) @ Matrix.Scale(s, 4)
        G[f] = M
    # los clips que avanzan (caminar, embestidas) quedan en el lugar: el desplazamiento lo pone el juego. Se resta la deriva pareja, el vaivén queda.
    # Las muertes caen donde caen.
    dv = G[f1]["Hips"].translation - G[f0]["Hips"].translation; dv.z = 0
    if dv.length < 0.1 or "Muerte" in nombre: dv = Vector((0, 0, 0))
    for f in G:
        # esquivar: la cadera queda clavada en el lugar (el salto lo da el juego y no es parejo)
        q = G[f]["Hips"].translation - G[f0]["Hips"].translation if "Esquivar" in nombre else dv * ((f - f0) / (f1 - f0))
        q = Vector((q.x, q.y, 0))
        for n in G[f]: G[f][n].translation -= q
    # piso: el paquete de espada viene 9,8 cm alto (medido de pie; fijo, para que un salto o una rodilla en tierra no lo corran).
    # En los demás clips siempre hay un pie apoyado: el más bajo pisa a 10 cm de tobillo, igual que en la esgrima.
    pie = min(G[f][n].translation.z for f in G for n in ("Foot_L", "Foot_R"))
    dz = -0.098 if "sword and shield" in origen else 0.10 - pie
    nueva = bpy.data.actions.new(nombre); tgt.animation_data_create(); tgt.animation_data.action = nueva
    for pb in tgt.pose.bones: pb.rotation_mode = 'QUATERNION'
    I = TW.inverted(); ant = {}
    for f in range(f0, f1 + 1):
        for b in orden:
            m = I @ (Matrix.Translation((0, 0, dz)) @ G[f][b.name]); pb = tgt.pose.bones[b.name]
            if b.parent:
                q = b.parent
                while q.name not in MAPA: q = q.parent
                pm = I @ (Matrix.Translation((0, 0, dz)) @ G[f][q.name]) @ q.matrix_local.inverted() @ b.parent.matrix_local
                loc = b.convert_local_to_pose(m, b.matrix_local, parent_matrix=pm, parent_matrix_local=b.parent.matrix_local, invert=True)
            else: loc = b.convert_local_to_pose(m, b.matrix_local, invert=True)
            q = loc.to_quaternion()
            if b.name in ant and q.dot(ant[b.name]) < 0: q.negate()
            ant[b.name] = q; pb.rotation_quaternion = q; pb.keyframe_insert("rotation_quaternion", frame=f)
            if b.name == "Hips": pb.location = loc.translation; pb.keyframe_insert("location", frame=f)
    for o in nuevos: bpy.data.objects.remove(o, do_unlink=True)
    print("##", nombre, f"{f1 - f0} cuadros escala {esc:.3f} subir {dz:.3f}")
    # como el resto del proyecto: esqueleto con una sola malla mínima (sin ninguna, el FBX sale acostado)
    ms = sorted([o for o in bpy.data.objects if o.type == 'MESH'], key=lambda o: len(o.data.vertices))
    for o in ms[1:]: bpy.data.objects.remove(o, do_unlink=True)
    sc.frame_start, sc.frame_end, sc.render.fps = f0, f1, 30; bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=os.path.join(DEST, f"Obregon_{nombre}.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, global_scale=1.0,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y', use_mesh_modifiers=False,
        mesh_smooth_type='FACE', add_leaf_bones=False, armature_nodetype='NULL', bake_anim=True, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode='COPY', embed_textures=False)
for x in a[1:]: uno(*x.rsplit("=", 1))
