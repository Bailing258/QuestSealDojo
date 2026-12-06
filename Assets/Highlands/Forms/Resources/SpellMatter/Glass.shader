Shader "Dojo/Glacial and liquid optics"
{
 Properties {_Frost("Ice inclusions and grain",2D)="gray"{} _Radiance("Courtyard radiance",2D)="black"{} _Phase("Time, strength, solid",Vector)=(0,1,0,0)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-9" "RenderType"="Transparent"}
 Pass {ZWrite On Cull Back Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 TEXTURE2D(_Frost);SAMPLER(sampler_Frost);
 TEXTURE2D(_Radiance);SAMPLER(sampler_Radiance);
 float3 capture(float3 dir){
 float2 uv=float2(atan2(dir.z,dir.x)*.15915494+.5,acos(clamp(dir.y,-1,1))*.31830989);
 float3 e=exp2(5*SAMPLE_TEXTURE2D(_Radiance,sampler_Radiance,uv).rgb)-1;
 return e/(1+e*.53);
 }
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 obj:TEXCOORD1;half3 n:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);float3 p=a.p.xyz;
 if(_Phase.z<.5){float t=_Phase.x;float k=p.y*.9+.55;float s,c;sincos(.28*sin(t*2.2+p.y*2.8),s,c);p.xz=mul(float2x2(c,-s,s,c),p.xz);p+=a.n*(.005*sin(dot(p,float3(5,3,-4))+t*4)+.003*cos(p.z*11-t*2));p.y+=.07*sin(t*2.4+p.x*4)*k;}
 o.obj=p;o.w=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);return o;}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float ice=_Phase.z;float t=_Phase.x;float3 p=i.obj;
 float2 materialUV=float2(p.x+p.z*.44,p.y-p.z*.31);
 float4 grain=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,materialUV*1.3+.24);
 float3 Vd=GetWorldSpaceNormalizeViewDir(i.w);float3 N=normalize(i.n);
 if(ice<.5){float3 basis=abs(N.y)<.9?float3(0,1,0):float3(0,0,1);float3 U=normalize(cross(basis,N));N=normalize(N+.042*(U*sin(dot(p,float3(6,3,4))+t*3)+cross(N,U)*cos(dot(p,float3(-2,5,7))-t*3)));}
 else {
 float3 faceN=normalize(cross(ddy(i.w),ddx(i.w)));
 if(dot(faceN,N)<0)faceN=-faceN;
 N=normalize(lerp(N,faceN,.92)+(grain.rgb-.5)*float3(.038,.038,.014));
 }
 float facing=saturate(abs(dot(N,Vd)));float3 R=reflect(-Vd,N);
 float2 bend=mul((float3x3)UNITY_MATRIX_V,N).xy;
 float2 uv=GetNormalizedScreenSpaceUV(i.p);
 float2 shift=bend*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1)*(.017+.032*facing);
 float3 env=SampleSceneColor(clamp(uv-shift,.001,.999));
 float thickness=.25+.7*facing;
 float3 col=env*exp(-lerp(float3(.48,.12,.08),float3(1.9,.51,.29),ice)*thickness);
 float3 sky=capture(R);
 float3 refr=refract(-Vd,N,ice>.5?.763:.751);
 float3 inner=capture(normalize(refr+.035))*float3(.44,.59,.64);
 col=lerp(col,inner,ice>.5?.50:.11);
 float fres=.050+.90*pow(1-facing,3.8);
 float arch=smoothstep(-.16,.17,R.y)*(.25+.75*smoothstep(-.85,.64,dot(R,float3(-.67,.28,-.68))));
 float strip=exp(-abs(dot(R,normalize(float3(.52,.32,.79)))-.23)*27)*smoothstep(-.3,.4,R.y);
 col=lerp(col,sky*(ice>.5?.90:1.0)+float3(.02,.04,.065)*arch,fres);
 col+=strip*float3(.44,.63,.71)*(.28+.49*fres);
 col+=float3(.40,.62,.75)*pow(saturate(dot(R,normalize(float3(-.54,.62,-.56)))),16)*.72;
 if(ice>.5){
 float3 vobj=normalize(TransformWorldToObjectDir(Vd));float2 deep=materialUV-vobj.xy*.12;
 float layers=sin(deep.y*15+deep.x*12+sin(deep.x*19+p.z*8)*.83+p.z*5);
 float plane=exp(-abs(layers)*22)*smoothstep(.27,.72,grain.b);
 float faults=plane*.44+max(0,grain.b-.53)*.62;
 col+=float3(.006,.030,.049)*thickness+faults*float3(.22,.36,.41);
 }else{col+=float3(.010,.056,.059)*thickness;col+=float3(.10,.29,.32)*pow(1-abs(dot(N,normalize(float3(.7,.6,.32)))),12)*.36;}
 return half4(col,(_Phase.y)*lerp(.84,.992,ice));}
 ENDHLSL
 }} }

