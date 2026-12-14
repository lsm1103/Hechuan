using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class FerryWalk
{
    // 远处飞沫用八面体，近处的瀑脚和水轮用二十面体。重力与初速度决定飞行时间。
    void ScatterWater(bool alpine){
        var mat=new Material(WharfAssets.LoadShader("Flecks"));
        var random=new System.Random(alpine?26381:71085);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        Vector3[] shape={Vector3.up,Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.down};
        int[] faces={0,2,1,0,3,2,0,4,3,0,1,4,5,1,2,5,2,3,5,3,4,5,4,1};
        var sphere=new Vector3[12];
        sphere[0]=Vector3.up;sphere[11]=Vector3.down;
        var hull=new int[60];
        for(int j=0;j<10;j++){
            float angle=Mathf.PI*j*.2f;
            sphere[j+1]=new Vector3(2*Mathf.Cos(angle),j%2==0?1:-1,2*Mathf.Sin(angle)).normalized;
        }
        for(int j=0;j<5;j++){
            int a=1+2*j,b=1+2*((j+1)%5);
            int[] cell={0,b,a,a,b,a+1,b,b+1,a+1,11,a+1,b+1};
            cell.CopyTo(hull,12*j);
        }
        void Plume(string name,Vector3 center,Vector3 extent,int count,float width,float velocity,bool dust=false,bool fine=false){
            var vertices=fine?sphere:shape;
            var tris=fine?hull:faces;
            int step=vertices.Length;
            var pos=new Vector3[count*step];
            var normals=new Vector3[pos.Length];
            var initial=new List<Vector4>(pos.Length);
            var cycle=new List<Vector3>(pos.Length);
            var cells=new int[count*tris.Length];
            for(int i=0;i<count;i++){
                var a=R(0,2*Mathf.PI);float r=Mathf.Sqrt(R(.001f,1));
                Vector3 p=center+new Vector3(extent.x*Mathf.Cos(a)*r,extent.y*R(-.5f,.5f),extent.z*Mathf.Sin(a)*r);
                float dir=a+R(-.956f,.956f),radius=R(.148f,1)*velocity;
                float y=R(.19f,.97f)*velocity;
                var launch=new Vector4(radius*Mathf.Cos(dir),y,radius*Mathf.Sin(dir),R(0,1));
                var tag=new Vector3(width*Mathf.Pow(R(.37f,1),2),dust?-R(3.5f,8.1f):2*y/9.81f,fine?-1:0);
                for(int j=0;j<step;j++){pos[i*step+j]=p;normals[i*step+j]=vertices[j];initial.Add(launch);cycle.Add(tag);}
                for(int j=0;j<tris.Length;j++)cells[i*tris.Length+j]=step*i+tris[j];
            }
            var mesh=new Mesh{name=name,vertices=pos,normals=normals};
            mesh.SetUVs(0,initial);mesh.SetUVs(1,cycle);
            mesh.triangles=cells;
            float margin=dust?.51f:velocity*velocity*.213f+.15f;
            mesh.bounds=new Bounds(center,2*(extent+new Vector3(margin,margin*.678f,margin)));
            Place(mesh);
        }
        void Place(Mesh mesh){
            mesh.UploadMeshData(true);
            var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var drop=go.GetComponent<MeshRenderer>();drop.sharedMaterial=mat;
            drop.shadowCastingMode=ShadowCastingMode.Off;drop.receiveShadows=false;
            drop.lightProbeUsage=LightProbeUsage.Off;drop.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        void WheelDrops(){
            // 与《飞珠.py》共用整数序列，独立于原有浮尘和水面飞沫。只在载入时取样一次。
            const int count=1120;
            const float period=33.6f/18f;
            uint seed=0x5c53fd19u;
            float Draw(){
                seed=unchecked(1664525u*seed+1013904223u);
                return (seed>>8)*(1f/16777216f);
            }
            float yaw=51.3f*Mathf.Deg2Rad,c=Mathf.Cos(yaw),s=Mathf.Sin(yaw);
            float omega=2*Mathf.PI/33.6f;
            var center=new Vector3(14.63f,3.108f,20.72f);
            var pos=new Vector3[count*12];
            var normals=new Vector3[pos.Length];
            var initial=new List<Vector4>(pos.Length);
            var cycle=new List<Vector3>(pos.Length);
            var cells=new int[count*hull.Length];
            var bounds=new Bounds(center,Vector3.zero);
            for(int i=0;i<count;i++){
                bool upper=i%8<5;
                float theta=upper?.97f+.338f*Draw():-.87f+1.93f*Draw();
                float r=3.18f+(upper?.321f:.209f)*Draw(),t=(Draw()-.5f)*.088f;
                float a=Mathf.Cos(theta),b=Mathf.Sin(theta);
                // 木板宽 1.109 米。先取朝河一侧的端面，再叠加叶板切速和离开板缘的溅散。
                float x=r*a-t*b,y=r*b+t*a,z=-.5545f;
                float outward=.038f+(upper?.48f:.165f)*Draw();
                float spread=(Draw()-.39f)*(upper?.80f:.38f);
                float vx=omega*y+outward*a+spread*b;
                float vy=-omega*x+outward*b-spread*a;
                float vz=-.32f-Draw()*(upper?1.02f:.78f);
                Vector3 point=center+new Vector3(c*x+s*z,y,c*z-s*x);
                Vector3 velocity=new Vector3(c*vx+s*vz,vy,c*vz-s*vx);
                float life=(vy+Mathf.Sqrt(vy*vy+19.62f*point.y))/9.81f;
                // 顺时针转动，木板越过发射角时粒龄为零。奇偶板错开一拍，落水后等板。
                float phase=Mathf.Repeat(theta*18/(2*Mathf.PI)+.5f*(i&1),1);
                float u=Draw();
                var tag=new Vector3(.00115f+.00382f*u*u,life,period);
                var launch=new Vector4(velocity.x,velocity.y,velocity.z,phase);
                bounds.Encapsulate(point+Vector3.up*(Mathf.Max(0,vy)*Mathf.Max(0,vy)/19.62f));
                bounds.Encapsulate(point+life*velocity-Vector3.up*(4.905f*life*life));
                for(int j=0;j<12;j++){
                    pos[i*12+j]=point;normals[i*12+j]=sphere[j];
                    initial.Add(launch);cycle.Add(tag);
                }
                for(int j=0;j<hull.Length;j++)cells[i*hull.Length+j]=12*i+hull[j];
            }
            var mesh=new Mesh{name="叶斗脱水",vertices=pos,normals=normals};
            mesh.SetUVs(0,initial);mesh.SetUVs(1,cycle);mesh.triangles=cells;
            bounds.Expand(.03f);mesh.bounds=bounds;
            Place(mesh);
        }
        if(alpine){
            Plume("听泉落水",new Vector3(40.47f,8.617f,146.44f),new Vector3(.82f,.21f,.694f),934,.0156f,5.36f,fine:true);
            Plume("第一道崖瀑",new Vector3(.924f,11.74f,93.43f),new Vector3(2.984f,.487f,.866f),1286,.031f,6.143f);
            Plume("第二道崖瀑",new Vector3(-.547f,.083f,89.85f),new Vector3(3.763f,.491f,1.418f),1078,.045f,6.318f);
            Plume("山口前涧",new Vector3(-2.66f,-4.07f,46.45f),new Vector3(1.5f,.298f,.613f),659,.039f,4.859f);
            Plume("钟架浮尘",new Vector3(31.82f,15.4f,141.17f),new Vector3(6.72f,6.05f,5.246f),494,.0073f,.191f,true);
            Plume("引灯浮尘",new Vector3(26.833f,11.633f,129.04f),new Vector3(3.09f,3.72f,6.84f),238,.0062f,.126f,true);
            Plume("壶前飞灰",new Vector3(32.62f,13.91f,69.12f),new Vector3(2.34f,3.11f,4.15f),84,.0062f,.099f,true);
            // 细珠使用后续的随机数，避免重排山径各道瀑布和钟楼的微尘。
            Plume("听泉水沫",new Vector3(40.47f,8.61f,146.44f),new Vector3(.9f,.18f,.75f),932,.0092f,4.61f,fine:true);
        }else{
            Plume("轮下破水",new Vector3(14.68f,.035f,20.29f),new Vector3(1.963f,.081f,1.981f),706,.0143f,3.26f,fine:true);
            Plume("碓边落珠",new Vector3(15.97f,.21f,18.82f),new Vector3(.594f,.33f,.872f),711,.0148f,4.743f,fine:true);
            WheelDrops();
        }
    }
}
