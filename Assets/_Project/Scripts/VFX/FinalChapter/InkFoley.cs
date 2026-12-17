using UnityEngine;

/// The same brush in several acoustic states. The heavy action, tearing edge and returning drops
/// have independent budgets. A sword formation must never steal all the voices of the next attack.
public static class InkFoley
{
    public enum Sound
    {
        Spit0,Spit1,Spit2, Touch0,Touch1,Touch2, Loaded,Bristle,Drag,Divide,Spout,Pool,Flood,
        Surge,Run,Thump,Breaker,Coil,Wake,Paper,Leaves,Sigh,Storm,Gale,Seal,Rain
    }
    const int Count=(int)Sound.Rain+1;
    static readonly AudioClip[] clips=new AudioClip[Count];
    static readonly string[] paths=new string[Count];
    static readonly float[] last=new float[Count];
    static readonly double[] ends=new double[7];
    static Camera eye;
    static UnityEngine.SceneManagement.Scene scene;
    static float lastFine,lastBreak;
    static uint serial;
    public static int Played{get;private set;}
    public static int Silk{get;private set;}
    public static int Paper{get;private set;}
    public static int Peak{get;private set;}
    public static int Missing{get;private set;}
    public static uint Heard{get;private set;}

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Restart()
    {
        scene=default;eye=null;
        serial=0;Played=Silk=Paper=Peak=Missing=0;Heard=0;
        System.Array.Clear(ends,0,ends.Length);
        lastFine=lastBreak=-100;
        for(int i=0;i<Count;i++)last[i]=-100;
    }
    public static void Ready()
    {
        var here=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(here!=scene)
        {
            Restart();scene=here;
        }
        eye=Camera.main;
        for(int i=0;i<Count;i++)
        {
            paths[i]??="FinalChapter/Sound/Brush/"+((Sound)i).ToString();
            if(!clips[i])clips[i]=Resources.Load<AudioClip>(paths[i]);
            if(!clips[i])Missing++;
        }
    }

    public static void Wet(Vector3 at,float force)
    {
        float pitch=Mathf.Clamp(1.32f-.286f*force,.826f,1.328f);
        if(force>1.72f)Play(Sound.Pool,at,.427f,pitch);
        else Play(Sound.Touch0,at,.178f+.166f*force,pitch);
    }
    public static void Exit(Vector3 at,float radius,float speed,bool leaf)
    {
        float snap=Mathf.Clamp01(speed*.0303f);
        float level=Mathf.Min(.54f,.124f+.219f*radius+.119f*snap);
        Play(leaf?Sound.Leaves:Sound.Paper,at,level*(InkboundFinale.InSequence?.483f:1),
            Mathf.Clamp(.981f+snap*.376f-radius*.22f,.716f,1.512f));
    }
    public static void Play(Sound action,Vector3 at,float volume=1,float pitch=1)
    {
        if(Time.timeScale<=0||GameAudio.SfxVolume<=0)return;
        int cue=(int)action;
        if(!clips[cue])Ready();
        if(!eye)eye=Camera.main;
        if(!eye||!clips[cue])return;
        bool edge=action==Sound.Paper||action==Sound.Leaves;
        bool fine=action is Sound.Touch0 or Sound.Rain;
        float interval=action==Sound.Rain?.068f:action==Sound.Spit0?.094f:action==Sound.Gale?.66f:.117f;
        float t=Time.time;
        if(t-last[cue]<interval||fine&&t-lastFine<.071f||edge&&t-lastBreak<.173f)return;
        float range=action is Sound.Storm or Sound.Seal or Sound.Gale or Sound.Coil or Sound.Wake or Sound.Breaker?57:
            fine||edge?23:39;
        float d=(eye.transform.position-at).sqrMagnitude;
        if(d>range*range)return;
        volume*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f*range*range,range*range,d));
        if(volume<.009f)return;
        double dsp=AudioSettings.dspTime;
        int active=0;
        int voice=0;
        for(int i=0;i<ends.Length;i++)
        {
            if(ends[i]>dsp)active++;
            if(ends[i]<ends[voice])voice=i;
        }
        if(active>=(fine?4:edge?5:ends.Length))return;
        last[cue]=t;
        int slot=cue;
        if(action is Sound.Spit0 or Sound.Touch0)slot+=(int)(serial%3);
        serial++;
        var clip=clips[slot];
        if(!clip)return;
        float shift=Mathf.Repeat(serial*.618034f+at.x*.031f+at.z*.013f,1)-.5f;
        pitch=Mathf.Clamp(pitch+shift*(fine?.272f:.114f),.571f,1.764f);
        var source=GameAudio.PlayAt(clip,at,volume,pitch,.803f,range);
        if(!source)return;
        ends[voice]=dsp+clip.length/pitch;
        if(fine){lastFine=t;Silk++;}
        if(edge){lastBreak=t;Paper++;}
        Played++;Heard|=1u<<slot;
        Peak=Mathf.Max(Peak,active+1);
    }
}
