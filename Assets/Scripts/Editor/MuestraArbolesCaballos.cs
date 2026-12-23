using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>Arma los datos de árboles y caballo de la muestra (los llama el menú del rincón de la pulpería). No toca Resources.</summary>
    static class MuestraArbolesCaballos
    {
        const string T = MuestraRinconPulperia.DIR + "/Texturas/";
        // especie, radio y alto del tronco (choque), tono de hojas y de corteza, brillo de hojas
        static readonly (string n, float radio, float tronco, string hoja, string corteza, float brillo)[] ESPECIES =
        {
            ("ombu", 1.3f, 6f, "#ffffff", "#ffffff", 0.18f), ("tala", 0.3f, 2.6f, "#ffffff", "#ffffff", 0.1f), ("espinillo", 0.22f, 2.4f, "#ffffff", "#ffffff", 0.08f),
            ("coronillo", 0.38f, 3.2f, "#ffffff", "#ffffff", 0.3f), ("sauce", 0.42f, 3.2f, "#ffffff", "#ffffff", 0.12f), ("ceibo", 0.35f, 2.8f, "#ffffff", "#ffffff", 0.15f),
        };

        static Material Arbol(string nombre, Texture2D color, Texture2D relieve, string tono, bool hojas, float brillo)
        {
            var m = new Material(Shader.Find("Argentina/ArbolViento"));
            m.SetTexture("_BaseMap", color); if (relieve != null) m.SetTexture("_BumpMap", relieve);
            m.SetColor("_BaseColor", Conv.Hex(tono)); m.SetFloat("_Mece", 1); m.SetFloat("_Hierba", 0); m.SetFloat("_Brillo", brillo);
            m.SetFloat("_AlphaClip", hojas ? 1 : 0); if (hojas) m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", hojas ? 0 : 2); m.SetFloat("_Tiembla", hojas ? 0.6f : 0); m.SetFloat("_Translucidez", hojas ? 0.6f : 0); m.SetFloat("_Relieve", 1.2f);
            return MuestraRinconPulperia.Guardar(m, nombre);
        }

        static A Asset<A>(string ruta) where A : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<A>(ruta);
            if (a == null) { a = ScriptableObject.CreateInstance<A>(); AssetDatabase.CreateAsset(a, ruta); }
            EditorUtility.SetDirty(a); return a;
        }

        internal static BosqueDatos Arboles(Transform raiz)
        {
            var mats = new Dictionary<string, Material>();
            foreach (var e in ESPECIES)
            {
                var ruta = T + $"hojas_{e.n}_color.png"; var t = MuestraRinconPulperia.Tex(ruta);
                if (AssetImporter.GetAtPath(ruta) is TextureImporter ti && (!ti.mipMapsPreserveCoverage || !ti.alphaIsTransparency)) { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.4f; ti.alphaIsTransparency = true; ti.SaveAndReimport(); t = AssetDatabase.LoadAssetAtPath<Texture2D>(ruta); }
                mats["hojas_" + e.n] = Arbol("hojas_" + e.n, t, null, e.hoja, true, e.brillo);
                mats["corteza_" + e.n] = Arbol("corteza_" + e.n, MuestraRinconPulperia.Tex(T + $"corteza_{e.n}_color.jpg", max: 1024), MuestraRinconPulperia.Tex(T + $"corteza_{e.n}_relieve.jpg", true, max: 1024), e.corteza, false, 0.06f);
            }
            var viejo = Resources.Load<BosqueDatos>("BosqueDatos");
            var d = Asset<BosqueDatos>(MuestraRinconPulperia.DIR + "/ArbolesMuestra.asset");
            var l = viejo.variantes.Where(v => ESPECIES.All(e => e.n != v.especie)).ToList();   // la cortadera queda como está
            foreach (var e in ESPECIES)
                for (int k = 0; k < 3; k++)
                {
                    var g = MuestraRinconPulperia.Modelo($"arbol_{e.n}_{k}", raiz, mats);
                    l.Add(new BosqueVariante { especie = e.n, radio = e.radio, altoTronco = e.tronco, partes = new[] { new BosqueParte { malla = g.GetComponent<MeshFilter>().sharedMesh, materiales = g.GetComponent<MeshRenderer>().sharedMaterials } } });
                    UnityEngine.Object.DestroyImmediate(g);
                }
            d.variantes = l.ToArray(); d.pastos = viejo.pastos; d.distancia = viejo.distancia; d.extra = viejo.extra; d.maxExtra = viejo.maxExtra; d.densidadPasto = viejo.densidadPasto;
            return d;
        }

        // ---------- caballo ----------
        [Serializable] class Parte { public string nombre = null; public string[] huesos = null; public float[] v = null, n = null, uv = null, w = null; public int[] t = null, b = null; }
        [Serializable] class Archivo { public string[] nombres = null; public float[] puntos = null; public Parte[] partes = null; }

        internal static CaballoDatos Caballo()
        {
            var ar = JsonUtility.FromJson<Archivo>(File.ReadAllText(MuestraRinconPulperia.DIR + "/Modelos/caballo.json"));
            var pre = Resources.Load<GameObject>("Faena/Horse"); var sk = pre.GetComponentInChildren<SkinnedMeshRenderer>(); var bp = sk.sharedMesh.bindposes; var bo = sk.bones;
            // los puntos de los huesos dicen cómo pasar de Blender al espacio de la malla original (ajuste por mínimos cuadrados)
            var en = new Dictionary<string, int>(); for (int i = 0; i < bo.Length; i++) en[bo[i].name] = i;
            Matrix4x4 aa = Matrix4x4.zero, ba = Matrix4x4.zero; var pares = new List<(Vector4 a, Vector4 b)>();
            for (int i = 0; i < ar.nombres.Length; i++)
            {
                if (!en.TryGetValue(ar.nombres[i], out var k)) continue;
                var a = new Vector4(ar.puntos[i * 3], ar.puntos[i * 3 + 1], ar.puntos[i * 3 + 2], 1); Vector4 b = bp[k].inverse.MultiplyPoint3x4(Vector3.zero); b.w = 1; pares.Add((a, b));
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) { aa[r, c] += a[r] * a[c]; ba[r, c] += b[r] * a[c]; }
            }
            var M = ba * aa.inverse; float error = pares.Max(p => ((Vector3)(M * p.a) - (Vector3)p.b).magnitude), tam = sk.sharedMesh.bounds.size.magnitude;
            Debug.Log($"[Muestra] Caballo: {pares.Count} huesos, error de ajuste {error / tam:P2} del tamaño.");
            if (pares.Count < 20 || error > tam * 0.01f) throw new Exception("[Muestra] El caballo no calza con el esqueleto.");

            var huesos = ar.partes.SelectMany(p => p.huesos).Distinct().ToArray(); var ata = new Matrix4x4[huesos.Length]; var todos = pre.GetComponentsInChildren<Transform>();
            for (int i = 0; i < huesos.Length; i++)
                ata[i] = en.TryGetValue(huesos[i], out var k) ? bp[k] : todos.First(t => t.name == huesos[i]).worldToLocalMatrix * sk.transform.localToWorldMatrix;

            Mesh Malla(string nombre, string[] partes)
            {
                var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var ws = new List<BoneWeight>(); var ts = new List<int[]>(); var N = M.inverse.transpose; bool da = M.determinant < 0;
                foreach (var np in partes)
                {
                    var p = ar.partes.First(q => q.nombre == np); int ini = vs.Count; var mh = p.huesos.Select(h => Array.IndexOf(huesos, h)).ToArray();
                    for (int i = 0; i < p.v.Length / 3; i++)
                    {
                        vs.Add(M.MultiplyPoint3x4(new Vector3(p.v[i * 3], p.v[i * 3 + 1], p.v[i * 3 + 2]))); ns.Add(N.MultiplyVector(new Vector3(p.n[i * 3], p.n[i * 3 + 1], p.n[i * 3 + 2])).normalized); us.Add(new Vector2(p.uv[i * 2], p.uv[i * 2 + 1])); int j = i * 4;
                        ws.Add(new BoneWeight { boneIndex0 = mh[p.b[j]], boneIndex1 = mh[p.b[j + 1]], boneIndex2 = mh[p.b[j + 2]], boneIndex3 = mh[p.b[j + 3]], weight0 = p.w[j], weight1 = p.w[j + 1], weight2 = p.w[j + 2], weight3 = p.w[j + 3] });
                    }
                    var t = p.t.Select(q => q + ini).ToArray(); if (da) for (int i = 0; i < t.Length; i += 3) (t[i], t[i + 1]) = (t[i + 1], t[i]);
                    ts.Add(t);
                }
                var ruta = $"{MuestraRinconPulperia.DIR}/Modelos/{nombre}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(ruta); bool nueva = m == null; if (nueva) m = new Mesh(); else m.Clear();
                m.name = nombre; m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, us); m.boneWeights = ws.ToArray(); m.bindposes = ata; m.subMeshCount = ts.Count;
                for (int i = 0; i < ts.Count; i++) m.SetTriangles(ts[i], i);
                m.RecalculateBounds(); m.RecalculateTangents(); if (nueva) AssetDatabase.CreateAsset(m, ruta); EditorUtility.SetDirty(m); return m;
            }

            Material Mat(string n, string tex, string tono = "#ffffff", float br = 0.15f, float luz = 1, Texture2D rel = null) => MuestraRinconPulperia.Mundo("caballo_" + n, tex == null ? null : MuestraRinconPulperia.Tex(T + tex + "_color.png"), rel, 0, br, tono, 1, luz);
            Material casco = Mat("casco", null, "#3a322a", 0.3f), ojo = Mat("ojo", null, "#120c08", 0.9f);
            var pelo = MuestraRinconPulperia.Tex(T + "caballo_relieve.png", true);
            var d = Asset<CaballoDatos>("Assets/Resources/CaballoCriollo.asset");
            d.huesos = huesos; d.cuerpo = Malla("caballo_cuerpo", new[] { "cuerpo", "casco", "ojo", "oreja", "crin" }); d.apero = Malla("caballo_apero", new[] { "cuero", "metal", "manta", "carona", "cojinillo", "madera" });
            d.pelajes = new[] { ("zaino", "#7a4a2a", "#5c3420", "#241c18"), ("zaino", "#5a3a24", "#5c3420", "#241c18"), ("oscuro", "#2a2018", "#2c2420", "#1a1614"), ("alazan", "#a8754a", "#8a4a26", "#9a5a30"), ("gateado", "#c9a779", "#a07a48", "#2c221c"), ("overo", "#8a5a34", "#80442a", "#b09478"), ("tordillo", "#5c6168", "#8c8884", "#7c7874") }
                .Select(p => new CaballoDatos.Pelaje { nombre = p.Item1, clave = Conv.Hex(p.Item2), materiales = new[] { Mat(p.Item1, "caballo_" + p.Item1, br: 0.1f, luz: 1.2f, rel: pelo), casco, ojo, Mat("oreja_" + p.Item1, null, p.Item3), Mat("crin_" + p.Item1, "crin", p.Item4, 0.12f, 1.3f) } }).ToArray();
            d.materialesApero = new[] { Mat("cuero", "suela", "#c8a888", 0.25f), Mat("metal", null, "#8a867c", 0.6f), Mat("matra", "matra", br: 0.02f, luz: 1.2f), Mat("suela", "suela", br: 0.2f), Mat("cojinillo", "cojinillo", br: 0, luz: 1.15f), Mat("estribo", "suela", "#e0c098", 0.15f) };
            d.soga = Mat("soga", null, "#8f7a54", 0.02f);
            return d;
        }
    }
}
