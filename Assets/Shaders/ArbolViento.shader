// Árboles con hojas recortadas (pack Quaternius) que se mecen con el mismo viento del juego (_Viento, lo pone Ambiente.cs).
// El pie queda firme, la copa va y viene con las ráfagas y las hojas tiemblan. Las sombras también se mueven.
// Sirve para corteza (tronco, con relieve) y para hojas (recorte por transparencia, de dos caras).
Shader "Argentina/ArbolViento"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        _BaseMap ("Textura", 2D) = "white" {}
        [Normal] _BumpMap ("Relieve", 2D) = "bump" {}
        _Relieve ("Fuerza del relieve", Range(0,2)) = 1
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Recortar por transparencia (hojas)", Float) = 0
        _Cutoff ("Umbral del recorte", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Caras", Float) = 2
        _Mece ("Se mece con el viento (árboles)", Range(0, 2)) = 1
        _Hierba ("Balanceo de pastos y matas", Range(0, 3)) = 0
        _Tiembla ("Temblor de hojas", Range(0, 1)) = 0
        _Brillo ("Brillo", Range(0,1)) = 0.08
        _Translucidez ("Luz que atraviesa las hojas", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "AlwaysRenderMotionVectors" = "true" "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Relieve, _Cutoff, _Mece, _Hierba, _Tiembla, _Brillo, _Translucidez;
        CBUFFER_END
        float4 _Pisa[6];  // quién pisa el pasto cerca: xyz posición, w radio (0 = nadie)
        float4 _Viento;   // xy: hacia dónde sopla (x, z), z: fuerza de 0 a 1 (Ambiente.cs)
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        // posición en el mundo con el balanceo del viento (misma idea que Mundo.shader)
        float3 Mecer(float3 pos, float t)
        {
            float3 wp = TransformObjectToWorld(pos);
            if (_Mece <= 0.0 && _Hierba <= 0.0) return wp;
            float3 piv = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float h = max(0.0, wp.y - piv.y);
            float f = saturate(_Viento.z);
            float2 dv = dot(_Viento.xy, _Viento.xy) > 0.01 ? normalize(_Viento.xy) : float2(0.6, 0.8);
            float fase = dot(piv.xz, dv) * 0.06 - t * (0.8 + 1.8 * f);
            float rafaga = 0.5 + 0.5 * sin(fase) * sin(fase * 0.43 + piv.x * 0.03);
            float vaiven = sin(t * (0.9 + f) + piv.x * 0.37 + piv.z * 0.29);
            float k = _Mece * h * h * 0.0045 + _Hierba * h * 0.10;
            float empuje = (0.2 + 1.4 * f * rafaga) + vaiven * (0.25 + 0.5 * f);
            wp.xz += dv * k * empuje + float2(-dv.y, dv.x) * k * vaiven * 0.3;
            // pasto y matas: se doblan y se aplastan donde alguien pisa (_Pisa: xyz posición, w radio; lo pone PolvoPasos)
            if (_Hierba > 0.0)
            {
                [unroll] for (int q = 0; q < 6; q++)
                {
                    float4 ps = _Pisa[q];
                    if (ps.w <= 0.0) continue;
                    float2 dd = piv.xz - ps.xz;
                    float di = length(dd);
                    float emp = 1.0 - smoothstep(0.1, ps.w, di);
                    if (emp <= 0.0) continue;
                    wp.xz += (di > 0.001 ? dd / di : float2(0.0, 0.0)) * emp * h * 0.9;
                    wp.y -= emp * h * 0.45;
                }
            }
            // hojas: temblor rápido que crece con la altura y con el viento
            wp += sin(t * 5.0 + pos.x * 4.1 + pos.z * 3.3 + piv.x) * 0.05 * _Tiembla * saturate(h / 3.0) * (0.3 + f);
            return wp;
        }
        float3 Mecer(float3 pos) { return Mecer(pos, _TimeParameters.x); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct Atributos { float4 posOS : POSITION; float3 nOS : NORMAL; float4 tOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 posCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 nWS : TEXCOORD1;
                float4 tWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(Atributos i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                float3 wp = Mecer(i.posOS.xyz);
                o.posWS = wp;
                o.posCS = TransformWorldToHClip(wp);
                VertexNormalInputs vn = GetVertexNormalInputs(i.nOS, i.tOS);
                o.nWS = vn.normalWS;
                o.tWS = float4(vn.tangentWS, i.tOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.posCS.z);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE cara : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 c0 = tex * _BaseColor;
                #ifdef _ALPHATEST_ON
                    clip(c0.a - _Cutoff);
                #endif
                float lado = IS_FRONT_VFACE(cara, 1.0, -1.0);

                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _Relieve);
                float3 bit = i.tWS.w * cross(i.nWS, i.tWS.xyz);
                float3 nWS = normalize(mul(nTS, float3x3(i.tWS.xyz, bit, i.nWS)));

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(c0.rgb);
                s.smoothness = _Brillo;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = float3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.posWS;
                d.positionCS = i.posCS;
                d.normalWS = nWS * lado;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.posWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.posWS);
                d.fogCoord = i.fog;
                d.vertexLighting = half3(0, 0, 0);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.posCS);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 c = UniversalFragmentPBR(d, s);
                // las hojas dejan pasar algo de luz del sol cuando se las mira a contraluz
                Light sol = GetMainLight(d.shadowCoord);
                float atras = saturate(dot(-d.normalWS, sol.direction)) * saturate(dot(d.viewDirectionWS, -sol.direction) * 0.5 + 0.5);
                c.rgb += s.albedo * sol.color * sol.shadowAttenuation * atras * _Translucidez * 0.6;
                c.rgb = MixFog(c.rgb, d.fogCoord);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertS
            #pragma fragment FragS
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            struct AtrS { float4 posOS : POSITION; float3 nOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct VarS { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; };

            VarS VertS(AtrS i)
            {
                VarS o;
                UNITY_SETUP_INSTANCE_ID(i);
                float3 wp = Mecer(i.posOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.nOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 luz = normalize(_LightPosition - wp);
                #else
                    float3 luz = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, nWS, luz));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE * cs.w);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE * cs.w);
                #endif
                o.posCS = cs;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 FragS(VarS i) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }

        // velocidad: cuánto se movió con el viento desde el cuadro anterior (la usan el suavizado temporal y el desenfoque de movimiento)
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertM
            #pragma fragment FragM
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct AtrM { float4 posOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct VarM { float4 posCS : SV_POSITION; float4 ahora : TEXCOORD0; float4 antes : TEXCOORD1; float2 uv : TEXCOORD2; };
            VarM VertM(AtrM i)
            {
                VarM o; UNITY_SETUP_INSTANCE_ID(i);
                float3 a = Mecer(i.posOS.xyz, _TimeParameters.x);
                o.posCS = TransformWorldToHClip(a);
                o.ahora = mul(_NonJitteredViewProjMatrix, float4(a, 1));
                o.antes = mul(_PrevViewProjMatrix, float4(Mecer(i.posOS.xyz, _LastTimeParameters.x), 1));
                o.uv = i.uv;
                return o;
            }
            float4 FragM(VarM i) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(i.uv, _BaseMap)).a * _BaseColor.a - _Cutoff);
                #endif
                return float4(CalcNdcMotionVectorFromCsPositions(i.ahora, i.antes), 0, 0);
            }
            ENDHLSL
        }

        // profundidad y normales propias: se mueven con el viento igual que lo que se ve, para que la oclusión y las sombras de contacto no bailen
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertD
            #pragma fragment FragD
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct AtrD { float4 posOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct VarD { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; };
            VarD VertD(AtrD i) { VarD o; UNITY_SETUP_INSTANCE_ID(i); o.posCS = TransformWorldToHClip(Mecer(i.posOS.xyz)); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half FragD(VarD i) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return i.posCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertN
            #pragma fragment FragN
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct AtrN { float4 posOS : POSITION; float3 nOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct VarN { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            VarN VertN(AtrN i) { VarN o; UNITY_SETUP_INSTANCE_ID(i); o.posCS = TransformWorldToHClip(Mecer(i.posOS.xyz)); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.n = TransformObjectToWorldNormal(i.nOS); return o; }
            half4 FragN(VarN i, FRONT_FACE_TYPE cara : FRONT_FACE_SEMANTIC) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                float3 n = normalize(i.n) * IS_FRONT_VFACE(cara, 1.0, -1.0);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
