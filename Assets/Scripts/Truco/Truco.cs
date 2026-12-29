using System.Collections.Generic;
using System.Linq;

namespace Argentina1860
{
    public enum Palo { Oro, Copa, Espada, Basto }

    /// Un naipe de la baraja española de 40 (sin ochos, nueves ni comodines).
    public readonly struct Naipe : System.IEquatable<Naipe>
    {
        public readonly int numero; public readonly Palo palo;
        public Naipe(int numero, Palo palo) { this.numero = numero; this.palo = palo; }

        /// Fuerza en el truco: 14 el ancho de espadas, 1 los cuatros.
        public int Fuerza
        {
            get
            {
                switch (numero)
                {
                    case 1: return palo == Palo.Espada ? 14 : palo == Palo.Basto ? 13 : 8;
                    case 7: return palo == Palo.Espada ? 12 : palo == Palo.Oro ? 11 : 4;
                    case 3: return 10;
                    case 2: return 9;
                    case 12: return 7;
                    case 11: return 6;
                    case 10: return 5;
                    default: return numero - 3;   // 6, 5 y 4
                }
            }
        }

        /// Lo que vale para el envido (las figuras, cero).
        public int Tantos => numero >= 10 ? 0 : numero;

        public string Nombre => (numero == 1 ? "ancho" : numero == 10 ? "sota" : numero == 11 ? "caballo" : numero == 12 ? "rey" : numero.ToString()) + " de " + (palo == Palo.Oro ? "oro" : palo == Palo.Copa ? "copa" : palo == Palo.Espada ? "espada" : "basto");
        public bool Equals(Naipe o) => o.numero == numero && o.palo == palo;
        public override bool Equals(object o) => o is Naipe n && Equals(n);
        public override int GetHashCode() => numero * 4 + (int)palo;
        public override string ToString() => Nombre;

        public static List<Naipe> Baraja()
        {
            var l = new List<Naipe>(40);
            foreach (var p in new[] { Palo.Oro, Palo.Copa, Palo.Espada, Palo.Basto })
                foreach (var n in new[] { 1, 2, 3, 4, 5, 6, 7, 10, 11, 12 }) l.Add(new Naipe(n, p));
            return l;
        }

        /// Tantos de una mano para el envido: 20 más los dos más altos del mismo palo, o el naipe más alto.
        public static int Envido(IEnumerable<Naipe> mano)
        {
            int mejor = 0;
            foreach (var g in mano.GroupBy(c => c.palo))
            {
                var t = g.Select(c => c.Tantos).OrderByDescending(x => x).ToList();
                mejor = System.Math.Max(mejor, t.Count >= 2 ? 20 + t[0] + t[1] : t[0]);
            }
            return mejor;
        }
    }

    public enum Jugada { Carta, Envido, RealEnvido, FaltaEnvido, Truco, Retruco, ValeCuatro, Quiero, NoQuiero, Mazo }

    /// <summary>
    /// Una partida de truco mano a mano, sin flor. Son solo las reglas: no dibuja, no espera y no decide por nadie.
    /// Los jugadores son 0 y 1. Se pregunta qué puede hacer cada uno con <see cref="Opciones"/> y se juega con <see cref="Hacer"/>.
    /// </summary>
    public class PartidaTruco
    {
        public readonly int Meta;
        public readonly int[] Puntos = new int[2];
        /// Quién es mano (el que juega primero y gana los empates). El otro reparte.
        public int Mano { get; private set; }
        /// Cartas que le quedan a cada uno, y las que ya jugó, en orden.
        public readonly List<Naipe>[] EnMano = { new List<Naipe>(), new List<Naipe>() };
        public readonly List<Naipe>[] Jugadas = { new List<Naipe>(), new List<Naipe>() };
        /// Quién ganó cada vuelta (0, 1 o -1 si fue parda).
        public readonly List<int> Vueltas = new List<int>();

        public bool ManoTerminada { get; private set; }
        public int GanadorMano { get; private set; } = -1;
        public int Ganador => Puntos[0] >= Meta ? 0 : Puntos[1] >= Meta ? 1 : -1;

        // envido
        /// Tantos que cantó cada uno al querer el envido (-1: no los dijo; -2: dijo "son buenas").
        public readonly int[] Cantado = { -1, -1 };
        public bool EnvidoHecho { get; private set; }
        /// Quién ganó el envido y cuántos puntos, para contarlo en pantalla (-1 si no hubo).
        public int GanadorEnvido { get; private set; } = -1;
        public int PuntosEnvido { get; private set; }
        int envQuerido, envNoQuerido, cuantosEnvidos; bool envReal, envFalta;

        // truco: nivel querido (0 nada, 1 truco, 2 retruco, 3 vale cuatro)
        public int NivelTruco { get; private set; }
        int trucoPedido, puedeSubir = -1;

        enum Pendiente { Nada, Envido, Truco }
        Pendiente pendiente;
        int responde = -1, turno;
        int trucoEspera = -1;   // cantaron truco y el otro contestó "el envido está primero": quién debe responder después

        readonly System.Random rnd;

        public PartidaTruco(int meta, System.Random rnd, int mano = 0)
        {
            Meta = meta; this.rnd = rnd; Mano = 1 - mano;
            Repartir();
        }

        /// A quién le toca hacer algo ahora (jugar o contestar); -1 si la mano terminó.
        public int LeToca => ManoTerminada ? -1 : responde >= 0 ? responde : turno;
        public bool HayQueResponder => !ManoTerminada && responde >= 0;
        /// Puntos que vale la mano ahora, y los que valdría si se quiere lo que está cantado.
        public int ValorMano => NivelTruco + 1;
        public int ValorPedido => pendiente == Pendiente.Truco ? trucoPedido + 1 : pendiente == Pendiente.Envido ? (envFalta ? Falta : envQuerido) : 0;
        public int ValorSiNo => pendiente == Pendiente.Truco ? trucoPedido : pendiente == Pendiente.Envido ? envNoQuerido : 0;
        public bool EnvidoPendiente => pendiente == Pendiente.Envido;
        public bool TrucoPendiente => pendiente == Pendiente.Truco;
        /// Falta envido: lo que le falta para ganar al que va adelante.
        int Falta => Meta - System.Math.Max(Puntos[0], Puntos[1]);

        /// Reparte una mano nueva; la mano pasa al otro jugador.
        public void Repartir()
        {
            var b = Naipe.Baraja();
            for (int i = b.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t = b[i]; b[i] = b[j]; b[j] = t; }
            Repartir(b.Take(3), b.Skip(3).Take(3));
        }

        /// Reparte estas cartas (para tests).
        public void Repartir(IEnumerable<Naipe> cero, IEnumerable<Naipe> uno)
        {
            Mano = 1 - Mano; turno = Mano; responde = -1; pendiente = Pendiente.Nada; trucoEspera = -1;
            EnMano[0].Clear(); EnMano[1].Clear(); EnMano[0].AddRange(cero); EnMano[1].AddRange(uno);
            foreach (var j in Jugadas) j.Clear();
            Vueltas.Clear(); ManoTerminada = false; GanadorMano = -1;
            Cantado[0] = Cantado[1] = -1; EnvidoHecho = false; GanadorEnvido = -1; PuntosEnvido = 0;
            envQuerido = envNoQuerido = cuantosEnvidos = 0; envReal = envFalta = false;
            NivelTruco = trucoPedido = 0; puedeSubir = -1;
        }

        bool PuedeEnvido(int j) => !EnvidoHecho && Vueltas.Count == 0 && Jugadas[j].Count == 0 && NivelTruco == 0 && trucoPedido <= 1;

        public List<Jugada> Opciones(int j)
        {
            var l = new List<Jugada>();
            if (Ganador >= 0 || LeToca != j) return l;
            if (pendiente == Pendiente.Envido)
            {
                l.Add(Jugada.Quiero); l.Add(Jugada.NoQuiero);
                if (cuantosEnvidos == 1 && !envReal && !envFalta) l.Add(Jugada.Envido);
                if (!envReal && !envFalta) l.Add(Jugada.RealEnvido);
                if (!envFalta) l.Add(Jugada.FaltaEnvido);
                return l;
            }
            if (pendiente == Pendiente.Truco)
            {
                l.Add(Jugada.Quiero); l.Add(Jugada.NoQuiero);
                if (trucoPedido < 3) l.Add(trucoPedido == 1 ? Jugada.Retruco : Jugada.ValeCuatro);
            }
            else
            {
                l.Add(Jugada.Carta);
                if (NivelTruco < 3 && (puedeSubir < 0 || puedeSubir == j)) l.Add(NivelTruco == 0 ? Jugada.Truco : NivelTruco == 1 ? Jugada.Retruco : Jugada.ValeCuatro);
                l.Add(Jugada.Mazo);
            }
            if (PuedeEnvido(j)) { l.Add(Jugada.Envido); l.Add(Jugada.RealEnvido); l.Add(Jugada.FaltaEnvido); }
            return l;
        }

        /// Hace una jugada; carta es la posición en EnMano. Devuelve false si no se podía.
        public bool Hacer(int j, Jugada q, int carta = 0)
        {
            if (!Opciones(j).Contains(q)) return false;
            int otro = 1 - j;
            switch (q)
            {
                case Jugada.Carta:
                    if (carta < 0 || carta >= EnMano[j].Count) return false;
                    Jugadas[j].Add(EnMano[j][carta]); EnMano[j].RemoveAt(carta);
                    if (Jugadas[otro].Count < Jugadas[j].Count) turno = otro; else CerrarVuelta();
                    break;
                case Jugada.Envido: case Jugada.RealEnvido: case Jugada.FaltaEnvido:
                    if (pendiente == Pendiente.Truco) trucoEspera = j;   // "el envido está primero"
                    envNoQuerido = System.Math.Max(1, envQuerido);
                    if (q == Jugada.Envido) { envQuerido += 2; cuantosEnvidos++; } else if (q == Jugada.RealEnvido) { envQuerido += 3; envReal = true; } else envFalta = true;
                    pendiente = Pendiente.Envido; responde = otro;
                    break;
                case Jugada.Truco: case Jugada.Retruco: case Jugada.ValeCuatro:
                    if (pendiente == Pendiente.Truco) NivelTruco = trucoPedido;   // subir es querer lo anterior
                    trucoPedido = NivelTruco + 1; pendiente = Pendiente.Truco; responde = otro;
                    break;
                case Jugada.Quiero:
                    if (pendiente == Pendiente.Envido) ResolverEnvido();
                    else { NivelTruco = trucoPedido; puedeSubir = j; pendiente = Pendiente.Nada; responde = -1; }
                    break;
                case Jugada.NoQuiero:
                    if (pendiente == Pendiente.Envido) CerrarEnvido(otro, envNoQuerido); else Terminar(otro, trucoPedido);
                    break;
                case Jugada.Mazo:
                    // irse de entrada, sin que se haya cantado el envido, regala también ese punto
                    Terminar(otro, ValorMano + (Vueltas.Count == 0 && !EnvidoHecho ? 1 : 0));
                    break;
            }
            return true;
        }

        void ResolverEnvido()
        {
            int pie = 1 - Mano, a = TantosDe(Mano), b = TantosDe(pie), g = b > a ? pie : Mano;   // el empate es de la mano
            Cantado[Mano] = a; Cantado[pie] = g == pie ? b : -2;
            CerrarEnvido(g, envFalta ? Falta : envQuerido);
        }

        /// Tantos con las tres cartas que le tocaron, estén en la mano o en la mesa.
        public int TantosDe(int j) => Naipe.Envido(EnMano[j].Concat(Jugadas[j]));

        void CerrarEnvido(int gana, int puntos)
        {
            EnvidoHecho = true; GanadorEnvido = gana; PuntosEnvido = puntos;
            pendiente = Pendiente.Nada; responde = -1;
            Sumar(gana, puntos);
            if (Ganador >= 0) { ManoTerminada = true; return; }
            if (trucoEspera >= 0) { pendiente = Pendiente.Truco; responde = trucoEspera; trucoEspera = -1; }
        }

        void CerrarVuelta()
        {
            int i = Vueltas.Count, a = Jugadas[0][i].Fuerza, b = Jugadas[1][i].Fuerza;
            int g = a > b ? 0 : b > a ? 1 : -1;
            Vueltas.Add(g);
            int fin = QuienGana(Vueltas, Mano);
            if (fin >= 0) { Terminar(fin, ValorMano); return; }
            turno = g >= 0 ? g : Mano;
        }

        /// Quién ganó la mano con estas vueltas, o -1 si todavía no se define.
        /// Primera parda: la define la segunda (y si no, la tercera). Parda después: gana el que hizo primera. Todo pardo: la mano.
        public static int QuienGana(IList<int> v, int mano)
        {
            if (v.Count < 2) return -1;
            if (v[0] < 0) { if (v[1] >= 0) return v[1]; return v.Count < 3 ? -1 : v[2] >= 0 ? v[2] : mano; }
            if (v[1] < 0 || v[1] == v[0]) return v[0];
            return v.Count < 3 ? -1 : v[2] >= 0 ? v[2] : v[0];
        }

        void Terminar(int gana, int puntos)
        {
            ManoTerminada = true; GanadorMano = gana; responde = -1; pendiente = Pendiente.Nada;
            Sumar(gana, puntos);
        }

        void Sumar(int j, int n) => Puntos[j] = System.Math.Min(Meta, Puntos[j] + n);
    }
}
