# Triage: Finding → Cause → Repair

Codes are the ones `anim_doctor.py` prints. Limits live in `LIM` at the top of the script and scale with character height.

| Code | Measures | Most likely cause | Repair (cheapest first) |
|------|----------|-------------------|-------------------------|
| `pen` | limb vertices inside torso or the other limb, deeper than 1.5 cm | hand/foot target too close to the body; elbow or knee swivelled inward; inherited from the idle | 1 check frame 1: if present there, fix the shared pose. 2 move the target 2–3 cm out. 3 swivel the pole. |
| `poke` | a skinned layer crossing to the wrong side of another | inner layer not hidden or hidden by a rest-pose mask; weights differ at a joint | mask only vertices covered in every action; displace the inner layer inward under the outer; match weights locally |
| `hyper` | elbow or knee passes through straight | IK target at or beyond reach; pelvis too high | lower the pelvis, shorten the step, keep ≥ 10° bend |
| `stretch` | limb at > 97.5 % reach for many frames | design key at the edge of reach | bring the target in; reach under 0.92 |
| `bend` | wrist/ankle > 110° from rest | target orientation the joint cannot give | rotate the grip or foot target, or turn the body so the forearm approaches from a better side |
| `hinge_step` | joint angle jumps > 45°/frame | two different solutions on neighbouring frames, pole flip | replace the island by interpolation of its neighbours, then smooth |
| `pop` | acceleration spike on one frame | stray key, flipped quaternion, constraint influence switching | inspect ±1 frame; delete or re-key |
| `flip` | quaternion sign change between keys | keys written without continuity | `q.make_compatible(prev)` over the curve |
| `scale` | animated bone scale | stretch-to or stray keys | remove scale curves |
| `speed` | segment faster than a body moves | too much arc in too few frames | more frames or less arc; check the chain order (hips → chest → arm → hand) |
| `slide` | planted foot moves > 5 mm/frame | horizontal travel not finished at contact; IK target animated while planted | finish travel before touchdown; hold the target |
| `floor` | foot below ground | heel/toe pivot wrong, pelvis drop | pivot on ball when the heel is up, on the heel when the toe is up |
| `zmp` | zero-moment point outside the feet | body translates faster than legs can push; foot lifted while loaded | retime the weight shift; move the pelvis over the stance foot first; shorten the step |
| `com` | centre-of-mass acceleration beyond legs or gravity | snap lunge, snap drop | S-curve over more frames |
| `seam` | first and last pose differ | clip does not return to the shared pose | ease the ends into the idle pose |
| `drift` | pelvis travels, root does not | in-place clip that forgot to come back, or missing root motion | return to start, or bake travel onto the root |

## Repair tools (all scriptable through MCP)

**Shared pose first.** If the idle or guard is wrong, copy it to a new action, fix the limb chain there, and make every clip start and end on it (ease the first/last 4–5 frames toward it).

**Controller + temporary IK, then bake.** For anything held with one or two hands or planted on the ground: an empty drives the prop; hand targets are children of it; temporary IK with pole targets on the limbs; solve; bake to FK keys; delete the temporaries. Keeps both hands exactly on the prop.

**Feasibility before solving.** For each key: reach = |limb root → target| / limb length < 0.92; angle between the prop direction and the body's forward within what the wrist allows (about ±50° for a two-handed grip).

**Islands.** When neighbouring frames sit in different solutions, replace the run by interpolation of the frames around it if that lowers the total cost; plain smoothing cannot merge them.

**Centre-of-mass planning.** Sample the COM and the support polygon per frame, find the smooth COM path closest to the design whose zero-moment point stays inside the support (multi-scale bump moves, not single points), move the pelvis by the difference / 0.82. Use the smaller neighbouring polygon at contact changes.

**Root motion.** Author in world space with the root still; then key the root to the smoothed, monotonic pelvis advance and re-key its direct children so nothing moves in the world. Controls that are static in the world should ride with the root.

**Layers.** Mask an inner layer only where it is covered in every frame of every action (erode one ring); add a small inward displacement under the outer layer for the rest.

**Thresholds.** Low-pass the COM (two [1,2,1] passes) before differentiating. A single slow reversal is not a zig-zag. Carried props count toward the COM (about 2 % of body mass each).

## Non-humanoid or unmapped rigs

The kinematic checks need the role map. Without it the script still reports `flip`, `scale`, `poke`; add role names for the creature's limbs to `ROLES`, or pass a custom map, before reading balance or joint findings. Quadrupeds need their own mass table.
