# Combate: tiempos de los golpes (23/12/2026)

Para revisar por desarrollo (`Assets/Scripts/Juego/Luchador.cs`).

- Antes el daño entraba siempre al 40 % del ataque. Ahora cada golpe tiene su instante, su velocidad y su final en `Luchador.Tiempos()`. Se midieron en Blender y se verificaron en el juego con una foto en el cuadro del daño.
- El cuchillo alterna tajo y puñalada (`CuchilloPunalada`, que ya estaba en el proyecto).
- La ventana de parry de los enemigos es 0,26 s (la del jugador sigue en 0,3 s), porque el tajo de cuchillo ahora llega antes y si no lo pararían siempre.
- **Esgrima convertida de nuevo (28/12/2026).** Los 29 clips `Esgrima*` estaban dañados: la conversión de Mixamo hacía saltar los codos hasta 180 grados, perdía el giro de la muñeca y dejaba los pies unos 15 cm en el aire. Los originales estaban sanos. Se rehicieron con `Arte/blender/retarget_giro.py`; para golpes usar siempre ese script y no `retarget_mixamo.py`.
- Combo de sable: `Tajo1`, `Ataque3`, `Tajo3`, `Ataque2`. El daño entra cuando la punta cruza por delante, medido cuadro por cuadro. `Tajo3` lo hacía mucho antes (0,26 del clip; ahora 0,53). Sale `Ataque4`: es un empujón de escudo y la hoja nunca va adelante.
- Libres y sanos: `Tajo5` (agachado), y `Tajo2`, `Tajo4` y `Ataque1` (largos, con saltos y patadas).
- La guardia con sable es `EsgrimaReposo3`; `EsgrimaGuardia` es una pose de escudo.
- **Puños, cuchillo, bloqueos, guardia rota y arco** también se rehicieron con `retarget_giro.py` (22 clips, incluido `FaenaClavar`). Recuperaron el giro de la cintura, el torso y las muñecas. Instantes del daño ajustados: `PunoJab` 0,53, `PunoCruzado` 0,56, `PunoGancho` 0,53, `CuchilloAtaque` 0,38, `CuchilloPunalada` 0,22.
- Siguen con el método viejo, retocados a mano: caminar, correr, reposo, hablar, agacharse y saltar.
- Para medir golpes en el juego, dejarlo correr en tiempo real: avanzando con `EditorApplication.Step()` la animación se adelanta y engaña.

## Micropausa y sacudida
`Assets/Scripts/Juego/Impacto.cs`, solo cuando el jugador pega o recibe. Pausa de 0,045 s (puños), 0,055 (cuchillo), 0,075 (sable), 0,03 (bloqueo), 0,09 (parry y guardia rota) y 0,13 (muerte); la fuerza está en `Luchador.PausaDe` y `TemblorDe`.
- `Impacto` es el único que toca `Time.timeScale`: un futuro menú de pausa tiene que contemplarlo.
- `Impacto.Fuerza` (0 a 1) y `Impacto.Pausas` quedan listos para el menú de opciones: hay gente a la que la sacudida le molesta.

## Pendiente
- Animación visible del ataque a caballo.
- Arco (28/12/2026): `ArcoCampo.cs` arma el arco de madera, la cuerda que sigue a la mano, las flechas y el carcaj. La flecha sale al 79 % del clip y la ayuda de puntería apunta primero a los rivales de una pelea. Probar sin teclado: `Arqueria.Disparar()`. Falta la correa del carcaj.
- Lo que se cuelga del jugador va en su misma capa (`ArcoCampo.PonerCapa`): si no, aparece la silueta clara encima.
- El cartel "Hablar con…" se queda en pantalla en plena pelea y tapa a los que pelean.
