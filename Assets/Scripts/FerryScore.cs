using UnityEngine;
using System.Collections.Generic;

public sealed partial class FerryWalk
{
    // 音乐和现场声分开。场内乐句可以单独关掉，铜铃与脚下的反馈仍保留。
    readonly Dictionary<string,AudioClip> music=new Dictionary<string,AudioClip>();
    AudioSource bed,voice,melody,forest,cascade,mill,score;
    AudioSource[] buses;
    const float VoiceGain=.829f, FarewellGain=.184f;
    float nextEar,noticeTime,scoreLevel=1;
    bool noScore;
#if UNITY_WEBGL && !UNITY_EDITOR
    bool waitingForAudio,webGesture;
#endif
    int footIndex;
    static readonly float[] ShoeWeight={.92f,1.02f,.83f,.966f,.95f,.862f,1.061f,.871f,.96f,1.028f,.898f,.928f};
    static readonly int[] ShoeColor={0,4,4,0,4,0,0,4,4,4,0,0};

    AudioSource Channel(float volume,bool loop,string clip=null){
        var a=gameObject.AddComponent<AudioSource>();
        a.playOnAwake=false;a.loop=loop;a.spatialBlend=0;a.volume=volume;
#if !UNITY_WEBGL || UNITY_EDITOR
        if(clip!=null)a.clip=music[clip];
#endif
        return a;
    }
    void Sounds(){
        foreach(var a in Resources.LoadAll<AudioClip>("Sound"))music[a.name]=a;
        music["Chime"]=Resources.Load<AudioClip>("Foundry/Chime");
        voice=Channel(VoiceGain,false);
        melody=Channel(FarewellGain,false,"Return");
        bed=Channel(0,true,"River");
        forest=Channel(0,true,"Breeze");
        cascade=Channel(0,true,"Cascade");
        mill=Channel(0,true,"Mill");
        score=Channel(0,true,hills?"Mist":"Wharf");
        buses=new[]{bed,voice,melody,forest,cascade,mill,score};
#if UNITY_WEBGL && !UNITY_EDITOR
        StartCoroutine(PrepareWebAudio());
#else
        WakeAudio();
#endif
    }
#if UNITY_WEBGL && !UNITY_EDITOR
    // 浏览器异步解码音频。先登记玩家的第一次操作，待声源就绪后再启动循环。
    System.Collections.IEnumerator PrepareWebAudio(){
        waitingForAudio=true;
        foreach(var clip in music.Values)
            if(clip&&clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
        int ready=0;
        float until=Time.realtimeSinceStartup+20;
        do{
            yield return null;
            ready=0;
            foreach(var clip in music.Values)
                if(clip&&clip.loadState==AudioDataLoadState.Loaded)ready++;
        }while(ready<music.Count&&Time.realtimeSinceStartup<until);
        waitingForAudio=false;
        void Attach(AudioSource bus,string key){
            var sound=music[key];
            if(sound&&sound.loadState==AudioDataLoadState.Loaded)bus.clip=sound;
        }
        Attach(melody,"Return");Attach(bed,"River");Attach(forest,"Breeze");
        Attach(cascade,"Cascade");Attach(mill,"Mill");Attach(score,hills?"Mist":"Wharf");
        Debug.Log($"[声场] 网页解码完成 {ready}/{music.Count}。");
        if(webGesture)WakeAudio();
    }
#endif
    void WakeAudio(){
        if(started||silentRun)return;
#if UNITY_WEBGL && !UNITY_EDITOR
        webGesture=true;
        if(waitingForAudio)return;
#endif
        started=true;
#if UNITY_WEBGL && !UNITY_EDITOR
        foreach(var bus in buses)if(bus.loop&&bus.clip)bus.Play();
#else
        foreach(var bus in buses)if(bus.loop)bus.Play();
#endif
    }
    void Silence(){
        muted=!muted;
        foreach(var bus in buses)bus.mute=muted;
    }
    void ToggleScore(){
        noScore=!noScore;
        noticeTime=1.61f;
    }
    void ResetSound(){
        voice.Stop();melody.Stop();nextEar=0;footIndex=0;
        noticeTime=0;scoreLevel=noScore?0:1;
        var cue=music[hills?"Mist":"Wharf"];
#if UNITY_WEBGL && !UNITY_EDITOR
        if(waitingForAudio||cue.loadState!=AudioDataLoadState.Loaded)return;
#endif
        if(score.clip!=cue){
            score.Stop();score.clip=cue;score.volume=0;
            if(started&&!silentRun)score.Play();
        }
    }
    // 离开一个场景时先让声音隐入转场，再从新地点淡入，避免水车声突然截断。
    void DimSound(float factor){
        foreach(var bus in buses)bus.volume*=Mathf.Clamp01(factor);
    }
    void SoundField(float dt){
        Vector3 listener=visiting?eye.transform.position:player.root.position;
        float cave=hills?E(89.41f,103.4f,listener.z):0;
        Vector3 source=hills?(cave>.5f?new Vector3(40.47f,8.59f,146.44f):
            listener.z<59?new Vector3(-1.676f,2.98f,48.527f):new Vector3(.924f,11.75f,93.43f)):
            new Vector3(14.63f,3.108f,20.72f);
        var to=source-listener;
        float distance=to.magnitude;
        float side=Vector3.Dot(eye.transform.right,to.normalized);
        float mix=dt>0?Damp(3.452f,dt):1;
        float rush=hills?1-E(16,77,distance):1-E(8,32,distance);
        float hush=act==Act.Street?1:act==Act.Ring?.24f:act==Act.Ready?.42f:.59f;
        float fade=1-E(0,1,curtain);
        noticeTime=Mathf.Max(0,noticeTime-dt);
        scoreLevel=Mathf.MoveTowards(scoreLevel,noScore?0:1,dt*3.15f);
        void Bring(AudioSource bus,float level,float pan){
            bus.volume=Mathf.Lerp(bus.volume,level*fade,mix);
            if(Application.platform!=RuntimePlatform.WebGLPlayer)
                bus.panStereo=Mathf.Lerp(bus.panStereo,pan,mix);
        }
        voice.volume=VoiceGain*fade;
        melody.volume=FarewellGain*scoreLevel*fade;
        Bring(forest,hills?.102f-.094f*cave:.018f,0);
        Bring(bed,hills?.019f+.067f*cave:.114f*(.45f+.55f*hush),0);
        Bring(mill,hills?0:.058f*rush*hush,.551f*side);
        Bring(cascade,hills?(.015f+.102f*rush*rush)*(1-.53f*cave)*(listenTime>0?1.64f:1):.031f*rush*hush,.565f*side);
        // 船头对白前收住，候铃到离岸期间场内乐句须全部让开。
        float theme=hills?.104f*(1-.48f*rush-.21f*cave):
            act==Act.Street?.113f*(1-.74f*E(16,24,listener.z)):
            act==Act.Wages?.029f:0;
        Bring(score,theme*scoreLevel,0);
        if(!recording||clockTime<nextEar)return;
        nextEar=clockTime+.082f;
        SaveAir(bed);SaveAir(forest);SaveAir(cascade);SaveAir(mill);SaveAir(score);
    }
    void Play(string clip,float level=1){
        Cue(clip,level*voice.volume);
        if(silentRun||!started)return;
#if UNITY_WEBGL && !UNITY_EDITOR
        if(music[clip].loadState!=AudioDataLoadState.Loaded)return;
#endif
        voice.PlayOneShot(music[clip],level);
    }
    void StepSound(bool wood,int foot){
        int i=footIndex++%ShoeWeight.Length;
        int id=(wood?2:0)+(foot&1)+ShoeColor[i];
        float force=Mathf.Lerp(.88f,1.11f,E(.42f,3.54f,speed));
        Play("Step"+id,(wood?.167f:.152f)*force*ShoeWeight[i]);
    }
}
