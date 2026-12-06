Shader "Dojo/Wand Flame"
{
    Properties
    {
        _MainTex  ("Navier-Stokes fluid flipbook (8x8)", 2D) = "black" {}
        _FlowTex  ("Analytical fluid flow vectors (8x8)", 2D) = "gray" {}
        _NoiseTex ("Turbulence fallback", 2D) = "gray" {}
        _Pulse    ("Time, Amount, Scale, Flight", Vector) = (0, 1, 1, 0)
        _Drift    ("Wand velocity inertia", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+9" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_FlowTex);  SAMPLER(sampler_FlowTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Pulse; // x=time, y=amount, z=scale, w=flight
                float4 _Drift; // xyz=smoothed world velocity of tip
            CBUFFER_END

            struct In
            {
                float4 p     : POSITION;
                float2 uv    : TEXCOORD0;
                float4 extra : TEXCOORD1; // x=partId, y=layer/seed, z=localX/angle, w=localY/v
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Out
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 info  : TEXCOORD1; // x=partId, y=layer/seed, z=fresnel/life, w=aux
                float3 aux   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Sample one tile of an 8x8 flipbook (index 0..63, row 0 at top of PNG -> Unity V = 7/8..1)
            float2 TileUV(float2 uv, float index)
            {
                float col = fmod(index, 8.0);
                float row = floor(index / 8.0);
                float2 clamped = lerp(0.008, 0.992, saturate(uv));
                return (float2(col, 7.0 - row) + clamped) * 0.125;
            }

            half3 TonemapFlame(half3 c)
            {
                return saturate((c * (2.51h * c + 0.03h)) / (c * (2.43h * c + 0.59h) + 0.14h));
            }

            Out vert(In a)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float t = _Pulse.x;
                float amount = saturate(_Pulse.y);
                float flight = _Pulse.w;
                float part = a.extra.x;
                float seed = a.extra.y;

                float3 tip = TransformObjectToWorld(float3(0, 0, 0));
                float3 eye = GetCameraPositionWS();
                #if defined(USING_STEREO_MATRICES)
                    eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
                #endif

                float3 look = normalize(eye - tip + float3(1e-5, 0, 0));
                float3 up = float3(0, 1, 0);
                float3 right = normalize(cross(up, -look) + float3(1e-5, 0, 0));
                float3 viewUp = normalize(cross(look, right));
                float3 wand = normalize(TransformObjectToWorldDir(float3(0, 0, 1)) + float3(0, 0, 1e-5));
                float baseScale = length(TransformObjectToWorld(float3(1, 0, 0)) - tip) * _Pulse.z;
                float growth = lerp(0.45, 1.0, amount);
                float sc = baseScale * growth;
                float3 drag = _Drift.xyz / max(0.03, baseScale);

                float3 worldPos = tip;
                float fresnel = 1.0;
                float outW = a.extra.w;
                float3 aux = float3(0, 0, 0);

                if (part < 0.5)
                {
                    // PART 0: Whisper-delicate translucent blue-violet laminar nozzle jet right out of the brass cage
                    float ang = a.extra.z;
                    float v = a.extra.w;
                    float3 wSide = normalize(cross(up, wand) + float3(1e-4, 0, 0));
                    float3 wUp = normalize(cross(wand, wSide));
                    float jetLen = flight > 0.5 ? 0.95 : 0.62;
                    float3 center = wand * (v * jetLen - 0.04) + up * (v * v * (flight > 0.5 ? 0.02 : 0.14));
                    float wobble = sin(t * 13.0 - v * 10.0) * 0.008 * v;
                    center += right * wobble;
                    float rad = lerp(0.032, flight > 0.5 ? 0.20 : 0.095, pow(v, 0.78));
                    float3 radial = wSide * cos(ang) + wUp * sin(ang);
                    worldPos = tip + sc * (center + radial * rad);
                    float3 viewDir = normalize(eye - worldPos + float3(1e-5, 0, 0));
                    fresnel = pow(saturate(abs(dot(radial, viewDir))), 1.45);
                    aux = float3(v, 0, 0);
                }
                else if (part < 1.5)
                {
                    // PART 1: Two Curved 3D Navier-Stokes Optical-Flow Fluid Sheets
                    // Exact nozzle anchor inside the simulated fluid tile: UV = (0.74, 0.13)
                    float layer = seed; // 0 = hero fluid flame, 1 = parallax volumetric depth veil
                    float u = a.extra.z;
                    float v = a.extra.w;

                    float2 rel = float2(u - 0.74, v - 0.13);
                    float distFromNib = length(rel);

                    // Frame orientation: align sheet horizontal axis with wand-projected view plane so flame sweeps naturally out of the nib!
                    float3 planeRight;
                    float3 planeUp;
                    float3 planeNormal;
                    float sheetSize;

                    if (flight > 0.5)
                    {
                        // Blazing fire comet trailing backward along -wand
                        float3 back = -wand;
                        planeUp = back;
                        planeRight = normalize(cross(look, back) + float3(1e-5, 0, 0));
                        planeNormal = normalize(cross(planeRight, planeUp) + float3(1e-5, 0, 0));
                        // Re-center rel around bottom-center for symmetric streaming comet
                        rel = float2(u - 0.50, v - 0.10);
                        sheetSize = 6.2;
                    }
                    else
                    {
                        // Flip horizontal sign dynamically if wand points right vs left so the jet ALWAYS leaves the nib forward!
                        float wandRightDot = dot(wand, right);
                        float flip = wandRightDot > 0.0 ? -1.0 : 1.0;
                        planeRight = right * flip;
                        planeUp = up;
                        // Subtle coherent 3D yaw parallax between layer 0 and layer 1 (volumetric thickness without ghost separation!)
                        float yaw = (layer > 0.5 ? 0.18 : 0.0) + sin(t * 1.9 + v * 3.2) * 0.06 * distFromNib;
                        float cs, sn;
                        sincos(yaw, sn, cs);
                        float3 rAxis = planeRight * cs + look * sn;
                        planeNormal = normalize(look * cs - planeRight * sn);
                        planeRight = rAxis;
                        sheetSize = layer < 0.5 ? 4.55 : 4.35;
                    }

                    // Smooth 3D curved bowl depth + living wind sway + hand-motion inertia!
                    float sway = sin(t * 2.8 - v * 4.5 + layer * 1.4) * 0.16 * pow(saturate(distFromNib), 1.3);
                    float bowl = (0.18 * sin(u * PI) * sin(v * PI) + (layer > 0.5 ? -0.14 : 0.06)) * saturate(distFromNib * 2.5);
                    float3 inertia = -drag * (0.55 * distFromNib * distFromNib);

                    float3 offset = planeRight * (rel.x * sheetSize + sway)
                                  + planeUp    * (rel.y * sheetSize)
                                  + planeNormal * (bowl * (flight > 0.5 ? 0.6 : 1.2))
                                  + wand * (0.08 * saturate(1.0 - distFromNib * 2.0))
                                  + inertia;

                    worldPos = tip + sc * offset;
                    float3 viewDir = normalize(eye - worldPos + float3(1e-5, 0, 0));
                    fresnel = lerp(0.55, 1.0, pow(saturate(abs(dot(planeNormal, viewDir))), 0.6));
                    aux = float3(layer, distFromNib, 0);
                }
                else if (part < 2.5)
                {
                    // PART 2: Whisper-soft Optical Air-Glow Halo centered on main flame curls
                    float2 c = a.extra.zw;
                    float haloKind = seed;
                    float3 centerL = haloKind < 0.5
                        ? (wand * 1.15 + up * 1.45)
                        : (wand * 0.14 + up * 0.03);
                    float rad = haloKind < 0.5 ? (flight > 0.5 ? 1.8 : 2.1) : 0.42;
                    worldPos = tip + sc * (centerL + (right * c.x + viewUp * c.y) * rad);
                    aux = float3(c.x, c.y, haloKind);
                }
                else
                {
                    // PART 3: 28 Crisp Pinpoint Micro-Embers Drifting Upward
                    float2 c = a.extra.zw;
                    float speed = 0.44 + frac(seed * 7.31) * 0.58;
                    float life = frac(t * speed + seed);
                    float spawn = 0.25 + frac(seed * 13.7) * 0.55;
                    float3 origin = flight > 0.5
                        ? (-wand * (spawn * 2.2))
                        : (wand * (1.25 * spawn) + up * (1.65 * spawn));
                    float swirlAng = seed * 6.2831853 + life * (3.8 + frac(seed * 3.9) * 2.8);
                    float spread = 0.14 + life * (0.85 + frac(seed * 11.3) * 0.90);
                    float3 travel = flight > 0.5
                        ? (-wand * (life * 4.2) + up * (sin(swirlAng) * spread * 0.6) + right * (cos(swirlAng) * spread * 0.6))
                        : (up * (life * (2.2 + frac(seed * 5.7) * 1.5)) + right * (cos(swirlAng) * spread) + look * (sin(swirlAng) * spread * 0.4));

                    float3 pCenter = origin + travel;
                    float3 velDir = normalize(flight > 0.5 ? -wand : (up * 2.2 + right * (-sin(swirlAng) * 0.6)) + float3(0, 1e-4, 0));
                    float3 sideE = normalize(cross(look, velDir) + float3(1e-5, 0, 0));
                    float emberSize = (0.018 + frac(seed * 17.1) * 0.022) * (1.0 - 0.42 * life);
                    float stretch = flight > 0.5 ? 2.6 : 1.45;
                    worldPos = tip + sc * (pCenter + sideE * (c.x * emberSize) + velDir * (c.y * emberSize * stretch));
                    fresnel = life;
                    aux = float3(c.x, c.y, seed);
                }

                o.pos = TransformWorldToHClip(worldPos);
                o.uv = a.uv;
                o.info = float4(part, seed, fresnel, outW);
                o.aux = aux;
                return o;
            }

            half4 frag(Out i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float t = _Pulse.x;
                float amount = saturate(_Pulse.y);
                float flight = _Pulse.w;
                float part = i.info.x;
                float seed = i.info.y;
                float fresnel = i.info.z;

                // --- PART 0: Whisper-delicate Translucent Blue-Violet Laminar Nozzle Jet ---
                if (part < 0.5)
                {
                    float v = i.aux.x;
                    float2 nuv = float2(i.uv.x * 1.3, v * 1.2 - t * 2.4);
                    half turb = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).g;
                    float axial = smoothstep(0.0, 0.14, v) * (1.0 - smoothstep(0.35, 0.96, v));
                    float density = axial * fresnel * (0.72 + 0.28 * turb) * amount;
                    half3 blueCore = half3(0.22h, 0.44h, 1.15h);
                    half3 violet = half3(0.50h, 0.34h, 0.85h);
                    half3 ignite = half3(1.15h, 0.62h, 0.22h);
                    half3 col = lerp(blueCore, violet, smoothstep(0.18, 0.62, v));
                    col = lerp(col, ignite, smoothstep(0.60, 0.95, v));
                    return half4(TonemapFlame(col * density * 0.52h), 0.0h);
                }

                // --- PART 1: Optical-Flow Interpolated Navier-Stokes Fluid Fire + Curling Smoke! ---
                if (part < 1.5)
                {
                    float layer = i.aux.x;
                    float fps = flight > 0.5 ? 28.0 : 18.0;
                    float frameOffset = layer > 0.5 ? 4.0 : 0.0;
                    float phase = fmod(t * fps + frameOffset, 64.0);
                    if (phase < 0.0) phase += 64.0;
                    float f0 = floor(phase);
                    float f1 = fmod(f0 + 1.0, 64.0);
                    float blend = phase - f0;

                    float2 uv = i.uv;
                    // Analytical Navier-Stokes velocity field warping for buttery-smooth 90Hz motion with ZERO ghosting!
                    float2 vel0 = (SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, TileUV(uv, f0)).rg - 0.5) * 2.0 * 0.036;
                    float2 vel1 = (SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, TileUV(uv, f1)).rg - 0.5) * 2.0 * 0.036;

                    half4 c0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TileUV(uv - vel0 * blend, f0));
                    half4 c1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TileUV(uv + vel1 * (1.0 - blend), f1));
                    half4 fluid = lerp(c0, c1, blend);

                    // Feather outer tile boundaries cleanly so quad edges are 100% invisible
                    float2 edge = min(uv, 1.0 - uv);
                    float border = smoothstep(0.0, 0.055, min(edge.x, edge.y));

                    float flicker = 1.0 + 0.05 * sin(t * 11.7 + layer * 2.3) + 0.03 * cos(t * 18.3);
                    float weight = (layer < 0.5 ? 1.22 : 0.28) * amount * fresnel * border * flicker;

                    half3 rgb = fluid.rgb * weight;
                    rgb = TonemapFlame(rgb * half3(1.06h, 1.04h, 0.98h));
                    half alpha = saturate(fluid.a * (layer < 0.5 ? 0.92h : 0.26h) * amount * border);
                    return half4(rgb, alpha);
                }

                // --- PART 2: Whisper-Soft Optical Air-Glow Halo ---
                if (part < 2.5)
                {
                    float2 c = i.aux.xy;
                    float haloKind = i.aux.z;
                    float r2 = dot(c, c);
                    float falloff = exp(-r2 * (haloKind < 0.5 ? 4.4 : 6.0)) * saturate(1.0 - r2);
                    float pulse = 1.0 + 0.05 * sin(t * 10.5);
                    half3 glowCol = haloKind < 0.5
                        ? half3(0.45h, 0.16h, 0.025h) * (0.14h * pulse)
                        : half3(0.12h, 0.24h, 0.62h) * (0.10h * pulse);
                    return half4(glowCol * falloff * amount, 0.0h);
                }

                // --- PART 3: Crisp Pinpoint Micro-Embers ---
                {
                    float2 c = i.aux.xy;
                    float life = fresnel;
                    float r2 = dot(c, c);
                    float dotShape = exp(-r2 * 7.5) * saturate(1.0 - r2);
                    float fade = smoothstep(0.0, 0.10, life) * (1.0 - smoothstep(0.42, 1.0, life));
                    float twinkle = 0.62 + 0.38 * sin(t * 24.0 + seed * 41.0);
                    half3 emberCol = lerp(half3(2.8h, 1.85h, 0.85h), half3(1.45h, 0.36h, 0.04h), smoothstep(0.14, 0.82, life));
                    return half4(TonemapFlame(emberCol * dotShape * fade * twinkle * amount * 1.25h), 0.0h);
                }
            }
            ENDHLSL
        }
    }
}
