using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Argentina1860.Tests
{
    /// Changas a jornal en el pago de verdad: Anselmo da la siega, se siega el trigal tarea por tarea y se cobra;
    /// la zanja se cava y, si se deja antes, se cobra la parte de lo hecho.
    public class ChangasTests
    {
        [SetUp]
        public void Preparar()
        {
            Caballeriza.Reiniciar();
            Partida.Reiniciar();
            Catalogo.Olvidar();
            ControlJugador.EntradaPrueba = null;
        }

        [TearDown]
        public void Limpiar()
        {
            Oficios.Instancia?.Terminar();
            Changas.Instancia?.Cobrar();
            Time.timeScale = 1;
            Caballeriza.Reiniciar();
            Partida.Reiniciar();
        }

        static void Pararse(ControlJugador jug, Vector3 p, Vector3 mirar)
        {
            p.y = Terreno.Altura(p) + 0.3f;
            var d = mirar - p; d.y = 0;
            var cc = jug.GetComponent<CharacterController>();
            cc.enabled = false;
            jug.transform.SetPositionAndRotation(p, Quaternion.LookRotation(d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward));
            cc.enabled = true;
        }

        /// Pasa todas las líneas del diálogo abierto.
        static IEnumerator PasarDialogo(JuegoPago juego)
        {
            int n = 0;
            while (juego.EnDialogo && n++ < 20) { juego.Avanzar(); yield return null; }
        }

        /// Va a la estaca y hace la próxima tarea con F, hasta que se llene la barra.
        static IEnumerator HacerTarea(ControlJugador jug, string accion)
        {
            Assert.IsTrue(Changas.Instancia.ProximaTarea(out var p), "no hay próxima tarea");
            Pararse(jug, p + Vector3.right * 0.8f, p);
            yield return null; yield return null;
            StringAssert.Contains(accion, Oficios.Instancia.AccionTexto ?? "(nada)");
            Assert.IsTrue(Oficios.Instancia.Accionar());
            Assert.IsTrue(Oficios.Ocupado && jug.Bloqueado, "trabajando no se camina");
            float t = 0;
            while (Oficios.Ocupado && t < 15) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsFalse(Oficios.Ocupado, "no terminó la tarea");
        }

        [UnityTest]
        public IEnumerator Siega_AnselmoLaDaSeSiegaYSeCobra()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            var jug = Object.FindAnyObjectByType<ControlJugador>();
            var juego = Object.FindAnyObjectByType<JuegoPago>();
            var ch = Changas.Instancia;
            Assert.IsNotNull(ch, "el pago no tiene changas");
            Assert.IsNotNull(ch.Trigal, "no hay trigal maduro para segar");
            var siega = Changas.Buscar("siega");
            Assert.IsNotNull(siega, "falta la ficha de la siega");

            // hablar con Anselmo y elegir la siega en el panel
            var anselmo = Object.FindObjectsByType<NPC>().First(n => n.Ficha != null && n.Ficha.id == siega.patron.id);
            juego.Hablar(anselmo);
            yield return PasarDialogo(juego);
            Assert.IsTrue(Changas.PanelAbierto, "Anselmo no ofrece elegir trabajo");
            Assert.IsTrue(ch.Elegir(siega));
            yield return PasarDialogo(juego);
            Assert.AreEqual(siega, Changas.Activa);
            Assert.AreEqual(3, Partida.Nivel(siega.habilidad), "el Gallego es labrador: la siega ya la sabe");

            Time.timeScale = 5;
            int antes = ch.Trigal.Segados.Count;
            for (int i = 0; i < siega.tareas; i++) yield return HacerTarea(jug, "Segar");
            Time.timeScale = 1;
            Assert.AreEqual(antes + siega.tareas, ch.Trigal.Segados.Count, "cada tarea siega un pedazo del trigal");
            // dos siegas seguidas en el mismo cuadro no dejan una copia vieja del trigo tapando lo segado
            ch.TareaHecha();   // ya terminado: no hace nada
            var raiz = ch.Trigal.transform.Find(ProceduralBase.NOMBRE_GENERADO);
            var activos = raiz.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name).ToList();
            Assert.AreEqual(activos.Count, activos.Distinct().Count(), "quedaron cuadros del trigal repetidos");
            Assert.IsTrue(Changas.Terminada);
            Assert.IsFalse(ch.ProximaTarea(out _));
            Assert.Greater(Partida.Cansancio, 0, "segar cansa");

            // cobrar
            int paga = siega.Paga(Partida.Nivel(siega.habilidad));
            juego.Hablar(anselmo);
            yield return PasarDialogo(juego);
            Assert.AreEqual(paga, Partida.Monedas, "no pagó el jornal");
            Assert.IsNull(Changas.Activa);
            Assert.IsFalse(ch.SePuede(siega, out _), "la siega es una vez por día");
            Partida.Horas += siega.horasParaVolver + 1;
            Assert.IsTrue(ch.SePuede(siega, out var porQue), "al otro día hay más trigo: " + porQue);
        }

        [UnityTest]
        public IEnumerator Zanjeo_SeCavaYSiSeDejaSeCobraLoHecho()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            var jug = Object.FindAnyObjectByType<ControlJugador>();
            var ch = Changas.Instancia;
            Assert.IsTrue(ch.HayZanja, "no se encontró lugar para la zanja cerca de la estancia");
            var zanja = Changas.Buscar("zanjeo");
            Assert.IsNotNull(zanja, "falta la ficha del zanjeo");
            Assert.IsTrue(ch.Empezar(zanja));

            Time.timeScale = 5;
            yield return HacerTarea(jug, "Cavar");
            yield return HacerTarea(jug, "Cavar");
            Time.timeScale = 1;
            Assert.AreEqual(2, Changas.ZanjaTramos);
            Assert.AreEqual(2, Changas.Hechas);

            int paga = ch.Dejar();
            Assert.AreEqual(zanja.PagaParcial(2, Partida.Nivel(zanja.habilidad)), paga);
            Assert.AreEqual(paga, Partida.Monedas);
            Assert.IsNull(Changas.Activa);
            Assert.AreEqual(2, Changas.ZanjaTramos, "lo cavado queda cavado");
        }
    }
}
