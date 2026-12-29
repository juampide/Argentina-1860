using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Una charla con opciones en marcha: el personaje habla, el Gallego elige entre tres tonos o se despide, y la charla
    /// sigue. Solo lógica: quién dibuja y quién lee las teclas es JuegoPago.
    /// </summary>
    public class Charla
    {
        public enum Fase { Elige, HablaElGallego, SeDespide, Terminada }

        public readonly CharlaPersonaje Datos;
        public readonly Relacion Relacion;
        public Fase Estado { get; private set; } = Fase.Elige;
        /// La última frase del personaje, y la que está diciendo el Gallego.
        public string Dice { get; private set; }
        public string DiceGallego { get; private set; }
        public CharlaPersonaje.Momento Momento { get; private set; }

        /// Avisa cada frase nueva del personaje (para mover la boca).
        public Action<string> AlHablar;

        readonly Func<string, int> precio;
        float reloj;
        Task<string> respuesta;
        CharlaPersonaje.Opcion elegida;

        /// Lo que dura en pantalla la frase del Gallego, y lo que tarda en cerrarse sola la despedida.
        const float LEER_GALLEGO = 1.6f, CERRAR = 3.5f;

        public Charla(CharlaPersonaje datos, Relacion relacion, Func<string, int> precio)
        {
            Datos = datos; Relacion = relacion; this.precio = precio;
            Momento = datos.Buscar(null);
            relacion.Calmar();
            var saludos = relacion.Charlas > 0 && datos.saludosVuelta != null && datos.saludosVuelta.Length > 0 ? datos.saludosVuelta : datos.saludos;
            Dice = relacion.Molesto && !string.IsNullOrEmpty(datos.saludoMolesto) ? datos.saludoMolesto : saludos[relacion.Charlas % saludos.Length];
            relacion.Charlas++;
        }

        /// Elige un tono (0 a 2) o se despide (3).
        public void Elegir(int i)
        {
            if (Estado != Fase.Elige || i < 0) return;
            if (i >= Momento.opciones.Length) { Despedirse(); return; }
            elegida = Momento.opciones[i];
            DiceGallego = elegida.texto;
            Relacion.Aplicar(elegida);
            string idea = ConPrecios(elegida.@base);
            respuesta = elegida.secreto ? Task.FromResult(idea) : Voz.Decir(Datos, elegida.texto, idea, Relacion.Animo);
            Estado = Fase.HablaElGallego;
            reloj = 0;
        }

        void Despedirse()
        {
            Dice = Relacion.Molesto ? Datos.despedidaMolesta : Datos.despedida;
            Estado = Fase.SeDespide;
            reloj = 0;
            AlHablar?.Invoke(Dice);
        }

        public void Actualizar(float dt)
        {
            reloj += dt;
            if (Estado == Fase.HablaElGallego && reloj >= LEER_GALLEGO && respuesta.IsCompleted)
            {
                Dice = respuesta.Status == TaskStatus.RanToCompletion ? respuesta.Result : ConPrecios(elegida.@base);
                if (Relacion.Harto) { Dice += " " + Datos.despedidaMolesta; Estado = Fase.SeDespide; }   // le agotó la paciencia
                else { Momento = Datos.Buscar(elegida.sigue); Estado = Fase.Elige; }
                reloj = 0;
                AlHablar?.Invoke(Dice);
            }
            else if (Estado == Fase.SeDespide && reloj >= CERRAR + Dice.Length * 0.03f) Estado = Fase.Terminada;
        }

        /// E durante la despedida: no hace falta esperar.
        public void Cerrar() { if (Estado == Fase.SeDespide) Estado = Fase.Terminada; }

        string ConPrecios(string t) => Regex.Replace(t, @"\{(\w+)\}", m => Voz.EnPalabras(precio != null ? precio(m.Groups[1].Value) : 0));
    }
}
