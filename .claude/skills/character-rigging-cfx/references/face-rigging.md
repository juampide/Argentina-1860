# Face rigging

## Methods
| Method | Pros | Cons |
|---|---|---|
| Shape keys (blendshapes) | Precise sculpted shapes, engine-friendly, matches face capture | Many shapes to sculpt; linear blends |
| Face bones | Fewer assets, procedural, good for jaw/eyes/brows | Harder for subtle shapes |
| Hybrid | Bones for jaw/eyes/head, shapes for expression | Most common in games and film |

## ARKit 52 (face capture standard)
Apple's 52 blendshape names are used by iPhone face capture apps and many pipelines (Live Link
Face, Rokoko Face, etc.). `scripts/arkit52_shapekeys.py` creates/verifies them with exact names:
eyes (blink, look in/out/up/down, squint, wide ×2 sides), jaw (open, forward, left, right),
mouth (close, funnel, pucker, left/right, smile, frown, dimple, stretch, roll, shrug, press, lower
down, upper up), brows (down ×2, inner up, outer up ×2), cheeks (puff, squint ×2), nose sneer ×2,
tongue out.

## Lip sync basics
Preston Blair-style mouth set (A/I, E, O, U, M/B/P, F/V, L, W/Q, rest) or visemes; jaw does the
heavy lifting, lips shape the sound. See `character-animation`.

## Eyes
Aim constraint to a target control; lids follow the eye rotation slightly (driver) — avoids dead eyes.

## MetaHuman (Unreal)
High-fidelity digital humans with a standard face rig; MetaHuman Animator for capture; 5.7+ added
Python/Blueprint batch assembly; 5.9 lets MetaHuman Animator be driven by Python; markerless
body capture is beta (single performer, static camera, Windows). Custom meshes can be conformed
via UV correspondence (check current docs).
