Shader "Hechuan/TeaVapor"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent"
               "Queue"="Transparent-2" "DisableBatching"="True" }
        Cull Front ZWrite Off ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            float _Tide;

            struct VaporRay
            {
                float4 positionCS : SV_POSITION;
                float3 localPos : TEXCOORD0;
                float3 offset : TEXCOORD1;
                float3 extent : TEXCOORD2;
            };
            VaporRay vert(float3 p : POSITION, float3 offset : TEXCOORD0)
            {
                VaporRay o;
                o.positionCS=TransformObjectToHClip(p);
                o.localPos=p;
                o.offset=offset;
                o.extent=abs(offset);
                return o;
            }

            // 按离开流嘴的时刻搬运卷流。下端受壶嘴约束，升高后才向两侧散开。
            float vaporDensity(float3 p)
            {
                float h=saturate(p.y/.432);
                float flow=p.y-.24*_Tide;
                float2 uv=float2(.214+.039*_Tide+.31*p.y,.317+1.11*flow);
                float3 wind=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,uv,2.).rgb;
                float2 center=float2(0.,.024*(1.-exp2(-20.*p.y))+.05*p.y);
                center+=float2(.049,.034)*h*(2.*wind.rb-1.);
                float2 d=p.xz-center;
                float radius=.016+.054*h;
                float2 q=d/radius;
                // 先跳过确定无热气的位置，再用截面内的小涡打破圆筒轮廓。
                if(dot(q,q)>2.25) return 0.;
                float2 eddyUV=float2(.36+2.9*d.x+1.7*d.y+.37*p.y,
                                     .31+1.49*flow-.55*d.x+1.68*d.y);
                float3 eddy=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,eddyUV,1.5).rgb;
                q+=(.12+.50*h)*(eddy.rb-.5);
                float profile=smoothstep(0.,1.,1.-dot(q,q));
                float curl=clamp(.94+1.23*(eddy.g-.5)+.87*(wind.g-.5),.14,1.47);
                float fade=smoothstep(0.,.013,p.y)*(1.-smoothstep(.24,.432,p.y));
                return profile*curl*fade*(.089-.049*h)/radius;
            }

            half4 frag(VaporRay i, out float depth : SV_Depth) : SV_Target
            {
                // 从出口面沿视线退到本格入口。分三段取中点，积出光学厚度和密度重心。
                float3 ray=i.localPos-TransformWorldToObject(_WorldSpaceCameraPos.xyz);
                float dist=max(.00001,length(ray));
                float3 dir=ray/dist;
                float3 span=(i.extent+sign(dir)*i.offset)/max(abs(dir),.000001);
                float ds=max(0.,min(dist,min(span.x,min(span.y,span.z))))/3.;
                float3 stepOS=dir*ds;
                float3 p=i.localPos-.5*stepOS;
                float a=vaporDensity(p);
                float b=vaporDensity(p-stepOS);
                float c=vaporDensity(p-2.*stepOS);
                float sum=a+b+c;
                float optical=ds*sum;
                clip(optical-.00004);

                // 用该格实际含汽处测试深度，让壶唇、窗框和人物能逐段挡住热气。
                float3 center=p-stepOS*((b+2.*c)/max(.00001,sum));
                float4 hit=TransformObjectToHClip(center);
                clip(hit.w-_ProjectionParams.y);
                depth=hit.z/max(.00001,hit.w);
                #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    depth=depth*.5+.5;
                #endif

                // 所有格共用同一散射色，预乘后相叠只与沿途累计的光学厚度有关。
                float alpha=1.-exp2(-1.442695*optical);
                return half4(float3(.53,.489,.436)*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
