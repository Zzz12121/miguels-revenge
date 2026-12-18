using UnityEngine;

/// Scene-local visual sink for older ink events. Hits, cadence, health and navigation remain
/// in the attack systems. One strip mesh represents the quill, moving ink, drops and capillaries.
[DefaultExecutionOrder(11950)]
public sealed class InkboundSumi : MonoBehaviour
{
    // The same droplet atlas as the player's sword arts, but emitted from the moving
    // brush or wave crest. No segment is drawn back to the caster or a target.
    const int Capacity=2800;
    struct Fleck
    {
        public Vector3 at,wind;
        public float birth,life,salt,radius,gravity;
        public Color tint;
        public bool light;
    }
    readonly Fleck[] flecks=new Fleck[Capacity];
    InkStripBatch spray;
    int active;
    public int Issued {get;private set;}
    public int PeakDrops {get;private set;}

    public void Fling(Vector3 p,Vector3 impulse,float radius,int count,float life=.49f,int accent=0)
    {
        float now=Time.time;
        float energy=Mathf.Min(10,impulse.magnitude);
        for(int i=0;i<count;i++)
        {
            if(active>=Capacity){Overflows++;break;}
            Vector3 radial=Spray();
            float s=Random01(),k=Random01(),weight=Random01();
            bool hot=k>.938f;
            Color tint=hot?(accent==1?new Color(2.82f,1.12f,.43f):new Color(.76f,1.57f,1.39f)):
                k<.655f?Black(.98f):k<.831f?new Color(.041f,.104f,.111f,.89f):
                accent==1?new Color(.484f,.103f,.026f,.92f):new Color(.536f,.596f,.519f,.87f);
            flecks[active++]=new Fleck{
                at=p+radial*(radius*weight),birth=now,life=life*(.49f+.71f*Random01()),
                wind=impulse*(.27f+.83f*weight)+radial*((1.35f+.27f*energy)*(.42f+s)),
                radius=(.013f+.071f*s*s)*Mathf.Clamp(.73f+radius,.7f,2.05f),
                salt=Random01(),tint=tint,light=hot,gravity=hot?2.87f:5.81f+weight*6.37f};
            Issued++;
        }
        PeakDrops=Mathf.Max(PeakDrops,active);
    }

    void RenderFlecks(float t)
    {
        spray.Begin(eye);
        if(player)
        {
            var p=player.transform.position+Vector3.up*.95f;
            spray.Protect(new Vector4(p.x,p.y,p.z,.47f));
        }
        for(int i=active-1;i>=0;i--)
        {
            ref var q=ref flecks[i];
            float age=t-q.birth;
            if(age>=q.life){flecks[i]=flecks[--active];continue;}
            float u=age/q.life,drag=1/(1+2.28f*age);
            var v=q.wind*(drag*drag)-Vector3.up*(age*q.gravity);
            var pos=q.at+q.wind*(age*drag)-Vector3.up*(.5f*age*age*q.gravity);
            float x=Vector3.Dot(v,spray.Side),y=Vector3.Dot(v,spray.Up);
            float width=q.radius*(1-u*u*.63f);
            float length=width+Mathf.Min(width*1.81f,.0068f*Mathf.Sqrt(x*x+y*y));
            Color color=q.tint;color.a*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1,u));
            spray.Billow(pos,length,width,Mathf.Atan2(y,x),color,new Vector4(q.light?1:0,q.salt,u,0));
        }
        spray.Submit();
        Overflows+=spray.Overflow;
    }

    public static InkboundSumi Current {get;private set;}
    public static InkboundSumi At(Component source)
    {
        var s=Current;
        return s && s.isActiveAndEnabled && source && source.gameObject.scene==s.gameObject.scene ? s : null;
    }
    struct Jet
    {
        public Vector3 position,velocity,side,axis;
        public float time,life,size,seed;
        public bool white,mist,drop;
    }
    class Stroke
    {
        public Transform tip;
        public float distance;
        public Vector3 previous,heading;
        public float pressure,lastDrop,lastStroke,seed,radius;
        public bool brush;
        public void Reset(Transform follow,float width,float start)
        {
            distance=0;tip=follow;previous=tip.position;radius=width;seed=start;pressure=lastDrop=0;
            lastStroke=Time.time;
        }
    }
    readonly Jet[] jets=new Jet[292];
    readonly Stroke[] strokes=new Stroke[14];
    int first,quill;
    uint state=0x51DB28CFu;
    Vector3 ripple,push;
    float force,splashUntil;
    InkStripBatch strips;
    InkSeepage stone;
    internal InkSeepage GroundInk=>stone;
    Camera eye;
    CalligraphyBossCombat actor;
    PlayerHealth player;
    Vector3 observer;
    public int Living {get;private set;}
    public int InkPatches=>stone?.Active??0;
    public int StrokeCount {get;private set;}
    public int SpillCount {get;private set;}
    public int Drips {get;private set;}
    public int Overflows {get;private set;}
    public float Longest {get;private set;}
    public int PeakVertices {get;private set;}
    float Random01()
    {
        state^=state<<13;state^=state>>17;state^=state<<5;
        return (state & 0xffffff)*(1f/16777216);
    }
    Vector3 Spray()
    {
        float theta=Random01()*Mathf.PI*2;
        float y=Random01()*1.69f-.51f;
        return new Vector3(Mathf.Cos(theta),y,Mathf.Sin(theta)).normalized;
    }

    void Awake()
    {
        Current=this;
        InkFoley.Ready();
        strips=new InkStripBatch(transform,"行筆 • 墨舌與水沫",39512,2);
        strips.PrepareDrift();
        spray=new InkStripBatch(transform,"點墨 • 飛濺",Capacity*4,5,
            Resources.Load<Shader>("FinalChapter/Ink/Spindrift"),Resources.Load<Texture2D>("FinalChapter/Ink/Spatter"));
        stone=new InkSeepage();
        for(int i=0;i<strokes.Length;i++)strokes[i]=new Stroke();
    }
    void Start()
    {
        if(actor)return;
        var town=GetComponent<InkboundTownEncounter>();
        if(!town)town=FindAnyObjectByType<InkboundTownEncounter>();
        if(town)Observe(town.elder,town.player);
    }
    internal void Observe(CalligraphyBossCombat elder,PlayerHealth hero)
    {
        actor=elder;player=hero;
        if(!actor)return;
        var brush=actor.brush;
        if(brush && brush.brushTip)
        {
            strokes[0].brush=true;
            strokes[0].Reset(brush.brushTip,.347f,.371f);
        }
    }
    public void Follow(Transform tip,float radius)
    {
        if(!tip)return;
        quill=1+quill%(strokes.Length-1);
        strokes[quill].Reset(tip,radius,Random01());
    }
    public void Pool(Vector3 world,Vector3 direction,float width,float depth,float opacity,float life)
    {
        stone.Mark(world,direction,width,depth,opacity,life,Random01());
    }
    public void Swirl(Vector3 at,Vector3 wind,float radius,float duration)
    {
        ripple=at;push=Vector3.ClampMagnitude(wind,8);
        force=Mathf.Max(.01f,radius);splashUntil=Time.time+duration;
    }
    public void Emit(Vector3 at,Vector3 wind,float size,float life,bool white=false,bool mist=false,bool drop=false)
    {
        if(size<.001f)return;
        var drift=Spray();
        float seed=Random01();
        Vector3 direction=wind.sqrMagnitude>.005f?wind.normalized:drift;
        var side=Vector3.Cross(direction,Mathf.Abs(direction.y)>.883f?Vector3.forward:Vector3.up).normalized;
        jets[first]=new Jet
        {
            position=at,velocity=Vector3.ClampMagnitude(wind+drift*(mist?.11f:.29f),24),
            side=side,axis=Vector3.Cross(side,direction),time=Time.time,
            life=Mathf.Clamp(life,.111f,mist?3.9f:2.47f),size=Mathf.Min(size,5.34f),seed=seed,
            white=white,mist=mist,drop=drop
        };
        first=(first+1)%jets.Length;
    }

    // An oblique sheet torn off the robe, then beads that land and stain the street.
    public void Slash(Vector3 point,Vector3 cut,bool heavy)
    {
        float size=heavy?1.22f:.88f;
        for(int i=0;i<(heavy?13:8);i++)
        {
            float u=Random01();
            Vector3 spray=cut*(2.7f+3.8f*u)+Spray()*1.37f+Vector3.up*(.57f+1.94f*Random01());
            Emit(point,spray*size,(.052f+.123f*u)*size,1.44f,false,false,true);
            if(i<4)Emit(point,spray*(.293f*size),(.48f+.36f*u)*size,.52f+.31f*u,false,true);
        }
    }

    public void Burst(Vector3 p,float scale,int count)
    {
        SpillCount++;
        float power=Mathf.Sqrt(Mathf.Max(.05f,scale));
        int fans=Mathf.Clamp(count,3,21);
        Fling(p,Vector3.up*(1.53f*power),.17f*power,fans*5,.54f,1);
        for(int j=0;j<fans;j++)
        {
            float seed=Random01();
            var v=Spray()*((1.77f+2.15f*seed)*power);
            v.y+=.77f*power;
            Emit(p,v,(.46f+seed*.62f)*power,.43f+Random01()*.71f,j%11==7);
            if(j%3==0)Emit(p,v*.31f,(.633f+seed*.57f)*power,.64f+.81f*seed,false,true);
            Emit(p,v*1.27f,(.065f+seed*.112f)*power,1.56f,false,false,true);
        }
        // A burst breaks into rivulets. Material from an airborne bloom has to land first.
        if(p.y>1.83f&&!Physics.Raycast(p,Vector3.down,1.64f,~0,QueryTriggerInteraction.Ignore))return;
        Vector3 tangent=(p-(actor?actor.transform.position:p+Vector3.right));
        tangent.y=0;
        if(tangent.sqrMagnitude<.001f)tangent=Spray();
        tangent.Normalize();
        Pool(p,tangent,.49f*power,.843f*power,Mathf.Clamp01(power*.89f),4.68f);
        for(int k=0;k<9;k++)
        {
            Vector3 dx=Quaternion.AngleAxis(k*137.508f+Random01()*20,Vector3.up)*tangent;
            float l=(.32f+.66f*Random01())*power;
            Pool(p+dx*l*.453f,dx,(.052f+.151f*Random01())*power,l*.81f,.65f+.28f*Random01(),3.31f+Random01()*1.57f);
        }
    }

    static Color Black(float opacity)=>new(.0047f,.0071f,.0092f,opacity);
    static Color Ivory(float opacity)=>new(1.16f,1.096f,.94f,opacity);
    void Contour(Stroke line,float t,float dt)
    {
        bool draw=line.tip && line.tip.gameObject.activeInHierarchy;
        bool picking=line.brush;
        float speed=0;
        Vector3 p=draw?line.tip.position:line.previous;
        if(draw)
        {
            Vector3 delta=p-line.previous;
            speed=delta.magnitude/Mathf.Max(.00001f,dt);
            bool alive=!picking || actor && !actor.brush.Defeated && !actor.IsDead;
            if(delta.sqrMagnitude>9.61f || speed>92)
            {
                line.distance=0;line.pressure=0;speed=0;
            }
            if(speed>1.43f&&alive)
            {
                bool start=t-line.lastStroke>.14f;
                if(start){line.distance=0;StrokeCount++;}
                line.heading=delta.normalized;
                line.lastStroke=t;
                float a=Mathf.InverseLerp(1.52f,13.9f,speed);
                line.pressure=Mathf.Lerp(line.pressure,picking?.34f+a*.66f:1,1-Mathf.Exp(-dt*34));
                float distance=delta.magnitude;
                line.distance+=distance;
                Longest=Mathf.Max(Longest,line.distance);
                // Weight by travelled distance, so a slow frame samples the whole arc.
                int n=Mathf.Clamp(Mathf.CeilToInt(distance/(picking?.118f:.086f)),1,26);
                for(int i=0;i<n;i++)
                {
                    Vector3 at=Vector3.Lerp(line.previous,p,(i+.5f)/n);
                    Vector3 impulse=line.heading*(picking?Mathf.Min(7,speed*.23f):2.17f);
                    Fling(at,impulse,line.radius*(picking?.41f:.64f),picking?4:6,picking?.348f:.293f);
                    if(i==0||i%3==2)
                        Emit(at,impulse*.327f+Spray()*.73f,(picking?.16f+.43f*a:.63f),.423f,false,true);
                }
                if(picking && t>line.lastDrop)
                {
                    Vector3 v=line.heading*speed*.28f;
                    Emit(p,(-v+Spray())*.62f,.36f+a*.47f,.46f+.35f*a,false,true);
                    Emit(p,v+Spray()*1.28f,.039f+a*.107f,1.14f,false,false,true);
                    if(a>.35f)Emit(p,v*.44f,.17f+a*.48f,.67f);
                    line.lastDrop=t+Mathf.Lerp(.073f,.023f,a);
                    if(actor && p.y<=actor.transform.position.y+.51f)
                        Pool(p,line.heading,.23f+a*.43f,.52f+a*.94f,.68f,3.72f);
                }
            }
            else line.pressure*=Mathf.Exp(-dt*13.7f);
            line.previous=p;
            if(!picking || alive)
            {
                float radius=line.radius*(picking?.23f+.13f*line.pressure:1.08f);
                if(!picking || actor&&actor.Active)
                {
                    Vector3 tip=p+line.heading*(picking?0:radius*.32f);
                    if(!picking)
                    {
                        // Coiling wet fragments at the moving head, never an aim line.
                        var axis=Vector3.Cross(line.heading,Vector3.up);
                        if(axis.sqrMagnitude<.01f)axis=Vector3.right;else axis.Normalize();
                        for(int j=0;j<14;j++)
                        {
                            float f=Mathf.Repeat(j*.38197f+line.seed+t*2.61f,1);
                            float a=t*5+j*2.4f;
                            var rim=axis*Mathf.Cos(a)+Vector3.Cross(axis,line.heading)*Mathf.Sin(a);
                            var pos=tip+radius*(rim*(.47f+f*.92f)-line.heading*(3.17f*f));
                            float r=radius*(.63f-.34f*f);
                            strips.Drift(pos,r,r*.78f,a,j%6==0?Ivory(.41f):Black(.862f),j*.062f,f,t,true);
                        }
                    }
                    strips.Billow(tip,radius*1.51f,radius*1.89f,t*.84f,Black(.81f),
                        new Vector4(InkStripBatch.Cloud,line.seed,.62f+.27f*Mathf.Sin(8*t),t));
                    strips.Drift(tip,radius*1.31f,radius*1.43f,t,Black(.976f),line.seed,
                        .28f+.167f*Mathf.Sin(t*9),t,true);
                }
            }
        }

    }

    void Draw(ref Jet jet,float t,float dt)
    {
        float age=t-jet.time;
        if(age<0 || age>=jet.life)return;
        Living++;
        float u=age/jet.life,w=1-u,seed=jet.seed;
        float scale=jet.size;
        var v=jet.velocity;
        if(t<splashUntil&&force>0)
            jet.velocity+=push*(dt*2.5f*Mathf.Clamp01(1-Vector3.Distance(jet.position,ripple)/force));
        if(jet.drop)
        {
            var before=jet.position;
            jet.velocity+=Vector3.down*(11.6f*dt);
            var delta=(v+jet.velocity)*(.5f*dt);
            if(jet.velocity.y<0&&delta.sqrMagnitude>1e-7f &&
               Physics.Raycast(before,delta,out var hit,delta.magnitude,~0,QueryTriggerInteraction.Ignore) &&
               !hit.collider.GetComponentInParent<PlayerHealth>() && !hit.collider.GetComponentInParent<CalligraphyBossCombat>())
            {
                float r=Mathf.Clamp(scale*(.81f-seed*.31f),.036f,.47f);
                if(hit.normal.y>.44f)Pool(hit.point,v,r,r*(1.43f+Mathf.Min(1.6f,v.magnitude*.18f)),.83f,3.1f+1.81f*seed);
                Drips++;jet.life=0;return;
            }
            jet.position+=delta;
            var sideways=strips.Normal(jet.position,jet.velocity);
            float bead=scale*(.193f+.191f*w);
            float stretch=1.15f+Mathf.Min(2.3f,jet.velocity.magnitude*.16f);
            strips.Card(jet.position,sideways*bead,jet.velocity.normalized*(bead*stretch),Black(.92f*Mathf.Min(1,6*w)),
                new Vector4(InkStripBatch.Mote,seed,0,age));
            return;
        }

        float angle=age*3.82f+seed*7;
        var whirl=jet.side*Mathf.Cos(angle)+jet.axis*Mathf.Sin(angle);
        float drift=jet.mist?.842f:2.12f;
        jet.position+=(v*Mathf.Exp(-age*drift)+(.293f*Vector3.up+.565f*whirl)*u*scale)*dt;
        if((jet.position-observer).sqrMagnitude>87*87)return;
        float fade=w*w*(3-2*w);
        float attack=Mathf.Clamp01(age*22+.13f);
        if(jet.mist)
        {
            float breadth=scale*(.22f+.74f*Mathf.Sqrt(u));
            var tone=jet.white?Ivory(.54f):Black(.578f);
            tone.a*=fade*attack;
            strips.Billow(jet.position,breadth*.82f,breadth,seed*6.283f+age*.37f,tone,
                new Vector4(InkStripBatch.Cloud,seed,u,t));
            return;
        }
        // A claw of paint separates into an opaque head and two diffusing fragments.
        var pigment=jet.white?Ivory(.53f*attack*fade):Black(.918f*attack*fade);
        float size=scale*(.233f+.262f*u);
        strips.Drift(jet.position,size,size*.81f,angle*.41f,pigment,seed,u,t,true);
        var edge=jet.position+whirl*(size*(.38f+u))-.033f*v;
        pigment.a*=.68f;
        strips.Drift(edge,size*.73f,size*.84f,-angle,pigment,1-seed,u,t);
    }

    void LateUpdate()
    {
        if(!eye)eye=Camera.main;
        if(!eye||Time.deltaTime<=0)return;
        float t=Time.time,dt=Mathf.Min(.064f,Time.deltaTime);
        Living=0;
        strips.Begin(eye);
        observer=eye.transform.position;
        foreach(var stroke in strokes)Contour(stroke,t,dt);
        for(int i=0;i<jets.Length;i++)Draw(ref jets[i],t,dt);
        RenderFlecks(t);
        strips.Submit();
        PeakVertices=Mathf.Max(PeakVertices,strips.Count);
        Overflows+=strips.Overflow;
        stone.Draw(player?player.transform.position:observer);
    }

    internal void Feed(InkWakeStream stream,Vector3 at)
    {
        float t=Time.time;
        // Keep the volume centred on the closest relevant contact. The outer plume uses strips.
        for(int i=0;i<jets.Length;i++)
        {
            ref var jet=ref jets[i];
            float age=t-jet.time;
            if(age>=jet.life||jet.drop||jet.white||age<0||age>.58f||(jet.position-at).sqrMagnitude>67)continue;
            float r=jet.size*(jet.mist?.133f:.091f);
            float coverage=Mathf.Min(.75f,jet.size*.54f)*(1-age/jet.life);
            stream.Inject(jet.position,jet.velocity*Mathf.Exp(-age*3),r,coverage);
        }
    }

    public void Clear()
    {
        if(strips==null)return;
        foreach(var stroke in strokes)
        {
            stroke.distance=0;stroke.pressure=0;
            if(!stroke.brush)stroke.tip=null;
        }
        System.Array.Clear(jets,0,jets.Length);
        Living=first=active=0;force=0;spray.Hide();
        stone.Clear();strips.Hide();
    }
    void OnDestroy()
    {
        if(Current==this)Current=null;
        strips?.Dispose();spray?.Dispose();stone?.Dispose();
    }
}
