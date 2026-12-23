using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Dibuja el bosque con árboles reales (pack Quaternius) que se mecen con el viento, en lugar de los árboles de baja poligonación del terreno.
    ///  · No cambia la escena ni el terreno: al jugar toma la posición, giro y tamaño de cada árbol del terreno y los dibuja por instancing
    ///    (miles a la vez, sin crear un objeto por árbol). Solo apaga el dibujo de los árboles del terreno mientras se juega.
    ///  · Los troncos de siempre siguen con su colisión (la trae el terreno); los árboles de más llevan colisión solo cerca del jugador.
    ///  · Si faltan los datos (Resources/BosqueDatos) o alguna especie no tiene modelo, no hace nada y se ven los árboles de antes.
    /// Para desactivarlo: poner Activo = false.
    /// </summary>
    public class BosqueViento : MonoBehaviour
    {
        public static bool Activo = true;
        /// Árboles de muestra: si una escena los pone, se usan en vez de Resources/BosqueDatos.
        public static BosqueDatos DatosMuestra;
        const float CELDA = 40f;

        class Trozo
        {
            public Bounds caja;
            public Matrix4x4[][] porGrupo;      // por grupo de dibujo: las matrices de los árboles de este trozo
        }

        struct Grupo { public Mesh malla; public int sub; public Material mat; }
        struct Extra { public Vector3 pos; public float radio, alto; }

        Grupo[] grupos;
        readonly List<Trozo> trozos = new List<Trozo>();
        readonly List<Trozo> visibles = new List<Trozo>();
        readonly Matrix4x4[] buffer = new Matrix4x4[1023];
        float distancia;
        Bounds mundo;
        Terrain terreno;

        // árboles de más con colisión cercana
        Extra[] extras = new Extra[0];
        CapsuleCollider[] pool;
        Transform jugador;
        float proximoCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Iniciar()
        {
            Debug.Log("[Bosque] Buscando terreno y datos para armar el bosque...");
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Armar();
        }

        static void AlCargar(Scene e, LoadSceneMode m) => Armar();

        static void Armar()
        {
            if (!Activo || FindFirstObjectByType<BosqueViento>() != null) return;
            var t = Terrain.activeTerrain;
            if (t == null || t.terrainData == null) { Debug.Log("[Bosque] No hay terreno en esta escena: no se arma el bosque."); return; }
            if (t.terrainData.treeInstanceCount == 0) { Debug.Log("[Bosque] El terreno no tiene árboles: no se arma el bosque."); return; }
            var datos = ReferenciasMundo.Bosque;
            if (datos == null || datos.variantes == null || datos.variantes.Length == 0) { Debug.LogWarning("[Bosque] Faltan los datos (Resources/BosqueDatos): corré el menú 'Bosque: preparar los modelos'."); return; }
            var go = new GameObject("Bosque (se arma solo)");
            var b = go.AddComponent<BosqueViento>();
            bool ok = false;
            try { ok = b.Construir(t, datos); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                Debug.LogWarning("[Bosque] Falló al armarse: se dejan los árboles de siempre.");
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "bosque_error.txt"), e.ToString()); } catch { }
            }
            if (!ok) Destroy(go);
        }

        static float H(int i) { float f = Mathf.Sin(i * 12.9898f) * 43758.5453f; float r = f - Mathf.Floor(f); return r >= 0f && r < 1f ? r : 0.5f; }
        static int Idx(int n, float h) => Mathf.Clamp((int)(h * n), 0, Mathf.Max(0, n - 1));

        bool Construir(Terrain t, BosqueDatos datos)
        {
            terreno = t;
            var td = t.terrainData;
            var protos = td.treePrototypes;
            var arboles = td.treeInstances;
            distancia = datos.distancia;
            mundo = new Bounds(t.transform.position + td.size * 0.5f, td.size + new Vector3(200, 200, 200));

            // grupos de dibujo (una malla + submalla + material) y variantes por especie
            var listaGrupos = new List<Grupo>();
            var porEspecie = new Dictionary<string, List<(BosqueVariante v, List<(int g, Matrix4x4 m)> partes)>>();
            foreach (var v in datos.variantes)
            {
                var partes = new List<(int, Matrix4x4)>();
                foreach (var p in v.partes)
                {
                    if (p.malla == null || p.materiales == null) continue;
                    for (int s = 0; s < p.malla.subMeshCount && s < p.materiales.Length; s++)
                    {
                        if (p.materiales[s] == null) continue;
                        p.materiales[s].enableInstancing = true;
                        listaGrupos.Add(new Grupo { malla = p.malla, sub = s, mat = p.materiales[s] });
                        partes.Add((listaGrupos.Count - 1, p.matriz));
                    }
                }
                if (!porEspecie.TryGetValue(v.especie, out var l)) porEspecie[v.especie] = l = new List<(BosqueVariante, List<(int, Matrix4x4)>)>();
                l.Add((v, partes));
            }
            grupos = listaGrupos.ToArray();

            // si alguna especie del terreno no tiene modelo, no se toca nada
            foreach (var pr in protos)
                if (pr.prefab != null && !porEspecie.ContainsKey(pr.prefab.name)) { Debug.LogWarning($"[Bosque] Falta el modelo de '{pr.prefab.name}': se dejan los árboles de siempre."); return false; }

            var celdas = new Dictionary<long, (Bounds caja, List<Matrix4x4>[] datos)>();
            var madres = new List<(Vector3 pos, string esp, float ws, float hs)>();
            var ocupado = new HashSet<long>();
            long Celda(Vector3 q, float tam) => ((long)Mathf.FloorToInt(q.x / tam) << 32) ^ (uint)Mathf.FloorToInt(q.z / tam);

            void Poner(string esp, Vector3 pos, float ws, float hs, int semilla)
            {
                var ops = porEspecie[esp];
                var op = ops[Idx(ops.Count, H(semilla * 7 + 3))];
                float inc = 2.5f;
                var rot = Quaternion.Euler((H(semilla * 5 + 1) - 0.5f) * inc, H(semilla * 11 + 2) * 360f, (H(semilla * 3 + 9) - 0.5f) * inc);
                float v = 0.92f + 0.2f * H(semilla * 13 + 4);
                var arbol = Matrix4x4.TRS(pos, rot, new Vector3(ws * v, hs * (0.95f + 0.12f * H(semilla * 17 + 6)), ws * v));
                long k = Celda(pos, CELDA);
                if (!celdas.TryGetValue(k, out var c))
                {
                    c = (new Bounds(pos, Vector3.zero), new List<Matrix4x4>[grupos.Length]);
                    celdas[k] = c;
                }
                c.caja.Encapsulate(pos);
                c.caja.Encapsulate(pos + Vector3.up * 16f);
                celdas[k] = (c.caja, c.datos);
                foreach (var (gi, pm) in op.partes)
                {
                    if (c.datos[gi] == null) c.datos[gi] = new List<Matrix4x4>();
                    c.datos[gi].Add(arbol * pm);
                }
            }

            for (int i = 0; i < arboles.Length; i++)
            {
                var ti = arboles[i];
                var pr = protos[ti.prototypeIndex].prefab;
                if (pr == null) continue;
                var pos = t.transform.position + Vector3.Scale(ti.position, td.size);
                Poner(pr.name, pos, ti.widthScale, ti.heightScale, i);
                if (pr.name != "cortadera") { madres.Add((pos, pr.name, ti.widthScale, ti.heightScale)); ocupado.Add(Celda(pos, 2.5f)); }
            }

            // árboles de más, junto a los que ya hay
            var especies = new List<string>(porEspecie.Keys); especies.Remove("cortadera");
            int quiero = Mathf.Min(datos.maxExtra, Mathf.RoundToInt(madres.Count * datos.extra));
            var lista = new List<Extra>();
            Physics.SyncTransforms();
            for (int j = 0; j < quiero * 8 && lista.Count < quiero && madres.Count > 0 && especies.Count > 0; j++)
            {
                var m = madres[Idx(madres.Count, H(j * 19 + 5))];
                float ang = H(j * 23 + 7) * 6.2832f, dist = 3.5f + 6f * H(j * 29 + 11);
                var p = m.pos + new Vector3(Mathf.Cos(ang) * dist, 0, Mathf.Sin(ang) * dist);
                var rel = p - t.transform.position;
                if (rel.x < 5 || rel.z < 5 || rel.x > td.size.x - 5 || rel.z > td.size.z - 5) continue;
                p.y = t.SampleHeight(p) + t.transform.position.y;
                if (Mathf.Abs(p.y - m.pos.y) > 1.2f) continue;
                if (td.GetSteepness(rel.x / td.size.x, rel.z / td.size.z) > 18f) continue;
                if (ocupado.Contains(Celda(p, 2.5f))) continue;
                if (Physics.CheckSphere(p + Vector3.up * 1.6f, 1.3f)) continue;
                string esp = H(j * 31 + 13) < 0.75f && porEspecie.ContainsKey(m.esp) ? m.esp : especies[Idx(especies.Count, H(j * 37 + 17))];
                float ws = m.ws * (0.75f + 0.3f * H(j * 43 + 23)), hs = m.hs * (0.75f + 0.3f * H(j * 47 + 29));
                Poner(esp, p, ws, hs, 100000 + j);
                ocupado.Add(Celda(p, 2.5f));
                var vr = porEspecie[esp][0].v;
                lista.Add(new Extra { pos = p, radio = vr.radio * ws, alto = vr.altoTronco * hs });
            }
            extras = lista.ToArray();

            foreach (var kv in celdas)
            {
                var c = kv.Value;
                var caja = c.caja; caja.Expand(new Vector3(24, 4, 24));   // copas anchas y sombras que entran desde afuera
                var tr = new Trozo { caja = caja, porGrupo = new Matrix4x4[grupos.Length][] };
                for (int g = 0; g < grupos.Length; g++) if (c.datos[g] != null) tr.porGrupo[g] = c.datos[g].ToArray();
                trozos.Add(tr);
            }

            // pool de cápsulas para los troncos de los árboles de más
            var raizCol = new GameObject("Troncos de los árboles de más").transform;
            raizCol.SetParent(transform, false);
            pool = new CapsuleCollider[48];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("tronco");
                go.transform.SetParent(raizCol, false);
                pool[i] = go.AddComponent<CapsuleCollider>();
                pool[i].enabled = false;
            }

            t.drawTreesAndFoliage = false;       // solo mientras se juega: el terreno no se modifica en disco
            RenderPipelineManager.beginCameraRendering += AntesDeCamara;
            Debug.Log($"[Bosque] {arboles.Length} árboles del terreno + {extras.Length} de más, en {trozos.Count} zonas, {grupos.Length} grupos de dibujo.");
            return true;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= AntesDeCamara;
            if (terreno != null) terreno.drawTreesAndFoliage = true;
        }

        void AntesDeCamara(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection || grupos == null) return;
            var planos = GeometryUtility.CalculateFrustumPlanes(cam);
            var pos = cam.transform.position;
            float d2 = distancia * distancia;
            visibles.Clear();
            foreach (var t in trozos)
                if (t.caja.SqrDistance(pos) < d2 && GeometryUtility.TestPlanesAABB(planos, t.caja)) visibles.Add(t);
            if (visibles.Count == 0) return;

            for (int g = 0; g < grupos.Length; g++)
            {
                var rp = new RenderParams(grupos[g].mat)
                {
                    camera = cam,
                    shadowCastingMode = ShadowCastingMode.TwoSided,
                    receiveShadows = true, motionVectorMode = MotionVectorGenerationMode.Object,
                    worldBounds = mundo,
                    layer = 0,
                };
                int n = 0;
                foreach (var t in visibles)
                {
                    var arr = t.porGrupo[g];
                    if (arr == null) continue;
                    int desde = 0;
                    while (desde < arr.Length)
                    {
                        int copia = Mathf.Min(arr.Length - desde, buffer.Length - n);
                        System.Array.Copy(arr, desde, buffer, n, copia);
                        n += copia; desde += copia;
                        if (n == buffer.Length) { Graphics.RenderMeshInstanced(rp, grupos[g].malla, grupos[g].sub, buffer, n); n = 0; }
                    }
                }
                if (n > 0) Graphics.RenderMeshInstanced(rp, grupos[g].malla, grupos[g].sub, buffer, n);
            }
        }

        void Update()
        {
            if (extras.Length == 0 || Time.time < proximoCheck) return;
            proximoCheck = Time.time + 0.25f;
            if (jugador == null) { var j = FindFirstObjectByType<ControlJugador>(); if (j != null) jugador = j.transform; else return; }
            var c = jugador.position;
            int usados = 0;
            for (int i = 0; i < extras.Length && usados < pool.Length; i++)
            {
                var e = extras[i];
                var d = e.pos - c; d.y = 0;
                if (d.sqrMagnitude > 30f * 30f) continue;
                var col = pool[usados++];
                col.transform.position = e.pos;
                col.center = new Vector3(0, e.alto / 2, 0); col.radius = e.radio; col.height = e.alto; col.direction = 1;
                col.enabled = true;
            }
            for (int i = usados; i < pool.Length; i++) pool[i].enabled = false;
        }
    }
}
