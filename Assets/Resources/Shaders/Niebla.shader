// Niebla de guerra: oscurece el mapa según lo que el jugador exploró (_Niebla.a: 0 = explorado, 1 = nunca visto)
// y lo que ve ahora (un círculo suave alrededor del jugador, _Jugador).
// Se dibuja como un rectángulo de pantalla completa; para cada píxel traza el rayo de la cámara hasta el suelo y mira ahí la grilla.
Shader "Argentina/Niebla"
{
    Properties { _Niebla ("Niebla", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+500" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Niebla"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Niebla); SAMPLER(sampler_Niebla);
            float4 _Limites;   // xmin, zmin, 1/ancho, 1/alto (metros)
            float4 _Sombra;    // color de lo explorado (rgb) y cuánto oscurece (a)
            float4 _Jugador;   // x, z, radio donde se ve del todo, radio donde se deja de ver
            float _Opaco;      // cuánto oscurece lo nunca visto
            float _Suelo;      // altura del suelo cerca del jugador

            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 ndc : TEXCOORD0; };

            V Vert(A a)
            {
                V o;
                float2 n = a.pos.xy * 2 - 1;
                o.cs = float4(n, 0.5, 1);
                o.ndc = n;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float4 p0 = mul(UNITY_MATRIX_I_VP, float4(i.ndc, UNITY_NEAR_CLIP_VALUE, 1));
                float4 p1 = mul(UNITY_MATRIX_I_VP, float4(i.ndc, UNITY_RAW_FAR_CLIP_VALUE, 1));
                p0.xyz /= p0.w; p1.xyz /= p1.w;
                float3 d = normalize(p1.xyz - p0.xyz);
                if (d.y > -0.01) return float4(0, 0, 0, 0);   // cielo
                float alturaVista = smoothstep(0.01, 0.30, -d.y);   // hacia el horizonte la niebla se funde con el cielo, sin franja
                float t = (_Suelo - p0.y) / d.y;
                float3 g = p0.xyz + d * t;
                float2 uv = (g.xz - _Limites.xy) * _Limites.zw;
                float explorado = 1 - SAMPLE_TEXTURE2D(_Niebla, sampler_Niebla, uv).a;
                if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) explorado = 0;
                // lo que se ve ahora: círculo suave, calculado por píxel (se mueve sin saltos)
                float dist = distance(g.xz, _Jugador.xy);
                float x = saturate((dist - _Jugador.z) / (_Jugador.w - _Jugador.z));
                float v = 1 - x * x * x * (x * (x * 6 - 15) + 10);   // caída suave (smootherstep): sin borde marcado
                v = lerp(v, v * v, 0.35);                              // un poco más de cola hacia el centro
                float a = lerp(_Opaco, _Sombra.a, explorado);
                a = lerp(a, 0, v);
                float3 col = lerp(float3(0, 0, 0), _Sombra.rgb, explorado);
                return float4(col, a * alturaVista);
            }
            ENDHLSL
        }
    }
}
