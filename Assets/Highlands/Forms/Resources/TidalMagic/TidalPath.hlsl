#ifndef DOJO_TIDAL_PATH
#define DOJO_TIDAL_PATH
float hash31(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
#endif
