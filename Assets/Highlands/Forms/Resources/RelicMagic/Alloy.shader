Shader "Dojo/Articulated relics" {
 Properties{_Tooling("Grain",2D)="gray"{} _Sky("Courtyard",2D)="gray"{} _Cast("Cast",Vector)=(7,0,0,1) _Piece("Piece",Vector)=(0,0,0,1)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+12"} Pass{Cull Off ZWrite On
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Tooling);SAMPLER(sampler_Tooling);TEXTURE2D(_Sky);SAMPLER(sampler_Sky);
 CBUFFER_START(UnityPerMaterial)
 float4 _Cast,_Piece;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 obj:TEXCOORD1;half3 n:TEXCOORD2;float3 data:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
 float3 chainPath(float u){
 float t=_Cast.z,i=_Piece.x,a;
 if(_Cast.y>1.5){
 a=i*1.5708+.35+u*(1.56+.21*sin(i*2.1))+.19*sin(6*t+i)*exp(-3*t);
 float close=smoothstep(.24,.91,t);a+=.56*close*u;float radius=lerp(.86,.22-.12*close,u)+.055*sin(u*6.1+i)*sin(3.14*u);
 return float3(cos(a)*radius,sin(a)*radius*.80,.07+sin(3.14*u)*(.48-.24*close+.058*sin(i+t*3)));
 }
 if(_Cast.y>.5){a=i*2.094+u*5.7+t*4;float r=.12+.24*u;return float3(cos(a)*r,sin(a)*r,.17-u*1.72);}
 a=i*2.094+u*3.8+t*.82;float r=.36+.16*sin(3.14*u);
 return float3(cos(a)*r,(u-.5)*.84+.12*sin(a),sin(a)*r);
 }
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float3 p=a.p.xyz,n=a.n;float u=saturate((p.y+.076)/1.04);
 if(_Cast.x==7 && _Piece.z>.5){
 float3 path=chainPath(u),T=normalize(chainPath(min(1.01,u+.006))-chainPath(max(-.01,u-.006)));
 float3 X=normalize(cross(abs(T.z)>.91?float3(0,1,0):float3(0,0,1),T));float3 Z=cross(X,T);
 p=path+X*p.x+Z*p.z;n=normalize(X*n.x+T*n.y+Z*n.z);
 }
 o.obj=a.p.xyz;o.w=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(n);o.data=float3(a.uv.x,u,_Piece.z);return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float id=floor(i.data.x+.5),kind=_Cast.x,t=_Cast.z;float3 p=i.obj;
 if(kind==7 && _Cast.y>1.5 && i.data.z>.5)clip(t*3.8-_Piece.x*.092-i.data.y+.04);
 float transparency=_Cast.w*_Piece.w;if(transparency<.996)clip(transparency-frac(sin(dot(floor(p*118),float3(16.3,71.7,49.8)))*4327.43));
 float3 Vd=GetWorldSpaceNormalizeViewDir(i.w),N=normalize(i.n);if(dot(N,Vd)<0)N=-N;
 float2 uv=float2(p.x+p.z*.36,p.y-p.z*.59);
 float4 grain=SAMPLE_TEXTURE2D(_Tooling,sampler_Tooling,uv*1.13+.18),fine=SAMPLE_TEXTURE2D(_Tooling,sampler_Tooling,uv*3.9+.32);
 float g=grain.r;float3 T=normalize(cross(abs(N.y)>.94?float3(1,0,0):float3(0,1,0),N));
 N=normalize(N+((grain.g-.5)*T+(grain.b-.5)*cross(N,T))*(kind==7?.65:.32));
 float3 base=float3(.10,.107,.108);float metal=.82,rough=.42;float3 emission=0;
 if(id==1 || id==2){base=id==1?float3(.213,.119,.056):float3(.53,.332,.126);rough=id==1?.38:.265;
   float patina=smoothstep(.52,.80,g+.18*fine.r)*.55;base=lerp(base,float3(.058,.107,.094),patina);}
 if(kind==7 && (id==0 || id==1)){base=lerp(float3(.042,.052,.047),float3(.15,.135,.087),g);rough=.31;}
 if(id==3){base=float3(.050,.051,.055);rough=.46;}
 if(id==5){base=lerp(float3(.38,.218,.081),float3(.79,.64,.31),fine.r);rough=.78;metal=.13;}
 if(id==6 || id==7 || id==8){base=id==6?float3(.147,.023,.025):id==7?float3(.42,.096,.038):float3(.59,.269,.086);metal=id==8?.58:.26;rough=.36;
   float barbs=sin((p.x*97+abs(p.z)*54+p.y*41)+g*2);base*=.76+.18*fine.r+.12*barbs;
   float ember=smoothstep(.45,.94,abs(p.x)+abs(p.z)*.48)*(.21+.23*sin(t*8+p.x*7));
   emission+=float3(1.0,.24,.032)*max(0,ember)*lerp(.38,1,step(1.5,_Cast.y));}
 if(id==9){base=float3(.031,.125,.172);metal=.55;rough=.24;}
 if(id==10 || id==11){base=id==10?float3(.44,.49,.50):float3(.39,.58,.62);rough=id==10?.26:.20;metal=.80;}
 if(id==13){base=lerp(float3(.038,.038,.035),float3(.19,.10,.057),g);rough=.69;metal=.43;
    float vein=exp(-abs(fine.g-.48)*48)*smoothstep(.24,.86,g);emission+=float3(1.40,.33,.04)*vein*1.4;}
 if(id==12){base=float3(.79,.36,.065);emission+=float3(.81,.20,.033);}
 float nv=saturate(dot(N,Vd));float3 R=reflect(-Vd,N);
 float2 skyuv=float2(atan2(R.z,R.x)*.159155+.5,acos(clamp(R.y,-1,1))*.31831);
 float3 sky=exp2(5*SAMPLE_TEXTURE2D(_Sky,sampler_Sky,skyuv).rgb)-1;sky=sky/(1+.68*sky);
 float3 key=normalize(float3(-.53,.68,-.51)),warm=normalize(float3(.32,.23,-.91)),edge=normalize(float3(.73,.62,.27));
 float broad=pow(saturate(dot(R,key)),lerp(26,6,rough)),strip=pow(saturate(dot(R,edge)),lerp(82,14,rough));
 float brass=pow(saturate(dot(R,warm)),lerp(42,11,rough));
 float3 reflection=sky*(.23+.26*metal)+float3(.72,.77,.80)*broad+float3(.76,.63,.44)*strip+float3(.51,.32,.15)*brass;
 float3 f0=lerp(float3(.04,.04,.04),base,metal);
 float3 body=base*(.18+.60*saturate(dot(N,key))+.20*saturate(dot(N,edge)))*(.74+.47*g);
 float3 col=body+reflection*(f0+(1-f0)*pow(1-nv,4))*(.79+.26*fine.r)+emission;
 return half4(col,1);}
 ENDHLSL
 }}}

