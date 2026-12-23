#!/usr/bin/env python3
"""Weight audit for skinned meshes: unweighted verts, unnormalised weights, too many influences,
vertex groups with no matching deform bone, and deform bones with no group — plus a fixer.

In Blender:  ns = {}; exec(open(PATH).read(), ns); print(ns["weight_audit"]("Body", max_influences=4))
             ns["fix_weights"]("Body", max_influences=4)   # limit + normalise (save a version first)
Check:       python weight_audit.py --selftest
"""
import json
import sys

try:
    import bpy
except ImportError:
    bpy = None


def analyse(vert_weights, group_names, bone_names, max_influences=4, tol=0.01):
    """vert_weights: list of {group_name: weight}. Pure and testable."""
    zero, unnorm, over = [], [], []
    for i, w in enumerate(vert_weights):
        nz = {g: v for g, v in w.items() if v > 1e-6 and g in bone_names}
        s = sum(nz.values())
        if s <= 1e-6:
            zero.append(i)
        elif abs(s - 1) > tol:
            unnorm.append(i)
        if len(nz) > max_influences:
            over.append(i)
    orphan_groups = sorted(set(group_names) - set(bone_names))
    unused_bones = sorted(set(bone_names) - set(group_names))
    return {"verts": len(vert_weights), "zero_weight": len(zero), "unnormalised": len(unnorm),
            "over_max_influences": len(over), "orphan_groups": orphan_groups,
            "deform_bones_without_group": unused_bones,
            "sample_zero": zero[:10], "ok": not (zero or unnorm or over)}


def weight_audit(obj_name, max_influences=4, armature=None):
    if bpy is None:
        raise RuntimeError("run inside Blender")
    ob = bpy.data.objects[obj_name]
    arm = armature and bpy.data.objects[armature]
    if not arm:
        mod = next((m for m in ob.modifiers if m.type == "ARMATURE" and m.object), None)
        arm = mod.object if mod else ob.parent if ob.parent and ob.parent.type == "ARMATURE" else None
    if arm is None:
        return {"error": "no armature found (modifier or parent)"}
    deform = [b.name for b in arm.data.bones if b.use_deform]
    names = {g.index: g.name for g in ob.vertex_groups}
    vw = [{names[g.group]: g.weight for g in v.groups} for v in ob.data.vertices]
    r = analyse(vw, list(names.values()), deform, max_influences)
    r.update(object=ob.name, armature=arm.name, deform_bones=len(deform))
    return r


def limit_and_normalise(weights, max_influences=4):
    """Keep the strongest N influences and normalise to 1 (pure)."""
    top = sorted(weights.items(), key=lambda kv: -kv[1])[:max_influences]
    s = sum(v for _, v in top)
    return {g: v / s for g, v in top} if s > 1e-9 else {}


def fix_weights(obj_name, max_influences=4):
    if bpy is None:
        raise RuntimeError("run inside Blender")
    ob = bpy.data.objects[obj_name]
    names = {g.index: g.name for g in ob.vertex_groups}
    changed = 0
    for v in ob.data.vertices:
        cur = {names[g.group]: g.weight for g in v.groups}
        new = limit_and_normalise(cur, max_influences)
        if not new or all(abs(new.get(k, 0) - w) < 1e-6 for k, w in cur.items()):
            continue
        for gname in cur:
            vg = ob.vertex_groups[gname]
            if gname in new:
                vg.add([v.index], new[gname], "REPLACE")
            else:
                vg.remove([v.index])
        changed += 1
    return {"object": ob.name, "verts_changed": changed}


def selftest():
    r = analyse([{"a": 1.0}, {"a": 0.5, "b": 0.3}, {}, {"a": .2, "b": .2, "c": .2, "d": .2, "e": .2}],
                ["a", "b", "c", "d", "e", "stray"], ["a", "b", "c", "d", "e", "unused"], max_influences=4)
    assert r["zero_weight"] == 1 and r["unnormalised"] == 1 and r["over_max_influences"] == 1
    assert r["orphan_groups"] == ["stray"] and r["deform_bones_without_group"] == ["unused"]
    ln = limit_and_normalise({"a": .4, "b": .4, "c": .1, "d": .05, "e": .05}, 2)
    assert set(ln) == {"a", "b"} and abs(sum(ln.values()) - 1) < 1e-9
    if bpy is None:
        print("selftest ok (pure checks; Blender checks skipped)")
        return
    import bmesh
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    me = bpy.data.meshes.new("leg")
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.3, 0.3, 2.0), verts=bm.verts)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 0.5], cuts=6)
    bm.to_mesh(me)
    ob = bpy.data.objects.new("leg", me)
    sc.collection.objects.link(ob)
    ad = bpy.data.armatures.new("rig")
    arm = bpy.data.objects.new("rig", ad)
    sc.collection.objects.link(arm)
    vl = bpy.context.view_layer
    vl.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    b1 = ad.edit_bones.new("thigh"); b1.head, b1.tail = (0, 0, 1), (0, 0, 0)
    b2 = ad.edit_bones.new("shin"); b2.head, b2.tail = (0, 0, 0), (0, 0, -1); b2.parent = b1
    bpy.ops.object.mode_set(mode="OBJECT")
    for o in sc.objects:
        o.select_set(o in (ob, arm))
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    r = weight_audit("leg")
    assert r["zero_weight"] == 0 and r["deform_bones"] == 2, r
    fix_weights("leg", 4)
    r = weight_audit("leg")
    assert r["ok"], r
    ob.vertex_groups["shin"].remove([0])
    ob.vertex_groups["thigh"].remove([0])
    r2 = weight_audit("leg")
    assert r2["zero_weight"] == 1 and not r2["ok"], r2
    print("selftest ok: auto-weights normalised by fix_weights; removed weights caught — blender ok")


if __name__ == "__main__":
    if "--selftest" in sys.argv:
        selftest()
    elif bpy:
        print(json.dumps(weight_audit(sys.argv[-1]), indent=1))
