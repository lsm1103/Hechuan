#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using UnityEngine;
using System.Collections;
using System.IO;
using System.Text;

public sealed partial class FerryWalk {
    // 从出生点到送船，只向正式控制器发送动作。换景走正式淡出、装配及淡入过程。
    // 不设坐标，不写进度，不把剧情角色或船传送到检查点。
    IEnumerator CheckPassage(string folder){
        Directory.CreateDirectory(folder);
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-saveFrames")>=0){
            yield return CapturePassage(folder);
            yield break;
        }
        yield return null;
        const float dt=1f/60f;
        var notes=new StringBuilder("山钟到渡船 · 连续操作复验\n");
        string path=Path.Combine(folder,"过岭实测.txt");
        bool passed=true;
        void Check(bool valid,string claim){
            var s=(valid?"通过　":"未通过　")+claim;
            notes.AppendLine(s);Debug.Log("[过岭] "+s);
            File.WriteAllText(path,notes.ToString());passed&=valid;
        }
        void Advance(int n,bool run=false){
            for(int i=0;i<n;i++)Tick(dt,Vector2.zero,run);
        }
        IEnumerator Shot(string tag){
            yield return new WaitForEndOfFrame();
            var photo=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder,tag+".png"),photo.EncodeToPNG());
            Destroy(photo);
        }
        IEnumerator Fade(){
            var timer=Time.realtimeSinceStartup;
            while(crossing&&Time.realtimeSinceStartup-timer<38)yield return null;
            Check(!crossing&&curtain<=.001f,"幕布完全揭开，恢复输入");
        }
        Check(hills&&act==Act.Street&&!echoed&&lit==0,"山口起步，八盏引灯未亮");
        yield return Shot("01-初见");
        ActionKey();
        int steps=0,last=0;
        bool order=true;
        while(autoWalk&&steps++<4200){
            Tick(dt,Vector2.zero,true);
            if(lit!=last){
                order&=lit==last+1&&wick[last].gameObject.activeInHierarchy;
                last=lit;
            }
            if(steps==854)yield return Shot("02-山路");
            if(steps==1730)yield return Shot("03-过门");
            if(steps==2208)yield return Shot("04-行灯");
        }
        Check(order&&last==Lanterns&&lit==8&&ByBell&&!autoWalk&&!echoed,
            $"沿主路实走 {travelled:F2} 米，耗时 {steps*dt:F2} 秒，逐盏亮起，钟前停步");
        Advance(32);yield return Shot("05-候钟");
        Vector3 here=player.root.position;var before=eye.transform.position;
        EnterTour();
        Check(visiting&&lit==8&&!echoed&&WalkerVisible(false),"进入游山，人物、手铃和铃绳一同隐藏，保留未叩钟状态");
        tripHold=true;NextVista(7);
        float t=visitTime;var pose=eye.transform.position;
        var orig=eye.transform.rotation;var fov=eye.fieldOfView;
        tripLook=new Vector2(-19,4.2f);tripZoom=1.3f;ShowFrame(visitTime);
        Check(currentVista==7&&t==visitTime&&Vector3.Distance(eye.transform.position,pose)<.00001f&&
            Quaternion.Angle(orig,eye.transform.rotation)>12&&eye.fieldOfView<fov,"停在洞中，原地转头和光学变焦");
        MoveView(new Vector3(-.72f,.35f,1),.7f);ShowFrame(visitTime);
        Check(Vector3.Distance(eye.transform.position,pose)>.5f&&shift.magnitude<=floorRadius+.0001f&&visitTime==t,
            $"驻足移机 {shift.magnitude:F3} 米，实际位置已变，画面时间保持不动");
        previewDolly=true;
        yield return Shot("06-驻足");
        previewDolly=false;
        ToggleStill();
        int returning=0;
        float peakTurn=0;
        while(returnTime>0&&returning++<90){
            var lastAngle=eye.transform.rotation;
            SettleView(dt);
            peakTurn=Mathf.Max(peakTurn,Quaternion.Angle(lastAngle,eye.transform.rotation));
        }
        Check(returning>5&&returning<90&&peakTurn<2.5f&&Quaternion.Angle(orig,eye.transform.rotation)<.1f&&
            Mathf.Abs(eye.fieldOfView-fov)<.001f&&visitTime==t&&Vector3.Distance(eye.transform.position,pose)<.0001f,
            "驻足后平滑回正，位置、时间和焦距复原");
        ToggleStill();
        bool bounded=viewRoom?.shots!=null;
        float nearest=float.MaxValue,maximum=0;
        int tests=0,frame=0;
        for(int k=0;k<map.shots.Length;k++){
            var part=map.shots[k];
            int length=map.Length(part);
            for(int local=0;local<length;local++,frame++){
                var timeAt=frame/(float)map.rate;
                ShowFrame(timeAt,frame);
                float r=floorRadius;
                nearest=Mathf.Min(nearest,r);maximum=Mathf.Max(maximum,r);
                bounded&=currentVista==k&&r>=.015f&&r<=3.801f;
                var center=eye.transform.position-shift;
                foreach(var dir in ViewTestAxes){
                    shift=dir*12;
                    var p=ConstrainEye(part,center,local,length);
                    bounded&=Mathf.Abs(Vector3.Distance(p,center)-r)<.0001f;
                    tests++;
                }
                shift=Vector3.zero;
            }
        }
        Check(bounded&&frame==1440,$"十四镜在 {frame} 个时刻共测试 {tests} 次移机限位，实测半径 {nearest:F3} 到 {maximum:F3} 米");
        NextVista(8-currentVista);
        var rail=ViewTrack();
        SeekOnTrack(rail.xMin);ShowFrame(visitTime);
        float firstAt=visitTime;var left=eye.transform.position;
        SeekOnTrack(rail.xMax);ShowFrame(visitTime);
        Check(currentVista==8&&Mathf.Abs(visitTime-firstAt-SpanSeconds)<.0001f&&
            Vector3.Distance(eye.transform.position,left)>4,"第九镜从轨迹起点拉到末帧，未跳到下一镜");
        Scrub(.32f);tripLook=new Vector2(-22,33);tripZoom=.84f;
        ShowFrame(visitTime);
        Vector2 held=new Vector2(W*.21f,H*.47f);
        DollyTouch(held,true,dt);
        for(int i=0;i<24;i++)DollyTouch(held+new Vector2(-32,-41),false,dt);
        DollyTouch(LiftButton(1).center,true,.23f);ShowFrame(visitTime);
        Check(shift.sqrMagnitude>.1f&&shift.y<0,"触屏左侧移机和降下视点");
        yield return Shot("俯看钟台");
        bool oldTouch=touch;touch=previewDolly=true;
        yield return Shot("触屏移机");
        touch=oldTouch;previewDolly=false;
        DollyTouch(LiftButton(2).center,true,dt);ShowFrame(visitTime);
        Check(tripHold&&tripZoom==1&&tripLook==Vector2.zero&&shift==Vector3.zero,"触控回正后仍能驻足");
        VistaTap(AngleRect().center);
        var alternate=eye.transform.position;
        Check(otherAngle&&tripHold&&currentVista==8&&Mathf.Abs(visitTime-37)<.0001f&&eye.transform.forward.y<-.5f,
            "换角度到第 889 帧，从钟台上方俯看潭水");
        yield return Shot("钟声入水");
        float at=visitTime;
        Scrub(.71f);ShowFrame(visitTime);
        Check(visitTime>at&&Vector3.Distance(eye.transform.position,alternate)<.0001f,
            "别景下调整时间，机位保持在潭面上方");
        VistaTap(AngleRect().center);
        Check(!otherAngle&&tripHold&&Vector3.Distance(eye.transform.position,alternate)>.3f,
            "回原镜，保留调整后的钟摆时刻");
        NextVista(-1);
        NextVista(5);
        Check(!hills&&currentVista==12&&tripZoom==1&&tripLook==Vector2.zero&&WalkerVisible(false),"跨到船头，手铃没有悬空，解除上个镜位的偏转");
        yield return Shot("07-船头");
        NextVista(1);NextVista(1);
        Check(hills&&currentVista==0,"从末镜循环到山口");
        NextVista(-1);
        Check(!hills&&currentVista==13,"从山口回看末镜");
        VistaTap(VistaKey(0).center);
        Check(currentVista==12&&tripHold,"触控上一景停在船边");
        VistaTap(VistaKey(2).center);
        VistaTap(VistaKey(1).center);
        Check(currentVista==13&&!tripHold,"触控下一景和继续");
        VistaTap(new Vector2(W*.5f,H*.39f));
        Check(tripHold,"触摸取景区重新停驻");
        VistaTap(VistaKey(3).center);
        Advance(8);
        Check(WalkerVisible(true)&&hills&&!visiting&&!tripHold&&lit==8&&!echoed&&
            Vector3.Distance(here,player.root.position)<.03f&&Vector3.Distance(before,eye.transform.position)<.55f,
            $"退出游山后仍在钟前，人物偏差 {Vector3.Distance(here,player.root.position):F4} 米");
        ActionKey();Advance(39);
        Check(echoed&&echoTime>.5f&&echoTime<1.15f&&Quaternion.Angle(chimeBody.rotation,Quaternion.identity)>3.21f&&
            music["Echo"].length>8,"玩家发出叩钟动作，铜钟摆动，回音已载入");
        ActionKey();
        Check(!crossing&&hills,"余音尚未响起前的重复按键不会跳过剧情");
        Advance(62);yield return Shot("08-钟声入江");
        ActionKey();Check(crossing,"叩钟后从场内动作启程");yield return Fade();
        Check(!hills&&!springActive&&!poolEye.enabled&&act==Act.Street&&Distance(start)<.13f&&lit==8&&echoed,"渡口落脚，关闭洞内水镜，引灯与钟声保留");
        Advance(45);yield return Shot("09-入埠");
        ActionKey();
        int f=0;
        while(act==Act.Street&&f++<2240){
            Tick(dt,Vector2.zero,false);
            if(f==474)yield return Shot("10-下街");
        }
        Check(act==Act.Turn,$"沿河街实走 {travelled:F2} 米，遇见阿衡");
        Advance(153);yield return Shot("11-回首");
        Advance(487);Check(act==Act.Ready&&ferry.position.z<27,"听完对话，船在岸边等铃");
        yield return Shot("12-等铃");
        ActionKey();Advance(56);
        Check(act==Act.Ring&&chimed,"手铃只在人物提起后响起");
        yield return Shot("13-第九声");
        Advance(357);yield return Shot("14-开船");
        Advance(651);
        Check(act==Act.End&&ferry.position.z>50,"渡船穿过回首桥，出现结局");
        yield return Shot("15-余音");
        Cross();yield return Fade();
        Check(hills&&ByBell&&echoed&&lit==8&&Vector3.Distance(here,player.root.position)<.05f&&springActive,"从结局重返原先的钟台，水镜恢复，八灯仍亮");
        ResetEcho();Restart();
        Check(hills&&!ByBell&&!echoed&&lit==0&&Vector2.Distance(RidgeStart,Flat(player.root.position))<.018f,"重来回到山门，钟与灯复位");
        Check(passed,"全程无跳步");
        Application.Quit(passed?0:5);
    }
    // 只对带 -terrain -passage -saveFrames 的本机验收生效。全程沿正式控制器走，
    // 从山口到片尾只发出五次交互键和上山时的快走，不改位置、任务状态或摄影机。
    IEnumerator CapturePassage(string folder){
        const int rate=30;
        const float dt=1f/(rate*2);
        if(Directory.GetFiles(folder,"????.jpg").Length>0){
            Debug.LogError("录制目录已有画面，请换一个空目录。");
            Application.Quit(5);yield break;
        }
        yield return null;
        Time.captureFramerate=rate;
        var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        var end=new WaitForEndOfFrame();
        var numbers=System.Globalization.CultureInfo.InvariantCulture;
        var events=new StringBuilder();
        var track=new StringBuilder("帧,秒,地点,动作,交互键,快走,已亮灯,叩钟,转场,幕布,人物横向,人物高度,人物纵深,视点横向,视点高度,视点纵深,船纵深\n");
        var names=new[]{"沿街","问工钱","交谈","等铃","提铃","开船","余音"};
        // 过门切换地图时，游戏内部秒数会重新起算。声音与读屏都用同一条连续时间线。
        void EventsAt(int tick,bool loops){
            var at=(tick*dt).ToString("F6",numbers);
            foreach(var cue in cues){
                int tab=cue.IndexOf('\t');
                if(tab<0||!loops&&cue.Split('\t').Length!=3)continue;
                events.Append(at).AppendLine(cue.Substring(tab));
            }
            cues.Clear();
        }
        bool left=false,down=false,bell=false,passed=true;
        int wait=0,hold=0,last=0,count=0,keys=0;
        cues.Clear();recording=true;
        for(int i=0;i<rate*142;i++){
            bool press=false;
            if(!crossing){
                if(hills){
                    if(i==45){press=true;left=true;}
                    else if(left&&!autoWalk&&ByBell&&lit==Lanterns&&!echoed)press=++wait==44;
                    else if(echoed&&echoTime>=3.85f)press=true;
                }else if(!down&&act==Act.Street){
                    if(++hold==47){press=true;down=true;hold=0;}
                }else if(act==Act.Ready)press=++hold==54;
            }
            if(press){ActionKey();keys++;}
            bool run=hills&&autoWalk;
            for(int sub=0;sub<2;sub++){
                if(!crossing)Tick(dt,Vector2.zero,run);
                EventsAt(2*i+sub,false);
                if(lit!=last){
                    passed&=hills&&lit==last+1&&lit<=Lanterns&&wick[last].gameObject.activeInHierarchy;
                    last=lit;
                }
            }
            yield return end;
            EventsAt(2*i,false);
            SaveAir(bed);SaveAir(forest);SaveAir(cascade);SaveAir(mill);SaveAir(score);
            EventsAt(2*i,true);
            image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            File.WriteAllBytes(Path.Combine(folder,i.ToString("D4")+".jpg"),image.EncodeToJPG(96));
            count++;
            var p=player.root.position;
            var e=eye.transform.position;
            var label=crossing?"转场":hills?(echoed?"余响":ByBell?"候钟":autoWalk?"上山":"山口"):names[(int)act];
            track.AppendFormat(numbers,"{0},{1:F6},{2},{3},{4},{5},{6},{7},{8},{9:F4},{10:F4},{11:F4},{12:F4},{13:F4},{14:F4},{15:F4},{16:F4}\n",
                count,i/(double)rate,hills?"山岭":"渡口",label,press?1:0,run?1:0,lit,echoed?1:0,crossing?1:0,curtain,
                p.x,p.y,p.z,e.x,e.y,e.z,hills?0:ferry.position.z);
            if(chimed&&act==Act.Ring)bell=true;
            if(press||count%300==0)Debug.Log($"[过岭录制] 第 {count} 帧，{label}，亮灯 {lit}，交互键 {keys} 次。");
            if(act==Act.End&&elapsed>=2.55f)break;
        }
        recording=false;Time.captureFramerate=0;
        Destroy(image);
        passed&=keys==5&&last==8&&echoed&&bell&&down&&act==Act.End&&elapsed>=2.55f&&ferry.position.z>50;
        File.WriteAllText(Path.Combine(folder,"行路逐帧.csv"),track.ToString(),new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(folder,"声音时序.tsv"),events.ToString());
        var result=$"{(passed?"通过":"未通过")}　{Screen.width} × {Screen.height}，从山口到结局共 {count} 帧，每秒 {rate} 帧。交互 {keys} 次，亮灯 {last} 盏。";
        File.WriteAllText(Path.Combine(folder,"演练.txt"),result+"\n");
        Debug.Log("[过岭录制] "+result);
        Application.Quit(passed?0:5);
    }
    static readonly Vector3[] ViewTestAxes={Vector3.left,Vector3.right,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
}
#endif
