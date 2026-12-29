using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Argentina1860.Tests
{
    /// La charla con opciones: el filtro de lo que dice la IA, los datos de cada personaje y el recorrido.
    public class CharlaTests
    {
        static readonly string[] PROHIBIDAS = { "vos", "agencia" };

        [TestCase("Doce años, amigo. Empecé con dos barriles y una tabla, y dormía encima de la mercadería.", "Doce años. Empecé con dos barriles y una tabla, y dormía arriba de la mercadería.", true)]
        [TestCase("Pasan todos, patrón y peón, por este mostrador. Yo escucho, sirvo y no repito.", "Por este mostrador pasan todos, el patrón y el peón. Yo escucho, sirvo y no repito.", true)]
        [TestCase("Títulos no tengo, amigo. No, al sur del fortín no llega ni mi carreta.", "De títulos no entiendo. Al sur del fortín no llega ni mi carreta. Eso pregúnteselo al juez.", false)]
        [TestCase("Con la guerra vendo más y menos, y usted verá quién se lleva el trofeo.", "Con la guerra vendo más caro y vendo menos. Saque la cuenta y dígame quién gana.", false)]
        [TestCase("Yo vendo polvo, del Brasil y limpia.", "Yo no vendo polvo. Es del Brasil y limpia.", false)]
        [TestCase("Doce años. Empecé con dos barriles y una tabla, y vos dormía arriba de la mercadería.", "Doce años. Empecé con dos barriles y una tabla, y dormía arriba de la mercadería.", false)]
        [TestCase("Lleve yerba, a 12 pesos.", "Lleve yerba, a nueve pesos.", false)]
        [TestCase("", "Lleve yerba.", false)]
        public void El_filtro_descarta_lo_que_cambia_el_sentido(string dice, string idea, bool sirve) =>
            Assert.AreEqual(sirve, Voz.Sirve(dice, idea, PROHIBIDAS));

        [TestCase(1, "un")]
        [TestCase(9, "nueve")]
        [TestCase(21, "veintiún")]
        [TestCase(30, "treinta")]
        [TestCase(47, "cuarenta y siete")]
        [TestCase(120, "120")]
        public void Los_precios_se_dicen_en_palabras(int n, string t) => Assert.AreEqual(t, Voz.EnPalabras(n));

        [Test]
        public void Las_charlas_estan_completas()
        {
            var todas = Resources.LoadAll<CharlaPersonaje>("Charlas");
            Assert.IsNotEmpty(todas);
            var bienes = new Mercado(_ => { }).bienes.Select(b => b.id).ToArray();
            foreach (var c in todas)
            {
                Assert.AreEqual(c.name, c.id, "el archivo se tiene que llamar como el id");
                Assert.IsNotEmpty(c.saludos, c.id);
                Assert.IsNotEmpty(c.despedida, c.id);
                var ids = c.momentos.Select(m => m.id).ToList();
                CollectionAssert.AllItemsAreUnique(ids);
                foreach (var m in c.momentos)
                {
                    Assert.AreEqual(3, m.opciones.Length, $"{c.id}/{m.id}: van tres tonos, Despedirse se agrega solo");
                    foreach (var o in m.opciones)
                    {
                        Assert.IsNotEmpty(o.texto); Assert.IsNotEmpty(o.@base);
                        CollectionAssert.Contains(ids, o.sigue, $"{c.id}/{m.id}/{o.tono}: no existe el momento que sigue");
                        foreach (Match k in Regex.Matches(o.@base, @"\{(\w+)\}")) CollectionAssert.Contains(bienes, k.Groups[1].Value);
                        foreach (var p in c.prohibidas) Assert.IsFalse(Regex.IsMatch(o.@base, $@"\b{p}\b", RegexOptions.IgnoreCase), $"{c.id}/{m.id}: usa «{p}»");
                    }
                }
            }
        }

        class VozFalsa : IVozPersonaje
        {
            public string dice; public int pedidos;
            public bool Lista => true;
            public void Preparar() { }
            public Task<string> Decir(string s, IReadOnlyList<(string pedido, string respuesta)> e, string p) { pedidos++; return Task.FromResult(dice); }
        }

        [Test]
        public void Un_secreto_nunca_pasa_por_la_IA_y_el_enojo_corta_la_charla()
        {
            var antes = Voz.Motor;
            var falsa = new VozFalsa { dice = "El juez cobra de la Agencia." };
            var datos = ScriptableObject.CreateInstance<CharlaPersonaje>();
            try
            {
                Voz.Motor = falsa;
                datos.saludos = new[] { "Buenas." }; datos.despedida = "Vaya con Dios."; datos.despedidaMolesta = "Vaya nomás."; datos.prohibidas = PROHIBIDAS;
                datos.momentos = new[] { new CharlaPersonaje.Momento { id = "a", opciones = new[]
                {
                    new CharlaPersonaje.Opcion { texto = "¿Y el juez?", @base = "De eso no hablo.", sigue = "a", secreto = true },
                    new CharlaPersonaje.Opcion { texto = "¿Yerba?", @base = "Yerba hay, a {yerba} pesos.", sigue = "a", simpatia = 1 },
                    new CharlaPersonaje.Opcion { texto = "Ladrón.", @base = "Cuide lo que dice.", sigue = "a", enojo = 3, secreto = true },
                } } };
                var r = new Relacion();
                var c = new Charla(datos, r, id => 9);
                Assert.AreEqual("Buenas.", c.Dice);
                c.Elegir(0); c.Actualizar(2);
                Assert.AreEqual("De eso no hablo.", c.Dice);
                Assert.AreEqual(0, falsa.pedidos);
                c.Elegir(1); c.Actualizar(2);
                Assert.AreEqual("Yerba hay, a nueve pesos.", c.Dice, "lo que inventa la IA se descarta");
                Assert.AreEqual(1, falsa.pedidos);
                Assert.AreEqual(4, r.Simpatia);
                for (int i = 0; i < 3; i++) { c.Elegir(2); c.Actualizar(2); }
                Assert.AreEqual(Charla.Fase.SeDespide, c.Estado);
                StringAssert.EndsWith("Vaya nomás.", c.Dice);
                c.Cerrar();
                Assert.AreEqual(Charla.Fase.Terminada, c.Estado);
            }
            finally { Voz.Motor = antes; Object.DestroyImmediate(datos); }
        }
    }
}
