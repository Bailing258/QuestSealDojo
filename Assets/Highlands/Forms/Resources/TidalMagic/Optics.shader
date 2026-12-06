Shader "Dojo/Laminated water ice and aegis" {
 Properties{_Grain("Inclusions",2D)="gray"{} _Sky("Courtyard",2D)="gray"{} _Event("Event",Vector)=(14,2,0,1) _Piece("Piece",Vector)=(0,0,0,0)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4"} Pass{Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);TEXTURE2D(_Sky);SAMPLER(sampler_Sky);
 CBUFFER_START(UnityPerMaterial)
 float4 _Event,_Piece;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float4 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 obj:TEXCOORD1;float3 n:TEXCOORD2;float4 uv:TEXCOORD3;float growth:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);float t=_Event.z;float3 p=a.p.xyz;float3 n=a.n;float hit=step(1.5,_Event.y);float growth=1;
 if(_Event.x==14){
    float ang=a.uv.y;float phase=frac(a.uv.z);float arrival=.036+ang*.20+phase*.077;
    growth=lerp(1,smoothstep(arrival-.11,arrival+.22,t),hit);
    float wave=exp(-((t-(.17+ang*.34))*7.1)*((t-(.17+ang*.34))*7.1))*hit;
    p.xy*=.58+.42*growth;p.z+=(1-growth)*(.22+.15*phase)+wave*.087;
    n=normalize(n+float3(.14*p.x*wave,.21*p.y*wave,0));
 }else if(_Event.x==16){
    float u=a.uv.x;float v=a.uv.y;float aa=a.uv.w;float ripple=sin(19*u-7*t+aa)*.016+sin(24*v+aa*4-t*8)*.009;
    p.xz+=float2(cos(aa),sin(aa))*ripple;p.y+=.047*sin(aa*2-t*3+3*v)*u*u;
    n=normalize(n+float3(.077*cos(aa*4-6*t+u*17),.10*sin(15*v+19*u),.078*sin(aa*2+u*7-t*4)));
 }
 o.pos=TransformObjectToHClip(p);o.world=TransformObjectToWorld(p);o.obj=p;o.n=TransformObjectToWorldNormal(n);o.uv=a.uv;o.growth=growth;return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float k=_Event.x;float t=_Event.z;float4 v=i.uv;
 float3 eye=GetWorldSpaceNormalizeViewDir(i.world);float3 n=normalize(i.n);if(dot(n,eye)<0)n=-n;
 float2 tex=k==18?float2(v.x*.44+v.z*.16,v.y):k==16?float2(v.y*.48+v.z,v.x-t*.28):i.obj.xy*.65;
 float4 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,tex*1.4);float4 fine=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,tex*4.2+.31);
 float3 side=normalize(cross(abs(n.y)>.95?float3(1,0,0):float3(0,1,0),n));float noise=(k==16?.25:k==14?.055:.13);
 n=normalize(n+noise*((grain.g-.5)*side+(grain.b-.5)*cross(n,side)));
 float3 reflected=reflect(-eye,n);float nv=saturate(dot(n,eye));float fresnel=pow(1-nv,3);
 float2 skyUV=float2(atan2(reflected.z,reflected.x)*.159155+.5,acos(clamp(reflected.y,-1,1))*.31831);
 float3 sky=exp2(5*SAMPLE_TEXTURE2D(_Sky,sampler_Sky,skyUV).rgb)-1;sky=sky/(1+.56*sky);
 float2 uv=GetNormalizedScreenSpaceUV(i.pos);float2 bend=mul((float3x3)UNITY_MATRIX_V,n).xy*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
 float refraction=k==16?.024:k==14?.016:.029;float3 bg=SampleSceneColor(saturate(uv+bend*refraction));
 float soft=pow(saturate(dot(reflected,normalize(float3(-.49,.65,-.59)))),17);float hard=pow(saturate(dot(reflected,normalize(float3(.56,.53,-.63)))),59);
 float3 lit=0;float alpha=0;
 if(k==14){
    float shell=v.w;float lip=smoothstep(.91,1,v.x)*(1-shell);float edgeBand=shell*smoothstep(1.13,1.20,v.y);float rad=length(i.obj.xy);float beat=step(1.5,_Event.y)*exp(-abs(t-.096-.47*rad)*10);
    float nacre=.5+.5*sin(8*nv+4*rad+grain.r);float3 hue=lerp(float3(.28,.46,.48),float3(.50,.40,.40),nacre);
    lit=bg*float3(.87,.94,.97)+sky*(.055+.26*fresnel)+hue*(.033+.13*fresnel+lip*.055+edgeBand*.15)+float3(.85,.85,.74)*(soft*.44+hard*.85);
    lit+=hue*beat*(.08+.34*lip);alpha=(shell>.5?.49+.32*fresnel+.13*edgeBand:.12+.18*fresnel+.09*lip+.20*beat)*i.growth;
 }else if(k==16){
    float central=step(2.5,v.z);float edge=pow(abs(v.y*2-1),10)*(1-central);float crest=saturate((grain.r+.61*fine.g-1.02)*3.4)*edge;
    float filament=pow(.5+.5*cos(43*v.y+7*sin(8*v.x-4*t)+4*grain.r),10);
    lit=bg*float3(.70,.87,.87)+sky*(.08+.36*fresnel)+float3(.095,.25,.27)*(.27+.19*filament+.14*central)+float3(.82,.87,.83)*(soft*.48+hard*.89+crest*.56);
    alpha=.37+.32*fresnel+.15*crest+.17*central;
 }else{
    float rim=pow(abs(2*v.x-1),14);float cleavage=exp(-abs(frac(2.7*v.y+.35*v.x+.12*grain.r+.17*v.w)-.49)*70);
    float grainCloud=smoothstep(.53,.8,grain.r)*(1-smoothstep(.1,.68,v.y));float air=pow(saturate(fine.g*1.4-.17),14);
    lit=bg*float3(.72,.87,.94)+sky*(.13+.36*fresnel)+float3(.32,.48,.54)*(.12+.26*rim+.24*cleavage+.25*grainCloud);
    lit+=float3(.78,.86,.88)*(soft*.64+hard*.87+air*.14);alpha=.62+.26*fresnel+.14*grainCloud;
 }
 return half4(lit,saturate(alpha*_Event.w));}
 ENDHLSL
 }}}
