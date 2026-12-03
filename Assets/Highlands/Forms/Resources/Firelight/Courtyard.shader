Shader "Dojo/Far Courtyard"
{
    Properties
    {
        _MainTex ("Distant courtyard", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct A
            {
                float4 p  : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct B
            {
                float4 p  : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 ACESFilm(half3 x)
            {
                return saturate((x * (2.51h * x + 0.03h)) / (x * (2.43h * x + 0.59h) + 0.14h));
            }

            B vert(A i)
            {
                B o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = TransformObjectToHClip(i.p.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(B i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Lightweight 9-tap circular bokeh blur to give true shallow Depth-of-Field behind the near arches
                const float2 r = float2(0.0052, 0.0078);
                half3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * 0.20h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2( r.x,  0.0)).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(-r.x,  0.0)).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2( 0.0,  r.y)).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2( 0.0, -r.y)).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2( r.x,  r.y) * 0.72).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(-r.x,  r.y) * 0.72).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2( r.x, -r.y) * 0.72).rgb * 0.10h;
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(-r.x, -r.y) * 0.72).rgb * 0.10h;

                // Desaturate bright daytime-looking grass into cool moody blue-slate twilight courtyard
                half luma = dot(c, half3(0.30h, 0.58h, 0.12h));
                c = lerp(luma.xxx, c, 0.42h);
                // Cool twilight blue-grey mist grading + atmospheric depth veil
                c *= half3(0.28h, 0.36h, 0.48h);
                half skyGlow = smoothstep(0.38h, 0.85h, luma);
                c += half3(0.07h, 0.12h, 0.19h) * skyGlow;
                c = lerp(c, half3(0.022h, 0.032h, 0.048h), 0.36h);

                return half4(ACESFilm(c * 1.25h), 1.0h);
            }
            ENDHLSL
        }
    }
}
