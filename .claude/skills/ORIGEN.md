# Origen de los skills de este proyecto

Revisados a mano antes de sumarlos (sin comandos de red, ni credenciales, ni instrucciones fuera de tema).

| Skill | Origen | Licencia |
|---|---|---|
| `blender-3d-modeling`, `blender-scripting`, `blender-render-automation`, `blender-animation` | https://github.com/Andrew1326/dominations (carpeta `.claude/skills`), autoría "terminal-skills" | Apache-2.0 (indicada en cada SKILL.md) |
| `personajes-blender` | Propio de este proyecto | del proyecto |
| `tools-unity-animation`, `-cinemachine`, `-navmesh`, `-object-pooling`, `-physics`, `-profiling`, `-scriptable-objects`, `-state-machine`, `-test-framework`, `-ugui` | https://github.com/tjboudreaux/cc-plugin-unity-gamedev (commit 3c7670a), TJ Boudreaux | MIT (LICENSE en cada carpeta) |
| `model-characters` | skills-hub.ai, "creator-generalist-model-characters" (Juan bajó el SKILL.md a mano, 2026-12-23) | sin licencia indicada; vino sin sus carpetas `references/` y `scripts/` (ver `local.md`) |
| `blender-character-artist`, `-cloth-sim`, `-texture-workflow`, `-uv-workflow`, `-materials`, `-retopology`, `-rigging`, `-unity-export` | https://github.com/arjun988/blender-skills (commit 7b6c2b1, carpeta `.claude/skills`; se les agregó el prefijo `blender-` para no chocar nombres) | MIT (LICENSE en cada carpeta) |
| `unity-graphics`, `unity-procedural-gen`, `unity-level-design` | https://github.com/Nice-Wolf-Studio/unity-claude-skills (commit a149d3e) | MIT (LICENSE en cada carpeta); con correcciones nuestras, ver `local.md` |
| `urp-hlsl-templates` | https://github.com/adevra/unity-shader-agent-skills (commit 9a4bfa4) | MIT (LICENSE en la carpeta); con correcciones nuestras, ver `local.md` |
| `blender-core`, `blender-character-rigging`, `blender-clothing`, `blender-facial-shapekeys` | https://github.com/EL4CTEO/blender-skills (commit 04fbfe6). Solo esas 4 carpetas; van juntas porque `blender-core` corre las herramientas de las otras. Trampa: en nuestro esqueleto R es +X, al revés de lo que supone `stress_poses` | MIT (LICENSE en cada carpeta) |
| `character-rigging-cfx` | https://github.com/SaifMHAlrefay/character-rigging-cfx (commit afe517a) | MIT (LICENSE en la carpeta) |

De tjboudreaux se dejaron afuera los 11 skills de cosas que el juego no usa: Wwise, Sentry, VContainer, UniTask, MemoryPack, FlowCanvas, Behavior Designer, Gameplay Ability System, PrimeTween, Addressables y optimización para celulares.
De arjun988 se sumaron solo 8 de sus 96 guías; el resto es de autos, arquitectura, render, etc. Están pensadas para usarse con el conector de Blender (mcp-for-blender).

`unity-material` (skills-hub.ai, "unity-rest-skills") se revisó y no se sumó: es para otro servidor de Unity (`unity_skills.call_skill`, API REST) que este proyecto no usa; acá se usa MCP for Unity.
No se pudieron sumar (2026-12-23): `unity-character-controllers` de XeldarAlz (el usuario y el repositorio de GitHub ya no existen; hay una copia de otra persona sin verificar).

Se revisaron también https://github.com/Jeffallan/claude-skills (MIT) y https://github.com/majiayu000/claude-skill-registry (MIT, catálogo enorme de terceros). De Jeffallan no se sumó nada: `game-developer` pide 60+ FPS (acá se decidió 30) y `csharp-developer` es para servidores web, no Unity. El catálogo de majiayu000 se deja de lado: es de terceros sin revisar.

## Conector de Blender (no es un skill)
`mcp-for-blender` de ahujasid (https://github.com/ahujasid/mcp-for-blender, commit ed60f22, GPL-3.0), revisado 2026-12-23. Corre desde la copia revisada en `D:/Unity/Descargas/terceros/skills/mcp-for-blender` (no se baja la última versión sola), configurado en `~/.claude.json` con telemetría apagada (`DISABLE_TELEMETRY`), modo seguro (`BLENDER_MCP_SAFE_MODE=1`: bloquea leer/escribir archivos sueltos, correr programas y red desde los scripts) y sin búsqueda de actualizaciones. El complemento de Blender (`addon.py`) solo escucha en localhost:9876. Poly Haven (texturas CC0) se prende en el panel del complemento; Sketchfab, Hyper3D, Tripo y Meshy necesitan claves de cuentas: no usarlos sin que Juan lo decida.

## Combate y animación (2026-12-23)
- `animation-doctor`: https://github.com/santex85/claude-skill-animation-doctor (commit ff32362, MIT). Mide cada animación en Blender y no cambia nada. Sin red.
- `game-feel`: https://github.com/Apax1c/unity-gamedev-skills, carpeta `skills/disciplines/game-feel` (commit 48ce322, Apache-2.0, con LICENSE y NOTICE). Solo textos y ejemplos en C#.
Los dos se leyeron completos antes de instalarlos.
