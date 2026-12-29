using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace Argentina1860
{
    /// Un modelo de lenguaje que le pone voz a los personajes. El juego funciona igual sin ninguno.
    public interface IVozPersonaje
    {
        bool Lista { get; }
        /// Empieza a cargar en segundo plano. Se puede llamar muchas veces.
        void Preparar();
        /// Contesta al pedido, o null si no puede. Los ejemplos son pares (pedido, respuesta).
        Task<string> Decir(string sistema, IReadOnlyList<(string pedido, string respuesta)> ejemplos, string pedido);
    }

    /// <summary>
    /// Une el juego con la IA: arma el pedido y decide si lo que vuelve sirve. El motor (Assets/Scripts/IA) se anota solo
    /// si el paquete LLMUnity está instalado.
    /// </summary>
    public static class Voz
    {
        public static IVozPersonaje Motor;
        /// Apaga la IA: los personajes dicen siempre las respuestas escritas.
        public static bool Apagada;
        /// Para revisar: cuántas frases de la IA se usaron y cuántas se descartaron en esta corrida, y las últimas.
        public static int Usadas, Descartadas;
        public static readonly List<string> Registro = new List<string>();

        /// Lo que se espera a la IA antes de decir la respuesta escrita.
        public const int ESPERA_MS = 4000;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AlArrancar() { Motor = null; Apagada = false; Usadas = Descartadas = 0; Registro.Clear(); }

        const string REGLAS = "\n\nTe doy lo que dijo el Gallego y la IDEA de la respuesta. Escribí esa misma idea con palabras un poco distintas, como la diría el personaje en voz alta. Conservá todos los datos y el sentido. No agregues hechos, nombres ni números. Frases cortas, correctas y claras. Como mucho tres frases. Si está molesto, más seco; si está a gusto, más cálido.";

        static string Pedido(string dicho, string idea, string animo) => $"Gallego: {dicho}\nIDEA: {idea}\nEl personaje está {animo}.";

        /// La respuesta dicha con otras palabras por la IA; si no hay IA, tarda o lo que dice no sirve, la respuesta escrita.
        public static async Task<string> Decir(CharlaPersonaje c, string dicho, string idea, string animo)
        {
            if (Apagada || Motor == null || !Motor.Lista) return idea;
            string dice = null;
            try
            {
                var ejemplos = (c.ejemplos ?? new CharlaPersonaje.Ejemplo[0]).Select(e => (Pedido(e.pregunta, e.@base, "tranquilo"), e.respuesta)).ToList();
                var tarea = Motor.Decir(c.caracter + REGLAS, ejemplos, Pedido(dicho, idea, animo));
                if (await Task.WhenAny(tarea, Task.Delay(ESPERA_MS)) == tarea) dice = Limpiar(await tarea);
            }
            catch (System.Exception e) { Debug.LogWarning("La voz con IA falló y se usa la respuesta escrita: " + e.Message); }
            bool sirve = Sirve(dice, idea, c.prohibidas);
            if (sirve) Usadas++; else Descartadas++;
            Registro.Add((sirve ? "SÍ  " : "NO  ") + idea + "  =>  " + (dice ?? "(no llegó a tiempo)"));
            if (Registro.Count > 60) Registro.RemoveAt(0);
            return sirve ? dice : idea;
        }

        public static string Limpiar(string t)
        {
            if (t == null) return null;
            t = Regex.Replace(t, @"<think>.*?</think>", "", RegexOptions.Singleline).Trim();
            return t.Trim('"', '«', '»', '“', '”', ' ');
        }

        /// <summary>
        /// ¿Se puede decir esta frase? Los modelos chicos cambian datos o inventan, así que se exige que diga lo mismo que la
        /// respuesta escrita: conserva casi todas sus palabras, agrega a lo sumo una y no usa ninguna prohibida.
        /// </summary>
        public static bool Sirve(string dice, string idea, string[] prohibidas)
        {
            if (string.IsNullOrWhiteSpace(dice) || dice.Length < 8 || dice.Length > idea.Length * 1.5f + 20) return false;
            if (dice.IndexOfAny(new[] { '\n', '<', '>', '{', '}', '[', ']', '(', ')', '*', ':' }) >= 0 && !idea.Contains(":")) return false;
            if (dice.Contains("\n") || !".!?…".Contains(dice[dice.Length - 1])) return false;
            var palabras = new HashSet<string>(Regex.Matches(dice.ToLowerInvariant(), @"\w+").Cast<Match>().Select(m => m.Value));
            if (prohibidas != null && prohibidas.Any(p => palabras.Contains(p.ToLowerInvariant()))) return false;
            if (palabras.Any(p => p.Any(char.IsDigit) && !idea.Contains(p))) return false;
            // no puede aparecer ni desaparecer una negación: "no vendo polvo" y "vendo polvo" comparten todo lo demás
            if (Negaciones(dice) != Negaciones(idea)) return false;
            var a = Raices(idea); var b = Raices(dice);
            if (a.Count == 0) return false;
            int conserva = a.Count(b.Contains);
            int nuevas = b.Count(x => !a.Contains(x) && !SUELTAS.Contains(x));
            return conserva >= Mathf.CeilToInt(a.Count * 0.85f) && nuevas <= 1;
        }

        static int Negaciones(string t) => Regex.Matches(t.ToLowerInvariant(), @"\b(no|ni|sin|nunca|nadie|nada)\b").Count;

        static HashSet<string> Raices(string t) =>
            new HashSet<string>(Regex.Matches(SinTildes(t.ToLowerInvariant()), @"[a-zñ]{4,}").Cast<Match>().Select(m => m.Value.Substring(0, 4)));

        static readonly HashSet<string> SUELTAS = Raices("para pero esta este esto como cuando usted señor amigo hasta donde todos mire bien algo cada porque entonces solo siempre también gallego");

        static string SinTildes(string t)
        {
            var sb = new StringBuilder();
            foreach (char ch in t.Replace("ñ", "\u0001").Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Replace("\u0001", "ñ");
        }

        static readonly string[] HASTA_29 = { "cero", "un", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve", "veinte", "veintiún", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis", "veintisiete", "veintiocho", "veintinueve" };
        static readonly string[] DECENAS = { "", "", "", "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa" };

        /// Un precio como se dice delante de "pesos" (veintiún, treinta y cinco). De 100 para arriba queda en números.
        public static string EnPalabras(int n) =>
            n < 0 || n > 99 ? n.ToString() : n < 30 ? HASTA_29[n] : DECENAS[n / 10] + (n % 10 == 0 ? "" : " y " + HASTA_29[n % 10]);
    }
}
