using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Dónde vive cada uno en el pago, y las casas nuevas de la calle de la posta (entre la pulpería y el camino real).
    /// Las casas nuevas se arman al arrancar el juego a partir de esta lista: todavía no están en la escena, así se prueban
    /// y se corren de lugar sin tocarla. Cuando el plano esté aprobado se pasan a la escena.
    /// </summary>
    public static class Viviendas
    {
        /// La puerta de la casa de alguien: dónde pararse y hacia dónde queda la calle.
        public struct Hogar { public Vector3 puerta, afuera; public string casa; }

        class Nueva
        {
            public string nombre; public float x, z, giro, ancho = 6.4f, largo = 4.8f, alto = 2.5f, caida = 2.2f; public bool blanca, teja, galeria, patio; public string cartel;
        }

        // x hacia el este y z hacia el norte, en metros de Unity. giro 0: la puerta mira al sur, al camino real.
        static readonly Nueva[] NUEVAS =
        {
            new Nueva { nombre = "Juzgado de paz", x = 528, z = -86, giro = 2, ancho = 9.5f, largo = 5.4f, alto = 3f, caida = 1.7f, blanca = true, teja = true, galeria = true, cartel = "JUZGADO DE PAZ" },
            new Nueva { nombre = "Rancho del carretero", x = 508, z = -84, giro = -5, patio = true },
            new Nueva { nombre = "Rancho de Eusebio", x = 491, z = -87, giro = 4, ancho = 5.6f },
            new Nueva { nombre = "Rancho de Cirilo", x = 476, z = -83, giro = -8, ancho = 5.4f, largo = 4.4f },
            new Nueva { nombre = "Rancho de Lorenzo", x = 580, z = -83, giro = 6, ancho = 5.6f },
            new Nueva { nombre = "Casa de Zenón", x = 598, z = -84, giro = -3, ancho = 7f, blanca = true, patio = true },
            new Nueva { nombre = "Rancho de Baldomero", x = 616, z = -80, giro = 7, patio = true },
        };

        // quién vive en cada casa (id de la ficha y lugar aproximado de la casa)
        static readonly Dictionary<string, Vector2> DONDE = new Dictionary<string, Vector2>
        {
            // la posta
            ["isidro"] = new Vector2(584, -30), ["cipriano"] = new Vector2(514, -62), ["juana"] = new Vector2(590, -56),
            ["remigio"] = new Vector2(528, -86), ["pascual"] = new Vector2(508, -84), ["lorenzo"] = new Vector2(580, -83),
            ["eusebio"] = new Vector2(491, -87), ["cirilo"] = new Vector2(476, -83), ["zenon"] = new Vector2(598, -84), ["baldomero"] = new Vector2(616, -80),
            // la estancia
            ["celestino"] = new Vector2(-848, 478), ["mercedes"] = new Vector2(-848, 478), ["carmen"] = new Vector2(-848, 478),
            ["fermin"] = new Vector2(-897, 452), ["anacleto"] = new Vector2(-897, 482),
            // los demás
            ["nicasio"] = new Vector2(-1001, 296), ["casiana"] = new Vector2(-430, 700), ["wenceslao"] = new Vector2(-1050, -650), ["obregon"] = new Vector2(-1473, 45),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar() { Armar(); SceneManager.sceneLoaded -= AlCargar; SceneManager.sceneLoaded += AlCargar; }
        static void AlCargar(Scene e, LoadSceneMode m) => Armar();

        const string RAIZ = "Viviendas (se arman solas)";

        static void Armar()
        {
            if (Object.FindAnyObjectByType<Pulperia>() == null || GameObject.Find(RAIZ) != null) return;
            var raiz = new GameObject(RAIZ).transform;
            foreach (var n in NUEVAS)
            {
                var go = new GameObject(n.nombre); go.SetActive(false);
                go.transform.SetParent(raiz, false);
                var p = new Vector3(n.x, 0, n.z); p.y = Terreno.Altura(p);
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, n.giro, 0));
                var c = go.AddComponent<Casa>();
                c.ancho = n.ancho; c.largo = n.largo; c.alto = n.alto; c.caida = n.caida; c.galeria = n.galeria;
                c.pared = n.blanca ? Casa.Pared.Blanco : Casa.Pared.Adobe; c.techo = n.teja ? Casa.TipoTecho.Teja : Casa.TipoTecho.Paja;
                go.SetActive(true);
                if (n.cartel != null)
                {
                    var t = new GameObject("cartel").transform; t.SetParent(go.transform, false); t.localPosition = Conv.P(0, n.alto - 0.35f, n.largo / 2 + 2.02f);
                    var tabla = new Nodo("tabla"); tabla.Pieza(Geo.Caja(2.9f, 0.46f, 0.04f), "#e8dcc0", Vector3.zero); tabla.Instanciar(t, m => m);
                    Cartel.Letras(t, n.cartel, 2.7f, 0.4f, Conv.Hex("#2a2018"), -0.035f);
                }
                if (!n.patio) continue;
                // el patio del fondo, con su cerco de palos y la entrada por un costado
                var cg = new GameObject("patio de " + n.nombre); cg.SetActive(false); cg.transform.SetParent(go.transform, false);
                var ce = cg.AddComponent<Cerco>(); float a = n.ancho / 2 + 0.8f, f = n.largo / 2 + 0.6f;
                ce.puntos = new List<Vector2> { new Vector2(-a, -f), new Vector2(a, -f), new Vector2(a, -f - 7f), new Vector2(-a, -f - 7f) }; ce.hueco = 1; ce.alto = 1.1f; ce.paso = 2.2f;
                cg.SetActive(true);
            }
        }

        /// La casa de un personaje; null si no tiene o la casa no está en este mundo.
        public static Hogar? De(string id)
        {
            if (id == null || !DONDE.TryGetValue(id, out var d)) return null;
            ProceduralBase mejor = null; float m = 15f, fondo = 0;
            foreach (var c in Object.FindObjectsByType<Casa>()) { float k = Lejos(c, d); if (k < m) { m = k; mejor = c; fondo = c.largo / 2 + (c.galeria ? 2.6f : 1f); } }
            foreach (var c in Object.FindObjectsByType<Casona>()) { float k = Lejos(c, d); if (k < m) { m = k; mejor = c; fondo = 7.5f; } }
            if (mejor == null) return null;
            var af = -mejor.transform.forward;   // el frente de las casas mira a -Z
            return new Hogar { puerta = mejor.transform.position + af * fondo, afuera = af, casa = mejor.name };
        }
        static float Lejos(Component c, Vector2 d) => Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), d);
        public static IEnumerable<string> ConCasa => DONDE.Keys;
    }
}
