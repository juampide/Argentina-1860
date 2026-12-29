namespace Argentina1860
{
    /// <summary>
    /// Los cuatro viejos de la mesa de truco: cómo juegan y qué dicen. Textos y carácter son de diseño; el aspecto está en
    /// las fichas de Resources/Fichas/Truco (una por id).
    /// </summary>
    public class Timbero
    {
        public string id;
        /// 0 a 1: ver RivalTruco.
        public float audacia, mentira, paciencia;
        /// Cuánto gesticula (0,3 casi nada; 1 normal; 1,3 exagerado). Los gestos de cada uno están en ActorTruco.
        public float gesto = 1;
        /// Plata que tiene para jugar por día.
        public int bolsillo;
        public string[] presentacion, espera, gana, pierde, seco;
        /// Lo que canta: envido, real envido, falta envido, truco, retruco, vale cuatro, quiero, no quiero.
        public string[] envido, real, falta, truco, retruco, vale4, quiero, noQuiero;

        public static readonly Timbero[] Todos =
        {
            new Timbero
            {
                id = "eusebio", gesto = 0.7f, audacia = 0.3f, mentira = 0.12f, paciencia = 0.35f, bolsillo = 20,
                presentacion = new[] { "Siéntese, mozo. Acá se juega despacio y se paga en el acto.", "Yo no miento nunca. Bueno, casi nunca." },
                espera = new[] { "¿Otra vuelta, mozo?" },
                gana = new[] { "Los años, mozo. No hay otro secreto." }, pierde = new[] { "Bien jugado. Cobre, que se lo ganó." }, seco = new[] { "Hoy ya me peló. Vuelva mañana." },
                envido = new[] { "Envido.", "Con permiso: envido." }, real = new[] { "Real envido." }, falta = new[] { "Falta envido, mozo." },
                truco = new[] { "Truco.", "Vamos a ver: truco." }, retruco = new[] { "Quiero retruco." }, vale4 = new[] { "Quiero vale cuatro." },
                quiero = new[] { "Quiero.", "Quiero, a ver." }, noQuiero = new[] { "No quiero.", "Paso, no quiero." },
            },
            new Timbero
            {
                id = "cirilo", gesto = 1.1f, audacia = 0.6f, mentira = 0.75f, paciencia = 0.1f, bolsillo = 25,
                presentacion = new[] { "¡Arrímese! Conmigo se aprende: a perder, pero se aprende.", "Si le digo que tengo el ancho, créame. O no me crea." },
                espera = new[] { "¿Vino a buscar la revancha o a dejarme otra ofrenda?" },
                gana = new[] { "¿Vio? No tenía nada. Ni un tres tenía." }, pierde = new[] { "¡Me leyó la cara! Tengo que dejarme la barba más larga." }, seco = new[] { "Me dejó sin una moneda. Mañana la recupero." },
                envido = new[] { "¡Envido, y con ganas!", "Envido, que hoy me sobran." }, real = new[] { "¡Real envido!" }, falta = new[] { "¡La falta! Míreme bien a los ojos." },
                truco = new[] { "¡Truco!", "Truco, y no me haga esperar." }, retruco = new[] { "¡Quiero retruco!" }, vale4 = new[] { "¡Quiero vale cuatro, qué tanto!" },
                quiero = new[] { "¡Quiero!", "Quiero, cómo no voy a querer." }, noQuiero = new[] { "No quiero. Se la regalo.", "No. Esta no." },
            },
            new Timbero
            {
                id = "zenon", gesto = 0.35f, audacia = 0.5f, mentira = 0.3f, paciencia = 0.7f, bolsillo = 30,
                presentacion = new[] { "...", "Corte." },
                espera = new[] { "Corte." },
                gana = new[] { "Hum." }, pierde = new[] { "Hum. Bien." }, seco = new[] { "Mañana." },
                envido = new[] { "Envido." }, real = new[] { "Real." }, falta = new[] { "La falta." },
                truco = new[] { "Truco." }, retruco = new[] { "Retruco." }, vale4 = new[] { "Vale cuatro." },
                quiero = new[] { "Quiero." }, noQuiero = new[] { "No.", "No quiero." },
            },
            new Timbero
            {
                id = "baldomero", gesto = 1.3f, audacia = 0.9f, mentira = 0.4f, paciencia = 0f, bolsillo = 20,
                presentacion = new[] { "¡Por fin alguien con sangre! Estos tres juegan como si rezaran.", "Le aviso que yo no me achico con nadie." },
                espera = new[] { "¡Siéntese, siéntese, que estoy en racha!" },
                gana = new[] { "¡A cobrar! ¡Ramón, una caña!" }, pierde = new[] { "¡Pero qué barbaridad! ¡Con esas cartas!" }, seco = new[] { "Ni para la caña me dejó. Vuelva mañana y verá." },
                envido = new[] { "¡Envido!", "¡Envido, caracho!" }, real = new[] { "¡Real envido, y me quedo corto!" }, falta = new[] { "¡Falta envido! ¡A todo o nada!" },
                truco = new[] { "¡Truco!", "¡Truco, y que se oiga en el fortín!" }, retruco = new[] { "¡Quiero retruco!" }, vale4 = new[] { "¡Quiero vale cuatro!" },
                quiero = new[] { "¡Quiero, y me gusta!", "¡Quiero!" }, noQuiero = new[] { "Bah. No quiero.", "Llévesela, no quiero." },
            },
        };

        /// Lo que se oye en la mesa cuando juegan entre ellos (uno dice, otro contesta).
        public static readonly (string a, string b)[] ENTRE_ELLOS =
        {
            ("Envido.", "Son buenas."), ("¡Truco!", "Quiero."), ("Truco.", "No quiero. Dé cartas."), ("Me debe dos porotos.", "Uno. No sea vivo."),
            ("¿Quién es mano?", "Yo, como siempre."), ("Esa carta ya la vi salir.", "Usted vio otra cosa, compadre."), ("Real envido.", "Veintinueve son mejores."),
            ("Baraje bien esta vez.", "Barajo como me enseñaron."), ("¿Otra caña?", "La que pierda la paga."),
        };

        public string Canto(Jugada q, System.Random r)
        {
            var l = q == Jugada.Envido ? envido : q == Jugada.RealEnvido ? real : q == Jugada.FaltaEnvido ? falta : q == Jugada.Truco ? truco : q == Jugada.Retruco ? retruco
                : q == Jugada.ValeCuatro ? vale4 : q == Jugada.Quiero ? quiero : q == Jugada.NoQuiero ? noQuiero : null;
            return l == null ? null : l[r.Next(l.Length)];
        }
    }
}
