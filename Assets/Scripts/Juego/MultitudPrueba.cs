#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace Argentina1860
{
    /// <summary>
    /// Herramienta de desarrollo (solo en el editor): con F6 en Play lanza una carga de jinetes a galope cruzando delante de la cámara,
    /// cada uno con su caballo (Quaternius, CC0), pelaje criollo, jinete de código con quillango y lanza. F7 cambia la cantidad
    /// (20, 40, 80, 160) y mide el rendimiento en pantalla. Otro F6 los saca.
    /// Los jinetes pueden recibir un tiro o un cañonazo (los usa DisparosPrueba): el jinete sale despedido y el caballo cae muerto, con sangre en el suelo.
    /// </summary>
    public class MultitudPrueba : MonoBehaviour
    {
        const string RUTA_CABALLO = "Assets/Modelos/Animales/Horse.fbx";
        const float LARGO_CABALLO = 2.5f, ALTO_LOMO = 0.30f, CADERA = 0.85f, RECORRIDO = 40f, DURACION_CAIDA = 0.55f;
        static readonly int[] CANTIDADES = { 20, 40, 80, 160 };
        // pelajes criollos: color base de "Main" (los claros y oscuros se derivan)
        static readonly string[] PELAJES = { "#8a5a3a", "#a8582c", "#9a9ea3", "#2e2a28", "#c9a36a", "#6a4430", "#d8cbb8" };

        class Jinete
        {
            public GameObject caballo, persona;
            public Transform espalda;
            public Vector3 desfase;
            public ModeloPersonaje modeloPersona;
            public PlayableGraph grafo;
            public AnimationMixerPlayable mezcla;
            public AnimationClipPlayable galope, muerte;
            public float t, vel, lado, avance, vaiven;
            public bool muerto;
            public float tMuerte, largoMuerte;
            public int blancoDef = -1; public bool embistio; public float estocada;      // modo carga: a qué defensor va, si ya lo embistió, cuánto estira la lanza
            public Transform lanza;
            public Vector3 dirTiro, posCaida, posSalida;
            public Quaternion rotSalida;
        }

        public static MultitudPrueba Actual { get; private set; }

        readonly List<Jinete> jinetes = new List<Jinete>();
        int indiceCantidad = 1;
        Vector3 origen, direccion, derecha, lateral;
        bool carga;                   // F1: en vez de cruzar delante de la cámara, cargan contra la línea de defensa (DisparosPrueba)
        float inicio, fin;            // recorrido de la carga: de donde arrancan a donde terminan, medidos desde la línea de defensa
        float fps = 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (FindAnyObjectByType<MultitudPrueba>() == null) new GameObject("Multitud de prueba (F6 lanza, F7 cantidad)").AddComponent<MultitudPrueba>();
        }

        void Awake() { Actual = this; }
        void OnDestroy() { Limpiar(); if (Actual == this) Actual = null; }

        // ---------------- API para los disparos ----------------

        /// Elige un jinete vivo a tiro (entre 8 y 55 m de 'desde'). Devuelve su identificador, su posición y su velocidad.
        public static bool Elegir(Vector3 desde, out int id, out Vector3 pos, out Vector3 vel)
        {
            id = -1; pos = Vector3.zero; vel = Vector3.zero;
            if (Actual == null) return false;
            var cand = new List<int>();
            for (int i = 0; i < Actual.jinetes.Count; i++)
            {
                var j = Actual.jinetes[i];
                if (j.muerto || j.caballo == null) continue;
                float d = Vector3.Distance(desde, j.caballo.transform.position);
                if (d > 8f && d < 55f) cand.Add(i);
            }
            if (cand.Count == 0) return false;
            id = cand[Random.Range(0, cand.Count)];
            var jj = Actual.jinetes[id];
            pos = jj.caballo.transform.position;
            vel = Actual.direccion * jj.vel;
            return true;
        }

        public static Vector3 Velocidad(int id) => Actual.direccion * Actual.jinetes[id].vel;
        public static bool Vivo(int id) => Actual != null && id >= 0 && id < Actual.jinetes.Count && !Actual.jinetes[id].muerto;
        public static Vector3 Posicion(int id) => Actual.jinetes[id].caballo.transform.position;

        /// Un tiro que acierta: el jinete cae y el caballo muere.
        public static void Impacto(int id, Vector3 dirTiro)
        {
            if (!Vivo(id)) return;
            Actual.Matar(Actual.jinetes[id], dirTiro);
        }

        /// Un cañonazo: mata a todos los jinetes dentro del radio. Devuelve cuántos.
        public static int Explosion(Vector3 punto, float radio)
        {
            if (Actual == null) return 0;
            int n = 0;
            foreach (var j in Actual.jinetes)
            {
                if (j.muerto || j.caballo == null) continue;
                var d = j.caballo.transform.position - punto; d.y = 0;
                if (d.magnitude < radio) { Actual.Matar(j, d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward); n++; }
            }
            return n;
        }

        void Matar(Jinete j, Vector3 dirTiro)
        {
            j.muerto = true; j.tMuerte = 0;
            j.dirTiro = dirTiro; dirTiro.y = 0;
            var pos = j.caballo.transform.position;
            // sangre en el cuerpo del jinete y en el suelo
            var pecho = j.persona != null ? j.persona.transform.position + Vector3.up * 1.5f : pos + Vector3.up * 1.8f;
            Polvora.Sangre(pecho, dirTiro, new Vector3(pos.x, pos.y, pos.z) + dirTiro.normalized * 0.4f);
            // el caballo: de galope a caído
            j.mezcla.SetInputWeight(0, 0f); j.mezcla.SetInputWeight(1, 1f);
            j.muerte.SetTime(0);
            // el jinete sale despedido hacia donde iba, a un costado
            if (j.persona != null)
            {
                j.posSalida = j.persona.transform.position; j.rotSalida = j.persona.transform.rotation;
                float lado = Random.value < 0.5f ? -1f : 1f;
                j.posCaida = pos + direccion * (1.8f + Random.value * 1.2f) + lateral * lado * (0.8f + Random.value) + Vector3.up * 0.15f;
            }
            Polvora.Polvo(pos + direccion * 0.5f);
        }

        // ---------------- por cuadro ----------------

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
            if (kb.f6Key.wasPressedThisFrame) { if (jinetes.Count > 0) Limpiar(); else Lanzar(CANTIDADES[indiceCantidad]); }
            if (kb.f7Key.wasPressedThisFrame)
            {
                indiceCantidad = (indiceCantidad + 1) % CANTIDADES.Length;
                if (jinetes.Count > 0) { Limpiar(); Lanzar(CANTIDADES[indiceCantidad]); }
                else Debug.Log("[Multitud] cantidad: " + CANTIDADES[indiceCantidad]);
            }
            if (kb.f1Key.wasPressedThisFrame)
            {
                carga = !carga;
                Debug.Log("[Multitud] " + (carga ? "modo CARGA contra la defensa (F2 y F3 ponen defensores)" : "modo cruce delante de la cámara"));
                if (jinetes.Count > 0) { int n = jinetes.Count; Limpiar(); Lanzar(n); }
            }
            float dt = Time.deltaTime;
            foreach (var j in jinetes)
            {
                if (j.muerto)
                {
                    j.tMuerte += dt;
                    j.muerte.SetTime(Mathf.Min(j.tMuerte, j.largoMuerte));
                    // el caballo se desliza un poco hacia adelante y se frena
                    j.avance += j.vel * Mathf.Exp(-j.tMuerte * 4f) * 0.5f * dt;
                    var posM = origen + direccion * j.avance + lateral * j.lado;
                    j.caballo.transform.position = posM;
                    continue;
                }
                j.t += dt * 1.35f;
                j.galope.SetTime(CaballoPrueba.TiempoGalope(j.t));
                j.avance += j.vel * dt;
                if (carga) Embestir(j, dt);
                else if (j.avance > RECORRIDO) j.avance -= 2f * RECORRIDO;       // al llegar al final reaparece al principio
                j.vaiven += dt * 0.7f;
                var pos = origen + direccion * j.avance + lateral * (j.lado + Mathf.Sin(j.vaiven) * 1.2f);
                var rot = Quaternion.LookRotation(direccion + lateral * Mathf.Cos(j.vaiven) * 0.05f, Vector3.up);
                j.caballo.transform.SetPositionAndRotation(pos, rot);
            }
        }

        /// Modo carga: el jinete corre contra su defensor, baja la lanza cuando está cerca, estoca y lo derriba (casi siempre); después sigue de largo y vuelve a empezar.
        void Embestir(Jinete j, float dt)
        {
            if (j.avance > fin) { j.avance = inicio; Apuntar(j); return; }
            if (j.blancoDef >= 0 && DisparosPrueba.VivoDefensor(j.blancoDef))
            {
                float falta = Vector3.Dot(DisparosPrueba.PosDefensor(j.blancoDef) - j.caballo.transform.position, direccion);   // metros que faltan para alcanzarlo
                j.estocada = Mathf.MoveTowards(j.estocada, falta < 6f && falta > -0.5f ? 1f : 0f, dt * 3.5f);
                if (!j.embistio && falta < 2.0f)
                {
                    j.embistio = true;
                    if (Random.value < 0.8f) DisparosPrueba.MatarDefensor(j.blancoDef, direccion);
                }
            }
            else j.estocada = Mathf.MoveTowards(j.estocada, 0f, dt * 3f);
        }

        /// Elige a qué defensor ataca y se alinea con él.
        void Apuntar(Jinete j)
        {
            j.embistio = false; j.estocada = 0;
            if (DisparosPrueba.ElegirDefensor(origen, out int id, out var pos))
            {
                j.blancoDef = id;
                j.lado = Vector3.Dot(pos - origen, lateral) + Random.Range(-0.5f, 0.5f);
            }
            else { j.blancoDef = -1; j.lado = Random.Range(-10f, 10f); }
        }

        void LateUpdate()
        {
            foreach (var j in jinetes)
            {
                if (j.persona == null) continue;
                if (j.muerto)
                {
                    // sale despedido: vuela en arco hasta el suelo y queda tendido
                    float u = Mathf.Clamp01(j.tMuerte / DURACION_CAIDA);
                    var p = Vector3.Lerp(j.posSalida, j.posCaida, u) + Vector3.up * (1.1f * 4f * u * (1f - u));
                    j.persona.transform.position = p;
                    var tendido = Quaternion.LookRotation(Vector3.up, -direccion) * Quaternion.Euler(0, 0, 0);   // acostado boca arriba, con la cabeza hacia atrás
                    j.persona.transform.rotation = Quaternion.Slerp(j.rotSalida, tendido, Mathf.SmoothStep(0, 1, Mathf.Min(1f, u * 1.15f)));
                    j.modeloPersona?.Anim?.Animar(0f, 0f);
                    continue;
                }
                if (j.espalda == null) continue;
                j.persona.transform.position = j.espalda.TransformPoint(j.desfase) - Vector3.up * CADERA;
                j.persona.transform.rotation = Quaternion.Euler(0, j.caballo.transform.eulerAngles.y, 0);
                var animJ = j.modeloPersona.Anim;
                float faseJ = j.t * CaballoPrueba.FPS_CLIP / CaballoPrueba.GALOPE.total * Mathf.PI * 2f;
                if (carga && animJ != null)
                {
                    if (j.lanza == null) { foreach (var tt in j.persona.GetComponentsInChildren<Transform>(true)) if (tt.name == "lanza") { j.lanza = tt; tt.SetParent(j.persona.transform, false); break; } }
                    animJ.JineteLanza(faseJ, j.estocada, Time.time);
                    if (j.lanza != null) { j.lanza.localPosition = new Vector3(0.3f, 1.05f, -0.3f + 0.9f * j.estocada); j.lanza.localRotation = Quaternion.Euler(86f - 4f * j.estocada, 0, 0); }
                }
                else animJ?.Jinete(faseJ, 1f, 1f, Time.time);
            }
        }

        void OnGUI()
        {
            if (jinetes.Count == 0) return;
            int vivos = 0; foreach (var j in jinetes) if (!j.muerto) vivos++;
            GUI.Label(new Rect(12, 12, 500, 24), jinetes.Count + " jinetes (" + vivos + " en pie) · " + fps.ToString("0") + " fps");
        }

        void Limpiar()
        {
            foreach (var j in jinetes)
            {
                if (j.grafo.IsValid()) j.grafo.Destroy();
                if (j.persona != null) Destroy(j.persona);
                if (j.caballo != null) Destroy(j.caballo);
            }
            jinetes.Clear();
        }

        static Transform Buscar(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        static string Oscuro(string hex, float f) { ColorUtility.TryParseHtmlString(hex, out var c); return "#" + ColorUtility.ToHtmlStringRGB(new Color(c.r * f, c.g * f, c.b * f)); }

        static void Pelaje(GameObject caballo, string hex)
        {
            Paleta.Detalle = true;
            try
            {
                foreach (var r in caballo.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        string n = mats[i].name;
                        string h = n == "Main" ? hex : n == "Main_Dark" ? Oscuro(hex, 0.7f) : n == "Main_Light" ? Oscuro(hex, 1.25f)
                                 : n == "Hooves" ? "#1d1815" : n == "Hair" ? Oscuro(hex, 0.45f) : n == "Muzzle" ? Oscuro(hex, 0.85f) : null;
                        if (h == null) continue;
                        var m = Paleta.Mat(h);
                        if (m != null) mats[i] = m;
                    }
                    r.sharedMaterials = mats;
                    if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                }
            }
            finally { Paleta.Detalle = false; }
        }

        void Lanzar(int cantidad)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_CABALLO);
            if (prefab == null) { Debug.LogWarning("[Multitud] Falta " + RUTA_CABALLO); return; }
            AnimationClip clip = null, clipMuerte = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(RUTA_CABALLO))
                if (o is AnimationClip c) { if (c.name.EndsWith("|Gallop")) clip = c; else if (c.name.EndsWith("|Death")) clipMuerte = c; }
            if (clip == null || clipMuerte == null) { Debug.LogWarning("[Multitud] Faltan los clips Gallop o Death"); return; }

            var cam = Camera.main;
            var jugador = FindAnyObjectByType<ControlJugador>();
            Vector3 desde = jugador != null ? jugador.transform.position : (cam != null ? cam.transform.position : Vector3.zero);
            Vector3 mira = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (mira.sqrMagnitude < 0.01f) mira = Vector3.forward;
            derecha = Vector3.Cross(Vector3.up, mira).normalized;       // a la derecha de la cámara
            if (carga)
            {
                direccion = -mira;                                       // vienen de lejos hacia la línea de defensa (a 12 m de la cámara)
                origen = desde + mira * 12f;
                inicio = -75f; fin = 22f;
            }
            else
            {
                direccion = derecha;                                      // cruzan de izquierda a derecha
                origen = desde + mira * 28f;
                inicio = -RECORRIDO; fin = RECORRIDO;
            }
            lateral = Vector3.Cross(Vector3.up, direccion);               // profundidad respecto de la línea de carga
            var rnd = new System.Random(7);

            for (int i = 0; i < cantidad; i++)
            {
                var j = new Jinete { largoMuerte = clipMuerte.length };
                var modelo = Instantiate(prefab, origen, Quaternion.identity);
                modelo.name = "caballo " + i;
                Pelaje(modelo, PELAJES[rnd.Next(PELAJES.Length)]);
                var rs = modelo.GetComponentsInChildren<SkinnedMeshRenderer>();
                var b = rs[0].bounds;
                modelo.transform.localScale = Vector3.one * (LARGO_CABALLO / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z)) * (0.94f + (float)rnd.NextDouble() * 0.12f));
                var cabeza = Buscar(modelo.transform, "Head"); var cola = Buscar(modelo.transform, "Tail1");
                if (cabeza != null && cola != null)
                {
                    var d = Vector3.ProjectOnPlane(cabeza.position - cola.position, Vector3.up);
                    modelo.transform.rotation = Quaternion.FromToRotation(d.normalized, Vector3.forward) * modelo.transform.rotation;
                }
                // contenedor: su +z es hacia donde corre; el modelo ya quedó mirando a +z
                var contenedor = new GameObject("jinete " + i);
                contenedor.transform.position = origen;
                modelo.transform.SetParent(contenedor.transform, true);
                j.caballo = contenedor;

                var animator = modelo.GetComponent<Animator>(); if (animator == null) animator = modelo.AddComponent<Animator>();
                animator.applyRootMotion = false;
                j.grafo = PlayableGraph.Create("galope_" + i);
                var salida = AnimationPlayableOutput.Create(j.grafo, "g", animator);
                j.mezcla = AnimationMixerPlayable.Create(j.grafo, 2);
                j.galope = AnimationClipPlayable.Create(j.grafo, clip);
                j.muerte = AnimationClipPlayable.Create(j.grafo, clipMuerte);
                j.galope.SetSpeed(0); j.muerte.SetSpeed(0);
                j.grafo.Connect(j.galope, 0, j.mezcla, 0);
                j.grafo.Connect(j.muerte, 0, j.mezcla, 1);
                j.mezcla.SetInputWeight(0, 1f); j.mezcla.SetInputWeight(1, 0f);
                salida.SetSourcePlayable(j.mezcla);
                j.grafo.Play();

                j.espalda = Buscar(modelo.transform, "Torso2");
                j.desfase = j.espalda != null ? j.espalda.InverseTransformPoint(j.espalda.position + Vector3.up * ALTO_LOMO) : Vector3.zero;

                // jinete de código: quillango y lanza
                var go = new GameObject("jinete " + i + " (persona)");
                go.SetActive(false);
                var mp = go.AddComponent<ModeloPersonaje>();
                mp.aspecto = new Aspecto
                {
                    estilo = Estilo.Quillango, accesorio = Accesorio.Lanza,
                    piel = Conv.Hex(rnd.Next(2) == 0 ? "#b9805a" : "#a06c48"), pelo = Conv.Hex("#1c140f"), peinado = Peinado.Largo,
                    sombrero = rnd.Next(3) == 0 ? Sombrero.Vincha : Sombrero.Ninguno, colorSombrero = Conv.Hex("#a63a2a"),
                    ropa = Conv.Hex(rnd.Next(2) == 0 ? "#7a5a3a" : "#5a4a34"), poncho = Conv.Hex(rnd.Next(2) == 0 ? "#b04a2e" : "#6a7a4a"),
                    escala = 0.95f + (float)rnd.NextDouble() * 0.1f
                };
                go.SetActive(true);
                j.persona = go;
                j.modeloPersona = mp;   // su esqueleto se arma en el primer cuadro (Start): se pide cada vez

                j.t = (float)rnd.NextDouble() * 2f;
                j.vel = 8f + (float)rnd.NextDouble() * 3f;
                j.lado = -5f + (float)rnd.NextDouble() * 24f;          // profundidad respecto de la línea central
                j.avance = inicio + (float)rnd.NextDouble() * (fin - inicio) * (carga ? 0.5f : 1f);
                j.vaiven = (float)rnd.NextDouble() * 6f;
                if (carga) Apuntar(j);
                jinetes.Add(j);
            }
            Debug.Log("[Multitud] " + cantidad + " jinetes. F7 cambia la cantidad, F6 los saca. Los fps se ven arriba a la izquierda.");
        }
    }
}
#endif
