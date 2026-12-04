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
        const float VENTANA_PARRY = 0.3f, PUNTO_GOLPE = 0.4f, FIN_ATAQUE = 0.78f;
        const float COSTO_ESQUIVA = 15f, DURA_ESQUIVA = 0.45f, DURA_GOLPEADO = 0.32f;

        public string[] Ataques => arma == ArmaCuerpo.Punos ? new[] { "PunoJab", "PunoCruzado", "PunoGancho" }
            : arma == ArmaCuerpo.Cuchillo ? new[] { "CuchilloAtaque" }
            : new[] { "EsgrimaTajo1", "EsgrimaAtaque4", "EsgrimaTajo3" };
        public float Dano => arma == ArmaCuerpo.Punos ? 8f : arma == ArmaCuerpo.Cuchillo ? 14f : 22f;
        public float Alcance => arma == ArmaCuerpo.Punos ? 1.3f : arma == ArmaCuerpo.Cuchillo ? 1.2f : 1.9f;
        float Costo => arma == ArmaCuerpo.Punos ? 9f : arma == ArmaCuerpo.Cuchillo ? 13f : 19f;
        float VelAtaque => arma == ArmaCuerpo.Punos ? 2.3f : arma == ArmaCuerpo.Cuchillo ? 2.0f : 1.8f;
        public string ClipReposo => arma == ArmaCuerpo.Punos ? "PunosReposo" : arma == ArmaCuerpo.Cuchillo ? "CuchilloReposo" : "EsgrimaGuardia";
        public static string Nombre(ArmaCuerpo a) => a == ArmaCuerpo.Punos ? "Puños" : a == ArmaCuerpo.Cuchillo ? "Cuchillo" : "Espada";

        ModeloPersonaje modelo; ControlJugador jug; CharacterController cc;
        float t, tBloqueo, tAturdido, tImpacto, tSinGastar, tMuerte, tTexto, durActual;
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
            if ((int)arma == armaMostrada && armaGo != null) { armaGo.SetActive(!ocultar); return; }
            if ((int)arma == armaMostrada && armaGo == null && arma == ArmaCuerpo.Punos) return;
            if (armaGo != null) Destroy(armaGo);
            armaGo = null; armaMostrada = (int)arma;
            if (arma == ArmaCuerpo.Punos) return;
            var mano = Buscar(transform, "Hand_L"); var antebrazo = Buscar(transform, "LowerArm_L");
            if (mano == null || antebrazo == null) return;
            // armas hechas con piezas simples, con el mango en la palma y la hoja siguiendo el antebrazo: siempre bien agarradas (los modelos importados salían al revés o flotando)
            var dir = (mano.position - antebrazo.position).normalized;
            var raiz = new GameObject("arma").transform;
            raiz.SetParent(mano, false);
            raiz.position = mano.position + dir * 0.02f;
            var arriba = Vector3.ProjectOnPlane(transform.up, dir); if (arriba.sqrMagnitude < 0.01f) arriba = transform.forward;
            raiz.rotation = Quaternion.LookRotation(dir, arriba);
            raiz.localScale = Vector3.one / Mathf.Max(0.001f, mano.lossyScale.x);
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
                    Tocar(clipActual, VelAtaque);
                    if (!golpeHecho && t >= durActual * PUNTO_GOLPE) { golpeHecho = true; Golpear(); }
                    if (t >= durActual * FIN_ATAQUE) estado = Est.Libre;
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
            durActual = Dur(clipActual, VelAtaque);
            estado = Est.Atacando; t = 0; golpeHecho = false; idAtaque++;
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

        void Golpear()
        {
            var o = Rival(Alcance + 0.3f, 65f);
            if (o != null) o.Recibir(this, Dano);
        }

        public void Aturdir(float seg)
        {
            if (Muerto) return;
            estado = Est.Aturdido; t = 0; tAturdido = seg;
            if (Anim != null) Anim.Reiniciar("GuardiaRota");
        }

        public void Recibir(Luchador atacante, float dano)
        {
            if (Muerto) return;
            if (agotado) dano *= 1.4f;
            var dir = transform.position - atacante.transform.position; dir.y = 0;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : atacante.transform.forward;
            if (estado == Est.Esquivando) { Decir("Esquiva"); return; }
            if (estado == Est.Bloqueando && Vector3.Angle(transform.forward, -dir) < 85f)
            {
                if (tBloqueo <= VENTANA_PARRY)
                {
                    // parry: el golpe rebota, el atacante queda abierto y el que paró recupera aire
                    atacante.Aturdir(1.1f);
                    energia = Mathf.Min(energiaMax, energia + 12f);
                    Decir("¡Parry!"); atacante.Decir("");
                    if (Anim != null) { Anim.Reiniciar("BloqueoImpacto"); }
                    tImpacto = 0.3f;
                    return;
                }
                energia -= dano * 1.2f; tSinGastar = 0; tImpacto = 0.3f;
                vida -= dano * 0.12f;
                vel = dir * 1.5f;
                if (Anim != null) Anim.Reiniciar("BloqueoImpacto");
                Decir("Bloqueo");
                if (energia <= 0) { energia = 0; Aturdir(1.3f); Decir("¡Guardia rota!"); }
                if (vida <= 0) Morir(dir);
                return;
            }
            vida -= dano;
            Polvora.Sangre(transform.position + Vector3.up * 1.3f, dir, transform.position + dir * 0.4f);
            if (vida <= 0) { Morir(dir); return; }
            estado = Est.Golpeado; t = 0; vel = dir * 3f;
            if (Anim != null) Anim.Reiniciar("PunosGolpeCuerpo");
        }

        void Morir(Vector3 dir)
        {
            vida = 0; estado = Est.Muerto; tMuerte = 0;
            transform.rotation = Quaternion.LookRotation(-dir);   // de espaldas a donde viene el golpe
            vel = dir * 2f;
            if (Anim != null) Anim.Reiniciar("EsgrimaMuerte1");
            Decir("");
        }

        void Revivir()
        {
            vida = vidaMax; energia = energiaMax; estado = Est.Libre; combo = 0;
            if (jug != null) { jug.AnimaOtro = false; jug.SoloGirar = false; }
            tomoAnim = false;
        }

        // ---------- pantalla ----------
        GUIStyle sTexto;
        void OnGUI()
        {
            var cam = Camera.main; if (cam == null) return;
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
            if (esJugador)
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
