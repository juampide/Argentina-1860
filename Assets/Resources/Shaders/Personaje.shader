// Material de los personajes armados por código: iluminación normal de URP (sombras, luces, niebla) más detalle de superficie
// calculado desde la posición en el modelo (no hace falta UV): variación de tono por manchas, trama de hilos, arrugas finas y mugre.
// Las sombras y la profundidad usan los pases del Lit de URP.
Shader "Argentina/Personaje"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        _Detalle ("Detalle", Range(0,1)) = 1
        _Suciedad ("Suciedad", Range(0,1)) = 0.25
        _Trama ("Trama de tela", Range(0,1)) = 0.35
        _Brillo ("Brillo", Range(0,1)) = 0.04
        [NoScaleOffset] _BaseMap ("Textura (horneada en Blender)", 2D) = "white" {}
        _UsarMapa ("Usar textura", Range(0,1)) = 0
        _Cutoff ("Recorte por transparencia de la textura (pelo, cejas)", Range(0,1)) = 0
        [NoScaleOffset] _TelaColor ("Tela: foto (se usa su claro/oscuro, el color lo pone la prenda)", 2D) = "gray" {}
        [NoScaleOffset][Normal] _TelaNormal ("Tela: relieve", 2D) = "bump" {}
        _TelaEscala ("Tela: repeticiones por metro", Float) = 4
        _TelaFuerza ("Tela: fuerza (0 = sin tela)", Range(0,1)) = 0
        _TelaRelieve ("Tela: fuerza del relieve", Range(0,3)) = 1
        _TelaContraste ("Tela: contraste del tejido", Range(0,4)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Detalle, _Suciedad, _Trama, _Brillo, _UsarMapa, _Cutoff;
                float _TelaEscala; half _TelaFuerza, _TelaRelieve, _TelaContraste;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TelaColor);
            SAMPLER(sampler_TelaColor);
            TEXTURE2D(_TelaNormal);
            SAMPLER(sampler_TelaNormal);

            // Proyección desde los tres ejes del modelo (los modelos no traen UV pensadas para tela): pesos según la normal.
            float3 PesosTri(float3 n) { float3 w = pow(abs(n), 4.0); return w / (w.x + w.y + w.z); }

            // Claro/oscuro de la foto de tela, relativo a su tono medio (1 = sin cambio), para teñirla con el color de la prenda.
            half LuzTela(float3 p, float3 w)
            {
                float s = _TelaEscala;
                half3 cx = SAMPLE_TEXTURE2D(_TelaColor, sampler_TelaColor, p.zy * s).rgb;
                half3 cy = SAMPLE_TEXTURE2D(_TelaColor, sampler_TelaColor, p.xz * s).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_TelaColor, sampler_TelaColor, p.xy * s).rgb;
                half3 c = cx * w.x + cy * w.y + cz * w.z;
                half3 medio = SAMPLE_TEXTURE2D_LOD(_TelaColor, sampler_TelaColor, float2(0.5, 0.5), 12).rgb;   // la mip más chica = el promedio de la foto
                half3 k = half3(0.299, 0.587, 0.114);
                half r = dot(c, k) / max(dot(medio, k), 0.04);
                return clamp(1.0 + (r - 1.0) * _TelaContraste, 0.25, 2.0);
            }

            // Normal de la tela en el espacio del modelo (mezcla "whiteout" de las tres proyecciones).
            float3 NormalTela(float3 p, float3 n, float3 w, half fuerza)
            {
                float s = _TelaEscala;
                half3 tx = UnpackNormal(SAMPLE_TEXTURE2D(_TelaNormal, sampler_TelaNormal, p.zy * s));
                half3 ty = UnpackNormal(SAMPLE_TEXTURE2D(_TelaNormal, sampler_TelaNormal, p.xz * s));
                half3 tz = UnpackNormal(SAMPLE_TEXTURE2D(_TelaNormal, sampler_TelaNormal, p.xy * s));
                tx.xy *= fuerza; ty.xy *= fuerza; tz.xy *= fuerza;
                tx = half3(tx.xy + n.zy, abs(tx.z) * n.x);
                ty = half3(ty.xy + n.xz, abs(ty.z) * n.y);
                tz = half3(tz.xy + n.xy, abs(tz.z) * n.z);
                return normalize(tx.zyx * w.x + ty.xzy * w.y + tz.xyz * w.z);
            }

            struct Atributos { float4 posOS : POSITION; float3 nOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 posCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 nWS : TEXCOORD1;
                float3 posOS : TEXCOORD2;
                float3 nOS : TEXCOORD3;
                half fog : TEXCOORD4;
                float2 uv : TEXCOORD5;
            };

            Varyings Vert(Atributos i)
            {
                Varyings o;
                VertexPositionInputs vp = GetVertexPositionInputs(i.posOS.xyz);
                o.posCS = vp.positionCS;
                o.posWS = vp.positionWS;
                o.nWS = TransformObjectToWorldNormal(i.nOS);
                o.posOS = i.posOS.xyz;
                o.nOS = i.nOS;
                o.fog = ComputeFogFactor(vp.positionCS.z);
                o.uv = i.uv;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Ruido(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Fbm(float3 p) { return Ruido(p) * 0.55 + Ruido(p * 2.1) * 0.3 + Ruido(p * 4.3) * 0.15; }

            half4 Frag(Varyings i, FRONT_FACE_TYPE cara : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float lado = IS_FRONT_VFACE(cara, 1.0, -1.0);
                float3 p = i.posOS;
                float3 an = abs(i.nOS);
                float2 uv = (an.x > an.y && an.x > an.z) ? p.yz : (an.y > an.z ? p.xz : p.xy);

                float manchas = Fbm(p * 6.0);         // variación suave de tono, de unos 15 cm (más chica y fuerte parecía piedra)
                float fino = Fbm(p * 45.0);           // arrugas y grano
                float3 col = _BaseColor.rgb;
                float det = _Detalle * lerp(1.0, 0.3, _UsarMapa);        // con textura horneada el detalle fino ya viene en la imagen
                if (_UsarMapa > 0.5)
                {
                    half4 mapa = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    if (_Cutoff > 0.001) clip(mapa.a - _Cutoff);      // mechones de pelo: tarjetas con transparencia
                    col = mapa.rgb * _BaseColor.rgb;      // blanco = la textura tal cual; otro color = teñida (rasgos de la ficha)
                }
                col *= 1.0 + (manchas - 0.5) * 0.22 * det;
                float3 wTri = PesosTri(normalize(i.nOS));
                half tela = _TelaFuerza;                 // con tela real, la trama dibujada por código se apaga
                if (tela > 0.001) col *= lerp(1.0, LuzTela(p, wTri), tela);
                float hilos = abs(sin(uv.y * 3.14159 * 34.0)) * (0.6 + 0.4 * abs(sin(uv.x * 3.14159 * 34.0)));
                col *= 1.0 - _Trama * (1.0 - tela) * det * 0.12 * smoothstep(0.55, 1.0, hilos);
                col *= 1.0 + (fino - 0.5) * 0.12 * det;
                float mugre = saturate((Fbm(p * 9.0 + 7.3) - 0.5) * 3.0) * _Suciedad * det;
                col = lerp(col, col * float3(0.5, 0.42, 0.33), mugre);

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(col);
                s.metallic = 0;
                s.specular = 0;
                s.smoothness = _Brillo;
                s.occlusion = 1.0 - mugre * 0.25;
                s.alpha = 1;
                s.normalTS = float3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.posWS;
                d.positionCS = i.posCS;
                // relieve fino de tela: pliegues suaves (gradiente del ruido) + trama de hilos, perturbando la normal en el espacio del modelo
                float3 nObj = normalize(i.nOS);
                float e = 0.012;
                float f0 = Fbm(p * 12.0);        // pliegues anchos y suaves (con 26 y más fuerza la tela parecía piedra)
                float3 gr = float3(Fbm((p + float3(e, 0, 0)) * 12.0) - f0, Fbm((p + float3(0, e, 0)) * 12.0) - f0, Fbm((p + float3(0, 0, e)) * 12.0) - f0) / e;
                float F = 90.0 * 3.14159;
                float2 w = float2(sin(uv.x * F), sin(uv.y * F));
                float2 dw = float2(cos(uv.x * F) * w.y, cos(uv.y * F) * w.x) * 0.5;      // derivada de la trama (tejido simple)
                float3 gTrama = (an.x > an.y && an.x > an.z) ? float3(0, dw.x, dw.y) : (an.y > an.z ? float3(dw.x, 0, dw.y) : float3(dw.x, dw.y, 0));
                float kF = _Detalle * 0.012, kT = _Detalle * _Trama * 0.25 * (1.0 - tela);
                float3 gt = gr * kF + gTrama * kT;
                nObj = normalize(nObj - (gt - nObj * dot(gt, nObj)));
                if (tela > 0.001) nObj = NormalTela(p, nObj, wTri, tela * _TelaRelieve);
                d.normalWS = normalize(TransformObjectToWorldNormal(nObj)) * lado;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.posWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.posWS);
                d.fogCoord = i.fog;
                d.vertexLighting = half3(0, 0, 0);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.posCS);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, d.fogCoord);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
        UsePass "Universal Render Pipeline/Lit/MOTIONVECTORS"
    }
    Fallback Off
}
