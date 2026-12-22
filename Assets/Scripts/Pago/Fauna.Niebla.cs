using System;
using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    public partial class Fauna
    {
        readonly Dictionary<Animal, bool> ocultoPorNiebla = new Dictionary<Animal, bool>();

        /// Esconde los animales que están fuera de la vista del jugador (niebla de guerra) y muestra los que entran en ella.
        public void MostrarSegunVista(Func<Vector3, float> visibilidad)
        {
            foreach (var a in animales)
            {
                if (a == null || a.m == null || a.m.raiz == null) continue;
                bool ver = visibilidad(a.m.raiz.position) > 0.5f;
                ocultoPorNiebla.TryGetValue(a, out bool oculto);
                if (ver != oculto) continue;   // ya está como corresponde
                foreach (var r in a.m.raiz.GetComponentsInChildren<Renderer>(true)) r.enabled = ver;
                ocultoPorNiebla[a] = !ver;
            }
        }
    }
}
