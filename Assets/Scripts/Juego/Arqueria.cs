using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Arco y flecha del jugador. B saca o guarda el arco (en la mano izquierda). Con el arco en mano, F (o el botón norte del joystick) hace
    /// toda la secuencia: sacar flecha, tensar, soltar. La flecha vuela en arco y se clava donde cae. Sin mouse.
    /// El arco, la cuerda, las flechas y el carcaj los arma ArcoCampo.
    /// </summary>
    public class Arqueria : MonoBehaviour
    {
        const float LARGO_FLECHA = ArcoCampo.LARGO_FLECHA, VEL_FLECHA = 32f;
        /// Momento del clip de disparo (0 a 1) con el brazo extendido: ahí se mide cómo queda agarrado el arco.
        const float PUNTO_APUNTA = 0.7f;

        ControlJugador jug; Transform mano;
        ArcoCampo arco; bool tieneArco;
        enum Fase { Libre, Cargando, Disparando }
        Fase fase = Fase.Libre; float tFase; bool soltada, tensada;
        readonly List<Flecha> vuelo = new List<Flecha>();
        class Flecha { public Transform t; public Vector3 v; public float vida; public bool clavada; }

        public bool ArcoEnMano => tieneArco;
        public bool Ocupado => fase != Fase.Libre;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            var j = FindAnyObjectByType<ControlJugador>();
            if (j != null && j.GetComponent<Arqueria>() == null) j.gameObject.AddComponent<Arqueria>();
        }

        void Awake() { jug = GetComponent<ControlJugador>(); }

        static Transform Buscar(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        void SacarArco()
        {
            var anim = jug.Personaje != null ? jug.Personaje.Anim : null;
            if (arco == null)
            {
                mano = anim != null ? Buscar(transform, "Hand_R") : null;
                var manoCuerda = Buscar(transform, "Hand_L");
                if (mano == null || manoCuerda == null) { Debug.LogWarning("[Arco] faltan los huesos de las manos"); return; }
                anim.Muestrear("ArcoDisparar", anim.DuracionClip("ArcoDisparar") * PUNTO_APUNTA);
                arco = ArcoCampo.Crear(transform, mano, manoCuerda, Buscar(transform, "Chest"));
                if (arco == null) return;
                anim.Muestrear("Reposo", 0f);
                arco.PonerCarcaj(transform);
            }
            arco.gameObject.SetActive(true);
            anim.EmpunaArco = true; tieneArco = true;
        }

        void GuardarArco()
        {
            if (arco != null) arco.gameObject.SetActive(false);
            if (jug.Personaje != null && jug.Personaje.Anim != null) { jug.Personaje.Anim.EmpunaArco = false; jug.Personaje.Anim.TensaArco = false; }
            tieneArco = false;
        }

        /// Empieza un tiro (lo mismo que apretar F con el arco en la mano).
        public bool Disparar()
        {
            if (!tieneArco || fase != Fase.Libre) return false;
            fase = Fase.Disparando; tFase = 0; soltada = false; tensada = false; return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var kb = Keyboard.current; var gp = Gamepad.current;
            if (!jug.Bloqueado && fase == Fase.Libre)
            {
                if (kb != null && kb.bKey.wasPressedThisFrame) { if (tieneArco) GuardarArco(); else if (Partida.Cantidad("arco") > 0) SacarArco(); else FindAnyObjectByType<JuegoPago>()?.Decir("No tenés arco. Se compra en la pulpería."); }
                bool tira = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);
                if (tira) Disparar();
            }
            var anim = jug.Personaje != null ? jug.Personaje.Anim : null;
            if (fase != Fase.Libre && anim != null)
            {
                jug.AnimaOtro = true; jug.SoloGirar = true;
                tFase += dt;
                if (fase == Fase.Cargando)
                {
                    float dur = Mathf.Max(0.3f, anim.DuracionClip("ArcoCargar"));
                    anim.Reproducir("ArcoCargar");
                    if (tFase >= dur) { fase = Fase.Disparando; tFase = 0; }
                }
                else
                {
                    float dur = Mathf.Max(0.3f, anim.DuracionClip("ArcoDisparar"));
                    anim.Reproducir("ArcoDisparar");
                    anim.TensaArco = tFase > dur * 0.14f && tFase < dur * ArcoCampo.SUELTA;
                    if (arco != null) arco.avance = tFase / dur;
                    if (!tensada && tFase >= dur * 0.45f) { tensada = true; Sonido.Tocar("tensar", transform.position, 0.8f); }
                    if (!soltada && tFase >= dur * ArcoCampo.SUELTA) { soltada = true; Soltar(); }
                    if (tFase >= dur) { fase = Fase.Libre; jug.AnimaOtro = false; jug.SoloGirar = false; }
                }
            }
            else if (fase != Fase.Libre) { fase = Fase.Libre; jug.AnimaOtro = false; jug.SoloGirar = false; }
            if (fase == Fase.Libre) { if (arco != null) arco.avance = -1f; if (anim != null) anim.TensaArco = false; }
            MoverFlechas(dt);
        }

        void Soltar()
        {
            Sucesos.Avisar(TipoSuceso.Amago, transform.position, transform.position);
            var t = ArcoCampo.CrearFlecha("flecha");
            // sale de donde estaba apoyada en el arco
            Vector3 origen = arco != null ? arco.Flecha.position : transform.position + Vector3.up * 1.4f;
            // apunta al frente con un poco de elevación para compensar la caída
            var dir = (transform.forward + Vector3.up * 0.06f).normalized;
            if (AyudaPunteria(origen, out var corregida)) dir = corregida;
            t.SetPositionAndRotation(origen, Quaternion.LookRotation(dir));
            Sonido.Tocar("soltar", origen, 0.8f);
            vuelo.Add(new Flecha { t = t, v = dir * VEL_FLECHA, vida = 0 });
        }

        /// Ayuda de puntería: si hay un blanco vivo (persona o animal) casi justo adelante, la flecha sale hacia él (compensando la caída) en vez de
        /// pasar de largo. No apunta sola: el blanco tiene que estar dentro de un cono angosto frente al personaje.
        const float CONO_AYUDA = 9f, ALCANCE_AYUDA = 40f;
        bool AyudaPunteria(Vector3 origen, out Vector3 dir)
        {
            dir = transform.forward;
            Vector3 mejor = Vector3.zero; float mejorAng = CONO_AYUDA; bool hay = false;
            var fwd = new Vector3(transform.forward.x, 0, transform.forward.z).normalized;
            void Probar(Vector3 pecho)
            {
                var d = pecho - origen;
                float dist = d.magnitude;
                if (dist < 1.5f || dist > ALCANCE_AYUDA) return;
                var plano = new Vector3(d.x, 0, d.z).normalized;
                float ang = Vector3.Angle(fwd, plano);   // solo cuenta el giro a los costados: la altura se corrige sola
                if (ang < mejorAng) { mejorAng = ang; mejor = pecho; hay = true; }
            }
            // primero los rivales de una pelea; si no hay ninguno adelante, gente y animales
            foreach (var l in Luchador.Todos)
                if (l != null && !l.esJugador && !l.Muerto) Probar(l.transform.position + Vector3.up * 1.25f);
            bool hayRival = hay;
            if (!hay) foreach (var n in FindObjectsByType<NPC>())
                if (n != null && !n.Muerto && n.transform != transform) Probar(n.transform.position + Vector3.up * 1.25f * n.Modelo.Escala);
            var fauna = FindAnyObjectByType<Fauna>();
            if (fauna != null && !hayRival) foreach (var p in fauna.BlancosVivos()) Probar(p);
            if (!hay) return false;
            // apunta al pecho y sube lo que la flecha va a caer en el camino
            float dst = Vector3.Distance(origen, mejor);
            float caida = 0.5f * 9.8f * Mathf.Pow(dst / VEL_FLECHA, 2);
            dir = (mejor + Vector3.up * caida - origen).normalized;
            return true;
        }

        void MoverFlechas(float dt)
        {
            for (int i = vuelo.Count - 1; i >= 0; i--)
            {
                var f = vuelo[i];
                if (f.t == null) { vuelo.RemoveAt(i); continue; }
                f.vida += dt;
                if (f.clavada) { if (f.vida > 25f) { Destroy(f.t.gameObject); vuelo.RemoveAt(i); } continue; }
                f.v += Vector3.down * 9.8f * dt;
                var p = f.t.position + f.v * dt;
                float suelo = Terreno.Altura(p);
                if (DanioActivo && f.vida > 0.03f && Impacto(f.t.position, p, f.v.normalized, out var victima, out var punto))
                {
                    // queda incrustada en el cuerpo (la punta adentro) y pegada al hueso más cercano, así acompaña la caída
                    f.clavada = true; f.vida = 0; Sonido.Tocar("tajo", punto, 0.8f);
                    var dirV = f.v.normalized;
                    f.t.position = punto + dirV * (0.33f - LARGO_FLECHA * 0.5f);   // la punta entra en el cuerpo; el resto asoma por detrás
                    Transform hueso = victima; float mejorD = float.MaxValue;
                    foreach (var h in victima.GetComponentsInChildren<Transform>())
                    {
                        float dd = (h.position - punto).sqrMagnitude;
                        if (dd < mejorD) { mejorD = dd; hueso = h; }
                    }
                    f.t.SetParent(hueso, true);
                    continue;
                }
                if (p.y <= suelo + 0.02f)
                {
                    // queda clavada de punta, con el resto afuera
                    Sonido.Tocar("flecha", p, 0.6f);
                    p.y = suelo; p -= f.v.normalized * (LARGO_FLECHA * 0.5f - 0.12f); f.clavada = true; f.vida = 0;
                }
                f.t.rotation = Quaternion.LookRotation(f.v);   // la flecha acompaña la curva del vuelo
                f.t.position = p;
            }
        }

        /// Las flechas hacen daño: matan animales y personajes (NPC). Se puede apagar desde afuera (por ejemplo en misiones donde nadie debe morir).
        public static bool DanioActivo = true;
        const float RADIO_CUERPO = 0.35f, ALTO_CUERPO = 1.7f;

        /// ¿La flecha, en su tramo de a a b, toca a alguien? Si sí, lo mata y devuelve su transform.
        bool Impacto(Vector3 a, Vector3 b, Vector3 dir, out Transform victima, out Vector3 punto)
        {
            victima = null; punto = b;
            foreach (var n in FindObjectsByType<NPC>())
            {
                if (n == null || n.Muerto) continue;
                var pie = n.transform.position;
                float alto = ALTO_CUERPO * n.Modelo.Escala;
                for (int i = 0; i <= 4; i++)
                {
                    var p = Vector3.Lerp(a, b, i / 4f);
                    if (new Vector2(p.x - pie.x, p.z - pie.z).magnitude > RADIO_CUERPO || p.y < pie.y || p.y > pie.y + alto) continue;
                    n.Herir(dir, p);
                    victima = n.transform; punto = p;
                    return true;
                }
            }
            // los peleadores (enemigos del combate): el flechazo les saca vida y no se puede bloquear
            foreach (var lu in Luchador.Todos)
            {
                if (lu == null || lu.esJugador || lu.Muerto) continue;
                var pie = lu.transform.position;
                for (int i = 0; i <= 4; i++)
                {
                    var p = Vector3.Lerp(a, b, i / 4f);
                    if (new Vector2(p.x - pie.x, p.z - pie.z).magnitude > RADIO_CUERPO || p.y < pie.y || p.y > pie.y + ALTO_CUERPO) continue;
                    lu.Flechazo(dir, p, 22f);
                    victima = lu.transform; punto = p;
                    return true;
                }
            }
            var fauna = FindAnyObjectByType<Fauna>();
            if (fauna != null) { victima = fauna.Flechazo(a, b, dir, out punto); if (victima != null) return true; }
            return false;
        }

        void OnDestroy() { foreach (var f in vuelo) if (f.t != null) Destroy(f.t.gameObject); if (arco != null) Destroy(arco); }
    }
}
