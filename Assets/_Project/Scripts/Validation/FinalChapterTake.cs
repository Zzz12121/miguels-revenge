#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

/// Fixed-step captures exclude desktop contents. ScreenCapture includes post, subtitles and the actual game UI.
/// This is separate from performance sampling. Use in a new validation output directory with a GUI Game View.
public sealed partial class FinalChapterProbe
{
    Take take;
    void BeginTake()
    {
        if(take!=null||!int.TryParse(Arg("-take"),out int fps)||fps is not (30 or 60))return;
        if(offscreen)throw new InvalidOperationException("Record a presented Game View. In the QA player, pass -offscreen 0.");
        take=new Take();
        take.Open(folder,fps);
        StartCoroutine(Capture(take));
    }
    IEnumerator Capture(Take current)
    {
        var end=new WaitForEndOfFrame();
        while(current==take)
        {
            yield return end;
            if(current==take)current.Next();
        }
    }
    void FinishTake()
    {
        if(take==null)return;
        var current=take;take=null;
        current.Close();
        Note($"recorded {current.Summary}");
        Check(current.Success,"complete video and audio samples");
    }

    sealed class Take
    {
        const int Depth=8;
        int width,height,prior,fps,rate,channels,frames,results,failed;
        long samples;
        bool recording;
        float original,simulated,unscaled;
        double dsp;
#if UNITY_EDITOR
        bool muted;
#endif
        string directory;
        RenderTexture target;
        FileStream sound;
        byte[] pcm;
        readonly Task[] encoders=new Task[Depth];
        readonly byte[][] pixels=new byte[Depth][];
        readonly ConcurrentQueue<string> failures=new();
        public string Summary=>$"{frames} frames {width}x{height} {fps}fps / {samples} samples {rate}Hz {channels}ch, {failed} GPU errors, {failures.Count} encoding errors, time {simulated:F3}/{unscaled:F3}s DSP {(AudioSettings.dspTime-dsp):F3}";
        public bool Success=>recording&&results==frames&&frames>0&&failed==0&&failures.IsEmpty&&
            Math.Abs((double)frames/fps-(double)samples/rate)<.15;
        public void Open(string folder,int frequency)
        {
            directory=Path.Combine(folder,"frames");
            Directory.CreateDirectory(directory);
            prior=Time.captureFramerate;
            original=AudioListener.volume;
            width=Screen.width;height=Screen.height;fps=frequency;
            var cfg=AudioSettings.GetConfiguration();
            rate=cfg.sampleRate;
            channels=cfg.speakerMode switch
            {
                AudioSpeakerMode.Mono=>1,AudioSpeakerMode.Quad=>4,AudioSpeakerMode.Surround=>5,
                AudioSpeakerMode.Mode5point1=>6,AudioSpeakerMode.Mode7point1=>8,_=>2
            };
            sound=new FileStream(Path.Combine(directory,"game.f32"),FileMode.CreateNew,FileAccess.Write);
            target=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);
            target.Create();
            for(int i=0;i<Depth;i++)pixels[i]=new byte[width*height*4];
            Time.captureFramerate=fps;
            recording=AudioRenderer.Start();
            dsp=AudioSettings.dspTime;
            if(recording)
            {
#if UNITY_EDITOR
                // Only the recorder owns the mixer during offline sampling. Nothing reaches the speakers.
                muted=UnityEditor.EditorUtility.audioMasterMute;
                UnityEditor.EditorUtility.audioMasterMute=false;
#endif
                AudioListener.volume=1;
            }
        }
        public void Next()
        {
            simulated+=Time.deltaTime;
            unscaled+=Time.unscaledDeltaTime;
            if(recording)
            {
                int n=AudioRenderer.GetSampleCountForCaptureFrame();
                using var floats=new NativeArray<float>(n*channels,Allocator.Temp);
                if(!AudioRenderer.Render(floats))failed++;
                else if(n>0)
                {
                    var bytes=floats.Reinterpret<byte>(sizeof(float));
                    if(pcm==null||pcm.Length<bytes.Length)pcm=new byte[bytes.Length];
                    NativeArray<byte>.Copy(bytes,pcm,bytes.Length);
                    sound.Write(pcm,0,bytes.Length);
                    samples+=n;
                }
            }
            int frame=frames++;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(target);
            AsyncGPUReadback.Request(target,0,TextureFormat.RGBA32,request=>Received(request,frame));
        }
        void Received(AsyncGPUReadbackRequest request,int frame)
        {
            if(request.hasError){failed++;return;}
            int i=frame%Depth;
            encoders[i]?.Wait();
            var color=pixels[i];
            request.GetData<byte>().CopyTo(color);
            results++;
            encoders[i]=Task.Run(()=>
            {
                try
                {
                    var jpg=ImageConversion.EncodeArrayToJPG(color,GraphicsFormat.R8G8B8A8_UNorm,(uint)width,(uint)height,0,95);
                    File.WriteAllBytes(Path.Combine(directory,$"game{frame:00000}.jpg"),jpg);
                }
                catch(Exception e){failures.Enqueue(e.Message);}
            });
        }
        public void Close()
        {
            AudioListener.volume=original;
            if(recording)
            {
#if UNITY_EDITOR
                UnityEditor.EditorUtility.audioMasterMute=muted;
#endif
                AudioRenderer.Stop();
            }
            Time.captureFramerate=prior;
            sound?.Dispose();
            AsyncGPUReadback.WaitAllRequests();
            foreach(var t in encoders)t?.Wait();
            if(target){target.Release();UnityEngine.Object.Destroy(target);}
            if(!string.IsNullOrEmpty(directory))
                File.WriteAllText(Path.Combine(directory,"sound.txt"),Summary+"\n"+string.Join("\n",failures));
        }
    }
}
#endif
