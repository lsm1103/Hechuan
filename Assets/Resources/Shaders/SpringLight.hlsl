#ifndef HC_SPRING_LIGHT
#define HC_SPRING_LIGHT
// 限定在洞壁之内。按每个表面的位置求光口大小，进门、摇臂和镜面相机都用同一套照明。
float UnderSpring(float3 p){
    return _HighPass*smoothstep(88.8,97.7,p.z)*(1-smoothstep(158,170,p.z))*
        smoothstep(6,12,p.x)*(1-smoothstep(51,57,p.x))*(1-smoothstep(27,35,p.y));
}
float Opening(float3 p,float3 skylight,float3 slope,float2 radius){
    float2 d=(p.xz-skylight.xz+(skylight.y-p.y)*slope.xz)/radius;
    return rcp(1+dot(d,d)*1.9);
}
float3 SpringLighting(float3 color,float3 base,float3 p,float3 n,float3 v,float wet,float occlusion,float glow,float copper){
    float indoor=UnderSpring(p);
    if(indoor<.002)return color;
    float3 up=SafeNormalize(float3(.31,1,-.24));
    float3 side=SafeNormalize(float3(.79,1,.34));
    float opening=Opening(p,float3(36.11,34.13,130),float3(.274,0,-.281),float2(10.23,10.07));
    float fall=Opening(p,float3(41.31,20.97,147.84),float3(.89,0,.45),float2(7.76,5.28));
    float rift=Opening(p,float3(32.6,19.94,112),float3(.72,0,-.62),float2(6.84,9.43));
    float portal=1-smoothstep(93,106,p.z);
    float3 R=reflect(-v,n);
    float facing=saturate(dot(n,v));
    float fresnel=.036+.964*pow(1-facing,4.37);
    // 钟身绕梁下的轴摆动。旧铜的斑驳随金属走，水光与天窗固定在洞厅。
    float3 coat=copper>.01?TransformWorldToObject(p):p;
    float3 speck=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,(coat.xy+coat.z*float2(.29,.314))*.365).rgb;
    float beam=(.231+.913*saturate(dot(n,up)))*opening*1.28+
       (.17+1.586*saturate(dot(n,side)))*fall+
       (.116+.812*saturate(dot(n,up)))*rift+.392*portal;
    float3 ambient=float3(.092,.145,.166)*(.697+.378*n.y)+float3(.083,.132,.166)*smoothstep(111,124,p.z);
    float3 light=ambient+float3(.674,.886,.976)*beam*(.711+.44*speck.y);
    float3 warm=float3(1,.397,.102);
    float3 metal=base;
    if(copper>.01){
        float3 grit=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,(coat.xy+coat.z*float2(.092,.441))*3.85).rgb;
        float rust=smoothstep(.478,.779,.487*speck.g+.286*speck.r+.262*grit.g+.109*grit.b);
        metal=lerp(base*float3(.492,.481,.474),float3(.027,.069,.061),.677*rust);
        metal*=.51+.712*grit.y;
        n=SafeNormalize(n+TransformObjectToWorldDir(grit-.5,false)*.274);
        R=reflect(-v,n);facing=saturate(dot(n,v));
    }
    float3 lit=metal*light*(.56+.44*occlusion);
    float skyReflection=pow(saturate(dot(R,side)),12.)*(.173+fall*1.125)+pow(saturate(dot(R,up)),9.2)*opening;
    float3 silver=float3(.51,.764,.844);
    float broader=pow(saturate(dot(R,SafeNormalize(float3(.23,.22,.92)))),13.);
    float highlights=(.024+.621*fresnel)*(.21+.737*wet)*smoothstep(.124,.899,speck.r+.14*speck.g);
    lit+=silver*highlights*(.141+skyReflection*1.663+.841*broader*opening)*(1-.67*copper);
    float shoulder=smoothstep(13.72,16.42,p.y)*smoothstep(29.17,31.55,p.x);
    float crown=pow(saturate(dot(n,SafeNormalize(side+v))),18.)*shoulder;
    lit+=copper*(silver*pow(1-facing,2.84)*(.021+.097*fall)+skyReflection*float3(.61,.616,.494)*.24+.284*crown*silver);
    float3 lamp=0;
    [unroll]for(int j=0;j<8;j++){
        float3 ray=_Watch[j].xyz-p;
        float d2=dot(ray,ray);
        float3 dir=ray*rsqrt(d2+.001);
        float energy=_Watch[j].w*max(0,rcp(.481+d2)-.0156);
        float sharp=saturate(dot(R,dir));
        sharp*=sharp;sharp*=sharp;sharp*=sharp;sharp*=sharp;
        lamp+=energy*(metal*(.49+2.07*saturate(dot(dir,n)))+sharp*(wet*1.21+.37*copper));
    }
    lit+=warm*(lamp+base*glow*.939);
    // 钟楼和灯笼背面保留原本的阴影层次，岩石反射水下返光。
    lit+=color*float3(.128,.146,.158)*(1-copper*.65);
    return lerp(color,max(0,lit),indoor);
}
#endif
