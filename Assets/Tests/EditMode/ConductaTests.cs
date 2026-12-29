using NUnit.Framework;
using UnityEngine;

namespace Argentina1860.Tests
{
    /// Lo que perciben la gente y los animales, y las rutinas de cada personaje.
    public class ConductaTests
    {
        [Test]
        public void AgachadoOQuietoAsustaMenosQueCorriendo()
        {
            float camina = Presencia.Factor(3f, 0f, false, false);
            Assert.Less(Presencia.Factor(1.5f, 0f, true, false), camina);
            Assert.Less(Presencia.Factor(0f, 12f, false, false), camina);
            Assert.Greater(Presencia.Factor(8f, 0f, false, false), camina);
            Assert.Greater(Presencia.Factor(12f, 0f, false, true), Presencia.Factor(8f, 0f, false, false));
        }

        [Test]
        public void LosSucesosSeNumeranYUnaHeridaSeEnteraDeMasLejosQueUnAmago()
        {
            int antes = Sucesos.Ultimo;
            Sucesos.Avisar(TipoSuceso.Herida, Vector3.zero, Vector3.one);
            Assert.AreEqual(antes + 1, Sucesos.Ultimo);
            Assert.AreEqual(Sucesos.Ultimo, Sucesos.Lista[Sucesos.Lista.Count - 1].id);
            Assert.Greater(Sucesos.Alcance(TipoSuceso.Herida), Sucesos.Alcance(TipoSuceso.Amago));
            Sucesos.Lista.Clear();
        }

        [TestCase("fermin")] [TestCase("celestino")] [TestCase("mercedes")] [TestCase("carmen")] [TestCase("anacleto")] [TestCase("nicasio")] [TestCase("casiana")]
        [TestCase("wenceslao")] [TestCase("obregon")] [TestCase("cipriano")] [TestCase("juana")] [TestCase("lorenzo")] [TestCase("remigio")] [TestCase("isidro")]
        public void CadaPersonajeDelPagoTieneSuRutina(string id)
        {
            var r = Rutina.De(id);
            Assert.AreNotSame(Rutina.De("nadie"), r, "usa la rutina común");
            Assert.Greater(r.radio, 0f); Assert.IsNotEmpty(r.saludos);
            float suma = 0; foreach (var a in r.dia) { Assert.GreaterOrEqual(a.peso, 0f); suma += a.peso; }
            Assert.Greater(suma, 0f);
        }

        [Test]
        public void ElPulperoNoSeAlejaDelMostrador() { var r = Rutina.De("isidro"); Assert.IsTrue(r.puesto); Assert.LessOrEqual(r.radio, 5f); }

        [Test]
        public void LaPulperiaAbreDeDiaYCierraDeNoche()
        {
            var r = Rutina.De("isidro");
            foreach (var h in new[] { 7f, 12f, 20.5f }) Assert.IsTrue(r.Abierto(h), "a las " + h);
            foreach (var h in new[] { 21.5f, 0f, 5f }) Assert.IsFalse(r.Abierto(h), "a las " + h);
        }
    }
}
