using System.Collections.Generic;

namespace Argentina1860
{
    public enum Quehacer { Estar, Vuelta, Pozo, Fogon, Palenque, Charla, Tarea, Reparo }

    /// <summary>
    /// Cómo es cada uno: qué hace durante el día, cuánto se aleja de su lugar, si es corajudo o asustadizo y qué dice.
    /// Para cambiar a un personaje se toca su renglón (la clave es el id de la ficha).
    /// </summary>
    public class Rutina
    {
        /// Hasta cuántos metros de su lugar se aleja.
        public float radio = 14f;
        /// Si hay pelea: true se planta y encara; false se aleja y se agacha.
        public bool corajudo;
        /// Atiende un local: mientras está abierto no sale de atrás del mostrador (ni asustado). Cierra de noche y recién ahí se va a dormir.
        public bool puesto;
        /// Horario del local (solo para los que tienen puesto).
        public float abre = 6.5f, cierra = 21f;
        public bool Abierto(float hora) => hora >= abre && hora < cierra;
        /// Cuánto le gusta cada cosa (peso del sorteo).
        public (Quehacer q, float peso)[] dia = { (Quehacer.Estar, 3), (Quehacer.Vuelta, 2), (Quehacer.Charla, 2), (Quehacer.Fogon, 1) };
        public string[] saludos = { "Buenas.", "Buen día." };

        public static readonly string[] SALUDO_NOCHE = { "Buenas noches.", "¿A estas horas?" };
        public static readonly string[] ARMA = { "Guarde ese fierro.", "¿Y eso? Baje el arma.", "Tranquilo, che." };
        public static readonly string[] MIEDO = { "¡Ayuda!", "¡Dios nos libre!", "¡No, no!" };
        public static readonly string[] ENCARA = { "¡Eh! ¡Largue eso!", "¿Qué hace, desgraciado?", "¡Váyase de acá!" };
        public static readonly string[] RECELO = { "No se me acerque.", "Con usted no quiero tratos." };
        public static readonly string[] RUIDO = { "¿Quién anda ahí?", "¿Qué fue ese ruido?", "¿Oyó eso?" };
        public static readonly string[] PERMISO = { "¡Epa!", "Pase, pase.", "Cuidado." };

        /// Lo que se dicen entre ellos cuando charlan (uno abre, el otro contesta). Sirve para cualquier par: sin tuteo ni nombres.
        public static readonly (string a, string b)[] CHARLAS =
        {
            ("Parece que va a llover.", "Falta que hace."),
            ("¿Alguna novedad de la frontera?", "Nada. Y eso no me gusta."),
            ("Anoche ladraron los perros.", "Andaría un zorro."),
            ("La yerba está por las nubes.", "Todo está por las nubes."),
            ("¿Se supo algo del Paraguay?", "Que la guerra sigue."),
            ("La carreta viene atrasada.", "Con esos caminos, cuándo no."),
            ("Hay mucha vizcacha este año.", "Tienen el campo minado."),
            ("El Gallego va aprendiendo.", "Despacio, pero va."),
            ("Bajó el arroyo.", "Los animales ya lo sienten."),
            ("Se escapó una vaca del rodeo.", "Ya va a volver sola."),
            ("Dicen que andan levando gente.", "El que no tiene papeleta, que no se muestre."),
            ("Qué frío hizo a la madrugada.", "La helada quemó los yuyos."),
            ("¿Queda leña?", "Para hoy alcanza."),
            ("Vi humo al sur.", "Será una quemazón."),
        };

        static (Quehacer, float)[] D(float estar, float vuelta, float pozo, float fogon, float palenque, float charla, float tarea) => new[]
        {
            (Quehacer.Estar, estar), (Quehacer.Vuelta, vuelta), (Quehacer.Pozo, pozo), (Quehacer.Fogon, fogon),
            (Quehacer.Palenque, palenque), (Quehacer.Charla, charla), (Quehacer.Tarea, tarea),
        };

        static readonly Dictionary<string, Rutina> TODAS = new Dictionary<string, Rutina>
        {
            // estancia La Soledad
            ["fermin"] = new Rutina { radio = 16, corajudo = true, dia = D(3, 3, 0, 0, 1, 3, 0), saludos = new[] { "¿Qué hacés, Gallego?", "A trabajar, muchacho." } },
            ["celestino"] = new Rutina { radio = 18, corajudo = true, dia = D(3, 3, 0, 1, 2, 3, 0), saludos = new[] { "Gallego.", "¿No tenés nada que hacer?" } },
            ["mercedes"] = new Rutina { radio = 26, dia = D(2, 1, 2, 2, 0, 4, 2), saludos = new[] { "¿Comiste algo, hijo?", "Buen día, Gallego." } },
            ["carmen"] = new Rutina { radio = 24, dia = D(1, 4, 1, 1, 2, 5, 0), saludos = new[] { "¡Gallego! ¡Contame de España!", "¡Hola, Gallego!" } },
            ["anacleto"] = new Rutina { radio = 24, corajudo = true, dia = D(2, 1, 0, 2, 4, 4, 0), saludos = new[] { "Dios lo guarde, amigo.", "Despacio, que hay tiempo." } },
            // ranchos, arroyo y puesto
            ["nicasio"] = new Rutina { radio = 9, dia = D(2, 2, 0, 3, 2, 3, 2), saludos = new[] { "¡Gallego! ¿Un mate?", "¡Buenas, compañero!" } },
            ["casiana"] = new Rutina { radio = 14, dia = D(2, 2, 0, 2, 0, 0, 5), saludos = new[] { "Pasá, no hagas ruido.", "Andá con Dios." } },
            ["wenceslao"] = new Rutina { radio = 14, corajudo = true, dia = D(3, 2, 0, 2, 0, 0, 4), saludos = new[] { "Muchacho.", "Lo vi venir de lejos." } },
            // fortín
            ["obregon"] = new Rutina { radio = 12, corajudo = true, dia = D(3, 4, 0, 2, 0, 0, 0), saludos = new[] { "Buen día, paisano.", "Sin novedad, por ahora." } },
            // posta
            ["cipriano"] = new Rutina { radio = 24, corajudo = true, dia = D(2, 2, 1, 1, 4, 4, 0), saludos = new[] { "¿Vas a querer caballo?", "Buenas, Gallego." } },
            ["juana"] = new Rutina { radio = 20, dia = D(1, 1, 2, 5, 0, 4, 2), saludos = new[] { "¡Llegaste justo!", "Buenas, buenas." } },
            ["lorenzo"] = new Rutina { radio = 18, dia = D(3, 2, 1, 1, 2, 3, 0), saludos = new[] { "Mari mari, peñi.", "Buen día." } },
            ["remigio"] = new Rutina { radio = 18, dia = D(3, 3, 0, 0, 1, 4, 0), saludos = new[] { "Buen día tenga usted.", "¿Trae la papeleta?" } },
            ["isidro"] = new Rutina { radio = 4.5f, puesto = true, abre = 6.5f, cierra = 21f, dia = D(4, 3, 0, 0, 0, 0, 3), saludos = new[] { "Buenas, buenas. Mire, mire.", "Pase, pase." } },
        };
        static readonly Rutina COMUN = new Rutina { radio = 10 };

        public static Rutina De(string id) => id != null && TODAS.TryGetValue(id, out var r) ? r : COMUN;
    }
}
