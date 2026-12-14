#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class FerryWalk
{
    // 用分辨率较低的游戏窗口，核对通过同一留影函数取得的原生大图。
    IEnumerator CheckPostcards(string folder,string[] args){
        Directory.CreateDirectory(folder);
        yield return null;
        var report=new StringBuilder("游山 · 留影实测\n");
        var csv=new StringBuilder("编号,原镜,定格帧,横向,高度,纵深,朝右,朝上,朝前,焦距毫米,可移动米,平移实测米\n");
        var pipe=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        float scale=pipe.renderScale;
        float initialScale=scale;
        void Check(bool ok,string s){
            report.AppendLine((ok?"通过　":"未通过　")+s);
            File.WriteAllText(Path.Combine(folder,"留影实测.txt"),report.ToString());
            if(!ok){Application.Quit(3);throw new InvalidDataException(s);}
        }
        int selected=Array.IndexOf(args,"-sceneNo");
        selected=selected<0?0:int.Parse(args[selected+1]);
        IEnumerator Capture(string name){
            lastPicture=null;
            var eyePoint=eye.transform.position;var axis=eye.transform.forward;
            var field=eye.fieldOfView;float time=visitTime;
            var active=eye.targetTexture;
            yield return PrintView(folder,name);
            bool restore=!exposing&&eye.targetTexture==active&&eyePoint==eye.transform.position&&axis==eye.transform.forward&&
                Mathf.Abs(field-eye.fieldOfView)<.0001f&&time==visitTime&&Mathf.Abs(pipe.renderScale-scale)<.0001f;
            Check(restore&&lastPicture==Path.Combine(folder,name+".png")&&File.Exists(lastPicture)&&
                  new FileInfo(lastPicture).Length>20000,name+"　文件已写，目标、角度、时间及画幅比例复原");
        }
        var position=player.root.position;
        EnterTour();ToggleStill();
        previewDolly=true;
        report.AppendLine($"测试窗口 {Screen.width} × {Screen.height}，保留控制界面，留影单独请求一次相机绘制。");
        // 只影响命令行取景测试，可从检查目录试放新的测量结果，再决定是否更新工程。
        var candidate=Path.Combine(folder,"试拍机位.json");
        if(Array.IndexOf(args,"-tryView")>=0&&File.Exists(candidate)){
            viewRoom=JsonUtility.FromJson<ViewRoom>(File.ReadAllText(candidate));
            report.AppendLine("本次使用试拍机位。");
        }
        int n=0;
        for(int i=0;i<map.shots.Length;i++){
            if(selected>0&&selected!=i+1)continue;
            NextVista(i-currentVista);
            int id=i+1;
            if(id==8){
                ChangeQuality();
                scale=pipe.renderScale;
                float expected=Mathf.Clamp(Mathf.Sqrt(3686400f/(Screen.width*(float)Screen.height)),.537f,2f);
                yield return new WaitForEndOfFrame();
                Check(fineView&&Mathf.Abs(expected-scale)<.009f,$"精细画质，窗口 {Screen.width} × {Screen.height}，主相机渲染倍率 {scale:F3}");
            }
            if(i==0||i==7||i==12)yield return Capture($"原镜-{id:00}");
            SwitchAngle();
            var shot=Alternative;
            float mm=18f/(eye.aspect*Mathf.Tan(.5f*eye.fieldOfView*Mathf.Deg2Rad));
            var p=eye.transform.position;var f=eye.transform.forward;
            var bearing=(SpringSite.At(shot.aim)-SpringSite.At(shot.eye)).normalized;
            int frame=Mathf.RoundToInt(visitTime*map.rate)+1;
            Check(otherAngle&&currentVista==i&&Vector3.Distance(p,SpringSite.At(shot.eye))<.0001f&&
                  Vector3.Distance(f,bearing)<.0001f&&Mathf.Abs(shot.lens-mm)<.001f&&tripZoom==1&&tripHold,
                  $"第 {id:00} 景　机位与光轴符合，焦距 {mm:F3} 毫米，第 {frame} 帧");
            yield return Capture($"别景-{id:00}");
            if(id==8){
                ChangeQuality();
                scale=pipe.renderScale;
                Check(!fineView&&Mathf.Abs(scale-initialScale)<.001f,$"留影后切回原倍率 {scale:F3}，眼位未变");
            }
            if(i==8){
                yield return Capture("重复-09");
                // 只动水面着色器的钟声时间，保持钟摆、光、风和视点不变，以定位水环的画面贡献。
                var state=Shader.GetGlobalVector(SpringMirror);
                var without=state;without.z=-1;
                Shader.SetGlobalVector(SpringMirror,without);
                yield return Capture("静潭-09");
                Shader.SetGlobalVector(SpringMirror,state);
            }
            MoveView(Vector3.right,1.05f);ShowFrame(visitTime);
            float moved=Vector3.Distance(eye.transform.position,p);
            bool room=moved>.01f&&moved<=floorRadius+.0001f;
            foreach(var dir in ViewTestAxes){
                shift=dir*15;ShowFrame(visitTime);
                room&=Mathf.Abs(Vector3.Distance(p,eye.transform.position)-floorRadius)<.0001f;
            }
            csv.AppendLine(FormattableString.Invariant($"{id},{map.shots[i].name},{frame},{p.x:F7},{p.y:F7},{p.z:F7},{f.x:F7},{f.y:F7},{f.z:F7},{mm:F6},{floorRadius:F4},{moved:F4}"));
            CenterView();ShowFrame(visitTime);
            Check(room&&Vector3.Distance(eye.transform.position,p)<.0001f,
                $"六向限位与回正，半径 {floorRadius:F3} 米，向右实移 {moved:F3} 米");
            SwitchAngle();n++;
        }
        File.WriteAllText(Path.Combine(folder,"留影机位.csv"),csv.ToString(),new UTF8Encoding(true));
        SwitchAngle();NextVista(1);
        Check(otherAngle&&tripHold,"在别景内直接切换到下一景");
        ToggleStill();
        Check(!otherAngle&&!tripHold&&returnTime==0,"继续游山时回原镜运动，无跨墙平移");
        LeaveTour();previewDolly=false;
        Check(WalkerVisible(true)&&hills&&!visiting&&Vector3.Distance(position,player.root.position)<.0001f,
            $"检查 {n} 个别景，返回山口，人物在原处");
        Application.Quit(0);
    }
}
#endif
