Shader "Hechuan/Mist"
{
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-3" "RenderType"="Transparent"}
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
   float4 _SunDir;float _Tide;
   struct A{float3 p:POSITION; float4 s:TEXCOORD0; float2 a:TEXCOORD1; float4 tint:COLOR;};
   struct V{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float4 tint:TEXCOORD1;};
   V vert(A v){
      V o;
      float3 right=float3(UNITY_MATRIX_V[0].x,UNITY_MATRIX_V[0].y,UNITY_MATRIX_V[0].z);
      float3 q=v.p;float kind=v.a.y;
      q.x+=sin(v.a.x+_Tide*.079)*v.s.z*.173;
      float tilt=kind>2.5?v.s.y*v.s.z*.614:kind>.5&&kind<1.5?-v.s.y*v.s.z*.347:0;
      float3 p=q+(v.s.x*v.s.z+tilt)*right+float3(0,v.s.y*v.s.w,0);
      o.pos=TransformWorldToHClip(p);
      o.uv=float4(v.s.xy,v.a);o.tint=v.tint;
      float3 d=q-_WorldSpaceCameraPos.xyz;
      float halo=pow(saturate(dot(normalize(d),_SunDir.xyz)),11.0);
      o.tint.rgb+=halo*float3(.268,.127,.05);
      // 一团雾可横跨几十米。即使中心还在旁边，镜头也可能已经到达雾的边缘。
      // 按眼睛到整片雾的垂距淡出，免得穿过近裁面时整屏忽然少一层灰。
      float across=abs(dot(d.xz,float2(right.z,-right.x)));
      float reach=clamp(v.s.z*.62,1.68,13.64);
      o.tint.a*=smoothstep(2.21,7.94,length(d))*smoothstep(.21,reach,across);
      return o;
   }
   half4 frag(V i):SV_Target{
      float2 a=i.uv.xy;
      float seed=i.uv.z;float kind=i.uv.w;
      float t=_Tide;
      float2 uv=a*float2(.393,.23)+seed*float2(3.7,8.633);
      float2 flow=float2(-.009,.004);
      if(kind>.5)flow=kind<1.5?float2(-.023,-.144):float2(-.026,-.061);
      if(kind>2.5)flow=float2(.003,0);
      float3 f=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,uv+flow*t).rgb;
      float3 g=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,uv*1.844+f.g*.071+(flow.yx*float2(.26,.41)+flow)*t).rgb;
      float mass=saturate(f.r*.76+.43*f.b+.27*g.g-.312);
      float2 bend=a+float2(.064,.271)*(f.g-.5);
      float spread=saturate(1-dot(bend,bend));
      float v=saturate(1-dot(a,a));
      float opacity=mass*spread*smoothstep(0,.397,v);
      if(kind>2.5)opacity=smoothstep(.156,.911,v)*(.093+mass)*.661;
      if(kind>.5&&kind<1.5)opacity*=smoothstep(.147,.7,.92*f.r+.636*g.b-.184);
      return half4(i.tint.rgb,opacity*i.tint.a);
   }
   ENDHLSL
  }
 }
}
