using System;
using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Convierte un arquetipo en una persona: cambia prendas (sombrero, barba, pañuelo), tiñe piel, pelo y ropa, y modela cara y cuerpo
    /// según los RasgosModelo de la ficha. La cara se modela moviendo el espacio alrededor de la cabeza, así la piel, la barba y el pelo
    /// se mueven juntos y no hay que rehacer nada en Blender.
    /// </summary>
    public static class VestirModelo
    {
        enum Pieza { Otra, Sombrero, Pelo, Barba, Panuelo }

        static Pieza Que(string n) =>
            n.StartsWith("sombrero_") || n.StartsWith("kepi_") ? Pieza.Sombrero :
            n.StartsWith("pelo_") ? Pieza.Pelo :
            n.StartsWith("barba_") || n.StartsWith("bigote_") ? Pieza.Barba :
            n.StartsWith("panuelo_") ? Pieza.Panuelo : Pieza.Otra;

        /// guardar: a quién entregarle las mallas creadas para que las libere (en el editor); null = se comparten y quedan en memoria (en el juego).
        public static void Aplicar(GameObject inst, GameObject modelo, RasgosModelo r, Func<Mesh, Mesh> guardar)
        {
            var b = BasePersonajes.Instancia;
            var arq = b != null ? b.De(modelo) : null;
            if (arq == null) return;
            if (r != null && r.usar)
            {
                if (!arq.mujer) CambiarPiezas(inst, b, r);
                if (r.sinPanuelo) Sacar(inst, Pieza.Panuelo);
            }
            MaterialesBlender.Aplicar(inst);
            if (r != null && r.usar) { Tenir(inst, b, r); inst.transform.localScale *= r.altura; }
            Moldear(inst, r != null && r.usar ? r : null, guardar);
        }

        // ---------------- prendas ----------------
        static void Sacar(GameObject inst, Pieza p)
        {
            foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (Que(s.name) == p) { s.gameObject.SetActive(false); if (Application.isPlaying) UnityEngine.Object.Destroy(s.gameObject); else UnityEngine.Object.DestroyImmediate(s.gameObject); }
        }

        static bool Tiene(GameObject inst, Pieza p)
        {
            foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) if (Que(s.name) == p) return true;
            return false;
        }

        /// Trae una pieza de otro arquetipo: todos comparten el mismo esqueleto, así que alcanza con engancharla a los huesos del mismo nombre.
        static void Traer(GameObject inst, BasePersonajes b, string de, Pieza p)
        {
            var otro = b.Buscar(de);
            if (otro == null || otro.modelo == null) return;
            var huesos = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>()) huesos[t.name] = t;
            foreach (var s in otro.modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (Que(s.name) != p) continue;
                var go = new GameObject(s.name);
                go.transform.SetParent(inst.transform, false);
                go.transform.localPosition = s.transform.localPosition; go.transform.localRotation = s.transform.localRotation; go.transform.localScale = s.transform.localScale;
                var n = go.AddComponent<SkinnedMeshRenderer>();
                n.sharedMesh = s.sharedMesh; n.sharedMaterials = s.sharedMaterials;
                var hs = s.bones;
                for (int i = 0; i < hs.Length; i++) hs[i] = hs[i] != null && huesos.TryGetValue(hs[i].name, out var h) ? h : null;
                n.bones = hs;
                n.rootBone = s.rootBone != null && huesos.TryGetValue(s.rootBone.name, out var raiz) ? raiz : null;
                n.localBounds = s.localBounds;
            }
        }

        static void CambiarPiezas(GameObject inst, BasePersonajes b, RasgosModelo r)
        {
            if (r.sombrero != SombreroModelo.ElDelModelo)
            {
                Sacar(inst, Pieza.Sombrero); Sacar(inst, Pieza.Pelo);
                // el pelo de los que llevan sombrero está cortado por debajo de la copa: va siempre con su sombrero
                string de = r.sombrero == SombreroModelo.Ninguno ? "Capataz" : r.sombrero == SombreroModelo.Chambergo ? "Gaucho" : r.sombrero == SombreroModelo.ChambergoGastado ? "GauchoViejo" : "Soldado";
                if (r.sombrero != SombreroModelo.Ninguno) Traer(inst, b, de, Pieza.Sombrero);
                Traer(inst, b, de, Pieza.Pelo);
            }
            if (r.barba != BarbaModelo.LaDelModelo)
            {
                Sacar(inst, Pieza.Barba);
                string de = r.barba == BarbaModelo.Bigote ? "Capataz" : r.barba == BarbaModelo.BigoteFino ? "Soldado" : r.barba == BarbaModelo.BarbaCorta ? "Gaucho" : r.barba == BarbaModelo.BarbaLarga ? "GauchoViejo" : null;
                if (de != null) Traer(inst, b, de, Pieza.Barba);
            }
        }

        // ---------------- colores ----------------
        static readonly Dictionary<string, Material> tenidos = new Dictionary<string, Material>();

        static bool ColorPara(string m, RasgosModelo r, out Color c)
        {
            c = Color.white;
            if (m.Contains("_cc_piel_") || m.Contains("_cc_nails")) { c = r.piel; return r.cambiarPiel; }
            if (m.EndsWith("_alfa")) { c = r.pelo; return r.cambiarPelo && !m.Contains("eyelash"); }
            if (m.EndsWith("_ropamed")) { c = r.arriba; return r.cambiarArriba; }
            if (m.Contains("_ropaabajo")) { c = r.abajo; return r.cambiarAbajo; }
            if (m.EndsWith("_panuelo")) { c = r.panuelo; return r.cambiarPanuelo; }
            if (m.EndsWith("_faja")) { c = r.faja; return r.cambiarFaja; }
            if (m.EndsWith("_sombrero") || m.EndsWith("_kepi")) { c = r.colorSombrero; return r.cambiarSombrero; }
            return false;
        }

        static void Tenir(GameObject inst, BasePersonajes b, RasgosModelo r)
        {
            foreach (var s in inst.GetComponentsInChildren<Renderer>(true))
            {
                var ms = s.sharedMaterials;
                bool toco = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    string n = ms[i].name.Replace(" (textura)", "");
                    // el torso usa la media de la cara, para que no se note el corte en el cuello; las manos, la suya
                    if (!ColorPara(n, r, out var c) || !b.Media(n.Replace("_piel_body", "_piel_head"), out var media)) continue;
                    // pollera de dos telas: las dos se miden con la más clara, así la otra queda del mismo color y más oscura
                    if (n.EndsWith("_ropaabajo") && b.Media(n + "2", out var otra) && otra.sqrMagnitude > media.sqrMagnitude) media = otra;
                    string clave = n + ColorUtility.ToHtmlStringRGB(c);
                    if (!tenidos.TryGetValue(clave, out var m) || m == null)
                    {
                        var l = c.linear;
                        if (n.Contains("_cc_piel_") || n.Contains("_cc_nails")) l = l * 0.66f;      // la piel clara al sol se quemaba y quedaba como una máscara
                        float K(float pedido, float hay) => Mathf.Max(pedido / Mathf.Max(hay, 0.002f), 0.03f);
                        var k = new Vector3(K(l.r, media.x), K(l.g, media.y), K(l.b, media.z));
                        k *= Mathf.Min(1f, 9f / Mathf.Max(k.x, Mathf.Max(k.y, k.z)));      // telas muy oscuras: se aclaran hasta un límite, sin virar de color
                        m = new Material(ms[i]) { name = ms[i].name, hideFlags = HideFlags.DontSave };
                        m.SetColor("_BaseColor", new Color(k.x, k.y, k.z).gamma);
                        tenidos[clave] = m;
                    }
                    ms[i] = m; toco = true;
                }
                if (toco) s.sharedMaterials = ms;
            }
        }

        // ---------------- cara y cuerpo ----------------
        static readonly Dictionary<string, Mesh> moldeadas = new Dictionary<string, Mesh>();

        static float Suave(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float G(float x, float cx, float sx, float y, float cy, float sy) { float u = (x - cx) / sx, v = (y - cy) / sy; float e = u * u + v * v; return e > 9 ? 0 : Mathf.Exp(-e); }

        /// Movimiento del espacio alrededor de la cara. o: punto entre los ojos; e: tamaño de la cabeza respecto de la de referencia.
        struct Molde
        {
            public RasgosModelo r; public Vector3 o; public float e;

            public Vector3 Cara(Vector3 p)
            {
                var d = (p - o) / e;
                if (d.y < -0.2f || d.y > 0.1f) return p;
                float ax = Mathf.Abs(d.x), y = d.y, f = Suave(-0.09f, -0.03f, d.z), lado = Suave(-0.13f, -0.05f, d.z);
                float x = 0, v = 0, z = 0, k;
                x += r.ancho * 0.09f * ax * Suave(0.075f, 0.02f, y) * Suave(-0.19f, -0.11f, y);
                x += r.mandibula * 0.009f * G(ax, 0.052f, 0.03f, y, -0.085f, 0.03f) * lado;
                k = G(ax, 0, 0.032f, y, -0.112f, 0.022f) * f; z += r.menton * 0.008f * k; v -= r.menton * 0.008f * k;
                k = G(ax, 0.042f, 0.024f, y, -0.060f, 0.028f) * lado; x += r.mejillas * 0.010f * k; z += r.mejillas * 0.005f * k;
                k = G(ax, 0.052f, 0.022f, y, -0.028f, 0.018f) * lado; x += r.pomulos * 0.006f * k; z += r.pomulos * 0.004f * k;
                k = G(ax, 0, 0.014f, y, -0.034f, 0.019f) * f; z += r.nariz * 0.008f * k; v -= r.nariz * 0.004f * k;
                k = G(ax, 0.013f, 0.011f, y, -0.040f, 0.014f) * f; x += r.narizAncha * 0.005f * k;
                k = G(ax, 0.025f, 0.03f, y, 0.022f, 0.012f) * f; z += r.cejas * 0.005f * k; v -= r.cejas * 0.0025f * k;
                k = G(ax, 0.024f, 0.013f, y, -0.066f, 0.014f) * f; x += r.boca * 0.006f * k;
                k = G(ax, 0, 0.022f, y, -0.066f, 0.012f) * f; z += r.labios * 0.004f * k; v += r.labios * 0.0025f * k * Mathf.Clamp((y + 0.066f) / 0.006f, -1, 1);
                x += r.ojos * 0.0035f * G(ax, 0.032f, 0.024f, y, 0, 0.02f) * f;
                return p + new Vector3(Mathf.Sign(d.x) * x, v, z) * e;
            }

            public Vector3 Cuerpo(Vector3 p)
            {
                float cuello = o.y - 0.17f * e, cadera = o.y * 0.575f;
                if (p.y > cuello) return p;
                float w = Suave(cuello, cuello - 0.13f, p.y) * (0.45f + 0.55f * Suave(cadera - 0.3f, cadera, p.y)) * Suave(0.05f, 0.25f, p.y);
                float x = r.contextura * 0.12f * w * Mathf.Clamp(p.x, -0.17f, 0.17f), z = r.contextura * 0.12f * w * Mathf.Clamp(p.z, -0.13f, 0.13f);
                float u = (p.y - cadera - 0.12f) / 0.14f, k = r.panza * Mathf.Exp(-u * u);
                z += k * 0.09f * Suave(-0.04f, 0.08f, p.z) * Mathf.Clamp01(1 - p.x * p.x / 0.05f);
                x += k * 0.03f * Mathf.Clamp(p.x / 0.15f, -1, 1);
                return p + new Vector3(x, 0, z);
            }
        }

        // gestos que la barba tiene que acompañar (los que mueven la boca), con los nombres de los modelos de hombre
        static readonly string[] GESTOS_BOCA = { "Mouth_Open", "V_Tight_O", "V_Wide", "Mouth_Smile_L", "Mouth_Smile_R", "Mouth_Frown_L", "Mouth_Frown_R" };

        static readonly Dictionary<Mesh, Mesh> livianas = new Dictionary<Mesh, Mesh>();

        /// Borra las mallas guardadas que ya no usa nadie (al cambiar de mundo, ver MemoriaPersonajes).
        internal static int SoltarMallas(HashSet<Mesh> uso) => MemoriaPersonajes.Soltar(moldeadas, uso) + MemoriaPersonajes.Soltar(livianas, uso);

        static bool Sirve(string forma) => CaraBlender.Usa(forma) || Array.IndexOf(GESTOS_BOCA, forma) >= 0;

        /// ¿Trae expresiones de más? Las mallas con pocas formas y las que tienen gestos propios del juego ("Hablar", como Obregón) quedan como están.
        static bool TieneDeMas(Mesh m)
        {
            if (m.blendShapeCount < 8) return false;
            bool sobra = false;
            for (int i = 0; i < m.blendShapeCount; i++)
            {
                string n = m.GetBlendShapeName(i);
                if (n.Substring(n.LastIndexOf('.') + 1) == "Hablar") return false;
                if (!Sirve(n)) sobra = true;
            }
            return sobra;
        }

        /// Deja en la malla solo los gestos que el juego usa. Lo llama el importador de los modelos: así el resto ni se carga.
        public static bool SacarFormasSinUso(Mesh m)
        {
            if (!TieneDeMas(m)) return false;
            var quedan = new List<(string n, float peso, Vector3[] dv, Vector3[] dn)>();
            for (int i = 0; i < m.blendShapeCount; i++)
            {
                string n = m.GetBlendShapeName(i);
                if (!Sirve(n)) continue;
                var dv = new Vector3[m.vertexCount]; var dn = new Vector3[m.vertexCount];
                int f = m.GetBlendShapeFrameCount(i) - 1; m.GetBlendShapeFrameVertices(i, f, dv, dn, null);
                bool mueve = false; foreach (var d in dv) if (d.sqrMagnitude > 1e-10f) { mueve = true; break; }
                if (mueve) quedan.Add((n, m.GetBlendShapeFrameWeight(i, f), dv, dn));
            }
            m.ClearBlendShapes();
            foreach (var q in quedan) m.AddBlendShapeFrame(q.n, q.peso, q.dv, q.dn, null);
            return true;
        }

        /// La malla sin gestos de más. Los modelos ya llegan limpios del importador y se usan directo; si alguno no pasó por ahí, se limpia una copia compartida.
        static Mesh Liviana(Mesh m0)
        {
            if (livianas.TryGetValue(m0, out var m) && m != null) return m;
            if (!TieneDeMas(m0)) return m0;
            m = UnityEngine.Object.Instantiate(m0); m.name = m0.name; m.hideFlags = HideFlags.DontSave;
            SacarFormasSinUso(m);
            return livianas[m0] = m;
        }

        static void Moldear(GameObject inst, RasgosModelo r, Func<Mesh, Mesh> guardar)
        {
            SkinnedMeshRenderer ojos = null, dientes = null, piel = null;
            var todas = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var s in todas)
            {
                if (s.name.EndsWith("_Eye")) ojos = s; else if (s.name.EndsWith("_Teeth")) dientes = s; else if (s.name == "CC_Base_Body") piel = s;
            }
            if (ojos == null || dientes == null || piel == null || !piel.sharedMesh.isReadable) return;
            foreach (var s in todas) if (s.sharedMesh != null && s.sharedMesh.isReadable) s.sharedMesh = Liviana(s.sharedMesh);
            bool cara = r != null && r.CambiaCara, cuerpo = r != null && r.CambiaCuerpo;
            var bo = ojos.sharedMesh.bounds;
            var molde = new Molde { r = r, o = new Vector3(0, bo.center.y, bo.max.z), e = Mathf.Clamp((bo.center.y - dientes.sharedMesh.bounds.center.y) / 0.068f, 0.8f, 1.2f) };
            float bajoCara = molde.o.y - 0.2f * molde.e;
            foreach (var s in todas)
            {
                var m0 = s.sharedMesh;
                if (m0 == null || !m0.isReadable) continue;
                bool gestos = Que(s.name) == Pieza.Barba && m0.blendShapeCount == 0;
                bool enCara = cara && m0.bounds.max.y > bajoCara && s != dientes && !s.name.EndsWith("_Tongue");
                if (!gestos && !enCara && !cuerpo) continue;
                string clave = m0.name + m0.GetEntityId() + "|" + (cara || cuerpo ? r.ClaveForma : "") + (gestos ? "|" + piel.sharedMesh.GetEntityId() : "");
                Mesh m = null;
                if (guardar == null) moldeadas.TryGetValue(clave, out m);
                if (m == null)
                {
                    m = UnityEngine.Object.Instantiate(m0);
                    m.name = m0.name; m.hideFlags = HideFlags.DontSave;
                    if (gestos) PasarGestos(m, piel.sharedMesh);
                    if (enCara || cuerpo) Mover(m, molde, enCara, cuerpo, s == ojos, s == piel);
                    if (guardar != null) guardar(m); else moldeadas[clave] = m;
                }
                s.sharedMesh = m;
            }
        }

        static void Mover(Mesh m, Molde q, bool enCara, bool cuerpo, bool ojos, bool conNormales)
        {
            var vs = m.vertices;
            var ns = conNormales && enCara ? m.normals : null;
            if (ojos && enCara)
            {
                // cada ojo se mueve entero, sin deformarse
                var c = q.o + new Vector3(0.032f * q.e, 0, 0);
                var d = q.Cara(c) - c;
                for (int i = 0; i < vs.Length; i++) vs[i] += new Vector3(Mathf.Sign(vs[i].x) * d.x, d.y, d.z);
            }
            else for (int i = 0; i < vs.Length; i++)
            {
                var p = vs[i];
                if (enCara)
                {
                    var n = q.Cara(p);
                    if (ns != null && (n - p).sqrMagnitude > 1e-9f)
                    {
                        // la normal acompaña: se mide cómo quedaron dos direcciones de la superficie
                        var t = Vector3.Cross(ns[i], Mathf.Abs(ns[i].y) < 0.9f ? Vector3.up : Vector3.right).normalized; var b = Vector3.Cross(ns[i], t);
                        const float H = 0.002f;
                        ns[i] = Vector3.Cross((q.Cara(p + t * H) - n) / H, (q.Cara(p + b * H) - n) / H).normalized;      // (sin dividir, Unity toma el producto por cero)
                    }
                    p = n;
                }
                vs[i] = cuerpo ? q.Cuerpo(p) : p;
            }
            m.vertices = vs;
            if (ns != null) m.normals = ns;
            m.RecalculateBounds();
        }

        /// La barba copia los gestos de la boca del punto de piel más cercano: si no, al hablar los labios la atraviesan.
        static void PasarGestos(Mesh barba, Mesh piel)
        {
            var pv = piel.vertices; var bv = barba.vertices;
            float bajo = barba.bounds.min.y - 0.02f, alto = barba.bounds.max.y + 0.02f;
            const float C = 0.012f;
            var celdas = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Celda(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / C), Mathf.FloorToInt(p.y / C), Mathf.FloorToInt(p.z / C));
            for (int i = 0; i < pv.Length; i++)
            {
                if (pv[i].y < bajo || pv[i].y > alto || pv[i].z < 0) continue;
                var c = Celda(pv[i]);
                if (!celdas.TryGetValue(c, out var l)) celdas[c] = l = new List<int>();
                l.Add(i);
            }
            var cerca = new int[bv.Length]; var peso = new float[bv.Length];
            for (int i = 0; i < bv.Length; i++)
            {
                cerca[i] = -1; float mejor = 1f; var c = Celda(bv[i]);
                for (int radio = 1; radio <= 3 && cerca[i] < 0; radio++)
                    for (int x = -radio; x <= radio; x++) for (int y = -radio; y <= radio; y++) for (int z = -radio; z <= radio; z++)
                        if (celdas.TryGetValue(c + new Vector3Int(x, y, z), out var l))
                            foreach (int k in l) { float d = (pv[k] - bv[i]).sqrMagnitude; if (d < mejor) { mejor = d; cerca[i] = k; } }
                if (cerca[i] >= 0) peso[i] = 1f - Suave(0.02f, 0.05f, Mathf.Sqrt(mejor));
            }
            var de = new Vector3[pv.Length]; var a = new Vector3[bv.Length];
            foreach (var g in GESTOS_BOCA)
            {
                int k = piel.GetBlendShapeIndex(g);
                if (k < 0) continue;
                piel.GetBlendShapeFrameVertices(k, 0, de, null, null);
                for (int i = 0; i < bv.Length; i++) a[i] = cerca[i] >= 0 ? de[cerca[i]] * peso[i] : Vector3.zero;
                barba.AddBlendShapeFrame(g, 100f, a, null, null);
            }
        }
    }
}
