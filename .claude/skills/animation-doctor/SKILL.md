---
name: animation-doctor
description: Find what is wrong with any character animation in Blender and pick the fastest correct repair. Rig-agnostic diagnostics (penetration, joint jumps, foot slide, balance and physics, quaternion flips, cloth layers, root motion) with cause and fix for every finding. Use when an animation looks wrong, clips, pops, floats, slides, feels weightless, before export, when building a new animation, or when judging someone else's clip.
---

# Animation Doctor

Measure first, then repair the cause, then look. For any armature the script can map (UE, Mixamo, Rigify, MakeHuman/MPFB naming), any action: locomotion, combat, idle, interaction.

## When to Use

- "Something is off": clipping, pops, sliding feet, floating or weightless motion, twisted wrists, stiff limbs
- Before export or hand-off: one pass over every action in the file
- New animation: set acceptance criteria before the first key, re-check after every bake
- Reviewing or fixing clips made by someone else

## The Loop (minutes, not hours)

```
1 SCAN      diagnose_all()                 one line per action, ~2 s each
2 READ      diagnose("Action")             ranked findings: value, frame, cause, fix
3 CLASSIFY  which layer owns the problem   see table below
4 REPAIR    smallest tool for that layer   references/triage.md
5 RE-SCAN   same command; no new findings, old one gone
6 LOOK      ID-colour stills, then slow motion   references/review-renders.md
```

```python
import os; g={}; exec(open(os.path.expanduser("~/.claude/skills/animation-doctor/scripts/anim_doctor.py")).read(), g)
g['diagnose_all']()                 # every action that animates the rig
R=g['diagnose']("ActionName")       # R['findings'], R['info'], R['map'] (bone roles it detected)
```

The script changes nothing in the file. If `R['map']` misses a limb, the rig uses names it does not know: add them to `ROLES` in the script before trusting the result.

## Classify: Which Layer Owns the Problem

Fix problems in this order. A fault in an upper row makes every row below it look broken.

| Layer | Typical findings | Typical repair |
|-------|------------------|----------------|
| 1 Rig and bind | wrong joint centres, >4 influences, no pole targets, helper geometry | rigging skill: fix once, re-test every action |
| 2 Shared poses | `pen` already at frame 1, `seam` | fix the idle / guard pose; every clip starts from it |
| 3 Design of the motion | `stretch`, `bend`, `hyper`, `pen` mid-clip | move the target, turn the body; never force the joint |
| 4 Timing and physics | `zmp`, `com`, `speed`, `slide`, `floor` | retime, shorten the step, plan the centre of mass |
| 5 Curves and solver | `pop`, `hinge_step`, `flip`, `scale` | re-key islands, make quaternions compatible, smooth |
| 6 Skinned layers | `poke` | pose-aware masks, tuck, local weight fix |
| 7 Delivery | `drift`, missing markers, loop | root-motion bake, markers, shared end pose |

## Core Rules

1. **A number before an opinion.** Every complaint becomes a measurement with a frame.
2. **Suspect the source before the motion.** Audit rig, bind pose and the reference idle first; artist clips fail the same tests.
3. **Fix the design, not the optimizer.** A target the limb cannot reach produces locked joints, twisted wrists and clipping all at once.
4. **Bodies have mass.** Centre of mass ≤ ~5 m/s², zero-moment point inside the feet, a foot is unloaded before it lifts.
5. **Passing tests is not done.** Look with layers in different colours; grey shading hides pokes.
6. **Three-minute experiments.** Test a doubtful idea on one pose or a few frames before rebuilding a clip.
7. **Only what was asked goes into the file.** Diagnostics, cameras and effects stay temporary unless requested.

## Constraints

### MUST DO
- Run `diagnose_all()` before touching anything, and again at the end; report both
- Quote findings with value, limit and frame
- Back up before weights, masks, bakes (`save_as_mainfile(copy=True)`)
- Keep each Blender MCP call under 180 s; long work in resumable stages
- Read meshes through the evaluated depsgraph; reset pose bones before sampling an action
- Say plainly when a threshold or test definition was changed, and why

### MUST NOT DO
- Start keying or re-solving before the scan
- Rescue an unreachable pose by loosening limits or weights
- Trust a clean score without a visual pass
- Leave a "fix" that scans worse than the original
- Copy timing or poses from a reference clip that has not been scanned

## Reference Guide

| Topic | Reference | Load When |
|-------|-----------|-----------|
| Finding → cause → repair, with code | `references/triage.md` | Any finding to fix |
| Errors and dead ends from real work | `references/pitfalls.md` | Choosing an approach, or stuck |
| ID colours, contact sheet, slow-motion orbit | `references/review-renders.md` | Visual pass or a video |
| Worked recipe: two-handed attack, step, root motion | `references/recipe-weapon-attack.md` | Building an attack or a travelling clip |
