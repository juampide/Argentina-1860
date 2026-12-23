# Building rigs

## Tools
| Tool | Notes |
|---|---|
| Rigify (Blender, free) | Meta-rig → generated rig with FK/IK, spine, face (optional); customise via rig types |
| Auto-Rig Pro (paid add-on) | Fast, game export presets (Unreal/Unity), retargeting, face rig |
| Unreal Control Rig | Rig inside Unreal for animation and procedural motion; IK Rig + IK Retargeter for retargeting |
| Custom | Mechs, vehicles, creatures — bones + constraints + drivers |

## Anatomy of a good rig
- Root bone at origin (ground, between feet) — engines need it for root motion.
- Deform bones: clean hierarchy, no constraints needed at export.
- Control bones: shapes, colours (left/right/centre), locked channels the animator shouldn't use.
- Mechanism bones (MCH): IK chains, helpers — hidden.
- Naming: `DEF-`, `CTRL-`/`ORG-`, `MCH-` prefixes (Rigify convention); `.L/.R` suffixes for mirroring.

## FK/IK
- IK chains: 2 bones for limbs, pole target in front of the knee/behind the elbow.
- FK for arcs (arms swinging, tails); IK for contact (feet planted, hands on objects).
- Snapping FK↔IK without pops; IK stretch off or limited for realism.
- Foot roll: heel, ball and toe pivots on one control.

## Space switching
Hand to prop, head following body or world, weapon in left/right hand — constraints with
animatable influence.

## Mechanical rigs
Pistons (stretch-to / damped track pairs), wheels (rotation from distance via driver: θ = d / r),
tracks (curve + array), doors (hinge with limits). Hard objects: rigid parenting, no weights.
