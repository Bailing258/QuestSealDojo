Shader "Dojo/Molten rock"
{
 Properties { _MainTex("Obsidian albedo",2D)="white"{} _Detail("Baked rock normal",2D)="bump"{} _Mask("Material channels",2D)="white"{} _Heat("Incandescent fissures",2D)="black"{} _Radiance("Courtyard radiance",2D)="black"{} _Phase("Phase",Vector)=(0,1,0,0) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_MainTex);TEXTURE2D(_Detail);TEXTURE2D(_Mask);TEXTURE2D(_Heat);SAMPLER(sampler_MainTex);
 TEXTURE2D(_Radiance);SAMPLER(sampler_Radiance);
 float3 capture(float3 dir){
 float2 uv=float2(atan2(dir.z,dir.x)*.15915494+.5,acos(clamp(dir.y,-1,1))*.31830989);
 float3 e=exp2(5*SAMPLE_TEXTURE2D(_Radiance,sampler_Radiance,uv).rgb)-1;
 return e/(1+e*.53);
 }
 CBUFFER_START(UnityPerMaterial)
 float4 _Phase;
 CBUFFER_END
 struct A {float4 p:POSITION;float3 n:NORMAL;float4 tan:TANGENT;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 w:TEXCOORD1;half3 n:TEXCOORD2;half4 t:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);o.t=half4(TransformObjectToWorldDir(a.tan.xyz),a.tan.w*GetOddNegativeScale());o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target {
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 half3 base=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
 half3 normalTex=UnpackNormalScale(SAMPLE_TEXTURE2D(_Detail,sampler_MainTex,i.uv),.66);
 half3 masks=SAMPLE_TEXTURE2D(_Mask,sampler_MainTex,i.uv).rgb;
 half3 heat=SAMPLE_TEXTURE2D(_Heat,sampler_MainTex,i.uv).rgb;
 half3 N=normalize(i.n);half3 T=normalize(i.t.xyz-N*dot(N,i.t.xyz));N=normalize(T*normalTex.x+cross(N,T)*i.t.w*normalTex.y+N*normalTex.z);
 half3 Vd=GetWorldSpaceNormalizeViewDir(i.w);
 half3 L=normalize(half3(-.46,.73,-.41));half facing=saturate(dot(N,Vd));
 half3 R=reflect(-Vd,N);
 half3 sky=capture(R);
 half3 ash=half3(.008,.011,.015)+base*.20;
 half3 surface=ash*(.3+.65*saturate(N.y*.55+.48)+.67*saturate(dot(N,L)));
 surface+=(sky*.29+half3(.11,.16,.22)*pow(saturate(dot(R,normalize(half3(-.7,.6,-.38)))),5))*(.14+.74*pow(1-facing,3));
 surface+=half3(.24,.26,.27)*pow(saturate(dot(N,normalize(L+Vd))),lerp(30,110,masks.b))*.48;
 float pulse=.9+.10*sin(_Phase.x*3.7+i.uv.y*14+sin(i.uv.x*18));
 float hot=saturate(heat.r*1.13)*pulse;
 half3 incandescent=lerp(half3(1.0,.105,.006),half3(1.0,.84,.48),saturate(heat.g*.94+heat.b*.20));
 return half4(surface+incandescent*(hot*.94+heat.g*.28),1);}
 ENDHLSL
 }} }

