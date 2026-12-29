using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    public enum TipoSuceso { Amago, Herida, Muerte, Animal, Ruido }

    /// Cosas fuertes que pasan cerca y que la gente y los animales ven u oyen: un golpe al aire, alguien herido, un muerto, un animal cazado.
    /// Cada uno mira la lista cuando le toca y se acuerda de la última que atendió. Se borran solas a los 3 segundos.
    public static class Sucesos
    {
        public struct Suceso { public int id; public TipoSuceso tipo; public Vector3 pos, autor; public float t; public Transform victima; }

        public static readonly List<Suceso> Lista = new List<Suceso>();
        public static int Ultimo { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Limpiar() { Lista.Clear(); Ultimo = 0; }

        public static void Avisar(TipoSuceso tipo, Vector3 pos, Vector3 autor, Transform victima = null)
        {
            Lista.RemoveAll(s => Time.time - s.t > 3f);
            Lista.Add(new Suceso { id = ++Ultimo, tipo = tipo, pos = pos, autor = autor, t = Time.time, victima = victima });
        }

        /// Hasta dónde se entera la gente.
        public static float Alcance(TipoSuceso t) => t == TipoSuceso.Amago ? 7f : t == TipoSuceso.Animal ? 16f : t == TipoSuceso.Ruido ? 45f : 38f;
    }

    /// Lo que los demás perciben del jugador: dónde está, a qué velocidad anda, si va armado, a caballo o agachado. Se calcula una vez por cuadro.
    public static class Presencia
    {
        public static Vector3 Pos { get; private set; }
        public static Vector3 Vel { get; private set; }
        public static float Rapidez => Vel.magnitude;
        /// Segundos que lleva quieto.
        public static float Quieto { get; private set; }
        public static bool Montado { get; private set; }
        public static bool Agachado { get; private set; }
        /// Lleva el cuchillo, la espada o el arco en la mano.
        public static bool Armado { get; private set; }
        /// Tensando el arco o tirando un golpe.
        public static bool Amenaza { get; private set; }

        static int cuadro = -1; static bool hay;
        static ControlJugador jug; static Luchador lucha; static Arqueria arco;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Limpiar() { cuadro = -1; hay = false; jug = null; lucha = null; arco = null; Vel = Vector3.zero; Quieto = 0; }

        public static void Mirar(Transform jugador)
        {
            if (jugador == null || cuadro == Time.frameCount) return;
            cuadro = Time.frameCount;
            if (jug == null || jug.transform != jugador) { jug = jugador.GetComponent<ControlJugador>(); lucha = null; arco = null; hay = false; }
            if (lucha == null) lucha = jugador.GetComponent<Luchador>();
            if (arco == null) arco = jugador.GetComponent<Arqueria>();
            float dt = Time.deltaTime;
            var d = jugador.position - Pos; d.y = 0;
            Pos = jugador.position;
            if (dt > 0f)
            {
                var v = !hay || d.magnitude / dt > 30f ? Vector3.zero : d / dt;   // un salto de lugar no es una corrida
                Vel = Vector3.Lerp(Vel, v, 1f - Mathf.Exp(-dt * 8f));
            }
            hay = true;
            Quieto = Rapidez < 0.4f ? Quieto + dt : 0f;
            Montado = jug != null && jug.Montura != null;
            Agachado = jug != null && jug.Agachado;
            bool conArco = arco != null && arco.ArcoEnMano;
            Armado = !Montado && (conArco || (lucha != null && lucha.arma != ArmaCuerpo.Punos));
            Amenaza = (conArco && arco.Ocupado) || (lucha != null && lucha.estado == Luchador.Est.Atacando);
        }

        /// Cuánto impone el jugador a un animal: 1 caminando; menos si va agachado o lleva rato quieto; más si corre o galopa.
        public static float Impone => Factor(Rapidez, Quieto, Agachado, Montado);

        public static float Factor(float rapidez, float quieto, bool agachado, bool montado)
        {
            if (agachado) return rapidez < 0.4f ? 0.4f : 0.5f;
            if (quieto > 2f) return Mathf.Lerp(0.9f, 0.6f, Mathf.InverseLerp(2f, 12f, quieto));
            return rapidez > 6f ? (montado ? 1.4f : 1.3f) : 1f;
        }
    }
}
