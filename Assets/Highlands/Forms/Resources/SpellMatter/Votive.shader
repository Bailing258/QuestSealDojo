Shader "Dojo/Beeswax and bronze"
{
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass{
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);float3 p=a.p.xyz;
 if(a.uv.x>.5 && a.uv.x<.75){p.x+=.0016*sin(_Time.y*6+p.y*70);p.z+=.0013*sin(_Time.y*8+p.y*54);}
 o.w=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float k=floor(i.uv.x*4);float3 N=normalize(i.n);float3 Vd=GetWorldSpaceNormalizeViewDir(i.w);
 float l=saturate(dot(N,normalize(float3(-.32,.70,-.54))));
 if(k<.5){float h=pow(saturate(dot(reflect(-Vd,N),normalize(float3(-.24,.94,.22)))),8);
 return half4(float3(.054,.038,.022)*(.32+.62*l)+float3(.49,.27,.082)*h,1);}
 if(k<1.5)return half4(float3(.45,.27,.12)*(.36+.46*l)+float3(.12,.044,.003)*saturate(N.y),1);
 if(k<2.5){float side=saturate(dot(N,Vd));return half4(lerp(float3(1.2,.27,.035),float3(1.5,1.23,.73),side),1);}
 return half4(.017,.008,.004,1);}
 ENDHLSL
 }} }

