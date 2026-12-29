# Truco en la pulpería

Mano a mano, sin flor, a 15 puntos, por plata o por porotos. Se juega hablándole a cualquiera de los cuatro viejos.

## Los cuatro (nombres, textos y carácter inventados para la primera versión: Juan los revisa)

| Quién | Cómo juega | Cómo se mueve |
|---|---|---|
| Don Eusebio | tranquilo, casi nunca miente | apoya la palma despacio y sostiene la mirada; si miente, a veces se toca la barba |
| Cirilo | mentiroso | se arrima, sonríe de más y ofrece la mano, tenga o no tenga: no se delata |
| Don Zenón | callado, paciente | casi quieto: una ceja, dos golpecitos; si miente, a veces cierra los ojos |
| Baldomero | arrebatado | puñetazo en la mesa; si miente, a veces vuelve a mirar sus cartas |

La seña aparece dos de cada tres veces que mienten, y una de cada ocho cuando no.

## Dónde se toca cada cosa

- **Textos, plata por día, cuánto arriesga, miente y gesticula**: `Assets/Scripts/Truco/Timberos.cs`.
- **Aspecto**: fichas de `Assets/Resources/Fichas/Truco`.
- **Actuación** (qué hace el cuerpo en cada canto): `Assets/Scripts/Truco/ActorTruco.cs`. Cada gesto es una lista de pasos con manos, inclinación, mirada y cara. Las caras están en `CaraBlender.CC`.
- **Cámara**: `PLANOS` en `MesaTruco.cs` (mesa, cara, cartas). Está adentro de la ronda para que ninguna cabeza tape.
- **Reglas y rival**: `Truco.cs` y `RivalTruco.cs` (no espía las cartas).
- **Baraja**: `Arte/truco/naipes.py`. Sonidos: `Arte/truco/sonidos.py`.

## Para desarrollo

- Capa nueva **Gente** (9): ahí se dibujan todos menos el protagonista. La silueta clara detrás de los edificios es solo para la capa Personaje; Gente entra en "Silueta marca". Los colliders siguen en Personaje.
- `mesa_juego.obj` quedó con lectura habilitada: al jugar se le sacan los naipes de adorno a una copia de la malla.
- `MesaTruco.Instancia.ActorDe("cirilo").CantaTruco(1, false, null)` muestra un gesto a pedido.

## Falta

- De a cuatro en parejas, flor, y mesas en otros lugares del mapa.
- Misiones secundarias de los cuatro.
- El cuello de la ropa se quiebra un poco al inclinarse (se nota en Zenón) y los ojos no se mueven solos: gira la cabeza.
