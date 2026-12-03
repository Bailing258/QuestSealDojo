Shader "Dojo/Elemental Surface"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Frame ("Frame", Vector) = (0,0,0,0)
        _Tone ("Tone", Color) = (1,1,1,1)
        _Mix ("Color transfer", Range(0,1)) = 0
        _Contact ("Contact plane", Vector) = (0,0,0,0)
        _Viewer ("Viewer", Vector) = (0,0,0,0)
        _Shear ("Disk rotation", Vector) = (0,0,0,0)
        _Cinders ("Contact ember temperature", Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Frame;
                float4 _Contact, _Viewer, _Shear;
                half4 _Tone;
                half _Mix;
                half _Cinders;
            CBUFFER_END
            struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(world);
                // The playable terrace uses a simplified collider under its uneven paving stones.
                float distance=dot(_Contact.xyz,world)+_Contact.w-.19*_Contact.y;
                if (distance<0 && _Contact.y>0 && dot(_Viewer.xyz,_Contact.xyz)+_Contact.w>.08)
                {
                    float3 ray=_Viewer.xyz-world;
                    float3 floorPoint=world+ray*saturate(-distance/max(.001,dot(ray,_Contact.xyz)));
                    float4 floorClip=TransformWorldToHClip(floorPoint);
                    // Preserve the atlas projection and its perspective interpolation in each eye.
                    o.pos.z=floorClip.z/max(.0001,floorClip.w)*o.pos.w;
                }
                o.uv=v.uv; o.color=v.color; return o;
            }
            float2 atlasUV(float2 uv, float index)
            {
                float rows=_Frame.w>1.5 ? 8 : 4;
                return (float2(fmod(index,8),rows-1-floor(index/8)) + lerp(.004,.996,uv))/float2(8,rows);
            }
            half4 shade(float2 uv)
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                if(_Cinders>=0)
                {
                    half3 ash=lerp(half3(.013,.009,.008),half3(.069,.040,.025),c.r);
                    half3 live=half3(2.1,.45,.053)*c.g*_Cinders;
                    return half4((ash+live)*c.a,c.a);
                }
                half peak=max(c.r,max(c.g,c.b));
                half3 dyed=peak*lerp(_Tone.rgb,half3(1,1,1),saturate((peak-.58h)*2.38h)*.76h);
                half3 rgb=lerp(c.rgb,dyed,_Mix);
                return half4(_Frame.w>.5 ? rgb : rgb*c.a,c.a);
            }
            half4 frag(Output i):SV_Target
            {
                half4 pixel;
                if (_Frame.w > .5)
                {
                    pixel=lerp(shade(atlasUV(i.uv,_Frame.x)),shade(atlasUV(i.uv,_Frame.y)),_Frame.z);
                    float2 edge=min(i.uv,1-i.uv);
                    float softBox=smoothstep(0,.075,min(edge.x,edge.y));
                    float softRad=1-smoothstep(.38,.50,length(i.uv-.5));
                    pixel*=softBox*lerp(1,softRad,.45);
                    // Gentle warm highlight shoulder so hot explosion cores never clip into a flat white sticker
                    pixel.rgb=(pixel.rgb*(2.2h*pixel.rgb+.06h))/(pixel.rgb*(1.9h*pixel.rgb+.48h)+.12h);
                }
                else
                {
                    float2 uv=i.uv;
                    if(_Shear.y>.5)
                    {
                        float2 p=uv-.5;
                        float ring=length(p);
                        float angle=_Shear.x*(.18+.63*exp(-ring*7));
                        float sn,cs;sincos(angle,sn,cs);
                        uv=.5+float2(cs*p.x-sn*p.y,sn*p.x+cs*p.y);
                    }
                    pixel=shade(uv);
                }
                pixel.rgb*=i.color.rgb;
                return pixel*(i.color.a*_Tone.a);
            }
            ENDHLSL
        }
    }
}
