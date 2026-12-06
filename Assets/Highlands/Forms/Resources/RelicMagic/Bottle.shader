Shader "Dojo/Blown hourglass"{
 Properties{_Sky("Courtyard",2D)="gray"{} _Cast("Cast",Vector)=(9,0,0,1) _Piece("Piece",Vector)=(0,0,0,1)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4"} Pass{Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 TEXTURE2D(_Sky);SAMPLER(sampler_Sky);
 CBUFFER_START(UnityPerMaterial)
 float4 _Cast,_Piece;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float3 q:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.q=a.p.xyz;o.w=TransformObjectToWorld(a.p.xyz);o.n=TransformObjectToWorldNormal(a.n);o.p=TransformWorldToHClip(o.w);return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float3 eye=GetWorldSpaceNormalizeViewDir(i.w);
 float3 n=normalize(i.n+.008*sin(i.q.y*45+i.q.z*21));if(dot(n,eye)<0)n=-n;float3 R=reflect(-eye,n);
 float rim=pow(1-saturate(dot(n,eye)),3.35);float2 uv=GetNormalizedScreenSpaceUV(i.p);
 float2 bend=mul((float3x3)UNITY_MATRIX_V,n).xy*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1)*.012;
 float3 bg=SampleSceneColor(saturate(uv-bend));float2 sky=float2(atan2(R.z,R.x)*.15915+.5,acos(clamp(R.y,-1,1))*.31831);
 float3 light=exp2(5*SAMPLE_TEXTURE2D(_Sky,sampler_Sky,sky).rgb)-1;light=light/(1+light);
 float strip=pow(saturate(dot(R,normalize(float3(-.47,.64,-.61)))),20)+.47*pow(saturate(dot(R,normalize(float3(.58,.29,-.77)))),56);
 return half4(lerp(bg*float3(.92,.96,.97),light,.05+.67*rim)+float3(.50,.53,.51)*strip,(_Cast.w*_Piece.w)*saturate(.14+.72*rim+.70*strip));}
 ENDHLSL
 }}}

