using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Argentina1860.Tests
{
    /// Las reglas del truco y que los rivales jueguen partidas enteras sin trabarse.
    public class TrucoTests
    {
        const Palo O = Palo.Oro, C = Palo.Copa, E = Palo.Espada, B = Palo.Basto;
        static Naipe N(int n, Palo p) => new Naipe(n, p);

        /// Partida con estas cartas; el jugador 0 es mano.
        static PartidaTruco Con(Naipe[] cero, Naipe[] uno)
        {
            var p = new PartidaTruco(15, new System.Random(1), 1);   // reparte una y la mano pasa al 0
            p.Repartir(cero, uno);
            Assert.AreEqual(0, p.Mano);
            return p;
        }
        static readonly Naipe[] BUENAS = { N(1, E), N(7, E), N(4, C) }, MALAS = { N(4, O), N(5, B), N(12, C) };

        [Test]
        public void LaBarajaYElOrdenDeLasCartas()
        {
            var b = Naipe.Baraja();
            Assert.AreEqual(40, b.Distinct().Count());
            var orden = new[] { N(1, E), N(1, B), N(7, E), N(7, O), N(3, C), N(2, O), N(1, C), N(12, B), N(11, O), N(10, E), N(7, C), N(6, B), N(5, O), N(4, E) };
            for (int i = 1; i < orden.Length; i++) Assert.Greater(orden[i - 1].Fuerza, orden[i].Fuerza, orden[i - 1] + " le gana a " + orden[i]);
            Assert.AreEqual(N(1, O).Fuerza, N(1, C).Fuerza); Assert.AreEqual(N(7, B).Fuerza, N(7, C).Fuerza);
        }

        [Test]
        public void LosTantosDelEnvido()
        {
            Assert.AreEqual(33, Naipe.Envido(new[] { N(7, O), N(6, O), N(1, E) }));
            Assert.AreEqual(20, Naipe.Envido(new[] { N(10, O), N(12, O), N(7, E) }));
            Assert.AreEqual(27, Naipe.Envido(new[] { N(7, O), N(12, O), N(6, E) }));
            Assert.AreEqual(7, Naipe.Envido(new[] { N(7, O), N(12, C), N(6, E) }));
            Assert.AreEqual(31, Naipe.Envido(new[] { N(4, B), N(5, B), N(6, B) }));
        }

        [Test]
        public void LasPardas()
        {
            Assert.AreEqual(-1, PartidaTruco.QuienGana(new[] { 0 }, 0));
            Assert.AreEqual(1, PartidaTruco.QuienGana(new[] { -1, 1 }, 0));
            Assert.AreEqual(1, PartidaTruco.QuienGana(new[] { 1, -1 }, 0));
            Assert.AreEqual(-1, PartidaTruco.QuienGana(new[] { 0, 1 }, 0));
            Assert.AreEqual(1, PartidaTruco.QuienGana(new[] { 1, 0, -1 }, 0));
            Assert.AreEqual(0, PartidaTruco.QuienGana(new[] { -1, -1, -1 }, 0));
            Assert.AreEqual(1, PartidaTruco.QuienGana(new[] { -1, -1, 1 }, 0));
        }

        [Test]
        public void UnaManoSinCantosValeUno()
        {
            var p = Con(BUENAS, MALAS);
            Assert.IsTrue(p.Hacer(0, Jugada.Carta, 0)); Assert.IsFalse(p.Hacer(0, Jugada.Carta, 0), "no era su turno");
            p.Hacer(1, Jugada.Carta, 0); Assert.AreEqual(0, p.LeToca);
            p.Hacer(0, Jugada.Carta, 0); p.Hacer(1, Jugada.Carta, 0);
            Assert.IsTrue(p.ManoTerminada); Assert.AreEqual(0, p.GanadorMano); Assert.AreEqual(1, p.Puntos[0]);
        }

        [Test]
        public void ElTrucoSubeYSoloElQueQuisoPuedeSeguir()
        {
            var p = Con(BUENAS, MALAS);
            p.Hacer(0, Jugada.Truco); p.Hacer(1, Jugada.Quiero);
            Assert.IsFalse(p.Opciones(0).Contains(Jugada.Retruco));
            p.Hacer(0, Jugada.Carta, 2);
            Assert.IsTrue(p.Hacer(1, Jugada.Retruco)); p.Hacer(0, Jugada.ValeCuatro); p.Hacer(1, Jugada.NoQuiero);
            Assert.AreEqual(3, p.Puntos[0]);
        }

        [Test]
        public void ElEnvidoEstaPrimeroYDespuesHayQueContestarElTruco()
        {
            var p = Con(MALAS, new[] { N(7, O), N(6, O), N(1, C) });
            p.Hacer(0, Jugada.Truco);
            Assert.IsTrue(p.Hacer(1, Jugada.Envido)); p.Hacer(0, Jugada.RealEnvido); p.Hacer(1, Jugada.Quiero);
            Assert.AreEqual(5, p.Puntos[1]); Assert.AreEqual(33, p.Cantado[1]);
            Assert.IsTrue(p.TrucoPendiente); Assert.AreEqual(1, p.LeToca);
            Assert.IsFalse(p.Opciones(1).Contains(Jugada.Envido));
            p.Hacer(1, Jugada.NoQuiero); Assert.AreEqual(1, p.Puntos[0]);
        }

        [Test]
        public void ElEnvidoEmpatadoEsDeLaManoYNoQueridoValeLoAnterior()
        {
            var p = Con(new[] { N(7, O), N(5, O), N(4, C) }, new[] { N(7, B), N(5, B), N(4, E) });
            p.Hacer(0, Jugada.Envido); p.Hacer(1, Jugada.Quiero);
            Assert.AreEqual(2, p.Puntos[0]); Assert.AreEqual(-2, p.Cantado[1], "son buenas");
            p = Con(BUENAS, MALAS);
            p.Hacer(0, Jugada.Envido); p.Hacer(1, Jugada.Envido); p.Hacer(0, Jugada.FaltaEnvido); p.Hacer(1, Jugada.NoQuiero);
            Assert.AreEqual(4, p.Puntos[0]);
        }

        [Test]
        public void LaFaltaEnvidoSacaDePartida()
        {
            var p = Con(BUENAS, MALAS);
            p.Hacer(0, Jugada.FaltaEnvido); p.Hacer(1, Jugada.Quiero);
            Assert.AreEqual(0, p.Ganador); Assert.IsTrue(p.ManoTerminada); Assert.IsEmpty(p.Opciones(0)); Assert.IsEmpty(p.Opciones(1));
        }

        [Test]
        public void ElPieTodaviaPuedeCantarEnvidoDespuesDeQueJugoLaMano()
        {
            var p = Con(BUENAS, MALAS);
            p.Hacer(0, Jugada.Carta, 0);
            Assert.IsTrue(p.Opciones(1).Contains(Jugada.Envido));
            p.Hacer(1, Jugada.Carta, 0);
            Assert.IsFalse(p.Opciones(0).Contains(Jugada.Envido));
        }

        [Test]
        public void LosRivalesTerminanLasPartidasYElBuenoGanaMasQueElQueJuegaAlAzar()
        {
            int gana = 0; const int PARTIDAS = 40;
            var rnd = new System.Random(5);
            for (int k = 0; k < PARTIDAS; k++)
            {
                var p = new PartidaTruco(15, rnd, k % 2); var r = new RivalTruco(0.5f, 0.3f, 0.2f, rnd);
                int pasos = 0;
                while (p.Ganador < 0)
                {
                    Assert.Less(pasos++, 2000, "se trabó");
                    if (p.ManoTerminada) { p.Repartir(); continue; }
                    int j = p.LeToca; var op = p.Opciones(j);
                    Assert.IsNotEmpty(op);
                    if (j == 1) { var d = r.Decidir(p, 1); Assert.IsTrue(p.Hacer(1, d.q, d.carta), d.q.ToString()); }
                    else
                    {
                        // juega al azar, sin irse al mazo
                        op.Remove(Jugada.Mazo); var q = op.Contains(Jugada.Carta) && rnd.Next(3) > 0 ? Jugada.Carta : op[rnd.Next(op.Count)];
                        Assert.IsTrue(p.Hacer(0, q, q == Jugada.Carta ? rnd.Next(p.EnMano[0].Count) : 0));
                    }
                }
                if (p.Ganador == 1) gana++;
            }
            Assert.Greater(gana, PARTIDAS * 0.62f, "ganó " + gana + " de " + PARTIDAS);
        }
    }
}
