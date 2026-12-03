# Caras, pelo y barbas (Humans, CC0)

Origen: https://github.com/danielgruginski/Humans (CC0-1.0). Scripts de Blender sobre MPFB 2.0.17 (base y targets CC0).

**Correr SOLO con Blender 4.5** (en 5.3 las caras salen rotas). En esta PC:
`D:\Unity\Descargas\terceros\blender45\blender-4.5.17-windows-x64\blender.exe` con MPFB 2.0.17 instalado
(`blender --command extension install-file -r user_default --enable mpfb-2.0.17.zip`, zip de extensions.blender.org).

Cambios nuestros sobre el original:
- rutas `E:\...` -> `D:/Unity/Descargas/terceros/humans_out`
- `hum_styles.py`: el moño (`bun`) acepta `thick`; los peinados aceptan `smooth` (normales propias para moños y colas)
- `hum_epoca.py` (nuestro): peinados y barbas de 1867, máscara de barba corregida, generador `cara_epoca`, y `aplicar`
  (barbas compuestas "A+B", p. ej. Candado = Perilla+Manubrio). Importarlo ANTES de `build_hair`.

Usar `hum_epoca.aplicar(head, face)` y NO `hum_faces.apply_face` solo: apply_face deforma únicamente el pelo y la barba que
elige al azar; los demás quedan sin deformar (flotan, calvas).

Pruebas: `pruebas/construir.py` arma cabeza+pelo+barbas y guarda un .blend; las `hoja_*.py` renderizan hojas de comparación.
Faltan: empalme de la cabeza con el cuerpo de Human Base Meshes, shader en Personaje.shader, trenza, mechón suelto.

## Empalme con el cuerpo de la fábrica (2026-12-01)
Dos etapas, una sola orden. En un preset de `Arte/blender/fabrica.py` se agrega `humans=dict(...)` (parámetros de `hum_epoca.cara_epoca`, ver `Gallego2`):
`blender 5.3 -b bundle.blend -P Arte/blender/fabrica.py -- Gallego2 --exportar` (agregar `--sincabeza` para reusar la cabeza ya generada).
- **Etapa A** (`Arte/humans/cabeza.py`, Blender 4.5 + MPFB, la llama `cabeza_humans.generar`): arma la cabeza con la cara/pelo/barba elegidos,
  hornea la piel (`<Nombre>_hcabeza.png`) y los ojos (`_hojos.png`), tiñe las texturas de pelo y barba (`_hcabello.png`, `_hbarba.png`) y guarda
  `Arte/humans/cabezas/<Nombre>_cabeza.blend` con hum_cabeza, hum_ojos, hum_cabello, hum_barba, hum_cejas (forma de la cara ya aplicada).
- **Etapa B** (`Arte/blender/cabeza_humans.py`, Blender 5.3, dentro de la fábrica): alinea la cabeza por los ojos (misma escala que el cuerpo:
  de los ojos a la coronilla miden igual), esconde los ojos viejos y deja `exportar_unity.CORTE_CABEZA = 1.436`: el exportador corta la
  cabeza vieja con un plano limpio y tapa el cuello. Cuello y manos van con color liso del tono de la cara. Los grupos nuevos
  (hcabeza, hojos, hcabello, hbarba, hcejas) están en `exportar_unity.py`; pelo, barba, ojos y cejas van rígidos al hueso Head.
- Unity: `MaterialesBlender` carga `Personajes/<Nombre>_<grupo>.png` por el nombre del material, sin cambios.
Pendiente: ver en Unity (Ctrl+F8), expresiones (shape keys de Humans), el cuello con escote (vestidos), mujeres en la fábrica (cuerpo femenino).

### Cuello (ajustes del 2026-12-01)
- La cabeza de Humans sube `cabeza_dz` = 2,5 cm (cuello más largo) y los cuellos de la ropa bajan `cuello_dz` = 3 cm (el pañuelo solo 1,2 cm). Son parámetros del preset.
- El borde inferior del cuello de Humans está inclinado (atrás ~4 cm más alto): `cabeza_humans.alargar_cuello` lo prolonga con UV hasta un plano parejo para que se meta en el cuello de la camisa.
- `exportar_unity.PIEL_OCULTA_Z` = 1,415 con Humans (la piel bajo la camisa se descarta antes).

### Elenco completo (2026-12-01)
`fabrica.py` define `HUMANS` (los 14 presets) y 9 civiles nuevos para las fichas del mundo (Domador, Estanciero, Capataz, Pulpero, Carretero,
Baqueano, Peon2, Peon3, Viajero). Sin sombreros por ahora. Regenerar todo: un bucle de `fabrica.py -- <preset> --exportar` (≈1 min cada uno).
`Assets/Scripts/Editor/AsignarModelosMundo.cs` asigna los modelos a las fichas de los hombres; las mujeres siguen con el modelo de código.

### Calzado (2026-12-02)
`Arte/blender/calzado.py`: zapatos CC0 del paquete "MakeHuman system assets" (shoes01/03/04; origen y carpeta en el docstring) adaptados a los pies de la fábrica:
escala decímetros→metros, sin medias, caña acortada (o estirada a 0,40 m en botas altas), textura teñida a cuero de época `<Nombre>_calzado.png`.
`fabrica.py` tiene el diccionario `CALZADO` (tipo y color por personaje). Pendiente: astillas de caña a los costados del tobillo.
