Shader "Dojo/Stone strike fragments"
{
 Properties {_Contact("Seconds, material, seed, scale",Vector)=(0,1,0,1) _FloorY("Ground",Float)=-100}
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent"}
 Pass {Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Contact;float _FloorY;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float4 motion:TEXCOORD0;float4 info:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 ws:TEXCOORD0;half3 n:TEXCOORD1;float4 data:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){
 V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float time=_Contact.x;float seed=a.info.x;float kind=_Contact.y;float t=max(0,time-a.motion.w);
 float3 ws,N;float alpha=1;
  float a0=(_Contact.z-.5)*.8;float s,c;sincos(a0,s,c);
  float3 vel=a.motion.xyz;vel.xy=mul(float2x2(c,-s,s,c),vel.xy);
  float3 velocity=TransformObjectToWorldDir(vel,false)*_Contact.w;
  float age=saturate(t/a.info.y);
  float drag=lerp(1.1,4.6,a.info.z);
  float advance=(1-exp(-t*drag))/drag;
  float3 start=float3(vel.x*.063,vel.y*.050,.009+seed*.012);
  float3 center=TransformObjectToWorld(start)+velocity*advance;
  center.y-=.5*lerp(9.1,3.6,kind==1?a.info.z:0)*t*t;
  if(center.y<_FloorY+.006)center.y=_FloorY+.006+min(.08,(_FloorY-center.y)*.14);
  float3 local=a.p.xyz;
  float ang=t*(seed*11+1.6);sincos(ang,s,c);local.xz=mul(float2x2(c,-s,s,c),local.xz);
  float3 nn=a.n;nn.xz=mul(float2x2(c,-s,s,c),nn.xz);
  ws=center+TransformObjectToWorldDir(local,false)*(1-smoothstep(.62,1,age))*
            _Contact.w*step(a.motion.w,time);
  N=TransformObjectToWorldNormal(nn);
  alpha=(1-smoothstep(.64,1,age))*step(a.motion.w,time);
 o.ws=ws;o.n=N;o.p=TransformWorldToHClip(ws);
 o.data=float4(alpha,seed,a.info.z,0);return o;}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float kind=_Contact.y,t=_Contact.x;half3 N=normalize(i.n);
 half3 Vd=GetWorldSpaceNormalizeViewDir(i.ws);if(dot(N,Vd)<0)N=-N;
 half rim=pow(1-saturate(dot(N,Vd)),3.4);
 half3 key=normalize(half3(-.43,.68,-.58));
 float glint=pow(saturate(dot(reflect(-Vd,N),key)),20);
 float side=.18+.82*saturate(dot(N,key));
 half a=i.data.x;
 if(kind==1 || kind==3){
   float hot=exp(-t*(kind==1?4.7:12))*(.40+.60*i.data.y);
   half3 base=half3(.105,.090,.073)*side;
   half3 col=base+lerp(half3(.89,.15,.012),half3(1.35,.91,.44),saturate(hot*1.24))*hot*(i.data.z>.5?1.4:.54);
   if(kind==3)col=lerp(base,half3(.89,.84,.65),hot);
   return half4(col,a);
 }
 float ice=kind==2;
 half2 uv=GetNormalizedScreenSpaceUV(i.p);
 float2 bend=mul((float3x3)UNITY_MATRIX_V,N).xy*.004*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
 half3 scene=SampleSceneColor(clamp(uv+bend,.001,.999));
 half3 col=scene*lerp(half3(.96,.98,.99),half3(.73,.88,.93),ice);
 if(ice<.5){
   half3 reflected=reflect(-Vd,N);
   float softbox=pow(saturate(dot(reflected,normalize(half3(-.58,.48,-.57)))),5);
   float strip=pow(saturate(dot(reflected,normalize(half3(.31,.57,-.76)))),24);
   col+=half3(.14,.165,.18)*softbox+half3(.40,.45,.46)*strip;
 }
 float sky=saturate(N.y*.65+.35);
 col+=half3(.15,.205,.23)*(rim*.80+sky*lerp(.11,.36,ice));
 col+=half3(.82,.90,.94)*glint+half3(.22,.31,.34)*ice*i.data.y*.24;
 return half4(col,a*(ice>.5?.89:.89));}
 ENDHLSL
 }} }

