using System;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Caballo criollo modelado (Arte/blender/animales/caballo.py) sobre el esqueleto del caballo de Quaternius: usa sus mismas animaciones.
    /// Es el caballo de todo el juego (Resources/CaballoCriollo). De lejos se ve la malla liviana de siempre, con el mismo pelaje.
    /// </summary>
    public class CaballoDatos : ScriptableObject
    {
        [Serializable]
        public class Pelaje
        {
            public string nombre;
            [Tooltip("Color pedido por el juego al que corresponde este pelaje")] public Color clave;
            [Tooltip("Uno por parte: cuerpo, casco, ojo, oreja, crin")] public Material[] materiales;
        }

        public Mesh cuerpo, apero;
        public string[] huesos;
        public Pelaje[] pelajes;
        public Material[] materialesApero;
        public Material soga;

        /// Nombre de la malla liviana, la que se ve de lejos.
        public const string LEJANO = "lejano";
        /// Parte de la pantalla que ocupa el caballo cuando pasa a la malla liviana (unos 45 m).
        const float PASO_LEJANO = 0.055f;

        /// Le pone la malla nueva a un caballo recién instanciado y deja la vieja para verlo de lejos.
        public void Vestir(GameObject modelo, string color)
        {
            var viejo = modelo.GetComponentInChildren<SkinnedMeshRenderer>();
            if (viejo == null) return;
            var pedido = string.IsNullOrEmpty(color) ? pelajes[0].clave : Conv.Hex(color);
            Pelaje p = pelajes[0]; float mejor = 1e9f;
            foreach (var q in pelajes) { float d = ((Vector4)(q.clave - pedido)).sqrMagnitude; if (d < mejor) { mejor = d; p = q; } }
            Piel(modelo, viejo.transform, "criollo", cuerpo, p.materiales);
            viejo.name = LEJANO;
            var ms = viejo.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                string n = ms[i] != null ? ms[i].name.ToLowerInvariant() : "";
                ms[i] = n.Contains("hair") ? p.materiales[4] : n.Contains("hoo") ? p.materiales[1] : lejos(p);
            }
            viejo.sharedMaterials = ms;
            Lejania(modelo);
        }

        /// Cabezada y recado completo.
        public void Ensillar(GameObject modelo)
        {
            var c = Array.Find(modelo.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name != LEJANO);
            if (c == null) return;
            Piel(modelo, c.transform.parent, "recado", apero, materialesApero, c.transform);
            Lejania(modelo);
        }

        /// Color parejo del pelaje para la malla liviana (no tiene las UV de la textura).
        static Material lejos(Pelaje p) => Paleta.Mat("#" + ColorUtility.ToHtmlStringRGB(p.clave * 0.85f));

        /// De cerca la malla nueva (con lo que lleve puesto); de lejos, la liviana.
        public static void Lejania(GameObject modelo)
        {
            var viejo = Array.Find(modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == LEJANO);
            if (viejo == null) return;
            var g = modelo.GetComponent<LODGroup>(); if (g == null) g = modelo.AddComponent<LODGroup>();
            var cerca = Array.FindAll(modelo.GetComponentsInChildren<Renderer>(true), r => r != viejo);
            g.SetLODs(new[] { new LOD(PASO_LEJANO, cerca), new LOD(0.002f, new Renderer[] { viejo }) });
            g.RecalculateBounds();
        }

        void Piel(GameObject modelo, Transform junto, string nombre, Mesh malla, Material[] mats, Transform copia = null)
        {
            var go = new GameObject(nombre);
            go.layer = junto.gameObject.layer;
            go.transform.SetParent(copia != null ? copia : junto, false);
            var todos = modelo.GetComponentsInChildren<Transform>();
            var h = new Transform[huesos.Length];
            for (int i = 0; i < h.Length; i++) h[i] = Array.Find(todos, t => t.name == huesos[i]);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = malla; r.bones = h; r.sharedMaterials = mats; 
            var caja = malla.bounds; caja.Expand(caja.size * 0.35f); r.localBounds = caja;   // con margen para la animación: fuera de cuadro no se calcula
        }
    }

    /// <summary>Cabestro: soga floja de la cabezada a la vara del palenque.</summary>
    public class Cabestro : MonoBehaviour
    {
        const int N = 14;
        Transform cabeza; Vector3 nudo; LineRenderer linea;

        public static void Atar(GameObject modelo, Material soga)
        {
            Transform cab = null;
            foreach (var t in modelo.GetComponentsInChildren<Transform>()) if (t.name == "Head") cab = t;
            if (cab == null) return;
            Palenque cerca = null; float d = 6;
            foreach (var p in FindObjectsByType<Palenque>())
            {
                var l = p.transform.InverseTransformPoint(cab.position); float dd = new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - 4), l.z).magnitude;
                if (dd < d) { d = dd; cerca = p; }
            }
            if (cerca == null) return;
            var c = modelo.AddComponent<Cabestro>(); c.cabeza = cab;
            var q = cerca.transform.InverseTransformPoint(cab.position);
            c.nudo = cerca.transform.TransformPoint(new Vector3(q.x + 0.25f, 1.42f, 0));
            var go = new GameObject("cabestro"); go.transform.SetParent(modelo.transform, false);
            var r = c.linea = go.AddComponent<LineRenderer>();
            r.useWorldSpace = true; r.positionCount = N; r.widthMultiplier = 0.026f; r.sharedMaterial = soga; r.numCornerVertices = 2;
        }

        void LateUpdate()
        {
            var a = cabeza.position + cabeza.root.up * -0.12f;
            float cae = Mathf.Clamp(1.9f - Vector3.Distance(a, nudo), 0.05f, 0.7f) * 0.5f;
            for (int i = 0; i < N; i++) { float t = i / (N - 1f); linea.SetPosition(i, Vector3.Lerp(a, nudo, t) + Vector3.down * (4 * t * (1 - t) * cae)); }
        }
    }
}
