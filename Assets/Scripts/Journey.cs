using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FerryWalk
{
    // 离线镜头和实时实景共用米制曲线与 36 毫米画幅，按绝对时间采样，不累积每帧误差。
    [Serializable] sealed class Vista{
        public int place;
        public string name;
        public float seconds,lens;
        public float[] path,aim;
        public Vector3 Sample(float[] points,float u){
            var a=SpringSite.At(points,0);var b=SpringSite.At(points,1);var c=SpringSite.At(points,2);
            return (1-u)*(1-u)*a+2*u*(1-u)*b+u*u*c;
        }
    }
    [Serializable] sealed class Atlas{
        public int rate;
        public Vista[] shots;
        public int Length(Vista shot)=>Mathf.RoundToInt(shot.seconds*rate);
    }
    Atlas map;
    bool visiting,homeRidge,previousInk,tripSound,tripHold,tripClean;
    float visitTime,savedClock,tripZoom,returnTime,returnZoom,pinch;
    Vector2 tripLook,returnLook;
    int currentVista;
    const float BellTime=(855-1f)/24;
    Rect TourRect()=>new Rect(W-(Slim?302:390),22,Slim?68:92,48);
    // 铃和两股绳在世界空间单独模拟，游山时与缺耳一起收起。
    void ShowWalker(bool visible){
        player.root.gameObject.SetActive(visible);
        bell.gameObject.SetActive(visible);
        foreach(var strand in cords)strand.gameObject.SetActive(visible);
    }
    bool WalkerVisible(bool visible)=>player.root.gameObject.activeInHierarchy==visible&&
        bell.gameObject.activeInHierarchy==visible&&Array.TrueForAll(cords,s=>s.gameObject.activeInHierarchy==visible);
    void EnterTour(){
        if(visiting||crossing||BusyFeet||act!=Act.Street)return;
        if(map==null)map=JsonUtility.FromJson<Atlas>(Resources.Load<TextAsset>("Scape/Journey").text);
        LoadViewRoom();
        visiting=true;homeRidge=hills;previousInk=hideInk;savedClock=clockTime;
        visitTime=pinch=0;tripSound=tripClean=tripHold=false;autoWalk=false;hideInk=true;ResetPointer();
        pictureNotice=null;otherAngle=false;
        CenterView();
        ShowWalker(false);
        ShowFrame(0);
    }
    void TripStage(bool ridge){
        if(hills==ridge)return;
        (hills?mount:town).root.gameObject.SetActive(false);
        BuildStage(ridge);
        ResetSound();
    }
    bool ShowFrame(float time,int exactFrame=-1,float soundStep=0){
        visitTime=time;
        float cursor=exactFrame<0?time*map.rate:exactFrame;
        for(int index=0;index<map.shots.Length;index++){
            var view=map.shots[index];int length=map.Length(view);
            if(cursor>=length){cursor-=length;continue;}
            currentVista=index;
            TripStage(view.place==0);
            if(!tripSound&&time>=BellTime){tripSound=true;if(index==8&&!silentRun)Play("Echo");}
            float t=Mathf.Clamp01(cursor/(length-1));
            float u=.48f*t+.52f*t*t*(3-2*t);
            var position=view.Sample(view.path,u);
            var focusAt=view.Sample(view.aim,u);
            // 连续的两段轨迹之间还隔一个影片采样间隔。高帧率游览也要走过这段距离。
            if(cursor>length-1&&index+1<map.shots.Length){
                var next=map.shots[index+1];
                var p=next.Sample(next.path,0);
                if(next.place==view.place&&Mathf.Approximately(next.lens,view.lens)&&(p-position).sqrMagnitude<.0225f){
                    float phase=cursor-length+1;
                    position=Vector3.Lerp(position,p,phase);
                    focusAt=Vector3.Lerp(focusAt,next.Sample(next.aim,0),phase);
                }
            }
            // 别景与原镜共享时钟，独立使用实际测量过净空的机位。两处之间为剪切，不穿墙飞过去。
            float lens=view.lens;
            if(otherAngle){
                var fresh=Alternative;
                position=SpringSite.At(fresh.eye);focusAt=SpringSite.At(fresh.aim);lens=fresh.lens;
            }
            clockTime=time;
            var sight=Quaternion.LookRotation(focusAt-position,Vector3.up);
            if(tripHold||returnTime>0){
                position=ConstrainEye(view,position,cursor,length);
                float tilt=Mathf.DeltaAngle(0,sight.eulerAngles.x);
                float dy=Mathf.Clamp(tilt+tripLook.y,-84,84)-tilt;
                sight=Quaternion.AngleAxis(tripLook.x,Vector3.up)*sight*Quaternion.AngleAxis(dy,Vector3.right);
            }
            eye.transform.SetPositionAndRotation(position,sight);
            // 竖屏限制广角变形。16:9 与 Blender 透视矩阵的水平取景范围一致。
            eye.fieldOfView=2*Mathf.Atan(18/(Mathf.Max(1.223f,eye.aspect)*lens*tripZoom))*Mathf.Rad2Deg;
            if(!hills)AnimateWorld(0);
            Lighting(0);SoundField(soundStep);
            return true;
        }
        return false;
    }
    void LeaveTour(){
        TripStage(homeRidge);
        CenterView();
        visiting=tripHold=tripClean=otherAngle=false;clockTime=savedClock;hideInk=previousInk;
        ShowWalker(true);
        ResetPointer();ResetSound();AnimateWorld(0);Follow(0,true);Lighting(0);SoundField(0);
    }
    void NextVista(int offset){
        var index=(currentVista+offset+map.shots.Length)%map.shots.Length;
        int frame=tripHold?map.Length(map.shots[index])/2:0;
        for(int i=0;i<index;i++)frame+=map.Length(map.shots[i]);
        CenterView();
        tripSound=frame>BellTime*map.rate;
        ShowFrame(frame/(float)map.rate,frame);
    }
    // 原地收回驻足时的转向和变焦，然后继续前进。用户中途再按空格可随时接住当前方向。
    void ToggleStill(){
        tripHold=!tripHold;
        vistaFinger=0;trackDragging=false;
        returnTime=0;
        if(tripHold)return;
        if(otherAngle){
            otherAngle=false;CenterView();ShowFrame(visitTime);return;
        }
        if(tripLook.sqrMagnitude<.01f&&Mathf.Abs(tripZoom-1)<.001f&&shift.sqrMagnitude<.00001f){
            CenterView();return;
        }
        returnLook=tripLook;returnZoom=tripZoom;returnShift=shift;
        returnTime=1;
    }
    void SettleView(float dt){
        float duration=.31f+.43f*Mathf.Clamp01(returnLook.magnitude/145)+.17f*returnShift.magnitude;
        returnTime=Mathf.MoveTowards(returnTime,0,dt/duration);
        float blend=Mathf.SmoothStep(0,1,returnTime);
        tripLook=returnLook*blend;
        tripZoom=Mathf.Pow(returnZoom,blend);
        shift=returnShift*blend;
        ShowFrame(visitTime,-1,dt);
    }
    Rect VistaKey(int i){
        float stride=Mathf.Min(121,(W-30)*.25f);
        return new Rect(W*.5f+(i-2)*stride+4,H-94,stride-8,65);
    }
    void DrawVistaKeys(){
        for(int i=0;i<4;i++){
            var r=VistaKey(i);
            RectInk(r,Alpha(Night,.75f));
            string ink=i==0?"EchoPrev":i==1?(tripHold?"EchoGo":"EchoStay"):i==2?"EchoNext":"EchoBack";
            Word(ink,r.center.x,r.center.y,i==0||i==2?67:49,i==1?Coin:Paper);
        }
        RectInk(new Rect(W*.5f-191,H-178,382,89),Alpha(Night,.68f),shadowInk);
        Word(tripHold?"VistaTouch":"EchoQuit",W*.5f,H-130,tripHold?296:231,Paper);
    }
    void PanVista(Vector2 delta){
        tripLook.x=Mathf.Clamp(tripLook.x+delta.x,-165,165);
        tripLook.y=Mathf.Clamp(tripLook.y-delta.y,-52,52);
    }
    bool VistaTap(Vector2 p){
        if(!tripClean&&tripHold&&PhotoRect().Contains(p)){Photograph();return true;}
        if(!tripClean&&tripHold&&AngleRect().Contains(p)){SwitchAngle();return true;}
        if(!tripClean&&(tripHold||visitTime<4.15f)){
            for(int i=0;i<4;i++)if(VistaKey(i).Contains(p)){
                if(i==3)LeaveTour();
                else if(i==1)ToggleStill();
                else NextVista(i-1);
                return true;
            }
        }
        tripClean=false;
        if(!tripHold)ToggleStill();
        return false;
    }
    bool TouchVista(float dt){
        var screen=Touchscreen.current;
        if(screen==null)return false;
        Vector2 first=default,second=default,delta=default;
        bool pressed=false;
        int count=0;
        foreach(var finger in screen.touches){
            if(!finger.press.isPressed)continue;
            if(++count==1){
                first=finger.position.ReadValue();
                pressed=finger.press.wasPressedThisFrame;
                delta=finger.delta.ReadValue();
            }else{second=finger.position.ReadValue();break;}
        }
        if(count>0){touch=true;lastFinger=Time.unscaledTime;}
        if(count==2){
            vistaFinger=0;
            if(!tripHold)ToggleStill();
            float span=Vector2.Distance(first,second);
            if(span>10&&pinch>10)tripZoom=Mathf.Clamp(tripZoom*span/pinch,.73f,3.5f);
            pinch=span;
        }else{
            bool wasZoom=pinch>0;pinch=0;
            if(count==0)vistaFinger=0;
            if(count!=0&&!wasZoom){
                if(pressed&&VistaTap(Logical(first)))return true;
                if(tripHold&&!DollyTouch(Logical(first),pressed,dt)&&!pressed)
                    PanVista(delta*(.157f/Unit/tripZoom));
            }
        }
        return false;
    }
    void TourInput(float dt){
        if(PhotoBusy())return;
        var kb=Keyboard.current;var mouse=Mouse.current;
        if(kb!=null&&kb.gKey.wasPressedThisFrame)ChangeQuality();
        if(kb!=null&&kb.mKey.wasPressedThisFrame)ToggleScore();
        if(kb!=null&&(kb.vKey.wasPressedThisFrame||kb.escapeKey.wasPressedThisFrame||
            (!tripHold&&(kb.wKey.wasPressedThisFrame||kb.eKey.wasPressedThisFrame)))){
            LeaveTour();return;
        }
        if(kb!=null&&kb.hKey.wasPressedThisFrame)tripClean=!tripClean;
        if(kb!=null&&kb.pKey.wasPressedThisFrame){Photograph();return;}
        if(kb!=null&&kb.fKey.wasPressedThisFrame){SwitchAngle();return;}
        if(kb!=null&&kb.spaceKey.wasPressedThisFrame)ToggleStill();
        if(kb!=null&&(kb.leftArrowKey.wasPressedThisFrame||kb.rightArrowKey.wasPressedThisFrame)){
            NextVista(kb.leftArrowKey.wasPressedThisFrame?-1:1);return;
        }
        if(TouchVista(dt))return;
        if(touch&&mouse!=null&&Time.unscaledTime-lastFinger>.37f&&
           (mouse.leftButton.wasPressedThisFrame||Mathf.Abs(mouse.scroll.ReadValue().y)>.001f))touch=false;
        if(tripHold){
            if(!tripClean&&!touch&&mouse!=null&&mouse.leftButton.wasPressedThisFrame){
                var p=Logical(mouse.position.ReadValue());
                if(PhotoRect().Contains(p)){Photograph();return;}
                if(AngleRect().Contains(p)){SwitchAngle();return;}
            }
            DollyKeys(kb,mouse,dt);
            ShowFrame(visitTime,-1,dt);return;
        }
        if(!touch&&mouse!=null&&mouse.leftButton.wasPressedThisFrame){LeaveTour();return;}
        if(returnTime>0){SettleView(dt);return;}
        if(!ShowFrame(visitTime+dt,-1,dt))LeaveTour();
    }
#if UNITY_STANDALONE_OSX || UNITY_EDITOR
    IEnumerator CheckJourney(string folder,string[] args){
        Directory.CreateDirectory(folder);
        bool movie=Array.IndexOf(args,"-movie")>=0;
        bool sideFilm=Array.IndexOf(args,"-sideFilm")>=0;
        bool stillPool=Array.IndexOf(args,"-silentPool")>=0;
        bool edges=Array.IndexOf(args,"-ends")>=0;
        int at=Array.IndexOf(args,"-sceneNo");
        int selected=at<0?0:int.Parse(args[at+1]);
        var last=new WaitForEndOfFrame();
        Application.targetFrameRate=-1;
        yield return null;
        var origin=player.root.position;
        var cam=eye.transform.position;
        bool originalStage=hills;
        int count=lit;
        EnterTour();int frame=0,index=0,total=0;
        if(sideFilm){
            if(viewRoom?.shots==null||viewRoom.shots.Length!=map.shots.Length)
                throw new InvalidDataException("缺少游山别景机位。");
            otherAngle=true;
        }
        var trail=new System.Text.StringBuilder("帧,场名,时间秒,横向,高度,纵深,朝右,朝上,朝前,焦距毫米,水平视角,垂直视角\n");
        var rgb=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        foreach(var shot in map.shots){
            index++;int span=map.Length(shot);
            if(selected!=0&&selected!=index){frame+=span;continue;}
            for(int i=0;i<span;i++,frame++){
                if(!movie&&i!=span/2&&!(edges&&(i==0||i==span-1)))continue;
                if(!ShowFrame(frame/(float)map.rate,frame)||currentVista!=index-1)
                    throw new InvalidDataException("分镜时长和采样表不符");
                if(stillPool&&index==9){
                    var state=Shader.GetGlobalVector(SpringMirror);
                    state.z=-1;
                    Shader.SetGlobalVector(SpringMirror,state);
                }
                var atEye=eye.transform.position;
                var aim=eye.transform.forward;
                var horizontal=Camera.VerticalToHorizontalFieldOfView(eye.fieldOfView,eye.aspect);
                float lens=sideFilm?Alternative.lens:shot.lens;
                trail.AppendLine(FormattableString.Invariant($"{frame+1},{shot.name},{frame/(double)map.rate:F6},{atEye.x:F7},{atEye.y:F7},{atEye.z:F7},{aim.x:F7},{aim.y:F7},{aim.z:F7},{lens:F7},{horizontal:F7},{eye.fieldOfView:F7}"));
                yield return last;
                rgb.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                var filename=movie?$"{frame+1:D5}.jpg":$"{index:D2}-{shot.name}"+(edges?$"-{frame+1:D4}":"")+".png";
                File.WriteAllBytes(Path.Combine(folder,filename),movie?rgb.EncodeToJPG(97):rgb.EncodeToPNG());
                total++;
            }
        }
        Destroy(rgb);LeaveTour();yield return last;
        bool ok=originalStage==hills&&!visiting&&count==lit&&WalkerVisible(true)&&
            Vector3.Distance(player.root.position,origin)<.001f&&Vector3.Distance(eye.transform.position,cam)<.033f&&
            (selected>0||total==(movie?frame:map.shots.Length*(edges?3:1)));
        File.WriteAllText(Path.Combine(folder,"取景实测.csv"),trail.ToString());
        Debug.Log($"[取景] 共 {total} 幅，返回原地与进度检查 {(ok?"通过":"未通过")}。");
        Application.Quit(ok?0:4);
    }
#endif
}
