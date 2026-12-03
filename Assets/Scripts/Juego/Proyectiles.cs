using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Balas y bolas de cañón que se ven volar. La bala es un punto brillante con una estela corta (como una trazadora); la bola de cañón es una esfera
    /// negra que sale en arco y deja un hilo de humo. Más lentas que las de verdad, para que se las alcance a ver. Al llegar avisan para que se aplique el impacto.
    /// Uso: Proyectiles.Bala(origen, destino, alLlegar); Proyectiles.Bola(origen, destino, alLlegar).
    /// </summary>
    public class Proyectiles : MonoBehaviour
    {
        public const float VEL_BALA = 70f, VEL_BOLA = 38f;

        static Proyectiles instancia;
        static Proyectiles Instancia
        {
            get
            {
                if (instancia == null)
                {
                    instancia = new GameObject("Proyectiles").AddComponent<Proyectiles>();
                    DontDestroyOnLoad(instancia.gameObject);
                }
                return instancia;
            }
        }

        class Vuelo
        {
            public Transform t;
            public Vector3 a, b;
            public float dur, edad, arco;
            public System.Action alLlegar;
        }

        readonly List<Vuelo> vuelos = new List<Vuelo>();
        Material matEstela, matBola;

        /// Tiempo que tarda una bala en cubrir esa distancia.
        public static float TiempoBala(float distancia) => distancia / VEL_BALA;
        public static float TiempoBola(float distancia) => distancia / VEL_BOLA;

        public static void Bala(Vector3 origen, Vector3 destino, System.Action alLlegar) => Instancia.Lanzar(origen, destino, Mathf.Max(0.05f, TiempoBala(Vector3.Distance(origen, destino))), 0f, false, alLlegar);
        public static void Bola(Vector3 origen, Vector3 destino, System.Action alLlegar) => Instancia.Lanzar(origen, destino, Mathf.Max(0.3f, TiempoBola(Vector3.Distance(origen, destino))), 1f, true, alLlegar);

        Material Estela()
        {
            if (matEstela == null)
            {
                var sh = Shader.Find("Sprites/Default");
                matEstela = new Material(sh) { name = "estela", hideFlags = HideFlags.DontSave };
            }
            return matEstela;
        }

        void Lanzar(Vector3 a, Vector3 b, float dur, float arco, bool bola, System.Action alLlegar)
        {
            var go = new GameObject(bola ? "bola de cañón" : "bala");
            go.transform.SetParent(transform, false);
            go.transform.position = a;
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = Estela();
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (bola)
            {
                var esf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(esf.GetComponent<Collider>());
                esf.transform.SetParent(go.transform, false);
                esf.transform.localScale = Vector3.one * 0.3f;
                Paleta.Detalle = true;
                try { var m = Paleta.Mat("#1d1b1a"); if (m != null) esf.GetComponent<Renderer>().sharedMaterial = m; }
                finally { Paleta.Detalle = false; }
                tr.time = 0.7f; tr.startWidth = 0.28f; tr.endWidth = 0.9f;
                tr.startColor = new Color(0.8f, 0.78f, 0.74f, 0.55f); tr.endColor = new Color(0.8f, 0.78f, 0.74f, 0f);
            }
            else
            {
                tr.time = 0.09f; tr.startWidth = 0.07f; tr.endWidth = 0.01f;
                tr.startColor = new Color(1f, 0.9f, 0.55f, 1f); tr.endColor = new Color(1f, 0.55f, 0.2f, 0f);
            }
            tr.Clear();
            vuelos.Add(new Vuelo { t = go.transform, a = a, b = b, dur = dur, arco = arco * Mathf.Min(10f, Vector3.Distance(a, b) * 0.22f), alLlegar = alLlegar });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = vuelos.Count - 1; i >= 0; i--)
            {
                var v = vuelos[i];
                v.edad += dt;
                float u = Mathf.Clamp01(v.edad / v.dur);
                var p = Vector3.Lerp(v.a, v.b, u) + Vector3.up * (4f * v.arco * u * (1f - u));   // arco de parábola
                v.t.position = p;
                if (u >= 1f)
                {
                    var f = v.alLlegar;
                    Destroy(v.t.gameObject, 1.2f);      // la estela se apaga sola
                    foreach (var r in v.t.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
                    vuelos.RemoveAt(i);
                    f?.Invoke();
                }
            }
        }
    }
}
