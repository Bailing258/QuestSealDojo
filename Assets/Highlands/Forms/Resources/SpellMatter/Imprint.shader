Shader "Dojo/Surface ripple"
{
 Properties {_Phase("Time, strength, element",Vector)=(0,1,2,0)}
 SubShader {Tags {"Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline"}
 Pass {ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha Offset -1,-2
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase, _HitExtent; float4x4 _WorldToHitBox;
 CBUFFER_END
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 where:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.where=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.where);o.uv=a.uv*2-1;return o;}
 half4 frag(V i):SV_Target{
 if(_HitExtent.w>.5){
 float3 outside=abs(mul(_WorldToHitBox,float4(i.where,1)).xyz)-_HitExtent.xyz;
 clip(.045-max(outside.x,max(outside.y,outside.z)));}
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float2 q=i.uv;float a=atan2(q.y,q.x);float r=length(q);float t=_Phase.x;float edge=1-exp(-5*t);
 float wave=r+.014*sin(a*11+r*7)+.009*sin(a*19-.4);
 float w=exp(-abs(wave-edge*.94)*99)+.55*exp(-abs(wave-edge*.79)*100);
 float ring=saturate(w)*saturate(t*14)*(1-t);
 float2 uv=GetNormalizedScreenSpaceUV(i.p);
 half3 col=SampleSceneColor(clamp(uv+q*ring*.012,.001,.999));
 return half4(col+half3(.14,.30,.32)*ring,ring*.91*_Phase.y);}
 ENDHLSL
 }} }

