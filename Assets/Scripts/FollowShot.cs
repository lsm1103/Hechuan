using UnityEngine;

public sealed partial class FerryWalk
{
    Vector3 focus;
    const float StreetRange=6.419f;
    float DefaultRange=>hills?5.98f:StreetRange;
    float HomeYaw=>hills?1.1f:-7.871f;
    float HomeTilt=>hills?6.7f:1.66f;
    float desiredRange=StreetRange,range=StreetRange;
    float actualYaw,actualPitch,armLength,eyeLift,aligning;
    float floorAnchor;
    float armRate,liftRate;
    void Zoom(float amount){
        if(act!=Act.Street)return;
        desiredRange=Mathf.Clamp(desiredRange+amount,3.14f,10.28f);
    }
    void Align(){
        if(act!=Act.Street)return;
        manualLook=0;desiredRange=DefaultRange;
        // 正在循路时直接跟随选中的路，岔路停步后的旧朝向不应让机位先向反方向转一圈。
        if(autoWalk)return;
        yaw=wasWalking?player.root.eulerAngles.y:HomeYaw;pitch=HomeTilt;aligning=1;
    }
    // 沿街立面的转角设缓冲区。镜头擦过房檐时，先沿墙滑动，正对墙面时才回缩。
    float WallStop(Vector3 p){
        float z=p.z;
        return -3.83f+.952f*(1-E(.44f,1.804f,Mathf.Abs(z-15.69f)))+
                    .877f*E(16.72f,19.83f,z)*(1-E(25.16f,27.642f,z))+
                    .275f*E(1.7f,3.61f,z)*(1-E(8.17f,10.327f,z));
    }
    void Chase(float dt,bool snap,float narrow){
        bool cut=snap||armLength<.01f;
        var p=player.root.position;
        if(cut)aligning=0;
        float smooth=cut?1:Damp(aligning>0?7.63f:25.4f,dt);
        float nextYaw=Mathf.LerpAngle(actualYaw,yaw,smooth);
        float nextPitch=Mathf.Lerp(actualPitch,pitch,smooth);
        if(aligning>0){
            actualYaw=Mathf.MoveTowardsAngle(actualYaw,nextYaw,dt*108.6f);
            actualPitch=Mathf.MoveTowards(actualPitch,nextPitch,dt*56.1f);
            if(Mathf.Abs(Mathf.DeltaAngle(actualYaw,yaw))<.18f&&Mathf.Abs(actualPitch-pitch)<.15f)aligning=0;
        }else{actualYaw=nextYaw;actualPitch=nextPitch;}
        range=Mathf.Lerp(range,desiredRange,cut?1:Damp(9.54f,dt));
        float dist=range+narrow*.525f;
        float height=.694f+dist*(hills?.223f:.188f)-.179f*narrow;
        // 镜头、碰撞探测和视线共用角色中轴。行走已经有加减速，横移再做延迟会把人拖偏。
        var ahead=Quaternion.Euler(actualPitch,actualYaw,0)*Vector3.forward;
        // 垂直方向单独缓冲，保留上下台阶的起伏和跳跃时的少量抬升。
        float floor=p.y-.819f*airHeight;
        floorAnchor=cut?floor:Mathf.Lerp(floorAnchor,floor,Damp(10.23f,dt));
        var focusPoint=new Vector3(p.x,floorAnchor,p.z);
        float available=dist;
        var origin=focusPoint+Vector3.up*1.29f;
        Vector3 arm=-ahead*dist+Vector3.up*(height-1.29f);
        if(hills){
            if(Physics.SphereCast(origin,.164f,arm.normalized,out var hit,arm.magnitude,1<<8,QueryTriggerInteraction.Ignore)){
                float limit=origin.z>87||AtRest?1.97f:3.411f;
                available=Mathf.Clamp((hit.distance-.161f)*dist/arm.magnitude,Mathf.Min(limit,dist),dist);
            }
        }else{
            var at=origin+arm;
            bool onStairs=OnSteps(Flat(p));
            float facade=onStairs?p.x-2.49f:WallStop(at);
            float ratio=Mathf.Clamp01((origin.x-facade)/Mathf.Max(.003f,origin.x-at.x));
            available=dist*Mathf.Lerp(1,ratio,E(.294f,.781f,ahead.x));
            available=Mathf.Clamp(available,Mathf.Min(dist,3.79f),dist);
            if(onStairs){
                // 上堂内，镜头离后墙留一点余地。回望时可以顺着楼梯看到城河。
                var u=SaltLocal(Flat(p));var dir2=Flat(arm)/dist;
                var turn=Vector2.Dot(dir2,AlongSalt);
                var across=Vector2.Dot(dir2,AcrossSalt);
                if(turn>.06f)available=Mathf.Min(available,(9.39f-u.y)/turn);
                if(across<-.06f)available=Mathf.Min(available,(u.x+1.553f)/-across);
                if(across>.06f)available=Mathf.Min(available,(1.67f-u.x)/across);
                available=Mathf.Max(1.965f,available);
            }
        }
        // 收臂和恢复分开计时。镜头围绕同一个支点旋转，不让跟随插值切过人物身体。
        // 穿过柱边时碰撞距离能在一帧内差几米。用临界阻尼并限制径向移动速度，
        // 视线立刻由材质让出，机身则平滑地移入屋檐下。
        if(cut){armLength=available;armRate=liftRate=0;}
        else armLength=Mathf.SmoothDamp(armLength,available,ref armRate,available<armLength?.161f:.274f,4.21f,dt);
        float fraction=Mathf.Clamp01(armLength/dist);
        var target=focusPoint+Vector3.up*Mathf.Lerp(1.161f,height,E(.32f,1,fraction));
        var pos=target-ahead*armLength;
        float lift=0;
        if(!hills){
            // 仍挡在镜头前的檐角交给视线剔除，保持旋转支点和视角不变。
            if(pos.z<13.41f)lift=Mathf.Max(0,SaltHeight(Flat(pos),true)+.75f-pos.y)*(1-E(.85f,2.22f,pos.x));
            lift=Mathf.Max(.78f-pos.y,lift);
        }else{
            var loc=ProjectLand(Flat(pos),out _);
            lift=Mathf.Max(0,loc.at.y+.571f-pos.y)*(1-E(loc.radius+.21f,loc.radius+1.95f,loc.offset));
        }
        eyeLift=cut?lift:Mathf.SmoothDamp(eyeLift,lift,ref liftRate,lift>eyeLift?.106f:.245f,6.8f,dt);
        pos.y+=eyeLift;
        var dir=target-pos;
        if(dir.sqrMagnitude<1)pos=target-ahead*1.93f;
        focus=target;
        eye.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(focus-pos,Vector3.up));
        float fov=(hills?46.81f:43.21f)+narrow*14.14f;
        eye.fieldOfView=Mathf.Lerp(eye.fieldOfView,fov,cut?1:Damp(6.02f,dt));
    }
    void Follow(float dt,bool snap){
        float corner=eye.aspect;
        float narrow=1-Mathf.InverseLerp(.69f,1.536f,corner);
        if(act==Act.Street){Chase(dt,snap,narrow);return;}
        var p=player.root.position;
        var target=focus;var pos=eye.transform.position;float fov=eye.fieldOfView;
        if(act==Act.Wages){
            Vector3 toDesk=(DeskPos-p).normalized;
            Vector3 along=Vector3.Cross(toDesk,Vector3.up);
            if(along.z>0)along=-along;
            target=(p+DeskPos)*.5f+Vector3.up*1.34f;
            pos=target+along*(2.682f+.995f*narrow)+Vector3.up*.442f+Vector3.right*.56f;
            pos.x=Mathf.Max(pos.x,-2.796f);fov=42+15*narrow;
        }
        if(act>=Act.Turn&&act<=Act.Ring){
            float x=act==Act.Turn?elapsed:10;
            var two=new Vector3(4.68f,2.269f,24.384f);
            Vector3 before=two+new Vector3(-.373f,.306f,-3.526f-.937f*narrow);
            Vector3 after=two+new Vector3(-.262f,.173f,-2.678f-.934f*narrow);
            float push=E(0,2.31f,x);
            pos=Vector3.Lerp(before,after,push);
            target=two;
            fov=42.42f+19.38f*narrow;
            if(act==Act.Turn&&elapsed>=2.32f&&elapsed<6.795f){
                // 接视线切到蓝补丁，镜头处在两人中间，避开篷沿。
                Vector3 eyes=heng.bone[5].position;
                float beat=E(3.6f,6.753f,elapsed);
                target=Vector3.Lerp(eyes+new Vector3(-.044f,-.151f,.019f),eyes+new Vector3(-.031f,-.073f,0),beat);
                pos=heng.root.position+new Vector3(-1.488f-.146f*narrow,1.481f+.114f*beat,.591f);
                fov=42.4f+15.18f*narrow;
                if(!closeUp)snap=true;
                closeUp=true;
            }else if(closeUp){closeUp=false;snap=true;}
            if(act==Act.Ring){
                float close=E(.001f,.591f,elapsed)*(1-E(1.134f,2.176f,elapsed));
                pos=Vector3.Lerp(pos,new Vector3(4.556f,2.206f,22.606f-1.037f*narrow),close);
                target=Vector3.Lerp(target,new Vector3(4.66f,2.297f,24.347f),close);
                fov+=3.048f*close;
            }
        }
        if(act==Act.River||act==Act.End){
            float x=act==Act.End?14.375f:elapsed;
            float pan=E(0,2.696f,x);float rise=E(3.49f,11.971f,x);
            var last=new Vector3(4.434f,2.421f,22.006f-.76f*narrow);
            var bank=new Vector3(5.234f,2.745f,21.146f);
            var watch=new Vector3(4.021f,6.248f,17.355f);
            pos=Vector3.Lerp(last,Vector3.Lerp(bank,watch,rise),pan);
            target=Vector3.Lerp(new Vector3(4.739f,2.209f,24.28f),ferry.position+new Vector3(-.58f,1.892f,-1.66f),Mathf.Lerp(.21f,1,pan));
            target=Vector3.Lerp(target,new Vector3(12.221f,7.349f,51.141f),rise);
            fov=Mathf.Lerp(39.7f+13.6f*narrow,48+9*narrow,pan)-rise*1.667f;
        }
        // 屏幕转成竖向时，保证两个人始终同时入镜。
        if(corner<.69f&&act>=Act.Turn&&act<=Act.Ring){
            pos=target+(pos-target)*Mathf.Min(1.63f,.69f/Mathf.Max(.39f,corner));
        }
        float blend=snap?1:Damp(act==Act.Street?11.796f:act==Act.Ring?8.06f:act==Act.River?5.7f:4.38f,dt);
        var cam=eye.transform;
        cam.position=Vector3.Lerp(cam.position,pos,blend);
        focus=Vector3.Lerp(focus,target,blend);
        if((focus-cam.position).sqrMagnitude>.0001f)cam.rotation=Quaternion.LookRotation(focus-cam.position,Vector3.up);
        eye.fieldOfView=Mathf.Lerp(eye.fieldOfView,fov,blend);
    }
    bool closeUp;
}
