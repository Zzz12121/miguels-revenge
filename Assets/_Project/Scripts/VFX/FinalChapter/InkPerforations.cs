using UnityEngine;
using static InkGesture;

/// The painted wall remains solid for feet and cameras. A passing stroke briefly combs
/// pigment out through BOTH faces and draws the ink back. No physics or damage callbacks.
[DefaultExecutionOrder(11600),DisallowMultipleComponent]
public sealed class InkPerforations:MonoBehaviour
{
    public static InkPerforations Current{get;private set;}
    public int Crossings{get;private set;}
    public int Warnings{get;private set;}
    public int Leaves{get;private set;}
    public int Walls{get;private set;}
    public int Other{get;private set;}
    public int Peak{get;private set;}
    public int Overflow{get;private set;}
    public int Active{get;private set;}
    public float TopSpeed{get;private set;}
    public Vector3 Last{get;private set;}
    public float LoadMs{get;private set;}
    public int Surfaces=>map?.Instances??0;
    public int ReadErrors=>map?.Unreadable??0;
    public int Triangles=>map?.Triangles??0;
    public int Visits=>map?.Visits??0;

    const int Limit=36,Stamps=14;
    static readonly int Holes=Shader.PropertyToID("_IT_Rips");
    static readonly int Count=Shader.PropertyToID("_IT_RipCount");
    static readonly int Axis=Shader.PropertyToID("_IT_Egress");
    static readonly int Region=Shader.PropertyToID("_IT_RipBounds");
    struct Rip
    {
        public Vector3 p,dir,normal;
        public float at,radius,speed,seed,life;
        public bool bud,leaf,petal;
    }
    readonly Rip[] rips=new Rip[Limit];
    readonly Vector4[] holes=new Vector4[Stamps],axes=new Vector4[Stamps];
    InkPassageMap map;
    InkPassageMap.Mark strike;
    InkStripBatch batch;
    Camera eye;
    Vector3 path;
    int next;
    float size,speed,nextAudio,exitDepth;
    Vector3 breakPoint;
    bool inLeaves;
    bool future,quiet,petal;

    void OnEnable()
    {
        Current=this;
        strike=Stamp;
        CalligraphyVisualContact.Swept+=Listen;
    }
    void Start()
    {
        float before=Time.realtimeSinceStartup;
        map=new InkPassageMap(transform.root);
        LoadMs=(Time.realtimeSinceStartup-before)*1000;
        batch=new InkStripBatch(transform,"透紙 • 逆鋒與破風",34960,7);
        eye=Camera.main;
    }
    void Listen(Transform source,Vector3 a,Vector3 b,float radius,Vector3 wind)
    {
        if(!source||source.gameObject.scene!=gameObject.scene)return;
        // Direct player contacts already sweep the entire sword path below. The visual
        // contact event still displaces residents and wares, including the grounded shock.
        if(source.TryGetComponent<PlayerInkArts>(out var artist)&&artist.Playing)return;
        Trace(a,b,radius,wind.magnitude);
    }
    public void Trace(Vector3 a,Vector3 b,float width,float rate,bool anticipate=false,bool distant=false,bool flower=false)
    {
        if(map==null||Time.deltaTime<=0||!eye||rate<.82f)return;
        Vector3 span=b-a;
        float d=span.sqrMagnitude;
        if(d<.000001f||d>80*80)return;
        float reach=distant?29:48;
        if((eye.transform.position-InkboundDisturbanceSource.Closest(eye.transform.position,a,b)).sqrMagnitude>reach*reach)return;
        path=span.normalized;
        speed=Mathf.Min(77,rate);
        size=Mathf.Clamp((.103f+.713f*width+speed*.0053f)*(distant?.77f:1),.156f,1.647f);
        future=anticipate;
        quiet=distant;
        petal=flower;
        exitDepth=float.NegativeInfinity;
        map.Cross(a,b,strike);
        if(!quiet&&!future&&Time.time>=nextAudio&&exitDepth>float.NegativeInfinity)
        {
            nextAudio=Time.time+.173f;
            InkFoley.Exit(breakPoint,size,speed,inLeaves);
            if(size>.53f&&!InkboundFinale.InSequence)ThirdPersonCamera.ImpactAtMain(breakPoint,Mathf.Min(.054f,size*.037f),.102f);
        }
    }
    void Stamp(Vector3 p,Vector3 normal,int family)
    {
        float now=Time.time;
        if(normal.sqrMagnitude<.01f)return;
        if(Vector3.Dot(normal,path)<0)normal=-normal;
        // Include even a coalesced back face. Choose the last surface along the stroke, not the first collider.
        if(!future&&!quiet&&now>=nextAudio&&(eye.transform.position-p).sqrMagnitude<=23*23)
        {
            float along=Vector3.Dot(p,path);
            if(along>exitDepth){exitDepth=along;breakPoint=p;inLeaves=family==6;}
        }
        // The two sides of one thin wall often intersect in the same frame. Throttle
        // overlapping strokes locally, leaving the far wall of the same house independent.
        for(int i=0;i<rips.Length;i++)
        {
            ref Rip older=ref rips[i];
            if(older.life<=0||now-older.at>(future?.206f:.137f))continue;
            if(older.bud&&!future)continue;
            float contact=(size+older.radius)*.56f;
            if((older.p-p).sqrMagnitude<contact*contact&&Vector3.Dot(older.dir,path)>.27f)
            {
                // A thick wall has two faces. A warning must surface on the EXIT,
                // even when the nearby entry is coalesced for the visual budget.
                if(future&&older.bud&&Vector3.Dot(p-older.p,path)>0)
                {
                    older.p=p;
                    older.normal=normal;
                }
                return;
            }
        }
        float seed=Mathf.Repeat((Crossings+Warnings+3)*.618034f,1);
        rips[next]=new Rip{p=p,dir=path,normal=normal,at=now,radius=size,speed=speed,
            seed=seed,life=future?.342f:quiet?.421f:.625f+.169f*size,bud=future,leaf=family==6,petal=petal};
        next=(next+1)%Limit;
        if(future){Warnings++;return;}
        Last=p;
        TopSpeed=Mathf.Max(TopSpeed,speed);
        Crossings++;
        if(family==6)Leaves++;
        else if(family<=2)Walls++;
        else Other++;
        if(quiet)return;
        var sumi=InkboundSumi.Current;
        if(sumi)
        {
            var side=Vector3.Cross(path,Mathf.Abs(path.y)>.87f?Vector3.forward:Vector3.up).normalized;
            Vector3 lift=Vector3.Cross(side,path);
            for(int i=0;i<7;i++)
            {
                var radial=Rotate(side,lift,seed*6.28f+i*2.4f);
                Vector3 wind=path*(speed*(.483f-.041f*i))+radial*(1.34f+size*3.3f)+Vector3.up*1.03f;
                sumi.Emit(p+normal*.061f,wind,size*(.096f+.057f*Mathf.Cos(i)),.58f+.07f*i,!petal&&i==3,false,true);
            }
            sumi.Emit(p+normal*.19f,path*Mathf.Min(4,speed*.31f),size*.813f,.573f,false,true);
        }
    }

    void LateUpdate()
    {
        if(!eye||!eye.isActiveAndEnabled)eye=Camera.main;
        if(!eye||batch==null)return;
        batch.Begin(eye);
        int masks=0;
        Active=0;
        Bounds bounds=default;
        for(int j=0;j<Limit;j++)
        {
            ref var r=ref rips[(next+Limit-1-j)%Limit];
            float age=Time.time-r.at;
            if(age>=r.life||r.life<=0)continue;
            float u=age/r.life;
            float radius=r.radius;
            if(!r.bud&&masks<Stamps)
            {
                float width=radius*(.56f+.55f*Gate(u,0,.127f))*(1-.999f*Gate(u,.316f,.937f));
                if(width>.006f)
                {
                    holes[masks]=new Vector4(r.p.x,r.p.y,r.p.z,1/width);
                    axes[masks]=new Vector4(r.dir.x,r.dir.y,r.dir.z,u);
                    var reach=new Bounds(r.p,Vector3.one*(4.7f*width));
                    if(masks==0)bounds=reach;
                    else bounds.Encapsulate(reach);
                    masks++;
                }
            }
            if(batch.Remaining>1200)Draw(r,age,u,Active<11);
            Active++;
        }
        Shader.SetGlobalFloat(Count,masks);
        if(masks>0)
        {
            Shader.SetGlobalVectorArray(Holes,holes);
            Shader.SetGlobalVectorArray(Axis,axes);
            var c=bounds.center;
            Shader.SetGlobalVector(Region,new Vector4(c.x,c.y,c.z,bounds.extents.sqrMagnitude));
        }
        if(batch.Count==0)batch.Hide();else batch.Submit();
        Overflow+=batch.Overflow;
        Peak=Mathf.Max(Peak,batch.Count);
    }

    void Draw(in Rip hit,float age,float u,bool detail)
    {
        float s=hit.seed,w=hit.radius;
        Vector3 p=hit.p,normal=hit.normal,dir=hit.dir;
        Vector3 horiz=Vector3.Cross(normal,Mathf.Abs(normal.y)>.85f?Vector3.forward:Vector3.up).normalized;
        var rise=Vector3.Cross(horiz,normal);
        float fade=1-Gate(u,.28f,.99f);
        if(hit.bud)
        {
            float wane=Gate(u,0,.26f)*fade;
            for(int n=0;n<14;n++)
            {
                float seed=Mathf.Repeat(s+n*.61803f,1);
                var ray=Rotate(horiz,rise,n*2.4f+s);
                var place=p+normal*.066f+ray*(w*(.11f+.601f*seed));
                float radius=w*(.083f+.254f*seed)*(.67f+u);
                batch.Drift(place,radius,radius*.93f,n,Soot(wane*.71f),seed,u,age,true);
            }
            return;
        }
        if(hit.petal)
        {
            // The wet outline on the actual cut surface is the only rim. Pull a few
            // torn fragments off the exit face along the direction of the flying blade.
            float power=1-Mathf.Exp(-age*8.743f);
            float travel=power*Mathf.Min(3.75f,hit.speed*.071f);
            for(int i=0;i<(detail?17:6);i++)
            {
                float k=Mathf.Repeat(7.91f*s+i*.618034f,1);
                float phase=s*9.32f+2.398f*i;
                var d=Rotate(horiz,rise,phase);
                var axis=dir+d*(.217f+.46f*k);
                var at=p+d*(w*(.418f+.49f*k+.56f*power))
                    +axis*(.035f+travel*(.23f+.874f*k))-Vector3.up*(age*age*2.491f);
                if((i&3)==0)
                {
                    var tint=i%8==0?Soot(fade*.59f):new Color(.157f,.029f,.074f,fade*.428f);
                    float r=w*(.46f+.63f*k+.48f*power);
                    batch.Drift(at,r,r*.771f,phase+u,tint,k,u,Time.time,i==0);
                }
                else
                {
                    float size=w*(.037f+.183f*k*k);
                    batch.Billow(at,size,size*(.381f+.413f*k),phase+u*5.1f,
                        Soot(.9f*fade),new Vector4(11,k,u,Time.time));
                }
            }
            return;
        }
        float speed=Mathf.Clamp(hit.speed,.64f,37);
        float tearw=w*(.713f+Gate(u,0,.126f)*.483f)*(1-Gate(u,.43f,.98f));
        float crest=w*(.67f+1.68f*Gate(u,0,.431f));
        float trail=fade*(1-Gate(u,.25f,.73f));
        var entry=p-normal*.059f;
        var exit=p+normal*.063f;
        if(detail)
        {
            Arc(batch,entry,horiz,rise,s*227-u*97,344,tearw,w*.287f,Soot(fade),s,w*.097f,w*.053f,InkStripBatch.Wet,28);
            Arc(batch,exit,horiz,rise,s*272+u*89,333,tearw,w*.214f,Soot(fade),s,w*.087f,w*.044f,InkStripBatch.Hair,29);
            Arc(batch,exit+normal*age*.49f,horiz,rise,s*321+u*124,279,crest,w*.037f,Chalk(trail*.83f),s,w*.088f,w*.047f,InkStripBatch.Hair,36);
        }
        float force=(1-Mathf.Exp(-age*8))*(speed*.128f+w*1.17f);
        float reach=force*(1-Gate(u,.681f,1));
        float rush=Gate(u,.161f,.684f);
        for(int i=0;i<(detail?13:4);i++)
        {
            float a=s*13+i*2.4f,fan=Mathf.Repeat(i*.767f+s,1);
            var b=Rotate(horiz,rise,a);
            var cross=Rotate(horiz,rise,a+1.57f);
            var q=exit+b*(w*(.14f+.484f*fan));
            Vector3 end=q+dir*(reach*(.49f+fan))+(b+normal*.33f)*(crest*(.31f+fan*.392f))-
                Vector3.up*(age*age*2.74f*fan);
            var bend=Vector3.Lerp(q,end,.52f)+b*(w*.47f)-cross*(w*.16f);
            var tint=i%5==0?Chalk(.873f*trail):Soot(fade*.958f);
            int kind=i%3==0?InkStripBatch.Hair:InkStripBatch.Stroke;
            if(trail>.01f)
                Filament(batch,q,bend-cross*(w*.17f),bend+dir*.22f,end,rush,1,w*(.078f+.103f*fan),tint,kind,s+i*.23f,11,w*.029f,age*5);
            if(i%3!=1)
            {
                float length=w*(.07f+.143f*fan)*fade;
                Vector3 along=(dir+b*.46f).normalized;
                var width=batch.Normal(end,along);
                batch.Card(end,width*length*(hit.leaf?.47f:.29f),along*length,tint,new Vector4(hit.leaf?InkStripBatch.Foil:InkStripBatch.Mote,s,fan,u));
            }
            if(i%3==1&&detail)
            {
                var root=entry+b*(crest*.86f)-dir*(w*(.43f+fan));
                Filament(batch,root,root-cross*(w*.4f),entry+b*(tearw*.8f),entry,Gate(u,.16f,.65f),1,w*.13f,Soot(trail),InkStripBatch.Hair,s,11);
            }
        }
    }
    void OnDisable()
    {
        CalligraphyVisualContact.Swept-=Listen;
        if(Current!=this)return;
        Current=null;
        Shader.SetGlobalFloat(Count,0);
        batch?.Hide();
    }
    void OnDestroy()=>batch?.Dispose();
}
