// Lengua de fuego: planos cruzados con ruido que sube y se deshilacha. Suma luz (aditivo), así no hay que ordenarla.
// uv.y = 0 en la base y 1 en la punta. El color y la fuerza llegan en _EmissionColor (Fogon los cambia cuadro a cuadro).
Shader "Argentina/Llama"
{
    Properties { [HDR] _EmissionColor("Color", Color) = (1.6, 0.55, 0.08, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Llama"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _EmissionColor;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float s : TEXCOORD3; };

            float H(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), f.x), f.y); }
            float F(float2 p) { return 0.55 * N(p) + 0.3 * N(p * 2.1 + 4.7) + 0.15 * N(p * 4.3 + 9.1); }

            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.n = TransformObjectToWorldNormal(i.n);
                float3 c = TransformObjectToWorld(float3(0, 0, 0)); o.s = frac(dot(c, float3(3.17, 7.3, 5.71))) * 40 + abs(i.n.x) * 13;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y; float2 u = i.uv; float x = (u.x - 0.5) * 2;
                x += (F(float2(u.y * 2.2 - t * 1.9, i.s)) - 0.5) * 1.1 * u.y;                          // la punta serpentea
                float r = F(float2(x * 1.8 + i.s, u.y * 2.4 - t * 2.3));
                float ancho = lerp(0.62, 0.08, pow(saturate(u.y), 0.85)) * smoothstep(-0.05, 0.16, u.y);
                float cuerpo = 1 - abs(x) / max(ancho, 1e-3);
                float f = saturate(cuerpo * 1.5 + (r - 0.52) * 2.4 * (0.35 + u.y)) * (1 - smoothstep(0.72, 1.0, u.y));
                // de canto el plano se ve como una raya: se apaga
                float3 v = GetWorldSpaceNormalizeViewDir(i.ws); f *= smoothstep(0.08, 0.45, abs(dot(normalize(i.n), v)));
                f = f * f * (3 - 2 * f);
                half3 c = _EmissionColor.rgb * (0.55 + 1.5 * f) + half3(0.9, 0.62, 0.2) * smoothstep(0.7, 1.0, f) * (1 - u.y) * 0.8;   // corazón claro abajo
                c += half3(0, 0.02, 0.1) * (1 - smoothstep(0.0, 0.14, u.y));                                // base azulada
                return half4(c * f * 1.15, f * 0.35);
            }
            ENDHLSL
        }
    }
}
