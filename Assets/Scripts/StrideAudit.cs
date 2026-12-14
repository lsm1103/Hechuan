#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class FerryWalk
{
    // 用同一条实际路径抽查。地面可以在世界零点上下，摆腿净空应只与脚下地形有关。
    IEnumerator CheckStride(string dir,string[] args){
        Directory.CreateDirectory(dir);
        yield return new WaitForSecondsRealtime(.31f);
        hideInk=true;
        const float dt=1f/60;
        bool capture=Array.IndexOf(args,"-strideFrames")>=0;
        bool ok=true;
        using(var msg=new StreamWriter(Path.Combine(dir,"山路步态.txt")))
        using(var file=new StreamWriter(Path.Combine(dir,"取样.tsv"))){
            file.WriteLine("次序\t帧\t步相\t行程\t地面\t髋高\t左踝\t右踝\t左膝\t右膝\t朝向\t相机高\t实际速度");
            for(int test=0;test<4;test++){
                if(test==3)ChangeScene(false,true);else Restart();
                bool run=test==2;
                if(test!=0){ChooseSlope();autoWalk=true;}
                float[] clearance={0,0},jump={0,0},hipJerk={0,0};
                int[] count={0,0};
                Vector3 prev=default,vel=default;
                for(int frame=0;frame<(test==3?820:run?1730:4120);frame++){
                    Tick(dt,test==0?Vector2.up:Vector2.zero,run);
                    if(act!=Act.Street||test!=0&&!autoWalk&&frame>60)break;
                    float ground=Tread(player.root.position);
                    var b=player.bone;
                    float left=b[13].position.y,right=b[22].position.y;
                    float l=left-Tread(b[13].position),r=right-Tread(b[22].position);
                    var p=new Vector3(left,right,b[0].position.y);
                    var d=p-prev;
                    int k=ground<0?0:1;
                    if(frame>15&&speed>1){
                        count[k]++;
                        clearance[k]=Mathf.Max(clearance[k],Mathf.Max(l,r));
                        jump[k]=Mathf.Max(jump[k],Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.y)));
                        hipJerk[k]=Mathf.Max(hipJerk[k],Mathf.Abs(d.z-vel.z));
                    }
                    file.WriteLine($"{test}\t{frame}\t{player.stepTime:F6}\t{travelled:F5}\t{ground:F5}\t{p.z:F6}\t{l:F6}\t{r:F6}\t{b[12].position.y:F6}\t{b[21].position.y:F6}\t{player.root.eulerAngles.y:F3}\t{eye.transform.position.y:F5}\t{speed:F4}");
                    prev=p;vel=d;
                    if(capture&&test==0&&frame>=278&&frame<354){
                        yield return new WaitForEndOfFrame();
                        var tex=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(dir,frame+".jpg"),tex.EncodeToJPG(95));Destroy(tex);
                    }
                    if((frame&255)==0)yield return null;
                }
                string title=new[]{"步行","循路","奔跑","下埠"}[test];
                for(int k=0;k<2;k++){
                    if(count[k]==0)continue;
                    msg.WriteLine($"{title}　{(k==0?"低于零点":"高于零点")}　走动 {count[k]} 帧　峰值踝高 {100*clearance[k]:F2} 厘米　单帧踝高变化 {100*jump[k]:F2} 厘米　髋部单帧位移突变 {100*hipJerk[k]:F2} 厘米");
                    if(!run&&k==0)ok&=jump[k]<.058f&&clearance[k]<.31f;
                }
                if(test<3)ok&=count[0]>150&&count[1]>700;
            }
            msg.WriteLine(ok?"山路前段步态复查通过":"需复看脚踝曲线");
        }
        Application.Quit(ok?0:6);
    }
}
#endif
