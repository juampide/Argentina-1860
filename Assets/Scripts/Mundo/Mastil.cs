using UnityEngine;

namespace Argentina1860
{
    /// Mástil con bandera de franjas (el del fortín: celeste, blanco, celeste).
    public class Mastil : ProceduralBase
    {
        [Min(2)] public float alto = 9;
        public Color[] franjas = { Conv.Hex("#79b7e6"), Conv.Hex("#ffffff"), Conv.Hex("#79b7e6") };

        protected override void Construir(Transform raiz)
        {
            var n = new Nodo("mastil");
            n.Pieza(Obra.Palo(new Vector3(0, -0.3f, 0), new Vector3(0, alto, 0), 0.16f, 0.07f, 5, 10, 0.5f), "madera", Vector3.zero);
            for (int i = 0; i < 9; i++) n.Pieza(Obra.Canto(0.2f + 0.08f * Obra.R(i), i), "piedra", new Vector3(Mathf.Cos(i * 0.7f) * 0.32f, 0.06f, Mathf.Sin(i * 0.7f) * 0.32f));
            for (int i = 0; i < franjas.Length; i++)
                n.Pieza(Franja(alto - 0.25f - i * 0.5f), Conv.Clave(franjas[i]), Vector3.zero);
            n.Instanciar(raiz, Registrar);
            Colision(raiz, new Vector3(0, alto / 2, 0), new Vector3(0.5f, alto, 0.5f));
        }

        /// Una franja de la bandera, ondeando y un poco caída en la punta.
        static Geo Franja(float arriba)
        {
            var g = new Geo().Suave(); const int N = 16;
            Vector3 P(int i, float y) { float t = (float)i / N, x = 0.1f + 2.3f * t; return new Vector3(x * (1 - 0.06f * t), y - 0.28f * t * t, 0.2f * t * Mathf.Sin(t * 7.5f + y * 0.9f)); }
            for (int i = 0; i < N; i++) for (int j = 0; j < 2; j++)
                {
                    float y0 = arriba - (j + 1) * 0.25f, y1 = arriba - j * 0.25f, u0 = i * 0.09f, u1 = u0 + 0.09f;
                    g.QuadUV(P(i, y0), P(i + 1, y0), P(i + 1, y1), P(i, y1), new Vector2(u0, y0 / 1.6f), new Vector2(u1, y0 / 1.6f), new Vector2(u1, y1 / 1.6f), new Vector2(u0, y1 / 1.6f));
                }
            return g;
        }
    }
}
