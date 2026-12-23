using UnityEngine;

namespace Argentina1860
{
    /// Pozo de agua con brocal de piedra y travesaño (pozo() de campo.js).
    public class Pozo : ProceduralBase
    {
        protected override void Construir(Transform raiz)
        {
            var n = new Nodo("pozo");
            // brocal de ladrillo y barro, hueco, con el agua oscura en el fondo
            var g = new Geo().Suave(); const int L = 22; const float R0 = 0.55f, R1 = 0.82f, H = 0.78f;
            Vector3 P(int i, float r, float y) { float a = (float)(i % L) / L * Mathf.PI * 2, k = r + 0.025f * (Obra.R(i % L + y * 5) - 0.5f); return new Vector3(Mathf.Sin(a) * k, y + (y > 0.5f ? 0.03f * (Obra.R(i % L + 40) - 0.5f) : 0), Mathf.Cos(a) * k); }
            for (int i = 0; i < L; i++)
            {
                float u0 = i * 0.26f / 1.2f, u1 = u0 + 0.26f / 1.2f; Vector2 U(float u, float y) => new Vector2(u, y / 1.2f);
                g.QuadUV(P(i, R1 + 0.05f, -0.2f), P(i + 1, R1 + 0.05f, -0.2f), P(i + 1, R1, H), P(i, R1, H), U(u0, 0), U(u1, 0), U(u1, H + 0.2f), U(u0, H + 0.2f));
                g.QuadUV(P(i, R1, H), P(i + 1, R1, H), P(i + 1, R0, H), P(i, R0, H), U(u0, 0), U(u1, 0), U(u1, 0.27f), U(u0, 0.27f));
                g.QuadUV(P(i + 1, R0, -0.2f), P(i, R0, -0.2f), P(i, R0, H), P(i + 1, R0, H), U(u1, 0), U(u0, 0), U(u0, H + 0.2f), U(u1, H + 0.2f));
            }
            n.Pieza(g, "ladrillo", Vector3.zero);
            n.Pieza(Geo.Cilindro(R0 + 0.02f, R0 + 0.02f, 0.02f, L), "charco", new Vector3(0, 0.12f, 0));
            // horquetas, torno con soga y balde
            foreach (var sx in new[] { -1f, 1f })
            {
                n.Pieza(Obra.Palo(new Vector3(sx * 0.95f, -0.25f, 0), new Vector3(sx * 0.92f, 1.95f, 0), 0.085f, 0.07f, (int)sx + 5, 8), "madera", Vector3.zero);
                n.Pieza(Obra.Palo(new Vector3(sx * 0.92f, 1.7f, 0), new Vector3(sx * 0.9f, 2.1f, 0.2f), 0.05f, 0.04f, (int)sx + 9, 6), "madera", Vector3.zero);
            }
            n.Pieza(Obra.Palo(new Vector3(-1.15f, 1.9f, 0.07f), new Vector3(1.2f, 1.9f, 0.07f), 0.07f, 0.06f, 31), "madera", Vector3.zero);
            for (int i = 0; i < 9; i++) n.Pieza(Geo.Toro(0.085f, 0.014f, 5, 12), "#a89468", new Vector3(-0.12f + i * 0.028f, 1.9f, 0.07f), new Vector3(0, Mathf.PI / 2, 0));
            n.Pieza(Geo.Cilindro(0.012f, 0.012f, 0.86f, 5), "#a89468", new Vector3(0.1f, 1.45f, 0.15f));
            n.Pieza(Geo.Cilindro(0.16f, 0.13f, 0.27f, 12), "tabla", new Vector3(0.1f, 0.92f, 0.15f));
            foreach (var y in new[] { 0.85f, 0.99f }) n.Pieza(Geo.Toro(0.155f, 0.012f, 4, 12), "hierro", new Vector3(0.1f, y, 0.15f), new Vector3(Mathf.PI / 2, 0, 0));
            for (int i = 0; i < 12; i++) n.Pieza(Obra.Canto(0.09f + 0.1f * Obra.R(i + 60), i + 60), "piedra", new Vector3(Mathf.Cos(i * 0.9f) * (0.95f + 0.3f * Obra.R(i)), 0.02f, Mathf.Sin(i * 0.9f) * (0.95f + 0.3f * Obra.R(i))));
            n.Instanciar(raiz, Registrar);
            Colision(raiz, new Vector3(0, 0.5f, 0), new Vector3(1.6f, 1, 1.6f));
        }
    }
}
