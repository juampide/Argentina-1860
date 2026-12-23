using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Peso de los golpes: una pausa cortísima al pegar y una sacudida leve de la cámara (ideas del skill game-feel).
    /// Es el único que toca Time.timeScale. Si algún día hay menú de pausa, tiene que ponerse de acuerdo con este componente.
    /// </summary>
    public class Impacto : MonoBehaviour
    {
        /// Fuerza de la sacudida, de 0 (apagada) a 1. Para el futuro menú de opciones.
        public static float Fuerza = 1f;
        /// Con false no hay micropausa.
        public static bool Pausas = true;

        const float LENTO = 0.05f, DECAE = 2.2f, FRECUENCIA = 22f;
        /// Corrimiento máximo de la cámara, como parte de la mitad del alto que se ve.
        const float CORRIMIENTO = 0.06f;

        static Impacto inst;
        float hasta, temblor;
        bool frenado;

        /// Cuánto tiembla ahora (0 a 1).
        public static float Temblor => inst != null ? inst.temblor : 0f;
        public static bool Frenado => inst != null && inst.frenado;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { inst = null; Time.timeScale = 1f; }

        /// pausa en segundos reales; fuerza de 0 a 1 (se suma a lo que ya venga temblando).
        public static void Golpe(float pausa, float fuerza)
        {
            if (!Application.isPlaying) return;
            if (inst == null) inst = new GameObject("Impacto").AddComponent<Impacto>();
            inst.temblor = Mathf.Clamp01(Mathf.Max(inst.temblor, fuerza) + Mathf.Min(inst.temblor, fuerza) * 0.3f);
            if (!Pausas || pausa <= 0f || Time.timeScale == 0f) return;
            inst.hasta = Mathf.Max(inst.hasta, Time.unscaledTime + pausa);
            inst.frenado = true;
            Time.timeScale = LENTO;
        }

        /// Lo que se corre la cámara en este cuadro (x: derecha, y: arriba), en metros, según cuánto se ve.
        public static Vector2 Corrimiento(float vista)
        {
            if (inst == null || inst.temblor <= 0f) return Vector2.zero;
            float k = inst.temblor * inst.temblor * Mathf.Clamp01(Fuerza) * CORRIMIENTO * vista, t = Time.unscaledTime * FRECUENCIA;
            return new Vector2(Mathf.PerlinNoise(t, 0.5f) * 2f - 1f, Mathf.PerlinNoise(t, 10.5f) * 2f - 1f) * k;
        }

        void Update()
        {
            // en tiempo real: con el juego frenado, el tiempo normal casi no avanza
            temblor = Mathf.Max(0f, temblor - DECAE * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            if (frenado && Time.unscaledTime >= hasta) Soltar();
        }

        void OnDisable() { if (frenado) Soltar(); }

        void Soltar() { frenado = false; if (Time.timeScale != 0f) Time.timeScale = 1f; }
    }
}
