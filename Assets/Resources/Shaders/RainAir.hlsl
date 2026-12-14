#ifndef HC_RAIN_AIR
#define HC_RAIN_AIR
#include "AirColumn.hlsl"
float _HighPass;
float4 _GameEye;
// 近处挡住人物的静物才按距离剔除。倒影机、剧情和远景不会沿用玩家的视线。
void ClearSight(float3 p,float3 view,float2 pixel,float d){
    if(_Foot.w<.5||d>11.8||abs(_GameEye.y-_WorldSpaceCameraPos.y)>.005)return;
    float3 viewAxis=_Foot.xyz+float3(0,1.02,0)-_WorldSpaceCameraPos;
    float u=dot(-view,viewAxis)/max(.0001,dot(viewAxis,viewAxis));
    if(d<1.52 && u<.571 && p.y>_Foot.y+.058){
        float speck=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
        clip(smoothstep(1.013,1.52,d)-speck-.001);
    }
    if(u<-.06||u>.946||p.y<_Foot.y+.086)return;
    float3 edge=-view-u*viewAxis;
    edge.y*=.623;
    float radius=lerp(1.63,.47,smoothstep(.13,.901,u));
    float visible=smoothstep(radius,radius+.227,length(edge));
    visible*=smoothstep(.74,1.263,d);
    if(visible<.999){
        float seed=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
        clip(visible-seed-.002);
    }
}
// 低处堆积的岚气随高度消散。日照开口偏西，林海背面保留灰蓝反差。
float3 RainAir(float3 rgb,float3 p,float d,float3 v){
    float range=max(0,d-6.2);
    float high=_HighPass;
    float sky=saturate(dot(-v,normalize(float3(-.431,.199,.95))));
    float2 coords=float2(p.x*.0048+p.z*.0032+_Tide*.00062,p.y*.023+p.z*.001663);
    float3 cloud=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,coords).rgb;
    // 低处只在山坳积雾，山脊与晴口仍有清楚的前后明暗关系。
    float level=lerp(2.75,-9.26,high)+8.123*(cloud.g+cloud.r-.98);
    float vapour=exp(-abs(p.y-level)*lerp(.147,.133,high));
    float shadow=smoothstep(.34,.948,cloud.r+.343*cloud.g-.045);
    float mist=lerp(.00392,.00166,high)+vapour*.00165+smoothstep(76.,380.,range)*.00079;
    float f=1-exp(-range*mist);
    float layer=exp(-abs(p.y-9.42-14.18*(cloud.b-.5))*.113);
    f+=smoothstep(19,146,range)*(1-f)*(.017+.239*vapour+.094*layer)*shadow;
    float3 ash=lerp(float3(.178,.252,.351),float3(.242,.318,.427),high);
    float ray=sky*sky;ray=ray*ray;ray*=ray;
    float3 farAir=lerp(ash,_Dust.rgb,.247*ray*ray*ray);
    float3 nearAir=lerp(float3(.073,.106,.143),farAir,saturate(smoothstep(48,464,d)+.061*ray+vapour*.091));
    float3 c=lerp(rgb,nearAir,saturate(f));
    // 山涧上方两团低云沿着谷地延伸。按眼睛与可见物之间实际穿行的厚度求消光。
    // 近处松枝和石阶不在雾内。远处的树冠越靠近谷底，越被后方返光淹没。
    if(high>.5 && _WorldSpaceCameraPos.z<101. && d>12.){
        float3 eyeWS=_WorldSpaceCameraPos;
        float river=column(eyeWS,-v,d,float3(-32.,-16.4,52.),float3(52.,19.6,51.3));
        float cleft=column(eyeWS,-v,d,float3(-38.6,.73,136.7),float3(89.8,28.2,94.2));
        float optical=(.0107*river+.0068*cleft)*smoothstep(12.,39.,d)*(1.-smoothstep(82.,100.,eyeWS.z));
        float3 bounce=lerp(float3(.132,.172,.192),float3(.342,.348,.335),.31+.53*ray);
        c=lerp(c,bounce,1.-exp(-optical));
        if(eyeWS.z<51.&&v.z<-.06){
            float3 axis=valleyLightBasis(-v);
            float shafts=column(valleyLightBasis(eyeWS-float3(-14.29,7.96,39.95)),axis,d,0.,float3(4.69,6.03,28.3));
            shafts+=.82*column(valleyLightBasis(eyeWS-float3(-21.73,7.16,42.95)),axis,d,0.,float3(1.77,3.62,24.5));
            shafts+=.68*column(valleyLightBasis(eyeWS-float3(-10.89,7.96,36.95)),axis,d,0.,float3(.89,2.34,23.6));
            float east=smoothstep(.06,.59,-v.z)*(1.-smoothstep(26.,51.,eyeWS.z))*smoothstep(12.,23.,d);
            c+=float3(1.,.871,.68)*east*(1.-exp(-.0142*shafts));
        }
    }
    c+=ray*ray*ray*ray*ray*ray*float3(.086,.076,.065)*smoothstep(118,404,d);
    // 色阶只压高光顶部。阴天建筑、石缝和湿地也能分开读。
    c=(c*(2.026*c+.147))/(c*(1.89*c+.851)+.161);
    float y=dot(c,float3(.25,.65,.10));
    c=lerp(c,y.xxx,lerp(.146,.118,high));
    // 远山保存空气色，近景的暗部留在木檐下。阴影偏蓝，灯纸仍是暖色。
    float edge=(1-smoothstep(11,84,d))*(1-smoothstep(.106,.743,y));
    c*=lerp(1.,lerp(float3(.782,.819,.855),float3(.916,.94,.986),high),edge);
    // 山口阴天的散射光照进松皮裂隙，封闭洞厅仍保留暗部。
    float wash=high*(1.-smoothstep(82,98,p.z));
    float deep=1-smoothstep(.032,.213,y);
    c+=wash*deep*(float3(.0054,.0064,.0066)+.35*c);
    return max(0,c-.00263);
}
#endif
