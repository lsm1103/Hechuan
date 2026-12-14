using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;

public sealed partial class FerryWalk {
    // 只由带验收参数的桌面播放器进入。沿用正式输入逻辑和同一个时钟。
    bool recording;
    readonly List<string> cues=new List<string>();
    void SaveAir(AudioSource a){
        cues.Add(string.Format(CultureInfo.InvariantCulture,"{0:F5}\t{1}\t{2:F5}\t{3:F5}",clockTime,a.clip.name,a.volume,a.panStereo));
    }
    void Cue(string clip,float amplitude){
        if(!recording)return;
        cues.Add(string.Format(CultureInfo.InvariantCulture,"{0:F5}\t{1}\t{2:F5}",clockTime,clip,amplitude));
    }
#if UNITY_STANDALONE_OSX || UNITY_EDITOR
    IEnumerator Film(string folder,bool frames){
        const int rate=30;
        Directory.CreateDirectory(folder);
        var end=new WaitForEndOfFrame();
        yield return new WaitForSecondsRealtime(.54f);
        Restart();recording=frames;SoundField(0);
        int ready=0,tail=0;
        string name=frames?"逐帧记录":"实时测量";
        int count=0;float begin=Time.realtimeSinceStartup;
        var timing=new List<float>();var scenes=new List<int>();
        float previous=begin;
        var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        Application.targetFrameRate=frames?60:-1;
        for(int i=0;i<rate*62;i++){
            float t=i/(float)rate;
            Vector2 controls=Vector2.zero;
            bool run=false;
            if(act==Act.Street){
                if(i>=49&&i<155)controls=Vector2.up;
                if(i==77)Jump();
                if(i>=70&&i<129)run=true;
                if(i==158){manualLook=4;}
                if(i>=158&&i<189)yaw=Mathf.LerpAngle(yaw,32.7f,.083f);
                if(i==197)ActionKey();
            }else if(act==Act.Ready){
                if(++ready>=49)ActionKey();
            }else if(act==Act.End){
                if(++tail>61)break;
            }
            Tick(1f/rate,controls,run);
            yield return end;
            if(frames){
                frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,i.ToString("D4")+".jpg"),frame.EncodeToJPG(94));
            }else{
                float now=Time.realtimeSinceStartup;
                if(i>=rate){timing.Add(now-previous);scenes.Add((int)act);}
                previous=now;
            }
            count++;
        }
        Destroy(frame);
        float seconds=Time.realtimeSinceStartup-begin;
        Debug.Log($"[渡口] {name} {count} 帧，{seconds:F2} 秒，剧情状态 {(int)act}");
        File.WriteAllLines(Path.Combine(folder,"声音时序.tsv"),cues);
        var lines=new List<string>();
        lines.Add($"{name}，{Screen.width}×{Screen.height}，{SystemInfo.graphicsDeviceName}，共 {count} 帧。");
        if(!frames){
            for(int k=-1;k<7;k++){
                var durations=new List<float>();float sum=0;
                for(int j=0;j<timing.Count;j++)if(k<0||scenes[j]==k){sum+=timing[j];durations.Add(timing[j]);}
                if(durations.Count<5)continue;
                durations.Sort();
                var phase=k==-1?"全部":new[]{"行走","问话","对话","停步","举铃","渡船","尾声"}[k];
                lines.Add($"{phase}，{durations.Count} 帧，用时 {sum:F3} 秒，均值 {durations.Count/sum:F1} 帧每秒，帧间隔中位数 {durations[durations.Count/2]*1000:F1} 毫秒，九十五分位 {durations[(int)(durations.Count*.95f)]*1000:F1} 毫秒。");
            }
        }
        lines.Add($"船行至 {ferry.position.z:F1} 米，结束状态为 {(act==Act.End?"过桥":"中途")}。");
        File.WriteAllLines(Path.Combine(folder,"演练.txt"),lines);
        Application.Quit(act==Act.End?0:2);
    }
#endif
}
