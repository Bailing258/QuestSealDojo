Shader "Dojo/Cloister Materials"
{
    Properties
    {
        _MainTex  ("Surface colour", 2D) = "gray" {}
        _Relief   ("Mineral relief", 2D) = "gray" {}
        _Gas      ("Reflected gas", 2D) = "black" {}
        _NoiseTex ("Turbulence noise", 2D) = "gray" {}
        _FireFlip ("Fluid flame flipbook", 2D) = "black" {}
        _Finish   ("Stone, wood, brass, leather", Float) = 0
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
            TEXTURE2D(_FireFlip); SAMPLER(sampler_FireFlip);

            #include "../SpellMatter/StrikeResidue.hlsl"
            #include "../FieldMagic/Trace.hlsl"
            float4 _WyrmSpillA, _WyrmSpillB;
            float4 _DojoNib, _DojoDraught, _DojoImpactLight;
            float4 _DojoFlameSource, _DojoMatterColor, _DojoImpactColor;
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

            float2 FlipTileUV(float2 uv, float index)
            {
                float col = fmod(index, 8.0);
                float row = floor(index / 8.0);
                return (float2(col, 7.0 - row) + lerp(0.01, 0.99, saturate(uv))) * 0.125;
            }

            float3 EvalGGX(float3 N, float3 V, float3 L, float roughness, float3 F0)
            {
                float3 H = normalize(V + L);
                float NdotL = saturate(dot(N, L));
                float NdotV = max(0.001, saturate(dot(N, V)));
                float NdotH = saturate(dot(N, H));
                float VdotH = saturate(dot(V, H));

                float a = max(0.04, roughness * roughness);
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
                    // Tuck the forearm sleeve naturally down-right toward shoulder so aiming never looks like a pipe!
                    float travel = saturate((i.uv.y * 0.25 - 0.038) / 0.152);
                    o.travel = travel;
                    float3 eye = GetCameraPositionWS(), up = float3(0, 1, 0);
                    #if defined(USING_STEREO_MATRICES)
                        eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
                    #endif
                    float3 side = normalize(float3(UNITY_MATRIX_I_V._m00, 0, UNITY_MATRIX_I_V._m20) + float3(1e-5, 0, 0));
                    float3 forward = cross(side, up);
                    float3 shoulder = eye + side * 0.34 - up * 0.44 - forward * 0.16;
                    float3 radial = TransformObjectToWorldNormal(i.n);
                    float crease = 0.005 * sin(i.uv.x * 12.56 + travel * 9.0);
                    float3 end = shoulder + radial * (0.068 + crease);
                    o.w = lerp(o.w, end, travel) + (side * 0.055 - up * 0.125) * sin(travel * PI);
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
                float2 uv = stone ? projected * 1.48 + i.c.gb * 2.0 : i.uv;

                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                half3 relief = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, stone ? uv : i.uv * 2.8).rgb;

                float wet = 0.0;
                float roughness = 0.78;
                float3 F0 = float3(0.035, 0.035, 0.035);
                float ao = 1.0;

                if (stone)
                {
                    // Rain-drenched dark medieval limestone: gritty wet depressions pool naturally across top ledges
                    half macroNoise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, projected * 0.36 + float2(0.24, 0.41)).g;
                    half midNoise   = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, projected * 0.62 + float2(0.11, 0.63)).g;
                    float poreDip   = 0.56 - relief.b;
                    float puddleRaw = (0.56 - macroNoise) * 1.10 + (0.48 - midNoise) * 0.85 + poreDip * 1.95;
                    wet = smoothstep(0.16, 0.76, puddleRaw) * smoothstep(0.68, 0.96, geomN.y);
                    float damp = saturate(wet * 0.88 + smoothstep(0.70, 0.96, geomN.y) * 0.35);

                    // Cool-charcoal damp weathered stone (matches the moody dark wet ledge of the reference!)
                    half luma = dot(albedo, half3(0.30h, 0.58h, 0.12h));
                    albedo = lerp(luma.xxx, albedo, 0.48h) * half3(0.56h, 0.55h, 0.54h);
                    float crevice = smoothstep(0.22, 0.82, relief.b);
                    albedo *= lerp(0.34, 0.90, midNoise) * lerp(0.46, 1.08, crevice) * lerp(0.50, 1.04, i.c.r);
                    // Wet pockets absorb light deeply -> dark mirror slate contrast!
                    albedo *= lerp(1.0, 0.24, damp);

                    // Chiseled dry ridges, mirror-glossy subtly rippled puddles
                    float bumpStrength = lerp(1.05, 0.16, wet);
                    N = normalize(N + (U * (relief.r * 2.0 - 1.0) + B * (relief.g * 2.0 - 1.0)) * bumpStrength);

                    roughness = lerp(0.84, 0.095, damp);
                    F0 = lerp(float3(0.032, 0.032, 0.032), float3(0.028, 0.028, 0.028), wet);
                    ao = lerp(0.38, 1.0, crevice) * lerp(0.54, 1.0, i.c.r);
                }
                else if (wood)
                {
                    float grainH = dot(albedo, half3(0.35h, 0.55h, 0.10h));
                    albedo = lerp(half3(0.030h, 0.014h, 0.007h), albedo * 0.55h, 0.80h);
                    N = PerturbNormalFromHeight(N, i.w, grainH, 0.18);
                    roughness = lerp(0.36, 0.54, grainH);
                    F0 = float3(0.045, 0.04, 0.035);
                }
                else if (metal)
                {
                    float patina = dot(albedo, half3(0.30h, 0.55h, 0.15h));
                    half3 brassCol = lerp(half3(0.20h, 0.11h, 0.04h), half3(0.64h, 0.42h, 0.16h), saturate(patina * 1.25h));
                    albedo = brassCol * 0.18h;
                    N = PerturbNormalFromHeight(N, i.w, patina, 0.10);
                    roughness = lerp(0.18, 0.34, 1.0 - patina);
                    F0 = lerp(float3(0.50, 0.32, 0.12), float3(0.92, 0.68, 0.32), saturate(patina * 1.15));
                }
                else if (hide)
                {
                    // Deep dark-espresso pebbled medieval leather gauntlet (NOT flat reddish clay!)
                    float2 hideUv = i.c.r < 0.5 ? float2(uv.x * 3.8, uv.y * 11.5) : uv * 3.4;
                    half3 coarse = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, hideUv).rgb;
                    half3 fine   = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, hideUv * 2.5).rgb;
                    float pebble = dot(fine, half3(0.33h, 0.55h, 0.12h)) * 0.62 + dot(coarse, half3(0.33h, 0.55h, 0.12h)) * 0.38;

                    // Rich dark espresso leather with high micro-crevice contrast
                    albedo = lerp(coarse, fine, 0.52h) * half3(0.68h, 0.52h, 0.40h) + half3(0.008h, 0.005h, 0.004h);
                    albedo *= lerp(0.45, 1.48, saturate(pebble * 2.4));

                    float leatherHeight = pebble;
                    if (i.c.r < 0.5)
                    {
                        float axial = uv.y * 0.25;
                        float seamDist = min(abs(axial - 0.008), abs(axial - 0.032));
                        float seam = 1.0 - smoothstep(0.0004, 0.0020, seamDist);
                        float stitch = smoothstep(0.14, 0.32, frac(uv.x * 38.0)) * (1.0 - smoothstep(0.62, 0.86, frac(uv.x * 38.0)));
                        float fold = 0.5 + 0.5 * sin(uv.x * 15.7 + sin(uv.y * 9.0) * 1.1);
                        albedo *= (0.76 - 0.18 * seam) * lerp(0.68, 1.10, fold);
                        albedo += half3(0.025h, 0.015h, 0.008h) * seam * stitch;
                        leatherHeight += seam * 0.14 + fold * 0.22;
                        // Fade forearm rapidly into dark shadow so stretched aiming cuff blends seamlessly into darkness
                        ao *= lerp(0.95, 0.06, smoothstep(0.02, 0.52, i.travel));
                    }
                    N = PerturbNormalFromHeight(N, i.w, leatherHeight, 0.52);
                    roughness = lerp(0.44, 0.72, 1.0 - saturate(pebble * 1.7));
                    F0 = float3(0.045, 0.040, 0.035);
                }

                float3 surfaceEmission=0;
                if(stone && _DojoInterior>.5 && _StrikeCount>0)
                    ApplyStoneStrikes(i.w,geomN,V,relief,albedo,roughness,wet,F0,surfaceEmission);
                if(stone && _DojoInterior>.5 && _FieldTraceCount>0)FieldContact(i.w,geomN,relief,albedo,roughness,surfaceEmission);
                // --- MOODY GOTHIC AMBIENT ---
                float3 env;
                if (_DojoInterior > 0.5)
                {
                    float archOpening = exp(-0.14 * abs(i.w.x - 1.6)) * (0.38 + 0.62 * saturate((i.w.z + 2.5) * 0.10));
                    float sky = saturate(dot(N, normalize(float3(0.45, 1.35, 0.95))));
                    env = float3(0.010, 0.014, 0.022) + float3(0.056, 0.088, 0.142) * sky * archOpening;
                    float sideShadow = stone ? saturate(1.0 - smoothstep(1.2, 4.2, i.w.x) * 0.65) : 1.0;
                    env *= ao * sideShadow;
                }
                else
                {
                    Light sun = GetMainLight();
                    env = max(0.09, SampleSH(N)) + 0.76 * sun.color * saturate(dot(N, sun.direction));
                }

                float3 color = albedo * env;
                if(stone && _DojoInterior>.5)
                {
                    // Grazing skylight reveals the fine limestone grooves in the far arcade.
                    float farArcade=smoothstep(3.1,5.1,i.w.z);
                    float sideSky=saturate(dot(N,normalize(float3(-.63,.38,-.61))));
                    float grain=saturate(.10+relief.b*.92);
                    color+=farArcade*(.22+.78*sideSky)*grain*(.38+.62*ao)*
                           (float3(.019,.023,.029)*(1-.67*wet)+albedo*float3(.20,.23,.27));
                }

                // --- TIGHT, DRAMATIC HERO FLAME LIGHTING (localized warm pool, NOT flat orange sill!) ---
                if(_DojoInterior>.5)
                {
                    [unroll] for(int candle=0;candle<2;candle++)
                    {
                        float3 lamp=candle==0?float3(-.81,121.415,.50):float3(.50,121.415,1.08);
                        float3 toLamp=lamp-i.w;
                        float dsq=dot(toLamp,toLamp);
                        float3 l=toLamp*rsqrt(dsq+.0001);
                        float energy=.040*(.96+.04*sin(_Time.y*7+candle*4))/(.019+dsq*2.65);
                        color+=energy*float3(1,.54,.22)*(albedo*(.11+.89*saturate(dot(N,l)))+EvalGGX(N,V,l,roughness,F0)*(.37+.77*wet));
                    }
                }
                float3 flamePos = _DojoFlameSource.xyz;
                float flamePower = _DojoFlameSource.w;
                if (flamePower > 0.005)
                {
                    float3 delta = flamePos - i.w;
                    float dsq = dot(delta, delta);
                    float dist = sqrt(dsq + 1e-5);
                    float3 L = delta / dist;
                    float nl = saturate(dot(N, L));

                    // Tight physically-grounded falloff: horizontal sill stays moody dark except right beneath flame,
                    // while carved vertical left pillar catches rich warm grazing light!
                    float atten = flamePower / (0.045 + dsq * (top ? 6.4 : 3.2) + dsq * dsq * (top ? 2.6 : 0.65));
                    float3 warmCore = _DojoMatterColor.rgb;
                    float3 warmBounce = warmCore*warmCore;

                    float wrap = saturate((dot(N, L) + 0.18) / 1.18);
                    float diffGain = stone ? (top ? 0.92 : 1.55) : (hide ? 1.65 : 1.35);
                    color += albedo * (warmCore * nl + warmBounce * wrap * 0.14) * atten * diffGain * (hide ? ao : 1.0);

                    float3 spec = EvalGGX(N, V, L, roughness, F0);
                    float specBoost = stone ? lerp(0.32, 2.25, wet) : (metal ? 3.8 : (hide ? 1.35 : 1.25));
                    color += warmCore * spec * atten * specBoost * (hide ? ao : 1.0);

                    // Subtle blue-violet nozzle glint on brass ferrule cage
                    if (metal || wood)
                    {
                        float3 nibDelta = _DojoNib.xyz - i.w;
                        float nibDsq = dot(nibDelta, nibDelta);
                        float3 nibL = normalize(nibDelta + 1e-5);
                        float nibAtten = flamePower / (0.003 + nibDsq * 185.0);
                        float3 nibSpec = EvalGGX(N, V, nibL, roughness, F0);
                        color += float3(0.28, 0.54, 1.30) * (albedo * saturate(dot(N, nibL)) * 0.30 + nibSpec * 1.3) * nibAtten * 0.36;
                    }
                }

                // --- CAST SPELL IMPACT FLASH LIGHTING ---
                if (_DojoImpactLight.w > 0.01)
                {
                    float3 flash = _DojoImpactLight.xyz - i.w;
                    float fdsq = dot(flash, flash);
                    float3 fL = normalize(flash + 1e-5);
                    float fAtten = _DojoImpactLight.w / (0.48 + fdsq * 1.75);
                    float3 flashWarm = _DojoImpactColor.rgb;
                    float fnl = saturate(dot(N, fL));
                    color += albedo * flashWarm * fAtten * (0.10 + 0.90 * fnl);
                    color += flashWarm * EvalGGX(N, V, fL, roughness, F0) * fAtten * (stone ? lerp(0.25, 1.55, wet) : 0.75);
                }

                // --- SUBTLE COOL TWILIGHT FRESNEL REFLECTION ---
                float3 R = reflect(-V, N);
                float fresnel = pow(1.0 - saturate(dot(N, V)), 5.0);
                float skyRefl = smoothstep(-0.15, 0.75, R.y) * (0.45 + 0.55 * saturate(dot(R, normalize(float3(0.4, 0.5, 0.8)))));
                float3 twilightCol = float3(0.11, 0.17, 0.28);
                if (stone)
                {
                    color += twilightCol * skyRefl * (0.010 + wet * (0.055 + 0.34 * fresnel));
                }
                else if (metal)
                {
                    color += twilightCol * skyRefl * F0 * (0.35 + 0.65 * fresnel);
                }
                else if (hide)
                {
                    color += twilightCol * (skyRefl * 0.04 + fresnel * 0.07) * ao;
                }
                else
                {
                    color += twilightCol * (skyRefl * 0.08 + fresnel * 0.08);
                }

                // --- LIVE NAVIER-STOKES FLUID FLAME REFLECTION IN WET STONE PUDDLES ---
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

                    // Map reflected ray directly into the exact WandFireFlipbook UV space!
                    float sheetSize = 4.45 * scale;
                    float uRefl = 0.74 + dot(hit, tangent) / max(0.01, sheetSize);
                    float vRefl = 0.13 + hit.y / max(0.01, sheetSize);
                    float bounds = step(0.001, distHit) * step(0.02, uRefl) * step(uRefl, 0.98) * step(0.02, vRefl) * step(vRefl, 0.98);

                    float phase = fmod(t * 18.0, 64.0);
                    if (phase < 0.0) phase += 64.0;
                    float f0 = floor(phase);
                    half3 flipRefl = SAMPLE_TEXTURE2D(_FireFlip, sampler_FireFlip, FlipTileUV(float2(uRefl, vRefl), f0)).rgb;

                    // Anisotropic water-ripple golden glint streak directly beneath the flame!
                    float3 mirror = flamePos; mirror.y = 2.0 * i.w.y - mirror.y;
                    float ratio = (i.w.y - eye.y) / min(-0.005, mirror.y - eye.y);
                    float2 offset = i.w.xz - lerp(eye.xz, mirror.xz, ratio);
                    float2 depthDir = normalize(eye.xz - flamePos.xz + float2(1e-4, 0));
                    float along = dot(offset, depthDir);
                    float across = dot(offset, float2(-depthDir.y, depthDir.x));
                    float lobeTight = exp(-across * across * 380.0 - along * along * 22.0);
                    float lobeWide  = exp(-across * across * 70.0  - along * along * 8.0);

                    // Crisp micro-faceted horizontal wet stone sparkles (matching reference's shimmering water reflection!)
                    float microGlint = pow(smoothstep(0.40, 0.85, relief.b), 1.45) * (0.65 + 0.35 * sin(t * 9.5 + i.w.x * 36.0 + i.w.z * 30.0));
                    float3 fireReflCol = lerp(_DojoMatterColor.rgb, _DojoMatterColor.rgb*.92+.27, microGlint*.70);

                    color += fireReflCol * (lobeTight * (0.35 + 1.35 * microGlint) + lobeWide * 0.10) * wet * wet * flamePower * 0.88;
                    color += flipRefl * .23 * step(_DojoMatterColor.b,.19) * bounds * wet * wet * flamePower * (0.55 + 0.95 * microGlint) * 1.35;
                }

                if(_WyrmSpillA.w>.004 && _DojoInterior>.5)
                {
                    float3 span=_WyrmSpillB.xyz-_WyrmSpillA.xyz;
                    float u=saturate(dot(i.w-_WyrmSpillA.xyz,span)/(dot(span,span)+.0001));
                    float3 delta=_WyrmSpillA.xyz+span*u-i.w;
                    float radius2=dot(delta,delta);
                    float3 L=delta*rsqrt(radius2+.002);
                    float power=_WyrmSpillA.w*(1-.39*u)/( .29+1.18*radius2+.42*radius2*radius2);
                    float grazing=saturate(dot(N,L)*.82+.18);
                    float3 fire=float3(1.0,.36,.081);
                    color+=fire*power*(albedo*grazing*1.62+.15*EvalGGX(N,V,L,roughness,F0)*grazing);
                }
                color+=surfaceEmission;
                // --- ATMOSPHERIC DEPTH FOG INSIDE CLOISTER ---
                if (stone && _DojoInterior > 0.5)
                {
                    float viewDist = length(i.w - GetCameraPositionWS());
                    float fog = 1.0 - exp(-max(0.0, viewDist - 2.6) * 0.145);
                    float3 fogCol = float3(0.018, 0.027, 0.042);
                    color = lerp(color, fogCol, saturate(fog * 0.80));
                }

                if (_DojoInterior > 0.5)
                {
                    color = ACESFilm(color * 1.25);
                }

                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
