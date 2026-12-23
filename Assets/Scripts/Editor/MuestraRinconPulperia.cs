using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Arma la muestra de arte de la pulpería: materiales, prefab y una escena propia (copia del pago con el prefab puesto).
    /// No guarda ni cambia Pago.unity. Se puede volver a correr: rehace la muestra desde cero.
    /// </summary>
    static class MuestraRinconPulperia
    {
        internal const string DIR = "Assets/Muestras/RinconPulperia", PAGO = "Assets/Escenas/Pago.unity", ESCENA = DIR + "/RinconPulperia.unity";
        const float SUELO = 0f, VEREDA = 0.052f;

        [Serializable] class PuntoMata { public float x = 0, z = 0, pie = 0, a = 0; }
        [Serializable] class Puntos { public PuntoMata[] matas = null; }

        internal static Texture2D Tex(string ruta, bool normal = false, bool lineal = false, int max = 2048)
        {
            if (!File.Exists(ruta)) return null;
            if (AssetImporter.GetAtPath(ruta) is TextureImporter ti)
            {
                var tipo = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool srgb = !normal && !lineal;
                if (ti.textureType != tipo || ti.sRGBTexture != srgb || ti.maxTextureSize != max || ti.anisoLevel != 8)
                {
                    ti.textureType = tipo; ti.sRGBTexture = srgb; ti.maxTextureSize = max; ti.anisoLevel = 8; ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        internal static Material Guardar(Material m, string nombre)
        {
            Directory.CreateDirectory(DIR + "/Materiales");
            var ruta = $"{DIR}/Materiales/{nombre}.mat";
            var viejo = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            m.name = nombre; m.enableInstancing = true;
            if (viejo == null) { AssetDatabase.CreateAsset(m, ruta); return m; }
            EditorUtility.CopySerialized(m, viejo); EditorUtility.SetDirty(viejo);
            return viejo;
        }

        internal static Material Mundo(string nombre, Texture2D color, Texture2D relieve, float suciedad = 0.35f, float brillo = 0.08f, string tono = "#ffffff", float escala = 1, float luz = 1)
        {
            var m = new Material(Shader.Find("Argentina/Mundo"));
            m.SetTexture("_BaseMap", color);
            m.SetTextureScale("_BaseMap", Vector2.one * escala);
            if (relieve != null) { m.SetTexture("_BumpMap", relieve); m.SetFloat("_BumpScale", 1); m.EnableKeyword("_NORMALMAP"); }
            { var c = Conv.Hex(tono) * luz; c.a = 1; m.SetColor("_BaseColor", c); } m.SetFloat("_Suciedad", suciedad); m.SetFloat("_Smoothness", brillo); m.SetFloat("_Cull", 0);
            return Guardar(m, nombre);
        }

        static Dictionary<string, Material> Materiales()
        {
            const string T = DIR + "/Texturas/", A = "Assets/Texturas/Terceros/ambientCG/";
            Material Propio(string n, int max, float suc, float br = 0.08f) => Mundo(n, Tex(T + n + "_color.png", max: max), Tex(T + n + "_relieve.png", true, max: max), suc, br);
            Material Amb(string n, string a, string tono, float suc = 0.6f, float esc = 1, float luz = 1) => Mundo(n, Tex($"{A}{a}/{a}_2K-JPG_Color.jpg"), Tex($"{A}{a}/{a}_2K-JPG_NormalGL.jpg", true), suc, 0.08f, tono, esc, luz);
            Material Liso(string n, string tono, float br) => Mundo(n, null, null, 0.5f, br, tono);
            var d = new Dictionary<string, Material>
            {
                ["pared_frente"] = Propio("pared_frente", 4096, 0.2f), ["pared_lateral"] = Propio("pared_lateral", 2048, 0.2f), ["fronton"] = Propio("fronton", 4096, 0.2f),
                ["azotea"] = Propio("azotea", 4096, 0.3f), ["vereda"] = Propio("vereda", 4096, 0.3f), ["tejas"] = Propio("tejas", 1024, 0.35f), ["cuero"] = Propio("cuero", 1024, 0.3f, 0.2f),
                ["ladrillo"] = Mundo("ladrillo", Tex(T + "ladrillo_color.jpg"), Tex(T + "ladrillo_relieve.jpg", true), 0.6f, 0.05f, "#e6d6c6"),
                ["revoque"] = Amb("revoque", "Plaster007", "#d8cdb8", 0.7f), ["madera"] = Amb("madera", "Planks037A", "#cbbba6", 0.5f, 1, 1.9f), ["madera_corte"] = Amb("madera_corte", "Planks037A", "#f0d2a0", 0.3f, 0.5f, 2.6f),
                ["corteza"] = Amb("corteza", "WoodSiding005", "#c4b8a4", 0.5f, 1, 1.9f), ["arpillera"] = Amb("arpillera", "Fabric030", "#d2b68a", 0.4f, 2, 1.8f),
                ["barro_cocido"] = Mundo("barro_cocido", Tex(T + "tejas_color.png", max: 1024), null, 0.4f, 0.08f, "#ffffff", 0.12f),
                ["hierro"] = Liso("hierro", "#35302a", 0.35f), ["hollin"] = Liso("hollin", "#14110e", 0), ["soga"] = Liso("soga", "#a08a5e", 0),
                ["charque"] = Liso("charque", "#5a2218", 0.3f), ["agua"] = Liso("agua", "#2c332c", 0.9f),
                ["pared_interior"] = Propio("pared_interior", 2048, 0.15f), ["piso_tablas"] = Mundo("piso_tablas", Tex(T + "piso_tablas_color.png", max: 4096), Tex(T + "piso_tablas_relieve.png", true, max: 4096), 0.15f, 0.18f, "#fff0dc", 1, 1.75f),
                ["tabla"] = Mundo("tabla", Tex(T + "tabla_color.jpg"), Tex(T + "tabla_relieve.jpg", true), 0.3f, 0.15f, "#fff0dc", 1, 1.7f),
                ["tabla_oscura"] = Mundo("tabla_oscura", Tex(T + "tabla_oscura_color.jpg"), Tex(T + "tabla_oscura_relieve.jpg", true), 0.3f, 0.2f, "#e8c8a8", 1, 1.15f),
                ["mercaderia"] = Mundo("mercaderia", Tex(T + "mercaderia_color.png"), null, 0.2f, 0.05f, luz: 1.35f), ["vidriado"] = Mundo("vidriado", Tex(T + "mercaderia_color.png"), null, 0.1f, 0.65f, luz: 1.35f),
            };
            // suelo del patio: material de URP con transparencia en los bordes, para que asome el pasto de abajo
            var p = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            p.SetTexture("_BaseMap", Tex(T + "patio_color.png", max: 4096));
            p.SetTexture("_BumpMap", Tex(T + "patio_relieve.png", true, max: 4096)); p.EnableKeyword("_NORMALMAP");
            p.SetTexture("_MetallicGlossMap", Tex(T + "patio_brillo.png", lineal: true)); p.EnableKeyword("_METALLICSPECGLOSSMAP"); p.SetFloat("_Smoothness", 1);
            p.SetFloat("_Surface", 1); p.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); p.SetOverrideTag("RenderType", "Transparent");
            p.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); p.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            p.SetFloat("_SrcBlendAlpha", 1); p.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            p.SetFloat("_ZWrite", 0); p.SetFloat("_BlendModePreserveSpecular", 0); p.renderQueue = 2990;
            p.SetShaderPassEnabled("DepthOnly", false); p.SetShaderPassEnabled("ShadowCaster", false);
            d["patio"] = Guardar(p, "patio");
            var v = new Material(Shader.Find("Universal Render Pipeline/Lit"));   // vidrio de la vitrina: casi invisible, con reflejo
            v.SetColor("_BaseColor", new Color(0.75f, 0.8f, 0.76f, 0.13f)); v.SetFloat("_Smoothness", 0.92f);
            v.SetFloat("_Surface", 1); v.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); v.SetOverrideTag("RenderType", "Transparent");
            v.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); v.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); v.SetFloat("_ZWrite", 0); v.SetFloat("_BlendModePreserveSpecular", 0); v.renderQueue = 3000;
            v.SetShaderPassEnabled("DepthOnly", false); v.SetShaderPassEnabled("ShadowCaster", false);
            d["vidrio"] = Guardar(v, "vidrio");
            var h = new Material(Shader.Find("Argentina/ArbolViento"));   // hojas de las matas: de dos caras, se mecen con el viento
            h.SetTexture("_BaseMap", Tex(T + "mata_color.png", max: 256)); h.SetColor("_BaseColor", new Color(1.55f, 1.6f, 1.45f, 1)); h.SetFloat("_AlphaClip", 0); h.SetFloat("_Cull", 0); h.SetFloat("_Mece", 0); h.SetFloat("_Hierba", 1); h.SetFloat("_Tiembla", 0); h.SetFloat("_Brillo", 0.05f); h.SetFloat("_Translucidez", 0.35f);
            d["mata"] = Guardar(h, "mata");
            return d;
        }

        /// Instancia un .obj propio con los materiales del juego que tienen el mismo nombre que en el archivo.
        internal static GameObject Modelo(string nombre, Transform padre, Dictionary<string, Material> mats, bool sombra = true)
        {
            var ruta = $"{DIR}/Modelos/{nombre}.obj";
            if (AssetImporter.GetAtPath(ruta) is ModelImporter mi && (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription || mi.importTangents != ModelImporterTangents.CalculateMikk))
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.SaveAndReimport();
            }
            var malla = AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Mesh>().First();
            var usa = AssetDatabase.LoadAssetAtPath<GameObject>(ruta).GetComponentInChildren<MeshRenderer>().sharedMaterials.Select(q => mats[q.name]).ToArray();
            if (usa.Length != malla.subMeshCount) Debug.LogWarning($"[Muestra] {nombre}: {usa.Length} materiales y {malla.subMeshCount} partes.");
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.AddComponent<MeshFilter>().sharedMesh = malla;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = usa;
            r.shadowCastingMode = sombra ? UnityEngine.Rendering.ShadowCastingMode.TwoSided : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static void Choque(GameObject go)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>()) { var c = f.gameObject.AddComponent<BoxCollider>(); c.center = f.sharedMesh.bounds.center; c.size = f.sharedMesh.bounds.size; }
        }

        static readonly Dictionary<string, Material> matObjeto = new Dictionary<string, Material>();

        static Material MatObjeto(string n, bool planta)
        {
            if (matObjeto.TryGetValue(n, out var m) && m != null) return m;
            var b = $"{DIR}/Objetos/{n}/{n}_";
            var color = Tex(b + "color.png", max: 1024); var rel = Tex(b + "relieve.png", true, max: 1024);
            if (planta)
            {
                m = new Material(Shader.Find("Argentina/ArbolViento"));
                m.SetTexture("_BaseMap", color); m.SetTexture("_BumpMap", rel); m.SetFloat("_AlphaClip", 1); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", 0.4f);
                m.SetFloat("_Cull", 0); m.SetFloat("_Mece", 0); m.SetFloat("_Hierba", 0.6f); m.SetFloat("_Translucidez", 0.4f);
                m = Guardar(m, n);
            }
            else m = Mundo(n, color, rel, 0.45f, 0.15f, n == "painted_wooden_bench" ? "#b9a28a" : n == "painted_wooden_chair_02" ? "#c89a70" : n == "ceramic_vase_04" ? "#94755a" : n == "wooden_table_02" ? "#b8a890" : "#ffffff");
            return matObjeto[n] = m;
        }

        static GameObject Objeto(string n, Transform padre, Vector3 pos, float giro, float esc = 1, bool choque = true, bool planta = false)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{DIR}/Objetos/{n}/{n}.fbx");
            var ancla = new GameObject(n).transform;
            ancla.SetParent(padre, false); ancla.localPosition = pos; ancla.localRotation = Quaternion.Euler(0, giro, 0); ancla.localScale = Vector3.one * esc;
            var go = UnityEngine.Object.Instantiate(fbx, ancla, false); go.name = "modelo";
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && m.name.Contains("glass") ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Arte/Materiales/Vidrio.mat") : MatObjeto(n, planta)).ToArray();
            }
            if (choque) Choque(go);
            return ancla.gameObject;
        }

        [MenuItem("Argentina 1860/Muestras/Armar el rincón de la pulpería (escena aparte)")]
        static void Armar()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Muestra] Salí de Play primero."); return; }
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) { Debug.LogWarning("[Muestra] Hay una escena con cambios sin guardar: no hago nada para no perderlos."); return; }
            matObjeto.Clear();
            var mats = Materiales();
            var raiz = new GameObject("Rincón de la pulpería");
            GameObject prefab;
            try
            {
                Poblar(raiz.transform, raiz.AddComponent<RinconPulperia>(), mats);
                prefab = PrefabUtility.SaveAsPrefabAsset(raiz, DIR + "/RinconPulperia.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(raiz); }
            AssetDatabase.SaveAssets();

            if (File.Exists(ESCENA)) AssetDatabase.DeleteAsset(ESCENA);
            AssetDatabase.CopyAsset(PAGO, ESCENA);
            var e = EditorSceneManager.OpenScene(ESCENA, OpenSceneMode.Single);
            var pu = UnityEngine.Object.FindAnyObjectByType<Pulperia>();
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, e);
            inst.transform.SetPositionAndRotation(pu.transform.position, pu.transform.rotation);
            inst.GetComponent<RinconPulperia>().pulperia = pu;
            var ll = UnityEngine.Object.FindAnyObjectByType<LlegadaP1>(); if (ll != null) ll.enabled = false;
            var ju = UnityEngine.Object.FindAnyObjectByType<ControlJugador>(); if (ju != null) ju.transform.position = pu.transform.position + new Vector3(3, 0.3f, -11);
            EditorSceneManager.MarkSceneDirty(e);
            EditorSceneManager.SaveScene(e);
            Debug.Log("[Muestra] Rincón armado en " + ESCENA);
        }

        /// Interior: piso, paredes por dentro, estantería, mostrador, mesas y luces. Donde Pulperia pone colisiones van muebles del mismo tamaño.
        static void Interior(RinconPulperia rin, Transform raiz, Dictionary<string, Material> mats)
        {
            rin.interiorNuevo = true;
            var luces = new List<Light>();
            Transform En(string n, Transform p, Vector3 pos = default, float giro = 0, bool sombra = true) { var t = Modelo(n, p, mats, sombra).transform; t.localPosition = pos; t.localRotation = Quaternion.Euler(0, giro, 0); return t; }
            Transform Cosa(string n, float x, float y, float z, float giro, float esc = 1) => Objeto(n, raiz, new Vector3(x, y, z), giro, esc, false).transform;
            const float P = 0.047f, MOSTRADOR = 1.11f;
            En("piso_adentro", raiz, sombra: false); En("estanteria", raiz, sombra: false); En("mostrador", raiz); En("recado", raiz);
            En("adentro_frente", rin.pielFrente, sombra: false); En("adentro_fondo", rin.pielFondo, sombra: false); En("adentro_izq", rin.pielIzquierda, sombra: false); En("adentro_der", rin.pielDerecha, sombra: false);
            En("colgado_izq", raiz).SetParent(rin.pielIzquierda, true); En("colgado_der", raiz).SetParent(rin.pielDerecha, true);

            foreach (var (x, z, g) in new[] { (-9.6f, 3.55f, 20f), (-8.75f, 3.2f, 140f), (9.6f, 3.55f, 80f), (8.75f, 3.2f, 200f), (9.6f, 1.7f, 310f) }) Cosa("wine_barrel_01", x, P, z, g);
            Cosa("wooden_crate_01", -6.75f, P, 3.2f, 5); Cosa("wooden_crate_01", -6.7f, P + 0.36f, 3.2f, -14);
            foreach (var (n, x, y, z, g) in new[] { ("bolsa_1", -9.15f, 0f, 0.3f, 30f), ("bolsa_1", -8.65f, 0f, 0.05f, 75f), ("bolsa_2", -8.0f, 0f, -0.4f, 100f), ("bolsa_2", -9.1f, 0f, -1.0f, 8f), ("bolsa_2", -9.05f, 0.23f, -1.02f, 185f), ("bolsa_2", -9.12f, 0.46f, -0.98f, 14f), ("bolsa_1", -7.6f, 0f, 0.9f, 260f) }) En(n, raiz, new Vector3(x, P + y, z), g);
            int k = 0;
            foreach (var mz in new[] { -1.1f, -3.0f })
            {
                var mesa = Cosa("wooden_table_02", 7.3f, P, mz, 0); float alto = Alto(mesa);
                En(k == 0 ? "mesa_juego" : "mesa_mate", raiz, new Vector3(7.3f, P + alto, mz), k * 180);
                Cosa("painted_wooden_chair_02", 6.4f, P, mz + 0.05f, 90 + k * 14, 0.8f); Cosa("painted_wooden_chair_02", 8.2f, P, mz - 0.06f, -90 + (1 - k) * 22, 0.8f);
                Vela(new Vector3(7.3f + (k == 0 ? 0.12f : -0.3f), P + alto, mz + (k == 0 ? 0.12f : -0.28f)));
                k++;
            }
            Cosa("wooden_bowl_02", 1.5f, MOSTRADOR, 0.72f, 30, 0.8f); Cosa("wooden_bucket_01", -2.0f, P, 0.1f, 40); Cosa("wicker_basket_01", 5.4f, P, 0.05f, 10);
            // sobre la cornisa de la estantería
            float[] xs = { -7.2f, -6.3f, -5.1f, -3.6f, -2.5f, -0.9f, 0.4f, 1.8f, 3.1f, 4.6f, 5.7f, 7.1f };
            string[] ns = { "ceramic_vase_04", "wicker_basket_01", "brass_pot_02", "ceramic_pot", "wooden_bucket_02", "ceramic_vase_04", "wicker_basket_01", "ceramic_pot", "brass_pan_01", "ceramic_vase_04", "wooden_bucket_01", "brass_pot_02" };
            for (int i = 0; i < xs.Length; i++) Cosa(ns[i], xs[i], 3.53f, 3.80f, i * 47);

            foreach (var (x, y, z) in new[] { (-6f, 2.62f, 3.36f), (0f, 2.62f, 3.36f), (6f, 2.62f, 3.36f), (-2.2f, MOSTRADOR, 1.2f) }) Farol(new Vector3(x, y, z));
            foreach (var x in new[] { -2.6f, 2.6f })   // dos afuera, colgados del alero: se ocultan con él
            {
                int antes = raiz.childCount;
                Farol(new Vector3(x, 2.3f, -5.6f), 6.5f);
                var gancho = GameObject.CreatePrimitive(PrimitiveType.Cylinder); gancho.name = "gancho"; UnityEngine.Object.DestroyImmediate(gancho.GetComponent<Collider>());
                gancho.transform.SetParent(raiz, false); gancho.transform.localPosition = new Vector3(x, 2.98f, -5.6f); gancho.transform.localScale = new Vector3(0.014f, 0.2f, 0.014f); gancho.GetComponent<Renderer>().sharedMaterial = mats["hierro"];
                while (raiz.childCount > antes) raiz.GetChild(raiz.childCount - 1).SetParent(rin.tejas, true);
            }
            rin.llamas = luces.ToArray();

            void Llama(Vector3 p, float alcance)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); b.name = "llama"; UnityEngine.Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(raiz, false); b.transform.localPosition = p; b.transform.localScale = new Vector3(0.022f, 0.055f, 0.022f);
                var r = b.GetComponent<Renderer>(); r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Arte/Materiales/Farol.mat"); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (alcance <= 0) return;
                var l = b.AddComponent<Light>(); l.type = LightType.Point; l.range = alcance; l.intensity = 1; l.color = new Color(1f, 0.66f, 0.34f); l.shadows = LightShadows.None; luces.Add(l);
            }
            void Vela(Vector3 p) { var c = Cosa("wooden_candlestick", p.x, p.y, p.z, 0); Llama(p + Vector3.up * (Alto(c) + 0.02f), 3); }
            void Farol(Vector3 p, float alcance = 5) { var c = Cosa("wooden_lantern_01", p.x, p.y, p.z, 0); Llama(p + Vector3.up * Alto(c) * 0.4f, alcance); }
        }

        static float Alto(Transform t)
        {
            float y = 0;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) y = Mathf.Max(y, r.bounds.max.y - t.position.y);
            return y;
        }

        static void Poblar(Transform raiz, RinconPulperia rin, Dictionary<string, Material> mats)
        {
            Transform Grupo(string n) { var g = new GameObject(n).transform; g.SetParent(raiz, false); return g; }
            var edif = Grupo("Edificio"); var cosas = Grupo("Cosas"); var suelo = Grupo("Suelo");
            Transform En(string n, Transform p, Vector3 pos, bool sombra = true) { var t = Modelo(n, p, mats, sombra).transform; t.localPosition = pos; return t; }
            rin.pielFrente = En("piel_frente", edif, new Vector3(0, 0, -4.3f), false); rin.pielFondo = En("piel_fondo", edif, new Vector3(0, 0, 4.3f), false);
            rin.pielIzquierda = En("piel_izq", edif, new Vector3(-10.8f, 0, 0), false); rin.pielDerecha = En("piel_der", edif, new Vector3(10.8f, 0, 0), false);
            rin.techo = En("techo", edif, Vector3.zero); rin.tejas = En("tejas", edif, Vector3.zero);
            En("vereda", suelo, Vector3.zero, false); rin.patio = En("patio", suelo, Vector3.zero, false).GetComponent<Renderer>();
            Interior(rin, Grupo("Interior"), mats);
            rin.arboles = MuestraArbolesCaballos.Arboles(raiz); rin.caballo = MuestraArbolesCaballos.Caballo();

            GameObject Pieza(string n, float x, float z, float giro, bool choque = true, float y = SUELO, float cabeceo = 0)
            {
                var g = Modelo(n, cosas, mats); g.transform.localPosition = new Vector3(x, y, z); g.transform.localRotation = Quaternion.Euler(cabeceo, giro, 0);
                if (choque) Choque(g);
                return g;
            }
            GameObject Cosa(string n, float x, float z, float giro, float esc = 1, float y = VEREDA, bool choque = true) => Objeto(n, cosas, new Vector3(x, y, z), giro, esc, choque);

            // bajo el alero
            Cosa("wine_barrel_01", 2.9f, -5.0f, 20); Cosa("wine_barrel_01", 3.75f, -4.95f, 130); Cosa("wine_barrel_01", 3.4f, -5.7f, 250);
            Cosa("wine_barrel_01", -2.9f, -5.0f, 75);
            Cosa("painted_wooden_bench", 7.25f, -4.95f, 180); Cosa("wooden_stool_02", -6.8f, -5.6f, 25, 2.1f); Cosa("wooden_stool_02", 5.7f, -6.1f, -70, 2.1f);
            Cosa("wooden_crate_01", -4.1f, -5.0f, 4); Cosa("wicker_basket_01", -5.2f, -5.05f, -12, 1, VEREDA, false); Cosa("wooden_bucket_01", 4.7f, -5.3f, 40, 1, VEREDA, false);
            Pieza("bolsa_1", -10.2f, -4.95f, 10, true, VEREDA); Pieza("bolsa_2", -9.35f, -4.9f, 4, true, VEREDA); Pieza("bolsa_2", -9.4f, -4.92f, 172, true, VEREDA + 0.23f);
            Pieza("rueda", 10.35f, -4.88f, 0, false, VEREDA, 9).transform.SetParent(rin.pielFrente, true);   // apoyadas en la pared: bajan con ella
            foreach (var sx in new[] { -1f, 1f }) { Cosa("planter_pot_clay", sx * 1.75f, -4.9f, sx * 40, 1, VEREDA, false); }
            // costado izquierdo: leña, escalera a la azotea, charque y cueros
            Pieza("lena", -11.75f, 1.6f, 90); Pieza("escalera", -12.35f, -2.4f, 0, false).transform.SetParent(rin.pielIzquierda, true);
            Pieza("charque", -16.2f, -5.6f, 24, false); Pieza("cuero", -15.4f, -0.8f, 15, false); Pieza("cuero", -18.2f, -2.6f, 100, false);
            Cosa("wooden_bucket_02", -14.2f, -5.9f, 60, 1, SUELO); 
            // costado derecho y patio
            Cosa("wine_barrel_01", 12.6f, -4.2f, 10, 1, SUELO); Cosa("wine_barrel_01", 13.35f, -4.5f, 80, 1, SUELO); Cosa("wooden_crate_01", 12.9f, -5.6f, 65, 1, SUELO);
            Pieza("bebedero", 3.3f, -17.6f, 8); Cosa("wooden_bucket_01", 5.0f, -17.0f, 130, 1, SUELO, false);

            // matas de hoja fina, más yuyos al pie de las paredes
            var tipos = new List<RinconPulperia.TipoMata>(); var esc = new List<Vector2>();
            foreach (var n in new[] { "mata_corta", "mata_media", "mata_seca", "mata_alta" })
            {
                var g = Modelo(n, cosas, mats);
                tipos.Add(new RinconPulperia.TipoMata { malla = g.GetComponent<MeshFilter>().sharedMesh, materiales = g.GetComponent<MeshRenderer>().sharedMaterials }); esc.Add(new Vector2(0.8f, 1.35f));
                UnityEngine.Object.DestroyImmediate(g);
            }
            int comunes = tipos.Count;
            foreach (var n in new[] { "shrub_sorrel_01", "weed_plant_02" })
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{DIR}/Objetos/{n}/{n}.fbx");
                foreach (var f in fbx.GetComponentsInChildren<MeshFilter>())
                {
                    var m = f.transform.localToWorldMatrix; m.SetColumn(3, new Vector4(0, 0, 0, 1));
                    tipos.Add(new RinconPulperia.TipoMata { malla = f.sharedMesh, materiales = Enumerable.Repeat(MatObjeto(n, true), f.sharedMesh.subMeshCount).ToArray(), matriz = m }); esc.Add(n[0] == 's' ? new Vector2(3f, 5.5f) : new Vector2(1f, 1.8f));
                }
            }
            var az = new System.Random(1867); float R() => (float)az.NextDouble();
            var lista = new List<RinconPulperia.Mata>();
            // lugares usados todos los días: ahí el pasto está pisado (x, z, radio)
            var pisado = new[] { new Vector3(-16.2f, -5.8f, 2.3f), new Vector3(-15.4f, -0.8f, 1.7f), new Vector3(-18.2f, -2.6f, 1.7f), new Vector3(-12.6f, 1.6f, 1.6f), new Vector3(-12.8f, -2.4f, 1.1f), new Vector3(3.3f, -17.6f, 2f), new Vector3(13f, -4.9f, 1.5f) };
            foreach (var p in JsonUtility.FromJson<Puntos>(File.ReadAllText(DIR + "/matas.json")).matas)
            {
                if (pisado.Any(q => new Vector2(p.x - q.x, p.z - q.y).magnitude < q.z * (0.75f + 0.4f * R())) && R() < 0.93f) continue;
                bool yuyo = p.pie > 0.35f ? R() < 0.5f : R() < 0.12f;
                int t = yuyo ? comunes + az.Next(tipos.Count - comunes) : new[] { 0, 0, 0, 1, 1, 1, 2, 1, 2, 3 }[az.Next(p.a > 0.1f || p.pie > 0.35f ? 5 : 10)] % comunes;
                lista.Add(new RinconPulperia.Mata { tipo = t, pos = new Vector3(p.x, SUELO, p.z), giro = R() * 360, escala = Mathf.Lerp(esc[t].x, esc[t].y, R()) * (yuyo || p.a > 0.1f ? 1f : 1.15f), alto = 0.85f + R() * 0.35f });
            }
            for (int i = 0; i < 2; i++)   // plantas de las macetas de la puerta
                for (int k = 0; k < 7; k++)
                    lista.Add(new RinconPulperia.Mata { tipo = tipos.Count - 1 - az.Next(3), pos = new Vector3((i == 0 ? -1.75f : 1.75f) + (R() - .5f) * .12f, VEREDA + 0.22f, -4.9f + (R() - .5f) * .12f), giro = R() * 360, escala = Mathf.Lerp(esc[0].x, esc[0].y, R()) * 1f, alto = 1 });
            rin.tipos = tipos.ToArray(); rin.matas = lista.ToArray();
            Debug.Log($"[Muestra] {lista.Count} matas, {tipos.Count} tipos.");
        }
    }
}
