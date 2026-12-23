# Personajes modelados en Blender (piloto)

Estado: **en prueba**. Decidido con Juan: los personajes armados con piezas simples en código (`ConstructorPersonaje.cs`) llegaron a su techo (aspecto de maqueta). Probamos el camino habitual: modelar en Blender, exportar a Unity como FBX y usarlo como prefab. Si el piloto no da el salto de calidad buscado, se cambia de camino.

## Norte visual
- **Disco Elysium** (isométrico, pintado, sucio, desaturado, luz con carácter). Es también la referencia para la etapa del cólera en Buenos Aires.
- En esa vista el personaje se ve chico: lo que sostiene el look es la **textura pintada**, la **silueta** y la **luz**, no tanto la cantidad de detalle 3D.
- Dirección: dramático y sucio, nada de juguete. Proporciones más altas y flacas, hombros caídos, gesto cansado.

## Reparto
- **Juan**: dirección de arte. Junta referencias por personaje (fotos de época, dibujos), aprueba o corrige.
- **Claude**: modela en Blender con scripts de Python (subdivisión, cuerpo con anatomía, ropa con pliegues, pelo en mechones, textura pintada) y renderiza vistas para aprobar antes de llevar a Unity.
- **Federico**: lado Unity (importación FBX, esqueleto, animaciones, prefabs).

## Base de personajes (23/12/2026) · así se arma cualquier personaje

Ocho arquetipos (cuerpos de Character Creator ya vestidos, `Arte/blender/cc_base.py`): **Gaucho, GauchoViejo, Capataz, Soldado, Amber** (corpiño y pollera), **AmberPantalon, AmberPobre, AmberVestido**. Todos comparten esqueleto, animaciones y gestos de la cara. Lo que vuelve persona a un arquetipo está en la ficha, en **Rasgos sobre el arquetipo**: altura, contextura, panza, once controles de cara, color de piel y pelo, barba, sombrero, pañuelo y colores de la ropa.

- **Personaje nuevo:** *Argentina 1860 → Personajes → Base → Personaje nuevo → (arquetipo)*. Crea la ficha con una cara al azar; después se le pone nombre y se retoca. En la ficha, los tres puntitos → *Sortear una cara nueva*.
- **Retocar:** al mover un control, el personaje de la escena se rearma solo. No hace falta Blender.
- **Hombres:** sombrero y barba se intercambian entre arquetipos (el pelo viaja con su sombrero, porque está cortado debajo de la copa).
- **Gente sin nombre** (fogones): `ElencoAnonimos.Persona` arma hasta 8 personas por tipo sobre la misma base.
- **Después de exportar de Blender:** correr *Base → 1 · Preparar el catálogo* (mide los colores de las texturas y deja las mallas legibles).
- *Base → 2* pone los arquetipos en las fichas; no pisa las que ya tienen rasgos. *Volver al elenco anterior* repone los modelos de la fábrica vieja.

Código: `RasgosModelo` (datos), `BasePersonajes` (catálogo en `Resources`), `VestirModelo` (prendas, colores, cara), `CaraBlender` (traduce los gestos del juego a las formas de Character Creator). La cara se modela moviendo el espacio alrededor de la cabeza: piel, barba y pelo van juntos.

Con arquetipo nuevo: Anselmo Lucero, Ramón Peralta, Roque Quiñones, Hilario Acosta, Lorenzo, Santos Sosa, Juan Maidana, Jacinta Molina, Petrona Silva, Juana Benítez y, en la ciudad, el centinela, el paisano y Doña Remedios.

Siguen con el modelo anterior porque falta la prenda en el modelado nuevo: Rufino y Vicente (levita), Carmen y Matilde (miriñaque), Obregón (uniforme de oficial) y El Gallego. También faltan poncho, sotana, arrugas para las mujeres mayores y accesorios en la mano (canasta, guitarra, barril), que hoy solo tienen los modelos armados por código.

Rendimiento medido en la pulpería, sin límite de cuadros: 117 cuadros por segundo sin gente agregada y 57 con 22 personajes de la base juntos en pantalla. Para multitudes hace falta una versión liviana (las mujeres pasan los 125.000 triángulos, casi la mitad en el pelo).

## Piloto: Teniente Obregón (`obregon`)
Según `Docs/guion/personajes.md` y `vestimenta.md`: jefe del fortín, militar, correcto y cansado; **saco corto, flaco**, estilo soldado/oficial de frontera, muy gastado.

Criterio de aceptación (antes de llevarlo a Unity):
1. Render de frente, perfil y tres cuartos que Juan apruebe.
2. Cara con expresión legible (neutra y cansada, al menos).
3. Manos con dedos, ropa con pliegues y costuras, pelo y bigote con volumen.
4. Se ve bien bajo el filtro pintado (F4) a la distancia del juego.

## Base elegida
La cara y el cuerpo armados por código no alcanzaron (se descartaron). Se usa el paquete **Human Base Meshes** de Blender Studio (se publica como CC0; "a confirmar con el texto oficial antes de publicar"): cuerpo masculino y femenino realistas (10.582 vértices, con niveles de escultura), cabeza para animación con ojos e iris, manos, pies, mandíbula y cráneo. Descargado en `D:\Unity\Descargas\human-base-meshes\bundle.blend` (49.423.697 bytes; la huella coincide con la del repositorio oficial: https://projects.blender.org/studio/asset-bundles). Scripts de trabajo en `Arte/blender/`.

## Pipeline
Blender (GPL; lo que se exporta es nuestro) → FBX → `Assets/Modelos/Personajes/` → prefab. El esqueleto y las animaciones de gestos pueden salir de Mixamo (a verificar sus términos de uso antes de publicar).

## Pendiente
- Referencias visuales por personaje (Juan).
- Decidir el esqueleto (Rigify propio o Mixamo).
- Medir costo de pasar todos los personajes si el piloto funciona.

## Animaciones de Mixamo (estado al 27/11/2026)
- Se bajan de Mixamo sobre **Remy** (esqueleto estándar `mixamorig:`), no sobre Obregón: el auto-rigger de Mixamo cruzaba izquierda y derecha (nuestros lados están espejados: `_R` de Obregón es el `Left` de Mixamo) y daba animaciones al revés.
- `Arte/blender/retarget_mixamo.py` pasa la animación al esqueleto de Obregón por dirección de hueso (sin dedos; los dedos los maneja `AnimPersonaje.Mano`) y funde los últimos cuadros hacia el primero para el bucle. Uso: `blender -b -P retarget_mixamo.py -- <anim.fbx> <Nombre> <salida.fbx>`.
- Los FBX de salida van a `Assets/Modelos/Animaciones/Obregon_<Nombre>.fbx`; `ExtraerAnimaciones` los convierte en `Assets/Resources/Animaciones/<Nombre>.anim` y `AnimPersonaje` los mezcla (Reposo, Caminar, Correr, Hablar).
- Los FBX y clips de Mixamo **sí están en el repositorio** (decisión de Juan, para no tener todo separado). Los términos de Adobe permiten usarlos sin regalías en un juego; no conviene publicarlos como paquete suelto. Las descargas crudas siguen en `D:UnityDescargasmixamo`.

## PENDIENTE: arreglar la costura del clip "Hablar"
Al terminar de hablar, Obregón "se recuesta en el aire como si se fuera a caer", se sacude y vuelve a empezar. Pasa igual aunque se fundieron los últimos 24 cuadros hacia el primero y se cambió la transición a Reposo. Sospechas a revisar:
1. El clip "Talking" de Mixamo termina inclinado hacia atrás; el fundido hacia el primer cuadro no alcanza o cruza por una pose rara (slerp de cadera y columna).
2. La posición de la cadera (curva de Hips) no cierra el ciclo o difiere de la del reposo, y al pasar a Reposo se nota el salto.
3. Mezcla de pesos en `AplicarClips` (suma distinta de 1 cuando entra o sale un clip).
Ideas: recortar el clip a un tramo estable en bucle (sin el final inclinado), quitar la rotación de la cadera en el eje de inclinación, o usar un clip de gestos más corto del Gestures Pack Basic. Probar en Blender mirando frame a frame antes de volver a Unity.

## Fábrica de personajes (2/12/2026)
`Arte/blender/fabrica.py` arma personajes masculinos con el mismo esqueleto de 51 huesos que Obregón, a partir de un preset: edad (cara), contextura, piel, pelo, bigote y uniforme. Todas las animaciones sirven sin repasar. Presets de la primera tanda (tropa del fortín): `SoldadoRaso1`, `SoldadoRaso2`, `SoldadoVeterano`, `Sargento` (uniforme de tropa: sin hombreras ni cinta dorada en el kepí). Uso: `blender -b human-base-meshes/bundle.blend -P Arte/blender/fabrica.py -- <preset> --exportar --hornear`. Salida: `Assets/Modelos/Personajes/<preset>.fbx` y texturas en `Assets/Resources/Personajes/`.
Límites: la contextura solo va de 1,0 a 1,15 (por debajo, la ropa y el pantalón no encajan); las caras comparten la misma base y se diferencian por edad, pelo y bigote. Cada modelo tiene unos 115.000 polígonos: falta una versión liviana para multitudes.
Pendiente de la fábrica: mujeres (la base femenina está en el paquete), vestimenta civil (camisa, poncho, sombrero, vestido, miriñaque, sotana, quillango), variación de la forma de la cabeza, versión liviana.
**Búsqueda previa (2/12/2026):** ropa histórica del siglo XIX con licencia libre no existe en lo que revisé (MakeHuman tiene base CC0 pero no ropa de época; lo demás en CGTrader y TurboSquid es de pago o sin CC0), por eso se modela a mano con el método de Obregón.

### Segunda tanda de la fábrica (2/12/2026): civiles y uniformes por grado
- **Civiles** (`Arte/blender/civil.py`): `peon` (camisa, bombacha, faja, pañuelo, sombrero de ala; poncho opcional), `levita` (urbano: levita corta, corbata, galera), `sotana` (cura). Presets: `Peon1`, `PeonPoncho`, `Levita1`, `Cura`.
- **Uniformes por grado** (`uniforme2.py`, parámetro `variante`): `soldado` (tropa lisa), `suboficial` (tropa con tres galones dorados en las mangas), `oficial` (kepí con cinta dorada, hombreras, insignias; el de Obregón), `jefe` (levita larga cruzada con doble fila de botones, hombreras grandes, faja roja, kepí alto). Presets: `Cabo`, `Capitan`, `Coronel`.
- El exportador (`exportar_unity.py`) conoce los grupos nuevos (poncho, faja, sombrero, galera, sotana, galón...). El color de cada grupo se cambia por personaje con `colores_grupos` en el preset.
- Pendiente: mujeres y miriñaque, quillango (indígena), pregonero, caballería (dragones, blandengues), guardia nacional, versiones livianas, y repasar el aspecto de los dobladillos (la levita larga del coronel deja ver el pantalón por una abertura en el frente).
- Para ver el elenco junto en Unity: Ctrl+F8 en Play pone a todos los personajes de la fábrica en fila delante de la cámara.
- **Animaciones de esgrima:** Juan nota que se parecen a un juego de rol tipo anime (por el pack de espada y escudo de Mixamo); se buscarán otras más sobrias, de esgrima de sable, para reemplazarlas.

### Caminar y Correr (receta vigente)
Variables de entorno de `retarget_mixamo.py` (clips de Mixamo `walking.fbx` y `standard run.fbx`, carpeta `D:/Unity/Descargas/mixamo/locomotion`):
`CIERRE_ROT=1 K_BUCLE=0 DETREND=1 CENTRAR=1 ABRIR=6 ABRIR2=1 PIE_DENTRO=7` + `ERGUIR=8` (Caminar) o `ERGUIR=26 ESCALA=0.451` (Correr; levanta el tronco hacia atrás), con `CORTE=1,32` para Caminar y `CORTE=1,23` para Correr (son ciclos completos: usar el rango entero; un recorte parcial hace que una pierna se mueva más que la otra).
- `CIERRE_ROT` reparte el desajuste entre último y primer cuadro por todo el ciclo; `DETREND` quita el avance de la cadera; `CENTRAR` centra la cadera y la sube/baja para que el pie más bajo pise en el nivel de reposo (si no, el personaje se hunde en el piso).
- `ABRIR`/`ABRIR2` abren muslo/pantorrilla y `PIE_DENTRO` gira los pies hacia adelante: Mixamo camina con las piernas verticales y el cuerpo de la fábrica nace con ellas abiertas, y sin esto quedan rodillas juntas y pies hacia afuera.
- Reposo: `ERGUIR=9` con `idle.fbx`; Hablar: `Talking.fbx` sin variables (la fuente `hablar.fbx` ya trae huesos de Obregón, no sirve para este script).
- Error corregido (2026-12-02): `retarget_mixamo.py` calculaba cada hueso contra la pose VIEJA de su padre, y los primeros 3-4 cuadros de cada clip salían con la cabeza y los brazos girando 100-190°. Ahora actualiza la escena hueso a hueso (`SIN_ACTUALIZAR=1` vuelve al comportamiento viejo). Pendiente: regenerar con el arreglo los clips de esgrima (`Obregon_Esgrima*.fbx`), cuya fuente está en `D:/Unity/Descargas/mixamo/espada`.


## Jinetes y caballo (23/12/2026)
- **Caballo:** todo el juego usa el criollo con pelaje (`Assets/Resources/CaballoCriollo.asset`; receta en `Arte/blender/animales/caballo.py`). De lejos se ve la malla liviana de antes, con el mismo color.
- **Silla:** `SillaMontar` mide el caballo y le cuelga del lomo los puntos de apoyo (asiento, estribos y riendas). Si el caballo no trae recado, lo arma a su medida.
- **Postura:** `AnimPersonaje.Jinete` sienta al personaje en esos puntos midiendo sus piernas y brazos. Sirve para cualquier modelo con el esqueleto común, sin ajustes por personaje. Los jinetes del camino usan los arquetipos nuevos.
- **Capataz (23/12/2026):** la camisa medieval se rompía en las mangas (al reducirla quedaban agujeros y pedazos sueltos). Ahora lleva camisa de puño largo, cinto con hebilla y bombacha hechos por nosotros (`prendas_propias.py`: `camisa`, `cinto`, `bombacha`). Se rehace con `cc_base.py -- propio Capataz` y después, en Unity, *Personajes → Base → 1 · Preparar el catálogo*.
- **Pendiente:** la pollera, a caballo, se abre rígida hacia adelante.

## Todo el elenco con el modelado nuevo (23/12/2026)
- **16 arquetipos** en el catálogo. Los nuevos (Gallego, Senor, Oficial, Trabajador, Cura, Senora, SenoraVolados, Vendedora) salen de `Arte/blender/prendas_ciudad.py`.
- Todas las fichas con nombre tienen arquetipo. Los anónimos (paseantes, tropa, jinetes, toldería) lo eligen en `ElencoAnonimos.Persona`.
- **Lo que llevan en la mano** (fusil, lanza, canasta, cajón, barril, farol): `EnMano`.
- **Pendiente:** los hombres comparten la cara de base; falta el quillango (la toldería usa ropa provisoria); versión liviana de las mujeres; la pollera a caballo.

## Pesos y poses extremas (23/12/2026)
`Arte/blender/afinar_pesos.py` corre solo antes de cada exportación (lo llama `cc_base.exportar`): cuellos y pañuelos no siguen a la cabeza, los botones y hebillas se mueven enteros y ningún vértice sigue a más de 4 huesos. Se midió con las poses extremas del skill `blender-character-rigging` (en nuestro esqueleto R es +X, al revés de lo que ese skill supone).
- Rehechos con esto: Gaucho, GauchoViejo, Gallego, Cura, Senor, Oficial, Trabajador, Capataz y Soldado. **Faltan las mujeres.**
- Pendiente: el esqueleto no tiene huesos de torsión (antebrazo y brazo); codos y hombros de la ropa se estiran hasta 2,8 veces en poses extremas; polleras, sotana y levita se abren al levantar mucho la rodilla.
