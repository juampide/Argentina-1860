using System;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>Una pieza de un árbol: malla, materiales (uno por submalla) y su posición respecto del pie del árbol.</summary>
    [Serializable]
    public class BosqueParte
    {
        public Mesh malla;
        public Material[] materiales;
        public Matrix4x4 matriz = Matrix4x4.identity;
    }

    /// <summary>Una variante de árbol de una especie (modelo y tono de hojas).</summary>
    [Serializable]
    public class BosqueVariante
    {
        public string especie;
        public BosqueParte[] partes;
        public float radio;          // cápsula del tronco, para los árboles de más (los del terreno ya la traen)
        public float altoTronco;
    }

    /// <summary>Un tipo de planta chica que se reparte por el suelo (pasto, paja, trébol, flor, arbusto).</summary>
    [Serializable]
    public class PastoTipo
    {
        public string nombre;
        public BosqueParte[] partes;
        [Tooltip("Matas por metro cuadrado donde el suelo es del todo apto.")]
        public float densidad = 1f;
        [Tooltip("Qué tan apta es la capa 'Pasto verde' (0 a 1).")]
        public float verde = 1f;
        [Tooltip("Qué tan apta es la capa 'Pasto seco' (0 a 1).")]
        public float seco = 1f;
        public float escMin = 0.8f, escMax = 1.3f;
    }

    /// <summary>
    /// Modelos y materiales del bosque y del pastizal (los arma el menú "Argentina 1860 → Bosque: preparar los modelos"). Va en Resources para que
    /// BosqueViento y Pastizal lo encuentren al jugar. No contiene nada puesto: las posiciones salen de los árboles del terreno y de la pintura del suelo.
    /// </summary>
    public class BosqueDatos : ScriptableObject
    {
        public BosqueVariante[] variantes;
        public PastoTipo[] pastos;
        [Tooltip("Hasta qué distancia de la cámara se dibujan los árboles (m).")]
        public float distancia = 380f;
        [Tooltip("Árboles de más, como fracción de los que ya hay.")]
        public float extra = 0.04f;
        public int maxExtra = 1200;
        [Tooltip("Multiplicador de la cantidad de pasto (1 = normal; bajalo si va lento).")]
        public float densidadPasto = 1f;
    }
}
