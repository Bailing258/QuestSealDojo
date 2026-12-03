// AAA 实体高精雕龙/晶体核心着色器：ZWrite On 消除半透明背面穿插，支持双元素融合（_Tint 主元素 + _Tint2 副元素）、3D 熔岩/冰晶/星脉纹路、立体金属雕塑光影与炽热菲涅尔边缘光。
Shader "Dojo/DragonCore"
{
    Properties
    {
        _Tint("Primary Element Tint", Color) = (1, 0.30, 0.05, 1)
        _Tint2("Secondary Element Tint", Color) = (1, 0.72, 0.16, 1)
        _Hot("Hot Core Color", Color) = (1.9, 1.45, 0.75, 1)
        _Alpha("Fade / Intensity", Range(0, 1)) = 1
        _FlowSpeed("Flow Speed", Float) = 1.6
        _CrackScale("Vein Scale", Float) = 3.2
    }
    SubShader
    {
        Tags { "Queue"="Geometry+5" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "SculptedElementalCore"
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 posOS      : TEXCOORD1;
                float3 posWS      : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _Tint2;
            half4 _Hot;
            half  _Alpha;
            float _FlowSpeed;
            float _CrackScale;
            CBUFFER_END

            float hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i + float3(0,0,0));
                float n100 = hash31(i + float3(1,0,0));
                float n010 = hash31(i + float3(0,1,0));
                float n110 = hash31(i + float3(1,1,0));
                float n001 = hash31(i + float3(0,0,1));
                float n101 = hash31(i + float3(1,0,1));
                float n011 = hash31(i + float3(0,1,1));
                float n111 = hash31(i + float3(1,1,1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float fbm3(float3 p)
            {
                float s = 0.0;
                float a = 0.54;
                for (int k = 0; k < 4; k++)
                {
                    s += a * vnoise3(p);
                    p = p * 2.05 + float3(7.1, 11.3, 5.7);
                    a *= 0.48;
                }
                return s;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.posOS = IN.positionOS.xyz;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                float3 nOS = length(IN.normalOS) > 0.001 ? IN.normalOS : float3(0, 1, 0);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(nOS));
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                float ndv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndv, 2.4);
                float t = _Time.y * _FlowSpeed;

                // Seamless 3D object-space magma / elemental veins flowing head-to-tail
                float3 p3 = IN.posOS * _CrackScale + float3(0.0, -t * 0.45, t * 0.95);
                float n1 = fbm3(p3);
                float n2 = fbm3(p3 * 2.15 + float3(n1 * 1.4, -t * 0.65, n1 * 0.9));
                // Crisp razor-thin molten cracks (only ~18% incandescent veins so 82% sculpted scales show rich relief!)
                float ridge = 1.0 - abs(n2 * 2.0 - 1.0);
                float veins = pow(saturate(ridge), 6.2);
                float secondaryMask = smoothstep(0.38, 0.76, n1);

                // Sculptural key + cool rim + crisp metallic highlight so every horn, scale & fang pops!
                float3 keyDir = normalize(float3(0.45, 0.78, -0.42));
                float3 fillDir = normalize(float3(-0.6, 0.35, 0.7));
                float ndl = saturate(dot(N, keyDir));
                float fill = saturate(dot(N, fillDir));
                float3 H = normalize(keyDir + V);
                float spec = pow(saturate(dot(N, H)), 36.0);

                // Deep scorched obsidian-tinted armor core contrasted with crisp saturated elemental veins (no ACES pink blowout!)
                half3 darkScale = lerp(half3(0.05, 0.025, 0.02), _Tint.rgb * 0.16, 0.55);
                half3 midScale  = lerp(_Tint.rgb * 0.62, _Tint2.rgb * 0.66, secondaryMask * 0.38);
                half3 hotCrack  = lerp(_Tint.rgb, _Tint2.rgb, 0.35) * 1.18 + half3(0.42, 0.24, 0.04);
                half3 rimFire   = lerp(_Tint.rgb, _Tint2.rgb, 0.55) * 1.25;

                half3 shaded = lerp(darkScale, midScale, ndl * 0.85 + fill * 0.18);
                shaded += spec * lerp(_Tint2.rgb, half3(1.0, 0.90, 0.70), 0.5) * 0.62;

                half3 col = shaded;
                col = lerp(col, hotCrack, saturate(veins * 0.95));
                col += rimFire * (fresnel * 0.72);

                float pulse = 0.92 + 0.12 * sin(IN.uv.x * 12.0 - t * 3.8);
                col *= pulse * max(0.25, _Alpha);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
