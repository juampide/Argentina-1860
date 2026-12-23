using System;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Catálogo de arquetipos (Resources/BasePersonajes): los cuerpos vestidos sobre los que se arman todos los personajes del mundo.
    /// Lo escribe el menú Argentina 1860 → Personajes → Preparar la base; guarda también el color promedio de cada textura,
    /// para que al teñir una prenda quede del color pedido en la ficha.
    /// </summary>
    public class BasePersonajes : ScriptableObject
    {
        [Serializable]
        public class Arquetipo
        {
            public string nombre;
            public string descripcion;
            public bool mujer;
            public GameObject modelo;
            [HideInInspector] public string[] materiales;
            [HideInInspector] public Vector3[] medias;      // color promedio (lineal) de cada material, en el mismo orden
        }

        public Arquetipo[] arquetipos = new Arquetipo[0];

        static BasePersonajes instancia;
        public static BasePersonajes Instancia => instancia != null ? instancia : (instancia = Resources.Load<BasePersonajes>("BasePersonajes"));

        public Arquetipo Buscar(string nombre) { foreach (var a in arquetipos) if (a.nombre == nombre) return a; return null; }
        public Arquetipo De(GameObject modelo) { foreach (var a in arquetipos) if (a.modelo == modelo) return a; return null; }

        public bool Media(string material, out Vector3 media)
        {
            foreach (var a in arquetipos)
            {
                if (a.materiales == null || !material.StartsWith(a.nombre + "_")) continue;
                int i = Array.IndexOf(a.materiales, material);
                if (i >= 0) { media = a.medias[i]; return true; }
            }
            media = Vector3.one;
            return false;
        }
    }
}
