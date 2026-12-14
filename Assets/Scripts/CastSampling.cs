#if UNITY_EDITOR
using UnityEngine;
using System;
using System.IO;
using System.Linq;

// 编辑器复核使用正式动作。只记录局部蒙皮矩阵与道具，不改场景文件。
public sealed partial class FerryWalk {
    public static void SampleCast() {
        var args=Environment.GetCommandLineArgs();
        var output=Path.GetFullPath(args[Array.IndexOf(args,"-castOutput")+1]);
        Directory.CreateDirectory(output);
        var host = new GameObject("动作采样");
        host.SetActive(false);
        var stage=host.AddComponent<FerryWalk>();
        stage.art=new WharfAssets();
        stage.player=new Traveller(stage.art,0,host.transform,Vector3.zero,0,.956f);
        stage.player.SampleGround=_=>0;
        stage.Bell();
        var refProp=stage.art.Build("Props");
        void SaveProp(Transform parent,string name){
            using var dump=new BinaryWriter(File.Create(Path.Combine(output,name+".prop")));
            var objects=parent.GetComponentsInChildren<MeshFilter>(true).Where(o=>parent!=stage.bell||o.transform!=stage.tongue).ToArray();
            dump.Write(objects.Length);
            foreach(var o in objects){
                var mat=parent.worldToLocalMatrix*o.transform.localToWorldMatrix;
                var mesh=o.sharedMesh;var indices=mesh.triangles;
                dump.Write(mesh.vertexCount);dump.Write(indices.Length);
                foreach(Vector3 p in mesh.vertices){
                    var q=mat.MultiplyPoint3x4(p);
                    dump.Write(q.x);dump.Write(q.y);dump.Write(q.z);
                }
                foreach(int k in indices)dump.Write(k);
            }
        }
        SaveProp(stage.bell,"铜铃");
        SaveProp(stage.tongue,"铃舌");
        SaveProp(stage.cords[0],"棉绳");
        SaveProp(refProp.Find("修堤工钱册"),"工钱册");
        SaveProp(refProp.Find("竹篙"),"竹篙");
        void Capture(Traveller who, string name, int length, Action<int,float> pose,Transform prop=null,int rate=30){
            string file=Path.Combine(output,name+(rate==30?".bin":".dense"));
            using var f=new BinaryWriter(File.Create(file));
            using var extra=prop==stage.bell?new BinaryWriter(File.Create(file+".cord")):null;
            using var route=(name=="蓝补丁"||name=="挥手"||name.StartsWith("过桥"))&&rate==30?new BinaryWriter(File.Create(file+".route")):null;
            var mesh=who.body.sharedMesh;
            f.Write(who.role);f.Write(length);f.Write(who.bone.Length);f.Write(mesh.blendShapeCount);
            var bind=mesh.bindposes;
            if(mesh.blendShapeCount>0){
                using var d=new BinaryWriter(File.Create(Path.Combine(output,mesh.name+".delta")));
                var delta=new Vector3[mesh.vertexCount];
                d.Write(mesh.blendShapeCount);
                for(int k=0;k<mesh.blendShapeCount;k++){
                    mesh.GetBlendShapeFrameVertices(k,0,delta,null,null);
                    d.Write(delta.Count(v=>v.sqrMagnitude>1e-16f));
                    for(int p=0;p<delta.Length;p++){
                        Vector3 v=delta[p];
                        if(v.sqrMagnitude<=1e-16f)continue;
                        d.Write(p);d.Write(v.x);d.Write(v.y);d.Write(v.z);
                    }
                }
            }
            void WriteMatrix(Matrix4x4 m,BinaryWriter stream=null){
                for(int r=0;r<3;r++)for(int c=0;c<4;c++)(stream??f).Write(m[r,c]);
            }
            if(rate==30 && who.role!=0){
                using var origin=new BinaryWriter(File.Create(file+".space"));
                WriteMatrix(who.root.worldToLocalMatrix*(who.root.parent==stage.ferry?stage.ferry.localToWorldMatrix:Matrix4x4.identity),origin);
            }
            for(int j=0;j<length;j++){
                pose(j,j/(float)rate);
                var local=who.root.worldToLocalMatrix;
                if(route!=null)WriteMatrix(local*(who.root.parent==stage.ferry?stage.ferry.localToWorldMatrix:Matrix4x4.identity),route);
                foreach(var b in who.bone.Select((tr,i)=>local*tr.localToWorldMatrix*bind[i]))WriteMatrix(b);
                WriteMatrix(prop ? local*prop.localToWorldMatrix : Matrix4x4.identity);
                if(extra!=null){
                    WriteMatrix(local*stage.cords[0].localToWorldMatrix,extra);
                    WriteMatrix(local*stage.cords[1].localToWorldMatrix,extra);
                    WriteMatrix(local*stage.tongue.localToWorldMatrix,extra);
                }
                for(int k=0;k<mesh.blendShapeCount;k++)f.Write(who.body.GetBlendShapeWeight(k)/100f);
            }
            Debug.Log($"[动作采样] {name} {length} 帧");
        }
        var hero=stage.player;
        const float dt=1f/30;
        void Ring(int rate){
        Capture(hero,"举铃",84*rate/30,(j,t)=>{
            float a=t-.2f;
            float lift=E(.048f,.714f,a)*(1-E(1.39f,2.17f,a));
            float shake=Mathf.Sin((a-.815f)*20.246f)*E(.423f,.825f,a)*(1-E(.9f,1.785f,a));
            hero.Animate(t+19,1f/rate,0,0,1+14*lift,lift,0,0,shake);
            hero.Feet(1f/rate,0,0,0,0,0,false);
            stage.FollowBell(lift,shake);
        },stage.bell,rate);
        }
        Ring(30);
        Capture(hero,"步行与起跳",222,(j,t)=>{
            float speed=stage.speed=E(.1f,.6f,t)*(1.45f+2.1f*E(2.5f,3,t))*(1-E(6.7f,7.15f,t));
            hero.root.position+=Vector3.forward*speed*dt;
            hero.SetDistance(speed*dt,dt,speed,0);
            float air=E(4.82f,5.17f,t)*(1-E(5.49f,5.8f,t));
            float press=E(5.64f,5.82f,t)*(1-E(5.82f,6.04f,t));
            hero.Animate(t,dt,speed,20*Mathf.Sin(3*t),1);
            hero.Feet(dt,speed,air,press,air*E(5.25f,5.6f,t),.48f*Mathf.Sin(3*t),true);
            stage.FollowBell(0,0);
        },stage.bell);
        Traveller New(int role,float scale=1,float h=1)=>new Traveller(stage.art,role,host.transform,Vector3.zero,0,scale,h);
        stage.ferry=new GameObject("复核运行站位").transform;
        stage.ferry.SetParent(host.transform,false);stage.ferry.position=Moored;
        stage.PlacePeople();
        var ah=stage.heng;
        Capture(ah,"蓝补丁",213,(j,t)=>{
            float show=E(1.303f,2.382f,t)*(1-E(5.213f,6.607f,t));
            ah.root.localRotation=Quaternion.Euler(0,Mathf.Lerp(-165,-103,E(.41f,1.681f,t))-show*13,0);
            ah.Animate(t+16,dt,0,E(.41f,1.681f,t)*9.41f+show*13.461f,Mathf.Sin((t+16)*2.93f)*1.48f+show*(18.67f*(1-E(3.069f,4.16f,t))-2.26f),0,show);
        });
        Capture(ah,"挥手",135,(j,t)=>{
            ah.root.localRotation=Quaternion.Euler(0,-103-69*E(.36f,4.381f,1.75f+t),0);
            ah.Animate(t+24,dt,0,0,1,0,0,E(0,1,t)*(1-E(3,4,t)));
        });
        var sailor=stage.onDeck[8];var pole=refProp.Find("竹篙");
        Capture(sailor,"撑篙",150,(j,t)=>{sailor.Animate(t+26,dt);sailor.Row(pole,t+26,t);},pole);
        var clerk=stage.clerk;var book=refProp.Find("修堤工钱册");
        Capture(clerk,"核账",99,(j,t)=>{clerk.Animate(t,dt,0,j>45?5:0,j>45?-2:18);clerk.WithBook(book,t,j>45);},book);
        for(int i=0;i<8;i++){
            var guest=stage.onDeck[i];
            Capture(guest,"船客"+(i+1),193,(j,t)=>guest.Animate(t,dt));
        }
        // 取试玩中真实的变体与位置。另存人和环境的变换关系，用于比对扁担与伞把。
        void Task(int role,Traveller.Trade job,string title){
            var actor=stage.crowd.Single(a=>a.role==role&&a.trade==job);
            Capture(actor,title,111,(j,t)=>actor.Animate(t,dt));
        }
        Task(2,Traveller.Trade.Tie,"系缆");
        Task(3,Traveller.Trade.Carry,"挑担甲");
        Task(7,Traveller.Trade.Carry,"挑担乙");
        Task(6,Traveller.Trade.Umbrella,"撑伞甲");
        Task(7,Traveller.Trade.Umbrella,"撑伞乙");
        Task(3,Traveller.Trade.Stall,"摆摊甲");
        Task(7,Traveller.Trade.Stall,"摆摊乙");
        Task(6,Traveller.Trade.Stall,"摆摊丙");
        Task(5,Traveller.Trade.Talk,"交谈甲");
        Task(6,Traveller.Trade.Talk,"交谈乙");
        Task(7,Traveller.Trade.Talk,"交谈丙");
        int standing=0;
        for(int i=0;i<stage.crowd.Count-2;i++){
            var person=stage.crowd[i];
            if(person.trade!=Traveller.Trade.None)continue;
            Capture(person,"街客"+(++standing),97,(j,t)=>person.Animate(t,dt));
        }
        for(int i=0;i<2;i++){
            var person=stage.crowd[stage.crowd.Count-2+i];
            Capture(person,"过桥"+(i+1),args.Contains("-wholeBridge")?1440:96,(j,t)=>WalkBridge(person,i,t,dt));
        }
        // 以单独的角色再做四倍时间采样，核对取铃、松手和扯袖过渡。
        hero=stage.player=New(0,.956f);
        hero.SampleGround=_=>0;
        stage.speed=0;
        Ring(120);
        var second=New(1,1.025f);
        Capture(second,"蓝补丁",213*4,(j,t)=>{
            float show=E(1.303f,2.382f,t)*(1-E(5.213f,6.607f,t));
            second.Animate(t+16,1f/120,0,E(.41f,1.681f,t)*9.41f+show*13.461f,Mathf.Sin((t+16)*2.93f)*1.48f+show*(18.67f*(1-E(3.069f,4.16f,t))-2.26f),0,show);
        },null,120);
        foreach(var t in stage.cords)DestroyImmediate(t.gameObject);
        DestroyImmediate(stage.bell.gameObject);
        DestroyImmediate(refProp.gameObject);
        foreach(var a in stage.crowd)DestroyImmediate(a.root.gameObject);
        DestroyImmediate(stage.clerk.root.gameObject);
        DestroyImmediate(host);
    }
}
#endif
