using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Argentina1860
{
    /// Animación procedural del personaje: piernas, rodillas, brazos y codos que se balancean al caminar,
    /// y respiración y cabeceo en reposo (userData.animar del prototipo).
    /// Los modelos de Blender además reproducen clips de animación (Resources/Animaciones, de Mixamo): el clip se mezcla por peso sobre la pose procedural.
    public class AnimPersonaje
    {
        // ---------- clips (animaciones de Mixamo pasadas al esqueleto) ----------
        PlayableGraph grafo;
        AnimationPlayableOutput salidaClips;
        AnimationMixerPlayable mezclador;
        string[] nombresClips; AnimationClipPlayable[] playables; float[] pesos, objetivos;
        Transform[] todosHuesos; Vector3[] posReposo, escReposo; Quaternion[] rotReposo;

        // Los clips sin dedos, compartidos por todos los que tienen el mismo esqueleto. Antes cada persona se hacía sus copias: 700 MB en el pago.
        static readonly Dictionary<string, AnimationClip[]> clipsCompartidos = new Dictionary<string, AnimationClip[]>();

        static AnimationClip[] ClipsPara(Transform raiz)
        {
            var rutasDedos = RutasDedos(raiz);
            string clave = string.Join("|", rutasDedos);
            if (clipsCompartidos.TryGetValue(clave, out var hechos) && System.Array.TrueForAll(hechos, c => c != null)) return hechos;
            var cargados = Resources.LoadAll<AnimationClip>("Animaciones");
            // Los clips traen los dedos fijos en reposo y pisarían la mano cerrada o relajada que se arma por código: se les quitan esas curvas (en copias, sin tocar los archivos).
            if (rutasDedos.Count > 0)
            {
                for (int i = 0; i < cargados.Length; i++)
                {
                    var copia = Object.Instantiate(cargados[i]); copia.name = cargados[i].name; copia.hideFlags = HideFlags.DontSave;
                    foreach (var ruta in rutasDedos)
                        foreach (var prop in PROPS_TRANSFORM) copia.SetCurve(ruta, typeof(Transform), prop, null);
                    cargados[i] = copia;
                }
            }
            return clipsCompartidos[clave] = cargados;
        }

        void IniciarClips(Transform raiz)
        {
            var cargados = ClipsPara(raiz);
            if (cargados.Length == 0) return;
            var animator = raiz.GetComponent<Animator>();
            if (animator == null) animator = raiz.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null; animator.applyRootMotion = false;
            grafo = PlayableGraph.Create("clips_" + raiz.name);
            salidaClips = AnimationPlayableOutput.Create(grafo, "clips", animator);
            mezclador = AnimationMixerPlayable.Create(grafo, cargados.Length);
            int n = cargados.Length;
            nombresClips = new string[n]; playables = new AnimationClipPlayable[n]; pesos = new float[n]; objetivos = new float[n];
            for (int i = 0; i < n; i++)
            {
                nombresClips[i] = cargados[i].name;
                playables[i] = AnimationClipPlayable.Create(grafo, cargados[i]);
                grafo.Connect(playables[i], 0, mezclador, i);
                mezclador.SetInputWeight(i, 0f);
            }
            salidaClips.SetSourcePlayable(mezclador);
            salidaClips.SetWeight(0f);
            todosHuesos = raiz.GetComponentsInChildren<Transform>(true);
            posReposo = new Vector3[todosHuesos.Length]; rotReposo = new Quaternion[todosHuesos.Length]; escReposo = new Vector3[todosHuesos.Length];
            for (int i = 0; i < todosHuesos.Length; i++) { posReposo[i] = todosHuesos[i].localPosition; rotReposo[i] = todosHuesos[i].localRotation; escReposo[i] = todosHuesos[i].localScale; }
            grafo.Play();
        }

        static readonly string[] PROPS_TRANSFORM =
        {
            // Unity solo deja quitar la curva entera (no un eje suelto): por eso van los nombres sin ".x"
            "m_LocalRotation", "m_LocalPosition", "m_LocalScale", "m_LocalEuler",
        };

        /// Rutas (desde la raíz del animador) de todas las falanges de los dedos del modelo.
        static List<string> RutasDedos(Transform raiz)
        {
            var rutas = new List<string>();
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name;
                bool pie = n == "Toes_R" || n == "Toes_L";      // los clips doblan la punta del pie para arriba: el calzado queda con la punta en reposo
                if (!pie && (n.Length < 8 || !(n.StartsWith("Thumb_") || n.StartsWith("Index_") || n.StartsWith("Middle_") || n.StartsWith("Ring_") || n.StartsWith("Pinky_")))) continue;
                if (!pie && !char.IsDigit(n[n.IndexOf('_') + 1])) continue;
                var partes = new List<string>();
                for (var p = t; p != null && p != raiz; p = p.parent) partes.Add(p.name);
                partes.Reverse();
                rutas.Add(string.Join("/", partes));
            }
            return rutas;
        }

        int IndiceClip(string nombre) => nombresClips == null ? -1 : System.Array.IndexOf(nombresClips, nombre);
        public bool TieneClip(string nombre) => grafo.IsValid() && IndiceClip(nombre) >= 0;
        bool ConLocomocion => TieneClip("Reposo") && TieneClip("Caminar");

        /// Todos los huesos vuelven al reposo (la base sobre la que se pone la pose procedural o el clip).
        void ReposoLimpio()
        {
            if (todosHuesos == null) return;
            for (int i = 0; i < todosHuesos.Length; i++)
            {
                var t = todosHuesos[i];
                if (t == null) continue;
                t.localPosition = posReposo[i]; t.localRotation = rotReposo[i]; t.localScale = escReposo[i];
            }
        }

        /// Pide que un clip pese esto en la mezcla de este cuadro (los pesos se suavizan solos: las transiciones entre clips duran unos 0,25 s).
        void Pedir(string nombre, float peso) { int i = IndiceClip(nombre); if (i >= 0) objetivos[i] = Mathf.Max(objetivos[i], peso); }

        /// Aplica lo pedido. Sin pedidos, los clips se apagan y manda la pose procedural.
        void AplicarClips()
        {
            if (!grafo.IsValid()) return;
            float dt = Time.deltaTime, suma = 0;
            for (int i = 0; i < pesos.Length; i++)
            {
                // solo "Hablar" arranca desde el principio; reposo y marcha siguen su ciclo (Reposo empieza con la cabeza gacha y daba un sacudón)
                if (pesos[i] < 0.001f && objetivos[i] > 0f && (nombresClips[i] == "Hablar" || nombresClips[i].StartsWith("Esgrima") || EsAccion(nombresClips[i]))) playables[i].SetTime(0);
                pesos[i] = Mathf.MoveTowards(pesos[i], objetivos[i], dt * 3f);
                suma += pesos[i];
            }
            for (int i = 0; i < pesos.Length; i++) { mezclador.SetInputWeight(i, suma > 0.001f ? pesos[i] / suma : 0f); objetivos[i] = 0f; }
            salidaClips.SetWeight(Mathf.Min(1f, suma));
        }

        void ApagarClips()
        {
            if (!grafo.IsValid()) return;
            for (int i = 0; i < pesos.Length; i++) { pesos[i] = 0; mezclador.SetInputWeight(i, 0f); }
            salidaClips.SetWeight(0f);
        }

        // ---------- control externo de clips (esgrima, arco, etc.) ----------

        public bool HayClip(string nombre) => TieneClip(nombre);

        /// Vuelve un clip a su primer cuadro (para repetir la misma acción dos veces seguidas).
        public void Reiniciar(string nombre) { int i = IndiceClip(nombre); if (i >= 0 && grafo.IsValid()) playables[i].SetTime(0); }

        /// Clips de una sola acción (no se repiten: arrancan desde el principio al entrar y se quedan en la última pose). Los de ciclo (reposo, caminar, bloqueo sostenido) son los demás.
        public static bool EsAccion(string n)
        {
            if (n == "Agacharse" || n == "Levantarse" || n == "Saltar" || n == "CuchilloAtaque" || n == "CuchilloPunalada" || n == "GuardiaRota" || n == "BloqueoInicio" || n == "BloqueoImpacto") return true;
            if (n.StartsWith("Arco")) return true;
            if (n.StartsWith("Puno")) return !n.EndsWith("Reposo") && !n.EndsWith("Avanzar");
            if (n.StartsWith("Esgrima")) return n.Contains("Ataque") || n.Contains("Tajo") || n.Contains("Parada") || n.Contains("Golpe") || n.Contains("Muerte") || n.Contains("Patada") || n.Contains("Giro");
            return false;
        }

        /// Duración en segundos de un clip (0 si no existe).
        public float DuracionClip(string nombre) { int i = IndiceClip(nombre); return i >= 0 && grafo.IsValid() ? playables[i].GetAnimationClip().length : 0f; }

        /// Reproduce un clip por nombre (con el fundido de siempre entre clips). Llamarlo una vez por cuadro; los clips de una sola acción arrancan desde el principio
        /// al entrar. Devuelve cuántos segundos lleva reproduciéndose.
        public float Reproducir(string nombre, float velocidad = 1f)
        {
            if (!TieneClip(nombre)) return 0f;
            ReposoLimpio();
            Mano(0, PoseMano.Relajada, 0f); Mano(1, PoseMano.Relajada, 0f);   // los dedos no vienen en los clips: se cierran o se relajan acá
            Pedir(nombre, 1f);
            AplicarClips();
            var p = playables[IndiceClip(nombre)];
            p.SetSpeed(velocidad);          // velocidad del clip: sirve para acompasar los pasos con lo que se desplaza el personaje
            return (float)p.GetTime();
        }

        /// Pone el esqueleto en un instante de un clip, de golpe (sin fundido), para medir dónde queda un hueso en esa pose. El cuadro siguiente vuelve a mandar la animación normal.
        public void Muestrear(string nombre, float tiempo)
        {
            if (!TieneClip(nombre)) return;
            ReposoLimpio();
            int k = IndiceClip(nombre);
            for (int i = 0; i < pesos.Length; i++) { pesos[i] = i == k ? 1f : 0f; objetivos[i] = 0f; mezclador.SetInputWeight(i, pesos[i]); }
            salidaClips.SetWeight(1f);
            playables[k].SetTime(tiempo);
            grafo.Evaluate(0f);
        }

        static void Liberar(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
        public void Liberar() { if (grafo.IsValid()) grafo.Destroy(); }

        public Transform cuerpo, torso, cab;
        public readonly List<Transform> piernas = new List<Transform>(), rodillas = new List<Transform>();
        public readonly List<Transform> brazos = new List<Transform>(), codos = new List<Transform>();
        public bool vestido;
        /// Cuánto se cierran los brazos hacia el cuerpo respecto del reposo: un esqueleto exportado en pose A los trae abiertos (unos 0,34 rad).
        float aducir;
        float hablaW, cuerpoX;

        // ---------- manos y dedos (solo modelos con esqueleto) ----------
        public enum PoseMano { Relajada, Abierta, Senalar, Cuenta, PalmaArriba, Puno, Empunar, Gancho }
        /// La mano del arma (Hand_L) se cierra sobre el mango; con los puños, las dos manos se cierran.
        public bool EmpunaArma, PunosCerrados;
        /// Con el arco: Hand_R se cierra sobre la empuñadura y, al tensar, los dedos de Hand_L enganchan la cuerda.
        public bool EmpunaArco, TensaArco;
        // curvatura de cada dedo (0 estirado, 1 cerrado): pulgar, índice, medio, anular, meñique
        static readonly float[][] POSES =
        {
            new[] { 0.20f, 0.30f, 0.35f, 0.40f, 0.45f },   // Relajada
            new[] { 0.00f, 0.04f, 0.05f, 0.08f, 0.10f },   // Abierta
            new[] { 0.30f, 0.00f, 0.85f, 0.90f, 0.95f },   // Señalar
            new[] { 0.20f, 0.05f, 0.10f, 0.85f, 0.90f },   // Cuenta (dos dedos)
            new[] { 0.05f, 0.12f, 0.16f, 0.20f, 0.26f },   // PalmaArriba
            new[] { 0.70f, 0.90f, 0.95f, 0.95f, 0.95f },   // Puño
            new[] { 0.60f, 0.80f, 0.82f, 0.84f, 0.86f },   // Empuñar (cierra sobre un mango fino; medido con Arte/blender/empunar.py)
            new[] { 0.35f, 0.55f, 0.60f, 0.62f, 0.55f },   // Gancho (dedos en la cuerda del arco)
        };
        static readonly float[] MAX_DEDO = { 80f, 95f, 70f }, MAX_PULGAR = { 20f, 30f, 25f };   // grados por falange con curvatura 1
        struct Falange { public Transform t; public Quaternion reposo, cc; public Vector3 eje, sigue; }
        Falange[][,] dedos;          // [mano][dedo, falange]
        Falange[] muneca;            // [mano]
        float[][] curva;             // curvatura actual de cada dedo
        float[] flexMuneca;
        static readonly string[] NOMBRES_DEDO = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        Falange Enlazar(Transform t, Transform hijo, Vector3 dirPrevia)
        {
            var inv = Quaternion.Inverse(raizHuesos.rotation);
            var f = new Falange { t = t, reposo = t.localRotation, cc = inv * t.rotation };
            Vector3 d = hijo != null ? inv * (hijo.position - t.position) : dirPrevia;
            if (d.sqrMagnitude < 1e-8f) d = Vector3.down;
            d.Normalize();
            float x = (inv * (t.position - raizHuesos.position)).x;
            Vector3 palma = x > 0 ? Vector3.left : Vector3.right;           // la palma mira hacia el cuerpo
            var eje = Vector3.Cross(d, palma);
            f.eje = eje.sqrMagnitude < 1e-8f ? Vector3.forward : eje.normalized;   // gira de la dirección del dedo hacia la palma
            dirDedo = d; f.sigue = d * 0.024f;   // de la última articulación a la yema
            return f;
        }
        Vector3 dirDedo;

        // ---------- pesos de los dedos ----------
        // En los modelos de Blender los huesos de la mano llegan hasta las puntas, así que los vértices de los dedos quedaron atados en parte a la mano
        // (que no se dobla): al cerrar el puño las puntas quedaban estiradas, sobre todo el meñique. Acá se pasa ese peso al hueso de dedo más cercano.
        static readonly Dictionary<Mesh, Mesh> mallasArregladas = new Dictionary<Mesh, Mesh>();
        static readonly HashSet<Mesh> mallasListas = new HashSet<Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OlvidarMallas() { mallasArregladas.Clear(); mallasListas.Clear(); }   // el proyecto no recarga el dominio al dar Play

        /// Borra las mallas guardadas que ya no usa nadie (al cambiar de mundo, ver MemoriaPersonajes).
        internal static int SoltarMallas(HashSet<Mesh> uso)
        {
            int n = MemoriaPersonajes.Soltar(mallasArregladas, uso);
            mallasListas.RemoveWhere(m => m == null || !uso.Contains(m));
            return n;
        }

        static void ArreglarPesosDedos(Transform raiz)
        {
            foreach (var smr in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null || mallasListas.Contains(mesh)) continue;
                var bones = smr.bones;
                bool tieneManos = false;
                foreach (var b in bones) if (b != null && (b.name == "Hand_L" || b.name == "Hand_R")) tieneManos = true;
                if (!tieneManos) continue;
                if (mallasArregladas.TryGetValue(mesh, out var hecha)) { smr.sharedMesh = hecha; continue; }
                if (!mesh.isReadable) continue;
                bool propia = (mesh.hideFlags & HideFlags.DontSave) == HideFlags.DontSave;      // ya es una copia nuestra: se corrige ahí mismo, sin duplicarla
                var copia = propia ? mesh : Object.Instantiate(mesh); copia.name = mesh.name;
                var pesos = copia.boneWeights; var vs = copia.vertices; var bp = copia.bindposes;
                if (pesos.Length != vs.Length || bp.Length != bones.Length) { if (!propia) Liberar(copia); continue; }
                Vector3 PosBase(int i) => (Vector3)bp[i].inverse.GetColumn(3);
                int Indice(string n) { for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == n) return i; return -1; }
                bool cambio = false;
                foreach (var suf in new[] { "L", "R" })
                {
                    int ih = Indice("Hand_" + suf), im1 = Indice("Middle_1_" + suf);
                    if (ih < 0 || im1 < 0) continue;
                    // segmentos de los dedos (sin el pulgar), con la última falange alargada para cubrir la punta
                    var segs = new List<(int hueso, Vector3 a, Vector3 b)>();
                    bool completo = true;
                    foreach (var dedo in new[] { "Index", "Middle", "Ring", "Pinky" })
                    {
                        Vector3 prev = Vector3.zero;
                        for (int k = 1; k <= 3; k++)
                        {
                            int ib = Indice(dedo + "_" + k + "_" + suf);
                            if (ib < 0) { completo = false; break; }
                            Vector3 a = PosBase(ib), b;
                            if (k < 3) { int ic = Indice(dedo + "_" + (k + 1) + "_" + suf); if (ic < 0) { completo = false; break; } b = PosBase(ic); prev = b - a; }
                            else b = a + prev * 3f;
                            segs.Add((ib, a, b));
                        }
                    }
                    if (!completo) continue;
                    Vector3 mano = PosBase(ih), dedosDir = (PosBase(im1) - mano).normalized;
                    float nudillo = Vector3.Dot(PosBase(im1) - mano, dedosDir);
                    for (int v = 0; v < vs.Length; v++)
                    {
                        var w = pesos[v];
                        float hw = 0; int slot = -1;
                        if (w.boneIndex0 == ih && w.weight0 > 0) { hw = w.weight0; slot = 0; }
                        else if (w.boneIndex1 == ih && w.weight1 > 0) { hw = w.weight1; slot = 1; }
                        else if (w.boneIndex2 == ih && w.weight2 > 0) { hw = w.weight2; slot = 2; }
                        else if (w.boneIndex3 == ih && w.weight3 > 0) { hw = w.weight3; slot = 3; }
                        if (slot < 0) continue;
                        if (Vector3.Dot(vs[v] - mano, dedosDir) < nudillo) continue;   // la palma y el dorso siguen con la mano
                        int mejor = -1; float md = float.MaxValue;
                        foreach (var s in segs)
                        {
                            var ab = s.b - s.a; float t = Mathf.Clamp01(Vector3.Dot(vs[v] - s.a, ab) / Mathf.Max(1e-9f, ab.sqrMagnitude));
                            float d = (vs[v] - (s.a + ab * t)).sqrMagnitude;
                            if (d < md) { md = d; mejor = s.hueso; }
                        }
                        if (mejor < 0) continue;
                        // el peso de la mano pasa al hueso de dedo (si ya estaba entre los influyentes, se suma)
                        int[] bi = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
                        float[] bw = { w.weight0, w.weight1, w.weight2, w.weight3 };
                        int ya = -1; for (int q = 0; q < 4; q++) if (q != slot && bi[q] == mejor && bw[q] > 0) ya = q;
                        if (ya >= 0) { bw[ya] += hw; bw[slot] = 0; } else { bi[slot] = mejor; }
                        w.boneIndex0 = bi[0]; w.boneIndex1 = bi[1]; w.boneIndex2 = bi[2]; w.boneIndex3 = bi[3];
                        w.weight0 = bw[0]; w.weight1 = bw[1]; w.weight2 = bw[2]; w.weight3 = bw[3];
                        pesos[v] = w; cambio = true;
                    }
                }
                if (propia) { if (cambio) mesh.boneWeights = pesos; mallasListas.Add(mesh); }
                else if (cambio) { copia.boneWeights = pesos; mallasArregladas[mesh] = copia; mallasListas.Add(copia); smr.sharedMesh = copia; }
                else { Liberar(copia); mallasListas.Add(mesh); }
            }
        }

        void EnlazarManos(Transform raiz)
        {
            ArreglarPesosDedos(raiz);
            var d = new Falange[2][,];
            var m = new Falange[2];
            for (int i = 0; i < 2; i++)
            {
                string lado = i == 0 ? "R" : "L";
                d[i] = new Falange[5, 3];
                for (int j = 0; j < 5; j++)
                {
                    var falanges = new Transform[3];
                    for (int k = 0; k < 3; k++) falanges[k] = Buscar(raiz, NOMBRES_DEDO[j] + "_" + (k + 1) + "_" + lado);
                    if (System.Array.IndexOf(falanges, null) >= 0) return;   // el modelo no trae dedos
                    Vector3 previa = Vector3.down;
                    for (int k = 0; k < 3; k++)
                    {
                        d[i][j, k] = Enlazar(falanges[k], k < 2 ? falanges[k + 1] : null, previa);
                        previa = dirDedo;
                    }
                }
                var hueso = Buscar(raiz, "Hand_" + lado);
                var medio = Buscar(raiz, "Middle_1_" + lado);
                if (hueso == null) return;
                m[i] = Enlazar(hueso, medio, Vector3.down);
            }
            dedos = d; muneca = m;
            curva = new[] { (float[])POSES[0].Clone(), (float[])POSES[0].Clone() };
            flexMuneca = new float[2];
        }

        /// Lleva los dedos de la mano i (0 el lado +X, 1 el otro) hacia una pose, con transición suave. flex: flexión de la muñeca en radianes.
        public void Mano(int i, PoseMano pose, float flex = 0f)
        {
            if (dedos == null || i < 0 || i >= 2) return;
            if (PunosCerrados) pose = PoseMano.Puno;
            else if (i == 1 && EmpunaArma) pose = PoseMano.Empunar;
            else if (i == 0 && EmpunaArco) pose = PoseMano.Empunar;
            else if (i == 1 && TensaArco) pose = PoseMano.Gancho;
            float dt = Time.deltaTime;
            Cerrar(i, POSES[(int)pose], 4.5f);
            flexMuneca[i] = Mathf.MoveTowards(flexMuneca[i], flex, dt * 2.5f);
            var w = muneca[i];
            w.t.localRotation = w.reposo * Quaternion.Inverse(w.cc) * Quaternion.AngleAxis(flexMuneca[i] * Mathf.Rad2Deg, w.eje) * w.cc;
        }

        void Cerrar(int i, float[] objetivo, float vel)
        {
            for (int j = 0; j < 5; j++)
            {
                curva[i][j] = Mathf.MoveTowards(curva[i][j], objetivo[j], Time.deltaTime * vel);
                for (int k = 0; k < 3; k++)
                {
                    var f = dedos[i][j, k];
                    float ang = curva[i][j] * (j == 0 ? MAX_PULGAR[k] : MAX_DEDO[k]);
                    f.t.localRotation = f.reposo * Quaternion.Inverse(f.cc) * Quaternion.AngleAxis(ang, f.eje) * f.cc;
                }
            }
        }
        float Abre(float a) => a - aducir;

        // ---------- esqueleto (modelos hechos en Blender) ----------
        // El modelo de código tiene todos sus nodos con rotación de reposo nula y orientados como el "marco del prototipo" (girado 180° sobre Y).
        // Un esqueleto importado tiene sus propios ejes, así que cada hueso guarda su pose de reposo y las mismas rotaciones se le aplican en ese marco.
        struct Hueso { public Quaternion reposo, cb; public Vector3 pos; }
        Dictionary<Transform, Hueso> huesos;
        Transform raizHuesos;
        readonly List<Transform> pies = new List<Transform>(), puntas = new List<Transform>(), manos = new List<Transform>();
        bool conExtremos;

        Quaternion R(Transform t, float x, float y, float z)
        {
            var q = Conv.Rot(x, y, z);
            if (huesos != null && t != null && huesos.TryGetValue(t, out var h)) return h.reposo * Quaternion.Inverse(h.cb) * q * h.cb;
            return q;
        }

        Vector3 Pos(Transform t, float y)
        {
            var p = Conv.P(0, y, 0);
            if (huesos != null && t != null && huesos.TryGetValue(t, out var h))
            {
                var mundo = raizHuesos.TransformVector(p);
                return h.pos + (t.parent != null ? t.parent.InverseTransformVector(mundo) : mundo);
            }
            return p;
        }

        Vector3 Esc(Transform t, float x, float y, float z)
        {
            if (huesos != null && t != null && huesos.ContainsKey(t)) return Vector3.one * y;   // un hueso no escala por eje: respiración pareja
            return new Vector3(x, y, z);
        }

        void Guardar(Transform t)
        {
            if (t == null || huesos.ContainsKey(t)) return;
            var marco = raizHuesos.rotation * Quaternion.Euler(0, 180, 0);
            huesos[t] = new Hueso { reposo = t.localRotation, cb = Quaternion.Inverse(marco) * t.rotation, pos = t.localPosition };
        }

        static Transform Buscar(Transform raiz, string nombre)
        {
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true)) if (t.name == nombre) return t;
            return null;
        }

        /// Arma el animador sobre un esqueleto con los huesos nombrados como en Arte/blender/rig.py (Hips, Spine, Head, UpperLeg_R...).
        /// El índice 0 de piernas y brazos es el lado +X, igual que en el modelo de código.
        public static AnimPersonaje DesdeHuesos(Transform raiz)
        {
            var a = new AnimPersonaje { raizHuesos = raiz, huesos = new Dictionary<Transform, Hueso>() };
            a.cuerpo = Buscar(raiz, "Hips"); a.torso = Buscar(raiz, "Spine"); a.cab = Buscar(raiz, "Head");
            foreach (var lado in new[] { "R", "L" })
            {
                a.piernas.Add(Buscar(raiz, "UpperLeg_" + lado)); a.rodillas.Add(Buscar(raiz, "LowerLeg_" + lado));
                a.brazos.Add(Buscar(raiz, "UpperArm_" + lado)); a.codos.Add(Buscar(raiz, "LowerArm_" + lado));
            }
            if (a.cuerpo == null || a.cab == null || a.piernas.Contains(null) || a.brazos.Contains(null)) { Debug.LogWarning("AnimPersonaje: faltan huesos en " + raiz.name); return null; }
            foreach (var t in new[] { a.cuerpo, a.torso, a.cab }) a.Guardar(t);
            foreach (var l in new[] { a.piernas, a.rodillas, a.brazos, a.codos }) foreach (var t in l) a.Guardar(t);
            foreach (var lado in new[] { "R", "L" })
            {
                a.pies.Add(Buscar(raiz, "Foot_" + lado)); a.puntas.Add(Buscar(raiz, "Toes_" + lado)); a.manos.Add(Buscar(raiz, "Hand_" + lado));
            }
            a.conExtremos = !a.pies.Contains(null) && !a.puntas.Contains(null) && !a.manos.Contains(null);
            if (a.conExtremos) foreach (var t in a.pies) a.Guardar(t);
            a.aducir = 0.34f;
            a.EnlazarManos(raiz);
            a.IniciarClips(raiz);
            return a;
        }

        /// Sentado a caballo: muslos hacia adelante y abiertos, rodillas dobladas, manos en las riendas.
        public void Montar()
        {
            for (int i = 0; i < piernas.Count; i++) piernas[i].localRotation = R(piernas[i], -1.3f, 0, i == 0 ? -0.5f : 0.5f);
            foreach (var r in rodillas) r.localRotation = R(r, 1.25f, 0, 0);
            for (int i = 0; i < brazos.Count; i++) brazos[i].localRotation = R(brazos[i], -0.7f, 0, (i == 0 ? -1 : 1) * 0.1f);
            foreach (var c in codos) c.localRotation = R(c, -0.9f, 0, 0);
        }

        /// Jinete en movimiento: la pose de Montar con el vaivén del paso. fase: la del caballo; g: 0 quieto o al trote,
        /// 1 al galope (se inclina hacia adelante y acompaña la hamaca); t: tiempo, para la cabeza en reposo.
        /// Con silla (y un modelo con esqueleto) se sienta en el recado, calza los pies en los estribos y toma las riendas, mida lo que mida.
        public void Jinete(float fase, float v, float g, float t, SillaMontar silla = null, bool lanza = false)
        {
            if (cuerpo == null) return;
            ApagarClips();
            if (silla != null && silla.asiento != null && conExtremos) { JineteEnSilla(fase, v, g, t, silla, lanza); return; }
            Montar();
            float trote = Mathf.Min(1, v) * (1 - g);
            cuerpo.localPosition = Pos(cuerpo, Mathf.Abs(Mathf.Sin(fase)) * (0.05f * trote + 0.025f * g));
            cuerpo.localRotation = R(cuerpo, 0.12f * g + Mathf.Sin(fase) * 0.05f * g, 0, 0);   // positivo: hacia adelante (como Cocinando)
            torso.localScale = Esc(torso, 1, 1, 1);
            float reposo = 1 - Mathf.Min(1, v);
            cab.localRotation = R(cab, 0, Mathf.Sin(t * 0.37f) * 0.25f * reposo, 0);
        }

        void JineteEnSilla(float fase, float v, float g, float t, SillaMontar silla, bool lanza)
        {
            ReposoLimpio();
            Montar();
            var frente = raizHuesos.forward; var arriba = raizHuesos.up; var der = raizHuesos.right;
            float largo = Vector3.Distance(piernas[0].position, rodillas[0].position) + Vector3.Distance(rodillas[0].position, pies[0].position);
            float k = largo / 0.87f, quieto = 1 - Mathf.Min(1, v), trote = Mathf.Min(1, v) * (1 - g);
            // tronco: derecho y flojo; al galope se echa adelante y acompaña la hamaca del caballo
            cuerpo.localRotation = R(cuerpo, 0.02f + 0.10f * g + Mathf.Sin(fase) * 0.04f * g, 0, 0);
            torso.localRotation = R(torso, 0.05f + 0.12f * g - Mathf.Sin(fase) * 0.04f * g + Mathf.Sin(t * 1.4f) * 0.008f * quieto, 0, 0);
            cab.localRotation = R(cab, -0.05f - 0.16f * g, Mathf.Sin(t * 0.37f) * 0.25f * quieto, 0);
            // la cadera se apoya en el recado (y se despega apenas con cada tranco)
            var cadera = (piernas[0].position + piernas[1].position) * 0.5f;
            float rebote = Mathf.Abs(Mathf.Sin(fase)) * (0.035f * trote + 0.02f * g);
            cuerpo.position += silla.asiento.position + arriba * (0.085f * k + rebote) - cadera;
            // piernas: el pie calzado hasta la mitad en el estribo, punta apenas afuera y talón bajo; la rodilla abraza al caballo
            var marco = raizHuesos.rotation * Quaternion.Euler(0, 180, 0);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1 : -1;
                if (Vector3.Dot(piernas[i].position - silla.asiento.position, der) < 0) s = -1; else s = 1;
                var estribo = silla.estribos[Vector3.Dot(silla.estribos[0].position - silla.asiento.position, der) * s > 0 ? 0 : 1].position;
                var giro = Quaternion.AngleAxis(s * 14f, arriba) * Quaternion.AngleAxis(-6f, der);
                var pieRot = giro * marco * huesos[pies[i]].cb;
                pies[i].rotation = pieRot;
                var aPunta = puntas[i].position - pies[i].position;
                var tobillo = estribo + arriba * 0.035f - aPunta * 0.85f;
                DosHuesos(piernas[i], rodillas[i], pies[i], tobillo, frente + der * (s * 0.42f) + arriba * 0.25f);
                pies[i].rotation = pieRot;
            }
            // manos: una lleva las riendas adelante del recado; la otra descansa en el muslo
            int libre = 1, rienda = 0;
            float sr = Mathf.Sign(Vector3.Dot(brazos[rienda].position - silla.asiento.position, der));
            var tironea = Mathf.Sin(fase) * 0.03f * Mathf.Min(1, v);
            var palma = manos[rienda].position; DosHuesos(brazos[rienda], codos[rienda], manos[rienda], silla.asiento.position + frente * (0.30f + 0.08f * g + tironea) + arriba * (0.27f + 0.03f * g) + der * (sr * 0.05f), -frente * 0.6f - arriba + der * (sr * 0.45f));
            if (!lanza)
            {
                var muslo = Vector3.Lerp(piernas[libre].position, rodillas[libre].position, 0.62f);
                DosHuesos(brazos[libre], codos[libre], manos[libre], muslo + arriba * (0.125f * k), -frente * 0.8f - arriba * 0.5f - der * (sr * 0.6f));
                Mano(libre, PoseMano.Relajada, 0.25f);
            }
            Mano(rienda, PoseMano.Puno, 0.1f);
            silla.mano = Medio(rienda);
        }

        Transform[] nudillos;
        /// El nudillo del dedo medio: por ahí salen las riendas del puño.
        Transform Medio(int i)
        {
            if (nudillos == null) nudillos = new[] { Buscar(raizHuesos, "Middle_1_R"), Buscar(raizHuesos, "Middle_1_L") };
            return nudillos[i] != null ? nudillos[i] : manos[i];
        }

        /// Dobla una cadena de dos huesos (muslo y pierna, brazo y antebrazo) para que la punta llegue al destino, con la articulación hacia 'polo'.
        static void DosHuesos(Transform a, Transform b, Transform c, Vector3 destino, Vector3 polo)
        {
            float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
            var d = destino - a.position; float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(la - lb) + 0.02f, (la + lb) * 0.995f);
            var dir = d.normalized; var lado = Vector3.ProjectOnPlane(polo, dir).normalized;
            float cos = Mathf.Clamp((la * la + dist * dist - lb * lb) / (2 * la * dist), -1, 1);
            var codo = a.position + (dir * cos + lado * Mathf.Sqrt(1 - cos * cos)) * la;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, codo - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + dir * dist - b.position) * b.rotation;
        }

        /// Jinete a la carga con la lanza en ristre: el brazo de la lanza va al frente y estoca (estocada de 0 a 1); el otro sostiene.
        public void JineteLanza(float fase, float estocada, float t, SillaMontar silla = null)
        {
            Jinete(fase, 1f, 1f, t, silla, true);
            if (brazos.Count < 2) return;
            brazos[1].localRotation = R(brazos[1], -1.25f - estocada * 0.3f, 0, 0.12f);
            codos[1].localRotation = R(codos[1], -0.35f + estocada * 0.35f, 0, 0);
            if (silla != null && conExtremos) return;   // la otra mano ya lleva las riendas
            brazos[0].localRotation = R(brazos[0], -0.9f, 0, -0.3f);
            codos[0].localRotation = R(codos[0], -1.0f, 0, 0);
        }

        /// Sentado en un tronco, charlando: muslos adelante, rodillas dobladas, manos sobre las rodillas.
        /// gesto (0 a 1) levanta una mano como quien cuenta algo; mira gira la cabeza hacia los otros (radianes).
        /// baja: cuánto baja la cadera (con vestido, menos, porque no hay piernas).
        public void Sentado(float t, float gesto, float mira, float baja = 0.44f)
        {
            if (cuerpo == null) return;
            ApagarClips();
            for (int i = 0; i < piernas.Count; i++)
            {
                piernas[i].localRotation = R(piernas[i], -1.45f, 0, (i == 0 ? -1 : 1) * 0.14f);
                rodillas[i].localRotation = R(rodillas[i], 1.4f, 0, 0);
            }
            float abre = vestido ? 0.2f : 0.1f;
            for (int i = 0; i < brazos.Count; i++)
            {
                float dir = i == 0 ? -1 : 1, g = i == 1 ? gesto : 0;
                brazos[i].localRotation = R(brazos[i], -0.5f - g * 0.75f + Mathf.Sin(t * 4.1f) * 0.12f * g, 0, dir * abre);
                codos[i].localRotation = R(codos[i], -0.75f - g * 0.6f, 0, 0);
            }
            cuerpo.localPosition = Pos(cuerpo, -baja);
            cuerpo.localRotation = R(cuerpo, 0.12f, 0, 0);
            torso.localScale = Esc(torso, 1, 1 + Mathf.Sin(t * 0.9f) * 0.006f, 1);
            cab.localRotation = R(cab, 0.05f + Mathf.Sin(t * 0.31f) * 0.05f, mira, 0);
        }

        // ---------- a la mesa: torso, cabeza y manos que alcanzan un punto (ver Truco/ActorTruco) ----------
        /// Huesos que las demás poses no tocan: se guarda su reposo para devolverlos con SoltarMesa.
        Transform pecho, cuello; readonly Transform[] clavicula = new Transform[2]; Quaternion pecho0, cuello0; readonly Quaternion[] clavicula0 = new Quaternion[2]; bool mesaLista;

        void PrepararMesa()
        {
            if (mesaLista) return; mesaLista = true;
            pecho = Buscar(raizHuesos, "Chest"); cuello = Buscar(raizHuesos, "Neck");
            if (pecho != null) pecho0 = pecho.localRotation; if (cuello != null) cuello0 = cuello.localRotation;
            for (int i = 0; i < 2; i++) { var c = brazos[i].parent; if (c != null && c.name.StartsWith("Shoulder")) { clavicula[i] = c; clavicula0[i] = c.localRotation; } }
        }

        /// Deja el torso, el cuello y los hombros como estaban antes de sentarse a la mesa.
        public void SoltarMesa()
        {
            if (!mesaLista) return;
            torso.localRotation = R(torso, 0, 0, 0); if (pecho != null) pecho.localRotation = pecho0; if (cuello != null) cuello.localRotation = cuello0;
            for (int i = 0; i < 2; i++) if (clavicula[i] != null) clavicula[i].localRotation = clavicula0[i];
        }

        void Girar(Transform t, float x, float y, float z) { if (t != null) t.rotation = raizHuesos.rotation * Quaternion.Euler(x, y, z) * Quaternion.Inverse(raizHuesos.rotation) * t.rotation; }

        /// Sentado a la mesa. incl: se inclina hacia adelante; giro y ladeo del torso; hombros: los levanta (grados).
        public void SentadoMesa(float t, float baja, float incl, float giro, float ladeo, float hombros)
        {
            if (raizHuesos == null) return;
            PrepararMesa(); Sentado(t, 0, 0, baja); SoltarMesa();
            cuerpo.localRotation = R(cuerpo, 0.03f, 0, 0);
            Girar(torso, incl * 0.6f, giro * 0.5f, ladeo * 0.5f); Girar(pecho, incl * 0.4f, giro * 0.5f, ladeo * 0.5f);
            Girar(clavicula[0], 0, 0, -hombros); Girar(clavicula[1], 0, 0, hombros);
        }

        /// Orienta la cara respecto del cuerpo (grados): giro a la derecha, cabeceo hacia abajo, ladeo. El cuello acompaña.
        public void Cabeza(float giro, float cabeceo, float ladeo)
        {
            if (huesos == null || !huesos.TryGetValue(cab, out var h)) return;
            var q = raizHuesos.rotation * Quaternion.Euler(cabeceo, giro, ladeo) * Quaternion.Euler(0, 180, 0) * h.cb;
            if (cuello != null) cuello.rotation = Quaternion.Slerp(Quaternion.identity, q * Quaternion.Inverse(cab.rotation), 0.4f) * cuello.rotation;
            cab.rotation = q;
        }

        /// Cierra los dedos (0 a 1: pulgar, índice, medio, anular, meñique) sin tocar la muñeca. Mano 0: la izquierda; 1: la derecha.
        public void Dedos(int i, float[] objetivo, float vel) { if (dedos != null) { Cerrar(i, objetivo, vel); flexMuneca[i] = 0; muneca[i].t.localRotation = muneca[i].reposo; } }

        /// Nudillo del medio, hacia dónde apuntan los dedos y hacia dónde mira la palma.
        public bool MarcoMano(int i, out Vector3 nudillo, out Vector3 dir, out Vector3 palma)
        {
            nudillo = dir = palma = Vector3.zero; if (dedos == null) return false;
            nudillo = dedos[i][2, 0].t.position; dir = (nudillo - muneca[i].t.position).normalized;
            palma = Vector3.Cross(dir, dedos[i][1, 0].t.position - dedos[i][4, 0].t.position).normalized * (i == 0 ? -1 : 1);
            return true;
        }

        /// La mano i llega a un punto con esa orientación; el codo apunta hacia polo. Va después de la pose y de Dedos.
        public void Alcanzar(int i, Vector3 meta, Vector3 polo, Vector3 dir, Vector3 palma)
        {
            if (dedos == null) return;
            Transform a = brazos[i], b = codos[i], c = muneca[i].t;
            float ab = (b.position - a.position).magnitude, bc = (c.position - b.position).magnitude;
            var d = meta - a.position; float l = Mathf.Clamp(d.magnitude, Mathf.Abs(ab - bc) + 0.02f, (ab + bc) * 0.99f); d.Normalize();
            float cos = Mathf.Clamp((ab * ab + l * l - bc * bc) / (2 * ab * l), -1, 1);
            var codo = a.position + d * (ab * cos) + Vector3.ProjectOnPlane(polo - a.position, d).normalized * (ab * Mathf.Sqrt(1 - cos * cos));
            var fin = a.position + d * l;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, codo - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, fin - b.position) * b.rotation;
            // la muñeca no se quiebra más de 65 grados, y parte del giro lo hace el antebrazo
            var eje = (c.position - b.position).normalized; dir = Vector3.RotateTowards(eje, dir.normalized, 65 * Mathf.Deg2Rad, 0);
            MarcoMano(i, out _, out var d0, out var p0);
            var q = Quaternion.LookRotation(dir, palma) * Quaternion.Inverse(Quaternion.LookRotation(d0, p0)) * c.rotation;
            var dif = q * Quaternion.Inverse(c.rotation); if (dif.w < 0) dif = new Quaternion(-dif.x, -dif.y, -dif.z, -dif.w);
            var v = eje * Vector3.Dot(new Vector3(dif.x, dif.y, dif.z), eje); var giro = new Quaternion(v.x, v.y, v.z, dif.w).normalized;
            b.rotation = Quaternion.Slerp(Quaternion.identity, giro, 0.6f) * b.rotation; c.rotation = q;
        }

        /// Punta de un dedo (0 pulgar a 4 meñique).
        public Vector3 Punta(int i, int dedo) { var f = dedos[i][dedo, 2]; return f.t.position + f.t.rotation * Quaternion.Inverse(f.cc) * f.sigue; }

        /// Dobla un dedo hasta que la yema toca un punto (cada falange, 50 grados como mucho).
        public void Tocar(int i, int dedo, Vector3 punto, float peso)
        {
            if (dedos == null) return;
            var ini = new Quaternion[3]; for (int k = 0; k < 3; k++) ini[k] = dedos[i][dedo, k].t.localRotation;
            for (int n = 0; n < 8; n++) for (int k = 2; k >= 0; k--)
            {
                var t = dedos[i][dedo, k].t; var giro = Quaternion.FromToRotation(Punta(i, dedo) - t.position, punto - t.position);
                t.rotation = Quaternion.Slerp(Quaternion.identity, giro, 0.6f * peso) * t.rotation; t.localRotation = Quaternion.RotateTowards(ini[k], t.localRotation, 50f);
            }
        }

        /// Parado e inclinado sobre la olla o el asado: un brazo revuelve (o acomoda la carne) y el otro descansa.
        /// ritmo: vueltas del cucharón por segundo (más lento para el asado).
        public void Cocinando(float t, float ritmo = 0.45f)
        {
            if (cuerpo == null) return;
            ApagarClips();
            foreach (var p in piernas) p.localRotation = R(p, -0.12f, 0, 0);
            foreach (var r in rodillas) r.localRotation = R(r, 0.22f, 0, 0);
            float w = t * ritmo * Mathf.PI * 2;
            float abre = vestido ? 0.24f : 0.08f;
            if (brazos.Count > 1)
            {
                brazos[1].localRotation = R(brazos[1], -1.0f + Mathf.Sin(w) * 0.16f, 0, 0.12f + Mathf.Cos(w) * 0.18f);
                codos[1].localRotation = R(codos[1], -0.55f + Mathf.Cos(w) * 0.1f, 0, 0);
                brazos[0].localRotation = R(brazos[0], -0.25f, 0, -abre);
                codos[0].localRotation = R(codos[0], -0.9f, 0, 0);   // la mano en la cintura
            }
            cuerpo.localPosition = Pos(cuerpo, -0.04f);
            cuerpo.localRotation = R(cuerpo, 0.24f, 0, 0);
            torso.localScale = Esc(torso, 1, 1, 1);
            cab.localRotation = R(cab, 0.28f, Mathf.Sin(t * 0.27f) * 0.2f, 0);
        }

        /// Apuntando un fusil: piernas separadas, brazos al frente, mejilla en la culata. retroceso (0 a 1) es el culatazo del disparo y se va apagando.
        public void Apuntar(float t, float retroceso)
        {
            if (cuerpo == null || brazos.Count < 2) return;
            ApagarClips();
            piernas[0].localRotation = R(piernas[0], 0.05f, 0, -0.12f);
            piernas[1].localRotation = R(piernas[1], -0.25f, 0, 0.12f);
            rodillas[0].localRotation = R(rodillas[0], 0.08f, 0, 0);
            rodillas[1].localRotation = R(rodillas[1], 0.18f, 0, 0);
            brazos[1].localRotation = R(brazos[1], -1.3f - retroceso * 0.08f, 0, 0.18f);
            codos[1].localRotation = R(codos[1], -0.3f, 0, 0);
            brazos[0].localRotation = R(brazos[0], -1.15f, 0, -0.4f);
            codos[0].localRotation = R(codos[0], -1.0f, 0, 0);
            cuerpo.localPosition = Pos(cuerpo, -0.03f - retroceso * 0.02f);
            cuerpo.localRotation = R(cuerpo, 0.03f - retroceso * 0.1f, 0.25f, 0);
            if (torso != null) torso.localScale = Esc(torso, 1, 1 + Mathf.Sin(t * 1.3f) * 0.005f, 1);
            cab.localRotation = R(cab, 0.05f, -0.2f, 0.1f);
        }

        // ---------- transiciones suaves ----------
        Dictionary<Transform, (Quaternion r, Vector3 p)> suaves;

        /// Filtra la pose de este cuadro: cada hueso del cuerpo se acerca a su pose nueva en vez de saltar (pasar de parado a rodilla en tierra,
        /// de caminar a cargar, etc.). Se llama después de la pose, una vez por cuadro. rapidez: 9 tarda unos 0,25 s en asentarse.
        public void Suavizar(float dt, float rapidez = 9f)
        {
            if (cuerpo == null) return;
            if (suaves == null) suaves = new Dictionary<Transform, (Quaternion r, Vector3 p)>();
            float k = 1f - Mathf.Exp(-rapidez * dt);
            void Uno(Transform t)
            {
                if (t == null) return;
                if (!suaves.TryGetValue(t, out var s)) { suaves[t] = (t.localRotation, t.localPosition); return; }
                var r = Quaternion.Slerp(s.r, t.localRotation, k);
                var p = Vector3.Lerp(s.p, t.localPosition, k);
                t.localRotation = r; t.localPosition = p;
                suaves[t] = (r, p);
            }
            Uno(cuerpo); Uno(torso); Uno(cab);
            foreach (var l in new[] { piernas, rodillas, brazos, codos }) foreach (var t in l) Uno(t);
        }

        /// Atacando la carga de un cañón con la baqueta: inclinado hacia la boca, los dos brazos empujan y tiran al ritmo de fase (radianes).
        /// Devuelve cuánto avanza la baqueta (0 a 1), para mover el palo.
        public float Atacar(float fase)
        {
            float s = 0.5f + 0.5f * Mathf.Sin(fase);
            if (cuerpo == null || brazos.Count < 2) return s;
            ApagarClips();
            piernas[0].localRotation = R(piernas[0], 0.18f, 0, -0.14f);
            piernas[1].localRotation = R(piernas[1], -0.5f, 0, 0.12f);
            rodillas[0].localRotation = R(rodillas[0], 0.12f, 0, 0);
            rodillas[1].localRotation = R(rodillas[1], 0.55f, 0, 0);
            brazos[1].localRotation = R(brazos[1], -0.95f - 0.25f * s, 0, 0.12f);
            codos[1].localRotation = R(codos[1], -0.9f + 0.6f * s, 0, 0);
            brazos[0].localRotation = R(brazos[0], -0.95f - 0.25f * s, 0, -0.12f);
            codos[0].localRotation = R(codos[0], -0.9f + 0.6f * s, 0, 0);
            cuerpo.localPosition = Pos(cuerpo, -0.06f);
            cuerpo.localRotation = R(cuerpo, 0.3f + 0.12f * s, 0, 0);
            cab.localRotation = R(cab, 0.2f, 0, 0);
            return s;
        }

        /// Apuntando con una rodilla en tierra (la fila de adelante de una línea de tiradores).
        public void ApuntarRodilla(float t, float retroceso)
        {
            if (cuerpo == null || brazos.Count < 2) return;
            ApagarClips();
            piernas[0].localRotation = R(piernas[0], 0.25f, 0, -0.15f);          // la pierna de atrás apoya la rodilla
            rodillas[0].localRotation = R(rodillas[0], 1.5f, 0, 0);
            piernas[1].localRotation = R(piernas[1], -1.35f, 0, 0.1f);           // la de adelante, doblada, con el pie en el suelo
            rodillas[1].localRotation = R(rodillas[1], 1.4f, 0, 0);
            brazos[1].localRotation = R(brazos[1], -1.3f - retroceso * 0.08f, 0, 0.18f);
            codos[1].localRotation = R(codos[1], -0.3f, 0, 0);
            brazos[0].localRotation = R(brazos[0], -1.15f, 0, -0.4f);
            codos[0].localRotation = R(codos[0], -1.0f, 0, 0);
            cuerpo.localPosition = Pos(cuerpo, -0.42f - retroceso * 0.02f);
            cuerpo.localRotation = R(cuerpo, 0.08f - retroceso * 0.1f, 0.25f, 0);
            cab.localRotation = R(cab, 0.05f, -0.2f, 0.1f);
        }

        /// Recargando el fusil: lo baja, la cabeza mira las manos y los brazos trabajan (baqueta, cartucho).
        public void Recargar(float t)
        {
            if (cuerpo == null || brazos.Count < 2) return;
            ApagarClips();
            piernas[0].localRotation = R(piernas[0], 0.04f, 0, -0.1f);
            piernas[1].localRotation = R(piernas[1], -0.1f, 0, 0.1f);
            rodillas[1].localRotation = R(rodillas[1], 0.1f, 0, 0);
            brazos[1].localRotation = R(brazos[1], -0.75f + Mathf.Sin(t * 7f) * 0.12f, 0, 0.2f);
            codos[1].localRotation = R(codos[1], -1.1f + Mathf.Sin(t * 7f + 1f) * 0.15f, 0, 0);
            brazos[0].localRotation = R(brazos[0], -0.65f, 0, -0.35f);
            codos[0].localRotation = R(codos[0], -1.2f, 0, 0);
            cuerpo.localPosition = Pos(cuerpo, -0.02f);
            cuerpo.localRotation = R(cuerpo, 0.12f, 0.2f, 0);
            cab.localRotation = R(cab, 0.35f, -0.1f, 0);
        }

        /// Acercando la mecha al oído del cañón: inclinado, un brazo estirado al frente y abajo.
        public void Encender(float t)
        {
            if (cuerpo == null || brazos.Count < 2) return;
            ApagarClips();
            piernas[0].localRotation = R(piernas[0], 0.1f, 0, -0.12f);
            piernas[1].localRotation = R(piernas[1], -0.45f, 0, 0.12f);
            rodillas[1].localRotation = R(rodillas[1], 0.5f, 0, 0);
            brazos[1].localRotation = R(brazos[1], -1.1f, 0, 0.1f);
            codos[1].localRotation = R(codos[1], -0.15f + Mathf.Sin(t * 20f) * 0.04f, 0, 0);
            brazos[0].localRotation = R(brazos[0], -0.35f, 0, -0.3f);
            codos[0].localRotation = R(codos[0], -0.6f, 0, 0);
            cuerpo.localPosition = Pos(cuerpo, -0.08f);
            cuerpo.localRotation = R(cuerpo, 0.42f, 0, 0);
            cab.localRotation = R(cab, 0.15f, 0, 0);
        }

        /// Parado, conversando: se acomoda sobre una pierna y respira; al hablar gesticula con una mano y el antebrazo, asiente y se inclina un poco hacia
        /// quien escucha. habla: si es él quien habla ahora. t: tiempo en segundos.
        /// Cuánto pesa el clip "Hablar" frente al reposo cuando alguien habla (1 = el clip entero, 0 = quieto).
        public const float INTENSIDAD_HABLA = 0.4f;

        public void Conversar(float t, bool habla)
        {
            if (cuerpo == null) return;
            float dt = Time.deltaTime;
            hablaW = Mathf.MoveTowards(hablaW, habla ? 1f : 0f, dt * 2.5f);
            float w = hablaW;
            ReposoLimpio();
            // el clip de Mixamo gesticula como caricatura: al hablar se mezcla con el reposo para que los gestos queden a menos de la mitad
            if (ConLocomocion && TieneClip("Hablar")) { if (habla) { Pedir("Hablar", INTENSIDAD_HABLA); Pedir("Reposo", 1f - INTENSIDAD_HABLA); } else Pedir("Reposo", 1f); Mano(0, PoseMano.Relajada, 0f); Mano(1, habla ? PoseMano.Abierta : PoseMano.Relajada, 0f); AplicarClips(); return; }
            // postura: el peso pasa de una pierna a la otra muy despacio
            float peso = Mathf.Sin(t * 0.42f);
            for (int i = 0; i < piernas.Count; i++)
            {
                float lado = i == 0 ? 1 : -1;
                piernas[i].localRotation = R(piernas[i], -0.03f + lado * peso * 0.02f, 0, lado * peso * 0.035f);
                rodillas[i].localRotation = R(rodillas[i], 0.03f + Mathf.Max(0, lado * peso) * 0.07f, 0, 0);
            }
            cuerpo.localPosition = Pos(cuerpo, -Mathf.Abs(peso) * 0.006f);
            cuerpo.localRotation = R(cuerpo, 0.02f + w * 0.02f, Mathf.Sin(t * 0.31f) * 0.05f, peso * 0.03f);
            torso.localScale = Esc(torso, 1, 1 + Mathf.Sin(t * 1.3f) * 0.007f, 1);
            if (torso != null) torso.localRotation = R(torso, 0.03f + w * (0.05f + 0.025f * Mathf.Sin(t * 1.9f)), Mathf.Sin(t * 0.37f + 1f) * 0.06f, -peso * 0.02f);
            // brazos: reposo con vaivén mínimo; al hablar, el derecho dibuja gestos y el izquierdo acompaña a veces
            for (int i = 0; i < brazos.Count; i++)
            {
                float dir = i == 0 ? -1 : 1;
                float gesto = i == 1 ? w : w * 0.35f * (0.5f + 0.5f * Mathf.Sin(t * 0.9f + 2f));
                float oleada = 0.5f + 0.5f * Mathf.Sin(t * (i == 1 ? 2.3f : 1.4f) + i);
                float abre = Abre(vestido ? 0.24f : 0.05f);
                brazos[i].localRotation = R(brazos[i], -0.05f - gesto * (0.45f + 0.35f * oleada) + Mathf.Sin(t * 0.5f + i) * 0.015f, 0, dir * (abre + 0.04f) + dir * gesto * 0.22f * Mathf.Sin(t * 1.7f + i));
                codos[i].localRotation = R(codos[i], -0.18f - gesto * (0.55f + 0.45f * Mathf.Sin(t * 2.9f + 1f + i) * 0.5f), 0, 0);
            }
            // manos: al hablar, la activa cambia de seña cada tanto (abierta, señalando, palma arriba, contando); la otra descansa
            if (dedos != null)
            {
                int tramo = Mathf.FloorToInt(t * 0.5f);
                PoseMano[] senas = { PoseMano.Abierta, PoseMano.Senalar, PoseMano.PalmaArriba, PoseMano.Cuenta, PoseMano.Abierta, PoseMano.Relajada, PoseMano.PalmaArriba };
                var sena = senas[Mathf.Abs(tramo * 7919 + 13) % senas.Length];
                Mano(1, w > 0.4f ? sena : PoseMano.Relajada, w * (0.15f + 0.2f * Mathf.Sin(t * 1.9f)));
                Mano(0, w > 0.4f && Mathf.Sin(t * 0.7f + 2f) > 0.6f ? PoseMano.Abierta : PoseMano.Relajada, w * 0.08f * Mathf.Sin(t * 1.3f));
            }
            // cabeza: asiente al hablar, mueve apenas al escuchar
            cab.localRotation = R(cab, 0.03f + w * 0.07f * Mathf.Sin(t * 2.1f), Mathf.Sin(t * 0.33f) * (0.12f - 0.07f * w), Mathf.Sin(t * 0.23f) * 0.04f);
        }

        /// t: fase del paso; v: 0 quieto, 1 caminando, 1.35 corriendo.
        public void Animar(float t, float v)
        {
            if (cuerpo == null) return;
            ReposoLimpio();
            if (ConLocomocion)
            {
                if (v <= 0.02f) Pedir("Reposo", 1f);
                else if (v <= 1f || !TieneClip("Correr")) { Pedir("Caminar", Mathf.Min(1f, v)); Pedir("Reposo", 1f - Mathf.Min(1f, v)); }
                else { float k = Mathf.Clamp01((v - 1f) / 0.35f); Pedir("Caminar", 1 - k); Pedir("Correr", k); }
                Mano(0, PoseMano.Relajada, 0f); Mano(1, PoseMano.Relajada, 0f);
                AplicarClips();
                return;
            }
            float a = Mathf.Sin(t) * 0.6f * v;
            for (int i = 0; i < piernas.Count; i++)
            {
                float fase = i == 0 ? t : t + Mathf.PI;
                piernas[i].localRotation = R(piernas[i], Mathf.Sin(fase) * 0.6f * v, 0, 0);
                rodillas[i].localRotation = R(rodillas[i], Mathf.Max(0, Mathf.Sin(fase - 1.3f)) * 0.9f * v, 0, 0);
            }
            float abre = vestido ? 0.24f : 0.05f;
            for (int i = 0; i < brazos.Count; i++)
            {
                float dir = i == 0 ? -1 : 1;
                brazos[i].localRotation = R(brazos[i], dir * a * 0.75f, 0, dir * Abre(abre));
                codos[i].localRotation = R(codos[i], -0.18f - Mathf.Max(0, dir * -a) * 0.9f * (v != 0 ? 1 : 0), 0, 0);
            }
            Mano(0, PoseMano.Relajada, 0f); Mano(1, PoseMano.Relajada, 0f);
            float reposo = 1 - Mathf.Min(1, v);
            cuerpo.localPosition = Pos(cuerpo, Mathf.Abs(Mathf.Sin(t)) * 0.04f * v);
            cuerpo.localRotation = R(cuerpo, 0, Mathf.Sin(t) * 0.08f * v, 0);
            torso.localScale = Esc(torso, 1, 1 + Mathf.Sin(t * 0.9f) * 0.006f * reposo, 1);
            cab.localRotation = R(cab, 0, Mathf.Sin(t * 0.37f) * 0.25f * reposo, Mathf.Sin(t * 0.23f) * 0.05f * reposo);
        }
    }
}
