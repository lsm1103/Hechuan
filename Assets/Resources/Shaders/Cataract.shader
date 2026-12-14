Shader "Hechuan/Cataract"
{
 Properties { _Speed("水程",Float)=1 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent"}
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass{
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Weather);SAMPLER(sampler_Weather);
   float4 _Horizon,_Dust,_Foot;
   float _Tide;
   CBUFFER_START(UnityPerMaterial)
   float _Speed;
   CBUFFER_END
   #include "RainAir.hlsl"
   struct A {float3 p:POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;};
   struct B {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float2 uv:TEXCOORD1;float4 c:COLOR;};
   B vert(A i){
      B o;
      o.p=TransformObjectToWorld(i.p);
      float t=sqrt(max(.0001,i.uv.y));
      float flutter=sin(o.p.z*4.527+t*41.1-_Tide*6.6)*.047+sin(o.p.x*8.349+t*22.-_Tide*7.11)*.043;
      o.p.x+=i.uv.y*flutter;
      o.pos=TransformWorldToHClip(o.p);o.uv=i.uv;o.c=i.c;
      return o;
   }
   half4 frag(B i):SV_Target{
      float3 p=i.p;
      if(_HighPass<.5)clip(p.y+.07);
      float3 delta=_WorldSpaceCameraPos-p;float d=length(delta);
      float y=i.uv.y,x=i.uv.x;
      float t=sqrt(saturate(y)+.012);
      if(_Speed>3.&&_HighPass<.5){
         // 水轮一圈经过三十六片叶板。用每束实际抛程的飞行时间带动水纹，离板后散开。
         float tick=_Tide*(36./33.6)-t*(.43+.772*i.c.g)-i.c.r;
         float2 stream=float2(i.c.r*7.351+i.c.g*2.719+x*.211,-tick);
         float3 lump=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,stream*float2(.62,.983)).rgb;
         float2 eddy=stream*float2(1.813,2.143)+(lump.bg-.5)*.087;
         float3 foam=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,eddy).rgb;
         float3 glint=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,stream*float2(4.815,2.964)+.04*foam.gr).rgb;
         float3 tear=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,stream*float2(.463,3.54)+.047*foam.gr).rgb;
         float pulse=sin(6.28318*tick);
         float burst=smoothstep(-.61,.78,pulse+.53*(lump.g-.5));
         // 水膜的边缘被剪切成不规则的空隙。后段只留下暗的薄水和细小的亮沫。
         float spread=smoothstep(.081,.86,y);
         float width=(x-.5)+.164*(lump.b-.5)+.099*(foam.r-.5);
         float edge=1.-smoothstep(.104,.491,abs(width));
         float water=.51*lump.b+.321*foam.g+.169*glint.r;
         float veil=smoothstep(.225+.18*spread,.585+.081*spread,water);
         float beads=smoothstep(.424,.757,foam.b*.689+glint.g*.311);
         float broken=lerp(.54+.46*beads,.094+.906*beads,spread);
         float strands=smoothstep(.359,.661,.681*tear.g+.204*tear.r+.115*glint.b);
         broken*=lerp(.161+.898*strands,.059+strands,spread);
         float opacity=edge*(.008+.741*burst)*veil*broken*smoothstep(0,.081,y)*(1.-smoothstep(.866,1.,y));
         float shine=smoothstep(.53,.865,.37*glint.r+.63*foam.g);
         float3 liq=lerp(float3(.077,.155,.198),float3(.563,.73,.826),saturate(.82*water+.37*beads));
         liq*=.462+.45*i.c.b+.451*shine;
         return half4(RainAir(liq,p,d,delta/max(.001,d)),opacity);
      }
      float seed=p.x*.135+p.z*.073+i.c.r*.62;
      float2 q=float2(seed+.13*x,t*1.34-_Tide*.478*_Speed);
      float3 a=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,q).rgb;
      float3 b=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,q*float2(3.78,2.18)-float2(0,_Tide*.13)).rgb;
      float3 c=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,float2(seed*7.+x*.348,t*5.-_Tide*2.3*_Speed)).rgb;
      if(_Speed>3.){
         // 听泉洞岩隙里浸出的细流。
         float tick=_Tide*(36./33.6)-t*(.43+.772*i.c.g)-i.c.r;
         float burst=saturate(.84*sin(6.28318*tick)+.248+.36*b.g);
         float edge=smoothstep(.02,.348,min(x,1-x));
         float mist=smoothstep(.19,.746,c.b*.821+.61*a.r-.179);
         float sparkle=smoothstep(.48,.719,c.g)*.29;
         float opacity=edge*(.052+.387*burst)*mist*smoothstep(0,.079,y)*(1-smoothstep(.88,1.,y));
         float3 liq=float3(.329,.441,.54)*(.316+.624*i.c.b+.654*sparkle);
         return half4(RainAir(liq,p,d,delta/max(.001,d)),opacity);
      }
      float strands=smoothstep(.293,.828,.397*a.r+.502*b.b+.204*c.g);
      float mask=smoothstep(.015,.236,min(x,1-x))*smoothstep(0,.079,y)*(1-smoothstep(.67,.99,y));
      float3 lit=i.c.rgb*(.096+strands*.461+.089*c.r);
      float amount=mask*(.019+strands*.445)*lerp(1,.743,smoothstep(39,104,d));
      return half4(RainAir(lit,p,d,delta/max(.001,d)),amount);
   }
   ENDHLSL
  }
 }
}
