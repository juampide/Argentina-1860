using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Le da variación al suelo del pago SIN regenerarlo: manchas grandes de pasto verde y pasto seco (se acaban las "costuras" de la textura repetida),
    /// tierra gastada junto a los caminos, patios pisados y senderos entre casas, y pequeños desniveles en el campo abierto.
    /// - Primero guarda una copia del terreno en Assets/Mundo/Pago/Respaldo/TerrenoPago_original.asset (solo la primera vez).
    /// - Siempre parte de esa copia: correrlo de nuevo NO suma, reemplaza.
    /// - No toca árboles, agua, sitios con casas, caminos, sembrados ni los bordes.
    /// Para volver atrás: menú "Terreno: volver al original (antes de la variación)".
    /// </summary>
    static class VariacionSuelo
    {
        const string MUNDO = "Assets/Mundo/Pago";
        const string RUTA = MUNDO + "/TerrenoPago.asset";
        const string COPIA = MUNDO + "/Respaldo/TerrenoPago_original.asset";

        static float SStep(float a, float b, float x) => MapaPago.SStep(a, b, x);
        static float N(double x, double z) => (MapaPago.Ruido(x, z) - 0.5f) * 2f;

        static TerrainData Respaldo()
        {
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(RUTA);
            if (td == null) { Debug.LogWarning("[Suelo] No encontré " + RUTA); return null; }
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(COPIA) == null)
            {
                if (!AssetDatabase.IsValidFolder(MUNDO + "/Respaldo")) AssetDatabase.CreateFolder(MUNDO, "Respaldo");
                AssetDatabase.SaveAssets();
                if (!AssetDatabase.CopyAsset(RUTA, COPIA)) { Debug.LogError("[Suelo] No pude hacer la copia de respaldo; no toco nada."); return null; }
                Debug.Log("[Suelo] Copia del terreno guardada en " + COPIA);
            }
            return td;
        }

        [MenuItem("Argentina 1860/Terreno: variación del suelo (hace copia primero)")]
        static void Aplicar()
        {
            var td = Respaldo(); if (td == null) return;
            var orig = AssetDatabase.LoadAssetAtPath<TerrainData>(COPIA);
            var capas = td.terrainLayers;
            int cV = -1, cS = -1, cT = -1, cA = -1;
            for (int i = 0; i < capas.Length; i++)
            {
                string n = capas[i] != null ? capas[i].name.ToLowerInvariant() : "";
                if (n.Contains("verde")) cV = i; else if (n.Contains("seco")) cS = i; else if (n.Contains("tierra")) cT = i; else if (n.Contains("agua")) cA = i;
            }
            if (cV < 0 || cS < 0 || cT < 0) { Debug.LogWarning("[Suelo] Faltan capas de pasto o tierra."); return; }

            var size = td.size;
            float ox = -MapaPago.ANCHO / 2f, oz = -MapaPago.ALTO / 2f;
            int ar = td.alphamapResolution;
            MapaPago.Altura(0, 0);   // prepara los campos de distancia
            var alfa = orig.GetAlphamaps(0, 0, ar, ar);
            int nc = alfa.GetLength(2);

            // 1. desgaste: patios pisados y senderos entre ellos, estampados en un mapa aparte
            var gasto = new float[ar, ar];
            var patios = new List<Vector2>(MapaPago.Patios);
            void Marca(float x, float z, float radio, float fuerza)
            {
                float px = (x - ox) / size.x * ar, py = (-z - oz) / size.z * ar;
                int r = Mathf.CeilToInt(radio / size.x * ar) + 1;
                for (int i = Mathf.Max(0, (int)py - r); i <= Mathf.Min(ar - 1, (int)py + r); i++)
                    for (int j = Mathf.Max(0, (int)px - r); j <= Mathf.Min(ar - 1, (int)px + r); j++)
                    {
                        float wx = ox + (j + 0.5f) / ar * size.x, wz = -(oz + (i + 0.5f) / ar * size.z);
                        float d = Mathf.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z));
                        if (d > radio) continue;
                        float f = fuerza * (1f - SStep(radio * 0.25f, radio, d));
                        // el borde del desgaste es irregular
                        f *= 0.55f + 0.45f * SStep(0.3f, 0.7f, MapaPago.Ruido(wx * 0.18 + 4, wz * 0.18 - 9));
                        if (f > gasto[i, j]) gasto[i, j] = f;
                    }
            }
            foreach (var p in patios) Marca(p.x, p.y, 15f, 0.85f);
            var hechos = new HashSet<long>();
            for (int a = 0; a < patios.Count; a++)
            {
                // cada patio se une con sus dos vecinos más cercanos (hasta 260 m): senderos que usa la gente y los animales
                var orden = new List<int>();
                for (int b = 0; b < patios.Count; b++) if (b != a && (patios[a] - patios[b]).magnitude is float dd && dd > 10f && dd < 260f) orden.Add(b);
                orden.Sort((u, v) => (patios[a] - patios[u]).sqrMagnitude.CompareTo((patios[a] - patios[v]).sqrMagnitude));
                for (int q = 0; q < Mathf.Min(2, orden.Count); q++)
                {
                    int b = orden[q];
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!hechos.Add(k)) continue;
                    var pa = patios[a]; var pb = patios[b];
                    float largo = (pb - pa).magnitude; var dir = (pb - pa) / largo; var perp = new Vector2(-dir.y, dir.x);
                    int pasos = Mathf.CeilToInt(largo / 1.5f);
                    for (int s = 0; s <= pasos; s++)
                    {
                        float u = (float)s / pasos;
                        var c = Vector2.Lerp(pa, pb, u);
                        float ondula = 7f * Mathf.Sin(u * Mathf.PI) * N(c.x * 0.012 + a, c.y * 0.012 + b);   // el sendero serpentea
                        c += perp * ondula;
                        if (MapaPago.EnAgua(c.x, c.y)) continue;
                        // sendero cortado en tramos: se nota donde se pisa más
                        float uso = SStep(0.15f, 0.55f, MapaPago.Ruido(c.x * 0.05 + 2, c.y * 0.05 + 5));
                        if (uso <= 0.01f) continue;
                        Marca(c.x, c.y, 0.9f, 0.7f * uso);
                    }
                }
            }

            // 2. suelo: manchas de tono y desgaste junto a los caminos
            Parallel.For(0, ar, i =>
            {
                float zU = -(oz + (i + 0.5f) / ar * size.z);
                for (int j = 0; j < ar; j++)
                {
                    float xU = ox + (j + 0.5f) / ar * size.x;
                    float v = alfa[i, j, cV], s = alfa[i, j, cS], t = alfa[i, j, cT];
                    float ag = cA >= 0 && cA < nc ? alfa[i, j, cA] : 0f;
                    if (ag > 0.2f) continue;
                    float pasto = v + s;
                    if (pasto > 0.4f)
                    {
                        // manchas grandes de pasto seco y de pasto verde, con borde desparejo
                        float g = MapaPago.Ruido(xU * 0.0055 + 31, zU * 0.0055 - 17);
                        float m = MapaPago.Ruido(xU * 0.021 - 8, zU * 0.021 + 44);
                        float haciaSeco = SStep(0.52f, 0.74f, g) * (0.6f + 0.4f * m) * 0.75f;
                        float g2 = MapaPago.Ruido(xU * 0.007 - 63, zU * 0.007 + 12);
                        float haciaVerde = SStep(0.55f, 0.76f, g2) * (0.6f + 0.4f * (1f - m)) * 0.7f;
                        float mv = v * haciaSeco; v -= mv; s += mv;
                        float ms = s * haciaVerde; s -= ms; v += ms;
                        // mota fina: rompe el patrón repetido de cerca
                        float fino = MapaPago.Ruido(xU * 0.13 + 5, zU * 0.13 - 3);
                        float mf = (fino - 0.5f) * 0.5f;
                        if (mf > 0) { float x = v * mf; v -= x; s += x; } else { float x = s * -mf; s -= x; v += x; }
                    }
                    // tierra gastada a los lados de los caminos y en los patios
                    float dc = MapaPago.DistCamino(xU, zU);
                    float borde = (1f - SStep(2.5f, 9f, dc)) * SStep(0.4f, 0.72f, MapaPago.Ruido(xU * 0.1 + 12, zU * 0.1 + 20)) * 0.6f;
                    float desgaste = Mathf.Max(borde, gasto[i, j]);
                    if (desgaste > 0.01f)
                    {
                        float f = Mathf.Clamp01(desgaste) * (1f - ag);
                        v *= 1f - f; s *= 1f - f; t = t * (1f - f) + f;
                    }
                    float sum = Mathf.Max(1e-5f, v + s + t + ag);
                    // las capas que no son estas cuatro (si las hubiera) quedan como estaban
                    alfa[i, j, cV] = v / sum; alfa[i, j, cS] = s / sum; alfa[i, j, cT] = t / sum;
                    if (cA >= 0 && cA < nc) alfa[i, j, cA] = ag / sum;
                }
            });
            td.SetAlphamaps(0, 0, alfa);

            // 3. desniveles chicos, solo en campo abierto (mismas protecciones que las lomadas)
            int res = td.heightmapResolution;
            var h = orig.GetHeights(0, 0, res, res);
            var obras = new List<Vector2>();
            foreach (var o in Object.FindObjectsByType<ProceduralBase>(FindObjectsSortMode.None))
                if (!(o is Sembrado)) { var p = o.transform.position; obras.Add(new Vector2(p.x, -p.z)); }
            int tocados = 0;
            for (int i = 0; i < res; i++)
                for (int j = 0; j < res; j++)
                {
                    float x = ox + (float)j / (res - 1) * size.x, z = -(oz + (float)i / (res - 1) * size.z);
                    var p = new Vector2(x, z);
                    float w = 1f;
                    foreach (var st in MapaPago.SITIOS) w = Mathf.Min(w, SStep(st.r * 1.3f, st.r * 2.6f, Vector2.Distance(p, st.p)));
                    if (w <= 0f) continue;
                    w = Mathf.Min(w, SStep(8, 29, MapaPago.DistCamino(x, z)));
                    w = Mathf.Min(w, SStep(10, 35, MapaPago.DistArroyo(x, z)));
                    w = Mathf.Min(w, SStep(10, 45, MapaPago.DistLaguna(x, z)));
                    if (w <= 0f || BordesPago.EnFranja(x, z) || Sembrado.Ocupa(x, z)) continue;
                    foreach (var o in obras) if ((o - p).sqrMagnitude < 28f * 28f) { w = Mathf.Min(w, SStep(14f, 28f, (o - p).magnitude)); }
                    if (w <= 0f) continue;
                    // ondulaciones de 15 a 40 m, de hasta ~15 cm: se notan con la luz rasante, no cambian nada del juego
                    float d = 0.11f * N(x * 0.028 + 91, z * 0.028 - 33) + 0.05f * N(x * 0.07 - 7, z * 0.07 + 61);
                    h[i, j] = Mathf.Clamp01(h[i, j] + d * w / size.y);
                    tocados++;
                }
            td.SetHeights(0, 0, h);

            EditorUtility.SetDirty(td);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Suelo] Variación aplicada: {patios.Count} patios, {tocados} puntos con desnivel nuevo. Copia original en {COPIA}");
        }

        [MenuItem("Argentina 1860/Terreno: volver al original (antes de la variación)")]
        static void Volver()
        {
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(RUTA);
            var orig = AssetDatabase.LoadAssetAtPath<TerrainData>(COPIA);
            if (td == null || orig == null) { Debug.LogWarning("[Suelo] No hay copia original guardada."); return; }
            int ar = td.alphamapResolution, res = td.heightmapResolution;
            td.SetAlphamaps(0, 0, orig.GetAlphamaps(0, 0, ar, ar));
            td.SetHeights(0, 0, orig.GetHeights(0, 0, res, res));
            EditorUtility.SetDirty(td);
            AssetDatabase.SaveAssets();
            Debug.Log("[Suelo] Terreno vuelto al original.");
        }
    }
}
