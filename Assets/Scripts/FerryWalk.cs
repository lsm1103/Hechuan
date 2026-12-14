using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.Collections;
using System.IO;

public sealed partial class FerryWalk : MonoBehaviour
{
    enum Act { Street, Wages, Turn, Ready, Ring, River, End }
    Act act;
    static readonly Vector3 start=new Vector3(-1.737f,.89f,.67f);
    static readonly Vector2 RidgeStart=new Vector2(-.85f,1.14f);
    Vector3 startOfTurn;
    Quaternion beginRot;
    float clockTime,elapsed,still,travelled,yaw,pitch,manualLook,speed,walkTime;
    float walkCycle;
    Vector3 velocity;
    bool autoWalk,asked,muted,wasWalking,touch,silentRun,started;
    int stageLine,route;
    float birdDue;
    Vector2 thumb,axis;
    static float E(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static float Damp(float x,float dt)=>1-Mathf.Exp(-x*dt);
    public static float Stairs(float z)=>.89f;
    static float Footing(float z)=>.89f;
    static float Bank(float z)=>1.48f+.24f*Mathf.Sin((z-14)*.19f)-.93f*Mathf.Clamp01((11-z)/10);
    static readonly Vector2[] PathDown={
        new Vector2(-1.45f,2.124f),new Vector2(-1.382f,6.364f),new Vector2(-1.424f,10.298f),
        new Vector2(-.686f,14.604f),new Vector2(-.438f,18.69f),new Vector2(.093f,22.896f),
        new Vector2(1.18f,24.313f),new Vector2(3.978f,24.36f)};
    static readonly Vector3[] Barriers={
        new Vector3(-.263f,11.48f,.622f),new Vector3(-2.381f,10.11f,.606f),new Vector3(-2.059f,18.083f,.658f),
        new Vector3(-2.93f,15.68f,.649f),new Vector3(-3.125f,18.864f,.674f),
        new Vector3(-2.512f,27.942f,.724f),new Vector3(.285f,31.652f,.651f),new Vector3(-3.417f,22.553f,1.087f),
        new Vector3(2.23f,27.618f,.897f),new Vector3(3.127f,22.004f,.561f),new Vector3(1.17f,19.825f,.67f),
        new Vector3(-3.92f,6.195f,1.146f),new Vector3(-4.006f,13.302f,1.24f),new Vector3(.761f,35.161f,1.34f)};
    static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
    static Vector3 World(Vector2 p)=>new Vector3(p.x,0,p.y);
    float Distance(Vector3 to)=>Vector2.Distance(Flat(player.root.position),Flat(to));
    bool AtDesk=>!hills&&!asked&&act==Act.Street&&Distance(DeskPos)<2.182f;
    bool AtBoat=>!hills&&act==Act.Street && Distance(Meeting)<1.31f;
    void Awake(){
        var args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"-ferryCheck");
        silentRun=at>=0&&args.Length>at+1;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        Application.runInBackground=silentRun;
        touch=Application.isMobilePlatform;
        hills=Array.IndexOf(args,"-terrain")>=0||(!silentRun&&Array.IndexOf(args,"-wharf")<0);
        try{Stage();Sounds();DrawTools();Restart();}
        catch(Exception exc){Debug.LogException(exc);if(silentRun)Application.Quit(3);else enabled=false;return;}
#if UNITY_STANDALONE_OSX || UNITY_EDITOR
        if(silentRun&&hills&&Array.IndexOf(args,"-passage")>=0){StartCoroutine(CheckPassage(args[at+1]));return;}
        if(silentRun&&hills&&Array.IndexOf(args,"-postcards")>=0){StartCoroutine(CheckPostcards(args[at+1],args));return;}
        if(silentRun&&Array.IndexOf(args,"-journey")>=0){StartCoroutine(CheckJourney(args[at+1],args));return;}
        if(silentRun&&hills&&Array.IndexOf(args,"-strideCheck")>=0){StartCoroutine(CheckStride(args[at+1],args));return;}
        if(silentRun&&hills&&Array.IndexOf(args,"-viewFilm")>=0){StartCoroutine(ViewFilm(args[at+1],args));return;}
        if(silentRun&&hills){StartCoroutine(CheckHills(args[at+1],args));return;}
        if(silentRun&&(Array.IndexOf(args,"-ferryFilm")>=0||Array.IndexOf(args,"-ferryPace")>=0)){
            StartCoroutine(Film(args[at+1],Array.IndexOf(args,"-ferryFilm")>=0));return;
        }
#endif
        if(silentRun)StartCoroutine(Check(args[at+1]));
    }
    // 空格在行走时只管跳跃，靠近船和账房也不会意外推进剧情。
    float impulse,preparation,recover,ascending,airHeight,airPose,lean;
    bool flying,clearedLip;
    bool BusyFeet=>flying||preparation>0;
    float PressLegs=>preparation>0?E(.097f,.006f,preparation)*.83f:
        Mathf.Sin(Mathf.PI*Mathf.Clamp01(recover/.222f))*.672f;
    void Jump(){
        if(act!=Act.Street||BusyFeet||recover>.122f)return;
        autoWalk=false;
        preparation=.097f;
    }
    void ClearFeet(){
        airPose=airHeight=recover=impulse=preparation=ascending=lean=0;flying=false;
        player.ResetMotion();
    }
    float StepHeight(float dt,Vector2 next,float oldY){
        float floor=hills?Tread(World(next)):SaltHeight(next,true);
        recover=Mathf.Max(0,recover-dt);
        bool onWood=hills?TimberFooting:next.x>1.331f&&next.y>20.8f;
        if(preparation>0){
            preparation=Mathf.Max(0,preparation-dt);
            if(preparation<=0){
                flying=true;clearedLip=false;impulse=5.06f;ascending=0;
                Play("Step"+(onWood?2:0),.116f);
            }
        }
        float y=Mathf.Lerp(oldY,floor,Damp(hills?41:31,dt));
        if(flying){
            const float gravity=16.89f;
            y=oldY+dt*(impulse-.5f*gravity*dt);impulse-=dt*gravity;
            ascending+=dt;
            if(impulse<0&&y<=floor){
                y=floor;recover=.222f;flying=false;
                Play("Step"+(onWood?3:1),Mathf.Min(.293f,.204f-impulse*.012f));
                impulse=0;
            }
        }
        airHeight=flying?Mathf.Max(0,y-floor):0;
        airPose=E(.007f,.322f,airHeight);
        return y;
    }
    void Restart(){
        act=Act.Street;elapsed=0;clockTime=0;walkTime=0;ClearFeet();closeUp=false;
        sampleSeconds=0;sampleFrames=0;ResetPointer();
        asked=autoWalk=wasWalking=false;birdDue=4.63f;
        player.root.SetPositionAndRotation(start,Quaternion.Euler(0,2.4f,0));
        yaw=HomeYaw;pitch=HomeTilt;desiredRange=DefaultRange;manualLook=0;
        velocity=Vector3.zero;speed=still=travelled=0;
        route=0;walkCycle=player.stepTime;
        ResetSound();
        if(hills){
            branch=downhill=faceFalls=false;
            var entry=World(RidgeStart);
            entry.y=Tread(entry);player.root.SetPositionAndRotation(entry,Quaternion.Euler(0,17,0));
            AnimateWorld(0);Follow(0,true);Lighting(0);
            SoundField(0);Debug.Log("[山口] 初见狮驼岭");return;
        }
        ferry.SetPositionAndRotation(Moored,Quaternion.identity);
        heng.root.localRotation=Quaternion.Euler(0,-161,0);
        clerk.root.rotation=Quaternion.Euler(0,114,0);
        AnimateWorld(0);Follow(0,true);Lighting(0);
        SoundField(0);Debug.Log("[渡口] 沿街出发");
    }
    void Enter(Act next){
        act=next;elapsed=0;autoWalk=false;stageLine=0;velocity=Vector3.zero;
        if(next==Act.Wages){asked=true;beginRot=player.root.rotation;}
        if(next==Act.Turn){startOfTurn=player.root.position;beginRot=player.root.rotation;}
        if(next==Act.Ring){chimed=false;}
        if(next==Act.River){
            Play("Oar",.216f);
            Cue("Return",melody.volume);
            if(started&&!silentRun)melody.Play();
        }
        Debug.Log("[渡口] "+new[]{"回到街上","询问工钱","阿衡回头","等候玩家摇铃","提铃","渡船离岸","船过回首桥"}[(int)next]+$" 走过 {travelled:F1} 米");
    }
    void ActionKey(){
        switch(act){
            case Act.Street:
                if(BusyFeet)return;
                if(hills){
                    if(EchoAction())return;
                    autoWalk=!autoWalk;
                    if(autoWalk){ChooseSlope();manualLook=aligning=0;}
                    return;
                }
                if(AtBoat){Enter(Act.Turn);return;}
                if(AtDesk){Enter(Act.Wages);return;}
                autoWalk=!autoWalk;
                if(autoWalk){ChooseRoute();manualLook=aligning=0;}
                break;
            case Act.Wages:
                if(elapsed>.197f){if(++stageLine>3)Enter(Act.Street);else elapsed=0;}
                break;
            case Act.Turn:
                if(elapsed>.65f)elapsed=elapsed<2.38f?2.4f:elapsed<4.66f?4.69f:elapsed<6.81f?6.84f:9.28f;
                break;
            case Act.Ready:Enter(Act.Ring);break;
            case Act.End:Restart();break;
        }
    }
    Vector2 lastStop;
    float sinceStop;
    int detours;
    void ChooseRoute(){
        var here=Flat(player.root.position);route=0;
        lastStop=here;sinceStop=0;detours=0;
        if(here.x<-2.55f&&here.y<10.34f&&SaltLocal(here).y<.379f||OnSteps(here)){route=OnSteps(here)?-2:-1;return;}
        if(here.y>25.1f){route=here.x>=1.41f?7:6;return;}
        while(route<6&&here.y>PathDown[route].y-.151f)route++;
        if(route==6&&here.x>.962f&&here.y>23.184f)route=7;
    }
    void Update(){
        if(silentRun||crossing||!Application.isFocused)return;
        FitOutput();Measure();
        var dt=Mathf.Min(Time.unscaledDeltaTime,.069f);
        if(visiting){TourInput(dt);return;}
        if(Keyboard.current!=null&&Keyboard.current.gKey.wasPressedThisFrame)ChangeQuality();
        Read(dt);
        if(!crossing&&!visiting)Tick(dt,axis,boost);
    }
    bool chimed;
    void Tick(float dt,Vector2 controls,bool run){
        clockTime+=dt;elapsed+=dt;
        if(act==Act.Street){
            // 将输入按时间细分，防止低帧率下碰墙、阶沿和急转向产生截然不同的结果。
            int count=Mathf.Clamp(Mathf.CeilToInt(dt*82),1,7);
            for(int step=0;step<count&&act==Act.Street;step++)Walk(dt/count,controls,run);
            if(hills)WalkEcho(dt);
            if(clockTime>=birdDue&&(!hills||player.root.position.z<91)){Play("Bird",hills?.036f:.019f);birdDue=clockTime+(hills?24.8f:32.9f);}
        }else{
            speed=Mathf.MoveTowards(speed,0,dt*6);
            if(act==Act.Wages){
                var look=Quaternion.LookRotation(World(Flat(DeskPos-player.root.position)));
                player.root.rotation=Quaternion.Slerp(player.root.rotation,look,Damp(8,dt));
                clerk.root.rotation=Quaternion.Slerp(clerk.root.rotation,Quaternion.LookRotation(World(Flat(player.root.position-DeskPos))),Damp(7,dt));
                if(elapsed>new[]{3.124f,3.385f,2.165f,4.491f}[stageLine])ActionKey();
            }else if(act==Act.Turn){
                float s=E(0,1.13f,elapsed);
                player.root.position=Vector3.Lerp(startOfTurn,Meeting,s);
                player.root.rotation=Quaternion.Slerp(beginRot,Quaternion.Euler(0,88,0),E(.04f,.971f,elapsed));
                speed=Vector3.Distance(startOfTurn,Meeting)*Mathf.Sin(s*Mathf.PI);
                player.SetDistance(dt*speed,dt,speed,0);
                if(elapsed>9.26f)Enter(Act.Ready);
            }else if(act==Act.Ring){
                if(!chimed&&elapsed>=.868f){
                    chimed=true;Play("Chime",1.087f);
                    Debug.Log("[渡口] 第九声，铃舌触壁");
                }
                if(elapsed>=2.172f)Enter(Act.River);
            }else if(act==Act.River){
                player.root.rotation=Quaternion.Slerp(player.root.rotation,Quaternion.LookRotation(World(Flat(heng.root.position-player.root.position))),Damp(3,dt));
                if((elapsed>3.5f&&elapsed-dt<=3.5f)||(elapsed>7.039f&&elapsed-dt<=7.039f))Play("Oar",elapsed<5?.146f:.087f);
                if(elapsed>=14.375f)Enter(Act.End);
            }
        }
        AnimateWorld(dt);Follow(dt,false);
        Lighting(act==Act.River?E(0,2.148f,elapsed):0);
        SoundField(dt);

    }
    Vector2 Limit(Vector2 to){
        to.y=Mathf.Clamp(to.y,-1.327f,31.96f);
        for(int n=0;n<Barriers.Length;n++){
            var c=Barriers[n];
            if(c.y==22.004f&&airHeight>.139f)continue;
            var r=new Vector2(c.x,c.y);var v=to-r;
            if(v.sqrMagnitude<c.z*c.z)to=r+(v.sqrMagnitude<.0001f?Vector2.left:v.normalized)*c.z;
        }
        float left=-2.825f+.295f*Mathf.Cos(to.y*.47f);
        float right=Bank(to.y)-.582f;
        if(to.y>21.276f&&to.y<27.879f)right=4.133f;
        return LowStreet(to,new Vector2(Mathf.Clamp(to.x,left,right),to.y));
    }
    void Walk(float dt,Vector2 controls,bool run){
        var pos=player.root.position;Vector2 here=Flat(pos);
        var wish=Quaternion.Euler(0,actualYaw,0)*World(controls);
        if(controls.sqrMagnitude>.012f)autoWalk=false;
        bool streetAhead=!hills&&!autoWalk&&manualLook==0&&controls.y>.183f&&Mathf.Abs(controls.x)<.026f&&!flying
            &&(here.y<10.9f||OnSteps(here));
        if(streetAhead)wish=ThroughMarket(here,controls.y);
        else if(hills&&autoWalk)wish=Climb(here);
        else if(hills&&manualLook==0&&controls.y>.183f&&Mathf.Abs(controls.x)<.026f&&!flying)
            wish=ForwardOnSlope(dt,here,wish,controls.y,run);
        else if(autoWalk){
            // 如果从两名路人之间起步，直走可能正好抵住两人的侧面。
            // 用实际净位移判断，先回到街中，再循原路前进。手动输入仍随时接管。
            sinceStop+=dt;
            if(sinceStop>=.69f){
                if(route>0&&(here-lastStop).sqrMagnitude<.128f*.128f){
                    if(detours>=2){autoWalk=false;return;}
                    route--;detours++;
                }
                lastStop=here;sinceStop=0;
            }
            if(Vector2.Distance(here,QuayGoal())<.279f){
                if(route==7){autoWalk=false;Enter(Act.Turn);return;}
                route=route==-1?1:route+1;
            }
            var want=QuayGoal();
            wish=World((want-here).normalized);
        }
        float max=autoWalk?(hills?(run?3.81f:1.662f):1.568f):run?3.808f:1.504f;
        bool moving=wish.sqrMagnitude>.0001f;
        float alignment=moving?Vector3.Dot(wish.normalized,player.root.forward):1;
        // 急掉头先换支撑脚，转髋后再迈开。避免脚尖还朝前，整个人就向后滑。
        float pace=flying?1:Mathf.Lerp(.22f,1,E(-.97f,.47f,alignment));
        var wantSpeed=wish*(max*pace);
        float rate=!moving?18.4f:Vector3.Dot(wish,velocity)<0?26:run?13.85f:10.71f;
        // 起跳初段离开绳盘的一刻，仍按起跑方向蹬地。横向速度独立于前一帧的碰撞。
        if(flying&&moving&&airHeight>.139f&&!clearedLip){
            clearedLip=true;
            velocity=Vector3.MoveTowards(velocity,wantSpeed,Mathf.Min(max*.741f,2.57f));
        }
        velocity=Vector3.MoveTowards(velocity,wantSpeed,dt*(flying?4.25f:rate));
        Vector2 raw=here+Flat(velocity)*dt;
        if(!hills&&here.x>Bank(here.y)-.56f){
            raw.y=Mathf.Clamp(raw.y,21.29f,27.866f);
        }
        var next=hills?LimitPath(raw):Limit(raw);
        var delta=World(next-here);
        // 保留障碍物的切向分量。解除按键或反向输入时不再抵消旧的穿墙速度。
        if(dt>.000001f&&(next-raw).sqrMagnitude>1e-12f)velocity=Vector3.ClampMagnitude(delta/dt,velocity.magnitude);
        float distance=delta.magnitude;
        float actual=dt>.00001f?distance/dt:0;
        speed=Mathf.Lerp(speed,actual,Damp(24,dt));
        travelled+=distance;
        float turning=0;
        if(distance>.0001f){
            var desired=Quaternion.LookRotation(moving&&alignment<-.15f?wish:delta);
            turning=Mathf.Clamp(Mathf.DeltaAngle(player.root.eulerAngles.y,desired.eulerAngles.y)/72,-1,1);
            player.root.rotation=Quaternion.RotateTowards(player.root.rotation,desired,dt*(flying?269:Mathf.Lerp(542,788,E(36,142,Quaternion.Angle(player.root.rotation,desired)))));
            walkTime+=dt;still=0;wasWalking=true;
        }else still+=dt;
        // 仅在自动到达听瀑台后面向水帘。任何移动都可立即接手，不带动镜头。
        if(hills&&faceFalls){
            if(moving||flying)faceFalls=false;
            else if(speed<.46f){
                var target=Quaternion.LookRotation(World(new Vector2(-3.61f,96.36f)-next));
                player.root.rotation=Quaternion.RotateTowards(player.root.rotation,target,dt*126f);
                if(Quaternion.Angle(player.root.rotation,target)<.2f)faceFalls=false;
            }
        }
        lean=Mathf.Lerp(lean,turning,Damp(7.93f,dt));
        player.root.position=new Vector3(next.x,StepHeight(dt,next,pos.y),next.y);
        player.SetDistance(distance,dt,speed,airPose);
        if(hills&&autoWalk&&manualLook==0)GuideRidge(dt,next,branch,downhill,mark);
        if(!hills&&(autoWalk||streetAhead)&&manualLook==0)MarketLook(next,dt);
        int foot=Mathf.FloorToInt(player.stepTime*2+.061f);
        if(foot!=Mathf.FloorToInt(walkCycle*2+.061f)&&speed>.46f&&!BusyFeet&&recover<.12f){
            bool wood=hills?TimberFooting:pos.x>1.331f&&pos.z>20.8f;
            StepSound(wood,foot);
        }
        walkCycle=player.stepTime;
    }
    float sampleSeconds;
    int sampleFrames;
    bool measuredStreet,measuredBoat,measuredRidge;
    void Measure(){
        if(clockTime<2.7f||Time.unscaledDeltaTime>.219f)return;
        bool street=act==Act.Street;
        if(hills?measuredRidge:street?measuredStreet:measuredBoat)return;
        if(!street&&act!=Act.River){sampleSeconds=0;sampleFrames=0;return;}
        sampleSeconds+=Time.unscaledDeltaTime;sampleFrames++;
        if(sampleSeconds<4)return;
        string samplePlace=hills?"[山口] 山道":street?"[渡口] 沿街":"[渡口] 离岸";
        Debug.Log($"{samplePlace}取样 {sampleSeconds:F2} 秒，{sampleFrames} 帧，均值 {sampleFrames/sampleSeconds:F1} 帧每秒，分辨率 {Screen.width}×{Screen.height}");
        if(hills)measuredRidge=true;else if(street)measuredStreet=true;else measuredBoat=true;
        sampleSeconds=0;sampleFrames=0;
    }
    void AnimateWorld(float dt){
        float life=clockTime,walk=act==Act.End?14.375f:act==Act.River?elapsed:0;
        
        if(hills){
            player.Animate(life,dt,speed,0,1,0,0,0,0);
            player.Feet(dt,speed,airPose,PressLegs,Mathf.Clamp01(-impulse*.218f),lean,true);
            FollowBell(0,0);return;
        }
        var boat=Moored+new Vector3(3.31f*E(0,6.27f,walk),.039f*Mathf.Sin(life*1.827f)+.019f*Mathf.Sin(life*.622f),2.539f*walk*(.437f+.563f*E(0,5.65f,walk)));
        float turn=17.83f*E(0,2.7f,walk)*(1-E(2.7f,6.12f,walk));
        ferry.SetPositionAndRotation(boat,Quaternion.Euler(.431f*Mathf.Sin(life*1.087f),turn,.917f*Mathf.Sin(life*1.553f)));
        float greet=act==Act.Turn?E(.41f,1.681f,elapsed):act>=Act.Ready?1:0;
        float face=act==Act.Street?E(7,1.52f,Distance(Meeting))*.422f:0;
        float show=act==Act.Turn?E(1.303f,2.382f,elapsed)*(1-E(5.213f,6.607f,elapsed)):0;
        float lift=act==Act.Ring?E(.048f,.714f,elapsed)*(1-E(1.39f,2.17f,elapsed)):0;
        float shake=act==Act.Ring?Mathf.Sin((elapsed-.815f)*20.246f)*E(.423f,.825f,elapsed)*(1-E(.9f,1.785f,elapsed)):0;
        float bye=E(1.75f,3.074f,walk)*(1-E(6.388f,9.818f,walk));
        float headLook=act==Act.Street?E(9,2.35f,Distance(Meeting))*Mathf.Clamp(Mathf.DeltaAngle(player.root.eulerAngles.y,88),-42,42):0;
        player.Animate(life,dt,speed,headLook,1+show*10+lift*14, lift,0,0,shake);
        player.Feet(dt,speed,airPose,PressLegs,Mathf.Clamp01(-impulse*.218f),lean,act==Act.Street);
        heng.root.localRotation=Quaternion.Euler(0,Mathf.Lerp(-165,-103,Mathf.Max(greet,face))-show*13-69*E(.36f,4.381f,walk),0);
        heng.Animate(life,dt,0,Mathf.Max(greet,face)*9.41f+show*13.461f,Mathf.Sin(life*2.93f)*1.48f+show*(18.67f*(1-E(3.069f,4.16f,elapsed))-2.26f),0,show,bye);
        clerk.Animate(life,dt,0,act==Act.Wages?5:0,act==Act.Wages?-2:18);
        clerk.WithBook(ledger,life,act==Act.Wages);
        for(int i=0;i<crowd.Count-2;i++)crowd[i].Animate(life,dt);
        for(int i=0;i<2;i++){
            WalkBridge(crowd[crowd.Count-2+i],i,life,dt);
        }
        foreach(var g in onDeck)g.Animate(life,dt);
        onDeck[onDeck.Count-1].Row(pole,life,walk);
        FollowBell(lift,shake);
    }
    static void WalkBridge(Traveller onBridge,int i,float life,float dt){
        float phase=life*.131f+(i==0?-.59f:2.524f);
        float x=9.636f+6.5175f*Mathf.Sin(phase);
        float h=6.38f-5.11f*Mathf.Pow(Mathf.Abs(x-9.636f)/14.2f,1.55f);
        float direction=Mathf.Clamp(Mathf.Cos(phase)*6.4f,-1,1);
        onBridge.root.SetPositionAndRotation(new Vector3(x,h,42.551f+i*.894f),Quaternion.Euler(0,180-90*direction,0));
        onBridge.CrossSteps(x-9.636f,h,direction,life,Mathf.Abs(.8538f*Mathf.Cos(phase)));
    }
    void FollowBell(float lift,float shake){
        // 大腿上抬时，铃下沿随之翻起，偏向膝外侧。提环随腰带一起转。
        var thigh=player.root.InverseTransformVector(player.bone[21].position-player.bone[20].position);
        float push=E(.171f,.37f,thigh.z);
        var hip=player.bone[0].position+player.root.TransformVector(new Vector3(.161f-.072f*push,.098f+.118f*push+.041f*E(-.265f,-.09f,thigh.y),.209f+.073f*push+.024f*E(-.265f,-.09f,thigh.y)));
        // 提环先移到小指外下方，再收拢手指。绳走过指腹与掌心之间的空隙。
        var hand=player.Grip(1,.0726f,-.060f,.019f);
        float hold=E(.145f,.267f,lift);
        bell.rotation=player.root.rotation*Quaternion.Euler(-6*Mathf.Sin(player.stepTime*6.283f)*Mathf.Clamp01(speed)-22*push+39*shake,9,5+10*shake-7*push);
        bell.position=Vector3.Lerp(hip,hand,hold);
        Vector3 top=Vector3.Lerp(player.BeltHook(),player.Grip(1,.0855f,.007f,.022f),hold);
        for(int i=0;i<2;i++){
            Vector3 from=bell.TransformPoint((i==0?-.0034f:.0034f),-.003f,0);
            Vector3 strand=top-from;
            cords[i].SetPositionAndRotation((top+from)*.5f,Quaternion.FromToRotation(Vector3.up,strand));
            cords[i].localScale=new Vector3(.006f,.5f*strand.magnitude,.006f);
        }
        // 铃舌的轴沿自身纵向，绕横轴摆动才能在缺口内左右可见。
        if(tongue)tongue.localRotation=tongueRest*Quaternion.Euler(0,shake*25,0);
    }
}
