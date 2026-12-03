Shader "Dojo/Spell Flow"
{
    Properties { _Noise("Flow grain",2D)="gray"{} _Flow("Motion",Vector)=(0,0,0,1) _Ink("Colour",Color)=(1,1,1,1) _Light("Highlight",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Flow;  // stage, family, playhead, strength
                half4 _Ink, _Light;
            CBUFFER_END
            struct In { float4 pos:POSITION; float4 data:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float2 look:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            static const float tau=6.2831853;
            float2 radial(float a) {return float2(cos(a),sin(a));}
            float3 polar(float radius,float a,float y) {float2 p=radial(a)*radius;return float3(p.x,y,p.y);}
            float3 trajectory(float q,float id,float seed,float t)
            {
                float a=id*2.39996, family=_Flow.y;
                if(_Flow.x<.5) // Wind inward along the wand's axis.
                {
                    float spin=family==5?-1:1;
                    float2 xy=radial(a+spin*(q*(2.1+seed*2)-t*(2+seed)))*(.14+.83*(1-q)*(1-q));
                    if(family==1)xy.y+=.17*sin(q*5.8-t*2.3+a)*(1-q);
                    if(family==4)xy=lerp(radial(a)*(.9-.83*q),xy,.23);
                    return float3(xy,-.92+1.09*q+.065*sin(a+q*5+t));
                }
                if(_Flow.x<1.5) // q travels from the head towards the trailing end.
                {
                    if(id<3)
                    {
                        float lane=id-1;
                        float2 bend=float2(sin(6*q-t*8+lane)*(.13+.14*q),cos(8*q-t*7+lane)*.13);
                        return float3(q*bend+radial(1.9*lane+q*4)*lane*.028,-q*(3.85-.34*abs(lane)));
                    }
                    float spread=(.08+.28*sin(q*3.14159)+.50*q)*(.58+.60*seed);
                    float2 xy=radial(a+q*(family==2?9.2:4.4)-t*5.3)*spread;
                    if(family==1)xy=spread*float2(sin(a+q*5-t*3),.68*sin(q*8-t*4+a*.4));
                    if(family==4)xy=radial(a)*(.08+.49*q)+.035*radial(a+q*9-t*2);
                    if(family==0)xy.y+=q*q*(.42+.25*sin(q*8+a-t*5));
                    if(family==3) xy+=float2(sin(q*23+a),cos(q*17+a))*.13*q;
                    return float3(xy,-q*(3.0+.9*seed));
                }
                float rise=4*q*(1-q);
                if(family<.5) // Hot gases curl upwards as the outer sparks fall away.
                {
                    float angle=a+.20*sin(q*3+a);
                    float r=.02+q*(1.28+1.34*seed);
                    float h=.085+q*(1.85+1.47*sin(19*seed))-q*q*1.68;
                    float3 ember=polar(r,angle,max(.025,h));
                    ember.z+=q*.33;
                    return ember;
                }
                if(family<1.5) // Droplets crest, then fold back under gravity.
                {
                    if(id>=8 && id<12)
                        return polar(.74+.74*t+.07*seed,a+q*4.2,.06+.045*sin(q*4+a));
                    return polar(.035+q*(1.10+.53*seed),a+.48*q+.14*sin(a+q*5),.06+rise*(.52+.72*seed));
                }
                if(family<2.5) // Air travels around and up the expanding column.
                {
                    float lane=fmod(id,3);
                    float path=lane<.5 ? .20 : lane<1.5 ? 1.28 : 3.98;
                    path+=.12*floor(id/3)+q*(6.1+.66*lane)-t*(2.45+.16*lane);
                    return polar((.23+.73*q+.22*sin(q*4.4))*(.82+.27*seed),path,.08+q*(1.58+.48*seed));
                }
                if(family<3.5) // Each discharge traces a new branched path downwards.
                {
                    float k=q*6,cell=floor(k), f=frac(k);
                    float tick=floor(t*6+seed*.6);
                    float jag=lerp(sin(cell*15.31+a+tick),sin((cell+1)*15.31+a+tick),f)*.18;
                    return polar(.1+seed*.88+jag,a+jag*.65,(1-q)*(1.62+seed*.8)+.06);
                }
                if(family<4.5) // Ice propagates in low veins; the fine fragments lift above them.
                    return polar(.08+q*(.77+.83*seed),a+.18*sin(floor(q*5)+a)*q,.055+q*q*(id<12 ? .10 : .54+seed*.8));
                // Starlight collapses from offset orbits into a single point.
                return polar((1-q)*(.8+seed*.72)+.035,a+q*4.4+t*.7,.09+(1-q)*(.22+seed*.70)+.36*rise);
            }
            Out vert(In v)
            {
                Out o; UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float u=v.data.x,side=v.data.y,id=v.data.z,seed=v.data.w,t=_Flow.z;
                float spark=step(12,id),fine=step(5,id),impact=step(1.5,_Flow.x);
                float progress,span,envelope;
                if(impact>.5)
                {
                    progress=(t-seed*.18)*(1.24+seed*.43);
                    span=lerp(.38+.20*seed,.028+.034*seed,spark);
                    envelope=smoothstep(-.018,.09,progress)*(1-smoothstep(.77,1.23,progress));
                    if(_Flow.y==0)
                    {
                        progress=(t-.018-.11*seed)*(1.52+.28*seed);
                        span=.026+.091*seed;
                        envelope=smoothstep(0,.05,progress)*(1-smoothstep(.54,1.02,progress));
                    }
                    if(_Flow.y==3){progress=frac(t*2.9+seed*.77)*1.36;span=lerp(.77,.08,spark);envelope*=1-smoothstep(.80,1,t);}
                    if(_Flow.y==1 && id>=8 && id<12)
                    {
                        progress=(t-.43-seed*.11)*2.4;span=.46;
                        envelope=smoothstep(0,.18,progress)*(1-smoothstep(.68,1.32,progress))*.52;
                    }
                }
                else
                {
                    progress=frac(t*(_Flow.x<.5?.73:1.29)+seed+id*.081)*1.44;
                    span=lerp(.55+.27*seed,.042+.052*seed,spark);
                    envelope=smoothstep(0,.15,progress)*(1-smoothstep(.97,1.43,progress));
                    if(_Flow.x==1 && id<3){progress=1;span=1;envelope=1;}
                }
                float q=saturate(progress-span+span*u);
                float3 p=trajectory(q,id,seed,t);
                float3 tangent=trajectory(q+.009,id,seed,t)-p;
                float3 eye=TransformWorldToObject(GetCameraPositionWS())-p;
                float3 transverse=cross(tangent,eye);
                transverse*=rsqrt(max(1e-9,dot(transverse,transverse)));
                float profile=pow(max(.0001,sin(u*3.14159)),.72);
                float width=lerp(.076+.026*seed,.018+.015*seed,fine);
                if(id<3 && impact>.5)width*=(_Flow.y==1 || _Flow.y==2)?2.55:1.68;
                if(fine>.5 && spark<.5)envelope*=.66;
                if(spark>.5) width=.016+.015*seed;
                if(_Flow.y==3) width*=.53;
                if(_Flow.x<1.5) width*=1.55;
                if(_Flow.y==0 && impact>.5)width=.009+.011*seed;
                if(_Flow.x==1 && id<3)width=(id==1?.145:.051)*(1-.85*q);
                p+=transverse*(side*width*profile);
                o.pos=TransformObjectToHClip(p);
                o.uv=float4(u,side,seed,envelope*profile*_Flow.w);
                o.look=float2(fine,(_Flow.x==1 && id<3)?-1:spark);return o;
            }
            half4 frag(Out i):SV_Target
            {
                float u=i.uv.x,s=i.uv.y,seed=i.uv.z, t=_Flow.z;
                half grain=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,float2(u*.83-t*.90+seed,s*.21+seed)).r;
                half axis=1-abs(s);
                half core=pow(saturate(1-abs(s+(grain-.5)*.36)),5);
                half fibre=.5+.5*sin(s*21+grain*8-u*11+t*7);
                half density=saturate(axis*(.13+.39*fibre+.64*grain)+core*.62);
                half alpha=saturate(density*i.uv.w);
                if(i.look.y<-.5)
                {
                    half hot=core*(1-u*.66);
                    half3 ray=lerp(_Ink.rgb,_Light.rgb,hot*.75+.18);
                    return half4(ray*(.8+1.85*hot)*alpha,alpha*.60);
                }
                if(_Flow.y<2.5)
                {
                    // Let the simulated material carry the body, keeping only glints and airborne flecks.
                    half strands=lerp(.14h,.48h,i.look.y);
                    if(_Flow.y==2)strands=lerp(.29h,.49h,i.look.y);
                    if(_Flow.x<.5)strands*=.60h;
                    alpha*=strands;
                }
                if(_Flow.y==0 && _Flow.x>1.5)
                    return half4(lerp(half3(1,.15,.016),half3(1,.92,.59),core)*density*i.uv.w*1.7,density*i.uv.w*.82);
                half3 color=lerp(_Ink.rgb,_Light.rgb,saturate(core*.87+grain*.21+i.look.y*.18));
                return half4(color*alpha*(1.13+core*.47),alpha*.83);
            }
            ENDHLSL
        }
    }
}
