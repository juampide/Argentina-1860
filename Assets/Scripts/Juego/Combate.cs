using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Control del combate del jugador (prototipo): solo tres botones. J ataca (con la arma que tenga), K bloquea (mantener; justo antes del golpe es parry),
    /// V cambia de arma. F7 (solo para pruebas) pone un enemigo adelante, cada toque con otra arma. Joystick: cuadrado/oeste ataca, gatillo/hombro izquierdo bloquea.
    /// </summary>
    public class ControlCombate : MonoBehaviour
    {
        Luchador l; ControlJugador jug; Arqueria arq;
        int proxArma;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            var j = FindAnyObjectByType<ControlJugador>();
            if (j == null || j.GetComponent<ControlCombate>() != null) return;
            j.gameObject.AddComponent<ControlCombate>();
        }

        void Awake()
        {
            jug = GetComponent<ControlJugador>();
            arq = GetComponent<Arqueria>();
            l = GetComponent<Luchador>();
            if (l == null) l = gameObject.AddComponent<Luchador>();
            l.esJugador = true; l.bando = 0;
        }

        void Update()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            if (kb != null && kb.f7Key.wasPressedThisFrame) PonerEnemigo();
            if (!Faena.Ocupado && !Luchador.Disponible(l.arma)) l.arma = ArmaCuerpo.Punos;   // se te acabó el arma (se vendió o se perdió)
            bool libre = jug != null && !jug.Bloqueado && jug.Montura == null && (arq == null || !arq.Ocupado) && !jug.Agachado;
            if (!libre) { l.pideBloquear = false; return; }
            if (((kb != null && kb.vKey.wasPressedThisFrame) || (gp != null && gp.dpad.up.wasPressedThisFrame)) && l.estado == Luchador.Est.Libre) CambiarArma();
            if ((kb != null && kb.jKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame)) l.pideAtacar = true;
            l.pideBloquear = (kb != null && kb.kKey.isPressed) || (gp != null && (gp.leftShoulder.isPressed || gp.leftTrigger.isPressed));
        }

        /// V: pasa a la siguiente arma que tengas en el morral (puños, cuchillo, sable).
        void CambiarArma()
        {
            for (int i = 1; i <= 3; i++)
            {
                var a = (ArmaCuerpo)(((int)l.arma + i) % 3);
                if (Luchador.Disponible(a)) { l.arma = a; return; }
            }
        }

        void PonerEnemigo()
        {
            var ficha = Resources.Load<FichaPersonaje>("Fichas/gallego");
            var go = new GameObject("Enemigo de prueba");
            go.SetActive(false);
            go.transform.position = transform.position + transform.forward * 3.5f;
            go.transform.rotation = Quaternion.LookRotation(-transform.forward);
            var mp = go.AddComponent<ModeloPersonaje>();
            mp.ficha = ficha;
            var lu = go.AddComponent<Luchador>();
            lu.bando = 1; lu.arma = (ArmaCuerpo)(proxArma % 3); proxArma++;
            go.AddComponent<IAPeleador>();
            go.SetActive(true);
            go.transform.position = new Vector3(go.transform.position.x, Terreno.Altura(go.transform.position), go.transform.position.z);
        }
    }

    /// Pinta de rojizo al enemigo de prueba (el modelo es el del gallego) cuando ya armó el esqueleto.
    public class TinteEnemigo : MonoBehaviour
    {
        float espera = 0.3f;
        void Update()
        {
            espera -= Time.deltaTime;
            if (espera > 0) return;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.materials)
                {
                    var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                    c = Color.Lerp(c, new Color(0.75f, 0.2f, 0.15f), 0.4f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    if (m.HasProperty("_Color")) m.color = c;
                }
            Destroy(this);
        }
    }

    /// Cabeza del enemigo de prueba: se acerca al rival, ataca cada tanto, y a veces bloquea cuando le viene un golpe.
    public class IAPeleador : MonoBehaviour
    {
        Luchador l, blanco; ModeloPersonaje mp;
        float tAtaque = 1.5f, tBloqueo, fase;
        int ultimoVisto = -1;
        const float VEL = 3.2f, PROB_BLOQUEO = 0.45f;
        bool cansado;

        void Awake() { l = GetComponent<Luchador>(); mp = GetComponent<ModeloPersonaje>(); tAtaque = Random.Range(0.6f, 1.4f); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (l.Muerto) return;
            // rival más cercano
            blanco = null; float md = 30f;
            foreach (var o in Luchador.Todos)
            {
                if (o == l || o.bando == l.bando || o.Muerto) continue;
                float d = Vector3.Distance(o.transform.position, transform.position);
                if (d < md) { md = d; blanco = o; }
            }
            if (blanco == null) { Anim(false); return; }

            var haciaEl = blanco.transform.position - transform.position; haciaEl.y = 0;
            float dist = haciaEl.magnitude;
            bool libre = l.estado == Luchador.Est.Libre || l.estado == Luchador.Est.Bloqueando;
            if (libre && haciaEl.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(haciaEl), 240f * dt);

            // bloqueo: cuando el rival empieza un ataque cerca, a veces levanta la guardia
            if (blanco.estado == Luchador.Est.Atacando && blanco.idAtaque != ultimoVisto && blanco.ProgresoAtaque > 0.12f && dist < blanco.Alcance + 1.0f)
            {
                ultimoVisto = blanco.idAtaque;
                if (Random.value < PROB_BLOQUEO) tBloqueo = 0.8f;
            }
            if (tBloqueo > 0) tBloqueo -= dt;
            l.pideBloquear = tBloqueo > 0 && l.estado != Luchador.Est.Atacando;

            // cansancio: sin aire no ataca; se aparta y recupera hasta tener un buen margen, y mientras tanto es más vulnerable
            if (!cansado && l.energia < 20f) { cansado = true; l.Decir("Cansado"); }
            else if (cansado && l.energia > 60f) cansado = false;
            l.agotado = cansado;

            bool camina = false;
            if (cansado && l.estado == Luchador.Est.Libre && tBloqueo <= 0)
            {
                if (dist < l.Alcance * 2.2f)
                {
                    var p = transform.position - transform.forward * VEL * 0.35f * dt;   // retrocede despacio, mirando al rival
                    p.y = Terreno.Altura(p);
                    transform.position = p;
                    camina = true;
                }
            }
            else if (l.estado == Luchador.Est.Libre && tBloqueo <= 0)
            {
                if (dist > l.Alcance * 0.85f)
                {
                    var p = transform.position + transform.forward * VEL * dt;
                    p.y = Terreno.Altura(p);
                    transform.position = p;
                    camina = true;
                }
                else
                {
                    tAtaque -= dt;
                    if (tAtaque <= 0) { l.pideAtacar = true; tAtaque = Random.Range(0.6f, 1.5f); }
                }
            }
            if (l.estado == Luchador.Est.Libre) Anim(camina, dist < l.Alcance * 1.6f);
        }

        void Anim(bool camina, bool enGuardia = false)
        {
            var a = mp != null ? mp.Anim : null; if (a == null) return;
            fase += Time.deltaTime * (camina ? 8.5f : 1.2f);
            if (!camina && enGuardia && a.HayClip(l.ClipReposo)) a.Reproducir(l.ClipReposo);
            else a.Animar(fase, camina ? 1f : 0f);
        }
    }
}
