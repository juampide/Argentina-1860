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
    /// </summary>
    public class MultitudPrueba : MonoBehaviour
    {
        const string RUTA_CABALLO = "Assets/Modelos/Animales/Horse.fbx";
        const float LARGO_CABALLO = 2.5f, ALTO_LOMO = 0.30f, CADERA = 0.85f, RECORRIDO = 40f;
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
            public AnimationClipPlayable galope;
            public float t, vel, lado, avance, vaiven;
        }

        readonly List<Jinete> jinetes = new List<Jinete>();
        int indiceCantidad = 1;
        Vector3 origen, direccion, derecha;
        float fps = 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (FindAnyObjectByType<MultitudPrueba>() == null) new GameObject("Multitud de prueba (F6 lanza, F7 cantidad)").AddComponent<MultitudPrueba>();
        }

        void OnDestroy() { Limpiar(); }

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
            float dt = Time.deltaTime;
            foreach (var j in jinetes)
            {
                j.t += dt * 1.35f;
                j.galope.SetTime(CaballoPrueba.TiempoGalope(j.t));
                j.avance += j.vel * dt;
                if (j.avance > RECORRIDO) j.avance -= 2f * RECORRIDO;       // al llegar al final reaparece al principio
                j.vaiven += dt * 0.7f;
                var pos = origen + direccion * j.avance + derecha * 0f + Vector3.Cross(Vector3.up, direccion) * (j.lado + Mathf.Sin(j.vaiven) * 1.2f);
                var rot = Quaternion.LookRotation(direccion + Vector3.Cross(Vector3.up, direccion) * Mathf.Cos(j.vaiven) * 0.05f, Vector3.up);
                j.caballo.transform.SetPositionAndRotation(pos, rot);
            }
        }

        void LateUpdate()
        {
            foreach (var j in jinetes)
            {
                if (j.espalda == null || j.persona == null) continue;
                j.persona.transform.position = j.espalda.TransformPoint(j.desfase) - Vector3.up * CADERA;
                j.persona.transform.rotation = Quaternion.Euler(0, j.caballo.transform.eulerAngles.y, 0);
                j.modeloPersona.Anim?.Jinete(j.t * CaballoPrueba.FPS_CLIP / CaballoPrueba.GALOPE.total * Mathf.PI * 2f, 1f, 1f, Time.time);
            }
        }

        void OnGUI()
        {
            if (jinetes.Count == 0) return;
            GUI.Label(new Rect(12, 12, 400, 24), jinetes.Count + " jinetes · " + fps.ToString("0") + " fps");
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
            AnimationClip clip = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(RUTA_CABALLO)) if (o is AnimationClip c && c.name.EndsWith("|Gallop")) clip = c;
            if (clip == null) { Debug.LogWarning("[Multitud] Falta el clip Gallop"); return; }

            var cam = Camera.main;
            var jugador = FindAnyObjectByType<ControlJugador>();
            Vector3 desde = jugador != null ? jugador.transform.position : (cam != null ? cam.transform.position : Vector3.zero);
            Vector3 mira = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (mira.sqrMagnitude < 0.01f) mira = Vector3.forward;
            derecha = Vector3.Cross(Vector3.up, mira).normalized;       // a la derecha de la cámara
            direccion = derecha;                                          // cruzan de izquierda a derecha
            origen = desde + mira * 28f;
            var rnd = new System.Random(7);

            for (int i = 0; i < cantidad; i++)
            {
                var j = new Jinete();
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
                j.galope = AnimationClipPlayable.Create(j.grafo, clip);
                j.galope.SetSpeed(0);
                salida.SetSourcePlayable(j.galope);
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
                j.avance = -RECORRIDO + (float)rnd.NextDouble() * 2f * RECORRIDO;
                j.vaiven = (float)rnd.NextDouble() * 6f;
                jinetes.Add(j);
            }
            Debug.Log("[Multitud] " + cantidad + " jinetes. F7 cambia la cantidad, F6 los saca. Los fps se ven arriba a la izquierda.");
        }
    }
}
#endif
