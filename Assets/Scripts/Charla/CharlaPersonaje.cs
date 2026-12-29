using System;
using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// La charla con opciones de un personaje (Docs/guion/charla-ia.md). La edita diseño: en cada momento el Gallego elige
    /// entre tres tonos, y cada tono tiene su frase, la respuesta escrita del personaje y lo que cambia en la relación.
    /// La IA solo dice la respuesta con otras palabras. Va en Assets/Resources/Charlas, con el id del personaje.
    /// En las respuestas, {yerba}, {sal}, {tabaco}... se reemplazan por el precio de hoy, en palabras.
    /// </summary>
    [CreateAssetMenu(menuName = "Argentina 1860/Charla de personaje")]
    public class CharlaPersonaje : ScriptableObject
    {
        [Tooltip("El id de la ficha del personaje")]
        public string id;

        [Header("Saludos y despedidas")]
        [TextArea(1, 3)] public string[] saludos;
        [TextArea(1, 3)] public string[] saludosVuelta;
        [TextArea(1, 3)] public string saludoMolesto;
        [TextArea(1, 3)] public string despedida;
        [TextArea(1, 3)] public string despedidaMolesta;

        [Header("La charla (empieza por el primer momento)")]
        public Momento[] momentos;

        [Header("Para la IA")]
        [Tooltip("Quién es y cómo trata al Gallego. Corto.")]
        [TextArea(3, 8)] public string caracter;
        [Tooltip("Dos o tres ejemplos de cómo cambia una frase sin cambiar lo que dice")]
        public Ejemplo[] ejemplos;
        [Tooltip("Si la IA usa alguna de estas palabras, se descarta y se dice la respuesta escrita")]
        public string[] prohibidas;

        [Serializable]
        public class Momento
        {
            public string id;
            public Opcion[] opciones;
        }

        [Serializable]
        public class Opcion
        {
            public string tono;
            [Tooltip("Lo que dice el Gallego")]
            [TextArea(1, 3)] public string texto;
            [Tooltip("Lo que contesta el personaje")]
            [TextArea(2, 4)] public string @base;
            [Tooltip("El id del momento que sigue. Vacío: vuelve al primero")]
            public string sigue;
            [Tooltip("La respuesta esquiva un secreto: se dice siempre tal cual, nunca pasa por la IA")]
            public bool secreto;
            [Range(-3, 3)] public int confianza, simpatia, respeto, enojo;
        }

        [Serializable]
        public class Ejemplo
        {
            [TextArea(1, 2)] public string pregunta;
            [TextArea(1, 3)] public string @base;
            [TextArea(1, 3)] public string respuesta;
        }

        public Momento Buscar(string idMomento)
        {
            if (momentos == null || momentos.Length == 0) return null;
            if (!string.IsNullOrEmpty(idMomento)) foreach (var m in momentos) if (m.id == idMomento) return m;
            return momentos[0];
        }

        static readonly Dictionary<string, CharlaPersonaje> vistas = new Dictionary<string, CharlaPersonaje>();

        /// La charla de este personaje, o null si no tiene (habla con las líneas de su ficha).
        public static CharlaPersonaje De(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!vistas.TryGetValue(id, out var c)) vistas[id] = c = Resources.Load<CharlaPersonaje>("Charlas/" + id);
            return c;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AlArrancar() => vistas.Clear();
    }
}
