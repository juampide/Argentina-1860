#!/usr/bin/env python3
"""Engine-readiness check for an armature and its meshes: scale, root bone, deform-only count,
bone-count budget, name hygiene, unapplied mesh transforms.

In Blender:  ns = {}; exec(open(PATH).read(), ns); print(ns["rig_export_check"]("Armature", target="unreal"))
Check:       python rig_export_check.py --selftest
"""
import re
import sys

try:
    import bpy
except ImportError:
    bpy = None

TARGETS = {"unreal": {"max_bones": 256}, "unity": {"max_bones": 256}, "roblox": {"max_bones": 100},
           "web": {"max_bones": 64}, "film": {"max_bones": 10_000}}
BAD_NAME = re.compile(r"[^A-Za-z0-9_.\-]")


def check_names(names):
    issues = []
    seen = set()
    for n in names:
        if BAD_NAME.search(n):
            issues.append(f"bone '{n}': spaces/special characters")
        if n.lower() in seen:
            issues.append(f"bone '{n}': duplicate ignoring case")
        seen.add(n.lower())
    return issues


def rig_export_check(armature, target="unreal"):
    if bpy is None:
        raise RuntimeError("run inside Blender")
    arm = bpy.data.objects[armature]
    t = TARGETS[target]
    issues = []
    if any(abs(s - 1) > 1e-4 for s in arm.scale):
        issues.append(f"armature scale {tuple(round(s, 3) for s in arm.scale)} — apply scale")
    bones = arm.data.bones
    deform = [b for b in bones if b.use_deform]
    roots = [b for b in deform if b.parent is None]
    if len(roots) != 1:
        issues.append(f"{len(roots)} root deform bones — engines want exactly one root")
    if len(deform) > t["max_bones"]:
        issues.append(f"{len(deform)} deform bones exceeds {target} guide of {t['max_bones']}")
    issues += check_names([b.name for b in deform])
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and any(
        m.type == "ARMATURE" and m.object == arm for m in o.modifiers)]
    for m in meshes:
        if any(abs(s - 1) > 1e-4 for s in m.scale) or any(abs(r) > 1e-4 for r in m.rotation_euler):
            issues.append(f"mesh '{m.name}': unapplied rotation/scale")
    return {"armature": arm.name, "target": target, "deform_bones": len(deform),
            "control_bones": len(bones) - len(deform), "meshes": [m.name for m in meshes],
            "issues": issues, "ok": not issues}


def selftest():
    assert check_names(["spine_01", "Hand.L"]) == []
    assert len(check_names(["upper arm", "Spine", "spine"])) == 2
    if bpy is None:
        print("selftest ok (pure checks; Blender checks skipped)")
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    ad = bpy.data.armatures.new("rig")
    arm = bpy.data.objects.new("rig", ad)
    sc.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    root = ad.edit_bones.new("root"); root.head, root.tail = (0, 0, 0), (0, 0.2, 0)
    hip = ad.edit_bones.new("pelvis"); hip.head, hip.tail = (0, 0, 1), (0, 0, 1.2); hip.parent = root
    ctrl = ad.edit_bones.new("CTRL_foot"); ctrl.head, ctrl.tail = (0, 0, 0), (0, 0.3, 0)
    bpy.ops.object.mode_set(mode="OBJECT")
    ad.bones["CTRL_foot"].use_deform = False
    r = rig_export_check("rig")
    assert r["ok"] and r["deform_bones"] == 2 and r["control_bones"] == 1, r
    arm.scale = (100, 100, 100)
    assert not rig_export_check("rig")["ok"]
    print("selftest ok: clean rig passes (2 deform, 1 control); scaled armature flagged — blender ok")


if __name__ == "__main__":
    if "--selftest" in sys.argv:
        selftest()
