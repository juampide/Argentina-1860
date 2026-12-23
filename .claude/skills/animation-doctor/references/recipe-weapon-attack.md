# Worked Recipe: Two-Handed Attack, Step, Root Motion (Knight)

One concrete application of the doctor loop. The generator (`tools/knight_swing.py`) and the project tests (`tests/knight_*.py`) belong to the original Knight project and are not part of this skill. On another project, use this file as a pattern, not as code to run.
Variants: `ns['apply_variant']('StepSwing_Right_Advance')` before `pipeline_step(restart=True)` gives the travelling version (strike on the left-foot step, right foot steps up, stop 0.30 m further on); `match_guard()` eases both ends into `AN_Knight_SwordIdle`; `bake_root_motion()` moves the travel onto `Root`. A from-scratch run takes four calls (~8 min) and lands at 66–67 of 67 checks.

## Workflow and Commands

Project files (Knight, `Kingdom_Characters_MPFB.blend`):

| File | Role |
|------|------|
| `tools/knight_swing.py` | generator: design tables `P`, body build, solver, COM planner, bake, `pipeline_step()` |
| `tests/knight_anatomy_test.py` | `audit(action)` / `report(A)`: 67 checks |
| `tests/knight_clip_test.py` | `build()` / `run(S, action)`: penetration and cloth pokes |
| `tests/knight_rig_audit.py` | `rig_audit()` / `rig_report()` |

## 1. Audit (2 calls, ~1 min)

```python
g={}; exec(open(ROOT+"/tests/knight_rig_audit.py").read(), g); g['rig_report'](g['rig_audit']())
g={}; exec(open(ROOT+"/tests/knight_anatomy_test.py").read(), g); g['report'](g['audit']("<reference action>"))
g={}; exec(open(ROOT+"/tests/knight_clip_test.py").read(), g); S=g['build'](); g['run'](S,"<reference action>")
```

## 2–4. Design and feasibility

Edit the `P` block (or add a variant, see `VARIANTS` in the generator). Tables are per frame:
`T` body tracks (pelvis, spine, feet), `PSI`/`THETA` blade yaw and pitch in world, `HPOS` hilt in the chest frame, `RHO_T` grip roll, `EDGE` frames where the edge must lead.
Then one call:

```python
ns=bpy.app.driver_namespace.setdefault('KSWNS',{}); ns.clear(); bpy.app.driver_namespace['KSW']={}
exec(open(ROOT+'/tools/knight_swing.py').read(), ns)
# ns['apply_variant']('<variant>')   # optional
r=ns['pipeline_step'](tlim=125, restart=True)      # prints body physics: ZMP margin, COM accel
```

## 5. Solve (3–4 more calls, ~8 min total)

```python
r=ns['pipeline_step'](tlim=140); print(r['stage'], r['log'])     # repeat until stage == 'done'
```

Stages: build → keys → pf1 → deisland → pf2 → bake1 → plan1 → guard → pf3 → bake2 → done.
Read the key costs in the log: a key above ~6 is a design problem (see pitfalls 3–4).

## 6. Test and iterate

Run the audit and the clip test on the new action. Typical fixes:

| FAIL | Fix |
|------|-----|
| phase frames | move the `PSI` deltas around the hit; the action window is where tip speed ≥ 45 % of peak |
| kinetic chain | shift `HPOS` so hands peak before the tip; steepen `PSI` after the hit |
| ZMP / COM accel | lengthen the weight shift, shorten the step, then `com_plan` + `rebuild_keep` |
| wrist / elbow limits in follow-through | hands back toward the midline, less blade-vs-chest angle |
| planted foot slide | finish horizontal travel before the foot touches down |
| arm in torso | hilt 2–3 cm further forward; never by lowering the penalty |

Small design edits do not need a full re-solve: `rebuild_keep()` → `perframe(sweeps=SMALL_SWEEPS)` → `bake()`.

## 8. Deliver

`finalize({...})` for pose markers; custom properties `root_motion`, `phase_frames`, `cancel_window_frame` (60 % of length); muted NLA track per action; `bake_root_motion()` for travelling clips; idle with the same guard; save.

## Design Rules

## Body
- Chest turns about 115° in total: coil −35° relative to the stance, follow-through +75°. Pelvis leads, spine twist 5/10/13° on spine_01/02/03.
- Pelvis yaw peak ≈ 2 frames before the hit, chest at the hit, hands ≈ the hit, tip just after.
- Step: lift the front foot about frame 5, heel strike frame 10, flat by 11. Rear heel rises during the push (pivot on the ball).
- Knees never straighter than 10°; the generator lowers the pelvis automatically.
- Head keeps looking at the target (gaze within 20°) while the chest turns under it.

## Physics
- A standing start cannot accelerate the COM faster than g·d/h, d = distance from COM to the pushing foot (about 3–5 m/s²).
- In single support the COM must be accelerating away from the stance foot or coasting over it: plan the push in double support first.
- To lift a foot, its load must already be zero: the planner uses the smaller neighbouring support polygon at contact changes.
- A travelling stop: the COM enters the last swing with ≥ 0.3 m/s and is braked by the front foot; do not stop the body before the second step.
- COM is low-passed (two [1,2,1] passes) before differentiating; 1 mm of key noise is 1 m/s² otherwise.

## Arms and sword
- Design the hilt in the chest frame; check reach = |shoulder→hand| / arm length < 0.92 for both arms.
- Left (pommel) hand sits ~15 cm behind the right along the blade: when the blade points left of the chest, the left arm has to cross; that is what limits the follow-through.
- Follow-through ends with the blade ~50° left of the chest and rising (pitch 30°+), not wrapped behind the body.
- Recovery: the blade returns with the chest (same relative angle as the guard), hands pull in.
- Do not demand edge alignment at the wind-up reversal: velocity there is undefined.

## Timing
- Game table from `animation/references/combat-animation.md`. Real cuts take longer (reversal to hit 0.15–0.25 s); the game action window of 3 frames is a deliberate stylisation, and tip speed lands near 36 m/s.
