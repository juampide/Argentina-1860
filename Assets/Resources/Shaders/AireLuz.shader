// Dos pasadas de pantalla completa que arma RenderMundo.cs:
//  0 · Sombras de contacto: desde cada punto se camina medio metro hacia el sol por la profundidad; si algo tapa, oscurece. Apoya las cosas en el suelo.
//  1 · Luz en el aire: neblina baja que recibe la luz del sol y las sombras (haces entre los árboles y al lado de las casas).
Shader "Hidden/Argentina/AireLuz"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 _Aire;        // x: densidad, y: alto de la capa (m), z: hasta dónde (m), w: altura del suelo
        float4 _AireColor;   // color de lo que brilla
        float _Contacto, _Cuadro;

        float Ojo(float raw) { return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(raw) : LinearEyeDepth(raw, _ZBufferParams); }
        bool EsCielo(float raw) { return abs(raw - UNITY_RAW_FAR_CLIP_VALUE) < 1e-6; }
        float Tramado(float2 px) { px += 5.588238 * _Cuadro; return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }   // cambia en cada cuadro: el suavizado temporal lo promedia
        ENDHLSL

        Pass
        {
            Name "Contacto"
            Blend DstColor Zero
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float raw = SampleSceneDepth(i.texcoord);
                if (EsCielo(raw)) return 1;
                float ojo = Ojo(raw);
                if (ojo > 260.0 && unity_OrthoParams.w < 0.5) return 1;
                float3 p = ComputeWorldSpacePosition(i.texcoord, raw, UNITY_MATRIX_I_VP);
                float3 l = _MainLightPosition.xyz;
                float pixel = unity_OrthoParams.w > 0.5 ? 2.0 * unity_OrthoParams.y / _ScreenParams.y : ojo * 2.0 / (UNITY_MATRIX_P._m11 * _ScreenParams.y) * sign(UNITY_MATRIX_P._m11);
                pixel = abs(pixel);
                float largo = clamp(pixel * 40.0, 0.3, 0.9);
                const int N = 12;
                float t0 = Tramado(i.positionCS.xy);
                float tapa = 0;
                for (int k = 0; k < N; k++)
                {
                    float a = (k + t0 + 0.3) / N;
                    float3 q = p + l * (largo * a * a + pixel * 1.5);
                    float4 c = mul(UNITY_MATRIX_VP, float4(q, 1));
                    float2 uv = c.xy / c.w * 0.5 + 0.5;
                    #if UNITY_UV_STARTS_AT_TOP
                        uv.y = 1.0 - uv.y;
                    #endif
                    if (any(uv < 0) || any(uv > 1)) break;
                    float d = -mul(UNITY_MATRIX_V, float4(q, 1)).z - Ojo(SampleSceneDepth(uv));
                    if (d > 0.025 + pixel * 0.9 && d < 0.35) { tapa = 1 - a * a * 0.8; break; }
                }
                if (tapa <= 0) return 1;
                half ya = MainLightRealtimeShadow(TransformWorldToShadowCoord(p + l * 0.03));   // si ya está a la sombra, no se oscurece dos veces
                half k2 = 1 - tapa * ya * _Contacto;
                return half4(lerp(half3(0.86, 0.94, 1.08) * k2, half3(1, 1, 1), k2), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Aire"
            Blend One SrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float raw = SampleSceneDepth(i.texcoord);
                float3 fin = ComputeWorldSpacePosition(i.texcoord, raw, UNITY_MATRIX_I_VP);
                float3 ini = unity_OrthoParams.w > 0.5 ? ComputeWorldSpacePosition(i.texcoord, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP) : _WorldSpaceCameraPos;
                float3 d = fin - ini; float L = length(d); d /= max(L, 1e-4);
                // solo interesa el tramo que pasa por la capa baja de aire
                float techo = _Aire.w + _Aire.y * 3.0;
                float a = 0, b = L;
                if (d.y < -1e-4) a = max(a, (techo - ini.y) / d.y);
                else if (d.y > 1e-4) b = min(b, (techo - ini.y) / d.y);
                else if (ini.y > techo) return half4(0, 0, 0, 1);
                b = min(b, a + _Aire.z);
                if (b <= a) return half4(0, 0, 0, 1);
                const int N = 14;
                float paso = (b - a) / N, t0 = Tramado(i.positionCS.xy);
                float cosA = dot(d, _MainLightPosition.xyz);
                float fase = 0.35 + 0.65 * pow(saturate(cosA * 0.5 + 0.5), 5) * 2.4;
                float trans = 1; float luz = 0;
                for (int k = 0; k < N; k++)
                {
                    float3 q = ini + d * (a + paso * (k + t0));
                    float dens = _Aire.x * exp(-max(q.y - _Aire.w, 0) / _Aire.y);
                    float s = MainLightRealtimeShadow(TransformWorldToShadowCoord(q));
                    float e = dens * paso;
                    luz += trans * e * (0.22 + 0.78 * s);
                    trans *= exp(-e);
                }
                return half4(_AireColor.rgb * luz * fase, trans);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
