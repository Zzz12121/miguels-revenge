using UnityEngine;

// Both original stems are written against the director's clock. The underlying scene track
// keeps its playhead, so the range, pause and interrupted performances restore cleanly.
public sealed partial class InkboundFinale
{
    AudioSource strings,wind;
    ResourceRequest songLoad,windLoad;
    void PrepareScore()
    {
        if(songLoad==null)songLoad=Resources.LoadAsync<AudioClip>("FinalChapter/Sound/PaperSong");
        if(windLoad==null)windLoad=Resources.LoadAsync<AudioClip>("FinalChapter/Sound/PineWind");
    }
    double sync;
    float nextCheck;
    bool musicPaused;
    public bool HasSound=>strings&&strings.clip&&wind&&wind.clip;
    public int AudioCorrections{get;private set;}
    public static float SceneMusic
    {
        get
        {
            var shot=Current;
            if(!shot||!shot.Playing)return 1;
            return 1-Mathf.SmoothStep(0,1,Mathf.Clamp01(shot.Clock/.857f));
        }
    }

    partial void StartVoices()
    {
        warned = congratulated = false;
        strings=Track(songLoad,"PaperSong",.52f*GameAudio.MusicVolume);
        wind=Track(windLoad,"PineWind",.698f*GameAudio.SfxVolume);
        musicPaused=false;
        AlignSound(MusicTime);
    }
    AudioSource Track(ResourceRequest preload,string name,float level)
    {
        var a=painting.gameObject.AddComponent<AudioSource>();
        a.playOnAwake=false;
        a.loop=false;
        a.spatialBlend=0;
        a.priority=27;
        a.volume=level;
        a.clip=preload!=null&&preload.isDone&&preload.asset is AudioClip song?song:Resources.Load<AudioClip>("FinalChapter/Sound/"+name);
        return a;
    }
    float MusicTime=>FilmSeconds(Clock)+(Clock>=InkSwordRiver.Landing?.072f-impactHold:0);
    void AlignSound(float at)
    {
        double now=AudioSettings.dspTime;
        sync=now-at;
        nextCheck=at+1.31f;
        Cue(strings,at,now);
        Cue(wind,at,now);
    }
    static void Cue(AudioSource player,float at,double now)
    {
        if(!player||!player.clip||at>=player.clip.length-.028f)return;
        player.Stop();
        player.timeSamples=(int)(Mathf.Max(0,at+.024f)*player.clip.frequency);
        player.PlayScheduled(now+.024);
    }
    void PauseScore()
    {
        if(musicPaused||!HasSound)return;
        musicPaused=true;
        if (speech) speech.Pause();
        strings.Pause();
        wind.Pause();
    }
    partial void Score(float dt)
    {
        if(!HasSound)return;
        if(Skipped){PauseScore();return;}
        float cue=MusicTime;
        float release=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(11,14.62f,FarewellTime));
        strings.volume=.52f*release*GameAudio.MusicVolume;
        wind.volume=.698f*release*GameAudio.SfxVolume;
        if(musicPaused)
        {
            musicPaused=false;
            if (speech) speech.UnPause();
            AlignSound(cue);
        }
        // Correct a long hitch or debugger stop together. Do not seek per frame or fight codec packet size.
        if(cue>nextCheck && AudioSettings.dspTime>0)
        {
            if(System.Math.Abs(AudioSettings.dspTime-sync-cue)>.149){AlignSound(cue);AudioCorrections++;}
            nextCheck=cue+.75f;
        }
    }
    partial void FreeVoices()
    {
        if (speech) speech.Stop();
        speech = null;
        if(strings)strings.Stop();
        if(wind)wind.Stop();
        strings=null;wind=null;
    }
}
