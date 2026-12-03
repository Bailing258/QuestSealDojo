// 沙漠绿洲星泉镜面水着色器：双层波纹扰动 + 翡翠青金水深渐变 + 天空金色菲涅尔倒影 + 岸边浪花与星辉焦散。
Shader "Dojo/OasisWater"
{
    Properties
    {
        _ShallowColor("Shallow Turquoise", Color) = (0.14, 0.66, 0.72, 0.82)
        _DeepColor("Deep Astral Teal", Color) = (0.04, 0.24, 0.36, 0.94)
        _SunReflect("Sun Glint Color", Color) = (1.0, 0.88, 0.64, 1.0)
        _NoiseTex("Ripple Noise", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "StarlightOasisWater"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _DeepColor;
            half4 _SunReflect;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv - 0.5;
                float rad = length(p) * 2.0;
                float edgeMask = smoothstep(1.0, 0.84, rad);
                float shoreRim = smoothstep(0.76, 0.90, rad) * edgeMask;

                float t = _Time.y;
                float2 wuv1 = IN.posWS.xz * 0.28 + float2(t * 0.04, -t * 0.03);
                float2 wuv2 = IN.posWS.xz * 0.45 + float2(-t * 0.03, t * 0.05);
                half3 r1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, wuv1).rgb;
                half3 r2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, wuv2).rgb;

                float3 N = normalize(float3((r1.r - 0.5) * 0.24 + (r2.r - 0.5) * 0.18, 1.0, (r1.g - 0.5) * 0.24 - (r2.g - 0.5) * 0.18));
                float3 V = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                Light mainLight = GetMainLight();
                float3 H = normalize(mainLight.direction + V);
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);
                float spec = pow(saturate(dot(N, H)), 90.0) * 1.45;
                float caustics = saturate(r1.g * r2.g * 2.2) * (1.0 - rad * 0.65);

                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(rad * 0.85 + caustics * 0.35));
                half3 skyRefl = lerp(half3(0.45, 0.66, 0.92), _SunReflect.rgb, 0.42);
                waterCol = lerp(waterCol, skyRefl, fresnel * 0.68);
                waterCol += _SunReflect.rgb * spec;
                waterCol += half3(0.28, 0.86, 0.95) * (caustics * 0.22 + r2.b * 0.35);
                // Delicate sandy-gold shoreline shimmer
                waterCol = lerp(waterCol, half3(0.95, 0.92, 0.82), shoreRim * (0.35 + r1.g * 0.45));

                half alpha = saturate(lerp(_DeepColor.a, _ShallowColor.a, rad) * edgeMask);
                return half4(waterCol, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
