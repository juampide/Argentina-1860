using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// La faena (P2, con Santos): carnear un novillo a mano, paso por paso. Está pensada para que sea FEA: lenta, sucia y sin atajos
    /// (ver Docs/guion/faena.md). Enlazar y derribar, degollar (mantener la tecla), esperar a que se desangre, cuerear (trazar los
    /// cortes con arriba/abajo, sin mouse), sacar el cuero, sacar las achuras, el sebo y descuartizar. El botín sale pieza por pieza.
    /// La primera vez al Gallego se le revuelve el estómago; con las repeticiones se acostumbra.
    /// Se instala solo en el pago; Santos la ofrece desde su diálogo (JuegoPago.Dialogo).
    /// </summary>
    public class Faena : MonoBehaviour
    {
        public static Faena Instancia { get; private set; }
        public static bool Ocupado => Instancia != null && Instancia.paso != Paso.Nada;
        public const string HABILIDAD = "faena";

        enum Paso { Nada, Enlazar, Degollar, Esperar, Cuerear, Despellejar, Achuras, Sebo, Cuartos, Cierre }

        // ---------- instalación ----------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Armar();
        }

        static void AlCargar(Scene e, LoadSceneMode m) => Armar();

        static void Armar()
        {
            if (SceneManager.GetActiveScene().name != CambioDeMundo.PAGO) return;
            if (Instancia != null) return;
            Instancia = new GameObject("Faena (se arma sola)").AddComponent<Faena>();
        }

        void OnDestroy()
        {
            if (Instancia == this) Instancia = null;
            LiberarPerros();
            if (graph.IsValid()) graph.Destroy();
        }

        // ---------- vaca real (Quaternius, CC0) y cuchillo ----------
        GameObject vacaGO;
        PlayableGraph graph;
        AnimationMixerPlayable mezcla;
        AnimationClipPlayable[] pls = new AnimationClipPlayable[3];   // 0 parada, 1 se resiste, 2 muerte
        AnimationClip[] clips = new AnimationClip[3];
        GameObject cuchillo; Transform manoD;
        Vector3 cuEje, cuMango; float cuLargo;
        Material cuMat;
        const bool PERROS = false;   // apagados hasta tener un modelo de perro que no sea low poly
        float ultimoE = -9f, sacudon, salpT; bool eHold, cayo, cortado;
        LineRenderer soga1, soga2; Material matSoga;
        readonly List<Transform> gotas = new List<Transform>();
        static readonly Vector3 CUCHILLO_DIR = Vector3.up;   // hacia dónde apunta la hoja en el hueso de la mano (si sale torcido, probar Vector3.forward / right / down)

        static Transform Hallar(Transform t, string nombre)
        {
            if (t.name == nombre) return t;
            for (int i = 0; i < t.childCount; i++) { var r = Hallar(t.GetChild(i), nombre); if (r != null) return r; }
            return null;
        }

        static Material Lit(Color c, float brillo)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", brillo);
            return m;
        }

        // pasa los materiales del FBX a URP/Lit conservando el color
        static void Convertir(GameObject go, float brillo)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; var nuevos = new Material[ms.Length];
                for (int i = 0; i < ms.Length; i++)
                {
                    var c = new Color(0.5f, 0.4f, 0.3f);
                    if (ms[i] != null) { if (ms[i].HasProperty("_BaseColor")) c = ms[i].GetColor("_BaseColor"); else if (ms[i].HasProperty("_Color")) c = ms[i].GetColor("_Color"); }
                    c.a = 1f; nuevos[i] = Lit(c, brillo); nuevos[i].SetFloat("_Cull", 0f);
                }
                r.sharedMaterials = nuevos;
            }
        }

        void ArmarVacaReal()
        {
            if (graph.IsValid()) graph.Destroy();
            LiberarPerros();
            clips = new AnimationClip[3]; pls = new AnimationClipPlayable[3];
            string modelo = "Faena/Bull"; var pre = Resources.Load<GameObject>(modelo); if (pre == null) { modelo = "Faena/Cow"; pre = Resources.Load<GameObject>(modelo); }
            if (pre == null) { Debug.LogWarning("[Faena] No encuentro Resources/Faena/Cow: uso la vaca de formas simples."); return; }
            vacaGO = Instantiate(pre, raiz.transform);
            Convertir(vacaGO, 0.25f);
            // escala: lomo a ~1,3 m
            var b = new Bounds(); bool pri = true;
            foreach (var r in vacaGO.GetComponentsInChildren<Renderer>()) { if (pri) { b = r.bounds; pri = false; } else b.Encapsulate(r.bounds); }
            if (!pri && b.size.y > 0.01f) vacaGO.transform.localScale *= 1.3f / b.size.y;

            string[] busca = { "Idle", "HitReact_Left", "Death" };
            foreach (var cl in Resources.LoadAll<AnimationClip>(modelo))
            {
                if (cl.name.Contains("__preview__")) continue;
                string n = cl.name.Substring(cl.name.IndexOf('|') + 1);
                for (int k = 0; k < 3; k++) if (clips[k] == null && (k == 0 ? n == "Idle" : n.Contains(busca[k]) && !n.EndsWith("B"))) clips[k] = cl;
            }
            var an = vacaGO.GetComponent<Animator>(); if (an == null) an = vacaGO.AddComponent<Animator>();
            an.applyRootMotion = false;
            graph = PlayableGraph.Create("Faena vaca");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mezcla = AnimationMixerPlayable.Create(graph, 3);
            for (int k = 0; k < 3; k++)
            {
                if (clips[k] == null) continue;
                pls[k] = AnimationClipPlayable.Create(graph, clips[k]);
                graph.Connect(pls[k], 0, mezcla, k);
            }
            var salida = AnimationPlayableOutput.Create(graph, "vaca", an);
            salida.SetSourcePlayable(mezcla);
            graph.Play();
        }

        void Muestrear(int k, float t)
        {
            if (!graph.IsValid() || clips[k] == null) return;
            float len = Mathf.Max(0.01f, clips[k].length);
            for (int i = 0; i < 3; i++) mezcla.SetInputWeight(i, i == k ? 1f : 0f);
            pls[k].SetTime(k == 2 ? Mathf.Clamp(t, 0, len) : Mathf.Repeat(t, len));
            graph.Evaluate(0f);
        }

        void ArmarCuchillo()
        {
            if (cuchillo != null) return;
            // cuchillo de formas simples (el del pack salía invisible): hoja plateada + cabo de madera, la punta apunta a +Z
            cuchillo = new GameObject("cuchillo de faena");
            cuMat = Lit(new Color(0.8f, 0.82f, 0.86f), 0.85f); cuMat.SetFloat("_Metallic", 0.9f);
            var madera = Lit(new Color(0.25f, 0.14f, 0.07f), 0.2f);
            Pieza(cuchillo.transform, PrimitiveType.Cube, new Vector3(0.05f, 0.012f, 0.30f), new Vector3(0, 0, 0.20f), cuMat);
            Pieza(cuchillo.transform, PrimitiveType.Cube, new Vector3(0.045f, 0.045f, 0.13f), new Vector3(0, 0, -0.01f), madera);
            Pieza(cuchillo.transform, PrimitiveType.Cube, new Vector3(0.07f, 0.02f, 0.015f), new Vector3(0, 0, 0.055f), madera);
            cuEje = Vector3.forward; cuMango = new Vector3(0, 0, 0.0f); cuLargo = 0.4f;
            cuchillo.SetActive(false);
        }

        static void Pieza(Transform padre, PrimitiveType tipo, Vector3 escala, Vector3 pos, Material m)
        {
            var g = GameObject.CreatePrimitive(tipo); g.transform.SetParent(padre, false);
            var c = g.GetComponent<Collider>(); if (c != null) Destroy(c);
            g.transform.localScale = escala; g.transform.localPosition = pos;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
        }

        // ---------- piezas sueltas (Kenney / Kay Lousberg / Quaternius, CC0) ----------
        int cuartosN; bool esqueleto;
        static readonly Color[] COL_ACHURA = { new Color(0.33f, 0.07f, 0.07f), new Color(0.38f, 0.12f, 0.1f), new Color(0.82f, 0.5f, 0.5f), new Color(0.62f, 0.6f, 0.45f), new Color(0.72f, 0.5f, 0.5f) };

        GameObject Prop(string nombre, Vector3 pos, float yaw, float grande, Color? tinte = null, float inclina = 0f, bool sangrar = false, float brillo = 0.35f)
        {
            var pre = Resources.Load<GameObject>("Faena/" + nombre);
            if (pre == null) return null;
            var go = Instantiate(pre, raiz.transform);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            Convertir(go, brillo);
            if (sangrar) NuevoCharco(pos, grande * 0.9f);
            if (tinte.HasValue) foreach (var r in go.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) { m.color = tinte.Value; m.SetColor("_BaseColor", tinte.Value); }
            var b = new Bounds(); bool pri = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (pri) { b = r.bounds; pri = false; } else b.Encapsulate(r.bounds); }
            float mx = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (!pri && mx > 0.001f) go.transform.localScale *= grande / mx;
            pos.y = Terreno.Altura(new Vector3(pos.x, 0, pos.z)) + 0.06f;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(inclina, yaw, 0));
            return go;
        }

        Vector3 Alrededor(float ang, float dist)
        {
            return sitio + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * dist;
        }

        void SoltarAchura(int i)
        {
            float ang = Mathf.Atan2(-Mathf.Cos(yawVaca), Mathf.Sin(yawVaca)) + (i - 2) * 0.28f;   // del lado del lomo, lejos del Gallego
            Prop("meat_raw", Alrededor(ang + 3.14f, 1.7f + (i % 2) * 0.25f), Random.value * 360f, 0.28f + (i == 3 ? 0.18f : 0f), COL_ACHURA[Mathf.Clamp(i, 0, 4)], 0f, true, 0.8f);
        }

        void SoltarCuarto(int n)
        {
            string[] piezas = { "meat_ribs", "meat_raw", "raw_steak", "meat_raw" };
            float ang = 0.6f + n * 0.9f;
            Prop(piezas[n % 4], Alrededor(ang, 2.1f + (n % 2) * 0.3f), Random.value * 360f, 0.45f, new Color(0.55f, 0.07f, 0.06f), 0f, true, 0.7f);
            if (false && n == 1 && !esqueleto)
            {
                esqueleto = true;
                if (vacaGO != null) vacaGO.SetActive(false);
                Prop("ribcage", sitio, yawVaca * Mathf.Rad2Deg, 1.3f);
                Prop("bone", Alrededor(1.5f, 1.3f), Random.value * 360f, 0.5f);
                Prop("bone", Alrededor(4.2f, 1.1f), Random.value * 360f, 0.45f);
            }
        }

        // ---------- sogas (el lazo) ----------
        void ArmarSogas()
        {
            matSoga = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.55f, 0.42f, 0.25f) };
            matSoga.SetColor("_BaseColor", new Color(0.55f, 0.42f, 0.25f));
            soga1 = NuevaSoga("soga del Gallego"); soga2 = NuevaSoga("soga de Santos");
        }

        LineRenderer NuevaSoga(string n)
        {
            var g = new GameObject(n); g.transform.SetParent(raiz.transform, false);
            var l = g.AddComponent<LineRenderer>();
            l.positionCount = 14; l.widthMultiplier = 0.05f; l.sharedMaterial = matSoga; l.numCapVertices = 2; l.useWorldSpace = true;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        static void PonerSoga(LineRenderer l, Vector3 a, Vector3 b, float flojo)
        {
            for (int i = 0; i < 14; i++) { float t = i / 13f; var p = Vector3.Lerp(a, b, t); p.y -= Mathf.Sin(t * Mathf.PI) * flojo; l.SetPosition(i, p); }
        }

        void ActualizarSogas()
        {
            if (soga1 == null || soga2 == null) return;
            bool ver = paso >= Paso.Enlazar && paso <= Paso.Esperar;
            soga1.gameObject.SetActive(ver); soga2.gameObject.SetActive(ver);
            if (!ver) return;
            var f = new Vector3(Mathf.Sin(yawVaca), 0, Mathf.Cos(yawVaca)); var d = new Vector3(Mathf.Cos(yawVaca), 0, -Mathf.Sin(yawVaca));
            float h = cayo ? 0.2f : 0.35f;
            var manoJ = manoD != null ? manoD.position : jug.transform.position + Vector3.up;
            var manoS = santos != null ? santos.transform.position + Vector3.up * 1.0f : sitio + Vector3.up;
            float lanz = paso == Paso.Enlazar ? Mathf.Clamp01(tPaso / 0.7f) : 1f;
            float flojo = paso == Paso.Enlazar ? (eHold ? 0.04f : 0.4f) : 0.12f;
            var patasT = sitio + Vector3.up * h - f * 0.5f; var patasD = sitio + Vector3.up * h + f * 0.5f;
            PonerSoga(soga1, manoJ, Vector3.Lerp(manoJ, patasT, lanz), flojo * lanz);
            PonerSoga(soga2, manoS, Vector3.Lerp(manoS, patasD, lanz), flojo * lanz);
        }

        Vector3 PuntoCorte(float a, float lado = 0f)
        {
            CuerpoReal();
            var p = cenV + fV * (a * escA) + dV * lado; p.y = sitio.y + 0.4f; return p;
        }

        // Dónde está de verdad el animal: con la animación de muerte el cuerpo no queda donde lo dice el ángulo, así que se mide
        // (centro de la malla y hueso de la cabeza). fV mira hacia la cabeza, dV hacia el costado donde trabaja el Gallego.
        Vector3 cenV, fV = Vector3.forward, dV = Vector3.right; int cuerpoFrame = -1; Transform cabezaV; float escA = 1f;
        void CuerpoReal()
        {
            if (cuerpoFrame == Time.frameCount) return;
            cuerpoFrame = Time.frameCount;
            fV = new Vector3(Mathf.Sin(yawVaca), 0, Mathf.Cos(yawVaca)); cenV = sitio; escA = 1f;
            if (vacaGO != null && cae > 0.6f)
            {
                var b = new Bounds(); bool pri = true;
                foreach (var r in vacaGO.GetComponentsInChildren<Renderer>()) { if (pri) { b = r.bounds; pri = false; } else b.Encapsulate(r.bounds); }
                if (!pri) { cenV = b.center; cenV.y = sitio.y; }
                if (cabezaV == null) foreach (var t in vacaGO.GetComponentsInChildren<Transform>()) if (t.name.ToLowerInvariant().Contains("head")) { cabezaV = t; break; }
                if (cabezaV != null)
                {
                    var h = cabezaV.position - cenV; h.y = 0;
                    if (h.sqrMagnitude > 0.04f) { escA = Mathf.Clamp((h.magnitude - 0.25f) / 0.85f, 0.7f, 2f); fV = h.normalized; }
                }
            }
            dV = Vector3.Cross(Vector3.up, fV);
        }

        // ---------- planos de cámara: cada escena tiene el suyo ----------
        float corte, fovAct = 45f; Vector3 posAct, miraAct; bool snap = true; bool cayoVisto;
        void Plano(float dt)
        {
            if (cam == null) return;
            // cámara normal durante toda la faena: sin planos de cine ni inclinación propia
            cam.PoseForzada = null; cam.PitchForzado = null; cam.VistaForzada = null; cam.FocoForzado = null;
            corte = 0f;   // sin cortes de plano: si no, el fundido a negro queda puesto
            return;
            corte = Mathf.MoveTowards(corte, 0f, dt * 3.5f);
            var f = new Vector3(Mathf.Sin(yawVaca), 0, Mathf.Cos(yawVaca)); var d = new Vector3(Mathf.Cos(yawVaca), 0, -Mathf.Sin(yawVaca));
            var cuello = PuntoCorte(0.85f); var cuerpo = sitio + Vector3.up * 0.4f;
            Vector3 p, m; float fov = 45f;
            float t = tPaso;
            switch (paso)
            {
                case Paso.Enlazar:   // a ras del suelo, de frente al toro: se ven los cuernos, la soga y el aliento
                    p = sitio + f * 3.4f + d * 0.9f + Vector3.up * 0.55f; m = sitio + f * 0.5f + Vector3.up * 1.0f; fov = 50f; break;
                case Paso.Degollar:
                    if (!cayo) { p = sitio + f * 3.4f + d * 0.9f + Vector3.up * 0.55f; m = sitio + f * 0.5f + Vector3.up * 1.0f; fov = 50f; }
                    else { var orb = Mathf.Sin(t * 0.35f) * 0.35f; p = cuello - d * 1.3f + f * (1.3f + orb) + Vector3.up * 0.4f; m = cuello; fov = 38f; }   // bajo, pegado al cuello, del lado contrario al Gallego
                    break;
                case Paso.Esperar:   // plano general, bajo y lejos: el cuerpo chico en el pasto y los perros que llegan
                    p = sitio - d * (9f - Mathf.Min(t, 10f) * 0.25f) - f * 3f + Vector3.up * 1.5f; m = sitio + Vector3.up * 0.5f; fov = 35f; break;
                case Paso.Cuerear:   // tres cuartos desde arriba, no cenital
                    p = sitio + d * 2.6f - f * 1.4f + Vector3.up * 2.4f; m = sitio + Vector3.up * 0.3f; fov = 42f; break;
                case Paso.Despellejar:
                    p = sitio + d * 2.2f - f * 0.6f + Vector3.up * 0.7f; m = sitio + Vector3.up * 0.35f; fov = 45f; break;
                case Paso.Achuras:   // contrapicado sobre las achuras
                    p = sitio + d * 1.8f - f * 1.2f + Vector3.up * 0.45f; m = sitio - d * 0.3f + Vector3.up * 0.25f; fov = 42f; break;
                case Paso.Sebo:
                    p = sitio - d * 1.8f + f * 0.2f + Vector3.up * 0.9f; m = sitio + Vector3.up * 0.3f; fov = 42f; break;
                case Paso.Cuartos:   // órbita lenta alrededor de lo que queda
                    p = sitio + new Vector3(Mathf.Cos(t * 0.35f + 1f), 0, Mathf.Sin(t * 0.35f + 1f)) * 3.6f + Vector3.up * 1.4f; m = sitio + Vector3.up * 0.4f; fov = 40f; break;
                default:
                    p = sitio + d * 5f - f * 4f + Vector3.up * 3.2f; m = sitio + Vector3.up * 0.4f; fov = 40f; break;
            }
            // desde que cae el animal: vista casi desde arriba, simple y sin detalle que se vea mal
            if (cayo && paso >= Paso.Degollar && paso <= Paso.Cuartos)
            {
                CuerpoReal();
                m = cenV + fV * 0.2f + Vector3.up * 0.2f;
                p = m + Vector3.up * 7.5f + new Vector3(0f, 0f, -1.2f); fov = 38f;
            }
            // que la cámara no se meta bajo el suelo
            float hs = Terreno.Altura(new Vector3(p.x, 0, p.z)) + 0.3f; if (p.y < hs) p.y = hs;
            if (cayo != cayoVisto) { cayoVisto = cayo; snap = true; corte = 1f; }   // corte seco al derribo
            if (snap) { posAct = p; miraAct = m; fovAct = fov; snap = false; }
            posAct = Vector3.Lerp(posAct, p, dt * 2.5f); miraAct = Vector3.Lerp(miraAct, m, dt * 4f); fovAct = Mathf.Lerp(fovAct, fov, dt * 3f);
            var tiembla = new Vector3(Mathf.Sin(parpadeo * 41f), Mathf.Cos(parpadeo * 37f), Mathf.Cos(parpadeo * 33f)) * 0.07f * sacudon
                        + new Vector3(Mathf.Sin(parpadeo * 9f), Mathf.Cos(parpadeo * 7f) * 0.5f, Mathf.Cos(parpadeo * 5f)) * 0.06f * asco;
            if (cayo && paso >= Paso.Degollar && paso <= Paso.Cuartos)
            {
                // la cámara normal (isométrica), más cerca y casi desde arriba, enfocando a la res
                cam.PoseForzada = null; cam.PitchForzado = 1.35f; cam.VistaForzada = 4.2f; cam.FocoForzado = cenV + fV * 0.2f;
                return;
            }
            cam.PitchForzado = null;
            cam.PoseForzada = (posAct + tiembla, miraAct + tiembla * 0.5f, fovAct);
            cam.VistaForzada = 5.5f; cam.FocoForzado = sitio;   // para que la vuelta a la vista normal sea suave y no se pueda girar con Q/R
        }

        // ---------- el Gallego se anima con los clips de Mixamo que ya tenemos (esgrima) ----------
        string[] seqActual; int seqI; float seqT;
        static readonly string[] A_REPOSO = { "Reposo", "Reposo" };
        static readonly string[] A_LAZO = { "EsgrimaTajo3", "EsgrimaTajo4" };
        static readonly string[] A_TIRAR = { "EsgrimaLateral1", "EsgrimaLateral2" };
        static readonly string[] A_DEGOLLAR = { "FaenaClavar" };
        static readonly string[] A_CUEREAR = { "EsgrimaTajo2", "EsgrimaTajo4" };
        static readonly string[] A_CLAVAR = { "FaenaClavar" };

        void AnimarGallego()
        {
            var an = jug != null && jug.Personaje != null ? jug.Personaje.Anim : null;
            if (an == null) return;
            bool activo = Time.time - ultimoE < 0.3f;
            if (cayo && paso >= Paso.Degollar && paso <= Paso.Cuartos && an.HayClip("AgachadoReposo")) { an.Reproducir("AgachadoReposo", 1f); seqActual = null; return; }   // en cuclillas junto a la res
            string[] s = A_REPOSO;
            switch (paso)
            {
                case Paso.Enlazar: s = tPaso < 1.3f ? A_LAZO : eHold ? A_TIRAR : A_REPOSO; break;
                case Paso.Degollar: s = cayo && activo ? A_DEGOLLAR : A_REPOSO; break;
                case Paso.Cuerear: s = cuerEspera <= 0 ? A_CUEREAR : A_REPOSO; break;
                case Paso.Despellejar: case Paso.Achuras: case Paso.Sebo: case Paso.Cuartos: s = activo ? A_CLAVAR : A_REPOSO; break;
            }
            if (s != seqActual) { seqActual = s; seqI = 0; seqT = 0; }
            string c = s[seqI % s.Length];
            if (!an.HayClip(c)) { c = "Reposo"; if (!an.HayClip(c)) return; }
            an.Reproducir(c, 1f);
            float dur = an.DuracionClip(c);
            seqT += Time.deltaTime;
            if (s != A_REPOSO && dur > 0 && seqT >= dur * 0.9f) { seqI++; seqT = 0; }
        }

        void LateUpdate()
        {
            ActualizarSogas();
            ActualizarMancha();
            if (cuchillo != null && cuchillo.activeSelf) cuchillo.SetActive(false);   // el cuchillo flotante ya no se usa: se corta con el de la mano
            if (jug == null) return;
            bool ver = cayo && paso >= Paso.Degollar && paso <= Paso.Cuartos;
            ikPeso = Mathf.MoveTowards(ikPeso, ver ? 1f : 0f, Time.deltaTime * 2.5f);
            Niebla.VisionForzada = 0f;
            if (!ver) return;
            bool trabaja = Time.time - ultimoE < 0.3f || paso == Paso.Cuerear;
            float a = 0.9f, lado = 0f;
            switch (paso)
            {
                case Paso.Degollar: a = 0.85f; lado = 0f; break;
                case Paso.Cuerear: a = Mathf.Lerp(0.9f, -0.9f, cuerU); lado = (cortesHechos - 1) * 0.25f; break;
                case Paso.Despellejar: a = Mathf.Sin(prog * 9f) * 0.8f; break;
                case Paso.Achuras: a = 0.1f + Mathf.Sin(Time.time * 6f) * 0.15f; break;
                case Paso.Sebo: a = -0.4f + Mathf.Sin(Time.time * 6f) * 0.1f; break;
                case Paso.Cuartos: a = Mathf.Sin(prog * 14f) * 0.9f; break;
            }
            var objetivo = PuntoCorte(a, lado);
            if (!trabaja) objetivo += Vector3.up * 0.18f;   // entre tajo y tajo la hoja se levanta un poco
            CuerpoReal(); var fC = fV; var dC = dV;

            // en cuclillas junto al animal: se desliza a lo largo del costado para llegar al corte, siempre mirando a la res
            var meta = cenV + dC * 0.8f + fC * 0.3f;   // un solo lugar, agachado al costado: no se desliza
            meta.y = Terreno.Altura(new Vector3(meta.x, 0, meta.z));
            var pj = jug.transform.position;
            var np = Vector3.Lerp(pj, meta, Mathf.Min(1f, Time.deltaTime * 3f));
            np.y = meta.y;
            Teletransportar(jug.transform, np);
            var mira = -dC; jug.transform.rotation = Quaternion.Slerp(jug.transform.rotation, Quaternion.LookRotation(mira), Mathf.Min(1f, Time.deltaTime * 6f));

            // el tajo: clavar y después un leve serrucheo, sobre la pose agachada (el brazo del cuchillo se mueve un poco, nada más)
            tajoPeso = Mathf.MoveTowards(tajoPeso, trabaja ? 1f : 0f, Time.deltaTime * 4f);
            if (trabaja) tajoFase += Time.deltaTime;
            if (superior == null) { superior = Hallar(jug.transform, "UpperArm_L"); antebrazo = Hallar(jug.transform, "LowerArm_L"); }
            if (superior != null && antebrazo != null && tajoPeso > 0.01f)
            {
                float c = Mathf.Repeat(tajoFase, 1.7f);
                float clava = c < 0.3f ? Mathf.SmoothStep(0f, 1f, c / 0.3f) : c < 1.4f ? 1f : Mathf.SmoothStep(1f, 0f, (c - 1.4f) / 0.3f);
                float serrucho = (c > 0.3f && c < 1.4f) ? Mathf.Sin((c - 0.3f) * 6.28f * 3.5f) * Mathf.Min(1f, (c - 0.3f) * 6f) : 0f;
                float baja = 16f * clava * tajoPeso, sierra = 7f * serrucho * tajoPeso;
                superior.rotation = Quaternion.AngleAxis(baja, fC) * Quaternion.AngleAxis(sierra, Vector3.up) * superior.rotation;
                antebrazo.rotation = Quaternion.AngleAxis(baja * 0.6f, fC) * antebrazo.rotation;
            }

        }

        // ---------- ropa y manos manchadas: queda después de la faena y se va borrando muy de a poco ----------
        public static float Mancha;                    // 0 limpio .. 0.85 empapado
        float manchaAplicada = -1f;
        static readonly Color COLOR_SANGRE = new Color(0.30f, 0.035f, 0.03f);
        MaterialPropertyBlock mpb;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ReiniciarMancha() { Mancha = 0f; }

        void ActualizarMancha()
        {
            if (paso != Paso.Nada && cayo && Time.time - ultimoE < 0.3f) Mancha = Mathf.Min(0.85f, Mancha + Time.deltaTime * 0.012f);
            else if (paso == Paso.Nada) Mancha = Mathf.Max(0f, Mancha - Time.deltaTime / 900f);
            if (jug == null || Mathf.Abs(Mancha - manchaAplicada) < 0.004f) return;
            manchaAplicada = Mancha;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var r in jug.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (m == null || m.name.Contains("_ojo") || m.name.Contains("_oro") || !m.HasProperty("_BaseColor")) continue;
                    r.GetPropertyBlock(mpb, i);
                    mpb.SetColor("_BaseColor", Color.Lerp(m.GetColor("_BaseColor"), COLOR_SANGRE, Mancha * 0.6f));
                    if (m.HasProperty("_Suciedad")) mpb.SetFloat("_Suciedad", Mathf.Lerp(m.GetFloat("_Suciedad"), 1f, Mancha));
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }

        Transform superior, antebrazo, manoArma; float ikPeso, tajoPeso, tajoFase;
        Luchador luchador; ArmaCuerpo armaPrevia;

        /// Brazo de dos huesos (hombro, codo, muñeca): lleva la muñeca a `objetivo` con el codo hacia `polo`.
        static void DosHuesos(Transform a, Transform b, Transform c, Vector3 objetivo, Vector3 polo)
        {
            float l1 = (b.position - a.position).magnitude, l2 = (c.position - b.position).magnitude;
            if (l1 < 0.001f || l2 < 0.001f) return;
            var ap = a.position; var haciaT = objetivo - ap;
            float d = Mathf.Clamp(haciaT.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            var dir = haciaT.sqrMagnitude > 1e-6f ? haciaT.normalized : Vector3.forward;
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float ang = Mathf.Acos(cosA);
            var lado = Vector3.ProjectOnPlane(polo - ap, dir);
            lado = lado.sqrMagnitude > 1e-6f ? lado.normalized : Vector3.up;
            var nuevoB = ap + (dir * Mathf.Cos(ang) + lado * Mathf.Sin(ang)) * l1;
            a.rotation = Quaternion.FromToRotation(b.position - ap, nuevoB - ap) * a.rotation;
            var nuevoC = ap + dir * d;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, nuevoC - b.position) * b.rotation;
        }

        // ---------- estado ----------
        Paso paso = Paso.Nada;
        JuegoPago juego;
        ControlJugador jug;
        CamaraIsometrica cam;
        NPC santos;
        Vector3 santosOrigen; Quaternion santosRot;

        GameObject raiz;
        Bicho vaca;
        Vector3 sitio;          // donde está la vaca (en el mundo)
        float yawVaca;          // en el sistema del prototipo (ver Conv.Rot)
        float cae;              // 0 parada, 1 tendida
        Transform charco, cuero;
        float charcoR, charcoMeta;
        ParticleSystem moscas, sangre;
        readonly List<Bicho> aves = new List<Bicho>();
        Material carne, pielMat;

        float prog, soltoT, tPaso, pausa, asco, ascoMax, parpadeo, hablaT;
        string habla = "";
        int avisos, achuraN;
        bool carneAplicada, cueroAparecio, sangreSalio;
        float calidad; int cortesHechos;
        readonly float[] cortesNota = new float[3];
        string resultado = "";

        // cuereo: la línea avanza sola y se corrige con arriba/abajo (sin mouse)
        float cuerU, cuerY, cuerEspera; float trazoSuma; int trazoN;
        bool trazando;
        readonly List<Vector2> trazoPuntos = new List<Vector2>();
        static readonly string[] CORTES = { "las patas", "el vientre", "el pecho" };

        static readonly string[] ACHURAS = { "el hígado", "los riñones", "el bofe", "la panza", "las tripas" };

        public int VecesHecha => Mathf.FloorToInt(Partida.Xp(HABILIDAD) / 3f);

        // ---------- empezar ----------
        bool libre, regaloCuchillo; string espLibre = "vaca";

        /// Faenar el animal que mataste: el mismo proceso que la tarea (serruchar), pero sin Santos, sin asco y sin pago. El cuerpo queda donde cayó.
        public bool IniciarLibre(JuegoPago j, Vector3 lugar, string especie)
        {
            if (Ocupado || j == null || j.jugador == null) return false;
            libre = true; espLibre = especie; sitioLibre = lugar;
            if (!Iniciar(j, null)) { libre = false; return false; }
            return true;
        }
        Vector3 sitioLibre;

        public bool Iniciar(JuegoPago j, NPC s)
        {
            if (s != null) libre = false;
            if (Ocupado || j == null || j.jugador == null || (s == null && !libre)) return false;
            juego = j; jug = j.jugador; cam = j.camara; santos = s;

            // dónde: a unos pasos de Santos, en un lugar libre
            var sp = libre ? sitioLibre : s.transform.position;
            Vector3 mejor = sp + (libre ? Vector3.right : s.transform.right) * 5f; bool hallado = libre;
            for (int k = 0; k < 16 && !hallado; k++)
            {
                float ang = k * Mathf.PI / 8f + 0.6f, r = 6f + (k % 2) * 1.5f;
                float x = sp.x + Mathf.Cos(ang) * r, z = sp.z + Mathf.Sin(ang) * r;
                if (Fauna.Libre(x, -z, 2.4f)) { mejor = new Vector3(x, 0, z); hallado = true; }
            }
            sitio = libre ? sitioLibre : mejor; sitio.y = Terreno.Altura(new Vector3(sitio.x, 0, sitio.z));

            raiz = new GameObject("Faena");
            yawVaca = Random.value * 6.28f; cae = libre ? 1f : 0f;
            ArmarVacaReal();
            if (libre && vacaGO != null) vacaGO.transform.localScale *= EscalaEspecie(espLibre);
            if (vacaGO == null) vaca = ModelosFauna.Crear("vaca", raiz.transform);
            ArmarCuchillo();
            manoD = Hallar(jug.transform, "Hand_R");
            luchador = jug.GetComponent<Luchador>(); cabezaV = null; cuerpoFrame = -1; jug.AnimaOtro = true;
            if (luchador != null) { armaPrevia = luchador.arma; luchador.arma = ArmaCuerpo.Cuchillo; }   // el cuchillo de verdad, en el puño
            ikPeso = 0f;
            PonerVaca();

            // el que faena y el que enseña: el Gallego frente a la vaca, Santos al lado
            var haciaVaca = (sitio - sp); haciaVaca.y = 0; var dir = haciaVaca.sqrMagnitude > 0.01f ? haciaVaca.normalized : Vector3.forward;
            var fVaca = new Vector3(Mathf.Sin(yawVaca), 0, Mathf.Cos(yawVaca)); var dVaca = new Vector3(Mathf.Cos(yawVaca), 0, -Mathf.Sin(yawVaca));
            var posJ = sitio + dVaca * 0.9f + fVaca * 0.5f;
            posJ.y = Terreno.Altura(new Vector3(posJ.x, 0, posJ.z));
            Teletransportar(jug.transform, posJ);
            jug.MirarA(sitio + fVaca * 0.4f);
            if (s != null) {
            santosOrigen = s.transform.position; santosRot = s.transform.rotation;
            s.ControladoAfuera = true;
            var posS = sitio - dVaca * 1.5f - fVaca * 0.3f; posS.y = Terreno.Altura(new Vector3(posS.x, 0, posS.z));
            s.transform.position = posS;
            MirarEn(s.transform, sitio);
            }

            jug.Bloqueado = true;
            if (cam != null) { cam.VistaForzada = null; cam.FocoForzado = null; }

            moscas = Particulas.Crear("moscas", raiz.transform, sitio + Vector3.up * 0.8f, 70, 3.5f, new Vector2(0.012f, 0.025f), new Color(0.05f, 0.05f, 0.05f, 1f));
            var m = moscas.main; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var sh = moscas.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.9f;
            var ru = moscas.noise; ru.enabled = true; ru.strength = 2.2f; ru.frequency = 1.6f; ru.scrollSpeed = 1.2f;
            sangre = Particulas.Crear("sangre", raiz.transform, sitio + Vector3.up * 0.5f, 300, 0.8f, new Vector2(0.06f, 0.14f), new Color(0.5f, 0.02f, 0.02f, 1f));
            var gs = sangre.main; gs.gravityModifier = 1.4f;

            carne = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.5f, 0.07f, 0.06f) }; carne.SetColor("_BaseColor", new Color(0.5f, 0.07f, 0.06f));
            carne.SetFloat("_Smoothness", 0.55f);
            pielMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.27f, 0.14f) }; pielMat.SetColor("_BaseColor", new Color(0.45f, 0.27f, 0.14f));
            pielMat.SetFloat("_Smoothness", 0.1f);

            ascoMax = libre ? 0f : Mathf.Clamp(1f - Partida.Xp(HABILIDAD) / 18f, 0.15f, 1f);
            asco = 0; prog = 0; soltoT = 0; achuraN = 0; cortesHechos = 0; cueroAparecio = sangreSalio = carneAplicada = false; cayo = cortado = esqueleto = cayoVisto = false; snap = true; cuartosN = 0; sacudon = 0; gotas.Clear(); calidad = 0; avisos = 0;
            if (libre)
            {
                // el animal ya está muerto: se empieza directo por el segundo proceso (serruchar)
                cae = 1f; cayo = true; calidad = Mathf.Clamp01(0.6f + 0.1f * Partida.Nivel(HABILIDAD) + Random.Range(0f, 0.25f));
                Cambiar(Paso.Despellejar);
                CrearCharco(); charcoMeta = 0.9f;
                Narra("Te agachás junto al cuerpo y sacás el cuchillo.");
                return true;
            }
            cae = 0.001f; Cambiar(Paso.Degollar);   // sin lazo: Santos ya lo derribó y lo tiene sujeto
            Santos(VecesHecha == 0
                ? "Santos ya lo tiene sujeto. El novillo huele la sangre antes de que empiece: \"Ahora te toca a vos, y no sueltes.\""
                : "Otra vez, ¿eh? Dale, que no se hace solo.");
            return true;
        }

        static void Teletransportar(Transform t, Vector3 p)
        {
            var cc = t.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            t.position = p;
            if (cc != null) cc.enabled = true;
        }

        static void MirarEn(Transform t, Vector3 punto)
        {
            var d = punto - t.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(d);
        }

        void Cambiar(Paso p)
        {
            paso = p; snap = true; corte = 1f; prog = 0; soltoT = 0; tPaso = 0; avisos = 0;
            if (juego != null)
            {
                juego.misionTitulo = "Tarea · Faena";
                juego.misionTexto = TextoPaso();
            }
        }

        string TextoPaso()
        {
            switch (paso)
            {
                case Paso.Enlazar: return "Lazá al toro con Santos y tirá de la soga hasta derribarlo: mantené E apretada.";
                case Paso.Degollar: return "Degollalo: mantené E apretada. No sueltes.";
                case Paso.Esperar: return "Esperá a que se desangre.";
                case Paso.Cuerear: return "Seguí la línea con ↑ ↓ (W / S). El cuchillo avanza solo.";
                case Paso.Despellejar: return "Serruchá: apretá E una y otra vez.";
                case Paso.Achuras: return prog < 0.5f ? "Sacá las achuras: mantené E apretada." : "Ahora cortá: apretá E una y otra vez.";
                case Paso.Sebo: return prog < 0.5f ? "Sacá el sebo: mantené E apretada." : "Ahora raspá: apretá E una y otra vez.";
                case Paso.Cuartos: return prog < 0.5f ? "Cortá los cuartos: mantené E apretada." : "Ahora serruchá: apretá E una y otra vez.";
                case Paso.Cierre: return "Terminaste. Elegí qué hacés con las achuras.";
                default: return "";
            }
        }

        void Santos(string t) { if (libre) return; habla = "Santos: " + t; hablaT = 6f; }
        static float EscalaEspecie(string e) => e == "oveja" ? 0.55f : e == "venado" ? 0.75f : e == "carpincho" ? 0.5f : e == "puma" ? 0.7f : 1f;
        void Narra(string t) { habla = t; hablaT = 6f; }

        // ---------- cuadro a cuadro ----------
        void Update()
        {
            if (paso == Paso.Nada) return;
            AnimarGallego();
            if (sangre != null && cayo) sangre.transform.position = PuntoCorte(0.85f) + Vector3.up * 0.1f;   // la sangre sale del cuello, no de cualquier lado
            float dt = Time.deltaTime;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool e = (kb != null && kb.eKey.isPressed) || (gp != null && gp.buttonSouth.isPressed);
            bool ePress = (kb != null && kb.eKey.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
            tPaso += dt;
            hablaT -= dt;
            parpadeo += dt;

            // el estómago: pausa forzada (no se puede hacer nada) y el pulso del asco
            if (pausa > 0) { pausa -= dt; e = false; ePress = false; }
            gE = e; gP = ePress;
            if (e || ePress) ultimoE = Time.time;
            eHold = e; sacudon = Mathf.MoveTowards(sacudon, 0f, dt * 1.6f);
            asco = Mathf.MoveTowards(asco, pausa > 0 ? 1f : 0f, dt * (pausa > 0 ? 4f : 0.5f));

            Plano(dt);

            switch (paso)
            {
                case Paso.Enlazar: PasoEnlazar(dt, e, kb); break;
                case Paso.Degollar: PasoDegollar(dt, e); break;
                case Paso.Esperar: PasoEsperar(dt); break;
                case Paso.Cuerear: PasoCuerear(dt, kb); break;
                case Paso.Despellejar: PasoDespellejar(dt, ePress); break;
                case Paso.Achuras: PasoAchuras(dt, e); break;
                case Paso.Sebo: PasoSebo(dt, e); break;
                case Paso.Cuartos: PasoCuartos(dt, ePress); break;
                case Paso.Cierre: PasoCierre(kb); break;
            }
            if (paso == Paso.Nada) return;

            // la vaca, el charco, los bichos
            charcoR = Mathf.MoveTowards(charcoR, charcoMeta, dt * 0.18f);
            if (charco != null) charco.localScale = new Vector3(charcoR * 2f, 1f, charcoR * 2f);
            PonerVaca();
            MoverPerros(dt);
            var em = moscas.emission; em.rateOverTime = sangreSalio ? 14f + 10f * Mathf.Clamp01(tPaso / 20f) : 0f;
        }

        // 1 · enlazar y derribar
        void PasoEnlazar(float dt, bool e, Keyboard kb)
        {
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Cancelar(); return; }
            if (e) prog += dt / 4f; else prog = Mathf.Max(0, prog - dt * 0.35f);
            if (e) sacudon = Mathf.Max(sacudon, 0.2f);
            // el novillo se resiste: cuanto más cerca de caer, más se sacude
            yawVaca += Mathf.Sin(tPaso * 11f) * 0.01f * (e ? 1f : 0.4f);
            if (prog >= 1f)
            {
                Santos("Ya está. Ahora el cuchillo, y no sueltes hasta que termine. Cuanto más rápido, menos sufre.");
                cae = 0.001f; Cambiar(Paso.Degollar);
            }
        }

        // 2 · el degüello
        // Todas las tareas de la faena son dos gestos seguidos: primero mantener E apretada (la mitad de la barra) y después apretarla
        // varias veces seguidas, como serruchando (la otra mitad).
        bool gE, gP;
        void DosGestos(float dt, float segundos, int toques)
        {
            if (prog < 0.5f) { if (gE) prog += dt / segundos * 0.5f; else prog = Mathf.Max(0f, prog - dt * 0.4f); }
            else if (gP) prog += 0.5f / toques;
            else prog = Mathf.Max(0.5f, prog - dt * 0.05f);
            prog = Mathf.Min(prog, 1f);
        }

        void PasoDegollar(float dt, bool e)
        {
            cae = Mathf.MoveTowards(cae, 1f, dt * 1.5f);
            if (cae < 1f) return;                    // todavía está cayendo
            if (!cayo) { cayo = true; sacudon = 0.9f; Narra("Cae de costado. Los ojos todavía te siguen."); }
            if (!gE) soltoT += dt;
            if (gE) prog += dt / 2.2f; else prog = Mathf.Max(0f, prog - dt * 0.5f);
            if (prog > 0.2f && avisos == 0) { Santos("Más hondo."); avisos = 1; }
            if (prog > 0.55f && avisos == 1) { Santos("No lo sueltes. Ya casi."); avisos = 2; }
            if (prog > 0.85f && avisos == 2) { Santos("Ya está. Ya está, che."); avisos = 3; }
            if (prog > 0.04f && charco == null) CrearCharco();
            charcoMeta = Mathf.Max(charcoMeta, 0.2f + prog * 0.6f);
            if (prog > 0.04f) sangreSalio = true;
            if (prog > 0.04f && !cortado) { cortado = true; sacudon = 1f; }
            if (e && prog > 0.04f) { salpT -= dt; if (salpT <= 0f && gotas.Count < 70) { salpT = 0.1f; float a = Random.value * 6.28f; gotas.Add(NuevoCharco(PuntoCorte(0.95f) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(0.3f, 2.4f), Random.Range(0.03f, 0.1f))); sacudon = Mathf.Max(sacudon, 0.25f); } }
            // chorros mientras se corta
            if (e && prog > 0.04f && prog < 0.95f)
            {
                var boca = PuntoCorte(0.85f) + Vector3.up * 0.1f;
                for (int q = 0; q < 2; q++) sangre.Emit(new ParticleSystem.EmitParams { position = boca, velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.6f), Random.Range(-0.8f, 0.8f)), startSize = Random.Range(0.06f, 0.14f), startLifetime = Random.Range(0.4f, 0.8f) }, 1);
            }
            if (prog >= 1f)
            {
                var boca = PuntoCorte(0.85f);
                for (int q = 0; q < 70; q++) sangre.Emit(new ParticleSystem.EmitParams { position = boca, velocity = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(0.8f, 2.8f), Random.Range(-1.8f, 1.8f)), startSize = Random.Range(0.06f, 0.16f), startLifetime = Random.Range(0.5f, 1f) }, 1);
                SalpicarSangre();
                charcoMeta = 0.95f;
                pausa = 1.2f * ascoMax;
                if (ascoMax > 0.5f) Santos("Respirá por la boca. Mirá para otro lado un rato, pero no te vayas.");
                Cambiar(Paso.Esperar);
            }
        }

        // 3 · esperar (tiempo muerto a propósito)
        void PasoEsperar(float dt)
        {
            if (tPaso > 0.8f && avisos == 0) { Narra(VecesHecha == 0 ? "Se mueve un rato más. Es el cuerpo, no el animal." : "Un rato más."); avisos = 1; if (PERROS) PonerPerros(); }
            if (tPaso > 1.6f && avisos == 1) { Santos("Ahora el cuero, mientras está caliente."); avisos = 2; }
            if (tPaso >= 2.8f) { calidad = Mathf.Clamp01(0.6f + 0.1f * Partida.Nivel(HABILIDAD) + Random.Range(0f, 0.25f)); Cambiar(Paso.Despellejar); }
        }

        // 4 · cuerear: se sigue la línea con arriba/abajo, el panel se dibuja en OnGUI
        const float PW = 720, PH = 300;
        Rect Panel => new Rect((Screen.width - PW) / 2f, Screen.height * 0.5f - PH / 2f, PW, PH);

        float YCorte(int i, float u) // u 0..1 a lo largo del corte, devuelve y relativo al panel
        {
            float baseY = 70 + i * 80;
            return baseY + Mathf.Sin(u * 6.28f * (1.2f + 0.4f * i) + i * 1.7f) * (16 + 6 * i) + Mathf.Sin(u * 17f + i) * 5f;
        }

        void PasoCuerear(float dt, Keyboard kb)
        {
            int i = cortesHechos;
            if (i >= 3) return;
            if (!trazando) { trazando = true; cuerU = 0; cuerY = YCorte(i, 0); cuerEspera = 1.2f; trazoSuma = 0; trazoN = 0; trazoPuntos.Clear(); }
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Cancelar(); return; }
            // arriba/abajo (W/S, flechas o palanca): corregir el cuchillo; la línea avanza sola
            float eje = 0f;
            if (kb != null) { if (kb.wKey.isPressed || kb.upArrowKey.isPressed) eje += 1f; if (kb.sKey.isPressed || kb.downArrowKey.isPressed) eje -= 1f; }
            var gp = Gamepad.current; if (gp != null) eje += gp.leftStick.y.ReadValue();
            eje = Mathf.Clamp(eje, -1f, 1f);
            cuerY = Mathf.Clamp(cuerY - eje * dt * 170f, 8f, PH - 8f);
            if (cuerEspera > 0) { cuerEspera -= dt; return; }
            cuerU = Mathf.Min(1f, cuerU + dt / 4.8f);
            float desv = Mathf.Abs(cuerY - YCorte(i, cuerU));
            trazoSuma += 1f - Mathf.InverseLerp(14f, 40f, desv); trazoN++;
            trazoPuntos.Add(new Vector2(cuerU, cuerY));
            if (cuerU >= 1f)
            {
                cortesNota[i] = trazoN > 0 ? Mathf.Clamp01(trazoSuma / trazoN) : 0f;
                cortesHechos++; trazando = false; trazoPuntos.Clear();
                if (cortesHechos == 3)
                {
                    calidad = (cortesNota[0] + cortesNota[1] + cortesNota[2]) / 3f;
                    Santos(calidad > 0.8f ? "Eso es un corte limpio." : calidad > 0.5f ? "Pasable. Algún tajo se te fue." : "Lo rompiste en tres lados. Mal cuero, pero cuero.");
                    Cambiar(Paso.Despellejar);
                }
            }
        }

        // 5 · sacar el cuero
        void PasoDespellejar(float dt, bool ePress)
        {
            // segundo y último proceso: serruchar. Mientras avanza se saca el cuero (va al morral), las achuras y se cortan los cuartos
            if (gP) prog = Mathf.Min(1f, prog + 1f / 14f); else prog = Mathf.Max(0f, prog - dt * 0.04f);
            if (!carneAplicada && prog > 0.12f) { AplicarCarne(); Santos("Así, con el cuchillo despegando. Sacalo entero."); }
            while (achuraN < ACHURAS.Length && prog >= 0.25f + achuraN * 0.08f)
            {
                SoltarAchura(achuraN); achuraN++;
                if (achuraN == 5 || achuraN == 4) { pausa = (achuraN == 5 ? 1.4f : 0.8f) * ascoMax; if (pausa > 1f) Santos(achuraN == 5 ? "Eso es lo que más cuesta. Aguantá." : "Ya sabía yo."); }
            }
            while (cuartosN < 4 && prog >= 0.65f + cuartosN * 0.09f) { SoltarCuarto(cuartosN); cuartosN++; }
            if (prog >= 1f) Cambiar(Paso.Cierre);
        }

        // 6 · las achuras
        void PasoAchuras(float dt, bool e)
        {
            DosGestos(dt, 2f, 6);
            while (achuraN < ACHURAS.Length && prog >= (achuraN + 1) / (ACHURAS.Length + 0.5f))
            {
                SoltarAchura(achuraN); achuraN++;
                if (achuraN == 5 || achuraN == 4) // la panza y las tripas son lo peor
                {
                    pausa = (achuraN == 5 ? 1.4f : 0.8f) * ascoMax;
                    if (pausa > 1f) Santos(achuraN == 5 ? "Eso es lo que más cuesta. Aguantá." : "Ya sabía yo.");
                }
            }
            if (prog >= 1f) { while (achuraN < ACHURAS.Length) { SoltarAchura(achuraN); achuraN++; } Cambiar(Paso.Sebo); Santos("Falta el sebo de la riñonada. Con cuidado, que resbala."); }
        }

        // 7 · el sebo
        void PasoSebo(float dt, bool e)
        {
            DosGestos(dt, 1.5f, 4);
            if (prog >= 1f) { Cambiar(Paso.Cuartos); Santos("Ahora los cuartos. Se cuelgan para que escurran."); }
        }

        // 8 · descuartizar y colgar
        void PasoCuartos(float dt, bool ePress)
        {
            DosGestos(dt, 2f, 6);
            while (cuartosN < 4 && prog >= 0.2f * (cuartosN + 1)) { SoltarCuarto(cuartosN); cuartosN++; }
            if (prog >= 1f) { Cambiar(Paso.Cierre); }
        }

        /// Lo que da el animal faenado por tu cuenta: bastante carne (lo que entre en el morral), el cuero con su calidad y sebo si es grande.
        void CierreLibre()
        {
            int carneN = espLibre == "vaca" ? 6 : espLibre == "venado" ? 4 : 3;
            carneN = Mathf.RoundToInt(carneN * Mathf.Lerp(0.8f, 1.15f, calidad));
            int carne = DarLo("carne_cruda", carneN);
            bool cuero = espLibre != "ave" && Partida.Dar("cuero", 1, forzar: false);
            int sebo = espLibre == "vaca" ? DarLo("sebo", 1) : 0;
            bool sube = Partida.Ganar(HABILIDAD, 2f + 2f * calidad, avisar: false);
            var partes = new System.Collections.Generic.List<string>();
            if (carne > 0) partes.Add($"{carne} de carne");
            if (cuero) partes.Add(calidad > 0.8f ? "el cuero entero" : calidad > 0.5f ? "el cuero con algún tajo" : "un cuero bastante roto");
            if (sebo > 0) partes.Add($"{sebo} de sebo");
            string txt = partes.Count > 0 ? "Te llevás " + string.Join(", ", partes) + "." : "No te entra nada en el morral.";
            if (carne < carneN) txt += $" Dejás {carneN - carne} de carne: no entra.";
            if (sube) txt += $" Faena sube a nivel {Partida.Nivel(HABILIDAD)}.";
            juego.Decir(txt);
        }

        /// Da hasta n del objeto, lo que entre en el morral; devuelve cuánto dio.
        static int DarLo(string id, int n)
        {
            var ficha = Catalogo.Buscar(id);
            for (int k = n; k >= 1; k--) if (Partida.Entra(ficha, k)) { Partida.Dar(ficha, k); return k; }
            return 0;
        }

        // 9 · el cierre: pago, botín y qué hacer con las achuras
        void PasoCierre(Keyboard kb)
        {
            if (resultado == "" && libre) { CierreLibre(); Terminar(true); return; }
            if (resultado == "")
            {
                int pago = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, calidad));
                juego.monedas += pago;
                bool sube = Partida.Ganar(HABILIDAD, 3f + 3f * calidad, avisar: false);
                bool primera = VecesHecha <= 1;
                Partida.Dar("cuero", 1, forzar: false);
                Partida.Dar("sebo", 1, forzar: false);
                Partida.Dar("matambre", 1, forzar: false);
                int carneM = DarLo("carne_cruda", Mathf.RoundToInt(Mathf.Lerp(4f, 7f, calidad)));
                if (Partida.Cantidad("cuchillo") == 0) { Partida.Dar("cuchillo", 1, forzar: true); regaloCuchillo = true; }
                juego.TareaCumplida();
                string tipoCuero = calidad > 0.8f ? "entero y parejo" : calidad > 0.5f ? "con algún tajo" : "bastante roto";
                resultado = $"Santos te paga ${pago} por la faena. El cuero ({tipoCuero}, {Mathf.RoundToInt(calidad * 100)}%), el sebo, un matambre y {carneM} de carne van al morral.";
                if (regaloCuchillo) { resultado += " Santos te regala el cuchillo: \"Ya lo usaste como se debe, quedátelo.\""; regaloCuchillo = false; }
                if (sube) resultado += $" Faena sube a nivel {Partida.Nivel(HABILIDAD)}.";
                Santos(primera ? "Mirá que sos mejor de lo que parecía. Ya te vas a acostumbrar… para bien o para mal." : "Ya te estás acostumbrando. Eso es bueno y es malo.");
                juego.Decir(resultado);
            }
            if (kb == null) { Terminar(true); return; }
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
            {
                juego.Decir("Los chicos del rancho se llevan las achuras corriendo, con perros detrás. Santos asiente sin mirarte.");
                Terminar(false);
            }
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
            {
                if (!Partida.Dar("achuras", 3, forzar: false)) juego.Decir("No te entra más en el morral: se las dejás a los perros.");
                else juego.Decir("Te guardás las achuras: sirven de carnada.");
                Terminar(false);
            }
        }

        // ---------- la vaca, los bichos, el escenario ----------
        void PonerVaca()
        {
            if (vacaGO != null)
            {
                var dd = new Vector3(Mathf.Cos(yawVaca), 0, -Mathf.Sin(yawVaca)); Vector3 off = Vector3.zero; float yawX = 0;
                if (cae <= 0f && paso == Paso.Enlazar && eHold) { off = dd * Mathf.Sin(tPaso * 17f) * 0.07f; yawX = Mathf.Sin(tPaso * 13f) * 7f; }
                vacaGO.transform.SetPositionAndRotation(sitio + off, Quaternion.Euler(0, yawVaca * Mathf.Rad2Deg + yawX, 0));
                if (cae <= 0f)
                {
                    bool lucha = paso == Paso.Enlazar && prog > 0.05f && clips[1] != null;
                    Muestrear(lucha ? 1 : 0, tPaso * (lucha ? 1.6f : 1f));
                }
                else Muestrear(2, cae * (clips[2] != null ? clips[2].length : 1f));
                return;
            }
            if (vaca == null || vaca.raiz == null) return;
            var g = vaca.raiz;
            if (cae <= 0f) { g.position = new Vector3(sitio.x, sitio.y, sitio.z); g.rotation = Conv.Rot(0, yawVaca, 0); vaca.Bailar(0); return; }
            // tirada de costado
            g.position = new Vector3(sitio.x, sitio.y + 0.1f * cae, sitio.z);
            g.rotation = Conv.Rot(0, yawVaca, 1.45f * cae);
            vaca.Bailar(0);
            // las patadas finales del animal
            if (paso == Paso.Degollar || paso == Paso.Esperar)
            {
                float k = paso == Paso.Esperar ? Mathf.Clamp01(1f - tPaso / 9f) : 1f;
                vaca.Bailar(Mathf.Sin(tPaso * 18f) * 0.7f * k * (0.5f + 0.5f * Mathf.Sin(tPaso * 3f)));
            }
        }

        void AplicarCarne()
        {
            carneAplicada = true;
            var objeto = vacaGO != null ? vacaGO : vaca != null ? vaca.raiz.gameObject : null;
            if (objeto == null) return;
            foreach (var r in objeto.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = carne;
                r.sharedMaterials = ms;
            }
            if (charco == null) CrearCharco();
            charcoMeta = 1.25f;
        }

        Mesh mallaCharco; Material matSangre;

        void CrearMallaCharco()
        {
            if (mallaCharco != null) return;
            const int N = 40;
            var vs = new Vector3[N + 1]; var tr = new int[N * 3];
            var rnd = new System.Random(7);
            vs[0] = Vector3.zero;
            for (int k = 0; k < N; k++)
            {
                float a = k / (float)N * 6.2832f, r = 0.4f + 0.05f * Mathf.Sin(a * 3f + 1f) + 0.035f * Mathf.Sin(a * 5f + 2f) + (float)rnd.NextDouble() * 0.015f;
                vs[k + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                tr[k * 3] = 0; tr[k * 3 + 1] = (k + 1) % N + 1; tr[k * 3 + 2] = k + 1;
            }
            mallaCharco = new Mesh { name = "Charco" };
            mallaCharco.vertices = vs; mallaCharco.triangles = tr;
            var ns = new Vector3[N + 1]; for (int k = 0; k <= N; k++) ns[k] = Vector3.up;
            mallaCharco.normals = ns; mallaCharco.RecalculateBounds();
            matSangre = Lit(new Color(0.30f, 0.01f, 0.01f), 0.9f);
        }

        Transform NuevoCharco(Vector3 pos, float radio)
        {
            CrearMallaCharco();
            var go = new GameObject("sangre en el suelo"); go.transform.SetParent(raiz.transform, false);
            pos.y = Terreno.Altura(new Vector3(pos.x, 0, pos.z)) + 0.07f;
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, Random.value * 360f, 0);
            go.transform.localScale = new Vector3(radio * 2f, 1f, radio * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = mallaCharco;
            var rd = go.AddComponent<MeshRenderer>();
            rd.sharedMaterial = matSangre; rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void CrearCharco()
        {
            if (charco != null) return;
            charco = NuevoCharco(PuntoCorte(0.95f), 0.25f);
            charcoR = 0.25f;
        }

        // gotas y manchas alrededor, para que se vea que fue violento
        void SalpicarSangre()
        {
            Mancha = Mathf.Min(0.85f, Mancha + 0.25f);   // el primer chorro le salpica la ropa y las manos
            if (cuMat != null) { cuMat.color = new Color(0.45f, 0.08f, 0.07f); cuMat.SetColor("_BaseColor", new Color(0.45f, 0.08f, 0.07f)); }
            for (int k = 0; k < 9; k++)
            {
                float a = Random.value * 6.28f, d = Random.Range(0.6f, 2.2f);
                NuevoCharco(PuntoCorte(0.9f) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d, Random.Range(0.05f, 0.2f));
            }
        }

        void PonerCuero()
        {
            cueroAparecio = true;
            CrearMallaCharco();
            var go = new GameObject("cuero"); go.transform.SetParent(raiz.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mallaCharco;
            go.AddComponent<MeshRenderer>().sharedMaterial = pielMat;
            go.transform.position = sitio - new Vector3(Mathf.Sin(yawVaca), -0.04f, Mathf.Cos(yawVaca)) * 2.2f;
            go.transform.rotation = Quaternion.Euler(0, yawVaca * 57.3f + 20f, 0);
            go.transform.localScale = new Vector3(0.9f, 1f, 0.6f);
            { var p0 = go.transform.position; p0.y = Terreno.Altura(new Vector3(p0.x, 0, p0.z)) + 0.1f; go.transform.position = p0; }
            cuero = go.transform;
            if (charco == null) CrearCharco();
        }

        // ---------- perros cimarrones (lobo de Quaternius: corre, pelea y come del cuerpo) ----------
        class Perro
        {
            public GameObject go; public PlayableGraph g; public AnimationMixerPlayable mz;
            public AnimationClipPlayable[] pl = new AnimationClipPlayable[4]; public AnimationClip[] cl = new AnimationClip[4];
            public Vector3 pos; public float t, ataca, siguiente;
        }
        readonly List<Perro> perros2 = new List<Perro>();
        static readonly string[] CLIPS_PERRO = { "Idle", "Gallop", "Eating", "Attack" };

        void LiberarPerros()
        {
            foreach (var p in perros2) if (p.g.IsValid()) p.g.Destroy();
            perros2.Clear();
        }

        void PonerPerros()
        {
            if (perros2.Count > 0) return;
            var pre = Resources.Load<GameObject>("Faena/Wolf");
            if (pre == null) { Debug.LogWarning("[Faena] Falta Resources/Faena/Wolf"); return; }
            for (int i = 0; i < 3; i++)
            {
                var p = new Perro();
                p.go = Instantiate(pre, raiz.transform);
                Convertir(p.go, 0.15f);
                var b = new Bounds(); bool pri = true;
                foreach (var r in p.go.GetComponentsInChildren<Renderer>()) { if (pri) { b = r.bounds; pri = false; } else b.Encapsulate(r.bounds); }
                if (!pri && b.size.y > 0.01f) p.go.transform.localScale *= 0.8f / b.size.y;
                var an = p.go.GetComponent<Animator>(); if (an == null) an = p.go.AddComponent<Animator>();
                an.applyRootMotion = false;
                p.g = PlayableGraph.Create("Faena perro " + i);
                p.g.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                p.mz = AnimationMixerPlayable.Create(p.g, 4);
                foreach (var cl in Resources.LoadAll<AnimationClip>("Faena/Wolf"))
                {
                    string n = cl.name.Substring(cl.name.IndexOf('|') + 1);
                    int k = System.Array.IndexOf(CLIPS_PERRO, n); if (k >= 0 && p.cl[k] == null) p.cl[k] = cl;
                }
                for (int k = 0; k < 4; k++) { if (p.cl[k] == null) continue; p.pl[k] = AnimationClipPlayable.Create(p.g, p.cl[k]); p.g.Connect(p.pl[k], 0, p.mz, k); }
                var sal = AnimationPlayableOutput.Create(p.g, "perro", an); sal.SetSourcePlayable(p.mz); p.g.Play();
                float ang = Random.value * 6.28f + i * 2.1f;
                p.pos = sitio + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (18f + i * 3f);
                p.siguiente = Random.Range(2f, 5f); p.t = Random.value * 3f;
                perros2.Add(p);
            }
        }

        void MoverPerros(float dt)
        {
            for (int i = 0; i < perros2.Count; i++)
            {
                var p = perros2[i];
                float a = i * 2.6f + 1f;
                var meta = sitio + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (1.5f + 0.25f * i);
                var d = meta - p.pos; d.y = 0; float dist = d.magnitude;
                int k; Vector3 mira = d;
                p.t += dt;
                if (dist > 0.4f) { p.pos += d / dist * Mathf.Min(dist, 6.5f * dt); k = 1; }
                else
                {
                    mira = sitio - p.pos; k = 2;
                    p.siguiente -= dt;
                    if (p.ataca > 0) { p.ataca -= dt; k = 3; }
                    else if (p.siguiente <= 0) { p.ataca = 1f; p.siguiente = Random.Range(3f, 6f); p.t = 0; }
                }
                p.pos.y = Terreno.Altura(new Vector3(p.pos.x, 0, p.pos.z));
                if (mira.sqrMagnitude > 0.01f) p.go.transform.rotation = Quaternion.Slerp(p.go.transform.rotation, Quaternion.LookRotation(new Vector3(mira.x, 0, mira.z)), dt * 8f);
                p.go.transform.position = p.pos;
                if (p.g.IsValid() && p.cl[k] != null)
                {
                    for (int w = 0; w < 4; w++) p.mz.SetInputWeight(w, w == k ? 1f : 0f);
                    p.pl[k].SetTime(Mathf.Repeat(p.t * (k == 1 ? 1.4f : 1f), Mathf.Max(0.01f, p.cl[k].length)));
                    p.g.Evaluate(0f);
                }
            }
        }

        void PonerAves()
        {
            if (aves.Count > 0) return;
            for (int i = 0; i < 2; i++)
            {
                var b = ModelosFauna.Crear("carancho", raiz.transform);
                var p = sitio + new Vector3(Mathf.Cos(i * 3.4f + 0.5f), 0, Mathf.Sin(i * 3.4f + 0.5f)) * (6.5f + i);
                p.y = Terreno.Altura(new Vector3(p.x, 0, p.z));
                b.raiz.position = p; b.raiz.rotation = Conv.Rot(0, Mathf.Atan2(sitio.x - p.x, -(sitio.z - p.z)), 0);
                aves.Add(b);
            }
        }

        // ---------- terminar ----------
        void Cancelar()
        {
            juego.Decir("Santos hace un gesto: lo termina él.");
            Terminar(false, true);
        }

        void Terminar(bool exito, bool cancelado = false)
        {
            paso = Paso.Nada;
            if (cuchillo != null) { Destroy(cuchillo); cuchillo = null; }
            if (luchador != null) { luchador.arma = armaPrevia; luchador = null; }
            Niebla.VisionForzada = 0f;
            ikPeso = 0f;
            if (jug != null) { jug.Bloqueado = false; jug.AnimaOtro = false; }
            if (cam != null) { cam.PoseForzada = null; cam.VistaForzada = null; cam.FocoForzado = null; cam.PitchForzado = null; }
            if (santos != null) { santos.ControladoAfuera = false; santos.transform.SetPositionAndRotation(santosOrigen, santosRot); }
            if (juego != null && !libre) { juego.misionTitulo = "Tarea cumplida"; juego.misionTexto = cancelado ? "Hablá con Santos si querés intentarlo de nuevo." : "Hablá con Santos si querés carnear otro."; }
            // las moscas siguen al Gallego un buen rato
            if (!cancelado && jug != null)
            {
                var mo = Particulas.Crear("moscas del Gallego", jug.transform, new Vector3(0, 1.1f, 0), 30, 3f, new Vector2(0.012f, 0.025f), new Color(0.05f, 0.05f, 0.05f, 1f));
                var sh = mo.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.55f;
                var ru = mo.noise; ru.enabled = true; ru.strength = 1.8f; ru.frequency = 2f;
                var em = mo.emission; em.rateOverTime = 10f;
                var ma = mo.main; ma.simulationSpace = ParticleSystemSimulationSpace.World;
                Destroy(mo.gameObject, 90f);
            }
            // lo que queda se limpia solo después de un rato (los perros y las aves se quedan con eso)
            if (raiz != null) Destroy(raiz, cancelado ? 4f : 150f);
            resultado = ""; trazando = false; pausa = 0; asco = 0;
        }

        // ---------- pantalla ----------
        [System.NonSerialized] GUIStyle sTitulo, sTexto, sHabla;

        void OnGUI()
        {
            if (paso == Paso.Nada) return;
            if (sTitulo == null)
            {
                sTitulo = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.96f, 0.9f, 0.8f) } };
                sTexto = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = new Color(0.92f, 0.86f, 0.76f) } };
                sHabla = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Italic, normal = { textColor = new Color(1f, 0.95f, 0.85f) } };
            }
            var blanco = Texture2D.whiteTexture;
            if (corte > 0.01f) { GUI.color = new Color(0, 0, 0, Mathf.Clamp01(corte)); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), blanco); GUI.color = Color.white; }

            // el asco: se oscurece y enrojece la pantalla con un pulso
            if (asco > 0.01f)
            {
                GUI.color = new Color(0.25f, 0.05f, 0.03f, asco * (0.35f + 0.25f * Mathf.Sin(parpadeo * 8f)));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), blanco);
                GUI.color = Color.white;
                if (pausa > 0) GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 40), "Se te revuelve el estómago…", sTitulo);
            }

            // la barra de arriba: el paso y lo que hay que hacer
            float w = 560;
            var r = new Rect((Screen.width - w) / 2f, 24, w, 92);
            GUI.color = new Color(0.08f, 0.05f, 0.04f, 0.82f); GUI.DrawTexture(r, blanco); GUI.color = Color.white;
            GUI.Label(new Rect(r.x, r.y + 4, r.width, 28), "Faena", sTitulo);
            GUI.Label(new Rect(r.x + 14, r.y + 32, r.width - 28, 30), TextoPaso(), sTexto);
            if (paso != Paso.Esperar && paso != Paso.Cuerear && paso != Paso.Cierre)
            {
                var b = new Rect(r.x + 40, r.y + 68, r.width - 80, 12);
                GUI.color = new Color(0, 0, 0, 0.6f); GUI.DrawTexture(b, blanco);
                GUI.color = Color.Lerp(new Color(0.75f, 0.25f, 0.2f), new Color(0.85f, 0.7f, 0.3f), prog);
                GUI.DrawTexture(new Rect(b.x, b.y, b.width * Mathf.Clamp01(prog), b.height), blanco);
                GUI.color = Color.white;
            }
            if (paso == Paso.Achuras && achuraN < ACHURAS.Length)
                GUI.Label(new Rect(r.x, r.y + 84, r.width, 26), $"Sacando {ACHURAS[achuraN]}", sTexto);
            if (paso == Paso.Esperar)
                GUI.Label(new Rect(r.x, r.y + 64, r.width, 24), $"{Mathf.Max(0, Mathf.CeilToInt(10f - tPaso))} s", sTexto);

            if (paso == Paso.Cuerear) DibujarCortes(blanco);
            if (paso == Paso.Cierre)
            {
                var c = new Rect((Screen.width - 640) / 2f, Screen.height * 0.5f - 60, 640, 120);
                GUI.color = new Color(0.08f, 0.05f, 0.04f, 0.88f); GUI.DrawTexture(c, blanco); GUI.color = Color.white;
                GUI.Label(new Rect(c.x + 10, c.y + 8, c.width - 20, 52), resultado, sTexto);
                GUI.Label(new Rect(c.x + 10, c.y + 70, c.width - 20, 40), "[1] Dar las achuras a los chicos     [2] Llevártelas (sirven de carnada)", sTexto);
            }

            // lo que dice Santos
            if (hablaT > 0 && habla != "")
            {
                var h = new Rect((Screen.width - 760) / 2f, Screen.height - 110, 760, 60);
                GUI.color = new Color(0.06f, 0.04f, 0.03f, 0.8f); GUI.DrawTexture(h, blanco); GUI.color = Color.white;
                GUI.Label(new Rect(h.x + 12, h.y + 4, h.width - 24, h.height - 8), habla, sHabla);
            }
        }

        void DibujarCortes(Texture2D blanco)
        {
            var p = Panel;
            GUI.color = new Color(0.15f, 0.09f, 0.07f, 0.88f); GUI.DrawTexture(p, blanco);
            float x0 = p.x + 40, x1 = p.x + PW - 40;
            for (int i = 0; i < 3; i++)
            {
                bool hecho = i < cortesHechos, actual = i == cortesHechos;
                GUI.color = hecho ? new Color(0.5f + 0.4f * cortesNota[i], 0.85f - 0.4f * (1 - cortesNota[i]), 0.4f, 0.9f)
                          : actual ? new Color(0.96f, 0.9f, 0.75f, 0.95f) : new Color(0.6f, 0.55f, 0.5f, 0.45f);
                for (float x = x0; x < x1; x += 4f)
                    GUI.DrawTexture(new Rect(x, p.y + YCorte(i, Mathf.InverseLerp(x0, x1, x)) - 1.5f, 4, 3), blanco);
                GUI.color = Color.white;
                GUI.Label(new Rect(x0 - 40, p.y + YCorte(i, 0) - 30, 200, 22), CORTES[i], sTexto);
            }
            GUI.color = new Color(0.8f, 0.1f, 0.08f, 0.9f);
            foreach (var q in trazoPuntos) GUI.DrawTexture(new Rect(Mathf.Lerp(x0, x1, q.x) - 2.5f, p.y + q.y - 2.5f, 5, 5), blanco);
            if (cortesHechos < 3)
            {
                float cx = Mathf.Lerp(x0, x1, cuerU), cy = p.y + cuerY;
                GUI.color = new Color(1f, 0.95f, 0.8f, 1f); GUI.DrawTexture(new Rect(cx - 8, cy - 8, 16, 16), blanco);
                GUI.color = new Color(0.8f, 0.1f, 0.08f, 1f); GUI.DrawTexture(new Rect(cx - 5, cy - 5, 10, 10), blanco);
            }
            GUI.color = Color.white;
        }
    }
}
