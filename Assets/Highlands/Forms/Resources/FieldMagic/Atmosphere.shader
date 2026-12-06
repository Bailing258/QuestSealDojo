Shader "Dojo/Field pressure, dust and gravity" {
 Properties{_Sand("Dust simulation",3D)="black"{} _Eddies("Eddies",3D)="gray"{} _Field("Stage",Vector)=(1,0,0,1) _Part("Part",Vector)=(0,0,1,0)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5"} Pass {Cull Back ZWrite Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 TEXTURE3D(_Sand);SAMPLER(sampler_Sand);
 TEXTURE3D(_Eddies);SAMPLER(sampler_Eddies);
 CBUFFER_START(UnityPerMaterial)
 float4 _Field,_Part;
 CBUFFER_END
 struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 q:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.q=a.p.xyz;o.p=TransformObjectToHClip(a.p.xyz);return o;}
 float2 noise3(float3 p){return SAMPLE_TEXTURE3D_LOD(_Eddies,sampler_Eddies,p,0).rg;}
 float3 dustTile(float f){return float3(fmod(f,4),fmod(floor(f/4),3),floor(f/12));}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 origin=TransformWorldToObject(GetCameraPositionWS()),rd=normalize(i.q-origin);
 float3 inv=rcp(rd+sign(rd)*.00001+.0000001);
 float3 farDist=max((.5-i.q)*inv,(-.5-i.q)*inv);float span=max(0,min(farDist.x,min(farDist.y,farDist.z)));
 float kind=_Field.x,t=_Field.z,hit=step(1.5,_Field.y),env=_Field.w;float2 screen=GetNormalizedScreenSpaceUV(i.p);
 float3 closest=i.q-rd*dot(i.q,rd);float dist=length(closest);
 if(kind==6){
  float phase=hit>0?env:1;
  float radius=.16*phase;float mask=1-smoothstep(radius*.80,radius*1.06,dist);
  float window=1-smoothstep(.24,.46,dist);float bend=window*(.003+.015*radius/max(.045,dist));
  float3 wsDir=TransformObjectToWorldDir(closest,false);float2 offset=mul((float3x3)UNITY_MATRIX_V,normalize(wsDir+.00001)).xy;
  float3 bg=SampleSceneColor(saturate(screen+offset*bend));float photon=exp(-abs(dist-radius*1.10)*149);
  float3 axis=normalize(float3(-.27,.72,.51));float den=dot(rd,axis);
  float offsetDisk=-dot(i.q,axis)/(abs(den)<.001?.001:den);
  float3 p=i.q+rd*offsetDisk;float diskR=length(p);
  float n=noise3(p*2.1+float3(t*.27,0,0)).x;
  float bands=exp(-abs(diskR-(.232+.011*sin(atan2(p.z,p.x)*4+t*1.2)))*23);
  float ring=bands*smoothstep(.16,.215,diskR)*(1-smoothstep(.27,.44,diskR))*saturate(n*.95+.10)*(.72+.28*sin(195*diskR+1.6*n))*step(0,offsetDisk)*step(offsetDisk,span);
  float occlude=1-mask*step(-dot(i.q,rd),offsetDisk);
  float3 acc=lerp(float3(.23,.092,.025),float3(1.35,.86,.43),saturate(n+.32*photon))*ring*occlude;
  float3 col=lerp(bg,float3(.006,.007,.010),mask*.994)+acc*.98+float3(.26,.32,.37)*photon*(.22+.45*n);
  float a=env*saturate(window*(.46+.51*mask)+ring*.82+photon*.45);return half4(col*a,a);
 }
 float sampleFrame=(.5-.5*cos(t*2.1))*22.996;
 float3 tile0=dustTile(floor(sampleFrame)),tile1=dustTile(floor(sampleFrame)+1);
 int steps=28;float ds=span/steps;float3 pos=i.q+rd*ds*.50;float transmit=1;float3 color=0;
 [loop]for(int stepNo=0;stepNo<28;stepNo++){
  float3 p=pos;float3 drift=float3(-.063*t,.09*t,.054*t+_Part.y*.17);
  float2 n=noise3(p*1.07+drift);float small=noise3(p*3.4+drift*1.7).g;
  float edge=saturate((.50-max(max(abs(p.x),abs(p.y)),abs(p.z)))*18);
  float density=0;float3 tint=0;
  if(kind==3){
    float height=p.y+.50;float2 tilt=float2(.14*sin(height*5.2-t*.91)+.045*(height-.5),.072*cos(height*6+t*.87));
    float2 cyl=p.xz-tilt;float theta=atan2(cyl.y,cyl.x);float radius=length(cyl);
    float3 coord=clamp(float3(cyl.x,p.y,cyl.y)+.5,.5/48,1-.5/48);
    float2 dust=lerp(SAMPLE_TEXTURE3D_LOD(_Sand,sampler_Sand,(tile0+coord)/float3(4,3,2),0).rg,
                     SAMPLE_TEXTURE3D_LOD(_Sand,sampler_Sand,(tile1+coord)/float3(4,3,2),0).rg,frac(sampleFrame));
    float rr=.065+.235*height+.024*sin(height*10+t*.95);
    float phase=theta*2.0-height*12.4+t*4.3+1.06*(n.x-.5);
    float twist=pow(saturate(.5+.5*cos(phase)),4.7);
    float flank=pow(saturate(.5+.5*cos(theta*3.0-height*17.6+t*4.9+.8*small)),8);
    float loose=exp(-abs(radius-rr-.045*(n.x-.5))*24)*flank*.26;
    float curl=dust.r*dust.r*(.12+1.74*twist)+loose;
    density=curl*(.55+.80*small)*smoothstep(.015,.11,height)*(1-smoothstep(.86,.99,height))*lerp(1,exp(-max(0,t-.61)*1.95),hit);
    tint=lerp(float3(.10,.070,.042),float3(.52,.405,.245),dust.g)*(.83+.24*n.x);
  }else if(kind==2){
    float arc=p.y+1.24*p.x*p.x-.11+.055*sin(p.z*11-t*5+p.x*7)+.063*(n.x-.5);
    float fil=exp(-abs(arc)*71)*exp(-abs(p.z+.14*sin(7*p.x+t*4))*8.5);
    float curl=p.y+.82*p.x*p.x+.074-.080*sin(p.x*5.3+t*5)+.045*(n.y-.5);
    float lip=.57*exp(-abs(curl)*84)*exp(-abs(p.z-.15*p.x)*11)*(.68+.32*sin(7*p.x+t*4));
    float traveling=lerp(1,.36+.75*exp(-abs(p.x+.31-min(t,.55)*1.63)*4.3),hit);
    density=(fil+lip)*(.21+1.22*small)*(1-smoothstep(.27,.5,abs(p.x)))*traveling*lerp(1,exp(-t*2.6),hit);
    tint=lerp(float3(.23,.35,.32),float3(.70,.77,.67),n.x);
  }else if(kind==5){
    float r=length(p.xz-float2(.035*sin(t*2+p.y*9),.031*cos(p.y*12)));
    density=exp(-r*(hit>0?22:14))*(.23+.65*small)*smoothstep(-.30,-.08,p.y)*(1-smoothstep(.23,.48,p.y));
    tint=float3(.57,.67,.43)*(.45+.80*n.x);
  }else{
    float3 q=p;q.x-=(n.x-.5)*.22;q.y-=(n.y-.5)*.18;
    float rad=length(q*float3(1.2,1.02,1.6));float flock=(hit>0?(1-smoothstep(.08,.46,rad)):(1-smoothstep(.03,.29,rad)));
    density=flock*pow(saturate(n.x*.92+small*.65-.36),1.50)*(hit>0?exp(-max(0,t-.11)*2.7):kind==4?.48:.17);
    if(kind==4){float glow=hit>0?saturate(1-t*2.8)+.50*exp(-abs(t-.38)*12):.49;
        tint=lerp(float3(.135,.105,.089),float3(1.10,.46,.105),glow*(.35+.65*n.y));}
    else tint=lerp(float3(.14,.133,.114),float3(.51,.47,.37),n.y);
  }
  float a=1-exp(-density*edge*ds*(kind==3?5.8:kind==2?9:kind==5?2.0:6.7)*env);
  color+=transmit*tint*a;transmit*=1-a;pos+=rd*ds;
 }
 float alpha=1-transmit;
 if(kind==2){float2 bend=mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldDir(float3(.82,.34,.03))).xy*.019*alpha;
   color=lerp(color,SampleSceneColor(saturate(screen+bend))*alpha,.49);}
 return half4(color,alpha);}
 ENDHLSL
 }}}

