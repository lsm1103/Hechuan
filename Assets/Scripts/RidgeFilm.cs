#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class FerryWalk
{
    IEnumerator ViewFilm(string folder,string[] args){
        bool frames=Array.IndexOf(args,"-saveFrames")>=0;
        bool measure=Array.IndexOf(args,"-measure")>=0;
        bool step=Array.IndexOf(args,"-bridge")>=0;
        Directory.CreateDirectory(folder);
        yield return new WaitForSecondsRealtime(.71f);
        Restart();recording=frames;SoundField(0);
        var end=new WaitForEndOfFrame();
        var durations=new List<float>();
        var check=new List<string>();
        int frame=0,rest=0,rate=30;
        var pixels=frames?new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false):null;
        Application.targetFrameRate=measure?-1:60;
        float lastTime=Time.realtimeSinceStartup;
        float jump=0,maxAngle=0,maxSpeed=0,rangeMin=20,maxDolly=0;int fastest=0;
        var cam=eye.transform;
        bool forked=false;
        for(frame=0;frame<rate*115;frame++){
            if(frame==44)ActionKey();
            if(frame==80)hideInk=true;
            if(!forked&&player.root.position.z>52.73f){
                forked=true;rest=47;
                ActionKey();
            }
            if(rest>0){
                if(step&&rest<22)Look(new Vector2(-11,0));
                if(--rest==0)ActionKey();
            }
            Vector3 prev=cam.position;float before=armLength;
            var dir=cam.rotation;
            Tick(1f/rate,Vector2.zero,(frame>=129&&player.root.position.z<47)||(forked&&player.root.position.z>56&&player.root.position.z<78));
            jump=Quaternion.Angle(dir,cam.rotation);
            float motion=Vector3.Distance(cam.position,prev)*rate;
            if(motion>maxSpeed){maxSpeed=motion;fastest=frame;}
            maxDolly=Mathf.Max(maxDolly,Mathf.Abs(before-armLength)*rate);
            maxAngle=Mathf.Max(maxAngle,jump);
            rangeMin=Mathf.Min(rangeMin,armLength);
            yield return end;
            if(frames){
                pixels.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,frame.ToString("D4")+".jpg"),pixels.EncodeToJPG(95));
            }else if(!measure&&frame%28==0){
                var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,frame.ToString("D4")+".jpg"),t.EncodeToJPG(91));Destroy(t);
            }
            float time=Time.realtimeSinceStartup;
            if(frame>rate)durations.Add(time-lastTime);
            lastTime=time;
            if(frame%60==0||jump>6||motion>12||Mathf.Abs(before-armLength)*rate>5)check.Add($"第 {frame} 帧，位置 {player.root.position}，转角 {jump:F2}°，镜头臂长 {armLength:F2} 米。");
            if(forked&&!autoWalk&&rest==0&&(AtPass||Panorama)){
                if(++stopFrames>57)break;
            }
        }
        if(pixels)Destroy(pixels);
        float total=0;foreach(var dt in durations)total+=dt;
        durations.Sort();
        var lines=new List<string>();
        lines.Add($"{(frames?"逐帧记录":measure?"实时测量":"机位抽样")}　{Screen.width}×{Screen.height}　{SystemInfo.graphicsDeviceName}　{frame+1} 帧");
        if(measure)lines.Add($"均值 {durations.Count/total:F1} 帧每秒，帧间隔中位数 {durations[durations.Count/2]*1000:F1} 毫秒，九十五分位 {durations[(int)(durations.Count*.95f)]*1000:F1} 毫秒。");
        lines.Add($"等步长模拟单帧最大转角 {maxAngle:F2}°，最短臂长 {rangeMin:F2} 米，镜头最大移速 {maxSpeed:F2} 米每秒（第 {fastest} 帧），最大推拉速度 {maxDolly:F2} 米每秒，行程 {travelled:F1} 米。");
        lines.Add(AtPass?"抵达听泉洞钟台。":Panorama?"抵达听瀑台。":"未走到终点。");
        File.WriteAllLines(Path.Combine(folder,"演练.txt"),lines);
        File.WriteAllLines(Path.Combine(folder,"镜头记录.txt"),check);
        File.WriteAllLines(Path.Combine(folder,"声音时序.tsv"),cues);
        Application.Quit((step?Panorama:AtPass)&&maxAngle<4.25f?0:4);
    }
    int stopFrames;
}
#endif
