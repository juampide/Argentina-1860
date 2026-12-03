using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Modelos de la fábrica de personajes (caras de Humans) para la gente sin nombre: los del fogón, la toldería y los transeúntes.
    /// Las fichas están en Resources/Fichas/Elenco (las crea AsignarModelosMundo). Las mujeres siguen con el modelo armado por código hasta que haya cuerpo femenino.
    /// </summary>
    public static class ElencoAnonimos
    {
        static FichaPersonaje[] gauchos, soldados;

        static void Cargar()
        {
            if (gauchos != null) return;
            var todas = Resources.LoadAll<FichaPersonaje>("Fichas/Elenco");
            var g = new System.Collections.Generic.List<FichaPersonaje>();
            var s = new System.Collections.Generic.List<FichaPersonaje>();
            foreach (var f in todas)
            {
                if (f == null || f.modeloBlender == null) continue;
                if (f.name.StartsWith("Soldado") || f.name == "Cabo") s.Add(f); else g.Add(f);
            }
            gauchos = g.ToArray(); soldados = s.ToArray();
        }

        /// Una ficha con modelo para ese estilo de aspecto, o null si no hay (se queda con el modelo armado por código).
        public static FichaPersonaje Para(Estilo estilo, System.Random r)
        {
            Cargar();
            var lista = estilo == Estilo.Soldado ? soldados : estilo == Estilo.Poncho ? gauchos : null;
            return lista == null || lista.Length == 0 ? null : lista[r.Next(lista.Length)];
        }
    }
}
