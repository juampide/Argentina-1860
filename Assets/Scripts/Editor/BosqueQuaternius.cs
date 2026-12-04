using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Argentina1860
{
    /// <summary>
    /// Prepara los modelos del bosque (pack Quaternius, CC0): una variante por especie × modelo × tono de hojas, con sus materiales de viento,
    /// y las guarda en Assets/Resources/BosqueDatos.asset. NO toca ninguna escena ni el terreno: BosqueViento (al jugar) toma la posición de cada
    /// árbol del terreno y dibuja estos modelos en su lugar. Los colores salen de Docs/mundo/arboles-pampeanos.md.
    /// </summary>
    static class BosqueQuaternius
    {
        const string PACK = "Assets/Modelos/Terceros/Quaternius_Nature";
        const string CARP = "Assets/Mundo/PagoBosque";
        const string DATOS = "Assets/Resources/BosqueDatos.asset";

        class Cfg
        {
            public string[] modelos;   // modelos del pack que se usan para la especie
            public Color[] hojas;      // tonos de hojas de la especie (3 variantes)
            public Color corteza;      // tono de la corteza
            public float brillo;       // brillo de las hojas (el coronillo las tiene lustrosas)
            public float alto;         // altura de un ejemplar de tamaño 1 (m)
            public float ancho;        // multiplicador de ancho
            public float radio, altoTronco;   // cápsula de colisión del tronco (m)
            public Color flor;         // color de las flores de la copa (solo si florN > 0)
            public int florN;          // racimos de flores por árbol florecido
            public float florTam = 0.8f;
        }

        /// Primavera con flores: espinillo amarillo y ceibo rojo. Ponelo en false y volvé a correr el menú para el árbol sin flor.
        const bool FLORACION = true;

        static readonly Dictionary<string, Cfg> CFG = new Dictionary<string, Cfg>
        {
            // Colores según fichas botánicas (Jardín Botánico de Buenos Aires, MGAP Uruguay, floras de la UNNE y de Kew), que dan descripciones
            // cualitativas; los valores de color son una traducción de esas descripciones (ver Docs/mundo/arboles-pampeanos.md).
            // Ombú: copa verde media, corteza grisácea a pardo-grisácea, fisurada.
            { "ombu", new Cfg { modelos = new[] { "CommonTree_1", "CommonTree_2" }, alto = 8.5f, ancho = 1.5f, radio = 1.3f, altoTronco = 6f, brillo = 0.08f,
                hojas = new[] { new Color(0.50f, 0.66f, 0.40f), new Color(0.46f, 0.62f, 0.38f), new Color(0.56f, 0.70f, 0.42f) }, corteza = new Color(0.78f, 0.76f, 0.72f) } },
            // Tala: hojas de verde claro, caducas; corteza grisácea, lisa o agrietada.
            { "tala", new Cfg { modelos = new[] { "CommonTree_3", "CommonTree_4" }, alto = 4.8f, ancho = 1.0f, radio = 0.3f, altoTronco = 2.6f, brillo = 0.06f,
                hojas = new[] { new Color(0.70f, 0.82f, 0.46f), new Color(0.64f, 0.78f, 0.44f), new Color(0.74f, 0.82f, 0.52f) }, corteza = new Color(0.82f, 0.82f, 0.80f) } },
            // Espinillo: hojas compuestas finas de verde oliva, parcialmente caducas; corteza gruesa, agrietada, opaca y negruzca.
            { "espinillo", new Cfg { modelos = new[] { "TwistedTree_1", "TwistedTree_2" }, alto = 4.4f, ancho = 1.3f, radio = 0.22f, altoTronco = 2.4f, brillo = 0.04f, flor = new Color(1.00f, 0.80f, 0.12f), florN = 70, florTam = 0.55f,   // espinillo: bolitas de flores amarillo dorado, de primavera
                hojas = new[] { new Color(0.66f, 0.74f, 0.40f), new Color(0.60f, 0.70f, 0.38f), new Color(0.74f, 0.76f, 0.42f) }, corteza = new Color(0.40f, 0.38f, 0.36f) } },
            // Coronillo: follaje perenne, verde oscuro y lustroso; corteza castaño oscuro, rugosa.
            { "coronillo", new Cfg { modelos = new[] { "CommonTree_5", "CommonTree_2" }, alto = 6.0f, ancho = 1.0f, radio = 0.38f, altoTronco = 3.2f, brillo = 0.35f,
                hojas = new[] { new Color(0.30f, 0.46f, 0.28f), new Color(0.34f, 0.50f, 0.30f), new Color(0.27f, 0.42f, 0.27f) }, corteza = new Color(0.62f, 0.50f, 0.42f) } },
            // Sauce criollo: hojas angostas de verde pálido; corteza muy rugosa, de moreno a pardo grisáceo.
            { "sauce", new Cfg { modelos = new[] { "CommonTree_4", "CommonTree_3" }, alto = 7.0f, ancho = 1.15f, radio = 0.42f, altoTronco = 3.2f, brillo = 0.06f,
                hojas = new[] { new Color(0.68f, 0.80f, 0.52f), new Color(0.74f, 0.82f, 0.58f), new Color(0.62f, 0.76f, 0.50f) }, corteza = new Color(0.78f, 0.72f, 0.66f) } },
            // Ceibo: hojas trifoliadas de verde medio, caducas; corteza gruesa, suberosa y surcada.
            { "ceibo", new Cfg { modelos = new[] { "TwistedTree_3", "TwistedTree_1" }, alto = 5.5f, ancho = 1.0f, radio = 0.35f, altoTronco = 2.8f, brillo = 0.06f, flor = new Color(0.82f, 0.07f, 0.05f), florN = 22, florTam = 0.55f,   // ceibo: racimos de flores rojo carmesí
                hojas = new[] { new Color(0.50f, 0.70f, 0.36f), new Color(0.46f, 0.66f, 0.34f), new Color(0.54f, 0.72f, 0.40f) }, corteza = new Color(0.82f, 0.76f, 0.70f) } },
        };

        static Texture2D Tex(string nombre, bool normal, bool alfa)
        {
            var ruta = $"{PACK}/Texturas/{nombre}.png";
            if (AssetImporter.GetAtPath(ruta) is TextureImporter ti)
            {
                var tipo = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != tipo || ti.alphaIsTransparency != alfa)
                {
                    ti.textureType = tipo;
                    ti.alphaIsTransparency = alfa;
                    ti.mipMapsPreserveCoverage = alfa;          // que las hojas no se "adelgacen" a la distancia
                    ti.alphaTestReferenceValue = 0.5f;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        static Material Mat(string esp, string tipo, bool hoja, int pal, Cfg c)
        {
            var ruta = hoja ? $"{CARP}/Materiales/Hojas_{esp}_{tipo}_{pal}.mat" : $"{CARP}/Materiales/Corteza_{esp}_{tipo}.mat";
            var sh = Shader.Find("Argentina/ArbolViento");
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, ruta); }
            m.shader = sh;
            m.enableInstancing = true;
            m.SetFloat("_Mece", 1f);
            if (hoja)
            {
                // la textura de hojas de los árboles retorcidos viene ROJA en el pack (de ahí los árboles violáceos): se usa una copia pasada a verde oliva, con el mismo recorte
                m.SetTexture("_BaseMap", Tex(tipo == "TwistedTree" ? "Leaves_TwistedTree_Verde" : $"Leaves_{tipo}_C", false, true));
                var hc = c.hojas[pal] * 1.5f; hc.a = 1f;     // la textura es de un verde oliva intenso: se aclara para que no quede oscura bajo la sombra
                m.SetColor("_BaseColor", hc);
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Tiembla", 0.7f); m.SetFloat("_Translucidez", 0.5f); m.SetFloat("_Brillo", c.brillo);
            }
            else
            {
                m.SetTexture("_BaseMap", Tex($"Bark_{tipo}", false, false));
                m.SetTexture("_BumpMap", Tex($"Bark_{tipo}_Normal", true, false));
                // la corteza del pack es marrón rojiza; se le saca rojo para acercarla a los grises y pardos de las fichas botánicas
                m.SetColor("_BaseColor", new Color(c.corteza.r * 0.78f, c.corteza.g * 0.92f, c.corteza.b, 1f));
                m.SetFloat("_AlphaClip", 0f); m.SetFloat("_Cull", 2f);
                m.DisableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Tiembla", 0f); m.SetFloat("_Translucidez", 0f); m.SetFloat("_Brillo", 0.08f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// Una variante: el modelo del pack con sus materiales de viento, escalado a la altura de la especie y apoyado en el suelo.
        static BosqueVariante Variante(string esp, string modelo, int pal, Cfg c)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{PACK}/{modelo}.fbx");
            if (fbx == null) return null;
            var raiz = new GameObject("tmp");
            try
            {
                var m = Object.Instantiate(fbx, raiz.transform);
                string tipo = modelo.StartsWith("Twisted") ? "TwistedTree" : "NormalTree";
                var rs = m.GetComponentsInChildren<MeshRenderer>();
                if (rs.Length == 0) return null;
                var asignados = new Dictionary<MeshRenderer, Material[]>();
                foreach (var r in rs)
                {
                    var ms = r.sharedMaterials;
                    var nuevos = new Material[ms.Length];
                    for (int k = 0; k < ms.Length; k++)
                    {
                        string n = ms[k] != null ? ms[k].name : "";
                        bool hoja = n.IndexOf("leaf", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("leave", System.StringComparison.OrdinalIgnoreCase) >= 0;
                        nuevos[k] = Mat(esp, tipo, hoja, pal, c);
                    }
                    asignados[r] = nuevos;
                }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float esc = b.size.y > 0.01f ? c.alto / b.size.y : 1f;
                m.transform.localScale = new Vector3(esc * c.ancho, esc, esc * c.ancho);
                m.transform.localPosition = new Vector3(0, -b.min.y * esc, 0);

                var v = new BosqueVariante { especie = esp, radio = c.radio, altoTronco = c.altoTronco };
                var partes = new List<BosqueParte>();
                foreach (var r in rs)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    partes.Add(new BosqueParte { malla = mf.sharedMesh, materiales = asignados[r], matriz = raiz.transform.worldToLocalMatrix * r.transform.localToWorldMatrix });
                }
                // flores: racimos repartidos por la parte alta de la copa (dos pantallas cruzadas cada uno), en una sola malla
                if (FLORACION && c.florN > 0 && pal != 1)
                {
                    bool tieneHoja = false; var lb = new Bounds();
                    foreach (var r in rs)
                        foreach (var ms in r.sharedMaterials)
                            if (ms != null && (ms.name.IndexOf("leave", System.StringComparison.OrdinalIgnoreCase) >= 0 || ms.name.IndexOf("leaf", System.StringComparison.OrdinalIgnoreCase) >= 0))
                            { if (!tieneHoja) { lb = r.bounds; tieneHoja = true; } else lb.Encapsulate(r.bounds); }
                    if (tieneHoja) partes.Add(Flores(esp, modelo, pal, c, lb));
                }
                v.partes = partes.ToArray();
                return v;
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        static BosqueParte Flores(string esp, string modelo, int pal, Cfg c, Bounds copa)
        {
            Directory.CreateDirectory(CARP + "/Mallas");
            var rnd = new System.Random((esp + modelo).GetHashCode() ^ (pal * 7919));
            var vs = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>(); var ns = new List<Vector3>();
            float tam = c.florTam;
            for (int i = 0; i < c.florN; i++)
            {
                // punto sobre la superficie de la copa (más arriba que abajo)
                Vector3 d; do { d = new Vector3((float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 1.4f - 0.3f, (float)rnd.NextDouble() * 2 - 1); } while (d.sqrMagnitude < 0.15f || d.sqrMagnitude > 1f);
                d.Normalize();
                var p = copa.center + Vector3.Scale(d, copa.extents) * 0.88f;
                float s = tam * (0.7f + 0.6f * (float)rnd.NextDouble()) * 0.5f;
                float ang = (float)rnd.NextDouble() * Mathf.PI;
                var a = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * s; var b = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang)) * s;
                var h = Vector3.up * s * 0.8f;
                void Cuadro(Vector3 ej, Vector3 sub)
                {
                    int k = vs.Count;
                    vs.Add(p - ej - sub); vs.Add(p + ej - sub); vs.Add(p + ej + sub); vs.Add(p - ej + sub);
                    uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                    for (int q = 0; q < 4; q++) ns.Add(Vector3.up);
                    tr.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                Cuadro(a, h); Cuadro(b, h);
                Cuadro(a, b);   // uno horizontal, para que se vea desde arriba
            }
            var malla = new Mesh { name = $"Flores_{esp}_{modelo}_{pal}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            malla.SetVertices(vs); malla.SetUVs(0, uv); malla.SetNormals(ns); malla.SetTriangles(tr, 0);
            malla.RecalculateBounds();
            string ruta = $"{CARP}/Mallas/Flores_{esp}_{modelo}_{pal}.asset";
            var viejo = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
            if (viejo != null) { viejo.Clear(); EditorUtility.CopySerialized(malla, viejo); malla = viejo; EditorUtility.SetDirty(malla); }
            else AssetDatabase.CreateAsset(malla, ruta);

            // material de flor (uno por especie)
            string rm = $"{CARP}/Materiales/Flor_{esp}.mat";
            var sh = Shader.Find("Argentina/ArbolViento");
            var m = AssetDatabase.LoadAssetAtPath<Material>(rm);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, rm); }
            m.shader = sh; m.enableInstancing = true;
            m.SetTexture("_BaseMap", Tex("Flor_racimo", false, true));
            var fc = c.flor; fc.a = 1f; m.SetColor("_BaseColor", fc);
            m.SetFloat("_Mece", 1f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Tiembla", 0.5f); m.SetFloat("_Translucidez", 0.4f); m.SetFloat("_Brillo", 0.05f);
            EditorUtility.SetDirty(m);
            return new BosqueParte { malla = malla, materiales = new[] { m }, matriz = Matrix4x4.identity };
        }

        /// La cortadera no tiene equivalente en el pack: se conserva su modelo de siempre, solo se la pasa por el mismo sistema de dibujo.
        static BosqueVariante Cortadera()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mundo/Pago/Flora/cortadera.prefab");
            if (pf == null) return null;
            var mf = pf.GetComponent<MeshFilter>(); var mr = pf.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return null;
            foreach (var m in mr.sharedMaterials) if (m != null && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
            return new BosqueVariante
            {
                especie = "cortadera",
                partes = new[] { new BosqueParte { malla = mf.sharedMesh, materiales = mr.sharedMaterials, matriz = Matrix4x4.identity } },
            };
        }

        // ---------- pastizal ----------

        /// Material de una planta chica. alfa = recortado por transparencia (hojas, flores); hierba = cuánto se balancea con el viento.
        static Material MatPlanta(string clave, string textura, Color tinte, bool alfa, float hierba)
        {
            var ruta = $"{CARP}/Materiales/Planta_{clave}.mat";
            var sh = Shader.Find("Argentina/ArbolViento");
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, ruta); }
            m.shader = sh;
            m.enableInstancing = true;
            m.SetTexture("_BaseMap", Tex(textura, false, alfa));
            m.SetColor("_BaseColor", tinte);
            m.SetFloat("_Mece", 0f); m.SetFloat("_Hierba", hierba);
            m.SetFloat("_Tiembla", alfa ? 0.3f : 0f);
            m.SetFloat("_AlphaClip", alfa ? 1f : 0f); m.SetFloat("_Cutoff", 0.5f); m.SetFloat("_Cull", 0f);
            if (alfa) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Translucidez", 0.35f); m.SetFloat("_Brillo", 0.04f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// Las partes de un modelo del pack, con el material que corresponde a cada material original (por su nombre).
        static BosqueParte[] PartesDe(string modelo, System.Func<string, Material> material, float alto)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{PACK}/{modelo}.fbx");
            if (fbx == null) return null;
            var raiz = new GameObject("tmp");
            try
            {
                var m = Object.Instantiate(fbx, raiz.transform);
                var partes = new List<BosqueParte>();
                var rs = m.GetComponentsInChildren<MeshRenderer>();
                if (rs.Length == 0) return null;
                // los modelos del pack miden metros: se escala cada uno a la altura real de la planta (alto, en m) para que "tamaño 1" sea eso
                var caja = rs[0].bounds; foreach (var r in rs) caja.Encapsulate(r.bounds);
                float f = caja.size.y > 0.001f ? alto / caja.size.y : 1f;
                var escala = Matrix4x4.Scale(new Vector3(f, f, f));
                foreach (var r in rs)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var ms = r.sharedMaterials; var nuevos = new Material[ms.Length];
                    for (int k = 0; k < ms.Length; k++) nuevos[k] = material(ms[k] != null ? ms[k].name : "");
                    partes.Add(new BosqueParte { malla = mf.sharedMesh, materiales = nuevos, matriz = escala * (raiz.transform.worldToLocalMatrix * r.transform.localToWorldMatrix) });
                }
                return partes.ToArray();
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        static PastoTipo[] Pastos()
        {
            // tonos de pampa: pasto verde amarillento y paja seca (los pastos del pack son de un verde muy vivo)
            var verde = new Color(0.80f, 0.88f, 0.52f);
            var seco = new Color(0.98f, 0.86f, 0.52f);
            var cfgArbusto = new Cfg { hojas = new[] { new Color(0.55f, 0.70f, 0.40f) }, corteza = new Color(0.6f, 0.55f, 0.5f), brillo = 0.06f };

            var lista = new List<PastoTipo>();
            void Tipo(string nombre, string modelo, Color tinte, float alto, float dens, float v, float s, float e0, float e1)
            {
                var partes = PartesDe(modelo, n =>
                {
                    string l = n.ToLowerInvariant();
                    if (l.Contains("grass")) return MatPlanta("Pasto_" + nombre, "Grass", tinte, false, 1f);
                    if (l == "flowers") return MatPlanta("Flores", "Flowers", Color.white, true, 0.8f);
                    if (l.StartsWith("leaves_")) return Mat("arbusto", l.Contains("twisted") ? "TwistedTree" : "NormalTree", true, 0, cfgArbusto);
                    return MatPlanta("Hojas_chicas", "Leaves", Color.white, true, 0.8f);
                }, alto);
                if (partes == null) { Debug.LogWarning($"[Bosque] No encontré el modelo {modelo} del pastizal."); return; }
                lista.Add(new PastoTipo { nombre = nombre, partes = partes, densidad = dens, verde = v, seco = s, escMin = e0, escMax = e1 });
            }
            // alto real en metros, densidad por m², aptitud en pasto verde / seco, variación de tamaño.
            // Pastizal pampeano: pastos bajos y pajonales; sin plantas de hoja redonda (tréboles, que a esa escala parecen de pantano).
            Tipo("Pasto corto", "Grass_Common_Short", verde, 0.25f, 1.6f, 1.0f, 0.6f, 0.8f, 1.3f);
            Tipo("Pasto alto", "Grass_Common_Tall", verde, 0.55f, 0.45f, 0.9f, 0.7f, 0.8f, 1.3f);
            Tipo("Paja corta", "Grass_Wispy_Short", seco, 0.45f, 0.7f, 0.5f, 1.0f, 0.8f, 1.3f);
            Tipo("Paja alta", "Grass_Wispy_Tall", seco, 0.85f, 0.22f, 0.3f, 1.0f, 0.8f, 1.4f);
            Tipo("Flor 3", "Flower_3_Group", Color.white, 0.28f, 0.015f, 1.0f, 0.4f, 0.8f, 1.3f);
            Tipo("Flor 4", "Flower_4_Group", Color.white, 0.28f, 0.015f, 1.0f, 0.4f, 0.8f, 1.3f);
            Tipo("Arbusto", "Bush_Common", Color.white, 0.9f, 0.0015f, 1.0f, 0.7f, 0.8f, 1.5f);
            return lista.ToArray();
        }

        [MenuItem("Argentina 1860/Bosque: preparar los modelos (no toca la escena)")]
        static void Preparar()
        {
            Directory.CreateDirectory(CARP + "/Materiales"); Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();

            var lista = new List<BosqueVariante>();
            foreach (var kv in CFG)
                foreach (var modelo in kv.Value.modelos)
                    for (int pal = 0; pal < kv.Value.hojas.Length; pal++)
                    {
                        var v = Variante(kv.Key, modelo, pal, kv.Value);
                        if (v == null) { Debug.LogError($"[Bosque] No pude armar {kv.Key}/{modelo}: ¿terminó de importar Unity los modelos de {PACK}?"); return; }
                        lista.Add(v);
                    }
            var cort = Cortadera();
            if (cort != null) lista.Add(cort);

            var datos = AssetDatabase.LoadAssetAtPath<BosqueDatos>(DATOS);
            if (datos == null) { datos = ScriptableObject.CreateInstance<BosqueDatos>(); AssetDatabase.CreateAsset(datos, DATOS); }
            datos.variantes = lista.ToArray();
            datos.pastos = Pastos();
            EditorUtility.SetDirty(datos);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Bosque] {lista.Count} variantes de árboles listas en {DATOS}. Dale Play en la escena Pago: el bosque se arma solo. La escena no se modificó.");
        }
    }
}
