using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Interacción con el piso: lo que pasa cuando alguien camina.
    ///  · Polvo: cada paso levanta una nubecita del color del suelo (mucha en la tierra, algo en el pasto seco, poca en el verde).
    ///  · Agua: en el arroyo y los bajos con agua, el paso salpica gotas.
    ///  · Barro: con el suelo mojado (lluvia) no hay polvo: el paso salpica barro oscuro.
    ///  · Huellas: en la tierra blanda y en el barro queda la marca del pie, que se borra de a poco.
    ///  · Pasto: el pasto se dobla y se aplasta donde alguien pisa (le pasa la posición al shader ArbolViento).
    /// Solo cerca de la cámara. Se arma solo al jugar (no toca la escena). Para apagarlo: PolvoPasos.Activo = false.
    /// </summary>
    public class PolvoPasos : MonoBehaviour
    {
        public static bool Activo = true;
        const float DISTANCIA_MAX = 55f;
        const int MAX_HUELLAS = 140;
        static readonly int idPisa = Shader.PropertyToID("_Pisa");

        class Estado { public Vector3 ultima; public float recorrido; public bool izquierdo; }
        class Marca { public Transform tr; public MeshRenderer r; public float nace, vida; public Color color; public bool viva; }
        struct Suelo { public float polvo, tierra, agua, mojado; public Color color; }

        readonly Dictionary<Transform, Estado> seguidos = new Dictionary<Transform, Estado>();
        readonly List<Transform> sacar = new List<Transform>();
        readonly Vector4[] pisa = new Vector4[6];
        readonly List<KeyValuePair<float, Vector3>> cercanos = new List<KeyValuePair<float, Vector3>>();
        ParticleSystem polvo, salpica, barro;
        Terrain terreno; TerrainData td;
        int cVerde = -1, cSeco = -1, cTierra = -1, cAgua = -1;
        float proximaBusqueda, proximoDesvanecer;
        bool avisado;
        Marca[] marcas; int siguiente;
        MaterialPropertyBlock bloque;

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
            if (!Activo || FindFirstObjectByType<PolvoPasos>() != null) return;
            new GameObject("Polvo de pasos (se arma solo)").AddComponent<PolvoPasos>();
        }

        void Awake()
        {
            polvo = Particulas.Crear("polvo de pasos", transform, Vector3.zero, 600, 1.4f, new Vector2(0.3f, 0.5f), new Color(0.66f, 0.55f, 0.42f, 1f));
            Particulas.Desvanecer(polvo, 0.08f, 0.3f, 0.9f);
            var tam = polvo.sizeOverLifetime; tam.enabled = true;
            tam.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.45f), new Keyframe(1, 1.9f)));
            var rot = polvo.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

            // gotas de agua: chicas, caen por gravedad
            salpica = Particulas.Crear("salpicadura", transform, Vector3.zero, 400, 0.7f, new Vector2(0.04f, 0.08f), new Color(0.85f, 0.93f, 1f, 0.9f));
            var gs = salpica.main; gs.gravityModifier = 1.2f;
            Particulas.Desvanecer(salpica, 0.02f, 0.5f, 0.9f);

            // barro: grumos oscuros, algo más pesados
            barro = Particulas.Crear("barro", transform, Vector3.zero, 300, 0.6f, new Vector2(0.05f, 0.1f), new Color(0.22f, 0.16f, 0.1f, 1f));
            var gb = barro.main; gb.gravityModifier = 1.6f;
            Particulas.Desvanecer(barro, 0.02f, 0.6f, 1f);

            // huellas: un pool de marcas planas sobre el suelo
            bloque = new MaterialPropertyBlock();
            var malla = new Mesh { name = "Huella" };
            malla.vertices = new[] { new Vector3(-0.09f, 0, -0.16f), new Vector3(0.09f, 0, -0.16f), new Vector3(0.09f, 0, 0.16f), new Vector3(-0.09f, 0, 0.16f) };
            malla.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            malla.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            malla.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            malla.RecalculateBounds();
            marcas = new Marca[MAX_HUELLAS];
            var mat = Particulas.Material(false);
            for (int i = 0; i < marcas.Length; i++)
            {
                var go = new GameObject("huella"); go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = malla;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                go.SetActive(false);
                marcas[i] = new Marca { tr = go.transform, r = r };
            }
        }

        void OnDisable() { for (int i = 0; i < pisa.Length; i++) pisa[i] = Vector4.zero; Shader.SetGlobalVectorArray(idPisa, pisa); }

        void BuscarTerreno()
        {
            terreno = Terrain.activeTerrain;
            if (terreno == null || terreno.terrainData == null) return;
            td = terreno.terrainData;
            var capas = td.terrainLayers;
            for (int i = 0; i < capas.Length; i++)
            {
                string n = capas[i] != null ? capas[i].name.ToLowerInvariant() : "";
                if (n.Contains("verde")) cVerde = i; else if (n.Contains("seco")) cSeco = i; else if (n.Contains("tierra")) cTierra = i; else if (n.Contains("agua")) cAgua = i;
            }
        }

        void Refrescar()
        {
            foreach (var j in FindObjectsByType<ControlJugador>(FindObjectsSortMode.None)) if (!seguidos.ContainsKey(j.transform)) seguidos[j.transform] = new Estado { ultima = j.transform.position };
            foreach (var n in FindObjectsByType<NPC>(FindObjectsSortMode.None)) if (!seguidos.ContainsKey(n.transform)) seguidos[n.transform] = new Estado { ultima = n.transform.position };
        }

        void Update()
        {
            if (!Activo) return;
            if (Time.unscaledTime >= proximaBusqueda) { Refrescar(); if (td == null) BuscarTerreno(); proximaBusqueda = Time.unscaledTime + 3f; }
            var cam = Camera.main != null ? Camera.main : Camera.current; if (cam == null && Camera.allCamerasCount > 0) cam = Camera.allCameras[0]; if (cam == null) return;
            var cpos = cam.transform.position;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            sacar.Clear(); cercanos.Clear();
            foreach (var kv in seguidos)
            {
                var t = kv.Key; var e = kv.Value;
                if (t == null || !t.gameObject.activeInHierarchy) { sacar.Add(t); continue; }
                var p = t.position;
                var d = p - e.ultima; d.y = 0;
                float paso = d.magnitude;
                e.ultima = p;
                float dc = (p - cpos).sqrMagnitude;
                if (dc < 30f * 30f) cercanos.Add(new KeyValuePair<float, Vector3>(dc, p));
                if (paso > 2.5f) { e.recorrido = 0; continue; }   // se teletransportó o cambió de lugar
                float vel = paso / dt;
                if (vel < 0.6f) { e.recorrido = 0; continue; }
                if (dc > DISTANCIA_MAX * DISTANCIA_MAX) continue;
                bool corre = vel > 3.3f;
                e.recorrido += paso;
                float largoPaso = corre ? 1.15f : 0.72f;
                if (e.recorrido < largoPaso) continue;
                e.recorrido -= largoPaso;
                e.izquierdo = !e.izquierdo;
                Pisada(p, d / Mathf.Max(paso, 1e-4f), corre, e.izquierdo);
            }
            foreach (var t in sacar) seguidos.Remove(t);

            // el pasto se dobla alrededor de los 6 más cercanos a la cámara
            cercanos.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < pisa.Length; i++)
                pisa[i] = i < cercanos.Count ? new Vector4(cercanos[i].Value.x, cercanos[i].Value.y, cercanos[i].Value.z, 0.9f) : Vector4.zero;
            Shader.SetGlobalVectorArray(idPisa, pisa);

            if (Time.time >= proximoDesvanecer) { proximoDesvanecer = Time.time + 0.25f; DesvanecerHuellas(); }
        }

        void DesvanecerHuellas()
        {
            foreach (var m in marcas)
            {
                if (!m.viva) continue;
                float u = (Time.time - m.nace) / m.vida;
                if (u >= 1f) { m.viva = false; m.tr.gameObject.SetActive(false); continue; }
                var c = m.color; c.a *= 1f - u * u;
                bloque.SetColor("_BaseColor", c);
                m.r.SetPropertyBlock(bloque);
            }
        }

        void PonerHuella(Vector3 punto, Vector3 normal, Vector3 dir, Color color, float vida)
        {
            var m = marcas[siguiente]; siguiente = (siguiente + 1) % marcas.Length;
            m.tr.position = punto + normal * 0.03f;
            m.tr.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, normal).sqrMagnitude > 1e-4f ? Vector3.ProjectOnPlane(dir, normal) : Vector3.forward, normal);
            m.nace = Time.time; m.vida = vida; m.color = color; m.viva = true;
            m.tr.gameObject.SetActive(true);
            bloque.SetColor("_BaseColor", color); m.r.SetPropertyBlock(bloque);
        }

        Suelo LeerSuelo(Vector3 p)
        {
            var s = new Suelo { color = new Color(0.66f, 0.55f, 0.42f), polvo = 0.5f };
            if (td != null)
            {
                var o = terreno.transform.position; var sz = td.size;
                float u = (p.x - o.x) / sz.x, v = (p.z - o.z) / sz.z;
                if (u >= 0 && u <= 1 && v >= 0 && v <= 1)
                {
                    int ix = Mathf.Clamp((int)(u * td.alphamapWidth), 0, td.alphamapWidth - 1), iz = Mathf.Clamp((int)(v * td.alphamapHeight), 0, td.alphamapHeight - 1);
                    var a = td.GetAlphamaps(ix, iz, 1, 1);
                    int n = a.GetLength(2);
                    float V(int c) => c >= 0 && c < n ? a[0, 0, c] : 0f;
                    float wv = V(cVerde), ws = V(cSeco), wt = V(cTierra);
                    s.agua = V(cAgua); s.tierra = wt;
                    s.polvo = wt * 1.0f + ws * 0.75f + wv * 0.4f;   // el pasto verde también suelta algo de tierra seca
                    s.color = Color.Lerp(new Color(0.58f, 0.55f, 0.40f), new Color(0.68f, 0.56f, 0.42f), Mathf.Clamp01(wt * 1.4f));
                }
            }
            s.mojado = Mathf.Clamp01(Mathf.Max((Ambiente.Humedad - 0.3f) * 1.6f, Ambiente.Lluvia * 2f));
            return s;
        }

        void Pisada(Vector3 pos, Vector3 dir, bool corre, bool izq)
        {
            // el pie: un poco al costado según el pie que toca
            var lado = Vector3.Cross(Vector3.up, dir) * (izq ? -0.1f : 0.1f);
            var pie = pos + lado;
            var normal = Vector3.up;
            bool terrenoPuro = true;
            if (Physics.Raycast(pie + Vector3.up * 0.6f, Vector3.down, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                pie = hit.point; normal = hit.normal;
                terrenoPuro = hit.collider is TerrainCollider;
            }
            var s = LeerSuelo(pie);
            var viento = Ambiente.Viento;

            // agua: salpicadura
            if (s.agua > 0.3f)
            {
                int g = corre ? 7 : 4;
                for (int i = 0; i < g; i++)
                    salpica.Emit(new ParticleSystem.EmitParams
                    {
                        position = pie + Vector3.up * 0.05f + Random.insideUnitSphere * 0.08f,
                        velocity = new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(1.2f, 2.4f), Random.Range(-0.7f, 0.7f)) - dir * (corre ? 0.6f : 0.2f),
                        startSize = Random.Range(0.04f, 0.09f), startLifetime = Random.Range(0.5f, 0.8f),
                        startColor = new Color(0.85f, 0.93f, 1f, 0.9f),
                    }, 1);
                return;
            }

            float mojado = terrenoPuro ? s.mojado : 0f;
            float f = s.polvo * (1f - mojado);
            if (!terrenoPuro) f = 0.12f;   // piso de tablas o de ladrillo: apenas

            // barro: con el suelo mojado se salpica y queda la huella oscura
            if (mojado > 0.35f && s.polvo > 0.25f)
            {
                int g = Mathf.RoundToInt(mojado * (corre ? 6f : 3f));
                for (int i = 0; i < g; i++)
                    barro.Emit(new ParticleSystem.EmitParams
                    {
                        position = pie + Vector3.up * 0.03f,
                        velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.8f, 1.6f), Random.Range(-0.5f, 0.5f)) - dir * (corre ? 0.8f : 0.3f),
                        startSize = Random.Range(0.04f, 0.1f), startLifetime = Random.Range(0.4f, 0.7f),
                        startColor = new Color(0.22f, 0.16f, 0.1f, 1f),
                    }, 1);
                if (terrenoPuro) PonerHuella(pie, normal, dir, new Color(0.15f, 0.1f, 0.06f, 0.7f * mojado), 70f);
            }
            else if (terrenoPuro && s.tierra > 0.4f)
            {
                // tierra seca: marca más suave y clara
                PonerHuella(pie, normal, dir, new Color(s.color.r * 0.6f, s.color.g * 0.6f, s.color.b * 0.6f, 0.38f * s.tierra), 25f);
            }

            if (f < 0.06f) return;
            if (!avisado) { avisado = true; Debug.Log($"[PolvoPasos] Primer paso con polvo (fuerza {f:0.00}). Seguidos: {seguidos.Count}"); }
            int n = Mathf.Clamp(Mathf.RoundToInt(f * (corre ? 4f : 2f) + Random.value), 1, 5);
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pie + new Vector3(Random.Range(-0.06f, 0.06f), 0.03f, Random.Range(-0.06f, 0.06f)),
                    velocity = new Vector3(viento.x * 0.6f, Random.Range(0.12f, 0.3f) * (corre ? 1.4f : 1f), viento.y * 0.6f) - dir * (corre ? 0.5f : 0.15f) + Random.insideUnitSphere * 0.1f,
                    startSize = Random.Range(0.3f, 0.5f) * (corre ? 1.5f : 1f) * (0.6f + 0.6f * f),
                    startLifetime = Random.Range(0.8f, 1.3f) * (corre ? 1.3f : 1f),
                    startColor = new Color(s.color.r, s.color.g, s.color.b, Mathf.Clamp01(0.55f + 0.45f * f)),
                    rotation = Random.value * 360f,
                };
                polvo.Emit(ep, 1);
            }
        }
    }
}
