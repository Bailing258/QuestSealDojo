Shader "Dojo/Branch discharge"
{
 Properties {_Phase("Time, strength, frost",Vector)=(0,1,0,0)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2"}
 Pass {ZWrite Off Cull Off Blend One One
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase, _HitExtent; float4x4 _WorldToHitBox;
 CBUFFER_END
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;float4 t:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 where:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);float3 p=a.p.xyz;
 float phase=a.uv.y;float clock=_Phase.x*7+phase*6;float beat=floor(clock);float blend=smoothstep(.84,1,frac(clock));
 float ang=lerp(sin(beat*9.57+phase*19),sin((beat+1)*9.57+phase*19),blend)*.11;
 float s,c;sincos(ang,s,c);p.xz=mul(float2x2(c,-s,s,c),p.xz);
 float3 world=TransformObjectToWorld(p);
 float3 tangent=normalize(TransformObjectToWorldDir(a.t.xyz));float3 side=normalize(cross(tangent,GetWorldSpaceNormalizeViewDir(world))+1e-6);
 float scale=length(TransformObjectToWorldDir(float3(1,0,0),false));
 world+=side*a.uv.x*scale*a.t.w*3.1;
 o.where=world;o.p=TransformWorldToHClip(world);o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target{
 if(_HitExtent.w>.5){
 float3 outside=abs(mul(_WorldToHitBox,float4(i.where,1)).xyz)-_HitExtent.xyz;
 clip(.045-max(outside.x,max(outside.y,outside.z)));}
 
 float q=frac(_Phase.x*3.18+i.uv.y*2.37);
 float gain=.075+.94*exp(-q*4.2)+.40*exp(-abs(q-.34)*20);
 float x=abs(i.uv.x);float core=exp(-x*x*146);float sheath=exp(-x*x*22);float aura=exp(-x*x*3.1)*(1-x);
 float3 rgb=float3(1.35,1.45,1.54)*core+float3(.22,.31,.65)*sheath+float3(.050,.029,.14)*aura;
 return half4(rgb*gain*_Phase.y,0);}
 ENDHLSL
 }} }

