using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class FerryWalk
{
    const int PrintSize=2560;
    bool exposing;
    float noticeUntil;
    string pictureNotice;
    Rect PhotoRect()=>Slim?new Rect(W-99,22,78,48):new Rect(W-153,22,118,48);

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int HechuanPhoto(byte[] data,int length,string name,string scene,int width,int height);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int HechuanPhotoOpen();
    bool reviewing;
#else
    string lastPicture;
#endif
    bool PhotoBusy(){
        if(exposing)return true;
#if UNITY_WEBGL && !UNITY_EDITOR
        if(reviewing){
            reviewing=HechuanPhotoOpen()!=0;
            // 关闭预览的按键和手指不要同时触发退出游山。
            if(!reviewing){ResetPointer();vistaFinger=0;trackDragging=false;pinch=0;}
            return true;
        }
#endif
        return false;
    }
    void DrawShutter(){
        var r=PhotoRect();
        RectInk(r,Alpha(Night,.72f));
        Line(r.x+8,r.yMax-2,r.width-16,1,Alpha(Coin,.64f));
        bool key=!touch&&!Slim;
        Word(key?"VistaPhotoKey":"VistaPhoto",r.center.x,r.center.y,key?72:43,Coin);
    }
    void PhotoNotice(){
        if(silentRun||string.IsNullOrEmpty(pictureNotice)||Time.unscaledTime>=noticeUntil)return;
        float a=Mathf.Clamp01((noticeUntil-Time.unscaledTime)*2.6f);
        float w=Mathf.Min(344,W-36);
        float y=touch?166:114;
        RectInk(new Rect((W-w)*.5f-36,y-39,w+72,78),Alpha(Night,a*.84f),shadowInk);
        Word(pictureNotice,W*.5f,y,Mathf.Min(art.lettering[pictureNotice].width*.395f,w),Alpha(Paper,a));
    }
    void Photograph(){
        if(!visiting||exposing)return;
        if(!tripHold)ToggleStill();
        trackDragging=false;vistaFinger=0;
        StartCoroutine(PrintView());
    }
    // 读取的是同一机位重新绘制的颜色缓冲。保留屏幕长宽比，常见横屏固定输出 2560 × 1440。
    // 水面倒影和照明在本帧的主相机之前已经更新。界面由 OnGUI 绘制，不进入这次相机请求。
    byte[] RenderPhoto(out int w,out int h){
        float aspect=eye.aspect;
        if(Mathf.Abs(aspect-16/9f)<.002f)aspect=16/9f;
        w=aspect>=1?PrintSize:Mathf.Max(1,Mathf.RoundToInt(PrintSize*aspect));
        h=aspect>=1?Mathf.Max(1,Mathf.RoundToInt(PrintSize/aspect)):PrintSize;
        if(SystemInfo.maxTextureSize<PrintSize)throw new InvalidOperationException("设备支持的贴图尺寸小于留影所需的长边");
        var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if(!pipeline)throw new InvalidOperationException("缺少通用渲染管线");
        var previous=RenderTexture.active;
        var target=eye.targetTexture;
        float scale=pipeline.renderScale;
        var output=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){
            name="留影",useMipMap=false,autoGenerateMips=false,antiAliasing=Mathf.Clamp(pipeline.msaaSampleCount,1,4)
        };
        Texture2D rgb=null;
        try{
            output.antiAliasing=SystemInfo.GetRenderTextureSupportedMSAASampleCount(output.descriptor);
            if(!output.Create())throw new InvalidOperationException("无法分配留影画幅");
            if(scale!=1f)pipeline.renderScale=1f;
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=output};
            RenderPipeline.SubmitRenderRequest(eye,request);
            RenderTexture.active=output;
            rgb=new Texture2D(w,h,TextureFormat.RGB24,false);
            rgb.ReadPixels(new Rect(0,0,w,h),0,0,false);
            return rgb.EncodeToPNG();
        }finally{
            if(eye.targetTexture!=target)eye.targetTexture=target;
            RenderTexture.active=previous;
            if(scale!=1f)pipeline.renderScale=scale;
            if(rgb)Destroy(rgb);
            output.Release();Destroy(output);
        }
    }
    IEnumerator PrintView(string testFolder=null,string testName=null){
        exposing=true;pictureNotice=null;
        yield return new WaitForEndOfFrame();
        try{
            var image=RenderPhoto(out int w,out int h);
            if(image==null||image.Length<1024)throw new InvalidDataException("留影没有生成有效的图像");
            string scene=map.shots[currentVista].name;
            string view=otherAngle?"别景":"主镜";
            string name=(testName??$"第九声-{currentVista+1:00}-{scene}-{view}-{DateTime.Now:yyyyMMdd-HHmmss-fff}")+".png";
#if UNITY_WEBGL && !UNITY_EDITOR
            reviewing=HechuanPhoto(image,image.Length,name,scene+" · "+view,w,h)!=0;
            if(!reviewing)throw new IOException("网页没有打开留影预览");
#else
            // 存到应用旁边，重建应用不会碰到留影。运行检查时只用传入的临时目录。
            string parent=Application.isEditor?Path.Combine(Application.dataPath,"../../运行版本"):Path.Combine(Application.dataPath,"../..");
            string folder=testFolder??Path.GetFullPath(Path.Combine(parent,"留影"));
            Directory.CreateDirectory(folder);
            var filename=Path.Combine(folder,name);
            using(var file=new FileStream(filename,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(image,0,image.Length);
            lastPicture=filename;
            pictureNotice="VistaSaved";
#endif
            Debug.Log($"[留影] {scene}　{w} × {h}　{image.Length} 字节　{name}");
        }catch(Exception ex){
            Debug.LogWarning("[留影] "+ex.Message);
            pictureNotice="VistaFailed";
        }finally{
            noticeUntil=Time.unscaledTime+2.65f;
            exposing=false;
        }
    }
}
