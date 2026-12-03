Shader "Dojo/Wand Flame"
{
    Properties
    {
        _MainTex ("Legacy fallback", 2D) = "black" {}
        _NoiseTex ("Curl & filament turbulence", 2D) = "gray" {}
        _Pulse ("Time, Amount, Scale, Flight", Vector) = (0, 1, 1, 0)
        _Drift ("Wand velocity inertia", Vector) = (0, 0, 0, 0)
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

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Pulse; // x=time, y=amount, z=scale, w=flight
                float4 _Drift; // xyz=smoothed world velocity of tip
            CBUFFER_END

            struct In
            {
                float4 p     : POSITION;
                float2 uv    : TEXCOORD0;
                float4 extra : TEXCOORD1; // x=partId, y=layerOrSeed, z=localX/angle, w=localY/v
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Out
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 info  : TEXCOORD1; // x=partId, y=layerOrSeed, z=fresnelOrFade, w=v
                float3 aux   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Filmic highlight rolloff preserving rich fiery orange midtones while peaking cleanly to warm cream
            half3 TonemapFlame(half3 c)
            {
                return saturate((c * (2.51h * c + 0.03h)) / (c * (2.43h * c + 0.59h) + 0.14h));
            }

            // Physically-inspired open-air gas flame blackbody ramp (deep vermilion -> radiant amber -> warm cream)
            half3 BlackbodyColor(float temp)
            {
                half3 crimson = half3(0.85h, 0.09h, 0.008h);
                half3 orange  = half3(1.38h, 0.34h, 0.025h);
                half3 amber   = half3(2.05h, 0.92h, 0.13h);
                half3 cream   = half3(2.85h, 2.25h, 1.32h);
                half3 c = lerp(crimson, orange, smoothstep(0.04, 0.36, temp));
                c = lerp(c, amber, smoothstep(0.34, 0.72, temp));
                c = lerp(c, cream, smoothstep(0.70, 1.25, temp));
                return c;
            }

            // Slender calligraphic S-curving plume centerline (sweeps out from nib, then curls gracefully skyward)
            float3 PlumeSpine(float v, float t, float3 wand, float3 up, float3 right, float3 look, float flight, float3 drag)
            {
                if (flight > 0.5)
                {
                    float3 back = -wand;
                    float wave1 = sin(v * 10.0 - t * 15.0) * 0.22 * v;
                    float wave2 = cos(v * 15.0 - t * 20.0) * 0.12 * v;
                    return back * (v * 6.4) + up * (0.18 * v * v + wave2) + right * wave1;
                }
                // Sweeps along wand tip draught, curves gracefully upward and hooks gently back at the crest
                float forwardPush = 2.15 * (1.0 - exp(-3.8 * v)) - 0.88 * v * v * v;
                float rise = 3.65 * pow(v, 1.05);
                // Sinuous multi-frequency vortex shedding
                float swayA = sin(v * 6.2 - t * 3.4) * 0.42;
                float swayB = sin(v * 11.8 - t * 6.3 + 1.2) * 0.16;
                float swayC = cos(v * 19.5 - t * 9.8) * 0.05;
                float curlEnv = smoothstep(0.05, 0.42, v) * (0.60 + 0.60 * v);
                float depthCurl = (sin(v * 7.6 - t * 4.1 + 0.8) * 0.20 + cos(v * 14.2 - t * 7.2) * 0.07) * curlEnv;
                float3 inertia = -drag * (0.58 * v * v);
                return wand * forwardPush + up * rise + right * ((swayA + swayB + swayC) * curlEnv) + look * depthCurl + inertia;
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

                float3 toEye = eye - tip;
                float3 look = normalize(toEye + float3(1e-5, 0, 0));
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
                float outV = a.extra.w;
                float3 aux = float3(0, 0, 0);

                if (part < 0.5)
                {
                    // PART 0: Tight Laminar Blue-Violet Pilot Nozzle Cone
                    float ang = a.extra.z;
                    float v = a.extra.w;
                    float3 wSide = normalize(cross(up, wand) + float3(1e-4, 0, 0));
                    float3 wUp = normalize(cross(wand, wSide));
                    float jetLen = flight > 0.5 ? 1.25 : 0.78;
                    float3 center = wand * (v * jetLen - 0.05) + up * (v * v * (flight > 0.5 ? 0.03 : 0.16));
                    float wobble = sin(t * 14.0 - v * 12.0) * 0.011 * v;
                    center += right * wobble;
                    float rad = lerp(0.042, flight > 0.5 ? 0.30 : 0.135, pow(v, 0.78)) * (1.0 + 0.07 * sin(t * 19.0 - v * 15.0));
                    float3 radial = wSide * cos(ang) + wUp * sin(ang);
                    worldPos = tip + sc * (center + radial * rad);
                    float3 viewDir = normalize(eye - worldPos + float3(1e-5, 0, 0));
                    fresnel = pow(saturate(abs(dot(radial, viewDir))), 1.35);
                    aux = float3(v, 0, 0);
                }
                else if (part < 1.5)
                {
                    // PART 1: Three Slender, Sinuous, Translucent Flame Ribbons
                    float layer = seed; // 0 = hero lacy veil, 1 = thin hot inner spine, 2 = outer wispy curls
                    float x = a.extra.z;
                    float v = a.extra.w;

                    float3 spine = PlumeSpine(v, t + layer * 0.16, wand, up, right, look, flight, drag);
                    float3 spineNext = PlumeSpine(v + 0.025, t + layer * 0.16, wand, up, right, look, flight, drag);
                    float3 tangent = normalize(spineNext - spine + float3(0, 1e-4, 0));
                    float3 sideAxis = normalize(cross(look, tangent) + float3(1e-5, 0, 0));
                    float3 depthAxis = normalize(cross(tangent, sideAxis) + float3(1e-5, 0, 0));

                    // Slender calligraphic profile: tight throat -> graceful ribbon belly -> delicate licking tip
                    float throat = smoothstep(0.0, 0.18, v);
                    float belly = 0.11 + 0.78 * sin(pow(v, 0.72) * PI);
                    float widthScale = layer < 0.5 ? 0.96 : (layer < 1.5 ? 0.48 : 1.18);
                    if (flight > 0.5) widthScale *= 0.92;
                    float halfW = (0.065 + belly * throat) * widthScale;

                    // Subtle 3D ribbon twist for true stereo depth without exposing sharp side seams
                    float twistAng = (layer - 1.0) * 0.34 + sin(v * 5.2 - t * 2.6 + layer * 1.9) * 0.24 * v;
                    float cs, sn;
                    sincos(twistAng, sn, cs);
                    float3 ribbonRight = sideAxis * cs + depthAxis * sn;
                    float3 ribbonDepth = -sideAxis * sn + depthAxis * cs;

                    float bowl = (1.0 - 4.0 * x * x) * (0.10 + 0.05 * sin(v * 10.0 - t * 4.2 + layer)) * throat;
                    float3 offset = spine + ribbonRight * (x * 2.0 * halfW) + ribbonDepth * (bowl + (layer - 1.0) * 0.06 * throat);
                    worldPos = tip + sc * offset;

                    float3 ribbonNormal = normalize(ribbonDepth);
                    float3 viewDir = normalize(eye - worldPos + float3(1e-5, 0, 0));
                    fresnel = lerp(0.65, 1.0, pow(saturate(abs(dot(ribbonNormal, viewDir))), 0.55));
                    aux = float3(x, layer, throat);
                }
                else if (part < 2.5)
                {
                    // PART 2: Delicate Translucent Smoke Wisps rising off the upper flame tips
                    float x = a.extra.z;
                    float v = a.extra.w;
                    float vf = lerp(0.62, 1.0, v);
                    float3 baseSpine = PlumeSpine(min(vf, 1.0), t, wand, up, right, look, flight, drag);
                    float extraLift = pow(v, 1.18) * (flight > 0.5 ? 0.9 : 2.15);
                    float driftX = sin(v * 4.2 - t * 1.8 + 0.9) * 0.42 * v;
                    float3 posL = baseSpine + (flight > 0.5 ? -wand * extraLift : up * extraLift) + right * driftX;
                    float smokeW = lerp(0.42, 1.45, v);
                    worldPos = tip + sc * (posL + right * (x * 2.0 * smokeW) - look * 0.12);
                    aux = float3(x, v, 0);
                }
                else if (part < 3.5)
                {
                    // PART 3: Subtle Soft Optical Air-Glow Halo (pure additive)
                    float2 c = a.extra.zw;
                    float haloKind = seed;
                    float3 centerL = haloKind < 0.5
                        ? PlumeSpine(0.38, t, wand, up, right, look, flight, drag)
                        : wand * 0.18 + up * 0.04;
                    float rad = haloKind < 0.5 ? (flight > 0.5 ? 1.85 : 1.75) : 0.52;
                    worldPos = tip + sc * (centerL + (right * c.x + viewUp * c.y) * rad);
                    aux = float3(c.x, c.y, haloKind);
                }
                else
                {
                    // PART 4: 32 Crisp Pinpoint Drifting Micro-Embers / Sparks
                    float2 c = a.extra.zw;
                    float speed = 0.48 + frac(seed * 7.31) * 0.62;
                    float life = frac(t * speed + seed);
                    float spawnV = 0.18 + frac(seed * 13.7) * 0.58;
                    float3 origin = PlumeSpine(spawnV, t - life * 0.32, wand, up, right, look, flight, drag);

                    float swirlAng = seed * 6.2831853 + life * (4.2 + frac(seed * 3.9) * 3.2);
                    float spread = (0.12 + life * (0.78 + frac(seed * 11.3) * 0.85));
                    float3 travel = flight > 0.5
                        ? (-wand * (life * 4.4) + up * (sin(swirlAng) * spread * 0.65) + right * (cos(swirlAng) * spread * 0.65))
                        : (up * (life * (2.4 + frac(seed * 5.7) * 1.6)) + right * (cos(swirlAng) * spread) + look * (sin(swirlAng) * spread * 0.45));

                    float3 pCenter = origin + travel;
                    float3 velDir = normalize(flight > 0.5 ? -wand : (up * 2.2 + right * (-sin(swirlAng) * 0.7)) + float3(0, 1e-4, 0));
                    float3 sideE = normalize(cross(look, velDir) + float3(1e-5, 0, 0));
                    float emberSize = (0.020 + frac(seed * 17.1) * 0.024) * (1.0 - 0.45 * life);
                    float stretch = flight > 0.5 ? 2.8 : 1.55;

                    worldPos = tip + sc * (pCenter + sideE * (c.x * emberSize) + velDir * (c.y * emberSize * stretch));
                    fresnel = life;
                    aux = float3(c.x, c.y, seed);
                }

                o.pos = TransformWorldToHClip(worldPos);
                o.uv = a.uv;
                o.info = float4(part, seed, fresnel, outV);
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

                // --- PART 0: Tight Translucent Blue-Violet Pilot Nozzle Cone ---
                if (part < 0.5)
                {
                    float v = i.aux.x;
                    float2 nuv = float2(i.uv.x * 1.4, v * 1.3 - t * 2.8);
                    half turb = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).g;
                    float axial = smoothstep(0.0, 0.10, v) * (1.0 - smoothstep(0.42, 0.98, v));
                    float density = axial * fresnel * (0.76 + 0.32 * turb) * amount;
                    half3 blueCore = half3(0.22h, 0.55h, 1.65h);
                    half3 violet = half3(0.55h, 0.36h, 1.15h);
                    half3 ignite = half3(1.50h, 0.82h, 0.30h);
                    half3 col = lerp(blueCore, violet, smoothstep(0.16, 0.60, v));
                    col = lerp(col, ignite, smoothstep(0.58, 0.95, v));
                    col += half3(0.55h, 0.78h, 1.25h) * pow(fresnel, 3.2) * (1.0 - v) * 0.45h;
                    return half4(TonemapFlame(col * density * 0.92h), 0.0h);
                }

                // --- PART 1: Three Slender, Airy, Translucent Filigree Flame Ribbons ---
                if (part < 1.5)
                {
                    float x = i.aux.x;
                    float layer = i.aux.y;
                    float v = i.info.w;

                    float speedMul = flight > 0.5 ? 2.4 : 1.0;
                    float layerOff = layer * 0.347;

                    // Divergence-free curl advection scrolling upward
                    float2 curlUV = float2(i.uv.x * 0.78 + layerOff, v * 0.58 - t * 0.50 * speedMul);
                    half4 curlSamp = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, curlUV);
                    float2 curlVel = (curlSamp.ba - 0.5) * 2.0;

                    float turbAmp = smoothstep(0.04, 0.52, v) * (layer > 1.5 ? 0.19 : 0.13);

                    // Primary filigree ridges (R) & organic envelope (G)
                    float2 uvA = float2(i.uv.x * 0.95 + layerOff, v * 0.88 - t * 0.94 * speedMul) + curlVel * turbAmp;
                    half4 nA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvA);

                    // Secondary fine lacy licking tendrils
                    float2 uvB = float2(i.uv.x * 1.75 - layerOff * 1.3, v * 1.48 - t * 1.52 * speedMul) - curlVel * (turbAmp * 0.80);
                    half4 nB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvB);

                    // Undulating ribbon centerline so silhouette dances sinuously like real open-air gas
                    float centerline = (nA.g - 0.5) * (0.26 * smoothstep(0.05, 0.58, v))
                                     + (nB.g - 0.5) * (0.11 * v);
                    float dist = abs(x - centerline) * 2.0;

                    // Graceful narrow silhouette with organic curl breakup
                    float edgeLimit = lerp(0.50, 0.86, sin(pow(v, 0.76) * PI)) * (0.62 + 0.58 * nA.g);
                    float radialMask = 1.0 - smoothstep(edgeLimit * 0.18, edgeLimit, dist);
                    // Feather cleanly inside quad bounds so zero seam or edge line ever shows
                    float borderSafety = (1.0 - smoothstep(0.32, 0.485, abs(x))) * smoothstep(0.0, 0.05, v) * (1.0 - smoothstep(0.80, 1.0, v));

                    // High-contrast silky lacy filigree: glowing folded plasma sheets with translucent open pockets
                    float ridgeMix = nA.r * 0.66 + nB.r * 0.44;
                    float filigree = pow(saturate(ridgeMix), layer < 0.5 ? 1.95 : (layer < 1.5 ? 2.30 : 2.65));

                    // Open translucent pockets inside the flame so dark gothic arches softly show through!
                    float pocket = smoothstep(0.20, 0.76, nA.g * 0.58 + ridgeMix * 0.62);
                    float bodyFill = saturate(radialMask * (0.088 + 1.48 * filigree) * lerp(0.42, 1.0, pocket) * borderSafety);

                    // Tip dissolution into curling separated wisps
                    float tipErode = smoothstep(0.22 + 0.50 * v, 0.64 + 0.36 * v, ridgeMix * 0.86 + radialMask * 0.46);
                    float density = bodyFill * lerp(1.0, tipErode, smoothstep(0.24, 0.88, v));

                    // Calibrated temperature so mid-flame shows silky amber-orange ribbons & hot folded cream-gold spines
                    float coreHeat = density * (0.62 + 1.12 * filigree) * lerp(1.22, 0.68, v);
                    if (layer > 0.5 && layer < 1.5) coreHeat *= 1.18;
                    if (layer > 1.5) coreHeat *= 0.64;

                    float flicker = 1.0 + 0.075 * sin(v * 20.0 - t * 11.0 + layer) + 0.04 * cos(v * 34.0 - t * 16.5);
                    float temp = coreHeat * flicker * amount * fresnel;

                    half3 fireRgb = BlackbodyColor(temp);

                    // Clean blue-violet to amber ignition right at the metal nozzle throat
                    float blueZone = (1.0 - smoothstep(0.02, 0.14, v)) * (1.0 - smoothstep(0.0, 0.24, abs(x)));
                    fireRgb = lerp(fireRgb, half3(0.38h, 0.65h, 1.70h), blueZone * 0.72);

                    float layerWeight = layer < 0.5 ? 0.84 : (layer < 1.5 ? 0.56 : 0.38);
                    half3 emission = TonemapFlame(fireRgb * smoothstep(0.018, 0.64, temp) * layerWeight * 1.02h);

                    // Pure optical emission on lacy edges; tiny subtle contrast body only in hottest core
                    half alpha = saturate(smoothstep(0.45, 1.15, temp) * 0.08h * layerWeight);
                    return half4(emission, alpha);
                }

                // --- PART 2: Delicate Silver-Warm Translucent Smoke Wisps ---
                if (part < 2.5)
                {
                    float x = i.aux.x;
                    float v = i.aux.y;
                    float2 suv1 = float2(i.uv.x * 1.15, v * 0.85 - t * 0.32);
                    half4 s1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, suv1);
                    float2 warp = (s1.ba - 0.5) * 0.26 * (0.4 + v);
                    half4 s2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(i.uv.x * 1.65, v * 1.15 - t * 0.45) + warp);

                    float radial = 1.0 - smoothstep(0.05, 0.46, abs(x) + (s1.g - 0.5) * 0.16);
                    float env = smoothstep(0.0, 0.28, v) * (1.0 - smoothstep(0.48, 1.0, v));
                    float wisp = pow(saturate(s1.r * 0.55 + s2.g * 0.55 - 0.22), 1.35) * 1.45;
                    float smokeA = saturate(radial * env * wisp * 0.13 * amount);

                    // Soft warm under-glow fading into delicate translucent silver-blue mist
                    half3 underGlow = half3(0.42h, 0.20h, 0.06h) * pow(1.0 - v, 2.4) * 0.65h;
                    half3 coolMist = half3(0.18h, 0.21h, 0.26h);
                    return half4((coolMist + underGlow) * smokeA, smokeA * 0.55h);
                }

                // --- PART 3: Subtle Soft Volumetric Optical Air-Glow Halo ---
                if (part < 3.5)
                {
                    float2 c = i.aux.xy;
                    float haloKind = i.aux.z;
                    float r2 = dot(c, c);
                    float falloff = exp(-r2 * (haloKind < 0.5 ? 4.8 : 5.8)) * saturate(1.0 - r2);
                    float pulse = 1.0 + 0.05 * sin(t * 10.5) + 0.03 * sin(t * 17.3);
                    half3 glowCol = haloKind < 0.5
                        ? half3(0.42h, 0.14h, 0.024h) * (0.13h * pulse)
                        : half3(0.12h, 0.26h, 0.72h) * (0.14h * pulse);
                    return half4(glowCol * falloff * amount, 0.0h);
                }

                // --- PART 4: Crisp Pinpoint Drifting Micro-Embers / Sparks ---
                {
                    float2 c = i.aux.xy;
                    float life = fresnel;
                    float r2 = dot(c, c);
                    float dotShape = exp(-r2 * 7.2) * saturate(1.0 - r2);
                    float fade = smoothstep(0.0, 0.09, life) * (1.0 - smoothstep(0.42, 1.0, life));
                    float twinkle = 0.60 + 0.40 * sin(t * 25.0 + seed * 41.0);
                    half3 emberCol = lerp(half3(2.8h, 1.85h, 0.82h), half3(1.45h, 0.34h, 0.03h), smoothstep(0.12, 0.80, life));
                    return half4(TonemapFlame(emberCol * dotShape * fade * twinkle * amount * 1.35h), 0.0h);
                }
            }
            ENDHLSL
        }
    }
}
