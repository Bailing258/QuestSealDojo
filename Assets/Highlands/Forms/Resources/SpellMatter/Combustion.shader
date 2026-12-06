Shader "Dojo/Cached combustion"
{
 Properties {_Field("Combustion sequence",3D)="black"{} _Curl("Turbulence detail",2D)="gray"{} _Phase("Time, opacity, impact",Vector)=(0,1,0,0)}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent"}
 Pass {Cull Back ZWrite Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE3D(_Field);SAMPLER(sampler_Field);
 TEXTURE2D(_Curl);SAMPLER(sampler_Curl);
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase;
 CBUFFER_END
 struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID}; struct V{float4 p:SV_POSITION;float3 obj:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.obj=a.p.xyz;o.p=TransformObjectToHClip(a.p.xyz);return o;}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 eye=TransformWorldToObject(GetCameraPositionWS());float3 rd=normalize(i.obj-eye);
 float3 invDir=rcp(sign(rd)*max(abs(rd),1e-5)+1e-8);
 float3 ends=max((-.5-i.obj)*invDir,(.5-i.obj)*invDir);
 float dist=min(ends.x,min(ends.y,ends.z));
 float b=dot(i.obj,rd),c=dot(i.obj,i.obj)-.168*.168;
 float disc=b*b-c;float nearCore=-b-sqrt(max(0,disc));
 if(_Phase.z<.5 && disc>0 && nearCore>0)dist=min(dist,nearCore);
 float frame=(.5-.5*cos(_Phase.x*2.07))*14.998;
 float slice=floor(frame),blend=frac(frame); float ds=max(0,dist)/32;
 float3 p=i.obj+rd*ds*.5;float trans=1;float3 col=0;
 [loop] for(int j=0;j<32;j++){
 float3 uv=saturate(p+.5);float border=saturate((.5-max(abs(p.x),max(abs(p.y),abs(p.z))))*16);
 float3 tc=float3(uv.xy,(slice+clamp(uv.z,.008,.992))/16);
 half2 a=SAMPLE_TEXTURE3D_LOD(_Field,sampler_Field,tc,0).rg;
 half2 h=lerp(a,SAMPLE_TEXTURE3D_LOD(_Field,sampler_Field,tc+float3(0,0,.0625),0).rg,blend);
 float eddy=SAMPLE_TEXTURE2D_LOD(_Curl,sampler_Curl,p.xy*1.74+p.z*.57+float2(_Phase.x*.13,-_Phase.x*.26),0).g;
 float f=saturate(h.x+(.50-eddy)*.28)*smoothstep(.035,.155,h.x),sm=h.y*h.y;
 float hot=smoothstep(.055,.53,f);
 float fire=pow(saturate((f-.055)*1.74),1.58)*21*lerp(.96,1.16,_Phase.z);
 float extinction=(fire+sm*.72)*border*_Phase.y;
 float alpha=1-exp(-ds*extinction);
 float3 gas=lerp(float3(.42,.041,.006),float3(1.32,.83,.39),hot*hot);
 float3 soot=lerp(float3(.022,.028,.038),float3(.30,.10,.029),hot);
 col+=trans*alpha*lerp(soot,gas,fire/(fire+sm*.85+.001));
 trans*=1-alpha;p+=rd*ds;
 }
 return half4(col,1-trans);}
 ENDHLSL
 }} }

