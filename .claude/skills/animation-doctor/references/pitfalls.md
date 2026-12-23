# Errors and Dead Ends

Case study: Knight two-handed step-swing, December 2026 (two days of work that the loop in SKILL.md now does in under an hour). Ordered by time lost. The lessons are general; the names are from that file.

1. **Animated before auditing.** First version was keyed pose by pose on top of the artist's idle, whose guard already had the left upper arm 8 cm inside the chest. Every later fix fought that. → Audit rig, bind pose and reference actions first.
2. **Tests that only checked poses.** Joint-limit and phase checks reached 50/50 while the clip had a 117°/frame wrist jump, an arm locked straight for 18 frames and a lunge at 60 m/s². → Velocity, jerk, stretched-arm run, kinetic chain, ZMP were added; a pass count is never the stop signal by itself.
3. **Tuning the solver instead of the design.** Follow-through keys put the hands 20 cm left of the midline: unreachable. The optimizer answered with a locked elbow, wrists at limits and an arm in the ribs; three solver generations tried to fix that with weights. The signal was there all along: solved position 19 cm away from the design. → Check reach and blade-vs-chest angle first.
4. **Islands.** Sequential key solves landed neighbouring keys in different basins; per-frame smoothing cannot merge them and the pop detector missed a step change (two large accelerations in a row cancel its test). → `deisland()` block moves and a direct angle-step check.
5. **Copied the artist's timing.** The source attacks move the COM 35 cm in 6 frames; so did mine. → `com_plan`.
6. **Wrong data source.** `Knight_Body.data.vertices[i].co` is the Basis shape; the visible mesh is shape-keyed and differs by up to 18 cm. Joint placement and weight transfer were first judged on the wrong mesh. → Evaluated depsgraph only.
7. **Non-reproducible runs.** Bones the idle does not key (twist bones) kept values from the previous bake. → Reset every pose bone before sampling.
8. **Lost replies.** Calls over 180 s return nothing while Blender keeps working. → Time-limited stages with state in `driver_namespace`.
9. **Sword glued to one hand.** The sword is a child of `hand_r`; rolling the grip turned the edge flat. → `weapon_r` is keyed to the controller.
10. **Grey viewport.** Hose poking through the skirt and holes under a rest-pose mask were invisible until objects were tinted. → ID-colour renders; masks computed over all actions.

## Tried and rejected: do not repeat
- Diagonal shoulder-to-hip cut: wrist cost 30–65 vs 2–10 for the horizontal cut with this rig's grip.
- Transferring body weights to clothes: more pokes than the original weights.
- Cloth simulation of the gambeson skirt: no clearance to the hose, thigh passes through.
- Per-frame "wrist-neutral" elbow pole; independent roll of the left hand on the hilt (hand slides 7–8 cm).
- Masking the throat under the collar (visible hole).
- A sword trail and a physics target added to the file unasked: the user removed the trail. Extras go in only on request.

## Process mistakes
- Project skills were not loaded at the start; the combat timing table and the rig checklist would have set the criteria on day one.
- The first write-up of these lessons was a recipe for one sword attack. The reusable part is the diagnosis loop, not the recipe.
- Stopping to ask what to do next when the user had asked for a result.
- Refining a test's definition mid-work is allowed (two were), but it must be reported.
