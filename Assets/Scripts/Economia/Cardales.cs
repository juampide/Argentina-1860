using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Cardos secos y bosta de vaca por la pampa del pago: el combustible de un campo sin árboles. Se juntan con F
    /// (ver <see cref="Oficios"/>) y vuelven al otro día. Están en manchones: cardales en el campo abierto y bosta
    /// donde pasta la hacienda. Los pone Oficios al cargar el pago; las posiciones salen siempre iguales.
    /// Para no llenar la escena, solo se arman las matas que están cerca del jugador.
    /// </summary>
    public class Cardales : MonoBehaviour
    {
        public struct Mata
        {
            public Vector3 pos;
            public bool bosta;
            public float giro, escala;
        }

        public static Cardales Instancia { get; private set; }

        /// Horas del juego que tarda en volver una mata juntada.
        public const float HORAS_PARA_VOLVER = 24;
        const int CARDALES = 34, BOSTEADEROS = 22, SEMILLA = 1867;
        const float VER = 70, OCULTAR = 85, SEPARACION = 80;

        readonly List<Mata> matas = new List<Mata>();
        readonly Dictionary<int, GameObject> armadas = new Dictionary<int, GameObject>();
        GameObject moldeCardo, moldeBosta;
        Transform jugador;
        float revisar;

        public IReadOnlyList<Mata> Matas => matas;

        public static string Clave(int i) => "mata" + i;

        /// Pone los cardales en el pago (una sola vez por escena).
        public static Cardales Poner(Transform jugador)
        {
            if (Instancia == null) Instancia = new GameObject("Cardales").AddComponent<Cardales>();
            Instancia.jugador = jugador;
            return Instancia;
        }

        void Awake()
        {
            Generar();
            moldeCardo = Molde(true);
            moldeBosta = Molde(false);
        }

        void OnDestroy() { if (Instancia == this) Instancia = null; }

        // ---------- dónde hay ----------
        void Generar()
        {
            matas.Clear();
            var rnd = new System.Random(SEMILLA);
            float R() => (float)rnd.NextDouble();
            var centros = new List<Vector2>();
            int cardales = 0, bosteaderos = 0;
            for (int intento = 0; intento < 6000 && (cardales < CARDALES || bosteaderos < BOSTEADEROS); intento++)
            {
                float x = Mathf.Lerp(-1550, 1550, R()), z = Mathf.Lerp(-1150, 1150, R());
                if (!Libre(x, z) || !MapaPago.LibreDeSitios(x, z, 1.3f)) continue;
                bool lejos = true;
                foreach (var c in centros) if (Vector2.Distance(c, new Vector2(x, z)) < SEPARACION) { lejos = false; break; }
                if (!lejos) continue;

                // bosta donde anda la hacienda (potreros y cerca de las casas); cardos en el campo abierto
                var uso = MapaPago.Uso(x, z);
                bool hacienda = uso == UsoLote.Potrero || MapaPago.Pastoreo(x, z) > 0.35f;
                bool esBosta = hacienda && bosteaderos < BOSTEADEROS;
                if (!esBosta && (cardales >= CARDALES || uso == UsoLote.Potrero)) continue;
                centros.Add(new Vector2(x, z));
                if (esBosta) bosteaderos++; else cardales++;

                int n = esBosta ? 6 + rnd.Next(4) : 9 + rnd.Next(5);
                float radio = esBosta ? 16 : 20;
                for (int k = 0; k < n; k++)
                {
                    float a = R() * Mathf.PI * 2, r = Mathf.Sqrt(R()) * radio;
                    float mx = x + Mathf.Cos(a) * r, mz = z + Mathf.Sin(a) * r;
                    if (!Libre(mx, mz)) continue;
                    var p = new Vector3(mx, 0, -mz);
                    p.y = Terreno.Altura(p);
                    bool b = esBosta || R() < 0.2f;
                    // los cardales de la pampa eran altos (asomaba apenas un hombre a caballo): que pasen el pajonal
                    matas.Add(new Mata { pos = p, bosta = b, giro = R() * 360, escala = b ? 0.8f + R() * 0.4f : 1.35f + R() * 0.55f });
                }
            }
        }

        /// Campo donde puede haber una mata: ni agua, ni camino, ni casco, quinta, chacra, posta o monte.
        static bool Libre(float x, float z)
        {
            if (MapaPago.Bloqueado(x, z) || MapaPago.EnCamino(x, z) || MapaPago.DistLaguna(x, z) < 8 || MapaPago.DistArroyo(x, z) < 6) return false;
            var u = MapaPago.Uso(x, z);
            return u == UsoLote.CampoAbierto || u == UsoLote.Potrero || u == UsoLote.SinOcupar;
        }

        // ---------- qué se ve ----------
        void Update()
        {
            if (jugador == null) return;
            revisar -= Time.deltaTime;
            if (revisar > 0) return;
            revisar = 0.4f;
            var pj = jugador.position;
            for (int i = 0; i < matas.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(matas[i].pos.x, matas[i].pos.z), new Vector2(pj.x, pj.z));
                bool hay = armadas.TryGetValue(i, out var go);
                bool ver = d < (hay ? OCULTAR : VER) && !Partida.Agotado(Clave(i));
                if (ver && !hay) armadas[i] = Armar(i);
                else if (!ver && hay) { Destroy(go); armadas.Remove(i); }
            }
        }

        GameObject Armar(int i)
        {
            var m = matas[i];
            var go = Instantiate(m.bosta ? moldeBosta : moldeCardo, m.pos, Quaternion.Euler(0, m.giro, 0), transform);
            go.transform.localScale = Vector3.one * m.escala;
            go.SetActive(true);
            return go;
        }

        /// La mata disponible más cercana a <paramref name="p"/>, a menos de <paramref name="radio"/> metros (-1 si no hay).
        public int Cerca(Vector3 p, float radio)
        {
            int mejor = -1;
            float dm = radio;
            for (int i = 0; i < matas.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(matas[i].pos.x, matas[i].pos.z), new Vector2(p.x, p.z));
                if (d < dm && !Partida.Agotado(Clave(i))) { dm = d; mejor = i; }
            }
            return mejor;
        }

        /// La mata se juntó: desaparece hasta el otro día.
        public void Juntar(int i)
        {
            if (i < 0 || i >= matas.Count) return;
            Partida.Gastar(Clave(i), 1, HORAS_PARA_VOLVER);
            if (armadas.TryGetValue(i, out var go)) { Destroy(go); armadas.Remove(i); }
        }

        // ---------- cómo se ven ----------
        GameObject Molde(bool cardo)
        {
            var n = new Nodo(cardo ? "cardo seco" : "bosta seca");
            if (cardo)
            {
                // mata de cardo pasada: tallos color paja, cabezas secas con la pelusa blanca, hojas espinosas abajo
                const string PAJA = "#b39d68", CABEZA = "#8f6f4e", PELUSA = "#e6dfcf", HOJA = "#a09566";
                n.Pieza(Geo.Cilindro(0.02f, 0.03f, 1.0f, 4), PAJA, new Vector3(0, 0.5f, 0));
                n.Pieza(Geo.Ico(0.1f), CABEZA, new Vector3(0, 1.04f, 0));
                n.Pieza(Geo.Ico(0.09f), PELUSA, new Vector3(0, 1.13f, 0), default, new Vector3(1, 0.7f, 1));
                for (int k = 0; k < 4; k++)
                {
                    float a = k * 1.6f + 0.4f, alto = 0.62f + k * 0.08f;
                    var b = new Vector3(Mathf.Cos(a) * 0.2f, alto + 0.12f, Mathf.Sin(a) * 0.2f);
                    var nace = new Vector3(0, alto - 0.12f, 0);
                    var d = b - nace;
                    n.PiezaM(Geo.Cilindro(0.012f, 0.016f, d.magnitude, 3), PAJA, Matrix4x4.TRS((b + nace) / 2, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one));
                    n.Pieza(Geo.Ico(0.075f), CABEZA, b);
                    if (k % 2 == 0) n.Pieza(Geo.Ico(0.065f), PELUSA, b + new Vector3(0, 0.07f, 0), default, new Vector3(1, 0.7f, 1));
                }
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 1.05f;
                    n.Pieza(Geo.Cono(0.07f, 0.45f, 3), HOJA, new Vector3(Mathf.Cos(a) * 0.16f, 0.1f, Mathf.Sin(a) * 0.16f), new Vector3(Mathf.Sin(a) * 1.15f, 0, -Mathf.Cos(a) * 1.15f));
                }
            }
            else
            {
                // bosta seca: una torta chata y agrietada, más clara arriba (la seca el sol)
                n.Pieza(Geo.Ico(0.3f, 1), "#5a4630", new Vector3(0, 0.02f, 0), default, new Vector3(1, 0.2f, 0.85f));
                n.Pieza(Geo.Ico(0.24f, 1), "#7a6648", new Vector3(0.02f, 0.06f, 0), default, new Vector3(1, 0.14f, 0.8f));
                n.Pieza(Geo.Ico(0.14f), "#5a4630", new Vector3(0.28f, 0.02f, 0.12f), default, new Vector3(1, 0.3f, 0.9f));
            }
            var t = n.Instanciar(transform, null);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.gameObject.SetActive(false);
            return t.gameObject;
        }
    }
}
