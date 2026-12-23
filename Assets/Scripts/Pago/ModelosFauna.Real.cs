using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Argentina1860
{
    /// Animales del mundo con los modelos animados de Quaternius (CC0) en vez de las formas simples: vaca, perro (el lobo del pack) y caballo.
    /// Si falta el modelo, se usa el animal de formas simples de siempre.
    public static partial class ModelosFauna
    {
        public static bool UsarModelosReales = true;
        /// Caballo criollo: reemplaza la malla del caballo de Quaternius (las animaciones son las mismas). Una escena puede poner otro.
        public static CaballoDatos CaballoNuevo
        {
            get { if (caballoNuevo == null) caballoNuevo = Resources.Load<CaballoDatos>("CaballoCriollo"); return caballoNuevo; }
            set { caballoNuevo = value; }
        }
        static CaballoDatos caballoNuevo;
        /// Recado, cabezada y cabestro al palenque. Sin el caballo nuevo no hace nada.
        public static bool Ensillar(Bicho b, bool atar = false)
        {
            if (CaballoNuevo == null || b == null || b.modelo == null) return false;
            CaballoNuevo.Ensillar(b.modelo);
            if (atar) Cabestro.Atar(b.modelo, CaballoNuevo.soga);
            return true;
        }

        static Bicho Real(string esp, Transform padre)
        {
            if (!UsarModelosReales) return null;
            switch (esp)
            {
                case "vaca": return ArmarReal("Faena/Cow", padre, "vaca", 1.45f, null);
                case "perro": return ArmarReal("Faena/Wolf", padre, "perro", 0.62f, null);
            }
            return null;
        }

        static Bicho RealCaballo(Transform padre, string color) => UsarModelosReales ? ArmarReal("Faena/Horse", padre, "caballo", CaballoNuevo != null ? 2.42f : 2.3f, color) : null;

        static Bicho ArmarReal(string recurso, Transform padre, string nombre, float alto, string tinte)
        {
            var pre = Resources.Load<GameObject>(recurso);
            if (pre == null) return null;
            var raizGO = new GameObject(nombre);
            raizGO.transform.SetParent(padre, false);
            var m = Object.Instantiate(pre, raizGO.transform);
            m.name = "modelo";
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            bool nuevo = nombre == "caballo" && CaballoNuevo != null;
            if (nuevo) CaballoNuevo.Vestir(m, tinte);

            // materiales del mundo con los colores del modelo (el del caballo, teñido con el pelaje pedido)
            Color? tin = string.IsNullOrEmpty(tinte) ? (Color?)null : Conv.Hex(tinte);
            if (!nuevo) foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; var nuevos = new Material[ms.Length];
                for (int i = 0; i < ms.Length; i++)
                {
                    var c = new Color(0.5f, 0.4f, 0.3f);
                    if (ms[i] != null) { if (ms[i].HasProperty("_BaseColor")) c = ms[i].GetColor("_BaseColor"); else if (ms[i].HasProperty("_Color")) c = ms[i].GetColor("_Color"); }
                    if (tin.HasValue && c.grayscale > 0.15f) c = Color.Lerp(c, tin.Value, 0.7f);
                    nuevos[i] = Paleta.Mat("#" + ColorUtility.ToHtmlStringRGB(c));
                }
                r.sharedMaterials = nuevos;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }

            // que mire hacia -Z (el frente de los animales del mundo): se orienta según dónde está la cabeza
            Transform cab = null;
            foreach (var t in m.GetComponentsInChildren<Transform>()) if (t.name.ToLowerInvariant().Contains("head")) { cab = t; break; }
            var b = Medir(m);
            if (cab != null)
            {
                var d = raizGO.transform.InverseTransformPoint(cab.position) - raizGO.transform.InverseTransformPoint(b.center); d.y = 0;
                if (d.sqrMagnitude > 0.0025f) m.transform.localRotation = Quaternion.Euler(0, Vector3.SignedAngle(d, Vector3.back, Vector3.up), 0);
            }
            b = Medir(m);
            if (b.size.y > 0.01f) m.transform.localScale *= alto / b.size.y;
            b = Medir(m);
            var rp = raizGO.transform.position;
            m.transform.position += new Vector3(rp.x - b.center.x, rp.y - b.min.y, rp.z - b.center.z);

            var bicho = new Bicho { raiz = raizGO.transform, modelo = m };
            bicho.IniciarAnimacion(recurso);
            Pisadas.Registrar(raizGO.transform, nombre);
            return bicho;
        }

        static Bounds Medir(GameObject go)
        {
            var b = new Bounds(); bool pri = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (pri) { b = r.bounds; pri = false; } else b.Encapsulate(r.bounds); }
            return b;
        }
    }

    public partial class Bicho
    {
        public GameObject modelo;
        PlayableGraph grafo; AnimationMixerPlayable mez;
        AnimationClip[] cl; AnimationClipPlayable[] pl; float[] tc, pesos;
        Vector3 ultimaPos; float velSuave; int frameMov = -1, ident;
        static int contador;
        static readonly string[] CLIPS = { "Idle", "Walk", "Gallop", "Eating", "Attack", "Death", "Hit" };
        float golpeadoT; bool muriendo;
        public bool TieneMuerte => cl != null && cl.Length > 5 && cl[5] != null;
        /// Muerte con la animación del modelo (cae y queda tendido); sigue tendido hasta Revivir.
        public void Morir() { if (muriendo) return; muriendo = true; if (tc != null) tc[5] = 0f; }
        public void Revivir() { muriendo = false; }
        /// Sacudón al recibir un golpe, sin morir.
        public void Golpeado() { golpeadoT = 0.5f; if (tc != null) tc[6] = 0f; }
        float ataqueT;
        /// Embestida, mordisco o coz: se ve el clip de ataque del modelo (si tiene).
        public void Atacar() { ataqueT = 0.9f; if (tc != null) tc[4] = 0f; }

        public bool IniciarAnimacion(string recurso)
        {
            var an = modelo.GetComponent<Animator>(); if (an == null) an = modelo.AddComponent<Animator>();
            an.applyRootMotion = false;
            cl = new AnimationClip[CLIPS.Length]; pl = new AnimationClipPlayable[CLIPS.Length]; tc = new float[CLIPS.Length]; pesos = new float[CLIPS.Length];
            foreach (var c in Resources.LoadAll<AnimationClip>(recurso))
            {
                if (c.name.Contains("__preview__")) continue;
                string n = c.name.Substring(c.name.IndexOf((char)124) + 1);
                if (n.Contains("HitReact")) { if (cl[6] == null || n.EndsWith("Left")) cl[6] = c; continue; }
                if (n.StartsWith("Attack")) { if (cl[4] == null || n == "Attack_Headbutt") { cl[4] = c; } continue; }
                int k = System.Array.IndexOf(CLIPS, n); if (k >= 0 && cl[k] == null) cl[k] = c;
            }
            if (cl[0] == null) return false;
            grafo = PlayableGraph.Create("animal " + modelo.name);
            grafo.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mez = AnimationMixerPlayable.Create(grafo, CLIPS.Length);
            for (int i = 0; i < CLIPS.Length; i++) { if (cl[i] == null) continue; pl[i] = AnimationClipPlayable.Create(grafo, cl[i]); grafo.Connect(pl[i], 0, mez, i); }
            var sal = AnimationPlayableOutput.Create(grafo, "animal", an); sal.SetSourcePlayable(mez);
            grafo.Play();
            pesos[0] = 1f; mez.SetInputWeight(0, 1f);
            ultimaPos = raiz.position; ident = contador++; tc[0] = Random.value * cl[0].length;
            modelo.AddComponent<LiberaGrafo>().Grafo = grafo;
            return true;
        }

        /// Elige el clip según lo rápido que se mueve el animal (quieto, paso o galope; pastando si se pide) y lo avanza.
        void ActualizarModelo(bool pasta)
        {
            if (!grafo.IsValid() || frameMov == Time.frameCount) return;
            frameMov = Time.frameCount;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var p = raiz.position;
            float v = new Vector2(p.x - ultimaPos.x, p.z - ultimaPos.z).magnitude / dt; ultimaPos = p;
            if (v > 40f) v = 0f;   // un salto de lugar, no una carrera
            velSuave = Mathf.Lerp(velSuave, v, 1f - Mathf.Exp(-dt * 6f));
            ataqueT -= dt;
            golpeadoT -= dt;
            int k = muriendo && cl[5] != null ? 5 : ataqueT > 0f && cl[4] != null ? 4 : golpeadoT > 0f && cl[6] != null ? 6 : pasta && cl[3] != null ? 3 : velSuave < 0.15f ? 0 : velSuave < 3.6f ? 1 : 2;
            if (cl[k] == null) k = 0;
            for (int i = 0; i < pesos.Length; i++)
            {
                if (cl[i] == null) continue;
                pesos[i] = Mathf.MoveTowards(pesos[i], i == k ? 1f : 0f, dt / (i == 4 || i == 6 ? 0.08f : 0.22f));
                mez.SetInputWeight(i, pesos[i]);
                if (pesos[i] <= 0f) continue;
                float vel = i == 1 ? Mathf.Clamp(velSuave / 1.3f, 0.5f, 1.6f) : i == 2 ? Mathf.Clamp(velSuave / 6f, 0.7f, 1.4f) : i == 4 ? Mathf.Clamp(cl[4].length / 1.0f, 0.6f, 2.2f) : 1f;
                tc[i] += dt * vel;
                pl[i].SetTime(i >= 4 ? Mathf.Min(tc[i], cl[i].length) : Mathf.Repeat(tc[i], Mathf.Max(0.01f, cl[i].length)));
            }
            if (k == 0 && pesos[0] >= 1f && (Time.frameCount + ident) % 3 != 0) return;   // quietos se actualizan cada tanto, para no gastar
            grafo.Evaluate(0f);
        }
    }

    public class LiberaGrafo : MonoBehaviour
    {
        public PlayableGraph Grafo;
        void OnDestroy() { if (Grafo.IsValid()) Grafo.Destroy(); }
    }
}
