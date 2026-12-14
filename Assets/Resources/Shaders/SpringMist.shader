Shader "Hechuan/SpringMist"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-2" }
        // 只绘制包围盒的出口面。岩壁、木梁和人物的实际深度决定视线在雾中能走多远。
        Cull Front ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            float4 _SpringMirror;
            float _Tide;

            struct Volume
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };
            Volume vert(float3 positionOS : POSITION)
            {
                Volume v;
                v.positionWS = TransformObjectToWorld(positionOS);
                v.positionCS = TransformWorldToHClip(v.positionWS);
                return v;
            }

            #include "AirColumn.hlsl"

            half4 frag(Volume i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 through = i.positionWS-eye;
                float distanceWS = max(.0001,length(through));
                float3 dir = through/distanceWS;
                float3 eyeOS = TransformWorldToObject(eye);
                float3 dirOS = TransformWorldToObjectDir(dir,false);
                float3 inv = (2.*step(0.,dirOS)-1.)/max(.0000001,abs(dirOS));
                float3 entry = min((-.5-eyeOS)*inv,(.5-eyeOS)*inv);
                float start = max(0.,max(entry.x,max(entry.y,entry.z)));
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float viewZ = LinearEyeDepth(raw,_ZBufferParams);
                float hit = viewZ/max(.001,-dot(UNITY_MATRIX_V[2].xyz,dir));
                float len = max(0.,min(hit,distanceWS)-start);
                float3 o = eye+dir*start;
                float3 mid = o+.5*len*dir;

                // 将视线剪切到右侧天井的光轴坐标。三道窄束分别从岩口的缺缝透下来。
                float3 rel = o-float3(35.84,18.42,145.79);
                float2 tilt = float2(1.145,.494);
                float3 ro = float3(rel.xz-rel.y*tilt,rel.y);
                float3 rd = float3(dir.xz-dir.y*tilt,dir.y);
                // 连同轴向高度一起求最近点。仰视时视线可能恰好平行光轴，
                // 单算横向距离会使取样点在光柱前后端之间突然切换。
                float3 metric = rd*float3(1.,.64,.12);
                float depth = clamp(-dot(ro,metric)/max(.0001,dot(rd,metric)),0.,len);
                float3 crossAt = ro+rd*depth;
                float2 uv = crossAt.xy*float2(.123,.052);
                float3 haze = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,
                                               uv+float2(.0027,-.0043)*_Tide).rgb;
                float light = column(ro,rd,len,float3(.3,.3,.73),float3(6.47,7.85,10.18))*.0106;
                float rays = column(ro,rd,len,float3(-1.82,-1.42,.12),float3(.76,2.51,8.45))*.020;
                rays += column(ro,rd,len,float3(-.49,-.98,.29),float3(.41,1.68,7.74))*.016;
                rays += column(ro,rd,len,float3(1.22,.83,1.28),float3(1.17,3.4,8.82))*.019;
                light += rays*(.438+.49*haze.r+.65*haze.b);
                float forward = saturate(dot(dir,normalize(float3(tilt.x,1.,tilt.y))));
                light *= (.527+.606*haze.r+.38*haze.g)*(.691+.76*forward*forward);
                light *= .43+1.03*smoothstep(-5.4,4.2,crossAt.z);
                // 井沿下方悬着的水汽是整束光最亮的地方，松枝和岩石仍会挡住它。
                float crown = column(o,dir,len,float3(40.27,21.99,147.22),float3(4.37,2.43,3.94));
                crown *= (.062+.047*haze.g+.029*haze.r)*(.53+.79*forward*forward);
                // 栈桥上方的第二口天井更高，照到的是冷色散光。
                light += column(o,dir,len,float3(32.71,26.33,129.51),float3(7.42,15.56,8.16))*.004;

                // 落水处的雾团顺着潭面散开。用同一份风场给低雾和高处水汽不同的漂移速度。
                float level = _SpringMirror.w;
                float2 airUV = mid.xz*float2(.031,.044)+mid.y*float2(.029,.091);
                float3 gust = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,
                                               airUV+float2(-.003,.0018)*_Tide).rgb;
                float spray = column(o,dir,len,float3(40.47,level+.42,146.44),float3(4.52,2.12,3.94));
                float sheet = column(o,dir,len,float3(33.08,level+.35,136.45),float3(19.32,1.65,21.28));
                float air = column(o,dir,len,float3(31.8,14.92,136.4),float3(24.96,20.17,28.1));
                float wet = spray*(.031+.069*gust.g) + sheet*(.0018+.007*gust.b);
                float mist = air*(.0021+.00182*gust.r);
                float extinction = light+mist+wet+crown;
                float alpha = 1.-exp2(-1.442695*extinction);
                float3 scattered = float3(.773,.908,.965)*light + float3(.221,.333,.369)*wet
                                 + float3(.069,.127,.134)*mist + float3(1.04,1.116,1.13)*crown;
                return half4(scattered*(alpha/max(.00001,extinction)),alpha);
            }
            ENDHLSL
        }
    }
}
