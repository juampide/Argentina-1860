using System;
using UnityEngine;

namespace Argentina1860
{
    public enum SombreroModelo { ElDelModelo, Ninguno, Chambergo, ChambergoGastado, Kepi }
    public enum BarbaModelo { LaDelModelo, Afeitado, Bigote, BigoteFino, BarbaCorta, BarbaLarga }

    /// <summary>
    /// Lo que hace distinto a un personaje armado sobre un arquetipo (Gaucho, Capataz, Soldado, Amber...): cara, cuerpo, piel, pelo,
    /// barba, sombrero y colores de la ropa. Todo se edita en la ficha; el modelo se rearma solo.
    /// Los controles de cara y cuerpo van de -1 a 1 y en 0 dejan el arquetipo como está.
    /// </summary>
    [Serializable]
    public class RasgosModelo
    {
        [Tooltip("Tildado: el personaje usa estos rasgos. Sin tildar: el arquetipo tal cual, como cualquier modelo de Blender.")]
        public bool usar;

        [Header("Cuerpo")]
        [Range(0.88f, 1.1f)] public float altura = 1f;
        [Tooltip("Flaco a robusto")] [Range(-1, 1)] public float contextura;
        [Range(0, 1)] public float panza;

        [Header("Cara")]
        [Tooltip("Cara angosta a ancha")] [Range(-1, 1)] public float ancho;
        [Range(-1, 1)] public float mandibula;
        [Range(-1, 1)] public float menton;
        [Tooltip("Mejillas hundidas a llenas")] [Range(-1, 1)] public float mejillas;
        [Range(-1, 1)] public float pomulos;
        [Tooltip("Nariz corta a larga")] [Range(-1, 1)] public float nariz;
        [Range(-1, 1)] public float narizAncha;
        [Tooltip("Arco de las cejas marcado")] [Range(-1, 1)] public float cejas;
        [Tooltip("Ojos juntos a separados")] [Range(-1, 1)] public float ojos;
        [Tooltip("Boca chica a ancha")] [Range(-1, 1)] public float boca;
        [Range(-1, 1)] public float labios;

        [Header("Piel, pelo y barba")]
        public bool cambiarPiel;
        public Color piel = Conv.Hex("#c99a74");
        public bool cambiarPelo;
        public Color pelo = Conv.Hex("#3a2a1c");
        [Tooltip("Solo hombres")] public BarbaModelo barba;

        [Header("Prendas")]
        [Tooltip("Solo hombres")] public SombreroModelo sombrero;
        public bool sinPanuelo;

        [Header("Colores de la ropa (tildar para cambiar)")]
        public bool cambiarArriba;
        [Tooltip("Camisa, casaca, corpiño")] public Color arriba = Conv.Hex("#8a7a5a");
        public bool cambiarAbajo;
        [Tooltip("Bombacha, pantalón, pollera")] public Color abajo = Conv.Hex("#4a3a2a");
        public bool cambiarPanuelo;
        public Color panuelo = Conv.Hex("#7a2a22");
        public bool cambiarFaja;
        public Color faja = Conv.Hex("#5a2a22");
        public bool cambiarSombrero;
        public Color colorSombrero = Conv.Hex("#3a2a20");

        public bool CambiaCara => ancho != 0 || mandibula != 0 || menton != 0 || mejillas != 0 || pomulos != 0 || nariz != 0 || narizAncha != 0 || cejas != 0 || ojos != 0 || boca != 0 || labios != 0;
        public bool CambiaCuerpo => contextura != 0 || panza != 0;
        /// Identifica la forma (cara y cuerpo), para compartir mallas entre personajes iguales.
        public string ClaveForma => $"{contextura:F2}|{panza:F2}|{ancho:F2}|{mandibula:F2}|{menton:F2}|{mejillas:F2}|{pomulos:F2}|{nariz:F2}|{narizAncha:F2}|{cejas:F2}|{ojos:F2}|{boca:F2}|{labios:F2}";

        /// Cara al azar, sin exagerar: sirve de punto de partida para un personaje nuevo y para la gente sin nombre.
        public void SortearCara(System.Random r, float fuerza = 0.8f)
        {
            float N() => ((float)r.NextDouble() + (float)r.NextDouble() - 1f) * fuerza;
            ancho = N(); mandibula = N(); menton = N(); mejillas = N(); pomulos = N(); nariz = N(); narizAncha = N(); cejas = N(); ojos = N(); boca = N(); labios = N();
        }
    }
}
