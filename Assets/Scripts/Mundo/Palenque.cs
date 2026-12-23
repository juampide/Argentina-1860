using UnityEngine;

namespace Argentina1860
{
    /// Palenque para atar caballos: postes y una vara horizontal (palenque() de campo.js).
    public class Palenque : ProceduralBase
    {
        [Range(2, 10)] public int postes = 4;

        protected override void Construir(Transform raiz)
        {
            var n = new Nodo("palenque");
            for (int i = 0; i < postes; i++)
                {
                float x = -(postes - 1) * 0.9f + i * 1.8f;
                n.Pieza(Obra.Palo(new Vector3(x, -0.25f, 0), new Vector3(x + 0.08f * (Obra.R(i) - 0.5f), 1.55f + 0.15f * Obra.R(i + 9), 0), 0.13f, 0.1f, i + 3, 9), "madera", Vector3.zero);
                for (int k = 0; k < 3; k++) n.Pieza(Geo.Toro(0.135f, 0.016f, 5, 10), "#b9a27a", new Vector3(x, 1.3f + k * 0.035f, 0), new Vector3(Mathf.PI / 2, 0, 0.1f * (k - 1)));   // atadura de tiento
            }
            n.Pieza(Obra.Palo(new Vector3(-(postes - 1) * 0.9f - 0.3f, 1.35f, 0.1f), new Vector3((postes - 1) * 0.9f + 0.3f, 1.33f, 0.1f), 0.075f, 0.06f, 21), "madera", Vector3.zero);
            n.Instanciar(raiz, Registrar);
            Colision(raiz, new Vector3(0, 0.8f, 0), new Vector3((postes - 1) * 1.8f + 0.4f, 1.6f, 0.3f));
        }
    }
}
