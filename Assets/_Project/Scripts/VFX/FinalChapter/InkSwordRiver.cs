using UnityEngine;
using static InkGesture;
using static InkBladeBatch;

/// Six streams in the sky, three shoals within reach, and a separate stunt cast.
/// Only the latter meet the quill. None calls a damage function.
public sealed partial class InkSwordRiver:System.IDisposable
{
    readonly InkboundStage space;
    readonly InkBladeBatch fleet;
    readonly InkStripBatch high,near,contact,plumes;
    readonly Vector3 source,bank,stream,guard,axis,right,forge,blade,sun;
    readonly Camera lens;
    readonly InkboundSumi ink;
    readonly InkSlip doubleInk;
    readonly InkAfterimages retreat;
    public int Shadows=>retreat.Copies;
    readonly CalligraphyBrushPresentation actor;
    static readonly Vector3 Up=Vector3.up;
    const int Shoal=44, Far=186;
    const float First=InkConfluence.BurstTime;
    const float Turn=Mathf.PI*2;
    public const float Landing=39.5f;
    public int Overflow{get;private set;}
    public int Total{get;private set;}
    public int Close{get;private set;}
    public int Strips{get;private set;}
    public int Draws{get;private set;}
    public float Longest{get;private set;}
    public int Pierced{get;private set;}
    public int Joined{get;private set;}
    public int Currents=>Far+Shoal;
    public int Parried{get;private set;}
    public int Blocked{get;private set;}
    public int Missed{get;private set;}
    public int Reversed{get;private set;}
    public Vector3 Spearhead{get;private set;}
    public Vector3 Anvil=>forge;
    public float PinError{get;private set;}
    public float SkinGap{get;private set;}
    public int PinEvents{get;private set;}
    public int BreathEvents{get;private set;}
    public float PinInset=>space.Depth;
    public float DeflectGap{get;private set;}
    public int Returned{get;private set;}
    public int SwordForms{get;private set;}
    public Vector3 Glare{get;private set;}

    struct Swallow
    {
        public float phase,q,lead,distance,birth,touch,pace,amplitude,thickness;
        public int band;
        public Flight flight;
        public Vector3 last,dir;
        public bool live,arrived;
        public Pen wake;
    }
    readonly Swallow[] school=new Swallow[Shoal+Far];
    static float Golden(int i)=>Mathf.Repeat(i*.618034f+.791f,1);
    static float Salt(int i)=>Mathf.Repeat(i*.387241f+.116f,1);
    readonly int budget;
    float clock,before;
    int baseRips;
    bool started;

    public InkSwordRiver(Transform parent,InkboundStage site,Camera camera,CalligraphyBrushPresentation pose,int distant)
    {
        space=site;actor=pose;lens=camera;
        source=site.Focus;
        guard=site.Step;stream=site.PlayerFace;bank=site.PlayerSide;
        axis=site.Face;right=site.Side;
        blade=site.ForgeAxis;
        forge=site.Impact+blade*site.Drop;
        sun=forge+blade*(site.BladeSize*.47f);
        ink=InkboundSumi.Current;
        doubleInk=new InkSlip(actor);
        retreat=new InkAfterimages(actor.animator,actor.brushPivot);
        budget=Shoal+Mathf.Clamp(distant,32,Far);
        fleet=new InkBladeBatch(96);
        high=new InkStripBatch(parent,"萬籟 • 六條天河",14784,4);
        near=new InkStripBatch(parent,"行雲 • 百轉劍尾",32820,6);
        contact=new InkStripBatch(parent,"折鋒 • 攻守",23800,8);
        plumes=new InkStripBatch(parent,"歸宗 • 歲寒",45000,10);
        rain=new InkStripBatch(parent,"落英 • 碎金與散墨",GrainLimit*4,11,
            Resources.Load<Shader>("FinalChapter/Ink/Spindrift"),Resources.Load<Texture2D>("FinalChapter/Ink/Spatter"));
        for(int i=0;i<school.Length;i++)
        {
            bool far=i>=Shoal;
            int n=far?i-Shoal:i;
            float seed=Golden(i),bias=Salt(i);
            int band=far?n%6:n%3;
            int kind=far?(band%3==0?7:band%3==1?4:1):i<8?i:
                band==0?(n%4==0?0:7):band==1?(n%5==0?3:4):(n%7==0?6:1);
            float begin=far?.117f+.534f*seed+.14f*band/6:(n<8?n*.059f:.256f+seed*1.72f);
            float period=far?(Mathf.Floor(n/6f)%31)/31:Mathf.Floor(n/3f)/15f;
            school[i]=new Swallow
            {
                flight=new Flight(kind,seed,far),
                phase=Turn*(period*(far?.739f:.846f)+.006f*bias)+band*1.847f,
                band=band,q=seed,lead=bias,birth=First+begin,
                distance=far?11.37f+band*2.39f+1.36f*bias:3.816f+.862f*seed,
                touch=far?33.418f+3.987f*bias:33.819f+3.493f*seed,
                pace=far?(.617f+band*.091f+.011f*bias):1.193f+.217f*band+.063f*seed,
                amplitude=far?.931f+.136f*seed:.84f+.29f*bias,
                thickness=far?1.39f+.51f*seed:1.042f+.212f*seed
            };
        }
        PrepareDuel(parent);
        PrepareUnion(parent);
    }

    public void Paint(float t,bool fresh)
    {
        if(t<First-.076f||t>=51.691f){Hide();return;}
        if(!started)
        {
            started=true;
            baseRips=InkPerforations.Current?InkPerforations.Current.Crossings:0;
        }
        float dt=fresh?Mathf.Max(0,t-clock):0;
        before=clock;clock=t;
        fleet.Begin(.237f+Pulse(t,First,10.1f,10.37f,11.17f)*.539f+.53f*Pulse(t,32,35,39.17f,40.31f));
        high.Begin(lens);near.Begin(lens);contact.Begin(lens);plumes.Begin(lens);
        Vector3 anchor=t<14.24f?space.User.Foot+Up*1.31f:actor.Heart;
        var window=new Vector4(anchor.x,anchor.y,anchor.z,t<13?.712f:.797f);
        high.Protect(window);near.Protect(window);
        if(t<37.57f)for(int i=0;i<budget;i++)Stream(i,dt);
        Dodge(t);
        Duel(t,dt);
        Call(t);
        Union(t,dt);
        Fall(window);
        fleet.Submit();
        high.Submit();near.Submit();contact.Submit();plumes.Submit();
        Overflow+=fleet.Overflow+high.Overflow+near.Overflow+contact.Overflow+plumes.Overflow+rain.Overflow;
        Draws=Mathf.Max(Draws,fleet.Draws);
        Total=Mathf.Max(Total,fleet.Count);
        Close=Mathf.Max(Close,fleet.Detailed);
        Strips=Mathf.Max(Strips,high.Count+near.Count+contact.Count+plumes.Count+rain.Count);
        if(InkPerforations.Current)Pierced=InkPerforations.Current.Crossings-baseRips;
    }
    public void Hide()
    {
        high.Hide();near.Hide();contact.Hide();plumes.Hide();rain.Hide();
        HideDuel();
        HideUnion();
    }
    public void Dispose()
    {
        high.Dispose();near.Dispose();contact.Dispose();plumes.Dispose();rain.Dispose();
        fleet.Dispose();doubleInk.Dispose();retreat.Dispose();
        ClearDuel();ClearUnion();
    }
    void Stream(int i,float dt)
    {
        ref var bird=ref school[i];
        float age=clock-bird.birth,remain=bird.touch-clock;
        if(age<0||bird.arrived)return;
        bool far=i>=Shoal;
        if(remain<=0)
        {
            bird.arrived=true;
            Joined++;return;
        }
        float q=bird.q,l=bird.lead;
        int n=bird.band;
        float t=clock-First;
        float phase=t*bird.pace*(n%2==0?1:-1)+bird.phase;
        float air=Mathf.Sin(t*(1.14f+.049f*l)+phase+n);
        float ascent=Gate(t,0,4.95f);
        float formation=0;
        Vector3 wing=Vector3.zero;
        Vector3 p;
        if(far)
        {
            // An eccentric, rising curve with two crossings, then an inverted lower bank.
            // Each stream is tilted separately. The horizon is deliberately left open.
            float a=phase+.273f*Mathf.Sin(phase*2.1f+.617f*n);
            float x=Mathf.Cos(a)*bird.distance;
            float z=Mathf.Sin(a)*(bird.distance*.59f)+Mathf.Cos(2*a+n)*3.12f;
            float h=9.91f+1.29f*n+Mathf.Sin(2*a+.93f*n)*3.814f+air*.534f+q*1.48f;
            var ray=Rotate(axis,right,.652f*n+.22f*Mathf.Sin(t*.358f));
            var cross=Vector3.Cross(Up,ray);
            p=guard+ray*x+cross*z+Up*h;
            formation=1-Gate(clock,12.927f+.387f*q,14.716f+.36f*q);
            if(formation>0)
            {
                float rank=((i-Shoal)/6+q*.37f)/31;
                p=Vector3.Lerp(p,Unfurl(i,clock,q,n,rank,out wing),formation);
            }
        }
        else
        {
            float lift=Pulse(clock,14,16.1f,29.64f,31.29f);
            float d=bird.distance+.461f*Mathf.Sin(phase*3+q*Turn)+lift*2.171f;
            var ray=Rotate(stream,bank,phase+.177f*Mathf.Sin(phase*2+l*3));
            var u=space.User.Foot+ray*d+Up*(2.986f+.98f*air+.843f*Mathf.Cos(phase+n)+lift*1.981f);
            var g=guard+Rotate(axis,right,phase*.873f+n*2.48f)*d*1.19f+
                Up*(3.886f+1.841f*Mathf.Cos(phase*.87f+q)+lift*2.091f+.487f*air);
            float shift=Gate(clock,11.33f+q*1.41f,14.96f+q);
            p=Vector3.Lerp(u,g,(n==0?.07f:n==1?.912f:.647f)*shift);
            if(n==2)p+=bank*(2.19f*Mathf.Sin(t*1.777f+l*3.74f))+Up*(q*2.27f+ascent);
        }
        // Emit a blade at a time out of the core. Its first tangent kicks sideways.
        float loft=far?.873f+q*.511f:.696f+.527f*q;
        float bloom=Mathf.Clamp01(age/loft);
        if(bloom<1)
        {
            float spread=1-Mathf.Pow(1-bloom,2.44f);
            var tangent=Rotate(bank,stream,bird.phase+q*2.91f);
            p=Vector3.Lerp(source,p,spread)+
                (tangent*(far?4.35f:1.84f)+Up*(.974f+l))*Mathf.Sin(spread*Mathf.PI);
        }
        // Loose groups feed a rotating wheel. Final approach is along the engraved spine.
        float winding=Gate(clock,30.147f+q*.598f,bird.touch-.861f);
        if(winding>0)
        {
            float w=phase+4.17f*winding;
            float radius=(far?8.49f+n*.63f:5.71f+2.18f*l)*Mathf.Clamp01(remain*.788f);
            var lateral=Rotate(axis,right,w);
            var destination=forge+blade*space.BladeSize*(.089f+.835f*(1-q));
            var spiral=destination+lateral*radius+Up*Mathf.Sin(w*2+q)*radius*.43f;
            p=Vector3.Lerp(p,spiral,winding);
            p=Vector3.Lerp(p,destination,Gate(clock,bird.touch-.669f,bird.touch));
        }
        float show=Gate(age,0,far?.148f:.213f)*(1-Gate(clock,bird.touch-.353f,bird.touch));
        if(show<.012f)return;
        if(!bird.live)
        {
            bird.dir=p-source;
            bird.last=p;
            bird.live=true;
        }
        if(dt>0&&(p-bird.last).sqrMagnitude>.00000008f)bird.dir=p-bird.last;
        bird.last=p;
        float scale=Lengths[bird.flight.Kind]*bird.amplitude*(far?1.291f:1)*show*(1-.37f*winding);
        float bankAngle=36*air+28*Mathf.Cos(phase+q*4)+33*winding;
        float tint=far?.521f:Mathf.Lerp(.69f,.363f,Pulse(clock,15.21f,16.84f,30,31.84f));
        float merge=Gate(t,20.91f,24.12f);
        tint*=1-.537f*merge;
        float lensGap=(p-lens.transform.position).sqrMagnitude;
        // A blade that would cover the entire frame becomes a wisp and re-forms behind us.
        float beside=Gate(lensGap,.53f,3.88f);
        float pressure=show*beside;
        var course=bird.dir;
        if(formation>0)
        {
            float align=formation*Gate(bloom,.644f,.951f);
            course=Vector3.Slerp(course.normalized,wing,align);
            bankAngle=Mathf.Lerp(bankAngle,(n%2==0?-1:1)*(69+18*air),align);
            scale*=1+.34f*formation;
            tint*=1+.713f*formation;
        }
        bird.flight.Sail(fleet,far?high:near,clock,p,course,scale*beside,bankAngle,bird.thickness,pressure,far,false,tint,far?.796f:.43f+.36f*merge);
        if(!far)Shed(ref bird.wake,bird.flight,pressure*tint,.543f,.926f,q);
        else if((i&3)==0&&(clock<14.2f||clock>31.9f))Shed(ref bird.wake,bird.flight,pressure,.872f,1.92f,l);
        Longest=Mathf.Max(Longest,bird.flight.Span);
        SwordForms|=1<<bird.flight.Kind;
    }
}
