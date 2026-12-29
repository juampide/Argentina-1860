using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    public enum ArmaCuerpo { Punos, Cuchillo, Espada }

    /// <summary>
    /// Combate cuerpo a cuerpo (prototipo). Lo usan el jugador y los enemigos por igual; cada uno lo maneja con su control (ControlCombate o IAPeleador).
    /// Reglas: atacar gasta energía; bloquear (mantener) frena casi todo el daño pero gasta energía, y sin energía se rompe la guardia;
    /// el parry (bloquear justo antes de que llegue el golpe) no gasta nada y deja al atacante aturdido; esquivar es un paso atrás sin daño.
    /// </summary>
    public class Luchador : MonoBehaviour
    {
        public static readonly List<Luchador> Todos = new List<Luchador>();

        public int bando;
        public ArmaCuerpo arma = ArmaCuerpo.Punos;
        public float vida = 100, vidaMax = 100, energia = 100, energiaMax = 100;
        public enum Est { Libre, Atacando, Bloqueando, Esquivando, Golpeado, Aturdido, Muerto }
        public Est estado = Est.Libre;
        public bool Muerto => estado == Est.Muerto;

        // lo que pide el control en este cuadro (atacar y esquivar son toques; bloquear se mantiene)
        public bool pideAtacar, pideEsquivar, pideBloquear;
        /// Sin aire (lo pone la IA): recibe más daño.
        public bool agotado;
        /// Respawn del jugador tras morir (los enemigos desaparecen).
        public bool esJugador;

        // ---------- números por arma ----------
        const float VENTANA_PARRY = 0.3f, VENTANA_PARRY_IA = 0.26f;      // la IA cubre a un tiempo fijo del ataque: con 0,3 pararía siempre el tajo de cuchillo
        const float COSTO_ESQUIVA = 15f, DURA_ESQUIVA = 0.45f, DURA_GOLPEADO = 0.32f;

        public string[] Ataques => arma == ArmaCuerpo.Punos ? new[] { "PunoJab", "PunoCruzado", "PunoGancho" }
            : arma == ArmaCuerpo.Cuchillo ? new[] { "CuchilloAtaque", "CuchilloPunalada" }
            : new[] { "EsgrimaTajo1", "EsgrimaAtaque3", "EsgrimaTajo3", "EsgrimaAtaque2" };
        /// Tiempos de cada golpe, como parte del clip (0 a 1): cuándo toca el arma o el puño y cuándo se recupera el control. Medidos en Blender
        /// (el momento en que la punta llega adelante). Quedan sin usar, ya sanas: Tajo5 (agachado) y las largas Tajo2, Tajo4 y Ataque1 (saltos y patadas). Ataque4 es un empujón de escudo: la hoja nunca llega adelante.
        static void Tiempos(string clip, out float impacto, out float fin, out float velocidad)
        {
            fin = 0.78f;
            switch (clip)
            {
                case "PunoJab": impacto = 0.53f; velocidad = 2.3f; break;
                case "PunoCruzado": impacto = 0.56f; velocidad = 2.3f; break;
                case "PunoGancho": impacto = 0.53f; velocidad = 2.3f; break;
                case "CuchilloAtaque": impacto = 0.38f; velocidad = 2.0f; break;
                case "CuchilloPunalada": impacto = 0.22f; fin = 0.62f; velocidad = 1.5f; break;      // sale rápido: más lenta, para que se pueda parar
                case "EsgrimaTajo1": impacto = 0.42f; velocidad = 1.8f; break;
                case "EsgrimaAtaque3": impacto = 0.45f; velocidad = 2.1f; break;
                case "EsgrimaTajo3": impacto = 0.53f; velocidad = 2.2f; break;
                case "EsgrimaAtaque2": impacto = 0.46f; velocidad = 1.8f; break;
                default: impacto = 0.4f; velocidad = 2.0f; break;
            }
        }
        /// Daño de un golpe: cada arma pega dentro de su rango (puños flojos, cuchillo medio, sable fuerte).
        public float Dano => arma == ArmaCuerpo.Punos ? Random.Range(4f, 7f) : arma == ArmaCuerpo.Cuchillo ? Random.Range(9f, 13f) : Random.Range(17f, 24f);

        /// ¿El jugador tiene esta arma en el morral? (los puños siempre)
        public static bool Disponible(ArmaCuerpo a) => a == ArmaCuerpo.Punos || Partida.Cantidad(a == ArmaCuerpo.Cuchillo ? "cuchillo" : "espada") > 0;
        public float Alcance => arma == ArmaCuerpo.Punos ? 1.3f : arma == ArmaCuerpo.Cuchillo ? 1.2f : 1.9f;
        float Costo => arma == ArmaCuerpo.Punos ? 9f : arma == ArmaCuerpo.Cuchillo ? 13f : 19f;
        public string ClipReposo => arma == ArmaCuerpo.Punos ? "PunosReposo" : arma == ArmaCuerpo.Cuchillo ? "CuchilloReposo" : "EsgrimaReposo3";
        public static string Nombre(ArmaCuerpo a) => a == ArmaCuerpo.Punos ? "Puños" : a == ArmaCuerpo.Cuchillo ? "Cuchillo" : "Espada";

        ModeloPersonaje modelo; ControlJugador jug; CharacterController cc;
        float t, tBloqueo, tAturdido, tImpacto, tSinGastar, tMuerte, tTexto, durActual, impactoActual, finActual, velActual;
        int combo; bool golpeHecho; string clipActual;
        Vector3 vel;
        string texto = "";
        /// Cuántas veces atacó (la IA lo mira para decidir una sola vez por golpe) y cuánto va del ataque (0 a 1).
        public int idAtaque; public float ProgresoAtaque => estado == Est.Atacando && durActual > 0 ? t / durActual : 0f;
        bool tomoAnim;

        void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        void OnDisable() { Todos.Remove(this); }

        void Awake()
        {
            modelo = GetComponent<ModeloPersonaje>();
            jug = GetComponent<ControlJugador>();
            cc = GetComponent<CharacterController>();
        }

        AnimPersonaje Anim => modelo != null ? modelo.Anim : null;

        public void Decir(string s) { texto = s; tTexto = 1.2f; }

        void Mover(Vector3 delta)
        {
            if (cc != null && cc.enabled) { cc.Move(delta); return; }
            var p = transform.position + delta;
            p.y = Terreno.Altura(p);
            transform.position = p;
        }

        float Dur(string clip, float velocidad) { var a = Anim; return a != null && a.HayClip(clip) ? Mathf.Max(0.25f, a.DuracionClip(clip) / velocidad) : 0.6f; }

        void Tocar(string clip, float velocidad = 1f, bool reiniciar = false)
        {
            var a = Anim; if (a == null || !a.HayClip(clip)) return;
            if (reiniciar) a.Reiniciar(clip);
            a.Reproducir(clip, velocidad);
        }

        // ---------- arma en la mano ----------
        GameObject armaGo; int armaMostrada = -1; Arqueria arq; float tListo = -1;

        static Transform Buscar(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        /// Pone en la mano derecha (hueso Hand_L por el espejo de Mixamo) el modelo del arma elegida; con los puños no hay nada.
        void ActualizarArma()
        {
            if (Anim == null) return;
            if (tListo < 0) tListo = Time.time;
            if (Time.time - tListo < 0.5f) return;      // espera a que el personaje termine de armarse (escala, huesos)
            if (arq == null) arq = GetComponent<Arqueria>();
            bool ocultar = arq != null && arq.ArcoEnMano;
            Anim.EmpunaArma = armaGo != null && arma != ArmaCuerpo.Punos && !ocultar;   // la mano se cierra sobre el mango
            Anim.PunosCerrados = arma == ArmaCuerpo.Punos && !ocultar;                  // sin arma, puños cerrados
            if ((int)arma == armaMostrada && armaGo != null) { armaGo.SetActive(!ocultar); return; }
            if ((int)arma == armaMostrada && armaGo == null && arma == ArmaCuerpo.Punos) return;
            if (armaGo != null) Destroy(armaGo);
            armaGo = null; armaMostrada = (int)arma;
            if (arma == ArmaCuerpo.Punos) return;
            var mano = Buscar(transform, "Hand_L"); var antebrazo = Buscar(transform, "LowerArm_L");
            if (mano == null || antebrazo == null) return;
            // armas hechas con piezas simples, con el mango en la palma y la hoja siguiendo el antebrazo: siempre bien agarradas (los modelos importados salían al revés o flotando)
            var raiz = new GameObject("arma").transform;
            raiz.SetParent(mano, false);
            raiz.localScale = Vector3.one / Mathf.Max(0.001f, mano.lossyScale.x);
            if (!Empunar(raiz, mano, antebrazo))
            {
                // sin datos de la pose base: se sigue la dirección del antebrazo
                var dir = (mano.position - antebrazo.position).normalized;
                raiz.position = mano.position + dir * 0.02f;
                var arriba = Vector3.ProjectOnPlane(transform.up, dir); if (arriba.sqrMagnitude < 0.01f) arriba = transform.forward;
                raiz.rotation = Quaternion.LookRotation(dir, arriba);
            }
            Paleta.Detalle = true;
            try
            {
                if (arma == ArmaCuerpo.Cuchillo)
                {
                    Pieza(raiz, new Vector3(0, 0, 0.02f), new Vector3(0.03f, 0.035f, 0.13f), "#4a3020");      // mango
                    Pieza(raiz, new Vector3(0, 0, 0.095f), new Vector3(0.06f, 0.012f, 0.016f), "#b08a40");     // guarda
                    Pieza(raiz, new Vector3(0, 0, 0.215f), new Vector3(0.022f, 0.008f, 0.24f), "#c4cacf");     // hoja
                }
                else
                {
                    Pieza(raiz, new Vector3(0, 0, 0.02f), new Vector3(0.035f, 0.04f, 0.17f), "#4a3020");       // empuñadura
                    Pieza(raiz, new Vector3(0, 0, 0.115f), new Vector3(0.21f, 0.02f, 0.03f), "#b08a40");       // guarda
                    Pieza(raiz, new Vector3(0, 0, 0.58f), new Vector3(0.045f, 0.012f, 0.93f), "#c4cacf");      // hoja
                }
            }
            finally { Paleta.Detalle = false; }
            armaGo = raiz.gameObject;
            ArcoCampo.PonerCapa(raiz, ArcoCampo.CapaDe(transform));   // si no, el arma tapa al cuerpo y aparece la silueta clara
        }

        // Empuñadura (medida en Blender con Arte/blender/empunar.py, con la mano cerrada en PoseMano.Empunar):
        // el centro del mango queda en el hueco del puño, a ESTOS metros de la muñeca: hacia los dedos, hacia la palma y a lo largo de la hoja.
        const float GRIP_DEDOS = 0.10f, GRIP_PALMA = 0.015f, GRIP_HOJA = 0f;
        /// Grados que baja la hoja respecto de la línea de los nudillos (en la referencia sale casi horizontal, apenas hacia arriba).
        const float GRIP_BAJA = 15f;

        /// Puño cerrado alrededor del mango, como en las referencias: la hoja sale hacia el lado del pulgar, el travesaño queda en el eje de los dedos
        /// (vertical con el brazo caído) y el filo mira para arriba y para abajo. Los ejes salen de los huesos de los dedos en la pose base,
        /// así sirve para cualquier hueso de mano sin saber cómo está orientado.
        bool Empunar(Transform raiz, Transform mano, Transform antebrazo)
        {
            var medio = Buscar(transform, "Middle_1_L"); var indice = Buscar(transform, "Index_1_L"); var menique = Buscar(transform, "Pinky_1_L");
            if (medio == null || indice == null || menique == null) return false;
            SkinnedMeshRenderer smr = null; int hi = -1, mi = -1, ii = -1, pi = -1;
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (s.sharedMesh == null) continue;
                var bs = s.bones; hi = mi = ii = pi = -1;
                for (int i = 0; i < bs.Length; i++) { if (bs[i] == mano) hi = i; else if (bs[i] == medio) mi = i; else if (bs[i] == indice) ii = i; else if (bs[i] == menique) pi = i; }
                if (hi >= 0 && mi >= 0 && ii >= 0 && pi >= 0) { smr = s; break; }
            }
            if (smr == null) return false;
            var bp = smr.sharedMesh.bindposes;
            if (hi >= bp.Length || mi >= bp.Length || ii >= bp.Length || pi >= bp.Length) return false;
            Vector3 Pos(int i) => (Vector3)bp[i].inverse.GetColumn(3);      // posición del hueso en la pose base (espacio de la malla)
            Quaternion inv = Quaternion.Inverse(bp[hi].inverse.rotation);
            Vector3 pMano = Pos(hi);
            Vector3 dedos = (Pos(mi) - pMano).normalized;
            Vector3 hoja = Pos(ii) - Pos(pi); hoja = (hoja - dedos * Vector3.Dot(hoja, dedos)).normalized;      // de meñique a índice: hacia el lado del pulgar
            Vector3 haciaCuerpo = smr.sharedMesh.bounds.center - pMano;
            Vector3 palma = haciaCuerpo - dedos * Vector3.Dot(haciaCuerpo, dedos) - hoja * Vector3.Dot(haciaCuerpo, hoja);   // la palma mira al cuerpo
            if (dedos.sqrMagnitude < 1e-6f || hoja.sqrMagnitude < 1e-6f || palma.sqrMagnitude < 1e-8f) return false;
            palma.Normalize();
            float baja = GRIP_BAJA * Mathf.Deg2Rad;
            Vector3 hojaM = (hoja * Mathf.Cos(baja) + dedos * Mathf.Sin(baja)).normalized;       // la hoja baja unos grados hacia los dedos
            Vector3 filoM = (dedos - hojaM * Vector3.Dot(dedos, hojaM)).normalized;               // travesaño a lo largo de los dedos
            float k = 1f / Mathf.Max(0.001f, mano.lossyScale.x);
            Vector3 d = inv * dedos, p = inv * palma, h = inv * hojaM, f = inv * filoM;
            raiz.localPosition = d * (GRIP_DEDOS * k) + p * (GRIP_PALMA * k) + h * (GRIP_HOJA * k) - h * (0.02f * k);   // centro del mango (z = 0,02 de la pieza) en el puño
            raiz.localRotation = Quaternion.LookRotation(h, Vector3.Cross(h, f));
            return true;
        }

        static void Pieza(Transform raiz, Vector3 pos, Vector3 esc, string hex)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(raiz, false);
            p.transform.localPosition = pos; p.transform.localScale = esc;
            var m = Paleta.Mat(hex); if (m != null) p.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// Eje largo de la malla; el extremo del mango (el más lejano al centro de masa, porque la hoja pesa más) en la palma, la punta hacia donde apunta el antebrazo.
        static void Orientar(Transform arma, Transform mano, Transform antebrazo)
        {
            var mf = arma.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var b = mf.sharedMesh.bounds;
            int eje = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : (b.size.y >= b.size.z ? 1 : 2);
            Vector3 centroide = b.center; float mn = b.min[eje], mx = b.max[eje];
            if (mf.sharedMesh.isReadable)
            {
                var v = mf.sharedMesh.vertices;
                if (v.Length > 0) { centroide = Vector3.zero; foreach (var p in v) centroide += p; centroide /= v.Length; }
            }
            bool mangoEsMin = Mathf.Abs(centroide[eje] - mn) > Mathf.Abs(centroide[eje] - mx);
            var u = Vector3.zero; u[eje] = mangoEsMin ? 1f : -1f;
            var mango = centroide; mango[eje] = mangoEsMin ? mn : mx;
            var dir = (mano.position - antebrazo.position).normalized;
            var uMundo = mf.transform.TransformDirection(u).normalized;
            arma.rotation = Quaternion.FromToRotation(uMundo, dir) * arma.rotation;
            var asa = mf.transform.TransformPoint(mango + u * (mx - mn) * 0.12f);
            arma.position += (mano.position + dir * 0.05f) - asa;
        }

        /// Un flechazo: daño directo, sin bloqueo posible. Devuelve true si lo mata.
        public bool Flechazo(Vector3 dir, Vector3 punto, float dano)
        {
            if (Muerto) return true;
            dir.y = 0; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
            vida -= dano;
            Polvora.Sangre(punto, dir, transform.position + dir * 0.4f);
            if (vida <= 0) { Morir(dir); return true; }
            estado = Est.Golpeado; t = 0; vel = dir * 2f;
            if (Anim != null) Anim.Reiniciar("PunosGolpeCuerpo");
            return false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            ActualizarArma();
            if (estado != Est.Muerto && energia < energiaMax && estado != Est.Bloqueando && estado != Est.Atacando)
            {
                tSinGastar += dt;
                if (tSinGastar > 0.9f) energia = Mathf.Min(energiaMax, energia + 14f * dt);
            }
            if (tTexto > 0) tTexto -= dt;
            if (tImpacto > 0) tImpacto -= dt;
            // empujón que se frena solo
            if (vel.sqrMagnitude > 0.0001f) { Mover(vel * dt); vel *= Mathf.Pow(0.02f, dt); }

            bool nuestro = false;
            switch (estado)
            {
                case Est.Libre:
                    if (pideEsquivar && energia >= COSTO_ESQUIVA) Esquivar();
                    else if (pideAtacar && energia >= Costo) Atacar();
                    else if (pideBloquear) { estado = Est.Bloqueando; tBloqueo = 0; }
                    break;
                case Est.Atacando:
                    nuestro = true; t += dt;
                    Tocar(clipActual, velActual);
                    if (!sonoAire && t >= durActual * impactoActual - 0.13f) SonarAire();
                    if (!golpeHecho && t >= durActual * impactoActual) { golpeHecho = true; Golpear(); }
                    if (t >= durActual * finActual) estado = Est.Libre;
                    break;
                case Est.Bloqueando:
                    nuestro = true; tBloqueo += dt;
                    if (!pideBloquear) { estado = Est.Libre; nuestro = false; break; }
                    if (tImpacto > 0) Tocar("BloqueoImpacto", 1.8f, false);
                    else Tocar(Anim != null && Anim.HayClip("Bloqueo") ? "Bloqueo" : "EsgrimaParada1");
                    break;
                case Est.Esquivando:
                    nuestro = true; t += dt;
                    Tocar("PunosEsquivar", 1.5f);
                    if (t >= DURA_ESQUIVA) estado = Est.Libre;
                    break;
                case Est.Golpeado:
                    nuestro = true; t += dt;
                    Tocar(arma == ArmaCuerpo.Espada && Anim != null && Anim.HayClip("EsgrimaGolpe1") ? "EsgrimaGolpe1" : "PunosGolpeCuerpo", 2.2f);
                    if (t >= DURA_GOLPEADO) estado = Est.Libre;
                    break;
                case Est.Aturdido:
                    nuestro = true; t += dt;
                    Tocar("GuardiaRota", 1.5f);
                    if (t >= tAturdido) estado = Est.Libre;
                    break;
                case Est.Muerto:
                    nuestro = true; tMuerte += dt;
                    Tocar("EsgrimaMuerte1", 1.5f);
                    if (esJugador && tMuerte > 3.5f) Revivir();
                    else if (!esJugador && tMuerte > 8f) Destroy(gameObject);
                    break;
            }
            pideAtacar = false; pideEsquivar = false;

            // el jugador: mientras actúa, el movimiento se bloquea (solo gira) y la animación la manda el combate
            if (jug != null)
            {
                if (nuestro) { jug.AnimaOtro = true; jug.SoloGirar = true; tomoAnim = true; }
                else if (tomoAnim) { jug.AnimaOtro = false; jug.SoloGirar = false; tomoAnim = false; }
            }
        }

        // ---------- acciones ----------
        void Atacar()
        {
            var lista = Ataques;
            clipActual = lista[combo % lista.Length]; combo++;
            if (Anim == null || !Anim.HayClip(clipActual)) clipActual = lista[0];
            Tiempos(clipActual, out impactoActual, out finActual, out velActual);
            durActual = Dur(clipActual, velActual);
            estado = Est.Atacando; t = 0; golpeHecho = false; sonoAire = false; idAtaque++;
            energia -= Costo; tSinGastar = 0;
            if (Anim != null) Anim.Reiniciar(clipActual);
            // se da vuelta hacia el rival más cercano que tenga adelante
            var o = Rival(Alcance + 1.6f, 80f);
            if (o != null) { var d = o.transform.position - transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d); }
        }

        void Esquivar()
        {
            estado = Est.Esquivando; t = 0; energia -= COSTO_ESQUIVA; tSinGastar = 0;
            vel = -transform.forward * 5f;
            if (Anim != null) Anim.Reiniciar("PunosEsquivar");
        }

        Luchador Rival(float alcance, float cono)
        {
            Luchador mejor = null; float md = alcance;
            foreach (var l in Todos)
            {
                if (l == this || l.bando == bando || l.Muerto) continue;
                var d = l.transform.position - transform.position; d.y = 0;
                float dist = d.magnitude;
                if (dist > md) continue;
                if (dist > 0.3f && Vector3.Angle(transform.forward, d) > cono) continue;
                md = dist; mejor = l;
            }
            return mejor;
        }

        Fauna fauna;
        void Golpear()
        {
            var o = Rival(Alcance + 0.3f, 65f);
            if (o != null) { o.Recibir(this, Dano); return; }
            if (!esJugador) return;
            // sin rival a mano: el golpe puede alcanzar un animal (perros, vacas, ovejas...)
            if (fauna == null) fauna = FindAnyObjectByType<Fauna>();
            if (fauna != null) { var a = transform.position + Vector3.up * 1f; if (fauna.Flechazo(a, a + transform.forward * (Alcance + 0.5f), transform.forward, out _, Dano) != null) Impacto.Golpe(PausaDe(arma), TemblorDe(arma)); }
        }

        // ---------- sonido ----------
        bool sonoAire;
        /// El arma corta el aire un instante antes de llegar.
        void SonarAire() { sonoAire = true; if (esJugador) Sucesos.Avisar(TipoSuceso.Amago, transform.position, transform.position); Sonido.Tocar(arma == ArmaCuerpo.Punos ? "aire_puno" : "aire_hoja", transform.position, arma == ArmaCuerpo.Espada ? 0.6f : 0.4f, 0.1f); }
        static string SonidoDe(ArmaCuerpo a) => a == ArmaCuerpo.Punos ? "golpe" : "tajo";

        public void Aturdir(float seg)
        {
            if (Muerto) return;
            estado = Est.Aturdido; t = 0; tAturdido = seg;
            if (Anim != null) Anim.Reiniciar("GuardiaRota");
        }

        /// Micropausa y sacudida, solo si el jugador está en el golpe. Fuerza según el arma del que pega.
        void Sentir(Luchador atacante, float pausa, float temblor) { if (esJugador || (atacante != null && atacante.esJugador)) Impacto.Golpe(pausa, temblor); }
        static float PausaDe(ArmaCuerpo a) => a == ArmaCuerpo.Punos ? 0.045f : a == ArmaCuerpo.Cuchillo ? 0.055f : 0.075f;
        static float TemblorDe(ArmaCuerpo a) => a == ArmaCuerpo.Punos ? 0.4f : a == ArmaCuerpo.Cuchillo ? 0.45f : 0.65f;

        bool muertoPorPersona;
        /// Futuro: si es true, morir a manos de otra persona te cuesta la mitad de la plata y las armas que se pueden perder (nunca el cuchillo de la misión inicial).
        public static bool PenalizarMuertePorPersona = false;

        public void Recibir(Luchador atacante, float dano)
        {
            if (Muerto) return;
            muertoPorPersona = true;
            if (agotado) dano *= 1.4f;
            var dir = transform.position - atacante.transform.position; dir.y = 0;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : atacante.transform.forward;
            if (estado == Est.Esquivando) { Decir("Esquiva"); return; }
            if (estado == Est.Bloqueando && Vector3.Angle(transform.forward, -dir) < 85f)
            {
                if (tBloqueo <= (esJugador ? VENTANA_PARRY : VENTANA_PARRY_IA))
                {
                    // parry: el golpe rebota, el atacante queda abierto y el que paró recupera aire
                    atacante.Aturdir(1.1f);
                    energia = Mathf.Min(energiaMax, energia + 12f);
                    Decir("¡Parry!"); atacante.Decir("");
                    if (Anim != null) { Anim.Reiniciar("BloqueoImpacto"); }
                    tImpacto = 0.3f;
                    Sentir(atacante, 0.09f, 0.5f);
                    Sonido.Tocar(arma != ArmaCuerpo.Punos && atacante.arma != ArmaCuerpo.Punos ? "parada" : "bloqueo", transform.position);
                    return;
                }
                energia -= dano * 1.2f; tSinGastar = 0; tImpacto = 0.3f;
                vida -= dano * 0.12f;
                vel = dir * 1.5f;
                if (Anim != null) Anim.Reiniciar("BloqueoImpacto");
                Decir("Bloqueo");
                Sentir(atacante, 0.03f, 0.3f);
                Sonido.Tocar(arma != ArmaCuerpo.Punos && atacante.arma != ArmaCuerpo.Punos ? "choque" : "bloqueo", transform.position, 0.85f);
                if (energia <= 0) { energia = 0; Aturdir(1.3f); Decir("¡Guardia rota!"); Sentir(atacante, 0.09f, 0.6f); }
                if (vida <= 0) Morir(dir);
                return;
            }
            vida -= dano;
            Sonido.Tocar(SonidoDe(atacante.arma), transform.position);
            Polvora.Sangre(transform.position + Vector3.up * 1.3f, dir, transform.position + dir * 0.4f);
            if (vida <= 0) { Sentir(atacante, 0.13f, 0.85f); Morir(dir); return; }
            Sentir(atacante, PausaDe(atacante.arma), TemblorDe(atacante.arma));
            estado = Est.Golpeado; t = 0; vel = dir * 3f;
            if (Anim != null) Anim.Reiniciar("PunosGolpeCuerpo");
        }

        /// Golpe de un animal (embestida): menos que un hombre armado, y no pasa si esquivás.
        public void RecibirEmbestida(Vector3 desde, float dano)
        {
            if (Muerto || estado == Est.Esquivando) return;
            muertoPorPersona = false;
            var dir = transform.position - desde; dir.y = 0;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward;
            if (estado == Est.Bloqueando) { dano *= 0.3f; energia = Mathf.Max(0f, energia - 10f); }
            vida -= dano;
            Polvora.Sangre(transform.position + Vector3.up * 1.3f, dir, transform.position + dir * 0.4f);
            if (vida <= 0) { Morir(dir); return; }
            Sentir(null, 0.06f, 0.6f);
            Sonido.Tocar("golpe", transform.position);
            estado = Est.Golpeado; t = 0; vel = dir * 4f;
            if (Anim != null) Anim.Reiniciar("PunosGolpeCuerpo");
            Decir("");
        }

        void Morir(Vector3 dir)
        {
            vida = 0; estado = Est.Muerto; tMuerte = 0;
            Sonido.Tocar("caida", transform.position, 0.8f);
            transform.rotation = Quaternion.LookRotation(-dir);   // de espaldas a donde viene el golpe
            vel = dir * 2f;
            if (Anim != null) Anim.Reiniciar("EsgrimaMuerte1");
            Decir("");
        }

        void Revivir()
        {
            vida = vidaMax; energia = energiaMax; estado = Est.Libre; combo = 0;
            if (jug != null) { jug.AnimaOtro = false; jug.SoloGirar = false; }
            if (esJugador) DespertarEnElRancho();
            tomoAnim = false;
        }

        /// Si morís, despertás en el rancho de los peones, entero y sin recordar bien cómo llegaste.
        /// (Si te mató otra persona y PenalizarMuertePorPersona está activo, además perdés la mitad de la plata y las armas que se pueden perder.)
        void DespertarEnElRancho()
        {
            var j = FindAnyObjectByType<JuegoPago>();
            string aviso = "Te despertás en el rancho, dolorido. Alguien te trajo.";
            if (PenalizarMuertePorPersona && muertoPorPersona)
            {
                int perdida = Partida.Monedas / 2; Partida.Monedas -= perdida;
                var perdidas = new System.Collections.Generic.List<string>();
                foreach (var id in new[] { "espada", "arco" })   // el cuchillo de la misión inicial nunca se pierde
                    if (Partida.Cantidad(id) > 0) { Partida.Sacar(id, Partida.Cantidad(id)); perdidas.Add(id == "espada" ? "el sable" : "el arco"); }
                if (perdida > 0 || perdidas.Count > 0)
                    aviso += $" Te robaron {(perdida > 0 ? "$" + perdida : "")}{(perdida > 0 && perdidas.Count > 0 ? " y " : "")}{(perdidas.Count > 0 ? string.Join(" y ", perdidas) : "")}.";
            }
            var k = MapaPago.K(0.59f, 0.9f);
            var p = new Vector3(k.x + 3f, 0f, -(k.y + 12f));
            p.y = Terreno.Altura(p) + 0.3f;
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = p; transform.rotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
            arma = ArmaCuerpo.Punos;
            if (j != null) j.Decir(aviso);
        }

        // ---------- pantalla ----------
        [System.NonSerialized] GUIStyle sTexto;
        [System.NonSerialized] JuegoPago juego;
        void OnGUI()
        {
            var cam = Camera.main; if (cam == null || MesaTruco.EnMesa) return;
            if (esJugador && juego == null) juego = FindAnyObjectByType<JuegoPago>();
            if (sTexto == null) sTexto = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
            var pos = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.35f);
            if (pos.z <= 0) return;
            float y = Screen.height - pos.y;
            if (!esJugador && !Muerto)
            {
                Barra(pos.x - 30, y, 60, 6, vida / vidaMax, new Color(0.8f, 0.15f, 0.1f));
                Barra(pos.x - 30, y + 8, 60, 4, energia / energiaMax, new Color(0.9f, 0.75f, 0.2f));
            }
            if (tTexto > 0 && texto != "")
            {
                GUI.color = Color.black; GUI.Label(new Rect(pos.x - 79, y - 29, 160, 26), texto, sTexto);
                GUI.color = new Color(1f, 0.9f, 0.5f); GUI.Label(new Rect(pos.x - 80, y - 30, 160, 26), texto, sTexto);
                GUI.color = Color.white;
            }
            if (esJugador && (juego == null || !juego.EnDialogo))   // hablando no hay nada más en pantalla que el texto
            {
                float x = 20, yy = Screen.height - 60;
                Barra(x, yy, 220, 12, vida / vidaMax, new Color(0.8f, 0.15f, 0.1f));
                Barra(x, yy + 16, 220, 8, energia / energiaMax, new Color(0.9f, 0.75f, 0.2f));
                GUI.color = Color.white; GUI.Label(new Rect(x, yy - 26, 420, 24), "Arma: " + Nombre(arma) + "      J atacar     K bloquear (justo antes del golpe: parry)     V cambiar arma");
            }
        }

        static Texture2D blanco;
        static void Barra(float x, float y, float w, float h, float f, Color c)
        {
            if (blanco == null) { blanco = new Texture2D(1, 1); blanco.SetPixel(0, 0, Color.white); blanco.Apply(); }
            GUI.color = new Color(0, 0, 0, 0.6f); GUI.DrawTexture(new Rect(x - 1, y - 1, w + 2, h + 2), blanco);
            GUI.color = c; GUI.DrawTexture(new Rect(x, y, w * Mathf.Clamp01(f), h), blanco);
            GUI.color = Color.white;
        }
    }
}
