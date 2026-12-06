Shader "Dojo/Material motes"
{
 Properties {_Phase("Time, strength, element, flight",Vector)=(0,1,4,0)}
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3"}
 Pass{ ZWrite Off Cull Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase;
 CBUFFER_END
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float2 st:TEXCOORD0;float3 settings:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float id=a.uv.x*65, seed=a.uv.y;float rnd=frac(sin(floor(id)*43.29)*437.41);
 float t=_Phase.x;float age=frac(seed+t*(.25+rnd*.5));float fire=1-step(.25,abs(_Phase.z-4));float frost=step(9,_Phase.z);
 float ang=id*2.39996+age*(1.3+2*rnd);float r=.30+age*(.18+.57*rnd);
 float3 q=float3(cos(ang)*r,(age-.28)*(.61+.76*rnd),sin(ang)*r);
 if(frost>.5){q*=.80;q.y=.58-age*1.12;}
 if(_Phase.w>.5)q.y-=age*.64;
 float3 w=TransformObjectToWorld(q);float scale=length(TransformObjectToWorldDir(float3(1,0,0),false));
 float s=(.002+.007*rnd)*sin(age*3.1416)*scale;
 float2 st=a.p.xy;
 float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
 w+=right*(st.x*s)+up*(st.y*s*(fire>.5?2.15:1.3));
 o.p=TransformWorldToHClip(w);o.st=st;o.settings=float3(rnd,age,fire);return o;}
 half4 frag(V i):SV_Target{float age=i.settings.y;
 float r=dot(i.st,i.st);float a=saturate(1-r)*sin(age*3.14159)*_Phase.y;
 float3 col=i.settings.z>.5?lerp(float3(1,.18,.018),float3(1,.82,.48),1-age):float3(.60,.80,.92);
 return half4(col*a,a*.70);}
 ENDHLSL
 }} }

