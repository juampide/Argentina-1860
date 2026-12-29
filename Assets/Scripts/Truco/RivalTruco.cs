using System;
using System.Collections.Generic;
using System.Linq;

namespace Argentina1860
{
    /// <summary>
    /// Cómo piensa un rival de truco. No espía: usa sus cartas, las que están en la mesa y los tantos cantados.
    /// Imagina muchas manos posibles del otro y calcula cuántas veces ganaría; el carácter decide cuánto arriesga y cuánto miente.
    /// </summary>
    public class RivalTruco
    {
        /// 0 a 1. Audacia: con cuánto se anima a querer y a cantar. Mentira: cuánto canta sin tener nada. Paciencia: cuánto se calla teniendo buenas cartas.
        public float audacia = 0.5f, mentira = 0.3f, paciencia = 0.2f;
        const int MUESTRAS = 60;
        readonly Random rnd;

        public RivalTruco(float audacia, float mentira, float paciencia, Random rnd) { this.audacia = audacia; this.mentira = mentira; this.paciencia = paciencia; this.rnd = rnd; }

        bool Suerte(double p) => rnd.NextDouble() < p;

        public (Jugada q, int carta) Decidir(PartidaTruco p, int yo)
        {
            var op = p.Opciones(yo);
            double ruido = (rnd.NextDouble() - 0.5) * 0.08;
            if (p.EnvidoPendiente)
            {
                // si lo cantó, algo tiene (o miente): se desconfía un poco según lo alto del canto
                double e = ProbEnvido(p, yo) + ruido - 0.05 - 0.04 * Math.Min(4, p.ValorPedido - 1) * (1 - audacia);
                if (e > 0.86 && op.Contains(Jugada.FaltaEnvido) && Suerte(0.25 + audacia * 0.35)) return (Jugada.FaltaEnvido, 0);
                if (e > 0.72 && op.Contains(Jugada.RealEnvido) && Suerte(0.6)) return (Jugada.RealEnvido, 0);
                if (e > 0.6 && op.Contains(Jugada.Envido) && Suerte(0.4)) return (Jugada.Envido, 0);
                return (Conviene(e, p.ValorPedido, p.ValorSiNo) ? Jugada.Quiero : Jugada.NoQuiero, 0);
            }
            if (op.Contains(Jugada.Envido))
            {
                double e = ProbEnvido(p, yo) + ruido;
                bool primero = p.TrucoPendiente;   // le cantaron truco: es la última oportunidad de cantar el envido
                if (e > 0.62 - audacia * 0.08 && (primero || !Suerte(paciencia * 0.6)))
                    return (e > 0.93 && Suerte(audacia * 0.4) ? Jugada.FaltaEnvido : e > 0.8 && Suerte(0.45) ? Jugada.RealEnvido : Jugada.Envido, 0);
                if (e < 0.4 && Suerte(mentira * 0.16)) return (Jugada.Envido, 0);
            }
            var (gano, carta) = Pensar(p, yo);
            gano += ruido;
            var sube = op.Where(x => x == Jugada.Truco || x == Jugada.Retruco || x == Jugada.ValeCuatro).ToList();
            if (p.TrucoPendiente)
            {
                double g = gano - 0.05 * (1 - audacia);
                if (sube.Count > 0 && (g > 0.8 && !Suerte(paciencia * 0.5) || g < 0.3 && Suerte(mentira * 0.08))) return (sube[0], 0);
                return (Conviene(g, p.ValorPedido, p.ValorSiNo) ? Jugada.Quiero : Jugada.NoQuiero, 0);
            }
            if (sube.Count > 0)
            {
                double pide = 0.7 - audacia * 0.12 + p.NivelTruco * 0.08;
                // en la primera vuelta se suele esperar; en la última, el que tiene canta
                double apuro = p.Vueltas.Count == 0 ? 0.3 : p.Vueltas.Count == 1 ? 0.7 : 0.95;
                if (gano > pide && Suerte(apuro * (1 - paciencia * 0.4))) return (sube[0], 0);
                if (gano < 0.35 && Suerte(mentira * 0.13 * (p.Vueltas.Count + 1))) return (sube[0], 0);
            }
            return (Jugada.Carta, carta);
        }

        /// ¿Rinde más querer que achicarse? Perder por poco es mejor que pagar de más.
        bool Conviene(double gana, int siQuiero, int siNo) => (2 * gana - 1) * siQuiero > -siNo - (audacia - 0.5) * 0.5 * siQuiero;

        // ---------- imaginar la mano del otro ----------
        List<Naipe> Ocultas(PartidaTruco p, int yo)
        {
            var b = Naipe.Baraja();
            foreach (var c in p.EnMano[yo]) b.Remove(c);
            foreach (var j in p.Jugadas) foreach (var c in j) b.Remove(c);
            return b;
        }

        /// Una mano posible del otro, que cierre con los tantos que cantó.
        List<Naipe> Imaginar(PartidaTruco p, int yo, List<Naipe> ocultas)
        {
            int otro = 1 - yo, n = p.EnMano[otro].Count, dijo = p.Cantado[otro];
            List<Naipe> l = null;
            for (int intento = 0; intento < 40; intento++)
            {
                for (int i = 0; i < n; i++) { int k = rnd.Next(i, ocultas.Count); var t = ocultas[i]; ocultas[i] = ocultas[k]; ocultas[k] = t; }
                l = ocultas.GetRange(0, n);
                if (dijo == -1) break;
                int e = Naipe.Envido(l.Concat(p.Jugadas[otro]));
                if (dijo >= 0 ? e == dijo : e <= p.TantosDe(yo)) break;
            }
            return l;
        }

        double ProbEnvido(PartidaTruco p, int yo)
        {
            int mios = p.TantosDe(yo); double g = 0;
            var oc = Ocultas(p, yo);
            for (int i = 0; i < 120; i++)
            {
                int e = Naipe.Envido(Imaginar(p, yo, oc).Concat(p.Jugadas[1 - yo]));
                if (mios > e || mios == e && p.Mano == yo) g++;
            }
            return g / 120;
        }

        /// Probabilidad de ganar la mano y la carta que más conviene (a igual resultado, la más baja).
        (double gana, int carta) Pensar(PartidaTruco p, int yo)
        {
            var mias = p.EnMano[yo];
            if (mias.Count == 0) return (p.Vueltas.Count > 0 ? UltimaJugada(p, yo) : 0.5, 0);
            var cuenta = new double[mias.Count]; double total = 0;
            var oc = Ocultas(p, yo);
            // al contestar un truco puede tocarle jugar al otro
            bool juegoYo = p.Jugadas[yo].Count < p.Jugadas[1 - yo].Count || p.Jugadas[yo].Count == p.Jugadas[1 - yo].Count && Empieza(p) == yo;
            for (int m = 0; m < MUESTRAS; m++)
            {
                var suyas = Imaginar(p, yo, oc);
                var mesa = p.Jugadas[yo].Count == p.Jugadas[1 - yo].Count ? 0 : p.Jugadas[1 - yo].Count > p.Jugadas[yo].Count ? p.Jugadas[1 - yo].Last().Fuerza : p.Jugadas[yo].Last().Fuerza;
                var v = p.Vueltas.Select(x => x < 0 ? -1 : x == yo ? 0 : 1).ToList();
                int mano = p.Mano == yo ? 0 : 1;
                var f0 = mias.Select(c => c.Fuerza).ToList(); var f1 = suyas.Select(c => c.Fuerza).ToList();
                if (!juegoYo) { total += Resolver(f0, f1, v, mano, 1, mesa) ? 1 : 0; continue; }
                bool alguna = false;
                for (int i = 0; i < f0.Count; i++) { bool g = Probar(f0, f1, v, mano, 0, mesa, i); if (g) { cuenta[i]++; alguna = true; } }
                if (alguna) total++;
            }
            if (!juegoYo) return (total / MUESTRAS, 0);
            int mejor = 0;
            for (int i = 1; i < mias.Count; i++)
                if (cuenta[i] > cuenta[mejor] + 1.5 || Math.Abs(cuenta[i] - cuenta[mejor]) <= 1.5 && mias[i].Fuerza < mias[mejor].Fuerza) mejor = i;
            return (0.5 * total / MUESTRAS + 0.5 * cuenta[mejor] / MUESTRAS, mejor);   // el promedio modera lo que ganaría viendo las cartas del otro
        }

        static int Empieza(PartidaTruco p) => p.Vueltas.Count > 0 && p.Vueltas[p.Vueltas.Count - 1] >= 0 ? p.Vueltas[p.Vueltas.Count - 1] : p.Mano;

        /// Ya jugó su última carta y el otro le canta: ¿cuántas cartas del otro le ganan?
        double UltimaJugada(PartidaTruco p, int yo)
        {
            var oc = Ocultas(p, yo); int g = 0;
            for (int i = 0; i < MUESTRAS; i++)
            {
                int suya = Imaginar(p, yo, oc)[0].Fuerza, mia = p.Jugadas[yo].Last().Fuerza;
                var v = p.Vueltas.ToList(); v.Add(mia > suya ? yo : suya > mia ? 1 - yo : -1);
                if (PartidaTruco.QuienGana(v, p.Mano) == yo) g++;
            }
            return (double)g / MUESTRAS;
        }

        // juego a cartas vistas: 0 soy yo, 1 el otro. mesa: fuerza de la carta que espera respuesta (0 si no hay)
        static bool Resolver(List<int> a, List<int> b, List<int> v, int mano, int turno, int mesa)
        {
            var m = turno == 0 ? a : b;
            for (int i = 0; i < m.Count; i++) if (Probar(a, b, v, mano, turno, mesa, i) == (turno == 0)) return turno == 0;
            return turno != 0;
        }

        /// ¿Gano yo si el que tiene el turno juega la carta i?
        static bool Probar(List<int> a, List<int> b, List<int> v, int mano, int turno, int mesa, int i)
        {
            var m = turno == 0 ? a : b; int c = m[i];
            m.RemoveAt(i);
            bool r;
            if (mesa == 0) r = Resolver(a, b, v, mano, 1 - turno, c);
            else
            {
                int g = c > mesa ? turno : c < mesa ? 1 - turno : -1;
                v.Add(g);
                int fin = PartidaTruco.QuienGana(v, mano);
                r = fin >= 0 ? fin == 0 : Resolver(a, b, v, mano, g >= 0 ? g : mano, 0);
                v.RemoveAt(v.Count - 1);
            }
            m.Insert(i, c);
            return r;
        }
    }
}
