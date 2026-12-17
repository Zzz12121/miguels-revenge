#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// A hidden Windows swap chain is not a valid performance test. Keep the real scene camera
// rendering at the requested resolution, and count completed URP frames, including post effects.
// IMGUI / screen-space overlay checks continue to use Game View and normal ScreenCapture.
public sealed partial class FinalChapterProbe
{
    RenderTexture offscreen;
    int viewsRendered;
    int lastRendered=-1;

    // A minimized window has no normal Present back-pressure. Optional QA-only
    // markers measure outstanding frames. Compare with a short queue explicitly
    // bounded via a one-pixel readback. Never used by the shipped game.
    readonly GraphicsFence[] fences=new GraphicsFence[128];
    readonly AsyncGPUReadbackRequest[] reads=new AsyncGPUReadbackRequest[128];
    RenderTexture marker;
    bool monitor;
    int limit,sent,done,pending,pendingMax,failedReads;
    double syncMs;
    void MonitorGpu()
    {
        if(Arg("-markQueue")!="1")return;
        int.TryParse(Arg("-framesInFlight"),out limit);
        limit=Mathf.Clamp(limit,0,32);
        bool useFences=SystemInfo.supportsGraphicsFence&&SystemInfo.supportsAsyncCompute&&limit==0;
        if(!useFences&&SystemInfo.supportsAsyncGPUReadback)
        {
            marker=new RenderTexture(1,1,0,RenderTextureFormat.ARGB32){name="ChapterQA stamp"};
            marker.Create();
        }
        monitor=useFences||marker;
        Note($"queue markers {monitor}, fences {useFences}, readback {marker!=null}, bound {limit}");
    }
    void IssueStamp()
    {
        syncMs=0;
        if(!monitor)return;
        int mask=fences.Length-1;
        while(done<sent)
        {
            int at=done&mask;
            if(marker)
            {
                if(!reads[at].done)break;
                if(reads[at].hasError)failedReads++;
            }
            else if(!fences[at].passed)break;
            done++;
        }
        pending=sent-done;
        pendingMax=Mathf.Max(pendingMax,pending);
        if(pending>=fences.Length)return;
        if(marker)
        {
            Graphics.Blit(offscreen,marker);
            reads[sent&mask]=AsyncGPUReadback.Request(marker);
            if(limit>0 && pending>=limit)
            {
                double begin=Time.realtimeSinceStartupAsDouble;
                reads[done&mask].WaitForCompletion();
                syncMs=1000*(Time.realtimeSinceStartupAsDouble-begin);
                if(reads[done&mask].hasError)failedReads++;
                done++;
            }
        }
        else fences[sent&mask]=Graphics.CreateGraphicsFence(GraphicsFenceType.AsyncQueueSynchronisation,SynchronisationStageFlags.PixelProcessing);
        sent++;
    }

    void StartRenderCheck()
    {
#if !UNITY_EDITOR
        if(int.TryParse(Arg("-queue"),out int max))QualitySettings.maxQueuedFrames=max;
        if(int.TryParse(Arg("-paceLimit"),out int cap))Application.targetFrameRate=cap;
        if(Arg("-offscreen","1")=="0")return;
        offscreen=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32)
        {
            name="ChapterQA 1080p",antiAliasing=int.Parse(Arg("-samples","4"))
        };
        offscreen.Create();
        MonitorGpu();
        RenderPipelineManager.endCameraRendering+=Rendered;
        StartCoroutine(RenderIfNeeded());
#endif
    }

    System.Action poseSample;
    void LateUpdate()
    {
        poseSample?.Invoke();
        if(!offscreen)return;
        var cam=Camera.main;
        if(cam && !cam.targetTexture)cam.targetTexture=offscreen;
    }
    void Rendered(ScriptableRenderContext context,Camera cam)
    {
        if(!offscreen || cam.targetTexture!=offscreen)return;
        viewsRendered++;
        lastRendered=Time.frameCount;
    }
    IEnumerator RenderIfNeeded()
    {
        var end=new WaitForEndOfFrame();
        while(offscreen)
        {
            yield return end;
            var cam=Camera.main;
            if(cam && cam.targetTexture==offscreen && lastRendered!=Time.frameCount)cam.Render();
            if(lastRendered==Time.frameCount)IssueStamp();
        }
    }
    Texture2D ReadFrame()
    {
        if(!offscreen)return ScreenCapture.CaptureScreenshotAsTexture();
        var old=RenderTexture.active;
        var temporary=RenderTexture.GetTemporary(offscreen.width,offscreen.height,0,RenderTextureFormat.ARGB32);
        Graphics.Blit(offscreen,temporary);
        RenderTexture.active=temporary;
        var texture=new Texture2D(temporary.width,temporary.height,TextureFormat.RGB24,false);
        texture.ReadPixels(new Rect(0,0,temporary.width,temporary.height),0,0);
        texture.Apply();
        RenderTexture.active=old;
        RenderTexture.ReleaseTemporary(temporary);
        return texture;
    }

    void EndRenderCheck()
    {
        if(!offscreen)return;
        RenderPipelineManager.endCameraRendering-=Rendered;
        var cam=Camera.main;
        if(cam && cam.targetTexture==offscreen)cam.targetTexture=null;
        if(marker)
        {
            if(sent>done&&!reads[(sent-1)&127].done)reads[(sent-1)&127].WaitForCompletion();
            marker.Release();
            Destroy(marker);
        }
        offscreen.Release();
        Destroy(offscreen);
    }
}
#endif
