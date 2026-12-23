# Revisión de la rama `juan/experimento-personajes` (23/12/2026)

Guía para desarrollo. La rama ya incluye todo `main`. Tests al cierre: lógica 51 de 51, juego 16 de 16.

## Para abrirla
1. `git fetch`, `git switch juan/experimento-personajes`, `git lfs pull` (son unos 2 GB; la primera importación de Unity tarda).
2. Abrir `Assets/Escenas/Pago.unity` y dar Play. Arranca explorando, sin la intro.

## Qué mirar, por orden de riesgo
1. **Combate** (`Luchador.cs`, `Impacto.cs`, `CamaraIsometrica.cs`): tiempos por golpe, puñalada, micropausa (toca `Time.timeScale`) y sacudida. Detalle en `Docs/mundo/combate-golpes.md`.
2. **Render y shaders** (`Assets/Resources/Shaders`, `Assets/Scripts/Mundo`, `RenderMundo.cs`): qué cambió y qué quedó apagado, en `Docs/mundo/render-y-mundo.md`. Mirar el rendimiento con la tecla 0.
3. **Estado que sobrevive entre partidas**: `Caballeriza.Reiniciar()` ahora corre al dar Play (la recarga de dominio está apagada).
4. **Personajes** (`Arte/blender/cc_base.py`, `prendas_*.py`, `afinar_pesos.py`): cómo se rehacen, en `Docs/mundo/personajes-blender.md`.
5. **Niebla de guerra** apagada de arranque (F10 la prende).

## Lo que no está probado o falta
- El arco y los golpes a animales con la micropausa nueva. El ataque a caballo hace daño pero no se ve.
- Las mujeres todavía no tienen la corrección de cuellos y botones. Polleras, sotana y levita se abren al levantar mucho la rodilla.
- El cartel "Hablar con…" tapa las peleas.
- Las carpetas `.fbm` y `CCPrueba` parecen no usarse (ninguna escena ni material las referencia): decidir si se sacan.

## Licencias
Hay material de terceros que se puede usar dentro del juego, pero no necesariamente repartir como archivos sueltos: cuerpos de Character Creator, la casaca del Soldado (Sketchfab, Free Standard) y las animaciones de Mixamo. **El repositorio tendría que ser privado** mientras estén acá. Confirmarlo con alguien que sepa de licencias antes de publicar algo.
