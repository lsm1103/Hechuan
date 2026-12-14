#ifndef HC_AIR_COLUMN
#define HC_AIR_COLUMN
// 在单位球中按 (1-r²)² 分配密度。视线两端之间的积分有解析解，
// 因而逆光转动镜头时没有步进层次，近处的门框也能把光束遮断。
float column(float3 origin,float3 dir,float lengthWS,float3 center,float3 radius)
{
    float3 u = (origin-center)/radius;
    float3 v = dir/radius;
    float iv = rcp(max(1.e-6,dot(v,v)));
    float peak = -dot(u,v)*iv;
    float3 q = u+v*peak;
    float h2 = saturate(1.-dot(q,q));
    float reach = sqrt(h2*iv);
    float2 ab = clamp((float2(0.,lengthWS)-peak)/max(.0001,reach),-1.,1.);
    float2 s = ab*ab;
    float2 primitive = ab*(1.+s*(-.6666667+.2*s));
    return reach*h2*h2*max(0.,primitive.y-primitive.x);
}

// 溪谷中光从西北云隙斜落。把视线换到与这束光平行的坐标系，仍以实际可见距离截断。
float3 valleyLightBasis(float3 p){
    return float3(dot(p,float3(.741,.672,0)),dot(p,float3(.209,-.230,.951)),dot(p,float3(.639,-.704,-.311)));
}
#endif
