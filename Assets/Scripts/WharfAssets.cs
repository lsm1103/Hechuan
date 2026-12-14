using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// 加载离线生成的网格。同一个人的蒙皮、骨架和动作数据由原生版与网页版共用。
public sealed class WharfAssets
{
    public sealed class Part
    {
        public Mesh mesh;
        public Material[] materials;
    }
    public sealed class Motion
    {
        public int count;
        public float length;
        public Vector3[] hips;
        public Quaternion[,] joint;
    }
    public readonly Dictionary<string,Motion> motions=new Dictionary<string,Motion>();
    public readonly Dictionary<string,Material> paints=new Dictionary<string,Material>();
    public readonly Dictionary<string,Texture2D> lettering=new Dictionary<string,Texture2D>();
    public Part[] people;
    public string[] names;
    public Vector3[] local;
    public Quaternion[] rest;
    public int[] parent;
    public Vector4[] lamps;
    public int triangles;
    public static Shader LoadShader(string name){
        var s=Resources.Load<Shader>("Shaders/"+name);
        if(!s||!s.isSupported)throw new Exception("着色器未能加载 "+name);
        return s;
    }
    public WharfAssets(){
        foreach(var t in Resources.LoadAll<Texture2D>("Ink"))lettering[t.name]=t;
        people=Load("Travelers",ReadSkeleton);
    }
    static string Word(BinaryReader r){return Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));}
    static Vector3 V(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    static Quaternion Q(BinaryReader r){return new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    public Transform Build(string key,Transform root=null){
        if(!root)root=new GameObject(key=="Boat"?"第九艘船":"禾川县").transform;
        foreach(var part in Load(key,(key=="Hechuan"||key=="Ridge")?(Action<BinaryReader>)ReadLamps:null)){
            var go=new GameObject(part.mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);go.GetComponent<MeshFilter>().sharedMesh=part.mesh;
            var m=go.GetComponent<MeshRenderer>();m.sharedMaterials=part.materials;
            m.lightProbeUsage=LightProbeUsage.Off;m.reflectionProbeUsage=ReflectionProbeUsage.Off;
            string n=part.mesh.name;
            if(n.Contains("山径")&&n.Contains("岩基")||n.StartsWith("临渊·岩基")||n.StartsWith("听松楼")||n.StartsWith("崖门")||n=="听瀑·松亭"||n=="听泉·九响铜钟"){
                // 摄像机只探测会遮住整个人的岩体和建筑。小物和树叶由材质局部淡出。
                go.layer=8;
                var hit=go.AddComponent<MeshCollider>();hit.sharedMesh=part.mesh;
            }
            // 碰撞形状烘焙结束，再释放山景的可读网格副本。切场时该物体整组复用。
            if(key=="Ridge")part.mesh.UploadMeshData(true);
            if(n.Contains("山城")||n.Contains("峰")||n.Contains("悬")||n.Contains("瀑")||n.Contains("岭")||n.Contains("层山")||n.Contains("山腰")||n.Contains("远埠")||n.Contains("火窟"))m.shadowCastingMode=ShadowCastingMode.Off;
        }
        return root;
    }
    void ReadLamps(BinaryReader r){
        lamps=new Vector4[r.ReadInt32()];
        for(int i=0;i<lamps.Length;i++)lamps[i]=new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    }
    void ReadSkeleton(BinaryReader r){
        int n=r.ReadInt32();names=new string[n];parent=new int[n];local=new Vector3[n];rest=new Quaternion[n];
        for(int i=0;i<n;i++){names[i]=Word(r);parent[i]=r.ReadInt32();local[i]=V(r);rest[i]=Q(r);}
        int nclip=r.ReadInt32();
        for(int k=0;k<nclip;k++){
            string name=Word(r);int frames=r.ReadInt32();
            var m=new Motion{count=frames,length=r.ReadSingle(),hips=new Vector3[frames],joint=new Quaternion[frames,n]};
            for(int i=0;i<frames;i++){
                m.hips[i]=V(r);
                for(int j=0;j<n;j++)m.joint[i,j]=Q(r);
            }
            motions[name]=m;
        }
    }
    public static byte[] LocalData(string key){
#if UNITY_STANDALONE_OSX
        var args=Environment.GetCommandLineArgs();
        if(Array.IndexOf(args,"-ferryCheck")>=0&&Array.IndexOf(args,"-freshMesh")>=0&&(key=="Ridge"||key=="Paths"||key=="Edges"||key=="Hechuan"||key=="Wheel"||key=="Boat")){
            var bundle=new DirectoryInfo(Application.dataPath);
            while(bundle!=null&&!bundle.Name.EndsWith(".app"))bundle=bundle.Parent;
            if(bundle!=null&&bundle.Parent.Name=="运行版本"){
                string path=Path.Combine(bundle.Parent.Parent.FullName,"Hechuan/Assets/Resources/Scape",key+".bytes");
                if(File.Exists(path)){
                    Debug.Log("[网格预览] "+key+" "+new FileInfo(path).Length);
                    return File.ReadAllBytes(path);
                }
            }
        }
#endif
        var file=Resources.Load<TextAsset>("Scape/"+key);
        if(!file)throw new Exception("找不到资源 "+key);
        // 解压多少读多少，避免同时保留压缩包、整座山城的解压副本和已完成的网格。
        byte[] source=file.bytes;
        Resources.UnloadAsset(file);
        return source;
    }
    Part[] Load(string key,Action<BinaryReader> finish){
        byte[] source=LocalData(key);
        using(var compressed=new MemoryStream(source,false))
        using(var zip=new DeflateStream(compressed,CompressionMode.Decompress))
        using(var stream=new BufferedStream(zip,131072)){
            using(var r=new BinaryReader(stream)){
                if(Encoding.ASCII.GetString(r.ReadBytes(4))!="HC07")throw new InvalidDataException(key);
                var parts=new Part[r.ReadInt32()];
                for(int j=0;j<parts.Length;j++)parts[j]=LoadPart(r,key);
                finish?.Invoke(r);
                if(stream.ReadByte()!=-1)throw new InvalidDataException("数据校验失败 "+key);
                return parts;
            }
        }
    }
    Part LoadPart(BinaryReader r,string key){
        var mesh=new Mesh{name=Word(r)};
        bool actor=r.ReadInt32()!=0;
        int n=r.ReadInt32();
        mesh.indexFormat=n>65534?IndexFormat.UInt32:IndexFormat.UInt16;
        var pos=new Vector3[n];var norm=new Vector3[n];var uv=new Vector2[n];var col=new Color32[n];
        var raw=new float[n*8];
        Buffer.BlockCopy(r.ReadBytes(n*32),0,raw,0,n*32);
        for(int i=0,a=0;i<n;i++){
            pos[i]=new Vector3(raw[a++],raw[a++],raw[a++]);norm[i]=new Vector3(raw[a++],raw[a++],raw[a++]);uv[i]=new Vector2(raw[a++],raw[a++]);
        }
        byte[] packed=r.ReadBytes(n*4);
        for(int i=0,a=0;i<n;i++,a+=4)col[i]=new Color32(packed[a],packed[a+1],packed[a+2],(actor||key=="Hechuan"||key=="Ridge")?packed[a+3]:(byte)0);
        mesh.vertices=pos;mesh.normals=norm;mesh.uv=uv;mesh.colors32=col;
        if(actor){
            var weights=new BoneWeight[n];byte[] ids=r.ReadBytes(n*4);
            Buffer.BlockCopy(r.ReadBytes(n*16),0,raw,0,n*16);
            for(int i=0,k=0;i<n;i++,k+=4)weights[i]=new BoneWeight{boneIndex0=ids[k],boneIndex1=ids[k+1],boneIndex2=ids[k+2],boneIndex3=ids[k+3],weight0=raw[k],weight1=raw[k+1],weight2=raw[k+2],weight3=raw[k+3]};
            mesh.boneWeights=weights;
        }
        mesh.subMeshCount=r.ReadInt32();
        var mats=new Material[mesh.subMeshCount];
        for(int i=0;i<mats.Length;i++){
            string paint=Word(r);int nind=r.ReadInt32();
            var indices=new int[nind];Buffer.BlockCopy(r.ReadBytes(nind*4),0,indices,0,nind*4);
            mesh.SetTriangles(indices,i,false);triangles+=nind/3;
            mats[i]=Paint(paint);
        }
        mesh.RecalculateBounds();
        if(!actor)mesh.UploadMeshData(key!="Ridge");
        else if(mesh.name=="阿衡"||mesh.name=="缺耳")Expression(mesh,pos);
        else if(mesh.name=="青巾客"||mesh.name=="脚夫"||mesh.name=="竹笠客")WorkHands(mesh);
        return new Part{mesh=mesh,materials=mats};
    }
    // 同一个船客也可以上街挑担或打伞。只在选用的工作手势上改变指节。
    static void WorkHands(Mesh mesh){
        using var f=new BinaryReader(new MemoryStream(LocalData("Grip"),false));
        f.ReadInt32();
        int bellCount=f.ReadInt32();
        f.BaseStream.Seek(16L*bellCount,SeekOrigin.Current);
        int poses=f.ReadInt32();
        for(int i=0;i<poses;i++){
            string name=Word(f),label=Word(f);
            int size=f.ReadInt32(),count=f.ReadInt32();
            if(name!=mesh.name){
                f.BaseStream.Seek(16L*count,SeekOrigin.Current);
                continue;
            }
            if(size!=mesh.vertexCount)throw new InvalidDataException(name+"的手势与顶点不匹配");
            var delta=new Vector3[size];
            for(int j=0;j<count;j++){
                int id=f.ReadInt32();
                delta[id]=V(f);
            }
            mesh.AddBlendShapeFrame(label,100,delta,null,null);
        }
    }
    static void Expression(Mesh mesh,Vector3[] pos){
        var a=new Vector3[pos.Length];
        var b=new Vector3[pos.Length];
        if(mesh.name=="缺耳"){
            for(int i=0;i<pos.Length;i++){
                Vector3 p=pos[i];
                if(p.y<1.73f||p.z>.074f)continue;
                float f=Mathf.SmoothStep(0,1,(p.y-1.73f)/.226f);
                a[i]=f*(p.x>0?new Vector3(.029f,-.016f,-.046f):new Vector3(-.008f,.005f,.014f));
            }
            mesh.AddBlendShapeFrame("侧耳",100,a,null,null);
            var delay=new Vector3[pos.Length];var other=new Vector3[pos.Length];
            for(int i=0;i<pos.Length;i++){
                var point=pos[i];
                float factor=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.122f,-.29f,point.z));
                if(point.y<.84f||point.y>1.51f)factor=0;
                b[i]=new Vector3(factor*(.014f+.039f*(1.46f-point.y)),.024f*point.x*factor,0);
                other[i]=-b[i];
                delay[i]=factor*new Vector3(0,-.026f-.027f*(1.43f-point.y),-.013f);
            }
            mesh.AddBlendShapeFrame("篓摆右",100,b,null,null);mesh.AddBlendShapeFrame("篓摆左",100,other,null,null);
            mesh.AddBlendShapeFrame("负重",100,delay,null,null);
            // 放松的手掌和握铃手势共用顶点。只载入五指移动部分的增量。
            using(var f=new BinaryReader(new MemoryStream(LocalData("Grip"),false))){
                if(f.ReadInt32()!=pos.Length)throw new InvalidDataException("手型与缺耳的顶点不匹配");
                int count=f.ReadInt32();
                var hold=new Vector3[pos.Length];
                for(int j=0;j<count;j++){
                    int vertex=f.ReadInt32();
                    hold[vertex]=V(f);
                }
                mesh.AddBlendShapeFrame("拢指提铃",100,hold,null,null);
            }
            return;
        }
        var talk=new Vector3[pos.Length];var smile=new Vector3[pos.Length];
        for(int i=0;i<pos.Length;i++){
            var p=pos[i];float x=Mathf.Abs(p.x);
            if(p.z<.106f)continue;
            // 只带动眼眶和嘴角附近的顶点。嘴角略向两颊牵动。
            float brow=Mathf.Clamp01((x-.014f)/.0073f)*Mathf.Clamp01((.049f-x)/.008f);
            float close=Mathf.Clamp01((.012f-Mathf.Abs(p.y-1.599f))/.008f);
            float corner=Mathf.Clamp01((.042f-x)/.017f)*Mathf.Clamp01(x/.019f)*Mathf.Clamp01(1-Mathf.Abs(p.y-1.526f)/.032f);
            float cheek=Mathf.Clamp01(1-Mathf.Abs(p.y-1.563f)/.03f)*Mathf.Clamp01(1-Mathf.Abs(x-.039f)/.028f);
            a[i]=new Vector3(0,(1.598f-p.y)*.995f*brow*close,.00018f*close);
            b[i]=new Vector3(Mathf.Sign(p.x)*.0027f*corner,.00164f*corner+.00218f*cheek+.00067f*close*brow,-.0019f*corner);
            float jaw=Mathf.Clamp01((1.5237f-p.y)/.0054f)*Mathf.Clamp01((.056f-x)/.034f)*Mathf.Clamp01((p.y-1.461f)/.036f);
            float lip=Mathf.Clamp01(1-Mathf.Abs(1.525f-p.y)/.011f)*Mathf.Clamp01((.021f-x)/.014f);
            talk[i]=new Vector3(0,-.00325f*jaw+.00083f*lip,-.0018f*jaw+.0006f*lip);
            smile[i]=new Vector3(0,.0033f*Mathf.Clamp01(1-Mathf.Abs(p.y-1.614f)/.008f)*brow,0);
        }
        mesh.AddBlendShapeFrame("眨眼",100,a,null,null);
        mesh.AddBlendShapeFrame("忍笑",100,b,null,null);
        mesh.AddBlendShapeFrame("开口",100,talk,null,null);
        mesh.AddBlendShapeFrame("挑眉",100,smile,null,null);
    }
    public Material Paint(string key){
        if(paints.TryGetValue(key,out var mat))return mat;
        if(key=="CavePool"){
            mat=new Material(LoadShader("Spring")){name=key};
            paints.Add(key,mat);return mat;
        }
        if(key=="Veil"||key=="Torrent"||key=="Drizzle"){
            mat=new Material(LoadShader("Cataract")){name=key};
            mat.SetFloat("_Speed",key=="Veil"?1:key=="Drizzle"?4:2.31f);
            paints[key]=mat;return mat;
        }
        bool sample=key=="Scarp"||key=="Shelf"||key=="Layer"||key=="Root"||key=="RootDark";
        if(sample||key=="Cavern"||key=="Rift"||key=="Lichen"||key=="Slate"||key=="Crag"||key=="Distant"||key=="Field"||key=="FarRiver"||key=="Silt"){
            bool road=key=="Silt"||key=="Slate";
            bool high=key=="Crag"||key=="Cavern";
            bool far=key=="Distant"||key=="FarRiver"||key=="Field";
            string baseName=sample||key=="Rift"||key=="Lichen"?key:key=="Silt"?"Gravel":key=="Field"?"Clubmoss":"Shale";
            mat=new Material(LoadShader("RainRock")){name=key};
            mat.SetTexture("_MainTex",Resources.Load<Texture2D>("Ward/"+baseName));
            mat.SetTexture("_Relief",Resources.Load<Texture2D>("Ward/"+baseName+"N"));
            var surface=Resources.Load<Texture2D>("Ward/"+baseName+"A");
            if(surface)mat.SetTexture("_Surface",surface);
            if(high||key=="Rift"||sample){
                mat.SetTexture("_Moss",Resources.Load<Texture2D>("Ward/Clubmoss"));
            }
            mat.SetVector("_Mark",new Vector4(sample?3:key=="Slate"?1:key=="Silt"?2:key=="Rift"?3:key=="Lichen"?4:high?5:key=="Distant"?6:key=="FarRiver"?7:8,road?1:0,far?1:0,key=="Cavern"?1:sample?(key.StartsWith("Root")?-2:-1):0));
            paints[key]=mat;return mat;
        }
        mat=new Material(LoadShader("Harbour")){name=key};
        string src="Ward/"+key;
        float normal=.51f,wet=.095f,gain=1,glow=0,leaf=0,cloth=0,actor=0,wind=0;
        bool cut=false;
        switch(key){
            case "Court":mat.SetVector("_Mark",new Vector4(0,0,11,0));wet=.92f;normal=.923f;gain=1.03f;break;
            case "Deck":wet=.397f;normal=.621f;gain=1.437f;mat.SetVector("_Mark",new Vector4(0,0,21,0));break;
            case "Oak":src="Ward/Beam";wet=.242f;gain=1.936f;normal=.553f;mat.SetVector("_Mark",new Vector4(0,0,16,0));break;
            case "Block":wet=.47f;normal=.74f;gain=1.17f;break;
            case "Wall":gain=1.04f;break;
            case "Roof":wet=.38f;gain=1.167f;break;
            case "Beam":wet=.18f;normal=.51f;gain=1.44f;break;
            case "Brick":mat.SetVector("_Mark",new Vector4(0,0,12,0));gain=1.24f;normal=.74f;break;
            case "Cliff":wet=.32f;normal=.93f;gain=1.27f;break;
            case "Pine":wet=.174f;gain=2.11f;normal=.884f;break;
            case "Mortar":wet=.441f;gain=2.398f;normal=.844f;mat.SetVector("_Mark",new Vector4(0,0,12,0));break;
            case "Planks":gain=1.278f;wet=.422f;normal=.684f;break;
            case "Bark":break;
            case "Hill":src="Ward/Cliff";gain=1.31f;normal=.93f;leaf=.15f;mat.SetVector("_Mark",new Vector4(0,0,3,0));break;
            case "Falls":src="";mat.SetVector("_Mark",new Vector4(0,0,4,0));break;
            case "CanopyRed":src="Ward/Beam";gain=1.91f;wet=.29f;break;
            case "Gilt":src="";gain=1.12f;wet=.55f;mat.SetVector("_Mark",new Vector4(0,0,20,1));break;
            case "Canopy":mat.SetVector("_Mark",new Vector4(0,0,13,0));src="Ward/Deck";wet=.48f;gain=1.89f;break;
            case "Cord":src="Ward/Beam";gain=1.73f;normal=.29f;cloth=.47f;break;
            case "Fur":src="";gain=1.08f;normal=.16f;actor=.92f;wet=.087f;mat.SetVector("_Mark",new Vector4(0,0,5,0));break;
            case "FaceA":src="Costume/FaceA";actor=1;wet=.109f;mat.SetVector("_Mark",new Vector4(1,0,10,0));break;
            case "Face":src="";actor=1;wet=.116f;mat.SetVector("_Mark",new Vector4(0,0,10,0));break;
            case "Skin":src="";actor=1;wet=.104f;mat.SetVector("_Mark",new Vector4(0,0,6,0));break;
            case "Eye":src="";actor=1;wet=.46f;mat.SetVector("_Mark",new Vector4(0,0,8,0));break;
            case "Brow":case "Mouth":src="";actor=1;wet=.015f;break;
            case "Hair":src="";actor=.812f;wet=.068f;mat.SetVector("_Mark",new Vector4(0,0,7,0));break;
            case "Mane":src="";actor=.19f;cloth=.074f;wet=.018f;break;
            case "Sack":src="Ward/Wall";gain=1.1f;normal=.71f;cloth=1;wet=.051f;break;
            case "Linen":cloth=1;actor=.78f;src="Costume/Weft";gain=4.21f;wet=.047f;mat.SetVector("_Mark",new Vector4(0,0,9,0));break;
            case "Cloth":cloth=1;actor=.77f;src="";break;
            case "Flag":cloth=1;wind=.61f;mat.SetVector("_Mark",new Vector4(0,0,18,0));src="";break;
            case "Thicket":src="Ward/Bark";gain=1.37f;leaf=.55f;break;
            case "Sumac":
                src="Ward/Leaf";leaf=1;wind=1.04f;gain=2.19f;
                mat.SetTexture("_CutTex",Resources.Load<Texture2D>(src+"Cut"));cut=true;
                mat.SetVector("_Mark",new Vector4(0,0,15,0));break;
            case "Fire":glow=1.97f;wind=.53f;mat.SetVector("_Mark",new Vector4(0,0,17,0));src="";break;
            case "Spray":leaf=.73f;wind=.198f;gain=1.326f;wet=.038f;
                mat.SetTexture("_CutTex",Resources.Load<Texture2D>(src+"Cut"));cut=true;break;
            case "Elm":src="";gain=1.25f;leaf=.48f;wind=.18f;wet=.34f;break;
            case "Cedar":case "Fern":case "Grass":case "Leaf":
                leaf=1;wind=1;gain=1.54f;
                mat.SetTexture("_CutTex",Resources.Load<Texture2D>(src+"Cut"));cut=true;break;
            case "Flame":mat.SetVector("_Mark",new Vector4(0,0,14,0));glow=1.71f;src="";break;
            case "Glint":glow=1.25f;src="";break;
            case "Paper":glow=.437f;mat.SetVector("_Mark",new Vector4(0,0,19,0));src="";break;
            case "Gold":src="";wet=.72f;mat.SetVector("_Mark",new Vector4(0,0,20,0));break;
            case "Iron":src="";wet=.47f;mat.SetVector("_Mark",new Vector4(0,0,22,0));break;
            case "Gloss":src="";wet=.74f;break;
            case "Salt":src="Ward/Wall";gain=1.07f;break;
            case "BellCord":src="Ward/Beam";gain=.68f;actor=1;cloth=.96f;break;
            case "Bronze":src="Foundry/Bell_BaseColor";gain=1.08f;wet=.65f;actor=.58f;break;
            default:
                src="";
                if(key.StartsWith("Board")||key.StartsWith("Silk")){
                    bool board=key.StartsWith("Board");
                    string word=key.Substring(board?5:4);
                    src="Ink/"+word;
                    var tex=lettering[word];
                    float ratio=word=="Bridge"?2.184f/.792f:word=="Nine"?.538f/.345f:word=="Ferry"?(board?.606f/1.523f:1.03f/2.651f):word=="Wine"||word=="Tea"?1.026f/1.87f:word=="Salt"?(board?.285f/.32f:1.17f/1.432f):1.63f/.581f;
                    float k=(float)tex.width/tex.height/ratio;
                    float w=board?.915f:.836f,h=board?.96f:.848f;
                    mat.SetVector("_Mark",new Vector4(Mathf.Min(w,h*k),Mathf.Min(h,w/k),board?1:2,word=="Salt"&&board?1:0));
                    if(!board){cloth=1;wind=.74f;}
                }
                if(key.StartsWith("Ink")){src="Ink/"+key.Substring(3);glow=.19f;cut=true;}
                if(key.StartsWith("Base")){src="People/"+key;actor=1;gain=1.014f;cut=key!="Base0";wet=key=="Base1"?.45f:.122f;}
                break;
        }
        if(src!=""){
            var tex=Resources.Load<Texture2D>(src);
            if(tex)mat.SetTexture("_MainTex",tex);
            else Debug.LogWarning("未载入 "+src);
            var nm=Resources.Load<Texture2D>(key=="Bronze"?"Foundry/Bell_Normal":src+"N");
            if(nm){mat.SetTexture("_Relief",nm);mat.EnableKeyword("HC_RELIEF");}
            var arm=Resources.Load<Texture2D>(src+"A");
            if(arm){mat.SetTexture("_Surface",arm);mat.EnableKeyword("HC_SURFACE");}
        }
        if(cut)mat.EnableKeyword("HC_CUT");
        mat.SetVector("_Finish",new Vector4(normal,wet,gain,glow));mat.SetVector("_Fibre",new Vector4(leaf,cloth,actor,wind));
        paints[key]=mat;return mat;
    }
}
