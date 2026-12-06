Shader "Dojo/Relic secondary motion"{
 Properties{_Cast("Cast",Vector)=(7,0,0,1) _Piece("Piece",Vector)=(0,0,0,1)}
 SubShader {Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5"} Pass{Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Cast,_Piece;
 CBUFFER_END
 struct A{float4 p:POSITION;float4 s:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 p:SV_POSITION;half4 c:COLOR;float along:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 float3 arc(float phase,float a,float radius){return float3(cos(a+phase)*radius,sin(a+phase)*radius*.61,sin(a+phase+.34)*radius*.46);}
 float3 particle(float4 s,float u,out float width,out float visible,out float3 colour){
 float k=_Cast.x,t=_Cast.z,hit=step(1.5,_Cast.y),a=s.x*6.2831;float phase=frac(s.y+t*(.6+.53*s.z));
 float3 p=0;width=.005+.008*s.w;visible=1;colour=float3(.43,.39,.24);
 if(k==7){
 float age=max(0,t-.16*s.w);float q=hit>.5?age:phase;float radial=(.38+.45*s.z)*(hit>.5?1-exp(-q*3.9):.69);
 p=float3(cos(a)*radial,sin(a)*radial-.65*q*q,.05+.29*sin(q*2.4));p.y-=u*(.008+.036*q)*(.5+s.z);
 visible=hit>.5?smoothstep(0,.055,age)*(1-smoothstep(.58,1.12,age)):sin(3.14159*phase)*.52;
 colour=lerp(float3(.045,.045,.031),float3(.24,.211,.125),s.z);width*=.53;
 }else if(k==8){
 float age=frac(s.w+t*(.68+.45*s.y));float side=s.x<.5?-1:1;float span=.18+.64*s.y;
 p=float3(side*(span+.20*age),.11+(.22+.27*sin(t*5+s.z*2))*span+.30*age,-.18-.63*age);
 if(hit>.5)p+=float3(.15*smoothstep(.14,1.19,t),.47*smoothstep(.14,1.19,t),.07);
 p+=float3(.034*sin(age*7+a),.054*cos(age*6+a),-.10*u*(.4+s.y));
 visible=sin(phase*3.14159)*sin(age*3.14159);width*=.63;
 colour=lerp(float3(.48,.073,.019),float3(1.70,.90,.31),s.z);
 }else if(k==9){
 float qt=hit>.5?min(t,.34)+max(0,t-.97):t;float v=frac(s.w+qt*(1.6+.4*s.x));
 float thin=lerp(.021,.077,v);p=float3(cos(a)*thin*s.z,.28-v*.70-u*.018,sin(a)*thin*s.z);
 if(s.y>.69){float orbit=qt*.47+s.z*2;p=arc(orbit,a,.45+.23*s.x);p.y+=.39*(s.z-.5);p.z+=u*.019;}
 if(hit>.5){float a1=radians(12+180*smoothstep(.34,.97,t));p.xy=mul(float2x2(cos(a1),-sin(a1),sin(a1),cos(a1)),p.xy);}
 colour=lerp(float3(.40,.26,.09),float3(.94,.79,.45),s.x);width*=.43;visible=.86;
 }else if(k==10){
 float rad=.29+floor(s.y*3)*.23;float aa=a+t*(.76+s.y)+u*.12;
 p=arc(0,aa,rad);p.y+=cos(aa)*(.31-s.y*.60);colour=lerp(float3(.39,.50,.57),float3(1.0,.82,.47),s.x);
 width*=.32;visible=.26+.59*pow(.5+.5*cos(aa+t),3);
 }else if(k==11){
 float lag=floor(s.w*2.999)*.395+.15;float q=hit>.5?t-lag:phase-.23;float age=max(0,q);
 float r=(1-exp(-age*4))*(.36+.67*s.z);
 p=float3(cos(a)*r,sin(a)*r-.99*age*age,.04+.25*sin(age*3));p.y-=u*(.010+age*.08);
 visible=step(0,q)*(1-smoothstep(.32,.75,age))*(hit>.5?1:.35);colour=lerp(float3(.22,.16,.086),float3(1.14,.70,.27),s.z);width*=.53;
 if(hit>.5 && s.z>.70){
    float prog=smoothstep(.56,.94,t),tail=saturate(prog-(.06+.19*s.y)*u);
    p=lerp(float3(-.74,1.24,.32),float3(.24,-.28,.07),tail);
    p.xy+=float2(cos(a),sin(a))*(.018+.045*u);width*=.69;
    colour=lerp(float3(.33,.14,.05),float3(1.5,.66,.13),s.x);
    visible=smoothstep(.54,.63,t)*(1-smoothstep(.94,1.07,t))*sin(3.14159*(.02+.96*u));
 }
 }else{
 float sg=s.x<.5?1:-1;float at=sg>0?.035:.19;
 float age=max(0,t-at-s.y*.15);float sweep=smoothstep(0,.25,age);
 p=float3(sg*lerp(-.66,.59,sweep),lerp(.45,-.36,sweep),.09)+float3(cos(a)*age*.6,sin(a)*age*.50-age*age,.18*age);
 p+=float3(-sg*.13*u,.070*u,.00)*(1-smoothstep(.22,.60,age));
 visible=hit>.5?smoothstep(0,.035,age)*(1-smoothstep(.32,.68,age)):sin(phase*3.14159)*.63;
 if(hit<.5)p=arc(t*1.8+sg*u*.19,a,.37+.31*s.y);colour=sg>0?float3(.61,.81,.84):float3(.79,.76,.60);width*=.58;
 }
 if(_Cast.y<.5 && s.z<.11){float birth=frac(s.y+t*.71);p=float3(.09*cos(a+t)*sin(birth*3.14),.06*sin(a+t)*sin(birth*3.14),lerp(-.91,-.06,birth)-u*.032);visible=sin(3.14159*birth);}
 return p;}
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);float u=a.p.x,w,v;float3 c;
 float3 p=particle(a.s,u,w,v,c);float k=_Cast.x;float3 dir=(k==12?float3(1,-.55,.12):k==8?float3(0,0,1):k==10?float3(-sin(a.s.x*6.28),cos(a.s.x*6.28),.29):float3(0,1,.13));
 float3 eye=normalize(TransformWorldToObject(GetCameraPositionWS())-p);float3 right=normalize(cross(eye,dir)+float3(.0001,0,0));
 p+=right*a.p.y*w*(.13+.87*sin(3.14159*u))*v;o.p=TransformObjectToHClip(p);o.c=half4(c,v*_Cast.w);o.along=u;return o;}
 half4 frag(V i):SV_Target{return half4(i.c.rgb,i.c.a*(.33+.67*sin(3.14159*i.along)));}
 ENDHLSL
 }}}

