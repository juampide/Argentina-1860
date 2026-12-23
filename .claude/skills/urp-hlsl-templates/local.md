# Uso en este proyecto

Agregado por nosotros (2026-12-23); no viene del autor.

- Corregido: los pases de sombra y profundidad de la plantilla no compilaban sueltos; se reutilizan los de Lit, como hace `Personaje.shader`.
- `UsePass` de Lit no sigue deformaciones propias (viento): en ese caso hay que escribir los pases, como en `Mundo.shader`.
- La plantilla con luz es solo Lambert. Para materiales físicos partir de `Assets/Shaders/Mundo.shader`.
- Para que reciba oclusión ambiental y luces en Forward+, sumar `_SCREEN_SPACE_OCCLUSION` y `_CLUSTER_LIGHT_LOOP`.
- Está pensado para celulares y URP 14 o más; los enlaces no se revisaron.
