#!/usr/bin/env python3
"""Range-of-motion (ROM) test animation: each chosen pose bone bends to +/- limits in turn,
so you can scrub the timeline and spot bad deformation. Writes to a new action "ROM_test".

In Blender:  ns = {}; exec(open(PATH).read(), ns)
             ns["rom_test"]("Armature", bones=None, angle=80, frames_per_move=10)   # None = all deform bones
Check:       python rom_test_anim.py --selftest
"""
import math
import sys

try:
    import bpy
except ImportError:
    bpy = None

AXES = ("X", "Z")


def schedule(bones, frames_per_move=10, start=1, axes=AXES):
    """Per bone and axis: rest -> +angle -> -angle -> rest. Returns [(frame, bone, axis, sign)]."""
    keys, f = [], start
    for b in bones:
        for ax in axes:
            for sign in (0, 1, -1, 0):
                keys.append((f, b, ax, sign))
                f += frames_per_move
    return keys, f


def rom_test(armature, bones=None, angle=80.0, frames_per_move=10, start=1):
    if bpy is None:
        raise RuntimeError("run inside Blender")
    arm = bpy.data.objects[armature]
    if bones is None:
        bones = [b.name for b in arm.data.bones if b.use_deform]
    arm.animation_data_create()
    arm.animation_data.action = bpy.data.actions.new("ROM_test")
    keys, end = schedule(bones, frames_per_move, start)
    for f, bname, ax, sign in keys:
        pb = arm.pose.bones[bname]
        pb.rotation_mode = "XYZ"
        rot = [0.0, 0.0, 0.0]
        rot["XYZ".index(ax)] = math.radians(angle) * sign
        pb.rotation_euler = rot
        pb.keyframe_insert("rotation_euler", frame=f)
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = start, end - frames_per_move
    return {"action": "ROM_test", "bones": len(bones), "frames": [start, end - frames_per_move]}


def selftest():
    keys, end = schedule(["a", "b"], 10, 1)
    assert len(keys) == 16 and keys[1] == (11, "a", "X", 1) and end == 161, (keys[:3], end)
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
    b = ad.edit_bones.new("upperarm"); b.head, b.tail = (0, 0, 0), (0, 0, 1)
    bpy.ops.object.mode_set(mode="OBJECT")
    r = rom_test("rig", angle=90, frames_per_move=5)
    sc.frame_set(6)
    x = arm.pose.bones["upperarm"].rotation_euler.x
    assert abs(math.degrees(x) - 90) < 0.01, x
    print(f"selftest ok: ROM action on {r['bones']} bone, frames {r['frames']}, +90 deg at frame 6 — blender ok")


if __name__ == "__main__":
    if "--selftest" in sys.argv:
        selftest()
