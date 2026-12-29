# El pueblo de la posta

Pedido de Juan (29/12/2026): agrandar el pago, que cada personaje tenga dónde vivir, que haya más vida, y que de noche las puertas estén cerradas y se pueda entrar con ingenio o por la fuerza antes de que llegue la autoridad.

Plano: `pueblo-posta.svg`. Se apoya en el loteo (`loteo-pago.md`): el pueblo crece a los dos lados del camino real, frente a la pulpería.

## Hecho (primera versión, para probar)

**Cada vecino tiene su casa.** Siete casas nuevas entre la pulpería y el camino real, una de ellas el Juzgado de paz de Don Rufino. Desde las 21:30 cada uno se va a dormir (alguno se queda junto al fuego hasta las 22:30) y sale entre las 5:30 y las 6:30. Los que ya tenían casa cerca usan la suya.

- La lista (lugar, tamaño, de quién es) está en `Assets/Scripts/Pago/Viviendas.cs`. Se arman al dar Play: **no están en la escena** y no se ven en el editor. Con el plano aprobado se pasan a la escena.

**La pulpería cierra de noche.** A las 21 los viejos levantan la partida, Don Ramón se va y se trancan las puertas.

- **Con ingenio**: la puerta de servicio, en el costado del este, tiene la tranca a la vista. Con un cuchillo se levanta sin ruido (tres aciertos con la E). El cuchillo lo da Santos en la faena.
- **Por la fuerza**: cualquiera de las dos puertas, a patadas o a hachazos. Se oye.
- **Adentro**: la plata del cajón y la mercadería de los estantes.
- **La alarma**: suma con cada ruido, y más si hay vecinos despiertos cerca. Si alguien te ve, se llena de golpe.
- **La autoridad**: Don Rufino, juez de paz, que en 1867 era la autoridad del partido en la campaña (a verificar con una fuente). Sale de su casa con un farol. Si te encuentra, devolvés todo, pagás multa y pasás la noche en el cepo.
- **A la mañana** la puerta está arreglada y Don Ramón comenta lo que pasó. Si te vieron, queda enojado.
- Los números (golpes, ruido, multa, plata) están arriba de todo en `Assets/Scripts/Juego/CierreNocturno.cs`.

## Propuesta (falta que Juan apruebe)

| Edificio | Quién vive | ¿Se entra? | Para qué sirve |
|---|---|---|---|
| Capilla | Cura de paso | Sí | Misa, casamientos, refugio |
| Herrería | Herrero y aprendiz | Sí | Arreglar herramientas y armas |
| Tahona | Panadero | Sí | Pan, trabajo de madrugada |
| Partida del juez | Dos milicianos | Sí | Calabozo y cepo; la ronda de noche |
| Barraca de cueros | Acopiador | Sí | Vender cueros y lana; segundo lugar para robar |
| Botica | Boticario | Sí | Curas |
| Fonda y cuartos | Viajeros que cambian | No | Gente nueva cada tanto |
| Costurera | Viuda con hijos | No | Ropa; chicos en la calle |
| Chacra del italiano | Familia | No | Loteo y trama del título falso |
| Chacra de los vascos | Familia de zanjeadores | No | Changas de zanja |

Son unos 18 a 20 vecinos nuevos. Regla para no gastar de más: **se entra donde hay algo para hacer**; las demás casas tienen puerta, luz en la ventana y gente que entra y sale.

Orden sugerido: 1) partida del juez, herrería y capilla; 2) barraca y tahona; 3) el resto.

## Para desarrollo

- `Viviendas` arma casas en tiempo de juego. Conviene pasarlas a la escena cuando el plano quede firme.
- `NPC.Adentro` esconde a un personaje que duerme. `NPC.Mandar(lugar, mira, alLlegar)` lleva a un personaje caminando a un lugar.
- Las puertas que se abren y cierran llevan `PuertaDeNoche`, para que el mapa de caminos no las cuente como pared.
- El robo está escrito para la pulpería. Para otro local hay que separar los datos (puertas, estantes, dueño) de `CierreNocturno`.
- Todavía no hay guardado: lo robado y la relación con cada uno duran lo que dura la partida.

## Dónde quedó (29/12/2026)

- Visto en el juego: todos se van a dormir, se entra por la puerta de servicio y rompiendo la del frente, y el juez llega y te agarra.
- **Falta compilar y probar el último arreglo**: el cepo saltaba antes de que el juez terminara de hablar (`CierreNocturno.Vigilar` ahora espera si hay un diálogo abierto).
- **Falta correr los tests** `CierreNocturnoTests` (la única corrida falló por cómo estaba armado el test, que ya se corrigió) y después todos los tests del juego. Los de lógica pasaron (95), antes de los últimos arreglos.
- La puerta de servicio queda del lado que la cámara no muestra: hay que girar la vista con Q o R.
- Unity se cerró por una falla de la placa de video (Direct3D 12) durante una captura de prueba. Tenerlo en cuenta al optimizar.
