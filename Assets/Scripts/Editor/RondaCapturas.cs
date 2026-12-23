using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Recorre los lugares del mundo en Play y saca una foto de juego y otra de cerca en cada uno, siempre con la misma cámara y la misma hora,
    /// para comparar el antes y el después de un cambio de arte. Guarda en Library/CapturasMCP/ronda. No toca la escena.
    /// </summary>
    static class RondaCapturas
    {
        const string DIR = "Library/CapturasMCP/ronda/";
        struct Toma { public string nombre; public Vector3 lugar, camara, mira; public float fov, hora, lluvia; public bool soloJuego; }

        // lugar: x, z del jugador; la cámara y el punto al que mira son relativos al suelo de ese lugar
        static readonly Toma[] PAGO =
        {
            T("posta", 547, -62, 14, 5, -13, 0, 2, 16), T("estancia", -850, 430, 15, 6, -17, 0, 2, 12), T("peones", -1007, 283, 2, 3, -9, 0, 1.6f, 8),
            T("fortin", -1478, 45, 16, 7, -17, 0, 2, 12), T("baqueano", -1056, -662, 4, 3, -8, 0, 1.6f, 8), T("casiana", -425, 686, 1, 2.4f, -5, 0, 1.6f, 8), T("tolderia", -650, -1118, 14, 5, -13, 0, 1.5f, 14),
        };
        static readonly Toma[] CIUDAD = { T("plaza", 0, 0, 16, 6, -18, 0, 3, 14), T("calle", 186, 30, 1, 2.4f, -9, -1, 3, 20), T("catedral", 38, 27, -14, 3, -10, 30, 8, 2, 60) };

        static Toma T(string n, float x, float z, float cx, float cy, float cz, float mx, float my, float mz, float fov = 50) => new Toma { nombre = n, lugar = new Vector3(x, 0, z), camara = new Vector3(cx, cy, cz), mira = new Vector3(mx, my, mz), fov = fov };

        static List<Toma> cola; static int paso; static double hasta;

        [MenuItem("Argentina 1860/Muestras/Ronda de capturas (en Play)")]
        static void Correr()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Ronda] Entrá en Play primero."); return; }
            Directory.CreateDirectory(DIR); File.Delete(DIR + "lista.txt");
            var ll = Object.FindAnyObjectByType<LlegadaP1>(); if (ll != null) ll.Saltear();
            var ju = Object.FindAnyObjectByType<JuegoPago>(); if (ju != null) ju.enabled = false;
            var a = Object.FindAnyObjectByType<Ambiente>(); if (a != null) { a.hora = 10; a.detenerHora = true; a.climaAutomatico = false; }
            cola = new List<Toma>(Object.FindAnyObjectByType<Ciudad>() != null ? CIUDAD : PAGO); paso = 0;
            if (Ciudad.Instancia != null && Ciudad.Instancia.Campo != null)      // una calle despejada cerca de la plaza
            {
                var c = Ciudad.Instancia.Campo; bool ok = false;
                for (int x = 70; x < 260 && !ok; x += 2) for (int z = -90; z < 90 && !ok; z += 6)
                {
                    bool l = true; for (int q = -4; q <= 9 && l; q++) l = c.Libre(x, z - q * 2) && c.Libre(x + 3, z - q * 2);
                    if (l && (!c.Libre(x + 12, z) || !c.Libre(x - 12, z))) { ok = true; cola[1] = T("calle", x + 1, -z, 1, 2.6f, -8, -0.5f, 2.6f, 14, 60); }
                }
            }
            var pu = Object.FindAnyObjectByType<Pulperia>(); if (pu != null) cola.Insert(0, T("pulperia", pu.transform.position.x + 3, pu.transform.position.z - 11, 10, 4, -9, 0, 1.6f, 9)); hasta = EditorApplication.timeSinceStartup + 1;
            EditorApplication.update -= Seguir; EditorApplication.update += Seguir;
        }

        /// La pulpería al alba, con lluvia, de noche y por dentro: para revisar que la luz ande bien siempre.
        [MenuItem("Argentina 1860/Muestras/Ronda de horas y clima (en Play)")]
        static void Horas()
        {
            Correr(); if (cola == null) return;
            var pu = Object.FindAnyObjectByType<Pulperia>(); if (pu == null) return;
            var a = Object.FindAnyObjectByType<Ambiente>(); var p = pu.transform.position; cola.Clear();
            foreach (var (n, h, ll) in new[] { ("alba", 6.6f, 0f), ("lluvia", 14f, 0.9f), ("tarde", 17.4f, 0f), ("noche", 22f, 0f) })
            {
                var t = T(n, p.x + 3, p.z - 11, 10, 4, -9, 0, 1.6f, 9); t.hora = h; t.lluvia = ll; cola.Add(t);
            }
            Fogon fo = null; foreach (var f in Object.FindObjectsByType<Fogon>()) if (fo == null || (f.transform.position - p).sqrMagnitude < (fo.transform.position - p).sqrMagnitude) fo = f;
            if (fo != null) { var q = fo.transform.position; var t = T("fuego", q.x - 3, q.z - 3, 5, 1.9f, 0.5f, 3, 0.5f, 3, 42); t.hora = 20.5f; cola.Add(t); }
            var d = T("interior", p.x, p.z, 0, 0, 0, 0, 0, 0); d.lugar = pu.transform.TransformPoint(new Vector3(0, 0, 0.6f)); d.hora = 11; d.soloJuego = true; cola.Add(d);
        }

        // ---------- retratos ----------
        static List<Transform> gente; static int cual; static bool sacada;

        [MenuItem("Argentina 1860/Muestras/Retratos de la gente (en Play)")]
        static void Gente()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Ronda] Entrá en Play primero."); return; }
            Directory.CreateDirectory(DIR + "gente"); File.Delete(DIR + "gente/lista.txt");
            var ll = Object.FindAnyObjectByType<LlegadaP1>(); if (ll != null) ll.Saltear();
            var a = Object.FindAnyObjectByType<Ambiente>(); if (a != null) { a.hora = 10; a.detenerHora = true; a.climaAutomatico = false; }
            gente = new List<Transform>(); cual = 0; sacada = false; hasta = 0;
            foreach (var n in Object.FindObjectsByType<NPC>()) gente.Add(n.transform);
            var ju = Object.FindAnyObjectByType<ControlJugador>(); if (ju != null) gente.Add(ju.transform);
            int tr = 0; foreach (var m in Object.FindObjectsByType<ModeloPersonaje>()) if ((m.name.StartsWith("transeúnte") || m.name.Contains("toldería")) && tr++ < 16) gente.Add(m.transform);
            EditorApplication.update -= Retratar; EditorApplication.update += Retratar;
        }

        static void Retratar()
        {
            if (!Application.isPlaying) { EditorApplication.update -= Retratar; return; }
            if (EditorApplication.timeSinceStartup < hasta) return;
            var k = Object.FindAnyObjectByType<CamaraIsometrica>(); var j = Object.FindAnyObjectByType<ControlJugador>();
            if (cual >= gente.Count) { EditorApplication.update -= Retratar; if (k != null) k.PoseForzada = null; File.WriteAllText(DIR + "gente/lista.txt", "OK"); return; }
            var t = gente[cual]; if (t == null) { cual++; return; }
            if (!sacada)
            {
                var cc = j.GetComponent<CharacterController>();
                if (t != j.transform) { if (cc != null) cc.enabled = false; j.transform.position = t.position - t.forward * 5 + Vector3.up * 0.3f; if (cc != null) cc.enabled = true; }
                var frente = t.forward; var mp = t.GetComponentInChildren<ModeloPersonaje>(); if (mp != null) frente = mp.transform.forward;
                k.PoseForzada = (t.position + frente * 2.6f + Vector3.Cross(Vector3.up, frente) * 0.9f + Vector3.up * 1.5f, t.position + Vector3.up * 0.95f, 44);
                hasta = EditorApplication.timeSinceStartup + 0.7; sacada = true; return;
            }
            string n = t.GetComponent<NPC>() != null && t.GetComponentInChildren<ModeloPersonaje>() is ModeloPersonaje q && q.ficha != null ? q.ficha.name : t.name;
            ScreenCapture.CaptureScreenshot(DIR + "gente/" + cual.ToString("00") + "_" + n.Replace(" ", "_") + ".png");
            hasta = EditorApplication.timeSinceStartup + 0.25; sacada = false; cual++;
        }

        static void Seguir()
        {
            if (!Application.isPlaying || cola == null) { EditorApplication.update -= Seguir; return; }
            if (EditorApplication.timeSinceStartup < hasta) return;
            int i = paso / 4;
            var k = Object.FindAnyObjectByType<CamaraIsometrica>(); var j = Object.FindAnyObjectByType<ControlJugador>();
            if (i >= cola.Count) { EditorApplication.update -= Seguir; if (k != null) k.PoseForzada = null; File.WriteAllText(DIR + "lista.txt", "OK"); Debug.Log("[Ronda] Lista."); return; }
            var t = cola[i]; float y = Terreno.Altura(t.lugar); var b = new Vector3(t.lugar.x, y, t.lugar.z);
            switch (paso % 4)
            {
                case 0:
                    var am = Object.FindAnyObjectByType<Ambiente>(); if (am != null && t.hora > 0) { am.hora = t.hora; am.tiempo = t.lluvia > 0 ? Ambiente.Tiempo.Tormenta : Ambiente.Tiempo.Despejado; am.lluvia = t.lluvia; am.nubosidad = t.lluvia > 0 ? 0.95f : 0.35f; }
                    var cc = j.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
                    j.transform.position = b + Vector3.up * 0.3f; if (cc != null) cc.enabled = true;
                    k.PoseForzada = null; k.Ubicar(); hasta = EditorApplication.timeSinceStartup + 1.6; break;
                case 1: ScreenCapture.CaptureScreenshot(DIR + t.nombre + "_juego.png"); hasta = EditorApplication.timeSinceStartup + 0.4; break;
                case 2: if (t.soloJuego) { paso += 2; return; } k.PoseForzada = (b + t.camara, b + t.mira, t.fov); hasta = EditorApplication.timeSinceStartup + 0.9; break;
                case 3: ScreenCapture.CaptureScreenshot(DIR + t.nombre + "_cerca.png"); hasta = EditorApplication.timeSinceStartup + 0.4; break;
            }
            paso++;
        }
    }
}
