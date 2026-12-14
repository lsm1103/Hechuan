#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class FerryWalk
{
    IEnumerator CheckHills(string folder,string[] args){
        Directory.CreateDirectory(folder);
        var log=new List<string>();
        string output=Path.Combine(folder,"运行检查.txt");
        bool pass=true;
        void Note(string s){log.Add(s);File.WriteAllLines(output,log);Debug.Log("[山径验收] "+s);}
        void Assert(bool valid,string what){Note((valid?"通过　":"未通过　")+what);pass&=valid;}
        int centeredFrames=0;
        float peakOffset=0;
        void CheckCenter(){
            if(act!=Act.Street)return;
            Vector3 p=eye.WorldToViewportPoint(player.root.position+Vector3.up*1.05f);
            peakOffset=Mathf.Max(peakOffset,p.z<=0?1f:Mathf.Abs(p.x-.5f));
            centeredFrames++;
        }
        void ReportCenter(){
            Note($"自由镜头抽检 {centeredFrames} 帧，角色中轴距水平中心最远 {peakOffset*Screen.width:F3} 像素，窗口宽度 {Screen.width}。");
            Assert(centeredFrames>0&&peakOffset*Screen.width<.5f,"人物中轴始终在画面水平中央");
        }
        IEnumerator Shot(string name){
            yield return null;yield return new WaitForEndOfFrame();
            string path=Path.Combine(folder,name+".png");
            var t=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path,t.EncodeToPNG());Destroy(t);
            var ankle=eye.WorldToViewportPoint(player.root.position);
            CheckCenter();
            var tip=eye.WorldToViewportPoint(player.bone[5].position+Vector3.up*.396f);
            Note($"{name}　落脚点 {player.root.position}　镜头 {eye.transform.position}　人物占高 {100*(tip.y-ankle.y):F1}%　画面横向 {100*ankle.x:F1}%");
        }
        void Place(Vector3 v,float turn,float tilt,float zoom){
            yaw=turn;pitch=tilt;desiredRange=zoom;velocity=Vector3.zero;speed=0;autoWalk=false;
            ClearFeet();player.root.SetPositionAndRotation(new Vector3(v.x,Tread(v),v.z),Quaternion.Euler(0,turn+5,0));
            AnimateWorld(0);Follow(0,true);Lighting(0);
        }
        void Set(float z,float turn,float tilt,float zoom,bool side=false){
            var trail=side?plankPath:mainPath;
            Vector3 first=trail.point[0];
            foreach(var p in trail.point){if(p.z>=z)break;first=p;}
            Place(first,turn,tilt,zoom);
        }
        yield return new WaitForSecondsRealtime(.65f);
        hideInk=true;
        if(Array.IndexOf(args,"-vista")>=0){
            yield return Shot("山口");
            ChangeScene(false,true);
            yield return Shot("街口");
            Place(new Vector3(-1.737f,0,.67f),-26.9f,-4.6f,6.3f);yield return Shot("盐庄");
            Place(new Vector3(-1.739f,0,.67f),11.47f,6.6f,5.86f);yield return Shot("系船");
            Place(World(SaltToWorld(.03f,.09f)),-27.5f,-12.7f,4.94f);yield return Shot("阶下");
            Place(World(SaltToWorld(.03f,5.62f)),-27.5f,-8.27f,4.73f);yield return Shot("阶中");
            Place(World(SaltToWorld(.03f,8.41f)),136,15.391f,4.73f);yield return Shot("阶上");
            Place(new Vector3(-1.48f,0,4.78f),-5.57f,2.863f,6.4f);yield return Shot("鱼铺");
            Place(new Vector3(-1.318f,0,10.83f),4.36f,3.3f,6.4f);yield return Shot("街中");
            Place(new Vector3(.23f,0,13.52f),36.2f,1.625f,5.33f);yield return Shot("水碓");
            Application.Quit(0);yield break;
        }
        if(Array.IndexOf(args,"-optics")>=0){
            // 比较镜臂、俯仰和地平线的位置，沿用正式跟随相机的碰撞与取景逻辑。
            IEnumerator At(int no,float y,float b,float d,bool ridge){
                yaw=y;pitch=b;desiredRange=d;
                player.root.rotation=Quaternion.Euler(0,ridge?17:7.5f,0);AnimateWorld(0);Follow(0,true);Lighting(0);
                yield return Shot($"{no:00}-取景");
            }
            yield return At(1,0,7.414f,6.27f,true);
            yield return At(2,1.7f,5.5f,6.61f,true);
            yield return At(3,-2.42f,7.214f,6.94f,true);
            yield return At(4,1.11f,6.181f,5.836f,true);
            yield return At(5,3.42f,5.73f,7.16f,true);
            yield return At(6,-1.376f,8.24f,5.63f,true);
            Set(51.65f,-6.88f,.34f,5.97f);yield return Shot("07-取景");
            Set(51.8f,-2.291f,1.41f,5.524f);yield return Shot("08-取景");
            Set(51.13f,2.333f,.04f,6.28f);yield return Shot("09-取景");
            Set(54.113f,-4.19f,.322f,5.08f);yield return Shot("10-取景");
            ChangeScene(false,true);
            yield return At(11,5.1f,2.23f,5.86f,false);
            yield return At(12,7.7f,1.12f,6.22f,false);
            yield return At(13,10.1f,3.2f,5.76f,false);
            yield return At(14,4.1f,.58f,6.64f,false);
            yield return At(15,3.1f,2.66f,5.37f,false);
            yield return At(16,6.73f,4.55f,6.58f,false);
            Place(new Vector3(-.63f,0,3.524f),17.01f,2.853f,5.53f);yield return Shot("17-取景");
            Place(new Vector3(.23f,0,13.524f),36.2f,1.625f,5.33f);yield return Shot("18-取景");
            Place(new Vector3(.73f,0,16.04f),48.39f,.97f,5.25f);yield return Shot("19-取景");
            Application.Quit(0);yield break;
        }
        if(Array.IndexOf(args,"-around")>=0){
            // 对比同一帧有无主角的实拍。投影坐标正确时，衣服仍可能被屋檐或岩壁挡住。
            // 只在本机验收时运行，随游戏编译但不会在日常操作中读取画面。
            var end=new WaitForEndOfFrame();
            int views=0,blocked=0;float least=1;
            var xs=new[]{0f,0f,0f,0f,0f,0f,0f,0f,0f,0f,0f,2.48f,-1.813f,-1.027f,1.131f,-1.444f,3.584f};
            var zs=new[]{0f,12.71f,52.26f,70.41f,79.56f,90.46f,95.58f,109.16f,120.47f,132.28f,140.94f,74.18f,0.1f,6.41f,11.36f,17.37f,24.36f};
            var log2=new List<string>();
            int count=Array.IndexOf(args,"-angles")>=0?30:12;
            for(int s=0;s<zs.Length;s++){
                if(s==12)ChangeScene(false,true);
                for(int j=0;j<count;j++){
                    float heading=360f*j/count;
                    float up= j%5==3?25.6f:j%5==1?-7f:HomeTilt;
                    float distance=j%7==2?9.18f:j%7==6?3.32f:DefaultRange;
                    if(hills&&s!=11)Set(zs[s],heading,up,distance,s==4);
                    else Place(new Vector3(xs[s],0,zs[s]),heading,up,distance);
                    player.root.rotation=Quaternion.identity;
                    AnimateWorld(0);Lighting(0);
                    yield return null;yield return end;
                    var t=ScreenCapture.CaptureScreenshotAsTexture();
                    var p=eye.WorldToViewportPoint(player.root.position+Vector3.up*1.084f);
                    CheckCenter();
                    var q=eye.WorldToViewportPoint(player.root.position+Vector3.up*1.683f);
                    int x=(int)(p.x*t.width),z=(int)(p.y*t.height);
                    int dh=(int)(Mathf.Abs(q.y-p.y)*t.height);
                    int w=Mathf.Max(2,(int)(.217f*dh));
                    int h=Mathf.Max(3,(int)(.443f*dh));
                    var pixels=t.GetPixels32();
                    ShowWalker(false);
                    yield return null;yield return end;
                    var u=ScreenCapture.CaptureScreenshotAsTexture();
                    ShowWalker(true);
                    var plain=u.GetPixels32();
                    float changed=0;
                    for(int v=z-h;v<z+h;v++)for(int i=x-w;i<x+w;i++){
                        if(v<0||v>=t.height||i<0||i>=t.width)continue;
                        int k=i+v*t.width;var a=pixels[k];var b=plain[k];
                        if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>21)changed++;
                    }
                    float f=changed/(4*w*h);least=Mathf.Min(least,f);
                    bool bad=f<.43f||p.z<1||x<=w||z<=h;
                    string label=$"位置 {s}，方位 {heading:F1}°，仰俯 {up:F1}°，距离 {distance:F2} 米，躯干像素变化 {100*f:F1}%";
                    log2.Add($"{views:D4}　"+label);
                    if(bad){blocked++;Note("待复核　"+label);}
                    if(bad||Array.IndexOf(args,"-gallery")>=0)
                        File.WriteAllBytes(Path.Combine(folder,views.ToString("D4")+".jpg"),t.EncodeToJPG(88));
                    views++;Destroy(t);Destroy(u);
                }
            }
            File.WriteAllLines(Path.Combine(folder,"转镜抽检.txt"),log2);
            Note($"共 {views} 个实机角度，最低躯干变化 {100*least:F1}%，疑似遮挡 {blocked} 个。");
            Assert(blocked==0,"环顾时躯干可见");
            ReportCenter();
            Application.Quit(pass?0:4);
            yield break;
        }
        yield return Shot("01-初见狮驼岭");
        hideInk=false;
        yield return Shot("02-山口题字");
        hideInk=true;
        Set(51.8f,-2.291f,1.41f,5.524f);
        yield return Shot("03-松下岔路");
        Set(58.84f,29.67f,-4.432f,5.45f);
        yield return Shot("04-石阶望楼");
        Set(68.45f,-26.4f,-3.458f,5.72f,true);
        yield return Shot("05-临渊栈桥");
        Set(79.7f,-36.13f,-3.2f,4.561f,true);
        yield return Shot("06-听瀑台");
        Set(10.176f,8.46f,3.514f,5.616f);
        yield return Shot("07-回头弯");
        Set(21.16f,34.023f,1.465f,5.96f);
        yield return Shot("08-峡谷中段");
        Set(38.16f,36.71f,-1.31f,5.716f);
        yield return Shot("09-崖边坡道");
        Set(74.61f,1.617f,1.621f,5.4f);
        yield return Shot("10-茶楼前");
        Set(86.35f,-14.42f,.375f,5.3f);
        yield return Shot("11-洞口");
        Set(48.146f,-96.21f,8.3f,6.253f);
        yield return Shot("12-俯望河谷");
        Place(new Vector3(2.46f,0,74.03f),-14.73f,-6.23f,4.957f);
        yield return Shot("亭-栏外");
        Set(94.71f,1.7f,1.27f,5.132f);
        yield return Shot("洞-推门");
        Set(108.38f,-17.26f,11.31f,5.343f);
        WalkEcho(.44f);Lighting(0);
        yield return Shot("洞-回廊");
        Set(124.78f,10.37f,-4.125f,5.646f);
        WalkEcho(.44f);Lighting(0);
        yield return Shot("洞-天井");
        Set(132.78f,8.427f,-3.86f,5.97f);
        WalkEcho(.44f);Lighting(0);
        yield return Shot("洞-灯桥");
        Set(141.04f,0,-10.27f,6.51f);
        WalkEcho(.47f);Lighting(0);
        yield return Shot("洞-钟台");
        hideInk=false;yield return Shot("洞-叩钟提示");hideInk=true;
        ResetEcho();
        ChangeScene(false,true);
        yield return Shot("13-禾川渡口");
        hideInk=false;yield return Shot("14-渡口题字");hideInk=true;
        Place(new Vector3(-1.111f,0,8.81f),27.26f,1.337f,5.61f);yield return Shot("15-岸边");
        Place(new Vector3(.483f,0,19.07f),57.519f,2.651f,5.35f);yield return Shot("16-码头");
        Place(new Vector3(.23f,0,13.524f),36.2f,1.625f,5.33f);yield return Shot("17-水碓近景");
        if(Array.IndexOf(args,"-quick")<0){
            ChangeScene(true,true);Restart();
            void TickN(int n,Vector2 input=default,bool run=false){
                for(int i=0;i<n;i++){Tick(1f/60,input,run);CheckCenter();}
            }
            Assert(score.clip==music["Mist"]&&music["Mist"].length>54,"山口配乐已载入");
            ToggleScore();TickN(139);
            Assert(score.volume<.001f&&melody.volume==0&&forest.volume>.01f&&voice.volume>.5f,
                "只关配乐保留环境和铜铃");
            ChangeScene(false,true);
            Assert(score.clip==music["Wharf"]&&music["Wharf"].length>42&&score.volume==0,
                "切换到渡口仍保留关闭配乐的选择");
            ToggleScore();TickN(95);
            Assert(score.volume>.01f&&score.volume<.17f&&bed.volume<.13f&&mill.volume<.07f,
                "渡口配乐平滑恢复，控制河水与水车音量");
            Silence();bool quiet=true;
            foreach(var bus in buses)quiet&=bus.mute;
            Silence();foreach(var bus in buses)quiet&=!bus.mute;
            Assert(quiet,"静音与开声覆盖所有声部");
            ChangeScene(true,true);
            Vector2 center=new Vector2(W*.5f,H*.5f);
            DragTo(center+Vector2.right*80,false);TickN(3);
            Assert(Mathf.Abs(yaw-HomeYaw)<.0001f,"只移动鼠标时相机静止");
            StartDrag(center,true);DragTo(center+Vector2.right*80,false);DragTo(center+Vector2.right*131,true);
            TickN(34);
            Assert(Mathf.Abs(Mathf.DeltaAngle(HomeYaw,actualYaw)-131*.136f)<.015f,"拖动到松手的位移完整计入");
            Align();TickN(95);
            Assert(Mathf.Abs(Mathf.DeltaAngle(HomeYaw,actualYaw))<.035f,"原地环顾后按回正恢复开场机位");
            var keep=yaw;
            StartDrag(center,false);OnApplicationFocus(false);DragTo(center+Vector2.up*157,true);
            Assert(yaw==keep&&mouseHeld==0,"窗口失焦时取消拖动");
            Restart();
            ActionKey();TickN(34);
            Look(new Vector2(-217,84));TickN(75);
            Assert(autoWalk,"拖动环顾时保持循路行走");
            ActionKey();TickN(47);
            var ori=eye.transform.rotation;
            TickN(520);
            Assert(Quaternion.Angle(ori,eye.transform.rotation)<.1f,"松开鼠标停留八秒不抢镜");
            // 按住正前键时不走自动路线，比较三种帧率下最慢的连续半秒。拉视角后不应被道路带走。
            foreach(int fps in new[]{30,60,120}){
                Restart();bool running=fps!=60;
                float through=999f,top=0;int j=0;float length0=0;
                ResetEcho();
                for(;j<fps*137&&!AtPass;j++){
                    float prev=actualYaw;
                    Tick(1f/fps,Vector2.up,running);
                    CheckCenter();
                    if((j+1)%(fps/2)==0){
                        if(j>=fps)through=Mathf.Min(through,(travelled-length0)*2);
                        length0=travelled;
                    }
                    top=Mathf.Max(top,Mathf.Abs(Mathf.DeltaAngle(prev,actualYaw))*fps);
                }
                Note($"按住正前键，{fps} 帧每秒，{j/(float)fps:F2} 秒，{travelled:F2} 米，最慢半秒 {through:F2} 米每秒，跟随镜头每秒最多转 {top:F1} 度，位置 {player.root.position}。");
                Assert(!autoWalk&&AtPass&&through>(running?2.56f:1.19f),"正前键能连续走过弯道");
                yield return null;
            }
            Restart();TickN(162,Vector2.up);
            Assert(walkTime>2&&!ShowBoatLine,"山道上没有渡口的开场对白");
            ChangeScene(false,true);TickN(162,Vector2.up);
            Assert(ShowBoatLine,"走下盐街时保留渡口对白");
            ChangeScene(true,true);
            Restart();Look(new Vector2(136,-35));TickN(97);
            float savedYaw=yaw;
            TickN(200,Vector2.up);
            Assert(Mathf.Abs(Mathf.DeltaAngle(savedYaw,yaw))<.05f,"拖过视角后按正前键不会被道路扭转镜头");
            // 回正时从人物正前方转回身后。半圈也不能一帧跳到另一边。
            Look(new Vector2(1186,226));TickN(70);
            Align();float backMax=0;
            for(int j=0;j<180;j++){
                var rot=eye.transform.rotation;TickN(1);
                backMax=Mathf.Max(backMax,Quaternion.Angle(rot,eye.transform.rotation));
            }
            Note($"大角度回正时，每帧最大转角 {backMax:F2} 度。");
            Assert(backMax<2.35f&&Mathf.Abs(Mathf.DeltaAngle(actualYaw,player.root.eulerAngles.y))<.4f,"半圈回正有转速限制");
            Restart();TickN(26);
            ResetEcho();
            float worst=0;Vector3 last=player.root.position;
            ActionKey();
            int frame=0;
            while(autoWalk&&frame<7150){
                TickN(1);frame++;
                worst=Mathf.Max(worst,(player.root.position-last).magnitude);
                last=player.root.position;
                if(frame%360==0)yield return Shot((20+frame/360).ToString()+"-实走");
            }
            Note($"上山 {travelled:F2} 米，单帧最大位移 {worst:F3} 米，落脚点 {player.root.position}");
            Assert(AtPass&&!autoWalk&&worst<.1f,"山路全程可行");
            Assert(lit==Lanterns&&ByBell&&springActive&&poolEye.enabled,"路过八盏引灯并启用潭水倒影");
            ActionKey();TickN(38);
            Assert(echoed&&!autoWalk&&echoTime>.5f&&Quaternion.Angle(chimeBody.rotation,Quaternion.identity)>2,"叩钟后钟体绕真实吊轴摆动");
            hideInk=false;yield return Shot("洞-回音");hideInk=true;
            TickN(46);
            var beforeEcho=player.root.position;
            ChangeScene(false);ChangeScene(true);
            Assert(echoed&&lit==Lanterns&&Vector3.Distance(beforeEcho,player.root.position)<.003f,"往返保留钟声和引灯进度");
            yaw=179;ActionKey();TickN(3620,Vector2.zero,true);
            Assert(!autoWalk&&Vector2.Distance(Flat(player.root.position),RidgeStart)<.52f&&!springActive,"可从钟台回到山口并关闭倒影");
            Place(new Vector3(5.61f,0,74.06f),0,1.7f,5.21f);
            TickN(118,Vector2.left);TickN(23);
            Assert(AtRest&&player.root.position.x>1.758f,"由桥面走进亭内，长凳前留有净空");
            ActionKey();TickN(116);Assert(heardFalls&&listenTime>0,"坐亭听瀑获得山门方向");
            ActionKey();TickN(1360);Assert(!autoWalk&&AtFork,"侧亭返回栈桥和山路");
            Set(52.84f,-33,1.535f,6.18f);
            ActionKey();Align();float forkMax=0;
            for(int j=0;j<72;j++){
                var rot=eye.transform.rotation;TickN(1);
                forkMax=Mathf.Max(forkMax,Quaternion.Angle(rot,eye.transform.rotation));
            }
            Note($"选栈桥同时回正，每帧最大转角 {forkMax:F2} 度。");
            Assert(branch&&forkMax<1.85f&&Mathf.DeltaAngle(0,actualYaw)<-16,"选桥跟随桥的走向");
            TickN(1480);
            Assert(Panorama&&!autoWalk,"左转抵达听瀑台");
            Assert(Vector3.Dot(player.root.forward,World(new Vector2(-3.61f,96.36f)-Flat(player.root.position)).normalized)>.995f,"抵达后自然朝向瀑布");
            ActionKey();TickN(1480);
            Assert(!autoWalk&&AtFork,"回到老松岔口");
            var here=player.root.position;
            ChangeScene(false);ChangeScene(true);
            Assert((here-player.root.position).magnitude<.001f,"往返切景保留位置");
            ChangeScene(false,true);
            Place(new Vector3(-1.198f,0,.3f),0,2.3f,5.9f);
            TickN(83,Vector2.left,true);float leftX=player.root.position.x;
            TickN(8,Vector2.right,true);
            Assert(player.root.position.x-leftX>.064f,"撞到墙后立即反向，八帧内已经离开墙面");
            Restart();TickN(46,Vector2.up);
            Jump();Zoom(-3.4f);TickN(29,Vector2.right,true);Zoom(7);
            TickN(43,Vector2.left,true);TickN(32);
            Assert(!flying,"横移起跳和连续缩放后落地");
            Place(new Vector3(3.64f,0,24.48f),-61,6,5.71f);
            StartDrag(center,true);DragTo(center+Vector2.right*74,true);TickN(71);
            ori=eye.transform.rotation;TickN(516);
            Assert(Quaternion.Angle(ori,eye.transform.rotation)<.08f,"停在船头八秒后保持侧向环顾");
            foreach(bool high in new[]{false,true}){
                ChangeScene(high,true);
                float maxChange=0,back=10,maxFoV=0;
                float field=eye.fieldOfView;
                var lastRot=eye.transform.rotation;
                for(int i=0;i<480;i++){
                    Look(new Vector2(1.5f/.136f,.174f*Mathf.Sin(i*.0201f)));TickN(1);
                    var t=eye.transform;
                    maxChange=Mathf.Max(maxChange,Quaternion.Angle(lastRot,t.rotation));
                    lastRot=t.rotation;maxFoV=Mathf.Max(maxFoV,Mathf.Abs(field-eye.fieldOfView));
                    back=Mathf.Min(back,eye.WorldToViewportPoint(player.root.position+Vector3.up).z);
                    if(i%120==63)yield return Shot((high?44+i/120:40+i/120)+"-转镜");
                }
                Note($"{(high?"山口":"下街")}连转两圈，单帧最大转角 {maxChange:F3} 度，视野变化 {maxFoV:F2} 度，最近焦深 {back:F2} 米。");
                Assert(back>1.9f&&maxChange<3.2f&&maxFoV<.1f,"转镜连续且无突变焦距");
            }
        }
        ReportCenter();
        Note(pass?"验收通过":"部分检查需复验");
        Application.Quit(pass?0:4);
    }
}
#endif
