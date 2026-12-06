#ifndef DOJO_STRIKE_RESIDUE
#define DOJO_STRIKE_RESIDUE
TEXTURE2D(_StrikeAtlas); SAMPLER(sampler_StrikeAtlas);
float4 _StrikePoint[4], _StrikeAxis[4], _StrikeNormal[4];
int _StrikeCount;
TEXTURE2D(_StrikeSky); SAMPLER(sampler_StrikeSky);

void ApplyStoneStrikes(float3 world,float3 geomN,float3 view,float3 relief,
                       inout half3 albedo,inout float roughness,inout float wet,
                       inout float3 f0,inout float3 emission)
{
    [loop] for(int k=0;k<_StrikeCount;k++)
    {
        float4 contactPoint=_StrikePoint[k], axis=_StrikeAxis[k], plane=_StrikeNormal[k];
        float age=_Time.y-axis.w;
        float3 delta=world-contactPoint.xyz;
        if(age<0 || age>4.8 || dot(delta,delta)>plane.w*plane.w*1.8)continue;
        float depth=dot(delta,plane.xyz);
        float bind=(1-smoothstep(.085,.22,abs(depth)))*smoothstep(-.04,.54,dot(geomN,plane.xyz));
        if(bind<.01)continue;
        float2 q=float2(dot(delta,axis.xyz),dot(delta,cross(plane.xyz,axis.xyz)))/plane.w;
        if(max(abs(q.x),abs(q.y))>.992)continue;
        float kind=contactPoint.w;
        float2 tile=float2(kind==2 || kind==4?1:0,kind<3?1:0);
        float2 uv=(tile+.5+q*.495)*.5;
        half3 mask=SAMPLE_TEXTURE2D(_StrikeAtlas,sampler_StrikeAtlas,uv).rgb;
        float fade=1-smoothstep(3.6,4.8,age);
        float grain=saturate(.45+(relief.b-.41)*1.7);
        float grow=kind==1?age*7:kind==2?age*1.35:kind==3?age*19:age*1.70;
        float coverage=bind*fade*smoothstep(mask.b-.07,mask.b+.075,grow);
        float coat=coverage*mask.r;
        if(kind==1)
        {
            albedo*=1-coat*.82;
            roughness=lerp(roughness,.89,coat);
            float heat=pow(mask.g,1.48)*coverage*exp(-age*3.65)*(.20+.90*grain);
            emission+=float3(1.02,.22,.034)*heat+
                      float3(.16,.034,.008)*coat*exp(-age*4);
        }
        else if(kind==2)
        {
            float needles=coverage*mask.g;
            albedo=lerp(albedo,half3(.37,.43,.44),saturate(coat*(.55+.36*grain)+needles*.46));
            roughness=lerp(roughness,.37,coat);
            f0=lerp(f0,float3(.043,.052,.055),coat);
            emission+=float3(.095,.114,.121)*(needles*.64+coat*.44)*(.55+.45*grain);
        }
        else if(kind==3)
        {
            float leader=exp(-max(0,age-.013)*49)+.58*exp(-abs(age-.103)*74);
            float fringe=saturate(mask.r-mask.g*.68)*(.5+.5*grain);
            emission+=coverage*fringe*float3(.20,.24,.35)*leader;
            albedo*=1-coat*.82;
            emission+=coverage*mask.g*(float3(2.15,2.43,3.02)*leader+
                                      float3(.32,.095,.025)*.19*exp(-age*13));
        }
        else
        {
            albedo*=1-coat*.59;roughness=lerp(roughness,.085,coat*.95);
            wet=max(wet,coat*.52);f0=lerp(f0,float3(.045,.049,.050),coat);
            float2 slope=float2(relief.r-.5,relief.g-.5);
            float3 bitangent=cross(plane.xyz,axis.xyz);
            float3 filmNormal=normalize(lerp(geomN,plane.xyz,.24)+(axis.xyz*slope.x+bitangent*slope.y)*.36);
            float3 reflected=reflect(-view,filmNormal);
            float2 skyUV=float2(atan2(reflected.z,reflected.x)*.15915494+.50,acos(clamp(reflected.y,-1,1))*.31831);
            float3 radiance=exp2(5*SAMPLE_TEXTURE2D(_StrikeSky,sampler_StrikeSky,skyUV).rgb)-1;
            float fres=.021+.45*pow(1-saturate(dot(view,geomN)),4);
            float3 sheen=(radiance/(1+radiance))*min(fres,.28)*float3(.23,.28,.32);
            float window=pow(saturate(dot(reflected,normalize(float3(-.42,.36,-.84)))),12);
            sheen+=float3(.010,.013,.014)*window*(.35+.65*grain);
            emission+=coverage*(sheen*(mask.r*.86)+mask.g*float3(.039,.054,.060)*(.21+.73*grain));
        }
    }
}
#endif


