using UnityEditor;
using UnityEngine;

/// Packed physical pigment masks from Art/FinalChapter/papermill.py. Alpha is data, not transparency.
/// Use on fresh masks only. Never subscribe to a global preprocessor for this small atlas.
public static class FinalInkImport
{
    [MenuItem("Tools/Inkbound Town/Final Chapter/Configure short effects")]
    public static void ConfigureEffects()
    {
        // One-shots total under 4 MB in 16-bit mono. Read on load, before the first contact.
        const string bank="Assets/_Project/Resources/FinalChapter/Sound";
        foreach(var id in AssetDatabase.FindAssets("t:AudioClip",new[]{bank}))
        {
            string path=AssetDatabase.GUIDToAssetPath(id);
            if(!path.EndsWith(".wav")||!(AssetImporter.GetAtPath(path) is AudioImporter importer))continue;
            var sample=importer.defaultSampleSettings;
            if(sample.preloadAudioData && sample.compressionFormat==AudioCompressionFormat.PCM &&
               sample.loadType==AudioClipLoadType.DecompressOnLoad)continue;
            sample.preloadAudioData=true;
            sample.compressionFormat=AudioCompressionFormat.PCM;
            sample.loadType=AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings=sample;
            importer.SaveAndReimport();
        }
    }

    [MenuItem("Tools/Inkbound Town/Final Chapter/Configure ink masks")]
    public static void Configure()
    {
        foreach(var name in new[]{"Xuan","Swirls","Billow","Suspension","Porphyry","Cypress","Slate","Spatter"})
        {
            var path="Assets/_Project/Resources/FinalChapter/Ink/"+name+".png";
            if(!(AssetImporter.GetAtPath(path) is TextureImporter t))continue;
            var wrap=name is "Billow" or "Suspension" or "Spatter"?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
            if (!t.sRGBTexture && t.anisoLevel==4 && t.wrapMode==wrap &&
                t.textureCompression==TextureImporterCompression.Uncompressed && !t.alphaIsTransparency) continue;
            t.textureType=TextureImporterType.Default;
            t.sRGBTexture=false;
            t.alphaSource=TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency=false;
            t.textureCompression=TextureImporterCompression.Uncompressed;
            t.wrapMode=wrap;
            t.filterMode=FilterMode.Trilinear;
            t.mipmapEnabled=true;
            t.anisoLevel=4;
            t.SaveAndReimport();
        }
    }
}
