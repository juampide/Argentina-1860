using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Modelos de la fábrica de personajes (caras de Humans) para la gente sin nombre: los del fogón, la toldería y los transeúntes.
    /// Las fichas están en Resources/Fichas/Elenco (las crea AsignarModelosMundo). Las mujeres siguen con el modelo armado por código hasta que haya cuerpo femenino.
    /// </summary>
    public static class ElencoAnonimos
    {
        static FichaPersonaje[] gauchos, soldados, paisanas, senoras;

        static void Cargar()
        {
            if (gauchos != null) return;
            var todas = Resources.LoadAll<FichaPersonaje>("Fichas/Elenco");
            var g = new System.Collections.Generic.List<FichaPersonaje>();
            var s = new System.Collections.Generic.List<FichaPersonaje>();
            var p = new System.Collections.Generic.List<FichaPersonaje>();
            var m = new System.Collections.Generic.List<FichaPersonaje>();
            foreach (var f in todas)
            {
                if (f == null || f.modeloBlender == null) continue;
                if (f.name.StartsWith("Soldado") || f.name == "Cabo") s.Add(f);
                else if (f.name.StartsWith("Paisana")) p.Add(f);
                else if (f.name == "Carmen" || f.name == "Mercedes") m.Add(f);
                else g.Add(f);
            }
            gauchos = g.ToArray(); soldados = s.ToArray(); paisanas = p.ToArray(); senoras = m.ToArray();
        }

        // gente armada sobre la base de personajes: pocas personas distintas por tipo, para no llenar la memoria de mallas
        const int PERSONAS = 8;
        static readonly System.Collections.Generic.Dictionary<string, FichaPersonaje> gente = new System.Collections.Generic.Dictionary<string, FichaPersonaje>();
        static readonly string[] HOMBRES = { "Gaucho", "Gaucho", "Capataz", "GauchoViejo", "Gaucho", "Capataz", "Gaucho", "GauchoViejo" };
        static readonly string[] MUJERES = { "AmberPobre", "Amber", "AmberPobre", "AmberPobre", "Amber", "AmberPantalon", "AmberPobre", "Amber" };

        // telas usadas y lavadas: menos color y un poco más oscuras
        static Color Gastado(Color c) { float g = c.grayscale; return Color.Lerp(c, new Color(g, g, g), 0.5f) * 0.85f; }

        /// Una persona sin nombre sobre un arquetipo, con cara, cuerpo y colores propios (los del aspecto que se le pasa); null si el estilo no tiene arquetipo.
        public static FichaPersonaje Persona(Aspecto a, System.Random r, bool chico = false, bool mujer = false)
        {
            var cat = BasePersonajes.Instancia;
            if (cat == null) return null;
            int i = r.Next(PERSONAS);
            string arq = a.estilo == Estilo.Soldado ? "Soldado" : a.estilo == Estilo.Poncho ? HOMBRES[i] : a.estilo == Estilo.Vestido ? MUJERES[i]
                : a.estilo == Estilo.Levita ? (a.sombrero == Sombrero.Kepi ? "Oficial" : "Senor") : a.estilo == Estilo.Mirinaque ? (i % 2 == 0 ? "Senora" : "SenoraVolados")
                : a.estilo == Estilo.Pregonero ? "Trabajador" : a.estilo == Estilo.Sotana ? "Cura"
                : a.estilo == Estilo.Quillango ? (mujer ? "AmberPobre" : chico ? "Trabajador" : i % 4 == 3 ? "GauchoViejo" : "Gaucho") : null;
            var modelo = arq != null ? cat.Buscar(arq) : null;
            if (modelo == null || modelo.modelo == null) return null;
            string clave = a.estilo + "|" + i + (chico ? "c" : "") + (mujer ? "m" : "") + (a.accesorio != Accesorio.Ninguno ? a.accesorio.ToString() : "");
            if (gente.TryGetValue(clave, out var f) && f != null) return f;
            f = ScriptableObject.CreateInstance<FichaPersonaje>();
            f.hideFlags = HideFlags.DontSave; f.id = clave; f.nombre = ""; f.lugar = "";
            f.aspecto = a; f.modeloBlender = modelo.modelo; f.escalaModelo = 1f;
            var g = f.rasgos;
            g.usar = true; g.SortearCara(r, 0.9f);
            g.altura = Mathf.Lerp(0.94f, 1.04f, (float)r.NextDouble()); g.contextura = Mathf.Clamp((a.contextura - 1f) * 5f, -0.8f, 0.8f);
            g.cambiarPiel = true; g.piel = Color.Lerp(a.piel, Conv.Hex("#8a5a3c"), 0.2f);      // curtida por el sol
            g.cambiarPelo = arq != "GauchoViejo"; g.pelo = a.pelo;
            if (chico || a.escala < 0.85f) f.escalaModelo = Mathf.Max(a.escala, 0.62f);
            bool oficial = arq == "Oficial";
            if (a.estilo == Estilo.Quillango)
            {
                // la gente de los toldos usaba también camisa, chiripá y poncho de trueque; el quillango queda para cuando haya modelo propio
                g.piel = a.piel; g.cambiarPelo = true;
                g.cambiarArriba = g.cambiarAbajo = g.cambiarFaja = true;
                g.arriba = Gastado(mujer ? a.ropa2 : a.poncho); g.abajo = Gastado(mujer ? a.poncho : a.pantalon); g.faja = Gastado(a.chaleco);
                g.cambiarPanuelo = true; g.panuelo = Gastado(a.colorSombrero); g.sinPanuelo = i % 2 == 0;
                if (!mujer) { g.sombrero = SombreroModelo.Ninguno; g.barba = BarbaModelo.Afeitado; }
            }
            else if (a.estilo == Estilo.Levita || a.estilo == Estilo.Pregonero || a.estilo == Estilo.Sotana || a.estilo == Estilo.Mirinaque)
            {
                g.piel = a.piel;      // gente de ciudad: sin el curtido del campo
                if (a.estilo != Estilo.Sotana && !oficial)
                {
                    g.cambiarArriba = g.cambiarAbajo = true;
                    g.arriba = Gastado(a.ropa); g.abajo = Gastado(modelo.mujer ? a.ropa : a.pantalon);
                }
                if (!modelo.mujer) g.barba = chico || a.escala < 0.85f || arq == "Cura" ? BarbaModelo.Afeitado : a.barba ? BarbaModelo.BarbaCorta : a.bigote == Bigote.Fino ? BarbaModelo.BigoteFino : a.bigote != Bigote.Ninguno ? BarbaModelo.Bigote : BarbaModelo.Afeitado;
                if ((arq == "Senor" || arq == "Trabajador") && a.sombrero != Sombrero.Ninguno && i % 3 != 0) { g.sombrero = SombreroModelo.Chambergo; g.cambiarSombrero = true; g.colorSombrero = a.colorSombrero; }
            }
            else if (a.estilo != Estilo.Soldado)
            {
                g.cambiarArriba = g.cambiarAbajo = true;
                g.arriba = Gastado(modelo.mujer ? a.ropa2 : a.poncho); g.abajo = Gastado(a.ropa);
                g.cambiarPanuelo = true; g.panuelo = Gastado(a.chaleco); g.sinPanuelo = r.NextDouble() < 0.3;
                g.cambiarSombrero = arq != "Capataz"; g.colorSombrero = a.colorSombrero;
                if (arq == "Gaucho") g.barba = a.barba ? BarbaModelo.LaDelModelo : a.bigote != Bigote.Ninguno ? BarbaModelo.Bigote : BarbaModelo.Afeitado;
            }
            else if (a.bigote == Bigote.Ninguno) g.barba = a.barba ? BarbaModelo.BarbaCorta : BarbaModelo.Afeitado;
            gente[clave] = f;
            return f;
        }

        /// Una ficha con modelo para ese estilo de aspecto, o null si no hay (se queda con el modelo armado por código).
        public static FichaPersonaje Para(Estilo estilo, System.Random r)
        {
            Cargar();
            var lista = estilo == Estilo.Soldado ? soldados : estilo == Estilo.Poncho ? gauchos : estilo == Estilo.Vestido ? paisanas : estilo == Estilo.Mirinaque ? senoras : null;
            return lista == null || lista.Length == 0 ? null : lista[r.Next(lista.Length)];
        }
    }
}
