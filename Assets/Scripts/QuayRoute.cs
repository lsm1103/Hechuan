using UnityEngine;

public sealed partial class FerryWalk
{
    // 渡口的低街贴着河面，石级在左侧通往盐行挑楼。尺寸与制作/场景/入埠.py 一致。
    static readonly Vector2 SaltFoot=new Vector2(-4.85f,1.75f);
    static readonly Vector2 AcrossSalt=new Vector2(.886995f,.461779f);
    static readonly Vector2 AlongSalt=new Vector2(-.461779f,.886995f);
    static Vector2 SaltToWorld(float x,float z)=>SaltFoot+AcrossSalt*x+AlongSalt*z;
    static Vector2 SaltLocal(Vector2 next){
        var delta=next-SaltFoot;
        return new Vector2(Vector2.Dot(delta,AcrossSalt),Vector2.Dot(delta,AlongSalt));
    }
    static bool OnSteps(Vector2 p){
        if(p.x>-3.25f)return false;
        var a=SaltLocal(p);
        return a.y>.08f&&Mathf.Abs(a.x)<1.29f;
    }
    static float SaltHeight(Vector2 p,bool smooth=false){
        if(p.x>-3.25f)return .89f;
        var a=SaltLocal(p);
        if(a.y<.08f||Mathf.Abs(a.x)>1.43f)return .89f;
        float t=(a.y-.43f)/.354f;
        if(smooth)return .89f+.158f*Mathf.Clamp(t+.5f,0,19);
        return .89f+.158f*Mathf.Clamp(1+Mathf.Floor(t),0,19);
    }
    Vector2 LowStreet(Vector2 q,Vector2 street){
        if(q.x>-2.526f)return street;
        var a=SaltLocal(q);
        float alley=Mathf.Lerp(-1.185f,-2.934f,E(.4f,2.367f,a.x));
        var foot=SaltToWorld(Mathf.Clamp(a.x,-.83f,3.34f),Mathf.Clamp(a.y,alley,.185f));
        var stair=SaltToWorld(Mathf.Clamp(a.x,-.823f,.794f),Mathf.Clamp(a.y,-.8f,8.643f));
        if((q-foot).sqrMagnitude<(q-street).sqrMagnitude)street=foot;
        if((q-stair).sqrMagnitude<(q-street).sqrMagnitude)street=stair;
        return street;
    }
    // 第一眼能看到左边的挑楼。只按正前时，人物沿着街道走，不会被视角带去撞鱼摊。
    Vector3 ThroughMarket(Vector2 here,float amount){
        if(here.x< -3.19f || OnSteps(here)){
            var offset=SaltLocal(here);
            float lane=Mathf.Lerp(-.138f,.137f,E(3.25f,5.52f,offset.y));
            float turn=Mathf.Clamp((lane-offset.x)*1.457f,-2.284f,1.03f);
            return World((AlongSalt+AcrossSalt*turn).normalized)*amount;
        }
        if(here.y<11&&here.x> -3.24f){
            float x=Mathf.Lerp(-1.48f,-1.157f,E(2,10,here.y));
            return World(new Vector2(Mathf.Clamp((x-here.x)*.55f,-.28f,.44f),1).normalized)*amount;
        }
        return World(Vector2.up)*amount;
    }
    void MarketLook(Vector2 next,float dt){
        var u=SaltLocal(next);
        float look=next.y<19?Mathf.Lerp(HomeYaw,10.16f,E(1.8f,12,next.y)):Mathf.Lerp(10.16f,76,E(18.517f,24.083f,next.y));
        float tilt=Mathf.Lerp(HomeTilt,5.31f,E(4,19,next.y));
        if(next.x>1.221f)look=83;
        if(autoWalk&&route<0){
            look=route==-2?-207.5f:65f;
            tilt=route==-2?21:3;
        }else if(!autoWalk){
            look=Mathf.Lerp(HomeYaw,0,E(1.12f,8,next.y));
            if(next.x< -3.17f||OnSteps(next)){look=-27.5f;tilt=Mathf.Lerp(-9,3,E(3.33f,7.65f,u.y));}
        }
        yaw=Mathf.MoveTowardsAngle(yaw,Mathf.LerpAngle(yaw,look,Damp(2.147f,dt)),dt*88.5f);
        pitch=Mathf.MoveTowards(pitch,Mathf.Lerp(pitch,tilt,Damp(2.436f,dt)),dt*42);
    }
    Vector2 QuayGoal()=>route==-2?SaltToWorld(0,-.436f):route==-1?SaltToWorld(2.94f,-.394f):PathDown[route];
}
