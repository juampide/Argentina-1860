#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Herramienta de desarrollo (solo en el editor): la defensa del pueblo contra la carga (F6 en MultitudPrueba).
    /// F2: dos filas de 7 tiradores (la de adelante con una rodilla en tierra, la de atrás de pie) a 12 m delante de la cámara. Cada uno
    /// apunta, dispara con su demora, recarga unos segundos y vuelve a apuntar.
    /// F3: un cañón de campaña con tres artilleros, a la derecha: dos lo cargan por la boca, el tercero va con la mecha al oído, la acerca (chispa),
    /// todos se apartan y el cañón dispara con retroceso, humo y explosión del impacto. Se repite cada 13 s.
    /// F5: cambia la dirección del viento. Con F2 o F3 otra vez se retira todo.
    /// </summary>
    public class DisparosPrueba : MonoBehaviour
    {
        const string RUTA_CANON = "Assets/Modelos/Armas/Canon_campana.fbx";
        const float ESCALA_CANON = 3f, CICLO_CANON = 13f, T_DISPARO = 6.2f, T_CHISPA = 5.6f;

        enum Estado { Apuntando, Recargando }

        class Tirador
        {
            public ModeloPersonaje mp;
            public Transform fusil, boca;
            public bool rodilla;
            public Estado estado = Estado.Apuntando;
            public float retroceso, demora, finRecarga, bajado;   // bajado: 0 fusil al hombro, 1 fusil abajo
            public bool muerto; public float tMuerte; public Quaternion rotCaida; public Vector3 posCaida, dirCaida;
            public int blanco = -1; public Vector3 punteria; public float cabeceo, reeligeEn;   // a quién apunta, hacia dónde y cuánto levanta el caño (grados, positivo hacia abajo)
        }

        /// Un artillero se mueve por una lista de puntos (tiempo del ciclo, posición, pose) y camina entre ellos.
        class Artillero
        {
            public ModeloPersonaje mp;
            public (float t, Vector3 p, int pose)[] claves;   // pose: 0 de pie, 1 cargando, 2 encendiendo
            public GameObject mecha;
            public Transform baqueta;
            public bool muerto; public float tMuerte; public Quaternion rotCaida; public Vector3 posCaida;
            public float yaw;
        }

        public static DisparosPrueba Actual { get; private set; }
        void Awake() { Actual = this; }
        readonly List<Tirador> tiradores = new List<Tirador>();
        readonly List<Artillero> artilleros = new List<Artillero>();
        GameObject canon; Transform bocaCanon; Vector3 canonReposo, oidoCanon;
        float retrocesoCanon, inicioCiclo; bool disparado, chispeado;
        float proximaDescarga;
        Vector3 centro, frente, derecha;
        int viento;
        static readonly Vector3[] VIENTOS = { new Vector3(0.6f, 0, 0.25f), new Vector3(-0.6f, 0, 0.1f), new Vector3(0.1f, 0, 1.6f), Vector3.zero };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (FindAnyObjectByType<DisparosPrueba>() == null) new GameObject("Defensa de prueba (F2 tiradores, F3 cañón, F5 viento)").AddComponent<DisparosPrueba>();
        }

        void Ubicar()
        {
            var cam = Camera.main;
            var jugador = FindAnyObjectByType<ControlJugador>();
            Vector3 desde = jugador != null ? jugador.transform.position : (cam != null ? cam.transform.position : Vector3.zero);
            frente = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (frente.sqrMagnitude < 0.01f) frente = Vector3.forward;
            derecha = Vector3.Cross(Vector3.up, frente).normalized;
            centro = desde;
        }

        static Aspecto AspectoSoldado(System.Random r) => new Aspecto
        {
            estilo = Estilo.Soldado, sombrero = Sombrero.Kepi, piel = Conv.Hex(r.Next(2) == 0 ? "#e0b08a" : "#c9946c"), pelo = Conv.Hex("#2a1c12"),
            bigote = r.Next(2) == 0 ? Bigote.Manubrio : Bigote.Ninguno, ropa = Conv.Hex("#2f3f66"), pantalon = Conv.Hex("#5a6478"), colorSombrero = Conv.Hex("#2a3550"),
            escala = 0.97f + (float)r.NextDouble() * 0.08f
        };

        ModeloPersonaje NuevoSoldado(Vector3 pos, Quaternion rot, System.Random r)
        {
            var go = new GameObject("soldado");
            go.SetActive(false);
            go.transform.SetPositionAndRotation(pos, rot);
            var mp = go.AddComponent<ModeloPersonaje>();
            mp.aspecto = AspectoSoldado(r);
            go.SetActive(true);
            return mp;
        }

        static void Pieza(Transform raiz, PrimitiveType tipo, Vector3 pos, Vector3 esc, Vector3 rot, string hex)
        {
            var p = GameObject.CreatePrimitive(tipo);
            Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(raiz, false);
            p.transform.localPosition = pos; p.transform.localScale = esc; p.transform.localEulerAngles = rot;
            var m = Paleta.Mat(hex); if (m != null) p.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// Fusil de percusión hecho con piezas simples: caña larga, culata, cerrojo y bayoneta. Mira hacia +z; devuelve la boca.
        static Transform Fusil(Transform padre, out Transform raizFusil)
        {
            var raiz = new GameObject("fusil").transform;
            raiz.SetParent(padre, false);
            raizFusil = raiz;
            Paleta.Detalle = true;
            try
            {
                Pieza(raiz, PrimitiveType.Cylinder, new Vector3(0, 0, 0.55f), new Vector3(0.028f, 0.55f, 0.028f), new Vector3(90, 0, 0), "#5b5f63");      // caña
                Pieza(raiz, PrimitiveType.Cube, new Vector3(0, -0.02f, -0.08f), new Vector3(0.045f, 0.075f, 0.62f), Vector3.zero, "#6b4528");              // caja de madera
                Pieza(raiz, PrimitiveType.Cube, new Vector3(0, -0.07f, -0.5f), new Vector3(0.05f, 0.14f, 0.2f), new Vector3(-15, 0, 0), "#6b4528");         // culata
                Pieza(raiz, PrimitiveType.Cube, new Vector3(0.03f, 0.03f, 0.08f), new Vector3(0.03f, 0.05f, 0.08f), Vector3.zero, "#2a2724");              // cerrojo
                Pieza(raiz, PrimitiveType.Cylinder, new Vector3(0, 0, 1.28f), new Vector3(0.012f, 0.19f, 0.012f), new Vector3(90, 0, 0), "#c9ced2");        // bayoneta
            }
            finally { Paleta.Detalle = false; }
            var boca = new GameObject("boca").transform;
            boca.SetParent(raiz, false);
            boca.localPosition = new Vector3(0, 0, 1.12f);
            return boca;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            float dt = Time.deltaTime;
            if (kb.f2Key.wasPressedThisFrame) { if (tiradores.Count > 0) QuitarTiradores(); else PonerTiradores(); }
            if (kb.f3Key.wasPressedThisFrame) { if (canon != null) QuitarCanon(); else PonerCanon(); }
            if (kb.f5Key.wasPressedThisFrame) { viento = (viento + 1) % VIENTOS.Length; Polvora.Viento = VIENTOS[viento]; Debug.Log("[Defensa] viento " + VIENTOS[viento]); }
            ActualizarTiradores(dt);
            ActualizarCanon(dt);
        }

        // ---------------- defensores alcanzados (los usa MultitudPrueba) ----------------

        const int BASE_ARTILLERO = 1000;

        /// Elige un defensor vivo (tirador o artillero). Devuelve su identificador y posición.
        public static bool ElegirDefensor(Vector3 desde, out int id, out Vector3 pos)
        {
            id = -1; pos = Vector3.zero;
            if (Actual == null) return false;
            var cand = new List<int>();
            for (int i = 0; i < Actual.tiradores.Count; i++) if (!Actual.tiradores[i].muerto && Actual.tiradores[i].mp != null) cand.Add(i);
            for (int i = 0; i < Actual.artilleros.Count; i++) if (!Actual.artilleros[i].muerto && Actual.artilleros[i].mp != null) cand.Add(BASE_ARTILLERO + i);
            if (cand.Count == 0) return false;
            id = cand[Random.Range(0, cand.Count)];
            pos = Actual.TransformDefensor(id).position;
            return true;
        }

        Transform TransformDefensor(int id) => id >= BASE_ARTILLERO ? artilleros[id - BASE_ARTILLERO].mp.transform : tiradores[id].mp.transform;
        public static bool VivoDefensor(int id)
        {
            if (Actual == null || id < 0) return false;
            if (id >= BASE_ARTILLERO) { int k = id - BASE_ARTILLERO; return k < Actual.artilleros.Count && !Actual.artilleros[k].muerto && Actual.artilleros[k].mp != null; }
            return id < Actual.tiradores.Count && !Actual.tiradores[id].muerto && Actual.tiradores[id].mp != null;
        }
        public static Vector3 PosDefensor(int id) => Actual.TransformDefensor(id).position;

        /// Un defensor alcanzado por una lanza: cae hacia atrás, sangra y no vuelve a disparar.
        public static void MatarDefensor(int id, Vector3 dir)
        {
            if (!VivoDefensor(id)) return;
            var tr = Actual.TransformDefensor(id);
            dir.y = 0; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Polvora.Sangre(tr.position + Vector3.up * 1.3f, dir, tr.position + dir * 0.4f);
            var rot = tr.rotation; var pos = tr.position;
            var atras = Quaternion.AngleAxis(-88f, tr.right) * rot;
            if (id >= BASE_ARTILLERO) { var a = Actual.artilleros[id - BASE_ARTILLERO]; a.muerto = true; a.tMuerte = 0; a.rotCaida = atras; a.posCaida = pos + dir * 0.5f; }
            else { var t = Actual.tiradores[id]; t.muerto = true; t.tMuerte = 0; t.rotCaida = atras; t.posCaida = pos + dir * 0.5f; t.retroceso = 0; }
        }

        /// Si el defensor está muerto: lo deja caer y tendido.
        static bool Caido(ref bool muerto, ref float tMuerte, Transform tr, Quaternion rotCaida, Vector3 posCaida, float dt)
        {
            if (!muerto) return false;
            tMuerte += dt;
            float u = Mathf.SmoothStep(0, 1, Mathf.Clamp01(tMuerte / 0.5f));
            tr.rotation = Quaternion.Slerp(tr.rotation, rotCaida, Mathf.Clamp01(dt * 10f));
            tr.position = Vector3.Lerp(tr.position, new Vector3(posCaida.x, tr.position.y, posCaida.z), Mathf.Clamp01(dt * 6f));
            return true;
        }

        // ---------------- tiradores ----------------

        void PonerTiradores()
        {
            Ubicar();
            var r = new System.Random(3);
            for (int i = 0; i < 14; i++)
            {
                bool adelante = i < 7;
                int k = i % 7;
                var pos = centro + frente * (adelante ? 12f : 13.3f) + derecha * (k - 3f) * 1.6f + (adelante ? Vector3.zero : derecha * 0.8f);
                var t = new Tirador { mp = NuevoSoldado(pos, Quaternion.LookRotation(frente), r), rodilla = adelante };
                t.boca = Fusil(t.mp.transform, out t.fusil);
                tiradores.Add(t);
                PonerFusil(t, 0f);
            }
            proximaDescarga = Time.time + 0.5f;
            Debug.Log("[Defensa] 14 tiradores en dos filas. F2 los retira.");
        }

        /// Acomoda el fusil: al hombro apuntando al frente (abajo = 0) o bajado y de punta hacia arriba para recargar (abajo = 1).
        static void PonerFusil(Tirador t, float bajado)
        {
            if (t.fusil == null) return;
            float altura = t.rodilla ? 0.98f : 1.36f;
            var alto = new Vector3(0.03f, altura, 0.42f);
            var bajo = new Vector3(0.12f, altura - 0.38f, 0.32f);
            t.fusil.localPosition = Vector3.Lerp(alto, bajo, bajado);
            t.fusil.localRotation = Quaternion.Euler(Mathf.Lerp(t.cabeceo, -55f, bajado), 0, 0);
        }

        void ActualizarTiradores(float dt)
        {
            if (tiradores.Count == 0) return;
            if (Time.time >= proximaDescarga)
            {
                proximaDescarga = Time.time + 7f;
                foreach (var t in tiradores) if (t.estado == Estado.Apuntando) t.demora = Time.time + Random.Range(0.1f, 1.3f);
            }
            foreach (var t in tiradores)
            {
                if (t.muerto) { Caido(ref t.muerto, ref t.tMuerte, t.mp.transform, t.rotCaida, t.posCaida, dt); continue; }
                Apuntar(t, dt);
                if (t.demora > 0 && Time.time >= t.demora)
                {
                    t.demora = 0; t.retroceso = 1f;
                    if (t.boca != null) Tirar(t.boca.position, t.blanco, t.punteria);
                    t.estado = Estado.Recargando;
                    t.finRecarga = Time.time + Random.Range(3.2f, 4.8f);
                }
                if (t.estado == Estado.Recargando && Time.time >= t.finRecarga) t.estado = Estado.Apuntando;
                t.retroceso = Mathf.MoveTowards(t.retroceso, 0f, dt * 2.5f);
                t.bajado = Mathf.MoveTowards(t.bajado, t.estado == Estado.Recargando && t.retroceso < 0.3f ? 1f : 0f, dt * 2.5f);
                PonerFusil(t, t.bajado);
                var anim = t.mp != null ? t.mp.Anim : null;
                if (anim == null) continue;
                if (t.estado == Estado.Recargando && t.retroceso < 0.3f) anim.Recargar(Time.time + t.finRecarga);
                else if (t.rodilla) anim.ApuntarRodilla(Time.time, t.retroceso);
                else anim.Apuntar(Time.time, t.retroceso);
                anim.Suavizar(dt, 11f);
            }
        }

        /// El tirador elige un jinete, gira el cuerpo hacia él (adelantándose a donde va a estar) y levanta o baja el caño para mirarlo.
        void Apuntar(Tirador t, float dt)
        {
            if (t.mp == null || t.boca == null) return;
            var tr = t.mp.transform;
            if (!MultitudPrueba.Vivo(t.blanco) || Time.time >= t.reeligeEn || Vector3.Distance(tr.position, MultitudPrueba.Posicion(t.blanco)) > 60f)
            {
                if (MultitudPrueba.Elegir(tr.position, out int id, out _, out _)) { t.blanco = id; t.reeligeEn = Time.time + Random.Range(5f, 9f); }
                else t.blanco = -1;
            }
            if (t.blanco < 0) { t.punteria = t.boca.position + frente * 30f; return; }
            var pos = MultitudPrueba.Posicion(t.blanco);
            float vuelo = Proyectiles.TiempoBala(Vector3.Distance(t.boca.position, pos));
            t.punteria = pos + MultitudPrueba.Velocidad(t.blanco) * vuelo + Vector3.up * 1.3f;
            var plano = t.punteria - tr.position; plano.y = 0;
            if (plano.sqrMagnitude > 0.01f) tr.rotation = Quaternion.RotateTowards(tr.rotation, Quaternion.LookRotation(plano.normalized), 160f * dt);
            float dist = Mathf.Max(1f, plano.magnitude);
            float objetivo = Mathf.Clamp(Mathf.Atan2(t.boca.position.y - t.punteria.y, dist) * Mathf.Rad2Deg, -12f, 12f);
            t.cabeceo = Mathf.MoveTowards(t.cabeceo, objetivo, 60f * dt);
        }

        void QuitarTiradores()
        {
            foreach (var t in tiradores) if (t.mp != null) Destroy(t.mp.gameObject);
            tiradores.Clear();
        }

        // ---------------- cañón ----------------

        void PonerCanon()
        {
            Ubicar();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_CANON);
            if (prefab == null) { Debug.LogWarning("[Defensa] Falta " + RUTA_CANON); return; }
            canonReposo = centro + frente * 9f + derecha * 9f;
            canon = Instantiate(prefab, canonReposo, Quaternion.identity);
            canon.name = "Cañón de campaña";
            var rs = canon.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            Paleta.Detalle = true;
            try
            {
                foreach (var rr in rs)
                {
                    var mats = rr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string n = mats[i] != null ? mats[i].name : "";
                        string hex = n.Contains("mat15") ? "#6b5a3a" : n.Contains("mat11") ? "#43503a" : n.Contains("mat19") ? "#6a5030" : "#3a3836";
                        var matNuevo = Paleta.Mat(hex); if (matNuevo != null) mats[i] = matNuevo;
                    }
                    rr.sharedMaterials = mats;
                }
            }
            finally { Paleta.Detalle = false; }

            // hacia dónde apunta el caño: del centro de las ruedas al centro del caño (la pieza más grande de color bronce)
            Renderer cano = null; int mayor = -1; Vector3 ruedas = Vector3.zero; int nr = 0;
            foreach (var rr in canon.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = rr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                string c0 = "#" + ColorUtility.ToHtmlStringRGB(rr.sharedMaterial != null ? rr.sharedMaterial.color : Color.white);
                if (c0 == "#6A5030") { ruedas += rr.bounds.center; nr++; }
                else if (c0 == "#6B5A3A" && mf.sharedMesh.vertexCount > mayor) { mayor = mf.sharedMesh.vertexCount; cano = rr; }
            }
            if (nr > 0) ruedas /= nr;
            var dirCano = cano != null ? Vector3.ProjectOnPlane(cano.bounds.center - ruedas, Vector3.up) : Vector3.forward;
            if (dirCano.sqrMagnitude < 1e-6f) dirCano = Vector3.forward;
            canon.transform.rotation = Quaternion.FromToRotation(dirCano.normalized, frente);
            float largo = Mathf.Max(b.size.x, b.size.z);
            canon.transform.localScale = Vector3.one * (ESCALA_CANON / Mathf.Max(0.01f, largo));

            // boca (extremo del caño hacia el frente) y oído (extremo de atrás, arriba)
            var bocaGo = new GameObject("boca").transform;
            bocaGo.SetParent(canon.transform, true);
            Vector3 centroCano = canon.transform.position + Vector3.up;
            float semi = 1.2f;
            if (cano != null) { var cb = cano.bounds; centroCano = cb.center; semi = Mathf.Max(cb.extents.x, cb.extents.z); }
            bocaGo.position = centroCano + frente * semi;
            bocaCanon = bocaGo;
            oidoCanon = centroCano - frente * (semi * 0.85f) + Vector3.up * 0.12f;
            canonReposo = canon.transform.position;

            // artilleros: uno carga por la boca con la baqueta, el otro lleva la mecha
            var r = new System.Random(5);
            Vector3 M = new Vector3(bocaCanon.position.x, canonReposo.y, bocaCanon.position.z);
            Vector3 C = new Vector3(oidoCanon.x, canonReposo.y, oidoCanon.z);
            Vector3 F = frente, R = derecha;
            var a = new Artillero
            {
                claves = new[] { (0f, M - R * 1.9f - F * 0.6f, 0), (1.0f, M - R * 0.62f - F * 0.15f, 1), (4.2f, M - R * 0.62f - F * 0.15f, 1), (5.0f, M - R * 1.9f - F * 0.6f, 0), (CICLO_CANON, M - R * 1.9f - F * 0.6f, 0) }
            };
            var c = new Artillero
            {
                claves = new[] { (0f, C - R * 2.0f - F * 0.8f, 0), (3.8f, C - R * 2.0f - F * 0.8f, 0), (5.0f, C - R * 0.55f - F * 0.2f, 2), (6.0f, C - R * 0.55f - F * 0.2f, 2),
                                 (7.2f, C - R * 3.0f - F * 1.4f, 0), (10.5f, C - R * 3.0f - F * 1.4f, 0), (CICLO_CANON, C - R * 2.0f - F * 0.8f, 0) }
            };
            foreach (var art in new[] { a, c })
            {
                art.mp = NuevoSoldado(art.claves[0].p, Quaternion.LookRotation(frente), r);
                artilleros.Add(art);
            }
            // la baqueta: un palo largo que el cargador mete y saca por la boca
            var baq = new GameObject("baqueta").transform;
            baq.SetParent(a.mp.transform, false);
            Paleta.Detalle = true;
            try { Pieza(baq, PrimitiveType.Cylinder, new Vector3(0, 0, 0.8f), new Vector3(0.016f, 0.8f, 0.016f), new Vector3(90, 0, 0), "#8a7a5a"); }
            finally { Paleta.Detalle = false; }
            a.baqueta = baq;
            // la mecha: un palito con la punta encendida, en la mano del tercero
            var m = new GameObject("mecha").transform;
            m.SetParent(c.mp.transform, false);
            m.localPosition = new Vector3(0.3f, 1.0f, 0.4f); m.localEulerAngles = new Vector3(-50, 0, 0);
            Paleta.Detalle = true;
            try
            {
                Pieza(m, PrimitiveType.Cylinder, new Vector3(0, 0, 0.3f), new Vector3(0.015f, 0.3f, 0.015f), new Vector3(90, 0, 0), "#7a6a4a");
                Pieza(m, PrimitiveType.Sphere, new Vector3(0, 0, 0.62f), Vector3.one * 0.05f, Vector3.zero, "#ff7a1a");
            }
            finally { Paleta.Detalle = false; }
            c.mecha = m.gameObject;

            inicioCiclo = Time.time; disparado = false; chispeado = false;
            Debug.Log("[Defensa] cañón con 3 artilleros (ciclo de " + CICLO_CANON + " s). F3 lo retira.");
        }

        void ActualizarCanon(float dt)
        {
            if (canon == null) return;
            float tc = Time.time - inicioCiclo;
            if (tc >= CICLO_CANON) { inicioCiclo += CICLO_CANON; tc -= CICLO_CANON; disparado = false; chispeado = false; }
            if (!chispeado && tc >= T_CHISPA) { chispeado = true; Polvora.Chispa(oidoCanon); }
            if (!disparado && tc >= T_DISPARO)
            {
                disparado = true; retrocesoCanon = 1f;
                Canonazo();
            }
            retrocesoCanon = Mathf.MoveTowards(retrocesoCanon, 0f, dt * 0.55f);
            float rr = retrocesoCanon * retrocesoCanon;
            canon.transform.position = canonReposo - frente * (0.9f * rr);

            foreach (var a in artilleros) MoverArtillero(a, tc, dt);
        }

        void MoverArtillero(Artillero a, float tc, float dt)
        {
            if (a.mp == null) return;
            if (a.muerto) { Caido(ref a.muerto, ref a.tMuerte, a.mp.transform, a.rotCaida, a.posCaida, dt); if (a.baqueta != null) a.baqueta.gameObject.SetActive(false); return; }
            var k = a.claves;
            int i = 0;
            while (i < k.Length - 2 && tc >= k[i + 1].t) i++;
            var k0 = k[i]; var k1 = k[Mathf.Min(i + 1, k.Length - 1)];
            float u = k1.t > k0.t ? Mathf.Clamp01((tc - k0.t) / (k1.t - k0.t)) : 1f;
            var destino = Vector3.Lerp(k0.p, k1.p, Mathf.SmoothStep(0, 1, u));
            var delta = destino - a.mp.transform.position; delta.y = 0;
            bool camina = delta.magnitude > 0.012f && k0.p != k1.p && u > 0f && u < 1f;
            var tr = a.mp.transform;
            tr.position = new Vector3(destino.x, tr.position.y, destino.z);
            // hacia dónde mira: caminando, hacia donde va; si no, al cañón (cargando: de costado a la boca; encendiendo: al oído)
            Vector3 mira = frente;
            if (camina) mira = delta.normalized;
            else if (k1.pose == 1 || k0.pose == 1) mira = (bocaCanon.position - tr.position).normalized;
            else if (k1.pose == 2 || k0.pose == 2) mira = (oidoCanon - tr.position).normalized;
            mira.y = 0;
            if (mira.sqrMagnitude > 0.001f) tr.rotation = Quaternion.RotateTowards(tr.rotation, Quaternion.LookRotation(mira), 360f * dt);
            var anim = a.mp.Anim;
            if (anim != null)
            {
                int pose = u >= 1f || !camina ? (u > 0.5f ? k1.pose : k0.pose) : 0;
                if (camina) anim.Animar(Time.time * 5.5f, 1f);
                else if (pose == 1)
                {
                    float s = anim.Atacar(Time.time * 4.2f);
                    if (a.baqueta != null) { a.baqueta.localPosition = new Vector3(0.12f, 1.08f, 0.35f + 0.4f * s); a.baqueta.localRotation = Quaternion.Euler(8f, 0, 0); }
                }
                else if (pose == 2) anim.Encender(Time.time);
                else anim.Animar(Time.time * 1.2f, 0f);
                anim.Suavizar(dt);
            }
            if (a.baqueta != null) a.baqueta.gameObject.SetActive(!camina && (u > 0.5f ? k1.pose : k0.pose) == 1);
            if (a.mecha != null) a.mecha.SetActive(true);
        }

        void QuitarCanon()
        {
            foreach (var a in artilleros) if (a.mp != null) Destroy(a.mp.gameObject);
            artilleros.Clear();
            if (canon != null) Destroy(canon);
            canon = null;
        }

        /// Un tiro de fusil hacia donde el tirador apunta: sale la bocanada, vuela la bala (con estela) y al llegar pega en el cuerpo (si acierta) o levanta tierra.
        void Tirar(Vector3 boca, int id, Vector3 apunta)
        {
            float suelo = Terreno.Altura(boca);
            var dir = (apunta - boca).normalized;
            Polvora.Disparo(boca, dir);
            bool acierta = id >= 0 && Random.value < 0.4f;
            var dest = apunta;
            if (!acierta) dest += Random.insideUnitSphere * 2.4f;
            dest.y = Mathf.Max(dest.y, Terreno.Altura(dest) + 0.05f);
            Proyectiles.Bala(boca, dest, () =>
            {
                if (acierta && MultitudPrueba.Vivo(id)) MultitudPrueba.Impacto(id, dir);
                else Polvora.Polvo(new Vector3(dest.x, Terreno.Altura(dest), dest.z));
            });
        }

        /// Cañonazo: la bola sale en arco hacia donde va a estar un jinete, y al caer explota y mata a los que estén cerca.
        void Canonazo()
        {
            Polvora.Canon(bocaCanon.position, frente);
            float suelo = centro.y;
            Vector3 dest;
            if (MultitudPrueba.Elegir(bocaCanon.position, out int id, out var pos, out var vel))
            {
                float t = Proyectiles.TiempoBola(Vector3.Distance(bocaCanon.position, pos));
                dest = pos + vel * t;
            }
            else dest = centro + frente * (24f + Random.value * 10f) + derecha * (Random.value * 14f - 4f);
            dest.y = Terreno.Altura(dest);
            Proyectiles.Bola(bocaCanon.position, dest, () =>
            {
                Polvora.Explosion(dest);
                int n = MultitudPrueba.Explosion(dest, 4.5f);
                Debug.Log("[Defensa] cañonazo: " + n + " jinetes alcanzados");
            });
        }

        System.Collections.IEnumerator Impacto(Vector3 punto)
        {
            yield return new WaitForSeconds(0.9f);   // lo que tarda la bala en llegar
            Polvora.Explosion(punto);
        }
    }
}
#endif
