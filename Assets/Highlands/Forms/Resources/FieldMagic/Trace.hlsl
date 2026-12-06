#ifndef DOJO_FIELD_TRACE
#define DOJO_FIELD_TRACE
TEXTURE2D(_FieldMarkMap);SAMPLER(sampler_FieldMarkMap);
TEXTURE2D(_RelicMarks);TEXTURE2D(_TidalMarks);
float4 _FieldPositions[4],_FieldNormals[4];int _FieldTraceCount;
void FieldContact(float3 world,float3 normal,float3 relief,inout half3 albedo,inout float roughness,inout float3 emission)
{
 [loop]for(int i=0;i<_FieldTraceCount;i++){
 float4 at=_FieldPositions[i],plane=_FieldNormals[i];float age=_Time.y-plane.w;
 float3 delta=world-at.xyz;if(age<0 || age>4 || dot(delta,delta)>1.02)continue;
 float3 n=plane.xyz;float depth=abs(dot(delta,n));
 float bind=(1-smoothstep(.035,.16,depth))*smoothstep(.04,.58,dot(normal,n));if(bind<.015)continue;
 float3 up=abs(n.y)>.96?float3(0,0,1):float3(0,1,0);
 float3 side=normalize(cross(up,n));up=cross(n,side);
 float2 q=float2(dot(delta,side),dot(delta,up))/.72;
 if(max(abs(q.x),abs(q.y))>.98)continue;
 int k=(int)at.w;int idx=k>=13?k-13:k>=7?k-7:k-1;float2 tile=float2(fmod(idx,3),1-floor(idx/3.0));
 float2 uv=(tile+.5+q*.495)/float2(3,2);float3 mark=k>=13?SAMPLE_TEXTURE2D_LOD(_TidalMarks,sampler_FieldMarkMap,uv,0).rgb:k>=7?SAMPLE_TEXTURE2D(_RelicMarks,sampler_FieldMarkMap,uv).rgb:SAMPLE_TEXTURE2D(_FieldMarkMap,sampler_FieldMarkMap,uv).rgb;
 float reach=k==17?age*3.9:k==18?age*1.35:k==16?age*1.05:k==4?age*1.85:k==5?age*1.40:age*4.3;
 float a=bind*smoothstep(mark.b-.04,mark.b+.05,reach)*(1-smoothstep(2.42,4,age));
 float grain=saturate(.28+relief.b);
 if(k==13){albedo*=1-.47*mark.r*a;emission+=float3(.34,.37,.63)*mark.g*a*exp(-age*2.2);}
 else if(k==14){float beat=exp(-abs(age-.10-length(q)*.48)*11);emission+=float3(.068,.102,.116)*mark.g*bind*beat;roughness=lerp(roughness,.28,mark.r*a*.38);}
 else if(k==15){albedo*=1-.85*mark.r*a;emission+=float3(.65,.14,.026)*mark.g*a*exp(-age*2.4);}
 else if(k==16){albedo*=1-.46*mark.r*a;roughness=lerp(roughness,.13,mark.r*a);emission+=float3(.043,.080,.078)*mark.g*a*grain;}
 else if(k==17){
  a*=smoothstep(0,.095,age);
  albedo*=1-.83*mark.r*a;
  float heat=smoothstep(0,.065,age)*(1-smoothstep(.39,.93,age));
  float2 dist=q*float2(1.12,.91)-float2(.018,.038);
  float spill=heat*bind*exp(-dot(dist,dist)*16)*(.87+.09*sin(19*age)+.04*sin(37*age));
  emission+=float3(.32,.123,.037)*spill*(.39+.61*grain)*(albedo+.17);
  emission+=float3(.71,.148,.031)*mark.g*a*(.49+.43*grain)*exp(-max(0,age-.10)*2.6);
 }
 else if(k==18){albedo=lerp(albedo,float3(.49,.61,.64),a*mark.r*(.39+.17*grain));emission+=float3(.041,.065,.086)*mark.g*a;roughness=lerp(roughness,.36,mark.r*a);}
 else if(k==7){albedo=lerp(albedo,float3(.053,.059,.035),a*mark.r*.81);roughness=lerp(roughness,.22,a*mark.r);emission+=float3(.058,.067,.040)*mark.g*a;}
 else if(k==8){albedo*=1-a*mark.r*.77;emission+=float3(1.24,.25,.026)*mark.g*a*exp(-age*2.4);}
 else if(k==9){albedo=lerp(albedo,float3(.43,.31,.14),mark.r*a*.75);emission+=float3(.18,.108,.035)*mark.g*a;}
 else if(k==10){albedo*=1-.49*a*mark.r;emission+=float3(.21,.37,.53)*mark.g*a*exp(-age*1.2);}
 else if(k==11){float rad=length(q);float pulse=0;[unroll]for(int b=0;b<3;b++){float dt=age-(.15+.395*b);pulse+=exp(-abs(rad-dt*1.70)*31)*step(0,dt)*exp(-max(0,dt)*2.4);}albedo=lerp(albedo,albedo*1.48+.017,bind*grain*saturate(pulse)*mark.r);emission+=float3(.61,.23,.066)*mark.g*a*exp(-age*2.2);}
 else if(k==12){albedo*=1-a*mark.r*.84;emission+=float3(.40,.57,.71)*mark.g*a*exp(-age*1.75);}
 else if(k==1){albedo*=1-mark.r*a*.83;emission+=float3(.077,.068,.050)*mark.g*grain*a;}
 else if(k==2){albedo=lerp(albedo,albedo*1.63+.033,mark.r*a*grain);emission+=float3(.034,.044,.035)*mark.g*a;}
 else if(k==3){albedo=lerp(albedo,float3(.40,.285,.14),mark.r*a*(.51+.34*grain));emission+=float3(.054,.036,.017)*a*mark.g;roughness=lerp(roughness,.92,mark.r*a);}
 else if(k==4){
  albedo*=1-mark.r*a*.84;float heat=exp(-max(0,age-mark.b*.54)*5.1);
  emission+=float3(1.07,.29,.039)*mark.g*a*heat;
  [unroll]for(int m=0;m<3;m++){
   float2 at2=m==0?float2(0,0):m==1?float2(-.27,.20):float2(.28,-.17);
   float beat=age-(.15+.19*m);float2 move=q-at2;
   float energy=exp(-max(0,beat)*14)*smoothstep(-.055,.012,beat)/(1+dot(move,move)*28);
   emission+=float3(.29,.104,.031)*energy*bind*(.40+.70*grain);
  }
 }
 else if(k==5){emission+=float3(.142,.169,.099)*mark.g*a*grain;albedo=lerp(albedo,float3(.34,.40,.31),mark.r*a*.56);}
 else {albedo*=1-mark.r*a*.78;emission+=float3(.061,.074,.10)*mark.g*a*exp(-age*2.3);}
 }}
#endif

