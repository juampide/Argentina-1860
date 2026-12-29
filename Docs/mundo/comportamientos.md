# Comportamientos: la gente y los animales del pago

Solo en `Pago.unity`. Buenos Aires sigue como estaba (`NPC.Actualizar` recibe `conRutina: true` nada más que desde `JuegoPago`).

## La gente (`Assets/Scripts/Personajes`)

- **`Rutinas.cs`** (diseño): un renglón por personaje. Cuánto se aleja de su lugar, si es corajudo, qué le gusta hacer (peso de cada cosa), sus saludos. También las frases que se dicen entre ellos (`CHARLAS`).
- **`Conducta.cs`** (desarrollo): la cabeza. De más urgente a menos: pelea o herido cerca → le hablan → se le vienen encima o ve un arma → alguien se arrima (mira y saluda) → su rutina.
- **El ritmo** está en `Conducta.Duracion` y `Conducta.Pausa`: cada acción dura entre 18 y 120 s, con 14 a 40 s de descanso después. `CAMINANDO_A_LA_VEZ` (2) limita cuántos vecinos andan en camino al mismo tiempo.
- Nadie corre. El asustadizo se aleja caminando y se agacha; el corajudo se planta. Queda con recelo unos 4 minutos. **No devuelven los golpes**: falta decidir si pelean.
- De noche y con lluvia buscan el fogón prendido o el frente de la casa.
- **El que atiende un local** (`puesto` en `Rutinas.cs`, con `abre` y `cierra`): no sale de atrás del mostrador mientras está abierto. Acomoda el estante, se arrima al cliente y, si hay pelea, se agacha ahí mismo. A la hora de cerrar se va al rancho más cercano y a la mañana vuelve. Cerrado no vende. Por ahora es solo Don Ramón (6:30 a 21). Los viejos del truco se quedan toda la noche: a decidir junto con lo del ladrón.
- **`Caminos.cs`**: mapa de caminos (NavMesh) que se arma solo, en segundo plano, al acercarse a cada lugar. Toma paredes, cercos, muebles y troncos. Lo que se mueve (animales, carretas, gente, jugador) se esquiva por colisión. No se guarda en la escena.
- `ControladoAfuera`, la llegada (P1) y la faena apagan la rutina. `NPC.RutinasActivas = false` la apaga para todos.

## Los animales (`Assets/Scripts/Pago/Fauna.Instinto.cs` y `Fauna.Conducta.cs`)

- Arrancan, doblan y frenan con peso, y tantean adelante para rodear obstáculos.
- Cada uno tiene su reflejo y su nervio: el susto recorre la manada como una ola. Al escapar frenan, se dan vuelta y miran.
- En la manada cada uno pasta por su lado; unos pocos vigilan. Las vacas ahora bajan la cabeza para comer.
- **Presencia del jugador** (`Presencia.Impone`): agachado o quieto asusta menos; corriendo o al galope, más. Con el tiempo se acostumbran.
- Perros: ladran, después huelen y acompañan; si lastimás a alguien quedan con rencor. Caballos sueltos: miran y se apartan.
- Al herir a uno, embisten solo vacas, pumas, carpinchos y ñandúes, y no más de tres. Antes lo hacían todas las especies que no vuelan.

## Sucesos

`Sucesos.Avisar(tipo, dónde, autor)` avisa a gente y animales de un golpe, una herida, una muerte o un animal cazado.

## Nombres y frases

Las frases y los nombres sobre la gente están en `JuegoPago.DibujarRotulos`: el nombre aparece solo a menos de 9 m y nunca encima de una frase.

## Probar

`Fauna.Censo(posición, radio)` lista qué hace cada animal; `npc.Conducta.Estado` y `.Haciendo`, lo de cada persona. Tests: `ConductaTests`.
