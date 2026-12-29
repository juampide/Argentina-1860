using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Arco simple de madera, con cuerda de tendón, flechas de caña con punta de hueso y carcaj de cuero. Todo armado por código.
    /// Mientras se dispara, las palas se doblan y la cuerda sigue de verdad a la mano que tensa. Corre después de la animación (LateUpdate).
    /// El arco va en Hand_R (la mano de adelante) y la cuerda la tira Hand_L.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public class ArcoCampo : MonoBehaviour
    {
        /// Parte del clip ArcoDisparar (0 a 1) que se está mostrando; negativo si no está disparando.
        [System.NonSerialized] public float avance = -1f;
        public const float LARGO_FLECHA = 0.84f;
        // momentos del clip, medidos cuadro por cuadro: toma la flecha del carcaj, la apoya en la cuerda, tensa y suelta
        const float TOMA = 0.16f, APOYA = 0.34f, APUNTA = 0.46f;
        public const float SUELTA = 0.79f;
        const float PALA = 0.65f, CURVA = 0.5f;     // largo de cada pala y curvatura con la cuerda puesta
        const int ANILLOS = 25, LADOS = 8;

        Transform manoArco, manoCuerda, pecho, flecha, carcaj;
        Vector3 agarre, ejeMano, enganche;          // en el espacio de cada mano
        Quaternion giroMano;
        Mesh malla; readonly Vector3[] vs = new Vector3[(ANILLOS) * (LADOS + 1)];
        Transform cuerdaA, cuerdaB;
        float curvaHecha = -1f, tSuelta = 9f; bool soltada;

        public Transform Flecha => flecha;
        public Vector3 Direccion => transform.forward;

        /// Hay que llamarlo con el personaje puesto en la pose de apuntar: de ahí sale cómo queda agarrado.
        public static ArcoCampo Crear(Transform personaje, Transform manoArco, Transform manoCuerda, Transform pecho)
        {
            var go = new GameObject("arco");
            var a = go.AddComponent<ArcoCampo>();
            a.manoArco = manoArco; a.manoCuerda = manoCuerda; a.pecho = pecho;
            if (!Palma(personaje, manoArco, "R", -1f, out a.agarre, out a.ejeMano) || !Palma(personaje, manoCuerda, "L", 1f, out a.enganche, out _)) { Destroy(go); return null; }
            var g = manoArco.TransformPoint(a.agarre);
            a.giroMano = Quaternion.Inverse(manoArco.rotation) * Mirar(g - manoCuerda.TransformPoint(a.enganche), manoArco.TransformDirection(a.ejeMano));
            go.transform.SetParent(manoArco, false);
            go.transform.localScale = Vector3.one / Mathf.Max(0.001f, manoArco.lossyScale.x);
            go.transform.localPosition = a.agarre; go.transform.localRotation = a.giroMano;
            a.Armar(personaje);
            a.capa = CapaDe(personaje); PonerCapa(go.transform, a.capa); PonerCapa(a.flecha, a.capa);
            return a;
        }

        int capa;
        /// Capa del cuerpo del personaje. Lo que lleva encima tiene que ir en la misma: si no, tapa al personaje y le aparece la silueta clara.
        public static int CapaDe(Transform personaje) { var s = personaje.GetComponentInChildren<SkinnedMeshRenderer>(); return s != null ? s.gameObject.layer : personaje.gameObject.layer; }
        public static void PonerCapa(Transform t, int capa) { foreach (var h in t.GetComponentsInChildren<Transform>(true)) h.gameObject.layer = capa; }

        static Quaternion Mirar(Vector3 dir, Vector3 arriba) => Quaternion.LookRotation(dir, Vector3.ProjectOnPlane(arriba, dir));

        /// Hueco del puño y línea de los nudillos (de meñique a índice), en el espacio de la mano.
        static bool Palma(Transform personaje, Transform mano, string lado, float signo, out Vector3 punto, out Vector3 eje)
        {
            punto = eje = Vector3.zero;
            Transform medio = null, indice = null, menique = null;
            foreach (var t in personaje.GetComponentsInChildren<Transform>(true))
            { if (t.name == "Middle_1_" + lado) medio = t; else if (t.name == "Index_1_" + lado) indice = t; else if (t.name == "Pinky_1_" + lado) menique = t; }
            if (medio == null || indice == null || menique == null) return false;
            var d = (medio.position - mano.position).normalized;
            var k = indice.position - menique.position; k = (k - d * Vector3.Dot(k, d)).normalized;
            var palma = Vector3.Cross(d, k) * signo;
            punto = mano.InverseTransformPoint(mano.position + d * 0.10f + palma * 0.018f);
            eje = mano.InverseTransformDirection((k * Mathf.Cos(0.26f) + d * Mathf.Sin(0.26f)).normalized);
            return true;
        }

        // ---------- piezas ----------
        void Armar(Transform personaje)
        {
            bool obra = Paleta.Obra; Paleta.Obra = true;
            try
            {
                malla = new Mesh { name = "arco_palas", hideFlags = HideFlags.DontSave }; malla.MarkDynamic();
                Doblar(CURVA);
                gameObject.AddComponent<MeshFilter>().sharedMesh = malla;
                gameObject.AddComponent<MeshRenderer>().sharedMaterial = Paleta.Mat("#6b4527");
                Hija(transform, "empunadura", Tubo(new[] { new Vector3(0, -0.06f, 0), new Vector3(0, 0.06f, 0) }, new[] { 0.0185f, 0.0185f }), "#3a2618");
                cuerdaA = Hija(transform, "cuerda", Tubo(new[] { Vector3.zero, Vector3.up }, new[] { 0.0028f, 0.0028f }), "#cdbd98");
                cuerdaB = Hija(transform, "cuerda", cuerdaA.GetComponent<MeshFilter>().sharedMesh, "#cdbd98");
                flecha = CrearFlecha("flecha_puesta"); flecha.gameObject.SetActive(false);
            }
            finally { Paleta.Obra = obra; }
        }

        /// Cuelga el carcaj en la espalda. Hay que llamarlo con el personaje derecho, en reposo.
        public void PonerCarcaj(Transform personaje)
        {
            if (pecho == null || carcaj != null) return;
            carcaj = new GameObject("carcaj").transform;
            // cruzado en la espalda, con la boca detrás del hombro de la mano que tira
            var atras = -personaje.forward; var medio = pecho.position;
            var boca = medio + personaje.right * 0.13f + atras * 0.2f + Vector3.up * 0.17f;
            var fondo = medio - personaje.right * 0.09f + atras * 0.19f - Vector3.up * 0.33f;
            carcaj.SetPositionAndRotation(boca, Quaternion.LookRotation(fondo - boca, atras));
            carcaj.SetParent(pecho, true);
            Hija(carcaj, "cuero", Tubo(new[] { Vector3.zero, new Vector3(0, 0, 0.02f), new Vector3(0, 0, 0.3f), new Vector3(0, 0, 0.6f) }, new[] { 0.058f, 0.052f, 0.048f, 0.036f }), "cuero*#8f6040");
            Hija(carcaj, "borde", Tubo(new[] { new Vector3(0, 0, 0.03f), new Vector3(0, 0, 0.07f) }, new[] { 0.056f, 0.056f }), "#3a2618");
            for (int i = 0; i < 5; i++)
            {
                var f = CrearFlecha("flecha_carcaj");
                f.SetParent(carcaj, false);
                float g = i * 2.4f, r = 0.012f + 0.005f * i;
                f.localPosition = new Vector3(Mathf.Cos(g) * r, Mathf.Sin(g) * r, LARGO_FLECHA * 0.5f - 0.27f - 0.02f * (i % 3));
                f.localRotation = Quaternion.Euler(Mathf.Sin(g) * 2f, Mathf.Cos(g) * 2f, i * 50f);
            }
            PonerCapa(carcaj, capa);
        }

        static Mesh mCana, mPunta, mPlumas, mAtado;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Olvidar() { mCana = mPunta = mPlumas = mAtado = null; }

        /// Flecha centrada en su origen, con la punta hacia +Z.
        public static Transform CrearFlecha(string nombre)
        {
            bool antes = Paleta.Obra; Paleta.Obra = true;
            try
            {
                float m = LARGO_FLECHA * 0.5f;
                if (mCana == null)
                {
                    mCana = Tubo(new[] { new Vector3(0, 0, -m), new Vector3(0, 0, m - 0.05f) }, new[] { 0.0055f, 0.0055f });
                    mAtado = Tubo(new[] { new Vector3(0, 0, m - 0.09f), new Vector3(0, 0, m - 0.045f) }, new[] { 0.0075f, 0.0075f });
                    mPunta = Tubo(new[] { new Vector3(0, 0, m - 0.06f), new Vector3(0, 0, m - 0.045f), new Vector3(0, 0, m) }, new[] { 0.006f, 0.013f, 0.0008f }, 4);
                    mPlumas = Plumas(m);
                }
                var t = new GameObject(nombre).transform;
                Hija(t, "cana", mCana, "#a88a58"); Hija(t, "atado", mAtado, "#4a3020"); Hija(t, "punta", mPunta, "#d8cdb0"); Hija(t, "plumas", mPlumas, "#6e675c");
                return t;
            }
            finally { Paleta.Obra = antes; }
        }

        static Mesh Plumas(float m)
        {
            var v = new List<Vector3>(); var tr = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                var d = Quaternion.Euler(0, 0, i * 120f) * Vector3.up; int b = v.Count;
                v.Add(d * 0.004f + Vector3.forward * (-m + 0.16f)); v.Add(d * 0.004f + Vector3.forward * (-m + 0.02f));
                v.Add(d * 0.024f + Vector3.forward * (-m + 0.01f)); v.Add(d * 0.022f + Vector3.forward * (-m + 0.11f));
                tr.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                for (int q = 0; q < 4; q++) v.Add(v[b + q]);
                tr.AddRange(new[] { b + 6, b + 5, b + 4, b + 7, b + 6, b + 4 });
            }
            return Cerrar("plumas", v, tr);
        }

        static Transform Hija(Transform padre, string nombre, Mesh m, string color)
        {
            var g = new GameObject(nombre); g.transform.SetParent(padre, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = Paleta.Mat(color);
            return g.transform;
        }

        static Mesh Cerrar(string nombre, List<Vector3> v, List<int> t)
        {
            var uv = new Vector2[v.Count]; for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(v[i].x + v[i].y, v[i].z + v[i].y) * 4f;
            var m = new Mesh { name = nombre, hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetTriangles(t, 0); m.uv = uv; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// Tubo recto con radios por tramo y tapas.
        static Mesh Tubo(Vector3[] eje, float[] radio, int lados = LADOS)
        {
            var giro = Quaternion.FromToRotation(Vector3.forward, (eje[eje.Length - 1] - eje[0]).normalized);
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < eje.Length; i++)
                for (int j = 0; j < lados; j++) { float a = j * Mathf.PI * 2 / lados; v.Add(eje[i] + giro * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radio[i]); }
            for (int i = 0; i < eje.Length - 1; i++)
                for (int j = 0; j < lados; j++)
                { int a = i * lados + j, b = i * lados + (j + 1) % lados, c = a + lados, d = b + lados; t.AddRange(new[] { a, b, c, b, d, c }); }
            int u = (eje.Length - 1) * lados;
            for (int j = 1; j < lados - 1; j++) { t.AddRange(new[] { 0, j + 1, j }); t.AddRange(new[] { u, u + j, u + j + 1 }); }
            return Cerrar("tubo", v, t);
        }

        // ---------- doblado ----------
        static Vector3 Punta(float curva) => new Vector3(0, PALA * Mathf.Sin(curva) / curva, -PALA * (1 - Mathf.Cos(curva)) / curva);

        /// Curvatura de las palas para que la cuerda, que no se estira, llegue hasta z (hacia el que tira).
        static float CurvaPara(float z)
        {
            float cuerda = Punta(CURVA).y, a = CURVA, b = 1.5f;
            for (int i = 0; i < 14; i++)
            {
                float c = (a + b) * 0.5f; var p = Punta(c);
                float llega = p.z - Mathf.Sqrt(Mathf.Max(0, cuerda * cuerda - p.y * p.y));
                if (llega > z) a = c; else b = c;
            }
            return a;
        }

        void Doblar(float curva)
        {
            if (Mathf.Abs(curva - curvaHecha) < 0.002f) return;
            bool nueva = curvaHecha < 0; curvaHecha = curva;
            for (int i = 0; i < ANILLOS; i++)
            {
                float s = i * 2f / (ANILLOS - 1) - 1f, a = curva * s, r = PALA / curva;
                var c = new Vector3(0, r * Mathf.Sin(a), r * (Mathf.Cos(a) - 1f)); var fuera = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                float f = Mathf.Abs(s), ancho = Mathf.Lerp(0.0165f, 0.0075f, f * f), grueso = Mathf.Lerp(0.015f, 0.007f, f);
                for (int j = 0; j <= LADOS; j++) { float g = j * Mathf.PI * 2 / LADOS; vs[i * (LADOS + 1) + j] = c + Vector3.right * (Mathf.Cos(g) * ancho) + fuera * (Mathf.Sin(g) * grueso); }
            }
            malla.vertices = vs;
            if (nueva)
            {
                var t = new List<int>(); var uv = new Vector2[vs.Length];
                for (int i = 0; i < ANILLOS; i++) for (int j = 0; j <= LADOS; j++) uv[i * (LADOS + 1) + j] = new Vector2(j / (float)LADOS * 0.3f, i * 0.12f);
                for (int i = 0; i < ANILLOS - 1; i++) for (int j = 0; j < LADOS; j++)
                { int a = i * (LADOS + 1) + j, c = a + LADOS + 1; t.AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 }); }
                malla.uv = uv; malla.SetTriangles(t, 0);
            }
            malla.RecalculateNormals(); malla.RecalculateBounds();
        }

        void LateUpdate() { Acomodar(Time.deltaTime); }

        static float Suave(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        void Acomodar(float dt)
        {
            if (manoArco == null || manoCuerda == null) return;
            float u = avance; bool tira = u >= 0;
            var g = manoArco.TransformPoint(agarre); var n = manoCuerda.TransformPoint(enganche);
            // al apuntar, el arco gira en el puño hasta quedar alineado con la flecha
            float w = tira ? Suave(APOYA, APUNTA, u) * (1 - Suave(SUELTA + 0.01f, SUELTA + 0.09f, u)) : 0;
            var giro = manoArco.rotation * giroMano;
            if (w > 0) giro = Quaternion.Slerp(giro, Mirar(g - n, manoArco.TransformDirection(ejeMano)), w);
            transform.SetPositionAndRotation(g, giro);

            // cuerda: agarrada por la mano desde que apoya la flecha hasta que suelta; después vibra un instante
            var reposo = new Vector3(0, 0, Punta(CURVA).z); var nudo = reposo;
            if (tira && u < SUELTA) { nudo = Vector3.Lerp(reposo, transform.InverseTransformPoint(n), Suave(APOYA, APOYA + 0.08f, u)); if (nudo.z > reposo.z) nudo = reposo; soltada = false; tSuelta = 9; }
            else if (tira && !soltada) { soltada = true; tSuelta = 0; }
            if (tSuelta < 0.4f) { tSuelta += dt; nudo.z += Mathf.Sin(tSuelta * 95f) * 0.025f * Mathf.Exp(-tSuelta * 11f); }
            Doblar(nudo.z < reposo.z - 0.003f ? CurvaPara(nudo.z) : CURVA);
            var p = Punta(curvaHecha);
            Tramo(cuerdaA, p, nudo); Tramo(cuerdaB, new Vector3(p.x, -p.y, p.z), nudo);

            // flecha: sale del carcaj en la mano y termina apoyada en el arco
            bool ver = tira && u > TOMA && u < SUELTA;
            if (flecha.gameObject.activeSelf != ver) flecha.gameObject.SetActive(ver);
            if (ver)
            {
                var cola = Vector3.Lerp(n, transform.TransformPoint(nudo), Suave(APOYA, APOYA + 0.08f, u));
                var alArco = (g + transform.right * 0.022f - cola).normalized;
                var enMano = carcaj != null ? carcaj.forward : -Vector3.up;
                var dir = Vector3.Slerp(enMano, alArco, Suave(TOMA + 0.04f, APOYA, u)).normalized;
                flecha.SetPositionAndRotation(cola + dir * (LARGO_FLECHA * 0.5f), Quaternion.LookRotation(dir, transform.up));
            }
        }

        static void Tramo(Transform t, Vector3 a, Vector3 b)
        {
            var d = b - a; t.localPosition = a; t.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized); t.localScale = new Vector3(1, d.magnitude, 1);
        }

        void OnEnable() { if (carcaj != null) carcaj.gameObject.SetActive(true); }
        void OnDisable() { avance = -1; if (carcaj != null) carcaj.gameObject.SetActive(false); if (flecha != null) flecha.gameObject.SetActive(false); }
        void OnDestroy() { if (malla != null) Destroy(malla); if (flecha != null) Destroy(flecha.gameObject); if (carcaj != null) Destroy(carcaj.gameObject); }
    }
}
