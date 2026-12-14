Shader "Hechuan/RainRock"
{
 Properties {
    _MainTex("底色",2D)="white"{}
    _Relief("岩理",2D)="bump"{}
    _Surface("湿度",2D)="white"{}
    _Moss("地衣",2D)="black"{}
    _Mark("岩性",Vector)=(0,0,0,0)
 }
 SubShader{
    Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-5"}
    Cull Off
    Pass{
        Tags{"LightMode"="UniversalForwardOnly"}
        HLSLPROGRAM
        #pragma target 3.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
        #pragma multi_compile_fragment _ _SHADOWS_SOFT
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Weather);SAMPLER(sampler_Weather);
        TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
        TEXTURE2D(_Relief);SAMPLER(sampler_Relief);
        TEXTURE2D(_Surface);SAMPLER(sampler_Surface);
        TEXTURE2D(_Moss);SAMPLER(sampler_Moss);
        CBUFFER_START(UnityPerMaterial)
        float4 _Mark;
        CBUFFER_END
        float4 _Horizon,_Dust,_Foot,_Watch[8],_Traders[12];
        float _Tide;
        #include "RainAir.hlsl"
        #include "SpringLight.hlsl"
        struct A{ float3 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;};
        struct B{ float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;half4 c:COLOR;};
        B vert(A a){
            B o;
            o.p=TransformObjectToWorld(a.pos);o.pos=TransformWorldToHClip(o.p);
            o.n=TransformObjectToWorldNormal(a.n);o.uv=a.uv;o.c=a.c;
            return o;
        }
        float3 localNormal(float3 p,float2 uv,float3 n,float3 map){
            float3 s=ddx(p),t=ddy(p);
            float2 u=ddx(uv),v=ddy(uv);
            float3 a=cross(t,n),b=cross(n,s);
            float3 x=a*u.x+b*v.x;float3 y=a*u.y+b*v.y;
            float k=rsqrt(max(max(dot(x,x),dot(y,y)),1e-12));
            return SafeNormalize(n*max(.213,map.z)+k*(map.x*x+map.y*y));
        }
        half4 frag(B i):SV_Target{
            float3 p=i.p;
            if(_HighPass<.5&&_WorldSpaceCameraPos.y<0)clip(p.y+.028);
            float3 delta=_WorldSpaceCameraPos-p;
            float d=length(delta);float3 v=delta/max(d,.001);
            ClearSight(p,delta,i.pos.xy,d);
            float3 N=SafeNormalize(i.n);if(dot(N,v)<0)N=-N;
            float2 uv=i.uv;
            float kind=_Mark.x;
            float3 color=i.c.rgb;
            float3 lit=0;
            float3 l=_MainLightPosition.xyz;
            float3 cell=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,(p.xz+p.y*float2(.412,-.61))*.0281).rgb;
            float nl=saturate(dot(N,l));
            if(_Mark.z>.5){
                float relief=.087+.326*nl+.083*saturate(N.y);
                float2 scar=float2(p.x-p.z*.58,p.y+.23*p.x+.14*p.z);
                float3 grainRock=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,scar*.0426+cell.rg*.082).rgb;
                float glyph=saturate(.371+5.94*dot(grainRock,float3(.28,.56,.16)));
                lit=color*color*relief*float3(.591,.779,.913)*(.644+.611*cell.b)*lerp(.78,1.34,glyph);
                // 远山的岩面仍有迎光面和背阴沟，雾气统一在最后叠加。
                if(kind<6.5){
                    float ridge=saturate(dot(N,normalize(float3(-.662,.46,-.594)))+.112);
                    float ridges=smoothstep(.317,.654,cell.r*.722+.272*cell.b+.116*glyph);
                    lit=lit*(.718+.521*ridge)*(.611+.642*ridges)+float3(.013,.021,.033)*ridge;
                }
                if(kind>6.5&&kind<7.5)lit=lerp(float3(.101,.143,.161),float3(.357,.461,.515),cell.g);
                if(kind>7.5){
                    float3 grain=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p.xz*.096).rgb;
                    lit*=float3(1.196,1.087,.79)*(.61+2.791*grain.rgb);
                }
                return half4(RainAir(lit,p,d,v),1);
            }
            float road=_Mark.y;
            if(kind>4.5){
                float3 q=float3(p.x*.811+p.z*.582,p.y-.458*p.x+.219*p.z,p.z*.811-p.x*.582);
                uv=float2(q.x+.391*q.z,q.y+.165*q.z)*.146+.046*cell.xz;
            }
            float3 raw=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
            float3 arm=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,uv).rgb;
            float3 normal=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,uv));
            normal.xy*=lerp(.927,.49,smoothstep(7,32,d));
            float3 n=localNormal(p,uv,N,normal);
            if(kind>4.5){
                // 岩壁按世界坐标三面投影，避免大三角面转角把纹理拉长。
                float3 p0=p*.176;
                p0.y-=.477*p0.x-.224*p0.z;
                float3 w=abs(N);w*=w;w*=w;w/=max(dot(w,1.0),.00001);
                float2 sx=p0.zy+cell.rg*.071,sy=p0.xz+cell.bg*.062,sz=p0.xy+cell.rb*.063;
                float3 tri=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,sx).rgb*w.x+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,sy).rgb*w.y+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,sz).rgb*w.z;
                float3 tx=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,sx));
                float3 ty=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,sy));
                float3 tz=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,sz));
                n=SafeNormalize(N+.968*(float3(0,tx.y,tx.x)*w.x+float3(ty.x,0,ty.y)*w.y+float3(tz.x,tz.y,0)*w.z));
                raw=tri*(.739+.397*cell.b);
                arm.rg=float2(saturate(dot(tri,3.8)+.413),.756);
            }
            float ao=lerp(.417,1,arm.r);
            float gray=dot(raw,float3(.268,.627,.105));
            float3 base=color*lerp(raw,gray.xxx,kind<1.5||kind>4.5?.61:.22);
            base*=kind<1.5?float3(1.494,1.53,1.62):kind<2.5?float3(.573,.503,.413):kind<4.5?float3(.623,.658,.706):float3(1.021,1.237,1.481);
            // 新断面沿用扫描件自己的纹理岛。把干燥黄岩压到此地同一层偏蓝的湿页岩里。
            if(_Mark.w<-.5){
                float3 wetStone=lerp(raw,gray.xxx,.79)*float3(.548,.648,.747);
                float3 root=lerp(raw,gray.xxx,.24)*float3(.876,.91,.812);
                base=color*(_Mark.w<-1.5?root:wetStone);
                ao*=smoothstep(.02,.61,arm.r)*.39+.61;
            }
            if(kind==3||kind==5){
                float2 mu=(p.xz+float2(.453,-.71)*p.y)*.326;
                float3 moss=SAMPLE_TEXTURE2D(_Moss,sampler_Moss,mu).rgb;
                float growth=smoothstep(.62,.971,cell.r*.587+.267*cell.g+.37*N.y);
                base=lerp(base,moss*color*float3(.483,.539,.351),growth*.636);
            }
            float2 tex=p.xz*.1123;
            float3 small=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,tex).rgb;
            float4 gravel=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,tex*4.763+.013*small.gb);
            float patch=small.r*.43+small.g*.26+.162*cell.b-.132*arm.g+.121*gravel.r+.104*gravel.b;
            float worn=patch+.108*(1-arm.g);
            // 坡路的雨水留在低处。街上石板沿磨损方向积水，粗糙程度随裂缝而变。
            float puddle=road*smoothstep(.445,.584,worn+.023*(1-_HighPass))*smoothstep(.801,.988,N.y);
            float wet=saturate((1.0-arm.g)*1.215+.23*road+.251*cell.g);
            n=SafeNormalize(lerp(n,float3((gravel.b-.5)*.083,1,(gravel.g-.5)*.081),.842*puddle));
            float3 refl=reflect(-v,n);
            float nv=saturate(dot(v,n));float fres=.037+.963*pow(1-nv,4.61);
            Light sun=GetMainLight(TransformWorldToShadowCoord(p));
            float shade=lerp(.107,1,sun.shadowAttenuation);
            float lighting=saturate(.15+.881*dot(n,l));
            float3 sky=lerp(float3(.162,.202,.265),float3(.63,.748,.92),saturate(.536*(n.y+.85)));
            float3 glow=sky*(.597+.28*cell.r)+shade*lighting*float3(.941,.86,.718);
            lit=base*ao*glow*(1-.334*wet-.26*puddle);
            float veins=gravel.g*.49+gravel.r*.292+.28*small.b;
            lit*=lerp(.87,1.091,smoothstep(.294,.711,veins));
            if(kind>2.5){
                float facet=saturate(1.3*dot(n,float3(-.313,.849,.401))+.04);
                lit*=lerp(.744,1.192,facet);
                // 雨后亮光沿岩脊跳动，背坡留冷色。
                float silver=pow(saturate(dot(n,normalize(float3(-.421,.86,-.27)))),6.0);
                lit+=float3(.082,.097,.109)*silver*smoothstep(.35,.831,cell.r+.24*small.b)*ao*(.21+.79*shade);
            }
            float refEye=saturate(.69*refl.y+.25);
            float breakLight=pow(saturate(dot(refl,normalize(float3(-.39,.29,1)))),14.7);
            float3 env=lerp(float3(.032,.049,.068),float3(.263,.326,.457),smoothstep(.071,.447,refEye));
            env+=breakLight*float3(.646,.604,.509);
            float skylight=gravel.b+.246*small.g-.146*gravel.r;
            float shine=smoothstep(.227,.84,skylight);
            env*=lerp(.337,1.214,shine);
            
            float3 h=SafeNormalize(v+l);
            float sparkle=.556*pow(saturate(dot(n,h)),lerp(21,141,wet))*(.068+.63*wet)*shade;
            lit+=env*(fres+.017)*(.054+wet*.283+puddle*.497)*(.519+shade*.481)*ao;
            lit+=sparkle*(.263+.677*arm.r);
            float glimmer=pow(saturate(dot(refl,normalize(float3(-.084,.33,.948)))),16.);
            lit+=float3(.311,.374,.459)*glimmer*smoothstep(.364,.856,shine)*wet*(.046+.56*road)*(.179+fres)*ao;
            
            if(road>.5||d<13){
                float nearLamp=i.c.a*.732;
                float lampSpec=0;
                [unroll]for(int k=0;k<4;k++){
                    float3 ray=_Watch[k].xyz-p;
                    float sq=dot(ray,ray);
                    float3 dir=ray*rsqrt(.001+sq);
                    float amount=_Watch[k].w*max(0,1/(.517+sq)-.012);
                    nearLamp+=amount*saturate(dot(n,dir));
                    float spec=saturate(dot(refl,dir));
                    spec*=spec;spec*=spec;spec*=spec;spec*=spec;spec*=spec;
                    lampSpec+=spec*amount;
                }
                lit+=(base*nearLamp+(.58*wet+.941*puddle)*lampSpec)*float3(2.66,1.088,.293);
            }
            if(road>.5&&d<53){
                // 用河道上空的开口收住天光。倒影随目光、灯笼位置和每一块青石的坡度移动。
                float2 wav=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*float2(.21,.42)).gb;
                float strip=smoothstep(.446,.671,worn+.152*(wav.x-.47))*smoothstep(.808,.971,N.y);
                float wetPatch=saturate(strip+.29*puddle);
                float3 sheet=SafeNormalize(lerp(n,SafeNormalize(N+float3(.16*(gravel.r-.48),.05,.27*(gravel.g-.49))),.638*wetPatch));
                float3 bounce=reflect(-v,sheet);
                float angle=pow(1-saturate(dot(sheet,v)),3.25);
                float3 reflected=0;
                float ragged=.055+1.23*smoothstep(.317,.814,gravel.b+.267*small.g-.23*gravel.r);
                float band=pow(saturate(dot(bounce,normalize(float3(.115,.351,1)))),lerp(16.8,7.7,_HighPass));
                reflected+=float3(.427,.536,.682)*band*(.171+1.19*angle);
                reflected+=float3(.265,.355,.44)*angle*(.214+.795*shade);
                if(_HighPass<.5){
                    // 铺面与檐灯在水迹里拉出断续的橙色光带。
                    [unroll]for(int m=0;m<8;m++){
                        float3 delta=_Watch[m].xyz-p;
                        float r2=dot(delta,delta);
                        float3 wi=delta*rsqrt(.001+r2);
                        float3 offset=bounce-wi;
                        float spread=dot(offset,offset*float3(1,.153,1));
                        float amount=rcp(.978+spread*66);
                        reflected+=float3(3.32,1.548,.476)*amount*amount*_Watch[m].w/(.7+.065*r2);
                    }
                    float grounding=0;
                    [unroll]for(int t=0;t<12;t++){
                        float3 dp=p-_Traders[t].xyz;
                        float around=saturate(1-dot(dp.xz,dp.xz)*2.127);
                        grounding+=around*around*saturate(1-abs(dp.y)*3.774)*_Traders[t].w;
                    }
                    float mask=saturate(grounding);
                    lit*=float3(.557,.561,.59)*(1-mask*.651);
                    reflected*=1-mask*.94;
                }else lit*=.744;
                float depthFade=1-smoothstep(9.,lerp(31.,19.,_HighPass),d);
                float response=lerp(.13,1,depthFade)*lerp(1,.641,_HighPass);
                lit=lit*(1-.249*wetPatch)+reflected*(.013+.577*wetPatch)*ragged*ao*response;
            }
            float3 under=p-_Foot.xyz;
            if(_Mark.w>.5)lit*=lerp(1.,.49,smoothstep(77.,93.,p.z));
            if(_HighPass>.5&&p.z>88)
                lit=SpringLighting(lit,base,p,n,v,wet+puddle*.15,ao,i.c.a,0);
            lit*=1-.63*_Foot.w*saturate(1-dot(under.xz,under.xz)*1.87)*saturate(1-abs(under.y)*3.678);
            return half4(RainAir(lit,p,d,v),1);
        }
        ENDHLSL
    }
    UsePass "Hechuan/Harbour/ShadowCaster"
 }
}
