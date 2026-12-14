Shader "Hechuan/River"
{
 Properties{_Mirror("倒影",2D)="black"{} _Ripples("水纹斜率",2D)="gray"{}}
 SubShader
 {
  Tags{"Queue"="Geometry+40" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
  Cull Off ZWrite On Blend Off
  Pass
  {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Mirror);SAMPLER(sampler_Mirror);
   TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
   TEXTURE2D(_Weather);SAMPLER(sampler_Weather);
   float4 _Watch[8],_BoatPos,_BoatAxis,_SunDir;
   float _Tide;
   struct V{float4 pos:SV_POSITION;float4 screen:TEXCOORD0;float3 p:TEXCOORD1;};
   V vert(float3 p:POSITION){
     V o;o.p=TransformObjectToWorld(p);
     o.pos=TransformWorldToHClip(o.p);o.screen=ComputeScreenPos(o.pos);return o;
   }
   half4 frag(V i):SV_Target{
      float t=_Tide;
      float2 p=i.p.xz;
      float3 view=normalize(_WorldSpaceCameraPos-i.p);
      float glancing=1-saturate(view.y);
      float fresnel=pow(glancing,3.92);
      float2 tide=float2(-.042,-.226)*t;
      float3 flow=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p*.018+tide*.013).rgb-.5;
      // 斜向的涌和横风细纹独立行进。实际波长随岸流微变，远处由斜率图的多级缩放衰减。
      float2 m=p+tide+flow.rg*.474;
      float2 uv0=m*float2(.097,.133);
      float2 uv1=float2(.721*p.x-.693*p.y,.693*p.x+.721*p.y)*.147+float2(.013,.037)*t+flow.gb*.058;
      float2 a=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,uv0).rg-.5;
      float2 b=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,uv1).ba-.5;
      float2 c=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,m.yx*.051+float2(.004,-.018)*t).ba-.5;
      float2 micro=float2(.721*b.x+.693*b.y,-.693*b.x+.721*b.y);
      float2 rip=(a*.141+micro*.128+c.yx*.081)*float2(.932,1.042)*(.925+flow.b*.427);
      // 只有船体附近才出现弧形涟漪，V 形尾流在船离岸后逐渐展开。
      float2 offset=p-_BoatPos.xz;
      float2 bow=_BoatAxis.xy,across=_BoatAxis.zw;
      float2 o=float2(dot(offset,across),dot(offset,bow));
      // 尾流从船艉发散，贴船处按船身朝向，远处逐渐随河道下行。
      float2 fromStern=offset+bow*3.37;
      float ease=smoothstep(1.27,11.3,length(fromStern));
      float2 trail=normalize(lerp(bow,float2(0,1),ease));
      float2 side=float2(trail.y,-trail.x);
      float stern=-dot(fromStern,trail);
      float width=dot(fromStern,side);
      float fan=abs(width)-max(stern,0)*.335+flow.x*.37;
      float wave=exp(-abs(fan)*2.53)*smoothstep(.0,1.66,stern)*(1-smoothstep(3,11,stern))*_BoatPos.w;
      float edge=length(o*float2(1,.32))-1.493;
      float wake=sin(14.7*edge-4.3*t+flow.b*3.2)*exp(-abs(edge)*3.93);
      float2 edgeDir=normalize(o*float2(1,.1024)+float2(.00001,.00002));
      rip+=side*sign(width)*wave*.109+(edgeDir.x*across+edgeDir.y*bow)*wake*.085;
      float2 foot=p-float2(14.28,20.35);
      float surge=length(float2(dot(foot,float2(.621,-.784))*.716,dot(foot,float2(.784,.621))));
      float collapse=1-smoothstep(.44,3.23,surge);
      rip+=collapse*float2(.052,.075)*sin(float2(13.66,18.42)*surge-6.99*t+1.51*flow.gb);
      float3 n=normalize(float3(rip.x,1,rip.y));
      float3 ray=reflect(-view,n);
      float2 uv=i.screen.xy/i.screen.w;
      uv.y=1-uv.y;
      // 只有水上物体的镜像参与反射。水体本身全不透明，俯看时反光衰减，水底没有可见平面。
      float2 right=normalize(UNITY_MATRIX_V[0].xz);
      float2 projected=float2(dot(right,rip),dot(float2(-right.y,right.x),rip));
      float2 d=projected*float2(.144,.31)*(.589+glancing*.593);
      float2 rim=min(uv,1.-uv);
      d*=smoothstep(.0,.049,min(rim.x,rim.y));
      float2 sm=float2(.00087,.0025)*(.347+glancing);
      float3 mirror=SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,saturate(uv+d)).rgb*.595;
      mirror+=SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,saturate(uv+d*.884+sm)).rgb*.238;
      mirror+=SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,saturate(uv+d*1.126-sm)).rgb*.167;
      float3 deep=lerp(float3(.008,.019,.031),float3(.018,.045,.061),saturate(.473+flow.r*.99+flow.b*.233));
      deep*=.943+clamp(.239*a.x+.137*c.x+.103*b.y,-.173,.167);
      float3 reflected=mirror*float3(.88,.928,.979);
      float lamp=smoothstep(.12,.662,mirror.r-mirror.b*.643);
      float strength=.039+.107*glancing+.627*fresnel;
      float3 rgb=lerp(deep,reflected,saturate(strength+.229*lamp*glancing));
      float sun=saturate(dot(ray,_SunDir.xyz));
      float flicker=.04*pow(sun,24)+.416*pow(sun,369)+.34*pow(sun,1240);
      rgb+=float3(1,.598,.26)*flicker*smoothstep(.165,.765,glancing);
      [unroll] for(int k=0;k<8;k++){
        float3 to=_Watch[k].xyz-i.p;
        float dist=dot(to,to);float h=saturate(dot(ray,normalize(to)));
        float glint=pow(h,134)*6.946/(1+dist);
        rgb+=float3(1,.461,.101)*glint*_Watch[k].w;
      }
      float foam=saturate(.473+2.24*a.x+1.366*b.y);
      rgb=lerp(rgb,float3(.5,.646,.611),(wave*.554+max(wake,0)*.134)*foam);
      rgb*=lerp(.42,1,smoothstep(.87,2.01,length(o*float2(1,.349))));
      rgb=lerp(rgb,float3(.373,.472,.532),foam*collapse*.637);
      // 禾川埠木跳板遮住天光，十二根下水立桩再压一圈近水阴影。
      float2 shelter=abs(p-float2(3.01,24.665))-float2(1.71,3.885);
      float under=1.-smoothstep(-.22,.56,max(shelter.x,shelter.y)+.053*flow.b);
      float postX=min(abs(p.x-1.48),min(abs(p.x-2.91),abs(p.x-4.46)));
      float postZ=min(min(abs(p.y-21.12),abs(p.y-23.09)),min(abs(p.y-26.57),abs(p.y-28.16)));
      float post=1.-smoothstep(.15,.48,length(float2(postX,postZ))+.036*flow.g);
      rgb*=(1.-.307*under)*(1.-.431*post);
      return half4(rgb,1);
   }
   ENDHLSL
  }
 }
}
