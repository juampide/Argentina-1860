using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Al salir de Play borra las copias en memoria que el juego dejó sueltas (cuerpos moldeados de los personajes, mapas dibujados):
    /// el editor no las libera solo y después de muchas pruebas llegaba a ocupar más de 30 GB.
    /// </summary>
    [InitializeOnLoad]
    static class LimpiezaMemoria
    {
        static LimpiezaMemoria()
        {
            EditorApplication.playModeStateChanged -= Cambio;
            EditorApplication.playModeStateChanged += Cambio;
            Pedir();   // después de compilar también quedan copias que ya nadie usa
        }

        static void Cambio(PlayModeStateChange e)
        {
            if (e == PlayModeStateChange.EnteredEditMode) Pedir();
        }

        // con el editor sin foco, delayCall puede no llegar nunca: se cuenta con update, unos cuadros después de que la escena se rearma
        static int espera;
        static void Pedir() { espera = 20; EditorApplication.update -= Contar; EditorApplication.update += Contar; }
        static void Contar()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.update -= Contar; return; }
            if (EditorApplication.isCompiling || --espera > 0) return;
            EditorApplication.update -= Contar; Limpiar();
        }

        [MenuItem("Argentina 1860/Muestras/Liberar memoria")]
        static void Limpiar()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var usadas = new HashSet<Mesh>();
            foreach (var s in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>()) if (s.sharedMesh != null) usadas.Add(s.sharedMesh);
            foreach (var f in Resources.FindObjectsOfTypeAll<MeshFilter>()) if (f.sharedMesh != null) usadas.Add(f.sharedMesh);
            int n = 0;
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>())
                if (!EditorUtility.IsPersistent(m) && !usadas.Contains(m) && (m.blendShapeCount > 0 || m.bindposeCount > 0)) { Object.DestroyImmediate(m); n++; }
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (!EditorUtility.IsPersistent(t) && t.name == "Mapa del pago") { Object.DestroyImmediate(t); n++; }
            foreach (var t in Resources.FindObjectsOfTypeAll<RenderTexture>())
                if (!EditorUtility.IsPersistent(t) && t.name == "Minimapa") { t.Release(); Object.DestroyImmediate(t); n++; }
            if (n > 0) { EditorUtility.UnloadUnusedAssetsImmediate(); Debug.Log($"[Memoria] {n} copias sueltas borradas al salir de Play."); }
        }
    }
}
