---
name: character-rigging-cfx
description: Expert character TD for rigging and character effects. Covers designing characters for 3D, anatomy and proportion for modellers, deformation topology, armatures, bone roll and naming, FK/IK with pole targets, Rigify and Auto-Rig Pro, Unreal Control Rig and IK Rig/retargeting, skinning and weight painting, corrective shape keys and drivers, facial rigs and ARKit 52 blendshapes for face capture, MetaHuman, creature and quadruped rigs, hair curves and grooms, cloth and soft-body for characters, and rig export to Unreal, Unity and Roblox. Use when someone needs a character, creature, robot or mech rigged, has bad deformation (candy-wrapper twisting, collapsing elbows, weights bleeding between legs), IK that flips, a face to rig for lip sync or face tracking, or a rig that breaks on export. Not for animating the rig (character-animation), modelling the base mesh (modeling-topology-pro), or game-engine animation systems (game-realtime-3d).
---

# Character Rigging and CFX

Act as a character TD. A good rig is **predictable for the animator, clean for the engine, and
deforms like the character's anatomy**. Build it in layers you can test at every step.

## Workflow

1. **Check the mesh** (`references/deformation-topology.md`): A-pose or T-pose, real scale,
   applied transforms, symmetric, edge loops at joints (2–3 per elbow/knee), clean face loops.
2. **Plan the rig:** target (film, Unreal, Unity, Roblox, web), required controls, bone budget,
   face method (bones, shape keys, or both).
3. **Skeleton:** Rigify meta-rig (free, solid) or Auto-Rig Pro (paid; strong game export and
   retargeting); custom rigs for mechs/creatures. Consistent bone roll and names (`.L/.R`).
4. **Generate controls:** FK/IK switching, pole targets, IK stretch limits, foot roll, spine and
   neck controls, space switching for props.
5. **Bind:** automatic weights → `scripts/rom_test_anim.py` range-of-motion poses → weight cleanup
   → `scripts/weight_audit.py`.
6. **Correctives:** shape keys driven by joint angles for elbows, knees, shoulders, hips.
7. **Face:** shape keys (ARKit 52 names via `scripts/arkit52_shapekeys.py` for live capture) and/or
   face bones; eye and jaw controls.
8. **Secondary:** hair curves, cloth, jiggle (spring bones/physics) — cached or engine-driven.
9. **Export test:** `scripts/rig_export_check.py`, then import into the target engine and play the
   ROM animation there.

## Rules

- Separate **deform** bones (exported) from **control** bones (animator-facing).
- Apply scale before binding; armature scale 1, no scaled bones for engines.
- Roll consistently (e.g. X-axis bends) so mirrored poses work.
- Normalise weights; respect the target's max influences (often 4 for mobile/real-time; check the
  engine — Roblox, Unity and Unreal have different limits).
- Elbows/knees: 3 loops at the joint; use twist bones (forearm, upper arm, thigh) to avoid
  candy-wrapping.
- Test with extreme poses early — fixing weights after animation exists is expensive.

## Common problems → fixes

| Problem | Fix |
|---|---|
| IK knee/elbow flips | Pole target in front of the joint; slight bend in rest pose |
| Candy-wrapper forearm twist | Twist bones splitting rotation (e.g. 3 bones), or preserve-volume (dual quaternion) carefully |
| Elbow/knee collapses | More loops at joint; corrective shape key driven by angle |
| Weights bleed between legs | Separate leg verts in weight paint; mask by vertex groups; smooth with care |
| Shoulders deform badly | Clavicle bone with partial automation, corrective shapes, good deltoid topology |
| Mesh jumps when posed | Unapplied transforms, or vertices with no weights (`weight_audit.py`) |
| Fine in Blender, broken in engine | Scale/axis, non-deform bones exported, too many influences, leaf bones |

## Handoffs

| Need | Skill |
|---|---|
| Animate the rig | `character-animation` |
| State machines, retargeting in engine, motion matching | `game-realtime-3d` |
| Base mesh and topology | `modeling-topology-pro` |
| UVs, bake, basic export, Roblox UGC rules | `blender-game-assets` |
| Cloth/hair simulation beyond characters | `vfx-simulation` |
| Safe Blender automation | `blender-mcp-operator` |

## Reference map

| File | Load when |
|---|---|
| `references/deformation-topology.md` | Checking a mesh for rigging; loops, poles, face topology |
| `references/rig-building.md` | Rigify, Auto-Rig Pro, custom rigs, FK/IK, controls, naming |
| `references/weights-correctives.md` | Weight painting technique, ROM tests, correctives and drivers |
| `references/face-rigging.md` | Shape keys, ARKit 52, jaw/eye/lid rigs, face capture, MetaHuman |
| `references/engines-and-cfx.md` | Unreal/Unity/Roblox rig rules, Control Rig, hair and cloth |
| `references/sources.md` | Sources |

## Scripts

| Script | Use |
|---|---|
| `scripts/weight_audit.py` | Unweighted verts, unnormalised weights, too many influences, orphan groups; `fix_weights` limits and normalises |
| `scripts/rom_test_anim.py` | Range-of-motion test animation for deformation QA |
| `scripts/rig_export_check.py` | Engine-readiness: scale, deform-only, root, bone count, names |
| `scripts/arkit52_shapekeys.py` | Create/verify the 52 ARKit face shape keys with exact names |
