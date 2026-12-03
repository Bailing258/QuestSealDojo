Shader "Dojo/Optical Matter"
{
    Properties
    {
        _Ice("Lake ice normal, inclusions, roughness",2D)="gray"{}
        _State("Surface, phase, strength",Vector)=(0,0,1,0)
        _Bend("Refraction strength",Range(0,2))=1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Ice); SAMPLER(sampler_Ice);
            CBUFFER_START(UnityPerMaterial)
                float4 _State;
                float _Bend;
            CBUFFER_END
            struct App {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float2 motion:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Vary {float4 p:SV_POSITION;float3 ws:TEXCOORD0;half3 n:TEXCOORD1;float4 geom:TEXCOORD2;float2 uv:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
            Vary vert(App v)
            {
                Vary o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p=v.p.xyz;
                float t=_State.y;
                if(_State.x<.5)
                    p*=1+.039*sin(p.y*7+t*4)*sin(p.x*5-p.z*3-t*2)+.025*cos(p.z*9+p.x*4-t*3);
                if(_State.x>.5 && _State.x<1.5)
                {
                    if(v.motion.x>=0)
                    {
                        float seed=frac(v.motion.x*.618034+.13);
                        p.xz*=.75+t*(.90+.72*seed);
                        p.y=max(-.08,p.y+(.19+.73*seed)*t-1.43*t*t);
                    }
                    else
                    {
                        float az=v.uv.x*6.28318;
                        p.y+=v.uv.y*v.uv.y*(.095*sin(az*5+t*9)+.065*sin(az*9-t*6));
                        p.xz*=1+.07*v.uv.y*sin(az*3-t*5);
                    }
                }
                o.ws=TransformObjectToWorld(p);
                o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(v.n);
                o.geom=float4(p,length(TransformObjectToWorldDir(float3(1,0,0),false))/max(.09,o.p.w));
                o.uv=v.uv;return o;
            }
            half4 frag(Vary i,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float air=step(2.5,_State.x),ice=step(1.5,_State.x)*(1-air),t=_State.y;
                float3 p=i.geom.xyz;
                half3 n=normalize(i.n)*IS_FRONT_VFACE(face,1,-1);
                half3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                if(dot(n,view)<0)n=-n;
                float2 mapping=ice>.5 ? float2(p.x+.46*p.z,p.y-.24*p.z)*1.38 : i.uv;
                half4 crystal=SAMPLE_TEXTURE2D(_Ice,sampler_Ice,mapping);
                float2 wave=crystal.rg*2-1;
                if(ice<.5)
                {
                    float a=dot(p,float3(5.3,7.2,2.6))+2.6*t;
                    float b=dot(p,float3(-4.8,2.1,7.5))-3.4*t;
                    wave=float2(sin(a)+.48*sin(2*b+a),cos(b)+.42*cos(2*a-b))*.21;
                }
                half3 axis=abs(n.y)>.92?half3(0,0,1):half3(0,1,0);
                half3 tang=normalize(cross(axis,n));
                n=normalize(n+(tang*wave.x+cross(n,tang)*wave.y)*lerp(.82,.42,ice));
                half facing=saturate(dot(n,view));
                float2 uv=GetNormalizedScreenSpaceUV(i.p);
                float2 bend=mul((float3x3)UNITY_MATRIX_V,n).xy;
                float thickness=lerp(.48+.52*facing,.8,ice);
                float2 shift=-bend*min(.094,i.geom.w*.27)*thickness*_Bend;
                shift.x*=_ScaledScreenParams.y/_ScaledScreenParams.x;
                float2 lookup=clamp(uv+shift,.002,.998);
                half3 transmitted=SampleSceneColor(lookup);
                half3 absorption=lerp(half3(.62,.91,.94),half3(.48,.81,.89),ice);
                half3 scatter=lerp(half3(.012,.060,.067),half3(.040,.092,.115),ice);
                half3 col=transmitted*lerp(1,absorption,thickness)+scatter*thickness*.48;
                half f=.026+.80*pow(1-facing,4.1);
                half3 reflected=reflect(-view,n);
                half3 sky=GlossyEnvironmentReflection(reflected,lerp(.055,.14,ice),1);
                col=lerp(col,sky+.055,f);
                Light sun=GetMainLight();
                half spec=pow(saturate(dot(n,SafeNormalize(sun.direction+view))),lerp(115,62,ice));
                col+=sun.color*spec*1.5;
                col+=ice*half3(.42,.61,.64)*smoothstep(.42,.80,crystal.b)*(.2+.8*facing);
                half alpha=saturate(_State.z)*lerp(.68+.18*f,.92,ice);
                if(_State.x>.5 && _State.x<1.5)
                {
                    float lace=sin(i.uv.x*69+i.uv.y*12+t*5)+.68*cos(i.uv.x*111-i.uv.y*17-t*4);
                    float opening=smoothstep(.52,.91,i.uv.y)*smoothstep(.25,1.05,lace);
                    alpha*=.62+.25*f;
                    alpha*=1-opening*.97;
                    col+=half3(.25,.35,.37)*smoothstep(.93,.99,i.uv.y)*(.45+.55*facing);
                }
                if(air>.5)
                {
                    half rim=pow(saturate(i.uv.y),3)*sin(saturate(i.uv.x)*3.14159);
                    col=lerp(transmitted,sky*.62+half3(.48,.68,.69),.08+rim*.70);
                    alpha=_State.z*(.12+.55*rim);
                }
                return half4(col,alpha);
            }
            ENDHLSL
        }
    }
}
