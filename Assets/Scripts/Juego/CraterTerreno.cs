using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Argentina1860
{
    /// <summary>
    /// Cráteres que cambian el terreno de verdad: se hunde la altura del Terrain (con un labio levantado alrededor) y se pinta tierra removida
    /// sobre el suelo. Las colisiones, los pasos y los jinetes ya ven el hoyo.
    /// En el editor, lo que se cava durante Play se devuelve a como estaba al salir de Play, para no dejar el terreno del proyecto agujereado.
    /// Capas del terreno del pago: 0 pasto verde, 1 pasto seco, 2 tierra, 3 agua.
    /// </summary>
    public static class CraterTerreno
    {
        const int CAPA_TIERRA = 2;

        struct RespaldoAltura { public TerrainData td; public int x, y; public float[,] h; }
        struct RespaldoSuelo { public TerrainData td; public int x, y; public float[,,] a; }
        static readonly List<RespaldoAltura> alturas = new List<RespaldoAltura>();
        static readonly List<RespaldoSuelo> suelos = new List<RespaldoSuelo>();

#if UNITY_EDITOR
        [InitializeOnLoadMethod]
        static void Enganchar()
        {
            EditorApplication.playModeStateChanged -= AlCambiarModo;
            EditorApplication.playModeStateChanged += AlCambiarModo;
        }

        static void AlCambiarModo(PlayModeStateChange e)
        {
            if (e == PlayModeStateChange.ExitingPlayMode) Restaurar();
        }
#endif

        /// Devuelve el terreno a como estaba antes de los cráteres (en orden inverso, para que los que se superponen vuelvan bien).
        public static void Restaurar()
        {
            for (int i = suelos.Count - 1; i >= 0; i--) { var r = suelos[i]; if (r.td != null) r.td.SetAlphamaps(r.x, r.y, r.a); }
            for (int i = alturas.Count - 1; i >= 0; i--) { var r = alturas[i]; if (r.td != null) r.td.SetHeights(r.x, r.y, r.h); }
            suelos.Clear(); alturas.Clear();
        }

        /// Cava un cráter en el punto del mundo: radio (m) del hoyo y profundidad (m) en el centro.
        public static void Cavar(Vector3 mundo, float radio, float profundidad)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                if (t == null || t.terrainData == null) continue;
                var pos = t.transform.position; var td = t.terrainData; var size = td.size;
                if (mundo.x < pos.x || mundo.x > pos.x + size.x || mundo.z < pos.z || mundo.z > pos.z + size.z) continue;

                // ----- altura -----
                int res = td.heightmapResolution;
                float celda = Mathf.Max(size.x, size.z) / (res - 1);
                float r = Mathf.Max(radio, celda * 2.5f);                      // si el mapa de alturas es grueso, el hoyo no puede ser más fino que él
                float alcance = r * 1.9f;                                      // hoyo + labio
                int cx = Mathf.RoundToInt((mundo.x - pos.x) / size.x * (res - 1)), cz = Mathf.RoundToInt((mundo.z - pos.z) / size.z * (res - 1));
                int n = Mathf.CeilToInt(alcance / celda);
                int x0 = Mathf.Max(0, cx - n), z0 = Mathf.Max(0, cz - n), x1 = Mathf.Min(res - 1, cx + n), z1 = Mathf.Min(res - 1, cz + n);
                int w = x1 - x0 + 1, hh = z1 - z0 + 1;
                if (w < 2 || hh < 2) continue;
                var h = td.GetHeights(x0, z0, w, hh);
                alturas.Add(new RespaldoAltura { td = td, x = x0, y = z0, h = (float[,])h.Clone() });
                for (int iz = 0; iz < hh; iz++)
                    for (int ix = 0; ix < w; ix++)
                    {
                        float px = pos.x + (x0 + ix) / (float)(res - 1) * size.x, pz = pos.z + (z0 + iz) / (float)(res - 1) * size.z;
                        float d = Mathf.Sqrt((px - mundo.x) * (px - mundo.x) + (pz - mundo.z) * (pz - mundo.z));
                        float hundido = d < r ? profundidad * Mathf.Pow(1f - (d / r) * (d / r), 1.3f) : 0f;      // cuenco: profundo al medio, sin borde brusco
                        float u = (d - r * 1.12f) / (r * 0.42f);
                        float labio = 0.22f * profundidad * Mathf.Exp(-u * u);                                  // tierra empujada hacia afuera
                        h[iz, ix] = Mathf.Clamp01(h[iz, ix] + (labio - hundido) / size.y);
                    }
                td.SetHeights(x0, z0, h);

                // ----- suelo: tierra removida, más fuerte en el hoyo -----
                int ar = td.alphamapResolution;
                float celdaA = size.x / ar;
                int ax = Mathf.RoundToInt((mundo.x - pos.x) / size.x * ar), az = Mathf.RoundToInt((mundo.z - pos.z) / size.z * ar);
                float alcanceA = r * 2.3f;
                int na = Mathf.CeilToInt(alcanceA / celdaA);
                int a0 = Mathf.Max(0, ax - na), b0 = Mathf.Max(0, az - na), a1 = Mathf.Min(ar - 1, ax + na), b1 = Mathf.Min(ar - 1, az + na);
                int aw = a1 - a0 + 1, ah = b1 - b0 + 1;
                if (aw > 1 && ah > 1)
                {
                    var al = td.GetAlphamaps(a0, b0, aw, ah);
                    suelos.Add(new RespaldoSuelo { td = td, x = a0, y = b0, a = (float[,,])al.Clone() });
                    int capas = al.GetLength(2);
                    if (capas > CAPA_TIERRA)
                        for (int iz = 0; iz < ah; iz++)
                            for (int ix = 0; ix < aw; ix++)
                            {
                                float px = pos.x + (a0 + ix + 0.5f) / ar * size.x, pz = pos.z + (b0 + iz + 0.5f) / ar * size.z;
                                float d = Mathf.Sqrt((px - mundo.x) * (px - mundo.x) + (pz - mundo.z) * (pz - mundo.z));
                                float f = 1f - Mathf.SmoothStep(0.55f * r, 2.2f * r, d);
                                if (f <= 0f) continue;
                                for (int k = 0; k < capas; k++) al[iz, ix, k] *= 1f - f;
                                al[iz, ix, CAPA_TIERRA] += f;
                            }
                    td.SetAlphamaps(a0, b0, al);
                }
                t.Flush();
                return;
            }
        }
    }
}
