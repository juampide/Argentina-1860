using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Pone las texturas nuevas en los materiales del mundo (color propio, relieve y mapa de oclusión, rugosidad y metal), en las capas del terreno,
    /// y arma las referencias a los árboles, los pastos y la pulpería vestida. Cambia materiales y datos; no toca ninguna escena. Se puede correr de nuevo.
    /// </summary>
    static class MundoNuevo
    {
        const string TEX = "Assets/Texturas/Mundo/", PH = "Assets/Texturas/Terceros/PolyHaven/", MAT = "Assets/Arte/Materiales/";

        static Texture2D Tex(string ruta, bool normal = false, bool lineal = false, int max = 1024)
        {
            if (string.IsNullOrEmpty(ruta)) return null;
            if (!(AssetImporter.GetAtPath(ruta) is TextureImporter ti)) { Debug.LogError("[Mundo] Falta " + ruta); return null; }
            bool srgb = !normal && !lineal; var tipo = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != tipo || ti.sRGBTexture != srgb || ti.maxTextureSize != max || ti.anisoLevel != 8 || ti.wrapMode != TextureWrapMode.Repeat)
            {
                ti.textureType = tipo; ti.sRGBTexture = srgb; ti.maxTextureSize = max; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        /// clave, archivo del material, color propio, juego de Poly Haven (relieve y arm), tono, relieve, brillo, suciedad, grietas, barro al pie, metal
        static void M(string clave, string archivo, string color, string juego, string tono = "#ffffff", float luz = 1, float relieve = 1, float brillo = 0.6f, float suciedad = 0.5f, float grietas = 0, float pie = 0, float metal = 0, float xray = -1, float moja = -1)
        {
            var mm = MaterialesMundo.Instancia; var m = mm.Buscar(clave);
            if (m == null)
            {
                m = new Material(Shader.Find("Argentina/Mundo")); AssetDatabase.CreateAsset(m, MAT + archivo + ".mat");
                mm.materiales.Add(new MaterialesMundo.Entrada { nombre = clave, material = m }); mm.Invalidar(); EditorUtility.SetDirty(mm);
            }
            if (color != null) m.SetTexture("_BaseMap", Tex(color.Contains("/") ? color : TEX + color + "_color.jpg"));
            if (juego != null)
            {
                m.SetTexture("_BumpMap", Tex($"{PH}{juego}/{juego}_relieve.jpg", true)); m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_ArmMap", Tex($"{PH}{juego}/{juego}_arm.jpg", lineal: true)); m.EnableKeyword("_ARMMAP");
            }
            var c = Conv.Hex(tono) * luz; c.a = 1; m.SetColor("_BaseColor", c);
            m.SetFloat("_BumpScale", relieve); m.SetFloat("_Smoothness", brillo); m.SetFloat("_Suciedad", suciedad); m.SetFloat("_Grietas", grietas); m.SetFloat("_Pie", pie); m.SetFloat("_Metallic", metal);
            if (xray >= 0) m.SetFloat("_Xray", xray);
            if (moja >= 0) m.SetFloat("_Absorbe", moja);
            EditorUtility.SetDirty(m);
        }

        static void Capa(string n, string color, string relieve, float tam, float fuerza)
        {
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/Mundo/Pago/Capas/{n}.terrainlayer");
            l.diffuseTexture = Tex(TEX + color + "_color.jpg", max: 2048); l.normalMapTexture = Tex(TEX + relieve + "_relieve.jpg", true, max: 2048);
            l.diffuseRemapMin = Vector4.zero; l.diffuseRemapMax = Vector4.one; l.tileSize = new Vector2(tam, tam); l.normalScale = fuerza; l.smoothness = 0.05f;
            EditorUtility.SetDirty(l);
        }

        [MenuItem("Argentina 1860/Muestras/Aplicar el arte nuevo (materiales y datos)")]
        static void Aplicar()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Mundo] Salí de Play primero."); return; }
            // construcciones
            M("adobe", "Adobe", "adobe", "rough_plaster_broken", luz: 1.1f, relieve: 1.1f, grietas: 0.15f, pie: 0.8f);
            M("adobe_crudo", "AdobeCrudo", "adobe_crudo", "rough_plaster_brick_02", relieve: 1.3f, pie: 0.8f);
            M("blanco", "Encalado", null, null, "#f4ecdc", 1, 1, 0, 0.55f, 0.1f, 1);
            M("paja", "Paja", "paja", "thatch_roof_angled", relieve: 1.5f, brillo: 0.4f, suciedad: 0.4f);
            M("teja", "Teja", "teja", "clay_roof_tiles_02", relieve: 0.6f, suciedad: 0.6f);
            M("madera", "Madera", "palo", "rough_wood", relieve: 1.2f, suciedad: 0.4f);
            M("vara", "Vara", "palo", "rough_wood", "#d8c4a4", 1.05f, 1.2f, suciedad: 0.4f);
            M("cerco", "Cerco", "palo", "rough_wood", "#d6d0c4", 1.05f, 1.3f, suciedad: 0.5f, xray: 1);
            M("tabla", "Tabla", "tabla", "old_planks_02", relieve: 1.1f, suciedad: 0.45f);
            M("postigo", "Postigo", PH + "weathered_planks/weathered_planks_color.jpg", "weathered_planks", "#b9ab94", suciedad: 0.4f);
            M("oscuro", "Oscuro", PH + "weathered_planks/weathered_planks_color.jpg", "weathered_planks", "#4a3a2c", suciedad: 0.4f);
            M("piedra", "Piedra", PH + "old_stone_wall/old_stone_wall_color.jpg", "old_stone_wall", "#e8dfd0", relieve: 0.8f, suciedad: 0.5f);
            M("hierro", "Hierro", null, null, "#4a443e", relieve: 1, brillo: 0.36f, suciedad: 0.8f, metal: 0.75f);
            M("ladrillo_piso", "LadrilloPiso", "ladrillo_piso", "double_brick_floor", relieve: 1, suciedad: 0.6f);
            M("fibra", "Fibra", TEX + "fibra_neutra.jpg", "rough_wood", relieve: 1, suciedad: 0.45f);
            M("lisa", "Lisa", TEX + "lisa_neutra.jpg", "dirt", relieve: 0.35f, brillo: 0.4f, suciedad: 0.45f);
            M("cuero", "Cuero", TEX + "lisa_neutra.jpg", "rough_plaster_broken", luz: 1.1f, relieve: 0.35f, brillo: 0.9f, suciedad: 0.7f);
            {
                var mm = MaterialesMundo.Instancia; var ll = mm.Buscar("llama_viva"); var sh = Resources.Load<Shader>("Shaders/Llama");
                if (ll == null) { ll = new Material(sh); AssetDatabase.CreateAsset(ll, MAT + "LlamaViva.mat"); mm.materiales.Add(new MaterialesMundo.Entrada { nombre = "llama_viva", material = ll }); mm.Invalidar(); EditorUtility.SetDirty(mm); }
            }
            // ciudad
            M("revoque", "Ciudad/Revoque", null, "worn_plaster_wall", relieve: 0.7f, suciedad: 0.45f, pie: 0.55f);
            M("ladrillo", "Ciudad/Ladrillo", PH + "medieval_red_brick/medieval_red_brick_color.jpg", "medieval_red_brick", suciedad: 0.6f, pie: 0.6f);
            M("vereda", "Ciudad/Vereda", "ladrillo_piso", "double_brick_floor", "#e6dccc", suciedad: 0.7f);
            M("calle", "Ciudad/Calle", "empedrado", "cobblestone_large_01", luz: 1.7f, relieve: 1.2f, brillo: 0.45f, suciedad: 0.7f, moja: 0.8f);
            M("patio", "Ciudad/Patio", "tierra", "dirt", "#fff4e4", 1.9f, 1, brillo: 0.08f, suciedad: 0.4f, moja: 1);
            M("suelo_ciudad", "Ciudad/Suelo", "camino", "dirt", "#e8d6be", 1.35f, 1.6f, brillo: 0.08f, suciedad: 0.7f, moja: 1);
            foreach (var n in new[] { "patio" }) { var m = MaterialesMundo.Instancia.Buscar(n); m.SetTextureScale("_BaseMap", new Vector2(1.7f, 1.7f)); }
            M("sillar", "Ciudad/Sillar", PH + "old_stone_wall/old_stone_wall_color.jpg", "old_stone_wall", "#f0e8d8", 1.35f, 0.8f, 0.6f, 0.4f);
            M("travertino", "Ciudad/Travertino", null, "worn_plaster_wall", "#efe6d2", 1, 0.5f, 0.6f, 0.6f);
            // caminos
            M("camino", "Camino", "camino", "dirt", relieve: 1.3f, brillo: 0.1f, suciedad: 0.5f, moja: 1);
            M("huella", "Huella", "camino", "brown_mud_02", "#d2c0aa", relieve: 1.4f, brillo: 0.15f, suciedad: 0.5f, moja: 1);
            M("barro", "Barro", "tierra", "brown_mud_02", "#9c8468", relieve: 1.5f, brillo: 1, suciedad: 0.5f, moja: 1);

            Capa("Pasto verde", "pasto_verde", "pasto_verde", 5, 1.2f); Capa("Pasto seco", "pasto_seco", "pasto_seco", 5, 1.2f); Capa("Tierra", "tierra", "tierra", 4.5f, 1.3f);
            Datos();
            AssetDatabase.SaveAssets(); Paleta.Vaciar();
            Debug.Log("[Mundo] Arte nuevo aplicado.");
        }

        static void Datos()
        {
            const string R = "Assets/Resources/ReferenciasMundo.asset", DIR = MuestraRinconPulperia.DIR;
            var pre = AssetDatabase.LoadAssetAtPath<GameObject>(DIR + "/RinconPulperia.prefab"); var rin = pre.GetComponent<RinconPulperia>();
            var a = AssetDatabase.LoadAssetAtPath<BosqueDatos>(DIR + "/ArbolesMuestra.asset");
            // matas nuevas en vez de los pastos de antes: corta, media, seca, alta y dos yuyos
            var l = new List<PastoTipo>();
            void P(string n, int t, float dens, float verde, float seco, float e0, float e1)
            {
                var q = rin.tipos[t];
                l.Add(new PastoTipo { nombre = n, densidad = dens, verde = verde, seco = seco, escMin = e0, escMax = e1, partes = new[] { new BosqueParte { malla = q.malla, materiales = q.materiales, matriz = q.matriz } } });
            }
            P("Mata corta", 0, 2.2f, 1, 0.6f, 0.9f, 1.5f); P("Mata media", 1, 1.3f, 1, 0.7f, 0.9f, 1.5f); P("Mata seca", 2, 1.3f, 0.35f, 1, 0.9f, 1.5f); P("Mata alta", 3, 0.3f, 0.5f, 1, 0.9f, 1.4f);
            for (int t = 4; t < rin.tipos.Length; t++) { bool s = rin.tipos[t].malla.name.Contains("sorrel"); P("Yuyo " + t, t, 0.03f, 1, 0.5f, s ? 3 : 1, s ? 5 : 1.8f); }
            a.pastos = l.ToArray(); EditorUtility.SetDirty(a);

            var r = AssetDatabase.LoadAssetAtPath<ReferenciasMundo>(R);
            if (r == null) { r = ScriptableObject.CreateInstance<ReferenciasMundo>(); AssetDatabase.CreateAsset(r, R); }
            r.arboles = a; r.pulperia = pre; EditorUtility.SetDirty(r);
        }
    }
}
