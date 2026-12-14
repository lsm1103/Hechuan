using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

public static class BuildFerry
{
    const string Root="Assets/Resources/";
    const string Level="Assets/Scenes/Ferry.unity";

    [InitializeOnLoadMethod]
    static void StartOnFerry()
    {
        if(Application.isBatchMode)return;
        EditorApplication.delayCall+=()=>
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Level))return;
            var curr=SceneManager.GetActiveScene();
            if(!curr.isDirty && SceneManager.sceneCount==1 && string.IsNullOrEmpty(curr.path))
                EditorSceneManager.OpenScene(Level);
        };
    }
    [MenuItem("渡口/准备禾川场景")]
    public static void Prepare()
    {
        var fbx=(ModelImporter)AssetImporter.GetAtPath(Root+"Foundry/NightBell.fbx");
        if(fbx.materialImportMode!=ModelImporterMaterialImportMode.None||fbx.importAnimation){
            fbx.materialImportMode=ModelImporterMaterialImportMode.None;
            fbx.importAnimation=false;fbx.importLights=false;fbx.importCameras=false;
            fbx.importTangents=ModelImporterTangents.CalculateMikk;
            fbx.SaveAndReimport();
        }
        var mesh=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Foundry/NightBell.fbx");
        var parts=mesh.GetComponentsInChildren<MeshRenderer>();
        foreach(var m in parts)Debug.Log($"[铜铃] {m.name} {m.bounds.size.x:F5} × {m.bounds.size.y:F5} × {m.bounds.size.z:F5}");
        if(parts.Length!=2||!parts.Any(m=>m.name.Contains("Clapper")))throw new Exception("铃体或铃舌丢失");
        foreach(var path in new[]{"PC","Mobile"}){
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/"+path+"_RPAsset.asset");
            if(!pipeline)continue;
            pipeline.supportsCameraDepthTexture=false;pipeline.supportsCameraOpaqueTexture=false;
            pipeline.supportsHDR=false;pipeline.renderScale=1;pipeline.msaaSampleCount=path=="PC"?(EditorUserBuildSettings.activeBuildTarget==BuildTarget.WebGL?2:4):1;
            pipeline.shadowDistance=40f;pipeline.shadowCascadeCount=2;
            pipeline.mainLightShadowmapResolution=2048;
            EditorUtility.SetDirty(pipeline);
        }
        if(!File.Exists(Level))
        {
            var sc=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var stage=new GameObject("禾川渡口",typeof(FerryWalk));
            var camera=new GameObject("镜头",typeof(Camera),typeof(AudioListener));
            camera.tag="MainCamera";camera.transform.position=new Vector3(0,0,-3.6f);
            camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor=new Color(.025f,.048f,.06f);
            camera.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing=false;
            RenderSettings.skybox=null;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;
            if(!EditorSceneManager.SaveScene(sc,Level))throw new Exception("场景保存失败");
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Level,true)};
        PlayerSettings.companyName="Hechuan";
        PlayerSettings.productName="Hechuan";PlayerSettings.bundleVersion="0.5.0";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"studio.hechuan.ferry");
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.defaultIsNativeResolution=false;PlayerSettings.resizableWindow=true;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.SplashScreen.show=false;PlayerSettings.runInBackground=EditorUserBuildSettings.activeBuildTarget!=BuildTarget.WebGL;
        PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone,1);
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.template="PROJECT:Ferry";
        AssetDatabase.SaveAssets();
    }
    public static void Go()
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-buildOutput");
        var target=EditorUserBuildSettings.activeBuildTarget;
        bool web=target==BuildTarget.WebGL;
        if(!web&&target!=BuildTarget.StandaloneOSX) throw new Exception("未知平台 "+target);
        string path=i>=0?args[i+1]:Path.GetFullPath("../运行版本/"+(web?"Web":"Hechuan.app"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        Prepare();
        var opts=new BuildPlayerOptions{scenes=new[]{Level},target=target,locationPathName=path,options=BuildOptions.None};
        var report=BuildPipeline.BuildPlayer(opts);
        var s=report.summary;
        var result=$"[验收] {target} {s.result} {s.totalSize} 字节 错误 {s.totalErrors} 警告 {s.totalWarnings} 耗时 {s.totalTime.TotalSeconds:F2} 秒";
        Debug.Log(result);
        if(s.totalErrors>0||s.result!=BuildResult.Succeeded)throw new Exception(result);
    }
}
