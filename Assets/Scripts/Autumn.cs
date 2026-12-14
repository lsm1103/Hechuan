using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

public sealed partial class FerryWalk
{
    // 各层岚气分别锚定河面、瀑口和山坳，旋转镜头时按距离产生视差。
    void LowCloud(bool alpine=false){
        var g=new GameObject("晚岚 · 水雾与炊烟",typeof(MeshFilter),typeof(MeshRenderer));
        var pos=new List<Vector3>();var uv=new List<Vector4>();var type=new List<Vector2>();
        var color=new List<Color>();var index=new List<int>();
        var random=new System.Random(5782);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        void Cloud(Vector3 p,float w,float h,Color c,int kind=0){
            int k=pos.Count;float seed=R(.132f,4.76f);
            if(alpine&&p.z>104&&p.z<161&&p.y+h>8&&p.x+w>12&&p.x-w<53)return;
            for(int n=0;n<4;n++){
                pos.Add(p);color.Add(c);type.Add(new Vector2(seed,kind));
                uv.Add(new Vector4(n<2?-1:1,n==1||n==2?1:-1,w,h));
            }
            index.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        if(alpine){
            for(int k=0;k<65;k++){
                float z=R(7,241);
                float x=R(-130,24);
                float y=-18.7f+6.55f*Mathf.Sin(.0587f*z+.064f*x)+R(-3,5);
                Cloud(new Vector3(x,y,z),R(13,38),R(3.6f,8.5f),new Color(.466f,.536f,.578f,R(.053f,.137f)));
            }
            for(int k=0;k<48;k++){
                float z=R(92,201);
                float x=R(-132,16);
                float y=7.316f+6.32f*Mathf.Sin(.096f*z+.044f*x)+R(-3,4);
                Cloud(new Vector3(x,y,z),R(10,28),R(2.82f,7.09f),new Color(.46f,.516f,.566f,R(.064f,.134f)));
            }
            for(int k=0;k<32;k++){
                float z=R(39,139);
                Cloud(new Vector3(R(8,58),R(-9,19),z),R(5,16),R(.87f,2.99f),new Color(.34f,.426f,.54f,R(.12f,.273f)));
            }
            for(int k=0;k<22;k++){
                Cloud(new Vector3(R(-6,1),R(-5,2),R(85,90)),R(3,8),R(2.4f,6.17f),new Color(.62f,.704f,.776f,R(.249f,.462f)),2);
            }
            for(int k=0;k<14;k++){
                Cloud(new Vector3(R(-1.8f,3.04f),R(10.91f,12.44f),R(90.57f,93.28f)),R(1.8f,3.7f),R(.65f,1.86f),new Color(.474f,.611f,.689f,R(.085f,.17f)),2);
            }
            for(int k=0;k<9;k++){
                Cloud(new Vector3(R(-5.613f,-1.12f),R(-4.122f,-1.3f),R(44.31f,46.72f)),R(1.3f,4.1f),R(1.12f,2.37f),new Color(.464f,.565f,.628f,R(.153f,.234f)),2);
            }
            // 旧壶气的四张雾片各取过一次种子。保留抽样次数，让后面的炊烟与山岚位置不变。
            for(int k=0;k<4;k++)random.NextDouble();
            TeaVapor();
            // 第一缕贴烟道，后几缕逐渐偏向背风坡，烟不在洞顶凭空出现。
            for(int i=0;i<6;i++){
                float t=i*.2f;
                Cloud(new Vector3(35.23f-2.284f*t*t,20.154f+3.69f*t,74.14f+.746f*t),
                    .411f+1.23f*t,.536f+1.132f*t,new Color(.594f,.613f,.637f,.336f-.212f*t),1);
            }
            for(int k=0;k<18;k++){
                float depth=R(56,173);
                float x=-.582f*depth+R(-32,7);
                Cloud(new Vector3(x,-11f+5.554f*Mathf.Sin(depth*.093f)+R(-2,2),depth),R(7,17),R(1.416f,4.6f),new Color(.421f,.484f,.571f,R(.131f,.288f)),3);
            }
        }else{
        for(int j=0;j<45;j++){
            float side=j%2==0?1:-1;
            float z=R(-35,128);
            float x=side>0?R(38,79):R(-46,-24);
            Cloud(new Vector3(x,R(7,31),z),R(11,30),R(2,4.7f),new Color(.37f,.45f,.5f,R(.17f,.38f)));
        }
        for(int j=0;j<14;j++)Cloud(new Vector3(R(-11,43),R(9,23),R(77,134)),R(8,23),R(1.5f,4.1f),new Color(.41f,.448f,.498f,.311f));
        for(int j=0;j<9;j++){
            Cloud(new Vector3(R(4,26),R(.38f,2.09f),R(47,91)),R(7.7f,17.9f),R(1.64f,3.09f),new Color(.508f,.553f,.588f,.274f));
        }
        for(int k=0;k<8;k++){
            Cloud(new Vector3(R(14.25f,15.378f),R(5.912f,6.567f),R(19f,19.842f)),R(.376f,.799f),R(.3f,.538f),new Color(.581f,.657f,.738f,R(.096f,.311f)),2);
        }
        Cloud(new Vector3(8.87f,.63f,36.36f),9,.786f,new Color(.48f,.559f,.601f,.138f));
        for(int n=0;n<10;n++){
            bool edge=n<5;
            var center=edge?new Vector3(14.28f,0,20.35f):new Vector3(15.97f,0,18.82f);
            Cloud(center+new Vector3(R(-1.31f,.86f),R(.015f,.31f),R(-.76f,.92f)),R(.64f,1.46f),R(.43f,.86f),new Color(.568f,.652f,.699f,R(.128f,edge?.294f:.37f)),2);
        }
        for(int j=0;j<14;j++){
            Cloud(new Vector3(R(32,53),R(10,23.7f),R(26,79)),R(4.3f,10.1f),R(1.42f,3.46f),new Color(.427f,.522f,.576f,.398f));
        }
        foreach(var p in new Vector3[]{new Vector3(37,13,55.8f),new Vector3(27.42f,1.67f,59),new Vector3(44,28.27f,54.8f)}){
            for(int j=0;j<3;j++)Cloud(p+new Vector3(R(-1,1),R(0,2),R(-1,1)),R(3.57f,7.62f),R(.96f,2.77f),new Color(.569f,.639f,.66f,.311f),2);
        }
        for(int j=0;j<4;j++){
            Cloud(new Vector3(-4.16f,2.916f+R(0,.427f),16.02f),.55f,1.12f,new Color(.703f,.654f,.536f,.118f),1);
        }
        foreach(var p in new Vector3[]{new Vector3(24.923f,10.08f,45.49f),new Vector3(-6.3f,10.007f,33.5f),new Vector3(26,11,24.69f)}){
            Cloud(p,2.4f,4.47f,new Color(.484f,.496f,.52f,.219f),1);
        }
        Cloud(new Vector3(4.74f,10.3f,32.03f),4.9f,8.991f,new Color(1,.77f,.49f,.068f),3);
        }
        var mesh=new Mesh{name="流雾范围"};
        mesh.SetVertices(pos);mesh.SetColors(color);mesh.SetUVs(0,uv);mesh.SetUVs(1,type);mesh.SetTriangles(index,0);
        var b=mesh.bounds;b.Expand(68);mesh.bounds=b;
        g.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=g.GetComponent<MeshRenderer>();renderer.sharedMaterial=new Material(WharfAssets.LoadShader("Mist"));
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        ScatterWater(alpine);
    }

    // 檐下茶案铜壶，局部前向沿流嘴。只在近口逐渐扩宽的体积内积分。
    static void TeaVapor(){
        var g=new GameObject("檐下 · 壶口热气",typeof(MeshFilter),typeof(MeshRenderer));
        g.transform.SetPositionAndRotation(new Vector3(34.426022f,12.365f,70.476217f),
            Quaternion.LookRotation(new Vector3(-.1502f,0,.98865f),Vector3.up));
        const int layers=6,across=4;
        const float height=.432f/layers;
        var pos=new List<Vector3>(layers*across*across*8);
        var offsets=new List<Vector3>(pos.Capacity);
        var indices=new List<int>(layers*across*across*36);
        int[] faces={0,4,6,0,6,2, 1,3,7,1,7,5, 0,1,5,0,5,4,
                     2,6,7,2,7,3, 0,2,3,0,3,1, 4,5,7,4,7,6};
        // 每格独立测试自身热气的深度。格线不随相机动，山路也无需为这只壶复制整屏深度。
        for(int j=0;j<layers;j++){
            float y=(j+.5f)*height;
            float z0=.024f*(1-Mathf.Pow(2,-20*y))+.05f*y;
            float width=2*(.028f+.118f*(j+1)/layers)/across;
            for(int x=0;x<across;x++)for(int z=0;z<across;z++){
                int start=pos.Count;
                for(int v=0;v<8;v++){
                    int dx=v&1,dy=(v>>1)&1,dz=(v>>2)&1;
                    pos.Add(new Vector3((x+dx-across/2)*width,(j+dy)*height,z0+(z+dz-across/2)*width));
                    offsets.Add(new Vector3((dx-.5f)*width,(dy-.5f)*height,(dz-.5f)*width));
                }
                foreach(int i in faces)indices.Add(start+i);
            }
        }
        var mesh=new Mesh{name="流嘴上方的热气范围"};
        mesh.SetVertices(pos);mesh.SetUVs(0,offsets);mesh.SetTriangles(indices,0);
        mesh.UploadMeshData(true);
        g.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=g.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=new Material(WharfAssets.LoadShader("TeaVapor"));
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }

    RiverSwifts swifts;
    Mesh leaves;
    const int BirdCount=11,LeafCount=58;
    static Mesh Moving(string label,int n,int vertices,int[] cells,Material mat,Vector2[] uv,Color32[] tint){
        var g=new GameObject(label,typeof(MeshRenderer),typeof(MeshFilter));
        var m=new Mesh{name=label};
        var tri=new int[n*cells.Length];
        for(int i=0;i<n;i++)for(int j=0;j<cells.Length;j++)tri[i*cells.Length+j]=cells[j]+i*vertices;
        m.MarkDynamic();m.vertices=new Vector3[n*vertices];m.uv=uv;m.colors32=tint;m.triangles=tri;
        m.bounds=new Bounds(new Vector3(3,8,23),new Vector3(148,94,156));
        g.GetComponent<MeshFilter>().sharedMesh=m;
        var renderer=g.GetComponent<MeshRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
        return m;
    }
    readonly Vector3[] leafVerts=new Vector3[LeafCount*4];
    readonly Vector3[] twig=new Vector3[LeafCount];
    void Flock(){
        swifts=new RiverSwifts(art.Paint("Brow"));
        var uv=new Vector2[leafVerts.Length];var tint=new Color32[leafVerts.Length];var rng=new System.Random(346);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        for(int i=0;i<LeafCount;i++){
            twig[i]=new Vector3(R(-5,4.3f),R(4.23f,7.4f),R(-3,41));
            var color=new Color32((byte)R(162,250),(byte)R(68,172),45,0);
            for(int j=0;j<4;j++){
                uv[4*i+j]=new Vector2(j==0||j==3?.171f:.332f,j<2?.613f:.975f);
                tint[4*i+j]=color;
            }
        }
        leaves=Moving("风过下街",LeafCount,4,new[]{0,1,2,0,2,3},art.Paint("Leaf"),uv,tint);
        MoveWithWind();
    }
    void MoveWithWind(){
        float t=clockTime;
        for(int i=0;i<LeafCount;i++){
            float a=Mathf.Repeat(t*(.073f+.0063f*(i%6))+i*.6315f,1);
            Vector3 pos=twig[i]+new Vector3(2.8f*a+.63f*Mathf.Sin(i+t),.218f*Mathf.Sin(t*2.8f+i)-a*(twig[i].y+.6f),1.16f*a+.49f*Mathf.Sin(i+t*.834f));
            if(pos.x<Bank(pos.z))pos.y+=Stairs(pos.z);
            var rot=Quaternion.Euler(i*37+t*136,58*i+t*77,97*i+t*114);
            float s=(.059f+.009f*(i%5))*E(0,.09f,a)*(1-E(.89f,1,a));
            Vector3 f=rot*Vector3.forward*s,left=rot*Vector3.left*s*.442f;
            int start=4*i;
            leafVerts[start]=pos+f+left;leafVerts[start+1]=pos+f-left;leafVerts[start+2]=pos-f-left;leafVerts[start+3]=pos-f+left;
        }
        leaves.vertices=leafVerts;leaves.RecalculateNormals();
        swifts.Fly(t);
    }
}
