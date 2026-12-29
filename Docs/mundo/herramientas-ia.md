# Herramientas de IA instaladas (28/12/2026)

Están en la PC de Juan, en `D:/Unity/Descargas/terceros/`, fuera del repo. Cada una tiene su carpeta y su entorno. Se corren sin internet, salvo Autopilot.

| Para qué | Herramienta | Versión | Licencia |
|---|---|---|---|
| Música | ACE-Step 1.5 (https://github.com/ACE-Music/ACE-Step-1.5) | 2e59c9d | MIT |
| Efectos de sonido a partir de un video | HunyuanVideo-Foley, modelo XL (https://github.com/Tencent-Hunyuan/HunyuanVideo-Foley) | df7b005 | Tencent, con límites |
| Animaciones a partir de un texto | HY-Motion 1.0 (https://github.com/Tencent-Hunyuan/HY-Motion-1.0) | c71ea6c | Tencent, con límites |
| Esqueletos automáticos | UniRig (https://github.com/VAST-AI-Research/UniRig) | 6793c66 | MIT |
| Tráiler | HyperFrames (https://github.com/heygen-com/hyperframes) | 0.10.80 | Apache-2.0 |
| Texturas y desgaste | Material Maker (https://github.com/RodZill4/material-maker) | 1.8 | MIT |
| Charla con personajes, dentro de Unity | LLMUnity (https://github.com/undreamai/LLMUnity) | 3.0.3 | Apache-2.0 |
| Prueba el juego solo, dentro de Unity | Autopilot (https://github.com/ramenvr/autopilot) | 1.0.1 | Apache-2.0 |

## Licencia de Tencent (Foley y HY-Motion)

No permite usar las herramientas **ni lo que generan** en la Unión Europea, el Reino Unido y Corea del Sur. No es un pago: está prohibido. Juan decidió usarlas igual. Para poder reemplazarlo si un día se vende ahí, **todo lo que salga de estas dos va en `Assets/Generado/Tencent/`**, nunca mezclado con lo demás. Es información orientativa: antes de publicar, consultarlo con Legal.

## Dentro de Unity (para Fede)

- **LLMUnity** baja sola su librería (1,8 GB) la primera vez que se abre el proyecto. Queda en `Assets/StreamingAssets/LlamaLib-v2.0.5`, ignorada por git, igual que los modelos (`*.gguf`).
- **Autopilot** está en `Packages/com.ramenvr.autopilot-1.0.1.tgz`. Mientras está instalado, modifica al compilar las lecturas de teclado viejas y los botones `GUI` del juego, solo en el editor y en versiones de desarrollo.
- Para usar Autopilot: *Window → Autopilot*. Instala su servicio y pide una cuenta de Aura o una clave propia. Lee el código del proyecto y lo manda a un servicio externo. Viene con **compartir datos prendido**: apagarlo en ese paso.
- Si no se quieren, se sacan de `Packages/manifest.json`.

## Cómo se usan (agente)

Los comandos están en `D:/Unity/Descargas/terceros/ia/_inst/`: antes, `. env.sh`. Usar el Python de la carpeta `.venv` de cada herramienta.

- Música: `musica.py salida.wav segundos "descripción en inglés" [semilla]`. 30 s de música, unos 2 minutos.
- Animación: `animacion.py nombre segundos "acción en inglés" [semilla]`. Tarda unos 6 a 10 minutos con Unity abierto (`LITE=1` usa el modelo chico). Sale en `_salidas/hymotion`; **todavía no hay script que lo pase a nuestro esqueleto**. `ver_anim.py` lo muestra como un muñeco de palitos.
- Esqueleto: `esqueleto.sh entrada.glb salida.fbx`. Probado con una jirafa de ejemplo: 54 huesos y toda la malla con pesos, en unos minutos. Falta ver cómo se deforma al moverla.
- Charla: `charla.py ficha.asset "frase"` con el servidor local de `llamalib/srv`. Probada con Isidro fuera de Unity: contesta en 1 s, pero le falta pulir la voz de época.
- Material Maker: `material_maker.exe --export-material --target "Unity/URP" -o carpeta archivo.ptex`.
- HyperFrames: desde `ia/hyperframes`, `npx --no-install hyperframes render trailer -o salida.mp4`, con `HYPERFRAMES_NO_TELEMETRY=1`.

Correr **de a una**: la placa tiene 12 GB y Unity ya usa buena parte.

## Cambios nuestros

- UniRig pide `flash_attn`, que no anda en Windows: se reemplazó por `_inst/flash_attn_sdpa`, hecho por nosotros con la atención de PyTorch.
- HY-Motion carga el modelo que lee el texto en 4 bits para entrar en la placa.
- Foley y HY-Motion cargan los pesos en modo seguro (`weights_only=True`).
