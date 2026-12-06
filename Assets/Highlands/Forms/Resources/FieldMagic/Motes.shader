Shader "Dojo/Field grit and pollen" {
 Properties { _Field("Stage",Vector)=(1,0,0,1) _Part("Part",Vector)=(0,0,1,0) }
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4"} Pass {ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Field,_Part;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float4 attr:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;half4 c:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){
 V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float4 s=a.attr;float k=_Field.x,t=_Field.z,hit=step(1.5,_Field.y);float angle=s.x*6.283,rad=.13+.68*sqrt(s.y),size=.006+.014*pow(s.z,3);
 float3 p=0;float visible=1;float3 col;
 if(k==1){col=lerp(float3(.13,.134,.118),float3(.56,.51,.37),s.w);}
 else if(k==2){col=lerp(float3(.23,.24,.152),float3(.66,.69,.46),s.w);}
 else if(k==3){col=lerp(float3(.29,.19,.099),float3(.81,.66,.38),s.w);size=.004+.008*pow(s.z,2);}
 else if(k==4){col=lerp(float3(.33,.105,.024),float3(1.57,.76,.21),s.w);}
 else if(k==5){col=lerp(float3(.39,.52,.38),float3(1.12,1,.58),s.w);size*=.74;}
 else {col=lerp(float3(.14,.15,.17),float3(.79,.59,.35),s.w);}
 if(hit<.5){
  float phase=frac(s.w+t*(k==6?.40:.31));
  if(k==3){angle+=t*5.8+s.y*8;rad=.09+.58*s.y+.084*sin(angle*3);p=float3(cos(angle)*rad,(s.y-.5)*1.58,sin(angle)*rad);}
  else if(k==2){angle+=t*5; p=float3((s.y-.5)*1.66,.25-(s.y-.5)*(s.y-.5)*1.7+.12*sin(angle),.27*cos(angle));}
  else if(k==5){p=float3(cos(angle+t*.7)*(.16+.47*s.y),-.10+phase*1.52,sin(angle+t*.7)*(.16+.47*s.y));visible=sin(phase*3.14159);}
  else if(k==6){angle+=t*(.95+1.1*phase)+phase*4;rad=.13+.82*(1-phase);p=float3(cos(angle)*rad,.19*sin(angle)*rad+.055*(s.y-.5),sin(angle)*rad*.65);visible=sin(phase*3.14159);}
  else if(k==4){p=float3(cos(angle)*(.11+.27*s.y),sin(angle)*(.11+.27*s.y),-.17-phase*1.48);visible=sin(phase*3.14159);}
  else {angle+=t*.41;p=float3(cos(angle)*rad*.84,(s.z-.5)*1.22,sin(angle)*rad*.64);}
  if(_Field.y<.5 && s.x<.16){
   float into=frac(t*(.65+.22*s.y)+s.w);float tight=sin(3.14159*into);
   p=float3(sin(angle+t*4)*.10*tight,cos(angle-t*3)*.12*tight,lerp(-1.17,-.12,into));
   size*=.70;visible=tight;
  }
 }else{
  float lag=k==4?floor(s.w*2.999)*.19+.12:s.w*.095;
  float age=max(0,t-lag);
  if(k==1 || k==4){
   float speed=(k==1?.70:1.07)+s.y*1.36;
   float advance=(1-exp(-age*2.6))*.385;
   float3 start=k==4?float3(s.w<.333?0:s.w<.666?-.19:.20,s.w<.333?0:s.w<.666?.15:-.12,0):float3((s.w-.5)*.30,.14*(s.w-.5),0);
   p=start+float3(cos(angle)*speed,sin(angle)*speed+.43,.30+s.z)*advance;p.y-=2.5*age*age;
   visible=step(lag,t)*(1-smoothstep(.30+.18*s.z,.72+.20*s.z,age));size*=k==1?.78:.49;
   if(k==4)col*=.3+.72*exp(-age*4);
  }else if(k==2){
   p=float3(-.21+s.z*.26+age*(.45+1.33*s.y),sin(angle+age*9)*(.025+age*.19)-.54*age*age,(.12+.27*s.y)*sin(age*3.4));
   visible=step(lag,t)*(1-smoothstep(.37,.94,age));size*=.47;
  }else if(k==3){
   float y=frac(s.w+t*(.29+.12*s.z));float rr=.045+.35*y+.053*sin(angle*3+y*10+t);
   angle+=t*5.8+y*6.4;p=float3(cos(angle)*rr+.09*sin(y*5.2-t*.91)+.075*t,y*.94-.44-.29*t*t,sin(angle)*rr*.59+.15);
   visible=sin(y*3.14159)*(1-smoothstep(.57,1.46,t));size*=.83;
  }else if(k==5){
   float age2=max(0,t-.15-s.w*.38);float rr=(.11+.19*s.y)*min(1,age2*4);
   p=float3(cos(angle+age2*1.3)*rr,.03+age2*(.17+.37*s.z),.17+sin(angle+age2*1.3)*rr*.63);
   visible=smoothstep(0,.12,age2)*(1-smoothstep(1.0,1.73,age2));size*=.44;
  }else{
   float u=saturate(t/(.48+.75*s.z));angle+=u*(3.6+s.w*3);float rr=(1-u)*(.22+.48*s.y);
   p=float3(cos(angle)*rr,sin(angle)*rr*.47+.05*(1-u)*(s.z-.5),.105+sin(angle)*rr*.32);
   visible=sin(min(.99,u+.10)*3.14159)*(1-step(.995,u));size*=.52;
  }
 }
 float3 vertex=p+a.p.xyz*size*visible;
 o.p=TransformObjectToHClip(vertex);
 float light=.53+.47*saturate(dot(TransformObjectToWorldNormal(a.n),normalize(float3(-.38,.72,-.57))));
 o.c=half4(col*light,saturate(visible*_Field.w));return o;}
 half4 frag(V i):SV_Target{return i.c;}
 ENDHLSL
 }}}

