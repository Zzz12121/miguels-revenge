#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.IO;
using Unity.Profiling;
using UnityEngine;

/// Per-frame telemetry on demand. Keep the measured loop free of screenshots,
/// strings, disk writes and profiler allocations. GPU results lag the game clock.
public sealed partial class FinalChapterProbe
{
    sealed class Timings : IDisposable
    {
        struct Sample
        {
            public int frame,section,pending;
            public double syncMs;
            public float at,ms;
            public double cpu,main,render,gpu,wait;
            public long bytes,calls,tris,thread;
            public ulong start;
        }

        readonly Sample[] data=new Sample[24000];
        readonly FrameTiming[] timing=new FrameTiming[1];
        readonly ProfilerRecorder calls=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
        readonly ProfilerRecorder gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
        readonly ProfilerRecorder tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
        readonly FinalChapterProbe probe;
        readonly int before;
        long lastBytes;
        int count,lastRendered;
        public Timings(FinalChapterProbe owner)
        {
            probe=owner;before=owner.viewsRendered;
            lastBytes=GC.GetAllocatedBytesForCurrentThread();
        }
        public void Read(float elapsed,int section)
        {
            if(count>=data.Length)return;
            lastRendered=probe.viewsRendered;
            FrameTimingManager.CaptureFrameTimings();
            bool valid=FrameTimingManager.GetLatestTimings(1,timing)>0;
            var t=valid?timing[0]:default;
            long total=GC.GetAllocatedBytesForCurrentThread();
            data[count++]=new Sample {
                ms=Time.unscaledDeltaTime*1000,frame=Time.frameCount,at=elapsed,section=section,
                pending=probe.pending,syncMs=probe.syncMs,
                cpu=t.cpuFrameTime,main=t.cpuMainThreadFrameTime,render=t.cpuRenderThreadFrameTime,
                gpu=t.gpuFrameTime,wait=t.cpuMainThreadPresentWaitTime,start=t.frameStartTimestamp,
                bytes=gc.Valid?gc.LastValue:-1,calls=calls.Valid?calls.LastValue:-1,
                tris=tris.Valid?tris.LastValue:-1,thread=total-lastBytes
            };
            lastBytes=total;
        }
        public void Dispose()
        {
            calls.Dispose();gc.Dispose();tris.Dispose();
            if(count==0)return;
            int rendered=lastRendered-before;
            probe.Check(count<data.Length && (!probe.offscreen||rendered>=count-2),
                $"timings {count} rendered {rendered}, GPU enabled {FrameTimingManager.IsFeatureEnabled()}");
            var sorted=new float[count];
            double sum=0;
            using(var csv=new StreamWriter(Path.Combine(probe.folder,"timings.csv")))
            {
                csv.WriteLine("frame,at,section,ms,cpu,main,render,gpu,wait,startTimestamp,gc,threadBytes,draws,tris,pending,syncMs");
                for(int i=0;i<count;i++)
                {
                    var a=data[i];
                    sorted[i]=a.ms;
                    sum+=a.ms;
                    csv.WriteLine(FormattableString.Invariant($"{a.frame},{a.at:F4},{a.section},{a.ms:F4},{a.cpu:F4},{a.main:F4},{a.render:F4},{a.gpu:F4},{a.wait:F4},{a.start},{a.bytes},{a.thread},{a.calls},{a.tris},{a.pending},{a.syncMs:F4}"));
                }
            }
            Array.Sort(sorted);
            probe.Note($"timings mean {sum/count:F2} median {sorted[count/2]:F2} p95 {sorted[(int)(count*.95f)]:F2} p99 {sorted[(int)(count*.99f)]:F2} worst {sorted[count-1]:F2} ms");
        }
    }

    Timings Track()
    {
        if(Arg("-measure","0")!="1")return null;
        Note($"timings at {Application.targetFrameRate} queue {QualitySettings.maxQueuedFrames}, {QualitySettings.vSyncCount} vSync");
        return new Timings(this);
    }
}
#endif
