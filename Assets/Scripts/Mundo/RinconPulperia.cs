using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Argentina1860
{
    /// <summary>
    /// Muestra de arte: viste la Pulperia ya armada con paredes, techo, tejas y vereda modelados, y dibuja las matas del patio.
    /// Las piezas se cuelgan de las paredes y del techo que arma Pulperia, así se bajan y se ocultan igual al entrar.
    /// Solo la usa la escena Muestras/RinconPulperia; el pago no la tiene.
    /// </summary>
    public class RinconPulperia : MonoBehaviour
    {
        [Serializable]
        public struct Mata { public int tipo; public Vector3 pos; public float giro, escala, alto; }

        [Serializable]
        public class TipoMata { public Mesh malla; public Material[] materiales; public Matrix4x4 matriz = Matrix4x4.identity; }

        public Pulperia pulperia;
        public Transform pielFrente, pielFondo, pielIzquierda, pielDerecha, techo, tejas;
        public Vector3 chimenea = new Vector3(7.6f, 5.6f, 2.9f);
        [Tooltip("Suelo de tierra: se oscurece y brilla con la lluvia")]
        public Renderer patio;
        [Tooltip("Hay interior nuevo: se oculta el que arma Pulperia")]
        public bool interiorNuevo;
        [Tooltip("Llamas de faroles y velas")]
        public Light[] llamas = new Light[0];
        [Tooltip("Árboles y caballo nuevos: se usan mientras esta escena está abierta")]
        public BosqueDatos arboles;
        public CaballoDatos caballo;
        public TipoMata[] tipos = new TipoMata[0];
        public Mata[] matas = new Mata[0];

        /// Las matas de un cuadro del patio. Solo se dibujan los cuadros que ve la cámara.
        class Zona { public Bounds caja; public Matrix4x4[][] porTipo; }
        const float LADO_ZONA = 5f;
        readonly List<Zona> zonas = new List<Zona>(), aLaVista = new List<Zona>();
        readonly Plane[] planos = new Plane[6];
        readonly Matrix4x4[] lote = new Matrix4x4[1023];
        Bounds caja;

        void Awake() { BosqueViento.DatosMuestra = arboles; ModelosFauna.CaballoNuevo = caballo; }
        void OnEnable() { RenderPipelineManager.beginCameraRendering += DibujarMatas; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= DibujarMatas; }
        void OnDestroy() { if (BosqueViento.DatosMuestra == arboles) BosqueViento.DatosMuestra = null; if (ModelosFauna.CaballoNuevo == caballo) ModelosFauna.CaballoNuevo = null; }

        IEnumerator Start()
        {
            PrepararMatas();
            if (pulperia == null) yield break;
            while (!pulperia.Generado) yield return null;
            var g = pulperia.transform.Find(ProceduralBase.NOMBRE_GENERADO + "/pulperia");
            if (g == null) yield break;
            if (interiorNuevo) OcultarInterior(g);
            AbrirHueco(pielDerecha, Pulperia.SERVICIO, Pulperia.SERV_A, Pulperia.SERV_H);
            foreach (Transform t in g)
            {
                var p = t.localPosition;
                if (t.name == "pared") Colgar(Mathf.Abs(p.z) > 1 ? (p.z < 0 ? pielFrente : pielFondo) : (p.x < 0 ? pielIzquierda : pielDerecha), t);
                else if (t.name == "alero") Colgar(tejas, t);
                else if (t.name == "techo")
                {
                    foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;   // techo liso y letras anteriores
                    Colgar(techo, t);
                }
            }
            if (techo != null) Humo.Poner(techo, chimenea, true, 0.8f);
        }

        /// Apaga lo que dibuja Pulperia adentro (piso, mostrador, muebles). Las colisiones y la luz quedan.
        static void OcultarInterior(Transform g)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var t = r.transform;
                while (t != g && t.parent != g) t = t.parent;
                if (t == g || (t.name != "pared" && t.name != "alero" && t.name != "techo")) r.enabled = false;
            }
        }

        static readonly int idColor = Shader.PropertyToID("_BaseColor"), idBrillo = Shader.PropertyToID("_Smoothness");
        MaterialPropertyBlock bloque;
        float humedadPuesta = -1;

        void Mojar()
        {
            if (patio == null || Mathf.Abs(Ambiente.Humedad - humedadPuesta) < 0.01f) return;
            humedadPuesta = Ambiente.Humedad;
            bloque ??= new MaterialPropertyBlock();
            float k = Mathf.Lerp(1, 0.8f, humedadPuesta);
            bloque.SetColor(idColor, new Color(k, k, k, 1));
            bloque.SetFloat(idBrillo, Mathf.Lerp(1, 1.8f, humedadPuesta));
            patio.SetPropertyBlock(bloque);
        }

        /// Recorta el revoque (de afuera y de adentro) donde está la puerta de servicio. Trabaja sobre una copia: los modelos no cambian.
        static void AbrirHueco(Transform pieza, float z, float ancho, float alto)
        {
            if (pieza == null) return;
            foreach (var mf in pieza.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m == null || !m.isReadable || !mf.name.EndsWith("_der") || mf.name.StartsWith("colgado")) continue;
                var v = m.vertices; var n = m.normals; var u = m.uv; var tan = m.tangents;
                var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<Vector4>(); var subs = new List<List<int>>();
                // el pedazo de un polígono que queda de un lado de un plano
                List<Vector3> Corte(List<Vector3> pol, Func<Vector3, float> f, bool positivo)
                {
                    var r = new List<Vector3>();
                    for (int i = 0; i < pol.Count; i++)
                    {
                        var a = pol[i]; var b = pol[(i + 1) % pol.Count]; float fa = f(a) * (positivo ? 1 : -1), fb = f(b) * (positivo ? 1 : -1);
                        if (fa >= 0) r.Add(a);
                        if (fa * fb < 0) r.Add(Vector3.Lerp(a, b, fa / (fa - fb)));
                    }
                    return r;
                }
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var t = m.GetTriangles(s); var nuevo = new List<int>(); subs.Add(nuevo);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        int ia = t[i], ib = t[i + 1], ic = t[i + 2]; Vector3 A = v[ia], B = v[ib], C = v[ic];
                        void Poner(List<Vector3> pol)
                        {
                            if (pol.Count < 3) return; int b0 = nv.Count; var e0 = B - A; var e1 = C - A; float d00 = Vector3.Dot(e0, e0), d01 = Vector3.Dot(e0, e1), d11 = Vector3.Dot(e1, e1), den = d00 * d11 - d01 * d01;
                            foreach (var q in pol)
                            {
                                var e2 = q - A; float d20 = Vector3.Dot(e2, e0), d21 = Vector3.Dot(e2, e1), y = (d11 * d20 - d01 * d21) / den, w = (d00 * d21 - d01 * d20) / den, x = 1 - y - w;
                                nv.Add(q); nn.Add((n[ia] * x + n[ib] * y + n[ic] * w).normalized); if (u.Length > 0) nu.Add(u[ia] * x + u[ib] * y + u[ic] * w); if (tan.Length > 0) nt.Add(tan[ia]);
                            }
                            for (int k = 1; k < pol.Count - 1; k++) { nuevo.Add(b0); nuevo.Add(b0 + k); nuevo.Add(b0 + k + 1); }
                        }
                        var p = new List<Vector3> { A, B, C }; float z0 = z - ancho / 2, z1 = z + ancho / 2;
                        Poner(Corte(p, q => q.z - z0, false)); p = Corte(p, q => q.z - z0, true); if (p.Count < 3) continue;
                        Poner(Corte(p, q => q.z - z1, true)); p = Corte(p, q => q.z - z1, false); if (p.Count < 3) continue;
                        Poner(Corte(p, q => q.y - alto, true));
                    }
                }
                var c = new Mesh { name = m.name + " (con puerta)" }; c.SetVertices(nv); c.SetNormals(nn); if (nu.Count > 0) c.SetUVs(0, nu); if (nt.Count > 0) c.SetTangents(nt);
                c.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) c.SetTriangles(subs[s], s); c.RecalculateBounds();
                mf.sharedMesh = c;
            }
        }

        static void Colgar(Transform pieza, Transform padre)
        {
            if (pieza == null) return;
            pieza.SetParent(padre, false);
            pieza.localPosition = Vector3.zero;
            pieza.localRotation = Quaternion.identity;
            pieza.localScale = Vector3.one;
        }

        void PrepararMatas()
        {
            zonas.Clear();
            var w = transform.localToWorldMatrix;
            var cuadros = new Dictionary<Vector2Int, (Zona z, List<Matrix4x4>[] l)>();
            caja = new Bounds(transform.position, Vector3.one * 2);
            foreach (var m in matas)
            {
                if (m.tipo < 0 || m.tipo >= tipos.Length) continue;
                var p = transform.TransformPoint(m.pos);
                var k = new Vector2Int(Mathf.FloorToInt(p.x / LADO_ZONA), Mathf.FloorToInt(p.z / LADO_ZONA));
                if (!cuadros.TryGetValue(k, out var q))
                {
                    q = (new Zona { caja = new Bounds(p, Vector3.zero) }, new List<Matrix4x4>[tipos.Length]);
                    for (int i = 0; i < tipos.Length; i++) q.l[i] = new List<Matrix4x4>();
                    cuadros[k] = q; zonas.Add(q.z);
                }
                q.l[m.tipo].Add(w * Matrix4x4.TRS(m.pos, Quaternion.Euler(0, m.giro, 0), new Vector3(m.escala, m.escala * m.alto, m.escala)) * tipos[m.tipo].matriz);
                q.z.caja.Encapsulate(p);
                caja.Encapsulate(p);
            }
            foreach (var q in cuadros.Values)
            {
                q.z.caja.Expand(3);   // lo que sobresale una mata de su lugar
                q.z.porTipo = Array.ConvertAll(q.l, x => x.ToArray());
            }
            caja.Expand(3);
        }

        void Update()
        {
            Mojar();
            for (int i = 0; i < llamas.Length; i++)
                if (llamas[i] != null) llamas[i].intensity = Mathf.Lerp(0.5f, 1.6f, Ambiente.LucesDeNoche) * (0.86f + 0.28f * Mathf.PerlinNoise(Time.time * 3.1f, i * 7.3f));
        }

        void DibujarMatas(ScriptableRenderContext ctx, Camera cam)
        {
            if (zonas.Count == 0 || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planos);
            aLaVista.Clear();
            if (GeometryUtility.TestPlanesAABB(planos, caja))
                foreach (var z in zonas) if (GeometryUtility.TestPlanesAABB(planos, z.caja)) aLaVista.Add(z);
            if (aLaVista.Count == 0) return;
            for (int i = 0; i < tipos.Length; i++)
            {
                var t = tipos[i];
                if (t.malla == null) continue;
                for (int s = 0; s < t.malla.subMeshCount && s < t.materiales.Length; s++)
                {
                    // las matas no caminan: con el movimiento de la cámara alcanza, y se ahorra dibujarlas una vez más
                    var rp = new RenderParams(t.materiales[s]) { camera = cam, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, motionVectorMode = MotionVectorGenerationMode.Camera, worldBounds = caja };
                    int n = 0;
                    foreach (var z in aLaVista)
                    {
                        var arr = z.porTipo[i];
                        for (int d = 0; d < arr.Length;)
                        {
                            int c = Mathf.Min(arr.Length - d, lote.Length - n);
                            Array.Copy(arr, d, lote, n, c);
                            n += c; d += c;
                            if (n == lote.Length) { Graphics.RenderMeshInstanced(rp, t.malla, s, lote, n); n = 0; }
                        }
                    }
                    if (n > 0) Graphics.RenderMeshInstanced(rp, t.malla, s, lote, n);
                }
            }
        }
    }
}
