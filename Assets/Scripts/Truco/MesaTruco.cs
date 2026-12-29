using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// La mesa de truco de la pulpería: sienta a los cuatro timberos, que juegan entre ellos, y deja sumarse al Gallego a jugar
    /// mano a mano por plata. Las reglas están en PartidaTruco, el rival en RivalTruco y los textos en Timbero.
    /// Se instala sola al abrir un mundo que tenga Pulperia. Para jugar en otro lado: Ofrecer(npc, timbero) con cualquier NPC.
    /// </summary>
    public class MesaTruco : MonoBehaviour
    {
        public const int META = 15;
        public static readonly int[] APUESTAS = { 0, 2, 5, 10 };
        public static MesaTruco Instancia { get; private set; }

        enum Fase { Nada, Apostar, Jugando, Fin }
        Fase fase;
        /// Hay un panel o una partida abierta: el resto del juego espera.
        public static bool Ocupado => Instancia != null && Instancia.fase != Fase.Nada;
        /// La cámara está en la mesa.
        public static bool EnMesa => Instancia != null && Instancia.fase >= Fase.Jugando;

        // ---------- lo que dura toda la partida ----------
        static readonly Dictionary<string, (int resta, double hora)> bolsillos = new Dictionary<string, (int, double)>();
        static readonly HashSet<string> presentados = new HashSet<string>();
        public static void Reiniciar() { bolsillos.Clear(); presentados.Clear(); }

        /// Plata que le queda hoy a un timbero (la repone al día siguiente).
        public static int Bolsillo(Timbero t) => bolsillos.TryGetValue(t.id, out var b) && Partida.Horas - b.hora < 24 ? b.resta : t.bolsillo;

        class Sentado { public Timbero t; public NPC npc; public ActorTruco actor; public int silla; public bool parado; public float fase; }
        readonly List<Sentado> viejos = new List<Sentado>();
        // lugares alrededor de la mesa, en el sistema de la pulpería: 0 y 2 las sillas de las puntas, 1 y 3 los banquitos
        static readonly Vector3 CENTRO = new Vector3(7.3f, 0.047f, -1.1f);
        static readonly Vector3[] SILLAS = { new Vector3(0.93f, 0, 0), new Vector3(0, 0, 0.74f), new Vector3(-0.93f, 0, 0), new Vector3(0, 0, -0.74f) };

        Pulperia pulperia;
        JuegoPago juego; ControlJugador jug; CamaraIsometrica cam;
        readonly System.Random rnd = new System.Random();

        // la partida en curso
        PartidaTruco p; RivalTruco cabeza; Sentado rival;
        /// La partida abierta (para mirarla desde los tests). El jugador es el 0.
        public PartidaTruco Partido => p;
        int apuesta, cobro; bool preguntaIrse, enSilla;
        float espera, tNota; string nota, diceRival, diceYo; float tRival, tYo;
        Vector3 volverPos; Quaternion volverRot;
        float tJuego; int capaJug;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar()
        {
            Reiniciar();
            var go = new GameObject("Mesa de truco"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideInHierarchy;
            Instancia = go.AddComponent<MesaTruco>();
            Instancia.Armar();
            SceneManager.sceneLoaded -= AlCargar; SceneManager.sceneLoaded += AlCargar;
        }
        static void AlCargar(Scene e, LoadSceneMode m) { if (Instancia != null) Instancia.Armar(); }
        void OnDestroy() { SceneManager.sceneLoaded -= AlCargar; EdificioConInterior.CamaraAdentro = false; if (Instancia == this) Instancia = null; }

        // ---------- los cuatro viejos ----------
        void Armar()
        {
            fase = Fase.Nada; p = null; enSilla = false; EdificioConInterior.CamaraAdentro = false; viejos.Clear(); mesaCartas.Clear(); vuelos.Clear(); yo = null; seFueron = false; sentados = 0;
            pulperia = FindAnyObjectByType<Pulperia>(); juego = FindAnyObjectByType<JuegoPago>(); jug = FindAnyObjectByType<ControlJugador>(); cam = FindAnyObjectByType<CamaraIsometrica>();
            if (pulperia == null || juego == null) return;
            for (int i = 0; i < Timbero.Todos.Length; i++)
            {
                var t = Timbero.Todos[i];
                var ficha = Resources.Load<FichaPersonaje>("Fichas/Truco/" + t.id);
                if (ficha == null) { Debug.LogWarning("Falta la ficha del timbero " + t.id); continue; }
                var go = new GameObject("Timbero " + ficha.nombre); go.SetActive(false); go.layer = Mathf.Max(0, LayerMask.NameToLayer("Personaje"));
                var m = go.AddComponent<ModeloPersonaje>(); m.ficha = ficha; m.aspecto = ficha.aspecto;
                var cap = go.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.9f, 0); cap.radius = 0.35f; cap.height = 1.8f;
                var n = go.AddComponent<NPC>(); n.ControladoAfuera = true;
                // sentado es como un mueble: los que caminan lo rodean. Al levantarse deja libre el lugar
                var ob = go.AddComponent<UnityEngine.AI.NavMeshObstacle>(); ob.shape = UnityEngine.AI.NavMeshObstacleShape.Box; ob.center = new Vector3(0, 0.8f, 0); ob.size = new Vector3(0.6f, 1.6f, 0.6f); ob.carving = true;
                go.SetActive(true);
                var s = new Sentado { t = t, npc = n, silla = i, fase = i * 2.7f };
                s.actor = new ActorTruco(go.transform, t, () => n != null ? n.Modelo.Anim : null, () => n != null ? n.Modelo.Cara : null) { centro = () => Mesa + Vector3.up * ActorTruco.MESA };
                s.actor.otro = () => AQuienMira(s);
                viejos.Add(s); Ubicar(s); juego.Sumar(n);
            }
            foreach (int k in new[] { 1, 3 }) Banquito(k);
            DarATodos(); sinAdorno = false;
        }

        Vector3 Lugar(int silla, float afuera = 0) => pulperia.transform.TransformPoint(CENTRO + SILLAS[silla] + SILLAS[silla].normalized * afuera);
        Vector3 Mesa => pulperia.transform.TransformPoint(CENTRO);

        void Ubicar(Sentado s)
        {
            // el que cedió su silla mira la partida de pie, detrás y al costado
            var a = s.parado ? pulperia.transform.TransformPoint(CENTRO + new Vector3(-0.35f, 0, 1.35f)) : Lugar(s.silla);
            var d = Mesa - a; d.y = 0;
            s.npc.transform.SetPositionAndRotation(a, Quaternion.LookRotation(d));
            if (s.parado) { s.actor.Cortar(); s.actor.Vaciar(); s.npc.Modelo.Anim?.SoltarMesa(); }
        }

        void Banquito(int silla)
        {
            var go = new GameObject("banquito del truco"); go.transform.SetPositionAndRotation(Lugar(silla), pulperia.transform.rotation);
            var g = new Nodo("banquito"); const string mad = "#5a4028", pata = "#3a2a1c";
            g.Pieza(Geo.Caja(0.44f, 0.05f, 0.32f), mad, new Vector3(0, 0.45f, 0));
            foreach (var x in new[] { -0.17f, 0.17f }) foreach (var z in new[] { -0.11f, 0.11f }) g.Pieza(Geo.Caja(0.045f, 0.43f, 0.045f), pata, new Vector3(x, 0.215f, z));
            g.Instanciar(go.transform, m => m);
        }

        // ---------- naipes de verdad: en la mano, por el aire y en la mesa ----------
        static Material matNaipe;
        class Vuelo { public Transform c; public Vector3 a, b; public Quaternion ra, rb; public float t, dura, alto; public bool seVa, suena; }
        readonly List<GameObject> mesaCartas = new List<GameObject>(); readonly List<Vuelo> vuelos = new List<Vuelo>();
        ActorTruco yo;   // el Gallego sentado

        /// Un naipe con dorso y frente (indice en la lámina; -1: dorso de los dos lados). El frente mira a -Z y lo alto es +Y.
        static GameObject Naipe3D(int indice)
        {
            if (matNaipe == null)
            {
                matNaipe = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };
                matNaipe.SetTexture("_BaseMap", Atlas); matNaipe.SetFloat("_Smoothness", 0.12f); matNaipe.SetColor("_BaseColor", new Color(0.82f, 0.80f, 0.76f));
                matNaipe.SetFloat("_AlphaClip", 1); matNaipe.EnableKeyword("_ALPHATEST_ON"); matNaipe.SetFloat("_Cutoff", 0.5f);
            }
            const float w = 0.031f, h = 0.0485f, e = 0.0003f;
            var m = new Mesh { name = "naipe", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-w, -h, -e), new Vector3(w, -h, -e), new Vector3(-w, h, -e), new Vector3(w, h, -e), new Vector3(w, -h, e), new Vector3(-w, -h, e), new Vector3(w, h, e), new Vector3(-w, h, e) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 };
            var go = new GameObject("naipe"); go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = matNaipe; go.AddComponent<BorrarMalla>().malla = m;
            Frente(go, indice); return go;
        }
        class BorrarMalla : MonoBehaviour { public Mesh malla; void OnDestroy() { if (malla != null) Destroy(malla); } }
        static void Frente(GameObject c, int indice)
        {
            Vector2[] E(Rect u) => new[] { new Vector2(u.xMin, u.yMin), new Vector2(u.xMax, u.yMin), new Vector2(u.xMin, u.yMax), new Vector2(u.xMax, u.yMax) };
            var f = E(Uv(indice)); var d = E(Uv(-1)); c.GetComponent<MeshFilter>().sharedMesh.uv = new[] { f[0], f[1], f[2], f[3], d[0], d[1], d[2], d[3] };
        }

        void Dar(ActorTruco a, List<Naipe> l, bool seVen) { a.Vaciar(); for (int i = 0; i < 3; i++) { var c = Naipe3D(seVen && i < l.Count ? Indice(l[i]) : -1); c.transform.position = Mazo; a.cartas.Add(c); } }
        /// Los cuatro juegan entre ellos: cada uno con sus tres.
        void DarATodos() { turnoViejos = 0; foreach (var s in viejos) if (!s.parado) { Dar(s.actor, null, false); s.actor.Cortar(); } }
        Vector3 Mazo => pulperia.transform.TransformPoint(CENTRO + new Vector3(-0.02f, ActorTruco.MESA + 0.02f, 0.22f));

        /// La carta sale de la mano y cae en un lugar de la mesa (en el sistema de la mesa: x hacia el rival, z a la izquierda del jugador).
        void Volar(GameObject c, float x, float z, Vector3 arriba, bool bocaAbajo, float dura, float escala = 1, bool seVa = false)
        {
            var t = pulperia.transform; c.transform.SetParent(null); c.transform.localScale = Vector3.one * escala;
            var hacia = Quaternion.AngleAxis(((float)rnd.NextDouble() - 0.5f) * 12, Vector3.up) * t.TransformDirection(arriba);
            float y = ActorTruco.MESA + 0.004f + mesaCartas.Count * 0.0009f;
            vuelos.Add(new Vuelo { c = c.transform, a = c.transform.position, ra = c.transform.rotation, b = t.TransformPoint(CENTRO + new Vector3(x, y, z)), rb = Quaternion.LookRotation(bocaAbajo ? Vector3.up : Vector3.down, hacia), dura = dura, alto = seVa ? 0.02f : 0.035f, seVa = seVa, suena = !seVa });
            if (!seVa) mesaCartas.Add(c);
        }
        void Recoger() { foreach (var c in mesaCartas) if (c != null) { vuelos.RemoveAll(v => v.c == c.transform); Volar(c, -0.02f, 0.22f, Vector3.right, true, 0.28f, 1, true); } mesaCartas.Clear(); }
        void MoverVuelos(float dt)
        {
            for (int i = vuelos.Count - 1; i >= 0; i--)
            {
                var v = vuelos[i]; if (v.c == null) { vuelos.RemoveAt(i); continue; }
                v.t += dt / v.dura; float k = Mathf.Clamp01(v.t), s = 1 - (1 - k) * (1 - k);
                v.c.SetPositionAndRotation(Vector3.Lerp(v.a, v.b, s) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * v.alto), Quaternion.Slerp(v.ra, v.rb, Mathf.Min(1, k * 1.25f)));
                if (k < 1) continue;
                vuelos.RemoveAt(i); if (v.suena) Sonido.Tocar("naipe", Mesa, 0.8f); if (v.seVa) Destroy(v.c.gameObject);
            }
        }
        void Golpe(float vol) => Sonido.Tocar("naipe", Mesa, vol);

        /// La mesa del decorado trae naipes sueltos en blanco: con cartas de verdad encima sobran (copia de la malla, solo mientras se juega).
        bool sinAdorno; float tAdorno;
        void SacarNaipesDeAdorno()
        {
            // el interior no está en la escena guardada: FindObjectsByType no lo devuelve
            Transform mesa = null; foreach (var r in Resources.FindObjectsOfTypeAll<MeshFilter>()) if (r.name == "mesa_juego" && r.gameObject.scene.IsValid() && (r.transform.position - Mesa).sqrMagnitude < 9) mesa = r.transform;
            if (mesa == null) return;   // el interior todavía no se armó: se prueba de nuevo
            sinAdorno = true;
            var mf = mesa != null ? mesa.GetComponentInChildren<MeshFilter>() : null; if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            var m = Instantiate(mf.sharedMesh); m.name = mf.sharedMesh.name; m.hideFlags = HideFlags.DontSave; var vs = m.vertices;
            var padre = new int[vs.Length]; var lugar = new Dictionary<Vector3, int>();
            for (int i = 0; i < vs.Length; i++) { if (!lugar.TryGetValue(vs[i], out int k)) lugar[vs[i]] = k = i; padre[i] = k; }
            int Raiz(int i) { while (padre[i] != i) i = padre[i] = padre[padre[i]]; return i; }
            for (int s = 0; s < m.subMeshCount; s++) { var tr = m.GetTriangles(s); for (int i = 0; i < tr.Length; i += 3) { padre[Raiz(tr[i])] = Raiz(tr[i + 1]); padre[Raiz(tr[i + 1])] = Raiz(tr[i + 2]); } }
            var cajas = new Dictionary<int, Bounds>(); for (int i = 0; i < vs.Length; i++) { int q = Raiz(i); var w = mf.transform.TransformVector(vs[i]); if (cajas.TryGetValue(q, out var b)) { b.Encapsulate(w); cajas[q] = b; } else cajas[q] = new Bounds(w, Vector3.zero); }
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var tr = m.GetTriangles(s); var queda = new List<int>();
                for (int i = 0; i < tr.Length; i += 3) { var b = cajas[Raiz(tr[i])].size; if (b.y < 0.03f && Mathf.Max(b.x, b.z) > 0.05f && Mathf.Max(b.x, b.z) < 0.14f) continue; queda.Add(tr[i]); queda.Add(tr[i + 1]); queda.Add(tr[i + 2]); }
                m.SetTriangles(queda, s);
            }
            mf.sharedMesh = m;
            // el mazo, donde se recogen las cartas
            for (int i = 0; i < 14; i++) { var c = Naipe3D(-1); c.name = "mazo"; c.transform.SetParent(mf.transform.parent, true); c.transform.SetPositionAndRotation(Mazo + Vector3.up * (i * 0.0013f - 0.018f), Quaternion.LookRotation(Vector3.up, Quaternion.AngleAxis(20 + i % 3 * 1.5f, Vector3.up) * pulperia.transform.right)); }
        }

        /// Para pruebas y capturas: la actuación de un timbero por id ("" es el Gallego, sentado).
        public ActorTruco ActorDe(string id) => id == "" ? yo : viejos.Find(v => v.t.id == id)?.actor;

        // ---------- mirarse ----------
        int ultimo = 1; Sentado hablaViejo;
        Vector3 CabezaDe(Sentado s) => s.actor.PosCabeza + Vector3.up * 0.08f;
        Vector3 CabezaMia => enSilla && yo != null ? yo.PosCabeza + Vector3.up * 0.08f : jug.transform.position + Vector3.up * 1.6f;
        Vector3 AQuienMira(Sentado s)
        {
            if (EnMesa && rival != null)
            {
                if (s != rival) return ultimo == 1 ? CabezaDe(rival) : CabezaMia;
                return Camera.main != null ? Vector3.Lerp(CabezaMia, Camera.main.transform.position, 0.45f) : CabezaMia;   // casi a cámara: que se le lea la cara
            }
            if (hablaViejo != null && hablaViejo != s) return CabezaDe(hablaViejo);
            var f = viejos.Find(x => x.silla == (s.silla + 2) % 4); return f != null ? CabezaDe(f) : Mesa + Vector3.up;
        }

        void Animar(float dt)
        {
            MoverVuelos(dt); if (!sinAdorno && (tAdorno -= dt) <= 0) { tAdorno = 1.5f; SacarNaipesDeAdorno(); }
            if (jug == null || (jug.transform.position - Mesa).sqrMagnitude > 40 * 40) return;
            foreach (var s in viejos)
            {
                if (s.npc == null || s.npc.Muerto) { s.actor.Vaciar(); continue; }
                s.fase += dt;
                if (s.parado) { s.npc.Modelo.Anim?.Animar(s.fase, 0); continue; }
                s.actor.Actualizar(dt);
            }
            if (enSilla) { yo?.Actualizar(dt); MoverCamara(dt); }
        }

        // ---------- juegan entre ellos ----------
        int turnoViejos; float tTiro = 2;
        /// Cada tanto uno tira una carta, siguiendo la ronda; cuando se terminan, se recogen y se reparte.
        void RondaViejos(float dt)
        {
            if ((tTiro -= dt) > 0) return;
            tTiro = 2.2f + (float)rnd.NextDouble() * 3.2f;
            if (viejos.TrueForAll(v => v.actor.cartas.Count == 0)) { Recoger(); DarATodos(); foreach (var v in viejos) v.actor.Orejea(); Sonido.Tocar("barajar", Mesa, 0.5f); tTiro += 1.5f; return; }
            Sentado s = null; for (int i = 0; i < 4 && s == null; i++) { var c = viejos.Find(x => x.silla == turnoViejos % 4); turnoViejos++; if (c != null && c.npc != null && !c.npc.Muerto && c.actor.cartas.Count > 0) s = c; }
            if (s == null || s.actor.Actuando) return;
            var l = SILLAS[s.silla].normalized; int n = 3 - s.actor.cartas.Count; var costado = new Vector3(-l.z, 0, l.x);
            var pos = l * 0.17f + costado * ((n - 1) * 0.055f);
            s.actor.Tirar(rnd.Next(3), c => Frente(c, rnd.Next(40)), c => Volar(c, pos.x, pos.z, -l, false, 0.2f), s.t.id == "baldomero" ? 2 : s.t.id == "zenon" ? 0 : 1);
        }

        /// El gesto que acompaña lo que se dice en la mesa.
        void GestoPorTexto(Sentado s, string f)
        {
            string t = f.ToLowerInvariant(); if (s.actor.Actuando) return;
            if (t.Contains("no quiero")) s.actor.NoQuiere(); else if (t.Contains("quiero")) s.actor.Quiere(() => Golpe(0.3f)); else if (t.Contains("truco")) s.actor.CantaTruco(1, false, () => Golpe(0.5f));
            else if (t.Contains("envido")) s.actor.CantaEnvido(1, false, () => Golpe(0.3f)); else s.actor.MiraA();
        }

        float tCharla = 4; Sentado contesta; string respuesta; float tRespuesta;
        void EntreEllos(float dt)
        {
            if (fase != Fase.Nada || jug == null || viejos.Count < 2 || (jug.transform.position - Mesa).sqrMagnitude > 14 * 14) return;
            RondaViejos(dt);
            if (contesta != null && (tRespuesta -= dt) <= 0) { if (contesta.npc != null && !contesta.npc.Muerto) { contesta.npc.Decir(respuesta); contesta.npc.Modelo.Cara?.Hablar(respuesta); hablaViejo = contesta; GestoPorTexto(contesta, respuesta); } contesta = null; }
            if ((tCharla -= dt) > 0) return;
            tCharla = 9 + (float)rnd.NextDouble() * 11;
            var a = viejos[rnd.Next(viejos.Count)]; var b = viejos[(viejos.IndexOf(a) + 1 + rnd.Next(viejos.Count - 1)) % viejos.Count];
            if (a.npc == null || a.npc.Muerto || juego.EnDialogo) return;
            var c = Timbero.ENTRE_ELLOS[rnd.Next(Timbero.ENTRE_ELLOS.Length)];
            a.npc.Decir(c.a); a.npc.Modelo.Cara?.Hablar(c.a); hablaViejo = a; GestoPorTexto(a, c.a); foreach (var v in viejos) if (v != a) v.actor.MiraA(); contesta = b; respuesta = c.b; tRespuesta = 2.6f;
        }

        // ---------- sentarse a jugar ----------
        /// Lo que dice un timbero al hablarle; null si el personaje no es uno de ellos.
        public (string[] l, Action fin)? Dialogo(NPC n)
        {
            var s = viejos.Find(x => x.npc == n);
            if (s == null) return null;
            if (seFueron) return (new[] { "Cerró la pulpería, Gallego. Mañana hay revancha." }, null);
            if (Bolsillo(s.t) <= 0) return (s.t.seco, null);
            var l = presentados.Add(s.t.id) ? s.t.presentacion : s.t.espera;
            return (l, () => Ofrecer(s));
        }

        void Ofrecer(Sentado s) { rival = s; fase = Fase.Apostar; jug.Bloqueado = true; }

        public bool Puede(int monto) => rival != null && Partida.Monedas >= monto && Bolsillo(rival.t) >= monto;

        /// Arranca la partida por esta plata (0: por porotos).
        public bool Empezar(int monto)
        {
            if ((fase != Fase.Apostar && fase != Fase.Fin) || !Puede(monto)) return false;
            apuesta = monto; Partida.Monedas -= monto; cobro = 0;
            p = new PartidaTruco(META, rnd, rnd.Next(2)); cabeza = new RivalTruco(rival.t.audacia, rival.t.mentira, rival.t.paciencia, rnd);
            fase = Fase.Jugando; preguntaIrse = false; diceRival = diceYo = nota = null;
            if (!enSilla) Sentarse();
            Recoger(); RepartirNaipes();
            Nota(p.Mano == 0 ? "Reparte él: sos mano" : "Repartís vos: él es mano", 2.2f); espera = 1.6f;
            Sonido.Tocar("barajar", Mesa, 0.8f);
            return true;
        }

        void Sentarse()
        {
            enSilla = true; volverPos = jug.transform.position; volverRot = jug.transform.rotation;
            // el rival queda en la silla del fondo y el que estaba enfrente le deja la suya al Gallego
            var delFondo = viejos.Find(x => x.silla == 0); if (delFondo != rival) { delFondo.silla = rival.silla; rival.silla = 0; }
            foreach (var s in viejos) { s.parado = s.silla == 2; Ubicar(s); }
            var a = Lugar(2); var d = Mesa - a; d.y = 0;
            var cc = jug.GetComponent<CharacterController>(); cc.enabled = false;
            jug.transform.SetPositionAndRotation(a, Quaternion.LookRotation(d));
            capaJug = ArcoCampo.CapaDe(jug.transform); ArcoCampo.PonerCapa(jug.transform, 0);   // sin silueta mientras está sentado
            foreach (var s in viejos) { s.actor.Mirando = s != rival; if (s != rival) s.actor.Vaciar(); }   // los otros miran
            yo = new ActorTruco(jug.transform, null, () => jug.Personaje.Anim, () => jug.Personaje.Cara) { otro = () => CabezaDe(rival), centro = () => Mesa + Vector3.up * ActorTruco.MESA };
            jug.Bloqueado = true; jug.AnimaOtro = true; EdificioConInterior.CamaraAdentro = true;
            if (cam != null)
            {
                plano = Plano.Mesa; planoPos = PLANOS[0].pos; planoMira = PLANOS[0].mira; planoFov = PLANOS[0].fov; MoverCamara(0);
                cam.VistaForzada = cam.vista;   // que la Q y la R no giren la vista mientras se juega
            }
        }

        // ---------- cámara ----------
        // Está adentro de la ronda, a la altura de los ojos del Gallego: ninguna cabeza queda entre la cámara y la mesa.
        // Medidas en el sistema de la mesa (x hacia el rival, z a la izquierda), desde el piso.
        enum Plano { Mesa, Cara, Cartas }
        static readonly (Vector3 pos, Vector3 mira, float fov)[] PLANOS =
        {
            (new Vector3(-0.62f, 1.42f, -0.10f), new Vector3(0.50f, 0.92f, -0.03f), 50f),   // la mesa y el rival
            (new Vector3(-0.38f, 1.27f, -0.17f), new Vector3(0.80f, 1.08f, -0.01f), 40f),    // la cara, cuando canta o contesta
            (new Vector3(-0.50f, 1.55f, -0.10f), new Vector3(0.20f, 0.80f, -0.07f), 46f),   // las cartas tiradas
        };
        Plano plano; float tPlano, planoFov, vFov; Vector3 planoPos, planoMira, vPos, vMira;
        void Enfocar(Plano q, float seg) { plano = q; tPlano = seg; }
        void MoverCamara(float dt)
        {
            if (!enSilla || cam == null) return;
            if (tPlano > 0 && (tPlano -= dt) <= 0) plano = Plano.Mesa;
            if (fase == Fase.Fin) plano = Plano.Cara;
            var q = PLANOS[(int)plano];
            if (dt > 0) { planoPos = Vector3.SmoothDamp(planoPos, q.pos, ref vPos, 0.38f, 9, dt); planoMira = Vector3.SmoothDamp(planoMira, q.mira, ref vMira, 0.34f, 9, dt); planoFov = Mathf.SmoothDamp(planoFov, q.fov, ref vFov, 0.4f, 200, dt); }
            var t = pulperia.transform; cam.PoseForzada = (t.TransformPoint(CENTRO + planoPos), t.TransformPoint(CENTRO + planoMira), planoFov);
        }

        /// Se levanta de la mesa. Si la partida no terminó, pierde lo apostado.
        public void Levantarse()
        {
            if (fase == Fase.Jugando && apuesta > 0) { Guardar(Bolsillo(rival.t) + apuesta); juego.Decir($"Te levantaste a mitad de la partida: perdiste ${apuesta}."); }
            fase = Fase.Nada; p = null; preguntaIrse = false;
            foreach (var s in viejos) { s.parado = false; s.actor.Mirando = false; Ubicar(s); }
            Recoger(); DarATodos(); tTiro = 3; yo?.Vaciar(); yo = null;
            EdificioConInterior.CamaraAdentro = false;
            if (cam != null) { cam.PoseForzada = null; cam.VistaForzada = null; }
            if (enSilla)
            {
                enSilla = false; jug.Personaje.Anim?.SoltarMesa(); ArcoCampo.PonerCapa(jug.transform, capaJug); jug.transform.SetPositionAndRotation(volverPos, volverRot);
                jug.GetComponent<CharacterController>().enabled = true; jug.AnimaOtro = false;
            }
            jug.Bloqueado = false;
        }

        void Guardar(int resta) => bolsillos[rival.t.id] = (resta, bolsillos.TryGetValue(rival.t.id, out var b) && Partida.Horas - b.hora < 24 ? b.hora : Partida.Horas);

        // ---------- la partida ----------
        /// El jugador hace algo (también para tests). Devuelve false si no es su turno o no se puede.
        public bool Jugar(Jugada q, int carta = 0)
        {
            if (fase != Fase.Jugando || espera > 0 || p.LeToca != 0) return false;
            return Hacer(0, q, carta);
        }

        void RepartirNaipes()
        {
            Dar(yo, p.EnMano[0], true); Dar(rival.actor, null, false); rival.actor.Cortar(); yo.Cortar();
            // las cartas aparecen en las manos cuando el que reparte terminó
            var reparte = p.Mano == 0 ? rival.actor : yo; var recibe = p.Mano == 0 ? yo : rival.actor;
            var a = new List<GameObject>(yo.cartas); var b = new List<GameObject>(rival.actor.cartas); yo.cartas.Clear(); rival.actor.cartas.Clear();
            foreach (var c in a) c.SetActive(false); foreach (var c in b) c.SetActive(false);
            reparte.Reparte(k => { bool mia = (k % 2 == 0) == (recibe == yo); var c = (mia ? a : b)[k / 2]; if (c == null) return; c.SetActive(true); (mia ? yo : rival.actor).cartas.Add(c); Golpe(0.35f); if (k == 5) recibe.Orejea(); });
        }

        /// ¿Canta sin tener con qué? Decide si se le escapa una seña.
        bool Miente(bool envido) { if (envido) return p.TantosDe(1) < 25; int m = 0; foreach (var c in p.EnMano[1]) m = Mathf.Max(m, c.Fuerza); foreach (var c in p.Jugadas[1]) m = Mathf.Max(m, c.Fuerza); return m < 9; }

        /// El cuerpo de los dos acompaña cada jugada; los que miran, también.
        void Actuar(int j, Jugada q, int carta, bool envidoPedido)
        {
            ultimo = j; var a = j == 0 ? yo : rival.actor; var b = j == 0 ? rival.actor : yo; Action g = () => Golpe(1f), g2 = () => Golpe(0.45f); bool mal = j == 1 && Miente(envidoPedido);
            switch (q)
            {
                case Jugada.Carta:
                    var c = p.Jugadas[j][p.Jugadas[j].Count - 1]; int v = p.Jugadas[j].Count - 1, ind = Indice(c), otras = p.Jugadas[1 - j].Count;
                    int f = otras > v ? c.Fuerza > p.Jugadas[1 - j][v].Fuerza ? c.Fuerza >= 10 || a.t != null && a.t.gesto > 1 ? 2 : 1 : 0 : c.Fuerza >= 11 ? 2 : 1;
                    if (a.t != null && a.t.gesto < 0.5f && f == 2) f = 1;
                    a.Tirar(j == 0 ? carta : rnd.Next(3), x => Frente(x, ind), x => { if (x != null && pulperia != null) Volar(x, j == 1 ? 0.175f : 0.035f, 0.005f - v * 0.118f, Vector3.right, false, f == 2 ? 0.1f : 0.19f, 1.4f); if (f == 2) Golpe(1f); }, f);
                    break;
                case Jugada.Truco: a.CantaTruco(1, mal, g); b.LeCantan(true); break;
                case Jugada.Retruco: a.CantaTruco(2, mal, g); b.LeCantan(true); break;
                case Jugada.ValeCuatro: a.CantaTruco(3, mal, g); b.LeCantan(true); break;
                case Jugada.Envido: a.CantaEnvido(1, mal, g2); b.LeCantan(false); break;
                case Jugada.RealEnvido: a.CantaEnvido(2, mal, g2); b.LeCantan(false); break;
                case Jugada.FaltaEnvido: a.CantaEnvido(3, mal, g); b.LeCantan(true); break;
                case Jugada.Quiero: a.Quiere(g2); break;
                case Jugada.NoQuiero: a.NoQuiere(); break;
                case Jugada.Mazo: a.AlMazo(x => { if (x != null && pulperia != null) Volar(x, (j == 1 ? 0.24f : -0.26f), 0.02f - (float)rnd.NextDouble() * 0.07f, Vector3.right, true, 0.25f); }); break;
            }
            if (q == Jugada.Carta) Enfocar(Plano.Cartas, 1.3f); else Enfocar(Plano.Cara, j == 1 ? 2.6f : 2.2f);
            if (q != Jugada.Carta) foreach (var s in viejos) if (s != rival && !s.parado) s.actor.MiraA();
        }
        float tRemate = -1;   // la reacción a ganar o perder la mano llega después de la última carta

        bool Hacer(int j, Jugada q, int carta)
        {
            bool primero = p.TrucoPendiente && (q == Jugada.Envido || q == Jugada.RealEnvido || q == Jugada.FaltaEnvido), hubo = p.EnvidoHecho;
            bool esEnvido = q == Jugada.Envido || q == Jugada.RealEnvido || q == Jugada.FaltaEnvido;
            if (!p.Hacer(j, q, carta)) return false;
            Actuar(j, q, carta, esEnvido);
            string canto = j == 1 ? rival.t.Canto(q, rnd) : q == Jugada.Carta ? null : Nombre(q) + ".";
            if (q == Jugada.Mazo) canto = "Me voy al mazo.";
            if (primero && canto != null) canto = "El envido está primero. " + canto;
            if (canto != null) Decir(j, canto);
            espera = canto != null ? j == 1 ? 1.5f : 1.3f : 1.15f;
            if (!hubo && p.EnvidoHecho)
            {
                if (q == Jugada.Quiero)
                {
                    // canta primero la mano; el otro dice los suyos solo si son mejores
                    int m = p.Mano, pie = 1 - m;
                    Decir(m, (j == m ? canto + " " : "") + p.Cantado[m] + ".");
                    Decir(pie, (j == pie ? canto + " " : "") + (p.Cantado[pie] >= 0 ? p.Cantado[pie] + " son mejores." : "Son buenas."));
                }
                Nota((p.GanadorEnvido == 0 ? "El envido es tuyo: " : $"El envido es de {Corto}: ") + Tantos(p.PuntosEnvido), 3f); espera = 2.8f;
            }
            if (p.ManoTerminada && p.Ganador < 0)
            {
                Nota((p.GanadorMano == 0 ? "Te llevás la mano" : $"La mano es de {Corto}"), 3f); espera = 3.2f; tRemate = q == Jugada.Mazo || q == Jugada.NoQuiero ? 1.7f : 1.2f;
            }
            if (p.Ganador >= 0) { espera = 2.2f; tRemate = -1; }
            return true;
        }

        void Turno(float dt)
        {
            if (tRival > 0 && (tRival -= dt) <= 0) diceRival = null;
            if (tYo > 0 && (tYo -= dt) <= 0) diceYo = null;
            if (tNota > 0 && (tNota -= dt) <= 0) nota = null;
            if (fase != Fase.Jugando || preguntaIrse) return;
            if (tRemate > 0 && (tRemate -= dt) <= 0 && p.ManoTerminada) { var (g, d0) = p.GanadorMano == 0 ? (yo, rival.actor) : (rival.actor, yo); g.GanaMano(); d0.PierdeMano(() => Golpe(0.8f)); Enfocar(Plano.Cara, 1.9f); }
            if (espera > 0) { espera -= dt; if (espera > 0 || p.LeToca != 1) return; espera = 0; }
            if (p.Ganador >= 0) { Terminar(); return; }
            if (p.ManoTerminada)
            {
                p.Repartir(); tRemate = -1; Recoger(); RepartirNaipes(); Sonido.Tocar("barajar", Mesa, 0.7f); diceRival = diceYo = null;
                Nota(p.Mano == 0 ? "Sos mano" : $"{Corto} es mano", 1.6f); espera = 2.0f; piensa = 0;
                return;
            }
            if (p.LeToca != 1) return;
            // el rival se toma su tiempo; más si tiene que contestar un canto
            if (piensa <= 0) { piensa = (p.HayQueResponder ? 1.1f : 0.7f) + (float)rnd.NextDouble() * (p.HayQueResponder ? 1.8f : 1.0f); rival.actor.Piensa(); return; }
            if ((piensa -= dt) > 0) return;
            piensa = 0;
            var d = cabeza.Decidir(p, 1);
            if (!Hacer(1, d.q, d.carta)) Hacer(1, p.Opciones(1)[0], 0);
        }
        float piensa;

        void Terminar()
        {
            fase = Fase.Fin; bool gane = p.Ganador == 0;
            if (gane) { cobro = apuesta * 2; Partida.Monedas += cobro; }
            if (apuesta > 0) Guardar(Bolsillo(rival.t) + (gane ? -apuesta : apuesta));
            var l = gane ? rival.t.pierde : rival.t.gana; Decir(1, l[rnd.Next(l.Length)]); ultimo = 1;
            if (gane) { rival.actor.PierdePartida(() => Golpe(1f)); yo.GanaMano(); } else { rival.actor.GanaPartida(() => Golpe(1f)); yo.PierdeMano(null); }
            foreach (var s in viejos) if (s != rival && !s.parado) s.actor.MiraA();
            tRival = 60; diceYo = null; nota = null;
        }

        void Decir(int j, string s) { if (j == 1) { diceRival = s; tRival = 3.4f; rival.npc.Modelo.Cara?.Hablar(s); } else { diceYo = s; tYo = 3.0f; } }
        void Nota(string s, float t) { nota = s; tNota = t; }
        static string Tantos(int n) => n == 1 ? "1 punto" : n + " puntos";
        string Corto => rival.npc.Nombre;
        static string Nombre(Jugada q) => q == Jugada.RealEnvido ? "Real envido" : q == Jugada.FaltaEnvido ? "Falta envido" : q == Jugada.ValeCuatro ? "Quiero vale cuatro" : q == Jugada.Retruco ? "Quiero retruco" : q == Jugada.NoQuiero ? "No quiero" : q == Jugada.Mazo ? "Irme al mazo" : q.ToString();

        void Update()
        {
            if (viejos.Count == 0) return;
            float dt = Time.deltaTime;
            Horario(); if (seFueron) return;
            EntreEllos(dt); Turno(dt);
            if (fase == Fase.Nada) return;
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { if (fase == Fase.Jugando) preguntaIrse = !preguntaIrse; else Levantarse(); return; }
            if (fase == Fase.Apostar) { for (int i = 0; i < APUESTAS.Length; i++) if (Teclas.Numero(i + 1)) { Empezar(APUESTAS[i]); return; } }
            else if (fase == Fase.Jugando && !preguntaIrse)
            {
                for (int i = 0; i < 3; i++) if (Teclas.Numero(i + 1)) { Jugar(Jugada.Carta, i); return; }
                foreach (var (q, k) in TECLAS) if (kb[k].wasPressedThisFrame && Jugar(q)) return;
            }
        }
        void LateUpdate() { if (viejos.Count > 0 && !seFueron) Animar(Time.deltaTime); }

        // ---------- cuando cierra la pulpería ----------
        /// Los viejos ya se levantaron de la mesa (o todavía no volvieron).
        bool seFueron; int sentados;
        public static bool HayMesa => Instancia != null && !Instancia.seFueron;
        void Horario()
        {
            bool abierta = Rutina.De("isidro").Abierto(Ambiente.Hora);
            if (!abierta && !seFueron && fase == Fase.Nada && (juego == null || !juego.EnDialogo))
            {
                seFueron = true; contesta = null; hablaViejo = null;
                foreach (var c in mesaCartas) if (c != null) Destroy(c); mesaCartas.Clear(); foreach (var v in vuelos) if (v.c != null) Destroy(v.c.gameObject); vuelos.Clear();
                foreach (var s in viejos)
                {
                    s.actor.Cortar(); s.actor.Vaciar(); s.npc.Modelo.Anim?.SoltarMesa();
                    if (s.npc.Muerto) continue;
                    s.npc.transform.position = Lugar(s.silla, 0.35f); s.npc.ControladoAfuera = false; s.npc.GetComponent<UnityEngine.AI.NavMeshObstacle>().enabled = false;
                    var n = s.npc; var h = Viviendas.De(s.t.id); if (s.silla == 0) n.Decir("Bueno, muchachos. Cada uno a su rancho.");
                    var a = h != null ? h.Value.puerta : n.transform.position; n.Mandar(a, h != null ? a + h.Value.afuera : Mesa, () => n.Adentro = true);
                }
            }
            else if (abierta && seFueron && sentados == 0)
            {
                sentados = 1;   // vuelven de a uno; el que llega se sienta
                foreach (var s in viejos)
                {
                    if (s.npc.Muerto) { sentados++; continue; }
                    var x = s; x.npc.Adentro = false;
                    x.npc.Mandar(Lugar(x.silla, 0.35f), Mesa, () => { x.npc.ControladoAfuera = true; x.npc.GetComponent<UnityEngine.AI.NavMeshObstacle>().enabled = true; Ubicar(x); sentados++; });
                }
            }
            if (seFueron && abierta && sentados > viejos.Count) { seFueron = false; sentados = 0; DarATodos(); tTiro = 3; }
        }

        static readonly (Jugada q, Key k)[] TECLAS =
        {
            (Jugada.Quiero, Key.Q), (Jugada.NoQuiero, Key.N), (Jugada.Truco, Key.T), (Jugada.Retruco, Key.T), (Jugada.ValeCuatro, Key.T),
            (Jugada.Envido, Key.E), (Jugada.RealEnvido, Key.R), (Jugada.FaltaEnvido, Key.F), (Jugada.Mazo, Key.M),
        };

        // ---------- pantalla ----------
        static Texture2D atlas;
        static Texture2D Atlas => atlas != null ? atlas : (atlas = Resources.Load<Texture2D>("Truco/naipes"));
        /// Lugar de un naipe en la lámina (10 columnas, 5 filas; -1 es el dorso).
        static Rect Uv(int i) => i < 0 ? new Rect(0, 0, 0.1f, 0.2f) : new Rect(i % 10 * 0.1f, 1 - (i / 10 + 1) * 0.2f, 0.1f, 0.2f);
        static int Indice(Naipe c) => (int)c.palo * 10 + (c.numero >= 10 ? c.numero - 3 : c.numero - 1);

        [NonSerialized] GUIStyle sPanel, sTitulo, sTexto, sChico, sBoton, sTecla, sFrase, sNota;
        void Estilos()
        {
            if (sPanel != null && sPanel.normal.background != null) return;
            var crema = new Color(0.97f, 0.93f, 0.84f); var ocre = new Color(0.93f, 0.72f, 0.45f);
            GUIStyle L(int t, TextAnchor a, Color c, FontStyle f = FontStyle.Normal) { var s = new GUIStyle(GUI.skin.label) { fontSize = t, alignment = a, fontStyle = f, wordWrap = true }; s.normal.textColor = s.hover.textColor = c; return s; }
            sPanel = new GUIStyle(GUI.skin.box); sPanel.normal.background = Ui.Oscuro; sPanel.border = Ui.Borde;
            sTitulo = L(18, TextAnchor.MiddleLeft, ocre, FontStyle.Bold); sTexto = L(15, TextAnchor.MiddleLeft, crema); sChico = L(13, TextAnchor.MiddleCenter, new Color(crema.r, crema.g, crema.b, 0.75f));
            sTecla = L(14, TextAnchor.MiddleCenter, new Color(0.16f, 0.13f, 0.1f), FontStyle.Bold); sFrase = L(22, TextAnchor.MiddleCenter, crema, FontStyle.Italic); sNota = L(19, TextAnchor.MiddleCenter, ocre, FontStyle.Bold);
            sBoton = new GUIStyle(GUI.skin.box); sBoton.normal.background = Ui.Capsula; sBoton.border = Ui.BordeCapsula;
        }

        static void Sombra(Rect r, string t, GUIStyle s)
        {
            var c = s.normal.textColor; s.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, s); GUI.Label(new Rect(r.x - 1, r.y + 1, r.width, r.height), t, s);
            s.normal.textColor = c; GUI.Label(r, t, s);
        }

        bool Boton(Rect r, string tecla, string t, bool puede = true)
        {
            bool encima = puede && r.Contains(Event.current.mousePosition); var c = GUI.color;
            GUI.color = new Color(1, 1, 1, puede ? encima ? 1.6f : 1.15f : 0.5f); GUI.Box(r, GUIContent.none, sBoton); if (encima) GUI.Box(r, GUIContent.none, sBoton);
            GUI.color = new Color(0.95f, 0.9f, 0.8f, puede ? 1 : 0.4f); GUI.DrawTexture(new Rect(r.x + 4, r.y + 4, 24, 24), Ui.Disco);
            GUI.color = new Color(1, 1, 1, puede ? 1 : 0.45f); GUI.Label(new Rect(r.x + 4, r.y + 4, 24, 24), tecla, sTecla); GUI.Label(new Rect(r.x + 36, r.y, r.width - 40, r.height), t, sTexto);
            GUI.color = c;
            return puede && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        static void Carta(Rect r, int i, float giro = 0, float luz = 1)
        {
            var m = GUI.matrix; if (giro != 0) GUI.matrix = m * Matrix4x4.Translate(r.center) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, giro)) * Matrix4x4.Translate(-r.center);
            var c = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.35f); GUI.DrawTextureWithTexCoords(new Rect(r.x + 3, r.y + 4, r.width, r.height), Atlas, Uv(i));
            GUI.color = new Color(luz, luz, luz, 1); GUI.DrawTextureWithTexCoords(r, Atlas, Uv(i));
            GUI.color = c; GUI.matrix = m;
        }

        void OnGUI()
        {
            if (fase == Fase.Nada || rival == null) return;
            GUI.matrix = Ui.Matriz; Estilos();
            if (fase == Fase.Apostar) { PanelApuesta(); return; }
            Tablero(); Marcador();
            float cx = Ui.Ancho / 2;
            if (diceRival != null) Sombra(new Rect(cx - 330, 34, 660, 60), diceRival, sFrase);
            if (fase == Fase.Fin) { PanelFin(); return; }
            if (diceYo != null) Sombra(new Rect(cx - 330, Ui.Alto - 252, 660, 34), diceYo, sFrase);
            if (nota != null) Sombra(new Rect(cx - 330, 92, 660, 30), nota, sNota);
            if (preguntaIrse) PanelIrse(); else Cantos();
        }

        void Tablero()
        {
            float cx = Ui.Ancho / 2;
            if (fase != Fase.Jugando) return;
            // mis cartas
            var mias = p.EnMano[0]; float mw = 96, mh = mw * 1.56f; bool turno = !preguntaIrse && espera <= 0 && p.Opciones(0).Contains(Jugada.Carta);
            for (int i = 0; i < mias.Count; i++)
            {
                float x = cx + (i - (mias.Count - 1) / 2f) * (mw + 10) - mw / 2, y = Ui.Alto - mh - 18; var r = new Rect(x, y, mw, mh);
                bool encima = turno && r.Contains(Event.current.mousePosition);
                Carta(new Rect(x, y - (encima ? 16 : 0), mw, mh), Indice(mias[i]), (i - (mias.Count - 1) / 2f) * 2.5f, turno ? 1 : 0.8f);
                Sombra(new Rect(x, Ui.Alto - 18, mw, 18), (i + 1).ToString(), sChico);
                if (turno && GUI.Button(r, GUIContent.none, GUIStyle.none)) { Jugar(Jugada.Carta, i); return; }
            }
        }

        void Cantos()
        {
            float x = Ui.Ancho / 2 + 214, y = Ui.Alto - 48;
            if (espera > 0 || p.LeToca != 0)
            {
                if (espera <= 0 && p.LeToca == 1) Sombra(new Rect(x, y, 260, 30), $"{Corto} piensa...", sTexto);
                return;
            }
            var op = p.Opciones(0);
            if (p.HayQueResponder) Sombra(new Rect(x, Ui.Alto - 48 - 36 * op.Count - 2, 340, 28), $"Querido vale {p.ValorPedido}, no querido {p.ValorSiNo}", sTexto);
            for (int i = TECLAS.Length - 1; i >= 0; i--)
            {
                var (q, k) = TECLAS[i]; if (!op.Contains(q)) continue;
                if (Boton(new Rect(x, y, 196, 32), k.ToString(), Nombre(q))) { Jugar(q); return; }
                y -= 36;
            }
        }

        /// Los porotos: de a cinco, cuatro palitos en cuadrado y uno cruzado.
        void Marcador()
        {
            float w = 250, x = Ui.Ancho - w - 14; GUI.Box(new Rect(x, 14, w, 142), GUIContent.none, sPanel);
            Fila(x + 14, 22, "Vos", p.Puntos[0]); Fila(x + 14, 72, Corto, p.Puntos[1]);
            GUI.Label(new Rect(x + 14, 126, w - 28, 22), (apuesta > 0 ? $"Se juegan ${apuesta} cada uno" : "Por porotos") + $" · a {META}", sChico);
            GUI.Label(new Rect(14, 14, 200, 22), "Esc: levantarse", sTexto);
        }
        void Fila(float x, float y, string n, int puntos)
        {
            GUI.Label(new Rect(x, y, 170, 20), n, sTitulo); GUI.Label(new Rect(x + 172, y, 50, 20), puntos.ToString(), sTitulo);
            for (int i = 0; i < puntos; i++)
            {
                float bx = x + 2 + i / 5 * 44, by = y + 25;
                switch (i % 5) { case 0: Palito(bx, by, 0, 20); break; case 1: Palito(bx, by, 20, 0); break; case 2: Palito(bx + 20, by, 0, 20); break; case 3: Palito(bx, by + 20, 20, 0); break; default: Palito(bx, by, 20, 20); break; }
            }
        }
        static void Palito(float x, float y, float dx, float dy)
        {
            var m = GUI.matrix; var c = GUI.color; float l = Mathf.Sqrt(dx * dx + dy * dy);
            GUI.matrix = m * Matrix4x4.Translate(new Vector3(x, y, 0)) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg));
            GUI.color = new Color(0.93f, 0.80f, 0.56f); GUI.DrawTexture(new Rect(0, -1.3f, l, 2.6f), Texture2D.whiteTexture); GUI.color = new Color(0.66f, 0.17f, 0.12f); GUI.DrawTexture(new Rect(l - 4, -2, 5, 4), Texture2D.whiteTexture);
            GUI.color = c; GUI.matrix = m;
        }

        Rect Centro(float w, float h) { var r = new Rect((Ui.Ancho - w) / 2, (Ui.Alto - h) / 2, w, h); GUI.Box(r, GUIContent.none, sPanel); GUI.Box(r, GUIContent.none, sPanel); return r; }

        void PanelApuesta()
        {
            var r = Centro(400, 262); float x = r.x + 20, y = r.y + 14;
            GUI.Label(new Rect(x, y, 360, 26), "Truco con " + Corto, sTitulo); y += 30;
            GUI.Label(new Rect(x, y, 360, 40), $"Mano a mano, sin flor, a {META}. ¿Cuánto ponen?\nTenés ${Partida.Monedas}.", sTexto); y += 48;
            for (int i = 0; i < APUESTAS.Length; i++)
            {
                int a = APUESTAS[i]; bool ok = Puede(a);
                string t = a == 0 ? "Por porotos, sin plata" : $"${a} cada uno" + (ok ? "" : Partida.Monedas < a ? "  (no te alcanza)" : "  (a él no le alcanza)");
                if (Boton(new Rect(x, y, 300, 32), (i + 1).ToString(), t, ok)) { Empezar(a); return; }
                y += 36;
            }
            if (Boton(new Rect(r.xMax - 118, r.y + 12, 104, 32), "✕", "Esc")) Levantarse();
        }

        void PanelFin()
        {
            var r = new Rect((Ui.Ancho - 400) / 2, Ui.Alto - 192, 400, 172); GUI.Box(r, GUIContent.none, sPanel); GUI.Box(r, GUIContent.none, sPanel);   // abajo: la cara del rival queda a la vista
            float x = r.x + 20, y = r.y + 14; bool gane = p.Ganador == 0;
            GUI.Label(new Rect(x, y, 360, 26), gane ? "Ganaste la partida" : "Perdiste la partida", sTitulo); y += 30;
            GUI.Label(new Rect(x, y, 360, 24), $"{p.Puntos[0]} a {p.Puntos[1]}. " + (apuesta == 0 ? "Se jugó por porotos." : gane ? $"Te llevás ${cobro}." : $"Dejaste ${apuesta} en la mesa.") + $" Tenés ${Partida.Monedas}.", sTexto); y += 34;
            bool ok = Puede(apuesta);
            if (Boton(new Rect(x, y, 300, 32), "R", "Otra por lo mismo", ok) || ok && Keyboard.current != null && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.R) { Empezar(apuesta); return; }
            if (Boton(new Rect(x, y + 36, 300, 32), "✕", "Levantarse (Esc)")) Levantarse();
        }

        void PanelIrse()
        {
            var r = Centro(400, 140); float x = r.x + 20, y = r.y + 14;
            GUI.Label(new Rect(x, y, 360, 26), apuesta > 0 ? $"Si te levantás ahora, perdés los ${apuesta}." : "¿Dejás la partida?", sTexto); y += 36;
            if (Boton(new Rect(x, y, 300, 32), "✕", "Seguir jugando (Esc)")) preguntaIrse = false;
            if (Boton(new Rect(x, y + 38, 300, 32), "•", "Levantarme")) Levantarse();
        }
    }
}
