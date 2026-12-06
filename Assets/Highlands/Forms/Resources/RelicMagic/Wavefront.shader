Shader "Dojo/Relic pressure waves"{
 Properties{_Flow("Eddies",3D)="gray"{} _Cast("Cast",Vector)=(7,0,0,1) _Piece("Piece",Vector)=(0,0,0,1)}
 SubShader {Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3"} Pass{Cull Back ZWrite Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 TEXTURE3D(_Flow);SAMPLER(sampler_Flow);
 CBUFFER_START(UnityPerMaterial)
 float4 _Cast,_Piece;
 CBUFFER_END
 struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 p:SV_POSITION;float3 q:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.q=a.p.xyz;o.p=TransformObjectToHClip(a.p.xyz);return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float k=_Cast.x,t=_Cast.z,hit=step(1.5,_Cast.y),en=_Cast.w;
 float3 eye=TransformWorldToObject(GetCameraPositionWS()),ray=normalize(i.q-eye);
 float3 inv=rcp(ray+sign(ray)*.00001+.000001),far=max((.5-i.q)*inv,(-.5-i.q)*inv);
 float ds=max(0,min(far.x,min(far.y,far.z)))/22;
 float3 p=i.q+ds*.43*ray,col=0;float trans=1;
 if(k==9 || k==10 || k==11 || k==12){
  float3 nearest=i.q-ray*dot(i.q,ray);float r=length(nearest),band=0,tint=0;float2 shift=0;
  float3 screenDir=mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldDir(nearest+float3(.0001,0,0),false));float2 sdir=normalize(screenDir.xy+.00001);
  if(k==11){[unroll]for(int h=0;h<3;h++){
    float age=t-(.15+h*.395);float radius=.065+.62*max(0,age);
    float ring=exp(-abs(r-radius)*lerp(119,63,saturate(age)))*step(0,age)*(1-smoothstep(.39,.72,age));
    float moving=ring*(.64+.36*cos(atan2(nearest.y,nearest.x)*3+age*6));band+=moving;shift+=sdir*moving*.019/(1+h*.40);
   }band*=hit;tint=.12;
  }else if(k==9){
   float a=smoothstep(.09,.34,t)*(1-smoothstep(.96,1.35,t));float frost=exp(-abs(r-(.21+.068*a))*95);
   band=frost*a*hit*(.36+.43*abs(sdir.y));shift=sdir*.014*band;tint=.095;
  }else if(k==10){
   float pulse=hit*exp(-abs(t-.88)*6);float core=exp(-r*19);
   band=.60*core+.31*exp(-abs(r-.24-pulse*.11)*89)*pulse;shift=sdir*band*.010;tint=.32;
  }else{
   float swirl=.041*sin(nearest.x*14-t*5);float d0=abs(nearest.y+nearest.x*.65+swirl);
   float d1=abs(nearest.y-nearest.x*.70-swirl*.7);
   band=hit*(exp(-d0*89)*exp(-abs(t-.18)*7)+exp(-d1*95)*exp(-abs(t-.33)*8))*(1-smoothstep(.22,.43,r));
   shift=sdir*.023*band;tint=.23;
  }
  float2 uv=GetNormalizedScreenSpaceUV(i.p);float3 bg=SampleSceneColor(saturate(uv+shift*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1)));
  float3 light=(k==11 || k==9)?float3(.68,.56,.35):float3(.53,.73,.80);float alpha=saturate(band*en*.83);
  return half4((bg+light*tint)*alpha,alpha);
 }
 [loop]for(int j=0;j<22;j++){
  float3 uv=p*1.27+float3(-t*.17,-t*.31,_Piece.y*.23);float2 n=SAMPLE_TEXTURE3D_LOD(_Flow,sampler_Flow,uv,0).rg;
  float fine=SAMPLE_TEXTURE3D_LOD(_Flow,sampler_Flow,uv*2.83+float3(0,-t*.12,0),0).g;
  float edge=saturate((.5-max(max(abs(p.x),abs(p.y)),abs(p.z)))*18),density;float3 ink;
  if(k==8){
   float x=abs(p.x),stroke=sin(t*(hit>.5?7.9:4.3)-.4);float ridge=.00+x*(.25+.46*stroke)+.035*sin(16*x-t*3);
   float upper=abs(p.y-ridge-.125*(n.x-.5)-.053*(fine-.5));float wing=exp(-upper*43-abs(p.z+.08+(.18*x*x))*16)*smoothstep(.02,.11,x)*(1-smoothstep(.34,.49,x));
   float tail=exp(-abs(p.x+.045*sin(p.z*11-t*2.1))*21-abs(p.y+.04+.12*p.z)*20)*smoothstep(-.49,-.3,p.z)*(1-smoothstep(-.12,.04,p.z));
   density=(wing+.64*tail)*smoothstep(.54,1.10,n.x*.88+fine*.61)*(.54+.46*sin(53*x+fine*12)*sin(53*x+fine*12));ink=lerp(float3(.32,.054,.013),float3(1.42,.68,.18),saturate(fine*.65+n.x*.50));
  }else{
   float rad=length(p*float3(1.07,1.22,2.1));
   density=(1-smoothstep(.02,.44,rad))*saturate(n.x*.92+fine*.67-.52)*lerp(.12,exp(-max(0,t-.19)*3.7),hit);
   ink=lerp(float3(.10,.088,.05),float3(.39,.36,.23),fine);
  }
  float a=1-exp(-density*edge*ds*(k==8?5.9:4.9)*en);
  col+=trans*ink*a;trans*=1-a;p+=ray*ds;
 }
 return half4(col,1-trans);}
 ENDHLSL
 }}}

