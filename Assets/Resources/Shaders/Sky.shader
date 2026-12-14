Shader "Hechuan/Evening"
{
 Properties{_Evening("暮色",2D)="grey"{}}
 SubShader
 {
  Tags{"Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V{float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
   TEXTURE2D(_Evening);SAMPLER(sampler_Evening);
   float4 _SunDir;float _Tide,_HighPass;float4 _Horizon;
   V vert(float3 p:POSITION){
     V o;o.pos=TransformObjectToHClip(p);o.ray=p;return o;
   }
   TEXTURE2D(_Weather);SAMPLER(sampler_Weather);
   half4 frag(V i):SV_Target{
     float3 d=normalize(i.ray);
     float2 uv=float2(atan2(d.x,d.z)*.15915494+lerp(.571,.632,_HighPass)+_Tide*.00015,asin(clamp(d.y,-1,1))*.454+.505);
     float3 sky=SAMPLE_TEXTURE2D(_Evening,sampler_Evening,uv).rgb;
     float2 st=d.xz/(.092+max(.019,d.y))*.106+float2(.18,-.204);
     float3 a=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,st+_Tide*float2(.000838,-.000207)).rgb;
     float3 b=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,st*2.61+a.b*.114-_Tide*float2(.00041,.00005)).rgb;
     float storm=saturate(.68*a.r+.155*a.g+.19*b.g+.096*b.r);
     float h=smoothstep(.092,.361,d.y);
     float3 middle=pow(max(.01,sky),2.63);
     float3 c=lerp(float3(.073,.107,.163),float3(.97,1.128,1.382),middle/(middle+6.47));
     c*=lerp(.648,.232,h)+.357*(1.0-storm);
     c*=lerp(.544,1.,_HighPass);
     float gap=pow(saturate(dot(d,normalize(float3(-.457,.186,1)))),16);
     float fringe=smoothstep(.193,.731,1-storm);
     c+=float3(.434,.367,.294)*gap*(.211+.789*fringe);
     float cleft=exp(-abs(d.y-.13-.032*(b.g-.53))*13.36);
     c+=float3(.256,.216,.191)*cleft*gap;
     float3 low=lerp(float3(.294,.352,.467),float3(.462,.566,.749),_HighPass);
     float horizon=smoothstep(.051,.319,d.y+.071*(b.g-.49));
     c=lerp(low*(1+.307*(.587-storm)),c,horizon);
     c+=cleft*(.098+.247*gap)*fringe*float3(.989,.843,.693);
     c*=.92+smoothstep(.24,.73,a.r)*.138;
     // 雨云底部最薄的地方透过一线暮光。云影固着在天空方向，随镜头转动不会一起移动。
     float2 highWind=d.xz/(.181+max(.031,d.y))*.348+float2(.66,.843);
     float3 wisps=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,highWind+b.rg*.026+float2(-.000931,.000315)*_Tide).rgb;
     float rainBank=smoothstep(.281,.764,.346*wisps.b+.414*b.g+.257*a.r);
     c*=lerp(1.,1.192-.517*rainBank,smoothstep(.061,.272,d.y));
     float sunward=pow(saturate(dot(d,normalize(lerp(float3(.132,.123,1),float3(-.447,.144,1),_HighPass)))),41.0);
     float sunGap=(.48+.52*wisps.g)*sunward*exp(-abs(d.y-.148-.036*(a.r-.46)) * 12.3);
     c+=sunGap*(.963-.537*rainBank)*float3(.69,.463,.218);
     // 雨云的亮口仍保留云层纹理，不让松针在一整块纯白上闪烁。
     float3 top=max(c-.54,0.);
     c-=top*_HighPass;
     c+=_HighPass*top/(1.+2.61*top);
     return half4(c,1);
   }
   ENDHLSL
  }
 }
}
