# Character Rigging and CFX

**Rigging, skinning, correctives, face rigs (ARKit 52), hair and cloth, and engine-ready skeletons for characters, creatures and machines.**

A [Claude Agent Skill](https://docs.claude.com/en/docs/agents-and-tools/agent-skills/overview)
(3D rigging). Built from current primary sources — standards bodies, official documentation,
peer-reviewed research and recognised practitioners — and checked in December 2026.
Time-sensitive facts are dated inside the files; re-verify anything you rely on.

Scripts tested against Blender 5.2 LTS. Engine limits change — check the target's docs.

## What's inside

```
character-rigging-cfx/
├── SKILL.md        # when to use it, method, rules (loaded first)
├── scripts/        # small standard-library Python calculators (run with --help)
└── references/     # detailed reference files, loaded only when needed
```

| File | Contents |
|---|---|
| `references/deformation-topology.md` | Deformation topology |
| `references/engines-and-cfx.md` | Engines and character effects |
| `references/face-rigging.md` | Face rigging |
| `references/rig-building.md` | Building rigs |
| `references/sources.md` | Sources |
| `references/weights-correctives.md` | Weights and correctives |

| Script | What it does |
|---|---|
| `scripts/arkit52_shapekeys.py` | Create or verify the 52 ARKit face blendshapes (exact names) on a mesh's shape keys. |
| `scripts/rig_export_check.py` | Engine-readiness check for an armature and its meshes: scale, root bone, deform-only count, |
| `scripts/rom_test_anim.py` | Range-of-motion (ROM) test animation: each chosen pose bone bends to +/- limits in turn, |
| `scripts/weight_audit.py` | Weight audit for skinned meshes: unweighted verts, unnormalised weights, too many influences, |

Every script uses only the Python standard library, makes no network calls and has a `--selftest` flag.

## Install

**Claude Code (all projects)**
```bash
git clone https://github.com/SaifMHAlrefay/character-rigging-cfx ~/.claude/skills/character-rigging-cfx
```

**Claude Code (one project)**
```bash
git clone https://github.com/SaifMHAlrefay/character-rigging-cfx .claude/skills/character-rigging-cfx
```

**Claude.ai / Claude desktop app**: download [`dist/character-rigging-cfx.skill`](dist/character-rigging-cfx.skill) (a ready-made
skill package) and upload it under Settings → Capabilities → Skills (the exact menu may change).

## Example prompts

> Rig this creature for a game with IK legs and a tail.

> The elbows collapse when bent — fix the weights.

> Set up the 52 ARKit face shapes for face capture.

> Is this rig ready to export to Unreal?

## Sources

Every claim traces to `references/sources.md`. Corrections and updates are welcome via issues
or pull requests.

## License

MIT © 2026 Saif Alrefay
