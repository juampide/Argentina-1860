using UnityEngine;

namespace Argentina1860
{
    /// Qué trabajo es (decide dónde se hace y cómo se ve). Cada tipo nuevo necesita código.
    public enum TipoChanga { Siega, Zanjeo }

    /// <summary>
    /// Ficha de una changa a jornal: un trabajo que da un patrón (Anselmo, por ahora), se hace con F en el lugar
    /// marcado y se cobra al volver. La edita el diseño (paga, cuántas tareas, textos). Tiene que estar en
    /// <c>Assets/Resources/Changas</c> para que el juego la encuentre. Ver <see cref="Changas"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Argentina 1860/Ficha de changa")]
    public class FichaChanga : ScriptableObject
    {
        [Tooltip("Identificador corto, sin espacios ni acentos. No cambiarlo una vez en uso")]
        public string id;
        public string nombre;
        public TipoChanga tipo;
        [Tooltip("Quién da el trabajo y paga (se habla con él para empezar y para cobrar)")]
        public FichaPersonaje patron;

        [Header("Trabajo")]
        [Tooltip("Cuántas tareas tiene un jornal (gavillas que segar, tramos de zanja que cavar)")]
        [Min(1)] public int tareas = 10;
        [Tooltip("Segundos reales que dura cada tarea en el nivel 1 (un minuto real es una hora del juego)")]
        [Min(0.5f)] public float segundosPorTarea = 5;
        [Tooltip("Horas del juego hasta que el patrón vuelve a tener este trabajo (24 = una vez por día)")]
        [Min(0)] public float horasParaVolver = 20;

        [Header("Paga")]
        [Tooltip("Pesos por el jornal completo. Si deja antes, cobra la parte de lo hecho")]
        [Min(0)] public int jornal = 12;
        [Tooltip("Habilidad que sube con este trabajo (a más nivel, más rápido y mejor paga)")]
        public string habilidad = "siega";
        [Tooltip("Nivel con el que arranca el Gallego en esta habilidad (labrador de la meseta: la siega ya la sabe)")]
        [Min(1)] public int nivelInicial = 1;
        [Tooltip("Experiencia por cada tarea (un nivel son 6)")]
        [Min(0)] public float xpPorTarea = 0.5f;

        [Header("Textos")]
        [Tooltip("Lo que dice el patrón al darle el trabajo")]
        [TextArea(2, 4)] public string[] alOfrecer;
        [Tooltip("Lo que dice el patrón al pagarle el jornal completo")]
        [TextArea(2, 4)] public string[] alCobrar;
        [Tooltip("La tarea que se muestra arriba a la izquierda mientras trabaja")]
        [TextArea(2, 3)] public string instruccion;
        [Tooltip("Lo que dice el cartel de la F (por ejemplo, 'Segar el trigo con la hoz')")]
        public string accion = "Trabajar";

        /// Pesos que paga por el jornal completo con ese nivel: un 5 % más por nivel.
        public int Paga(int nivel) => Mathf.RoundToInt(jornal * (1 + 0.05f * (Mathf.Max(1, nivel) - 1)));

        /// Pesos por las tareas hechas si deja el trabajo antes de terminar.
        public int PagaParcial(int hechas, int nivel) => Mathf.FloorToInt(Paga(nivel) * Mathf.Clamp01((float)hechas / tareas));

        /// Segundos por tarea con ese nivel: un 8 % más rápido por nivel.
        public float Duracion(int nivel) => segundosPorTarea / (1 + 0.08f * (Mathf.Max(1, nivel) - 1));
    }
}
