using UnityEngine;
using UnityEngine.Rendering;

// 四段基础动作加上转头、落脚和双臂的两节骨骼求解。所有坐标以米为单位。
public sealed class Traveller
{
    public readonly Transform root;
    public readonly Transform[] bone;
    public readonly int role;
    public readonly SkinnedMeshRenderer body;
    readonly WharfAssets.Motion idle,walk,run,wave;
    readonly float offset;
    readonly Quaternion armBind,leftRest,rightRest,hipRest,leftLowerRest,rightLowerRest;
    float stride;
    public bool sitting;
    public int posture;
    public enum Trade { None, Tie, Carry, Umbrella, Stall, Talk }
    public Trade trade;
    // 相对根节点的踏面高度差，渡船与石阶各自指定。两侧脚底可以落在不同的石块上。
    public Vector2 soleOffsets=new Vector2(.004f,.004f);
    Trade lastTrade;
    void WorkFingers(){
        if(lastTrade==trade)return;
        lastTrade=trade;
        var mesh=body.sharedMesh;
        for(int index=0;index<mesh.blendShapeCount;index++){
            var grip=mesh.GetBlendShapeName(index);
            bool use=grip=="握伞"&&trade==Trade.Umbrella||grip=="扶担"&&trade==Trade.Carry;
            if(grip=="握伞"||grip=="扶担")body.SetBlendShapeWeight(index,use?100:0);
        }
    }
    public float stepTime=>stride;
    public Vector3 Point(float x,float y,float z)=>root.TransformPoint(new Vector3(x,y,z));
    public Traveller(WharfAssets library,int variant,Transform parent,Vector3 pos,float yaw,float scale=1,float h=1){
        role=variant;
        var data=library.people[variant];
        root=new GameObject(data.mesh.name).transform;
        root.SetParent(parent,false);
        bone=new Transform[library.names.Length];var bind=new Matrix4x4[bone.Length];
        for(int j=0;j<bone.Length;j++){
            var link=new GameObject(library.names[j]).transform;
            link.SetParent(library.parent[j]<0?root:bone[library.parent[j]],false);
            link.SetLocalPositionAndRotation(library.local[j],library.rest[j]);
            bone[j]=link;
            bind[j]=link.worldToLocalMatrix*root.localToWorldMatrix;
        }
        for(int i=0;i<2;i++){
            int foot=i==0?13:22;
            bootRest[i]=Quaternion.Inverse(root.rotation)*bone[foot].rotation;
            toeRest[i]=bone[foot+1].localRotation;
        }
        hipRest=bone[0].rotation;armBind=bone[17].rotation;leftRest=bone[10].rotation;rightRest=bone[19].rotation;
        leftLowerRest=bone[9].rotation;rightLowerRest=bone[18].rotation;
        if(data.mesh.bindposeCount==0)data.mesh.bindposes=bind;
        body=root.gameObject.AddComponent<SkinnedMeshRenderer>();
        body.sharedMesh=data.mesh;body.bones=bone;body.rootBone=bone[0];body.sharedMaterials=data.materials;
        body.updateWhenOffscreen=role<2;
        body.localBounds=new Bounds(Vector3.zero,new Vector3(2.65f,3.8f,2.5f));
        body.lightProbeUsage=LightProbeUsage.Off;body.reflectionProbeUsage=ReflectionProbeUsage.Off;
        root.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));root.localScale=new Vector3(scale,scale*h,scale);
        idle=library.motions["Idle"];walk=library.motions["Walk"];run=library.motions["Run"];wave=library.motions["Wave"];
        offset=role<2?0:Mathf.Repeat(Mathf.Abs(pos.x*7.17f+pos.z*23.63f),5);
    }
    static void Sample(WharfAssets.Motion m,float time,out int a,out int b,out float t){
        float n=Mathf.Repeat(time/m.length,1f)*(m.count-1);
        a=Mathf.Min(m.count-2,(int)n);b=a+1;t=n-a;
    }
    public void Animate(float time,float dt,float speed=0,float look=0,float tilt=0,float lift=0,float show=0,float goodbye=0,float shake=0){
        if(role==0){
            float twitch=Mathf.Max(0,Mathf.Sin(time*2.453f))*.08f+Mathf.Pow(Mathf.Max(0,Mathf.Cos(time*1.924f+.451f)),12)*.57f;
            body.SetBlendShapeWeight(0,Mathf.Clamp01(twitch+.49f*lift)*100);
            body.SetBlendShapeWeight(4,100*Ease(.249f,.367f,lift));
        }
        if(role==1){
            float blink=Mathf.Clamp01(1-Mathf.Abs(Mathf.Repeat(time+1.047f,3.617f)-1.279f)/.115f);
            body.SetBlendShapeWeight(0,blink*100);
            body.SetBlendShapeWeight(1,9+show*91+goodbye*23);
            float syllable=Mathf.Clamp01(show+goodbye)*Mathf.Clamp01(.41f+.44f*Mathf.Sin(time*19.63f)+.19f*Mathf.Sin(time*13.19f));
            body.SetBlendShapeWeight(2,78*syllable);
            body.SetBlendShapeWeight(3,Mathf.Clamp01(show*.66f+goodbye*.404f+.212f*Mathf.Sin(time*4.408f))*100);
        }
        float w=Mathf.SmoothStep(0,1,Mathf.Clamp01(role==0?walkMix:speed*1.54f));
        float fast=role==0?sprintMix:Mathf.InverseLerp(1.93f,3.2f,speed);
        if(role!=0&&speed>.04f)stride+=dt*speed/Mathf.Lerp(1.39f,2.28f,fast);
        Sample(idle,time+offset,out int i,out int j,out float t);
        Sample(walk,stride*walk.length,out int a,out int b,out float r);
        Sample(run,stride*run.length,out int ra,out int rb,out float rt);
        Sample(wave,time+offset,out int f,out int g,out float s);
        Vector3 p=Vector3.Lerp(idle.hips[i],idle.hips[j],t);
        if(w>0)p=Vector3.Lerp(p,Vector3.Lerp(Vector3.Lerp(walk.hips[a],walk.hips[b],r),Vector3.Lerp(run.hips[ra],run.hips[rb],rt),fast),w);
        if(role==0){
            // 动捕原片中的膝髋与本地落点不同，先让身体在换脚前自然下沉，避免伸直的腿硬拉着腰。
            float turn=stride*(2*Mathf.PI);
            float settle=.866f-.029f*Mathf.Cos(2*turn-.047f);
            float jog=.889f-.032f*Mathf.Cos(2*turn-1.43f);
            p.x=p.x*.736f-w*.018f*Mathf.Sin(turn-.28f);
            p.y=Mathf.Lerp(Mathf.Lerp(.896f,p.y,.71f),Mathf.Lerp(settle,jog,fast),w);
        }
        if(role>=2)WorkFingers();
        if(trade==Trade.Carry){
            // 扁担横在两肩之后，膝盖略屈。背包及两根背带从扁担下方通过。
            p.z+=role==3?.086f:.068f;p.y=.859f+.003f*Mathf.Sin(1.735f*time+offset);
        }
        if(role>=2&&!sitting&&speed<=.001f&&trade!=Trade.Carry)
            p.y=Mathf.Min(p.y,.903f+Mathf.Min(soleOffsets.x,soleOffsets.y)/root.localScale.y);
        if(sitting)p.y=.911f;
        bone[0].localPosition=p;
        for(int k=0;k<bone.Length;k++){
            var q=Quaternion.Slerp(idle.joint[i,k],idle.joint[j,k],t);
            if(w>0){
                Quaternion cycle=Quaternion.Slerp(walk.joint[a,k],walk.joint[b,k],r);
                if(fast>0)cycle=Quaternion.Slerp(cycle,Quaternion.Slerp(run.joint[ra,k],run.joint[rb,k],rt),fast);
                q=Quaternion.Slerp(q,cycle,w);
            }
            if(goodbye>0&&k>=16&&k<=19)q=Quaternion.Slerp(q,Quaternion.Slerp(wave.joint[f,k],wave.joint[g,k],s),goodbye);
            bone[k].localRotation=q;
        }
        float glance=role>=2?10*Mathf.Sin(time*.579f+offset*6):2.37f*Mathf.Sin(time*1.346f+offset);
        Turn(3,Vector3.up,look*.22f);
        Turn(5,Vector3.up,look*.78f+glance);
        Turn(5,Vector3.right,tilt);
        // 衣袖、腰旁的挂物和背篓都有体积。动捕原片只含轻装，在解算手腕前给手肘让位。
        if(!sitting){
            for(int side=-1;side<=1;side+=2){
                int upperArm=side<0?8:17;
                float open=role==0&&side>0?(8.4f+7.6f*fast):7.7f;
                Turn(upperArm,Vector3.forward,side*open*(side>0?1-goodbye:1));
            }
        }
        if(role>=2&&!sitting&&speed<=.001f){
            for(int side=-1;side<=1;side+=2){
                int hip=side<0?11:20;
                float y=.08339f+(side<0?soleOffsets.x:soleOffsets.y)/root.localScale.y;
                // 卖鱼棚下、盐号长阶和桥边的站位很窄。让整只草鞋和踏面边沿错开。
                float stance=trade==Trade.Umbrella&&role==7&&side<0?.127f:.143f;
                float ahead=trade==Trade.Carry&&role==3?-.054f:.003f;
                if(role==5&&trade==Trade.None&&root.position.y>3f&&side<0){ahead-=.024f;y-=.007f;}
                Chain(hip,hip+1,hip+2,new Vector3(stance*side,y,ahead),new Vector3(.181f*side,.467f,.35f),1);
                int foot=side>0?1:0;
                bone[hip+2].rotation=root.rotation*bootRest[foot];
                bone[hip+3].localRotation=toeRest[foot];
            }
        }
        if(sitting){
            float rhythm=Mathf.Sin(1.477f*time+offset*4.15f);
            Turn(3,Vector3.right,4+3.1f*(posture%4)+1.5f*rhythm);
            Turn(3,Vector3.forward,posture%3==0?-4:2);
            Turn(5,Vector3.up,posture%2==1?23.4f:-18.2f);
            Turn(5,Vector3.right,posture%3==0?4:posture%3==1?16.3f:-12.48f);
            for(int side=-1;side<=1;side+=2){
                int leg=side<0?11:20,arm=side<0?8:17;
                float step=.406f+.019f*Mathf.Cos(posture*1.46f+side);
                // 长凳顶面高 0.9285 米，船板面高 0.612 米。鞋底平贴甲板，脚踝不再跟着膝盖翻。
                float ankleY=(.616f+Mathf.Max(0,.992f-root.localScale.y)*.028f-root.localPosition.y)/root.localScale.y+.08339f;
                Chain(leg,leg+1,leg+2,new Vector3(side*.151f,ankleY,step),new Vector3(side*.18f,1.012f,.445f),1);
                int foot=side>0?1:0;
                bone[leg+2].rotation=root.rotation*bootRest[foot];
                bone[leg+3].localRotation=toeRest[foot];
                Vector3 knee=root.InverseTransformPoint(bone[leg+1].position);
                // 腕和膝盖共享落点，呼吸留在肩肘，不把手掌从裤面提起来。
                float rest=.1285f-.0047f*side+.028f*(root.localScale.y-.827f);
                // 膝部弯曲角取决于每个船客的腿长与脚掌的摆法。
                switch(posture){
                    case 0:rest+=.0078f;break;
                    case 1:rest+=.0017f;break;
                    case 2:case 7:rest-=.0037f;break;
                    case 3:rest-=.0012f;break;
                    case 4:rest+=.0042f;break;
                    case 5:rest-=.0011f;break;
                }
                var wrist=knee+new Vector3(side*.064f,rest+.0009f*rhythm,-.069f+.013f*side);
                var dir=new Vector3(-side*.461f,-.106f,.92f);
                var palm=Vector3.down;
                if(posture%3==1&&side==1){
                    wrist=new Vector3(.283f,1.279f,.337f);
                    dir=new Vector3(-.784f,.64f,-.06f);
                    palm=Vector3.back;
                }
                Chain(arm,arm+1,arm+2,wrist,new Vector3(side*.497f,1.137f,.097f),1);
                LocalHand(side,dir,palm,1);
            }
        }
        if(trade!=Trade.None)Work(time);
        if(lift>0){
            // 右手先向腰侧取铃再向前提起。左手守在胸前的背带处，避开铃舌。
            float take=Ease(.0f,.235f,lift),up=Ease(.19f,1,lift);
            var hold=Vector3.Lerp(new Vector3(.279f,1.094f,.263f),new Vector3(.166f,1.32f+shake*.053f,.372f+shake*.052f),up);
            hold+=new Vector3(.043f,0,.079f)*Mathf.Sin(up*Mathf.PI)+new Vector3(.032f,.045f,.127f)*Mathf.Sin(take*Mathf.PI);
            Chain(17,18,19,hold,new Vector3(.48f,1.064f,.15f),take);
            LocalHand(1,new Vector3(-1,-.12f+.215f*shake,.153f),new Vector3(0,-.165f,-1),take);
            Chain(8,9,10,new Vector3(-.194f,1.167f,.288f),new Vector3(-.451f,1.013f,.113f),up);
            LocalHand(-1,new Vector3(.69f,.68f,-.193f),Vector3.back,up);
        }
        if(show>0){
            // 先把右袖旋向镜头，再伸左手。接近和退回时手肘向前绕，指节留在布面外。
            float present=Ease(0,.62f,show);
            Chain(17,18,19,new Vector3(.218f,.936f,.21f),new Vector3(.439f,1.16f,.165f),present);
            var outward=new Vector3(.724f,.617f,.31f).normalized;
            var axis=(bone[18].position-bone[17].position).normalized;
            var before=bone[17].rotation*Quaternion.Inverse(armBind)*outward;
            var goal=Vector3.ProjectOnPlane(root.TransformDirection(new Vector3(.407f,.25f,.93f)),axis).normalized;
            var lower=bone[18].rotation;
            bone[17].rotation=Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(before,axis),goal,axis)*present,axis)*bone[17].rotation;
            bone[18].rotation=lower;
            var middle=root.InverseTransformPoint(Vector3.Lerp(bone[17].position,bone[18].position,.45f));
            var normal=root.InverseTransformDirection(bone[17].rotation*Quaternion.Inverse(armBind)*outward).normalized;
            var across=Vector3.ProjectOnPlane(new Vector3(1,.147f,0),normal).normalized;
            float reach=Ease(.224f,1,show);
            var target=middle+normal*(.1413f+.0877f*Mathf.Sin(reach*Mathf.PI))-across*.141f-Vector3.up*.023f;
            Chain(8,9,10,target,new Vector3(-.154f,1.28f,.551f),reach,.184f);
            LocalHand(-1,across-normal*.079f,-normal,Ease(.0f,.74f,reach));
            LocalHand(1,new Vector3(-.11f,-.86f,.41f),Vector3.left,present);
            Turn(5,Vector3.forward,-5*show);
        }
    }
    // 人停下来时，肩上还有重量，手还得守着缆绳、篮筐或伞柄。
    void Work(float time){
        float cycle=Mathf.Sin(time*1.735f+offset);
        void Reach(int side,Vector3 target,Vector3 elbow,Vector3 hand){
            int arm=side<0?8:17;
            Chain(arm,arm+1,arm+2,target,elbow,1);
            LocalHand(side,hand,Vector3.left*side,1);
        }
        void Hold(int side,Vector3 center,Vector3 dir,Vector3 palm,float depth,Vector3 hint){
            int arm=side<0?8:17;
            dir.Normalize();
            palm=Vector3.ProjectOnPlane(palm,dir).normalized;
            // 先用圆心和柄径倒推出腕骨位置，再解肘和前臂。掌心跟着场景中的杆，不随待机呼吸漂动。
            Chain(arm,arm+1,arm+2,center-dir*.077f-palm*depth,hint,1);
            AimHand(side,root.TransformDirection(dir),root.TransformDirection(palm),1);
        }
        switch(trade){
        case Trade.Tie:
            Turn(1,Vector3.right,23+3.1f*cycle);
            Turn(3,Vector3.right,31.5f+4*cycle);
            Turn(5,Vector3.right,10-cycle*3);
            for(int side=-1;side<=1;side+=2)
                Reach(side,new Vector3(.076f*side,.435f+.065f*side*cycle,.609f+side*.06f*cycle),new Vector3(.256f*side,.769f,.411f),new Vector3(-.3f*side,-.642f,.685f));
            break;
        case Trade.Carry:
            Turn(3,Vector3.right,9+cycle*1.1f);
            Turn(5,Vector3.right,8);
            for(int side=-1;side<=1;side+=2){
                bool nearAwning=side>0&&role==3;
                var beam=nearAwning?new Vector3(.271f,1.4293f,-.062f):new Vector3(side*.466f,1.4204f,-.062f);
                float slope=nearAwning?.0337f:.0576f*side;
                Hold(side,beam,new Vector3(.9063f*slope,.9063f,-.4226f),new Vector3(-.4226f*slope,-.4226f,-.9063f),.054f,new Vector3(.37f*side,1.09f,.267f));
            }
            break;
        case Trade.Umbrella:
            var handle=role==6?new Vector3(-.218584f,1.219f,.232599f):new Vector3(-.218313f,1.219f,.231244f);
            Hold(-1,handle,new Vector3(.14f,0,1),Vector3.right,.043f,new Vector3(-.348f,1.061f,-.105f));
            break;
        case Trade.Stall:
            Turn(3,Vector3.right,18+3*cycle);
            Turn(5,Vector3.right,15+cycle*5);
            Reach(1,new Vector3(.131f+.11f*cycle,1.243f,.48f),new Vector3(.431f,1.013f,.139f),new Vector3(-.271f,-.184f,.8f));
            break;
        case Trade.Talk:
            Turn(3,Vector3.up,7*cycle);
            // 老纤夫的右肩外多一层草披，手肘朝斜前方让出空间。
            float room=role==5?.047f:0;
            Reach(1,new Vector3(.182f+room*.57f+.094f*cycle,1.159f+.164f*cycle,.427f+room*.65f),new Vector3(.458f+room,1.022f,.154f+room),new Vector3(-.516f,.246f,.731f));
            break;
        }
    }
    void LocalHand(int side,Vector3 direction,Vector3 inward,float t){
        // 空手照顾手腕的弯曲极限。举铃、撑篙等握持轴由对应道具单独确定。
        if(sitting||trade!=Trade.None||role==0&&side<0){
            int lower=side<0?9:18;
            var axis=root.InverseTransformDirection(bone[lower+1].position-bone[lower].position).normalized;
            direction=Vector3.RotateTowards(axis,direction.normalized,41*Mathf.Deg2Rad,0);
        }
        AimHand(side,root.TransformDirection(direction),root.TransformDirection(inward),t);
    }
    // 从铜圈外缘的下方起绳，留出金属和棉线本身的厚度。
    public Vector3 BeltHook()=>bone[0].TransformPoint(Quaternion.Inverse(hipRest)*new Vector3(.129f,.1122f,.1721f));
    public Vector3 Grip(int side,float along,float across,float depth){
        Vector3 delta=along*new Vector3(side*.2835f,-.6073f,.7422f)
            + across*new Vector3(-.6321f*side,.4637f,.6208f)
            + depth*new Vector3(-.721f*side,-.645f,-.2524f);
        var hand=bone[side<0?10:19];
        return hand.TransformPoint(Quaternion.Inverse(side<0?leftRest:rightRest)*delta);
    }
    void AimHand(int side,Vector3 direction,Vector3 inward,float t){
        Vector3 axis=new Vector3(side*.2835f,-.6073f,.7422f);
        Vector3 palm=new Vector3(-side*.721f,-.645f,-.2524f);
        Quaternion q=Quaternion.LookRotation(direction,inward)*Quaternion.Inverse(Quaternion.LookRotation(axis,palm));
        var hand=bone[side<0?10:19];
        hand.rotation=Quaternion.Slerp(hand.rotation,q*(side<0?leftRest:rightRest),t);
        // 重物扛上肩时，手腕自身不能承担整圈翻转。小臂沿肘腕连线旋转，掌心仍对着原来的位置。
        if(trade==Trade.Carry||trade==Trade.Umbrella||sitting||role==4){
            var lower=bone[side<0?9:18];
            var target=hand.rotation;
            var fore=lower.rotation*Quaternion.Inverse(side<0?leftLowerRest:rightLowerRest);
            var rel=target*Quaternion.Inverse(side<0?leftRest:rightRest)*Quaternion.Inverse(fore);
            Vector3 rollAxis=(hand.position-lower.position).normalized;
            float v=Vector3.Dot(rollAxis,new Vector3(rel.x,rel.y,rel.z));
            float twist=Mathf.DeltaAngle(0,2*Mathf.Rad2Deg*Mathf.Atan2(v,rel.w));
            float roll=twist-Mathf.Clamp(twist,-54,54);
            lower.rotation=Quaternion.AngleAxis(roll,rollAxis)*lower.rotation;
            hand.rotation=target;
        }
    }
    // 桥面有连续的小台阶。左右脚交替停在踏面中间，摆动脚先提踵再向前落下。
    public void CrossSteps(float center,float rise,float heading,float time,float speed){
        float scale=root.localScale.y;
        const float depth=.395f;
        float Surface(float step)=>6.379f-5.11f*Mathf.Pow(Mathf.Abs((step-35.5f)*depth)/14.2f,1.55f);
        float stairs=center/depth+35.5f;
        // 每隔两级回到同一只脚。按踏面位置采样上身，倒看、停驻和直接跳帧都与脚下同步。
        // 折返落在整级，换向时左右脚的相位仍相同。
        this.stride=Mathf.Repeat((heading<0?-.5f:.5f)*stairs+.25f,1);
        Animate(time,0,speed);
        float bodyY=rise+.903f*scale;
        float turn=1-Ease(.0f,1,Mathf.Abs(heading));
        for(int i=0;i<2;i++){
            int hip=i==0?11:20;
            float stride=(stairs-i)*.5f+.25f;
            float from=2*Mathf.Floor(stride)+i;
            float t=Mathf.Clamp01(2*Mathf.Repeat(stride,1)-1);
            float progress=Ease(.113f,.887f,t);
            float shift=from+progress*2;
            float start=Surface(from),end=Surface(from+2),mid=Surface(from+1);
            float peak=Mathf.Max(start,end,mid)+.115f*scale;
            float y=Mathf.Lerp(start,peak,Ease(0,.39f,t));
            y=Mathf.Lerp(y,end,Ease(.61f,1,t));
            // 在折返点将抬脚收回同一块石板上，转过身后再次迈步。
            float target=Mathf.Lerp(shift,Mathf.Round(stairs),turn);
            y=Mathf.Lerp(y,Surface(Mathf.Round(stairs)),turn);
            var place=new Vector3(9.636f+(target-35.5f)*depth,y+.0849f*scale,root.position.z);
            place+=(root.right*(i==0?-.126f:.126f)-root.forward*.052f)*scale;
            if(Mathf.Abs(heading)<1){
                // 转身时两脚都在同一踏面上，按旋转后鞋底的宽度给两侧台阶留空。
                float middle=9.636f+(Mathf.Round(stairs)-35.5f)*depth;
                float limit=.186f-scale*(.146f*Mathf.Abs(root.forward.x)+.074f*Mathf.Abs(root.right.x));
                // 脚踝在鞋底中心偏后 6.6 厘米。转向时按鞋底中心约束，脚尖和后跟才都有余地。
                float soleCenter=place.x+scale*.066f*root.forward.x;
                place.x+=Mathf.Clamp(soleCenter,middle-limit,middle+limit)-soleCenter;
                place.y=Mathf.Max(place.y,Surface(Mathf.Round(stairs))+.0849f*scale);
            }
            ankle[i]=place;
            var dv=place-bone[hip].position;
            float length=.825f*scale;
            float maxRise=Mathf.Sqrt(Mathf.Max(.01f,length*length-dv.x*dv.x-dv.z*dv.z));
            bodyY=Mathf.Min(bodyY,place.y+maxRise-(bone[hip].position.y-bone[0].position.y));
        }
        var hipPos=bone[0].position;hipPos.y=bodyY;bone[0].position=hipPos;
        for(int i=0;i<2;i++){
            int upper=i==0?11:20;
            var hint=new Vector3(i==0?-.167f:.167f,.566f,.633f);
            Chain(upper,upper+1,upper+2,root.InverseTransformPoint(ankle[i]),hint,1);
            bone[upper+2].rotation=root.rotation*bootRest[i];bone[upper+3].localRotation=toeRest[i];
        }
    }
    void Turn(int i,Vector3 axis,float angle){
        bone[i].rotation=Quaternion.AngleAxis(angle,root.TransformDirection(axis))*bone[i].rotation;
    }
    void Chain(int a,int b,int c,Vector3 target,Vector3 hint,float t,float arc=0){
        Transform s=bone[a],m=bone[b],e=bone[c];
        Vector3 goal=Vector3.Lerp(e.position,root.TransformPoint(target),t);
        if(arc>0)goal+=root.TransformVector(Vector3.forward)*(arc*Mathf.Sin(Mathf.PI*t));
        float len1=Vector3.Distance(s.position,m.position),len2=Vector3.Distance(m.position,e.position);
        Vector3 dir=(goal-s.position).normalized;
        float dist=Mathf.Clamp((goal-s.position).magnitude,Mathf.Abs(len1-len2)+.001f,len1+len2-.001f);
        goal=s.position+dir*dist;
        float x=(len1*len1+dist*dist-len2*len2)/(2*dist);
        float y=Mathf.Sqrt(Mathf.Max(0,len1*len1-x*x));
        Vector3 bend=Vector3.ProjectOnPlane(Vector3.Lerp(m.position,root.TransformPoint(hint),t)-s.position,dir).normalized;
        Vector3 elbow=s.position+dir*x+bend*y;
        s.rotation=Quaternion.FromToRotation(m.position-s.position,elbow-s.position)*s.rotation;
        m.rotation=Quaternion.FromToRotation(e.position-m.position,goal-m.position)*m.rotation;
    }
    public void WithBook(Transform book,float time,bool asked){
        float y=1.167f+.013f*Mathf.Sin(time*1.417f)+(asked?.081f:0);
        var tilt=Quaternion.Euler(-17,5,3);
        var center=new Vector3(.014f,y,.357f);
        book.SetPositionAndRotation(root.TransformPoint(center),root.rotation*tilt);
        for(int side=-1;side<=1;side+=2){
            int arm=side<0?8:17;
            Vector3 wrist=center+tilt*new Vector3(.172f*side,-.064f,-.081f);
            Chain(arm,arm+1,arm+2,wrist,new Vector3(.416f*side,1.004f,.086f),1);
            LocalHand(side,tilt*new Vector3(-.397f*side,-.021f,.951f),tilt*Vector3.up,1);
        }
    }
    public void Row(Transform pole,float t,float journey){
        float cycle=journey*Mathf.PI*.609f;
        float moving=Mathf.Clamp01(journey*.816f);
        float scull=Mathf.Sin(cycle)*moving;
        float lower=.062f*Mathf.Cos(cycle)*moving;
        Vector3 pivot=new Vector3(-.003f+scull*.032f,1.293f+lower,.417f+.012f*Mathf.Sin(t*2.016f));
        Quaternion tilt=Quaternion.Euler(-8.3f,0,scull*15.92f-3);
        pole.localScale=new Vector3(.429f,1,.429f);
        pole.SetPositionAndRotation(root.TransformPoint(pivot),root.rotation*tilt);
        for(int side=-1;side<=1;side+=2){
            int arm=side<0?8:17;
            var wrist=pivot+tilt*new Vector3(.0796f*side,side<0?.083f:-.133f,-.0486f);
            Chain(arm,arm+1,arm+2,wrist,new Vector3(.517f*side,1.039f,.056f),1);
            LocalHand(side,tilt*new Vector3(-.49f*side,0,.872f),tilt*(Vector3.left*side),1);
        }
        Turn(5,Vector3.right,13-5*scull);
    }
    // 保留背篓、肩腰的原动捕节奏，双腿依据实走距离排步，接触点锁在石阶上。
    readonly Quaternion[] bootRest=new Quaternion[2],toeRest=new Quaternion[2];
    readonly Vector3[] stancePoint=new Vector3[2];
    readonly Quaternion[] stanceFacing=new Quaternion[2];
    readonly int[] planted={-1,-1};
    readonly Vector3[] ankle=new Vector3[2];
    readonly Quaternion[] shoe=new Quaternion[2];
    float pelvisCorrection,hipRate,incline,walkMix,sprintMix,lastMovement;
    float packSwing,packDrop;
    public void SetDistance(float metres,float dt,float speed,float lift){
        float fast=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.88f,3.36f,speed));
        sprintMix=Mathf.MoveTowards(sprintMix,fast,dt*4.84f);
        float cycle=StrideLength;
        stride+=metres/cycle*(1-.887f*lift);
        lastMovement=metres;
    }
    public void ResetMotion(){
        stride=walkMix=sprintMix=pelvisCorrection=hipRate=incline=lastMovement=packSwing=packDrop=0;
        planted[0]=planted[1]=-1;
    }
    static float Ease(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
    public System.Func<Vector3,float> SampleGround;
    float SoleGround(Vector3 q)=>SampleGround!=null?SampleGround(q):FerryWalk.Stairs(q.z);
    void Footprint(Vector3 q,Vector3 forward,out float ground,out float grade){
        float a=SoleGround(q-forward*.062f),b=SoleGround(q+forward*.164f);
        float rise=b-a;
        // 岩路贴合斜面。碰到垂直阶沿时让鞋放在较高的踏面上。
        float edge=Ease(.099f,.148f,Mathf.Abs(rise));
        grade=Mathf.Atan(rise/.226f)*Mathf.Rad2Deg*(1-edge);
        ground=Mathf.Lerp(a+rise*(.062f/.226f),Mathf.Max(a,b),edge);
    }
    float StrideLength=>Mathf.Lerp(1.355f,2.494f,sprintMix);
    public void Feet(float dt,float speed,float flight,float crouch,float fall,float lean,bool free){
        float k=1-Mathf.Exp(-dt*13.61f);
        walkMix=Mathf.Lerp(walkMix,Mathf.Clamp01(speed*1.68f),k);
        float movement=walkMix;
        float cycle=StrideLength;
        float support=Mathf.Lerp(.559f,.322f,sprintMix);
        float step=cycle*support;
        float scale=root.lossyScale.y;
        float pelvis=0;
        var ahead=root.forward*.57f;
        float ramp=(SoleGround(root.position+ahead)-SoleGround(root.position-ahead))/1.14f;
        incline=Mathf.Lerp(incline,Mathf.Clamp(ramp,-.42f,.42f),dt<=0?1:1-Mathf.Exp(-10*dt));
        float strideBias=Mathf.Lerp(.391f,.36f,sprintMix);
        float center=step*strideBias+incline*Mathf.Lerp(.226f,.163f,sprintMix);
        var hips=bone[0];
        // 带些前倾，双肩随着负重反向转动。跳起时收膝，一脚引领，一脚跟上。
        Turn(2,Vector3.right,3.2f+movement*2.39f+8*crouch+flight*5.9f);
        Turn(3,Vector3.forward,-lean*4.7f);
        Turn(5,Vector3.right,-1.95f-4.7f*crouch);
        float runJump=flight*Mathf.Clamp01(speed*.66f);
        for(int i=0;i<2;i++){
            int side=i==0?-1:1,thigh=i==0?11:20;
            float phase=Mathf.Repeat(stride+.5f*i,1);
            int stepIndex=Mathf.FloorToInt(stride+.5f*i);
            bool contact=phase<support;
            float t=Mathf.Clamp01((phase-support)/(1-support));
            float through=Ease(0,1,t);
            // 支撑脚沿地面反向移动，摆腿在相邻两个落点之间插值。离地与触地瞬间世界速度均为零。
            float z=center+cycle*(through-phase);
            float l=Mathf.Lerp(.092f,.087f,sprintMix)+.005f*Mathf.Cos(phase*6.2832f);
            float lateral=side*Mathf.Lerp(.111f,l,movement);
            Vector3 basePos=root.position+root.rotation*new Vector3(lateral,0,z*movement);
            Quaternion tangent=root.rotation;
            if(contact&&movement>.38f&&flight<.05f&&free&&lastMovement>.00001f){
                if(planted[i]!=stepIndex){
                    stancePoint[i]=basePos;stanceFacing[i]=tangent;planted[i]=stepIndex;
                }
                // 变向时连续地放开原有落点，不在超过阈值时把脚瞬移到新位置。
                Vector3 err=stancePoint[i]-basePos;err.y=0;
                float limit=1-Ease(.065f,.196f,err.magnitude);
                limit*=1-Ease(11,37,Quaternion.Angle(stanceFacing[i],tangent));
                float anchor=Ease(.38f,.92f,movement)*(1-Ease(support-.113f,support,phase))*limit;
                basePos=Vector3.Lerp(basePos,stancePoint[i],anchor);
                tangent=Quaternion.Slerp(tangent,stanceFacing[i],anchor);
            }else planted[i]=-1;
            var forward=tangent*Vector3.forward;
            // 高度始终是世界坐标。仅对起落点的高度差插值，不能把负海拔的山路向世界零点拉。
            float ground,grade,climb=0;
            if(contact){
                Footprint(basePos,forward,out ground,out grade);
            }else{
                var span=forward*(cycle*movement);
                Footprint(basePos-through*span,forward,out float from,out float back);
                Footprint(basePos+(1-through)*span,forward,out float to,out float front);
                climb=to-from;
                float shift=Ease(.0f,1,t+Mathf.Clamp(climb,-.24f,.24f)*t*(1-t)*1.95f);
                ground=from+climb*shift;grade=Mathf.Lerp(back,front,through);
            }
            float toeOff=Mathf.Lerp(29f,43f,sprintMix);
            float strike=Mathf.Lerp(-5.9f,-3.4f,sprintMix);
            float roll=contact?strike*(1-Ease(0,.132f,phase))+toeOff*Ease(support*.633f,support,phase)
                 :Mathf.Lerp(toeOff,strike,Ease(.017f,.706f,t))+12*sprintMix*Mathf.Sin(t*Mathf.PI*2);
            float degree=roll*movement-grade;
            float angle=degree*Mathf.Deg2Rad;
            float pivot=(roll>0?.177f:-.057f)*scale;
            float shoeLift=.0844f*scale;
            float arc=Mathf.Sin(t*Mathf.PI);
            float raise=movement*arc*arc*(Mathf.Lerp(.059f,.227f,sprintMix)+Mathf.Min(.034f,Mathf.Abs(climb)*.079f));
            // 鞋底先绕后跟、再绕前掌滚动。用局部坡度补偿支点高差。
            float pitch=-grade*Mathf.Deg2Rad;
            float y0=ground+shoeLift*Mathf.Cos(angle)+pivot*(Mathf.Sin(angle)-Mathf.Sin(pitch))+raise+.002f;
            var grounded=basePos+forward*(shoeLift*Mathf.Sin(angle)+pivot*(Mathf.Cos(pitch)-Mathf.Cos(angle)));
            grounded.y=y0;
            float bend=side<0?.132f:.238f;
            Vector3 air=Point(side*.102f,.094f+bend+.08f*runJump+.046f*fall,side*(.123f+.124f*runJump)-.032f);
            ankle[i]=Vector3.Lerp(grounded,air,flight);
            var face=Quaternion.Slerp(tangent,root.rotation,flight);
            shoe[i]=face*Quaternion.Euler(Mathf.Lerp(degree,side<0?42:8,flight),-side*.967f,0)*bootRest[i];
            Vector3 gap=ankle[i]-bone[thigh].position;
            float reach=(Vector3.Distance(bone[thigh].position,bone[thigh+1].position)+Vector3.Distance(bone[thigh+1].position,bone[thigh+2].position))*.995f;
            float top=gap.y+Mathf.Sqrt(Mathf.Max(.001f,reach*reach-gap.x*gap.x-gap.z*gap.z));
            pelvis=Mathf.Min(pelvis,top);
        }
        float want=Mathf.Clamp(Mathf.Min(pelvis,-Mathf.Abs(incline)*movement*.13f),-.148f,0)*(1-flight);
        pelvisCorrection=dt<=0?want:Mathf.SmoothDamp(pelvisCorrection,want,ref hipRate,.075f,1.25f,dt);
        hips.position+=Vector3.up*(pelvisCorrection-.127f*crouch+.015f*flight);
        for(int i=0;i<2;i++){
            int thigh=i==0?11:20;
            Chain(thigh,thigh+1,thigh+2,root.InverseTransformPoint(ankle[i]),new Vector3(i==0?-.121f:.121f,.489f,.79f),1);
            bone[thigh+2].rotation=shoe[i];
            bone[thigh+3].localRotation=toeRest[i];
        }
        if(flight+crouch>.001f){
            float swing=Mathf.Clamp01(flight+.77f*crouch);
            Chain(8,9,10,new Vector3(-.413f,.986f+.362f*flight,.482f*flight-.157f*crouch),new Vector3(-.47f,1.034f,-.224f),swing);
            Chain(17,18,19,new Vector3(.432f,.946f+.176f*flight,-.287f*flight-.146f*crouch),new Vector3(.52f,1.141f,-.372f),swing);
        }
        // 背篓摆幅由肩膀和步频带动，起落点迟于身体。落地时重物先向下坠。
        float swingPhase=stride*Mathf.PI*2-.838f;
        packSwing=Mathf.Lerp(packSwing,Mathf.Sin(swingPhase)*movement*.648f-lean*.41f,1-Mathf.Exp(-9.81f*dt));
        float drag=.138f+movement*(.332f+.287f*Mathf.Sin(2*swingPhase))+crouch*.629f+flight*.148f;
        packDrop=Mathf.Lerp(packDrop,drag,1-Mathf.Exp(-13.111f*dt));
        body.SetBlendShapeWeight(1,100*Mathf.Clamp01(packSwing));
        body.SetBlendShapeWeight(2,100*Mathf.Clamp01(-packSwing));
        body.SetBlendShapeWeight(3,100*Mathf.Clamp01(packDrop));
    }
}
