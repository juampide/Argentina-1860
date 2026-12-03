using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Humo y fuego de pólvora: disparo de fusil, cañonazo y explosión de granada. Son carteles (sprites que miran a la cámara) con los
    /// dibujos de humo, destello y explosión de Kenney (CC0, en Resources/Efectos/Humo). El humo del fusil queda varios segundos flotando
    /// y se desplaza con el viento, que es lo que tapa la vista en una batalla de la época.
    /// Uso: Polvora.Disparo(boca, direccion); Polvora.Canon(boca, direccion); Polvora.Explosion(punto).
    /// </summary>
    public class Polvora : MonoBehaviour
    {
        const int MAXIMO = 900;
        const string CARPETA = "Efectos/Humo/";

        static Polvora instancia;
        static Polvora Instancia
        {
            get
            {
                if (instancia == null)
                {
                    instancia = new GameObject("Polvora (efectos)").AddComponent<Polvora>();
                    DontDestroyOnLoad(instancia.gameObject);
                }
                return instancia;
            }
        }

        /// Viento en m/s: empuja el humo.
        public static Vector3 Viento = new Vector3(0.6f, 0f, 0.25f);

        class Particula
        {
            public SpriteRenderer sr;
            public Vector3 vel;
            public float edad, vida, e0, e1, giro, alfa, arrastre, subida, entrada;
            public Color color;
            public Sprite[] cuadros;   // si hay varios, se anima de uno a otro en toda la vida
            public bool gota;          // gota de sangre: al tocar el suelo deja una mancha y desaparece
            public bool plano;         // acostado sobre el suelo (manchas) en vez de mirar a la cámara
        }

        Sprite[] puffs, humoNegro, destellos, explosiones;
        readonly List<Particula> activas = new List<Particula>();
        readonly Stack<SpriteRenderer> libres = new Stack<SpriteRenderer>();
        Camera cam;

        static Sprite[] Cargar(string prefijo, int n)
        {
            var lista = new List<Sprite>();
            for (int i = 0; i < n; i++)
            {
                var t = Resources.Load<Texture2D>(CARPETA + prefijo + i.ToString("00"));
                if (t == null) continue;
                lista.Add(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width));   // mide 1 m de ancho
            }
            return lista.ToArray();
        }

        void Awake()
        {
            puffs = Cargar("whitePuff", 10); humoNegro = Cargar("blackSmoke", 6);
            destellos = Cargar("flash", 9); explosiones = Cargar("explosion", 9);
            if (puffs.Length == 0) Debug.LogWarning("[Pólvora] No encuentro los sprites en Resources/" + CARPETA);
        }

        // ---------------- efectos ----------------

        /// Disparo de fusil o pistola: destello corto y una bocanada de humo blanco que sigue el rumbo del tiro y se queda flotando.
        public static void Disparo(Vector3 boca, Vector3 direccion) => Instancia.HacerDisparo(boca, direccion.normalized, 1f);

        /// Cañonazo: lo mismo, más grande y con más humo.
        public static void Canon(Vector3 boca, Vector3 direccion) => Instancia.HacerDisparo(boca, direccion.normalized, 3.2f);

        /// Explosión de granada o de un impacto de cañón: bola de fuego, columna de humo negro y humo blanco.
        public static void Explosion(Vector3 punto) => Instancia.HacerExplosion(punto);

        /// Tierra que salta cuando una bala o un cañonazo pega en el suelo.
        public static void Polvo(Vector3 punto) => Instancia.HacerPolvo(punto);

        /// Sangre de un impacto en un cuerpo: salpicadura corta hacia donde iba la bala y una mancha en el suelo que queda.
        public static void Sangre(Vector3 punto, Vector3 direccion, Vector3 suelo) => Instancia.HacerSangre(punto, direccion.normalized, suelo);

        void HacerPolvo(Vector3 p)
        {
            if (puffs == null || puffs.Length == 0) return;
            for (int i = 0; i < 6; i++)
                Emitir(puffs, p + Random.insideUnitSphere * 0.2f, new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(0.8f, 2.2f), Random.Range(-1.6f, 1.6f)), Random.Range(1.2f, 2.4f), 0.3f,
                       Random.Range(0.9f, 1.7f), new Color(0.56f, 0.47f, 0.35f, 1f), Random.Range(-30f, 30f), 1.3f, 0.2f, 0.05f, 0.9f);
        }

        void HacerSangre(Vector3 p, Vector3 dir, Vector3 suelo)
        {
            if (puffs == null || puffs.Length == 0) return;
            // salpicadura en el aire: gotas y una nubecita roja que sale hacia donde iba el tiro
            for (int i = 0; i < 16; i++)
                Emitir(puffs, p + Random.insideUnitSphere * 0.15f, dir * Random.Range(1.5f, 4.5f) + Random.insideUnitSphere * 1.2f + Vector3.up * Random.Range(0.4f, 1.6f), Random.Range(0.5f, 1.1f), 0.18f, Random.Range(0.35f, 0.8f),
                       new Color(0.62f, 0.02f, 0.02f, 1f), 0f, 1.2f, -9f, 0.02f, 1f, false, true);
            // el charco principal y salpicaduras sueltas alrededor, todo plano sobre el suelo, y queda
            var piso = new Vector3(suelo.x, Terreno.Altura(suelo) + 0.07f, suelo.z);
            Emitir(puffs, piso, Vector3.zero, 110f, Random.Range(1.6f, 2.2f), Random.Range(1.8f, 2.6f), new Color(0.42f, 0.02f, 0.02f, 1f), Random.Range(-40f, 40f), 0f, 0f, 0.35f, 1f, true);
            for (int i = 0; i < 6; i++)
            {
                var o = Random.insideUnitCircle * 1.3f;
                Emitir(puffs, new Vector3(piso.x + o.x + dir.x * 0.6f, Terreno.Altura(new Vector3(piso.x + o.x + dir.x * 0.6f, 0, piso.z + o.y + dir.z * 0.6f)) + 0.075f, piso.z + o.y + dir.z * 0.6f), Vector3.zero, 110f, Random.Range(0.3f, 0.7f), Random.Range(0.35f, 0.8f), new Color(0.5f, 0.02f, 0.02f, 1f), Random.Range(-90f, 90f), 0f, 0f, 0.15f + i * 0.1f, 1f, true);
            }
        }

        /// Chispa y hilito de humo de una mecha al tocar el oído del cañón.
        public static void Chispa(Vector3 punto) => Instancia.HacerChispa(punto);

        void HacerChispa(Vector3 p)
        {
            if (puffs == null || puffs.Length == 0) return;
            Emitir(destellos, p, Vector3.zero, 0.14f, 0.12f, 0.32f, new Color(1f, 0.7f, 0.3f, 1f), 0f, 0f, 0f, 0.02f, 1f);
            for (int i = 0; i < 4; i++)
                Emitir(puffs, p + Random.insideUnitSphere * 0.05f, Vector3.up * Random.Range(0.4f, 0.9f) + Random.insideUnitSphere * 0.25f, Random.Range(1.2f, 2.2f), 0.12f, Random.Range(0.4f, 0.7f),
                       new Color(0.85f, 0.83f, 0.8f, 1f), Random.Range(-30f, 30f), 0.5f, 0.3f, 0.05f, 0.8f);
        }

        void HacerDisparo(Vector3 boca, Vector3 dir, float tam)
        {
            if (puffs == null || puffs.Length == 0) return;
            Emitir(destellos, boca + dir * 0.35f * tam, Vector3.zero, 0.07f + 0.03f * tam, 0.5f * tam, 1.1f * tam, new Color(1f, 0.82f, 0.45f, 1f), 0f, 0f, 0f, 0.05f, 1f);
            int n = Mathf.RoundToInt(7 * tam);
            for (int i = 0; i < n; i++)
            {
                float f = Random.value;
                var p = boca + dir * (0.2f + f * 1.1f * tam) + Random.insideUnitSphere * 0.15f * tam;
                var v = dir * Random.Range(1.5f, 4.5f) * (1.2f - f * 0.5f) + Vector3.up * Random.Range(0.1f, 0.7f) + Random.insideUnitSphere * 0.5f;
                float vida = Random.Range(4f, 8.5f) * (0.8f + 0.2f * tam);
                var c = Random.value < 0.15f ? new Color(0.72f, 0.7f, 0.66f, 1f) : new Color(0.93f, 0.91f, 0.87f, 1f);   // algo más sucio, de vez en cuando
                Emitir(puffs, p, v, vida, Random.Range(0.45f, 0.8f) * tam, Random.Range(1.6f, 3.2f) * tam, c, Random.Range(-25f, 25f), 0.62f, 0.9f, 0.12f, Random.Range(1.2f, 2.2f));
            }
        }

        void HacerExplosion(Vector3 pt)
        {
            if (puffs == null || puffs.Length == 0) return;
            HacerCrater(pt);
            Emitir(explosiones, pt + Vector3.up * 0.6f, Vector3.zero, 0.55f, 2.4f, 5.2f, new Color(1f, 0.9f, 0.7f, 1f), 0f, 0f, 0f, 0.03f, 1f);
            Emitir(destellos, pt + Vector3.up * 0.8f, Vector3.zero, 0.12f, 3f, 5.5f, new Color(1f, 0.85f, 0.5f, 1f), 0f, 0f, 0f, 0.02f, 1f);
            for (int i = 0; i < 12; i++)     // columna de humo negro que sube
                Emitir(humoNegro, pt + Random.insideUnitSphere * 0.8f + Vector3.up * 0.5f, new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2.5f, 5.5f), Random.Range(-1.2f, 1.2f)),
                       Random.Range(5f, 9f), Random.Range(1f, 2f), Random.Range(3.5f, 6.5f), new Color(0.3f, 0.28f, 0.27f, 1f), Random.Range(-20f, 20f), 0.5f, 0.8f, 0.2f, Random.Range(1.2f, 2.2f));
            for (int i = 0; i < 14; i++)     // humo blanco que se abre por el suelo
            {
                var d = Random.insideUnitCircle.normalized;
                Emitir(puffs, pt + Vector3.up * 0.4f, new Vector3(d.x, 0, d.y) * Random.Range(2.5f, 6f) + Vector3.up * Random.Range(0.3f, 1.5f),
                       Random.Range(4.5f, 8f), Random.Range(1.2f, 2f), Random.Range(3f, 5.5f), new Color(0.82f, 0.78f, 0.72f, 1f), Random.Range(-30f, 30f), 1.1f, 0.6f, 0.1f, Random.Range(1.3f, 2.2f));
            }
        }

        /// Cráter de un cañonazo: se hunde el terreno de verdad (con borde levantado), se pinta tierra removida, y saltan terrones.
        void HacerCrater(Vector3 pt)
        {
            CraterTerreno.Cavar(pt, 3.0f, 0.75f);
            for (int i = 0; i < 14; i++)     // terrones que vuelan
            {
                var d = Random.insideUnitCircle.normalized;
                Emitir(puffs, pt + Vector3.up * 0.4f, new Vector3(d.x, 0, d.y) * Random.Range(2f, 7f) + Vector3.up * Random.Range(4f, 9f), Random.Range(0.8f, 1.5f), 0.18f, 0.3f, new Color(0.2f, 0.14f, 0.09f, 1f), 0f, 0.3f, -14f, 0.02f, 1f);
            }
        }

        /// vida en s; e0 y e1 escala inicial y final (m); arrastre: cuánto frena la velocidad por segundo; subida: aceleración hacia arriba (m/s²).
        void Emitir(Sprite[] cuadros, Vector3 pos, Vector3 vel, float vida, float e0, float e1, Color color, float giro, float arrastre, float subida, float entrada, float alfa, bool plano = false, bool gota = false)
        {
            if (cuadros == null || cuadros.Length == 0) return;
            if (activas.Count >= MAXIMO) Retirar(0);
            SpriteRenderer sr = libres.Count > 0 ? libres.Pop() : NuevoRenderer();
            sr.gameObject.SetActive(true);
            sr.transform.position = pos;
            sr.sprite = cuadros[cuadros.Length > 1 && !ReferenceEquals(cuadros, destellos) && !ReferenceEquals(cuadros, explosiones) ? Random.Range(0, cuadros.Length) : 0];
            var p = new Particula
            {
                sr = sr, vel = vel, vida = vida, e0 = e0, e1 = e1, giro = giro, color = color, alfa = Mathf.Min(1f, alfa) * (plano ? 0.92f : 0.62f),
                arrastre = arrastre, subida = subida, entrada = Mathf.Max(0.01f, entrada), plano = plano, gota = gota,
                cuadros = (ReferenceEquals(cuadros, destellos) || ReferenceEquals(cuadros, explosiones)) ? cuadros : null
            };
            if (p.cuadros != null) p.alfa = 1f;
            sr.transform.localScale = Vector3.one * e0;
            sr.transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            sr.color = new Color(color.r, color.g, color.b, 0f);
            activas.Add(p);
        }

        SpriteRenderer NuevoRenderer()
        {
            var go = new GameObject("p");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 50;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            return sr;
        }

        void Retirar(int i)
        {
            var p = activas[i];
            p.sr.gameObject.SetActive(false);
            libres.Push(p.sr);
            activas.RemoveAt(i);
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            float dt = Time.deltaTime;
            for (int i = activas.Count - 1; i >= 0; i--)
            {
                var p = activas[i];
                p.edad += dt;
                if (p.edad >= p.vida) { Retirar(i); continue; }
                float u = p.edad / p.vida;
                if (p.plano) { float up = p.edad / p.vida; p.sr.transform.rotation = Quaternion.Euler(90f, p.giro * p.edad, 0f); p.sr.transform.localScale = Vector3.one * Mathf.Lerp(p.e0, p.e1, 1f - (1f - Mathf.Min(1f, p.edad / 0.8f)) * (1f - Mathf.Min(1f, p.edad / 0.8f))); p.sr.color = new Color(p.color.r, p.color.g, p.color.b, p.alfa * Mathf.Clamp01(p.edad / p.entrada) * (1f - Mathf.SmoothStep(0.8f, 1f, up))); continue; }
                // velocidad: frena, sube un poco (el humo caliente) y se lo lleva el viento
                p.vel *= Mathf.Max(0f, 1f - p.arrastre * dt);
                if (p.subida < 0f) p.vel.y += p.subida * dt;      // subida negativa: gravedad de verdad (gotas de sangre, terrones)
                var t = p.sr.transform;
                t.position += (p.vel + (p.subida < 0f ? Vector3.zero : Viento * Mathf.Min(1f, u * 3f) + Vector3.up * p.subida * 0.1f * u)) * dt;
                if (p.gota)
                {
                    var gp = t.position;
                    if (gp.y <= Terreno.Altura(gp) + 0.04f)
                    {
                        Retirar(i);
                        Emitir(puffs, new Vector3(gp.x, Terreno.Altura(gp) + 0.06f, gp.z), Vector3.zero, 110f, Random.Range(0.25f, 0.55f), Random.Range(0.3f, 0.65f), new Color(0.45f, 0.02f, 0.02f, 1f), Random.Range(-90f, 90f), 0f, 0f, 0.05f, 1f, true);
                        continue;
                    }
                }
                // mira a la cámara y gira despacio sobre sí mismo
                float giroTotal = p.giro * p.edad;
                t.rotation = p.plano ? Quaternion.Euler(90f, giroTotal, 0f) : cam.transform.rotation * Quaternion.Euler(0, 0, giroTotal);
                t.localScale = Vector3.one * Mathf.Lerp(p.e0, p.e1, 1f - (1f - u) * (1f - u));
                if (p.cuadros != null) p.sr.sprite = p.cuadros[Mathf.Min(p.cuadros.Length - 1, (int)(u * p.cuadros.Length))];
                float a = p.alfa * Mathf.Clamp01(p.edad / p.entrada) * (1f - Mathf.SmoothStep(0.45f, 1f, u));
                p.sr.color = new Color(p.color.r, p.color.g, p.color.b, a);
            }
        }
    }
}
