Shader "Hechuan/Spring"
{
    Properties { _Ripples("潭面双层水纹", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+40" }
        Cull Off ZWrite On Blend Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SpringReflection); SAMPLER(sampler_SpringReflection);
            TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);

            // 倒影是否就绪、引灯亮起比例、击钟后秒数、静水面高度。
            float4 _SpringMirror;
            float4 _Watch[8];
            float _Tide;

            struct Pond
            {
                float4 positionCS : SV_POSITION;
                float4 screen : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 slope : TEXCOORD2;
            };
            static const float2 fallFoot = float2(40.47,146.44);
            static const float2 bellFoot = float2(30.16,144.05);

            // 顶点与水面着色共用同一波包。x 是离主弧的有符号距离，y 是振幅，单位均为米。
            float2 BellPacket(float d)
            {
                float t = clamp(_SpringMirror.z,0.,10.);
                float u = d - 3.56*t - 3.49;
                float env = .022*smoothstep(0.,.31,t) * exp2(-.40*t - .51*u*u);
                return float2(u,env);
            }

            // xy 给出法线的水平分量，z 给出水下折射光的汇聚和发散。
            // 在片元上求斜率，避免约四分之一米一格的三角面抹掉薄波和反向的暗坡。
            float3 BellSurface(float2 p, float2 grain)
            {
                if (_SpringMirror.z <= 0.) return float3(0.,0.,0.);
                float2 q = p-bellFoot;
                float d = max(.02,length(q));
                float2 packet = BellPacket(d);
                float u = packet.x;
                float w = 4.81*u;
                float s,c;
                sincos(w,s,c);
                float slope = 4.81*c-.707*u*s;
                // 高斯包裹的径向波：负拉普拉斯为 -(h'' + h'/d)。
                float bend = (23.843-.5*u*u)*s + 6.801*u*c - slope/d;

                // 毫米级伴波随主波起落，背坡稍重。波纹已有的水流让光斑沿弧断续。
                float s2,c2;
                sincos(2.*w+.46*grain.x+.29*grain.y,s2,c2);
                float tail = (.109+.063*smoothstep(-.16,.91,-u))*(1.+.43*grain.x);
                slope += tail*(9.62*c2-.707*u*s2);
                bend += tail*((93.25-.5*u*u)*s2+13.602*u*c2);
                return packet.y*float3(-slope*q/d,bend);
            }

            // 长波由水面网格承担。位移和切线来自同一条波，镜中倒影跟着波峰一起偏折。
            Pond vert(float3 positionOS : POSITION)
            {
                Pond o;
                float3 p = TransformObjectToWorld(positionOS);
                float2 s = p.xz - fallFoot;
                float r = max(.02,length(s));
                float2 k = float2(1.96,3.11);
                float a = dot(s,k) - 1.25*_Tide;
                float b = r*5.53 - 5.12*_Tide + .37*sin(dot(s,float2(.73,.24)));
                float height = .014 / (1.0+.067*r*r);
                float3 ripple = float3(.0023*sin(a)+height*sin(b),
                                       .0023*cos(a)*k + height*5.53*cos(b)*s/r);

                float2 packet = BellPacket(max(.02,length(p.xz-bellFoot)));
                ripple.x += packet.y*sin(4.81*packet.x);
                p.y += ripple.x;
                o.positionWS = p;
                o.slope = -ripple.yz;
                o.positionCS = TransformWorldToHClip(p);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            // 两道斜率场交叉行进。潭深处水纹小，落泉旁受溅水搅动。
            half4 frag(Pond i) : SV_Target
            {
                float t = _Tide;
                float2 p = i.positionWS.xz;
                float3 eye = normalize(_WorldSpaceCameraPos - i.positionWS);
                float3 wind = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,
                                                p*.032 + float2(-.0018,.0025)*t).rgb-.5;
                float2 edge = p-fallFoot;
                float2 local = float2(dot(edge,float2(.857,-.515)),dot(edge,float2(.515,.857)));
                float impact = length(local*float2(.68,1.25));
                float rough = 1.0/(1.0+.392*impact*impact);
                float2 swirl = wind.rg*.118 + float2(.012,-.008)*t;
                float2 uv0 = p * float2(.093,.149) + swirl*.42;
                float2 uv1 = float2(.83*p.x+.558*p.y,.83*p.y-.558*p.x)*.105
                           + float2(-.021,.007)*t + wind.gb*.042;
                float2 large = SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,uv0).rg-.5;
                float2 small = SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,uv1).ba-.5;
                small = float2(.83*small.x-.558*small.y,.558*small.x+.83*small.y);
                float2 slope = i.slope + (.089*large+.059*small)*(.92+wind.g*.43+rough*2.17);
                float crest = 13.2*impact - 7.3*t + 2.33*wind.b + 1.37*large.x;
                slope += .062*rough*sin(crest)*edge/max(.05,length(edge));
                float3 pulse = BellSurface(p,large+small*.46+wind.rb*.45);
                slope += pulse.xy;
                float3 n = normalize(float3(slope.x,1.,slope.y));
                float3 ray = reflect(-eye,n);
                float grazing = 1.-saturate(dot(eye,n));
                float g2 = grazing*grazing;
                float fresnel = .041+.128*grazing+.707*g2*g2*grazing;

                // 倒影机朝向随主镜头俯仰翻转，法线扰动则要先投到当前镜头的横纵轴。
                float2 uv = i.screen.xy/i.screen.w;
                uv.y = 1.-uv.y;
                float2 right = normalize(UNITY_MATRIX_V[0].xz);
                float2 side = float2(dot(right,slope),dot(float2(-right.y,right.x),slope));
                float2 shift = side*float2(.174,.373)*(.61+.73*grazing);
                float2 bounds = min(uv,1.-uv);
                shift *= smoothstep(0.,.048,min(bounds.x,bounds.y));
                float2 spread = float2(.00042,.00151)*(1.+rough*2.4+grazing);
                float3 mirror = SAMPLE_TEXTURE2D(_SpringReflection,sampler_SpringReflection,
                                                   saturate(uv+shift)).rgb*.62;
                mirror += SAMPLE_TEXTURE2D(_SpringReflection,sampler_SpringReflection,
                                            saturate(uv+.86*shift-spread)).rgb*.205;
                mirror += SAMPLE_TEXTURE2D(_SpringReflection,sampler_SpringReflection,
                                            saturate(uv+1.08*shift+spread)).rgb*.175;

                float3 deep = lerp(float3(.004,.012,.015),float3(.013,.034,.037),
                                   saturate(.53+wind.r+.44*wind.b+.137*large.x));
                float bridge = abs(p.x - clamp(25.1+.27*(p.y-120.53),25.1,30.16));
                deep *= lerp(.42,1.,smoothstep(1.13,3.77,bridge));
                // 凸面聚光、凹面散光。只重新分配潭内的透射光，掠射看水或接近飞沫时减弱。
                float transmission = smoothstep(.06,.48,eye.y)*(1.-.83*rough);
                float focus = pulse.z*transmission*(2.33+.58*large.y+.46*wind.b);
                deep *= exp2(clamp(focus,-1.12,1.18));
                float3 skylight = normalize(float3(41.36,22.4,148.34)-i.positionWS);
                float shine = saturate(dot(ray,skylight));
                float blue = exp2(-34.*(1.-shine));
                float3 grotto = deep*1.05+float3(.16,.209,.229)*blue;
                mirror = lerp(grotto,mirror,saturate(_SpringMirror.x));
                float amber = smoothstep(.15,.65,mirror.r-.64*mirror.b);
                float3 rgb = lerp(deep,mirror*float3(.89,.956,.975),
                                  saturate(fresnel+amber*.22+rough*.089));
                rgb += float3(.044,.066,.079)*blue*exp2(-196.*(1.-shine));

                // 半透明瀑布入水前散成飞沫。将反射线投到落水轴上，按实际交会高度和
                // 偏离落点的距离给细水纹补碎光，旋转视角时亮带跟随反射方向移动。
                float2 relative = ray.xz-ray.y*float2(.068,.113);
                float along = -dot(edge,relative)/max(.0001,dot(relative,relative));
                float2 miss = edge+along*relative;
                float above = along*ray.y;
                float veil = smoothstep(.17,1.34,along)*smoothstep(.02,.49,above)
                           * (1.-smoothstep(10.47,12.56,above))*smoothstep(30.61,35.32,p.x);
                float ribbon = exp2(-1.64*dot(miss,miss));
                float broken = smoothstep(-.38,.43,large.x+small.y+.42*wind.r+.16*sin(crest));
                float edgeLight = veil*(.52+.48*grazing)*ribbon;
                rgb += float3(.126,.177,.201)*edgeLight*(.208+.877*broken);
                // 雾滴覆盖的范围比水柱宽，散落的白点只出现在停水区外侧的波峰。
                float bead = smoothstep(.22,.54,large.y-small.x+.274*wind.g);
                float ring = smoothstep(.37,.93,sin(crest+.341*small.y));
                rgb += float3(.124,.172,.187)*bead*ring*(rough+.57*edgeLight);

                // 低分辨率的倒影里小灯常会消失。水滴的点状高光直接从实景灯位求出。
                float sparks = 0.;
                [unroll] for(int k=0;k<8;k++)
                {
                    float3 v = _Watch[k].xyz-i.positionWS;
                    float d2 = max(.01,dot(v,v));
                    float facing = saturate(dot(ray,v)*rsqrt(d2));
                    float gloss = exp2(-274.*(1.-facing));
                    sparks += (gloss*.25+gloss*gloss*gloss)*_Watch[k].w/(1.+d2);
                }
                rgb += float3(1.,.405,.078)*sparks*(5.27+1.83*saturate(_SpringMirror.y));
                float foam = 1.-smoothstep(.26,1.75,impact+.56*large.x+.26*wind.g+.34*small.y);
                float fleck = smoothstep(-.18,.37,large.y+small.x+.31*wind.r+.081*sin(crest));
                rgb = lerp(rgb,float3(.37,.476,.504),foam*(.26+.64*fleck));
                return half4(rgb,1.);
            }
            ENDHLSL
        }
    }
}
