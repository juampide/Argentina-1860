using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Argentina1860
{
    /// <summary>
    /// La cabeza de un personaje. De más urgente a menos:
    /// 1. Pelea o heridos cerca: el asustadizo se aleja a paso ligero y se agacha; el corajudo se planta y encara. Después queda con recelo.
    /// 2. Le hablan: se da vuelta y conversa.
    /// 3. El jugador se le viene encima o le muestra un arma: se aparta.
    /// 4. El jugador se arrima: deja lo que hace, lo mira y saluda; si no pasa nada, vuelve a lo suyo.
    /// 5. Su rutina (Rutinas.cs): el pozo, el fogón, el palenque, una vuelta, una charla con otro. De noche y con lluvia busca reparo.
    /// El que atiende un local (Rutina.puesto) no sale de atrás del mostrador hasta la hora de cerrar.
    /// Siempre sigue con la cabeza lo que le interesa. Nadie corre. Camina por el mapa de Caminos, así no atraviesa nada,
    /// y rodea o deja pasar a lo que se mueve (gente, animales, carretas).
    /// </summary>
    public class Conducta
    {
        public enum Est { Quieto, Yendo, Haciendo, Atiende, Aparta, Huye, Cubierto, Encara }
        public Est Estado { get; private set; } = Est.Quieto;
        public Quehacer Haciendo { get; private set; } = Quehacer.Estar;
        public Vector3 Casa { get; private set; }
        /// Cuánta desconfianza le tiene al jugador (0 nada, 1 no lo quiere cerca). Sube con la violencia y baja despacio.
        public float Recelo { get; private set; }
        public string Frase { get; private set; }
        /// Aparece y se va de a poco (0 a 1).
        public float FraseVisible => Frase == null ? 0f : Mathf.Clamp01(Mathf.Min((duraFrase - tFrase) / 0.25f, tFrase / 0.5f));
        float duraFrase;

        /// Cuántos vecinos pueden andar caminando a la vez: si ya hay dos en camino, los demás esperan su momento.
        const int CAMINANDO_A_LA_VEZ = 2;
        const float PASO = 1.35f, LIGERO = 1.7f, LEJOS = 95f;
        readonly NPC npc; readonly Transform tr; readonly Rutina rut;
        readonly System.Random azar;
        readonly NavMeshPath camino = new NavMeshPath();
        Vector3[] esquinas; int esq;
        Vector3 destino, mirarHacia, peligro, ultimoAvance;
        float vel, tEst, tDur, tFrase, tTraba, tCalmaSaludo, tCalmaAviso, tAtencion, fase, dy, tPensar;
        bool ubicado, llego, fueraDeCasa;
        /// Su andar: unos caminan más lento que otros.
        readonly float paso;
        float tAcomodo, tFaena; bool agachado;
        int visto, dijo, tema = -1; Conducta socio; bool anfitrion;
        Transform pozo, palenque, fogon, casaT, local; Viviendas.Hogar? hogar;
        Est anterior;

        // cabeza
        float giroCab, bajaCab, pesoCab; Vector3 mira; bool miraAlgo; bool activa;

        public Conducta(NPC n)
        {
            npc = n; tr = n.transform; rut = Rutina.De(n.Ficha != null ? n.Ficha.id : null);
            azar = new System.Random(n.name.GetHashCode() ^ 1867);
            Casa = tr.position; mirarHacia = tr.forward; tDur = 3f + Azar() * 35f; paso = 0.98f + 0.22f * Azar(); fase = Azar() * 10f;
            visto = Sucesos.Ultimo;
        }

        float Azar() => (float)azar.NextDouble();
        T Uno<T>(T[] l) => l[azar.Next(l.Length)];
        static Vector3 Plano(Vector3 v) { v.y = 0; return v; }
        float Dist(Vector3 p) => Plano(p - tr.position).magnitude;
        public bool Tranquilo => activa && !npc.Muerto && !npc.ControladoAfuera && (Estado == Est.Quieto || (Estado == Est.Haciendo && Haciendo != Quehacer.Charla)) && socio == null;

        /// Otro sistema lo movió (una misión, el viaje rápido): suelta lo que hacía.
        public void Soltar() { Cortar(); Estado = Est.Quieto; tEst = 0; tDur = 2f; vel = 0; activa = false; visto = Sucesos.Ultimo; }

        void Ubicarse()
        {
            ubicado = true;
            dy = Mathf.Max(0f, Casa.y - Terreno.Altura(Casa)); if (dy > 1f) dy = 0f;
            hogar = Viviendas.De(npc.Ficha != null ? npc.Ficha.id : null); amanece = 5.6f + Azar() * 0.9f;
            pozo = Cerca<Pozo>(); palenque = Cerca<Palenque>(); fogon = Cerca<Fogon>(); casaT = Cerca<Casa>();
            // el jugador llega de lejos a deshora: ya están durmiendo
            if (HoraDeDormir && hogar != null && mandado == null && Dist(Presencia.Pos) > 25f) { Acostarse(); return; }
            if (!rut.puesto) return;
            local = Cerca<Pulperia>(12f); if (local == null) return;
            mirarHacia = -local.forward;
            // el jugador llega de lejos: ya está donde le toca a esa hora
            bool adentro = EnPuesto(tr.position);
            if (Dist(Presencia.Pos) > 25f && adentro != Atiende)
            {
                var p = Atiende ? Casa : Cama();
                if (Caminos.Pisar(p, 2f, out p)) { p.y = Terreno.Altura(p) + dy; tr.position = p; if (!Atiende) Haciendo = Quehacer.Reparo; }
            }
        }

        // ---------- dormir ----------
        float amanece = 6f;
        const float ACOSTARSE = 21.5f;
        bool HoraDeDormir => Ambiente.Hora >= ACOSTARSE || Ambiente.Hora < amanece;
        void Acostarse()
        {
            Cortar(); mandado = null; vel = 0; Frase = null;
            if (hogar != null) { var p = hogar.Value.puerta; p.y = Terreno.Altura(p); tr.SetPositionAndRotation(p, Quaternion.LookRotation(hogar.Value.afuera)); }
            Haciendo = Quehacer.Reparo; Pasar(Est.Quieto, 3f); npc.Adentro = true;
        }
        /// Mientras duerme: true cuando le toca salir (es de día o lo mandaron a algún lado).
        public bool Despertar()
        {
            visto = Sucesos.Ultimo;
            if (HoraDeDormir && mandado == null) return false;
            npc.Adentro = false; mirarHacia = tr.forward; Haciendo = Quehacer.Reparo; Pasar(Est.Quieto, mandado != null ? 0f : 2f + Azar() * 12f); return true;
        }

        // ---------- mandado por otro sistema ----------
        class Mandado { public Vector3 a, mira; public System.Action fin; public float t, reintento, rapidez; public bool rumbo; public Vector3 meta; }
        Mandado mandado;
        public bool TieneMandado => mandado != null;
        /// Deja todo y va hasta ahí (los del truco a su casa, el juez a ver qué pasó). Al llegar avisa. Si no puede llegar caminando en un rato, aparece.
        public void Mandar(Vector3 a, Vector3 mira, System.Action fin, bool ligero = false)
        {
            Cortar(); Pasar(Est.Quieto, 5f); mandado = new Mandado { a = a, mira = mira, fin = fin, rapidez = ligero ? LIGERO : paso };
        }
        public void OlvidarMandado() { mandado = null; }
        void HacerMandado(float dt)
        {
            var m = mandado; m.t += dt; m.reintento -= dt;
            if (m.rumbo && Plano(destino - m.meta).sqrMagnitude > 0.04f) m.rumbo = false;   // algo lo desvió (se apartó, lo pararon a hablar): vuelve a tomar el camino
            if (m.rumbo && !llego && esquinas != null) { Avanzar(dt, m.rapidez); MirarAlgo(); }
            else if (!m.rumbo || (!llego && esquinas == null)) { Quedarse(dt); if (m.reintento <= 0f) { m.reintento = 1.2f; m.rumbo = Caminos.Pisar(m.a, 2.5f, out var p) && Rumbear(p); m.meta = destino; } }
            if (!(m.rumbo && llego) && m.t < 150f) return;
            TerminarMandado();
        }
        void TerminarMandado()
        {
            var m = mandado; mandado = null; esquinas = null; vel = 0; mirarHacia = Plano(m.mira - m.a);
            if (Plano(tr.position - m.a).magnitude > 3f) { var p = m.a; p.y = Terreno.Altura(p); tr.position = p; }
            Haciendo = Quehacer.Estar; Pasar(Est.Quieto, 20f); m.fin?.Invoke();
        }

        // ---------- el que atiende un local ----------
        /// ¿Está abierto? (los que no tienen local, siempre)
        public bool Atiende => !rut.puesto || rut.Abierto(Ambiente.Hora);
        const float MOSTRADOR = 4.6f;   // cuánto se corre para cada lado
        /// ¿Ese lugar está atrás del mostrador?
        public bool EnPuesto(Vector3 p)
        {
            if (local == null) return true;
            var a = local.InverseTransformPoint(p); var c = local.InverseTransformPoint(Casa);
            return Mathf.Abs(a.x) < 6f && Mathf.Abs(a.z - c.z) < 1.1f;
        }
        Vector3 Cama() => hogar != null ? hogar.Value.puerta : casaT != null ? casaT.position - casaT.forward * 4.2f : Casa;

        void ElegirEnElLocal()
        {
            Cortar();
            if (!Atiende && HoraDeDormir && hogar != null && Dist(Cama()) < 3f) { Acostarse(); return; }
            if (!Atiende)
            {
                if (Dist(Cama()) > 3f && Empezar(Quehacer.Reparo)) return;
                Pasar(Est.Quieto, 20f + Azar() * 20f); return;
            }
            var c = local.InverseTransformPoint(Casa); var j = local.InverseTransformPoint(Presencia.Pos); float yo = local.InverseTransformPoint(tr.position).x;
            var adelante = -local.forward;
            // hay alguien del otro lado: se le arrima por adentro y lo espera de frente
            bool cliente = Mathf.Abs(j.x) < 10.5f && j.z < c.z && j.z > -4.5f;
            float azar = Azar(), x; bool estante = !cliente && azar < 0.4f;
            if (cliente) x = Mathf.Clamp(j.x, -MOSTRADOR, MOSTRADOR);
            else if (azar > 0.75f) x = c.x;
            else x = (Azar() * 2f - 1f) * MOSTRADOR;
            if (cliente && Mathf.Abs(x - yo) < 1.2f && EnPuesto(tr.position)) { mirarHacia = adelante; Pasar(Est.Quieto, 5f + Azar() * 5f); return; }
            var p = Casa + local.right * (x - c.x) + adelante * (estante ? -0.3f : 0.5f);
            if (IrA(p, p + (estante ? -adelante : adelante) * 2f)) { Haciendo = estante ? Quehacer.Tarea : Quehacer.Estar; Pasar(Est.Yendo, 90f); return; }
            Haciendo = Quehacer.Estar; Pasar(Est.Quieto, cliente ? 4f : Pausa());
        }

        Transform Cerca<T>(float hasta = 0f) where T : Component
        {
            Transform r = null; float m = hasta > 0f ? hasta : rut.radio + 8f;
            foreach (var c in Object.FindObjectsByType<T>()) { float d = Plano(c.transform.position - Casa).magnitude; if (d < m) { m = d; r = c.transform; } }
            return r;
        }

        void Pasar(Est e, float dur) { Estado = e; tEst = 0; tDur = dur; }
        void Decir(string s) { Frase = s; tFrase = duraFrase = 2f + s.Length * 0.05f; npc.Modelo.Cara?.Hablar(s); }

        void Cortar()
        {
            if (socio != null) { var s = socio; socio = null; if (s.socio == this) { s.socio = null; if (s.Estado == Est.Haciendo) s.Pasar(Est.Quieto, 8f + Azar() * 20f); } }
            esquinas = null;
        }

        // ---------- un cuadro ----------
        /// Devuelve false si no hizo nada (está lejos): el personaje queda respirando en su lugar.
        public bool Actualizar(float dt, bool leHablan)
        {
            miraAlgo = false;
            tFrase -= dt; if (tFrase <= 0) Frase = null;
            float d = Dist(Presencia.Pos);
            if (d > LEJOS && mandado != null) TerminarMandado();   // nadie lo ve: ya llegó
            if (d > LEJOS && Estado != Est.Huye) { if (activa) Soltar(); visto = Sucesos.Ultimo; return false; }
            if (!activa) { activa = true; ultimoAvance = tr.position; }
            if (!Caminos.Listo(Casa)) { visto = Sucesos.Ultimo; return false; }
            if (!ubicado) Ubicarse();

            tEst += dt; tCalmaSaludo -= dt; tCalmaAviso -= dt;
            Recelo = Mathf.Max(0f, Recelo - dt / 240f);

            Enterarse();
            if (leHablan && Estado != Est.Huye && Estado != Est.Encara) { Conversar(dt); return true; }
            if (Estado != Est.Huye && Estado != Est.Encara && Estado != Est.Cubierto) Notar(d, dt);

            if (mandado != null && Estado != Est.Huye && Estado != Est.Encara && Estado != Est.Cubierto && Estado != Est.Aparta) { HacerMandado(dt); return true; }
            if (HoraDeDormir && hogar != null && Haciendo == Quehacer.Reparo && (Estado == Est.Quieto || Estado == Est.Haciendo) && tEst > 3f + paso * 3f && Dist(Cama()) < 3f) { Acostarse(); return true; }
            // hora de cerrar, o de abrir: deja lo que hace y va
            if (local != null && (Estado == Est.Quieto || Estado == Est.Haciendo) && tEst > 4f && EnPuesto(tr.position) != Atiende && !(Haciendo == Quehacer.Reparo && !Atiende)) ElegirEnElLocal();

            switch (Estado)
            {
                case Est.Quieto: Parado(dt); if (tEst > tDur) { if (Andando() >= CAMINANDO_A_LA_VEZ) tDur += 4f + Azar() * 8f; else Elegir(); } break;
                case Est.Yendo: Ir(dt); break;
                case Est.Haciendo: Hacer(dt); break;
                case Est.Atiende: Atender(dt, d); break;
                case Est.Aparta:
                    Avanzar(dt, LIGERO); Mirar(Presencia.Pos);
                    if (llego || tEst > 1.6f) { mirarHacia = Plano(Presencia.Pos - tr.position); Pasar(Est.Atiende, 2.5f); }
                    break;
                case Est.Huye:
                    Avanzar(dt, LIGERO);
                    if (llego || tEst > 12f) Pasar(Est.Cubierto, 14f + Azar() * 10f);
                    break;
                case Est.Cubierto: Cubrirse(dt, d); break;
                case Est.Encara: Encarar(dt, d); break;
            }
            return true;
        }

        // ---------- lo que pasa alrededor ----------
        void Enterarse()
        {
            if (visto == Sucesos.Ultimo) return;
            foreach (var s in Sucesos.Lista)
            {
                if (s.id <= visto) continue;
                float ds = Dist(s.pos);
                if (ds > Sucesos.Alcance(s.tipo)) continue;
                if (s.tipo == TipoSuceso.Ruido)
                {
                    if (Estado == Est.Quieto || Estado == Est.Haciendo || Estado == Est.Yendo) { Cortar(); mirarHacia = Plano(s.pos - tr.position); if (tCalmaAviso <= 0) { Decir(Uno(Rutina.RUIDO)); tCalmaAviso = 8f; } Pasar(Est.Quieto, 5f); }
                    continue;
                }
                if (s.tipo == TipoSuceso.Animal) { if (Estado == Est.Quieto || Estado == Est.Haciendo) { mirarHacia = Plano(s.pos - tr.position); if (Haciendo != Quehacer.Charla) Pasar(Est.Quieto, 2.5f); } continue; }
                peligro = s.autor;
                if (s.tipo == TipoSuceso.Amago)
                {
                    Recelo = Mathf.Min(1f, Recelo + 0.22f);
                    if (Recelo > 0.6f) Asustarse();
                    else if (Estado != Est.Huye && Estado != Est.Encara && Estado != Est.Cubierto) { if (tCalmaAviso <= 0) { Decir(Uno(Rutina.ARMA)); tCalmaAviso = 5f; } Apartarse(Presencia.Pos, 3f); }
                }
                else { Recelo = 1f; Asustarse(); }
            }
            visto = Sucesos.Ultimo;
        }

        void Asustarse()
        {
            if (rut.corajudo)
            {
                if (Estado == Est.Encara) { tEst = 0; return; }
                Cortar(); Decir(Uno(Rutina.ENCARA)); Pasar(Est.Encara, 14f); return;
            }
            if (Estado == Est.Huye) return;
            Cortar(); Decir(Uno(Rutina.MIEDO));
            if (local != null && Atiende && EnPuesto(tr.position)) { Pasar(Est.Cubierto, 12f + Azar() * 8f); return; }   // no abandona el local: se agacha atrás del mostrador
            // el mejor de varios lugares: lejos del peligro y sin pasarle por al lado
            var huida = Plano(tr.position - peligro); if (huida.sqrMagnitude < 0.01f) huida = -tr.forward; huida.Normalize();
            float mejor = float.MinValue; Vector3 mej = tr.position; bool hay = false;
            for (int i = 0; i < 9; i++)
            {
                var dir = Quaternion.Euler(0, (i - 4) * 28f + (Azar() - 0.5f) * 14f, 0) * huida;
                if (!Caminos.Pisar(tr.position + dir * (9f + Azar() * 6f), 3f, out var p) || !Caminos.Buscar(tr.position, p, camino, 14f)) continue;
                var c = camino.corners; float cerca = float.MaxValue; for (int k = 1; k < c.Length; k++) cerca = Mathf.Min(cerca, Plano(c[k] - peligro).magnitude);
                float nota = Plano(p - peligro).magnitude + cerca * 0.5f;
                if (nota > mejor) { mejor = nota; mej = p; hay = true; }
            }
            if (hay && Rumbear(mej)) Pasar(Est.Huye, 9f); else Pasar(Est.Cubierto, 16f);
        }

        void Notar(float d, float dt)
        {
            var hacia = Plano(Presencia.Pos - tr.position);
            // se le viene encima: a pie corriendo o a caballo
            if (d < 5.5f && Presencia.Rapidez > 5.5f && Estado != Est.Aparta && d > 0.1f)
            {
                var v = Plano(Presencia.Vel).normalized; float lado = Vector3.Cross(v, -hacia).y, frente = Vector3.Dot(v, -hacia);
                if (frente > 0 && Mathf.Abs(lado) < 1.4f)
                {
                    if (tCalmaAviso <= 0) { Decir(Uno(Rutina.PERMISO)); tCalmaAviso = 6f; }
                    Apartarse(tr.position - Quaternion.Euler(0, lado >= 0 ? 90 : -90, 0) * v, 2.2f); return;
                }
            }
            // lo empujan
            if (d < 0.75f && Presencia.Rapidez > 0.5f && Estado != Est.Aparta) { Apartarse(Presencia.Pos, 1.3f); return; }
            // con recelo no lo deja arrimarse
            if (Recelo > 0.3f && d < 4f && Estado != Est.Aparta && Presencia.Rapidez > 0.5f && Vector3.Dot(Presencia.Vel, hacia) < 0)
            {
                if (tCalmaAviso <= 0) { Decir(Uno(Presencia.Armado ? Rutina.ARMA : Rutina.RECELO)); tCalmaAviso = 9f; }
                Apartarse(Presencia.Pos, 3f); return;
            }
            if (Presencia.Amenaza && d < 9f && Estado != Est.Aparta && Mira(Presencia.Pos))
            {
                if (tCalmaAviso <= 0) { Decir(Uno(Rutina.ARMA)); tCalmaAviso = 8f; }
                if (d < 5f) { Apartarse(Presencia.Pos, 2.5f); return; }
            }
            if (d < 9f && Mira(Presencia.Pos)) Mirar(Presencia.Pos);
            // saluda y atiende al que se arrima sin apuro
            if (d < 4.2f && Presencia.Rapidez < 5.5f && tCalmaSaludo <= 0 && (Estado == Est.Quieto || Estado == Est.Yendo || Estado == Est.Haciendo))
            {
                tCalmaSaludo = 45f; anterior = Estado;
                bool armado = Presencia.Armado && Presencia.Amenaza;
                Decir(Uno(Recelo > 0.3f ? Rutina.RECELO : armado ? Rutina.ARMA : Ambiente.EsDeNoche ? Rutina.SALUDO_NOCHE : rut.saludos));
                if (Haciendo == Quehacer.Charla) Cortar();
                Pasar(Est.Atiende, 5f + Azar() * 3f);
            }
        }

        /// ¿Lo tiene en su campo de visión (o tan cerca que lo oye)?
        bool Mira(Vector3 p) { var v = Plano(p - tr.position); return v.magnitude < 3f || Vector3.Angle(tr.forward, v) < 105f; }

        void Apartarse(Vector3 de, float cuanto)
        {
            if (Haciendo == Quehacer.Charla) Cortar();
            var base_ = Plano(tr.position - de); if (base_.sqrMagnitude < 0.01f) base_ = tr.right; base_.Normalize();
            foreach (var g in new[] { 0f, 40f, -40f, 80f, -80f })
                if (Caminos.Pisar(tr.position + Quaternion.Euler(0, g, 0) * base_ * cuanto, 0.6f, out var p) && (local == null || !Atiende || EnPuesto(p)) && Rumbear(p)) { Pasar(Est.Aparta, 1.6f); return; }
            Pasar(Est.Atiende, 2f);   // contra la pared: se queda mirando
        }

        void Atender(float dt, float d)
        {
            Girar(Presencia.Pos - tr.position, dt, 200f); Mirar(Presencia.Pos); Quedarse(dt);
            if (tEst > tDur || d > 8f) { Pasar(Est.Quieto, 0.5f + Azar()); }
        }

        void Conversar(float dt)
        {
            if (Estado != Est.Atiende) { Cortar(); }
            Pasar(Est.Atiende, 3f); tCalmaSaludo = 45f; vel = 0;
            Girar(Presencia.Pos - tr.position, dt, 240f);
            bool cine = CamaraDialogo.Interlocutor == tr;
            npc.Modelo.Anim?.Conversar(Time.time, cine && CamaraDialogo.HablaElOtro);
            if (!cine) Mirar(Presencia.Pos);
        }

        void Cubrirse(float dt, float d)
        {
            Girar(peligro - tr.position, dt, 160f);
            var an = npc.Modelo.Anim;
            if (an != null && an.HayClip("AgachadoReposo")) an.Reproducir("AgachadoReposo"); else Quedarse(dt);
            vel = 0;
            if (d < 7f && tEst > 2f && (local == null || Presencia.Amenaza)) { peligro = Presencia.Pos; Asustarse(); if (Estado == Est.Cubierto) tEst = 0; return; }   // lo encontraron: se aleja otra vez
            if (tEst > tDur) Pasar(Est.Quieto, 0.5f);
        }

        void Encarar(float dt, float d)
        {
            peligro = Presencia.Pos; Mirar(peligro);
            if (d > 6f && d < 20f) { if (esquinas == null || Plano(destino - peligro).magnitude > 5.5f) IrCercaDe(peligro, 4.5f); Avanzar(dt, LIGERO); }
            else
            {
                esquinas = null; Girar(peligro - tr.position, dt, 260f); vel = 0;
                var an = npc.Modelo.Anim;
                if (an != null && an.HayClip("PunosReposo")) an.Reproducir("PunosReposo"); else Quedarse(dt);
                if (Presencia.Amenaza && tCalmaAviso <= 0) { Decir(Uno(Rutina.ENCARA)); tCalmaAviso = 5f; }
            }
            if (tEst > tDur || d > 26f) { Cortar(); Pasar(Est.Quieto, 1f); }
        }

        // ---------- la rutina ----------
        // El ritmo: cada cosa tiene su momento. Llega, se queda un instante, la hace sin apuro, la termina, descansa y recién después piensa en otra.
        float Pausa() => 14f + Azar() * 26f;
        float Duracion(Quehacer q)
        {
            switch (q)
            {
                case Quehacer.Estar: return 35f + Azar() * 60f;
                case Quehacer.Vuelta: return 18f + Azar() * 25f;
                case Quehacer.Pozo: return 26f + Azar() * 14f;
                case Quehacer.Charla: return 40f + Azar() * 45f;
                case Quehacer.Reparo: return 60f + Azar() * 60f;
                default: return 45f + Azar() * 60f;   // fogón, palenque, tarea
            }
        }

        int Andando()
        {
            int n = 0;
            foreach (var o in NPC.Todos) if (o != npc && o.Conducta != null && o.Conducta.activa && o.Conducta.Estado == Est.Yendo && Dist(o.transform.position) < 60f) n++;
            return n;
        }

        void Elegir()
        {
            if (Presencia.Amenaza && Dist(Presencia.Pos) < 9f) { Pasar(Est.Quieto, 2f); return; }
            if (local != null) { ElegirEnElLocal(); return; }
            fueraDeCasa = Dist(Casa) > rut.radio * 1.4f + 3f;
            bool reparo = !rut.puesto && (Ambiente.EsDeNoche || Ambiente.Lluvia > 0.35f);
            if (reparo && (hogar != null || casaT != null))
            {
                if (HoraDeDormir && hogar != null && Dist(Cama()) < 3f) { Acostarse(); return; }
                bool fuegoVivo = fogon != null && Ambiente.Lluvia < 0.2f && fogon.GetComponent<Fogon>().Fuego > 0.3f && Ambiente.Hora < 22.5f && Ambiente.Hora > 12;
                if (fuegoVivo && Azar() < 0.7f) { if (Empezar(Quehacer.Fogon)) return; }
                if (Haciendo == Quehacer.Reparo && Dist(Cama()) < 5f && Azar() < 0.8f) { Pasar(Est.Quieto, 20f + Azar() * 30f); return; }
                if (Empezar(Quehacer.Reparo)) return;
            }
            if (fueraDeCasa) { if (Empezar(Quehacer.Estar)) return; }
            for (int k = 0; k < 4; k++)
            {
                float suma = 0; foreach (var a in rut.dia) if (a.q != Haciendo || a.q == Quehacer.Estar) suma += a.peso;
                float x = Azar() * suma;
                foreach (var a in rut.dia)
                {
                    if (a.q == Haciendo && a.q != Quehacer.Estar) continue;
                    if ((x -= a.peso) > 0) continue;
                    if (Empezar(a.q)) return;
                    break;
                }
            }
            Haciendo = Quehacer.Estar; Pasar(Est.Quieto, Pausa());
        }

        bool Empezar(Quehacer q)
        {
            Cortar();
            switch (q)
            {
                case Quehacer.Estar: if (!IrA(Casa, Casa + Quaternion.Euler(0, Azar() * 360f, 0) * Vector3.forward * 4f)) return false; break;
                case Quehacer.Vuelta:
                {
                    float an = Azar() * 360f, r = rut.radio * (0.3f + 0.7f * Azar());
                    var p = Casa + Quaternion.Euler(0, an, 0) * Vector3.forward * r;
                    if (!IrA(p, p + (p - Casa))) return false;
                    break;
                }
                case Quehacer.Pozo: if (!IrA(pozo, 1.7f)) return false; break;
                case Quehacer.Fogon: if (!IrA(fogon, 2.5f)) return false; break;
                case Quehacer.Palenque: if (!IrA(palenque, 2.4f)) return false; break;
                case Quehacer.Reparo:
                {
                    if (hogar == null && casaT == null) return false;
                    var af = hogar != null ? hogar.Value.afuera : -casaT.forward;   // la puerta de las casas mira a -Z
                    var f = Cama() + Vector3.Cross(Vector3.up, af) * (Azar() * 2f - 1f);
                    if (!Caminos.Pisar(f, 2f, out f) || !Rumbear(f)) return false;
                    mirarHacia = af; break;
                }
                case Quehacer.Tarea:
                {
                    var p = Casa + Quaternion.Euler(0, Azar() * 360f, 0) * Vector3.forward * Mathf.Min(6f, rut.radio * 0.6f) * (0.4f + 0.6f * Azar());
                    if (!IrA(p, p + (p - Casa))) return false;
                    break;
                }
                case Quehacer.Charla:
                {
                    Conducta mejor = null; float m = rut.radio + 12f;
                    foreach (var o in NPC.Todos)
                    {
                        if (o == npc || o.Adentro || o.Conducta == null || o.Conducta.rut.puesto || !o.Conducta.Tranquilo) continue;
                        float do_ = Dist(o.transform.position) * (0.6f + Azar()); if (do_ < m) { m = do_; mejor = o.Conducta; }
                    }
                    if (mejor == null || !IrCercaDe(mejor.tr.position, 1.5f)) return false;
                    socio = mejor; break;
                }
            }
            Haciendo = q; Pasar(Est.Yendo, q == Quehacer.Reparo ? 100f : 60f); return true;
        }

        bool IrA(Transform t, float r)
        {
            if (t == null) return false;
            var d = Plano(tr.position - t.position).normalized; float g = (Azar() - 0.5f) * 150f;
            for (int i = 0; i < 4; i++) if (IrA(t.position + Quaternion.Euler(0, g + i * 90f, 0) * d * r, t.position)) return true;
            return false;
        }

        bool IrA(Vector3 p, Vector3 mirar)
        {
            if (Plano(p - Casa).magnitude > rut.radio + 9f) return false;
            if (Ocupado(p)) return false;
            if (!Caminos.Pisar(p, 1.6f, out p) || ControlJugador.AguaEn(p.x, -p.z)) return false;
            if (Dist(p) < 0.4f) { esquinas = new[] { p, p }; esq = 1; destino = p; llego = false; mirarHacia = Plano(mirar - p); return true; }
            if (!Rumbear(p)) return false;
            mirarHacia = Plano(mirar - p); return true;
        }

        bool IrCercaDe(Vector3 p, float r)
        {
            var d = Plano(tr.position - p).normalized;
            for (int i = 0; i < 5; i++)
                if (Caminos.Pisar(p + Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * i * 35f, 0) * d * r, 0.5f, out var q) && Rumbear(q)) { mirarHacia = Plano(p - q); return true; }
            return false;
        }

        bool Rumbear(Vector3 p)
        {
            var de = tr.position; if (!Caminos.Pisar(de, 2.5f, out de) || !Caminos.Buscar(de, p, camino)) return false;
            esquinas = camino.corners; esq = 1; destino = p; llego = false; tTraba = 0; ultimoAvance = tr.position; return true;
        }

        void Ir(float dt)
        {
            if (Haciendo == Quehacer.Charla && (socio == null || !(socio.Tranquilo || socio.socio == this) || Plano(socio.tr.position - destino).magnitude > 4f)) { socio = null; esquinas = null; Pasar(Est.Quieto, 0.5f); return; }
            Avanzar(dt, paso);
            MirarAlgo();
            if (Haciendo == Quehacer.Charla && socio.socio == null && Dist(socio.tr.position) < 4f) { socio.socio = this; socio.anfitrion = true; anfitrion = false; socio.Haciendo = Quehacer.Charla; socio.Pasar(Est.Haciendo, 200f); socio.esquinas = null; }
            if (!llego) { if (esquinas == null || tEst > tDur) Pasar(Est.Quieto, 1f); return; }
            agachado = false; tFaena = 2.5f + Azar() * 3f;   // al llegar se queda un momento antes de empezar
            Pasar(Est.Haciendo, Duracion(Haciendo));
        }

        void Hacer(float dt)
        {
            var an = npc.Modelo.Anim;
            if (Haciendo == Quehacer.Charla)
            {
                if (socio == null) { Pasar(Est.Quieto, 1f); return; }
                Girar(socio.tr.position - tr.position, dt, 200f); vel = 0; Mirar(socio.tr.position);
                // se turnan: un rato habla uno y un rato el otro
                bool turno = Mathf.FloorToInt(Time.time / 5.2f) % 2 == 0;
                bool cerca = Dist(socio.tr.position) < 3f;
                an?.Conversar(Time.time + fase, cerca && turno == anfitrion);
                // de a uno: el que llega abre la charla, el otro le contesta
                int ronda = Mathf.FloorToInt(Time.time / 5.2f);
                if (cerca && turno == anfitrion && ronda != dijo)
                {
                    dijo = ronda;
                    if (!anfitrion && Azar() < 0.65f) { tema = azar.Next(Rutina.CHARLAS.Length); Decir(Rutina.CHARLAS[tema].a); socio.tema = tema; }
                    else if (anfitrion && tema >= 0) { Decir(Rutina.CHARLAS[tema].b); tema = -1; }
                }
                if (!anfitrion && tEst > tDur) { Cortar(); Pasar(Est.Quieto, Pausa()); }
                return;
            }
            Girar(mirarHacia, dt, 110f);
            // pozo, fogón y tareas: trabaja agachado un buen rato, se endereza, descansa y sigue
            bool deAgacharse = Haciendo == Quehacer.Pozo || Haciendo == Quehacer.Tarea || Haciendo == Quehacer.Fogon;
            tFaena -= dt;
            if (deAgacharse && tFaena <= 0f) { agachado = !agachado; tFaena = agachado ? 12f + Azar() * 14f : 7f + Azar() * 10f; }
            if (tEst > tDur - 5f) agachado = false;   // termina, se para y se queda un poco antes de irse
            vel = 0;
            if (agachado && an != null && an.HayClip("AgachadoReposo")) an.Reproducir("AgachadoReposo");
            else { Quedarse(dt); MirarAlgo(); }
            if (tEst > tDur) Pasar(Est.Quieto, Haciendo == Quehacer.Estar ? 1f : Pausa());
        }

        void Parado(float dt)
        {
            // cada tanto se acomoda un poco para otro lado, sin irse
            tAcomodo -= dt;
            if (tAcomodo <= 0f) { if (tAcomodo > -1f) mirarHacia = Quaternion.Euler(0, (Azar() - 0.5f) * 70f, 0) * (local != null && Atiende ? -local.forward : tr.forward); tAcomodo = 9f + Azar() * 14f; }
            Girar(mirarHacia, dt, 70f); Quedarse(dt); MirarAlgo();
        }
        void Quedarse(float dt) { vel = Mathf.MoveTowards(vel, 0, dt * 5f); fase += dt * 1.2f; npc.Modelo.Anim?.Animar(fase, Mathf.Min(1f, vel / PASO)); }

        /// Mientras no hace nada importante, mira al vecino que pasa cerca o recorre el campo con la vista.
        void MirarAlgo()
        {
            if (miraAlgo) return;
            tPensar -= Time.deltaTime;
            if (tPensar <= 0)
            {
                tPensar = 2f + Azar() * 3.5f; tAtencion = -1;
                foreach (var o in NPC.Todos)
                    if (o != npc && !o.Muerto && !o.Adentro && Dist(o.transform.position) < 7f && Mira(o.transform.position) && Azar() < 0.6f) { interes = o.transform; tAtencion = 1; break; }
                if (tAtencion < 0) { interes = null; vago = Quaternion.Euler(0, (Azar() - 0.5f) * 110f, 0) * Vector3.forward; }
            }
            if (interes != null) Mirar(interes.position);
            else { miraAlgo = true; mira = tr.position + tr.TransformDirection(vago) * 8f + Vector3.up * 1.5f; }
        }
        Transform interes; Vector3 vago = Vector3.forward;

        // ---------- cuerpo ----------
        void Girar(Vector3 hacia, float dt, float grados)
        {
            hacia.y = 0; if (hacia.sqrMagnitude < 0.01f) return;
            tr.rotation = Quaternion.RotateTowards(tr.rotation, Quaternion.LookRotation(hacia), grados * dt);
        }

        /// Un paso por el camino: arranca y frena de a poco, dobla antes de acelerar, rodea a los demás y nunca se sale de donde se puede pisar.
        void Avanzar(float dt, float rapidez)
        {
            if (esquinas == null) { llego = true; Quedarse(dt); return; }
            var p = tr.position;
            while (esq < esquinas.Length - 1)
            {
                // dobla antes de llegar justo a la esquina solo si desde acá ya se ve despejado el tramo que sigue
                float fe = Plano(esquinas[esq] - p).magnitude;
                if (fe < 0.08f || (fe < 0.4f && Caminos.Pisar(p, 1f, out var pie) && !NavMesh.Raycast(pie, esquinas[esq + 1], out _, NavMesh.AllAreas))) esq++; else break;
            }
            var d = Plano(esquinas[esq] - p); float falta = d.magnitude;
            bool ultima = esq >= esquinas.Length - 1;
            if (ultima && (falta < 0.18f + vel * 0.06f || (falta < 1.4f && Ocupado(destino)))) { llego = true; esquinas = null; Quedarse(dt); return; }
            var dir = d / Mathf.Max(0.001f, falta);
            // rodear a la gente que está en el paso
            // y todo lo que se mueve y no figura en el mapa de caminos: animales, carretas, los del fogón, el jugador
            var recto = dir; bool cede = false;
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.9f + recto * 0.6f, 1.1f, cerca, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = cerca[i];
                if (c is TerrainCollider || c.transform.IsChildOf(tr) || !(c is CapsuleCollider || c is CharacterController || c.attachedRigidbody != null || c.GetComponentInParent<Fauna>() != null)) continue;
                var b = c.bounds; float r = Mathf.Max(b.extents.x, b.extents.z);
                dir += Esquive(b.center, recto, r + 0.95f);
                var v = Plano(b.center - p); if (v.magnitude < r + 0.42f && Vector3.Dot(v.normalized, recto) > 0.35f) cede = true;
            }
            dir.y = 0; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : recto;
            float ang = Vector3.Angle(tr.forward, dir);
            Girar(dir, dt, 260f);
            float quiere = rapidez * Mathf.Clamp01(1.25f - ang / 100f);
            if (ultima) quiere = Mathf.Min(quiere, 0.35f + falta * 2.2f);
            // lo tiene encima: espera a que pase; si ninguno de los dos afloja, a los 2 segundos pasa igual
            tCede = cede ? tCede + dt : 0f;
            if (cede && tCede % 4f < 2f + paso && Vector3.Dot(dir, recto) > 0.6f) quiere = 0f;
            vel = Mathf.MoveTowards(vel, quiere, dt * 3.2f);
            var q = p + dir * vel * dt;
            // el borde de una pared o un mueble no lo frena: se desliza a lo largo
            if (NavMesh.SamplePosition(p, out var h, 1f, NavMesh.AllAreas) && Plano(h.position - p).magnitude < 0.05f && NavMesh.Raycast(h.position, new Vector3(q.x, h.position.y, q.z), out var choque, NavMesh.AllAreas))
            {
                var nor = Plano(choque.normal).normalized; var mov = Plano(q - p); mov -= nor * Mathf.Min(0f, Vector3.Dot(mov, nor)); mov += nor * 0.004f;
                q = p + mov;
                if (NavMesh.Raycast(h.position, new Vector3(q.x, h.position.y, q.z), out choque, NavMesh.AllAreas)) q = new Vector3(choque.position.x, p.y, choque.position.z) + Plano(choque.normal).normalized * 0.01f;
            }
            q.y = Terreno.Altura(q) + dy;
            tr.position = q;
            fase += dt * 8.5f;
            npc.Modelo.Anim?.Animar(fase, Mathf.Min(1f, vel / PASO));
            // si no adelanta, busca otro camino; si tampoco, deja
            tTraba += dt;
            if (tTraba > 1.6f)
            {
                if (Plano(tr.position - ultimoAvance).magnitude < 0.3f) { if (++trabas > 1 || !Rumbear(destino)) { trabas = 0; esquinas = null; } }
                else trabas = 0;
                tTraba = 0; ultimoAvance = tr.position;
            }
        }
        float tCede; int trabas; static readonly Collider[] cerca = new Collider[16];
/// ¿Hay alguien (persona, animal, uno del fogón) parado en ese lugar?
        bool Ocupado(Vector3 p)
        {
            foreach (var o in NPC.Todos) if (o != npc && Plano(o.transform.position - p).magnitude < 0.9f) return true;
            int n = Physics.OverlapSphereNonAlloc(new Vector3(p.x, tr.position.y + 0.9f, p.z), 0.5f, cerca, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if ((cerca[i] is CapsuleCollider || cerca[i] is CharacterController) && !cerca[i].transform.IsChildOf(tr)) return true;
            return false;
        }

        Vector3 Esquive(Vector3 o, Vector3 dir, float r)
        {
            var v = Plano(o - tr.position); float d = v.magnitude;
            if (d > r || d < 0.01f || Vector3.Dot(v, dir) <= 0) return Vector3.zero;
            var lado = Vector3.Cross(Vector3.up, dir); float s = Vector3.Dot(v, lado) > 0 ? -1 : 1;
            return lado * s * (1f - d / r) * 2.2f;
        }

        void Mirar(Vector3 p) { miraAlgo = true; mira = new Vector3(p.x, p.y + 1.55f, p.z); }

        /// Gira la cabeza sobre la pose que dejó la animación (después de los clips). Con tope, sin pasarse de lo que da el cuello.
        public void Cabeza(float dt)
        {
            var cab = npc.Modelo.Anim?.cab; if (cab == null) return;
            float g = 0, b = 0;
            if (miraAlgo && activa)
            {
                var v = tr.InverseTransformDirection(mira - cab.position);
                g = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; b = -Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(g) > 115f) { g = 0; b = 0; }
                g = Mathf.Clamp(g, -62f, 62f); b = Mathf.Clamp(b, -18f, 22f);
            }
            pesoCab = Mathf.MoveTowards(pesoCab, miraAlgo && activa ? 1f : 0f, dt * 2.5f);
            float k = 1f - Mathf.Exp(-dt * 6f);
            giroCab = Mathf.Lerp(giroCab, g, k); bajaCab = Mathf.Lerp(bajaCab, b, k);
            if (Mathf.Abs(giroCab) + Mathf.Abs(bajaCab) < 0.2f) return;
            cab.rotation = Quaternion.AngleAxis(giroCab, Vector3.up) * Quaternion.AngleAxis(bajaCab * pesoCab, tr.right) * cab.rotation;
        }
    }
}
