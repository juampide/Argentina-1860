import sys, bpy, traceback
sys.path.insert(0, "D:/Unity/Descargas/terceros/Humans/src"); sys.path.insert(0, "C:/Users/DENACI~1/AppData/Local/Temp/claude/d087e68c5a312b09/29447f63-4712-4834-abaa-3f6f2369616e/scratchpad")
try:
    import hum_build, hum_rig, hum_body, hum_head, hum_faces, hum_scene, hum_builds
    import hum_epoca
    sc = hum_build.scene(); bpy.context.window.scene = sc
    ob, src, rig = hum_build.build_head(sc)
    hum_build.paint(ob)
    sk = hum_rig.Skeleton(src); bi = hum_body.BodyIndex(src, rig)
    C0 = hum_head.full_coords(src, rig)
    body = hum_body.build(sc, bi, C0, materials=[hum_scene.clay("M_BodyClay",(0.8,0.6,0.5,1))])
    hum_faces.add_shape_keys(ob, src, rig, sk, body, bi)
    hum_builds.split_keys(ob, body, sk)
    hum_build.build_hair(ob)
    bpy.ops.wm.save_as_mainfile(filepath="D:/Unity/Descargas/terceros/humans_out/humans_epoca.blend")
    print("DONE")
except Exception:
    traceback.print_exc()
