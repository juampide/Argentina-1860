# Árboles pampeanos: colores de hojas y corteza

Base de los tonos de `Assets/Scripts/Editor/BosqueQuaternius.cs`. Las fuentes dan descripciones **cualitativas** (no valores de color);
los valores RGB del código son una traducción nuestra de esas descripciones, sobre las texturas del pack Quaternius (CC0).

| Especie | Hojas | Corteza | Fuente |
|---|---|---|---|
| Ombú (*Phytolacca dioica*) | copa verde, hojas anchas | grisácea a pardo-grisácea, fisurada | EcuRed, Wikipedia, ficha educativa uruguaya (una fuente menciona tonos rojizos: no usado) |
| Tala (*Celtis tala*) | verde claro, caducas | grisácea, lisa o agrietada, con fisuras longitudinales | Jardín Botánico de Buenos Aires, Wikipedia, Bonplandia (hojas de sol y sombra) |
| Espinillo (*Vachellia caven*) | compuestas, finas, parcialmente caducas; flores amarillas muy aromáticas (ago-sep) | gruesa, agrietada, opaca, negruzca | Wikipedia, ficha chilena, Lillo |
| Coronillo (*Scutia buxifolia*) | perennes, verde oscuro y lustroso | castaño oscuro, rugosa, se desprende en placas | MGAP Uruguay, Jardín Botánico de Buenos Aires |
| Sauce criollo (*Salix humboldtiana*) | angostas, verde pálido | muy rugosa, de moreno a pardo grisáceo | ficha chilena (Curriculum Nacional), ficha mexicana |
| Ceibo (*Erythrina crista-galli*) | trifoliadas, verde; caducas; flores rojas | gruesa, suberosa, con surcos profundos | MGAP Uruguay, Kew (POWO), Embrapa |

Floración (primavera, activada en `BosqueQuaternius.FLORACION`): espinillo con bolitas de flores amarillo dorado; ceibo con racimos rojo carmesí.
Dos de cada tres árboles de esas especies florecen, para que no sea parejo.

Nota técnica: la textura de hojas de los árboles retorcidos del pack Quaternius viene roja; se usa una copia pasada a verde oliva
(`Leaves_TwistedTree_Verde.png`, mismo recorte). Esa era la causa de los árboles violáceos.

Pendiente (las fuentes no lo resuelven): color exacto de las hojas del ombú y del ceibo; caída de hoja en otoño/invierno.
