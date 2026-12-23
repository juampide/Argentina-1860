# Combate: tiempos de los golpes (23/12/2026)

Para revisar por desarrollo (`Assets/Scripts/Juego/Luchador.cs`).

- Antes el daño entraba siempre al 40 % del ataque. Ahora cada golpe tiene su instante, su velocidad y su final en `Luchador.Tiempos()`. Se midieron en Blender y se verificaron en el juego con una foto en el cuadro del daño.
- El cuchillo alterna tajo y puñalada (`CuchilloPunalada`, que ya estaba en el proyecto).
- La ventana de parry de los enemigos es 0,26 s (la del jugador sigue en 0,3 s), porque el tajo de cuchillo ahora llega antes y si no lo pararían siempre.
- **No usar** `EsgrimaTajo2`, `Tajo4`, `Tajo5` ni `EsgrimaAtaque1` a `3` sin repararlas: los codos saltan entre 70 y 137 grados de un cuadro a otro (medido con el skill `animation-doctor`).

## Micropausa y sacudida
`Assets/Scripts/Juego/Impacto.cs`, solo cuando el jugador pega o recibe. Pausa de 0,045 s (puños), 0,055 (cuchillo), 0,075 (sable), 0,03 (bloqueo), 0,09 (parry y guardia rota) y 0,13 (muerte); la fuerza está en `Luchador.PausaDe` y `TemblorDe`.
- `Impacto` es el único que toca `Time.timeScale`: un futuro menú de pausa tiene que contemplarlo.
- `Impacto.Fuerza` (0 a 1) y `Impacto.Pausas` quedan listos para el menú de opciones: hay gente a la que la sacudida le molesta.

## Pendiente
- Animación visible del ataque a caballo. Probar el arco.
- El cartel "Hablar con…" se queda en pantalla en plena pelea y tapa a los que pelean.
