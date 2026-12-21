using System.Collections.Generic;
using System.Linq;

namespace Argentina1860
{
    /// <summary>
    /// Prender y mantener un fogón: con el yesquero y algo que arda (leña, bosta seca, cardo). Cuánto arde cada
    /// cosa lo dice su ficha (<see cref="FichaObjeto.arde"/>, en horas del juego). Para prender se usa primero lo que
    /// arde poco (el cardo prende enseguida), y se guarda la leña.
    /// </summary>
    public static class Combustible
    {
        public const string YESQUERO = "yesquero", HACHA = "hacha", LENA = "lena";
        /// Horas de fuego que hay que juntar para que prenda (con menos, se apaga enseguida).
        public const float PARA_PRENDER = 1f;
        /// Lo más que se le puede cargar a un fogón, en horas.
        public const float MAXIMO = 8f;

        public static float Horas(IEnumerable<(FichaObjeto o, int n)> morral) => morral.Where(x => x.o.Arde).Sum(x => x.o.arde * x.n);

        /// Qué quemar para juntar al menos <paramref name="horas"/> de fuego, empezando por lo que arde menos.
        /// Null si no alcanza.
        public static List<(FichaObjeto o, int n)> QueQuemar(IEnumerable<(FichaObjeto o, int n)> morral, float horas)
        {
            var r = new List<(FichaObjeto, int)>();
            float junto = 0;
            foreach (var (o, n) in morral.Where(x => x.o.Arde && x.n > 0).OrderBy(x => x.o.arde))
            {
                int usa = 0;
                while (usa < n && junto < horas - 1e-4f) { usa++; junto += o.arde; }
                if (usa > 0) r.Add((o, usa));
                if (junto >= horas - 1e-4f) return r;
            }
            return null;
        }

        /// Se puede prender un fuego con lo que hay en el morral. Si no, por qué.
        public static bool PuedePrender(out string porQue)
        {
            porQue = null;
            if (Partida.Cantidad(YESQUERO) == 0) porQue = "falta un yesquero";
            else if (Horas(Partida.Morral()) < PARA_PRENDER - 1e-4f) porQue = "falta leña, bosta seca o cardo";
            return porQue == null;
        }

        /// Prende el fogón con lo del morral (no gasta el yesquero). Devuelve false si no se pudo.
        public static bool Prender(Fogon f)
        {
            if (f == null || !PuedePrender(out _)) return false;
            var quema = QueQuemar(Partida.Morral(), PARA_PRENDER);
            if (quema == null) return false;
            float horas = 0;
            foreach (var (o, n) in quema) { Partida.Sacar(o, n); horas += o.arde * n; }
            f.Echar(horas);
            return true;
        }

        /// Echa una cosa del morral al fuego.
        public static bool Echar(Fogon f, FichaObjeto o)
        {
            if (f == null || o == null || !o.Arde || f.Reserva >= MAXIMO - 0.05f || !Partida.Sacar(o)) return false;
            f.Echar(o.arde);
            return true;
        }
    }
}
