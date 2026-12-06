Shader "Dojo/Fire dragon mane and cinders"
{
 Properties {
    [MainTexture] _MainTex("Flame and dust",2D)="black"{}
    _SoftAsh("Kenney smoke",2D)="white"{}
 }
 SubShader { Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8"}
 Pass {Cull Off ZWrite Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 TEXTURE2D(_SoftAsh);SAMPLER(sampler_SoftAsh);
 CBUFFER_START(UnityPerMaterial)
 float4 _Spine[28],_Shape,_DragonFX,_Snout,_EmberRoots[28];
 CBUFFER_END
 #include "Spine.hlsl"
 #include "Crest.hlsl"
 struct In {float4 p:POSITION;float2 uv:TEXCOORD0;float4 s:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Out {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;float tile:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 struct Element {float3 p;float3 dir;float2 size;float tile;float4 c;};
 Element Mantle(float4 s)
 {
    Element e=(Element)0;float t=_Shape.y;float width=_Shape.z;
    float u=s.x<.5?.09+.81*s.y:s.x<1.5?.08+.27*s.y:s.x<2.5?.28+.71*s.y:s.x<3.5?.19+.75*s.y:.12+.86*s.y;
    float life=frac(s.w+t*(1.07+.35*s.z));
    float3 f,up,side;SpineBasis(u,f,up,side);
    float4 crest=CrestAt(u);
    float flank=s.z<.5?-1:1;
    float at=u*27;int j=min(26,(int)at);float4 socket=lerp(_EmberRoots[j],_EmberRoots[j+1],at-j);
    e.p=BendDragon(socket.xyz,socket.w,f,up,side)+side*flank*crest.w*.36*width;
    float envelope=sin(life*3.14159)*LiveSection(u)*_Shape.w;
    if(s.x<.5 || s.x>1.5 && s.x<2.5){
        e.p+=up*(.033+.085*life)*width-f*(.14*life)*width;
        e.dir=normalize(-f+up*(.23+.38*s.w)+side*flank*.17);
        e.size=float2(.19+.32*life+.20*s.z,.052+.105*life)*width;
        e.tile=0;e.c=float4(1.13,.80,.52,envelope*(.48+.23*s.z));
    }else if(s.x<1.5){
        e.p+=side*(flank*.082)*width+up*.042*width;
        e.dir=normalize(-f+up*(.48+.36*s.z)+side*(flank*.31));
        e.size=float2(.34+.24*life,.092+.10*life)*width;e.tile=0;e.c=float4(1.23,.88,.53,envelope*.65);
    }else if(s.x<3.5){
        e.p+=up*(.08+.12*life)*width-f*(.12+.42*life)*width+side*flank*.08*life;
        e.dir=-f+up*.42;e.size=float2(.23+.24*life,.11+.15*life)*width;
        e.tile=5;e.c=float4(.26,.15,.09,.13*envelope);
    }else{
        e.p+=(-f*(.09+.60*life)+up*life*(.13+.27*s.w)+side*flank*life*(.07+.17*s.z))*width;
        e.dir=-f+up*.19;e.size=float2((.024+.086*s.z)*(1-.47*life),.003+.007*s.w)*width;
        e.tile=4;e.c=float4(1.89,.79-.38*life,.14,envelope*.89);
    }
    return e;
 }
 Element Contact(float4 s)
 {
    Element e=(Element)0;float t=_Shape.y,a=s.z*6.283;
    bool spark=s.x>3.5,smoke=s.x<1.5;
    float born=(smoke?.043:0)+s.y*(spark?.35:smoke?.49:.38);
    float life=smoke?.72+.29*s.z:spark?.32+.43*s.z:.29+.21*s.w;
    float dt=max(0,t-born),u=saturate(dt/life);
    float3 impact=float3(0,0,.038);
    float3 dir=float3(cos(a),sin(a)*.76+.22,.17+.54*s.w);
    e.p=impact+dir*((.12+.58*s.w)*(1-exp(-3.7*dt)));
    e.p.y+=smoke?.42*dt*dt:spark?-.83*dt*dt:.33*dt*dt;
    e.dir=dir+float3(0,spark?-1.66*dt:.65*dt,0);
    float fade=smoothstep(0,.06,u)*(1-smoothstep(smoke?.39:.50,1,u))*_Shape.w;
    if(smoke){e.tile=s.x<.5?5:3;e.size=(.14+.32*u)*float2(1,1.18);e.c=float4(.31,.25,.20,fade*.30);}
    else if(spark){e.tile=4;e.size=float2(.032+.12*s.w,.004+.007*s.z)*(1-.42*u);e.c=float4(1.95,.88-.54*u,.17-.11*u,fade);}
    else{e.tile=1;e.size=(.25+.25*u)*float2(.95+.58*s.z,.71+.43*u);e.c=float4(1.29,.88,.54,fade*.78);}
    return e;
 }
 Out vert(In i)
 {
    Out o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    Element e;if(_Shape.x>1.5)e=Contact(i.s);else e=Mantle(i.s);
    float3 right=normalize(TransformWorldToObjectDir(UNITY_MATRIX_V[0].xyz));
    float3 up=normalize(TransformWorldToObjectDir(UNITY_MATRIX_V[1].xyz));
    float2 dir=float2(dot(e.dir,right),dot(e.dir,up));dir=dot(dir,dir)>.00001?normalize(dir):float2(1,0);
    float2 v=(i.uv-.5)*e.size;float2 offset=dir*v.x+float2(-dir.y,dir.x)*v.y;
    o.p=TransformObjectToHClip(e.p+right*offset.x+up*offset.y);o.c=e.c;o.uv=i.uv;o.tile=e.tile;return o;
 }
 half4 frag(Out i):SV_Target
 {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    if(i.tile>4.5){float4 cloud=SAMPLE_TEXTURE2D(_SoftAsh,sampler_SoftAsh,i.uv);float opacity=cloud.a*cloud.r*i.c.a;return half4(i.c.rgb*opacity,opacity);}
    if(i.tile>3.5){float2 p=i.uv*2-1;float m=saturate(1-dot(p,p));m*=m*i.c.a;return half4(i.c.rgb*m,m*.75);}
    float2 cell=float2(fmod(i.tile,2),1-floor(i.tile*.5));
    float3 plate=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,(cell+.008+i.uv*.984)*.5).rgb;
    float alpha=smoothstep(.022,.74,max(plate.r,max(plate.g,plate.b)))*i.c.a;
    if(i.tile>1.5)return half4(i.c.rgb*alpha,alpha);
    return half4(plate*plate*i.c.rgb*i.c.a*1.42,.78*alpha);
 }
 ENDHLSL
 }}}

