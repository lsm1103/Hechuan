using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class FerryWalk
{
    bool castCloseup;
    // 仅命令行传入专用参数时才执行。走路、状态推进、举铃均调用正式游戏的函数。
    IEnumerator Check(string folder){
        Directory.CreateDirectory(folder);
        var lines=new List<string>();
        void Record(string label){
            string s=$"{label}　主角 {player.root.position}　船 {ferry.position}　状态 {(int)act}　时间 {elapsed:F2}";
            lines.Add(s);Debug.Log("[验收] "+s);
        }
        IEnumerator Shot(string name){
            Record(name);
            yield return null;yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));
            yield return new WaitForSecondsRealtime(.265f);
        }
        void Advance(float seconds,Vector2 v=default,bool boost=false){
            for(int i=0;i<Mathf.RoundToInt(seconds*48);i++)Tick(1f/48,v,boost);
        }
        bool inspectCast=Array.IndexOf(Environment.GetCommandLineArgs(),"-castViews")>=0;
        IEnumerator Detail(Traveller person,string filename,Vector3 focus,Vector3 view,float fov){
            var pos=eye.transform.position;var rot=eye.transform.rotation;
            float oldLens=eye.fieldOfView;bool ink=hideInk;
            castCloseup=true;hideInk=true;
            var at=person.root.TransformPoint(focus);
            var from=person.root.TransformVector(view);
            eye.transform.SetPositionAndRotation(at+from,Quaternion.LookRotation(-from));
            eye.fieldOfView=fov;Reflect();
            yield return Shot(filename);
            eye.transform.SetPositionAndRotation(pos,rot);eye.fieldOfView=oldLens;hideInk=ink;castCloseup=false;Reflect();
        }
        bool ok=true;
        void Assert(bool pass,string name){
            lines.Add(name+(pass?"　通过":"　未通过"));ok&=pass;
        }
        yield return new WaitForSecondsRealtime(.79f);
        yield return Shot("01-街口");
        hideInk=true;yield return Shot("23-山城清景");
        float heroH=eye.WorldToViewportPoint(player.bone[5].position+Vector3.up*.396f).y-eye.WorldToViewportPoint(player.root.position).y;
        lines.Add($"街口，含耳尖的角色约占画面高度 {heroH*100:F1}%。");
        // 检查岸边俯视、桥洞逆光和近距离的水面。都沿用玩家可以拖到的视角。
        void RiverLook(float z,float yaw0,float tilt,float near){
            Restart();hideInk=true;
            player.root.SetPositionAndRotation(new Vector3(Bank(z)-.664f,Footing(z),z),Quaternion.Euler(0,11,0));
            yaw=yaw0;pitch=tilt;desiredRange=near;manualLook=12;
            AnimateWorld(0);Follow(0,true);Lighting(0);
        }
        RiverLook(1.04f,21.31f,17.82f,7.66f);
        yield return Shot("26-扶栏看水");
        RiverLook(12.261f,49.1f,26.6f,7.11f);
        yield return Shot("27-近岸俯看");
        RiverLook(5.503f,21.3f,9.346f,5.491f);
        yield return Shot("28-桥下水色");
        Restart();hideInk=true;
        yaw=31;manualLook=4;pitch=-4.2f;Advance(.8f);yield return Shot("17-望塔");
        yaw=63;pitch=-7;Advance(.8f);yield return Shot("18-对岸");
        hideInk=false;Restart();
        Zoom(4);Advance(.88f);
        float far=Vector3.Distance(eye.transform.position,player.root.position);
        yield return Shot("24-远景");
        Assert(far>8.3f,"拉远并留出视野");
        Zoom(-8);Advance(.88f);
        float nearView=Vector3.Distance(eye.transform.position,player.root.position);
        lines.Add($"同一街口，拉远后镜头距落脚点 {far:F2} 米，拉近后 {nearView:F2} 米。");
        yield return Shot("25-近景");
        Assert(nearView<far-2.1f,"近距查看");
        Restart();yaw=0;Advance(.51f,Vector2.up);
        Jump();Advance(.391f,Vector2.up,true);
        Assert(flying&&airHeight>.59f&&act==Act.Street&&!autoWalk,"带方向起跳，不误触随行");
        yield return Shot("19-跃过青石");
        Advance(.718f,Vector2.up,true);
        Assert(!flying&&airHeight<.01f&&Mathf.Abs(player.root.position.y-Footing(player.root.position.z))<.105f&&speed>3.24f,"河街落地与跑动");
        yield return Shot("20-疾跑");
        Advance(.538f);
        Jump();Advance(.411f);Assert(flying,"原地起跳");
        Advance(.62f);
        Assert(!flying&&speed<.04f,"停下时落稳");
        Restart();
        Advance(4.26f,Vector2.up);
        Assert(player.root.position.z>4.99f&&player.root.position.y<.95f,"沿河街步行");
        yield return Shot("02-盐行");
        yaw=171;manualLook=1;Advance(.831f);
        yield return Shot("03-回望");
        // 真实按键方向从开场拐入盐行，再从上堂按循路键回到客船。全程经过同一套碰撞和落脚。
        Restart();hideInk=true;
        Advance(2.26f,Vector2.left);Advance(.25f);
        Record("街口左转");
        Assert(player.root.position.x< -3.44f,"左转能进入盐行岔路");
        Advance(3.36f,Vector2.up);yield return Shot("30-挑担石阶");
        float stairMid=player.root.position.y;
        Assert(stairMid>1.69f&&stairMid<3.38f,"石阶中段有实际高差");
        Advance(4.57f,Vector2.up);Advance(.28f);yield return Shot("31-盐行上堂");
        Assert(Mathf.Abs(player.root.position.y-3.892f)<.039f,"连续走上十九级石阶");
        ActionKey();Advance(3.55f);yield return Shot("32-回到河街");
        int back=0;
        while(act==Act.Street&&back++<221)Advance(.14f);
        Assert(act==Act.Turn,"上堂循路下楼，转进河街后到达九号船");
        hideInk=false;Restart();ActionKey();
        Advance(9.17f);yield return Shot("04-近渡");
        Advance(6.18f);yield return Shot("05-码头");
        int safe=0;
        while(act==Act.Street&&safe++<160)Advance(.139f);
        Assert(act==Act.Turn,"随行到达船边");
        if(act!=Act.Turn){player.root.position=Meeting;Enter(Act.Turn);}
        Advance(1.722f);yield return Shot("06-回头");
        Advance(1.819f);yield return Shot("07-蓝补丁");
        {
            var old=eye.transform.position;float lens=eye.fieldOfView;var rot=eye.transform.rotation;
            hideInk=true;
            Vector3 at=heng.bone[5].position+Vector3.up*.029f;
            eye.transform.position=at+heng.bone[5].TransformDirection(new Vector3(.22f,.011f,.697f));
            eye.transform.rotation=Quaternion.LookRotation(at-eye.transform.position);
            eye.fieldOfView=34.5f;Reflect();
            yield return Shot("21-眉眼");
            at=player.bone[5].position;
            eye.transform.position=at+player.root.TransformDirection(new Vector3(.53f,.024f,.853f));
            eye.transform.rotation=Quaternion.LookRotation(at-eye.transform.position);
            eye.fieldOfView=46.3f;Reflect();
            yield return Shot("22-缺耳");
            eye.transform.SetPositionAndRotation(old,rot);eye.fieldOfView=lens;hideInk=false;Reflect();
        }
        if(inspectCast){
            yield return Detail(heng,"33-指尖与补丁",new Vector3(.055f,1.273f,.196f),new Vector3(.49f,.14f,.77f),34);
            yield return Detail(heng,"34-袖口转折",new Vector3(.045f,1.318f,.185f),new Vector3(-.524f,.178f,.72f),37);
            var worker=crowd.Find(t=>t.trade==Traveller.Trade.Carry&&t.role==7);
            yield return Detail(worker,"35-双手扶担",new Vector3(0,1.332f,.005f),new Vector3(.361f,.156f,1.17f),39);
            var guest=crowd.Find(t=>t.trade==Traveller.Trade.Umbrella&&t.role==6);
            yield return Detail(guest,"36-撑伞",new Vector3(-.129f,1.295f,.126f),new Vector3(-.724f,.205f,.851f),40);
            yield return Detail(onDeck[0],"37-船客坐姿",new Vector3(-.27f,1.026f,.063f),new Vector3(-.12f,.47f,-1.77f),48);
            yield return Detail(onDeck[3],"38-手与膝",new Vector3(0,1.04f,.331f),new Vector3(.191f,.593f,.429f),45);
            yield return Detail(onDeck[8],"39-手与篙",new Vector3(0,1.284f,.299f),new Vector3(.579f,.216f,.69f),43);
        }
        Advance(4.131f);yield return Shot("08-故人");
        Advance(3.477f);yield return Shot("09-等待");
        Assert(act==Act.Ready&&ferry.position.z<27,"待命时未自行离岸");
        Assert(score.volume<.0005f&&!melody.isPlaying&&bed.volume<.09f,"候铃时场内旋律停住，水声退远");
        ActionKey();Advance(.91f);yield return Shot("10-第九声");
        if(inspectCast){
            yield return Detail(player,"40-提铃",new Vector3(.046f,1.235f,.258f),new Vector3(.58f,.118f,.812f),41);
            yield return Detail(player,"41-虎口与提绳",new Vector3(.1f,1.262f,.357f),new Vector3(-.295f,.088f,.574f),37);
        }
        Assert(chimed&&act==Act.Ring&&music["Chime"].samples>1000,"铃声触发与音频载入");
        Assert(melody.clip==music["Return"]&&melody.clip.length>14f&&melody.volume<.21f,
            "离岸乐句齐备，音量低于旧版");
        Advance(3.893f);yield return Shot("11-离岸");
        Advance(3.565f);yield return Shot("12-呼喊");
        Advance(4.771f);yield return Shot("13-桥外");
        Advance(6);yield return Shot("14-余音");
        Assert(act==Act.End&&ferry.position.z>50,"渡船穿桥");
        ActionKey();Assert(act==Act.Street&&!asked&&!autoWalk&&Distance(start)<.01f,"重来");
        yaw=0;manualLook=15;Advance(10.68f,Vector2.up);
        Assert(AtDesk,"自由行走到盐号");
        if(AtDesk){
            ActionKey();Advance(1.247f);yield return Shot("15-账房");
            if(inspectCast)yield return Detail(clerk,"42-手与工钱册",new Vector3(.013f,1.206f,.246f),new Vector3(.466f,.364f,.705f),37);
            Advance(14.28f);Assert(asked&&act==Act.Street,"可选工钱线");
            ActionKey();
            Assert(!AtDesk&&Distance(DeskPos)<2.182f&&act==Act.Street&&autoWalk,"工钱问过，原地再按交互可继续前往渡船");
            Advance(23.6f);
            Assert(act==Act.Ready&&asked,"从账房返回，留住问工钱的记录");
            if(act==Act.Ready){
                ActionKey();Advance(4.496f);
                Assert(asked&&act==Act.River&&elapsed>1.18f&&elapsed<3.87f,"阿衡嘱托");
                yield return Shot("16-嘱托");
            }
        }
        int escaped=0,redirected=0,tried=0;
        foreach(int rate in new[]{24,48,60,120}){
            foreach(var spot in new[]{new Vector2(-2.92f,18),new Vector2(-2.86f,18.07f),new Vector2(-2.95f,18.12f)}){
                Restart();tried++;
                player.root.SetPositionAndRotation(World(spot)+Vector3.up*.89f,Quaternion.identity);
                ActionKey();
                for(int i=0;i<rate*25&&autoWalk;i++)Tick(1f/rate,Vector2.zero,false);
                if(act==Act.Turn)escaped++;
                if(detours>0)redirected++;
                lines.Add($"贴墙起步 {spot}，每秒 {rate} 帧，绕行 {detours} 次，停在 {player.root.position}，阶段 {(int)act}。");
            }
        }
        Assert(escaped==tried,$"从河街贴墙处起步到船边 {escaped}/{tried}，其中 {redirected} 次触发绕行");
        // 按运行中的蒙皮网格采样最低圈的鞋底，检查支撑阶段随角色根节点一起移动的误差。
        void StrideSample(){
            Restart();yaw=0;manualLook=9;
            player.root.SetPositionAndRotation(new Vector3(-.846f,.89f,11.6f),Quaternion.identity);
            var source=player.body.sharedMesh.vertices;
            var sole=new List<int>[] {new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            for(int n=0;n<source.Length;n++){
                Vector3 p=source[n];if(p.y>.003f||Mathf.Abs(p.x)<.113f)continue;
                int j=p.x<0?0:2;
                if(p.z<-.02f)sole[j].Add(n);else if(p.z>.144f)sole[j+1].Add(n);
            }
            var skin=new Mesh();var data=new List<Vector3>();
            Vector3 sample(List<int> indices){
                Vector3 center=Vector3.zero;
                foreach(int n in indices)center+=data[n];
                return player.root.TransformPoint(center/indices.Count);
            }
            float slip=0,height=0,angle=0,span=0;int samples=0,steps=0;
            int last=-1;Vector3 anchor=Vector3.zero;
            Advance(.673f,Vector2.up);
            float first=player.stepTime;
            for(int j=0;j<108;j++){
                Advance(1f/48,Vector2.up);
                for(int k=0;k<2;k++){
                    float stride=player.stepTime+.5f*k;
                    float phase=Mathf.Repeat(stride,1);
                    if(phase<.151f||phase>.361f)continue;
                    player.body.BakeMesh(skin,false);data.Clear();skin.GetVertices(data);
                    var heel=sample(sole[2*k]);var fore=sample(sole[2*k+1]);
                    var center=(heel+fore)*.5f;
                    if(last!=k){last=k;anchor=center;steps++;}
                    else slip=Mathf.Max(slip,Vector2.Distance(Flat(center),Flat(anchor)));
                    height=Mathf.Max(height,Mathf.Max(Mathf.Abs(heel.y-.89f),Mathf.Abs(fore.y-.89f)));
                    angle+=Mathf.Abs(Mathf.Atan2(fore.x-heel.x,fore.z-heel.z)*Mathf.Rad2Deg);
                    span+=Mathf.Abs(center.x-player.root.position.x)*2;samples++;
                }
            }
            Destroy(skin);
            float pace=120*(player.stepTime-first)*48/108;
            lines.Add($"平地直行，实际鞋底采样 {samples} 帧，跨 {steps} 个支撑段。步频 {pace:F1} 步每分钟，双脚落点间距约 {span*100/samples:F2} 厘米，脚尖偏角绝对值均值 {angle/samples:F2} 度。");
            lines.Add($"支撑期内最大水平移动 {slip*100:F2} 厘米，离地高度最大误差 {height*100:F2} 厘米。以左、右鞋前掌和后跟均值为准，取步态周期 15% 到 36%。");
            Assert(samples>30&&steps>=4&&slip<.019f&&height<.021f&&angle/samples<6.1f,"双脚贴地与支撑");
            Restart();
        }
        StrideSample();
        {
            // 栈桥上同一条直线先走、再跑跳。沿用玩家的限位和起跳，不临时撤掉障碍。
            void CableStart(){
                Restart();yaw=90;manualLook=5;
                player.root.SetPositionAndRotation(new Vector3(1.793f,.89f,22.004f),Quaternion.Euler(0,90,0));
                Follow(0,true);Lighting(0);
            }
            CableStart();Advance(.831f,Vector2.up,true);
            Assert(player.root.position.x<2.69f,"未起跳时绳盘会挡脚");
            CableStart();Advance(.317f,Vector2.up,true);
            Jump();Advance(.343f,Vector2.up,true);
            ActionKey();
            Assert(flying&&act==Act.Street&&!autoWalk&&player.root.position.x>2.94f,"起跳越过绳盘，空中互动不会推进");
            yield return Shot("29-越过绳盘");
            Advance(.437f,Vector2.up,true);
            Assert(!flying&&player.root.position.x>3.737f&&act==Act.Street,"落脚在栈桥内");
            Restart();
        }
        {
            int good=0,total=0;float near=999;
            for(int j=0;j<4;j++){
                Vector2 xy=new Vector2(j==1?-.5f:j==3?3.61f:-2.48f,new[]{1.18f,8.546f,15.062f,25.366f}[j]);
                player.root.position=new Vector3(xy.x,Footing(xy.y),xy.y);
                for(int k=0;k<24;k++){
                    yaw=15*k;manualLook=8;Follow(.06f,true);
                    var aim=eye.WorldToViewportPoint(player.root.position+Vector3.up);
                    if(aim.z>.79f&&aim.x>.048f&&aim.x<.952f&&aim.y>.09f&&aim.y<.933f)good++;
                    near=Mathf.Min(aim.z,near);total++;
                }
            }
            lines.Add($"四处环视，{good}/{total} 处腰部投影在画面内，最小镜头深度 {near:F2} 米。");
            Assert(total==good,"转身时跟随机位不越过角色");
            Restart();
        }
        Assert(ledger&&pole&&art.paints.Count>30&&art.lettering.Count>40&&art.lamps.Length>=60&&art.triangles>500000,"资源完整");
        lines.Add($"总体验证{(ok?"通过":"失败")}。{SystemInfo.graphicsDeviceType}，{Screen.width}×{Screen.height}。");
        File.WriteAllLines(Path.Combine(folder,"运行检查.txt"),lines);
        yield return new WaitForSecondsRealtime(.46f);
        Application.Quit(ok?0:2);
    }
}
