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
    /// Herramienta de desarrollo (solo en el editor): con F11 en Play pone el caballo de Quaternius (CC0, Assets/Modelos/Animales/Horse.fbx)
    /// con el Teniente Obregón montado, dando vueltas delante de la cámara. F12 cambia la animación del caballo:
    /// galope, caminar, reposo, salto, golpe, patada, muerte. Otro F11 lo saca.
    /// </summary>
    public class CaballoPrueba : MonoBehaviour
    {
        const string RUTA_CABALLO = "Assets/Modelos/Animales/Horse.fbx", RUTA_OBREGON = "Assets/Modelos/Personajes/Obregon.fbx";
        const float LARGO_CABALLO = 2.5f, RADIO = 9f, ALTO_LOMO = 0.30f, CADERA_JINETE = 0.98f;
        static readonly string[] ANIMS = { "Gallop", "Walk", "Idle", "Gallop_Jump", "Idle_HitReact_Left", "Attack_Kick", "Death" };
        readonly float[] vel = { 9f, 1.6f, 0f, 9f, 0f, 0f, 0f };

        GameObject raiz, modelo, jinete;
        AnimPersonaje animJinete;
        Transform hueso, espalda;
        Vector3 desfaseSilla;
        PlayableGraph grafo;
        AnimationClipPlayable[] reproductores;
        AnimationMixerPlayable mezclador;
        AnimationClip[] clips;
        int actual;
        float tAnim, ang, centroX, centroZ;
        Quaternion giroModelo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (FindAnyObjectByType<CaballoPrueba>() == null) new GameObject("Caballo de prueba (F11 pone, F12 cambia animación)").AddComponent<CaballoPrueba>();
        }

        void OnDestroy() { if (grafo.IsValid()) grafo.Destroy(); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f11Key.wasPressedThisFrame) Alternar();
            if (raiz == null) return;
            if (kb.f12Key.wasPressedThisFrame) Cambiar((actual + 1) % ANIMS.Length);
            Mover(Time.deltaTime);
        }

        static string Ultimo(string n) { int i = n.LastIndexOf('|'); return i >= 0 ? n.Substring(i + 1) : n; }

        static Transform Buscar(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        void Alternar()
        {
            if (raiz != null) { if (grafo.IsValid()) grafo.Destroy(); Destroy(raiz); if (jinete != null) Destroy(jinete); raiz = null; jinete = null; return; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_CABALLO);
            if (prefab == null) { Debug.LogWarning("[Caballo] Falta " + RUTA_CABALLO); return; }

            var jugador = FindAnyObjectByType<ControlJugador>();
            Vector3 desde = jugador != null ? jugador.transform.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            Vector3 adelante = Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
            var centro = desde + adelante * (RADIO + 3f);
            centroX = centro.x; centroZ = centro.z; ang = 0;

            raiz = new GameObject("Caballo (Quaternius)");
            raiz.transform.position = new Vector3(centroX + RADIO, centro.y, centroZ);
            modelo = Instantiate(prefab, raiz.transform);
            modelo.transform.localPosition = Vector3.zero;
            MaterialesBlender.Aplicar(modelo);

            // escala: el caballo mide LARGO_CABALLO de largo, sea cual sea la unidad del archivo
            var rs = modelo.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var r in rs) r.updateWhenOffscreen = true;
            var b = rs[0].bounds;
            float mayor = Mathf.Max(b.size.x, b.size.z);
            modelo.transform.localScale = Vector3.one * (LARGO_CABALLO / Mathf.Max(0.01f, mayor));

            // hacia dónde mira el modelo: de la cola a la cabeza
            var cabeza = Buscar(modelo.transform, "Head"); var cola = Buscar(modelo.transform, "Tail1");
            if (cabeza != null && cola != null)
            {
                var d = Vector3.ProjectOnPlane(cabeza.position - cola.position, Vector3.up);
                giroModelo = Quaternion.FromToRotation(d.normalized, Vector3.forward);
                modelo.transform.rotation = giroModelo * modelo.transform.rotation;
            }

            // animaciones
            clips = new AnimationClip[ANIMS.Length];
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(RUTA_CABALLO))
                if (o is AnimationClip c) { int i = System.Array.IndexOf(ANIMS, Ultimo(c.name)); if (i >= 0) clips[i] = c; }
            var animator = modelo.GetComponent<Animator>(); if (animator == null) animator = modelo.AddComponent<Animator>();
            animator.applyRootMotion = false;
            grafo = PlayableGraph.Create("caballo_prueba");
            var salida = AnimationPlayableOutput.Create(grafo, "caballo", animator);
            var mezcla = mezclador = AnimationMixerPlayable.Create(grafo, ANIMS.Length);
            reproductores = new AnimationClipPlayable[ANIMS.Length];
            for (int i = 0; i < ANIMS.Length; i++)
            {
                if (clips[i] == null) { Debug.LogWarning("[Caballo] Falta el clip " + ANIMS[i]); continue; }
                reproductores[i] = AnimationClipPlayable.Create(grafo, clips[i]);
                reproductores[i].SetSpeed(0);
                grafo.Connect(reproductores[i], 0, mezcla, i);
                mezcla.SetInputWeight(i, 0f);
            }
            salida.SetSourcePlayable(mezcla);
            grafo.Play();
            Cambiar(0);

            // jinete
            espalda = Buscar(modelo.transform, "Torso2"); if (espalda == null) espalda = Buscar(modelo.transform, "Torso");
            var obregon = AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_OBREGON);
            if (obregon != null && espalda != null)
            {
                jinete = Instantiate(obregon);
                jinete.name = "Obregón a caballo";
                jinete.transform.localScale = Vector3.one * 1.10f;
                MaterialesBlender.Aplicar(jinete);
                animJinete = AnimPersonaje.DesdeHuesos(jinete.transform);
                // la silla: un poco por encima del hueso del lomo (Torso2). El jinete se baja luego CADERA_JINETE para que la cadera quede en la silla.
                var silla = espalda.position + Vector3.up * ALTO_LOMO;
                desfaseSilla = espalda.InverseTransformPoint(silla);
                Debug.Log("[Caballo] hueso del lomo a " + (espalda.position.y - raiz.transform.position.y).ToString("0.00") + " m del suelo; silla a " + (silla.y - raiz.transform.position.y).ToString("0.00") + " m");
            }
            Debug.Log("[Caballo] Puesto. F12 cambia la animación (" + string.Join(", ", ANIMS) + "); F11 lo saca.");
        }

        // Quaternius repite el primer cuadro al final de cada ciclo: sin descartarlo, al volver a empezar la pose se queda dos cuadros (el "corte"
        // y el parón del galope). Los ciclos usan un cuadro menos. Las acciones puntuales (salto, golpe, patada) vuelven solas a la animación base.
        static bool EsBucle(string n) => n == "Gallop" || n == "Walk" || n == "Idle";
        static readonly float[] RITMO = { 1.35f, 1f, 1f, 1f, 1f, 1f, 1f };       // galope y salto más rápidos: más pasos y más cortos
        float[] tClip, pesoClip;
        int baseAnim;

        // Los clips de Quaternius no se pasan a velocidad pareja: lo que se ve "planeando" (la extensión larga del galope y el aire del salto) se acelera,
        // y la velocidad cambia SUAVE (si cambiara de golpe, la animación se vería trabada). Cada clip tiene una lista de puntos (cuadro, rapidez);
        // entre puntos la rapidez se mezcla con una curva suave. Cuadros de referencia: galope 1 a 18 (el 19 repite el 1);
        // salto: despegue 1-13, aire 13-31, aterrizaje 31-45.
        internal const float FPS_CLIP = 30f;

        internal sealed class Alabeo
        {
            readonly float[] cuadro, tiempo;
            public readonly float total;   // duración en cuadros a ritmo 1

            public Alabeo(float desde, float hasta, (float f, float v)[] puntos)
            {
                int n = Mathf.CeilToInt((hasta - desde) / 0.05f);
                cuadro = new float[n + 1]; tiempo = new float[n + 1];
                float tau = 0;
                for (int i = 0; i <= n; i++)
                {
                    cuadro[i] = Mathf.Min(desde + i * 0.05f, hasta);
                    tiempo[i] = tau;
                    tau += 0.05f / Rapidez(cuadro[i] + 0.025f, puntos);
                }
                total = tiempo[n];
            }

            static float Rapidez(float f, (float f, float v)[] p)
            {
                if (f <= p[0].f) return p[0].v;
                for (int i = 0; i < p.Length - 1; i++)
                    if (f < p[i + 1].f) return Mathf.Lerp(p[i].v, p[i + 1].v, Mathf.SmoothStep(0, 1, (f - p[i].f) / (p[i + 1].f - p[i].f)));
                return p[p.Length - 1].v;
            }

            /// Cuadro del clip para el tiempo tau (en cuadros a ritmo 1).
            public float Cuadro(float tau, bool bucle)
            {
                tau = bucle ? Mathf.Repeat(tau, total) : Mathf.Min(tau, total);
                int lo = 0, hi = tiempo.Length - 1;
                while (lo < hi - 1) { int m = (lo + hi) / 2; if (tiempo[m] <= tau) lo = m; else hi = m; }
                float u = Mathf.InverseLerp(tiempo[lo], tiempo[hi], tau);
                return Mathf.Lerp(cuadro[lo], cuadro[hi], u);
            }
        }

        internal static readonly Alabeo GALOPE = new Alabeo(3f, 21f, new[] { (3f, 1.7f), (4f, 1f), (12f, 1f), (14f, 2.4f), (20f, 2.4f), (21f, 1.7f) });
        static readonly Alabeo SALTO = new Alabeo(1f, 45f, new[] { (1f, 1.3f), (12f, 1.3f), (15f, 2.6f), (30f, 2.6f), (33f, 1.9f), (45f, 1.9f) });

        /// Tiempo dentro del clip (segundos) del galope y del salto para el tiempo acumulado tc (ya multiplicado por el ritmo).
        internal static float TiempoGalope(float tc) => Mathf.Repeat(GALOPE.Cuadro(tc * FPS_CLIP, true) - 1f, 18f) / FPS_CLIP;
        static float TiempoSalto(float tc) => (SALTO.Cuadro(tc * FPS_CLIP, false) - 1f) / FPS_CLIP;

        /// Fase del ciclo del galope en radianes: el vaivén del jinete sigue a las patas.
        float FaseCaballo()
        {
            if (tClip == null) return Time.time * 9f;
            return tClip[0] * FPS_CLIP / GALOPE.total * Mathf.PI * 2f;
        }

        void Cambiar(int i)
        {
            actual = i; tAnim = 0;
            if (tClip == null) { tClip = new float[ANIMS.Length]; pesoClip = new float[ANIMS.Length]; }
            tClip[i] = 0;
            if (EsBucle(ANIMS[i])) baseAnim = i;
            Debug.Log("[Caballo] animación: " + ANIMS[i]);
        }

        void Mover(float dt)
        {
            tAnim += dt;
            // la acción puntual terminó: vuelve a la base (el galope, si era salto en carrera; si no, reposo)
            var cc = clips[actual];
            bool salto = ANIMS[actual] == "Gallop_Jump";
            if (cc != null && !EsBucle(ANIMS[actual]) && ANIMS[actual] != "Death" && (salto ? tAnim * FPS_CLIP > SALTO.total : tAnim > cc.length))
                Cambiar(ANIMS[actual] == "Gallop_Jump" ? 0 : 2);
            // pesos con fundido de 0,18 s y tiempo de cada clip
            for (int k = 0; k < ANIMS.Length; k++)
            {
                var c = clips[k];
                if (c == null) continue;
                pesoClip[k] = Mathf.MoveTowards(pesoClip[k], k == actual ? 1f : 0f, dt / 0.18f);
                if (pesoClip[k] <= 0f && k != actual) continue;
                tClip[k] += dt * RITMO[k];
                float util = EsBucle(ANIMS[k]) ? Mathf.Max(0.05f, c.length - 1f / Mathf.Max(1f, c.frameRate)) : c.length;
                float t = k == 0 ? TiempoGalope(tClip[0]) : k == 3 ? TiempoSalto(tClip[3]) : (EsBucle(ANIMS[k]) ? Mathf.Repeat(tClip[k], util) : Mathf.Min(tClip[k], c.length));
                reproductores[k].SetTime(t);
                mezclador.SetInputWeight(k, pesoClip[k]);
            }
            float v = vel[actual];
            if (v > 0)
            {
                ang += v / RADIO * dt;
                var pos = new Vector3(centroX + Mathf.Cos(ang) * RADIO, raiz.transform.position.y, centroZ + Mathf.Sin(ang) * RADIO);
                var tangente = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang));
                raiz.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tangente, Vector3.up));
            }
        }

        void LateUpdate()
        {
            if (raiz == null || jinete == null || espalda == null) return;
            jinete.transform.position = espalda.TransformPoint(desfaseSilla) - Vector3.up * CADERA_JINETE;
            jinete.transform.rotation = raiz.transform.rotation;
            float v = vel[actual];
            float t = Time.time;
            bool galopa = actual == 0 || actual == 3;
            animJinete?.Jinete(FaseCaballo(), galopa ? 1f : (v > 0 ? 0.5f : 0f), galopa ? 1f : 0f, t);
        }
    }
}
#endif
