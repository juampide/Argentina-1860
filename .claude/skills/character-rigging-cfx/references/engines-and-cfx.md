# Engines and character effects

## Unreal
- Skeletal mesh + skeleton asset; IK Rig + IK Retargeter to share animation between skeletons;
  Control Rig for in-engine rigging and procedural motion; physics assets for ragdoll.
- Root bone at origin for root motion; scale 1.
- Grooms (hair) via Alembic; cloth via Chaos Cloth / panel cloth.

## Unity
- Humanoid avatar (Mecanim) maps bones for retargeting; Generic for creatures/props.
- Up to 4 bone influences per vertex by default (configurable in quality settings).

## Roblox
- R15 avatar standard; custom rigs via Studio's Avatar tools; skinned meshes supported.
- Avatar items, bodies and layered clothing have strict specs (triangles, textures, bounds, cage
  meshes) — see `blender-game-assets` and always confirm on the live Creator Hub.

## Hair
- Blender hair curves + Geometry Nodes for grooming (clumping, frizz); render as curves in Cycles/EEVEE.
- Games: hair cards (textured strips) for most targets; strand-based grooms for high-end Unreal.

## Cloth and soft bodies
- Blender cloth sim with pinning groups; collision on the body proxy; bake before render.
- Blender 5.2 added experimental Geometry Nodes hair/cloth physics (XPBD) — no self-collision yet;
  fine for secondary motion experiments, not production.
- Games: Unreal Chaos Cloth, Unity Cloth, or bones driven by springs (jiggle).
