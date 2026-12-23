using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Base de personajes: escribe el catálogo de arquetipos (Resources/BasePersonajes), pone en las fichas del mundo su arquetipo con sus rasgos
    /// y crea personajes nuevos. Menú Argentina 1860 → Personajes → Base.
    /// </summary>
    static class PrepararBasePersonajes
    {
        const string MODELOS = "Assets/Modelos/Personajes/", RUTA = "Assets/Resources/BasePersonajes.asset", MENU = "Argentina 1860/Personajes/Base/";

        static readonly (string nombre, bool mujer, string que)[] ARQUETIPOS =
        {
            ("Gaucho", false, "camisa, bombacha, faja y tirador, pañuelo, chambergo, barba corta"),
            ("GauchoViejo", false, "como el gaucho, piel de viejo, barba larga canosa"),
            ("Capataz", false, "camisa de puño largo con cinto, bombacha oscura, pelo entero y bigote"),
            ("Soldado", false, "casaca, correaje, kepi y bigote fino"),
            ("Amber", true, "corpiño con blusa y pollera a cuadros"),
            ("AmberPantalon", true, "corpiño con blusa y pantalón"),
            ("AmberPobre", true, "camisa y pollera de trabajo"),
            ("AmberVestido", true, "vestido largo de cuello alto"),
            ("Gallego", false, "el protagonista: camisa arremangada, tirador, bombacha y botas"),
            ("Senor", false, "levita, chaleco, moño y pantalón"),
            ("Oficial", false, "casaca de oficial con charreteras, bandolera y kepi"),
            ("Trabajador", false, "camisa, chaleco y pantalón de trabajo"),
            ("Cura", false, "sotana con alzacuello"),
            ("Senora", true, "vestido de miriñaque con cuello de encaje"),
            ("SenoraVolados", true, "vestido de miriñaque con volados"),
            ("Vendedora", true, "blusa, pollera, delantal y pañuelo en la cabeza"),
        };

        [MenuItem(MENU + "1 · Preparar el catálogo (después de exportar de Blender)")]
        static void Preparar()
        {
            var cat = AssetDatabase.LoadAssetAtPath<BasePersonajes>(RUTA);
            if (cat == null) { cat = ScriptableObject.CreateInstance<BasePersonajes>(); AssetDatabase.CreateAsset(cat, RUTA); }
            var lista = new List<BasePersonajes.Arquetipo>();
            foreach (var (nombre, mujer, que) in ARQUETIPOS)
            {
                string fbx = MODELOS + nombre + ".fbx";
                if (AssetImporter.GetAtPath(fbx) is ModelImporter imp && !imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }      // la cara se modela en el juego
                var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (modelo == null) { Debug.LogWarning("[Base] Falta el modelo " + fbx); continue; }
                var medias = new SortedDictionary<string, Vector3>();
                foreach (var s in modelo.GetComponentsInChildren<SkinnedMeshRenderer>())
                    for (int i = 0; i < s.sharedMaterials.Length; i++)
                    {
                        string n = s.sharedMaterials[i] != null ? s.sharedMaterials[i].name : null;
                        if (n == null || medias.ContainsKey(n)) continue;
                        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/Personajes/{n}.png");
                        if (tex != null) medias[n] = Media(tex, s.sharedMesh, i);
                    }
                lista.Add(new BasePersonajes.Arquetipo { nombre = nombre, mujer = mujer, descripcion = que, modelo = modelo, materiales = medias.Keys.ToArray(), medias = medias.Values.ToArray() });
            }
            cat.arquetipos = lista.ToArray();
            EditorUtility.SetDirty(cat); AssetDatabase.SaveAssetIfDirty(cat);
            Debug.Log($"[Base] Catálogo listo: {lista.Count} arquetipos.");
        }

        /// Color promedio (lineal) de la parte de la textura que la prenda usa de verdad: se mira en los vértices.
        static Vector3 Media(Texture2D tex, Mesh malla, int parte)
        {
            const int L = 256;
            var rt = RenderTexture.GetTemporary(L, L, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var antes = RenderTexture.active;
            Graphics.Blit(tex, rt); RenderTexture.active = rt;
            var c = new Texture2D(L, L, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, L, L), 0, 0); c.Apply();
            RenderTexture.active = antes; RenderTexture.ReleaseTemporary(rt);
            var px = c.GetPixels(); UnityEngine.Object.DestroyImmediate(c);
            var uv = malla.uv; var suma = Vector3.zero; float n = 0;
            foreach (int v in malla.GetIndices(Mathf.Min(parte, malla.subMeshCount - 1)).Distinct())
            {
                var p = px[(int)(Mathf.Repeat(uv[v].y, 0.9999f) * L) * L + (int)(Mathf.Repeat(uv[v].x, 0.9999f) * L)];
                float w = tex.name.EndsWith("_alfa") ? p.a : 1f;
                var l = p.linear; suma += new Vector3(l.r, l.g, l.b) * w; n += w;
            }
            return n > 0 ? suma / n : Vector3.one;
        }

        static Color H(string s) => Conv.Hex(s);

        static void Colores(RasgosModelo r, string piel, string pelo, string arriba = null, string abajo = null, string panuelo = null, string faja = null, string sombrero = null)
        {
            if (piel != null) { r.cambiarPiel = true; r.piel = H(piel); }
            if (pelo != null) { r.cambiarPelo = true; r.pelo = H(pelo); }
            if (arriba != null) { r.cambiarArriba = true; r.arriba = H(arriba); }
            if (abajo != null) { r.cambiarAbajo = true; r.abajo = H(abajo); }
            if (panuelo != null) { r.cambiarPanuelo = true; r.panuelo = H(panuelo); }
            if (faja != null) { r.cambiarFaja = true; r.faja = H(faja); }
            if (sombrero != null) { r.cambiarSombrero = true; r.colorSombrero = H(sombrero); }
        }

        // punto de partida de cada uno, según su ficha (edad, oficio, colores del Aspecto); después se retoca en el Inspector
        static readonly (string ficha, string arquetipo, Action<RasgosModelo> rasgos)[] ELENCO =
        {
            ("fermin", "Capataz", r => { r.contextura = 0.3f; r.mandibula = 0.4f; }),                                   // Anselmo Lucero, capataz
            ("isidro", "Capataz", r => { r.altura = 0.96f; r.contextura = 0.6f; r.panza = 0.8f; r.ancho = 0.7f; r.mejillas = 0.8f; r.menton = -0.3f; r.narizAncha = 0.5f; r.barba = BarbaModelo.BigoteFino;
                Colores(r, "#cf9a78", "#4a3220", "#a3977e", "#45464f"); }),                                             // Don Ramón Peralta, pulpero
            ("anacleto", "GauchoViejo", r => { r.altura = 0.96f; r.contextura = 0.15f; r.nariz = 0.6f; r.cejas = 0.6f;
                Colores(r, "#ae7a56", "#c6c3bb", "#5e4a38", "#3a3a32", "#a59c86", "#42291f", "#6e5f45"); }),              // Don Roque Quiñones, domador viejo
            ("wenceslao", "GauchoViejo", r => { r.contextura = -0.6f; r.ancho = -0.6f; r.mejillas = -0.7f; r.pomulos = 0.6f; r.nariz = 0.3f; r.barba = BarbaModelo.BarbaCorta;
                Colores(r, "#9c6c4a", "#6e6e6a", "#50564a", "#4c342c", "#7a6e56", "#3a3a32", "#4a3c2f"); }),              // Hilario Acosta, baqueano
            ("lorenzo", "Gaucho", r => { r.contextura = -0.2f; r.pomulos = 0.9f; r.ancho = 0.5f; r.cejas = -0.4f; r.nariz = 0.2f; r.narizAncha = 0.5f; r.labios = 0.4f; r.barba = BarbaModelo.Afeitado;
                Colores(r, "#a06e4a", "#1a1412", "#7a5a3a", "#3a2e26", "#a8987a", "#4e2822", "#6b5236"); }),              // Lorenzo, lenguaraz
            ("nicasio", "Gaucho", r => { r.altura = 0.95f; r.contextura = -0.6f; r.ancho = -0.5f; r.mandibula = -0.5f; r.menton = -0.4f; r.mejillas = 0.2f; r.cejas = -0.5f; r.nariz = -0.4f; r.barba = BarbaModelo.Afeitado;
                Colores(r, "#c08a63", "#3a2a1c", "#938568", "#474a52", "#5c2c26", "#343a46", "#a08c58"); }),              // Santos Sosa, peón joven
            ("pascual", "Gaucho", r => { r.contextura = 0.8f; r.panza = 0.6f; r.ancho = 0.6f; r.mejillas = 0.7f; r.mandibula = 0.3f; r.narizAncha = 0.4f; r.barba = BarbaModelo.Bigote;
                Colores(r, "#c98f6c", "#3a2a1c", "#7a6448", "#4a4436", "#6a2c25", "#482822", "#54452f"); }),              // Juan Maidana, carretero
            ("casiana", "AmberPobre", r => { r.altura = 0.95f; r.mejillas = -0.8f; r.nariz = 0.7f; r.pomulos = 0.5f; r.menton = 0.3f; r.labios = -0.6f; r.contextura = -0.2f;
                Colores(r, "#c69474", "#9a9a96", "#8a8286", "#443c4c"); }),                                             // Jacinta Molina, curandera
            ("cipriano", "Amber", r => { r.contextura = 0.5f; r.ancho = 0.3f; r.narizAncha = 0.9f; r.labios = 0.9f; r.pomulos = 0.3f; r.nariz = -0.3f;
                Colores(r, "#6b4530", "#1e1611", "#85705a", "#523a2e"); }),                                             // Doña Petrona Silva, maestra de posta
            ("juana", "AmberPobre", r => { r.contextura = 0.3f; r.mejillas = 0.6f; r.ancho = 0.4f; r.nariz = -0.5f; r.boca = 0.4f;
                Colores(r, "#cf9c7c", "#3a2415", "#c2b69e", "#6e4a3a"); }),                                             // Juana Benítez, cocinera
            ("Ciudad/soldado", "Soldado", r => { r.ancho = -0.3f; r.nariz = 0.5f; r.mandibula = -0.3f; Colores(r, "#cf9a78", "#3a2a1c"); }),
            ("Ciudad/paseante", "Gaucho", r => { r.ancho = 0.2f; r.nariz = 0.5f; r.menton = 0.5f; Colores(r, "#b98360", "#2a1c14", "#6e4036", "#5a5248", "#b5ab96"); }),
            ("Ciudad/remedios", "AmberVestido", r => { r.ancho = -0.3f; r.nariz = 0.3f; r.labios = 0.3f; Colores(r, "#dcae90", "#2a1a12", "#4a3850"); }),
            ("carmen", "SenoraVolados", r => { r.ancho = -0.2f; r.labios = 0.4f; r.nariz = -0.3f; r.mejillas = 0.3f; Colores(r, "#e6bb9c", "#2a1a12", "#b56a7c", "#b56a7c"); }),        // Carmen Larralde
            ("mercedes", "Senora", r => { r.mejillas = -0.4f; r.nariz = 0.4f; r.labios = -0.3f; r.menton = 0.3f; Colores(r, "#e0b494", "#6a4a2a", "#5b6f5b", "#5b6f5b"); }),          // Doña Matilde Garmendia
            ("celestino", "Senor", r => { r.contextura = 0.3f; r.panza = 0.4f; r.mandibula = 0.3f; r.nariz = 0.5f; Colores(r, "#d9a888", "#a8a8a4", "#34343a", "#55534e"); }),      // Don Vicente Larralde
            ("remigio", "Senor", r => { r.contextura = -0.2f; r.ancho = -0.3f; r.nariz = 0.3f; r.pomulos = 0.4f; r.barba = BarbaModelo.BarbaCorta; r.sombrero = SombreroModelo.Chambergo;
                Colores(r, "#cf9c7c", "#3a3a3a", "#3a3028", "#4a463e", faja: "#6b5a44", sombrero: "#2e2722"); }),                       // Don Rufino Aramburu
            ("obregon", "Oficial", r => { r.contextura = -0.4f; r.mejillas = -0.7f; r.pomulos = 0.5f; r.nariz = 0.3f; Colores(r, "#cf9c7c", "#2b2018"); }),                           // Teniente Obregón
            ("Ciudad/aguatero", "Trabajador", r => { r.contextura = 0.4f; r.ancho = 0.3f; r.narizAncha = 0.4f; r.barba = BarbaModelo.BarbaCorta; r.sombrero = SombreroModelo.ChambergoGastado; Colores(r, "#b98360", "#5a4a3a", "#3f4a5c", "#5c5648"); }),
            ("Ciudad/anselmo", "Trabajador", r => { r.contextura = 0.2f; r.mejillas = 0.5f; r.nariz = 0.6f; Colores(r, "#d9a888", "#5a3d26", "#6e4c34", "#57534a", faja: "#3f4438"); }),
            ("Ciudad/lustra", "Trabajador", r => { r.contextura = -0.6f; r.ancho = -0.4f; r.mandibula = -0.7f; r.menton = -0.5f; r.nariz = -0.6f; r.barba = BarbaModelo.Afeitado; Colores(r, "#d9a888", "#4a3220", "#66704e", "#5a5040"); }),
            ("Ciudad/sacristan", "Cura", r => { r.contextura = -0.3f; r.mejillas = -0.5f; r.nariz = 0.5f; r.ancho = -0.3f; Colores(r, "#d9a888", "#bdbdb8"); }),
            ("Ciudad/vendedora", "Vendedora", r => { r.contextura = 0.3f; r.mejillas = 0.5f; r.labios = 0.4f; }),
            ("../../Resources/Fichas/gallego", "Gallego", r => { }),                                                  // el protagonista
        };

        [MenuItem(MENU + "2 · Poner los arquetipos en las fichas del mundo")]
        static void Asignar()
        {
            var cat = AssetDatabase.LoadAssetAtPath<BasePersonajes>(RUTA);
            if (cat == null) { Debug.LogWarning("[Base] Primero hay que preparar el catálogo."); return; }
            int n = 0;
            foreach (var (nombre, arq, rasgos) in ELENCO)
            {
                var f = AssetDatabase.LoadAssetAtPath<FichaPersonaje>(nombre.StartsWith("../../") ? $"Assets/{nombre.Substring(6)}.asset" : $"Assets/Datos/Personajes/{nombre}.asset"); var a = cat.Buscar(arq);
                if (f == null || a == null) { Debug.LogWarning($"[Base] Falta la ficha {nombre} o el arquetipo {arq}."); continue; }
                if (f.rasgos != null && f.rasgos.usar && f.modeloBlender != null && cat.De(f.modeloBlender) != null) continue;      // ya la trabajó diseño: no se pisa
                f.modeloBlender = a.modelo; f.escalaModelo = f.aspecto.escala < 0.85f ? f.aspecto.escala : 1f;      // chicos
                f.rasgos = new RasgosModelo { usar = true }; rasgos(f.rasgos);
                EditorUtility.SetDirty(f); AssetDatabase.SaveAssetIfDirty(f); n++;
            }
            Debug.Log($"[Base] {n} fichas con arquetipo y rasgos propios.");
        }

        static void Nuevo(string arq)
        {
            var a = AssetDatabase.LoadAssetAtPath<BasePersonajes>(RUTA)?.Buscar(arq);
            if (a == null) { Debug.LogWarning("[Base] Primero hay que preparar el catálogo."); return; }
            var f = ScriptableObject.CreateInstance<FichaPersonaje>();
            f.nombre = "Sin nombre"; f.modeloBlender = a.modelo; f.escalaModelo = 1f; f.lineas = new string[0];
            f.rasgos.usar = true; f.rasgos.SortearCara(new System.Random());
            string ruta = AssetDatabase.GenerateUniqueAssetPath("Assets/Datos/Personajes/nuevo.asset");
            f.id = System.IO.Path.GetFileNameWithoutExtension(ruta).Replace(" ", "");
            AssetDatabase.CreateAsset(f, ruta);
            Selection.activeObject = f; EditorGUIUtility.PingObject(f);
        }

        const string N = MENU + "Personaje nuevo/";
        [MenuItem(N + "Gaucho")] static void N1() => Nuevo("Gaucho");
        [MenuItem(N + "Gaucho viejo")] static void N2() => Nuevo("GauchoViejo");
        [MenuItem(N + "Capataz o peón")] static void N3() => Nuevo("Capataz");
        [MenuItem(N + "Soldado")] static void N4() => Nuevo("Soldado");
        [MenuItem(N + "Mujer · corpiño y pollera")] static void N5() => Nuevo("Amber");
        [MenuItem(N + "Mujer · pantalón")] static void N6() => Nuevo("AmberPantalon");
        [MenuItem(N + "Mujer · ropa de trabajo")] static void N7() => Nuevo("AmberPobre");
        [MenuItem(N + "Mujer · vestido largo")] static void N8() => Nuevo("AmberVestido");
        [MenuItem(N + "Gallego")] static void N9() => Nuevo("Gallego");
        [MenuItem(N + "Señor de levita")] static void N10() => Nuevo("Senor");
        [MenuItem(N + "Oficial")] static void N11() => Nuevo("Oficial");
        [MenuItem(N + "Trabajador de ciudad")] static void N12() => Nuevo("Trabajador");
        [MenuItem(N + "Cura")] static void N13() => Nuevo("Cura");
        [MenuItem(N + "Mujer · señora de miriñaque")] static void N14() => Nuevo("Senora");
        [MenuItem(N + "Mujer · señora con volados")] static void N15() => Nuevo("SenoraVolados");
        [MenuItem(N + "Mujer · vendedora")] static void N16() => Nuevo("Vendedora");
    }
}
