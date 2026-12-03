# Combate: referencias y assets libres (primera investigación)

Estado: borrador de investigación, 1/12/2026. Las licencias salen de los resultados de búsqueda: **antes de bajar cualquier cosa hay que abrir su página y leer el texto de la licencia**.

## Qué muestra el video de referencia
Un juego táctico con cámara alta, de unos 45°, sobre campo nevado (10 s, revisado cuadro por cuadro):
- **Escala de escuadra**: soldados chicos, se leen por silueta y por cómo caen, no por la cara.
- **Explosiones con volumen**: columna de tierra y nieve que sube, humo blanco denso que tapa la vista varios segundos, escombros que vuelan.
- **Trazadoras y estelas** de proyectiles que cruzan la pantalla.
- **El campo queda marcado**: cráteres con tierra quemada, zanjas y trincheras, alambre y obstáculos, huellas.
- **Los muertos quedan** tirados en distintas poses, con sangre en el suelo (un rastro rojo).
- Interfaz mínima: barra de unidades arriba a la izquierda.

Lo que sirve para el 1867: el **humo de pólvora** pasa a ser protagonista (en la época tapaba el campo entero), y los **cuerpos y cráteres persistentes** cuentan la batalla sin texto. La cámara alta ya la tenemos.

## Unidades de la lista, agrupadas por cómo se juegan
| Grupo | Unidades | Cómo se comporta en combate |
|---|---|---|
| Línea de fuego | Infantería, guardias nacionales, milicias provinciales, guarnición | Forman línea, descargas coordinadas, cargas a bayoneta; las milicias con armas heterogéneas y peor puntería |
| Caballería | De línea, ligera, dragones, blandengues | Carga con sable y lanza; los dragones también combaten a pie con carabina |
| Tirador | Cazadores | Fuego a distancia con fusil Minié, sin formación cerrada |
| Artillería | De campaña, de plaza | Bala maciza, metralla y granada; lenta, de gran efecto y gran humo |
| Apoyo | Zapadores, pontoneros, ingenieros | Construyen y rompen (puentes, trincheras); casi no pelean |

## Assets candidatos (a verificar uno por uno)
**Efectos (explosiones, humo, fuego).**
- [Secuencias de humo, fuego y explosión de Unity](https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks): publicadas bajo CC0 (flipbooks reales de Houdini). La nota es de 2016: confirmar que los enlaces andan.
- [Smoke particle assets (Kenney, OpenGameArt)](https://opengameart.org/content/smoke-particle-assets): 77 sprites CC0 de humo negro, explosión, destello y bocanada. Sirve para humo de pólvora.
- [Particle pack, 80 sprites](https://opengameart.org/content/particle-pack-80-sprites): sprites sueltos.
- Los paquetes de explosiones de la Asset Store de Unity son gratis o pagos pero con licencia propia de Unity, **no CC0**: se pueden usar en el juego, pero no subirlos tal cual al repositorio público.

**Sonido (tiros, cañonazos).**
- [The free firearm sound library](https://opengameart.org/content/the-free-firearm-sound-library) y [gunshot sounds](https://opengameart.org/content/gunshot-sounds), ambos en OpenGameArt y marcados CC0.
- Hay también un paquete de 25 estampidos y cañonazos CC0 en OpenGameArt (salen de pirotecnia, útiles para cañón).
- Freesound tiene sets de mosquetes grabados para una obra de teatro y de armas antiguas, pero **la licencia varía por archivo** (CC0, CC-BY...): mirar cada uno.

**Muertes y reacciones al impacto.**
- [Universal Animation Library de Quaternius](https://quaternius.com/packs/universalanimationlibrary.html) (CC0): trae animaciones de combate y muerte. Falta confirmar cuáles incluye la versión gratis. La [segunda parte](https://quaternius.com/packs/universalanimationlibrary2.html) agrega combos con armas.
- Mixamo, que ya usamos: tiene muertes, caídas y reacciones a impactos, más los packs de fusil que quedaron pendientes (Lite Rifle, Pro Rifle).
- Para que el cuerpo caiga de verdad: el **ragdoll** de Unity, que viene con el motor.

**Armas y cañones (modelos 3D).** Es el punto flojo: casi todo lo que aparece en CGTrader, Free3D o TurboSquid es "royalty free" o "editorial", que **no** es CC0 y a veces prohíbe el uso comercial.
- Un [Springfield 1855](https://skfb.ly/6TVy9) en Sketchfab tiene licencia CC-BY: gratis, pidiendo mención del autor.
- Hay varios cañones (campaña de 12 libras, Gribeauval) en Free3D con "licencia royalty free" a revisar.
- Probable mejor camino: modelar nosotros las armas (fusil de percusión, tercerola, sable, cañón liso). Son objetos duros y simples, más fáciles que las personas, y la época y el país importan (no sirve un Springfield norteamericano tal cual).

**Suelo marcado (cráteres, quemaduras, sangre).**
- [Horror Texture Pack](https://opengameart.org/content/horror-texture-pack?page=1) (OpenGameArt, CC0): manchas utilizables como sangre y suciedad.
- Hay un paquete gratis de decals de Fab (quemaduras de hollín, impacto de bala) con licencia a verificar.

**Código de referencia.** No encontré un juego libre de la época de la pólvora con formaciones y moral para reutilizar. Lo más cercano son proyectos de estrategia (por ejemplo [GameRocket/RTS](https://www.github.com/GameRocket/RTS), con licencia MIT) y un [RTS Advanced Lite de Godot](https://godotengine.org/asset-library/asset/5562) con formaciones en línea y licencia MIT: sirven como idea, no como base. La moral y la formación probablemente haya que escribirlas nosotros.

## Lo que ya tenemos y se aprovecha
Cámara alta, estilo pintado que unifica todo lo que traigamos, personajes con esqueleto y clips de Mixamo (se pueden sumar muertes), sol de invierno y sombras estables.

## Preguntas para decidir juntos
1. ¿Combate **en vivo** (como el video, con pausa) o **por turnos**?
2. ¿Qué escala: tu personaje con unos pocos compañeros, o batallas con decenas de soldados?
3. ¿La muerte importa narrativamente (un compañero con nombre cae) o es anónima?
4. ¿Cuánta sangre? El estilo pintado y el tono de Disco Elysium sugieren poca y estilizada.
5. ¿Primero qué batalla o escena: una escaramuza en el fortín, un malón, o algo de la guerra con el Paraguay?

## Decisiones de Juan (1/12/2026)
1. Combate **en vivo**.
2. **Decenas** de combatientes; tiene que sentirse real.
3. **Quién muere lo decide el guion**, no si el personaje tiene nombre. Para el sistema: cualquier personaje (con nombre o anónimo) lleva una marca de destino que fija el guion ("sobrevive", "muere en tal momento" o "libre, lo decide el combate"); la muerte por combate respeta esa marca.
4. Sangre **la necesaria para que sea crudo y real**.
5. Primera escena: **el ataque de un malón a un pueblo**. Los jinetes indígenas superan en número a los vecinos.

## Escena objetivo: malón sobre el pueblo
**Armas de los atacantes** (lista de Juan): lanza de tacuara con punta de hierro, boleadoras de dos y tres piedras, honda, arco, macana, cuchillo y facón; de origen europeo, sables, fusiles de avancarga, mosquetes, carabinas, pistolas y revólveres, con disponibilidad desigual de armas de fuego. Protección: escudo de cuero, poncho; también lazo y rebenque. El lancero y las boleadoras (derribar caballos y jinetes) son lo más característico. **Defensores**: vecinos, milicia y guardias nacionales con armas de fuego de avancarga y blancas.

**Lo que hay que resolver** (cada punto con su búsqueda de terceros):
- **Muchos jinetes a la vez.** Dibujar decenas o cientos de personajes animados exige técnicas de instancias en la tarjeta gráfica ("animación horneada en texturas"). Candidatos libres: [VertexAnimation de unitycoder](https://github.com/unitycoder/VertexAnimation) (MIT, con excepciones a revisar), [Render-Crowd-Of-Animated-Characters](https://github.com/unitycoder/Render-Crowd-Of-Animated-Characters) (demo de 10.000 soldados con 20 llamadas de dibujo; falta ver su licencia) y [UnityGpuInstancedAnimation](https://gitee.com/wuwuhb/UnityGpuInstancedAnimation) (MIT según su espejo). Los de primer plano usan el esqueleto normal; la masa de fondo, esta técnica.
- **Jinete y caballo.** Ya tenemos `CaballoMontable.cs` y una pose de montar en `AnimPersonaje`. Faltan animaciones de caballo (galope, giro, caída) y de jinete (lanza, boleadora, sable). Todo lo que aparece con jinete de combate es pago o de licencia incierta; el único libre que parece existir es una colección vieja de foro de Unity (licencia sin confirmar). Probable camino: animar el caballo nosotros sobre un modelo libre o propio.
- **Caída del jinete cuando le cae una boleadora o un tiro**: ragdoll de Unity + clip de caída.
- **Humo, estampidos y cráteres**: ver la sección de efectos del documento anterior; en este caso, humo de pólvora de los fusiles de los vecinos y polvo de la caballada.
- **Moral y comportamiento de masa**: no encontré código libre; hay que escribirlo (los jinetes cargan, rodean y se repliegan; los vecinos se atrincheran o huyen).
- **Representación**: cuidar la mirada sobre los indígenas con rigor histórico (distintas naciones y cacicazgos, motivos del malón, armas reales) y no como caricatura. Tema a hablar antes de modelar.

## Caballos y jinetes: segunda búsqueda (1/12/2026)
Corrección a lo anterior: **sí hay caballos libres**; lo que falta es el jinete combatiendo.
- [Ultimate Animated Animals de Quaternius](https://quaternius.com/packs/ultimateanimatedanimals.html): CC0, 12 animales con más de 12 animaciones cada uno (la página nombra "Gallops", "Walk", "Jump", "Attack", "Death"), formatos FBX, OBJ, glTF y Blend. **No confirmado** que el caballo esté entre los 12 ni qué clips trae; hay que bajarlo y abrirlo.
- [Horse, de Quaternius en Poly Pizza](https://poly.pizza/m/qvTrSG9pZF): CC0, low poly, etiquetado "Animated", FBX/glTF.
- [Rigged Horse (Lyndon Daniels, OpenGameArt)](https://opengameart.org/content/rigged-horse): CC0, archivo Blender con esqueleto; sin galope confirmado.
- En OpenGameArt hay además un pony CC0 en Blender con esqueleto y galope (es pony, no caballo).
- Un proyecto ajeno en GitHub (edades-del-peru) incorporó "un caballo CC0" con jinete de caballería de cuerpo compartido; sirve de idea de cómo se arma un jinete ([pull request](https://github.com/joseamaya/edades-del-peru/pull/621)).

**Jinete**: no hace falta pack. Cuerpo y piernas en pose de montar (ya existe `AnimPersonaje.Montar/Jinete`, pegado a un hueso de la montura) y brazos con clips de Mixamo de lanza, sable o disparo aplicados solo al torso (máscara de la parte superior). Los 4 patas ya vienen resueltos si el caballo trae el galope.

### Resultado de la prueba (1/12/2026): Horse de Quaternius sirve
Bajado de la carpeta de Drive del pack a `D:\Unity\Descargas\animales\FBX` (12 animales, unos 3 MB cada uno). `Horse.fbx`: 1.093 vértices, esqueleto de 65 huesos y 13 animaciones: **Gallop** (19 cuadros, en bucle), **Gallop_Jump**, **Walk**, **Death**, Idle, Idle_2, Idle_Headlow, Eating, Idle_HitReact_Left/Right, Attack_Kick, Attack_Headbutt y Jump_toIdle. Estilo low poly facetado, compatible con el resto del juego. Pendiente: leer el `License.txt` de la carpeta (la página muestra CC0), falta trote (hay que mezclar Walk y Gallop) y falta el punto de montura para el jinete. También están Donkey, Alpaca, Bull, Cow, Deer, Fox, Husky, ShibaInu, Stag, Wolf: sirven para la fauna del pago y los pueblos.

### Prueba de caballo con jinete en Unity (1/12/2026): aprobada para avanzar
`Assets/Scripts/Juego/CaballoPrueba.cs` (solo editor): F11 pone el caballo de Quaternius con Obregón montado dando vueltas, F12 cambia la animación (galope, caminar, reposo, salto, golpe, patada, muerte). Lo aprendido:
- Quaternius repite el primer cuadro al final de cada ciclo: hay que descartarlo o se ve un corte.
- El galope tiene una extensión larga en el aire; se acelera con una curva de velocidad suave (clase `Alabeo`), sin escalones. El salto se acorta igual (despegue, aire y aterrizaje a distinta rapidez) y vuelve solo al galope.
- Los cambios entre animaciones llevan un fundido de 0,18 s.
- La silla se calcula desde el hueso del lomo (`Torso2`) + 0,30 m; la cadera del jinete baja 0,98 m del punto de silla.
Juan: "va bien, hay cosas a mejorar, está todo relativamente ok". Pendientes de pulido: sincronía fina de patas y suelo, pose del jinete sobre el caballo, pelajes criollos.

### Prueba de multitud (1/12/2026): 160 jinetes a 57 fps en el editor
`MultitudPrueba.cs` (solo editor): F6 lanza la carga, F7 cambia la cantidad (20, 40, 80, 160) y muestra los fps. Con **160 jinetes** (caballo de Quaternius con pelaje criollo + jinete de código con quillango y lanza, cada uno con su esqueleto y su animación) corre a **57 fps** en la computadora de Juan, dentro del editor. Conclusión: por ahora **no hace falta** la animación horneada en texturas; queda como plan B si se suman humo, efectos y más unidades. Juan: "espectacular".
Siguiente: lanzas y boleadoras (proyectiles), caída de jinete y caballo, defensores con fusil, humo de pólvora, trazadoras y marcas en el suelo.

## Armas: búsqueda de modelos 3D (1/12/2026)
- **Cañón de campaña con ruedas**: [artileria, de Andreev Evgeny](https://poly.pizza/m/1VfiCTmbc8_) en Poly Pizza: histórico, low poly (2,4 mil triángulos), ruedas de rayos, OBJ/glTF, licencia **CC-BY** (hay que dar crédito al autor en los créditos del juego). Es el candidato.
- **Cañón de barco**: [Cannon de Quaternius](https://poly.pizza/m/J15vlPVvKK) (CC0, estilo de pirata): sirve para fuertes y barcos, no para artillería de campaña.
- **Fusiles y mosquetes**: no hay ninguno de época con licencia libre. Los de Quaternius en Poly Pizza (Rifle, Shotgun, Pistol, Long Pistol) son modernos o de ciencia ficción. En CGTrader hay muchos mosquetes, pero "royalty free" no es CC0 y no se pueden redistribuir en un repositorio público. Opciones: el [Springfield 1855 de Sketchfab](https://skfb.ly/6TVy9) (CC-BY, fusil de percusión muy parecido al Enfield/Minié de la época; bajarlo exige cuenta) o **modelarlos nosotros en Blender**, que es rápido para objetos duros.
- **Sables, lanzas, bayonetas, boleadoras, facones**: modelarlos nosotros (son formas simples).

### Armas descargadas (1/12/2026), en Assets/Modelos/Armas
Cañón de campaña `artileria` (CC-BY, 1.246 polígonos: crédito obligatorio a Andreev Evgeny), sable curvo Cutlass, lanza Spear, cuchillo Knife (los tres de Quaternius, CC0) y horquilla Pitchfork (CreativeTrio, CC0; útil para vecinos y peones). Faltan por modelar: fusil de percusión, bayoneta, boleadoras, facón criollo. Los fusiles de la prueba de defensa (F2) son un modelo provisional hecho con piezas simples.
Segunda tanda de armas (1/12/2026): `Carabina_repeticion.fbx` (CC0, carabina de palanca tipo Henry 1860) y `Escopeta_doble.fbx` (CC0, escopeta de dos caños con gatillos): sirven para vecinos, peones y algunas tropas. El Revolver de austincford (CC-BY) es moderno y no se usa; la Shotgun de Zsky (CC-BY) queda de reserva. Los soldados de línea siguen con el fusil provisional hasta modelar un fusil de percusión largo.
