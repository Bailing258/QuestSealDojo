Shader "Dojo/Field minerals and botanicals" {
 Properties { _Detail("Mineral grain",2D)="gray"{} _Stone("Rock relief",2D)="gray"{} _Sky("Courtyard",2D)="gray"{} _Field("Stage",Vector)=(1,0,0,1) _Part("Part",Vector)=(0,0,1,0) }
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+8"}
 Pass {Cull Off ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
 TEXTURE2D(_Stone);SAMPLER(sampler_Stone);TEXTURE2D(_Sky);SAMPLER(sampler_Sky);
 CBUFFER_START(UnityPerMaterial)
 float4 _Field,_Part;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 obj:TEXCOORD1;half3 n:TEXCOORD2;half3 orig:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float3 p=a.p.xyz,n=a.n;
 if(_Field.x==5 && _Part.x<9){float open=_Part.z;float height=smoothstep(-.48,.48,p.y);float s=lerp(.48,1.15,open)*height+1-height;
 p.xz*=s;p.y+=(1-open)*length(a.p.xz)*.47;o.orig=n;n.xz/=s;}
 o.w=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(n);o.obj=a.p.xyz;o.orig=a.n;return o;}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 q=i.obj,eye=GetWorldSpaceNormalizeViewDir(i.w),n=normalize(i.n);if(dot(eye,n)<0)n=-n;
 float3 axis=pow(abs(i.orig),4)+.001;axis/=dot(axis,float3(1,1,1));
 float scale=_Field.x==2?1.6:1.34;
 float3 detail=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,q.yz*scale).rgb*axis.x+
               SAMPLE_TEXTURE2D(_Stone,sampler_Stone,q.xz*scale+.12).rgb*axis.y+
               SAMPLE_TEXTURE2D(_Stone,sampler_Stone,q.xy*scale+.28).rgb*axis.z;
 float4 tex=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q.yz*.96).rgba*axis.x+
            SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q.xz*1.08+.2).rgba*axis.y+
            SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q.xy*.90-.2).rgba*axis.z;
 float3 grainTangent=normalize(cross(n,abs(n.y)>.94?float3(0,0,1):float3(0,1,0)));
 float mineral=(_Field.x==1 || _Field.x==4 || _Field.x==6);
 n=normalize(n+(grainTangent*(tex.g-.5)+cross(n,grainTangent)*(tex.b-.5))*lerp(.20,1.66,mineral));
 float g=lerp(detail.b,tex.r,.87);float3 key=normalize(float3(-.42,.76,-.52)),side=normalize(float3(.76,.30,.29));
 float3 refl=reflect(-eye,n);float2 skyuv=float2(atan2(refl.z,refl.x)*.15915+.5,acos(clamp(refl.y,-1,1))*.31831);
 float3 rad=exp2(5*SAMPLE_TEXTURE2D(_Sky,sampler_Sky,skyuv).rgb)-1;rad=rad/(1+rad);
 float facing=saturate(dot(eye,n)),rim=pow(1-facing,3);float sparkle=pow(saturate(dot(refl,key)),27);
 float diffuse=.25+.66*saturate(dot(n,key))+.16*saturate(dot(n,side));float kind=_Field.x;
 float3 albedo,emit=0;float spec=.15;
 if(kind==1 || kind==6){
  float bed=q.y*18+q.x*3.8+sin(q.z*9)*.48+(tex.r-.5)*3.7;
  float lam=exp(-abs(sin(bed))*(kind==1?13:21));float quartz=lam*smoothstep(.56,.88,sin(bed*.35)*.5+.5+g*.31);
  albedo=lerp(float3(.023,.028,.033),float3(.19,.184,.157),saturate(g*1.3+.16*sin(bed)));
  albedo=lerp(albedo,float3(.54,.49,.35),quartz*(.25+.35*tex.r));albedo*=lerp(.55,1.27,tex.r);albedo+=.074*tex.a;spec=.13+tex.a*.67+quartz*.20;
 }else if(kind==2){
  float rib=exp(-abs(q.y+.07*q.z)*29);float vane=sin(69*q.y+q.z*13+2*sin(q.z*4));
  albedo=lerp(float3(.073,.070,.023),float3(.39,.37,.15),saturate(.47+.25*q.y+g*.35+vane*.065));
  albedo+=float3(.10,.083,.033)*rib;emit=float3(.10,.095,.035)*pow(1-facing,2);spec=.26;
 }else if(kind==4){
  albedo=lerp(float3(.045,.042,.040),float3(.175,.116,.080),g);
  float seams=abs(sin(q.y*7.3+q.z*3+1.8*sin(q.x*5.4+g*1.8)))*.86+abs(sin(q.x*5-q.z*3))*.14;
  float heat=exp(-seams*18)*(.39+.61*g)*_Part.w;
  emit=lerp(float3(.75,.081,.009),float3(1.70,.57,.084),heat)*heat;spec=.52;
 }else{
  float h=saturate(q.y*1.12+.64);float inner=smoothstep(.70,.08,length(q.xz));
  albedo=lerp(float3(.095,.23,.205),float3(.66,.75,.66),h*.68+.25*g);
  albedo=lerp(albedo,float3(.59,.39,.14),inner*step(-.16,q.y)*.70);
  float fibre=pow(.5+.5*sin(atan2(q.z,q.x)*43+q.y*9+detail.r),12)*.13;
  emit=float3(.18,.225,.155)*(rim+h*.12)+fibre*h*.24;spec=.46;
  if(_Part.x>9){
   float pits=0;
   [unroll]for(int k=0;k<8;k++){float ang=2.39996*k;float2 off=q.xz-.72*sqrt(k/8.)*float2(cos(ang),sin(ang));pits=max(pits,exp(-dot(off,off)*53));}
   albedo=lerp(float3(.44,.30,.092),float3(.064,.057,.031),pits*smoothstep(.04,.32,q.y));
   albedo*=.65+.64*tex.r;spec=.31;emit=float3(.025,.017,.008);
  }
 }
 float3 col=albedo*diffuse*(.77+.32*g)+rad*spec*(.135+.58*rim)+sparkle*spec*.57+emit;
 return half4(col,1);}
 ENDHLSL
 }}}

