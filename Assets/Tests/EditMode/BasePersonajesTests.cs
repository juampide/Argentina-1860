using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Argentina1860.Tests
{
    /// La base de personajes: el catálogo está completo y los arquetipos se pueden vestir, teñir y modelar.
    public class BasePersonajesTests
    {
        [Test]
        public void El_catalogo_tiene_modelos_legibles_con_el_esqueleto_del_juego()
        {
            var cat = Resources.Load<BasePersonajes>("BasePersonajes");
            Assert.IsNotNull(cat, "falta Resources/BasePersonajes (menú Personajes → Base → 1)");
            Assert.AreEqual(16, cat.arquetipos.Length);
            foreach (var a in cat.arquetipos)
            {
                Assert.IsNotNull(a.modelo, a.nombre);
                Assert.AreEqual(a.materiales.Length, a.medias.Length, a.nombre);
                var piel = a.modelo.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name == "CC_Base_Body");
                Assert.AreEqual(51, piel.bones.Length, a.nombre + ": huesos");
                Assert.IsTrue(piel.sharedMesh.isReadable, a.nombre + ": la malla tiene que ser legible");
                Assert.Greater(piel.sharedMesh.blendShapeCount, 20, a.nombre + ": gestos de la cara");
                foreach (var smr in a.modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    Assert.Less(smr.sharedMesh.blendShapeCount, 40, a.nombre + " " + smr.name + ": trae expresiones que el juego no usa (ver ImportarPersonajes)");
            }
        }

        [Test]
        public void Las_fichas_con_rasgos_usan_un_arquetipo_de_la_base()
        {
            var cat = Resources.Load<BasePersonajes>("BasePersonajes");
            foreach (var g in AssetDatabase.FindAssets("t:FichaPersonaje", new[] { "Assets/Datos/Personajes" }))
            {
                var f = AssetDatabase.LoadAssetAtPath<FichaPersonaje>(AssetDatabase.GUIDToAssetPath(g));
                if (f.rasgos.usar) Assert.IsNotNull(cat.De(f.modeloBlender), f.name + ": tiene rasgos pero su modelo no es de la base");
            }
        }

        [Test]
        public void Cada_arquetipo_se_viste_con_rasgos_extremos_sin_romper_la_malla()
        {
            var cat = Resources.Load<BasePersonajes>("BasePersonajes");
            var creadas = new System.Collections.Generic.List<Mesh>();
            foreach (var a in cat.arquetipos)
            {
                var inst = Object.Instantiate(a.modelo);
                var r = new RasgosModelo { usar = true, contextura = 1, panza = 1, ancho = 1, mandibula = -1, menton = 1, mejillas = -1, pomulos = 1, nariz = 1, narizAncha = 1, cejas = 1, ojos = -1, boca = 1, labios = 1, barba = BarbaModelo.BarbaLarga, sombrero = SombreroModelo.Chambergo };
                VestirModelo.Aplicar(inst, a.modelo, r, m => { creadas.Add(m); return m; });
                foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    Assert.IsFalse(s.bones.Any(b => b == null), a.nombre + " " + s.name + ": hueso perdido");
                    Assert.IsFalse(s.sharedMesh.vertices.Any(v => float.IsNaN(v.x + v.y + v.z)), a.nombre + " " + s.name);
                    if (s.name == "CC_Base_Body") Assert.IsFalse(s.sharedMesh.normals.Any(n => float.IsNaN(n.x) || n.sqrMagnitude < 0.5f), a.nombre + ": normales");
                }
                if (!a.mujer) Assert.AreEqual(1, inst.GetComponentsInChildren<SkinnedMeshRenderer>().Count(s => s.name == "sombrero_propio"), a.nombre + ": un solo sombrero");
                Object.DestroyImmediate(inst);
            }
            foreach (var m in creadas) Object.DestroyImmediate(m);
        }
    }
}
