#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

// A separate raster pass on selected Game View frames, never used for timings.
// Counts the fragments submitted before depth tests, texture erosion and early-outs.
// Volume proxies are counted at the surface, not once per interior ray-march step.
public sealed partial class FinalChapterProbe
{
    const int HeatWidth=960,HeatHeight=540;
    Material[] cover;
    Texture2D countReadback,previewHeat;
    bool coverageRequested;

    void CaptureCoverage(string label)
    {
        if(!coverageRequested||!Camera.main)return;
        var eye=Camera.main;
        if(cover==null)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Scripts/Editor/FinalChapterCoverage.shader");
            if(!shader||!shader.isSupported){Check(false,"coverage shader");coverageRequested=false;return;}
            cover=new Material[5];
            for(int k=0;k<cover.Length;k++)
            {
                var m=cover[k]=new Material(shader);
                m.SetVector("_Channel",new Vector4(k==0?1:0,k==1?1:0,k>1?1:0,1));
                m.SetInt("_Faces",k==3?(int)CullMode.Front:k==4?(int)CullMode.Back:0);
            }
            countReadback=new Texture2D(HeatWidth,HeatHeight,TextureFormat.RGBAFloat,false,true);
            previewHeat=new Texture2D(HeatWidth,HeatHeight,TextureFormat.RGBA32,false,true);
            File.WriteAllText(Path.Combine(folder,"layers.tsv"),
                "frame\tdraws\tarea\tink\tspray\tproxies\tmean\tp95\tp99\tmax\tover8\n");
        }
        foreach(var m in cover)
        {
            m.SetMatrix("_EyeVP",GL.GetGPUProjectionMatrix(eye.projectionMatrix,true)*eye.worldToCameraMatrix);
            m.SetVector("_EyeUp",eye.transform.up);
            m.SetVector("_EyeSide",eye.transform.right);
        }
        var prev=RenderTexture.active;
        var target=RenderTexture.GetTemporary(HeatWidth,HeatHeight,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
        try
        {
            using var cmd=new CommandBuffer{name="Ink coverage on sampled frame"};
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(false,true,Color.clear);
            int draws=0;
            foreach(var mr in FindObjectsByType<MeshRenderer>())
            {
                if(!mr.enabled||mr.forceRenderingOff||!mr.sharedMaterial||(eye.cullingMask&(1<<mr.gameObject.layer))==0)continue;
                const string root="Project/FinalChapter/";
                int k=mr.sharedMaterial.shader.name switch
                {
                    root+"Capillary"=>0,
                    root+"Spindrift"=>1,
                    root+"Brush Ward" or root+"Travelling Brush"=>2,
                    root+"InkDepth"=>3,
                    root+"AssembledBreath"=>4,
                    _=>-1
                };
                if(k<0||!mr.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                var mesh=filter.sharedMesh;
                for(int n=0;n<mesh.subMeshCount;n++)
                {
                    if(mesh.GetIndexCount(n)==0)continue;
                    cmd.DrawMesh(mesh,mr.localToWorldMatrix,cover[k],n,0);
                    draws++;
                }
            }
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active=target;
            countReadback.ReadPixels(new Rect(0,0,HeatWidth,HeatHeight),0,0,false);
            SummarizeCoverage(label,draws);
        }
        finally
        {
            RenderTexture.active=prev;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    void SummarizeCoverage(string label,int draws)
    {
        var pixels=countReadback.GetRawTextureData<Color>();
        var display=previewHeat.GetRawTextureData<Color32>();
        int area=0,many=0,peak=0;
        long ink=0,spray=0,volume=0;
        var bins=new int[4096];
        for(int i=0;i<pixels.Length;i++)
        {
            var c=pixels[i];
            int layers=(int)c.a;
            bins[Math.Min(layers,bins.Length-1)]++;
            if(layers>0)area++;
            if(layers>8)many++;
            peak=Math.Max(peak,layers);
            ink+=(int)c.r;
            spray+=(int)c.g;
            volume+=(int)c.b;
            display[i]=layers switch
            {
                0=>new Color32(9,17,24,255),
                1=>new Color32(28,70,98,255),
                <=4=>new Color32(47,154,153,255),
                <=8=>new Color32(242,205,117,255),
                <=16=>new Color32(227,104,67,255),
                _=>new Color32(255,241,221,255)
            };
        }
        double n=pixels.Length;
        int Quantile(double p)
        {
            int sum=0;
            for(int j=0;j<bins.Length;j++)if((sum+=bins[j])>=n*p)return j;
            return peak;
        }
        string line=FormattableString.Invariant($"{label}\t{draws}\t{area/n:F4}\t{ink/n:F4}\t{spray/n:F4}\t{volume/n:F4}\t{(ink+spray+volume)/n:F4}\t{Quantile(.95)}\t{Quantile(.99)}\t{peak}\t{many/n:F4}\n");
        File.AppendAllText(Path.Combine(folder,"layers.tsv"),line);
        if(peak>0)File.WriteAllBytes(Path.Combine(folder,"heat-"+label+".png"),previewHeat.EncodeToPNG());
    }
    void EndCoverage()
    {
        if(cover!=null)foreach(var m in cover)if(m)Destroy(m);
        if(countReadback)Destroy(countReadback);
        if(previewHeat)Destroy(previewHeat);
    }
}
#endif
