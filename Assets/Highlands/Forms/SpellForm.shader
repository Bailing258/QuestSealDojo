// AAA 精致纹理化体积法术着色器（采样 1024px 黄金星界曼陀罗法阵 + 512px 无缝丝绸焰雾噪波 + 256px 柔光星芒粒子）
// 彻底告别粗糙几何轮辐与塑料管感！支持 7 种精致风格 + 双元素流光混合 + 柔和自发光泛光。
Shader "Dojo/Form"
{
    Properties
    {
        _Tint("Primary Tint", Color) = (1, 0.35, 0.08, 1)
        _Tint2("Secondary Tint", Color) = (0.25, 0.85, 1.0, 1)
        _Hot("Hot Core", Color) = (1.6, 1.38, 0.92, 1)
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Alpha("Alpha", Range(0, 1)) = 1
        _Style("Style (0=WispyAura 1=VortexSilk 2=Mandala1024 3=PlasmaBlade 4=NebulaRing 5=CrystalSheen 6=BokehSpark)", Float) = 1
        _FlowSpeed("Flow Speed", Float) = 1.3
        _MandalaTex("Sacred Mandala 1024", 2D) = "white" {}
        _NoiseTex("Wispy Plasma Noise", 2D) = "gray" {}
        _SparkTex("Soft Bokeh Spark", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "FiligreeArcaneEnergy"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MandalaTex); SAMPLER(sampler_MandalaTex);
            TEXTURE2D(_NoiseTex);   SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_SparkTex);   SAMPLER(sampler_SparkTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _Tint2;
            half4 _Hot;
            half4 _BaseColor;
            half  _Alpha;
            float _Style;
            float _FlowSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 pos = IN.positionOS.xyz;
                float3 nOS = length(IN.normalOS) > 0.001 ? IN.normalOS : float3(0, 1, 0);
                float t = _Time.y * _FlowSpeed;
                if (_Style > 0.5 && _Style < 1.5)
                {
                    float wave = sin(pos.y * 8.0 - t * 3.4 + pos.x * 5.0) * 0.014;
                    pos += nOS * wave;
                }
                OUT.posWS = TransformObjectToWorld(pos);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(nOS));
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                float ndv = saturate(abs(dot(N, V)));
                float fresnel = pow(1.0 - ndv, 2.3);
                float t = _Time.y * _FlowSpeed;

                half3 c1 = _Tint.rgb;
                half3 c2 = length(_Tint2.rgb) > 0.01 ? _Tint2.rgb : lerp(c1, half3(1.0, 0.86, 0.55), 0.5);
                half3 hotCol = lerp(lerp(c1, c2, 0.5), half3(1.0, 0.96, 0.86), 0.62) * 1.38;

                if (_Style < 0.5)
                {
                    // STYLE 0: Silky Wispy Flame / Spirit Shroud (wraps sculpted dragons, wings, swords!)
                    half3 nA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(IN.uv.x * 2.4 - t * 0.35, IN.uv.y * 2.0 - t * 0.55)).rgb;
                    half3 nB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(IN.uv.x * 4.2 + nA.r * 0.35, IN.uv.y * 3.5 - t * 0.85)).rgb;
                    float wisp = saturate(nA.g * 0.65 + nB.g * 0.55);
                    half3 col = lerp(c1, c2, wisp) * (1.05 + fresnel * 0.72) + hotCol * (nB.b * 0.65);
                    half a = saturate((fresnel * 0.62 + wisp * 0.36) * IN.color.a * _Alpha);
                    return half4(col, a);
                }
                else if (_Style < 1.5)
                {
                    // STYLE 1: Silky Volumetric Elemental Vortex & Ley-Line Pillar (soft photographic wisps + stardust!)
                    float2 uv1 = float2(IN.uv.x * 2.0 + IN.uv.y * 1.4 - t * 0.28, IN.uv.y * 2.4 - t * 0.75);
                    float2 uv2 = float2(IN.uv.x * 3.5 - IN.uv.y * 1.2 + t * 0.22, IN.uv.y * 4.2 - t * 1.15);
                    half3 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).rgb;
                    half3 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2 + n1.rg * 0.18).rgb;

                    float silk = saturate(n1.g * 0.62 + n2.g * 0.58);
                    float topFade = smoothstep(1.0, 0.66, IN.uv.y);
                    float botFade = smoothstep(0.0, 0.14, IN.uv.y);
                    float edgeSoft = saturate(pow(1.0 - fresnel, 0.65));

                    half3 deepTone = lerp(c1 * 0.58, c2 * 0.65, n1.r);
                    half3 crest = lerp(c2, half3(0.95, 0.98, 1.0), 0.52) * 1.28;
                    half3 col = lerp(deepTone, crest, saturate(silk * 0.72 + fresnel * 0.38));
                    col += hotCol * (n2.b * 0.85);

                    half alpha = saturate((0.14 + silk * 0.58 + fresnel * 0.26) * topFade * botFade * edgeSoft * IN.color.a * _Alpha);
                    return half4(col, alpha);
                }
                else if (_Style < 2.5)
                {
                    // STYLE 2: Ultra-Crisp 1024px Doctor-Strange / Astral Filigree Mandala!
                    half mAlpha = SAMPLE_TEXTURE2D(_MandalaTex, sampler_MandalaTex, IN.uv).a;
                    float2 p = IN.uv - 0.5;
                    float rad = saturate(length(p) * 2.0);
                    half3 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.2 + float2(t * 0.12, -t * 0.16)).rgb;
                    half3 col = lerp(c1, c2, saturate(rad * 0.85 + n.r * 0.25));
                    col = lerp(col, hotCol, saturate(mAlpha * 0.55 + n.g * 0.22)) * 1.28;
                    half a = saturate(mAlpha * (0.86 + 0.14 * n.r) * IN.color.a * _Alpha);
                    return half4(col, a);
                }
                else if (_Style < 3.5)
                {
                    // STYLE 3: Razor Silky Plasma Crescent Blade & Arcane Slash Ribbon
                    half3 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(IN.uv.x * 3.0 - t * 1.4, IN.uv.y * 2.0)).rgb;
                    float edge = smoothstep(0.0, 0.28, IN.uv.y) * smoothstep(1.0, 0.58, IN.uv.y);
                    float razor = pow(smoothstep(0.50, 0.94, IN.uv.y), 2.0);
                    float tipFade = smoothstep(0.0, 0.18, IN.uv.x) * smoothstep(1.0, 0.82, IN.uv.x);

                    half3 col = lerp(c1 * 0.85, c2 * 1.18, n.g);
                    col = lerp(col, hotCol * 1.15, saturate(razor * 0.82 + n.b * 0.45));
                    half a = saturate((edge * (.07 + n.g * .21) + razor * (.22+.42*n.b)) * tipFade * IN.color.a * _Alpha);
                    return half4(col, a);
                }
                else if (_Style < 4.5)
                {
                    // STYLE 4: Relativistic Singularity Nebula Accretion Disk (silky spiraling star-gas + photon ring!)
                    float2 p = IN.uv - 0.5;
                    float rad = length(p) * 2.0;
                    float ang = atan2(p.y, p.x) / 6.2831853 + 0.5;
                    float2 swirlUV = float2(ang * 3.0 + rad * 2.2 - t * 0.45, rad * 2.5 - t * 0.30);
                    half3 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUV).rgb;
                    float disk = smoothstep(0.24, 0.40, rad) * smoothstep(1.0, 0.42, rad);
                    float photon = exp(-pow((rad - 0.34) * 14.0, 2.0));

                    half3 col = lerp(c1 * 0.55, c2 * 1.15, n.g) + hotCol * (photon * 1.15 + n.b * 0.55 * disk);
                    half a = saturate((disk * (0.28 + n.g * 0.68) + photon * 0.92) * IN.color.a * _Alpha);
                    return half4(col, a);
                }
                else if (_Style < 5.5)
                {
                    // STYLE 5: Delicate Translucent Crystal Lotus / Astral Glass Dome
                    half3 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.5 - float2(t * 0.18, t * 0.12)).rgb;
                    half3 col = lerp(c1 * 0.62, c2 * 1.08, saturate(IN.uv.y * 0.65 + n.r * 0.35));
                    col = lerp(col, hotCol, saturate(fresnel * 0.78 + n.b * 0.35));
                    half a = saturate((0.18 + fresnel * 0.62 + n.g * 0.18) * IN.color.a * _Alpha);
                    return half4(col, a);
                }
                else
                {
                    // STYLE 6: Soft Glowing Star-Bokeh Ember / Stardust Sprite!
                    half sp = SAMPLE_TEXTURE2D(_SparkTex, sampler_SparkTex, IN.uv).a;
                    half3 col = lerp(c1, hotCol, sp) * 1.35;
                    half a = saturate(sp * IN.color.a * _Alpha);
                    return half4(col, a);
                }
            }
            ENDHLSL
        }
    }
    Fallback Off
}
