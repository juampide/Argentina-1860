using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Telas reales (fotos CC0 de ambientCG, con su relieve) para la ropa de los modelos de Blender.
    /// Cada tela lista los nombres de material de Blender que la usan ("saco", "pantalon", "cuero"...): el color lo sigue poniendo la prenda,
    /// la foto aporta el claro/oscuro del tejido y el relieve. Vive en Resources/TelasPersonaje.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Argentina/Telas de personaje", fileName = "TelasPersonaje")]
    public class TelasPersonaje : ScriptableObject
    {
        [System.Serializable]
        public class Tela
        {
            public string nombre;
            [Tooltip("Nombres de material de Blender (sin el prefijo del personaje) que llevan esta tela")]
            public string[] materiales;
            public Texture2D foto, relieve;
            [Tooltip("Repeticiones por metro: más alto = tejido más fino")]
            public float escala = 4f;
            [Range(0, 1)] public float fuerza = 1f;
            [Range(0, 3)] public float fuerzaRelieve = 1.8f;
            [Tooltip("Cuánto se marca el claro/oscuro del tejido (1 = como la foto)")]
            [Range(0, 4)] public float contraste = 1.8f;
        }

        public Tela[] telas;

        static TelasPersonaje instancia;
        static bool buscada;

        static TelasPersonaje Instancia
        {
            get
            {
                if (!buscada || instancia == null) { instancia = Resources.Load<TelasPersonaje>("TelasPersonaje"); buscada = true; }
                return instancia;
            }
        }

        /// La tela para un material de Blender ("Estanciero_saco", "Capataz_calzado.001"), o null si va lisa (piel, pelo, oro, ojos).
        public static Tela Para(string material)
        {
            var t = Instancia;
            if (t == null || t.telas == null || string.IsNullOrEmpty(material)) return null;
            string n = material;
            int i = n.IndexOf('_'); if (i >= 0) n = n.Substring(i + 1);
            int p = n.IndexOf('.'); if (p >= 0) n = n.Substring(0, p);
            n = n.ToLowerInvariant();
            foreach (var tela in t.telas)
                if (tela != null && tela.materiales != null)
                    foreach (var m in tela.materiales)
                        if (m == n) return tela;
            return null;
        }

        /// Copia el material de la prenda y le pone la tela.
        public static void Aplicar(Material m, Tela tela)
        {
            m.SetTexture("_TelaColor", tela.foto);
            m.SetTexture("_TelaNormal", tela.relieve);
            m.SetFloat("_TelaEscala", tela.escala);
            m.SetFloat("_TelaFuerza", tela.fuerza);
            m.SetFloat("_TelaRelieve", tela.fuerzaRelieve);
            m.SetFloat("_TelaContraste", tela.contraste);
        }
    }
}
