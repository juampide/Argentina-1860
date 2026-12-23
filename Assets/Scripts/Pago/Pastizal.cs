using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Pastizal: reparte pasto, paja, tréboles, flores y algún arbusto por el suelo, alrededor del jugador, y los dibuja por instancing con viento.
    ///  · Sigue la pintura del terreno: más pasto donde el suelo es "Pasto verde" o "Pasto seco"; nada en la tierra de los caminos, el agua ni las pendientes.
    ///  · Hace manchas: zonas densas y zonas ralas (ruido de gran escala), para que no se vea parejo.
    ///  · No toca la escena ni el terreno: todo se genera al jugar, por zonas de 20 m, solo cerca del jugador.
    /// Para desactivarlo: Activo = false.
    /// </summary>
    public class Pastizal : MonoBehaviour
    {
        public static bool Activo = true;
        const float CELDA = 20f;
        const float RADIO_GEN = 100f;      // se generan zonas hasta esta distancia del jugador
        const float RADIO_BORRA = 150f;    // y se descartan las que quedan más lejos
        const int POR_CUADRO = 2;          // zonas nuevas por cuadro (para no trabar el juego)

        class Zona
        {
            public Bounds caja;
            public Matrix4x4[][] porGrupo;    // por grupo de dibujo, matrices ya mezcladas al azar (para dibujar una parte si está lejos)
            public Vector3 centro;
        }

        struct Grupo { public Mesh malla; public int sub; public Material mat; }

        Terrain terreno;
        TerrainData td;
        BosqueDatos datos;
        Grupo[] grupos;
        int[][] gruposDeTipo;                // por tipo de planta: sus grupos de dibujo y matrices de parte
        Matrix4x4[][] matricesParte;
        int capaVerde = -1, capaSeco = -1, capaTierra = -1, capaAgua = -1;
        readonly Dictionary<long, Zona> zonas = new Dictionary<long, Zona>();
        readonly List<Zona> visibles = new List<Zona>();
        readonly Matrix4x4[] buffer = new Matrix4x4[1023];
        Bounds mundo;
        Transform jugador;
        Vector3 foco;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Iniciar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Armar();
        }

        static void AlCargar(Scene e, LoadSceneMode m) => Armar();

        static void Armar()
        {
            if (!Activo || FindFirstObjectByType<Pastizal>() != null) return;
            var t = Terrain.activeTerrain;
            if (t == null || t.terrainData == null) return;
            var datos = ReferenciasMundo.Bosque;
            if (datos == null || datos.pastos == null || datos.pastos.Length == 0) return;
            var go = new GameObject("Pastizal (se arma solo)");
            var p = go.AddComponent<Pastizal>();
            bool ok = false;
            try { ok = p.Preparar(t, datos); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "pastizal_error.txt"), e.ToString()); } catch { }
            }
            if (!ok) Destroy(go);
        }

        static float H(int i) { float f = Mathf.Sin(i * 12.9898f) * 43758.5453f; float r = f - Mathf.Floor(f); return r >= 0f && r < 1f ? r : 0.5f; }
        static int Hash(int a, int b, int c) => a * 73856093 ^ b * 19349663 ^ c * 83492791;

        bool Preparar(Terrain t, BosqueDatos d)
        {
            terreno = t; td = t.terrainData; datos = d;
            mundo = new Bounds(t.transform.position + td.size * 0.5f, td.size + new Vector3(200, 400, 200));
            var capas = td.terrainLayers;
            for (int i = 0; i < capas.Length; i++)
            {
                string n = capas[i] != null ? capas[i].name.ToLowerInvariant() : "";
                if (n.Contains("verde")) capaVerde = i; else if (n.Contains("seco")) capaSeco = i; else if (n.Contains("tierra")) capaTierra = i; else if (n.Contains("agua")) capaAgua = i;
            }
            if (capaVerde < 0 && capaSeco < 0) { Debug.LogWarning("[Pastizal] No encontré las capas de pasto del terreno."); return false; }

            var lista = new List<Grupo>();
            gruposDeTipo = new int[d.pastos.Length][];
            matricesParte = new Matrix4x4[d.pastos.Length][];
            for (int k = 0; k < d.pastos.Length; k++)
            {
                var gs = new List<int>(); var ms = new List<Matrix4x4>();
                foreach (var p in d.pastos[k].partes)
                {
                    if (p.malla == null || p.materiales == null) continue;
                    for (int s = 0; s < p.malla.subMeshCount && s < p.materiales.Length; s++)
                    {
                        if (p.materiales[s] == null) continue;
                        p.materiales[s].enableInstancing = true;
                        lista.Add(new Grupo { malla = p.malla, sub = s, mat = p.materiales[s] });
                        gs.Add(lista.Count - 1); ms.Add(p.matriz);
                    }
                }
                gruposDeTipo[k] = gs.ToArray(); matricesParte[k] = ms.ToArray();
            }
            grupos = lista.ToArray();
            RenderPipelineManager.beginCameraRendering += AntesDeCamara;
            Debug.Log($"[Pastizal] Listo: {d.pastos.Length} tipos de plantas, {grupos.Length} grupos de dibujo.");
            return true;
        }

        void OnDestroy() { RenderPipelineManager.beginCameraRendering -= AntesDeCamara; }

        Vector3 Foco()
        {
            if (jugador == null) { var j = FindFirstObjectByType<ControlJugador>(); if (j != null) jugador = j.transform; }
            if (jugador != null) return jugador.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 25f : foco;
        }

        // construcciones (casas, cercos, etc.): alrededor de ellas no hay pasto, los poblados quedan limpios
        readonly List<Vector2> obras = new List<Vector2>();
        float proximaBusqueda;
        const float LIBRE = 7f, FIN_LIBRE = 20f;

        void BuscarObras()
        {
            var nuevas = new List<Vector2>();
            foreach (var o in FindObjectsByType<ProceduralBase>(FindObjectsInactive.Exclude))
            {
                if (o is Sembrado) continue;
                var p = o.transform.position; nuevas.Add(new Vector2(p.x, p.z));
            }
            if (nuevas.Count != obras.Count) { obras.Clear(); obras.AddRange(nuevas); zonas.Clear(); }
        }

        void Update()
        {
            if (Time.unscaledTime >= proximaBusqueda) { BuscarObras(); proximaBusqueda = Time.unscaledTime + (obras.Count == 0 ? 5f : 20f); }
            foco = Foco();
            int cx0 = Mathf.FloorToInt((foco.x - RADIO_GEN) / CELDA), cx1 = Mathf.FloorToInt((foco.x + RADIO_GEN) / CELDA);
            int cz0 = Mathf.FloorToInt((foco.z - RADIO_GEN) / CELDA), cz1 = Mathf.FloorToInt((foco.z + RADIO_GEN) / CELDA);
            int nuevas = 0;
            for (int pasada = 0; pasada < 2 && nuevas < POR_CUADRO; pasada++)
            {
                // primero las más cercanas: se recorre de adentro hacia afuera en dos radios
                float limite = pasada == 0 ? 45f : RADIO_GEN;
                for (int cx = cx0; cx <= cx1 && nuevas < POR_CUADRO; cx++)
                    for (int cz = cz0; cz <= cz1 && nuevas < POR_CUADRO; cz++)
                    {
                        long k = ((long)cx << 32) ^ (uint)cz;
                        if (zonas.ContainsKey(k)) continue;
                        var c = new Vector3((cx + 0.5f) * CELDA, 0, (cz + 0.5f) * CELDA);
                        var dd = c - foco; dd.y = 0;
                        if (dd.magnitude > limite) continue;
                        zonas[k] = Generar(cx, cz);
                        nuevas++;
                    }
            }
            // descartar las lejanas (una por cuadro)
            if (Time.frameCount % 30 == 0)
            {
                long borrar = 0; bool hay = false;
                foreach (var kv in zonas)
                {
                    var dd = kv.Value.centro - foco; dd.y = 0;
                    if (dd.magnitude > RADIO_BORRA) { borrar = kv.Key; hay = true; break; }
                }
                if (hay) zonas.Remove(borrar);
            }
        }

        /// Genera el pasto de una zona de 20 × 20 m.
        Zona Generar(int cx, int cz)
        {
            float x0 = cx * CELDA, z0 = cz * CELDA;
            var origen = terreno.transform.position; var size = td.size;
            var zona = new Zona { porGrupo = new Matrix4x4[grupos.Length][], centro = new Vector3(x0 + CELDA * 0.5f, origen.y, z0 + CELDA * 0.5f) };
            zona.caja = new Bounds(zona.centro, new Vector3(CELDA, 1f, CELDA));

            float u0 = (x0 - origen.x) / size.x, v0 = (z0 - origen.z) / size.z, du = CELDA / size.x, dv = CELDA / size.z;
            if (u0 + du < 0 || v0 + dv < 0 || u0 > 1 || v0 > 1) return zona;

            // pintura del suelo de la zona
            int aw = td.alphamapWidth, ah = td.alphamapHeight;
            int ax = Mathf.Clamp(Mathf.FloorToInt(u0 * aw), 0, aw - 1), az = Mathf.Clamp(Mathf.FloorToInt(v0 * ah), 0, ah - 1);
            int nw = Mathf.Clamp(Mathf.CeilToInt(du * aw) + 1, 1, aw - ax), nh = Mathf.Clamp(Mathf.CeilToInt(dv * ah) + 1, 1, ah - az);
            var alfa = td.GetAlphamaps(ax, az, nw, nh);
            int capasN = alfa.GetLength(2);

            // cosas sólidas en la zona (casas, cercos, troncos): no se planta adentro
            var cajas = new List<Bounds>();
            foreach (var c in Physics.OverlapBox(new Vector3(zona.centro.x, origen.y + 40f, zona.centro.z), new Vector3(CELDA * 0.5f + 1f, 200f, CELDA * 0.5f + 1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c is TerrainCollider) continue;
                var b = c.bounds; b.Expand(0.6f);
                if (b.size.y < 0.15f) continue;
                cajas.Add(b);
            }

            var cercanas = new List<Vector2>();
            var cz0v = new Vector2(zona.centro.x, zona.centro.z);
            foreach (var o in obras) if ((o - cz0v).sqrMagnitude < (FIN_LIBRE + 20f) * (FIN_LIBRE + 20f)) cercanas.Add(o);

            var listas = new List<Matrix4x4>[grupos.Length];
            float dens = Mathf.Max(0f, datos.densidadPasto);
            for (int k = 0; k < datos.pastos.Length; k++)
            {
                var tipo = datos.pastos[k];
                if (gruposDeTipo[k].Length == 0) continue;
                int n = Mathf.RoundToInt(tipo.densidad * dens * CELDA * CELDA);
                for (int i = 0; i < n; i++)
                {
                    int s = Hash(cx, cz, k * 100003 + i);
                    float x = x0 + H(s * 3 + 1) * CELDA, z = z0 + H(s * 5 + 2) * CELDA;
                    float u = (x - origen.x) / size.x, v = (z - origen.z) / size.z;
                    if (u < 0 || u > 1 || v < 0 || v > 1) continue;

                    // aptitud del suelo según la pintura
                    int ix = Mathf.Clamp(Mathf.FloorToInt(u * aw) - ax, 0, nw - 1), iz = Mathf.Clamp(Mathf.FloorToInt(v * ah) - az, 0, nh - 1);
                    float wv = capaVerde >= 0 && capaVerde < capasN ? alfa[iz, ix, capaVerde] : 0f;
                    float ws = capaSeco >= 0 && capaSeco < capasN ? alfa[iz, ix, capaSeco] : 0f;
                    float wt = capaTierra >= 0 && capaTierra < capasN ? alfa[iz, ix, capaTierra] : 0f;
                    float wa = capaAgua >= 0 && capaAgua < capasN ? alfa[iz, ix, capaAgua] : 0f;
                    if (wa > 0.15f || wt > 0.55f) continue;
                    float apto = (wv * tipo.verde + ws * tipo.seco) * (1f - wt);

                    // manchas: zonas densas y zonas ralas, de unos 25-60 m, distintas para cada tipo de planta
                    float mancha = Mathf.PerlinNoise(x * 0.03f + k * 37.1f, z * 0.03f - k * 11.7f);
                    float mancha2 = Mathf.PerlinNoise(x * 0.11f - k * 5.3f, z * 0.11f + k * 17.9f);
                    float prob = apto * Mathf.SmoothStep(0.18f, 0.72f, mancha) * (0.55f + 0.45f * mancha2);
                    if (cercanas.Count > 0)
                    {
                        float dmin = float.MaxValue; var pp = new Vector2(x, z);
                        foreach (var o in cercanas) { float q = (o - pp).sqrMagnitude; if (q < dmin) dmin = q; }
                        prob *= Mathf.InverseLerp(LIBRE, FIN_LIBRE, Mathf.Sqrt(dmin));
                    }
                    if (Sembrado.Ocupa(x, -z)) continue;
                    if (H(s * 7 + 3) > prob) continue;

                    if (td.GetSteepness(u, v) > 32f) continue;
                    float y = td.GetInterpolatedHeight(u, v) + origen.y;
                    var pos = new Vector3(x, y, z);
                    bool dentro = false;
                    foreach (var b in cajas) if (b.Contains(pos + Vector3.up * 0.4f)) { dentro = true; break; }
                    if (dentro) continue;

                    float esc = Mathf.Lerp(tipo.escMin, tipo.escMax, H(s * 11 + 4)) * (0.8f + 0.5f * mancha);
                    var rot = Quaternion.Euler((H(s * 13 + 5) - 0.5f) * 10f, H(s * 17 + 6) * 360f, (H(s * 19 + 7) - 0.5f) * 10f);
                    var m = Matrix4x4.TRS(pos, rot, new Vector3(esc, esc * (0.85f + 0.3f * H(s * 23 + 8)), esc));
                    var gs = gruposDeTipo[k]; var pm = matricesParte[k];
                    for (int g = 0; g < gs.Length; g++)
                    {
                        if (listas[gs[g]] == null) listas[gs[g]] = new List<Matrix4x4>();
                        listas[gs[g]].Add(m * pm[g]);
                    }
                    var cb = zona.caja; cb.Encapsulate(pos + Vector3.up * 1.5f); cb.Encapsulate(pos); zona.caja = cb;
                }
            }

            for (int g = 0; g < grupos.Length; g++)
            {
                if (listas[g] == null) continue;
                var arr = listas[g].ToArray();
                // mezclar al azar: así dibujar solo el principio (zonas lejanas) deja una versión rala pareja
                for (int i = arr.Length - 1; i > 0; i--) { int j = (int)(H(Hash(cx, cz, g * 7919 + i)) * (i + 1)); if (j > i) j = i; var tmp = arr[i]; arr[i] = arr[j]; arr[j] = tmp; }
                zona.porGrupo[g] = arr;
            }
            var caja = zona.caja; caja.Expand(new Vector3(1f, 0.5f, 1f)); zona.caja = caja;
            return zona;
        }

        void AntesDeCamara(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection || grupos == null || zonas.Count == 0) return;
            var planos = GeometryUtility.CalculateFrustumPlanes(cam);
            visibles.Clear();
            foreach (var z in zonas.Values)
                if (GeometryUtility.TestPlanesAABB(planos, z.caja)) visibles.Add(z);
            if (visibles.Count == 0) return;

            for (int g = 0; g < grupos.Length; g++)
            {
                var rp = new RenderParams(grupos[g].mat)
                {
                    camera = cam,
                    shadowCastingMode = ShadowCastingMode.Off,    // el pasto no proyecta sombras: ahorra mucho y no se nota
                    receiveShadows = true, motionVectorMode = MotionVectorGenerationMode.Object,
                    worldBounds = mundo,
                    layer = 0,
                };
                int n = 0;
                foreach (var z in visibles)
                {
                    var arr = z.porGrupo[g];
                    if (arr == null) continue;
                    var dd = z.centro - foco; dd.y = 0;
                    float dist = dd.magnitude;
                    float fraccion = dist < 40f ? 1f : dist < 65f ? 0.55f : dist < 90f ? 0.25f : 0.1f;   // más lejos, más ralo
                    int cuantas = Mathf.CeilToInt(arr.Length * fraccion), desde = 0;
                    while (desde < cuantas)
                    {
                        int copia = Mathf.Min(cuantas - desde, buffer.Length - n);
                        System.Array.Copy(arr, desde, buffer, n, copia);
                        n += copia; desde += copia;
                        if (n == buffer.Length) { Graphics.RenderMeshInstanced(rp, grupos[g].malla, grupos[g].sub, buffer, n); n = 0; }
                    }
                }
                if (n > 0) Graphics.RenderMeshInstanced(rp, grupos[g].malla, grupos[g].sub, buffer, n);
            }
        }
    }
}
