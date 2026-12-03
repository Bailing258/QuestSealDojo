Shader "Dojo/Frost Facets"
{
    Properties { _Ice ("Crystal inclusions", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Ice); SAMPLER(sampler_Ice);
            struct Input { float4 p:POSITION; float3 n:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; float3 local:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Out vert(Input v)
            {
                Out o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.p.xyz);o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n);o.local=v.p.xyz;return o;
            }
            half4 frag(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.n);
                half3 v=normalize(GetWorldSpaceViewDir(i.world));
                half edge=pow(1-saturate(dot(n,v)),3);
                half facing=dot(n,half3(.47,.63,.61));
                half tip=saturate(i.local.y);
                half3 c=lerp(half3(.009,.045,.22),half3(.11,.62,.83),saturate(.44+.52*facing+.16*tip));
                half3 reflectDir=reflect(-v,n);
                float2 section=float2(i.local.x+.57*i.local.z+.18*i.local.y,i.local.y-.32*i.local.z);
                float2 parallax=float2(reflectDir.x,reflectDir.y)*.045;
                half grain=SAMPLE_TEXTURE2D(_Ice,sampler_Ice,section*1.12+parallax).r;
                half flaws=SAMPLE_TEXTURE2D(_Ice,sampler_Ice,section*2.08-parallax).r;
                c*=.64+.61*grain;
                c+=half3(.13,.29,.31)*pow(grain,3)*(.5+.5*tip);
                c+=half3(.075,.13,.17)*pow(flaws,6);
                c+=half3(.31,.73,.80)*edge;
                c+=half3(.45,.64,.68)*pow(saturate(dot(reflectDir,normalize(half3(.38,.65,.54)))),18);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
