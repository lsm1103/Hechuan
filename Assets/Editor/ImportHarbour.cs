using UnityEngine;
using UnityEditor;
using System.IO;

sealed class ImportHarbour : AssetPostprocessor
{
    public override uint GetVersion() => 3;
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Resources/"))return;
        var s=Path.GetFileNameWithoutExtension(assetPath);
        bool label=assetPath.Contains("/Ink/"),ward=assetPath.Contains("/Ward/");
        bool world=label&&(s=="Bridge"||s=="Ferry"||s=="Nine"||s=="Book"||s=="Salt"||s=="Wine"||s=="Tea"||s.StartsWith("Shop"));
        bool normal=ward&&s.EndsWith("N")||s.Contains("Normal");
        bool mask=ward&&(s.EndsWith("Cut")||s.EndsWith("A"))||s.Contains("Metallic");
        var imp=(TextureImporter)assetImporter;
        imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        imp.sRGBTexture=!normal&&!mask&&s!="Evening"&&s!="Front";
        imp.alphaIsTransparency=label||assetPath.Contains("/People/");
        imp.alphaSource=TextureImporterAlphaSource.FromInput;
        imp.npotScale=TextureImporterNPOTScale.None;
        imp.mipmapEnabled=!label||world;imp.anisoLevel=world?8:label?1:4;
        imp.maxTextureSize=2048;
        imp.textureCompression=label?TextureImporterCompression.Uncompressed:TextureImporterCompression.Compressed;
        imp.wrapMode=label?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        imp.filterMode=label&&!world?FilterMode.Bilinear:FilterMode.Trilinear;
    }
    void OnPreprocessAudio()
    {
        if(!assetPath.StartsWith("Assets/Resources/"))return;
        var imp=(AudioImporter)assetImporter;
        var sample=imp.defaultSampleSettings;
        sample.compressionFormat=AudioCompressionFormat.Vorbis;
        sample.loadType=AudioClipLoadType.DecompressOnLoad;sample.quality=.72f;
        imp.defaultSampleSettings=sample;
    }
}
