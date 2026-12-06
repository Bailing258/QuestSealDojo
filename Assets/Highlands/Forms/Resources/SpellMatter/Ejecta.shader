Shader "Dojo/Contact fragments"
{
 Properties{_Phase("Age, strength, element", Vector)=(0,1,4,0)}
 SubShader{ Tags{"Queue"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass{ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase;
 CBUFFER_END
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 col:TEXCOORD0;float a:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float id=a.uv.x*65,seed=a.uv.y;float t=max(0,_Phase.x-.12*frac(id*3.741));float ang=id*2.39996;
 float3 dir=float3(cos(ang),.30+1.3*seed,sin(ang));float life=saturate(1-t*(.9+seed*.5));
 float3 start=dir*(t*(1.2+seed*.8));start.y=max(.016,start.y-1.91*t*t);
 float3 gravity=TransformWorldToObjectDir(float3(0,-1,0));start+=gravity*.65*t*t;start.y=max(.012,start.y);
 float s=(.006+.024*pow(seed,2))*life*saturate(t*52);bool ice=_Phase.z>8,water=_Phase.z<3;
 float3 p=start+a.p.xyz*float3(s,s*(ice?3.0:water?1.7:2.1),s*.76);
 o.p=TransformObjectToHClip(p);float light=.42+.58*saturate(dot(a.p.xyz,normalize(float3(-.4,.8,-.24))));
 o.col=ice?float3(.47,.74,.88)*light:water?lerp(float3(.04,.19,.22),float3(.63,.82,.85),light*light):lerp(float3(.37,.064,.008),float3(1,.69,.24),life*light);
 o.a=life*_Phase.y;return o;}
 half4 frag(V i):SV_Target{return half4(i.col,i.a);}
 ENDHLSL
 }} }

