# Deformation topology

## Body
- Quads in all deforming areas; triangles hidden in flat, non-deforming spots.
- Elbows and knees: 3 loops across the joint (one at the crease, one either side), denser on the
  inside of the bend.
- Shoulders: loops following the deltoid and pectoral; allow the arm to rise above 90°.
- Hips/groin: loops that let the leg lift and stride; buttock crease loop.
- Fingers: 3 loops per knuckle; separate nails if needed.
- Poles (5+ edges) away from joint creases.
- Rest pose: A-pose (arms ~45°) deforms shoulders better for most games; T-pose for some pipelines.
  Slight bends at elbows and knees help IK.

## Face
- Concentric loops around eyes and mouth (orbicularis), nasolabial fold loop from the nose wing to
  the mouth corner, loops for eyelids (at least 2–3 across the lid), jaw line.
- Enough resolution at the mouth corners for smiles and phonemes.
- Separate eyes, teeth, tongue as objects (easier rigging).

## Real-time budgets (guidance — check the target)
| Target | Character triangles |
|---|---|
| Roblox avatar parts / mobile | low thousands to ~10k (Roblox has per-asset limits — check the Creator Hub) |
| Mobile game | 5–20k |
| PC/console game hero | 50–100k+ (more with Nanite skeletal meshes in newer Unreal versions) |
| Film | subdivision cage + displacement |

## Anatomy for modellers
Head-heights: realistic adult ≈7.5 heads; heroic 8–8.5; stylised 3–6; chibi 2–3. Keep landmarks:
elbow at waist, wrist at crotch level, knees halfway between hip and heel.
