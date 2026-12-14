Shader "Hechuan/Harbour"
{
 Properties {
  _MainTex("底色",2D)="white"{}
  _CutTex("叶片",2D)="white"{}
  _Relief("法线",2D)="bump"{}
  _Surface("表面",2D)="white"{}
  _Finish("亮度",Vector)=(0.5,0.1,1,0)
  _Mark("匾额与山石",Vector)=(0,0,0,0)
  _Fibre("质地",Vector)=(0,0,0,0)
  [PerRendererData] _NearPerson("前景让视线",Float)=0
 }
 SubShader
 {
   Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
   Cull Off
   HLSLINCLUDE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
   TEXTURE2D(_CutTex); SAMPLER(sampler_CutTex);
   TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
   CBUFFER_START(UnityPerMaterial)
       float4 _Finish,_Fibre,_Mark;
       float _NearPerson;
   CBUFFER_END
   TEXTURE2D(_Weather);SAMPLER(sampler_Weather);
   float4 _Watch[8];
   float4 _Foot;
   float4 _Friend;
   float4 _Horizon;
   float4 _Dust;
   float _Tide;
   #include "RainAir.hlsl"
   #include "SpringLight.hlsl"
   struct A {float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;};
   struct B {float4 clipPos:SV_POSITION;float3 wp:TEXCOORD0;float3 wn:TEXCOORD1;float2 uv:TEXCOORD2;half4 c:COLOR;};
   float3 positionWs(A v){
       float3 w=TransformObjectToWorld(v.p);
       float a=w.z*.693+w.x*1.47+w.y*.826+_Tide*1.21;
       w.xz+=_Fibre.w*float2(.044,.031)*(sin(a)+sin(2.237*a+w.y)*.446);
       if(_Mark.z>16.5&&_Mark.z<17.5){
           float height=saturate(v.uv.y);
           float phase=w.y*9.14+8.73*w.x+5.67*w.z-6.23*_Tide;
           w+=height*float3(.069*sin(phase),.058*cos(1.31*phase),.053*cos(phase));
       }
       return w;
   }
   void discardMask(float2 uv,half alpha){
     #if defined(HC_CUT)
       clip(SAMPLE_TEXTURE2D(_CutTex,sampler_CutTex,uv).r*alpha-.382);
     #endif
   }
   float hash21(float2 p){
     float3 h=frac(p.xyx*float3(.1031,.11369,.13787));h+=dot(h,h.yzx+17.19);
     return frac((h.x+h.y)*h.z);
   }
   float field(float2 p){
     float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
     return lerp(lerp(hash21(a),hash21(a+float2(1,0)),b.x),lerp(hash21(a+float2(0,1)),hash21(a+1),b.x),b.y);
   }
   ENDHLSL
   Pass
   {
      Tags {"LightMode"="UniversalForwardOnly"}
      HLSLPROGRAM
      #pragma target 3.5
      #pragma vertex vert
      #pragma fragment frag
      #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
      #pragma multi_compile_fragment _ _SHADOWS_SOFT
      #pragma multi_compile_local _ HC_RELIEF HC_CUT
      #pragma multi_compile_local _ HC_SURFACE
      #if !defined(HC_RELIEF) && !defined(HC_CUT) && !defined(HC_SURFACE)
      // 只识别听松楼茶案、背柜与相邻的两只门环。用楼的开间、层高、进深量取，
      // 壶、盏和环的网格接缝两侧采同一片纹理，转动镜头只移动反光。
      float3 TeaFinish(float3 q,float d,float3 v,bool metal,bool kettle,bool tray,
                       inout half3 base,inout float3 n,inout float wet){
         float nearMix=1.-smoothstep(5.7,9.5,d);
         float lod=smoothstep(1.8,6.4,d);
         float2 uv=float2(q.x+.47*q.z,q.y-.18*q.x+.32*q.z);
         float2 crossUV=float2(.74*q.x-.58*q.y-.56*q.z,.55*q.x+.81*q.y+.32*q.z);
         float4 stain=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,uv*1.73+.24,lod);
         float3 dimple=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,crossUV*9.64,1.6+lod).rgb;
         float3 sand=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,uv*29.2,3.+lod).rgb;
         float grit=stain.a-.5;
         float3 textureNormal=(dimple-.5)+.54*(sand-.5)+grit*float3(.21,-.13,.08);
         float3 coating=base;
         float shine=wet;
         float relief=0.;
         [branch] if(metal){
            // 壶腹下半圈受烟，肩线、流口和常摸的铜环在日常擦拭中露出亮铜。
            float brass=_Mark.z==20 ? 1. : 0.;
            float lower=kettle ? 1.-smoothstep(.188,.31,q.y+.036*(stain.b-.5)) : 0.;
            float wear=brass*(.24+.45*smoothstep(.27,.73,stain.g));
            float patina=smoothstep(.554,.735,.37*stain.r+.24*stain.b+.31*dimple.g+.08*sand.r+.084*grit);
            patina*=1.-.54*wear;
            float soot=saturate(lower*.69+patina*.29);
            float scale=.37+.25*stain.g+.19*(dimple.b-.5)+.14*grit+.103*wear;
            coating*=scale*(1.-.66*soot)*float3(.96,.975,.94);
            float3 oxide=lerp(float3(.031,.046,.038),float3(.029,.069,.058),brass);
            coating=lerp(coating,oxide,patina*(.59+.32*stain.g));
            float dust=saturate(n.y)*smoothstep(.49,.88,stain.r+.26*sand.b);
            coating=lerp(coating,float3(.127,.097,.061),dust*.24);
            shine=lerp(.66+.15*wear,.20,saturate(.77*patina+soot+.18*dust))*(1.-.4*lower);
            relief=.108+.067*patina;
         }else{
            // 盏托外撇，内底低于盏足上缘。按两只前盏的圈足投出接触暗部。
            float saucer=0;
            float contact=1;
            if(tray && q.z<-.02){
               float r=min(length(q.xz-float2(-.798,-.124)),length(q.xz-float2(-.567,-.142)));
               float edge=.042+max(0.,q.y-.05)*1.65;
               float well=1.-smoothstep(.0491,.0499,q.y);
               saucer=max(well,(1.-smoothstep(.0661,.067,q.y))*smoothstep(.0,.005,r-edge));
               contact=lerp(1.,.43+.57*smoothstep(.033,.086,r),saucer);
            }
            float clay=tray ? .67 : .60;
            float slip=.86+.24*stain.g+.14*(dimple.r-.5)+.074*grit;
            float glazeLine=sin((q.y+.848)*1160.+stain.b*4.1);
            coating*=slip*clay*(1.+glazeLine*(tray?.014:.022));
            coating*=lerp(float3(1,1,1),float3(.29,.45,.42),saucer)*contact;
            shine=lerp(tray?.61:.42,.24,saucer)+.16*(stain.r-.5);
            relief=tray?.034:.072;
         }
         n=SafeNormalize(n+textureNormal*(relief*nearMix));
         wet=lerp(wet,shine,nearMix);
         base=lerp(base,coating,nearMix);
         // 廊外的冷天光映在上半圈，侧向亮带随反射方向退去。暖灯由下方通用灯光计算。
         float3 ray=reflect(-v,n);
         float slit=saturate(dot(ray,float3(-.852,.459,-.252)));
         slit*=slit;slit*=slit;slit*=slit;slit*=slit;
         float edgeLight=1.-saturate(dot(v,n));
         float skylight=slit*(.41+.59*stain.g)+.37*edgeLight*edgeLight*saturate(ray.y+.33);
         return nearMix*skylight*shine*shine*(metal?float3(.168,.163,.146):float3(.066,.087,.102));
      }
      #endif
      B vert(A a){
         B b;
         b.wp=positionWs(a);b.clipPos=TransformWorldToHClip(b.wp);
         b.wn=TransformObjectToWorldNormal(a.n);b.uv=a.uv;
         b.c=half4(SRGBToLinear(a.c.rgb),a.c.a);return b;
      }
      half4 frag(B i):SV_Target
      {
         float3 p=i.wp,eye=_WorldSpaceCameraPos-p;
         if(_HighPass<.5&&_WorldSpaceCameraPos.y<-.05)clip(p.y+.015);
         float d=length(eye);float3 v=eye/max(d,.001);
         if(_NearPerson>.004&&abs(_GameEye.y-_WorldSpaceCameraPos.y)<.006){
            float fade=frac(52.982*frac(dot(floor(i.clipPos.xy),float2(.06711056,.00583715))));
            clip(fade-_NearPerson);
         }
         if(_Fibre.z<.4)ClearSight(p,eye,i.clipPos.xy,d);
         half4 diffuse=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
         discardMask(i.uv,diffuse.a);
         half3 base=diffuse.rgb*i.c.rgb*_Finish.z;
         if(_Mark.z>9.5 && _Mark.z<10.5 && _Mark.x>.5)
             base=lerp(i.c.rgb,diffuse.rgb,i.c.a);
         // 让行楷随绸布同一组顶点受风，匾额依字图比例留边。
         if(_Mark.z>.5 && _Mark.z<2.5){
            float2 st=(i.uv-.5)/_Mark.xy+.5;
            float ink=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,st).a;
            float2 border=min(i.uv,1-i.uv);
            float rib=field(i.uv*float2(171,9));
            bool silk=_Mark.z>1.5;
            float rule=silk ? (1-smoothstep(.001,.007,abs(border.x-.069)))*.66+(1-smoothstep(.002,.01,abs(border.x-.045)))*.49:0;
            half3 gold=lerp(float3(.97,.692,.35),float3(.42,.06,.019),_Mark.w);
            base=i.c.rgb*(.785+rib*.31)*(silk?1:.52);
            if(!silk)base*=1-.42*saturate(1-min(border.x,border.y)*13);
            base=lerp(base,gold*(.801+.189*rib),saturate(ink+rule));
         }
         if(_Mark.z>14.5&&_Mark.z<15.5){
            float litLeaf=dot(diffuse.rgb,float3(.27,.56,.17));
            float scatter=field(p.xz*.33+p.y*.43);
            base=i.c.rgb*float3(1,.829,.574)*(.231+1.86*litLeaf)*(.744+.772*scatter);
         }
         if(_Mark.z>17.5&&_Mark.z<18.5){
            // 经水的粗布边缘留有旧色和纬线，避免大幅悬布像一面光滑的红墙。
            float2 t=i.uv;
            float3 worn=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,t*float2(1.317,.916)).rgb;
            float3 fibreMap=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,t*float2(6.14,.74)+.187).rgb;
            float scuff=smoothstep(.511,.872,.37*fibreMap.r+.65*worn.b+.19*(1-worn.r));
            float rimMark=1-smoothstep(.013,.067,abs(frac(t.x)-.5)-.394);
            float3 dust=lerp(float3(.637,.681,.699),float3(.943,1.026,.997),worn.r);
            base*=dust*(.69+.211*fibreMap.g+.211*worn.b);
            base=lerp(base,float3(.198,.097,.043),scuff*(.25+.261*(1-rimMark)));
         }
         float3 n=SafeNormalize(i.wn);
         n*=dot(n,v)<0?-1:1;
         float3 rawN=n;
         float ao=1;float wet=_Finish.y;float fibre=_Fibre.y;float hero=_Fibre.z;
         #if defined(HC_SURFACE)
           half3 surface=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv).rgb;
           ao=.43+.57*surface.r;
           wet*=1.33-.69*surface.g;
         #endif
         #if defined(HC_RELIEF)
           float3 dx=ddx(p),dy=ddy(p);
           float2 a=ddx(i.uv),b=ddy(i.uv);
           float3 dp1=cross(dy,n),dp2=cross(n,dx);
           float3 tx=dp1*a.x+dp2*b.x,ty=dp1*a.y+dp2*b.y;
           float scale=rsqrt(max(1e-18,max(dot(tx,tx),dot(ty,ty))));
           half3 m=UnpackNormalScale(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv),_Finish.x);
           n=SafeNormalize(n*m.z+(tx*m.x+ty*m.y)*scale);
         #endif
         float fiberNoise=field(i.uv*73.7);
         if(_Mark.z>4.5&&_Mark.z<5.5){
            float2 strands=float2(i.uv.x*1.92,i.uv.y*.43);
            float3 f=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,strands*3.5).rgb;
            base*=.699+.384*f.g+.243*f.b;
            float du=sin((strands.x+f.r*.024)*1186);
            base*=1+.068*du*(1-smoothstep(1.8,5,d));
            n=normalize(n+.081*(f-.5));
         }
         if((_Mark.z>5.5&&_Mark.z<6.5)||(_Mark.z>9.5&&_Mark.z<10.5)){
            float4 grain=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*1.84);
            n=normalize(n+(grain.rgb-.5)*.137+(grain.a-.5)*.065);
            base*=1+.129*(grain.r-.5)+.065*(grain.a-.5);
         }
         if(_Mark.z>8.5&&_Mark.z<9.5){
            float3 t=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*float2(4.73,3.93)).rgb;
            float2 grain=sin(i.uv*1101.6);
            float f=1-smoothstep(.8,3.1,d);
            float3 strand=float3(grain.x,grain.y,.17);
            base*=.874+.113*t.r+.096*t.g+.023*grain.x*grain.y*f;
            n=normalize(n+(t-.5)*.142+.043*strand*f);
         }
         float2 thread=sin(i.uv*528.31);
         base*=1+(thread.x*.036+thread.y*.029+(fiberNoise-.5)*.206)*fibre*(1-smoothstep(1.6,6.2,d));
         float leaf=_Fibre.x;
         float pool=field(p.xz*1.13+field(p.xz*3.12)*.45);
         float film=saturate((pool-.33)*2.92)*max(rawN.y,0)*smoothstep(.24,.82,wet)*(1-smoothstep(1.9,3.9,p.y));
         wet=lerp(wet,1,film*.7);
         n=normalize(lerp(n,rawN,film*.66));
         float depth=saturate(p.y/9.0);
         if(_Mark.z>2.5&&_Mark.z<3.5){
            float cliff=field(float2(p.x+p.z*.749,p.y*.21)*.634)+.53*field(p.xz*1.183);
            float moss=smoothstep(.38,.84,rawN.y+cliff*.26);
            base*=lerp(float3(1.09,1.036,1.029)*(.669+cliff*.465),float3(.506,.685,.412),moss);
         }
         if(_Mark.z>3.5&&_Mark.z<4.5){
            float3 froth=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*float2(.364,.091)+float2(.046,_Tide*.21+p.z*.16)).rgb;
            float w=froth.r+froth.g*.35;
            clip(w-.224);
            base*=.104+.88*w;
            n=normalize(n+(froth-.5)*.467);
         }
         #if !defined(HC_RELIEF) && !defined(HC_CUT) && !defined(HC_SURFACE)
           float3 teaReflection=0;
           bool teaMetal=(_Mark.z==22 || (_Mark.z==20 && _Mark.w==0));
           bool teaGlaze=(_Mark.z==0 && abs(_Finish.y-.74)<.001);
           [branch] if(_HighPass>.5 && d<9.5 && hero==0 && (teaMetal||teaGlaze)){
              float3 o=p-float3(35.356,11.021,72.73);
              float3 room=float3(.15022547*o.x-.98865176*o.z,o.y,.98865176*o.x+.15022547*o.z);
              float3 q=room-float3(2.462,.848,-1.258);
              bool kettle=all(abs(q-float3(-.045,.412,0))<float3(.38,.304,.25));
              bool door=all(abs(room-float3(0,1.20,-.19))<float3(.226,.137,.093));
              bool tray=all(abs(q-float3(-.69,.10,-.03))<float3(.249,.071,.221));
              bool jar=all(abs(q-float3(.494,.13,.175))<float3(.135,.14,.135));
              bool shelf=all(abs(room-float3(2.77,1.47,1.63))<float3(.43,.58,.24));
              [branch] if(teaMetal ? (kettle||door) : (tray||jar||shelf)){
                 teaReflection=TeaFinish(q,d,v,teaMetal,kettle,tray,base,n,wet);
              }
           }
         #endif
         Light key=GetMainLight(TransformWorldToShadowCoord(p));
         float3 l=normalize(key.direction+.0001);
         float shade=lerp(.036,.918,key.shadowAttenuation);
         float nl=dot(n,l);
         float hemi=lerp(.29,1,saturate(n.y*.557+.524));
         float3 ambient=lerp(float3(.133,.161,.205),float3(.407,.486,.598),hemi)*(.671+.343*depth);
         float3 warm=float3(1.062,.943,.796);
         float3 light=ambient*(1-.228*hero)+warm*(saturate(nl*.83+.157)+leaf*max(0,-nl)*.4)*shade;
         light+=hero*(.041+.089*saturate(-dot(n,l)))*float3(.734,.757,.816);
         float nv=saturate(dot(n,v));
         float rim=pow(1-nv,3)*lerp(.179,1,smoothstep(.02,.28,wet));
         float3 h=SafeNormalize(l+v);
         float sh=pow(saturate(dot(n,h)),lerp(23,96,saturate(wet)));
         float3 spec=warm*(sh*(.04+wet*1.04)*shade +rim*(.048+.087*hero)*saturate(.39+dot(-l,v))*(.42+.58*shade));
         float3 refl=reflect(-v,n);
         float gloss=(.014+.42*rim)*wet*saturate(refl.y*2+.2);
         spec+=gloss*float3(.45,.56,.74);
         // 贴脸图的透明通道只表示混合权重，灯光不能跟着面部贴图边缘变化。
         float f=lerp(i.c.a*.24,.028,hero);
         if(_Mark.z>9.5 && _Mark.z<10.5 && _Mark.x>.5)f=.036;
         if(_Mark.z>4.5 && _Mark.z<9.5)f=.028;
         float specLamp=0;
         [unroll]for(int j=0;j<8;j++){
            float3 to=_Watch[j].xyz-p;
            float q=dot(to,to);
            float3 ld=to*rsqrt(q+.0001);
            float fall=max(0,1.0/(q+.34)-.0175)*_Watch[j].w;
            f+=fall*(.242+.813*saturate(dot(n,ld)));
            float a=saturate(dot(refl,ld));
            float s=a*a;s*=s;s*=s;s*=s;s*=s;
            specLamp+=s*s*fall;
         }
         spec+=specLamp*float3(3.5,1.54,.41)*wet;
         light+=f*float3(2.008,.892,.343);
         float noise=lerp(.93,1.05,fiberNoise);
         float3 lit=base*light*ao*noise+spec*ao;
         if(_Mark.z>10.5&&_Mark.z<11.5){
            float3 grain=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*.304+p.y*.077).rgb;
            float grit=grain.r*.633+grain.g*.409+.23*grain.b;
            float damp=smoothstep(.499,.867,grit)*saturate(.819+rawN.y);
            lit=lit*(1-.31*damp)+damp*spec*(.32+1.04*grain.b);
            float verge=1-smoothstep(.174,.94,min(abs(p.x-(1.33+.24*sin((p.z-14)*.19))),abs(p.x+3.144)));
            float moss=saturate((grit-.37)*1.53)*verge;
            lit=lerp(lit,lit*float3(.43,.72,.25),moss);
            lit+=float3(.087,.114,.13)*smoothstep(.732,.874,grit)*rim;
         }
         if(_Mark.z>11.5&&_Mark.z<12.5){
            float3 grain=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,float2((p.x+p.z*.25)*.091,p.y*.091)).rgb;
            float split=abs(frac((p.y+.143*grain.g)*3.136)-.5);
            float f=smoothstep(.52,.89,grain.r+.437*grain.g+.31*exp(-p.y*.451));
            float growth=saturate(f*(.86+1.84*split));
            lit*=lerp(1.,float3(.454,.694,.273),growth);
            lit*=.933+.127*grain.b;
         }
         if(_Mark.z>12.5&&_Mark.z<13.5){
            float2 matting=i.uv*float2(91,78);
            float2 reed=abs(frac(matting)-.5);
            float height=lerp(reed.x,reed.y,step(.436,frac(floor(matting.x)*.5+floor(matting.y)*.5)));
            lit*=.841+.268*smoothstep(.021,.241,height);
         }
         if(_Mark.z>8.5&&_Mark.z<9.5)lit+=.039*float3(.898,.753,.553)*pow(1-nv,2.89);
         // 岸边蓝色天光回填，保留面部和衣料的暗部层次。
         float eyeFill=(.31+.69*saturate(dot(n,normalize(v+float3(-.48,.42,.0)))))*hero;
         lit+=eyeFill*base*float3(.074,.106,.162);
         float edgeLit=pow(1-nv,3)*saturate(dot(-v,l)*1.716)*saturate(nl+.189);
         lit+=edgeLit*float3(1.05,.565,.219)*(.58*hero+.091+.056*leaf)*shade;
         if(_Mark.z>3.5&&_Mark.z<4.5)lit+=base*.386;
         if(_Mark.z>2.5&&_Mark.z<3.5){
            float diff=saturate(dot(n,normalize(float3(-.761,.424,-.27))));
            float4 strata=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,float2(.024*(p.x+.461*p.z),.013*p.y));
            float stone=saturate((strata.r+.341*strata.b-.46)*2.076);
            float3 granite=base*(float3(.463,.46,.388)+.663*diff+.277*rawN.y)*(.573+.859*stone);
            lit=lerp(lit,granite,.748*smoothstep(7,27,d));
            lit+=smoothstep(.3,.7,stone)*float3(.052,.034,.019)*max(0,diff)*saturate(rawN.y+.327);
         }
         if((_Mark.z>5.5&&_Mark.z<6.5)||(_Mark.z>9.5&&_Mark.z<10.5)){
            float scatter=saturate(dot(n,-l)*.5+.5)*pow(1-nv,1.67);
            lit+=base*float3(.276,.126,.062)*scatter;
            lit+=float3(.057,.031,.018)*sh*shade;
            lit+=.014*pow(saturate(dot(n,normalize(v+float3(-.52,.48,.18)))),17);
         }
         if(_Mark.z>6.5&&_Mark.z<7.5){
            float sheen=pow(saturate(1-abs(n.y*.83+.23*n.z-.261)),5.1);
            lit+=float3(.014,.012,.01)*sheen*(.36+fiberNoise);
         }
         if((_Mark.z>9.5&&_Mark.z<10.5)){
            float sx=abs(i.uv.x/.53);
            float sy=(i.uv.y-.26*1.32)/.48;
            float3 skey=normalize(float3(-.74,.618,-.774));
            float halfLambert=saturate(dot(skey,n)*.72+.327);
            float shadowMask=.782+.415*halfLambert;
            float sheen=pow(saturate(dot(n,normalize(v+skey))),33);
            float cheek=saturate(1-abs(sy-6.86)*4);
            float temples=saturate((sx-.413)*3);
            lit=lit*shadowMask+sheen*float3(.052,.032,.019);
            lit+=float3(.014,.009,.006)*cheek*halfLambert;
            float3 bristle=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*float2(3.7,3.1)).bga;
            float beard=(1-smoothstep(6.05,6.41,sy))*(.207+.522*temples)+.287*temples;
            if(_Mark.x<.5)lit*=1-saturate((bristle.g-.486)*6.77)*beard*bristle.b*.621;
            lit*=.876+.113*bristle.r+.092*bristle.b;
         }
         if(_Mark.z>14.5&&_Mark.z<15.5)lit+=base*(.178+.497*saturate(dot(-v,l))+.168*saturate(n.y));
         float clear=smoothstep(.2,1.2,p.y)*(1-smoothstep(2.8,4.5,p.y));
         lit+=clear*float3(.001,.003,.004);
         if(_Finish.w==0&&hero<.29){
            float grainShadow=1-smoothstep(.009,.149,dot(base,1));
            lit=lerp(lit,base*(light+.086)+spec*.219,grainShadow*.701);
         }
         if(d<17.0&&_Fibre.z>.71)lit*=.9+.077*n.y+.043*fiberNoise;
         if(_Mark.z>15.5&&_Mark.z<16.5){
            float dampness=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*.223).r;
            float stain=smoothstep(.372,.812,dampness);
            lit=lerp(lit,lit*float3(.73,.764,.799)+spec*.139,stain);
         }
         float2 shadow=p.xz-_Foot.xz;
         float2 friendShade=p.xz-_Friend.xz;
         float boot=_Foot.w*saturate(1-dot(shadow,shadow)*1.71)*saturate(1-abs(p.y-_Foot.y)*4.01);
         boot+=saturate(1-dot(friendShade,friendShade)*1.86)*saturate(1-abs(p.y-_Friend.y)*4.01);
         lit*=1-.51*boot;
         if(_HighPass<.5)lit*=lerp(.36,1,smoothstep(-.13,.58,p.y));
         if(leaf>.45){
            float mottled=field((p.xz+float2(.412,-.316)*p.y)*.227);
            float leaves=saturate(n.y+.177);
            float3 green=base*(ambient*.88+float3(.342,.365,.33)*leaves);
            float trunk=.656+.589*mottled;
            lit=lerp(lit,green,.831)*float3(.785,.865,.923)*trunk;
            lit=lerp(lit,dot(lit,float3(.22,.62,.16)).xxx,.229);
            lit+=float3(.016,.024,.022)*leaves*mottled*shade;
            float facing=saturate(dot(v,normalize(float3(.569,-.213,-.824))));
            float cliff=_HighPass*(1.-step(.03,abs(leaf-.73)))*smoothstep(13.,17.,p.y)*smoothstep(12.,23.,p.x);
            facing*=1.-.42*cliff;
            lit+=float3(.071,.078,.032)*facing*facing*leaves*(.144+.82*mottled)*shade;
            lit*=lerp(float3(1.,1.,1.),float3(.789,.813,.892),cliff);
         }
         if(_Mark.z>16.5&&_Mark.z<17.5){
           float2 z=float2(p.x+.883*p.z,p.y)*float2(1.913,.65);
           float3 f=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,z-float2(0,.797*_Tide)).rgb;
           float spark=f.r*.587+f.g*.236+f.b*.187;
           float height=saturate(i.uv.y);
           float hot=smoothstep(.221,.844,spark+.216-height*.393);
           clip(hot-.084-.227*height);
           float3 c=lerp(float3(.74,.072,.004),float3(2.61,1.046,.142),hot*hot);
           return half4(RainAir(c,p,d,v),1);
         }
         if(_Finish.w>0){
           float variation=.93+.052*sin(_Tide*7+p.z)+.027*sin(_Tide*4.81+p.x);
           if(_Mark.z>13.5&&_Mark.z<14.5){
             // 灯纸的薄厚和细篾。远处淡去密纹，减少移动时的闪动。
             float2 u=i.uv;
             float3 paper=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,u*float2(2.3,1.18)).rgb;
             float detail=1-smoothstep(2,11,d);
             float rib=abs(frac(u.y*18)-.5);
             variation*=.683+.223*paper.g+.218*paper.b+.132*paper.r;
             variation*=1-.117*(1-smoothstep(.014,.089,rib))*detail;
             variation*=.763+.237*saturate(1-abs(u.y-.5)*1.67);
             // 第一盏引灯透过篾条和灯纸映出的火苗，熄灯时此网格随灯芯一起收起。
             if(_HighPass>.5 && d<8. && all(abs(p-float3(31.075821,14.978632,96.957535))<float3(.155,.21,.155))){
                float draft=sin(_Tide*7.64+1.12*sin(_Tide*3.93))+.56*sin(_Tide*14.19);
                float h=p.y-14.953-.024*draft;
                float warmCore=exp2(-82.*h*h);
                float flicker=.657+.512*warmCore+.095*draft+.063*sin(_Tide*12.47+p.x*8.);
                variation*=lerp(1.,flicker,1.-smoothstep(3.4,7.7,d));
             }
           }
           if(_Mark.z>18.5){
             float2 t=p.xz+p.yy*float2(.026,.168);
             float3 pulp=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,t*float2(.226,.301)).rgb;
             float dark=1-smoothstep(.246,.866,pulp.r+.18*pulp.b);
             variation*=1.032-.733*dark+.14*(pulp.g-.5);
             base*=float3(.982,.912,.866)*(.632+.334*pulp.b);
           }
           lit=lerp(lit,base*_Finish.w*variation,saturate(_Finish.w*1.04));
         }
         // 着色的布料受蓝色天光，迎光边缘勾出湿麻与绒毛。
         if(hero>.18){
            float3 cool=lit*float3(.657,.758,.881);
            float rimCloth=pow(1-nv,3.14)*saturate(.21+n.y*.51+dot(n,l)*.68);
            cool+=float3(.162,.19,.219)*rimCloth*(.561+.439*shade);
            lit=lerp(lit,cool,.956*hero);
         }
         if(_HighPass<.5 && _Finish.w<.1 && hero<.18){
            float overhang=.57+.387*smoothstep(-4.691,-1.28,p.x);
            lit*=lerp(1,overhang,smoothstep(-8,2,p.z)*(1-smoothstep(11,18,p.z)));
         }
         if(_HighPass>.5&&p.z>88&&_Finish.w<.1){
            float copper=1.-step(.45,abs(_Mark.z-20));
            float3 tunnel=SpringLighting(lit,base,p,n,v,wet,ao,hero>.22?0:i.c.a,copper);
            lit=lerp(tunnel,lit,hero*.19);
         }
         if(_HighPass>.5&&_Finish.w<.1&&hero<.22){
            // 雨后明暗的差别主要在向上的木纤维。栏板和木柱保持暗色，面朝天的铺板映出雾和灯。
            if(_Mark.z>20.5&&_Mark.z<21.5&&rawN.y>.58&&d<45){
                float3 fleck=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*float2(.39,.82)).rgb;
                float3 film=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*float2(.123,.396)+.091*fleck.gb).rgb;
                float basin=.54*film.g+.35*fleck.b+.163*film.r+.168*fleck.r;
                float area=smoothstep(.465,.738,basin);
                float3 norm=SafeNormalize(lerp(n,float3((fleck.b-.51)*.095,1,(fleck.g-.494)*.192),.454+area*.372));
                float3 look=reflect(-v,norm);
                float edgeFilm=.066+.934*pow(1-saturate(dot(norm,v)),3.5);
                float3 cold=lerp(float3(.276,.356,.442),float3(.117,.193,.223),UnderSpring(p));
                float ridge=saturate(.463+.608*look.y);
                float shine=pow(saturate(dot(look,normalize(float3(-.366,.224,1.)))),6.31);
                float3 bronze=0;
                [unroll]for(int k=0;k<6;k++){
                    float3 ray=_Watch[k].xyz-p;
                    float sq=dot(ray,ray);float3 ld=ray*rsqrt(.001+sq);
                    float f=pow(saturate(dot(look,ld)),69);
                    bronze+=f*_Watch[k].w*(1-smoothstep(12,79,sq))*float3(1.02,.361,.066);
                }
                float amount=area*area*1.42+.071;
                lit=lit*(.886-.213*area+.135*(fleck.g-.5))+(cold*(.181+shine*.846)*ridge*edgeFilm+bronze*.722)*amount;
                lit*=1-.541*boot;
                // 松亭四柱落在铺板上。按柱础半径减弱反光，避免柱脚和木板之间亮出一圈。
                float2 postGap=abs(abs(p.xz-float2(2.1925,74.077))-float2(1.3805,1.86));
                lit*=.61+.39*smoothstep(.167,.536,length(postGap));
            }
            if(_Mark.z>21.5)lit*=float3(.336,.324,.314);
            float lodge=smoothstep(44,63,p.z)*(1.-smoothstep(80,91,p.z))*smoothstep(13,25,p.x);
            lit+=base*float3(.289,.294,.279)*lodge*(1.-.76*leaf*smoothstep(12.,18.,p.y));
            lit+=base*float3(.169,.19,.21)*saturate(1-p.z*.034);
         }
         #if !defined(HC_RELIEF) && !defined(HC_CUT) && !defined(HC_SURFACE)
           lit+=teaReflection;
         #endif
         // 铜门已经绕门轴向洞内旋转。把局部深度换回关闭时的坐标，免得铜绿落到门柱和钉帽上。
         [branch] if(_HighPass>.5 && d<10 && p.z>93.48 && p.z<95.86 && abs(p.y-15.45)<2.03 && hero<.1){
            float2 hinge=float2(abs(p.x-28.914)-2.283,p.z-93.515);
            float outward=.015-dot(hinge,float2(.9986894,-.0511813));
            float along=2.283+dot(hinge,float2(-.0511813,-.9986894));
            float3 gateLocal=float3(along-.452,p.y-15.553,outward);
            float detail=1.-smoothstep(4.,9.62,d);
            [branch] if(_Mark.z==20 && _Mark.w==0 && all(abs(gateLocal-float3(0,-.066,.26))<float3(.413,.49,.174))){
               float2 faceUV=gateLocal.xy+gateLocal.z*float2(.426,.31);
               float3 oxide=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,faceUV*1.16+.44,1.).rgb;
               float3 pores=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,faceUV*8.12+.064*oxide.rb,1.47).rgb;
               float stain=smoothstep(.402,.63,dot(oxide,float3(.344,.341,.151))+.166*pores.g);
               // 衔环下缘常年被手掌摩挲。鬃卷和背板凹处保留冷绿锈色。
               float wear=smoothstep(.278,.392,outward)*(1.-smoothstep(-.36,-.024,gateLocal.y));
               float green=(1.-.90*wear)*stain;
               float3 dark=lit*float3(.629,.706,.82)*(.65+.697*pores.g);
               float3 patina=lit*float3(.126,.528,.716)+float3(.003,.021,.018)*(.41+.84*pores.b);
               float3 ray=reflect(-v,SafeNormalize(n+(pores-.5)*.115));
               float ridge=pow(saturate(dot(ray,normalize(float3(-.75,.458,-.414)))),8.);
               float edge=pow(1.-saturate(dot(n,v)),1.7);
               float3 sheen=(ridge*.082+edge*.024)*float3(.55,.77,.89)*(1.-green*.71);
               lit=lerp(lit,lerp(dark,patina,green)+sheen+lit*wear*.28,detail);
            }
            // 灯火掠过松木纹，单独保留木板之间未上漆的缝。
            [branch] if(abs(_Finish.y-.422)<.001 && along>0 && along<2.252 && abs(outward-.105)<.002){
               float3 fibers=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,float2(along*2.47,p.y*.238),.94).rgb;
               float groove=smoothstep(.18,.72,.68*fibers.g+.32*fibers.r);
               float light=.484+.197*groove+.144*saturate(n.y);
               lit+=(base*light+float3(.006,.002,.0007)*groove)*detail;
            }
         }
         return half4(RainAir(lit,p,d,v),1);
      }
      ENDHLSL
   }
   Pass
   {
     Name "ShadowCaster"
     Tags {"LightMode"="ShadowCaster"}
     ZWrite On ColorMask 0
     HLSLPROGRAM
     #pragma target 3.5
     #pragma vertex sv
     #pragma fragment sf
     #pragma multi_compile_local _ HC_RELIEF HC_CUT
     float3 _LightDirection;
     B sv(A a){
        B b; b.wp=positionWs(a);
        b.wn=TransformObjectToWorldNormal(a.n);
        b.clipPos=TransformWorldToHClip(ApplyShadowBias(b.wp,b.wn,_LightDirection));
        #if UNITY_REVERSED_Z
           b.clipPos.z=min(b.clipPos.z,b.clipPos.w*UNITY_NEAR_CLIP_VALUE);
        #else
           b.clipPos.z=max(b.clipPos.z,b.clipPos.w*UNITY_NEAR_CLIP_VALUE);
        #endif
        b.uv=a.uv;b.c=1;return b;
     }
     half4 sf(B i):SV_Target{
        discardMask(i.uv,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a);
        return 0;
     }
     ENDHLSL
   }
 }
}
