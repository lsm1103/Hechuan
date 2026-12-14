Shader "Hechuan/Flecks"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent"}
  Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass{
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex vert
    #pragma fragment frag
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    float _Tide;
    struct A { float3 p:POSITION; float3 n:NORMAL; float4 speed:TEXCOORD0; float3 cycle:TEXCOORD1; };
    struct V { float4 p:SV_POSITION; half4 shade:COLOR; half3 normal:TEXCOORD0; half3 eye:TEXCOORD1; };
    V vert(A a){
        V o;
        float life=abs(a.cycle.y);
        bool mill=a.cycle.z>0;
        float repeatTime=mill?a.cycle.z:life;
        float phase=frac(_Tide/repeatTime+a.speed.w);
        float age=repeatTime*phase;
        float t=phase*6.283185;
        bool dust=a.cycle.y<0;
        float3 drift=dust?a.speed.xyz*sin(t)+float3(.033,.134,.027)*cos(t):
            a.speed.xyz*age-float3(0,4.905*age*age,0);
        float3 p=a.p+drift;
        float cover=saturate(sin(t*.5)*1.876);
        float3 scale=dust?float3(1,1.07,1):float3(.85,1.12+.095*abs(a.speed.y-9.81*age),.85);
        float3 normal=a.n;
        if(mill){
            // 触水后缩到零面积，等待同组下一块叶板。重力使下落的细滴微微拉长。
            cover=saturate(age/.022)*saturate((life-age)/.038);
            scale=float3(1,1.08+.043*abs(a.speed.y-9.81*age),1);
            normal=normalize(a.n/scale);
        }
        float d=length(_WorldSpaceCameraPos-p);
        float visibility=smoothstep(.451,1.541,d)*(1-smoothstep(31,67,d));
        if(a.cycle.z<0){
            // 近处飞沫随瞬时速度方向拉长。法线按同一变换的逆转置修正。
            float3 velocity=a.speed.xyz-float3(0,9.81*age,0);
            float speed=max(.001,length(velocity));
            float3 axis=velocity/speed;
            float3 parallel=axis*dot(axis,a.n);
            float stretch=min(.0038*speed,.019);
            float radius=a.cycle.x;
            p+=(a.n*radius+parallel*stretch)*cover;
            normal=normalize(a.n-parallel*(stretch/(radius+stretch)));
        }else{
            p+=a.n*scale*cover*a.cycle.x;
        }
        o.p=TransformWorldToHClip(p);
        o.normal=normal;
        o.eye=(_WorldSpaceCameraPos-p)/max(.001,d);
        half light=saturate(.71+.37*dot(normal,float3(.6,.76,-.32)));
        half3 color=dust?half3(.936,.726,.381):half3(.69,.813,.885);
        o.shade=half4(color*light,visibility*cover*(dust?.64:.593));
        if(mill){
            o.shade.rgb*=half3(.81h,.87h,.90h);
            o.shade.a*=.78h;
        }
        return o;
    }
    half4 frag(V i):SV_Target{
        // 仍按水滴的三维面法线着色，轮廓压淡，避免近看成片的白色菱形。
        half3 n=normalize(i.normal);
        half front=saturate(dot(n,i.eye));
        half rim=smoothstep(.03,.57,front);
        half shine=saturate(dot(n,normalize(i.eye+half3(.46,.88,-.28))));
        shine*=shine;shine*=shine;shine*=shine;
        half4 ink=i.shade;
        ink.rgb=ink.rgb*(.735h+.61h*shine);
        ink.a*=rim*(.625h+.53h*shine);
        return ink;
    }
    ENDHLSL
  }
 }
}
