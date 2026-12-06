Shader "Dojo/Sand settled inside glass"{
 Properties{_Tooling("Sand grain",2D)="gray"{} _Cast("Cast",Vector)=(9,0,0,1) _Piece("Piece",Vector)=(0,0,0,1) _GravityFill("Local up and fill",Vector)=(0,1,0,.6)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+16"} Pass{Cull Back ZWrite On
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Tooling);SAMPLER(sampler_Tooling);
 CBUFFER_START(UnityPerMaterial)
 float4 _Cast,_Piece,_GravityFill;
 CBUFFER_END
 struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 p:SV_POSITION;float3 q:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.p=TransformObjectToHClip(a.p.xyz);o.q=a.p.xyz;return o;}
 float surface(float3 p){
    float h=abs(p.y);float radius=.011+.203*smoothstep(.02,.36,h)-.01*smoothstep(.39,.47,h)-.06*smoothstep(.47,.532,h);
    float wall=max((length(p.xz)-radius)*.76,h-.513);
    float chamber=sign(p.y);float fill=chamber>0?_GravityFill.w:1-_GravityFill.w;
    float3 u=_GravityFill.xyz;float3 v=p-float3(0,.33*chamber,0);
    float tilt=length(u.xz);float extent=lerp(.208,.177,tilt);
    float pile=.061*exp(-dot(v-u*dot(v,u),v-u*dot(v,u))*90);
    float top=dot(v,u)-(fill*2-1)*extent-pile;
    return max(wall,top);
 }
 struct Hit{half4 color:SV_Target;float depth:SV_Depth;};
 Hit frag(V i){UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 dims=float3(.47,1.06,.47);float3 eye=TransformWorldToObject(GetCameraPositionWS());
    float3 ray=normalize((i.q-eye)*dims);float3 p=i.q*dims;float dist=0;
    [loop]for(int j=0;j<42;j++){float d=surface(p);if(d<.0009)break;dist+=max(.0007,d*.86);p+=ray*max(.0007,d*.86);if(dist>1.4)break;}
    clip(.0016-surface(p));
    float e=.00085;float3 n=normalize(float3(surface(p+float3(e,0,0))-surface(p-float3(e,0,0)),surface(p+float3(0,e,0))-surface(p-float3(0,e,0)),surface(p+float3(0,0,e))-surface(p-float3(0,0,e))));
    n=normalize(TransformObjectToWorldNormal(n*dims));float light=.39+.60*saturate(dot(n,normalize(float3(-.41,.79,-.43))));
    float2 uv=float2(p.x+p.z*.64,p.y+p.z*.37);
    float grain=SAMPLE_TEXTURE2D_LOD(_Tooling,sampler_Tooling,uv*5.3,0).g;
    float3 color=lerp(float3(.24,.137,.053),float3(.66,.49,.258),grain)*light;
    Hit o;o.color=half4(color,1);float4 clipPos=TransformObjectToHClip(p/dims);o.depth=clipPos.z/clipPos.w;
    #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    o.depth=o.depth*.5+.5;
    #endif
    return o;}
 ENDHLSL
 }}}
