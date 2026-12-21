using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Argentina1860.Tests
{
    /// Leña y fuego en el pago de verdad: hachar en el monte y en tierra con dueño, juntar cardos y bosta, y armar
    /// un fogón propio que prende, se carga y se va gastando.
    public class LenaTests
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
            Time.timeScale = 1;
            Caballeriza.Reiniciar();
            Partida.Reiniciar();
        }

        static void Pararse(ControlJugador jug, Vector3 p, Vector3 mirar)
        {
            p.y = Terreno.Altura(p) + 0.1f;
            var d = mirar - p; d.y = 0;
            var cc = jug.GetComponent<CharacterController>();
            cc.enabled = false;
            jug.transform.SetPositionAndRotation(p, Quaternion.LookRotation(d.normalized));
            cc.enabled = true;
        }

        /// Un árbol (no ombú) con lugar libre al lado; con o sin dueño según el loteo. Devuelve el tronco y dónde pararse.
        static bool BuscarArbol(bool conDueno, out Vector3 tronco, out Vector3 parado)
        {
            tronco = parado = default;
            var t = Terrain.activeTerrain;
            var td = t.terrainData;
            var protos = td.treePrototypes;
            foreach (var ti in td.treeInstances)
            {
                var pre = protos[ti.prototypeIndex].prefab;
                var cap = pre.GetComponent<CapsuleCollider>();
                if (cap == null || pre.name == "ombu" || ti.heightScale < 0.8f) continue;
                var p = Vector3.Scale(ti.position, td.size) + t.transform.position;
                var lote = LoteoPago.Instancia?.LoteEn(p.x, -p.z);
                if (conDueno != (lote != null && !string.IsNullOrEmpty(lote.duenio))) continue;
                float r = cap.radius * ti.widthScale + 0.75f;
                foreach (var dir in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    var q = p + dir * r;
                    q.y = Terreno.Altura(q);
                    if (MapaPago.Bloqueado(q.x, -q.z) || Physics.CheckSphere(q + Vector3.up * 1f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    tronco = p; parado = q;
                    return true;
                }
            }
            return false;
        }

        [UnityTest]
        public IEnumerator Hachar_EnElMonte_DaLena()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            var jug = Object.FindAnyObjectByType<ControlJugador>();
            Assert.IsTrue(BuscarArbol(false, out var tronco, out var parado), "no hay ningún árbol sin dueño para hachar");
            Partida.Dar(Combustible.HACHA);
            Pararse(jug, parado, tronco);
            yield return null; yield return null;
            StringAssert.Contains("Hachar", Oficios.Instancia.AccionTexto ?? "(nada)");

            Time.timeScale = 3;
            Assert.IsTrue(Oficios.Instancia.Accionar());
            Assert.IsTrue(Oficios.Ocupado && jug.Bloqueado, "hachando no se camina");
            float t = 0;
            while (Oficios.Ocupado && t < 20) { t += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 1;
            Assert.IsFalse(Oficios.Ocupado, "no terminó de hachar");
            Assert.Greater(Partida.Cantidad(Combustible.LENA), 0, "no dio leña");
            Assert.Greater(Partida.Xp(Partida.HACHA), 0);
            Assert.Greater(Partida.Cansancio, 0, "hachar cansa");
        }

        [UnityTest]
        /// Por ahora se hacha en cualquier lado, también en tierra con dueño (cuando haya dueños y persecución, puede ser robo).
        public IEnumerator Hachar_ArbolConDueno_TambienSePuede()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            var jug = Object.FindAnyObjectByType<ControlJugador>();
            if (!BuscarArbol(true, out var tronco, out var parado)) Assert.Ignore("el loteo no tiene árboles en tierra con dueño");
            Partida.Dar(Combustible.HACHA);
            Pararse(jug, parado, tronco);
            yield return null; yield return null;
            StringAssert.Contains("Hachar", Oficios.Instancia.AccionTexto ?? "(nada)");
            Assert.IsTrue(Oficios.Instancia.Accionar(), "no deja hachar en tierra con dueño");
        }

        [UnityTest]
        public IEnumerator Cardales_SeJuntanYVuelvenAlOtroDia()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            var jug = Object.FindAnyObjectByType<ControlJugador>();
            var c = Cardales.Instancia;
            Assert.IsNotNull(c, "el pago no tiene cardales");
            Assert.Greater(c.Matas.Count, 200, "muy pocas matas de cardo y bosta");

            var m = c.Matas[0];
            Pararse(jug, m.pos + Vector3.right * 1.2f, m.pos);
            yield return new WaitForSeconds(0.6f);   // se arman las matas cercanas
            Assert.Greater(c.transform.childCount, 2, "no se ve ninguna mata cerca del jugador");
            StringAssert.Contains("Juntar", Oficios.Instancia.AccionTexto ?? "(nada)");
            Assert.IsTrue(Oficios.Instancia.Accionar());
            float t = 0;
            while (Oficios.Ocupado && t < 10) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.Greater(Partida.Cantidad("cardo") + Partida.Cantidad("bosta"), 0, "no juntó nada");
            Assert.IsTrue(Partida.Agotado(Cardales.Clave(0)), "la mata juntada tendría que desaparecer");
            Partida.Horas += Cardales.HORAS_PARA_VOLVER + 1;
            Assert.IsFalse(Partida.Agotado(Cardales.Clave(0)), "al otro día vuelve");
        }

        [UnityTest]
        public IEnumerator FogonPropio_PrendeSeCargaYSeGasta()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            var jug = Object.FindAnyObjectByType<ControlJugador>();
            Partida.Dar(Combustible.YESQUERO);
            Partida.Dar(Combustible.LENA);
            Partida.Dar("cardo", 2);
            Partida.Dar("bosta");

            // en el campo abierto, junto a algún cardal (con lugar adelante para el fogón)
            bool armado = false;
            string porQue = "";
            foreach (var m in Cardales.Instancia.Matas)
            {
                Pararse(jug, m.pos + Vector3.left * 3, m.pos + Vector3.left * 10);
                yield return null;
                if (armado = Oficios.Instancia.ArmarFogon(out porQue)) break;
            }
            Assert.IsTrue(armado, "no se pudo armar el fogón en ningún lado: " + porQue);
            Assert.AreEqual(0, Partida.Cantidad("cardo"), "para prender se usan primero los cardos");
            Assert.AreEqual(0, Partida.Cantidad("bosta"));
            Assert.AreEqual(1, Partida.Cantidad(Combustible.LENA), "la leña se guarda");
            Assert.AreEqual(1, Partida.Cantidad(Combustible.YESQUERO), "el yesquero no se gasta");

            Fogon f = null;
            foreach (var x in Object.FindObjectsByType<Fogon>()) if (x.Propio) f = x;
            Assert.IsNotNull(f);
            Assert.IsFalse(Oficios.Instancia.ArmarFogon(out _), "no se arma otro fogón pegado al primero");

            Time.timeScale = 5;
            float t = 0;
            while (f.Fuego < 0.6f && t < 15) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.GreaterOrEqual(f.Fuego, 0.6f, "el fogón no levantó llama");
            StringAssert.Contains("Fogón", Oficios.Instancia.AccionTexto ?? "(nada)");

            float antes = f.Reserva;
            Assert.IsTrue(Combustible.Echar(f, Catalogo.Buscar(Combustible.LENA)));
            Assert.AreEqual(antes + 2, f.Reserva, 0.05f, "echarle un atado de leña suma dos horas");
            antes = f.Reserva;
            yield return new WaitForSeconds(3);
            Time.timeScale = 1;
            Assert.Less(f.Reserva, antes, "la leña se va gastando");
        }
    }
}
