# Uso en este proyecto

Agregado por nosotros (2026-12-23); no viene del autor.

- El juego usa **URP 17.6** (Unity 6000.6.9f1). Lo de HDRP y Built-in no aplica; se sacó `hdrp-guide.md`.
- Lo que no está en la tabla: URP 17.6 trae **reflejos en pantalla (SSR)**, pero se saltean con cámara ortográfica, que es la del juego. También trae STP como reescalado. No trae niebla volumétrica ni sombras de contacto.
- Si el skill y el paquete no coinciden, manda el código de `Library/PackageCache/com.unity.render-pipelines.*`.
- TAA y desenfoque de movimiento necesitan vectores de movimiento: el pasto y los árboles que se mueven por shader dejan estela si su shader no los escribe.
- Nunca cambiar `sharedMaterial` ni archivos de `Assets/Settings` para probar: usar copias en memoria. Shaders y configuración son de desarrollo.
- Diagnóstico y plan: `Docs/mundo/render-y-mundo.md`.
