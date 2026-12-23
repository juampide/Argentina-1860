using System;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Lo que un personaje con modelo de Blender lleva en la mano o a la espalda (fusil, lanza, canasta, cajón, barril, farol).
    /// Sigue a la mano pero se mantiene derecho, así no importa la pose ni cómo venga orientado el hueso.
    /// </summary>
    public class EnMano : MonoBehaviour
    {
        Transform mano, raiz;
        static Vector3 v(float x, float y, float z) => new Vector3(x, y, z);

        static Transform Hueso(Transform r, string n)
        {
            foreach (var t in r.GetComponentsInChildren<Transform>()) if (t.name == n) return t;
            return null;
        }

        /// Un punto de apoyo derecho que acompaña a la mano ("R" o "L"); null si el modelo no tiene ese hueso.
        public static Transform Soporte(Transform raiz, string lado)
        {
            var m = Hueso(raiz, "Hand_" + lado);
            if (m == null) return null;
            var go = new GameObject("en_mano_" + lado);
            go.transform.SetParent(raiz, false);
            var e = go.AddComponent<EnMano>();
            e.mano = m; e.raiz = raiz; e.LateUpdate();
            return go.transform;
        }

        void LateUpdate()
        {
            if (mano == null || raiz == null) return;
            transform.SetPositionAndRotation(mano.position + raiz.up * -0.04f, raiz.rotation * Quaternion.Euler(0, 180, 0));
        }

        public static void Poner(Transform raiz, Accesorio que, Func<Mesh, Mesh> registrar)
        {
            const float PI = Mathf.PI;
            var n = new Nodo(que.ToString().ToLower());
            string lado = "L";
            switch (que)
            {
                case Accesorio.Fusil:
                    lado = "R";
                    n.Pieza(Geo.Cilindro(0.02f, 0.028f, 0.5f, 7), "#6b4528", v(0, -0.5f, 0));          // culata, apoyada en el suelo
                    n.Pieza(Geo.Cilindro(0.017f, 0.02f, 0.5f, 7), "#6b4528", v(0, -0.02f, 0));         // caja
                    n.Pieza(Geo.Cilindro(0.009f, 0.011f, 0.95f, 7), "hierro", v(0, 0.2f, -0.016f));    // caño
                    foreach (var y in new[] { -0.05f, 0.18f }) n.Pieza(Geo.Cilindro(0.023f, 0.023f, 0.02f, 7), "hierro", v(0, y, -0.004f));
                    break;
                case Accesorio.Lanza:
                    lado = "R";
                    n.Pieza(Geo.Cilindro(0.014f, 0.02f, 3.4f, 7), "#b8a46a", v(0, 0.88f, 0));
                    n.Pieza(Geo.Cono(0.026f, 0.26f, 4), "hierro", v(0, 2.7f, 0));
                    n.Pieza(Geo.Ico(0.04f), "#8a2f26", v(0, 2.5f, 0), default, v(1, 1.8f, 1));
                    break;
                case Accesorio.Canasta:
                    n.Pieza(Geo.Cilindro(0.17f, 0.12f, 0.15f, 14), "#a9834e", v(0, -0.22f, 0));
                    n.Pieza(Geo.Cilindro(0.165f, 0.165f, 0.03f, 14), "#efe6d0", v(0, -0.145f, 0));
                    foreach (var (x, z) in new[] { (-0.06f, 0f), (0.06f, 0.04f), (0f, -0.06f), (0.01f, 0.07f) }) n.Pieza(Geo.Ico(0.045f, 1), "#c99a5a", v(x, -0.11f, z), default, v(1, 0.6f, 1));
                    n.Pieza(Geo.Toro(0.15f, 0.01f, 5, 14, PI), "#8a6a3a", v(0, -0.14f, 0));
                    break;
                case Accesorio.Cajon:
                    n.Pieza(Geo.Caja(0.32f, 0.16f, 0.2f), "madera", v(0, -0.16f, 0));
                    n.Pieza(Geo.Toro(0.1f, 0.01f, 5, 10, PI), "#4a3322", v(0, -0.09f, 0));
                    break;
                case Accesorio.Barril:
                {
                    var b = new Nodo("barril");
                    b.Pieza(Geo.Cilindro(0.17f, 0.17f, 0.46f, 14), "madera", v(0, 1.18f, -0.33f));
                    foreach (var y in new[] { -0.16f, 0.16f }) b.Pieza(Geo.Cilindro(0.176f, 0.176f, 0.03f, 14), "hierro", v(0, 1.18f + y, -0.33f));
                    var t = b.Instanciar(raiz, registrar); t.localRotation = Quaternion.Euler(0, 180, 0);
                    return;
                }
                case Accesorio.Farol:
                {
                    var s = Soporte(raiz, "L");
                    if (s != null) { var f = Farol.Colgar(s); f.transform.localPosition = Vector3.zero; }
                    return;
                }
                default: return;
            }
            var sop = Soporte(raiz, lado);
            if (sop != null) n.Instanciar(sop, registrar);
        }
    }
}
