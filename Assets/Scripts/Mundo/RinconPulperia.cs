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

        Matrix4x4[][] porTipo;
        Bounds caja;

        void Awake() { BosqueViento.DatosMuestra = arboles; ModelosFauna.CaballoNuevo = caballo; }
        void OnDestroy() { if (BosqueViento.DatosMuestra == arboles) BosqueViento.DatosMuestra = null; if (ModelosFauna.CaballoNuevo == caballo) ModelosFauna.CaballoNuevo = null; }

        IEnumerator Start()
        {
            PrepararMatas();
            if (pulperia == null) yield break;
            while (!pulperia.Generado) yield return null;
            var g = pulperia.transform.Find(ProceduralBase.NOMBRE_GENERADO + "/pulperia");
            if (g == null) yield break;
            if (interiorNuevo) OcultarInterior(g);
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
            var l = new List<Matrix4x4>[tipos.Length];
            for (int i = 0; i < l.Length; i++) l[i] = new List<Matrix4x4>();
            var w = transform.localToWorldMatrix;
            caja = new Bounds(transform.position, Vector3.one * 2);
            foreach (var m in matas)
            {
                if (m.tipo < 0 || m.tipo >= tipos.Length) continue;
                l[m.tipo].Add(w * Matrix4x4.TRS(m.pos, Quaternion.Euler(0, m.giro, 0), new Vector3(m.escala, m.escala * m.alto, m.escala)) * tipos[m.tipo].matriz);
                caja.Encapsulate(transform.TransformPoint(m.pos));
            }
            caja.Expand(3);
            porTipo = new Matrix4x4[l.Length][];
            for (int i = 0; i < l.Length; i++) porTipo[i] = l[i].ToArray();
        }

        void Update()
        {
            Mojar();
            for (int i = 0; i < llamas.Length; i++)
                if (llamas[i] != null) llamas[i].intensity = Mathf.Lerp(0.5f, 1.6f, Ambiente.LucesDeNoche) * (0.86f + 0.28f * Mathf.PerlinNoise(Time.time * 3.1f, i * 7.3f));
            if (porTipo == null) return;
            for (int i = 0; i < tipos.Length; i++)
            {
                var t = tipos[i];
                if (t.malla == null || porTipo[i].Length == 0) continue;
                for (int s = 0; s < t.malla.subMeshCount && s < t.materiales.Length; s++)
                {
                    var rp = new RenderParams(t.materiales[s]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, motionVectorMode = MotionVectorGenerationMode.Object, worldBounds = caja };
                    for (int d = 0; d < porTipo[i].Length; d += 1023)
                        Graphics.RenderMeshInstanced(rp, t.malla, s, porTipo[i], Mathf.Min(1023, porTipo[i].Length - d), d);
                }
            }
        }
    }
}
