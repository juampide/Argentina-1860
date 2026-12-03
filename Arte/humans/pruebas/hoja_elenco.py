import sys, bpy, os, traceback, math
sys.path.insert(0, "D:/Unity/Descargas/terceros/Humans/src"); sys.path.insert(0, "C:/Users/DENACI~1/AppData/Local/Temp/claude/d087e68c5a312b09/29447f63-4712-4834-abaa-3f6f2369616e/scratchpad")
try:
    bpy.ops.wm.open_mainfile(filepath="D:/Unity/Descargas/terceros/humans_out/humans_epoca.blend")
    import hum_build, hum_faces, hum_scene, hum_epoca
    sc = hum_build.scene(); bpy.context.window.scene = sc
    w = bpy.data.worlds.new("W"); w.use_nodes=True
    w.node_tree.nodes["Background"].inputs[0].default_value=(0.35,0.35,0.37,1); sc.world=w
    for nm,rot,en in (("key",(math.radians(60),0,math.radians(-25)),3.5),("fill",(math.radians(75),0,math.radians(40)),1.5)):
        ld=bpy.data.lights.new(nm,'SUN'); ld.energy=en
        lo=bpy.data.objects.new(nm,ld); sc.collection.objects.link(lo); lo.rotation_euler=rot
    head = bpy.data.objects["Head"]; hum_build.aim_cameras(head)
    E=(0.05,0.10,0.85); M=(0.04,0.30,0.66); I=(0.02,0.75,0.23); A=(0.75,0.0,0.25)
    H=[dict(seed=21,anc=M,tono=0.35,edad=0.2,pelo="Peinado",barba="Patillas",color="negro"),
       dict(seed=22,anc=E,edad=0.2,pelo="Peinado",barba="ShortSideburns+Mustache",color="castano"),
       dict(seed=23,anc=E,edad=0.5,pelo="Entradas",barba="Manubrio",color="canoso"),
       dict(seed=24,anc=E,edad=0.3,pelo="Corto",barba="BarbaCorta+Mustache",color="rubio_oscuro",iris="blue"),
       dict(seed=25,anc=E,edad=0.3,pelo="Melena",barba="Full+Manubrio",color="castano_oscuro"),
       dict(seed=26,anc=M,tono=0.45,edad=0.25,pelo="Gaucho",barba="Manubrio",color="negro"),
       dict(seed=27,anc=I,tono=0.55,edad=0.2,pelo="Corto",barba="Candado",color="negro"),
       dict(seed=28,anc=E,edad=0.15,pelo="Peinado",barba=None,color="castano_claro"),
       dict(seed=29,anc=E,edad=0.45,pelo="Entradas",barba="Patillas",color="canoso"),
       dict(seed=30,anc=A,tono=0.8,edad=0.2,pelo="Corto",barba="Manubrio",color="negro"),
       dict(seed=31,anc=M,tono=0.4,edad=0.3,pelo="Gaucho",barba="Full+Manubrio",color="negro"),
       dict(seed=32,anc=E,edad=0.25,pelo="Peinado",barba="BarbaCorta+Mustache",color="colorado",iris="green")]
    Mu=[dict(seed=41,sexo="f",anc=E,edad=0.15,pelo="RodeteBajo",color="castano",cejas="Thin"),
        dict(seed=42,sexo="f",anc=M,tono=0.35,edad=0.15,pelo="RodeteAlto",color="negro",cejas="Thin"),
        dict(seed=43,sexo="f",anc=E,edad=0.12,pelo="Bucles",color="castano_oscuro",cejas="Thin"),
        dict(seed=44,sexo="f",anc=I,tono=0.5,edad=0.2,pelo="Suelta",color="negro",cejas="Normal"),
        dict(seed=45,sexo="f",anc=E,edad=0.12,pelo="Trenza",color="castano_claro",cejas="Thin"),
        dict(seed=46,sexo="f",anc=E,edad=0.45,pelo="RodeteBajo",color="canoso",cejas="Normal"),
        dict(seed=47,sexo="f",anc=A,tono=0.75,edad=0.15,pelo="Bucles",color="negro",cejas="Thin"),
        dict(seed=48,sexo="f",anc=E,edad=0.2,pelo="Suelta",color="rubio_oscuro",cejas="Thin",iris="blue")]
    os.makedirs(hum_scene.ROOT+"/renders/_tmp", exist_ok=True)
    for nombre,lista,cols in (("hombres",H,6),("mujeres",Mu,4)):
        paths=[]
        for i,c in enumerate(lista):
            f = hum_epoca.cara_epoca(**c)
            hum_epoca.aplicar(head, f); bpy.context.view_layer.update()
            for v in ("Front","34"):
                paths.append(hum_scene.render(sc, bpy.data.objects["Cam_"+v], hum_scene.ROOT+f"/renders/_tmp/{nombre}{i}_{v}.png", 380))
        print("SHEET", hum_scene.sheet(paths, cols, hum_scene.ROOT+f"/renders/{nombre}.png"))
except Exception:
    traceback.print_exc()
