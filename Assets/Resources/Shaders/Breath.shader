Shader "Hechuan/LanternDust"
{
  SubShader
  {
   Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
   ZWrite Off Cull Off Blend SrcAlpha One
   Pass
   {
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    float _Tide;
    struct A{float3 p:POSITION;float4 uv:TEXCOORD0;half4 c:COLOR;};
    struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;};
    V vert(A a){
      V o;
      float3 p=TransformObjectToWorld(a.p);
      float3 right=float3(UNITY_MATRIX_V[0].x,UNITY_MATRIX_V[0].y,UNITY_MATRIX_V[0].z);
      float3 up=float3(UNITY_MATRIX_V[1].x,UNITY_MATRIX_V[1].y,UNITY_MATRIX_V[1].z);
      float3 eye=_WorldSpaceCameraPos-p;
      float phase=a.uv.w;float t=_Tide;
      float s=a.uv.z;
      float lum=1;
      if(phase>0){
         p+=float3(sin(t*.521+phase*5.5)*.61,cos(phase*24.4+t*.61)*.74,sin(t*.984+phase)*.617);
         lum=.36+.59*pow(.5+.5*sin(t*1.56+phase*24),2);
      }else{
         p+=normalize(eye)*.252;
         lum=.894+.048*sin(7*t+p.x+p.y)+.028*sin(4.87*t+p.z);
      }
      float3 w=p+s*(a.uv.x*right+a.uv.y*up);
      o.p=TransformWorldToHClip(w);o.uv=a.uv.xy;
      o.c=a.c;o.c.a*=lum*min(1,1.49*length(eye));return o;
    }
    half4 frag(V i):SV_Target{
      float l=length(i.uv);
      float q=max(0,1-l);
      return half4(i.c.rgb,i.c.a*q*q*q);
    }
    ENDHLSL
   }
  }
}
