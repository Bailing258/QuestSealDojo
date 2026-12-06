Shader "Dojo/Tidal mineral and scales" {
 Properties{_Grain("Relief",2D)="gray"{} _Sky("Courtyard",2D)="gray"{} _Event("Event",Vector)=(13,2,0,1) _Piece("Piece",Vector)=(0,0,0,0)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+13"} Pass{Cull Off ZWrite On
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "TidalPath.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);TEXTURE2D(_Sky);SAMPLER(sampler_Sky);
 CBUFFER_START(UnityPerMaterial)
 float4 _Event,_Piece;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float4 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 q:TEXCOORD1;float3 n:TEXCOORD2;float3 data:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float3 p=a.p.xyz;float3 n=a.n; o.pos=TransformObjectToHClip(p);o.w=TransformObjectToWorld(p);o.q=a.p.xyz;o.n=TransformObjectToWorldNormal(n);o.data=a.uv.xyz;return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 p=i.q;float k=_Event.x;float t=_Event.z;float3 eye=GetWorldSpaceNormalizeViewDir(i.w);
 float3 n=normalize(i.n);if(dot(n,eye)<0)n=-n;
 float2 uv=float2(p.x*.81+p.z*.49,p.y-.30*p.z);
 float4 g=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.84+.18);float4 fine=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*4.3+.52);
 float3 side=normalize(cross(abs(n.y)>.93?float3(1,0,0):float3(0,1,0),n));n=normalize(n+(side*(g.g-.5)+cross(n,side)*(g.b-.5))*(k==16?.15:.34));
 float nv=saturate(dot(n,eye));float3 R=reflect(-eye,n);float2 skyCoord=float2(atan2(R.z,R.x)*.159155+.5,acos(clamp(R.y,-1,1))*.31831);
 float3 sky=exp2(5*SAMPLE_TEXTURE2D(_Sky,sampler_Sky,skyCoord).rgb)-1;sky=sky/(1+.64*sky);
 float3 key=normalize(float3(-.50,.72,-.48));float3 edge=normalize(float3(.65,.49,-.57));float diffuse=.24+.65*saturate(dot(n,key))+.16*saturate(dot(n,edge));
 float3 base=0;float3 emit=0;float gloss=.28;float strata=.5+.5*sin((p.y*.78+p.x*.40)*64+g.r*10+sin(p.z*7)*2);
 if(k==13){
    float ridge=saturate((i.data.x/255-.44)*4);float face=smoothstep(.48,.77,g.r+.30*ridge);
    base=lerp(float3(.050,.052,.061),float3(.26,.222,.29),face);
    if(i.data.x>242){float2 cell=floor(uv*23+g.r*.66);float f=hash31(float3(cell,1.4));base=lerp(float3(.15,.162,.24),float3(.49,.42,.57),f);face=.74;}
    float opal=pow(saturate(dot(R,edge)),12)+.34*pow(1-nv,3);
    emit=(float3(.15,.20,.35)+float3(.12,.06,.05)*strata)*face*opal;
    float glint=pow(saturate(fine.g*1.26-.18),16)*pow(saturate(dot(R,edge))+.02,7);emit+=float3(.66,.73,1.01)*glint;gloss=.13+.30*face;
 }else if(k==15){
    float hollow=saturate(i.data.x/255);base=lerp(float3(.033,.031,.035),float3(.163,.117,.092),g.r*.82+.23*hollow);
    float seam=abs(sin(7*p.y+5*p.z+2.1*sin(3*p.x+g.r*3.7)));float heat=exp(-seam*22)*(.29+.70*fine.r);
    if(i.data.x>240){float2 v=uv*4.1+float2(g.g,g.b)*.81;float2 cell=floor(v);float2 loc=frac(v);float closest=9;float second=10;
        [unroll]for(int y=-1;y<=1;y++){[unroll]for(int x=-1;x<=1;x++){float2 o=float2(x,y);float2 id=cell+o;float2 h=float2(hash31(float3(id,1)),hash31(float3(id,7)));
            float2 dif=o+.14+.72*h-loc;float dd=dot(dif,dif);if(dd<closest){second=closest;closest=dd;}else second=min(second,dd);}}
        float seam=exp(-(sqrt(second)-sqrt(closest))*31);heat=(.032+.84*seam)*(.32+.67*g.r)+.055*fine.r;
        base=lerp(float3(.055,.037,.033),float3(.22,.115,.069),g.r);}
    emit=float3(1.48,.315,.041)*heat*(.48+.48*step(1.5,_Event.y))*exp(-max(0,t-.42)*2.2*step(1.5,_Event.y));gloss=.21;
 }else if(k==16){
    float lines=.5+.5*cos(atan2(p.y,p.x)*29+length(p.xy)*11+.8*g.r);float wear=saturate(.22+.74*g.r);
    base=lerp(float3(.28,.196,.137),float3(.70,.59,.42),wear)*(.79+.21*lines);
    float3 nacre=lerp(float3(.32,.48,.43),float3(.54,.39,.44),.5+.5*sin(nv*8+p.z*2));base=lerp(base,nacre,.32*(1-nv));gloss=.56;
 }else if(k==18){
    float fissure=exp(-abs(sin(13*p.x-7*p.y+3*g.r))*19);
    base=lerp(float3(.063,.089,.098),float3(.245,.312,.33),smoothstep(.24,.82,g.r+.12*fine.b))*(1-.53*fissure);
    emit=float3(.058,.115,.13)*fissure;gloss=.51;

 }
 float broad=pow(saturate(dot(R,key)),21);float rim=pow(saturate(dot(R,edge)),51);
 float3 spec=sky*(.08+.34*pow(1-nv,3))+float3(.88,.84,.74)*broad*.59+float3(.78,.85,.88)*rim;
 return half4(base*diffuse*(.76+.37*g.r)+spec*gloss+emit,1);}
 ENDHLSL
 }}}
