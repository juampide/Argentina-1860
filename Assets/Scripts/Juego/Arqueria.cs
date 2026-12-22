using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Arco y flecha del jugador. B saca o guarda el arco (en la mano izquierda). Con el arco en mano, F (o el botón norte del joystick) hace
    /// toda la secuencia: sacar flecha, tensar, soltar. La flecha vuela en arco y se clava donde cae. Sin mouse.
    /// Modelos en Resources/Faena: Arco (Quaternius CC0) y Flecha (KayKit CC0).
    /// </summary>
    public class Arqueria : MonoBehaviour
    {
        const float LARGO_ARCO = 1.15f, LARGO_FLECHA = 0.75f, VEL_FLECHA = 32f;
        /// Qué parte del clip de disparo pasa cuando suelta la flecha (0 a 1). Ajustar mirando el juego.
        const float PUNTO_SUELTA = 0.8f, PUNTO_APUNTA = 0.6f;
        /// El vientre del arco mira hacia el blanco (1) o hacia el cuerpo (-1).
        const float SENTIDO_ARCO = 1f;
        /// La punta de la flecha está del lado + (1) o - (-1) de su eje largo.
        const float SENTIDO_FLECHA = 1f;

        ControlJugador jug; Transform mano;
        GameObject arco; Quaternion rotArcoLocal = Quaternion.identity; bool tieneArco;
        enum Fase { Libre, Cargando, Disparando }
        Fase fase = Fase.Libre; float tFase; bool soltada;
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

        static void Lit(GameObject go, Color? forzar)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; var nuevos = new Material[ms.Length];
                for (int i = 0; i < ms.Length; i++)
                {
                    var c = new Color(0.45f, 0.3f, 0.18f);
                    if (ms[i] != null) { if (ms[i].HasProperty("_BaseColor")) c = ms[i].GetColor("_BaseColor"); else if (ms[i].HasProperty("_Color")) c = ms[i].GetColor("_Color"); }
                    if (forzar.HasValue) c = forzar.Value;
                    c.a = 1f;
                    var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
                    m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_Cull", 0f);
                    nuevos[i] = m;
                }
                r.sharedMaterials = nuevos;
            }
        }

        /// Ejes locales de la malla ordenados de mayor a menor tamaño (largo, ancho, grueso) y sus direcciones.
        static void Ejes(GameObject go, out Vector3 largo, out Vector3 medio, out float tam)
        {
            var mf = go.GetComponentInChildren<MeshFilter>();
            var sm = go.GetComponentInChildren<SkinnedMeshRenderer>();
            Bounds b = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : sm != null ? sm.sharedMesh.bounds : new Bounds(Vector3.zero, new Vector3(0.1f, 1f, 0.1f));
            Transform tr = mf != null ? mf.transform : sm != null ? sm.transform : go.transform;
            var s = b.size; int i0 = 0;
            for (int i = 1; i < 3; i++) if (s[i] > s[i0]) i0 = i;
            int i1 = -1;
            for (int i = 0; i < 3; i++) if (i != i0 && (i1 < 0 || s[i] > s[i1])) i1 = i;
            var d0 = Vector3.zero; d0[i0] = 1; var d1 = Vector3.zero; d1[i1] = 1;
            // a ejes del objeto raíz (por si la malla está rotada dentro del FBX)
            largo = go.transform.InverseTransformDirection(tr.TransformDirection(d0)).normalized;
            medio = go.transform.InverseTransformDirection(tr.TransformDirection(d1)).normalized;
            var ls = tr.lossyScale;
            tam = s[i0] * Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
        }

        void SacarArco()
        {
            if (arco != null) { arco.SetActive(true); tieneArco = true; return; }
            var prefab = Resources.Load<GameObject>("Faena/Arco");
            mano = jug.Personaje != null ? Buscar(transform, "Hand_R") : null;
            if (prefab == null || mano == null) { Debug.LogWarning("[Arco] falta el modelo o el hueso Hand_R"); return; }
            arco = Instantiate(prefab);
            arco.name = "arco";
            Lit(arco, null);
            Ejes(arco, out var largo, out var medio, out float tam);
            arco.transform.localScale = Vector3.one * (LARGO_ARCO / Mathf.Max(0.01f, tam));
            // orientación fija respecto del personaje: el largo del arco vertical, el vientre hacia el frente
            rotArcoLocal = Quaternion.LookRotation(medio * SENTIDO_ARCO, largo);
            // se mide en la pose de apuntar (brazo extendido): ahí el arco debe quedar parado y con el vientre al frente. Con esa posición relativa a la mano
            // el arco se agarra de verdad: queda hijo del hueso de la mano y gira con ella.
            var anim = jug.Personaje.Anim;
            if (anim != null) anim.Muestrear("ArcoDisparar", anim.DuracionClip("ArcoDisparar") * PUNTO_APUNTA);
            arco.transform.SetPositionAndRotation(mano.position, transform.rotation * Quaternion.Inverse(rotArcoLocal));
            arco.transform.SetParent(mano, true);
            tieneArco = true;
        }

        void GuardarArco() { if (arco != null) arco.SetActive(false); tieneArco = false; }

        void Update()
        {
            float dt = Time.deltaTime;
            var kb = Keyboard.current; var gp = Gamepad.current;
            if (!jug.Bloqueado && fase == Fase.Libre)
            {
                if (kb != null && kb.bKey.wasPressedThisFrame) { if (tieneArco) GuardarArco(); else if (Partida.Cantidad("arco") > 0) SacarArco(); else FindAnyObjectByType<JuegoPago>()?.Decir("No tenés arco. Se compra en la pulpería."); }
                bool tira = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);
                if (tira && tieneArco) { fase = Fase.Disparando; tFase = 0; soltada = false; }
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
                    if (!soltada && tFase >= dur * PUNTO_SUELTA) { soltada = true; Soltar(); }
                    if (tFase >= dur) { fase = Fase.Libre; jug.AnimaOtro = false; jug.SoloGirar = false; }
                }
            }
            else if (fase != Fase.Libre) { fase = Fase.Libre; jug.AnimaOtro = false; jug.SoloGirar = false; }
            MoverFlechas(dt);
        }

        void Soltar()
        {
            var prefab = Resources.Load<GameObject>("Faena/Flecha");
            if (prefab == null) return;
            var go = Instantiate(prefab);
            go.name = "flecha";
            Lit(go, null);
            Ejes(go, out var largo, out _, out float tam);
            go.transform.localScale = Vector3.one * (LARGO_FLECHA / Mathf.Max(0.01f, tam));
            Vector3 origen = arco != null ? arco.transform.position : (mano != null ? mano.position : transform.position + Vector3.up * 1.4f);
            origen += transform.forward * 0.3f;
            // apunta al frente con un poco de elevación para compensar la caída
            var dir = (transform.forward + Vector3.up * 0.06f).normalized;
            if (AyudaPunteria(origen, out var corregida)) dir = corregida;
            var f = new Flecha { t = go.transform, v = dir * VEL_FLECHA, vida = 0 };
            var punta = largo * SENTIDO_FLECHA;
            go.transform.position = origen;
            f.t.rotation = Quaternion.FromToRotation(go.transform.TransformDirection(punta), dir) * go.transform.rotation;
            vuelo.Add(f);
            ordenPunta = punta;
        }
        Vector3 ordenPunta;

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
            foreach (var n in FindObjectsByType<NPC>())
                if (n != null && !n.Muerto && n.transform != transform) Probar(n.transform.position + Vector3.up * 1.25f * n.Modelo.Escala);
            var fauna = FindAnyObjectByType<Fauna>();
            if (fauna != null) foreach (var p in fauna.BlancosVivos()) Probar(p);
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
                    f.clavada = true; f.vida = 0;
                    var dirV = f.v.normalized;
                    f.t.position = punto + dirV * (LARGO_FLECHA * 0.25f);   // la punta ya entró; el resto asoma por detrás
                    Transform hueso = victima; float mejorD = float.MaxValue;
                    foreach (var h in victima.GetComponentsInChildren<Transform>())
                    {
                        float dd = (h.position - punto).sqrMagnitude;
                        if (dd < mejorD) { mejorD = dd; hueso = h; }
                    }
                    f.t.SetParent(hueso, true);
                    continue;
                }
                if (p.y <= suelo + 0.02f) { p.y = suelo + 0.02f; f.clavada = true; f.vida = 0; }
                else
                {
                    // la flecha acompaña la curva del vuelo
                    var punta = f.t.TransformDirection(ordenPunta);
                    f.t.rotation = Quaternion.FromToRotation(punta, f.v.normalized) * f.t.rotation;
                }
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
