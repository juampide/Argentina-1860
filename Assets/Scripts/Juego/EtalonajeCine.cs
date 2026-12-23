using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Argentina1860
{
    /// <summary>
    /// Etalonaje de color del juego, en un volumen propio que se arma solo al cargar la escena (no toca el de Ambiente, que cambia exposición y filtro según la hora).
    /// Tonemapping filmico (las luces fuertes no se queman, bajan suave), sombras frías y luces cálidas, bloom suave. Sin grano: Juan no lo quiere.
    /// Todo en un solo lugar: para ajustar el "look" se tocan los números de abajo.
    /// </summary>
    public static class EtalonajeCine
    {
        // sombras hacia azul frío, luces hacia ámbar (x,y,z = color; w = ajuste de brillo)
        // (la w oscurece las sombras / aclara las luces: da contraste)
        static readonly Vector4 SOMBRAS = new Vector4(0.96f, 0.98f, 1.04f, -0.03f);
        static readonly Vector4 LUCES = new Vector4(1.03f, 1.01f, 0.97f, 0.02f);
        const float CONTRASTE = 4;   // la curva de cine ya da contraste
        public const float EXPOSICION = 1.25f;   // y pide un poco más de luz
        const float ESTELA = 0.12f;       // desenfoque de movimiento, según la velocidad de cada cosa
        const float BLOOM_INTENSIDAD = 0.12f, BLOOM_UMBRAL = 1.0f, BLOOM_DISPERSION = 0.6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Armar()
        {
            if (Object.FindAnyObjectByType<VolumenEtalonaje>() != null) return;
            var go = new GameObject("Etalonaje (se arma solo)");
            go.AddComponent<VolumenEtalonaje>();
            Object.DontDestroyOnLoad(go);
        }

        public class VolumenEtalonaje : MonoBehaviour
        {
            void Awake()
            {
                var v = gameObject.AddComponent<Volume>();
                v.isGlobal = true; v.priority = 20; v.weight = 1;
                var p = ScriptableObject.CreateInstance<VolumeProfile>();

                var t = p.Add<Tonemapping>(true);
                t.mode.Override(TonemappingMode.ACES);    // suave: las luces bajan sin quemarse y no cambia los colores
                // contraste y un toque de color (la exposición y el filtro por hora los sigue manejando Ambiente)
                var ca = p.Add<ColorAdjustments>();
                ca.contrast.Override(CONTRASTE);
                var mb = p.Add<MotionBlur>(true);
                mb.mode.Override(MotionBlurMode.CameraAndObjects); mb.quality.Override(MotionBlurQuality.Medium); mb.intensity.Override(ESTELA); mb.clamp.Override(0.03f);

                var smh = p.Add<ShadowsMidtonesHighlights>(true);
                smh.shadows.Override(SOMBRAS);
                smh.highlights.Override(LUCES);
                smh.shadowsStart.Override(0f); smh.shadowsEnd.Override(0.45f);
                smh.highlightsStart.Override(0.45f); smh.highlightsEnd.Override(1f);

                var b = p.Add<Bloom>(true);
                b.threshold.Override(BLOOM_UMBRAL);
                b.intensity.Override(BLOOM_INTENSIDAD);
                b.scatter.Override(BLOOM_DISPERSION);
                b.tint.Override(new Color(1f, 0.93f, 0.82f));

                p.Add<FilmGrain>(true).intensity.Override(0);   // tapa el que pueda traer otro perfil

                v.profile = p;
            }
        }
    }
}
