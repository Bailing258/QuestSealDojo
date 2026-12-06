Shader "Dojo/Contact vapour"
{
 Properties {_Gas("Wall collision gas",3D)="black"{} _Contact("Seconds, kind, seed, scale",Vector)=(0,1,0,1)}
 SubShader {Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1"}
 Pass {Cull Back ZWrite Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE3D(_Gas);SAMPLER(sampler_Gas);
 CBUFFER_START(UnityPerMaterial)
 float4 _Contact;
 CBUFFER_END
 struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 loc:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.loc=a.p.xyz;o.p=TransformObjectToHClip(a.p.xyz);return o;}
 float3 FrameTile(float f) {return float3(fmod(f,3),fmod(floor(f/3),3),floor(f/9));}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float t=_Contact.x;
 float3 eye=TransformWorldToObject(GetCameraPositionWS());float3 ray=normalize(i.loc-eye);
 float3 inv=rcp(sign(ray)*max(abs(ray),.0001)+.000001);
 float3 far=max((-.5-i.loc)*inv,(.5-i.loc)*inv);
 float ds=max(0,min(far.x,min(far.y,far.z)))/32;
 float3 pos=i.loc+ray*ds*.42,col=0;float trans=1;
 float frame=min(34.99,t*31+1);float phase=frac(frame);float slab=floor(frame);
 float3 tileA=FrameTile(slab),tileB=FrameTile(slab+1);
 [loop]for(int k=0;k<32;k++){
 float3 uv=pos+.5;float3 border=.5/float3(48,64,40);
 float3 local=clamp(uv,border,1-border),cells=float3(3,3,4);
 float3 tc=(tileA+local)/cells;
 float2 v=lerp(SAMPLE_TEXTURE3D_LOD(_Gas,sampler_Gas,tc,0).rg,
               SAMPLE_TEXTURE3D_LOD(_Gas,sampler_Gas,(tileB+local)/cells,0).rg,phase);
 float heat=v.x*v.x,sm=v.y*v.y;
 float fire=smoothstep(.025,.54,heat)*exp(-t*3.45);
 float density=sm*2.45+fire*11;
 float a=1-exp(-density*ds*1.55);
 float3 soot=lerp(float3(.048,.046,.041),float3(.23,.215,.189),saturate(uv.y*.80+v.y*.31));
 float3 flame=lerp(float3(.85,.15,.014),float3(1.65,.95,.42),smoothstep(.09,.65,heat));
 col+=trans*a*lerp(soot,flame,saturate(fire*1.75));trans*=1-a;pos+=ds*ray;
 }
 float fade=1-smoothstep(.83,1.17,t);
 return half4(col*fade,(1-trans)*fade);}
 ENDHLSL
 }} }

