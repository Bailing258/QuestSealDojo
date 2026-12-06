Shader "Dojo/Water against stone"
{
 Properties { _Radiance("Courtyard",2D)="black"{} _Contact("Contact",Vector)=(0,0,0,1) }
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2"}
 Pass {ZWrite Off Cull Back Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 TEXTURE2D(_Radiance);SAMPLER(sampler_Radiance);
 CBUFFER_START(UnityPerMaterial)
 float4 _Contact;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float3 local:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){
 V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 o.local=a.p.xyz;o.w=TransformObjectToWorld(a.p.xyz);o.n=TransformObjectToWorldNormal(a.n);
 o.p=TransformWorldToHClip(o.w);return o;}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 eye=GetWorldSpaceNormalizeViewDir(i.w),n=normalize(i.n);if(dot(eye,n)<0)n=-n;
 float3 reflected=reflect(-eye,n);
 float2 uv=GetNormalizedScreenSpaceUV(i.p);
 float2 bent=mul((float3x3)UNITY_MATRIX_V,n).xy*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
 float thickness=lerp(.004,.016,saturate(i.local.z*7));
 float3 behind=SampleSceneColor(clamp(uv-bent*thickness,.001,.999));
 float2 skyUV=float2(atan2(reflected.z,reflected.x)*.159155+.5,acos(clamp(reflected.y,-1,1))*.31831);
 float3 sky=exp2(5*SAMPLE_TEXTURE2D(_Radiance,sampler_Radiance,skyUV).rgb)-1;sky=sky/(1+.65*sky);
 float fres=.028+.88*pow(1-saturate(dot(n,eye)),4.0);
 float window=pow(saturate(dot(reflected,normalize(float3(-.47,.58,-.65)))),9);
 float strip=pow(saturate(dot(reflected,normalize(float3(.39,.47,-.79)))),35);
 float3 water=lerp(behind*float3(.91,.96,.97),sky,fres)+
              float3(.36,.41,.43)*window+float3(.48,.51,.52)*strip;
 float end=1-smoothstep(.18,.43,_Contact.x);
 float clipped=1-smoothstep(.63,.79,max(abs(i.local.x),abs(i.local.y)*.84));
 return half4(water,end*clipped*.95);}
 ENDHLSL
 }} }

