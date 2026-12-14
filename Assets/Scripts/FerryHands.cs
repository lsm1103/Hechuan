using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FerryWalk
{
    bool boost,hideInk;
    int leftId=-1,rightId=-1;
    Vector2 lookDown,stickAt,lookLast;
    int mouseHeld,wWhenPressed,hWhenPressed;
    float lastFinger=-10;
    bool seenDrag,hotScene;
    Rect SceneRect()=>new Rect(W-(Slim?226:287),22,Slim?121:161,48);
    void ResetPointer(){
        seenDrag=false;mouseHeld=0;thumb=axis=Vector2.zero;leftId=rightId=-1;
    }
    bool hotAction,hotSound;
    Texture2D vignette,circle,gradient,upper,shadowInk;
    static readonly Color Paper=new Color32(255,242,211,255);
    static readonly Color Coin=new Color32(238,197,128,255);
    static readonly Color Cinnabar=new Color32(146,49,29,241);
    static readonly Color Night=new Color32(15,24,27,255);
    static bool Slim=>Screen.width<Screen.height*1.04f;
    static float Unit=>Mathf.Max(.4f,Mathf.Min(Screen.width/(Slim?501f:1160f),Screen.height/(Slim?792f:676f)));
    static float W=>Screen.width/Unit;
    static float H=>Screen.height/Unit;
    Rect Button(){
        if(act==Act.End)return new Rect(W*.5f-94,H*.755f-28,188,56);
        float w=act==Act.Street&&!AtBoat&&!AtDesk?157:172;
        return new Rect(W-w-32,H-89,w,54);
    }
    Rect LeapRect()=>new Rect(W-115,H-182,66,66);
    Rect SoundRect()=>new Rect(W-107,23,80,46);
    static Vector2 Logical(Vector2 p)=>new Vector2(p.x,Screen.height-p.y)/Unit;
    int Press(Vector2 p){
        WakeAudio();
        if(!hideInk&&act==Act.Street&&TourRect().Contains(p)){EnterTour();return 1;}
        if(!hideInk&&(act==Act.Street||act==Act.End)&&SceneRect().Contains(p)){Cross();return 1;}
        if(!hideInk&&SoundRect().Contains(p)){
            Silence();return 1;
        }
        if(act==Act.Street&&touch&&!hideInk&&LeapRect().Contains(p)){Jump();return 1;}
        if(Button().Contains(p)&&(!hideInk||act!=Act.Street)&&act!=Act.Ring&&act!=Act.River){ActionKey();return 1;}
        if(act==Act.Wages||act==Act.Turn){ActionKey();return 1;}
        return 0;
    }
    void Look(Vector2 d){
        if(act!=Act.Street||d.sqrMagnitude<.0007f)return;
        yaw+=d.x*(touch?.187f:.136f);
        pitch=Mathf.Clamp(pitch+d.y*(touch?.133f:.105f),-23.6f,36.8f);
        manualLook=1;aligning=0;
    }
    void StartDrag(Vector2 p,bool left){
        seenDrag=false;lookDown=lookLast=p;mouseHeld=left?1:2;
        wWhenPressed=Screen.width;hWhenPressed=Screen.height;
    }
    void DragTo(Vector2 p,bool up){
        if(mouseHeld==0)return;
        if(wWhenPressed!=Screen.width||hWhenPressed!=Screen.height){
            ResetPointer();return;
        }
        Vector2 delta=p-lookLast;
        if(!seenDrag&&(lookDown-p).sqrMagnitude>5.76f){seenDrag=true;delta=p-lookDown;}
        if(seenDrag&&delta.sqrMagnitude<W*W*.38f)Look(delta);
        lookLast=p;
        if(up)mouseHeld=0;
    }
    void Read(float dt){
        var kb=Keyboard.current;var mouse=Mouse.current;
        axis=Vector2.zero;boost=false;
        if(kb!=null){
            if(kb.anyKey.wasPressedThisFrame)WakeAudio();
            if(kb.vKey.wasPressedThisFrame&&act==Act.Street){EnterTour();return;}
            if(kb.minusKey.isPressed)Zoom(dt*3.57f);
            if(kb.equalsKey.isPressed)Zoom(-dt*3.57f);
            if(kb.hKey.wasPressedThisFrame)hideInk=!hideInk;
            if(kb.mKey.wasPressedThisFrame)ToggleScore();
            if(kb.rKey.wasPressedThisFrame&&act==Act.End){Restart();return;}
            if(kb.escapeKey.wasPressedThisFrame){autoWalk=false;hideInk=false;if(act==Act.Wages)Enter(Act.Street);}
            if(kb.eKey.wasPressedThisFrame||kb.enterKey.wasPressedThisFrame)ActionKey();
            else if(kb.spaceKey.wasPressedThisFrame){
                if(act==Act.Street)Jump();
                else if(act==Act.Turn||act==Act.Wages||act==Act.End)ActionKey();
            }
            if(kb.wKey.isPressed||kb.upArrowKey.isPressed)axis.y++;
            if(kb.sKey.isPressed||kb.downArrowKey.isPressed)axis.y--;
            if(kb.aKey.isPressed||kb.leftArrowKey.isPressed)axis.x--;
            if(kb.dKey.isPressed||kb.rightArrowKey.isPressed)axis.x++;
            boost=kb.leftShiftKey.isPressed||kb.rightShiftKey.isPressed;
            if(kb.qKey.wasPressedThisFrame)Align();
            if(kb.tabKey.wasPressedThisFrame)Cross();
            if(kb.rKey.wasPressedThisFrame&&act==Act.Street){if(hills)ResetEcho();Restart();}
        }
        var screen=Touchscreen.current;
        if(screen!=null){
            foreach(var finger in screen.touches){
                if(!finger.press.isPressed&&!finger.press.wasReleasedThisFrame)continue;
                lastFinger=Time.unscaledTime;
                var p=Logical(finger.position.ReadValue());int id=finger.touchId.ReadValue();
                if(finger.press.wasPressedThisFrame){
                    if(!touch)ResetPointer();
                    touch=true;
                    if(Press(p)!=0)continue;
                    if(p.x<W*.455f&&leftId<0){leftId=id;stickAt=p;}
                    else if(rightId<0){rightId=id;lookLast=p;}
                }
                if(id==leftId){thumb=Vector2.ClampMagnitude((p-stickAt)/53,1);if(finger.press.wasReleasedThisFrame){thumb=Vector2.zero;leftId=-1;}}
                if(id==rightId){Look(p-lookLast);lookLast=p;if(finger.press.wasReleasedThisFrame)rightId=-1;}
            }
        }
        // 等触摸结束后的合成鼠标事件过去，再接受真实滚轮或点击。
        if(touch&&leftId<0&&rightId<0&&mouse!=null&&Time.unscaledTime-lastFinger>.37f&&
            (mouse.leftButton.wasPressedThisFrame||mouse.rightButton.wasPressedThisFrame||
             Mathf.Abs(mouse.scroll.ReadValue().y)>.001f||mouse.delta.ReadValue().sqrMagnitude>12)){
            ResetPointer();touch=false;
        }
        if(mouse!=null&&!touch){
            float wheel=mouse.scroll.ReadValue().y;
            if(Mathf.Abs(wheel)>.001f)Zoom(-Mathf.Clamp(wheel*.0107f,-.55f,.55f));
            var p=Logical(mouse.position.ReadValue());
            hotAction=Button().Contains(p);hotSound=SoundRect().Contains(p);hotScene=SceneRect().Contains(p);
            if(mouseHeld==0&&(mouse.leftButton.wasPressedThisFrame||mouse.rightButton.wasPressedThisFrame)){
                var left=mouse.leftButton.wasPressedThisFrame;
                if(left&&Press(p)!=0)return;
                if(!left)WakeAudio();
                StartDrag(p,left);
            }
            if(mouseHeld!=0){
                var button=mouseHeld==1?mouse.leftButton:mouse.rightButton;
                DragTo(p,!button.isPressed||button.wasReleasedThisFrame);
            }
        }
        if(touch&&thumb.sqrMagnitude>.941f)boost=true;
        axis=Vector2.ClampMagnitude(axis+new Vector2(thumb.x,-thumb.y),1);
    }
    void OnApplicationFocus(bool yes){
        if(yes)return;
        velocity=Vector3.zero;boost=false;ResetPointer();
    }
    void DrawTools(){
        Texture2D Tex(int n,System.Func<float,float,float> alpha){
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;var pixels=new Color[n*n];
            for(int i=0;i<n;i++)for(int j=0;j<n;j++)pixels[i*n+j]=new Color(1,1,1,Mathf.Clamp01(alpha(j/(n-1f),i/(n-1f))));
            t.SetPixels(pixels);t.Apply();return t;
        }
        vignette=Tex(128,(u,v)=>.51f*Mathf.Pow(Mathf.Abs(2*u-1)*Mathf.Abs(2*v-1),1.84f)+.112f*Mathf.Pow(Mathf.Abs(2*u-1),3.81f)+.15f*Mathf.Pow(Mathf.Abs(2*v-1),5));
        circle=Tex(96,(u,v)=>Mathf.Clamp01((.492f-Vector2.Distance(new Vector2(u,v),Vector2.one*.5f))*53));
        gradient=Tex(64,(u,v)=>Mathf.Pow(1-v,2.36f));
        // 船过桥时正好迎着反光。只给字后的窄带消光，四周渐隐，仍能看见水纹。
        shadowInk=Tex(160,(u,v)=>{
            float x=Mathf.Abs(u*2-1),y=Mathf.Abs(v*2-1);
            return (1-E(.11f,1,y))*(1-E(.26f,1,x));
        });
        upper=Tex(96,(u,v)=>Mathf.Pow(1-Mathf.SmoothStep(0,1,Mathf.Sqrt(u*u+.842f*(1-v)*(1-v))),1.68f));
    }
    static Color Alpha(Color c,float amount){c.a*=Mathf.Clamp01(amount);return c;}
    static void RectInk(Rect r,Color c,Texture2D t=null){
        if(c.a<.002f)return;
        GUI.color=QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;
        GUI.DrawTexture(r,t?t:Texture2D.whiteTexture);
    }
    void Line(float x,float y,float w,float h,Color c){RectInk(new Rect(x,y,w,h),c);}
    void Word(string s,float x,float y,float w,Color c,bool center=true,bool dark=true){
        if(c.a<=0||string.IsNullOrEmpty(s))return;
        var t=art.lettering[s];float h=t.height*w/t.width;
        if(center)x-=w*.5f;
        if(dark)RectInk(new Rect(x+0.65f,y-h*.5f+1.13f,w,h),Alpha(Color.black,c.a*.562f),t);
        RectInk(new Rect(x,y-h*.5f,w,h),c,t);
    }
    void Gem(float x,float y,float size,Color col){
        Line(x-.5f*size,y-.27f*size,size,size*.54f,col);Line(x-.27f*size,y-.5f*size,.54f*size,size,col);
    }
    bool ShowBoatLine=>!hills&&act==Act.Street&&walkTime>1.29f&&walkTime<4.78f;
    void Prompt(){
        string text=act==Act.End?"After":act==Act.Ready?"Ring":act==Act.Wages||act==Act.Turn?"Enter":AtBoat?"Talk":AtDesk?"Desk":autoWalk?"Stop":"Go";
        if(hills&&act==Act.Street&&!autoWalk)text=RidgeAction();
        var r=Button();float x=r.x,y=r.y,w=r.width,h=r.height;
        bool primary=act==Act.Ready||AtBoat||act==Act.End||ByBell&&!Returning&&!autoWalk||AtRest&&!heardFalls;
        float v=primary?.944f:hotAction?.864f:.689f;
        Line(x,y,w,h,Alpha(primary?Cinnabar:Night,v));
        Line(x+3,y+3,w-6,1,Alpha(Coin,primary?.75f:.367f));Line(x+3,y+h-4,w-6,1,Alpha(Coin,primary?.76f:.47f));
        if(primary){Line(x+3,y+3,1,h-6,Alpha(Coin,.43f));Line(x+w-4,y+3,1,h-6,Alpha(Coin,.43f));}
        float cx=x+w*.5f;
        bool key=!touch;
        if(key){
            Word("Key",x+26,y+h*.503f,15,Coin,true,false);Line(x+44,y+17,1,20,Alpha(Coin,.39f));cx+=19;
        }else{
            Gem(x+18,y+h*.5f,5,Coin);Gem(x+w-18,y+h*.5f,5,Coin);
        }
        float b=text=="Climb"||text=="Down"||text=="TakeSteps"||text=="TakeBridge"?80:text=="Ring"?104:text=="Go"?74:text=="Stop"||text=="Enter"?51:92;
        Word(text=="Go"?"WalkKey":text,cx,y+h*.485f,text=="Go"?81:b,hotAction?Color.white:Paper,true,false);
    }
    void Say(string who,string what,float a=1){
        float bottom=H-(Slim?153:98);
        var tex=art.lettering[what];float size=Mathf.Min(W*.902f,tex.width*(Slim?.392f:.374f));
        float x=W*.5f;
        bool named=who!=null;
        float w=Mathf.Max(314,1.39f*size+138),h=named?174:132;
        float intensity=(act==Act.River?.765f:.546f)*a;
        RectInk(new Rect(x-.5f*w,bottom-(named?15:0)-.5f*h,w,h),new Color(.012f,.023f,.025f,intensity),shadowInk);
        if(named){
            float width=who=="Clerk"?87:50;
            Word(who,x,bottom-33,width,Alpha(Coin,a));
        }
        Word(what,x,bottom,size,Alpha(Paper,a));
    }
    static readonly string[] WageLines={"B","C","D","E"};
    bool previewDolly;
    void OnGUI(){
        if(castCloseup)return;
        if(Event.current.type!=EventType.Repaint||!vignette)return;
        var matrix=GUI.matrix;var back=GUI.color;
        GUI.matrix=Matrix4x4.Scale(new Vector3(Unit,Unit,1));
        if(visiting){
            if((!silentRun||previewDolly)&&!tripClean){
                if(tripHold){DrawDolly();DrawShutter();}
                if(touch&&(tripHold||visitTime<4.15f))DrawVistaKeys();
                else if(!tripHold&&visitTime<4.15f){
                    float opacity=1-E(3.23f,4.13f,visitTime);
                    float titleWidth=Mathf.Min(W-63,394);
                    RectInk(new Rect(W*.5f-titleWidth*.696f,H-86,titleWidth*1.392f,86),Alpha(Night,opacity*.77f),shadowInk);
                    Word("EchoWatch",W*.5f,H-43,titleWidth,Alpha(Paper,opacity));
                }
            }
            PhotoNotice();
            GUI.matrix=matrix;GUI.color=back;return;
        }
        RectInk(new Rect(0,0,W,H),new Color(.019f,.019f,.033f,.78f),vignette);
        if(!hideInk||act!=Act.Street){
            bool cinematic=act!=Act.Street;
            if(!cinematic)RectInk(new Rect(0,0,Mathf.Min(W,536),336),Alpha(Night,Slim?.857f:.571f),upper);
            RectInk(new Rect(0,H-(cinematic?318:168),W,cinematic?318:168),new Color(.023f,.046f,.062f,cinematic?.846f:.612f),gradient);
            if(!hideInk){
                if(act==Act.Street||act==Act.End){
                    if(act==Act.Street){
                        var tour=TourRect();RectInk(tour,Alpha(Night,.4f));
                        Word(touch?"EchoTouch":"EchoTour",tour.center.x,tour.center.y,touch?41:Slim?52:66,Coin);
                    }
                    Rect at=SceneRect();
                    RectInk(at,Alpha(Night,hotScene?.724f:.369f));
                    Word(hills?(touch?"FerryLink":"ToFerry"):(touch?"MountLink":"ToRidge"),at.center.x,at.center.y,touch?86:Slim?109:135,hotScene?Coin:Paper);
                    Line(at.x+21,at.yMax-6,at.width-42,.8f,Alpha(Coin,hotScene?.8f:.384f));
                }
                var r=SoundRect();
                Word(muted?"Unmute":"Mute",r.center.x,r.center.y,40,Alpha(Paper,hotSound?1:.851f));
                Line(r.center.x-16,r.center.y+16,32,.9f,Alpha(Coin,.59f));
            }
            if(act==Act.Street){
                float a=1-E(1.49f,5.87f,walkTime);
                float x=Slim?27:42,y=Slim?104:52;
                float w=Mathf.Lerp(107,201,a);float u=Mathf.Lerp(26,31,a);
                float cy=y+Mathf.Lerp(0,39,a);
                if(hills)w*=1.128f;
                Word(hills?"Prologue":"Chapter",x, y-6,165,Alpha(Coin,a),false);
                Word(hills?"FirstSight":"Title",x,cy,w,Paper,false);
                Line(x+w+6,cy-u*.5f,u*.873f,u,Cinnabar);Word(hills?"CliffSeal":"Seal",x+w+6+u*.437f,cy,u*.663f,Paper,true,false);
                float gy=cy+Mathf.Lerp(35,51,a);
                Gem(x+6,gy,6.3f,Coin);
                string task=player.root.position.z<17.779f?"Walk":player.root.position.x<1.59f?"Near":"Ahead";
                if(AtBoat)task="Talk";
                float width=task=="Near"||task=="Talk"?125:239;
                if(hills){
                    task=RidgeTask();
                    width=Mathf.Min(281,art.lettering[task].width*.365f);
                    DrawEcho(x,gy);
                }
                Word(task,x+18,gy,width,Paper,false);
                if(touch){
                    var c=leftId<0?new Vector2(93,H-112):stickAt;var v=c+thumb*46;
                    RectInk(new Rect(c.x-56,c.y-56,112,112),Alpha(Night,.495f),circle);
                    RectInk(new Rect(v.x-21,v.y-21,42,42),Alpha(Paper,.604f),circle);
                    var jump=LeapRect();
                    RectInk(jump,Alpha(Night,BusyFeet?.337f:.695f),circle);
                    Word("Jump",jump.center.x,jump.center.y,28,Alpha(Coin,BusyFeet?.533f:1));
                    if(!wasWalking)Word("Touch",W*.5f,H-31,219,Paper);
                }else{
                    string label=autoWalk?"Auto":Slim?"Short":"Hint";
                    if(!wasWalking||autoWalk||still>3.5f)
                        Word(label,x,H-54,label=="Hint"?409:Slim?211:221,Alpha(Paper,.876f),false);
                }
                if(!hills&&!touch&&!Slim&&player.root.position.z>20.7f&&player.root.position.x>1.23f&&player.root.position.z<23.2f&&!BusyFeet&&!AtBoat&&!autoWalk)Word("JumpTip",W*.5f,H-107,148,Paper);
                if(!touch&&!Slim&&!wasWalking)Word("Zoom",x,H-28,381,Alpha(Paper,.764f),false);
                if(ShowBoatLine)Say("Runner","A",E(1.29f,1.9f,walkTime)*(1-E(4.18f,4.78f,walkTime)));
            }
            if(act==Act.Wages)Say(stageLine%2==0?"Runner":"Clerk",WageLines[stageLine],E(.005f,.178f,elapsed));
            if(act==Act.Turn){
                if(elapsed<2.31f)Say("Runner","F",E(.08f,.411f,elapsed));
                else if(elapsed<4.656f)Say("Heng","G");
                else if(elapsed<6.795f)Say("Heng","H");
                else Say("Runner","I");
            }
            if(act==Act.Ready)Say(null,"M",E(0,.49f,elapsed));
            if(act==Act.River){
                if(elapsed>1.176f&&elapsed<3.873f&&asked)Say("Heng","L",E(1.18f,1.55f,elapsed)*(1-E(3.44f,3.87f,elapsed)));
                if(elapsed>3.884f&&elapsed<7.32f)Say("Heng","J",E(3.88f,4.23f,elapsed)*(1-E(6.891f,7.32f,elapsed)));
                if(elapsed>7.384f&&elapsed<10.939f)Say(null,"N",E(7.38f,7.944f,elapsed)*(1-E(10.42f,10.94f,elapsed)));
                if(elapsed>11.004f)Say("Runner","K",E(11,11.71f,elapsed)*(1-E(13.63f,14.31f,elapsed)));
            }
            if(act==Act.End){
                float a=E(.014f,1.163f,elapsed);
                Line(0,0,W,H,Alpha(Night,.441f*a));
                Word("Final",W*.5f,H*.378f,211,Alpha(Paper,a));
                Line(W*.5f-22,H*.469f,44,1,Alpha(Coin,a));
                Word("Closed",W*.5f,H*.539f,223,Alpha(Coin,a));
            }
            if(act!=Act.River&&act!=Act.Ring)Prompt();
            if(noticeTime>0){
                float strength=E(0,.34f,noticeTime), y=Slim?176:56;
                Line(W*.5f-66,y-17,132,34,Alpha(Night,.72f*strength));
                Word(noScore?"MusicOff":"MusicOn",W*.5f,y,86,Alpha(Paper,strength));
            }
        }
        PhotoNotice();
        if(curtain>0)RectInk(new Rect(0,0,W,H),Alpha(Night,curtain));
        GUI.color=back;GUI.matrix=matrix;
    }
}
