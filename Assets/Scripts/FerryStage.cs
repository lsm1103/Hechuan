using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

public sealed partial class FerryWalk
{
    WharfAssets art;
    Camera eye,mirror;
    RenderTexture pool;
    Material water,glow;
    Transform wheel;
    Transform ferry,bell,tongue,pole,ledger;
    Quaternion tongueRest;
    Traveller player,heng,clerk;
    readonly List<Traveller> crowd=new List<Traveller>();
    readonly List<Traveller> onDeck=new List<Traveller>();
    readonly Vector4[] nearby=new Vector4[8];
    // 常驻商贩在青石上的接触阴影。采样踝间中点，头顶和伞柄不能把影子挪走。
    readonly Vector4[] shoes=new Vector4[12];
    readonly float[] ranked=new float[8];
    static readonly Vector3 Moored=new Vector3(6.315f,0,26.41f);
    static readonly Vector3 Meeting=new Vector3(4.014f,.89f,24.36f);
    static readonly Vector3 DeskPos=new Vector3(-2.931f,.89f,15.68f);
    static readonly Vector3 BoatLight=new Vector3(.912f,1.968f,-1.306f);
    static readonly Vector3 SternLight=new Vector3(.436f,2.226f,-3.967f);
    static readonly int Tide=Shader.PropertyToID("_Tide");
    static readonly int Watch=Shader.PropertyToID("_Watch");
    static readonly int Foot=Shader.PropertyToID("_Foot");
    static readonly int Friend=Shader.PropertyToID("_Friend");
    static readonly int BoatPos=Shader.PropertyToID("_BoatPos");
    static readonly int BoatAxis=Shader.PropertyToID("_BoatAxis");
    int renderWidth,renderHeight;
    bool fineView;
    void ChangeQuality(){
        fineView=!fineView;
        renderWidth=0;
        FitOutput();
        pictureNotice=fineView?"FineView":"QuickView";
        noticeUntil=Time.unscaledTime+1.65f;
    }
    void FitOutput(){
        if(renderWidth==Screen.width&&renderHeight==Screen.height)return;
        renderWidth=Screen.width;renderHeight=Screen.height;
        if(Application.isEditor)return;
        var pipe=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if(pipe==null||renderHeight<=0)return;
        // 大尺寸高分屏优先保住转镜帧间隔。场景按像素预算绘制，题字和按键仍以面板原生分辨率合成。
        bool web=Application.platform==RuntimePlatform.WebGLPlayer;
        float pixels=silentRun?3840000:web?1600000:2090000;
        // 细看时，小窗口可以用比窗口更密的像素绘制后再缩回。留影另走原生尺寸。
        if(fineView)pixels=web?2304000:3686400;
        float maxScale=fineView?(web?1.4f:2f):1f;
        float scale=Mathf.Clamp(Mathf.Sqrt(pixels/(renderWidth*(float)renderHeight)),.537f,maxScale);
        if(Mathf.Abs(pipe.renderScale-scale)>.008f)pipe.renderScale=scale;
        Debug.Log($"[取景] 窗口 {renderWidth}×{renderHeight}，场景缩放 {pipe.renderScale:F3}。");
    }
    void Stage(){
        FitOutput();
        var noise=Resources.Load<TextAsset>("Scape/Weather");
        var flow=new Texture2D(512,512,TextureFormat.RGBA32,true,true){name="云气",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
        flow.SetPixelData(noise.bytes,0);flow.Apply(true,true);Resources.UnloadAsset(noise);
        Shader.SetGlobalTexture("_Weather",flow);
        art=new WharfAssets();
        eye=Camera.main;
        eye.clearFlags=CameraClearFlags.Skybox;eye.farClipPlane=880;eye.nearClipPlane=.062f;
        eye.allowHDR=false;
        Shader.SetGlobalVector("_Horizon",new Vector4(.149f,.232f,.284f,1));
        Shader.SetGlobalVector("_Dust",new Vector4(.624f,.407f,.268f,1));
        var sun=new GameObject("穿云暮光",typeof(Light)).GetComponent<Light>();
        var direction=new Vector3(-.56f,.62f,.811f).normalized;
        sun.transform.rotation=Quaternion.LookRotation(-direction);
        sun.intensity=1.13f;sun.type=LightType.Directional;sun.color=new Color(1,.828f,.638f);
        sun.shadows=LightShadows.Soft;sun.shadowStrength=.931f;sun.shadowBias=.031f;sun.shadowNormalBias=.169f;
        RenderSettings.sun=sun;
        Shader.SetGlobalVector("_SunDir",direction);
        var sky=new Material(WharfAssets.LoadShader("Sky"));
        sky.SetTexture("_Evening",Resources.Load<Texture2D>("Ward/Front"));
        RenderSettings.skybox=sky;
        glow=new Material(WharfAssets.LoadShader("Breath"));
        player=new Traveller(art,0,null,Vector3.zero,0,.956f);
        player.SampleGround=Tread;
        Bell();
        BuildStage(hills);
    }
    void BuildFerry(){
        passingInk=new MaterialPropertyBlock();
        art.Build("Hechuan");
        {
            wheel=art.Build("Wheel");wheel.name="盐坊水碓";wheel.position=new Vector3(14.63f,3.108f,20.72f);
        }
        ferry=art.Build("Boat");ferry.position=Moored;
        Water();LowCloud();Flock();
        Halo(art.lamps,null,true);
        Halo(new Vector4[]{new Vector4(BoatLight.x,BoatLight.y,BoatLight.z,.82f),new Vector4(SternLight.x,SternLight.y,SternLight.z,.74f)},ferry,false);
        PlacePeople();
        var props=art.Build("Props");
        pole=props.Find("竹篙");ledger=props.Find("修堤工钱册");
        ledgerRenderer=ledger.GetComponent<Renderer>();
        Debug.Log($"[渡口] 已载入 {art.triangles} 面，{art.lamps.Length} 盏灯，{art.paints.Count} 种材质。{SystemInfo.graphicsDeviceType} 分辨率 {Screen.width}×{Screen.height}");
    }
    // 预览和试玩共用同一份人物站位、朝向与身高，避免手与场景各自对齐到不同的坐标。
    void PlacePeople(){
        heng=new Traveller(art,1,ferry,new Vector3(-.875f,.621f,-2.028f),-162,1.025f);
        clerk=new Traveller(art,4,null,DeskPos,101,.989f){soleOffsets=Vector2.zero};
        int[] passengers={6,5,7,3,5,6,3,7};
        float[] headings={-11,12,-7,10,-4,3,-12,15};
        for(int i=0;i<8;i++){
            float s=i%2==0?1:-1;
            float size=.883f+(i%3)*.028f,height=.937f+(i%4)*.028f;
            // 裤身在屈髋后的厚度随乘客身高变化。脚的高度另由甲板决定。
            float seamAllowance=.066f*(size*height-.827f);
            float seated=1.051f+seamAllowance-.911f*size*height;
            var t=new Traveller(art,passengers[i],ferry,new Vector3(s*(.516f+.022f*(i%3)),seated,-.73f+1.042f*(i/2)+(i==0||i==1||i==4||i==6?.027f:0)),headings[i],size,height);
            t.sitting=true;t.posture=i;onDeck.Add(t);
        }
        onDeck.Add(new Traveller(art,2,ferry,new Vector3(-.619f,.938f,4.119f),-77,.937f));
        void Guest(int k,float x,float z,float a,float size=1,float high=-1,Traveller.Trade job=Traveller.Trade.None,float left=.004f,float right=.004f){
            var person=new Traveller(art,k,null,new Vector3(x,high<0?Stairs(z):high,z),a,size){trade=job,soleOffsets=new Vector2(left,right)};
            if(job==Traveller.Trade.Carry)person.soleOffsets=k==3?new Vector2(.007f,.007f):new Vector2(.013f,.013f);
            if(job==Traveller.Trade.Umbrella)person.soleOffsets=k==6?new Vector2(.011f,.015f):new Vector2(.007f,.004f);
            crowd.Add(person);
        }
        void SaltGuest(int k,float u,float t,float a,float size,Traveller.Trade job=Traveller.Trade.None,float h=-1,float right=.004f){
            Vector2 pos=SaltToWorld(u,t);
            Guest(k,pos.x,pos.y,a-27.5f,size,h<0?SaltHeight(pos):h,job,right:right);
        }
        SaltGuest(3,.781f,3.082f,0,1,Traveller.Trade.Carry);
        SaltGuest(5,-.4145f,5.8624f,13,.97f,Traveller.Trade.None,3.433f,-.005f);
        SaltGuest(6,-1.49f,8.42f,85,1,Traveller.Trade.Talk,3.895f);
        SaltGuest(2,1.118f,8.133f,-71,.969f,Traveller.Trade.None,3.895f);
        SaltGuest(7,2.7655f,8.0756f,166,.991f,Traveller.Trade.Stall,3.8984f);
        SaltGuest(3,-.4145f,10.4258f,11,.961f,Traveller.Trade.None,3.895f);
        SaltGuest(7,.4315f,11.6116f,194,.971f,Traveller.Trade.Talk,3.94f);
        SaltGuest(6,3.1905f,6.1106f,-54,.937f,Traveller.Trade.Stall,4.069f);
        Guest(2,1.977f,1.092f,-64,.974f,.577f,Traveller.Trade.Tie);
        Guest(3,-4.89f,6.408f,98,.945f,.8924f,Traveller.Trade.Stall,right:.008f);
        Guest(6,-.263f,11.48f,171,.987f,.89f,Traveller.Trade.Umbrella);
        Guest(5,-2.182f,9.237f,51,1.029f,.8906f,Traveller.Trade.Talk);
        Guest(3,-2.381f,10.11f,-118,.986f,.901f,right:-.002f);
        Guest(7,-2.059f,18.083f,1.72f,1,.89f,Traveller.Trade.Carry);
        Guest(7,1.505f,42.411f,171,.973f,4.239f,Traveller.Trade.Umbrella);
        Guest(5,-2.647f,13.124f,112,1.037f,.8977f,left:-.001f);
        Guest(2,-2.555f,18.864f,-76,.936f,.8967f);
        Guest(6,-2.647f,22.556f,82,.962f,.8895f,right:-.001f);
        Guest(7,-2.512f,27.942f,147,1.011f);
        Guest(6,.285f,31.652f,-137,.991f,.905f,left:-.005f);
        int shoe=0;
        foreach(var local in crowd){
            var feet=local.root.position;
            if(feet.z>29f||feet.y<.75f||feet.y>3.89f)continue;
            shoes[shoe++]=new Vector4(feet.x,feet.y,feet.z,1);
            if(shoe>=shoes.Length)break;
        }
        Shader.SetGlobalVectorArray("_Traders",shoes);
        Guest(2,6.37f,42.54f,94,.98f,6.012f);
        Guest(5,13.211f,42.28f,-96,1.04f,5.784f);
    }
    Transform[] cords=new Transform[2];
    void Bell(){
        bell=new GameObject("缺耳的旧铃").transform;
        var model=Instantiate(Resources.Load<GameObject>("Foundry/NightBell")).transform;
        model.SetParent(bell,false);
        Bounds box=default;bool first=true;
        foreach(var m in model.GetComponentsInChildren<MeshRenderer>()){
            if(m.name.Contains("Clapper")){tongue=m.transform;tongueRest=tongue.localRotation;}
            m.sharedMaterial=art.Paint(m.name.Contains("Clapper")?"Iron":"Bronze");
            if(first){box=m.bounds;first=false;}else box.Encapsulate(m.bounds);
        }
        // 铃绳另挂在手和提环之间。两股共用一个低模圆柱，避免每帧创建网格。
        for(int i=0;i<2;i++){
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            piece.name="棉绳"+(i+1);
            // 圆柱自动附带胶囊碰撞体。显式引用具体类型，避免网页版在构建时将它裁掉。
            if(piece.TryGetComponent<CapsuleCollider>(out var capsule))capsule.enabled=false;
            piece.GetComponent<MeshRenderer>().sharedMaterial=art.Paint("BellCord");
            cords[i]=piece.transform;
        }
        float scale=.106f/box.size.x;
        model.localScale*=scale;
        model.localPosition=-(box.center+Vector3.up*(box.extents.y-.038f*box.size.x))*scale;
    }
    void Water(){
        var g=new GameObject("禾川水",typeof(MeshFilter),typeof(MeshRenderer));g.layer=4;
        var mesh=new Mesh{name="河面"};
        mesh.vertices=new Vector3[]{new Vector3(-5,0,-65),new Vector3(-5,0,141),new Vector3(45,0,141),new Vector3(45,0,-65)};
        mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateBounds();
        g.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=g.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
        water=new Material(WharfAssets.LoadShader("Water"));
        water.SetTexture("_Ripples",Ripples());renderer.sharedMaterial=water;
        mirror=new GameObject("实时倒影",typeof(Camera)).GetComponent<Camera>();
        mirror.clearFlags=CameraClearFlags.Skybox;mirror.cullingMask=~(1<<4);mirror.depth=eye.depth-8;mirror.nearClipPlane=.09f;mirror.farClipPlane=624;
        mirror.allowHDR=false;mirror.allowMSAA=false;
        var data=mirror.GetUniversalAdditionalCameraData();
        data.renderShadows=false;data.renderPostProcessing=false;data.requiresDepthTexture=false;data.requiresColorTexture=false;
    }
    void Reflect(){
        int size=Application.platform==RuntimePlatform.WebGLPlayer?496:796;
        float a=eye.aspect;
        int w=Mathf.Max(112,Mathf.RoundToInt(Mathf.Min(1,a)*size)),h=Mathf.Max(98,Mathf.RoundToInt(Mathf.Min(1,1/a)*size));
        if(!pool||pool.width!=w||pool.height!=h){
            if(pool){mirror.targetTexture=null;pool.Release();Destroy(pool);}
            pool=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){name="远山与渡火",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            pool.Create();mirror.targetTexture=pool;water.SetTexture("_Mirror",pool);
        }
        Vector3 p=eye.transform.position,v=eye.transform.forward;p.y=-p.y;v.y=-v.y;
        mirror.transform.SetPositionAndRotation(p,Quaternion.LookRotation(v,Vector3.up));
        mirror.fieldOfView=eye.fieldOfView;mirror.aspect=a;
    }
    void Halo(Vector4[] lamps,Transform anchor,bool fireflies){
        var g=new GameObject("灯火微尘",typeof(MeshFilter),typeof(MeshRenderer));g.transform.SetParent(anchor,false);
        var p=new List<Vector3>();var uv=new List<Vector4>();var c=new List<Color>();var tri=new List<int>();
        void Quad(Vector3 at,Color col,float s,float phase){
            int x=p.Count;
            for(int i=0;i<4;i++){
                p.Add(at);c.Add(col);uv.Add(new Vector4(i<2?-1:1,(i==1||i==2)?1:-1,s,phase));
            }
            tri.AddRange(new[]{x,x+1,x+2,x,x+2,x+3});
        }
        foreach(Vector4 a in lamps){
            float fade=hills&&a.z>84&&a.z<96?.631f:1;
            Quad(a,new Color(1,.34f,.073f,.265f*fade),1.204f*a.w,0);
            Quad(a,new Color(1,.427f,.119f,.517f*fade),.577f*a.w,0);
        }
        if(fireflies){
            var rnd=new System.Random(3167);
            float R(float a,float b){return Mathf.Lerp(a,b,(float)rnd.NextDouble());}
            for(int i=0;i<244;i++){
                Vector3 q=new Vector3(R(-4,10),R(.48f,6.98f),R(-3,45));
                Quad(q,new Color(1,.686f,.226f,.732f),R(.019f,.053f),R(.001f,16));
            }
        }
        var mesh=new Mesh();mesh.SetVertices(p);mesh.SetUVs(0,uv);mesh.SetColors(c);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();
        var box=mesh.bounds;box.Expand(4);mesh.bounds=box;g.GetComponent<MeshFilter>().sharedMesh=mesh;
        var m=g.GetComponent<MeshRenderer>();m.sharedMaterial=glow;m.shadowCastingMode=ShadowCastingMode.Off;
    }
    MaterialPropertyBlock passingInk;
    static readonly int FadeID=Shader.PropertyToID("_NearPerson");
    // 保留人物的正常投影和水中倒影，只淡开挡在主角与自由镜头之间的过路人。
    void OpenView(){
        bool free=act==Act.Street&&!visiting;
        var eyePoint=eye.transform.position;
        var axis=player.root.position+Vector3.up*1.02f-eyePoint;
        float inv=1f/Mathf.Max(.01f,axis.sqrMagnitude);
        void CheckPerson(Traveller t){
            var p=t.root.position+Vector3.up*(t.sitting?.641f:.936f);
            float ratio=Vector3.Dot(p-eyePoint,axis)*inv;
            float fog=0;
            if(free&&ratio>-.095f&&ratio<1){
                var off=p-eyePoint-axis*ratio;
                off.y*=.53f;
                float span=Mathf.Lerp(.986f,.731f,ratio);
                fog=(1-E(span-.311f,span,off.magnitude))*(1-E(.869f,1,ratio));
            }
            if(fog>.005f){
                passingInk.SetFloat(FadeID,fog);
                t.body.SetPropertyBlock(passingInk);
                if(t==clerk&&ledger)ledgerRenderer.SetPropertyBlock(passingInk);
            }else if(t.body.HasPropertyBlock()){
                t.body.SetPropertyBlock(null);
                if(t==clerk&&ledger)ledgerRenderer.SetPropertyBlock(null);
            }
        }
        CheckPerson(clerk);CheckPerson(heng);
        foreach(var person in crowd)CheckPerson(person);
        foreach(var person in onDeck)CheckPerson(person);
    }
    Renderer ledgerRenderer;
    void Lighting(float move){
        for(int i=0;i<ranked.Length;i++){ranked[i]=float.MaxValue;nearby[i]=Vector4.zero;}
        float ninth=float.MaxValue;
        Vector3 center=visiting?eye.transform.position+4.78f*eye.transform.forward:hills?player.root.position:Vector3.Lerp(player.root.position,heng.root.position,move*.38f);
        void Set(Vector3 pos,float k){
            float d=(pos-center).sqrMagnitude/(.46f+k);
            if(d>=ranked[7]){ninth=Mathf.Min(ninth,d);return;}
            ninth=ranked[7];
            int j=7;
            while(j>0&&ranked[j-1]>d){ranked[j]=ranked[j-1];nearby[j]=nearby[j-1];j--;}
            ranked[j]=d;nearby[j]=new Vector4(pos.x,pos.y,pos.z,k);
        }
        foreach(var l in art.lamps)Set(l,l.w);
        if(hills&&chimeBody){
            SpringFrame();
            for(int i=0;i<(visiting?Lanterns:lit);i++){
                float f=visiting?1:E(0,.87f,flameTime[i]);
                if(f>.016f)Set(lightAt[i],(.916f+.067f*Mathf.Sin(clockTime*4.52f+i*2.761f))*f);
            }
        }
        if(!hills){
            Set(ferry.TransformPoint(BoatLight),.694f);Set(ferry.TransformPoint(SternLight),.862f);
            if(wheel)wheel.rotation=Quaternion.Euler(0,51.3f,0)*Quaternion.AngleAxis(-clockTime*(360f/33.6f),Vector3.forward);
            MoveWithWind();
        }
        // 只在本帧取最近的八盏投光。越接近第九名，贡献越接近零，换灯时水面不会忽然闪光。
        if(ninth<float.MaxValue)
            for(int i=7;i>=0&&ranked[i]>.78f*ninth;i--)
                nearby[i].w*=1-E(.78f*ninth,ninth,ranked[i]);
        Shader.SetGlobalVectorArray(Watch,nearby);Shader.SetGlobalFloat(Tide,clockTime);
        Shader.SetGlobalVector("_GameEye",eye.transform.position);
        var feet=player.root.position;
        Shader.SetGlobalVector(Foot,new Vector4(feet.x,feet.y,feet.z,act==Act.Street&&!visiting?1:0));Shader.SetGlobalVector(Friend,hills?new Vector3(0,-300,0):heng.root.position);
        if(hills)return;
        OpenView();
        var b=ferry.position;Shader.SetGlobalVector(BoatPos,new Vector4(b.x,b.y,b.z,move));
        var bow=ferry.forward;
        var heading=new Vector2(bow.x,bow.z).normalized;
        Shader.SetGlobalVector(BoatAxis,new Vector4(heading.x,heading.y,heading.y,-heading.x));
        Reflect();
    }
    void OnDestroy(){
        ReleaseSpring();
        if(rippleMap)Destroy(rippleMap);
        if(pool){if(mirror)mirror.targetTexture=null;pool.Release();Destroy(pool);}
    }
}
