using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Cerco de postes y dos rieles que sigue el terreno (cerco() de campo.js). Los puntos están en metros,
    /// relativos al objeto (x, z de Unity). El lado "hueco" deja una abertura de 4 m en el medio (la puerta).
    /// El objeto no debe rotarse: para mover el cerco se mueve el objeto o los puntos.
    /// </summary>
    public class Cerco : ProceduralBase
    {
        public List<Vector2> puntos = new List<Vector2> { new Vector2(-5, -5), new Vector2(5, -5), new Vector2(5, 5), new Vector2(-5, 5) };
        public bool cerrado = true;
        [Tooltip("Índice del lado con abertura de 4 m (-1 = ninguno). El lado i va del punto i al i+1.")]
        public int hueco = -1;
        [Min(0.5f)] public float alto = 1.4f;
        [Tooltip("Distancia aproximada entre postes")]
        [Min(0.5f)] public float paso = 3;

        protected override void Construir(Transform raiz)
        {
            if (puntos == null || puntos.Count < 2) return;
            var n = new Nodo("cerco");
            float y0 = transform.position.y;
            // en el espacio del prototipo z va al revés
            Vector2 P3(Vector2 u) => new Vector2(u.x, -u.y);
            float Alt(float x3, float z3) => Terreno.Altura(transform.TransformPoint(new Vector3(x3, 0, -z3))) - y0;

            int lados = cerrado ? puntos.Count : puntos.Count - 1;
            for (int i = 0; i < lados; i++)
            {
                Vector2 a = P3(puntos[i]), b = P3(puntos[(i + 1) % puntos.Count]);
                float L = Vector2.Distance(a, b), ang = Mathf.Atan2(b.x - a.x, b.y - a.y);
                if (L < 0.01f) continue;
                int np = Mathf.Max(1, Conv.RoundJS(L / paso));
                for (int k = 0; k <= np; k++)
                {
                    var p = Vector2.Lerp(a, b, (float)k / np);
                    if (k == np && (cerrado || i < lados - 1)) continue;   // el poste de la esquina lo pone el lado que sigue
                    int s = i * 97 + k * 13 + 7; float y = Alt(p.x, p.y);
                    var pie = new Vector3(p.x, y - 0.25f, p.y); var tope = new Vector3(p.x + (Obra.R(s) - 0.5f) * 0.16f, y + alto * (0.94f + 0.22f * Obra.R(s + 1)), p.y + (Obra.R(s + 2) - 0.5f) * 0.16f);
                    n.Pieza(Obra.Palo(pie, tope, 0.115f + 0.03f * Obra.R(s + 3), 0.08f + 0.02f * Obra.R(s + 4), s, 7), "cerco", Vector3.zero);
                }
                var tramos = i == hueco && L > 4.5f
                    ? new[] { (0f, (1 - 4 / L) / 2), ((1 + 4 / L) / 2, 1f) }
                    : new[] { (0f, 1f) };
                foreach (var (ta, tb) in tramos)
                {
                    Vector2 pa = Vector2.Lerp(a, b, ta), pb = Vector2.Lerp(a, b, tb), mid = (pa + pb) / 2;
                    float Lt = L * (tb - ta), ym = Alt(mid.x, mid.y);
                    // varas de poste a poste, cruzadas en las puntas y atadas con tiento
                    int nv = Mathf.Max(1, Conv.RoundJS(Lt / paso)); var lat = new Vector2(pb.y - pa.y, pa.x - pb.x).normalized * 0.09f;
                    for (int k = 0; k < nv; k++)
                    {
                        Vector2 v0 = Vector2.Lerp(pa, pb, (float)k / nv), v1 = Vector2.Lerp(pa, pb, (k + 1f) / nv), ex = (v1 - v0).normalized * 0.16f;
                        float y0a = Alt(v0.x, v0.y), y1a = Alt(v1.x, v1.y);
                        foreach (var f in new[] { 0.32f, 0.6f, 0.88f })
                        {
                            int s = i * 211 + k * 31 + (int)(f * 10) + (int)(ta * 50); var d = lat * (k % 2 == 0 ? 1 : -1);
                            Vector2 q0 = v0 - ex + d, q1 = v1 + ex + d;
                            n.Pieza(Obra.Palo(new Vector3(q0.x, y0a + alto * f + 0.07f * (Obra.R(s) - 0.5f), q0.y), new Vector3(q1.x, y1a + alto * f + 0.07f * (Obra.R(s + 1) - 0.5f), q1.y), 0.05f, 0.036f, s, 6), "cerco", Vector3.zero);
                        }
                    }
                    Colision(raiz, Conv.P(mid.x, ym + alto / 2, mid.y), new Vector3(0.5f, alto, Lt), Conv.Yaw(ang));
                }
            }
            n.Instanciar(raiz, Registrar);
        }
    }
}
