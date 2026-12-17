using System;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class InkRelicBuilder
{
    const string Root="Assets/_Project/Resources/FinalChapter/";
    [MenuItem("Tools/Inkbound Town/Final Chapter/Bind manuscript")]
    public static void Rebind()
    {
        var book=AssetDatabase.LoadAssetAtPath<InkFolio>(Root+"Manuscript.inkfolio");
        var motion=book.Animation("Unfurl");
        if(!motion||Mathf.Abs(motion.length-2)>.01f)throw new InvalidOperationException("Unfurl must be a two second clip");
        string path=Root+"Ink/Brocade.mat";
        var paint=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!paint)
        {
            paint=InkCraft.Make("Brocade",.03f,.48f);
            AssetDatabase.CreateAsset(paint,path);
        }
        if(!paint.shader||!paint.GetTexture("_IT_Xuan")||!paint.GetTexture("_IT_Swirls"))
            throw new InvalidOperationException("Import ink textures before binding the manuscript");
        // Keep the shared ChasedInk instanced variant in desktop builds for the airborne blades.
        if(!paint.enableInstancing){paint.enableInstancing=true;EditorUtility.SetDirty(paint);}
        var root=new GameObject("BoundScroll");
        try
        {
            foreach(var part in book.Meshes)InkCraft.Part(root.transform,part,paint);
            var m=root.AddComponent<InkManuscript>();
            m.west=root.transform.Find("WestRoll");
            m.east=root.transform.Find("EastRoll");
            m.seal=root.transform.Find("Seal");
            m.page=root.transform.Find("SilkLeaf");
            m.unfurl=motion;
            motion.SampleAnimation(root,2);
            if(m.Opened<.774f||m.seal.localScale.x>.01f||m.page.localScale.x<.88f)
                throw new InvalidOperationException("Incorrect open pose");
            motion.SampleAnimation(root,0);
            if(m.Opened>.09f||m.Opened<.071f||m.seal.localScale.x<.99f)
                throw new InvalidOperationException("Incorrect closed pose");
            PrefabUtility.SaveAsPrefabAsset(root,Root+"BoundScroll.prefab",out bool ok);
            if(!ok)throw new InvalidOperationException("Could not save scroll");
        }
        finally{Object.DestroyImmediate(root);}
        ConfigureBadge("ScrollIcon");
        ConfigureSeals();
        AssetDatabase.SaveAssets();
    }
    [MenuItem("Tools/Inkbound Town/Final Chapter/Configure seals")]
    public static void ConfigureSeals()=>ConfigureBadge("Seals");

    static void ConfigureBadge(string name)
    {
        if(AssetImporter.GetAtPath(Root+name+".png") is TextureImporter icon)
        {
            icon.alphaIsTransparency=true;
            icon.textureCompression=TextureImporterCompression.Uncompressed;
            icon.maxTextureSize=512;
            icon.npotScale=TextureImporterNPOTScale.None;
            icon.sRGBTexture=true;
            icon.mipmapEnabled=true;
            if(name=="Seals")icon.wrapMode=TextureWrapMode.Clamp;
            icon.SaveAndReimport();
        }
    }
}
