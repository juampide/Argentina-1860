# Render y armado de mundo: diagnóstico y plan

Escrito el 2026-12-23 a pedido de dirección de arte (Juan). El objetivo es subir el render a un estándar alto (HDRI, materiales físicos, sombras de contacto, atmósfera, reflejos, tonemapping, bloom, antialiasing temporal, desenfoque de movimiento) y lograr un mundo más complejo, sólido y vívido, sin cambiar la jugabilidad.

**Estado (23/12/2026): aplicado al pago y a Buenos Aires, en la rama `juan/experimento-personajes`, sin subir. Desarrollo tiene que revisarlo: toca sistemas, shaders y render.**

## Qué quedó aplicado

| Pedido | Cómo quedó |
|---|---|
| Luz de ambiente | La da el cielo del propio juego (`Ambiente`), que cambia con hora y clima. No es una foto HDRI: una foto fija no acompañaría el ciclo de día |
| Materiales físicos | Texturas con relieve y rugosidad en suelos, muros, techos, maderas y ropa. Menú *Muestras → Aplicar el arte nuevo* |
| Sombras de contacto y aire | `RenderMundo` + `AireLuz.shader` |
| Niebla | Por píxel en `Mundo.shader` (por vértice aclaraba de más los suelos grandes) |
| Color, bloom y tonos de cine | `EtalonajeCine` |
| Antialiasing temporal y desenfoque de movimiento | Prendidos; el desenfoque, suave |
| Filtro de pintura y grano | Apagados (decisión de Juan). F4 prende el filtro para comparar |
| Círculo oscuro (niebla de guerra) | Apagado (decisión de Juan). F10 lo prende para comparar (`Niebla.DE_ENTRADA`) |
| Reflejos | Los del cielo. Los reflejos en pantalla no funcionan con la cámara ortográfica del juego |
| Fuego | `Llama.shader`, material `llama_viva` |
| Ciudad | Usa `Ambiente` con la hora fija en las 10; zaguanes, rejas y balcones con volumen cerca de la plaza; frontón de la Catedral; árboles modelados |
| Memoria | Cada cara usa solo los gestos que el juego necesita (`VestirModelo.Liviana`) y `LimpiezaMemoria` borra las copias sueltas del editor. De 11,4 a 5 GB de placa |

Rendimiento medido en el editor, a 1920×1080, sin el tope de 60 (RTX 3060): pago 106 cuadros por segundo; ciudad 97.

**Para revisar:** menús *Argentina 1860 → Muestras → Ronda de capturas*, *Ronda de horas y clima* y *Retratos de la gente* (en Play). Dejan las fotos en `Library/CapturasMCP/ronda`.

**Falta:** hora variable en la ciudad, más detalle en Cabildo y Recova, versión liviana de las mujeres para multitudes.

*Lo que sigue es el diagnóstico previo; queda como historia.*

## Qué hay hoy (URP 17.6, Unity 6000.6.9f1)

| Pedido | Hoy | Qué falta |
|---|---|---|
| Iluminación HDRI | No. Ambiente de tres colores que `Ambiente.cs` cambia con la hora | Que el cielo (`Argentina/Cielo`) ilumine y se refleje, actualizado cada tanto. Un HDRI fijo no sirve solo: el juego tiene ciclo de día y clima |
| Materiales físicos | A medias. `Mundo.shader` acepta relieve y suavidad, pero hay relieve en 34 de los materiales y la suavidad es 0 en 130 | Mapas de relieve y rugosidad por material |
| Sombras de contacto | Oclusión ambiental (SSAO) prendida; sombras en 4 cascadas | Revisar intensidad y radio. URP no trae un efecto de sombras de contacto |
| Atmósfera | Niebla por distancia, niebla baja y polvo | Niebla con altura y luz del sol. URP no trae niebla volumétrica |
| Reflejos | No hay sondas de reflejo en `Pago.unity` | URP 17.6 trae reflejos en pantalla (SSR), **pero no funcionan con cámara ortográfica**, que es la del juego. Servirían en los diálogos; para el juego, sondas de reflejo |
| Tonemapping | El perfil del pago pide ACES, pero `EtalonajeCine` lo pisa con Neutral | Elegir uno y dejarlo en un solo lugar |
| Bloom | Sí, suave | Nada |
| Antialiasing temporal | No, usa SMAA | Probar TAA: el pasto y los árboles con viento propio pueden dejar estela si sus shaders no escriben vectores de movimiento |
| Desenfoque de movimiento | No | Solo tiene sentido en diálogos y cinemáticas. En la cámara de juego molesta para leer la acción |

El filtro de pintura (`PinturaRenderFeature`) va encima de todo y tapa parte del detalle fino.

## Qué mostró la prueba

Se sacó el filtro de pintura, se puso ACES, luz y reflejos del cielo y suavidad en 17 materiales (solo en memoria, al atardecer, dos cámaras). **La imagen cambió poco y quedó más oscura.** Los efectos no resuelven lo que más se nota:

- el pasto son matas sueltas de pocas hojas grandes y rígidas, con suelo liso entre ellas;
- el suelo no tiene escala chica: ni piedras, ni bosta, ni pastito corto, ni bordes entre tierra y pasto;
- los objetos (la carreta) son formas simples de un solo color.

Esa prueba de efectos es de una sola escena a una sola hora: falta repetirla en el rancho y la ciudad.

## El rincón de muestra (paso 1, hecho)

Escena `Assets/Muestras/RinconPulperia/RinconPulperia.unity`: copia del pago con la pulpería y su patio vestidos. No toca `Pago.unity`. Se abre y se da Play. El menú *Argentina 1860 → Muestras → Armar el rincón de la pulpería* **la rehace desde cero** (también el prefab y los materiales): no correrlo después de editarla a mano.

- **Suelo**: patio de tierra con huellas de carreta, cascos y botas, charcos y paja, que se funde con el pasto. Unas 8.300 matas de hoja fina.
- **Paredes**: cal, revoque grueso y ladrillo en capas, con humedad y chorreaduras. Letrero pintado y gastado.
- **Techo**: azotea de ladrillo con chimenea, pretiles, cornisa y gárgolas; alero de tejas coloniales una por una.
- **Cosas**: barriles, cajones, bolsas, banco, leña, escalera, charque, cueros estaqueados, bebedero, rueda.
- **Interior**: piso de tablas gastado donde se camina, cal ahumada con zócalo a la almagra, estantería con mercadería (telas, botellas, porrones, pilones de azúcar, sombreros, loza), mostrador con reja y hueco para despachar, balanza, vitrina, recado en su caballete, ponchos y lazos, dos mesas (truco y mate), bolsas y barriles.
- **Luces**: cuatro faroles y dos velas adentro, dos faroles bajo el alero. Titilan y suben de noche (`Ambiente.LucesDeNoche`).
- **Rendimiento** (cámara de juego, 1920 × 1080, sin el límite de 60): patio de día, 95 cuadros por segundo con la muestra y 117 sin ella (medido antes de sumar el interior); adentro, 86 de día (medido antes de sumar las velas y los faroles de afuera) y 77 de noche.
- Las fuentes (texturas y modelos por código) están en `Arte/blender/rincon`.

### Árboles y caballos (misma escena)

- **Árboles** (`Arte/blender/arboles`: `hojas.py`, `arboles.py`): ombú, tala, espinillo, coronillo, sauce y ceibo, tres formas de cada uno, con hojas propias por especie, corteza de Poly Haven y la flor del ceibo y del espinillo. Van en los mismos lugares que los árboles del terreno. La cortadera y el pasto siguen siendo los de antes.
- **Caballo criollo** (`Arte/blender/animales`: `caballo.py`, `pelajes.py`): malla nueva sobre el esqueleto anterior, así sirven las mismas animaciones. Seis pelajes (zaino, oscuro, alazán, gateado, overo, tordillo) con el pelo peinado y en relieve, recado, cabezada y cabestro al palenque.
- **Escala**: el caballo nuevo mide 2,20 m a la punta de las orejas (2,09 m los del mundo, que van al 95 %). El del pago mide 1,65 m (1,57 m) y queda chico: el recado y el jinete están puestos para un lomo a 1,50 m, así que hoy quedan altos.
- **Rendimiento** en el patio, sin el límite de 60: 82 cuadros por segundo de día y 68 de noche.
- **Para desarrollo**: son enganches optativos y vacíos en el pago (`BosqueViento.DatosMuestra`, `ModelosFauna.CaballoNuevo`, `ModelosFauna.Ensillar`); los llena `RinconPulperia` al abrir la muestra. Pendiente: versión liviana del caballo para lejos (hoy unos 27 mil triángulos, 31 mil ensillado).

Para desarrollo, si se lleva al pago: `RinconPulperia.cs` cuelga las piezas de lo que arma `Pulperia`; convendría que `Pulperia` las use directamente. El patio usa el material Lit de URP con transparencia; `RinconPulperia` lo oscurece con `Ambiente.Humedad`. El interior viejo no se borra: se apagan sus dibujos y quedan sus colisiones, así que los muebles nuevos respetan esos lugares. La carpeta de la muestra pesa unos 196 MB (va por LFS lo que corresponda).


## Orden propuesto

1. **Un rincón de muestra** (la pulpería y 30 m alrededor) hecho al nivel que buscamos, en una escena aparte. Define la vara antes de tocar todo el mapa.
2. **Suelo y pasto**: capas de terreno con relieve y mezcla por altura, pasto corto tupido más matas altas, y detalle suelto.
3. **Materiales**: relieve y rugosidad en adobe, madera, paja, teja, cuero y metal.
4. **Luz**: cielo que ilumina y se refleja, sondas en interiores, un solo tonemapping.
5. **Objetos**: carreta, pulpería y ranchos remodelados en Blender, con piezas que se combinan, bordes gastados y desorden de uso.
6. **Cámara**: TAA en el juego; reflejos en pantalla y desenfoque de movimiento solo en diálogos.
7. **Vida**: más gente con rutina, animales, humo, ropa tendida, huellas.

Cada paso se mide con la tecla **0**: tiene que quedarse en 60 cuadros por segundo.

## Decisiones pendientes

- **Filtro de pintura**: comparado en la pulpería (como está, suave y apagado), a Juan le resulta indiferente. Queda como está; lo que importa es el detalle del mundo.
- **HDRP**: trae niebla volumétrica, sombras de contacto y cielo físico, pero obliga a rehacer todos los shaders propios. No se recomienda.
