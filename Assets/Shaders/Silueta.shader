// Silueta del personaje cuando algo lo tapa (paredes, ranchos): la dibuja el renderer feature "Silueta" con ZTest Greater.
// La malla se adelanta hacia la cámara unos centímetros antes de comparar profundidad: así lo que apenas lo tapa
// (los pies metidos en el pasto, el borde de un poncho contra una pared) no cuenta como "tapado" y no se pinta.
Shader "Argentina/Silueta"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1, 0.89, 0.68, 0.55)
        _Margen ("Margen (m): lo que tapa menos que esto no cuenta", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Silueta"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Margen;
            CBUFFER_END

            struct Atributos { float4 posOS : POSITION; };
            struct Varyings { float4 posCS : SV_POSITION; };

            Varyings Vert(Atributos i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.posOS.xyz);
                posWS += GetWorldSpaceNormalizeViewDir(posWS) * _Margen;   // sirve igual con la cámara ortográfica
                o.posCS = TransformWorldToHClip(posWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return _BaseColor; }
            ENDHLSL
        }
    }
    Fallback Off
}
