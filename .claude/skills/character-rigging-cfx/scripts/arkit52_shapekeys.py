#!/usr/bin/env python3
"""Create or verify the 52 ARKit face blendshapes (exact names) on a mesh's shape keys.
New keys start identical to the basis — sculpt each one afterwards.

In Blender:  ns = {}; exec(open(PATH).read(), ns)
             ns["ensure_arkit"]("Head")        # adds missing keys
             ns["verify_arkit"]("Head")        # reports missing/extra names
Check:       python arkit52_shapekeys.py --selftest
"""
import sys

try:
    import bpy
except ImportError:
    bpy = None

_SIDES = ["eyeBlink", "eyeLookDown", "eyeLookIn", "eyeLookOut", "eyeLookUp", "eyeSquint", "eyeWide"]
ARKIT52 = (
    [f"{n}{s}" for s in ("Left", "Right") for n in _SIDES]
    + ["jawForward", "jawLeft", "jawRight", "jawOpen",
       "mouthClose", "mouthFunnel", "mouthPucker", "mouthLeft", "mouthRight",
       "mouthSmileLeft", "mouthSmileRight", "mouthFrownLeft", "mouthFrownRight",
       "mouthDimpleLeft", "mouthDimpleRight", "mouthStretchLeft", "mouthStretchRight",
       "mouthRollLower", "mouthRollUpper", "mouthShrugLower", "mouthShrugUpper",
       "mouthPressLeft", "mouthPressRight", "mouthLowerDownLeft", "mouthLowerDownRight",
       "mouthUpperUpLeft", "mouthUpperUpRight",
       "browDownLeft", "browDownRight", "browInnerUp", "browOuterUpLeft", "browOuterUpRight",
       "cheekPuff", "cheekSquintLeft", "cheekSquintRight",
       "noseSneerLeft", "noseSneerRight", "tongueOut"]
)


def compare(existing):
    ex = set(existing)
    return {"missing": [n for n in ARKIT52 if n not in ex],
            "case_mismatch": sorted(e for e in ex if e not in ARKIT52 and e.lower() in {n.lower() for n in ARKIT52})}


def ensure_arkit(obj_name):
    if bpy is None:
        raise RuntimeError("run inside Blender")
    ob = bpy.data.objects[obj_name]
    if not ob.data.shape_keys:
        ob.shape_key_add(name="Basis", from_mix=False)
    have = {k.name for k in ob.data.shape_keys.key_blocks}
    added = [n for n in ARKIT52 if n not in have]
    for n in added:
        ob.shape_key_add(name=n, from_mix=False)
    return {"object": ob.name, "added": len(added), "total_arkit": len(ARKIT52)}


def verify_arkit(obj_name):
    ob = bpy.data.objects[obj_name]
    names = [k.name for k in ob.data.shape_keys.key_blocks] if ob.data.shape_keys else []
    return compare(names)


def selftest():
    assert len(ARKIT52) == 52 and len(set(ARKIT52)) == 52
    c = compare(["jawopen", "eyeBlinkLeft"])
    assert "jawOpen" in c["missing"] and c["case_mismatch"] == ["jawopen"]
    if bpy is None:
        print("selftest ok (pure checks; Blender checks skipped)")
        return
    bpy.ops.wm.read_factory_settings(use_empty=False)
    r = ensure_arkit("Cube")
    assert r["added"] == 52 and verify_arkit("Cube")["missing"] == []
    assert ensure_arkit("Cube")["added"] == 0
    print("selftest ok: 52 unique ARKit names created once, idempotent — blender ok")


if __name__ == "__main__":
    if "--selftest" in sys.argv:
        selftest()
