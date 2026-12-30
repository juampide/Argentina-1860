using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Las mallas de los personajes (vestidas, modeladas, con los dedos arreglados) se comparten entre los que son iguales y quedan guardadas.
    /// Al pasar de un mundo al otro, acá se borran las que ya no usa nadie: si no, la gente del pago seguía ocupando memoria en la ciudad.
    /// Si después hace falta una, se arma de nuevo sola. Se instala solo.
    /// </summary>
    public class MemoriaPersonajes : MonoBehaviour
    {
        const int CUADROS = 5;   // los que se espera para que se vaya lo viejo y se arme la gente del mundo nuevo

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar()
        {
            var go = new GameObject("Memoria de personajes") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<MemoriaPersonajes>();
        }

        void OnEnable() { SceneManager.sceneLoaded += AlCargar; }
        void OnDisable() { SceneManager.sceneLoaded -= AlCargar; }

        void AlCargar(Scene e, LoadSceneMode modo)
        {
            if (modo != LoadSceneMode.Single) return;
            StopAllCoroutines(); StartCoroutine(Luego());
        }

        IEnumerator Luego() { for (int i = 0; i < CUADROS; i++) yield return null; Soltar(); }

        static HashSet<Mesh> EnUso()
        {
            var l = new HashSet<Mesh>();
            foreach (var s in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>()) if (s.sharedMesh != null) l.Add(s.sharedMesh);
            foreach (var f in Resources.FindObjectsOfTypeAll<MeshFilter>()) if (f.sharedMesh != null) l.Add(f.sharedMesh);
            return l;
        }

        /// Borra las mallas guardadas que no usa nadie. Devuelve cuántas.
        public static int Soltar()
        {
            var uso = EnUso();
            return VestirModelo.SoltarMallas(uso) + AnimPersonaje.SoltarMallas(uso);
        }

        /// Saca de un guardado las mallas que no están en uso y las borra (solo las copias nuestras, nunca un modelo del proyecto).
        internal static int Soltar<K>(Dictionary<K, Mesh> guardadas, HashSet<Mesh> uso)
        {
            var sobran = new List<K>(); int n = 0;
            foreach (var kv in guardadas) if (kv.Value == null || !uso.Contains(kv.Value)) sobran.Add(kv.Key);
            foreach (var k in sobran)
            {
                var m = guardadas[k]; guardadas.Remove(k);
                if (m == null) continue;
                n++;
                if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            }
            return n;
        }
    }
}
