using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Qué piensa cada personaje del Gallego, de 0 a 10. Solo lo cambia el juego, nunca la IA. Vive mientras dura la
    /// partida (todavía no hay guardado).
    /// </summary>
    public class Relacion
    {
        public int Confianza = 2, Simpatia = 3, Respeto = 3, Enojo, Charlas;

        public const int MOLESTO = 4, HARTO = 8;

        public bool Molesto => Enojo >= MOLESTO;
        public bool Harto => Enojo >= HARTO;
        public bool LeCaeBien => !Molesto && Confianza + Simpatia >= 9;
        public string Animo => Molesto ? "molesto" : LeCaeBien ? "a gusto" : "tranquilo";

        public void Aplicar(CharlaPersonaje.Opcion o)
        {
            Confianza = Mathf.Clamp(Confianza + o.confianza, 0, 10);
            Simpatia = Mathf.Clamp(Simpatia + o.simpatia, 0, 10);
            Respeto = Mathf.Clamp(Respeto + o.respeto, 0, 10);
            Enojo = Mathf.Clamp(Enojo + o.enojo, 0, 10);
        }

        /// Entre una charla y la siguiente se le pasa un poco.
        public void Calmar() => Enojo = Mathf.Max(0, Enojo - 2);

        static readonly Dictionary<string, Relacion> todas = new Dictionary<string, Relacion>();

        public static Relacion Con(string id)
        {
            if (!todas.TryGetValue(id, out var r)) todas[id] = r = new Relacion();
            return r;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reiniciar() => todas.Clear();
    }
}
