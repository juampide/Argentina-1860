using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Niebla de guerra del pago (como Age of Empires / Baldur's Gate): lo que nunca viste está negro; lo que ya recorriste queda
    /// apagado y oscuro (sin gente ni animales); lo que ves ahora, con su color. Se ve más lejos a caballo.
    /// Mientras está prendida la cámara queda fija (sin zoom ni giro). Arranca apagada (Juan, 23/12/2026); F10 la prende o apaga.
    /// Para que vuelva a arrancar prendida: DE_ENTRADA = true.
    /// Lo explorado también se refleja en el minimapa y en el mapa grande.
    /// </summary>
    public class Niebla : MonoBehaviour
    {
        // el mapa del pago: 3200 x 2400 m centrado en el origen; una celda cada 4 m
        const float MIN_X = -1600, MIN_Z = -1200, ANCHO = 3200, ALTO = 2400, CELDA = 4f;
        const int NX = 800, NZ = 600;
        const float VISION_A_PIE = 18f, VISION_A_CABALLO = 26f;   // radio donde la vista se apaga del todo (metros)

        // lo explorado (0 = nunca visto, 255 = explorado); queda de una escena a la otra, todavía no se guarda en disco
        static byte[] explorado;
        const bool DE_ENTRADA = false;
        static bool apagada = !DE_ENTRADA;
        static Niebla instancia;
        static Vector2 posJug; static float radio;

        public static bool Activa => instancia != null && instancia.enabled && !apagada && instancia.mat != null;
        /// Textura de lo explorado para los mapas (alfa = cuánto falta explorar); misma orientación que el dibujo del mapa. Null si no hay niebla.
        public static Texture2D TexturaMapa => Activa ? instancia.tex : null;
        /// Cuánto oscurece la textura de los mapas lo no explorado (para pasar como alfa de vértice).
        public const float OPACO_MAPA = 0.96f;

        ControlJugador jug; Camera cam;
        Texture2D tex; Color32[] pix; Material mat; Mesh malla;
        Vector3 ultimoSello = new Vector3(1e9f, 0, 1e9f);
        float tSubida, tOcultar; bool sucia;

        /// Un guion (la faena) cierra la vista a este radio mientras dura; 0 = vista normal.
        public static float VisionForzada;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Olvidar() { VisionForzada = 0; explorado = null; apagada = !DE_ENTRADA; instancia = null; radio = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (SceneManager.GetActiveScene().name != "Pago") return;
            if (FindAnyObjectByType<ControlJugador>() == null || FindAnyObjectByType<Niebla>() != null) return;
            new GameObject("Niebla").AddComponent<Niebla>();
        }

        void Awake()
        {
            instancia = this;
            if (explorado == null) explorado = new byte[NX * NZ];
            var sh = Shader.Find("Argentina/Niebla");
            if (sh == null) { Debug.LogWarning("Niebla: falta el shader Argentina/Niebla."); enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            tex = new Texture2D(NX, NZ, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Niebla", hideFlags = HideFlags.HideAndDontSave };
            pix = new Color32[NX * NZ];
            for (int i = 0; i < pix.Length; i++) pix[i] = new Color32(26, 22, 16, (byte)(255 - explorado[i]));
            tex.SetPixelData(pix, 0); tex.Apply(false);
            mat.SetTexture("_Niebla", tex);
            mat.SetVector("_Limites", new Vector4(MIN_X, MIN_Z, 1f / ANCHO, 1f / ALTO));
            mat.SetColor("_Sombra", new Color(0.02f, 0.03f, 0.07f, 0.62f));
            mat.SetFloat("_Opaco", 0.97f);
            malla = new Mesh { name = "Niebla", hideFlags = HideFlags.HideAndDontSave };
            malla.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0) };
            malla.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            malla.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        void OnDestroy()
        {
            if (instancia == this) instancia = null;
            if (mat != null) Destroy(mat);
            if (tex != null) Destroy(tex);
            if (malla != null) Destroy(malla);
        }

        static int Celda(float x, float z)
        {
            int ix = Mathf.FloorToInt((x - MIN_X) / CELDA), iz = Mathf.FloorToInt((z - MIN_Z) / CELDA);
            if (ix < 0 || iz < 0 || ix >= NX || iz >= NZ) return -1;
            return iz * NX + ix;
        }

        /// 0 = no se ve ahora, 1 = a plena vista (círculo alrededor del jugador, con borde suave).
        public static float Visibilidad(Vector3 p)
        {
            if (!Activa) return 1f;
            float d = Vector2.Distance(new Vector2(p.x, p.z), posJug);
            float x = Mathf.Clamp01(Mathf.InverseLerp(radio * 0.15f, radio, d));
            return 1f - x * x * x * (x * (x * 6 - 15) + 10);
        }

        /// Para gente y animales: se muestran bastante más allá de lo que alcanza la pantalla, así nunca se los ve aparecer ni desaparecer.
        public static float VisibilidadMoviles(Vector3 p)
        {
            if (!Activa) return 1f;
            return Vector2.Distance(new Vector2(p.x, p.z), posJug) < Mathf.Max(radio, VISION_A_PIE) * 2.4f ? 1f : 0f;
        }

        /// 0 = nunca explorado, 1 = explorado (para los mapas). Recibe posición de Unity.
        public static float Explorado(Vector3 p)
        {
            if (!Activa) return 1f;
            int i = Celda(p.x, p.z);
            return i < 0 ? 0f : explorado[i] / 255f;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame) apagada = !apagada;
            if (jug == null) jug = FindAnyObjectByType<ControlJugador>();
            if (cam == null)
            {
                var ci = FindAnyObjectByType<CamaraIsometrica>();
                cam = ci != null ? ci.GetComponent<Camera>() : Camera.main;
            }
            if (jug == null || cam == null) return;
            if (apagada)
            {
                tOcultar -= Time.deltaTime;
                if (tOcultar <= 0) { tOcultar = 0.25f; OcultarMoviles(); }   // devuelve a la vista lo que estaba escondido
                return;
            }

            var p = jug.transform.position;
            float meta = VisionForzada > 0f ? VisionForzada : jug.Montura != null ? VISION_A_CABALLO : VISION_A_PIE;
            radio = radio <= 0 ? meta : Mathf.MoveTowards(radio, meta, 10f * Time.deltaTime);
            posJug = new Vector2(p.x, p.z);

            // se marca como explorado lo que se ve, cada tanto que te movés
            if ((new Vector2(p.x - ultimoSello.x, p.z - ultimoSello.z)).sqrMagnitude > 1.5f * 1.5f) { Sellar(p); ultimoSello = p; }
            tSubida -= Time.deltaTime;
            if (sucia && tSubida <= 0) { tSubida = 0.1f; tex.SetPixelData(pix, 0); tex.Apply(false); sucia = false; }

            mat.SetVector("_Jugador", new Vector4(p.x, p.z, radio * 0.15f, radio));
            mat.SetFloat("_Suelo", Terreno.Altura(p));
            Graphics.DrawMesh(malla, Matrix4x4.identity, mat, 0, cam, 0, null, false, false);

            tOcultar -= Time.deltaTime;
            if (tOcultar <= 0) { tOcultar = 0.25f; OcultarMoviles(); }
        }

        /// Marca como explorado el círculo que se ve desde p (borde suave, así la zona explorada se funde con la oscura).
        void Sellar(Vector3 p)
        {
            float r = radio, margen = r + CELDA;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - margen - MIN_X) / CELDA)), x1 = Mathf.Min(NX - 1, Mathf.CeilToInt((p.x + margen - MIN_X) / CELDA));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((p.z - margen - MIN_Z) / CELDA)), z1 = Mathf.Min(NZ - 1, Mathf.CeilToInt((p.z + margen - MIN_Z) / CELDA));
            for (int iz = z0; iz <= z1; iz++)
            {
                float wz = MIN_Z + (iz + 0.5f) * CELDA;
                for (int ix = x0; ix <= x1; ix++)
                {
                    float wx = MIN_X + (ix + 0.5f) * CELDA;
                    float d = Mathf.Sqrt((wx - p.x) * (wx - p.x) + (wz - p.z) * (wz - p.z));
                    float xe = Mathf.Clamp01(Mathf.InverseLerp(r * 0.3f, r * 1.1f, d));
                    float e = 1f - xe * xe * xe * (xe * (xe * 6 - 15) + 10);
                    byte b = (byte)(e * 255f);
                    int i = iz * NX + ix;
                    if (b > explorado[i]) { explorado[i] = b; pix[i] = new Color32(26, 22, 16, (byte)(255 - b)); sucia = true; }
                }
            }
        }

        // ---------- lo que se mueve solo se ve donde ves ahora ----------
        readonly System.Collections.Generic.Dictionary<NPC, bool> npcOculto = new System.Collections.Generic.Dictionary<NPC, bool>();

        void OcultarMoviles()
        {
            foreach (var n in FindObjectsByType<NPC>())
            {
                if (n == null) continue;
                bool ver = VisibilidadMoviles(n.transform.position) > 0.5f;
                npcOculto.TryGetValue(n, out bool oculto);
                if (ver != oculto) continue;   // ya está como corresponde (oculto == !ver)
                foreach (var r in n.GetComponentsInChildren<Renderer>(true)) r.enabled = ver;
                npcOculto[n] = !ver;
            }
            var fauna = FindAnyObjectByType<Fauna>();
            if (fauna != null) fauna.MostrarSegunVista(VisibilidadMoviles);
        }
    }
}
