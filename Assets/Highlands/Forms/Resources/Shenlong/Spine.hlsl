#ifndef DOJO_DRAGON_SPINE
#define DOJO_DRAGON_SPINE
// Sample both shaders on the same distance-parametrised centreline.
float3 SpinePoint(float u)
{
    float at=clamp(u,0,1)*27;
    int i=min(26,(int)at);
    return lerp(_Spine[i].xyz,_Spine[i+1].xyz,at-i);
}
void SpineBasis(float u,out float3 along,out float3 up,out float3 side)
{
    along=SafeNormalize(SpinePoint(u-.025)-SpinePoint(u+.025));
    float3 guide=abs(along.y)>.985?float3(0,0,1):float3(0,1,0);
    side=SafeNormalize(cross(along,guide));
    up=cross(side,along);
    float at=saturate(u)*27;int j=min(26,(int)at);
    float bank=lerp(_Spine[j].w,_Spine[j+1].w,at-j);
    float cb,sb;sincos(bank,sb,cb);
    side=side*cb+up*sb;up=cross(side,along);
}
float DragonSection(float x){return saturate((.958-x)/1.95);}
float LiveSection(float u){return smoothstep(_DragonFX.x-.035,_DragonFX.x+.014,u)*(1-smoothstep(_DragonFX.y-.04,_DragonFX.y+.035,u));}
float3 BendDragon(float3 p,float attach,out float3 axis,out float3 up,out float3 side)
{
    float u=DragonSection(attach);
    SpineBasis(u,axis,up,side);
    float head=smoothstep(.68,.93,attach);
    float3 pos=SpinePoint(u)+(axis*(p.x-(.958-u*1.95))+up*(p.y-.185*head)+side*(p.z-.027*head))*_Shape.z;
    float lock=smoothstep(.58,.825,attach);
    if(lock>0){
        float3 f,h,b;SpineBasis(.047,f,h,b);float3 delta=p-_Snout.xyz;
        pos=lerp(pos,SpinePoint(0)+(f*delta.x+h*delta.y+b*delta.z)*_Shape.z,lock);
        axis=normalize(lerp(axis,f,lock));side=normalize(lerp(side,b,lock));up=normalize(cross(side,axis));
    }
    return pos;
}
#endif
