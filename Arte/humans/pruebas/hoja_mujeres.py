import sys, bpy, os, traceback, math
sys.path.insert(0, "D:/Unity/Descargas/terceros/Humans/src"); sys.path.insert(0, "C:/Users/DENACI~1/AppData/Local/Temp/claude/d087e68c5a312b09/29447f63-4712-4834-abaa-3f6f2369616e/scratchpad")
try:
    blend = sys.argv[sys.argv.index("--")+1]; out = sys.argv[sys.argv.index("--")+2]; names = sys.argv[sys.argv.index("--")+3:]
    bpy.ops.wm.open_mainfile(filepath=blend)
    import hum_build, hum_faces, hum_scene, hum_epoca
    sc = hum_build.scene(); bpy.context.window.scene = sc
    w = bpy.data.worlds.new("W"); w.use_nodes=True
    w.node_tree.nodes["Background"].inputs[0].default_value=(0.35,0.35,0.37,1); sc.world=w
    for nm,rot,en in (("key",(math.radians(60),0,math.radians(-25)),3.5),("fill",(math.radians(75),0,math.radians(40)),1.5)):
        ld=bpy.data.lights.new(nm,'SUN'); ld.energy=en
        lo=bpy.data.objects.new(nm,ld); sc.collection.objects.link(lo); lo.rotation_euler=rot
    head = bpy.data.objects["Head"]; hum_build.aim_cameras(head)
    paths=[]
    os.makedirs(hum_scene.ROOT+"/renders/_tmp", exist_ok=True)
    for n in names:
        f = hum_epoca.cara_epoca(seed=43, sexo="f", edad=0.15, pelo=n, color="castano_oscuro", cejas="Thin")
        hum_epoca.aplicar(head, f); bpy.context.view_layer.update()
        for v in ("Front","34","Side","Back"):
            paths.append(hum_scene.render(sc, bpy.data.objects["Cam_"+v], hum_scene.ROOT+f"/renders/_tmp/w_{n}_{v}.png", 300))
    print("SHEET", hum_scene.sheet(paths, 8, hum_scene.ROOT+"/renders/"+out))
except Exception:
    traceback.print_exc()
