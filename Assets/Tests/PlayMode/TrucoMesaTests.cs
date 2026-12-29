using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Argentina1860.Tests
{
    /// La mesa de la pulpería en el pago de verdad: los cuatro viejos sentados, una partida entera por plata y levantarse.
    public class TrucoMesaTests
    {
        [SetUp] public void Preparar() { Caballeriza.Reiniciar(); Partida.Reiniciar(); Catalogo.Olvidar(); }
        [TearDown] public void Limpiar() { if (MesaTruco.Ocupado) MesaTruco.Instancia.Levantarse(); Time.timeScale = 1; Partida.Reiniciar(); }

        [UnityTest]
        public IEnumerator SeJuegaUnaPartidaPorPlataYSeCobra()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            if (LlegadaP1.EnCurso) { Object.FindAnyObjectByType<LlegadaP1>().Saltear(); yield return null; }
            var jug = Object.FindAnyObjectByType<ControlJugador>(); var juego = Object.FindAnyObjectByType<JuegoPago>(); var mesa = MesaTruco.Instancia;
            Assert.IsNotNull(mesa);
            var viejos = Object.FindObjectsByType<NPC>().Where(n => n.Ficha != null && Timbero.Todos.Any(t => t.id == n.Ficha.id)).ToList();
            Assert.AreEqual(4, viejos.Count, "faltan timberos");
            var t0 = Timbero.Todos[0]; var npc = viejos.First(n => n.Ficha.id == t0.id);
            Partida.Monedas = 12;
            juego.Hablar(npc);
            for (int i = 0; i < 10 && juego.EnDialogo; i++) { juego.Avanzar(); yield return null; }
            Assert.IsTrue(MesaTruco.Ocupado && jug.Bloqueado, "no ofreció jugar");
            Assert.IsFalse(mesa.Puede(t0.bolsillo + 1));
            var antes = jug.transform.position;
            Assert.IsTrue(mesa.Empezar(5)); Assert.AreEqual(7, Partida.Monedas); Assert.IsTrue(MesaTruco.EnMesa);
            var yo = new RivalTruco(0.5f, 0.2f, 0.1f, new System.Random(3)); var p = mesa.Partido;
            Time.timeScale = 30; float t = 0;
            while (p.Ganador < 0 && t < 60)
            {
                t += Time.unscaledDeltaTime;
                if (p.LeToca == 0) { var d = yo.Decidir(p, 0); mesa.Jugar(d.q, d.carta); }
                yield return null;
            }
            Assert.GreaterOrEqual(p.Ganador, 0, "la partida no terminó: " + p.Puntos[0] + " a " + p.Puntos[1]);
            for (t = 0; t < 3; t += Time.unscaledDeltaTime) yield return null;
            Time.timeScale = 1;
            Assert.AreEqual(p.Ganador == 0 ? 17 : 7, Partida.Monedas);
            Assert.AreEqual(p.Ganador == 0 ? t0.bolsillo - 5 : t0.bolsillo + 5, MesaTruco.Bolsillo(t0));
            mesa.Levantarse(); yield return null; yield return null;
            Assert.IsFalse(MesaTruco.Ocupado || jug.Bloqueado || jug.AnimaOtro);
            Assert.Less(Vector3.Distance(antes, jug.transform.position), 1f, "no volvió a su lugar");
            Assert.IsNull(Object.FindAnyObjectByType<CamaraIsometrica>().PoseForzada);
        }
    }
}
