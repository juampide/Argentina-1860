using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// La pulpería de noche. A la hora de cerrar se trancan las puertas. Igual se puede entrar: levantando la tranca de la puerta
    /// de servicio con un cuchillo (despacio y sin ruido) o rompiendo cualquiera de las dos (se oye). El ruido y los testigos
    /// llenan la alarma; cuando se llena, alguien va a buscar al juez de paz y él viene con el farol. Si te encuentra adentro
    /// o con lo robado cerca, devolvés todo, pagás multa y pasás la noche en el cepo.
    /// Todo lo que se ajusta está en las constantes de abajo.
    /// </summary>
    public class CierreNocturno : MonoBehaviour
    {
        public static CierreNocturno Instancia { get; private set; }

        // ---------- lo que se ajusta ----------
        /// Cuántos golpes aguanta la puerta a patadas y a hachazos.
        const int PATADAS_FRENTE = 7, PATADAS_ATRAS = 5, HACHAZOS = 3;
        /// Alarma que suma cada cosa (se llena en 1), y lo que baja por segundo cuando no pasa nada.
        const float RUIDO_GOLPE = 0.13f, RUIDO_TRANCA = 0.10f, RUIDO_ROMPER = 0.3f, BAJA = 0.006f;
        /// Segundos desde que avisan hasta que el juez sale de su casa, y cuánto busca antes de volverse.
        const float DEMORA_JUEZ = 14f, BUSCA = 25f;
        const int CAJON_MIN = 12, CAJON_MAX = 28, MULTA = 10, POR_ESTANTE = 3;
        static readonly (float x0, float x1, string id)[] ESTANTES = { (-8f, -2.5f, "tela"), (-2.5f, 0.4f, "yerba"), (0.4f, 3f, "tabaco"), (3f, 8f, "cana") };

        class Puerta
        {
            public string nombre; public Vector3 local, afuera; public Transform[] hojas; public Quaternion[] abiertas; public BoxCollider col;
            public float k = 1; public bool rota, destrancada; public int golpes, aguanta; public float sacude;
        }
        Puerta frente, atras;
        Pulperia pulperia; JuegoPago juego; ControlJugador jug; Ambiente ambiente; NPC juez;
        Transform T => pulperia.transform;

        // la noche en curso
        public float Alarma { get; private set; }
        public enum Aviso { Nada, Avisado, EnCamino, Busca }
        public Aviso Etapa { get; private set; }
        bool cerrada, vioAlgo; float tEtapa, enfria, tMano, delito, tNegro, perdon; bool cajonVacio; int cajon;
        readonly Dictionary<string, int> estante = new Dictionary<string, int>(), botin = new Dictionary<string, int>();
        int plataRobada; bool robaronAnoche, rompieronAnoche;
        Farol farol;
        // la tranca: una marca va y viene; hay que apretar cuando pasa por la muesca
        bool tranca; float fTranca, muesca; int muescas; Vector3 dondeTranca;

        public bool Cerrada => cerrada;
        public bool Rota => frente != null && (frente.rota || atras.rota);
        /// Lo que se puede hacer acá con la E (null: nada), y dónde mostrarlo.
        public string Texto { get; private set; }
        public Vector3 Punto { get; private set; }
        Action accion;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar()
        {
            var go = new GameObject("Cierre nocturno"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideInHierarchy;
            Instancia = go.AddComponent<CierreNocturno>(); Instancia.Armar();
            SceneManager.sceneLoaded -= AlCargar; SceneManager.sceneLoaded += AlCargar;
        }
        static void AlCargar(Scene e, LoadSceneMode m) { if (Instancia != null) Instancia.Armar(); }
        void OnDestroy() { SceneManager.sceneLoaded -= AlCargar; if (Instancia == this) Instancia = null; }

        void Armar()
        {
            frente = atras = null; juez = null; farol = null; Texto = null; accion = null; tranca = false; robaronAnoche = rompieronAnoche = false; cerrada = false;
            pulperia = FindAnyObjectByType<Pulperia>(); juego = FindAnyObjectByType<JuegoPago>(); jug = FindAnyObjectByType<ControlJugador>(); ambiente = FindAnyObjectByType<Ambiente>();
            Noche(); botin.Clear(); plataRobada = 0;
        }

        /// Todo en su lugar para la noche que viene.
        void Noche()
        {
            Alarma = 0; Etapa = Aviso.Nada; cajonVacio = false; vioAlgo = false; cajon = UnityEngine.Random.Range(CAJON_MIN, CAJON_MAX + 1); estante.Clear();
            foreach (var e in ESTANTES) estante[e.id] = POR_ESTANTE;
            foreach (var p in new[] { frente, atras }) if (p != null) { p.rota = p.destrancada = false; p.golpes = 0; }
        }

        bool Listo()
        {
            if (frente != null) return true;
            if (pulperia == null || juego == null || jug == null || pulperia.HojasFrente == null || pulperia.HojaServicio == null) return false;
            Puerta P(string n, Vector3 l, Vector3 af, int aguanta, Vector3 caja, params Transform[] h)
            {
                var go = new GameObject("puerta (colisión)"); go.transform.SetParent(T, false); go.transform.localPosition = l + Vector3.up * 1.2f;
                go.AddComponent<PuertaDeNoche>(); var c = go.AddComponent<BoxCollider>(); c.size = caja; c.enabled = false;
                return new Puerta { nombre = n, local = l, afuera = af, hojas = h, abiertas = Array.ConvertAll(h, x => x.localRotation), col = c, aguanta = aguanta };
            }
            frente = P("la puerta", new Vector3(0, 0, -4.35f), Vector3.back, PATADAS_FRENTE, new Vector3(1.8f, 2.4f, 0.25f), pulperia.HojasFrente);
            atras = P("la puerta de servicio", new Vector3(10.85f, 0, Pulperia.SERVICIO), Vector3.right, PATADAS_ATRAS, new Vector3(0.25f, 2.4f, 1f), pulperia.HojaServicio);
            foreach (var n in NPC.Todos) if (n.Ficha != null && n.Ficha.id == "remigio") juez = n;
            return true;
        }

        bool Adentro(Vector3 mundo) { var l = T.InverseTransformPoint(mundo); return Mathf.Abs(l.x) < 10.8f && Mathf.Abs(l.z) < 4.3f; }
        bool JugAdentro => Adentro(jug.transform.position);

        void Update()
        {
            if (!Listo()) return;
            float dt = Time.deltaTime; tNegro = Mathf.Max(0, tNegro - dt); tMano -= dt; enfria += dt;
            bool abierto = Rutina.De("isidro").Abierto(Ambiente.Hora);
            if (abierto && cerrada) { cerrada = false; Luces(true); Amanecer(); }
            else if (!abierto && !cerrada && !MesaTruco.Ocupado && !QuedaGente()) { cerrada = true; Noche(); Luces(false); if (Cerca(18f)) Sonido.Tocar("caida", T.TransformPoint(frente.local), 0.5f); }
            Mover(frente, !cerrada || frente.rota || frente.destrancada || Pasa(frente), dt);
            Mover(atras, atras.rota || atras.destrancada || Pasa(atras), dt);
            Texto = null; accion = null;
            if (tranca) MoverTranca(dt); else if (cerrada && !juego.EnDialogo && jug.Montura == null && !jug.Bloqueado) Ofrecer();
            if (cerrada) Vigilar(dt);
        }

        // al cerrar se apagan los faroles de adentro; queda uno a media luz
        readonly List<Light> apagadas = new List<Light>();
        void Luces(bool prender)
        {
            if (prender) { foreach (var x in apagadas) if (x != null) x.enabled = true; apagadas.Clear(); return; }
            foreach (var x in Resources.FindObjectsOfTypeAll<Light>())
                if (x.gameObject.scene.IsValid() && x.enabled && x.type != LightType.Directional && x.name != "luz interior" && Adentro(x.transform.position) && x.GetComponentInParent<NPC>() == null) { x.enabled = false; apagadas.Add(x); }
        }

        bool Cerca(float d) => (jug.transform.position - T.position).sqrMagnitude < d * d;
        /// Los del truco o el pulpero todavía no salieron.
        bool QuedaGente() { foreach (var n in NPC.Todos) if (!n.Muerto && !n.Adentro && (n.transform.position - T.position).sqrMagnitude < 400 && Adentro(n.transform.position)) return Cerca(90f); return false; }
        /// Un vecino con llave que pasa por la puerta.
        bool Pasa(Puerta p) { var c = T.TransformPoint(p.local); foreach (var n in NPC.Todos) if (!n.Adentro && !n.Muerto && (n.transform.position - c).sqrMagnitude < 2.6f) return true; return false; }

        void Mover(Puerta p, bool abierta, float dt)
        {
            p.k = Mathf.MoveTowards(p.k, abierta ? 1 : 0, dt * 2.2f); p.sacude = Mathf.Max(0, p.sacude - dt * 3f);
            float s = Mathf.SmoothStep(0, 1, p.k);
            for (int i = 0; i < p.hojas.Length; i++)
            {
                if (p.hojas[i] == null) continue;
                var q = Quaternion.Slerp(Quaternion.identity, p.abiertas[i], p.rota ? s * (0.45f + 0.3f * i) : s);
                if (p.rota) q *= Quaternion.Euler(0, 0, i == 0 ? 7f : -4f);   // colgando de una bisagra
                p.hojas[i].localRotation = q * Quaternion.Euler(0, Mathf.Sin(Time.time * 70f) * p.sacude * 3f, 0);
            }
            p.col.enabled = p.k < 0.5f;
        }

        // ---------- lo que se puede hacer ----------
        /// Aprieta la E. Devuelve true si había algo para hacer.
        public bool Usar() { if (tranca) { ApretarTranca(); return true; } if (accion == null || tMano > 0) return false; accion(); return true; }

        void Ofrecer()
        {
            var p = jug.transform.position; if ((p - T.position).sqrMagnitude > 256) return;
            var l = T.InverseTransformPoint(p); bool adentro = JugAdentro;
            foreach (var d in new[] { frente, atras })
            {
                if (d.k > 0.5f || d.rota) continue;
                var v = l - d.local; v.y = 0; if (v.magnitude > 1.7f) continue;
                Punto = T.TransformPoint(d.local) + Vector3.up * 1.3f;
                if (adentro) { Texto = "Sacar la tranca y abrir"; accion = () => { d.destrancada = true; tMano = 0.6f; Sonido.Tocar("soltar", Punto, 0.5f); }; return; }
                bool hacha = Partida.Cantidad("hacha") > 0;
                if (d == atras && Partida.Cantidad("cuchillo") > 0 && d.golpes == 0) { Texto = "Levantar la tranca con el cuchillo"; accion = EmpezarTranca; return; }
                Texto = hacha ? "Romper " + d.nombre + " a hachazos (se oye)" : "Romper " + d.nombre + " a patadas (se oye)";
                accion = () => Golpear(d, hacha); return;
            }
            if (!adentro) return;
            if (!cajonVacio && Vector2.Distance(new Vector2(l.x, l.z), new Vector2(0, 1.9f)) < 1.1f)
            {
                Punto = T.TransformPoint(new Vector3(0, 1.1f, 1.2f)); Texto = "Vaciar el cajón de la plata";
                accion = () => { cajonVacio = true; Partida.Monedas += cajon; plataRobada += cajon; delito = Time.time; tMano = 1f; Sonido.Tocar("naipe", Punto, 0.8f); juego.Decir($"Había ${cajon} en el cajón."); };
                return;
            }
            if (l.z < 1.8f) return;
            foreach (var e in ESTANTES)
            {
                if (l.x < e.x0 || l.x >= e.x1 || estante[e.id] <= 0) continue;
                var o = Catalogo.Buscar(e.id); if (o == null) return;
                Punto = T.TransformPoint(new Vector3(l.x, 1.5f, 3.7f)); Texto = "Llevarse " + o.nombre.ToLowerInvariant();
                accion = () =>
                {
                    tMano = 0.9f; if (!Partida.Dar(o)) { juego.Decir("No te entra más en el morral."); return; }
                    estante[e.id]--; botin.TryGetValue(e.id, out var n); botin[e.id] = n + 1; delito = Time.time; Sonido.Tocar("soltar", Punto, 0.4f); juego.Decir("Te guardaste: " + o.nombre.ToLowerInvariant() + ".");
                };
                return;
            }
        }

        void Golpear(Puerta d, bool hacha)
        {
            tMano = hacha ? 1.1f : 0.8f; delito = Time.time; d.sacude = 1; d.golpes += hacha ? Mathf.CeilToInt(d.aguanta / (float)HACHAZOS) : 1;
            jug.MirarA(T.TransformPoint(d.local));
            bool cede = d.golpes >= d.aguanta; d.rota = cede;
            Sonido.Tocar(cede ? "caida" : "choque", Punto, 1f, 0.12f); if (cede) Sonido.Tocar("bloqueo", Punto, 1f);
            Ruido(Punto, cede ? RUIDO_ROMPER : RUIDO_GOLPE);
            if (cede) juego.Decir("La puerta cedió. Apurate, que eso se oyó lejos.");
            else if (d == atras && !hacha && d.golpes == 1 && Partida.Cantidad("cuchillo") == 0) juego.Decir("Por la rendija se ve la tranca. Con un cuchillo se podría levantar sin hacer ruido.");
        }

        void EmpezarTranca() { tranca = true; muescas = 0; fTranca = 0; muesca = UnityEngine.Random.Range(0.25f, 0.75f); dondeTranca = jug.transform.position; delito = Time.time; tMano = 0.3f; }
        float MarcaTranca => 0.5f + 0.5f * Mathf.Sin(fTranca);
        const float ANCHO_MUESCA = 0.11f;
        void MoverTranca(float dt)
        {
            fTranca += dt * (1.9f + muescas * 0.55f); delito = Time.time;
            var kb = Keyboard.current;
            if ((jug.transform.position - dondeTranca).sqrMagnitude > 0.6f || (kb != null && kb.escapeKey.wasPressedThisFrame) || juego.EnDialogo || !cerrada) tranca = false;
        }
        void ApretarTranca()
        {
            if (tMano > 0) return; tMano = 0.25f; var c = T.TransformPoint(atras.local);
            if (Mathf.Abs(MarcaTranca - muesca) < ANCHO_MUESCA)
            {
                Sonido.Tocar("parada", c, 0.25f, 0.2f);
                if (++muescas >= 3) { tranca = false; atras.destrancada = true; Sonido.Tocar("soltar", c, 0.5f); juego.Decir("La tranca se levantó. Nadie oyó nada."); return; }
                muesca = Mathf.Repeat(muesca + UnityEngine.Random.Range(0.3f, 0.6f), 0.8f) + 0.1f;
            }
            else { atras.sacude = 0.5f; Sonido.Tocar("parada", c, 0.9f, 0.2f); Ruido(c, RUIDO_TRANCA); }
        }
        /// Para pruebas: aprieta justo en la muesca.
        public void AcertarTranca() { if (!tranca) return; fTranca = Mathf.Asin(muesca * 2 - 1); tMano = 0; ApretarTranca(); }
        public bool EnTranca => tranca;

        // ---------- el ruido y los que miran ----------
        void Ruido(Vector3 donde, float cuanto)
        {
            Sucesos.Avisar(TipoSuceso.Ruido, donde, jug.transform.position); enfria = 0;
            int despiertos = 0; foreach (var n in NPC.Todos) if (!n.Muerto && !n.Adentro && n != juez && (n.transform.position - donde).sqrMagnitude < 45 * 45) despiertos++;
            Sumar(cuanto * (1f + 0.35f * Mathf.Min(3, despiertos)));
        }
        void Sumar(float x) { if (Etapa == Aviso.Nada) Alarma = Mathf.Min(1, Alarma + x); }

        bool Ve(NPC n, float hasta)
        {
            var d = jug.transform.position - n.transform.position; d.y = 0; float m = d.magnitude; if (m > hasta) return false;
            if (m > 2.5f && Vector3.Angle(n.transform.forward, d) > 80f) return false;
            var a = n.transform.position + Vector3.up * 1.6f; var b = jug.transform.position + Vector3.up * 1.2f; var v = b - a;
            foreach (var h in Physics.RaycastAll(a, v.normalized, v.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(n.transform) && !h.collider.transform.IsChildOf(jug.transform) && !(h.collider is CapsuleCollider)) return false;
            return true;
        }

        void Vigilar(float dt)
        {
            if (juego.EnDialogo) return;   // mientras se habla no corre nada (si no, el juez lo agarraba dos veces)
            bool enFalta = JugAdentro || Time.time - delito < 5f;
            if (Etapa == Aviso.Nada)
            {
                if (enFalta) foreach (var n in NPC.Todos)
                    {
                        if (n.Muerto || n.Adentro || !Ve(n, 15f)) continue;
                        if (n == juez) { if (Time.time > perdon) Atrapar(); return; }
                        n.Decir("¡Ladrón! ¡Están robando la pulpería!"); vioAlgo = true; Alarma = 1; break;
                    }
                if (enfria > 6f) Alarma = Mathf.Max(0, Alarma - BAJA * dt);
                if (Alarma < 1) return;
                if (juez == null || juez.Muerto) return;
                Etapa = Aviso.Avisado; tEtapa = DEMORA_JUEZ; juego.Decir("Alguien salió a buscar al juez de paz.");
                return;
            }
            if (juez == null || juez.Muerto) { Etapa = Aviso.Nada; Alarma = 0; return; }
            if (Etapa == Aviso.Avisado)
            {
                if ((tEtapa -= dt) > 0) return;
                Etapa = Aviso.EnCamino; juez.Decir("¡Alto en nombre de la ley!");
                var p = T.TransformPoint((atras.rota ? atras : frente).local + (atras.rota ? atras : frente).afuera * 1.6f);
                juez.Mandar(p, T.position, () => { Etapa = Aviso.Busca; tEtapa = BUSCA; Revisar(); }, ligero: true);
            }
            PonerFarol();
            bool conBotin = plataRobada > 0 || botin.Count > 0;
            if (!juego.EnDialogo && Time.time > perdon && (Ve(juez, 11f) || (Etapa == Aviso.Busca && JugAdentro)) && (enFalta || (conBotin && Cerca(35f)))) { Atrapar(); return; }
            if (Etapa == Aviso.Busca && (tEtapa -= dt) <= 0) { Etapa = Aviso.Nada; Alarma = 0; juez.Decir("Ya va a aparecer. Acá nos conocemos todos."); }
        }

        void Revisar() => juez.Decir(Rota ? "Rompieron la puerta. ¡Salga de ahí quien sea!" : "¿Quién anda? ¡Salga con las manos a la vista!");

        void PonerFarol()
        {
            if (farol != null || juez.Adentro) return;
            Transform mano = null; foreach (var t in juez.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("L_Hand") || t.name.EndsWith("hand_l")) mano = t;
            var g = new GameObject("farol del juez").transform; g.SetParent(juez.transform, false); g.localPosition = new Vector3(-0.32f, 1.12f, 0.18f);
            farol = Farol.Colgar(g);
        }

        void Atrapar()
        {
            tranca = false; Etapa = Aviso.Busca; tEtapa = 2f;
            int multa = Mathf.Min(MULTA, Mathf.Max(0, Partida.Monedas - plataRobada)); bool robo = plataRobada > 0 || botin.Count > 0;
            var l = new[]
            {
                "¡Quieto ahí! Rufino Aramburu, juez de paz del partido. Dese vuelta despacio.",
                robo ? "Con lo ajeno encima, y a esta hora. Devuelva todo, hasta la última yerba." : "Metido en casa ajena y a deshora. No me haga preguntarle qué buscaba.",
                "La multa la paga ahora. La noche, la pasa en el cepo. Y dé gracias que no lo mando a la frontera.",
            };
            juego.Decirle(juez, l, () => Cepo(multa));
        }

        void Cepo(int multa)
        {
            foreach (var b in botin) Partida.Sacar(b.Key, Mathf.Min(b.Value, Partida.Cantidad(b.Key)));
            Partida.Monedas = Mathf.Max(0, Partida.Monedas - plataRobada - multa); botin.Clear(); plataRobada = 0;
            var r = Relacion.Con("isidro"); r.Enojo = Mathf.Min(10, r.Enojo + 5); r.Confianza = 0; Relacion.Con("remigio").Confianza = 0;
            robaronAnoche = false; vioAlgo = true; tNegro = 2.4f;
            Etapa = Aviso.Nada; Alarma = 0; delito = -99; perdon = Time.time + 8f;   // ya pagó: que no lo agarre dos veces por lo mismo
            if (ambiente != null) ambiente.hora = 7f;
            Partida.Cansancio = Mathf.Min(1, Partida.Cansancio + 0.35f);
            juez.Conducta?.OlvidarMandado();
            var h = Viviendas.De("remigio"); var cc = jug.GetComponent<CharacterController>();
            if (h != null) { var p = h.Value.puerta + h.Value.afuera * 2.5f; p.y = Terreno.Altura(p) + 0.1f; cc.enabled = false; jug.transform.position = p; cc.enabled = true; }
            juego.Decir(multa > 0 ? $"Pasaste la noche en el cepo. Pagaste ${multa} de multa." : "Pasaste la noche en el cepo.");
        }

        // ---------- a la mañana ----------
        void Amanecer()
        {
            if (plataRobada > 0 || botin.Count > 0) { robaronAnoche = true; if (vioAlgo) { var r = Relacion.Con("isidro"); r.Enojo = Mathf.Min(10, r.Enojo + 4); r.Confianza = 0; } }
            rompieronAnoche = Rota; plataRobada = 0; botin.Clear(); tranca = false; Etapa = Aviso.Nada;
            if (farol != null) Destroy(farol.transform.parent.gameObject);
            Noche();
        }

        /// Lo primero que dice Don Ramón si anoche le entraron (una sola vez). null: nada nuevo.
        public string[] Novedad()
        {
            if (!robaronAnoche && !rompieronAnoche) return null;
            bool robo = robaronAnoche; robaronAnoche = rompieronAnoche = false;
            if (Relacion.Con("isidro").Molesto) return new[] { "Me entraron anoche, y a usted lo vieron. No tengo papeles que lo prueben, pero tengo ojos.", "Compre lo que vino a comprar y siga su camino." };
            return robo ? new[] { "Disculpe la cara. Anoche me entraron y se llevaron lo que quisieron.", "El que fue conoce la casa. Ya va a pisar el palito." } : new[] { "Anoche me rompieron la puerta y no se llevaron nada. ¿Usted oyó algo?" };
        }

        // ---------- pantalla ----------
        [NonSerialized] GUIStyle sTexto;
        void OnGUI()
        {
            if (frente == null || Event.current.type != EventType.Repaint) return;
            if (tNegro > 0) { GUI.color = new Color(0, 0, 0, Mathf.Clamp01(tNegro / 1.2f)); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white; }
            if (!cerrada) return;
            GUI.matrix = Ui.Matriz;
            if (sTexto == null) { sTexto = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter }; sTexto.normal.textColor = new Color(0.97f, 0.93f, 0.84f); }
            float cx = Ui.Ancho / 2;
            if (tranca)
            {
                float w = 320, h = 14, x = cx - w / 2, y = Ui.Alto * 0.72f;
                Barra(new Rect(x - 14, y - 40, w + 28, 84), new Color(0.08f, 0.06f, 0.05f, 0.78f));
                GUI.Label(new Rect(x, y - 34, w, 26), $"Levantando la tranca  ·  {muescas} de 3", sTexto);
                Barra(new Rect(x, y, w, h), new Color(1, 1, 1, 0.14f));
                Barra(new Rect(x + (muesca - ANCHO_MUESCA) * w, y, ANCHO_MUESCA * 2 * w, h), new Color(0.80f, 0.62f, 0.30f, 0.9f));
                Barra(new Rect(x + MarcaTranca * w - 2, y - 5, 4, h + 10), new Color(0.97f, 0.93f, 0.84f));
                GUI.Label(new Rect(x, y + 16, w, 26), "E cuando la marca pase por la muesca", sTexto);
            }
            else if (Alarma > 0.02f && Cerca(60f))
            {
                float w = 200, x = cx - w / 2, y = 22;
                GUI.Label(new Rect(x - 60, y, w + 120, 22), Etapa == Aviso.Nada ? "Te están oyendo" : Etapa == Aviso.Avisado ? "Fueron a buscar al juez de paz" : "El juez de paz te está buscando", sTexto);
                Barra(new Rect(x, y + 24, w, 5), new Color(0, 0, 0, 0.5f)); Barra(new Rect(x, y + 24, w * Alarma, 5), new Color(0.85f, 0.32f, 0.18f));
            }
        }
        static void Barra(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
    }

    /// Marca de la colisión de una puerta que se abre y se cierra: el mapa de caminos no la cuenta como pared (los vecinos tienen llave).
    public class PuertaDeNoche : MonoBehaviour { }
}
