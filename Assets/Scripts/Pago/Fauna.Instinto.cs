using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Argentina1860
{
    /// <summary>
    /// El cuerpo y el instinto de los animales (lo usan Fauna.Conducta.cs y Fauna.cs):
    /// - Andar: arrancan, doblan y frenan con peso, miran unos metros adelante y rodean lo que se les cruza.
    /// - Cada animal es distinto (reflejo, nervio, paciencia): no reaccionan todos a la vez y el susto recorre la manada como una ola.
    /// - En la manada cada uno pasta por su lado, se separa de los demás y unos pocos vigilan con la cabeza alta.
    /// - Se acostumbran al que anda despacio o agachado; correr, galopar o lastimar a uno les hace perder la confianza.
    /// - Los perros ladran, huelen al que llega y después lo acompañan; los caballos levantan la cabeza y se apartan.
    /// </summary>
    public partial class Fauna
    {
        /// Lo que comparten todos los que caminan.
        class Movil
        {
            public float x, z, yaw, v;
            public float desvio, probT, lado = 1;
            public int movio = -1;
            public bool nada, domestico;   // puede entrar al agua; no pisa los sembrados
            public float reflejo = 0.3f, nervio = 1f;
            public Vector2 P => new Vector2(x, z);
        }

        static readonly float[] GIROS = { 0f, 0.45f, 0.9f, 1.4f, 2.0f, 2.7f };

        bool Pisable(Movil m, float x, float z, float radio)
        {
            if (!EnMapa(x, z)) return false;
            if (!m.nada && MapaPago.EnAgua(x, z)) return false;
            if (m.domestico && (Sembrado.Ocupa(x, z) || MapaPago.Uso(x, z) == UsoLote.Chacra)) return false;
            return LibreDeObras(x, z, radio);
        }

        /// Un paso hacia el rumbo pedido. brusco: arranque instantáneo (una embestida).
        void Andar(Movil m, float rumbo, float vel, float max, float radio, float dt, bool brusco = false)
        {
            if (dt <= 0f) return;
            m.movio = frame;
            m.probT -= dt;
            if (m.probT <= 0f)
            {
                // tantea adelante; si está tapado, busca el hueco más chico, primero por el lado que ya venía usando
                float largo = radio + Mathf.Max(0.8f, vel * 0.4f);
                bool hay = false;
                foreach (var g in GIROS)
                {
                    for (int k = 0; k < (g == 0f ? 1 : 2) && !hay; k++)
                    {
                        float s = k == 0 ? m.lado : -m.lado, a = rumbo + g * s;
                        float sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                        if (!Pisable(m, m.x + sx * largo * 0.5f, m.z + cz * largo * 0.5f, radio) || !Pisable(m, m.x + sx * largo, m.z + cz * largo, radio)) continue;
                        hay = true; m.desvio = g * s; if (g > 0f) m.lado = s;
                    }
                    if (hay) break;
                }
                if (!hay) { m.desvio = Mathf.PI * 0.9f * m.lado; m.lado = -m.lado; }
                m.probT = m.desvio == 0f ? 0.14f + 0.05f * m.reflejo : 0.4f;
            }
            float dif = Ang(rumbo + m.desvio - m.yaw);
            float giro = brusco ? 9f : Mathf.Lerp(2.4f, 4.4f, vel / Mathf.Max(0.1f, max));
            m.yaw += Mathf.Clamp(dif, -giro * dt, giro * dt);
            float quiere = vel * Mathf.Clamp(1.2f - Mathf.Abs(dif) / 1.9f, 0.12f, 1f), acel = Mathf.Max(1.4f, max * 1.1f);
            m.v = brusco ? vel : Mathf.MoveTowards(m.v, quiere, (quiere > m.v ? acel : acel * 1.7f) * dt);
            Deslizar(m, radio, dt);
        }

        void Deslizar(Movil m, float radio, float dt)
        {
            if (m.v <= 0.01f) return;
            float nx = m.x + Mathf.Sin(m.yaw) * m.v * dt, nz = m.z + Mathf.Cos(m.yaw) * m.v * dt;
            if (Pisable(m, nx, nz, radio * 0.85f) || !Pisable(m, m.x, m.z, radio * 0.6f)) { m.x = nx; m.z = nz; }   // si ya estaba metido adentro de algo, que pueda salir
            else { m.v *= 0.4f; m.probT = 0f; }
        }

        /// Si en este cuadro nadie lo hizo caminar, frena con unos pasos en vez de clavarse.
        void Frenar(Movil m, float max, float radio, float dt)
        {
            if (m.movio == frame || m.v <= 0f) return;
            m.v = Mathf.MoveTowards(m.v, 0f, Mathf.Max(2f, max * 1.6f) * dt);
            Deslizar(m, radio, dt);
        }

        void GirarA(Movil m, float ang, float rapidez, float dt) => m.yaw += Mathf.Clamp(Ang(ang - m.yaw), -rapidez * dt, rapidez * dt);
        static float Rumbo(Vector2 de, Vector2 a) => Mathf.Atan2(a.x - de.x, a.y - de.y);
        static float Radio(string esp) => Mathf.Max(0.3f, RCOL.TryGetValue(esp, out var rc) ? rc * 0.8f : 0.25f);

        /// El carácter de cada uno sale de su lugar en el mundo: es el mismo en todas las partidas.
        void DarCaracter(Movil m, string esp, int i)
        {
            m.reflejo = 0.12f + 0.75f * Hs(i * 7.13 + 1.7);
            m.nervio = Mix(0.78f, 1.25f, Hs(i * 3.91 + 0.3));
            m.lado = Hs(i * 5.7) < 0.5f ? -1 : 1;
            m.nada = RASGOS.TryGetValue(esp, out var r) && r.agua;
            m.domestico = Domestico(esp);
        }

        /// Qué está haciendo cada animal a menos de r metros (para pruebas): "especie estado x z velocidad".
        public List<string> Censo(Vector3 donde, float r)
        {
            var l = new List<string>(); var c = new Vector2(donde.x, -donde.z);
            foreach (var a in animales) if (!a.escondido && Vector2.Distance(a.P, c) < r) l.Add($"{a.esp} {(a.furia > 0 ? "furia" : a.muerto ? "muerto" : a.vuelo > 0 ? "vuela" : a.estado)} {a.x:0.0} {-a.z:0.0} {a.v:0.00}");
            foreach (var p in perros) if (Vector2.Distance(p.P, c) < r) l.Add($"perro {p.estado} {p.x:0.0} {-p.z:0.0} {p.v:0.00}");
            foreach (var h in caballos) if (Vector2.Distance(h.P, c) < r) l.Add($"caballo {(h.susto > 0 ? "susto" : h.tipo == "atado" ? "atado" : h.estado)} {h.x:0.0} {-h.z:0.0} {h.v:0.00}");
            return l;
        }

        // ---------- lo que oyen ----------
        int visto;
        /// Un golpe, un flechazo o una muerte cerca: susta a todos los que alcanza y les hace perder la confianza.
        void Escuchar()
        {
            if (visto == Sucesos.Ultimo) return;
            foreach (var s in Sucesos.Lista)
            {
                if (s.id <= visto) continue;
                var p = new Vector2(s.pos.x, -s.pos.z); var autor = new Vector2(s.autor.x, -s.autor.z);
                float alc = s.tipo == TipoSuceso.Amago ? 11f : 45f;
                if (s.tipo == TipoSuceso.Ruido)   // una puerta rota: los perros ladran; el resto apenas se sobresalta
                {
                    foreach (var pe in perros) if (Vector2.Distance(pe.P, p) < alc) pe.enojo = Mathf.Max(pe.enojo, 6f);
                    continue;
                }
                foreach (var a in animales)
                {
                    if (a.muerto || a.furia > 0) continue;
                    float d = Vector2.Distance(a.P, p); if (d > alc) continue;
                    a.confianza = s.tipo == TipoSuceso.Amago ? a.confianza * 0.5f : 0f;
                    a.susto = 1.8f + Random.value * 1.5f; a.sustoEspera = d / 40f + a.reflejo; a.huidaDe = autor;
                }
                foreach (var pe in perros)
                {
                    float d = Vector2.Distance(pe.P, p); if (d > alc) continue;
                    if (s.tipo == TipoSuceso.Amago && d < 5f) { pe.miedo = 5f; pe.amistad = 0f; }
                    else if (s.tipo != TipoSuceso.Animal || pe.majada != null) { pe.enojo = 14f; pe.amistad = 0f; pe.rencor = 180f; }
                }
                foreach (var h in caballos) if (h.tipo != "atado" && Vector2.Distance(h.P, p) < alc) { h.susto = 2.5f + Random.value * 1.5f; h.sustoDe = autor; }
            }
            visto = Sucesos.Ultimo;
        }

        void Espantar(Manada mn, Vector2 quien, Vector2 desde, float dura = 2.5f)
        {
            if (mn == null) return;
            if (mn.panico <= 0f) { mn.panicoEdad = 0f; mn.panicoEn = quien; }
            mn.panico = Mathf.Max(mn.panico, dura); mn.panicoDe = desde;
        }

        // ---------- pastar en manada ----------
        /// Empuje para no encimarse con los vecinos (suma de vectores, más fuerte cuanto más cerca).
        Vector2 Separar(Animal a)
        {
            var s = Vector2.zero; if (a.manada == null) return s;
            float lugar = Radio(a.esp) * 2f + 1.1f;
            foreach (var b in a.manada.m)
            {
                if (b == a || b.muerto || b.escondido) continue;
                float dx = a.x - b.x, dz = a.z - b.z; if (Mathf.Abs(dx) > lugar || Mathf.Abs(dz) > lugar) continue;
                float d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= lugar) continue;
                if (d < 0.05f) { dx = Mathf.Sin(a.fase); dz = Mathf.Cos(a.fase); d = 1f; }
                s += new Vector2(dx, dz) / d * (1f - d / lugar);
            }
            return s;
        }

        /// Come un rato con la cabeza gacha, la levanta, mira alrededor y vuelve a comer. Cada uno a su ritmo.
        void Comer(Animal a, Rasgo r, float dt, float t)
        {
            a.estado = "pastar"; a.echado = Mathf.Max(0, a.echado - dt * 2);
            a.cabezaT -= dt;
            if (a.cabezaT <= 0f) { a.comiendo = !a.comiendo; a.cabezaT = a.comiendo ? 5f + Random.value * 9f : 1.2f + Random.value * 2.8f * a.nervio; }
            Pose(a, r, 0, a.comiendo ? 0.1f + 0.04f * Mathf.Sin(t * 1.7f + a.fase) : -0.04f, dt);
        }

        /// Un miembro de la manada: pasta en su propio pedacito, cerca de la líder pero sin formar fila, y la sigue cuando se va.
        void SeguirManada(Animal a, Rasgo r, Manada mn, float dt, float t)
        {
            var lid = mn.lider; var pa = a.P; var pl = lid.P;
            float ancho = 2.5f + 1.5f * Mathf.Sqrt(mn.m.Count) * (Radio(a.esp) + 0.6f), d = Vector2.Distance(pa, pl);
            var sep = Separar(a);
            if (d > ancho * 1.35f) a.siguiendo = true; else if (d < ancho * 0.8f) a.siguiendo = false;
            if (a.siguiendo)
            {
                // va hacia un punto propio cerca de la líder, no hacia ella
                var obj = pl + Rotar(a.ofs.normalized * ancho * 0.6f, a.fase * 0.1f);
                float v = r.paso * (d > ancho * 3f ? 3f : d > ancho * 2f ? 2f : 1.35f) * Mix(0.92f, 1.08f, a.reflejo);
                a.echado = Mathf.Max(0, a.echado - dt * 2); a.estado = "caminar"; a.t = 0;
                var dir = (obj - pa).normalized + sep * 1.4f;
                Mover(a, r, Mathf.Atan2(dir.x, dir.y), Mathf.Min(v, r.carrera * 0.6f), dt); Pose(a, r, v, 0, dt);
                return;
            }
            if (lid.echado > 0.5f && a.reflejo * 12f < lid.quietoT) { Echarse(a, r, dt); return; }
            if (lid.estado == "beber" && d < ancho) { a.estado = "beber"; a.comiendo = true; Pose(a, r, 0, 0.16f, dt); return; }
            if (sep.sqrMagnitude > 0.16f)
            {
                a.echado = Mathf.Max(0, a.echado - dt * 2);
                Mover(a, r, Mathf.Atan2(sep.x, sep.y), r.paso * 0.7f, dt); Pose(a, r, r.paso, 0, dt); return;
            }
            // cada tanto da unos pasos hasta otra mata
            if (a.estado == "caminar" && a.t > 0f)
            {
                var o = new Vector2(a.tx, a.tz);
                if (Vector2.Distance(pa, o) < 0.6f) a.t = 0f;
                else { Mover(a, r, Rumbo(pa, o), r.paso * 0.8f, dt); Pose(a, r, r.paso, 0, dt); return; }
            }
            if (a.t <= 0f)
            {
                if (a.estado == "caminar") { a.estado = "pastar"; a.t = 5f + Random.value * 12f; a.comiendo = true; a.cabezaT = 3f + Random.value * 6f; }
                else
                {
                    float g = a.yaw + (Random.value - 0.5f) * 2.2f; var o = pa + new Vector2(Mathf.Sin(g), Mathf.Cos(g)) * (1.5f + Random.value * 3.5f);
                    if (Vector2.Distance(o, pl) > ancho) o = Vector2.Lerp(pa, pl, 0.35f);
                    a.tx = o.x; a.tz = o.y; a.estado = "caminar"; a.t = 9f;
                    return;
                }
            }
            Comer(a, r, dt, t);
        }

        // ---------- perros ----------
        void Perrear(Perro pe, Vector2 jug, float dt, float t)
        {
            var pp = pe.P;
            float dJ = Vector2.Distance(pp, jug);
            bool cerca = dJ < 150;
            Activo(pe.b.raiz, cerca);
            if (!cerca) return;
            pe.calma = Mathf.Max(0, pe.calma - dt); pe.miedo -= dt; pe.enojo -= dt; pe.rencor -= dt; pe.t -= dt;
            float dCasa = Vector2.Distance(pp, pe.casa), jCasa = Vector2.Distance(jug, pe.casa);

            // ¿zorro o puma rondando? los corre, pero no se aleja de más
            if (pe.persigue == null || pe.persigue.escondido || pe.persigue.muerto || Vector2.Distance(pp, pe.persigue.P) > 80 || dCasa > 110)
            {
                pe.persigue = null;
                if (dCasa < 60) foreach (var a in animales)
                    if ((a.esp == "zorro" || a.esp == "puma") && !a.escondido && !a.muerto && Vector2.Distance(pe.casa, a.P) < 70) { pe.persigue = a; break; }
            }
            Vector2 obj = pp, mirar = pp; float vel = 0; bool ladra = false, huele = false;
            if (pe.miedo > 0f) { pe.estado = "miedo"; obj = pp + (pp - jug).normalized * 8f; vel = dJ < 16f ? 6.5f : 0f; mirar = jug; }
            else if (pe.persigue != null) { obj = pe.persigue.P; mirar = obj; vel = Vector2.Distance(pp, obj) > 3f ? 8 : 0; ladra = true; pe.estado = "correr"; }
            else if (pe.enojo > 0f && dJ < 45f)
            {
                // le hicieron algo a uno de los suyos: lo rodea y le ladra sin arrimarse
                float g = Rumbo(jug, pp) + 0.5f * pe.lado; obj = jug + new Vector2(Mathf.Sin(g), Mathf.Cos(g)) * 4.5f;
                vel = Mathf.Abs(dJ - 4.5f) > 1.5f ? 6f : 1.6f; mirar = jug; ladra = true; pe.estado = "ladrar";
            }
            else if (pe.majada != null) { Ovejero(pe, out obj, out vel); mirar = pe.cuida; }
            else
            {
                bool intruso = jCasa < 32f && dJ < 45f;
                switch (pe.estado)
                {
                    case "ladrar":   // sale a ladrar; se queda más lejos cuanto más ligero viene el otro
                    {
                        float lejos = Presencia.Rapidez > 5.5f ? 6.5f : 3.8f; float g = Rumbo(jug, pp) + pe.lado * 0.25f;
                        obj = jug + new Vector2(Mathf.Sin(g), Mathf.Cos(g)) * lejos; vel = Mathf.Abs(dJ - lejos) > 1.2f ? 5.5f : 0; mirar = jug; ladra = true;
                        if (Presencia.Rapidez < 5.5f) pe.ladrarT -= dt;
                        if (pe.ladrarT <= 0f) { pe.estado = pe.nervio < 1.05f && pe.rencor <= 0f ? "oler" : "volver"; pe.t = 7f; pe.calma = 45f; }
                        if (jCasa > 42f) pe.estado = "volver";
                        break;
                    }
                    case "oler":   // se le pasó: se arrima despacio y lo huele por atrás
                    {
                        obj = jug - (Presencia.Rapidez > 0.4f ? new Vector2(Presencia.Vel.x, -Presencia.Vel.z).normalized : (jug - pp).normalized) * 1.3f;
                        mirar = jug; huele = dJ < 1.9f; vel = huele ? 0f : 1.7f;
                        if (huele) pe.amistad = Mathf.Min(1f, pe.amistad + dt * 0.3f);
                        if (Presencia.Rapidez > 5.5f && dJ < 5f) { pe.estado = "ladrar"; pe.ladrarT = 3f; }
                        if (pe.t <= 0f) { pe.estado = pe.amistad > 0.5f ? "acompanar" : "volver"; pe.t = 18f + Random.value * 20f; }
                        break;
                    }
                    case "acompanar":   // ya es amigo: lo sigue al costado mientras no se vaya lejos de la casa
                    {
                        var vj = new Vector2(Presencia.Vel.x, -Presencia.Vel.z);
                        obj = jug + (vj.magnitude > 0.5f ? new Vector2(vj.y, -vj.x).normalized * 1.8f * pe.lado - vj.normalized * 0.8f : (pp - jug).normalized * 2.2f);
                        float falta = Vector2.Distance(pp, obj); vel = falta < 0.9f ? 0f : Mathf.Clamp(falta * 1.4f, 1.3f, 7.5f); mirar = jug;
                        if (pe.t <= 0f || jCasa > 60f) { pe.estado = "volver"; pe.calma = 30f; }
                        break;
                    }
                    case "pasear":   // da una vuelta por el patio oliendo cosas
                        obj = pe.meta; vel = Vector2.Distance(pp, obj) > 0.8f ? 1.4f : 0f; huele = vel == 0f; mirar = obj;
                        if (pe.t <= 0f) { pe.estado = Random.value < 0.4f && dCasa < 14f ? "pasear" : "volver"; pe.meta = Cerquita(pe.casa, 11f); pe.t = 7f + Random.value * 8f; }
                        break;
                    case "volver":
                        obj = pe.casa + pe.lugar; vel = 1.9f; mirar = obj;
                        if (Vector2.Distance(pp, obj) < 1.2f || pe.t < -25f) { pe.estado = "echado"; pe.t = 10f + Random.value * 25f; }
                        break;
                    default:   // echado: cada tanto se levanta, y si algo se mueve lo mira
                        pe.estado = "echado"; mirar = dJ < 25f ? jug : pp;
                        if (pe.t <= 0f && !Ambiente.EsDeNoche) { pe.estado = "pasear"; pe.meta = Cerquita(pe.casa, 11f); pe.t = 12f; }
                        break;
                }
                if (intruso && (pe.estado == "echado" || pe.estado == "pasear" || pe.estado == "volver"))
                {
                    if (pe.amistad > 0.5f) { if (jCasa < 20f && pe.calma <= 0f) { pe.estado = "acompanar"; pe.t = 15f + Random.value * 15f; } }
                    else if (pe.calma <= 0f && (pe.oyo += dt) > pe.reflejo * 1.8f * Mathf.Lerp(0.6f, 2.5f, dJ / 40f)) { pe.estado = "ladrar"; pe.ladrarT = 5f + Random.value * 5f; pe.oyo = 0f; }
                }
                else pe.oyo = 0f;
            }
            // no se pegan entre ellos
            var sep = Vector2.zero;
            foreach (var o in perros) if (o != pe) { var q = pp - o.P; float l = q.magnitude; if (l < 1.5f && l > 0.01f) sep += q / l * (1.5f - l); }
            var dv = obj - pp;
            if (vel > 0f && dv.magnitude > 0.4f)
            {
                var dir = dv.normalized + sep;
                Andar(pe, Mathf.Atan2(dir.x, dir.y), Mathf.Min(vel, dv.magnitude * 3f), 8f, 0.3f, dt);
            }
            else if (sep.magnitude > 0.35f && pe.estado != "echado") Andar(pe, Mathf.Atan2(sep.x, sep.y), 1f, 8f, 0.3f, dt);
            else if ((mirar - pp).sqrMagnitude > 0.2f) GirarA(pe, Rumbo(pp, mirar), 4f, dt);
            Frenar(pe, 8f, 0.3f, dt);
            float mover = pe.v > 0.1f ? pe.v : 0f;
            // ladridos: tandas cortas con pausas, no un temblor continuo
            float tanda = Mathf.Repeat(t * 0.55f + pe.fase, 1f) < 0.55f ? 1f : 0f;
            float salto = ladra && mover < 1f ? Mathf.Max(0, Mathf.Sin(t * 9 + pe.fase)) * 0.12f * tanda : 0;
            bool echado = mover == 0f && (pe.estado == "echado" || pe.estado == "cuidar");
            pe.baja = Mathf.MoveTowards(pe.baja, echado ? 0.2f : 0f, dt * 0.35f);
            Ubicar(pe.b.raiz, pe.x, pe.z, pe.yaw, -salto * 0.9f, salto - pe.baja);
            float w = mover > 0 ? Mathf.Sin(pe.paso += dt * (mover * 2.4f + 3)) * (mover > 4 ? 0.9f : 0.5f) : 0;
            pe.b.Pasta = huele;
            pe.b.Bailar(w);
        }

        static Vector2 Cerquita(Vector2 c, float r) { float g = Random.value * 6.28f; return c + new Vector2(Mathf.Cos(g), Mathf.Sin(g)) * r * (0.3f + 0.7f * Random.value); }

        // ---------- caballos ----------
        /// Lo que un caballo suelto le hace al que se arrima: lo mira, y si viene fuerte o hay barullo, se aparta. true si está ocupado con eso.
        bool Recelar(Caballo h, Vector2 jug, float d, float dt, out bool anda, out float pasto)
        {
            anda = false; pasto = 0f;
            if (h.tipo == "atado") return false;
            if (h.susto > 0f)
            {
                h.susto -= dt; var de = h.P - h.sustoDe; h.ruta = h.fuera ? h.ruta : null;
                Andar(h, Mathf.Atan2(de.x, de.y) + 0.35f * h.lado, h.zona != null && !h.fuera ? 3.6f : 8f, 8f, 0.75f, dt);
                h.ang = h.yaw; anda = true; h.estado = "pastar"; h.t = 3f; return true;
            }
            float dE = d / (Presencia.Impone * h.nervio);
            if (dE < 3.2f && Presencia.Rapidez > 0.5f)
            {
                var de = h.P - jug; Andar(h, Mathf.Atan2(de.x, de.y) + 0.6f * h.lado, Presencia.Rapidez > 5.5f ? 4.5f : 1.5f, 8f, 0.75f, dt);
                h.ang = h.yaw; anda = true; h.t = Mathf.Max(h.t, 2f); return true;
            }
            if (dE < 9f && h.ruta == null && h.atento < 6f) { h.atento += dt; GirarA(h, Rumbo(h.P, jug), 1.3f, dt); h.ang = h.yaw; return true; }   // levanta la cabeza y lo mira
            if (dE > 14f) h.atento = 0f;
            return false;
        }
    }
}
