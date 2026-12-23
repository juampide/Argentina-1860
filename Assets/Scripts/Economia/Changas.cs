using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Changas a jornal en el pago: un patrón (por ahora Anselmo) da el trabajo, el Gallego va al lugar marcado
    /// con una estaca y hace cada tarea con F (ver <see cref="Oficios"/>), y vuelve a cobrar el jornal.
    /// - Siega: en el trigal maduro de la estancia, de a franjas desde la orilla que mira a las casas. Lo segado
    ///   queda segado, con su gavilla (ver <see cref="Sembrado.Segar"/>).
    /// - Zanjeo: una zanja con su bordo de tierra, en línea recta cerca de la estancia, que se alarga jornal a jornal.
    /// Los trabajos (paga, tareas, textos) están en las fichas de <c>Resources/Changas</c>. Lo hecho (el jornal en
    /// curso, la zanja cavada) dura toda la partida y pasa de un mundo al otro.
    /// </summary>
    public class Changas : MonoBehaviour
    {
        public const string CARPETA = "Changas";
        /// Metros de cada tramo de zanja y de cada pedazo de siega (a lo largo y hacia adentro).
        public const float TRAMO_ZANJA = 2.5f, SIEGA_LARGO = 4f, SIEGA_ANCHO = 3f;
        /// Pedazos de siega por franja (después se sigue con la franja de más adentro) y tramos de la zanja entera.
        public const int SIEGA_POR_FRANJA = 20, ZANJA_TRAMOS = 48;
        const float ALCANCE = 2.4f;

        public static Changas Instancia { get; private set; }
        public static bool PanelAbierto => Instancia != null && Instancia.panel != Panel.Nada;

        // ---------- lo que dura toda la partida ----------
        static string activa;   // id de la changa en curso
        static int hechas;      // tareas hechas del jornal en curso
        static int zanjaTramos; // tramos de zanja ya cavados (en todos los jornales)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AlArrancar() { Reiniciar(); fichas = null; }

        /// Partida nueva: sin trabajo en curso, sin zanja cavada y con el trigo sin segar (lo llama Partida.Reiniciar).
        public static void Reiniciar()
        {
            activa = null; hechas = 0; zanjaTramos = 0;
            Sembrado.OlvidarSegados();
        }

        static List<FichaChanga> fichas;
        public static IReadOnlyList<FichaChanga> Fichas => fichas ??= Resources.LoadAll<FichaChanga>(CARPETA).Where(f => f != null && !string.IsNullOrEmpty(f.id)).ToList();
        public static FichaChanga Buscar(string id) => Fichas.FirstOrDefault(f => f.id == id);

        /// La changa en curso (null si no hay).
        public static FichaChanga Activa => activa != null ? Buscar(activa) : null;
        public static int Hechas => hechas;
        public static bool Terminada => Activa != null && hechas >= Activa.tareas;
        public static int ZanjaTramos => zanjaTramos;

        // ---------- lugares de trabajo ----------
        Transform jugador;
        JuegoPago juego;
        Sembrado trigal;
        int ladoTrigal;          // 0 +z, 1 -z, 2 +x, 3 -x (en coordenadas locales del sembrado)
        bool hayZanja;
        Vector3 zanjaOrigen, zanjaDir;
        Transform obras, estaca, estacaFin, hilo;

        public Sembrado Trigal => trigal;
        public bool HayZanja => hayZanja;

        /// Pone las changas en el pago (una sola vez por escena).
        public static Changas Poner(Transform jugador)
        {
            if (Instancia == null) Instancia = new GameObject("Changas").AddComponent<Changas>();
            Instancia.jugador = jugador;
            return Instancia;
        }

        void Start()
        {
            juego = FindAnyObjectByType<JuegoPago>();
            var patron = Patron(Fichas.FirstOrDefault(f => f.patron != null)?.patron?.id);
            var cerca = patron != null ? patron.transform.position : MapaPago.AUnity(MapaPago.K(0.75f, 0.75f));
            BuscarTrigal(cerca);
            BuscarZanja(cerca);
            obras = new GameObject("obras").transform;
            obras.SetParent(transform, false);
            for (int k = 0; k < zanjaTramos; k++) ArmarTramo(k);
            estaca = Estaca("estaca");
            estacaFin = Estaca("estaca del fin");
            hilo = Hilo();
            Marcar();
        }

        void OnDestroy() { if (Instancia == this) Instancia = null; }

        NPC Patron(string id) => id == null ? null : FindObjectsByType<NPC>().FirstOrDefault(n => n.Ficha != null && n.Ficha.id == id);

        /// El trigal maduro de la estancia (el de Don Vicente, si hay; si no, el trigo maduro más cercano) y su orilla que mira al patrón.
        void BuscarTrigal(Vector3 cerca)
        {
            var maduros = FindObjectsByType<Sembrado>().Where(s => s.Segable).ToList();
            var loteo = LoteoPago.Instancia;
            Sembrado DeLaEstancia(Sembrado s)
            {
                var p = s.transform.position;
                var l = loteo != null ? loteo.LoteEn(p.x, -p.z) : null;
                return l != null && l.duenio == "celestino" ? s : null;
            }
            trigal = maduros.Select(DeLaEstancia).FirstOrDefault(s => s != null)
                ?? maduros.OrderBy(s => (s.transform.position - cerca).sqrMagnitude).FirstOrDefault();
            if (trigal == null) return;
            var lc = trigal.transform.InverseTransformPoint(cerca);
            // la orilla más cercana al patrón
            float a = trigal.ancho / 2, l2 = trigal.largo / 2;
            var fuera = new[] { lc.z - l2, -l2 - lc.z, lc.x - a, -a - lc.x };
            ladoTrigal = 0;
            for (int i = 1; i < 4; i++) if (fuera[i] > fuera[ladoTrigal]) ladoTrigal = i;
        }

        /// Una línea recta libre cerca de la estancia para la zanja: sin agua, caminos, casas, sembrados ni corrales.
        void BuscarZanja(Vector3 cerca)
        {
            hayZanja = false;
            float largo = ZANJA_TRAMOS * TRAMO_ZANJA;
            for (float dist = 50; dist <= 260 && !hayZanja; dist += 15)
                for (int ang = 0; ang < 360 && !hayZanja; ang += 20)
                {
                    float r = ang * Mathf.Deg2Rad;
                    var o = cerca + new Vector3(Mathf.Cos(r), 0, Mathf.Sin(r)) * dist;
                    foreach (var dir in new[] { Vector3.right, Vector3.forward, Vector3.left, Vector3.back })
                        if (LineaLibre(o, dir, largo)) { zanjaOrigen = o; zanjaDir = dir; hayZanja = true; break; }
                }
            if (hayZanja) zanjaOrigen.y = Terreno.Altura(zanjaOrigen);
        }

        static bool LineaLibre(Vector3 o, Vector3 dir, float largo)
        {
            var lado = new Vector3(dir.z, 0, -dir.x);
            for (float t = 0; t <= largo; t += 2)
                foreach (float s in new[] { -1.5f, 0, 1.5f })
                {
                    var q = o + dir * t + lado * s;
                    float x = q.x, z = -q.z;
                    if (MapaPago.Bloqueado(x, z) || MapaPago.EnCamino(x, z) || MapaPago.DistCamino(x, z) < 6) return false;
                    if (MapaPago.DistLaguna(x, z) < 10 || MapaPago.DistArroyo(x, z) < 10) return false;
                    if (Sembrado.Ocupa(x, z) || !MapaPago.LibreDeSitios(x, z, 3)) return false;
                    var uso = MapaPago.Uso(x, z);
                    if (uso != UsoLote.Potrero && uso != UsoLote.CampoAbierto && uso != UsoLote.SinOcupar) return false;
                    q.y = Terreno.Altura(q);
                    foreach (var c in Physics.OverlapSphere(q + Vector3.up * 1.2f, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                        if (!(c is TerrainCollider) && c.GetComponentInParent<ControlJugador>() == null) return false;
                }
            return true;
        }

        // ---------- tareas ----------
        /// Dónde se hace la próxima tarea de la changa en curso.
        public bool ProximaTarea(out Vector3 pos)
        {
            pos = default;
            var f = Activa;
            if (f == null || hechas >= f.tareas) return false;
            switch (f.tipo)
            {
                case TipoChanga.Siega:
                    if (trigal == null) return false;
                    pos = trigal.transform.TransformPoint(RectoSiega(trigal.Segados.Count).center.x, 0, RectoSiega(trigal.Segados.Count).center.y);
                    break;
                case TipoChanga.Zanjeo:
                    if (!hayZanja || zanjaTramos >= ZANJA_TRAMOS) return false;
                    pos = CentroTramo(zanjaTramos);
                    break;
            }
            pos.y = Terreno.Altura(pos);
            return true;
        }

        /// El pedazo de trigo número g (contando todos los jornales), en coordenadas locales del sembrado:
        /// de a franjas paralelas a la orilla, de afuera hacia adentro.
        public Rect RectoSiega(int g)
        {
            int franja = g / SIEGA_POR_FRANJA, i = g % SIEGA_POR_FRANJA;
            float u0 = -SIEGA_POR_FRANJA * SIEGA_LARGO / 2 + i * SIEGA_LARGO, u1 = u0 + SIEGA_LARGO;
            float d0 = 0.6f + franja * SIEGA_ANCHO, d1 = d0 + SIEGA_ANCHO;
            float a = trigal.ancho / 2, l = trigal.largo / 2;
            switch (ladoTrigal)
            {
                case 0: return Rect.MinMaxRect(u0, l - d1, u1, l - d0);
                case 1: return Rect.MinMaxRect(u0, -l + d0, u1, -l + d1);
                case 2: return Rect.MinMaxRect(a - d1, u0, a - d0, u1);
                default: return Rect.MinMaxRect(-a + d0, u0, -a + d1, u1);
            }
        }

        Vector3 CentroTramo(int k)
        {
            var p = zanjaOrigen + zanjaDir * ((k + 0.5f) * TRAMO_ZANJA);
            p.y = Terreno.Altura(p);
            return p;
        }

        /// Si el jugador está donde va la próxima tarea, el texto para el cartel de la F.
        public bool TareaCerca(Vector3 p, out string texto)
        {
            texto = null;
            if (!ProximaTarea(out var t)) return false;
            if (Vector2.Distance(new Vector2(t.x, t.z), new Vector2(p.x, p.z)) > ALCANCE) return false;
            var f = Activa;
            texto = $"F  ·  {f.accion}  ({hechas + 1} de {f.tareas})";
            return true;
        }

        public float DuracionTarea => Activa != null ? Activa.Duracion(Partida.Nivel(Activa.habilidad)) : 1;
        public TipoChanga TipoActivo => Activa != null ? Activa.tipo : TipoChanga.Siega;
        public string Haciendo => Activa == null ? "Trabajando" : Activa.tipo == TipoChanga.Siega ? "Segando" : "Cavando la zanja";

        /// Terminó una tarea (la llama Oficios al llenarse la barra): se ve en el mundo y suma.
        public void TareaHecha()
        {
            var f = Activa;
            if (f == null || hechas >= f.tareas) return;
            if (f.tipo == TipoChanga.Siega && trigal != null) trigal.Segar(RectoSiega(trigal.Segados.Count));
            if (f.tipo == TipoChanga.Zanjeo && hayZanja) ArmarTramo(zanjaTramos++);
            hechas++;
            Partida.Ganar(f.habilidad, f.xpPorTarea);
            Marcar();
            if (hechas >= f.tareas) Decir($"Terminaste el jornal. Andá a cobrarle a {NombrePatron(f)}.");
            else Decir(f.tipo == TipoChanga.Siega ? $"Gavilla atada ({hechas} de {f.tareas})." : $"Tramo de zanja cavado ({hechas} de {f.tareas}).");
        }

        // ---------- empezar, dejar y cobrar ----------
        /// Si ese trabajo se puede tomar ahora; si no, por qué.
        public bool SePuede(FichaChanga f, out string porQue)
        {
            porQue = null;
            if (Activa != null) porQue = "ya estás en otro trabajo";
            else if (Partida.Agotado(Clave(f))) porQue = "por hoy ya está, volvé mañana";
            else if (f.tipo == TipoChanga.Siega && trigal == null) porQue = "no hay trigo maduro";
            else if (f.tipo == TipoChanga.Zanjeo && (!hayZanja || zanjaTramos >= ZANJA_TRAMOS)) porQue = "la zanja ya está terminada";
            return porQue == null;
        }

        static string Clave(FichaChanga f) => "changa " + f.id;

        public bool Empezar(FichaChanga f)
        {
            if (f == null || !SePuede(f, out _)) return false;
            // lo que el Gallego ya sabe hacer de antes (la siega, de su tierra)
            if (Partida.Xp(f.habilidad) <= 0 && f.nivelInicial > 1) Partida.Ganar(f.habilidad, (f.nivelInicial - 1) * Partida.XP_NIVEL, avisar: false);
            activa = f.id;
            hechas = 0;
            Marcar();
            return true;
        }

        /// Cobra el jornal (entero si terminó, la parte de lo hecho si no) y deja el trabajo. Devuelve lo cobrado.
        public int Cobrar()
        {
            var f = Activa;
            if (f == null) return 0;
            int nivel = Partida.Nivel(f.habilidad);
            int paga = hechas >= f.tareas ? f.Paga(nivel) : f.PagaParcial(hechas, nivel);
            Partida.Monedas += paga;
            if (hechas > 0) Partida.Gastar(Clave(f), 1, f.horasParaVolver);
            activa = null;
            hechas = 0;
            Marcar();
            return paga;
        }

        // ---------- diálogo con el patrón ----------
        /// Con un trabajo en curso, lo que dice el patrón (cobrar, o seguir o dejar). Null si no es el caso.
        public (string[] l, Action fin)? Dialogo(NPC n)
        {
            var f = Activa;
            if (f == null || n == null || n.Ficha == null || f.patron == null || n.Ficha.id != f.patron.id) return null;
            if (hechas >= f.tareas)
            {
                int paga = f.Paga(Partida.Nivel(f.habilidad));
                var l = (f.alCobrar != null && f.alCobrar.Length > 0 ? f.alCobrar : new[] { "Bien hecho. Acá tenés lo tuyo." }).Concat(new[] { $"(Te paga ${paga} por el jornal.)" }).ToArray();
                return (l, () => { Cobrar(); juego?.Mision("Jornal cobrado", $"Cobraste la {f.nombre.ToLowerInvariant()}. {NombrePatron(f)} vuelve a tener trabajo mañana."); });
            }
            string falta = f.tipo == TipoChanga.Siega ? $"Todavía te faltan {f.tareas - hechas} gavillas, Gallego. El trigo no espera." : $"Te faltan {f.tareas - hechas} tramos de zanja. Con la pala no se conversa, se cava.";
            return (new[] { falta }, () => Abrir(Panel.Seguir, n, null));
        }

        // ---------- panel de trabajos ----------
        enum Panel { Nada, Elegir, Seguir }
        Panel panel;
        NPC panelPatron;
        Action panelArreo;

        /// Las changas que da ese personaje (para saber si mostrar el panel).
        public IEnumerable<FichaChanga> DelPatron(string id) => Fichas.Where(f => f.patron != null && f.patron.id == id);

        /// Abre el panel para elegir trabajo. <paramref name="arreo"/> es el arreo de vacas (lo maneja JuegoPago).
        public void Ofrecer(NPC patron, Action arreo) => Abrir(Panel.Elegir, patron, arreo);

        void Abrir(Panel p, NPC patron, Action arreo)
        {
            panel = p; panelPatron = patron; panelArreo = arreo;
            var cj = jugador != null ? jugador.GetComponent<ControlJugador>() : null;
            if (cj != null) cj.Bloqueado = true;
        }

        void CerrarPanel()
        {
            panel = Panel.Nada;
            var cj = jugador != null ? jugador.GetComponent<ControlJugador>() : null;
            if (cj != null) cj.Bloqueado = false;
        }

        /// Elige un trabajo del panel, como si se apretara su botón (null = el arreo). Público para los tests.
        public bool Elegir(FichaChanga f)
        {
            if (panel != Panel.Elegir) return false;
            var patron = panelPatron;
            var arreo = panelArreo;
            if (f == null) { CerrarPanel(); arreo?.Invoke(); return true; }
            if (!Empezar(f)) return false;
            CerrarPanel();
            Mision();
            var l = f.alOfrecer != null && f.alOfrecer.Length > 0 ? f.alOfrecer : new[] { $"Hay {f.nombre.ToLowerInvariant()}. Andá a la estaca." };
            if (juego != null && patron != null) juego.Decirle(patron, l, null);
            return true;
        }

        /// Deja el trabajo en curso y cobra lo hecho (botón del panel). Público para los tests.
        public int Dejar()
        {
            CerrarPanel();
            var f = Activa;
            int paga = Cobrar();
            if (f != null) { juego?.Mision("Trabajo dejado", $"Cobraste ${paga} por lo que hiciste de la {f.nombre.ToLowerInvariant()}."); Decir($"Dejaste el trabajo y cobraste ${paga}."); }
            return paga;
        }

        void Update()
        {
            if (panel == Panel.Nada) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) CerrarPanel();
        }

        // ---------- en el mundo ----------
        void Marcar()
        {
            if (estaca == null) return;
            bool hay = ProximaTarea(out var p);
            estaca.gameObject.SetActive(hay);
            if (hay) estaca.position = p + (Activa.tipo == TipoChanga.Siega ? Vector3.zero : -zanjaDir * TRAMO_ZANJA / 2);
            bool zanja = hay && Activa.tipo == TipoChanga.Zanjeo;
            estacaFin.gameObject.SetActive(zanja);
            hilo.gameObject.SetActive(zanja);
            if (zanja)
            {
                int fin = Mathf.Min(ZANJA_TRAMOS, zanjaTramos + Activa.tareas - hechas);
                var a = zanjaOrigen + zanjaDir * (zanjaTramos * TRAMO_ZANJA);
                var b = zanjaOrigen + zanjaDir * (fin * TRAMO_ZANJA);
                a.y = Terreno.Altura(a); b.y = Terreno.Altura(b);
                estacaFin.position = b;
                var d = b - a;
                hilo.position = (a + b) / 2 + Vector3.up * 0.35f;
                hilo.rotation = Quaternion.LookRotation(d.normalized);
                hilo.localScale = new Vector3(1, 1, d.magnitude);
            }
            Mision();
        }

        void Mision()
        {
            var f = Activa;
            if (f == null || juego == null) return;
            string texto = hechas >= f.tareas ? $"Terminaste. Volvé con {NombrePatron(f)} a cobrar el jornal."
                : $"{f.instruccion} Llevás {hechas} de {f.tareas}.";
            juego.Mision("Changa · " + f.nombre, texto);
        }

        /// Hacia dónde apunta el minimapa mientras hay tareas por hacer.
        public bool Destino(out Vector3 pos) => ProximaTarea(out pos);

        static string NombrePatron(FichaChanga f) => f.patron != null ? f.patron.nombre.Split(' ')[0] : "el patrón";

        void Decir(string t)
        {
            if (Oficios.Instancia != null) Oficios.Instancia.Decir(t);
            else juego?.Decir(t);
        }

        Transform Estaca(string nombre)
        {
            var n = new Nodo(nombre);
            n.Pieza(Geo.Cilindro(0.025f, 0.035f, 1.7f, 5), "madera", new Vector3(0, 0.85f, 0));
            n.Pieza(Geo.Caja(0.02f, 0.28f, 0.38f), "#a8321e", new Vector3(0, 1.5f, 0.19f));
            var t = n.Instanciar(transform, null);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.gameObject.SetActive(false);
            return t;
        }

        Transform Hilo()
        {
            var n = new Nodo("hilo");
            n.Pieza(Geo.Caja(0.012f, 0.012f, 1), "#e6dfcf", Vector3.zero);
            var t = n.Instanciar(transform, null);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.gameObject.SetActive(false);
            return t;
        }

        /// Un tramo de zanja: el hueco oscuro y, a un costado, el bordo con la tierra sacada.
        void ArmarTramo(int k)
        {
            if (!hayZanja) return;
            var n = new Nodo("tramo de zanja " + k);
            float L = TRAMO_ZANJA + 0.05f;
            n.Pieza(Geo.Caja(1.0f, 0.06f, L), "#2e2116", new Vector3(0, 0.0f, 0));
            n.Pieza(Geo.Caja(0.7f, 0.06f, L), "#1f160e", new Vector3(0, 0.02f, 0));
            // el bordo: terrones apilados, no una tabla
            for (int i = 0; i < 3; i++)
            {
                float z = (i - 1) * L / 3, h = MapaPago.Hs(k * 3.1 + i) * 0.08f;
                n.Pieza(Geo.Ico(0.55f, 1), i % 2 == 0 ? "#6b5236" : "#755a3a", new Vector3(1.05f, 0.02f, z), default, new Vector3(0.95f, 0.45f + h, 1.6f));
                n.Pieza(Geo.Ico(0.3f, 1), "#7f6544", new Vector3(1.0f + h, 0.22f + h, z + 0.2f), default, new Vector3(1, 0.6f, 1.3f));
            }
            var t = n.Instanciar(obras, null);
            t.position = CentroTramo(k) + Vector3.up * 0.01f;
            t.rotation = Quaternion.LookRotation(zanjaDir);
        }

        /// La herramienta que tiene en la mano mientras trabaja: hoz para la siega, pala para la zanja.
        public static Nodo Herramienta(TipoChanga tipo)
        {
            var n = new Nodo(tipo == TipoChanga.Siega ? "hoz" : "pala");
            if (tipo == TipoChanga.Siega)
            {
                n.Pieza(Geo.Cilindro(0.016f, 0.02f, 0.3f, 5), "madera", new Vector3(0, 0.15f, 0));
                // la hoja curva: cuatro pedazos que se van doblando
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 0.45f;
                    var c = new Vector3(0, 0.3f, 0) + new Vector3(0, Mathf.Sin(a) * 0.16f, (1 - Mathf.Cos(a)) * 0.16f + 0.02f) + new Vector3(0, 0.03f, 0);
                    n.PiezaM(Geo.Caja(0.008f, 0.03f, 0.1f), "hierro", Matrix4x4.TRS(c, Quaternion.Euler(-a * Mathf.Rad2Deg + 90, 0, 0), Vector3.one));
                }
            }
            else
            {
                n.Pieza(Geo.Cilindro(0.018f, 0.022f, 1.0f, 5), "madera", new Vector3(0, 0.5f, 0));
                n.Pieza(Geo.Caja(0.22f, 0.28f, 0.025f), "hierro", new Vector3(0, -0.12f, 0));
            }
            return n;
        }

        // ---------- pantalla ----------
        [System.NonSerialized] GUIStyle sCaja, sTitulo, sTexto, sAyuda, sBoton;
        Texture2D papel;

        void Estilos()
        {
            if (sCaja != null && papel != null) return;
            papel = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            papel.SetPixel(0, 0, new Color(0.945f, 0.902f, 0.804f, 0.94f));
            papel.Apply();
            var tinta = new Color(0.165f, 0.133f, 0.106f);
            sCaja = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 10, 12) };
            sCaja.normal.background = papel;
            sTitulo = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true };
            sTitulo.normal.textColor = new Color(0.48f, 0.11f, 0.08f);
            sTexto = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            sTexto.normal.textColor = tinta;
            sAyuda = new GUIStyle(sTexto) { fontSize = 12 };
            sBoton = new GUIStyle(GUI.skin.button) { fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 6, 6) };
        }

        void OnGUI()
        {
            if (panel == Panel.Nada) return;
            Estilos();
            float w = Mathf.Min(560, Screen.width - 32), h = 300;
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h));
            GUILayout.BeginVertical(sCaja, GUILayout.ExpandHeight(true));
            string quien = panelPatron != null ? panelPatron.Nombre : "El patrón";
            if (panel == Panel.Elegir)
            {
                GUILayout.Label($"Trabajo con {quien}", sTitulo);
                GUILayout.Label("Elegí qué vas a hacer. Se cobra al terminar, hablando con él.", sAyuda);
                GUILayout.Space(6);
                if (panelArreo != null && GUILayout.Button("Arreo de vacas  ·  de $8 a $15, según lo rápido", sBoton)) Elegir(null);
                foreach (var f in DelPatron(panelPatron != null && panelPatron.Ficha != null ? panelPatron.Ficha.id : null))
                {
                    int nivel = Mathf.Max(Partida.Nivel(f.habilidad), Partida.Xp(f.habilidad) <= 0 ? f.nivelInicial : 1);
                    bool ok = SePuede(f, out var porQue);
                    GUI.enabled = ok;
                    string txt = $"{f.nombre}  ·  jornal ${f.Paga(nivel)}  ·  {f.tareas} tareas  ·  {Partida.NombreHabilidad(f.habilidad)} nv {nivel}" + (ok ? "" : $"  ({porQue})");
                    if (GUILayout.Button(txt, sBoton)) Elegir(f);
                    GUI.enabled = true;
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Nada por ahora  (Esc)", sBoton)) CerrarPanel();
            }
            else
            {
                var f = Activa;
                GUILayout.Label(f != null ? f.nombre : "Trabajo", sTitulo);
                if (f != null)
                {
                    GUILayout.Label($"Llevás {hechas} de {f.tareas}. Si lo dejás ahora, cobrás ${f.PagaParcial(hechas, Partida.Nivel(f.habilidad))} de los ${f.Paga(Partida.Nivel(f.habilidad))} del jornal.", sTexto);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Seguir trabajando  (Esc)", sBoton)) CerrarPanel();
                    if (GUILayout.Button("Dejar el trabajo y cobrar lo hecho", sBoton)) Dejar();
                }
                else if (GUILayout.Button("Cerrar", sBoton)) CerrarPanel();
            }
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
    }
}
