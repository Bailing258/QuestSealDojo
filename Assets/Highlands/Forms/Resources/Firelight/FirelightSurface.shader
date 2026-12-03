Shader "Dojo/Cloister Materials"
{
    Properties
    {
        _MainTex ("Surface colour", 2D) = "gray" {}
        _Relief  ("Mineral relief", 2D) = "gray" {}
        _Gas     ("Reflected gas", 2D) = "black" {}
        _NoiseTex ("Turbulence noise", 2D) = "gray" {}
        _Finish  ("Stone, wood, brass, leather", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_Relief);   SAMPLER(sampler_Relief);
            TEXTURE2D(_Gas);      SAMPLER(sampler_Gas);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            float4 _DojoNib, _DojoDraught, _DojoImpactLight;
            float4 _DojoFlameSource;
            float  _DojoInterior;

            CBUFFER_START(UnityPerMaterial)
                half _Finish;
            CBUFFER_END

            struct In
            {
                float4 p  : POSITION;
                float3 n  : NORMAL;
                float2 uv : TEXCOORD0;
                half4  c  : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Out
            {
                float4 pos    : SV_POSITION;
                float3 w      : TEXCOORD0;
                float3 n      : TEXCOORD1;
                float2 uv     : TEXCOORD2;
                float  travel : TEXCOORD3;
                half4  c      : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 ACESFilm(half3 x)
            {
                return saturate((x * (2.51h * x + 0.03h)) / (x * (2.43h * x + 0.59h) + 0.14h));
            }

            float3 EvalGGX(float3 N, float3 V, float3 L, float roughness, float3 F0)
            {
                float3 H = normalize(V + L);
                float NdotL = saturate(dot(N, L));
                float NdotV = max(0.001, saturate(dot(N, V)));
                float NdotH = saturate(dot(N, H));
                float VdotH = saturate(dot(V, H));

                float a = max(0.045, roughness * roughness);
                float a2 = a * a;
                float denom = NdotH * NdotH * (a2 - 1.0) + 1.0;
                float D = a2 / (PI * denom * denom + 1e-6);

                float k = (roughness + 1.0);
                k = (k * k) * 0.125;
                float Gv = NdotV / (NdotV * (1.0 - k) + k);
                float Gl = NdotL / (NdotL * (1.0 - k) + k);
                float G = Gv * Gl;

                float3 F = F0 + (1.0 - F0) * pow(1.0 - VdotH, 5.0);
                return (D * G * F) / (4.0 * NdotV * NdotL + 1e-4) * NdotL;
            }

            float3 PerturbNormalFromHeight(float3 N, float3 worldPos, float height, float strength)
            {
                float3 dPdx = ddx(worldPos);
                float3 dPdy = ddy(worldPos);
                float dHdx = ddx(height);
                float dHdy = ddy(height);
                float3 r1 = cross(dPdy, N);
                float3 r2 = cross(N, dPdx);
                float det = dot(dPdx, r1);
                float3 surfGrad = sign(det) * (dHdx * r1 + dHdy * r2);
                return normalize(abs(det) * N - surfGrad * strength + N * 1e-5);
            }

            Out vert(In i)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.p.xyz);
                o.travel = 0.0;
                if (_Finish > 2.5 && i.c.r < 0.5)
                {
                    // Carry cuff cleanly down-right toward shoulder so aiming never looks like a pipe across center frame
                    float travel = saturate((i.uv.y * 0.25 - 0.038) / 0.152);
                    o.travel = travel;
                    float3 eye = GetCameraPositionWS(), up = float3(0, 1, 0);
                    #if defined(USING_STEREO_MATRICES)
                        eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
                    #endif
                    float3 side = normalize(float3(UNITY_MATRIX_I_V._m00, 0, UNITY_MATRIX_I_V._m20) + float3(1e-5, 0, 0));
                    float3 forward = cross(side, up);
                    float3 shoulder = eye + side * 0.27 - up * 0.37 - forward * 0.12;
                    float3 radial = TransformObjectToWorldNormal(i.n);
                    float3 end = shoulder + radial * (0.064 + 0.004 * sin(i.uv.x * 18.0));
                    o.w = lerp(o.w, end, travel) + (side * 0.06 - up * 0.11) * sin(travel * PI);
                }
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv;
                o.c = i.c;
                return o;
            }

            half4 frag(Out i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 geomN = normalize(i.n);
                float3 N = geomN;
                float3 V = normalize(GetCameraPositionWS() - i.w);
                bool stone = _Finish < 0.5;
                bool wood  = _Finish > 0.5 && _Finish < 1.5;
                bool metal = _Finish > 1.5 && _Finish < 2.5;
                bool hide  = _Finish > 2.5;

                float3 weights = abs(N);
                bool top = weights.y > max(weights.x, weights.z);
                float3 U = top ? float3(1, 0, 0) : (weights.x > weights.z ? float3(0, 0, 1) : float3(1, 0, 0));
                float3 B = top ? float3(0, 0, 1) : float3(0, 1, 0);
                float2 projected = float2(dot(i.w, U), dot(i.w, B));
                float2 uv = stone ? projected * 1.42 + i.c.gb * 2.0 : i.uv;

                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                half3 relief = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, stone ? uv : i.uv * 2.8).rgb;

                float wet = 0.0;
                float roughness = 0.78;
                float3 F0 = float3(0.035, 0.035, 0.035);
                float ao = 1.0;

                if (stone)
                {
                    // Organic gritty rain-damp stone: puddles pool naturally in rough chipped depressions,
                    // broken up by high-frequency stone mineral grain (no smooth cookie-cutter lake edge!).
                    half macroNoise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, projected * 0.34 + float2(0.22, 0.39)).g;
                    half midNoise   = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, projected * 0.58 + float2(0.11, 0.63)).g;
                    float poreDip   = 0.55 - relief.b;
                    float puddleRaw = (0.54 - macroNoise) * 1.15 + (0.46 - midNoise) * 0.85 + poreDip * 1.85;
                    wet = smoothstep(0.18, 0.78, puddleRaw) * smoothstep(0.66, 0.96, geomN.y);
                    // Damp sheen even across the surrounding stone sill so dry-to-wet transition feels rain-soaked
                    float damp = saturate(wet * 0.82 + smoothstep(0.70, 0.96, geomN.y) * 0.24 * saturate(1.2 - macroNoise));

                    // Deep moody weathered medieval limestone (darker, less yellow-sand, richer micro-contrast)
                    half luma = dot(albedo, half3(0.30h, 0.58h, 0.12h));
                    albedo = lerp(luma.xxx, albedo, 0.58h) * half3(0.76h, 0.72h, 0.66h);
                    float crevice = smoothstep(0.24, 0.80, relief.b);
                    albedo *= lerp(0.38, 0.92, midNoise) * lerp(0.55, 1.08, crevice) * lerp(0.52, 1.04, i.c.r);
                    // Rain-wet depressions absorb light deeply like dark wet slate/limestone
                    albedo *= lerp(1.0, 0.22, damp);

                    // Chiseled dry ridges, subtly rippled mirror-wet depressions (keep micro-grain so reflections sparkle!)
                    float bumpStrength = lerp(0.98, 0.20, wet);
                    N = normalize(N + (U * (relief.r * 2.0 - 1.0) + B * (relief.g * 2.0 - 1.0)) * bumpStrength);

                    roughness = lerp(0.84, 0.12, damp);
                    F0 = lerp(float3(0.032, 0.032, 0.032), float3(0.026, 0.026, 0.026), wet);
                    ao = lerp(0.42, 1.0, crevice) * lerp(0.58, 1.0, i.c.r);
                }
                else if (wood)
                {
                    float grainH = dot(albedo, half3(0.35h, 0.55h, 0.10h));
                    albedo = lerp(half3(0.035h, 0.016h, 0.008h), albedo * 0.58h, 0.80h);
                    N = PerturbNormalFromHeight(N, i.w, grainH, 0.16);
                    roughness = lerp(0.38, 0.56, grainH);
                    F0 = float3(0.045, 0.04, 0.035);
                }
                else if (metal)
                {
                    float patina = dot(albedo, half3(0.30h, 0.55h, 0.15h));
                    half3 brassCol = lerp(half3(0.20h, 0.11h, 0.04h), half3(0.62h, 0.40h, 0.15h), saturate(patina * 1.25h));
                    albedo = brassCol * 0.20h;
                    N = PerturbNormalFromHeight(N, i.w, patina, 0.09);
                    roughness = lerp(0.19, 0.36, 1.0 - patina);
                    F0 = lerp(float3(0.48, 0.30, 0.11), float3(0.90, 0.66, 0.30), saturate(patina * 1.15));
                }
                else if (hide)
                {
                    // Rich pebbled dark-brown medieval leather glove with natural soft folds (even on stretched cuff!)
                    float2 hideUv = i.c.r < 0.5 ? float2(uv.x * 3.4, uv.y * 10.5) : uv * 2.8;
                    half3 coarse = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, hideUv).rgb;
                    half3 fine = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, hideUv * 2.6).rgb;
                    float pebble = dot(fine, half3(0.33h, 0.55h, 0.12h)) * 0.60 + dot(coarse, half3(0.33h, 0.55h, 0.12h)) * 0.40;

                    albedo = lerp(coarse, fine, 0.50h) * half3(1.18h, 0.96h, 0.78h) + half3(0.014h, 0.009h, 0.006h);
                    albedo *= lerp(0.62, 1.34, saturate(pebble * 2.2));

                    float leatherHeight = pebble;
                    if (i.c.r < 0.5)
                    {
                        float axial = uv.y * 0.25;
                        float seamDist = min(abs(axial - 0.008), abs(axial - 0.032));
                        float seam = 1.0 - smoothstep(0.0004, 0.0020, seamDist);
                        float stitch = smoothstep(0.14, 0.32, frac(uv.x * 38.0)) * (1.0 - smoothstep(0.62, 0.86, frac(uv.x * 38.0)));
                        float fold = 0.5 + 0.5 * sin(uv.x * 18.85 + sin(uv.y * 8.0) * 0.9);
                        albedo *= (0.78 - 0.16 * seam) * lerp(0.76, 1.08, fold);
                        albedo += half3(0.030h, 0.017h, 0.009h) * seam * stitch;
                        leatherHeight += seam * 0.12 + fold * 0.16;
                        // Recede stretched sleeve cleanly into shadow so it never reads as grey plastic
                        ao *= lerp(0.95, 0.12, smoothstep(0.04, 0.72, i.travel));
                    }
                    N = PerturbNormalFromHeight(N, i.w, leatherHeight, 0.42);
                    roughness = lerp(0.56, 0.80, 1.0 - saturate(pebble * 1.5));
                    F0 = float3(0.038, 0.033, 0.028);
                }

                // --- ENVIRONMENT AMBIENT LIGHTING ---
                float3 env;
                if (_DojoInterior > 0.5)
                {
                    float archOpening = exp(-0.14 * abs(i.w.x - 1.6)) * (0.40 + 0.60 * saturate((i.w.z + 2.5) * 0.10));
                    float sky = saturate(dot(N, normalize(float3(0.45, 1.35, 0.95))));
                    env = float3(0.012, 0.016, 0.024) + float3(0.062, 0.094, 0.148) * sky * archOpening;
                    float sideShadow = stone ? saturate(1.0 - smoothstep(1.2, 4.2, i.w.x) * 0.62) : 1.0;
                    env *= ao * sideShadow;
                }
                else
                {
                    Light sun = GetMainLight();
                    env = max(0.09, SampleSH(N)) + 0.76 * sun.color * saturate(dot(N, sun.direction));
                }

                float3 color = albedo * env;

                // --- HERO WAND FLAME DYNAMIC LIGHTING ---
                float3 flamePos = _DojoFlameSource.xyz;
                float flamePower = _DojoFlameSource.w;
                if (flamePower > 0.005)
                {
                    float3 delta = flamePos - i.w;
                    float dsq = dot(delta, delta);
                    float dist = sqrt(dsq + 1e-5);
                    float3 L = delta / dist;
                    float nl = saturate(dot(N, L));

                    float atten = flamePower / (0.056 + dsq * 3.55 + dsq * dsq * 0.55);
                    float3 warmCore = float3(1.0, 0.40, 0.085);
                    float3 warmBounce = float3(0.92, 0.28, 0.048);

                    float wrap = saturate((dot(N, L) + 0.22) / 1.22);
                    float diffGain = stone ? 1.15 : (hide ? 1.85 : 1.35);
                    color += albedo * (warmCore * nl + warmBounce * wrap * 0.15) * atten * diffGain * (hide ? ao : 1.0);

                    float3 spec = EvalGGX(N, V, L, roughness, F0);
                    float specBoost = stone ? lerp(0.35, 1.45, wet) : (metal ? 3.4 : (hide ? 0.95 : 1.15));
                    color += warmCore * spec * atten * specBoost * (hide ? ao : 1.0);

                    // Blue-violet pilot reflection on brass ferrule cage near nozzle
                    if (metal || wood)
                    {
                        float3 nibDelta = _DojoNib.xyz - i.w;
                        float nibDsq = dot(nibDelta, nibDelta);
                        float3 nibL = normalize(nibDelta + 1e-5);
                        float nibAtten = flamePower / (0.003 + nibDsq * 185.0);
                        float3 nibSpec = EvalGGX(N, V, nibL, roughness, F0);
                        color += float3(0.28, 0.56, 1.35) * (albedo * saturate(dot(N, nibL)) * 0.35 + nibSpec * 1.4) * nibAtten * 0.42;
                    }
                }

                // --- CAST SPELL IMPACT FLASH LIGHTING ---
                if (_DojoImpactLight.w > 0.01)
                {
                    float3 flash = _DojoImpactLight.xyz - i.w;
                    float fdsq = dot(flash, flash);
                    float3 fL = normalize(flash + 1e-5);
                    float fAtten = _DojoImpactLight.w / (0.50 + fdsq * 1.75);
                    float3 flashWarm = float3(1.0, 0.42, 0.10);
                    float fnl = saturate(dot(N, fL));
                    color += albedo * flashWarm * fAtten * (0.10 + 0.90 * fnl);
                    color += flashWarm * EvalGGX(N, V, fL, roughness, F0) * fAtten * (stone ? lerp(0.25, 1.35, wet) : 0.75);
                }

                // --- SUBTLE COOL TWILIGHT FRESNEL REFLECTION ---
                float3 R = reflect(-V, N);
                float fresnel = pow(1.0 - saturate(dot(N, V)), 5.0);
                float skyRefl = smoothstep(-0.15, 0.75, R.y) * (0.45 + 0.55 * saturate(dot(R, normalize(float3(0.4, 0.5, 0.8)))));
                float3 twilightCol = float3(0.10, 0.15, 0.24);
                if (stone)
                {
                    // Keep wet puddles deep dark mirror-slate, only catching faint cool twilight at grazing angles
                    color += twilightCol * skyRefl * (0.012 + wet * (0.035 + 0.22 * fresnel));
                }
                else if (metal)
                {
                    color += twilightCol * skyRefl * F0 * (0.35 + 0.65 * fresnel);
                }
                else if (hide)
                {
                    color += twilightCol * (skyRefl * 0.04 + fresnel * 0.05) * ao;
                }
                else
                {
                    color += twilightCol * (skyRefl * 0.08 + fresnel * 0.08);
                }

                // --- SHIMMERING BROKEN AMBER FLAME REFLECTIONS IN WET STONE ---
                if (stone && wet > 0.08 && flamePower > 0.01 && _DojoInterior > 0.5)
                {
                    float3 root = _DojoNib.xyz;
                    float scale = max(0.02, _DojoNib.w);
                    float t = _DojoDraught.w;
                    float3 eye = GetCameraPositionWS();

                    float3 facing = eye - root; facing.y = 0.0;
                    facing = normalize(facing + float3(1e-5, 0, 0));
                    float denom = dot(R, facing);
                    float distHit = dot(root - i.w, facing) / (abs(denom) < 0.002 ? 0.002 : denom);
                    float3 hit = i.w + R * distHit - root;
                    float3 tangent = normalize(cross(facing, float3(0, 1, 0)));
                    float3 draft = _DojoDraught.xyz;

                    float v = hit.y / (scale * 3.45 + 1e-4);
                    float forwardPush = 2.15 * (1.0 - exp(-3.8 * saturate(v))) - 0.88 * pow(saturate(v), 3.0);
                    float u = 0.5 + dot(hit - draft * scale * forwardPush, tangent) / (2.0 * scale + 1e-4);

                    float2 reflUV = float2(u * 1.15, saturate(v) * 0.88 - t * 0.94);
                    half4 nRefl = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, reflUV);
                    float flameBand = (1.0 - smoothstep(0.06, 0.38, abs(u - 0.5))) * smoothstep(0.0, 0.12, v) * (1.0 - smoothstep(0.76, 1.04, v));
                    float bounds = step(0.001, distHit) * step(0.0, u) * step(u, 1.0);
                    float sparkRefl = flameBand * bounds * pow(saturate(nRefl.r * 0.85 + nRefl.g * 0.30), 1.85);

                    float3 mirror = flamePos; mirror.y = 2.0 * i.w.y - mirror.y;
                    float ratio = (i.w.y - eye.y) / min(-0.005, mirror.y - eye.y);
                    float2 offset = i.w.xz - lerp(eye.xz, mirror.xz, ratio);
                    float2 depthDir = normalize(eye.xz - flamePos.xz + float2(1e-4, 0));
                    float along = dot(offset, depthDir);
                    float across = dot(offset, float2(-depthDir.y, depthDir.x));
                    float lobeTight = exp(-across * across * 360.0 - along * along * 20.0);
                    float lobeWide  = exp(-across * across * 75.0  - along * along * 8.0);

                    // Crisp high-frequency micro-glints on wet stone mineral facets (never a smooth white blob!)
                    float microGlint = pow(smoothstep(0.42, 0.86, relief.b), 1.35) * (0.62 + 0.38 * sin(t * 10.0 + i.w.x * 34.0 + i.w.z * 29.0));
                    float3 fireReflCol = lerp(float3(1.0, 0.36, 0.05), float3(1.45, 0.84, 0.24), microGlint * 0.65);

                    color += fireReflCol * (lobeTight * (0.28 + 1.15 * microGlint) + lobeWide * 0.09) * wet * wet * flamePower * 0.62;
                    color += float3(1.25, 0.58, 0.11) * sparkRefl * wet * wet * flamePower * (0.35 + 0.85 * microGlint) * 0.78;
                }

                // --- ATMOSPHERIC DEPTH FOG INSIDE CLOISTER ---
                if (stone && _DojoInterior > 0.5)
                {
                    float viewDist = length(i.w - GetCameraPositionWS());
                    float fog = 1.0 - exp(-max(0.0, viewDist - 2.6) * 0.145);
                    float3 fogCol = float3(0.020, 0.029, 0.044);
                    color = lerp(color, fogCol, saturate(fog * 0.78));
                }

                if (_DojoInterior > 0.5)
                {
                    color = ACESFilm(color * 1.22);
                }

                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
