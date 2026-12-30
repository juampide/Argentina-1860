using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Argentina1860.Tests
{
    /// Al pasar de un mundo al otro, el anterior no tiene que quedar en memoria.
    public class MemoriaTests
    {
        [SetUp] public void Preparar() { Caballeriza.Reiniciar(); }
        [TearDown] public void Limpiar() { Caballeriza.Reiniciar(); }

        static void LaGenteTieneSusMallas(string donde)
        {
            var pieles = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>().Where(s => s.gameObject.scene.IsValid()).ToArray();
            Assert.Greater(pieles.Length, 20, donde + ": no hay gente");
            var rotas = pieles.Where(s => s.sharedMesh == null).Select(s => s.transform.root.name + "/" + s.name).Distinct().ToArray();
            Assert.IsEmpty(rotas, donde + ": gente sin malla");
        }

        [UnityTest]
        public IEnumerator Al_viajar_se_suelta_el_mundo_anterior_y_la_gente_queda_entera()
        {
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            LaGenteTieneSusMallas("pago");
            yield return EscenasTests.Cargar(CambioDeMundo.CIUDAD);
            LaGenteTieneSusMallas("ciudad");
            Assert.AreEqual(0, MemoriaPersonajes.Soltar(), "quedaron mallas del pago sin soltar");
            yield return EscenasTests.Cargar(CambioDeMundo.PAGO);
            LaGenteTieneSusMallas("pago, a la vuelta");
            Assert.AreEqual(0, MemoriaPersonajes.Soltar(), "quedaron mallas de la ciudad sin soltar");
            Assert.IsTrue(ReferenceEquals(Ciudad.Instancia, null), "la ciudad sigue agarrada");
        }
    }
}
