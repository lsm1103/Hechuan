using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class FerryWalk
{
    sealed class Trail{
        public readonly Vector3[] point;
        readonly float[] widths,arcs;
        Vector2[] edge;
        float edgeScale;
        public float end=>arcs[arcs.Length-1];
        public Trail(BinaryReader file){
            int n=file.ReadInt32();
            point=new Vector3[n];widths=new float[n];arcs=new float[n];
            for(int i=0;i<n;i++){
                point[i]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
                widths[i]=file.ReadSingle();
                if(i>0)arcs[i]=arcs[i-1]+Vector2.Distance(Flat(point[i]),Flat(point[i-1]));
            }
        }
        public struct Footprint{
            public Vector3 at;
            public float offset,arc,radius;
            public Vector2 Clamp(Vector2 p)=>Flat(at)+Vector2.ClampMagnitude(p-Flat(at),radius);
        }
        public void ReadEdges(BinaryReader r){
            int n=r.ReadInt32();
            float step=r.ReadSingle(), span=r.ReadSingle();
            if(n<2||n>50000||!(Mathf.Abs(span-end)<.015f&&Mathf.Abs(step*(n-1)-span)<.002f))
                throw new InvalidDataException("路缘与山径长度不一致，请重新测量山径");
            edge=new Vector2[n];
            edgeScale=(n-1)/end;
            for(int i=0;i<n;i++){
                float left=r.ReadSingle(),right=r.ReadSingle();
                if(!(left>0&&left<=4&&right>0&&right<=4))throw new InvalidDataException("山径半宽读取失败");
                edge[i]=new Vector2(left,right);
            }
        }
        public Footprint Project(Vector2 p){
            Footprint result=default;
            float best=1e16f;
            bool right=false;
            for(int j=1;j<point.Length;j++){
                var a=Flat(point[j-1]);var b=Flat(point[j]);
                if(p.y>b.y+7||p.y<a.y-7){
                    if(j>1&&j<point.Length-1)continue;
                }
                var ab=b-a;
                float f=Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(.00001f,ab.sqrMagnitude));
                float d=(p-(a+ab*f)).sqrMagnitude;
                if(d>=best)continue;
                best=d;
                right=(p.x-a.x)*ab.y>(p.y-a.y)*ab.x;
                result.at=Vector3.Lerp(point[j-1],point[j],f);
                result.radius=Mathf.Lerp(widths[j-1],widths[j],f)-.509f;
                result.arc=Mathf.Lerp(arcs[j-1],arcs[j],f);
            }
            // 每次只查一次与脚下里程对应的横截面。靠近摊位时，另一侧仍可自由通行。
            float u=result.arc*edgeScale;
            int lo=Mathf.Clamp((int)u,0,edge.Length-2);
            Vector2 bound=Vector2.Lerp(edge[lo],edge[lo+1],u-lo);
            result.radius=Mathf.Min(result.radius,right?bound.y:bound.x);
            result.offset=Mathf.Sqrt(best);return result;
        }
        public Vector3 Spot(float arc){
            int i=Array.BinarySearch(arcs,arc);if(i>=0)return point[i];
            i=Mathf.Clamp(~i,1,arcs.Length-1);
            return Vector3.Lerp(point[i-1],point[i],Mathf.InverseLerp(arcs[i-1],arcs[i],arc));
        }
    }

    Trail mainPath,plankPath;
    Trail.Footprint ProjectLand(Vector2 p,out bool plank){
        var a=mainPath.Project(p);
        if(p.y<53||p.y>83){plank=false;return a;}
        var b=plankPath.Project(p);
        plank=b.offset<a.offset;return plank?b:a;
    }
    float Tread(Vector3 p){
        if(!hills)return SaltHeight(Flat(p));
        if(InShelter(Flat(p)))return RestHeight(Flat(p))+.014f;
        return ProjectLand(Flat(p),out _).at.y+.014f;
    }
    Vector2 LimitPath(Vector2 p){
        var a=mainPath.Project(p);var q=a.Clamp(p);
        if(p.y>53&&p.y<83){
            var b=plankPath.Project(p);var next=b.Clamp(p);
            if((next-p).sqrMagnitude<(q-p).sqrMagnitude)q=next;
            // 桥与侧亭共享一段敞开的边，按离玩家最近的可走面限位。
            if(p.x<6.42f&&p.y>71.77f&&p.y<76.18f){
                var sit=WoodenStop(p);
                if((sit-p).sqrMagnitude<(q-p).sqrMagnitude)q=sit;
            }
        }
        // 两端的观景台都有木栏，止步位置留出一只脚。
        q.y=Mathf.Clamp(q.y,-4.628f,mainPath.point[mainPath.point.Length-1].z+.107f);
        if(q.x<13&&q.y>79.98f)q.y=79.98f;
        return q;
    }
    bool hills;
    bool branch,downhill,faceFalls;
    float mark;
    bool OnTrestle=>hills&&player.root.position.z>58.3f&&player.root.position.x<18.81f;
    bool Panorama=>hills&&player.root.position.z>78.9f&&OnTrestle;
    bool AtPass=>hills&&player.root.position.z>mainPath.point[mainPath.point.Length-1].z-.896f;
    bool AtFork=>hills&&player.root.position.z>52.31f&&player.root.position.z<59.53f&&!OnTrestle;
    bool LookingAtBridge=>Mathf.DeltaAngle(0,yaw)<-12;
    void ChooseSlope(){
        faceFalls=false;
        var p=Flat(player.root.position);
        ProjectLand(p,out branch);
        downhill=AtPass||Panorama||AtRest||p.y>92&&Returning;
        if(AtFork)branch=LookingAtBridge;
        mark=(branch?plankPath:mainPath).Project(p).arc;
    }
    Vector3 Climb(Vector2 here){
        var trail=branch?plankPath:mainPath;
        if(branch&&here.x<4.89f&&InShelter(here))
            return World((new Vector2(5.4f,74.03f)-here).normalized);
        float at=trail.Project(here).arc;
        mark=downhill?Mathf.Min(at,mark):Mathf.Max(at,mark);
        bool home=downhill&&!branch;
        float dest=downhill?(branch?0:mainPath.Project(RidgeStart).arc):trail.end;
        float remaining=home?Vector2.Distance(here,RidgeStart):Mathf.Abs(mark-dest);
        if(remaining<.2f){
            faceFalls=branch&&!downhill;
            autoWalk=false;
            return Vector3.zero;
        }
        var q=trail.Spot(Mathf.MoveTowards(mark,dest,.844f));
        Vector2 goal=Flat(q);
        if(home)goal=Vector2.Lerp(goal,RidgeStart,1-E(.68f,4.92f,remaining));
        return World((goal-here).normalized);
    }
    // 只在初始跟随视角并且只推正前方时沿弯道辅助转向。任何拖动或横向输入都把方向交回给玩家。
    // 从岔路横向走上木桥后，以离脚最近的路为准，不再强行拉回主路。
    Vector3 ForwardOnSlope(float dt,Vector2 here,Vector3 raw,float throttle,bool run){
        if(InShelter(here)&&here.x<4.89f)return raw;
        var found=ProjectLand(here,out var onBridge);
        var trail=onBridge?plankPath:mainPath;
        var front=Flat(trail.Spot(found.arc+.912f)-trail.Spot(found.arc-.908f));
        if(front.sqrMagnitude<.0001f)return raw;
        front.Normalize();
        float sign=Vector2.Dot(Flat(raw).normalized,front);
        if(Mathf.Abs(sign)<.155f)return raw;
        bool reverse=sign<0;
        float dir=reverse?-1:1;
        float lookAhead=run?1.796f:1.329f;
        var course=Flat(trail.Spot(found.arc+lookAhead*dir)-found.at);
        if(course.sqrMagnitude<.026f)return raw;
        // 只要没靠近路边就保留行人的横向位置，两侧可以自由观察。
        var side=Flat(found.at)-here;
        float k=E(found.radius*.336f,found.radius*.922f,found.offset);
        var move=(course+side*(k*.714f)).normalized;
        GuideRidge(dt,here,onBridge,reverse,found.arc);
        return World(move)*throttle;
    }
    void GuideRidge(float dt,Vector2 here,bool branch,bool downhill,float mark){
        var trail=branch?plankPath:mainPath;
        float dir=downhill?-1:1;
        Vector3 ahead=trail.Spot(mark+dir*6.71f)-trail.Spot(mark-dir*1.49f);
        float want=Mathf.Atan2(ahead.x,ahead.z)*Mathf.Rad2Deg;
        float tilt=6.7f-Mathf.Clamp(ahead.y*2.3f,-7.14f,10.16f);
        if(!downhill){
            if(!branch){
                want=Mathf.LerpAngle(HomeYaw,want,E(RidgeStart.y+.58f,6,here.y));
                want=Mathf.LerpAngle(want,-2.291f,E(43,48,here.y)*(1-E(54.5f,58.94f,here.y)));
                tilt=Mathf.Lerp(HomeTilt,tilt,E(RidgeStart.y+.58f,6,here.y));
                tilt=Mathf.Lerp(tilt,1.41f,E(44,50,here.y)*(1-E(54,59,here.y)));
                // 暗河转弯后保留视野上方的光口，登台时逐渐抬头看钟。
                float reveal=E(113.8f,123.4f,here.y);
                float bellYaw=Mathf.Atan2(30.16f-here.x,144.05f-here.y)*Mathf.Rad2Deg;
                want=Mathf.LerpAngle(want,bellYaw,reveal);
                tilt=Mathf.Lerp(tilt,Mathf.Lerp(-3.75f,-10.6f,E(125,140,here.y)),reveal);
            }else{
                want=Mathf.LerpAngle(want,-27,E(72,79,here.y));
                tilt=Mathf.Lerp(tilt,-5.22f,E(72,79,here.y));
            }
        }
        yaw=Mathf.MoveTowardsAngle(yaw,Mathf.LerpAngle(yaw,want,Damp(2.91f,dt)),dt*91.2f);
        pitch=Mathf.MoveTowards(pitch,Mathf.Lerp(pitch,tilt,Damp(2.7f,dt)),dt*41.3f);
    }
    sealed class SetPiece{
        public Transform root;
        public Vector4[] lamps;
        public Vector3 position,angles;
        public float look,tilt,zoom,walking;
        public bool visited,manual;
    }
    readonly SetPiece mount=new SetPiece(),town=new SetPiece();
    void BuildStage(bool isRidge){
        var scene=gameObject.scene;
        var part=isRidge?mount:town;
        if(!part.root){
            part.root=new GameObject(isRidge?"初见狮驼岭":"禾川夜渡").transform;
            var keep=new HashSet<GameObject>(scene.GetRootGameObjects());
            if(isRidge){
                var data=WharfAssets.LocalData("Paths");
                using(var r=new BinaryReader(new MemoryStream(data))){
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="LR01")throw new InvalidDataException("山径信息损坏");
                    mainPath=new Trail(r);plankPath=new Trail(r);
                }
                using(var r=new BinaryReader(new MemoryStream(WharfAssets.LocalData("Edges")))){
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="EG01")
                        throw new InvalidDataException("路缘标记损坏");
                    mainPath.ReadEdges(r);plankPath.ReadEdges(r);
                    if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("路缘长度有误");
                }
                art.Build("Ridge",part.root);
                BuildSpring(part.root);
                LowCloud(true);
                Halo(art.lamps,null,false);
                Debug.Log($"[山口] 已载入两条山径，长 {mainPath.end:F1} 米及 {plankPath.end:F1} 米。");
            }else BuildFerry();
            part.lamps=art.lamps;
            foreach(var obj in scene.GetRootGameObjects())if(!keep.Contains(obj))obj.transform.SetParent(part.root,true);
        }
        art.lamps=part.lamps;
        hills=isRidge;
        if(!hills)SpringDepth(false);
        part.root.gameObject.SetActive(true);
        SetDaylight();
    }
    void SetDaylight(){
        Shader.SetGlobalFloat("_HighPass",hills?1:0);
        var dir=(hills?new Vector3(-.71f,.58f,.687f):new Vector3(.371f,.566f,.818f)).normalized;
        RenderSettings.sun.transform.rotation=Quaternion.LookRotation(-dir);
        RenderSettings.sun.color=new Color(.965f,.967f,1);
        Shader.SetGlobalVector("_SunDir",dir);
        Shader.SetGlobalVector("_Horizon",hills?new Vector4(.397f,.474f,.589f,1):new Vector4(.238f,.312f,.37f,1));
        Shader.SetGlobalVector("_Dust",new Vector4(.599f,.55f,.535f,1));
    }
    void ChangeScene(bool toRidge,bool reset=false){
        if(act!=Act.Street&&act!=Act.End)return;
        var old=hills?mount:town;
        old.visited=act==Act.Street;
        old.position=player.root.position-Vector3.up*airHeight;old.angles=player.root.eulerAngles;
        old.look=yaw;old.tilt=pitch;old.zoom=desiredRange;old.walking=walkTime;
        old.manual=manualLook>0;
        old.root.gameObject.SetActive(false);
        bool desk=asked;
        var chosen=toRidge?mount:town;
        BuildStage(toRidge);
        Restart();
        if(chosen.visited&&!reset){
            player.root.SetPositionAndRotation(chosen.position,Quaternion.Euler(chosen.angles));
            yaw=chosen.look;pitch=chosen.tilt;desiredRange=chosen.zoom;
            walkTime=chosen.walking;wasWalking=walkTime>.03f;
            manualLook=chosen.manual?1:0;
        }
        if(toRidge||chosen.visited&&!reset)asked=desk;
        AnimateWorld(0);Follow(0,true);Lighting(0);
        ResetPointer();
    }
    float curtain;
    bool crossing;
    void Cross(){
        if(crossing||(act!=Act.Street&&act!=Act.End))return;
        StartCoroutine(Travel());
    }
    IEnumerator Travel(){
        crossing=true;
        while(curtain<1){
            float old=curtain;
            curtain=Mathf.MoveTowards(curtain,1,Time.unscaledDeltaTime*5);
            DimSound((1-curtain)/Mathf.Max(.0001f,1-old));
            yield return null;
        }
        yield return null;
        ChangeScene(!hills);
        yield return null;
        while(curtain>0){
            float dt=Time.unscaledDeltaTime;
            curtain=Mathf.MoveTowards(curtain,0,dt*3.7f);
            SoundField(dt);
            yield return null;
        }
        crossing=false;
    }
}
