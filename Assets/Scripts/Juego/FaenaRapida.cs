using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Faenar cualquier animal que mataste: parate junto al cuerpo y apretá E. Lleva unos segundos (más cuanto más grande es) y lo que sale depende del tamaño:
    /// un animal grande da mucha carne y cuero; un ave, casi solo plumas. Lo que no entra en el morral se deja. (La faena larga con Santos sigue siendo aparte.)
    /// </summary>
    public class FaenaRapida : MonoBehaviour
    {
        class Botin { public float segundos; public (string id, int n)[] cosas; public string nombre; }

        // qué da cada animal: cantidades de carne cruda, cuero, sebo y plumas, y cuánto lleva faenarlo
        static readonly Dictionary<string, Botin> TABLA = new Dictionary<string, Botin>
        {
            ["vaca"] = new Botin { nombre = "vaca", segundos = 8f, cosas = new[] { ("carne_cruda", 3), ("cuero", 1), ("sebo", 1) } },
            ["oveja"] = new Botin { nombre = "oveja", segundos = 5f, cosas = new[] { ("carne_cruda", 3), ("cuero", 1) } },
            ["venado"] = new Botin { nombre = "venado", segundos = 5.5f, cosas = new[] { ("carne_cruda", 2), ("cuero", 1) } },
            ["nandu"] = new Botin { nombre = "ñandú", segundos = 4f, cosas = new[] { ("carne_cruda", 2), ("pluma", 8) } },
            ["carpincho"] = new Botin { nombre = "carpincho", segundos = 4.5f, cosas = new[] { ("carne_cruda", 3), ("cuero", 1) } },
            ["coipo"] = new Botin { nombre = "coipo", segundos = 3f, cosas = new[] { ("carne_cruda", 2), ("cuero", 1) } },
            ["vizcacha"] = new Botin { nombre = "vizcacha", segundos = 2.5f, cosas = new[] { ("carne_cruda", 1) } },
            ["zorro"] = new Botin { nombre = "zorro", segundos = 3f, cosas = new[] { ("cuero", 1) } },
            ["puma"] = new Botin { nombre = "puma", segundos = 6f, cosas = new[] { ("carne_cruda", 3), ("cuero", 1) } },
            ["perdiz"] = new Botin { nombre = "perdiz", segundos = 2f, cosas = new[] { ("carne_cruda", 1), ("pluma", 4) } },
            ["peludo"] = new Botin { nombre = "peludo", segundos = 3f, cosas = new[] { ("carne_cruda", 2) } },
            ["yarara"] = new Botin { nombre = "yarará", segundos = 1.5f, cosas = new (string, int)[0] },
        };
        static readonly Botin POR_DEFECTO = new Botin { nombre = "animal", segundos = 3f, cosas = new[] { ("carne_cruda", 1) } };

        public static FaenaRapida Actual { get; private set; }
        /// Faenando ahora (el resto del juego espera).
        public static bool Ocupado => Actual != null && Actual.activa;

        bool activa; float t, dur; string esp; Botin botin; JuegoPago juego; Fauna fauna; ControlJugador jug;
        string cartel = ""; float tCartel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar() { if (FindAnyObjectByType<FaenaRapida>() == null) new GameObject("Faena rápida").AddComponent<FaenaRapida>(); }
        void Awake() { Actual = this; }

        /// Lo llama el juego al apretar E: si hay un cuerpo cerca, empieza a faenarlo.
        public static bool Intentar(JuegoPago j, Fauna f, ControlJugador jugador)
        {
            if (Actual == null || f == null || jugador == null || Actual.activa) return false;
            if (!f.CadaverCerca(jugador.transform.position, 2.4f, out var esp)) return false;
            if (Partida.Cantidad("cuchillo") == 0) { j.Decir("Sin cuchillo no podés faenar. Santos te enseña y te presta uno: hablá con él."); return true; }
            // los animales grandes se faenan con el proceso completo de la tarea (sin asco); los chicos, rápido
            if ((esp == "vaca" || esp == "oveja" || esp == "venado" || esp == "carpincho") && Faena.Instancia != null && !Faena.Ocupado)
            {
                f.CadaverCerca(jugador.transform.position, 2.4f, out _, true);   // el cuerpo sale del mundo: queda el de la faena en su lugar
                if (Faena.Instancia.IniciarLibre(j, f.UltimoCadaver, esp)) return true;
            }
            Actual.Empezar(j, f, jugador, esp);
            return true;
        }

        void Empezar(JuegoPago j, Fauna f, ControlJugador jugador, string especie)
        {
            juego = j; fauna = f; jug = jugador; esp = especie;
            botin = TABLA.TryGetValue(especie, out var b) ? b : POR_DEFECTO;
            dur = botin.segundos; t = 0; activa = true;
            jug.Bloqueado = true;
        }

        void Update()
        {
            if (tCartel > 0) tCartel -= Time.deltaTime;
            if (!activa) return;
            t += Time.deltaTime;
            // se agacha junto al cuerpo
            var an = jug != null && jug.Personaje != null ? jug.Personaje.Anim : null;
            if (an != null && an.HayClip("AgachadoReposo")) an.Reproducir("AgachadoReposo");
            if (t < dur) return;
            Terminar();
        }

        void Terminar()
        {
            activa = false; jug.Bloqueado = false;
            // se saca del mundo el cuerpo más cercano (el mismo que se estaba mirando)
            fauna.CadaverCerca(jug.transform.position, 2.6f, out _, true);
            var partes = new List<string>();
            foreach (var (id, n) in botin.cosas)
            {
                int dado = 0;
                var ficha = Catalogo.Buscar(id);
                for (int k = n; k >= 1 && dado == 0; k--) if (Partida.Entra(ficha, k)) { Partida.Dar(ficha, k); dado = k; }   // lo que no entra, se deja
                if (dado > 0) partes.Add("+" + dado + " " + Nombre(id, dado));
                if (dado < n) partes.Add("(dejás " + (n - dado) + " " + Nombre(id, n - dado) + ": no entra)");
            }
            cartel = partes.Count > 0 ? "Faenaste el " + botin.nombre + ": " + string.Join(", ", partes) : "No sacaste nada del " + botin.nombre + ".";
            tCartel = 4f;
            if (juego != null) juego.Decir(cartel);
        }

        static string Nombre(string id, int n)
        {
            var o = Catalogo.Buscar(id);
            string nombre = o != null ? o.nombre.ToLower() : id;
            return nombre;
        }

        [System.NonSerialized] GUIStyle sTexto;
        void OnGUI()
        {
            if (sTexto == null) sTexto = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold };
            if (activa)
            {
                float w = 260, x = Screen.width / 2f - w / 2, y = Screen.height * 0.72f;
                GUI.color = new Color(0, 0, 0, 0.65f); GUI.DrawTexture(new Rect(x - 2, y - 2, w + 4, 16), Texture2D.whiteTexture);
                GUI.color = new Color(0.75f, 0.2f, 0.15f); GUI.DrawTexture(new Rect(x, y, w * Mathf.Clamp01(t / dur), 12), Texture2D.whiteTexture);
                GUI.color = Color.white; GUI.Label(new Rect(x - 40, y - 30, w + 80, 26), "Faenando el " + botin.nombre + "…", sTexto);
                return;
            }
            // aviso de que se puede faenar
            if (fauna == null) fauna = FindAnyObjectByType<Fauna>();
            if (jug == null) jug = FindAnyObjectByType<ControlJugador>();
            if (fauna != null && jug != null && !jug.Bloqueado && fauna.CadaverCerca(jug.transform.position, 2.4f, out var cerca))
            {
                var b = TABLA.TryGetValue(cerca, out var bb) ? bb : POR_DEFECTO;
                GUI.color = Color.white; GUI.Label(new Rect(Screen.width / 2f - 150, Screen.height * 0.72f, 300, 26), (Partida.Cantidad("cuchillo") > 0 ? "E: faenar el " + b.nombre : "Necesitás un cuchillo para faenar"), sTexto);
            }
        }
    }
}
