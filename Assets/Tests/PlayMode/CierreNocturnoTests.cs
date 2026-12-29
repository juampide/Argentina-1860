using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Argentina1860.Tests
{
    /// La pulpería de noche: se vacía y se tranca, se entra por la puerta de servicio sin ruido, y romper la puerta trae al juez.
    public class CierreNocturnoTests
    {
        [SetUp] public void Preparar() { Caballeriza.Reiniciar(); Partida.Reiniciar(); Relacion.Reiniciar(); Catalogo.Olvidar(); }
        [TearDown] public void Limpiar() { Time.timeScale = 1; Partida.Reiniciar(); Relacion.Reiniciar(); }

        ControlJugador jug; JuegoPago juego; Ambiente amb; Transform pul; CierreNocturno c;

        void Ir(float x, float z)
        {
            var p = pul.TransformPoint(new Vector3(x, 0, z)); p.y = Mathf.Max(Terreno.Altura(p), pul.position.y) + 0.12f;
            var cc = jug.GetComponent<CharacterController>(); cc.enabled = false; jug.transform.position = p; cc.enabled = true;
        }
        IEnumerator Esperar(System.Func<bool> que, float seg) { float t = 0; while (!que() && t < seg) { t += Time.unscaledDeltaTime; yield return null; } }

        IEnumerator DeNoche()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            if (LlegadaP1.EnCurso) { Object.FindAnyObjectByType<LlegadaP1>().Saltear(); yield return null; }
            jug = Object.FindAnyObjectByType<ControlJugador>(); juego = Object.FindAnyObjectByType<JuegoPago>(); amb = Object.FindAnyObjectByType<Ambiente>();
            pul = Object.FindAnyObjectByType<Pulperia>().transform; c = CierreNocturno.Instancia;
            Ir(200, -60); amb.detenerHora = true; amb.hora = 23.5f;   // lejos: a esa hora ya están todos en su casa
            yield return Esperar(() => c.Cerrada, 10);
            Assert.IsTrue(c.Cerrada, "no cerró");
            Ir(62f, 12f);   // cerca como para que hagan su vida, y a más de 25 m de todos: ya están acostados
            yield return Esperar(() => Vecinos().Count(n => n.Adentro) >= 9, 25);
            Assert.GreaterOrEqual(Vecinos().Count(n => n.Adentro), 9, "siguen levantados: " + string.Join(", ", Vecinos().Where(n => !n.Adentro).Select(n => n.Nombre)));
        }
        NPC[] Vecinos() => NPC.Todos.Where(n => (n.transform.position - pul.position).magnitude < 110).ToArray();

        [UnityTest]
        public IEnumerator SeEntraPorLaPuertaDeServicioConElCuchilloYNadieSeEntera()
        {
            yield return DeNoche();
            Partida.Dar("cuchillo", 1, forzar: true); Ir(11.9f, 0.55f); yield return new WaitForSeconds(0.7f);
            StringAssert.Contains("cuchillo", c.Texto);
            Assert.IsTrue(c.Usar()); Assert.IsTrue(c.EnTranca);
            for (int i = 0; i < 3; i++) { yield return new WaitForSeconds(0.1f); c.AcertarTranca(); }
            Assert.IsFalse(c.EnTranca); Assert.AreEqual(0f, c.Alarma); Assert.IsFalse(c.Rota);
            yield return new WaitForSeconds(1f);
            Ir(0, 2.1f); yield return new WaitForSeconds(0.3f);
            int antes = Partida.Monedas; StringAssert.Contains("cajón", c.Texto); Assert.IsTrue(c.Usar());
            Assert.Greater(Partida.Monedas, antes);
            Assert.AreEqual(CierreNocturno.Aviso.Nada, c.Etapa);
        }

        [UnityTest]
        public IEnumerator RomperLaPuertaTraeAlJuezYSiTeAgarraPasasLaNocheEnElCepo()
        {
            yield return DeNoche();
            Ir(0, -5.3f); yield return new WaitForSeconds(0.7f);
            StringAssert.Contains("patadas", c.Texto);
            for (int i = 0; i < 12 && !c.Rota; i++) { c.Usar(); yield return new WaitForSeconds(0.85f); }
            Assert.IsTrue(c.Rota, "la puerta no cedió"); Assert.Greater(c.Alarma, 0.9f);
            Partida.Monedas = 30; Time.timeScale = 4;
            Ir(0, 2.1f); yield return new WaitForSeconds(1f); c.Usar(); Assert.Greater(Partida.Monedas, 30);
            yield return Esperar(() => juego.EnDialogo, 45);
            Assert.IsTrue(juego.EnDialogo, "el juez no llegó: " + c.Etapa);
            Time.timeScale = 1; yield return new WaitForSeconds(3f);
            Assert.AreEqual(23.5f, amb.hora, 0.1f, "el cepo se adelantó: el juez todavía está hablando");
            for (int i = 0; i < 6 && juego.EnDialogo; i++) { juego.Avanzar(); yield return null; }
            Assert.AreEqual(20, Partida.Monedas, "devuelve lo robado y paga la multa"); Assert.AreEqual(7f, amb.hora, 0.1f);
            Assert.IsTrue(Relacion.Con("isidro").Molesto);
        }
    }
}
