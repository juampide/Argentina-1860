# Sonido

Agregado el 28/12/2026. Todo pasa por `Assets/Scripts/Juego/Sonido.cs`, que se crea solo al dar Play. No toca las escenas.

## Qué suena

| Cosa | Cuándo |
|---|---|
| Viento | Siempre; sube con el viento del clima |
| Lluvia, grillos y sapos | Según el clima y la noche |
| Pájaros y teros | De día, más a la mañana temprano y a la tarde |
| Fogón | Cerca de uno prendido |
| Guitarra (milonga) | Cerca de la pulpería: toca, descansa 14 segundos y vuelve |
| Pasos | Cuando el pie apoya. Más fuerte corriendo, casi nada agachado |
| Cascos | A caballo: al paso, al trote o al galope |
| Pelea | Aire del arma, golpe, tajo, choque de hojas, parada justa y caída |
| Arco | Madera que cruje, cuerda y flecha que se clava |

## Cambiar un sonido

Reemplazar el archivo en `Assets/Resources/Sonidos`, con el mismo nombre. Las variantes se numeran (`paso1`, `paso2`...): se pueden agregar más.

## De dónde salen

- Los efectos los hace `Arte/sonidos/sintetizar.py` por cuenta, sin grabaciones de terceros. Son una base: una grabación real de pasos, pájaros o metal va a sonar mejor.
- La milonga la hizo ACE-Step (licencia MIT) con un pedido escrito. Ver `herramientas-ia.md`.

## Para desarrollo

- Un efecto nuevo: `Sonido.Tocar("nombre", posicion, volumen)`.
- Volúmenes para el menú de opciones: `Sonido.Volumen`, `VolAmbiente`, `VolMusica`, `VolEfectos`.
- La distancia se mide desde el jugador, porque la cámara está lejos.
- Para probar sin parlantes: `Sonido.Tocados` y `Sonido.Ultimo`.
- Falta: la ciudad (campanas, carros, gente), animales, puertas, disparos, caminar sobre madera o barro, y voces.
