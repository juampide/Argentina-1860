# Weights and correctives

## Workflow
1. Automatic weights (bone heat) as a start.
2. Range-of-motion animation (`scripts/rom_test_anim.py`): every joint to its limits.
3. Fix worst areas first: hips, shoulders, elbows, knees, neck, fingers.
4. Paint with normalise on; smooth sparingly; use masks and vertex selection.
5. `scripts/weight_audit.py` until clean.

## Rules
- Each vertex's weights sum to 1 (normalised).
- Max influences per vertex: follow the target (4 is a safe real-time default).
- No vertex with zero total weight on a deforming mesh.
- Vertex groups must match deform bone names exactly.
- Rigid parts (armour plates, buttons) → 100% to one bone.

## Correctives
- Shape key sculpted in the bad pose (e.g. elbow 120° bent), driven by the joint angle via a driver
  (0 at rest, 1 at the bend). Typical: elbows, knees, shoulders raised, hips flexed, wrists.
- Blender 5.1 added "Apply to Basis" for shape keys — useful when baking a fix into the rest shape.

## Dual quaternion vs linear blend
Dual quaternion keeps volume in twists (less candy-wrapping) but can bulge; engines mostly use
linear blend skinning — test what the target supports.
