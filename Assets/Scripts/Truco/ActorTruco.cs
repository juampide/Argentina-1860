using System;
using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// La actuación de quien está sentado a la mesa de truco. Un gesto es una lista de pasos: cada paso dice dónde van las manos, cuánto se
    /// inclina, a quién mira y qué cara pone; el cuerpo va de uno a otro con suavidad. Las medidas están en el sistema de quien se sienta
    /// (x a su derecha, y desde el piso, z hacia la mesa), en metros y grados.
    /// Para tocar la actuación: los gestos están abajo, uno por canto, y cambian según el carácter (Timbero.id).
    /// </summary>
    public class ActorTruco
    {
        public enum Mira { Cartas, Otro, Mesa, Lejos }
        public enum Forma { Suelta, Plana, Puno, Indice, Ofrece, Pinza, Barba }

        public const float MESA = 0.80f, BORDE = 0.37f;
        static readonly Dictionary<Forma, float[]> DEDOS = new Dictionary<Forma, float[]>
        {
            [Forma.Suelta] = new[] { 0.15f, 0.22f, 0.26f, 0.30f, 0.34f }, [Forma.Plana] = new[] { 0f, 0.03f, 0.03f, 0.04f, 0.06f }, [Forma.Puno] = new[] { 0.8f, 0.92f, 0.95f, 0.95f, 0.95f },
            [Forma.Indice] = new[] { 0.6f, 0.02f, 0.8f, 0.88f, 0.92f }, [Forma.Ofrece] = new[] { 0f, 0.10f, 0.15f, 0.20f, 0.26f }, [Forma.Pinza] = new[] { 0.3f, 0.34f, 0.38f, 0.50f, 0.58f }, [Forma.Barba] = new[] { 0.1f, 0.30f, 0.34f, 0.40f, 0.46f },
        };
        static readonly float[] CON_CARTAS = { 0f, 0.08f, 0.10f, 0.14f, 0.22f };

        public struct Mano { public Vector3 pos, dir, palma; public Forma forma; public Mano(float x, float y, float z, Vector3 dir, Vector3 palma, Forma f) { pos = new Vector3(x, y, z); this.dir = dir.normalized; this.palma = palma.normalized; forma = f; } }

        /// Lo que hace el cuerpo en un paso. Arranca siempre en reposo: cada gesto cambia solo lo suyo.
        public class Pose
        {
            public float incl = 9, giro, ladeo, hombros, rapido = 0.17f;
            public Mano der = Apoyada, izq = Abanico;
            public Mira mira = Mira.Cartas; public Vector3 cabeza;      // cabeza: agregado de (cabeceo, giro, ladeo)
            public string cara; public float fuerza = 1;
        }
        public static readonly Mano Apoyada = new Mano(0.19f, MESA + 0.045f, BORDE + 0.10f, new Vector3(-0.55f, -0.10f, 0.8f), Vector3.down, Forma.Suelta);
        public static readonly Mano Abanico = new Mano(-0.14f, 0.945f, BORDE - 0.01f, new Vector3(0.90f, 0.30f, 0.30f), new Vector3(0.25f, 0.20f, -0.95f), Forma.Plana);
        static readonly Mano IzqApoyada = new Mano(-0.13f, MESA + 0.045f, BORDE + 0.07f, new Vector3(0.75f, -0.08f, 0.6f), Vector3.down, Forma.Suelta);

        class Paso { public float dura; public Action<Pose> pone; public Action alFinal; }

        public readonly Transform yo; public readonly Timbero t;
        readonly Func<AnimPersonaje> anim; readonly Func<CaraBlender> cara;
        /// A quién tiene enfrente (punto en el mundo).
        public Func<Vector3> otro, centro;
        public readonly List<GameObject> cartas = new List<GameObject>();   // el abanico, de izquierda a derecha
        GameObject enMano;                                                  // la que ya sacó y todavía no soltó
        readonly List<Paso> pasos = new List<Paso>(); float tPaso; Pose pose = new Pose(); bool arranco;
        readonly System.Random rnd = new System.Random();
        float reloj, tReposo;
        public bool Actuando => pasos.Count > 0;

        // lo que se ve ahora (va hacia la pose) y sus velocidades
        float incl = 9, giro, ladeo, hombros, vI, vG, vL, vH; Vector3 mirada, vM, cab, vC;
        readonly Vector3[] pos = { Abanico.pos, Apoyada.pos }, dir = { Abanico.dir, Apoyada.dir }, palma = { Abanico.palma, Apoyada.palma }, vP = new Vector3[2], vD = new Vector3[2], vQ = new Vector3[2];

        public ActorTruco(Transform yo, Timbero t, Func<AnimPersonaje> anim, Func<CaraBlender> cara) { this.yo = yo; this.t = t; this.anim = anim; this.cara = cara; PosCabeza = yo.position + yo.forward * 0.12f + Vector3.up * 1.17f; reloj = (float)rnd.NextDouble() * 20; }

        string Id => t != null ? t.id : "gallego";
        float Amp => t != null ? t.gesto : 0.8f;

        // ---------- cartas ----------
        public void Vaciar() { foreach (var c in cartas) if (c != null) UnityEngine.Object.Destroy(c); cartas.Clear(); if (enMano != null) UnityEngine.Object.Destroy(enMano); enMano = null; }
        public void Cortar() { pasos.Clear(); arranco = false; pose = new Pose(); }

        // ---------- gestos ----------
        ActorTruco P(float dura, Action<Pose> pone, Action alFinal = null) { pasos.Add(new Paso { dura = dura, pone = pone, alFinal = alFinal }); return this; }
        void Nuevo() { Terminar(); pasos.Clear(); arranco = false; tPaso = 0; }
        /// Si lo interrumpen con una carta en el aire, la suelta igual: nunca se pierde una carta.
        void Terminar() { foreach (var p in pasos.ToArray()) p.alFinal?.Invoke(); }

        static Mano M(float x, float y, float z, float dx, float dy, float dz, float px, float py, float pz, Forma f) => new Mano(x, y, z, new Vector3(dx, dy, dz), new Vector3(px, py, pz), f);
        static Mano Plana(float x = 0.13f, float z = 0.16f, float alto = 0) => M(x, MESA + 0.04f + alto, BORDE + z, -0.35f, -0.05f, 0.93f, 0, -1, 0, Forma.Plana);
        static Mano PunoEn(float alto, float z = 0.13f) => M(0.15f, MESA + 0.055f + alto, BORDE + z, -0.3f, -0.12f, 0.95f, -0.75f, -0.65f, 0, Forma.Puno);
        static Mano Ofrece => M(0.31f, 0.97f, BORDE + 0.12f, 0.05f, 0.10f, 1, -0.25f, 0.95f, 0, Forma.Ofrece);
        static Mano Senala => M(0.17f, 1.01f, BORDE + 0.10f, -0.22f, 0.05f, 1, -0.5f, -0.85f, 0, Forma.Indice);
        static Mano Arriba => M(0.21f, 1.02f, BORDE + 0.02f, -0.15f, 0.97f, 0.15f, -0.25f, 0, 0.95f, Forma.Indice);
        Mano EnBarba(float baja = 0) { var c = yo.InverseTransformPoint(Cabeza()); return M(c.x + 0.075f, c.y - 0.20f - baja, c.z + 0.135f, -0.42f, 0.88f, -0.10f, -0.25f, 0.10f, -0.95f, Forma.Barba); }
        Mano EnFrente() { var c = yo.InverseTransformPoint(Cabeza()); return M(c.x + 0.15f, c.y + 0.03f, c.z + 0.15f, -0.72f, 0.62f, -0.15f, -0.3f, 0.05f, -0.95f, Forma.Barba); }
        /// Dónde quedó la cabeza en el último cuadro. No se lee del hueso: antes de posarlo cada cuadro, el esqueleto está parado.
        public Vector3 PosCabeza { get; private set; }
        Vector3 Cabeza() => PosCabeza;
        /// Está mirando jugar a otros: apoya las manos más cerca del borde para dejar libre la mesa.
        public bool Mirando;
        static Mano Cerrado(float x = -0.12f) => M(x, 0.955f, BORDE - 0.10f, 0.92f, 0.30f, 0.12f, 0.12f, 0.10f, -0.98f, Forma.Plana);   // las cartas contra el pecho

        /// Saca la carta i del abanico y la tira. suelta(carta) la recibe con la posición de la mano. fuerza: 0 desganada, 1 normal, 2 golpeada.
        public void Tirar(int i, Action<GameObject> antes, Action<GameObject> suelta, int fuerza)
        {
            Nuevo(); if (cartas.Count == 0) return; i = Mathf.Clamp(i, 0, cartas.Count - 1);
            float x = -0.06f + (i - (cartas.Count - 1) / 2f) * 0.03f; string gesto = fuerza == 2 ? Id == "cirilo" ? "Sonrisa" : "Dura" : fuerza == 0 ? "Cansada" : null;
            var agarra = M(x + 0.17f, 1.045f, BORDE - 0.01f, -0.88f, 0.05f, 0.25f, -0.30f, -0.35f, -0.88f, Forma.Pinza);
            P(fuerza == 0 ? 0.42f : 0.32f, q => { q.der = agarra; q.rapido = 0.09f; }, () => { if (enMano != null || cartas.Count == 0) return; int k = Mathf.Min(i, cartas.Count - 1); enMano = cartas[k]; cartas.RemoveAt(k); antes?.Invoke(enMano); });
            if (fuerza == 2) P(0.26f, q => { q.der = M(0.20f, 1.16f, BORDE + 0.02f, -0.1f, 0.75f, 0.6f, -0.3f, -0.55f, 0.7f, Forma.Pinza); q.incl = 5; q.mira = Mira.Otro; q.cara = gesto; q.rapido = 0.08f; });
            else P(0.14f, q => { q.der = M(0.17f, 1.02f, BORDE + 0.05f, -0.2f, 0.15f, 0.95f, -0.4f, -0.9f, 0, Forma.Pinza); q.mira = Mira.Mesa; q.cara = gesto; q.rapido = 0.08f; });
            P(fuerza == 2 ? 0.13f : 0.17f, q => { q.der = M(0.10f, MESA + (fuerza == 2 ? 0.05f : 0.09f), BORDE + (fuerza == 0 ? 0.17f : 0.25f), -0.15f, -0.18f, 0.97f, -0.1f, -1, 0, Forma.Pinza); q.incl = fuerza == 2 ? 19 : fuerza == 0 ? 10 : 14; q.mira = Mira.Mesa; q.cara = gesto; q.rapido = fuerza == 2 ? 0.045f : 0.07f; },
                () => { if (enMano == null) return; var c = enMano; enMano = null; suelta(c); });
            P(fuerza == 2 ? 0.75f : 0.32f, q => { q.der = Plana(0.11f, fuerza == 0 ? 0.15f : 0.22f); if (fuerza == 1) q.der.forma = Forma.Suelta; q.incl = fuerza == 2 ? 18 : 12; q.mira = fuerza == 0 ? Mira.Mesa : Mira.Otro; q.cara = gesto; q.rapido = 0.1f; });
        }

        /// Canta. nivel 1 a 3 (truco, retruco, vale cuatro; o envido, real, falta). golpe: suena cuando la mano pega en la mesa.
        public void CantaTruco(int nivel, bool miente, Action golpe)
        {
            Nuevo(); float a = Amp * (0.85f + nivel * 0.15f);
            switch (Id)
            {
                case "baldomero":   // se levanta sobre la mesa y pega
                    P(0.28f, q => { q.der = PunoEn(0.30f, 0.04f); q.incl = 2; q.mira = Mira.Otro; q.cara = "Asombro"; q.hombros = 8; q.rapido = 0.09f; });
                    P(0.12f, q => { q.der = PunoEn(0); q.incl = 20; q.mira = Mira.Otro; q.cara = "Enojado"; q.rapido = 0.035f; }, golpe);
                    P(1.5f, q => { q.der = PunoEn(0); q.incl = 24; q.mira = Mira.Otro; q.cabeza.x = -4; q.cara = "Enojado"; q.hombros = 5; });
                    break;
                case "cirilo":      // se arrima, sonríe de más y le ofrece la mano abierta
                    P(0.35f, q => { q.izq = Cerrado(); q.incl = 14; q.mira = Mira.Otro; q.cara = "Mueca"; });
                    P(0.75f, q => { q.izq = Cerrado(); q.der = Senala; q.incl = 21; q.mira = Mira.Otro; q.cara = "Sonrisa"; q.cabeza.z = 7; q.rapido = 0.1f; });
                    P(1.2f, q => { q.izq = Cerrado(); q.der = Ofrece; q.incl = 20; q.mira = Mira.Otro; q.cara = "Sonrisa"; q.cabeza.z = -9; q.hombros = 9; });
                    break;
                case "zenon":       // no se mueve: dos golpecitos con el dedo y la ceja
                    P(0.45f, q => { q.mira = Mira.Otro; q.incl = 8; q.cara = "Ceja"; q.rapido = 0.3f; });
                    for (int i = 0; i < 2; i++) { P(0.13f, q => { q.der = PunoEn(0.035f); q.der.forma = Forma.Indice; q.mira = Mira.Otro; q.cara = "Ceja"; q.rapido = 0.05f; }); P(0.13f, q => { q.der = PunoEn(0); q.der.forma = Forma.Indice; q.mira = Mira.Otro; q.cara = "Ceja"; q.rapido = 0.04f; }, i == 0 ? golpe : null); }
                    P(1.5f, q => { q.der = PunoEn(0); q.der.forma = Forma.Suelta; q.mira = Mira.Otro; q.cara = "Entrecierra"; q.rapido = 0.25f; });
                    break;
                default:            // Eusebio y el Gallego: apoya la palma, despacio, y le sostiene la mirada
                    P(0.3f, q => { q.der = Plana(0.14f, 0.13f, 0.10f * a); q.mira = Mira.Otro; q.incl = 10; q.cara = "CejasArriba"; });
                    P(0.18f, q => { q.der = Plana(0.12f, 0.20f); q.mira = Mira.Otro; q.incl = 15; q.cara = "CejasArriba"; q.rapido = 0.06f; }, golpe);
                    P(1.5f, q => { q.der = Plana(0.12f, 0.20f); q.mira = Mira.Otro; q.incl = 17; q.cabeza.z = 5; q.cara = nivel > 1 ? "Dura" : "Mueca"; });
                    break;
            }
            Delata(miente);
        }

        public void CantaEnvido(int nivel, bool miente, Action golpe)
        {
            if (nivel >= 3) { CantaTruco(3, miente, golpe); return; }
            Nuevo(); string c = Id == "cirilo" ? "Sonrisa" : Id == "zenon" ? "Ceja" : Id == "baldomero" ? "CejasArriba" : "Mueca";
            P(0.35f, q => { q.mira = Mira.Cartas; q.izq = Cerrado(-0.12f); q.incl = 7; });
            if (Id == "zenon") P(1.5f, q => { q.mira = Mira.Otro; q.izq = Cerrado(); q.cara = c; q.incl = 9; q.rapido = 0.25f; });
            else
            {
                P(0.7f, q => { q.mira = Mira.Otro; q.izq = Cerrado(); q.der = Arriba; q.cara = c; q.incl = 11 + 5 * Amp; q.rapido = 0.1f; });
                P(0.9f, q => { q.mira = Mira.Otro; q.izq = Cerrado(); q.der = nivel == 2 ? Ofrece : Plana(); q.cara = c; q.incl = 13 + 5 * Amp; q.cabeza.z = 6; });
            }
            Delata(miente);
        }

        /// La seña que se le escapa después de cantar. Cirilo no se delata: actúa igual siempre.
        void Delata(bool miente)
        {
            if (Id == "cirilo" || t == null || rnd.NextDouble() > (miente ? 0.65 : 0.12)) return;
            if (Id == "eusebio") { P(0.45f, q => { q.der = EnBarba(); q.mira = Mira.Lejos; q.cara = "Mueca"; }); P(0.6f, q => { q.der = EnBarba(0.05f); q.mira = Mira.Mesa; }); }
            else if (Id == "zenon") P(0.9f, q => { q.mira = Mira.Mesa; q.hombros = 6; q.cara = "OjosCerrados"; q.fuerza = 0.7f; });
            else { P(0.5f, q => { q.mira = Mira.Cartas; q.der = PunoEn(0); q.incl = 14; }); P(0.5f, q => { q.mira = Mira.Lejos; q.der = PunoEn(0); q.cara = "Mueca"; }); }
        }

        public void Quiere(Action golpe)
        {
            Nuevo(); string c = Id == "cirilo" ? "Sonrisa" : Id == "zenon" ? "Entrecierra" : Id == "baldomero" ? "Enojado" : "Dura"; bool pega = Id == "baldomero";
            P(0.3f, q => { q.mira = Mira.Otro; q.incl = 12; q.cara = c; q.der = pega ? PunoEn(0.16f) : Plana(0.13f, 0.14f, 0.05f); });
            P(0.2f, q => { q.mira = Mira.Otro; q.incl = 17; q.cabeza.x = 14; q.cara = c; q.der = pega ? PunoEn(0) : Plana(); q.rapido = pega ? 0.04f : 0.07f; }, golpe);
            P(0.9f, q => { q.mira = Mira.Otro; q.incl = 15; q.cara = c; q.der = pega ? PunoEn(0) : Plana(); });
        }

        public void NoQuiere()
        {
            Nuevo(); string c = Id == "baldomero" ? "Desprecio" : Id == "cirilo" ? "Mueca" : "Cansada"; float a = 8 + 8 * Amp;
            P(0.35f, q => { q.mira = Mira.Cartas; q.cara = c; q.hombros = 6; });
            P(0.24f, q => { q.mira = Mira.Otro; q.cabeza.y = -a; q.incl = 6; q.cara = c; q.der = M(0.10f, 0.98f, BORDE + 0.10f, -0.5f, 0.25f, 0.8f, 0, -1, 0.1f, Forma.Suelta); q.rapido = 0.1f; });
            P(0.24f, q => { q.mira = Mira.Otro; q.cabeza.y = a; q.incl = 4; q.cara = c; q.der = M(0.30f, 0.97f, BORDE + 0.12f, 0.35f, 0.15f, 0.9f, 0, -1, 0.1f, Forma.Plana); q.rapido = 0.1f; });
            P(0.6f, q => { q.mira = Mira.Mesa; q.incl = 1; q.cara = c; q.hombros = -4; });
        }

        /// Se va al mazo: mira las cartas por última vez, las larga boca abajo y se echa para atrás.
        public void AlMazo(Action<GameObject> suelta)
        {
            Nuevo(); string c = Id == "baldomero" ? "Enojado" : Id == "cirilo" ? "Mueca" : "Cansada";
            var tira = M(-0.05f, MESA + 0.09f, BORDE + 0.20f, 0.3f, -0.15f, 0.95f, 0.1f, -1, 0, Forma.Plana);
            P(0.55f, q => { q.mira = Mira.Cartas; q.cara = c; q.incl = 8; q.cabeza.y = 6; });
            P(0.26f, q => { q.mira = Mira.Mesa; q.cara = c; q.incl = 15; q.izq = tira; q.rapido = Id == "baldomero" ? 0.05f : 0.09f; }, () => { foreach (var k in cartas.ToArray()) suelta(k); cartas.Clear(); });
            P(0.45f, q => { q.mira = Mira.Mesa; q.cara = c; q.incl = -4; q.hombros = 10; q.der = Ofrece; q.izq = IzqApoyada; });
            P(1.1f, q => { q.mira = Id == "zenon" ? Mira.Mesa : Mira.Lejos; q.cara = c; q.incl = -7; q.hombros = -5; q.der = M(0.20f, MESA + 0.045f, BORDE + 0.05f, -0.4f, -0.1f, 0.9f, 0, -1, 0, Forma.Suelta); q.rapido = 0.3f; });
        }

        /// Le cantaron: se frena, levanta la vista y vuelve a sus cartas.
        public void LeCantan(bool fuerte)
        {
            Nuevo(); string c = Id == "zenon" ? "Entrecierra" : Id == "baldomero" ? "Asombro" : "CejasArriba";
            P(0.7f, q => { q.mira = Mira.Otro; q.incl = fuerte ? 3 : 7; q.cara = c; q.izq = Cerrado(); q.rapido = 0.12f; });
            Dudar();
        }
        void Dudar()
        {
            P(0.7f, q => { q.mira = Mira.Cartas; q.cara = "Entrecierra"; q.fuerza = 0.7f; });
            if (Id != "zenon") P(0.9f, q => { q.der = EnBarba(); q.mira = Mira.Cartas; q.cara = "Entrecierra"; q.fuerza = 0.7f; });
            P(0.6f, q => { if (Id != "zenon") q.der = EnBarba(0.045f); q.mira = Mira.Otro; q.cara = "Entrecierra"; });
            P(0.6f, q => { if (Id != "zenon") q.der = EnBarba(); q.mira = Mira.Cartas; q.cabeza.z = 5; });
        }
        public void Piensa() { if (Actuando) return; Dudar(); }

        public void MiraA() { if (!Actuando) P(1.6f, q => { q.mira = Mira.Otro; q.cara = Id == "zenon" ? null : "CejasArriba"; q.fuerza = 0.6f; q.rapido = 0.22f; }); }

        public void GanaMano()
        {
            if (Id == "zenon") { Nuevo(); P(1.1f, q => { q.mira = Mira.Otro; q.cabeza.x = 8; q.cara = "Ceja"; }); return; }
            Nuevo(); P(0.5f, q => { q.mira = Mira.Otro; q.cara = "Sonrisa"; q.fuerza = Mathf.Min(1, Amp); q.incl = 5; q.hombros = 5; }); P(0.9f, q => { q.mira = Mira.Mesa; q.cara = "Sonrisa"; q.fuerza = Mathf.Min(1, Amp); q.der = Plana(0.08f, 0.24f); q.incl = 15; });
        }
        public void PierdeMano(Action golpe)
        {
            Nuevo();
            if (Id == "baldomero") { P(0.22f, q => { q.der = PunoEn(0.14f); q.cara = "Enojado"; q.mira = Mira.Mesa; q.rapido = 0.08f; }); P(0.12f, q => { q.der = PunoEn(0); q.cara = "Enojado"; q.mira = Mira.Mesa; q.incl = 14; q.rapido = 0.04f; }, golpe); }
            P(0.6f, q => { q.mira = Mira.Mesa; q.cara = Id == "baldomero" ? "Enojado" : "Cansada"; q.hombros = 7; q.incl = 7; });
            P(0.9f, q => { q.mira = Mira.Mesa; q.cara = "Cansada"; q.hombros = -6; q.incl = 3; q.cabeza.y = Id == "zenon" ? 0 : 7; });
        }

        public void GanaPartida(Action golpe)
        {
            Nuevo();
            switch (Id)
            {
                case "zenon": P(2.2f, q => { q.mira = Mira.Otro; q.cabeza.x = 9; q.cara = "Mueca"; q.rapido = 0.4f; }); break;
                case "baldomero":
                    P(0.4f, q => { q.der = M(0.24f, 1.32f, BORDE - 0.10f, 0, 1, 0.1f, -0.9f, 0, 0.3f, Forma.Puno); q.incl = -3; q.mira = Mira.Lejos; q.cara = "Asombro"; q.hombros = 10; q.rapido = 0.09f; });
                    P(0.14f, q => { q.der = PunoEn(0); q.incl = 18; q.mira = Mira.Otro; q.cara = "Sonrisa"; q.rapido = 0.04f; }, golpe); Risa(5); break;
                case "cirilo": P(0.4f, q => { q.der = Senala; q.mira = Mira.Otro; q.cara = "Sonrisa"; q.incl = 16; }); Risa(7); break;
                default: P(0.7f, q => { q.der = EnBarba(); q.mira = Mira.Otro; q.cara = "Amable"; }); P(1.6f, q => { q.der = Ofrece; q.mira = Mira.Otro; q.cabeza.x = 7; q.cara = "Amable"; }); break;
            }
        }
        void Risa(int n) { for (int i = 0; i < n; i++) { bool sube = i % 2 == 0; P(0.17f, q => { q.der = Plana(); q.incl = sube ? -2 : 3; q.hombros = sube ? 11 : 3; q.mira = Mira.Otro; q.cabeza.x = sube ? -13 : -7; q.cara = "Risa"; q.rapido = 0.07f; }); } P(1f, q => { q.mira = Mira.Otro; q.cara = "Sonrisa"; }); }
        public void PierdePartida(Action golpe)
        {
            Nuevo();
            switch (Id)
            {
                case "zenon": P(1.2f, q => { q.mira = Mira.Mesa; q.cara = "OjosCerrados"; q.fuerza = 0.8f; }); P(1.6f, q => { q.mira = Mira.Otro; q.cabeza.x = 12; q.cara = null; }); break;
                case "baldomero":
                    P(0.25f, q => { q.der = PunoEn(0.28f, 0.05f); q.cara = "Enojado"; q.mira = Mira.Otro; q.rapido = 0.08f; }); P(0.12f, q => { q.der = PunoEn(0); q.incl = 20; q.cara = "Enojado"; q.mira = Mira.Mesa; q.rapido = 0.035f; }, golpe);
                    P(2f, q => { q.der = Ofrece; q.incl = -8; q.hombros = 9; q.cara = "Desprecio"; q.mira = Mira.Lejos; }); break;
                case "cirilo": P(1.4f, q => { q.der = EnFrente(); q.mira = Mira.Mesa; q.cara = "Triste"; q.incl = 14; q.cabeza.y = 6; }); P(1.6f, q => { q.der = Senala; q.mira = Mira.Otro; q.cara = "Sonrisa"; }); break;
                default: P(0.9f, q => { q.mira = Mira.Mesa; q.cara = "Cansada"; q.hombros = -5; q.incl = 4; }); P(1.8f, q => { q.der = Ofrece; q.mira = Mira.Otro; q.cabeza.x = 10; q.cara = "Amable"; }); break;
            }
        }

        /// Reparte: tres golpes de muñeca. cada: llega con cada carta (0 a 5).
        public void Reparte(Action<int> cada)
        {
            Nuevo();
            for (int i = 0; i < 6; i++)
            {
                int k = i; bool lejos = i % 2 == 0;
                P(0.07f, q => { q.der = M(0.03f, MESA + 0.10f, BORDE + 0.06f, -0.5f, 0, 0.85f, -0.2f, -1, 0, Forma.Pinza); q.izq = M(-0.07f, MESA + 0.06f, BORDE + 0.05f, 0.75f, 0.1f, 0.65f, 0, 1, 0, Forma.Ofrece); q.mira = Mira.Mesa; q.incl = 13; q.rapido = 0.04f; });
                P(0.09f, q => { q.der = M(0.10f, MESA + 0.10f, BORDE + (lejos ? 0.24f : 0.10f), 0, -0.05f, 1, -0.1f, -1, 0, Forma.Pinza); q.izq = M(-0.07f, MESA + 0.06f, BORDE + 0.05f, 0.75f, 0.1f, 0.65f, 0, 1, 0, Forma.Ofrece); q.mira = Mira.Mesa; q.incl = 14; q.rapido = 0.04f; }, () => cada(k));
            }
        }

        /// Las orejea: las arrima al pecho y las abre de a poco.
        public void Orejea()
        {
            Nuevo(); P(0.6f, q => { q.izq = Cerrado(-0.10f); q.mira = Mira.Cartas; q.incl = 12; q.der = M(0.06f, 1.03f, BORDE - 0.01f, -0.85f, 0.35f, 0.1f, -0.2f, -0.1f, -1, Forma.Pinza); q.cara = "Entrecierra"; });
            P(0.7f, q => { q.izq = Cerrado(-0.12f); q.mira = Mira.Cartas; q.incl = 11; q.der = M(0.09f, 1.05f, BORDE - 0.01f, -0.85f, 0.35f, 0.1f, -0.2f, -0.1f, -1, Forma.Pinza); q.cara = Id == "zenon" ? null : "Ceja"; });
        }

        // ---------- por cuadro ----------
        static void Ir(ref float v, float a, ref float vel, float s, float dt) => v = Mathf.SmoothDamp(v, a, ref vel, s, 1e5f, dt);
        static void Ir(ref Vector3 v, Vector3 a, ref Vector3 vel, float s, float dt) => v = Vector3.SmoothDamp(v, a, ref vel, s, 1e5f, dt);
        float Ruido(float semilla, float vel) => (Mathf.PerlinNoise(reloj * vel, semilla) - 0.5f) * 2;

        public void Actualizar(float dt)
        {
            var an = anim(); if (an == null || dt <= 0) return;
            reloj += dt;
            // pasos
            for (int guarda = 0; pasos.Count > 0 && guarda < 8; guarda++)
            {
                var p = pasos[0];
                if (!arranco) { pose = new Pose(); p.pone(pose); arranco = true; }
                tPaso += dt; if (tPaso < p.dura) break;
                tPaso = 0; dt = Mathf.Max(dt, 1e-4f); pasos.RemoveAt(0); arranco = false; p.alFinal?.Invoke(); break;
            }
            if (pasos.Count == 0 && (tReposo -= dt) <= 0)
            {
                // en reposo también vive: mira sus cartas, la mesa, al de enfrente
                tReposo = 1.4f + (float)rnd.NextDouble() * 3f; double k = rnd.NextDouble();
                pose = new Pose { rapido = 0.3f, mira = k < 0.5 && cartas.Count > 0 ? Mira.Cartas : k < 0.75 ? Mira.Mesa : Mira.Otro, incl = 7 + (float)rnd.NextDouble() * 5, giro = ((float)rnd.NextDouble() - 0.5f) * 8 };
                pose.der.pos += new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.05f, 0, ((float)rnd.NextDouble() - 0.5f) * 0.04f);
            }
            var izq = cartas.Count == 0 && Mathf.Approximately(pose.izq.pos.y, Abanico.pos.y) ? IzqApoyada : pose.izq;
            float s = pose.rapido, sc = Mathf.Max(s, 0.13f);
            Ir(ref incl, pose.incl, ref vI, sc, dt); Ir(ref giro, pose.giro, ref vG, sc, dt); Ir(ref ladeo, pose.ladeo, ref vL, sc, dt); Ir(ref hombros, pose.hombros, ref vH, sc, dt);
            an.SentadoMesa(reloj, 0.42f, incl + Ruido(1, 0.25f) * 0.8f, giro + Ruido(2, 0.2f) * 1.5f, ladeo, hombros + Mathf.Sin(reloj * 1.3f) * 0.8f);

            if (an.cab != null) PosCabeza = an.cab.position;
            // mirada: la cabeza va hacia un punto, no a un ángulo fijo
            Vector3 punto = pose.mira == Mira.Cartas ? (cartas.Count > 0 ? yo.TransformPoint(pos[0] + new Vector3(0.05f, 0.13f, 0)) : centro()) : pose.mira == Mira.Otro ? otro() : pose.mira == Mira.Mesa ? centro() : yo.TransformPoint(new Vector3(1.1f, 1.45f, 1.6f));
            var d = yo.InverseTransformDirection(punto - Cabeza() - Vector3.up * 0.08f);
            var mir = new Vector3(Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg + 5, -10, 21), Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.05f, d.z)) * Mathf.Rad2Deg, -68, 68), 0);
            Ir(ref mirada, mir, ref vM, Mathf.Max(0.11f, s * 0.8f), dt); Ir(ref cab, pose.cabeza, ref vC, Mathf.Clamp(s, 0.07f, 0.2f), dt);
            an.Cabeza(mirada.y + cab.y + Ruido(3, 0.4f) * 1.2f, mirada.x + cab.x + Ruido(4, 0.35f), cab.z + Ruido(5, 0.2f) * 1.5f);

            // manos
            for (int i = 0; i < 2; i++)
            {
                var m = i == 0 ? izq : pose.der;
                if (Mirando && m.pos.y < MESA + 0.06f) m.pos.z = Mathf.Min(m.pos.z, BORDE + 0.03f);
                Ir(ref pos[i], m.pos, ref vP[i], s, dt); Ir(ref dir[i], m.dir, ref vD[i], s, dt); Ir(ref palma[i], m.palma, ref vQ[i], s, dt);
                bool sostiene = i == 0 && cartas.Count > 0;
                an.Dedos(i, sostiene ? CON_CARTAS : DEDOS[m.forma], m.forma == Forma.Puno ? 9f : 5f);
                var temblor = new Vector3(Ruido(10 + i, 0.5f), Ruido(12 + i, 0.45f), 0) * (pos[i].y > MESA + 0.08f ? 0.004f : 0.0008f);
                an.Alcanzar(i, yo.TransformPoint(pos[i] + temblor), yo.TransformPoint(new Vector3(i == 0 ? -0.55f : 0.55f, 0.55f, 0.02f)), yo.TransformDirection(dir[i]), yo.TransformDirection(palma[i]));
            }
            PonerCartas(an);
            var c = cara(); if (c != null) c.Actuar(pose.cara, pose.fuerza * Mathf.Clamp(0.55f + Amp * 0.5f, 0, 1), Actuando ? 0.25f : 0);
        }

        void PonerCartas(AnimPersonaje an)
        {
            if (!an.MarcoMano(0, out var nud, out var arriba, out var haciaMi)) return;
            // los dedos van cruzados por detrás del tercio de abajo y el pulgar aprieta por delante; las cartas asoman hacia el lado del índice
            float n = cartas.Count; var dedo = arriba; arriba = Vector3.Cross(haciaMi, dedo).normalized; if (Vector3.Dot(arriba, yo.up) < 0) arriba = -arriba;
            var baja = nud + dedo * 0.030f + haciaMi * 0.019f - arriba * 0.034f; var giroBase = Quaternion.LookRotation(-haciaMi, arriba) * Quaternion.Euler(0, 0, -8);
            for (int i = 0; i < n; i++)
            {
                var g = giroBase * Quaternion.Euler(0, 0, ((n - 1) / 2f - i) * 15f); var c = cartas[i].transform;
                var meta = baja + haciaMi * (i * 0.0012f);
                c.SetPositionAndRotation(meta + g * new Vector3(0, 0.0485f, 0), g);
            }
            if (n > 0) an.Tocar(0, 0, baja + arriba * 0.042f - dedo * 0.008f + haciaMi * (0.008f + n * 0.0012f), 1f);
            if (pose.der.forma == Forma.Pinza) an.Tocar(1, 0, Vector3.Lerp(an.Punta(1, 1), an.Punta(1, 2), 0.4f) , 0.9f);
            if (enMano == null) return;
            an.MarcoMano(1, out _, out var dir1, out _);
            Vector3 indice = Vector3.Lerp(an.Punta(1, 1), an.Punta(1, 2), 0.4f), pulgar = an.Punta(1, 0), nor = pulgar - indice; if (nor.sqrMagnitude < 1e-6f) nor = Vector3.down;
            var lar = Vector3.ProjectOnPlane(dir1, nor).normalized; if (lar.sqrMagnitude < 0.5f) lar = yo.forward;
            enMano.transform.SetPositionAndRotation((indice + pulgar) / 2 + lar * 0.030f, Quaternion.LookRotation(nor, lar));
        }
    }
}
