using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Toldería de tierra adentro, del otro lado del cañadón de la frontera. Los toldos son armazones de palos
    /// cubiertos con cueros de potro cosidos, bajos y abiertos hacia el este. Alrededor hay cueros estaqueados
    /// secándose, lanzas de tacuara apoyadas, la caballada pastando y la gente: los hombres con quillango,
    /// vincha y el pelo largo, las mujeres con el manto hasta el tobillo y trenzas, y los chicos.
    /// No se puede llegar: el cañadón frena al jugador. Se ve desde la orilla del pago.
    /// El fuego es un Fogon hijo del objeto. Las posiciones son relativas al objeto, que no debe rotarse.
    /// </summary>
    public class Tolderia : ProceduralBase
    {
        [Range(1, 8)] public int toldos = 5;
        [Range(0, 20)] public int gente = 11;
        [Range(0, 16)] public int caballos = 9;
        public int semilla = 1867;

        static Vector3 v(float x, float y, float z) => new Vector3(x, y, z);
        static readonly string[] CUEROS = { "#a07850", "#7a5a3c", "#c8a87a", "#5a4632", "#b89068", "#8a6a48", "#d2bc96" };

        System.Random rnd;
        float Al() => (float)rnd.NextDouble();
        float y0;
        float Alt(float x, float z) => Terreno.Altura(transform.TransformPoint(new Vector3(x, 0, z))) - y0;

        readonly List<(Vector2 p, float ang)> puertas = new List<(Vector2, float)>();

        protected override void Construir(Transform raiz)
        {
            rnd = new System.Random(semilla);
            y0 = transform.position.y;
            puertas.Clear();
            var n = new Nodo("tolderia");

            // los toldos en media luna, con la entrada hacia el este (+x de Unity)
            for (int i = 0; i < toldos; i++)
            {
                float a = Mathf.Lerp(-1.2f, 1.2f, toldos == 1 ? 0.5f : (float)i / (toldos - 1));
                var c = new Vector2(-Mathf.Cos(a) * 14 + (Al() - 0.5f) * 3, Mathf.Sin(a) * 15 + (Al() - 0.5f) * 3);
                float giro = -a * 0.6f + (Al() - 0.5f) * 0.3f;
                Toldo(n, c, giro, 4 + Al() * 1.6f, 3.2f + Al() * 1.0f, 1.9f + Al() * 0.5f);
                puertas.Add((c + new Vector2(Mathf.Cos(giro), Mathf.Sin(giro)) * 3.2f, giro));
            }

            // cueros estaqueados, secándose al sol
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2(4 + Al() * 8, -10 + Al() * 20);
                float ang = Al() * Mathf.PI;
                float y = Alt(p.x, p.y);
                string col = CUEROS[rnd.Next(CUEROS.Length)];
                n.Pieza(Cuero(1.05f, 0.78f, i + 3), Piel(col), v(p.x, y + 0.09f, -p.y), v(0, ang, 0));
                for (int k = 0; k < 6; k++)
                {
                    float t = k * Mathf.PI / 3;
                    var e = new Vector2(Mathf.Cos(t) * 1.05f, Mathf.Sin(t) * 0.8f);
                    var r = new Vector2(e.x * Mathf.Cos(ang) + e.y * Mathf.Sin(ang), -e.x * Mathf.Sin(ang) + e.y * Mathf.Cos(ang));
                    n.Pieza(Obra.Palo(v(p.x + r.x, y - 0.05f, -(p.y + r.y)), v(p.x + r.x * 1.04f, y + 0.26f, -(p.y + r.y) * 1f), 0.022f, 0.016f, k, 5), "madera", Vector3.zero);
                }
            }

            // lanzas apoyadas contra los toldos y clavadas en el suelo
            for (int i = 0; i < 6; i++)
            {
                var (pu, g) = puertas[i % puertas.Count];
                var p = pu + new Vector2(-Mathf.Sin(g), Mathf.Cos(g)) * (1.4f + Al()) * (i % 2 == 0 ? 1 : -1);
                float y = Alt(p.x, p.y);
                var inclina = v((Al() - 0.5f) * 0.3f, 0, (Al() - 0.5f) * 0.3f);
                var medio = v(p.x, y + 1.7f, -p.y);
                n.Pieza(Geo.Cilindro(0.018f, 0.022f, 3.6f, 4), "#b8a46a", medio, inclina);
                n.Pieza(Geo.Cono(0.03f, 0.24f, 3), "#8a8e92", medio + Conv.Q3(inclina) * v(0, 1.9f, 0), inclina);
            }

            n.Instanciar(raiz, Registrar);
            if (Application.isPlaying) Poblar(raiz);
        }

        /// Un toldo: palos en cumbrera, dos faldones de cueros cosidos, el fondo cerrado y la entrada abierta.
        void Toldo(Nodo padre, Vector2 c, float giro, float largo, float ancho, float alto)
        {
            var t = padre.Hijo("toldo", v(c.x, Alt(c.x, c.y), -c.y));
            t.rot = v(0, giro + Mathf.PI / 2, 0);   // el largo (z del toldo) queda hacia la entrada
            float falda = Mathf.Sqrt(alto * alto + ancho * ancho / 4);
            int sem = (int)(c.x * 5 + c.y * 9) & 255;
            foreach (var lado in new[] { -1f, 1f })
            {
                // cueros cosidos, cada uno de un pelaje: cuelgan entre los palos y rozan el suelo con el borde desparejo
                const int NZ = 18, NF = 8; const int ZC = 6, FC = 4;
                Vector3 P(int i, int f)
                {
                    float z = Mathf.Lerp(-largo / 2, largo / 2, (float)i / NZ), s = (float)f / NF, entre = Mathf.Abs(Mathf.Sin(i * Mathf.PI / 6));
                    float hunde = 0.13f * entre * Mathf.Sin(s * Mathf.PI) + 0.05f * Obra.Ruido(v(i * 0.31f, f * 0.4f, sem), 1.3f), abre = f == NF ? 0.12f * Obra.R(i * 3 + sem + lado) : 0;
                    return v(lado * (ancho / 2 * s * (1 + 0.06f * s) - hunde * 0.7f + abre), Mathf.Max(0.01f, alto * (1 - s) - hunde * 0.6f - 0.07f * entre * (1 - s)), z);
                }
                for (int ci = 0; ci < NZ / ZC; ci++)
                    for (int cf = 0; cf < NF / FC; cf++)
                    {
                        var g = new Geo().Suave(); float du = Al(), dv = Al();
                        for (int i = ci * ZC; i < (ci + 1) * ZC; i++)
                            for (int f = cf * FC; f < (cf + 1) * FC; f++)
                            {
                                Vector2 U(int q, int w) => new Vector2(du + q * largo / NZ / 1.6f, dv + w * falda / NF / 1.6f);
                                g.QuadUV(P(i, f), P(i + 1, f), P(i + 1, f + 1), P(i, f + 1), U(i, f), U(i + 1, f), U(i + 1, f + 1), U(i, f + 1));
                            }
                        t.Pieza(g.DobleCara(), Piel(CUEROS[rnd.Next(CUEROS.Length)]), Vector3.zero);
                    }
                // costura: puntadas de tiento donde se juntan
                for (int i = 1; i < NZ; i++) { var q = P(i, FC) + v(lado * 0.02f, 0.02f, 0); t.Pieza(Obra.Palo(q + v(0, 0.05f, -0.03f), q + v(lado * 0.03f, -0.05f, 0.03f), 0.009f, 0.009f, i, 4), "#cbb68c", Vector3.zero); }
            }
            // fondo cerrado (triángulo de cuero) y oscuridad adentro
            t.Pieza(Obra.Mojinete(ancho, alto * 0.97f, 0.04f, 1.6f), Piel(CUEROS[rnd.Next(CUEROS.Length)]), v(0, 0, -largo / 2 + 0.05f));
            t.Pieza(Obra.Mojinete(ancho * 0.9f, alto * 0.9f, 0.02f), "#1b140e", v(0, 0, -largo / 2 + 0.6f));
            // cumbrera y palos que asoman cruzados adelante
            t.Pieza(Obra.Palo(v(0, alto - 0.03f, -largo / 2 - 0.35f), v(0, alto - 0.03f, largo / 2 + 0.4f), 0.055f, 0.045f, sem), "madera", Vector3.zero);
            for (int i = 0; i < 4; i++) foreach (var s in new[] { -1f, 1f }) { float z = Mathf.Lerp(-largo / 2, largo / 2, i / 3f); t.Pieza(Obra.Palo(v(s * ancho * 0.5f, -0.1f, z), v(-s * 0.16f, alto + 0.3f, z + 0.05f * s), 0.045f, 0.03f, sem + i * 2 + (int)s, 6), "madera", Vector3.zero); }
            // un poncho pampa colgado a la entrada
            if (Al() < 0.5f)
                t.Pieza(Geo.Caja(0.9f, 1.1f, 0.03f), Al() < 0.5f ? "#7a2a22" : "#2f3a4a", v(ancho * 0.28f, alto * 0.5f, largo / 2 + 0.05f), v(0, 0, 0.1f));
        }

        static string Piel(string color) => "cuero*" + color;

        /// Cuero de vaca estaqueado: contorno de animal abierto, con las patas estiradas.
        static Geo Cuero(float rx, float rz, int semilla)
        {
            var g = new Geo().Suave(); const int N = 28;
            Vector3 P(int i, float k)
            {
                float a = (float)(i % N) / N * Mathf.PI * 2, pata = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2)), 5) * 0.3f, r = k * (0.78f + pata + 0.07f * Obra.R(i % N + semilla * 9));
                return new Vector3(Mathf.Cos(a) * rx * r, 0.03f * Obra.Ruido(new Vector3(Mathf.Cos(a) * k, semilla, Mathf.Sin(a) * k), 2.2f), Mathf.Sin(a) * rz * r);
            }
            Vector2 U(Vector3 p) => new Vector2(p.x / 1.6f + semilla * 0.37f, p.z / 1.6f);
            for (int i = 0; i < N; i++)
            {
                Vector3 a = P(i, 0.55f), b = P(i + 1, 0.55f), c = P(i + 1, 1), d = P(i, 1), o = Vector3.zero;
                g.QuadUV(b, a, d, c, U(b), U(a), U(d), U(c)); g.TriUV(o, a, b, U(o), U(a), U(b));
            }
            return g.DobleCara();
        }

        // ---------- la gente y la caballada (solo en el juego) ----------

        enum Hace { Sentado, Parado, Trabajando, Vigia }

        class Persona { public ModeloPersonaje m; public Hace hace; public float fase, mira; public Vector3 hacia; }
        readonly List<Persona> personas = new List<Persona>();
        readonly List<(Bicho b, float fase, float pasto)> tropilla = new List<(Bicho, float, float)>();
        Transform jugador;

        string Uno(string[] l) => l[rnd.Next(l.Length)];

        void Poblar(Transform raiz)
        {
            var fuego = GetComponentInChildren<Fogon>();
            var centro = fuego != null ? fuego.transform.localPosition : Vector3.zero;
            var cj = FindAnyObjectByType<ControlJugador>();
            jugador = cj != null ? cj.transform : null;

            for (int i = 0; i < gente; i++)
            {
                bool mujer = i % 3 == 1, chico = i % 5 == 4;
                var a = Variedad.Indigena(rnd, mujer, chico);
                Hace hace = chico ? Hace.Parado : mujer ? (i % 2 == 0 ? Hace.Trabajando : Hace.Sentado) : (i % 4 == 0 ? Hace.Vigia : i % 4 == 2 ? Hace.Parado : Hace.Sentado);
                if (hace == Hace.Vigia) a.accesorio = Accesorio.Lanza;

                // dónde: sentados alrededor del fuego, trabajando junto a los cueros, parados en las entradas
                Vector3 p; Vector3 mira;
                switch (hace)
                {
                    case Hace.Sentado:
                    {
                        float ang = i * 1.3f;
                        p = centro + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 1.9f;
                        mira = centro;
                        break;
                    }
                    case Hace.Trabajando:
                        p = new Vector3(5 + Al() * 7, 0, -9 + Al() * 18);
                        mira = p + new Vector3(Al() - 0.5f, 0, Al() - 0.5f);
                        break;
                    case Hace.Vigia:
                        // mirando hacia el pago, del lado del cañadón
                        p = new Vector3(-6 + Al() * 12, 0, 15 + Al() * 5);
                        mira = p + new Vector3(0, 0, 10);
                        break;
                    default:
                    {
                        var (pu, _) = puertas[rnd.Next(puertas.Count)];
                        p = new Vector3(pu.x + (Al() - 0.5f) * 2, 0, pu.y + (Al() - 0.5f) * 2);
                        mira = p + new Vector3(Al() - 0.5f, 0, Al() - 0.5f);
                        break;
                    }
                }
                var go = new GameObject(mujer ? "mujer de la toldería" : chico ? "chico de la toldería" : "hombre de la toldería");
                go.hideFlags = HideFlags.DontSave;
                go.SetActive(false);        // se activa ya con la ficha puesta, así el modelo se arma una sola vez
                go.transform.SetParent(raiz, false);
                p.y = Alt(p.x, p.z);
                go.transform.localPosition = p;
                var d = mira - p; d.y = 0;
                if (d.sqrMagnitude > 0.001f) go.transform.localRotation = Quaternion.LookRotation(d);
                var m = go.AddComponent<ModeloPersonaje>();
                m.aspecto = a;
                var ficha = ElencoAnonimos.Persona(a, new System.Random(i * 131 + 7), chico, mujer);
                if (ficha != null) m.ficha = ficha;
                go.SetActive(true);
                personas.Add(new Persona { m = m, hace = hace, fase = Al() * 10 });
            }

            // la caballada, pastando entre los toldos y el cañadón
            string[] pelajes = { "#6b4a2a", "#3a2a1e", "#a8804a", "#d8ccb4", "#8a5a32", "#5a4a3a", "#c8b08a" };
            for (int i = 0; i < caballos; i++)
            {
                var b = ModelosFauna.Caballo(raiz, Uno(pelajes), Al() < 0.3f);
                var p = new Vector3(2 + Al() * 18, 0, 6 + Al() * 12);
                p.y = Alt(p.x, p.z);
                b.raiz.localPosition = p;
                b.raiz.localRotation = Quaternion.Euler(0, Al() * 360, 0);
                tropilla.Add((b, Al() * 10, 0.4f + Al() * 0.6f));
            }
        }

        void Update()
        {
            if (!Application.isPlaying || personas.Count + tropilla.Count == 0) return;
            if (jugador != null && (jugador.position - transform.position).sqrMagnitude > 260 * 260) return;   // lejos, no se anima
            float dt = Time.deltaTime, t = Time.time;
            foreach (var p in personas)
            {
                var anim = p.m != null ? p.m.Anim : null;
                if (anim == null) continue;
                p.fase += dt;
                switch (p.hace)
                {
                    case Hace.Sentado:
                        p.mira = Mathf.Lerp(p.mira, Mathf.Sin(p.fase * 0.21f) * 0.6f, dt);
                        anim.Sentado(p.fase, Mathf.Clamp01(Mathf.Sin(p.fase * 0.3f) * 2 - 1), p.mira, 0.44f);
                        break;
                    case Hace.Trabajando:
                        anim.Cocinando(p.fase, 0.25f);
                        break;
                    default:
                        anim.Animar(p.fase * 1.2f, 0);
                        break;
                }
            }
            foreach (var (b, fase, pasto) in tropilla)
                b.AnimarCaballo(t + fase, pasto * (0.6f + 0.4f * Mathf.Sin(t * 0.2f + fase)), false);
        }
    }
}
