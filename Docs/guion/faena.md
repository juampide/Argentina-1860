# Faena (oficio de Santos, tarea de P2)

Estado: **primera versión en el juego** (`Assets/Scripts/Juego/Faena.cs`, se activa hablando con Santos); lo demás sigue como propuesta. Sin sonido, sin ropa manchada y sin animación de cuerpo abierto todavía. Sale de `misiones.md` (P2 · Conchabado, tarea "faena con Santos") y de la idea de diseño: **matar y faenar un animal tiene que ser una tarea fea, y sacarle el botín también**. No es una misión de acción con premio: es un trabajo que el Gallego hace porque necesita el conchabo, y que el juego no le deja disfrutar.

## Qué queremos que sienta el jugador

1. **Que es lento.** No hay un botón de "matar". Hay una secuencia de pasos, cada uno incómodo, que no se puede acelerar.
2. **Que es sucio.** Sangre en el suelo y en la ropa, barro, moscas, olor (que se ve en cómo reacciona la gente y los bichos), manos manchadas que no se lavan hasta que uno va al arroyo.
3. **Que cuesta hacerlo bien.** Un cuero cortado mal vale menos. Una muerte mal dada es peor y Santos se lo dice.
4. **Que se te va el estómago y después se te pasa.** El Gallego es labrador, no carnicero: la primera vez le da asco; con las repeticiones se acostumbra, y ese acostumbrarse también es parte del relato (no es del todo una buena noticia).
5. **Que el loot es lo que sale de ahí, no un menú.** Cuero, sebo, carne, achuras y huesos se sacan pieza por pieza, con las manos, en ese orden. No se "lootea" un cadáver con una tecla.

## Qué dice la época (y de dónde sale)

Fuentes leídas para esto. Lo que no se pudo confirmar va marcado.

- **Artículo de Rocca** (<https://buenosaireshistoria.org/juntas/cuando-los-mataderos-estaban-en-liniers/>): historia institucional de los mataderos. Aporta el escenario, no el proceso: faena siempre a la intemperie; en verano carne en el suelo de tierra, al sol y con insectos; en invierno barro y agua estancada; ganado semisalvaje arreado a caballo con lazos; corrales de postes gruesos; en 1860 la Municipalidad dijo que el método no podía seguir por razones de salud, y en 1877 se habló de una playa "inmunda". **No describe el desollado ni el aprovechamiento.**
- **"El matadero" de Esteban Echeverría** (escrito hacia 1838-40, publicado en 1871; <https://es.wikisource.org/wiki/El_Matadero>). Es ficción y es una denuncia política, no un manual: exagera. Pero da imágenes concretas y de época, que usamos con cuidado:
  - el animal se enlaza con lazos y piales; se le **cortan los garrones** para que caiga y después se lo **degüella con el cuchillo**; sale un chorro de sangre;
  - se lo cuelga de la carreta, se lo desuella y descuartiza rápido; las reses quedan **tendidas sobre sus cueros**;
  - la playa está regada de sangre, charcos mezclados con bosta y barro; el zanjón se lleva la sangre;
  - los carniceros van con cuchillo, brazos desnudos y la cara manchada;
  - alrededor: **muchachos** que se tiran bolas de carne y vejigas y se pelean por una tripa o un mondongo; **achuradoras** (mujeres pobres) que destejen tripas, arrancan sebo y vacían panzas y vejigas; **perros flacos y mastines** que pelean por un hígado; **gaviotas** atraídas por el olor a carne que graznan sobre la faena;
  - se saca el **sebo**; el **matambre** se guarda como premio; riñonada, hígado, bofe y mondongo son las achuras.
- **Lo que no hay en esas fuentes** y por lo tanto hay que tratar como **a verificar**: cómo se curtía y vendía el cuero en el campo en 1867, qué precio tenía, cómo se hacía el sebo (derretido en una olla grande), el uso de cuernos, huesos y pezuñas, y el detalle de la "carneada" de estancia (que no es igual a un matadero). Para esto hay que buscar otra fuente (por ejemplo "La carneada" de Fray Mocho, o historia rural sobre saladeros y estancias). **Hasta entonces lo que sigue en esos puntos es propuesta, no dato.**

Ojo con el escenario: La Soledad es una estancia de campo, no un matadero de ciudad. La faena acá es **chica, de a una res, a mano**, en un rincón del corral grande, con pocos testigos. El horror del matadero (decenas de reses, doscientas personas) queda como referencia de lo que el Gallego ve en la ciudad en el acto 2.

## Quién enseña

**Santos** (en `nicasio.asset` todavía figura el nombre viejo): sabe "sacar un cuero entero sin cortarlo" y carnear. Le tiene miedo a la leva; se puede cruzar con S3 (la papeleta de Santos). Habla de vos, con alguna marca de campo, y lo apura. No se burla del asco del Gallego: ya pasó por lo mismo.

## Los pasos

Cada paso es un momento de la secuencia. Entre uno y otro el jugador puede dejar y seguir, pero el animal **no se recupera ni se limpia solo**: lo hecho, hecho.

| # | Paso | Qué hace el jugador | Qué lo hace feo |
|---|---|---|---|
| 1 | **Elegir y apartar** | Santos señala un novillo flaco o viejo. El Gallego lo aparta del grupo hacia el rincón del corral, caminando detrás. | El animal lo mira, se resiste, se asusta. Los otros se agitan. |
| 2 | **Enlazar y derribar** | Santos enlaza. El Gallego tiene que ayudar: sostener el lazo y empujar para que el animal caiga. | Bramidos, esfuerzo, barro, el animal cae mal. No hay música. |
| 3 | **El garrón y el degüello** | El Gallego tiene que **mantener apretada** una tecla (no un clic) mientras el cuchillo entra. Santos le va diciendo cómo. | Tarda. Si suelta, hay que repetir. La primera vez le tiemblan las manos. Sangre en la ropa. Sonido de la respiración del animal. |
| 4 | **Esperar a que se vacíe** | No hay nada que hacer: mirar, esperar. | Es **el tiempo muerto a propósito**: el animal tarda en dejar de moverse, la sangre corre hacia el zanjón. Las moscas ya están. |
| 5 | **Cuerear** | Cortes guiados por el cuero: patas, vientre, pecho. Se trazan  siguiendo la línea que muestra Santos. Cuanto más parejo, más entero sale el cuero. | Los cortes salen resbalosos y calientes. Si se corta mal el cuero, vale menos y Santos lo señala. |
| 6 | **Sacar el cuero** | Tirar del cuero (tecla repetida, con peso), separándolo de la carne con el cuchillo. | El ruido de eso. Grasa en las manos. |
| 7 | **Abrir y sacar las achuras** | Sacar, una por una: hígado, riñones, bofe, panza, tripas. | Las tripas humean. Es el paso donde al Gallego se le va el estómago la primera vez (arcada y pantalla que se mueve; no se puede saltear). |
| 8 | **Sebo y descuartizar** | Cortar el sebo de la riñonada, separar los cuartos, colgarlos. | Todo resbala. Las moscas se multiplican. |
| 9 | **Lo que queda** | Se junta lo que se aprovecha (cuero, sebo, carne, achuras, huesos). El resto se deja a los perros. | Los perros y las gaviotas bajan apenas uno se aleja. |

### Los que miran

Como en Echeverría, alrededor de la faena se juntan los que viven de lo que sobra, aunque a escala chica de campo:

- **perros flacos** que se acercan despacio y no se van;
- **gaviotas y aves de carroña** sobre el corral (de las fuentes, gaviotas; los caranchos son propuesta del juego y tienen sentido en la pampa);
- **uno o dos chicos del rancho** que esperan las achuras: el Gallego puede **dárselas o venderlas**. Santos dice que los de la estancia tienen derecho a las menudencias; regalarlas suma confianza, venderlas suma plata.

## Después de la faena

- **El Gallego queda sucio**: sangre y grasa en la ropa (los materiales de ropa de los personajes ya admiten manchas; hay que ver si se puede teñir una zona), moscas que lo siguen un rato, y **la gente reacciona** (Matilde le hace lavar antes de entrar a la cocina; otros se corren). Se limpia en el arroyo (sirve la salpicadura de agua que ya hace `PolvoPasos`).
- **Estómago**: durante un rato después no quiere comer carne; hay que ver si esto entra en el sistema de hambre. *Propuesta.*
- **Habituación**: cada faena hace menos fuerte la arcada. La primera, el Gallego vomita; a la quinta, apenas aprieta los dientes; a la décima, ni lo nota, y Santos se lo comenta ("ya te vas acostumbrando", dicho con cierta pena). Esto **sube la habilidad Faena**.
- **Pago**: Santos paga por el cuero (según qué tan entero salió) y se queda con la carne para la peonada. Plata y confianza de Santos.
- **Marca para la historia**: queda para el malón (P6) y el acto 2: el Gallego ya sabe matar y cuerear, y cuando vea el matadero de Buenos Aires no le va a ser ajeno. *Idea, para discutir.*

## Lo que hay que armar (desarrollo)

Nada de esto existe todavía en el juego. De lo más barato a lo más caro:

1. **Secuencia de pasos** como tarea (como el arreo, pero lineal): HUD con el paso actual, controles de mantener y de trazar, resultado final.
2. **Una res que se pueda derribar y faenar**: hoy la fauna camina y pasta; no hay animación de caer. Opción barata: rotar el modelo hasta que quede tendido, y cambiar a un modelo de res "sin cuero" para los pasos 6 a 8 (esto último es modelado nuevo).
3. **Sangre**: charcos que crecen en el suelo (el sistema de marcas de `PolvoPasos` sirve de base), manchas en la ropa, salpicaduras de partículas.
4. **Ambiente**: moscas (partículas), perros y aves que se acercan, sonidos (respiración, cuchillo, el cuero que se despega). **Sin música.**
5. **Cuero como objeto del morral** (con calidad según el corte), sebo, achuras, carne cruda, huesos: fichas de objeto nuevas.
6. **Reacciones**: la gente que se corre, el Gallego que se descompone (cámara temblando, respiración, texto del asco).

## Límites y cuidado

- El juego es de violencia realista, pero la intención acá es **que incomode, no que impresione**: sangre y charcos, no desmembramiento detallado. En el estilo del juego (personajes simples, facetados) la crudeza visual se logra más con sonido, ritmo y reacciones que con detalle del cuerpo.
- Dejar una **opción** para bajar el nivel de detalle (por ejemplo, ocultar la sangre) para quien no quiera ver todo. *Propuesta.*

## Preguntas abiertas

1. ¿Es siempre una vaca, o también ovejas y cerdos? (La esquila, el lanar de 1867, no está en esta tarea.)
2. ¿Qué tan explícito es lo visual? Propuesta: charcos, manchas y sonido; el cuerpo abierto se ve poco y desde lejos.
3. ¿El cuereo es un minijuego de trazar , o una secuencia de teclas?
4. ¿El Gallego vomita en la primera faena, o solo se descompone?
5. ¿Los chicos que esperan las achuras son personajes con nombre o solo ambiente?
6. ¿Se puede **negar** a hacerlo? Si no hace faena ni doma, no avanza P2. Propuesta: puede elegir una de las dos, pero no ninguna (es una de las "dos de cuatro" de P2).
7. ¿Qué precio tiene un cuero en 1867? Hay que buscarlo (ver economía).
