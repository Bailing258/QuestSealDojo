Shader "Dojo/Fire dragon skin"
{
    Properties
    {
        _CinderMap("Image 2 ember pattern",2D)="black"{}
        _BaseMap("Pigment",2D)="white"{}
        _MetalRough("Occlusion, roughness, metallic",2D)="white"{}
        _Relief("Sculpted surface",2D)="bump"{}
        _Courtyard("Courtyard radiance",2D)="gray"{}
        _Event("Cast",Vector)=(17,2,0,1)
        _Piece("Part",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+15"}
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetalRough); SAMPLER(sampler_MetalRough);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_Courtyard); SAMPLER(sampler_Courtyard);
            TEXTURE2D(_CinderMap); SAMPLER(sampler_CinderMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _Spine[28],_Shape,_DragonFX,_Snout;
            float4x4 _Joints[28];
            CBUFFER_END
            #include "Spine.hlsl"
            float4 _DojoFlameSource,_DojoMatterColor;
            struct Input {float4 p:POSITION;float3 n:NORMAL;float4 tangent:TANGENT;float2 uv:TEXCOORD0;float4 bind:TEXCOORD1;float4 joints:TEXCOORD2;float4 weights:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varyings {float4 p:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 tangent:TEXCOORD2;float2 uv:TEXCOORD3;float3 local:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
            Varyings vert(Input a){
                Varyings o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                uint4 j=(uint4)(a.joints+.5);
                float4x4 skin=_Joints[j.x]*a.weights.x+_Joints[j.y]*a.weights.y+_Joints[j.z]*a.weights.z+_Joints[j.w]*a.weights.w;
                float3 p=mul(skin,float4(a.p.xyz,1)).xyz;
                float3 n=mul((float3x3)skin,a.n),at=mul((float3x3)skin,a.tangent.xyz);
                float3 axis,up,side;
                p=BendDragon(p,a.bind.x,axis,up,side);
                n=axis*n.x+up*n.y+side*n.z;at=axis*at.x+up*at.y+side*at.z;
                o.local=a.bind.yzw;o.world=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(normalize(n));o.tangent=half4(TransformObjectToWorldDir(normalize(at)),a.tangent.w*GetOddNegativeScale());
                o.uv=a.uv;return o;
            }
            float3 specular(float3 N,float3 V,float3 L,float rough,float3 f0){
                float3 H=SafeNormalize(V+L);float nl=saturate(dot(N,L)),nv=max(.05,dot(N,V)),nh=saturate(dot(N,H));
                float a=max(.035,rough*rough),aa=a*a;float d=nh*nh*(aa-1)+1;
                float v=.5/(nl*sqrt(nv*nv*(1-aa)+aa)+nv*sqrt(nl*nl*(1-aa)+aa)+.0001);
                float3 f=f0+(1-f0)*pow(1-saturate(dot(V,H)),5);
                return min(2.4,(aa/(PI*d*d+.0001))*v)*f*nl;
            }
            half4 frag(Varyings i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float3 orm=SAMPLE_TEXTURE2D(_MetalRough,sampler_MetalRough,i.uv).rgb;
                float3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv),.82);
                float3 coarse=normalize(i.n);float3 tangent=normalize(i.tangent.xyz-coarse*dot(coarse,i.tangent.xyz));
                float3 n=normalize(normalTS.x*tangent+normalTS.y*cross(coarse,tangent)*i.tangent.w+normalTS.z*coarse);
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                float rough=clamp(orm.g,.24,.88),metal=orm.b,ao=lerp(.41,1,orm.r);float3 f0=lerp(.041,albedo,metal);
                float3 key=normalize(float3(-.48,.72,-.50)),rim=normalize(float3(.61,.52,.60));
                float nl=saturate(dot(n,key)),nr=saturate(dot(n,rim)),nv=saturate(dot(n,eye));
                float3 keyColor=float3(1.08,.92,.73),edgeColor=float3(.64,.76,.91);
                float3 skyFill=lerp(float3(.25,.23,.22),float3(.53,.56,.60),n.y*.5+.5);
                float3 c=albedo*(1-metal)*(skyFill*ao+nl*keyColor+nr*.31*edgeColor);
                c+=specular(n,eye,key,rough,f0)*keyColor*1.25+specular(n,eye,rim,rough,f0)*edgeColor*.76;
                float3 refl=reflect(-eye,n);float2 skyUV=float2(atan2(refl.z,refl.x)*.159155+.5,acos(clamp(refl.y,-1,1))*.31831);
                float3 env=exp2(5*SAMPLE_TEXTURE2D_LOD(_Courtyard,sampler_Courtyard,skyUV,rough*4).rgb)-1;env=env/(1+.55*env);
                c+=env*(f0+(.64-f0)*pow(1-nv,5))*(.31+.47*(1-rough))*ao;
                float u=DragonSection(i.local.x);
                float v=saturate(.47-(i.local.y-.11)*1.85+.13*sin(6.2*i.local.z));
                float3 ember=SAMPLE_TEXTURE2D(_CinderMap,sampler_CinderMap,float2(1-u,v)).rgb;
                float tide=.83+.15*sin(_Shape.y*8.7+14*u+5*i.local.z);
                float rib=pow(saturate((ember.r-.07)*1.12+ember.g*.25),2.2);
                float litScale=pow(saturate(albedo.r*1.6+.15*(1-rough)),1.55);
                float rimLight=pow(1-nv,2.3);
                float face=smoothstep(.65,.90,i.local.x);
                float relief=saturate(.32+normalTS.y*1.55-normalTS.x*.67);
                c=c*float3(.80,.58,.43)+float3(1.14,.255,.028)*(rib*(.27+.48*relief)*(1-.45*face)+litScale*.12+rimLight*.15)*tide;
                c+=ember*float3(.31,.20,.092)*(.33+.53*nl)*(1-.52*face);
                float grain=frac(sin(dot(floor(i.local*104),float3(13.17,27.54,9.91)))*1843.57);
                clip(LiveSection(u)-grain*.86-.025);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
