using System;
using UnityEngine;
using UnityEngine.Rendering;
using static InkGesture;
using Object=UnityEngine.Object;
using Form=PlayerInkArts.Form;

// The weapon and the authored stroke surfaces emit particles into world space.
// Nothing connects a particle back to its source after it leaves the blade.
public sealed partial class InkPlayerPaint:IDisposable
{
    readonly PlayerInkArts player;
    readonly InkStripBatch wash,spray;
    readonly GrainGroup[] shapes=new GrainGroup[6];
    readonly Material dye,silver,dry;
    readonly Mesh sepal;
    readonly Source veil,lift,deluge,curtain;
    InkAfterimages silhouettes;
    readonly bool instanced=SystemInfo.supportsInstancing;
    readonly AudioClip[] music=new AudioClip[(int)Key.Aftershock+1];
    enum Key { Windstep,Petal,Fall,Hit,Chime,Tear,Gather,Silk,Boulder,Aftershock }
    static readonly Vector3 up=Vector3.up;
    static readonly Color mist=new(.184f,.492f,.479f), jade=new(.026f,.154f,.148f), frost=new(.743f,1.587f,1.715f);
    static readonly Color mulberry=new(.197f,.032f,.092f), iris=new(.114f,.041f,.176f), pink=new(2.71f,.687f,1.02f);
    static readonly Color ember=new(.298f,.098f,.021f), ochre=new(3.263f,1.47f,.324f);
    bool engaged;
    Form motion;
    Vector3 face,side,floor,oldFloor,oldHand,oldTip;
    float f,previous,now,release=-9;
    int next;
    public int Overflow {get;private set;}
    public int Copies=>silhouettes?.Copies??0;
    public int Peak {get;private set;}
    public int Live=>live;
    public int HighWater {get;private set;}
    public int Pieces {get;private set;}
    public int Issued {get;private set;}

    // The exported U coordinate advances from heel to toe. Group the samples by
    // position in the stroke once, so a low frame rate cannot turn the cut into a chord.
    sealed class Source
    {
        const int Rows=32;
        readonly int[] ends=new int[Rows+1];
        readonly Vector3[] positions;
        public Source(Mesh m)
        {
            var coordinates=m.uv;
            var points=m.vertices;
            positions=new Vector3[points.Length];
            int Row(float u)=>Mathf.Clamp((int)(u*Rows),0,Rows-1);
            foreach(var coord in coordinates)ends[Row(coord.x)+1]++;
            for(int i=1;i<=Rows;i++)ends[i]+=ends[i-1];
            var start=(int[])ends.Clone();
            for(int i=0;i<points.Length;i++)positions[start[Row(coordinates[i].x)]++]=points[i];
        }
        public Vector3 At(float t,float sample)
        {
            int r=Mathf.Clamp((int)(t*Rows),0,Rows-1);
            int lo=ends[r],hi=ends[r+1];
            return positions[Mathf.Min(positions.Length-1,lo+(int)((hi-lo)*sample))];
        }
    }

    public InkPlayerPaint(PlayerInkArts owner,InkFolio stances)
    {
        player=owner;
        var book=InkFolio.Read("Blades");
        veil=new Source(book["Veil"]);lift=new Source(book["Lift"]);deluge=new Source(book["Deluge"]);
        curtain=new Source(stances["Chenille"]);sepal=stances["Sepal"];
        var seeds=InkFolio.Read("Scatter");
        for(int i=0;i<shapes.Length;i++)shapes[i]=new GrainGroup(seeds[((Kind)i).ToString()]);
        dye=InkCraft.Make("飛花 • 摺色",.039f,.55f,instanced);
        dye.SetColor(InkCraft.Light,new Color(.068f,.063f,.059f));
        silver=InkCraft.Make("蓮房 • 紫玉",.126f,.621f);
        silver.SetColor(InkCraft.Light,new Color(.48f,.337f,.39f));
        dry=InkAfterimages.Paper();
        wash=new InkStripBatch(owner.transform,"霧墨 • 濃淡",1800,4);
        wash.PrepareDrift();
        spray=new InkStripBatch(owner.transform,"飛沫 • 揚塵",MaxGrains*4,5,Resources.Load<Shader>("FinalChapter/Ink/Spindrift"),
            Resources.Load<Texture2D>("FinalChapter/Ink/Spatter"));
        for(int i=0;i<music.Length;i++)music[i]=Resources.Load<AudioClip>("FinalChapter/Sound/"+(Key)i);
    }
    void Play(Key sound,Vector3 p,float gain=1,float pitch=1)=>GameAudio.PlayAt(music[(int)sound],p,gain,pitch,.48f,31);

    public void Begin(Form form,Animator body)
    {
        motion=form;engaged=true;
        previous=-1;next=0;
        oldFloor=player.Floor+up*.049f;
        oldHand=oldTip=default;
        if(form!=Form.Return)Issued=HighWater=Pieces=Peak=0;
        if(form==Form.Dash)
        {
            if(body)silhouettes??=new InkAfterimages(body,ink:dry);
            silhouettes?.Clear();
        }
    }
    public void Release(){engaged=false;release=Time.time;}
    public void Clear()
    {
        release=-9;engaged=impacted=hard=false;live=0;
        silhouettes?.Clear();
        wash.Hide();spray.Hide();
    }
    public void Dispose()
    {
        wash.Dispose();spray.Dispose();
        Object.Destroy(dye);Object.Destroy(silver);Object.Destroy(dry);
        silhouettes?.Dispose();
    }
    static RenderParams Setup(Material paper)=>new(paper){shadowCastingMode=ShadowCastingMode.Off,
        lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,
        receiveShadows=false,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};

    public void Contact(Vector3 point,bool heavy)
    {
        switch(motion)
        {
            case Form.Cascade:
                Play(heavy?Key.Boulder:Key.Aftershock,point,heavy?.681f:.449f,heavy?.946f:1.052f);
                break;
            case Form.Lotus:
                Play(Key.Silk,point,.546f,player.Frame<33?1.16f:.908f);
                break;
            default:
                Play(Key.Hit,point,heavy?.632f:.591f,heavy?.797f:1.074f);
                break;
        }
        if(InkboundSumi.Current)InkboundSumi.Current.Swirl(point,player.Face*4+up*1.04f,heavy?.907f:.53f,.2f);
        // Resolve runs before Tick. Start the impact on the displayed frame, including hit stop.
        impacted=true;hard|=heavy;strike=point;impactFrame=player.Frame;
    }
    bool impacted,hard;
    Vector3 strike;
    float impactFrame;
    bool Pass(float at)=>previous<at&&f>=at;
    public void Tick(Vector3 hand,Vector3 tip)
    {
        now=Time.time;
        if(!engaged&&live==0&&now-release>.48f)return;
        var lens=Camera.main;
        if(!lens){Clear();return;}
        var p=player.Floor+up*.867f;
        var keep=new Vector4(p.x,p.y,p.z,.558f);
        wash.Begin(lens);wash.Protect(keep);
        spray.Begin(lens);spray.Protect(keep);
        dye.SetVector(InkCraft.Sight,keep);
        silver.SetVector(InkCraft.Sight,keep);
        if(engaged)
        {
            face=player.Face;side=player.Side;
            floor=player.Floor+up*.049f;
            f=player.Frame;
            if(previous<0){oldTip=tip;oldHand=hand;}
            if(motion==Form.Lotus)Blades();
            if(previous<f)
            {
                Signals(hand,tip);
                // Two emission samples per animation unit, independent of presentation rate.
                // Step existing grains up to the birth of each new group before adding it.
                float from=Mathf.Max(0,previous);
                float dt=player.Current.duration/60;
                while(next*.5f<=f)
                {
                    float at=next++*.5f;
                    Advance((at-from)*dt);
                    from=at;
                    float x=Mathf.InverseLerp(previous,f,at);
                    Vector3 sole=Vector3.Lerp(oldFloor,floor,x);
                    Vector3 palm=Vector3.Lerp(oldHand,hand,x);
                    Vector3 edge=Vector3.Lerp(oldTip,tip,x);
                    if(motion==Form.Lotus)Lotus(at,sole,edge);
                    else if(motion==Form.Cascade)Torrent(at,sole,palm,edge);
                    else Dash(at,sole,palm,edge,motion==Form.Return);
                }
                Advance((f-from)*dt);
                oldFloor=floor;oldHand=hand;oldTip=tip;previous=f;
            }
            if(impacted)Impact(strike,hard,impactFrame);
        }
        else Advance(Time.deltaTime);
        impacted=hard=false;
        silhouettes?.Draw(now,.371f,mist,.772f,keep);
        DrawGrains();
        wash.Submit();spray.Submit();
        Peak=Mathf.Max(Peak,wash.Count+spray.Count);
        HighWater=Mathf.Max(HighWater,live);
        Overflow+=wash.Overflow+spray.Overflow;
    }
}
