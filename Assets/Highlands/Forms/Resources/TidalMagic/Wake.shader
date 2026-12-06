Shader "Dojo/Suspended mineral salt and steam" {
 Properties{_Contact("Scorched surface",Vector)=(0,0,0,0) _Mouth("Mouth",Vector)=(0,0,0,0) _BreathDir("Breath direction",Vector)=(1,0,0,0) _Vapor("Aerosol atlas",2D)="white"{} _Event("Event",Vector)=(13,2,0,1) _Piece("Piece",Vector)=(0,0,0,0)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+7"} Pass{Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Vapor);SAMPLER(sampler_Vapor);
 CBUFFER_START(UnityPerMaterial)
 float4 _Event,_Piece,_Mouth,_BreathDir,_Contact;
 CBUFFER_END
 struct A{float4 p:POSITION;float4 s:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;float2 form:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 struct Grain{float3 p;float3 color;float size;float opacity;float fog;};
 Grain trace(float4 s,float h){
    Grain g;float k=_Event.x;float stage=_Event.y;float t=_Event.z;float hit=step(1.5,stage);
    float a=6.283*s.x;float life=frac(s.w+t*(.64+.40*s.y));float age;float q;float d;
    float3 radial=float3(cos(a),sin(a),.22+.54*s.z);
    g.opacity=1;g.color=float3(.67,.64,.61);g.size=.004+.007*s.z;g.fog=0;g.p=0;
    if(k==13){
        float branch=floor(s.x*7);float az=branch*2.39996+.22+.18*s.y;float reach=.35+.56*s.z;
        float born=.035+.23*s.y;age=hit>.5?t-born:life;float u=saturate(age*3.4-.13*h);
        float bend=.051*sin(5.2*u+branch);g.p=float3(cos(az)*u*reach,sin(az)*u*reach-.36*max(0,age-.39)*max(0,age-.39),.18+.19*sin(u*3.14)+bend);
        if(hit<.5){g.p=float3(cos(a+t*.53)*(.31+.29*s.y),.34*sin(a+life*4),sin(a+t*.53)*.42);g.p-=h*float3(.014,.009,.018);}
        g.opacity=hit>.5?smoothstep(0,.044,age)*(1-smoothstep(.62,1.3,age)):sin(life*3.1416)*.79;
        g.color=lerp(float3(.33,.43,.64),float3(1.25,1.18,.90),s.w);g.size*=s.y>.78?.94:.45;
        if(s.z>.97){g.fog=1;g.size=.025+.035*s.y;g.opacity*=.18;}
    }else if(k==14){
        float latency=.13+.40*s.z;age=hit>.5?t-latency:life;float drift=saturate(age*1.63);
        float rad=.16+.69*s.z+.15*drift;float az=a+.19*drift+.018*h;
        g.p=float3(cos(az)*rad,sin(az)*rad-.24*drift*drift,.37-.17*s.z+.13*drift);g.p.y-=h*.021;
        g.opacity=hit>.5?smoothstep(0,.13,age)*(1-smoothstep(.38,.84,age)):.39*sin(life*3.14159);
        g.size*=.52;g.color=lerp(float3(.36,.53,.54),float3(.96,.87,.70),s.z);
    }else if(k==15){
        age=hit>.5?t-.045-.16*s.w:life;q=max(0,age-.057*h);
        if(s.y>.53){g.fog=1;q=max(0,age);g.size=.039+.13*q+.069*s.y;
            g.p=float3(cos(a)*(.07+.41*q),.035+.36*q+.18*s.z*q,sin(a)*.14+.19*q);
            if(hit<.5)g.p=float3(.12*cos(a)*life,.12*sin(a)*life,-.22-life*(stage>.5?1.35:.48));
            g.color=lerp(float3(.125,.11,.105),float3(.48,.32,.22),s.w);g.opacity=.40;
        }else{
            g.p=radial*((.23+.96*s.z)*(1-exp(-q*4.5)));g.p.y-=1.12*q*q;
            if(hit<.5)g.p=float3(.22*cos(a)*q,.22*sin(a)*q,-.20-1.46*q+h*.07);
            g.color=lerp(float3(.63,.19,.052),float3(1.82,.94,.33),s.z);g.size*=.64;
        }
        g.opacity*=hit>.5?smoothstep(-.01,.048,age)*(1-smoothstep(.35+.20*s.z,1.10,age)):sin(life*3.14);
    }else if(k==16){
        float cycle=hit>.5?saturate(t*2.2)*(1-smoothstep(1.23,1.94,t)):1;age=frac(s.w+t*(1.03+.34*s.y));q=max(0,age-h*.038);
        float az=a+t*2.14;float r=.20+q*(.36+.40*s.z);
        g.p=float3(cos(az)*r,.23+.63*q-1.04*q*q+.20*s.y,sin(az)*r);
        g.p.y=(g.p.y+.30)*cycle-.30;g.color=lerp(float3(.24,.45,.46),float3(.86,.94,.91),s.z);g.opacity=cycle*sin(age*3.14)*(.52+.38*s.z);
        if(s.y>.88){g.fog=0;g.size=.0025+.002*q;g.opacity*=.56;}
    }else{
        float index=floor(s.w*2.999);float lag=.03+.225*index+.14*s.y;age=hit>.5?t-lag:life;q=max(0,age-.038*h);
        float rad=(.12+.60*s.z)*(1-exp(-3*q));
        g.p=float3(cos(a)*rad,.07+sin(a)*rad+.47*q-.84*q*q,.10+.26*q);g.p.y-=h*.014;
        if(hit<.5)g.p=float3(cos(a)*(.20+.18*s.z),life*.78-.39-h*.021,sin(a)*.30);
        g.color=lerp(float3(.25,.46,.51),float3(.88,.97,1.02),s.z);
        g.opacity=hit>.5?smoothstep(0,.09,age)*(1-smoothstep(.42,.98,age)):sin(life*3.14)*.56;
        if(s.y>.86){g.fog=1;g.p.y=-.20+.11*q;g.p.x*=1.36;g.size=.045+.079*q;g.opacity*=.11;}
    }
    return g;
 }
 V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);if(_Event.x==17 && _Piece.x>.5){
    float u=i.s.x;float3 p=i.p.xyz;float wave=u*(.018+.051*u);p.x+=wave*sin(15*u-_Event.z*10+i.s.z*2.5);p.y+=wave*.77*cos(13*u-_Event.z*13);
    p.z*=.89+.12*sin(_Event.z*12+i.s.z)+.036*sin(10*u-_Event.z*9);
    float swirl=i.s.w+i.s.z*2.4+5.6*u;float3 normal=float3(cos(swirl),sin(swirl),0);
    float facing=saturate(dot(normal,normalize(TransformWorldToObject(GetCameraPositionWS())-p)));
    o.p=TransformObjectToHClip(p);o.uv=float2(u,i.s.y);o.c=float4(facing,1,1,_Event.w*_Piece.z);o.form=float2(2,i.s.z);return o;
 }
 float h=i.p.x;Grain g=trace(i.s,h);float3 centre=g.p;
 float3 eye=normalize(TransformWorldToObject(GetCameraPositionWS())-centre);
 float3 right,up;float2 uv=float2(h,.5+.5*i.p.y);
 if(g.fog>.5){right=normalize(TransformWorldToObjectDir(UNITY_MATRIX_V[0].xyz));up=normalize(TransformWorldToObjectDir(UNITY_MATRIX_V[1].xyz));
    centre+=(right*(h*2-1)+up*i.p.y)*g.size;float a=i.s.x*6.28;float2 d=uv-.5;
    uv=.5+float2(cos(a)*d.x-sin(a)*d.y,sin(a)*d.x+cos(a)*d.y);
 }else{
    Grain tail=trace(i.s,h+.015);float3 tangent=tail.p-g.p;
    if(dot(tangent,tangent)<.00000005)tangent=float3(.002*cos(i.s.z*6),.003,.001);
    right=normalize(cross(eye,normalize(tangent))+float3(.00001,0,0));
    centre+=right*i.p.y*g.size*(.17+.83*sin(3.14159*h));
 }
 o.p=TransformObjectToHClip(centre);o.c=half4(g.color,g.opacity*_Event.w);o.uv=uv;o.form=float2(g.fog,floor(i.s.z*3.99));return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float alpha;
 if(i.form.x>1.5){float u=i.uv.x;float v=i.uv.y;float t=_Event.z;float f=i.form.y;
    float2 st=frac(float2(v*.71+.14*sin(10*u+t*3)+f*.32,u*1.38-t*1.27+f*.15))*.47+.015;
    float eddy=SAMPLE_TEXTURE2D(_Vapor,sampler_Vapor,st).r;float v2=.5+.5*sin(6.283*v*3+15*u-6*t+6*eddy+f);
    float filament=saturate((.48+.49*v2+.63*eddy)-u*.55);
    float edge=smoothstep(.16+.28*u,.66+.20*u,.39*eddy+.64*v2);
    float flame=(.08+.79*filament*filament)*lerp(.27,1,edge)*(1-smoothstep(.49,.98,u))*saturate(i.c.r*1.17);
    flame*=.61+.39*sin(u*39-16*t+6*eddy+v*4)*sin(u*39-16*t+6*eddy+v*4);float hot=saturate(.73-.56*u+.37*eddy);
    float3 col=lerp(float3(.63,.088,.012),float3(1.48,.54,.13),hot);col+=float3(.42,.31,.22)*pow(1-u,7);
    return half4(col,saturate(flame*(f<.5?.70:.43)*i.c.a));
 }
 if(i.form.x>.5){float2 tile=float2(fmod(i.form.y,2),floor(i.form.y/2));float2 uv=(tile+saturate(i.uv)*.99+.005)*.5;
    alpha=SAMPLE_TEXTURE2D(_Vapor,sampler_Vapor,uv).r*(1-smoothstep(.43,.50,max(abs(i.uv.x-.5),abs(i.uv.y-.5))));
 }else alpha=.28+.72*sin(saturate(i.uv.x)*3.14159);
 return half4(i.c.rgb,i.c.a*alpha);}
 ENDHLSL
 }}}
