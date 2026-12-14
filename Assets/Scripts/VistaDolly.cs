using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FerryWalk
{
    [Serializable] sealed class ViewLimit {
        public string name;
        public float[] path;
        public int[] rangeMm;
        public float[] eye,aim;
        public float lens;
        public int roomMm;
    }
    [Serializable] sealed class ViewRoom {public ViewLimit[] shots;}
    ViewRoom viewRoom;
    Vector3 shift,returnShift;
    int vistaFinger;
    Vector2 stickOrigin,stickDelta;
    float floorRadius;
    bool trackDragging,otherAngle;
    static readonly string[] shotNames=Array.ConvertAll(new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13},i=>"VistaName"+i);
    static readonly string[] alternateNames=Array.ConvertAll(shotNames,s=>s.Replace("VistaName","VistaSide"));
    ViewLimit Alternative=>viewRoom?.shots?[currentVista];
    Rect AngleRect()=>new Rect(Slim?21:35,22,Slim?78:118,48);
    void SwitchAngle(){
        if(Alternative==null)return;
        if(!tripHold)ToggleStill();
        otherAngle=!otherAngle;
        CenterView();
        if(otherAngle)NextVista(0); // 另一个角度先对齐到本镜定格时刻。
        else ShowFrame(visitTime);
    }

    void LoadViewRoom(){
        if(viewRoom!=null)return;
        var data=Resources.Load<TextAsset>("Scape/VistaRoom");
        var bounds=data?JsonUtility.FromJson<ViewRoom>(data.text):null;
        if(bounds?.shots?.Length==map.shots.Length){
            for(int i=0;i<map.shots.Length;i++){
                var lens=map.shots[i];var part=bounds.shots[i];
                bool ok=part!=null&&part.name==lens.name&&part.rangeMm?.Length==map.Length(lens)
                    &&part.path?.Length==lens.path.Length&&part.eye?.Length==3&&part.aim?.Length==3
                    &&part.roomMm>0&&part.roomMm<=3800&&part.lens>=16&&part.lens<=120;
                for(int j=0;ok&&j<lens.path.Length;j++)ok&=Mathf.Abs(part.path[j]-lens.path[j])<.00001f;
                if(!ok){bounds=null;break;}
            }
        }else bounds=null;
        viewRoom=bounds??new ViewRoom();
        if(viewRoom.shots==null)Debug.LogWarning("[游山] 移机范围与镜头不符，只允许原位环顾。请重算游山净空。");
    }
    void CenterView(){
        ClearDolly();
        tripLook=Vector2.zero;tripZoom=1;returnTime=0;
    }
    void ClearDolly(){
        trackDragging=false;vistaFinger=0;shift=returnShift=Vector3.zero;stickDelta=Vector2.zero;
    }
    // 近点到三角面的距离随自身位移至多减少同样的长度。帧间扣掉位移，
    // 比直接插值两端半径保守，镜头拉到最广时仍为近裁剪面留有余量。
    float RadiusAt(Vista view,Vector3 origin,float cursor,int length){
        if(viewRoom?.shots==null)return 0;
        var track=viewRoom.shots[currentVista].rangeMm;
        int k=Mathf.Clamp(Mathf.RoundToInt(cursor),0,length-1);
        float t=k/(length-1f),u=.48f*t+.52f*t*t*(3-2*t);
        float r=track[k]*.001f-Vector3.Distance(origin,view.Sample(view.path,u));
        if(otherAngle)r=Alternative.roomMm*.001f;
        if(!hills){
            foreach(var person in crowd){
                Vector3 p=person.root.position;
                bool umbrella=person.trade==Traveller.Trade.Umbrella;
                p.y=Mathf.Clamp(origin.y,p.y,p.y+(umbrella?2.42f:1.94f));
                r=Mathf.Min(r,Vector3.Distance(origin,p)-(umbrella?1.2f:person.trade==Traveller.Trade.Carry?1.09f:.64f));
            }
        }
        return Mathf.Max(0,r);
    }
    Vector3 ConstrainEye(Vista view,Vector3 at,float cursor,int count){
        floorRadius=RadiusAt(view,at,cursor,count);
        shift=Vector3.ClampMagnitude(shift,floorRadius);
        return at+shift;
    }
    void MoveView(Vector3 direction,float dt){
        // 前进与横移平行于地面，以免看着飞瀑往前走时突然坠落。
        var forward=eye.transform.forward;forward.y=0;forward.Normalize();
        var right=Vector3.Cross(Vector3.up,forward);
        Vector3 delta=direction.x*right+direction.y*Vector3.up+direction.z*forward;
        float rate=Mathf.Lerp(.58f,2.72f,Mathf.Clamp01(floorRadius/3.8f))/Mathf.Sqrt(tripZoom);
        shift+=Vector3.ClampMagnitude(delta,1)*rate*dt;
    }
    float SpanSeconds=> (map.Length(map.shots[currentVista])-1f)/map.rate;
    float ShotStart{
        get{
            int start=0;
            for(int i=0;i<currentVista;i++)start+=map.Length(map.shots[i]);
            return start/(float)map.rate;
        }
    }
    float TrackFraction=>Mathf.Clamp01((visitTime-ShotStart)/SpanSeconds);
    void Scrub(float fraction){
        float t=ShotStart+Mathf.Clamp01(fraction)*SpanSeconds;
        if(t<BellTime)tripSound=false;
        visitTime=t;
    }
    Rect ViewTrack(){
        float w=Mathf.Min(W-54,touch?407:499);
        return new Rect((W-w)*.5f,touch?76:H-137,w,touch?46:28);
    }
    void SeekOnTrack(float x){
        var r=ViewTrack();
        Scrub((x-r.x)/r.width);
    }
    Rect LiftButton(int i)=>new Rect(W-91,Mathf.Min(H*.5f-84,H-348)+i*60,59,49);
    void DollyKeys(Keyboard kb,Mouse mouse,float dt){
        if(kb!=null){
            if(kb.rKey.wasPressedThisFrame){CenterView();return;}
            float axis=(kb.upArrowKey.isPressed?1:0)-(kb.downArrowKey.isPressed?1:0);
            if(axis!=0)Scrub(TrackFraction+axis*dt/SpanSeconds);
            MoveView(new Vector3((kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0),
                (kb.eKey.isPressed?1:0)-(kb.qKey.isPressed?1:0),
                (kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0)),dt);
        }
        if(mouse==null||touch)return;
        Vector2 p=Logical(mouse.position.ReadValue());
        if(mouse.leftButton.wasPressedThisFrame)trackDragging=!tripClean&&ViewTrack().Contains(p);
        if(!mouse.leftButton.isPressed)trackDragging=false;
        else if(trackDragging)SeekOnTrack(p.x);
        else PanVista(mouse.delta.ReadValue()*(.124f/Unit/tripZoom));
        tripZoom=Mathf.Clamp(tripZoom*Mathf.Exp(Mathf.Clamp(mouse.scroll.ReadValue().y*.0014f,-.32f,.32f)),.73f,3.5f);
    }
    bool DollyTouch(Vector2 p,bool pressed,float dt){
        if(pressed){
            vistaFinger=0;
            if(!tripClean){
                if(ViewTrack().Contains(p))vistaFinger=1;
                for(int i=0;i<3;i++)if(LiftButton(i).Contains(p))vistaFinger=2+i;
            }
            if(vistaFinger==0&&p.x<W*.39f&&p.y>H*.23f){
                vistaFinger=5;stickOrigin=p;stickDelta=Vector2.zero;
            }
        }
        switch(vistaFinger){
            case 1:SeekOnTrack(p.x);break;
            case 2:MoveView(Vector3.up,dt);break;
            case 3:MoveView(Vector3.down,dt);break;
            case 4:CenterView();vistaFinger=4;break;
            case 5:
                stickDelta=Vector2.ClampMagnitude(p-stickOrigin,51);
                MoveView(new Vector3(stickDelta.x,0,-stickDelta.y)/51f,dt);break;
            default:return false;
        }
        return true;
    }
    void DrawDolly(){
        string name=(otherAngle?alternateNames:shotNames)[currentVista];
        float w=art.lettering[name].width*.383f;
        RectInk(new Rect(W*.5f-w*.5f-59,9,w+118,77),Alpha(Night,.75f),shadowInk);
        Word(name,W*.5f,46,w,Paper);
        if(Alternative!=null){
            var r=AngleRect();
            RectInk(r,Alpha(Night,.72f));
            Line(r.x+8,r.yMax-2,r.width-16,1,Alpha(Coin,.64f));
            bool key=!touch&&!Slim;
            Word(otherAngle?(key?"VistaHomeKey":"VistaHome"):(key?"VistaOtherKey":"VistaOther"),
                r.center.x,r.center.y,key?88:58,Coin);
        }
        var line=ViewTrack();
        float cy=line.center.y;
        if(!touch){
            RectInk(new Rect(W*.5f-403,H-165,806,169),Alpha(Night,.9f),shadowInk);
            Word(otherAngle?"VistaTime":"VistaMove",W*.5f,H-85,Mathf.Min(W-60,435),Coin);
            Word("EchoFrame",W*.5f,H-51,Mathf.Min(W-51,523),Paper);
        }else{
            RectInk(new Rect(line.x-30,cy-25,line.width+60,50),Alpha(Night,.65f),shadowInk);
            for(int i=0;i<3;i++){
                var r=LiftButton(i);
                RectInk(r,Alpha(Night,.74f));
                Word(i==0?"VistaUp":i==1?"VistaDown":"VistaReset",r.center.x,r.center.y,i==2?41:28,Paper);
            }
            if(vistaFinger==5){
                RectInk(new Rect(stickOrigin.x-61,stickOrigin.y-61,122,122),Alpha(Night,.57f),circle);
                var dot=stickOrigin+stickDelta;
                RectInk(new Rect(dot.x-20,dot.y-20,40,40),Alpha(Paper,.77f),circle);
            }
        }
        Line(line.x,cy-1,line.width,2,Alpha(Paper,.46f));
        float progress=line.width*TrackFraction;
        Line(line.x,cy-1,progress,2,Coin);
        Gem(line.x+progress,cy,10,Coin);
    }
}
