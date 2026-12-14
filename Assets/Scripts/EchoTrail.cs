using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class FerryWalk
{
    [System.Serializable]
    sealed class SpringSite{
        public float[] pivot,sites;
        public float level;
        public static Vector3 At(float[] a,int i=0)=>new Vector3(a[3*i],a[3*i+1],a[3*i+2]);
    }
    const int Lanterns=8;
    readonly Transform[] wick=new Transform[Lanterns];
    readonly Vector3[] lightAt=new Vector3[Lanterns];
    readonly float[] flameTime=new float[Lanterns];
    Transform chimeBody;
    Vector3 hinge;
    float poolLevel;
    Camera poolEye;
    RenderTexture reflection;
    Texture2D rippleMap;
    GameObject springAir;
    bool springActive,echoed,heardFalls;
    float echoTime=-1,listenTime;
    int lit;
    static readonly int SpringMirror=Shader.PropertyToID("_SpringMirror");
    static readonly int SpringReflection=Shader.PropertyToID("_SpringReflection");
    bool ByBell=>hills&&chimeBody&&player.root.position.z>138.26f;
    bool AtRest=>hills&&InShelter(Flat(player.root.position))&&player.root.position.x<4.13f;
    bool Returning=>Mathf.Abs(Mathf.DeltaAngle(0,yaw))>111;
    bool TimberFooting=>OnTrestle||hills&&player.root.position.z>120.32f&&player.root.position.z<138.76f;
    static bool InShelter(Vector2 p)=>p.y>=72.65f&&p.y<=75.394f&&p.x>=1.782f&&p.x<=5.622f;
    static Vector2 WoodenStop(Vector2 p)=>new Vector2(Mathf.Clamp(p.x,1.782f,5.622f),Mathf.Clamp(p.y,72.65f,75.394f));
    static float RestHeight(Vector2 p)=>7.39f+.031f*(p.y-74.18f);

    Texture2D Ripples(){
        if(rippleMap)return rippleMap;
        var data=Resources.Load<TextAsset>("Scape/Ripples");
        rippleMap=new Texture2D(512,512,TextureFormat.RGBA32,true,true){
            name="水面双层波纹",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=3};
        rippleMap.SetPixelData(data.bytes,0);rippleMap.Apply(true,true);
        Resources.UnloadAsset(data);
        return rippleMap;
    }
    void BuildSpring(Transform root){
        chimeBody=root.Find("听泉·九响铜钟");
        var text=Resources.Load<TextAsset>("Scape/Echo");
        if(!chimeBody||!text)return;
        var spring=JsonUtility.FromJson<SpringSite>(text.text);
        if(spring.sites.Length!=Lanterns*3)throw new System.IO.InvalidDataException("听泉洞引灯数量不符");
        hinge=SpringSite.At(spring.pivot);poolLevel=spring.level;
        for(int i=0;i<Lanterns;i++){
            wick[i]=root.Find("听泉·引灯"+(i+1));
            wick[i].gameObject.SetActive(false);
            lightAt[i]=SpringSite.At(spring.sites,i);
            var p=lightAt[i];Halo(new[]{new Vector4(p.x,p.y,p.z,.46f)},wick[i],false);
        }
        var surface=root.Find("听泉·伏流");
        surface.gameObject.layer=4;
        var sr=surface.GetComponent<Renderer>();sr.shadowCastingMode=ShadowCastingMode.Off;
        sr.sharedMaterial.SetTexture("_Ripples",Ripples());
        poolEye=new GameObject("潭中倒影",typeof(Camera)).GetComponent<Camera>();
        poolEye.enabled=false;poolEye.cullingMask=~(1<<4);poolEye.depth=eye.depth-7;
        poolEye.clearFlags=CameraClearFlags.SolidColor;poolEye.backgroundColor=new Color(.048f,.108f,.113f);
        poolEye.allowHDR=poolEye.allowMSAA=false;
        poolEye.nearClipPlane=.072f;poolEye.farClipPlane=74;
        var info=poolEye.GetUniversalAdditionalCameraData();
        info.renderShadows=false;info.renderPostProcessing=false;info.requiresDepthTexture=false;info.requiresColorTexture=false;
        springAir=GameObject.CreatePrimitive(PrimitiveType.Cube);
        springAir.name="天井下的水汽";springAir.layer=4;
        var hit=springAir.GetComponent<Collider>();hit.enabled=false;Destroy(hit);
        springAir.transform.SetPositionAndRotation(new Vector3(32,21,136),Quaternion.identity);
        springAir.transform.localScale=new Vector3(44,28,54);
        var mist=springAir.GetComponent<Renderer>();
        mist.sharedMaterial=new Material(WharfAssets.LoadShader("SpringMist"));
        mist.shadowCastingMode=ShadowCastingMode.Off;mist.receiveShadows=false;
        springAir.SetActive(false);
        Debug.Log($"[听泉] 钟轴 {hinge}，潭面高 {poolLevel:F2} 米，引灯 {Lanterns} 盏。");
    }
    void ResetEcho(){
        lit=0;echoed=heardFalls=false;echoTime=-1;listenTime=0;
        for(int i=0;i<Lanterns;i++)flameTime[i]=0;
    }
    // 只有人物过灯才改变进度。游览镜头可改变展示的灯火，不会替玩家敲钟。
    void WalkEcho(float dt){
        if(!chimeBody)return;
        var p=player.root.position;
        if(echoed)echoTime+=dt;
        listenTime=Mathf.Max(0,listenTime-dt);
        while(lit<Lanterns&&p.z>=lightAt[lit].z-1.92f){
            flameTime[lit]=0;
            if(dt>0)Play("Chime",.056f+.008f*lit);
            lit++;
        }
        for(int i=0;i<lit;i++)flameTime[i]=Mathf.Min(1,flameTime[i]+dt*2.65f);
    }
    bool EchoAction(){
        if(autoWalk)return false;
        if(AtRest&&!heardFalls){
            heardFalls=true;listenTime=5.27f;faceFalls=true;
            yaw=-13.22f;pitch=-8.36f;manualLook=aligning=1;
            Play("Chime",.161f);return true;
        }
        if(!ByBell||Returning)return false;
        if(!echoed){
            if(lit<Lanterns)return false;
            echoed=true;echoTime=0;
            Play("Echo");
            Debug.Log("[听泉] 八盏灯满，钟声入江。");
            return true;
        }
        if(echoTime>1.15f)Cross();
        return true;
    }
    void SpringFrame(){
        if(!chimeBody)return;
        float at=visiting?visitTime-(855f-1)/24f:echoTime;
        int count=visiting?Lanterns:lit;
        for(int i=0;i<Lanterns;i++){
            var g=wick[i].gameObject;
            if(g.activeSelf!=(i<count))g.SetActive(i<count);
        }
        var q=Quaternion.AngleAxis(at<0?0:6.11f*Mathf.Exp(-.31f*at)*Mathf.Sin(2.37f*at),Vector3.right);
        chimeBody.SetPositionAndRotation(hinge-q*hinge,q);
        var view=eye.transform;
        bool inside=hills&&view.position.z>100&&view.position.x>8;
        SpringDepth(inside);
        bool visible=inside&&view.position.z>103&&view.position.y>poolLevel+.04f;
        poolEye.enabled=visible;
        Shader.SetGlobalVector(SpringMirror,new Vector4(visible?1:0,count/(float)Lanterns,at,poolLevel));
        if(!visible)return;
        float a=eye.aspect;
        int budget=Application.platform==RuntimePlatform.WebGLPlayer?512:896;
        int w=Mathf.Max(160,Mathf.RoundToInt(Mathf.Min(1,a)*budget));
        int h=Mathf.Max(104,Mathf.RoundToInt(Mathf.Min(1,1/a)*budget));
        if(!reflection||reflection.width!=w||reflection.height!=h){
            ReleaseSpring();
            reflection=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){
                name="伏流与悬楼",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            reflection.Create();poolEye.targetTexture=reflection;
            Shader.SetGlobalTexture(SpringReflection,reflection);
        }
        var p=view.position;var f=view.forward;p.y=2*poolLevel-p.y;f.y=-f.y;
        poolEye.transform.SetPositionAndRotation(p,Quaternion.LookRotation(f,Vector3.up));
        poolEye.fieldOfView=eye.fieldOfView;poolEye.aspect=a;poolEye.ResetProjectionMatrix();
        // 镜头反射过水面后，只画水面上方，防止石基和潭底漫过倒影。
        var basis=poolEye.worldToCameraMatrix;
        var pt=basis.MultiplyPoint(new Vector3(0,poolLevel+.014f,0));
        var n=basis.MultiplyVector(Vector3.up).normalized;
        var plane=new Vector4(n.x,n.y,n.z,-Vector3.Dot(pt,n));
        poolEye.projectionMatrix=poolEye.CalculateObliqueMatrix(plane);
    }
    void SpringDepth(bool inside){
        if(inside==springActive)return;
        springActive=inside;
        if(springAir)springAir.SetActive(inside);
        eye.GetUniversalAdditionalCameraData().requiresDepthTexture=inside;
        if(!inside&&poolEye)poolEye.enabled=false;
    }
    void ReleaseSpring(){
        if(reflection){
            if(poolEye)poolEye.targetTexture=null;
            reflection.Release();Destroy(reflection);
        }
    }
    string RidgeTask(){
        if(ByBell)return echoed?"EchoAnswer":"EchoStrike";
        if(player.root.position.z>89.7f)return lit==Lanterns?"EchoReach":"EchoSeek";
        if(AtRest)return heardFalls?"EchoRest":"EchoHear";
        return Panorama?"Listen":OnTrestle?"Span":AtFork?"Choice":player.root.position.z>59?"Lodge":"Wander";
    }
    string RidgeAction(){
        if(ByBell&&!Returning)return echoed?(echoTime>1.15f?"EchoLeave":"EchoWait"):"EchoRing";
        if(AtRest)return heardFalls?"Down":"EchoListen";
        if(Panorama||AtPass||player.root.position.z>92&&Returning)return "Down";
        return AtFork?(LookingAtBridge?"TakeBridge":"TakeSteps"):"Climb";
    }
    void DrawEcho(float x,float y){
        if(player.root.position.z>89.7f){
            for(int i=0;i<Lanterns;i++){
                float k=i<lit?flameTime[i]:0;
                float peak=1+Mathf.Sin(k*Mathf.PI)*.73f;
                Gem(x+7+17*i,y+26,6.4f*peak,Color.Lerp(new Color(.54f,.564f,.537f,.55f),Coin,k));
            }
        }
        if(listenTime>0)Say(null,"EchoHint",E(0,.4f,listenTime)*E(5.27f,4.71f,listenTime));
        if(echoed&&echoTime<6.18f)Say(null,"EchoReply",E(.27f,1.05f,echoTime)*E(6.18f,5.47f,echoTime));
    }
}
