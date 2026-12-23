using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Los puntos donde se apoya el jinete (asiento, estribos y riendas), medidos sobre la malla del caballo y colgados de sus huesos:
    /// siguen al lomo cuando se mueve y sirven para cualquier caballo. Si el caballo no trae recado propio, lo arma a la medida del lomo.
    /// AnimPersonaje.Jinete acomoda al jinete sobre estos puntos.
    /// </summary>
    [DefaultExecutionOrder(60)]   // las riendas se dibujan cuando el jinete ya tiene puesta la mano
    public class SillaMontar : MonoBehaviour
    {
        /// Del asiento al apoyo del pie (en el espacio del caballo): la rodilla queda doblada sin ir encogida.
        const float LARGO_ESTRIBO = 0.65f;
        const int PUNTOS = 9;

        public Transform asiento;
        public readonly Transform[] estribos = new Transform[2];   // 0 el lado +X del jinete, 1 el otro (como las piernas de AnimPersonaje)
        /// La mano que lleva las riendas; null: quedan flojas sobre la cruz.
        public Transform mano;
        readonly Transform[] freno = new Transform[2];
        readonly LineRenderer[] riendas = new LineRenderer[2];

        class Medida { public Vector3 asiento, estribo, bocado; public Mesh cuero, lana, suela, estribos; }
        static readonly Dictionary<Mesh, Medida> medidas = new Dictionary<Mesh, Medida>();

        /// Mide el caballo y le pone los puntos (y el recado, si no lo trae). Null si el caballo es el de formas simples.
        public static SillaMontar Poner(Bicho b)
        {
            if (b == null || b.modelo == null) return null;
            Transform lomo = null, cabeza = null, adelante = null;
            foreach (var t in b.modelo.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Torso2") lomo = t; else if (t.name == "Torso3") adelante = t; else if (t.name == "Head") cabeza = t;
            }
            var pieles = System.Array.FindAll(b.modelo.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name != CaballoDatos.LEJANO);
            if (lomo == null || adelante == null || cabeza == null || pieles.Length == 0) return null;
            var clave = pieles[0].sharedMesh;
            if (!medidas.TryGetValue(clave, out var m) || m.suela == null && m.lana == null && pieles.Length == 1)
            {
                m = Medir(b.raiz, pieles, lomo, adelante, cabeza);
                medidas[clave] = m;
            }
            var s = b.raiz.gameObject.AddComponent<SillaMontar>();
            s.asiento = Punto("asiento", b.raiz, lomo, m.asiento);
            for (int i = 0; i < 2; i++)
            {
                float lado = i == 0 ? -1 : 1;   // el caballo mira a -z y el jinete a +z de su propio espacio: +X del jinete es -X del caballo
                s.estribos[i] = Punto("estribo", b.raiz, lomo, new Vector3(lado * m.estribo.x, m.estribo.y, m.estribo.z));
                s.freno[i] = Punto("freno", b.raiz, cabeza, new Vector3(lado * m.bocado.x, m.bocado.y, m.bocado.z));
            }
            if (m.lana != null)
            {
                Pieza("pelero", m.lana, "#8d8370", b.raiz, lomo); Pieza("cojinillo", m.suela, "#4a3220", b.raiz, lomo);
                Pieza("cinchas", m.cuero, "#3a2618", b.raiz, lomo); Pieza("estribos", m.estribos, "#6e5236", b.raiz, lomo);
            }
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("rienda"); go.transform.SetParent(b.raiz, false);
                var r = s.riendas[i] = go.AddComponent<LineRenderer>();
                r.useWorldSpace = true; r.positionCount = PUNTOS; r.widthMultiplier = 0.018f; r.sharedMaterial = Paleta.Mat("#3a2618");
            }
            return s;
        }

        static Transform Punto(string nombre, Transform raiz, Transform hueso, Vector3 local)
        {
            var t = new GameObject(nombre).transform;
            t.SetPositionAndRotation(raiz.TransformPoint(local), raiz.rotation);
            t.SetParent(hueso, true);
            return t;
        }

        static void Pieza(string nombre, Mesh malla, string color, Transform raiz, Transform hueso)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(raiz, false);
            go.transform.SetParent(hueso, true);
            go.AddComponent<MeshFilter>().sharedMesh = malla;
            go.AddComponent<MeshRenderer>().sharedMaterial = Paleta.Mat(color);
        }

        // ---------- medir la malla (en el espacio del caballo: mira a -z) ----------
        static Medida Medir(Transform raiz, SkinnedMeshRenderer[] pieles, Transform lomo, Transform adelante, Transform cabeza)
        {
            var tri = new List<Vector3>(); var estr = new List<Vector3>();
            var temp = new Mesh();
            foreach (var sk in pieles)
            {
                sk.BakeMesh(temp, true);
                var M = raiz.worldToLocalMatrix * sk.transform.localToWorldMatrix;
                var v = temp.vertices;
                for (int k = 0; k < temp.subMeshCount; k++)
                {
                    bool esEstribo = k < sk.sharedMaterials.Length && sk.sharedMaterials[k] != null && sk.sharedMaterials[k].name.Contains("estribo");
                    foreach (int i in temp.GetIndices(k)) (esEstribo ? estr : tri).Add(M.MultiplyPoint3x4(v[i]));
                }
            }
            if (Application.isPlaying) Destroy(temp); else DestroyImmediate(temp);

            var m = new Medida();
            var pl = raiz.InverseTransformPoint(lomo.position); var pa = raiz.InverseTransformPoint(adelante.position); var pc = raiz.InverseTransformPoint(cabeza.position);
            float z = Mathf.Lerp(pl.z, pa.z, 0.18f), yc = pl.y - 0.06f;
            // el bocado: a los tres cuartos del hocico, a los costados
            var punta = pc; foreach (var p in tri) if (p.z < punta.z) punta = p;
            var boca = Vector3.Lerp(pc, punta, 0.72f); float ancho = 0.03f;
            foreach (var p in tri) if (Mathf.Abs(p.z - boca.z) < 0.05f && Mathf.Abs(p.y - boca.y) < 0.08f) ancho = Mathf.Max(ancho, p.x);
            m.bocado = new Vector3(ancho + 0.012f, boca.y, boca.z);

            bool propio = estr.Count > 0;
            if (propio)
            {
                m.asiento = new Vector3(0, yc + Radio(tri, yc, z, 0), z);
                var e = new Bounds(); bool pri = true;
                foreach (var p in estr) if (p.x > 0) { if (pri) { e = new Bounds(p, Vector3.zero); pri = false; } else e.Encapsulate(p); }
                m.estribo = new Vector3(e.center.x, e.min.y + 0.02f, e.center.z);
                return m;
            }
            // recado a la medida: matra de lana, cojinillo, cincha y estribos con sus correas
            m.lana = Manta(tri, yc, z, 0.40f, 1.45f, 0.012f, 0.014f, 0);
            m.suela = Manta(tri, yc, z, 0.30f, 1.10f, 0.040f, 0.035f, 0.05f);
            m.asiento = new Vector3(0, yc + Radio(tri, yc, z, 0) + 0.075f, z);
            float ze = z - 0.10f, ye = m.asiento.y - LARGO_ESTRIBO, xe = 0;
            for (float y = ye; y < yc + 0.1f; y += 0.06f) xe = Mathf.Max(xe, Ancho(tri, y, ze));
            m.estribo = new Vector3(xe + 0.055f, ye, ze);
            var vs = new List<Vector3>(); var ts = new List<int>();
            for (int i = 0; i <= 28; i++)   // cincha: da toda la vuelta
            {
                float a = i / 28f * Mathf.PI * 2; var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                float r = Radio(tri, yc, z - 0.02f, a) + (Mathf.Cos(a) > 0.3f ? 0.088f : 0.020f);
                vs.Add(new Vector3(0, yc, z + 0.025f) + d * r); vs.Add(new Vector3(0, yc, z - 0.065f) + d * r);
                if (i > 0) { int q = vs.Count - 4; Cara(ts, q, q + 1, q + 3, q + 2); }
            }
            var ve = new List<Vector3>(); var te = new List<int>();
            for (int s = -1; s <= 1; s += 2)
            {
                float a = 0.95f, r = Radio(tri, yc, ze, a) + 0.085f;
                var arr = new Vector3(s * Mathf.Sin(a) * r, yc + Mathf.Cos(a) * r, ze); var aba = new Vector3(s * m.estribo.x, ye + 0.15f, ze);
                var medio = new Vector3(s * Mathf.Max(Mathf.Abs(arr.x), xe + 0.03f), Mathf.Lerp(arr.y, aba.y, 0.4f), ze);
                Tabla(vs, ts, arr, medio, 0.012f, 0.05f); Tabla(vs, ts, medio, aba, 0.012f, 0.05f);
                float w = 0.065f; var c = new Vector3(s * m.estribo.x, ye, ze);
                Tabla(ve, te, c + new Vector3(-w, 0, 0), c + new Vector3(w, 0, 0), 0.02f, 0.09f);
                Tabla(ve, te, c + new Vector3(-w, 0, 0), c + new Vector3(-0.02f, 0.15f, 0), 0.016f, 0.05f);
                Tabla(ve, te, c + new Vector3(w, 0, 0), c + new Vector3(0.02f, 0.15f, 0), 0.016f, 0.05f);
            }
            m.cuero = Malla("cinchas", vs, ts); m.estribos = Malla("estribos", ve, te);
            return m;
        }

        /// Distancia del eje del cuerpo a la piel en un corte, en la dirección del ángulo (0 hacia arriba).
        static float Radio(List<Vector3> tri, float yc, float z, float ang)
        {
            var d = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0);
            return Lejos(tri, new Vector3(0, yc, z), d);
        }
        static float Ancho(List<Vector3> tri, float y, float z) => Lejos(tri, new Vector3(0, y, z), Vector3.right);

        static float Lejos(List<Vector3> tri, Vector3 o, Vector3 d)
        {
            float mejor = 0;
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                Vector3 a = tri[i], b = tri[i + 1], c = tri[i + 2];
                if (a.z < o.z && b.z < o.z && c.z < o.z || a.z > o.z && b.z > o.z && c.z > o.z) continue;
                var e1 = b - a; var e2 = c - a; var h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h);
                if (Mathf.Abs(det) < 1e-10f) continue;
                var s = o - a; float u = Vector3.Dot(s, h) / det; if (u < -0.001f || u > 1.001f) continue;
                var q = Vector3.Cross(s, e1); float v = Vector3.Dot(d, q) / det; if (v < -0.001f || u + v > 1.001f) continue;
                mejor = Mathf.Max(mejor, Vector3.Dot(e2, q) / det);
            }
            return mejor;
        }

        /// Paño tendido sobre el lomo, con canto: baja hasta el ángulo pedido a cada lado; 'borde' levanta adelante y atrás (los bastos).
        static Mesh Manta(List<Vector3> tri, float yc, float z, float medioLargo, float baja, float sal, float grueso, float borde)
        {
            const int NU = 9, NV = 17;
            var v = new List<Vector3>(); var t = new List<int>(); var radios = new float[NU, NV];
            for (int i = 0; i < NU; i++) for (int j = 0; j < NV; j++) radios[i, j] = Radio(tri, yc, z + Mathf.Lerp(-medioLargo, medioLargo, i / (NU - 1f)), Mathf.Lerp(-baja, baja, j / (NV - 1f)));
            for (int capa = 0; capa < 2; capa++)
                for (int i = 0; i < NU; i++)
                    for (int j = 0; j < NV; j++)
                    {
                        float a = Mathf.Lerp(-baja, baja, j / (NV - 1f)), u = i / (NU - 1f) * 2 - 1;
                        float r = radios[i, j] + sal + (capa == 0 ? grueso : -sal * 0.5f) + (capa == 0 ? borde * u * u * Mathf.Exp(-a * a * 2.5f) : 0);
                        v.Add(new Vector3(Mathf.Sin(a) * r, yc + Mathf.Cos(a) * r, z + u * medioLargo));
                    }
            int n = NU * NV;
            for (int i = 0; i < NU - 1; i++) for (int j = 0; j < NV - 1; j++) { int q = i * NV + j; Cara(t, q, q + NV, q + NV + 1, q + 1); }
            for (int i = 0; i < NU - 1; i++) { Cara(t, i * NV, i * NV + n, (i + 1) * NV + n, (i + 1) * NV); int k = NV - 1; Cara(t, i * NV + k, (i + 1) * NV + k, (i + 1) * NV + k + n, i * NV + k + n); }
            for (int j = 0; j < NV - 1; j++) { Cara(t, j, j + 1, j + 1 + n, j + n); int k = (NU - 1) * NV; Cara(t, k + j, k + j + n, k + j + 1 + n, k + j + 1); }
            return Malla("manta", v, t);
        }

        static void Cara(List<int> t, int a, int b, int c, int d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }

        /// Tabla de a hasta b: fina en el plano x-y y ancha a lo largo del caballo.
        static void Tabla(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float fina, float ancha)
        {
            var d = (b - a).normalized; var n = new Vector3(d.y, -d.x, 0) * fina * 0.5f; var w = Vector3.forward * ancha * 0.5f; int q = v.Count;
            foreach (var p in new[] { a, b }) { v.Add(p - n - w); v.Add(p + n - w); v.Add(p + n + w); v.Add(p - n + w); }
            for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Cara(t, q + i, q + j, q + 4 + j, q + 4 + i); }
            Cara(t, q + 3, q + 2, q + 1, q); Cara(t, q + 4, q + 5, q + 6, q + 7);
        }

        /// Malla de caras planas, vista de los dos lados (son piezas finas).
        static Mesh Malla(string nombre, List<Vector3> v, List<int> t)
        {
            var vs = new List<Vector3>(); var ts = new List<int>();
            for (int lado = 0; lado < 2; lado++)
                for (int i = 0; i < t.Count; i += 3)
                {
                    ts.Add(vs.Count); ts.Add(vs.Count + 1); ts.Add(vs.Count + 2);
                    vs.Add(v[t[i]]); vs.Add(v[t[i + 1 + lado]]); vs.Add(v[t[i + 2 - lado]]);
                }
            var m = new Mesh { name = nombre, hideFlags = HideFlags.DontSave };
            m.SetVertices(vs); m.SetTriangles(ts, 0); m.SetUVs(0, vs.ConvertAll(p => new Vector2(p.x + p.y, p.z) * 2));
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        void LateUpdate()
        {
            if (asiento == null) return;
            var fin = mano != null ? mano.position : asiento.position - asiento.forward * 0.36f + asiento.up * 0.02f;
            for (int i = 0; i < 2; i++)
            {
                if (riendas[i] == null || freno[i] == null) continue;
                var a = freno[i].position; float cae = mano != null ? 0.05f : 0.12f;
                // pasan por el costado del cogote: a mitad de camino van abiertas
                var medio = Vector3.Lerp(a, fin, 0.5f) + (a - freno[1 - i].position).normalized * 0.19f;
                for (int k = 0; k < PUNTOS; k++)
                {
                    float t = k / (PUNTOS - 1f);
                    var p = (1 - t) * (1 - t) * a + 2 * t * (1 - t) * medio + t * t * fin;
                    riendas[i].SetPosition(k, p + Vector3.down * (4 * t * (1 - t) * cae));
                }
            }
        }
    }
}
