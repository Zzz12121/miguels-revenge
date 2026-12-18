using UnityEngine;

/// <summary>Articulated serpentine dragon. Every ring follows an earlier point on the head's path.</summary>
public sealed partial class CalligraphyInkDragon : MonoBehaviour
{
    public bool Impacted {get;private set;}
    public float speed=22,bodyWave=.65f,bodyDelay=.028f;
    const int Rings=42,Sides=9;
    CalligraphyInkField ink;
    PlayerHealth player;
    CalligraphyPaintingWorld paintingWorld;
    Mesh mesh;
    MeshRenderer body;
    LineRenderer warning;
    float impactRadius=6;
    Transform head,jaw;
    readonly Transform[] legs=new Transform[4];
    readonly LineRenderer[] feet=new LineRenderer[4];
    readonly Renderer[][] limbRenderers=new Renderer[4][];
    readonly LineRenderer[] whiskers=new LineRenderer[2];
    readonly LineRenderer[] mane=new LineRenderer[3];
    readonly LineRenderer[,] claws=new LineRenderer[4,3];
    readonly Vector3[] manePoints=new Vector3[Rings-3];
    readonly Vector3[] whiskerPoints=new Vector3[12];
    readonly Vector3[] centers=new Vector3[Rings];
    readonly Vector3[] verts=new Vector3[Rings*Sides];
    readonly Color[] colors=new Color[Rings*Sides];
    Renderer[] details;
    Vector3 start,target,axis,side,previous;
    float scale,age,delay,travel,flightDuration,impactAge,emitClock;
    bool giant,diving,damaged;
    float damage;
    Vector3 pursuitPosition,pursuitDirection;
    float nextContact,passUntil;
    PaintingDragonSwim swim;
    internal bool Passing=>paintingWorld && swim.Passing;
    internal int PassCount=>swim.Passes;
    public bool IsHoming=>!giant;
    public Vector3 TrackedPosition=>target;
    public float BodyScale=>scale;
    public float ThicknessMultiplier=>giant?2:1;
    public bool TelegraphVisible=>warning && warning.enabled;
    public bool IsDiving=>diving;
    public float LegThicknessMultiplier=>paintingWorld?3:1;
    public bool CanDamage=>!paintingWorld || (swim.Passing && paintingWorld.DragonsCanDamage);

    internal void InitializePainting(CalligraphyInkField field,PlayerHealth victim,CalligraphyPaintingWorld owner,
        int index,int count,float size,float damageAmount)
    {
        paintingWorld=owner;
        var center=victim.transform.position+Vector3.up;
        swim.Begin(center,index,count);
        diving=true;
        Initialize(field,victim,swim.Position,center,size,0,false,damageAmount);
    }

    public void Initialize(CalligraphyInkField field,PlayerHealth victim,Vector3 from,Vector3 to,float size,float wait,bool large,float damageAmount=0,float diveSpeed=26,float blastRadius=6)
    {
        ink=field;player=victim;start=from;target=to;scale=size;delay=wait;giant=large;
        damage=damageAmount>0?damageAmount:large?35:15;speed=large?Mathf.Max(.1f,diveSpeed):18;impactRadius=blastRadius;
        axis=paintingWorld?swim.Heading:(target-start).normalized;
        side=Vector3.Cross(axis,Vector3.up).normalized;if(side.sqrMagnitude<.01f)side=Vector3.right;
        flightDuration=Vector3.Distance(start,target)/speed;previous=from;
        pursuitPosition=from;pursuitDirection=axis;
        for(int i=0;i<Rings;i++)centers[i]=Path(-i*.045f);
        if(paintingWorld && MakeRiverSpirit(from))return;
        mesh=CalligraphyGeometry.Loft(new Vector3[Rings],MakeRadii(),Sides);mesh.MarkDynamic();
        body=CalligraphyGeometry.MeshObject("Continuous ink spine",transform,mesh,ink.sculptureMaterial);
        var h=new GameObject("Horned dragon head");h.transform.SetParent(transform,false);head=h.transform;
        HeadShape();
        for(int i=0;i<mane.Length;i++)
            mane[i]=CalligraphyGeometry.Line("Continuous dorsal ink ribbon",transform,ink.ribbonMaterial,new Vector3[Rings-3],.24f*scale,true);
        for(int i=0;i<4;i++)
        {
            var limb=new GameObject("Articulated claw "+i);limb.transform.SetParent(transform,false);legs[i]=limb.transform;
            feet[i]=CalligraphyGeometry.Line("Jointed shoulder elbow and palm",limb.transform,ink.sculptureMaterial,new Vector3[4],.19f*LegThicknessMultiplier);
            for(int k=0;k<3;k++)
            {
                float f=k-1;
                claws[i,k]=CalligraphyGeometry.Line("Articulated talon",limb.transform,ink.sculptureMaterial,new Vector3[3],.075f);
            }
            limbRenderers[i]=limb.GetComponentsInChildren<Renderer>();
        }
        if(large)
        {
            var points=new Vector3[65];
            for(int i=0;i<points.Length;i++){float a=i*Mathf.PI*2/64;points[i]=target+new Vector3(Mathf.Cos(a)*impactRadius,.06f,Mathf.Sin(a)*impactRadius);}
            warning=CalligraphyGeometry.Line("Landing warning perimeter (no Taiji)",transform,ink.ribbonMaterial,points,.09f,true);
        }
        details=head.GetComponentsInChildren<Renderer>();
    }
    Vector2[] MakeRadii(){var a=new Vector2[Rings];for(int i=0;i<Rings;i++)a[i]=Vector2.one*.1f;return a;}
    void HeadShape()
    {
        var skull=CalligraphyGeometry.Loft(new[]{new Vector3(0,0,-.35f),new Vector3(0,.1f,0),new Vector3(0,.13f,.42f),new Vector3(0,.02f,.85f),new Vector3(0,.09f,1.05f),new Vector3(0,.09f,1.08f)},
            new[]{new Vector2(.2f,.22f),new Vector2(.5f,.42f),new Vector2(.44f,.3f),new Vector2(.26f,.14f),new Vector2(.3f,.2f),new Vector2(.01f,.01f)},14);
        CalligraphyGeometry.MeshObject("Long dragon skull and muzzle",head,skull,ink.sculptureMaterial);
        var j=new GameObject("Hinged lower jaw");j.transform.SetParent(head,false);j.transform.localPosition=new Vector3(0,-.15f,.25f);jaw=j.transform;
        CalligraphyGeometry.MeshObject("Lower jaw",jaw,CalligraphyGeometry.Loft(new[]{Vector3.zero,new Vector3(0,0,.65f),new Vector3(0,.04f,.9f)},new[]{new Vector2(.3f,.09f),new Vector2(.23f,.06f),Vector2.zero}),ink.sculptureMaterial);
        for(int sign=-1;sign<=1;sign+=2)
        {
            Vector3 s=new Vector3(sign,1,1);
            Vector3 V(float x,float y,float z)=>Vector3.Scale(new Vector3(x,y,z),s);
            CalligraphyGeometry.Line("Swept antler",head,ink.sculptureMaterial,new[]{V(.32f,.25f,-.15f),V(.5f,.65f,-.3f),V(.64f,.95f,-.65f),V(.8f,1.15f,-.9f)},.19f*scale);
            CalligraphyGeometry.Line("Antler branch",head,ink.sculptureMaterial,new[]{V(.5f,.65f,-.3f),V(.75f,.82f,-.15f),V(.95f,1.05f,-.22f)},.13f*scale);
            var eye=CalligraphyGeometry.MeshObject("Pearl eye",head,CalligraphyGeometry.Quad(),ink.paperMaterial);
            eye.transform.localPosition=V(.425f,.23f,.38f);eye.transform.localRotation=Quaternion.Euler(0,sign*65,0);eye.transform.localScale=new Vector3(.22f,.12f,.1f);
            var brow=CalligraphyGeometry.Line("Heavy brow",head,ink.sculptureMaterial,new[]{V(.49f,.29f,.2f),V(.46f,.36f,.48f),V(.28f,.3f,.65f)},.16f*scale);
            for(int tuft=0;tuft<4;tuft++)
                CalligraphyGeometry.Line("Dragon cheek mane",head,ink.ribbonMaterial,new[]{V(.4f,.1f-tuft*.07f,-.05f),V(.8f,.3f-tuft*.14f,-.4f),V(.95f,.5f-tuft*.22f,-1.0f)},.3f*scale);
            whiskers[sign==1?1:0]=CalligraphyGeometry.Line("Flowing whisker",head,ink.sculptureMaterial,new Vector3[12],.055f);
            for(int tooth=0;tooth<3;tooth++)
                CalligraphyGeometry.Line("Fang",head,ink.paperMaterial,new[]{V(.22f,-.08f,.55f+tooth*.16f),V(.2f,-.23f,.6f+tooth*.16f)},.06f);
        }
        CalligraphyGeometry.Line("Chin beard",jaw,ink.ribbonMaterial,new[]{new Vector3(0,-.05f,.6f),new Vector3(0,-.45f,.4f),new Vector3(0,-.8f,-.3f)},.25f);
        head.localScale=new Vector3(ThicknessMultiplier,ThicknessMultiplier,1)*scale;
    }
    public void Dive()
    {
        if(diving)return;
        CalligraphyAudio.DragonDive(transform.position,giant);
        // Lock once at the downward brush strike, not at the start of the wind-up.
        if(giant && player)
        {
            Vector3 locked=CalligraphyGeometry.Ground(player.transform.position,player.transform);
            Vector3 shift=locked-target;target=locked;start+=shift;previous+=shift;
            for(int i=0;i<Rings;i++)centers[i]+=shift;
            if(warning)for(int i=0;i<warning.positionCount;i++)warning.SetPosition(i,warning.GetPosition(i)+shift);
        }
        diving=true;travel=0;
    }

    void Swim(float dt)
    {
        bool wasPassing=swim.Passing;
        float before=swim.SecondsFromPass;
        swim.Step(target,age,dt);
        pursuitPosition=swim.Position;
        pursuitDirection=swim.Heading;
        if(!wasPassing && swim.Passing)
        {
            damaged=false;
            CalligraphyAudio.DragonDive(pursuitPosition,false);
            whoosh=age;
        }
        if(before<0 && swim.SecondsFromPass>=0)
        {
            float u=Mathf.InverseLerp(before,swim.SecondsFromPass,0);
            ripplePoint=Vector3.Lerp(previous,pursuitPosition,u);
            ripplePoint.y=player.FeetY+.054f;
            rippleDirection=pursuitDirection;
            crossedAt=age;
            InkFoley.Play(InkFoley.Sound.Wake,pursuitPosition,.674f,1.27f);
        }
    }

    Vector3 Path(float t)
    {
        if(t<0)
        {
            float d=-t*10;
            return start-axis*d+side*Mathf.Sin(d*.38f)*1.2f*scale+Vector3.Cross(axis,side)*(Mathf.Cos(d*.3f)-1)*.7f*scale;
        }
        float u=Mathf.Clamp01(t/flightDuration);
        float acceleration=giant?u*u:u;
        Vector3 p=Vector3.Lerp(start,target,acceleration);
        p+=side*Mathf.Sin(u*Mathf.PI*2)*Mathf.Sin(u*Mathf.PI)*(giant?1.1f:2.5f);
        return p;
    }
    void Update()
    {
        if(!ink)return;
        age+=Time.deltaTime;
        if(!diving && age>=delay)Dive();
        if(diving)travel+=Time.deltaTime;
        float phase=diving?travel:-.2f;
        if(!giant && player)
        {
            target=player.transform.position+Vector3.up;
            if(paintingWorld)Swim(Time.deltaTime);
            else if(diving)
            {
                Vector3 desired=(target-pursuitPosition).normalized;
                if(Time.time>=passUntil)pursuitDirection=Vector3.RotateTowards(pursuitDirection,desired,2.3f*Time.deltaTime,0).normalized;
                pursuitPosition+=pursuitDirection*speed*Time.deltaTime;
            }
            centers[0]=pursuitPosition;
            for(int i=1;i<Rings;i++)
            {
                Vector3 delta=centers[i]-centers[i-1];
                if(delta.sqrMagnitude<.0001f)delta=-pursuitDirection;
                // Thickness is independent of spine length, so a wider dragon does not become a 40m pipe.
                Vector3 wave=side*Mathf.Sin(age*3-i*.32f)*.18f*Time.deltaTime;
                centers[i]=centers[i-1]+(delta+wave).normalized*.44f;
            }
            axis=pursuitDirection;side=Vector3.Cross(axis,Vector3.up).normalized;
            if(side.sqrMagnitude<.01f)side=Vector3.right;
            if(!paintingWorld && Time.time>=nextContact)damaged=false;
        }
        else for(int i=0;i<Rings;i++)
        {
            float lag=i*bodyDelay*scale;
            centers[i]=Path(phase-lag);
            centers[i]+=side*(Mathf.Sin(age*4-i*.38f)*bodyWave*scale*(i/(float)Rings));
            centers[i]+=Vector3.Cross(axis,side)*(Mathf.Sin(age*3-i*.3f)*.16f*scale*i/Rings);
        }
        if(spirit!=null)DrawRiverSpirit();
        else DrawOriginalBody();
        CheckImpact();
    }

    void DrawOriginalBody()
    {
        head.position=centers[0];head.rotation=Quaternion.LookRotation((centers[0]-centers[1]).normalized,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up);
        jaw.localRotation=Quaternion.Euler(15+Mathf.Sin(age*5)*14+(diving?16:0),0,0);
        for(int i=0;i<Rings;i++)
        {
            Vector3 tangent=(i==0?centers[0]-centers[1]:centers[i-1]-centers[i]).normalized;
            Vector3 right=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.9f?Vector3.forward:Vector3.up).normalized;
            Vector3 up=Vector3.Cross(right,tangent);
            float radius=Mathf.Lerp(.32f,.015f,Mathf.Pow(i/(float)(Rings-1),1.4f))*scale*ThicknessMultiplier;
            float dissolve=Impacted?Mathf.Clamp01((travel-flightDuration-i*bodyDelay*scale)/.35f):0;
            float appear=Mathf.Clamp01(age*1.4f-i*.016f);
            for(int k=0;k<Sides;k++)
            {
                int id=i*Sides+k;float a=k*2*Mathf.PI/Sides;
                verts[id]=transform.InverseTransformPoint(centers[i]+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*radius);
                colors[id]=new Color(1,1,1,appear*(1-dissolve));
            }
        }
        mesh.vertices=verts;mesh.colors=colors;mesh.RecalculateNormals();mesh.RecalculateBounds();
        float headFade=Impacted?Mathf.Clamp01((travel-flightDuration)/.4f):0;
        foreach(var r in details)CalligraphyGeometry.Tint(r,r.name=="Pearl eye" || r.name=="Fang"?new Color(.94f,.94f,.84f):new Color(.015f,.023f,.025f),Mathf.Clamp01(age),headFade);
        for(int i=0;i<mane.Length;i++)
        {
            for(int k=0;k<manePoints.Length;k++)
            {
                int ring=k+3;Vector3 tangent=(centers[ring-1]-centers[ring]).normalized;
                Vector3 dorsal=Vector3.Cross(tangent,side).normalized;
                float taper=1-ring/(float)Rings;
                manePoints[k]=centers[ring]+dorsal*(.32f+.10f*Mathf.Sin(age*3-k*.4f+i))*scale*taper+side*(i-1)*.16f*scale*taper;
            }
            mane[i].SetPositions(manePoints);
            float fade=Impacted?Mathf.Clamp01((travel-flightDuration)/1.5f):0;
            CalligraphyGeometry.Tint(mane[i],new Color(.025f,.03f,.03f),Mathf.Clamp01(age),fade);
        }
        for(int i=0;i<4;i++)
        {
            int ring=i<2?8:23;float sign=i%2==0?-1:1;
            Vector3 limbDirection=(centers[ring-1]-centers[ring]).normalized;
            legs[i].position=centers[ring];legs[i].rotation=Quaternion.LookRotation(limbDirection,head.up);legs[i].localScale=new Vector3(sign*ThicknessMultiplier,ThicknessMultiplier,1)*scale;
            float swing=Mathf.Sin(age*3+i*1.5f)*.38f;
            Vector3 palm=new Vector3(1.25f,-.78f,.35f+swing);
            feet[i].SetPositions(new[]{Vector3.zero,new Vector3(.55f,-.18f,-.3f+swing),new Vector3(.85f,-.65f,.15f+swing),palm});
            float spread=.12f+.18f*(.5f+.5f*Mathf.Sin(age*2.7f+i));
            for(int k=0;k<3;k++)
            {
                Vector3 end=palm+new Vector3(.6f,-.28f,(k-1)*spread);
                claws[i,k].SetPositions(new[]{palm,palm+new Vector3(.38f,-.04f,(k-1)*spread),end});
            }
            float fade=Impacted?Mathf.Clamp01((travel-flightDuration-ring*bodyDelay*scale)/.4f):0;
            foreach(var r in limbRenderers[i])CalligraphyGeometry.Tint(r,new Color(.01f,.018f,.02f),1,fade);
        }
        for(int i=0;i<2;i++)
        {
            float sign=i==0?-1:1;
            for(int k=0;k<12;k++){float u=k/11f;whiskerPoints[k]=new Vector3(sign*(.24f+u*1.5f),-.02f+Mathf.Sin(u*6+age*3)*u*.16f,.95f-u*u*1.9f);}
            whiskers[i].SetPositions(whiskerPoints);
        }
    }
    void CheckImpact()
    {
        // Keep collision, attack order and contact timings independent of the painted skin.
        if(warning)warning.enabled=!Impacted;
        emitClock-=Time.deltaTime;
        if(emitClock<=0&&spirit==null)
        {
            emitClock=.28f;ink.Emit(centers[18],-axis*2,.6f*scale,1.8f);
        }
        if(diving && !damaged && player && CanDamage)
        {
            // The separate falling dragon can be split. Swimming dragons keep their course.
            if(giant&&!Impacted&&PlayerInkArts.ScatterIncoming(previous,centers[0],1.8f*scale))
            {
                ink.Burst(centers[0],1.21f,16);
                Destroy(gameObject);
                return;
            }
            Vector3 p=player.transform.position+Vector3.up;
            Vector3 segment=centers[0]-previous;
            float t=segment.sqrMagnitude>.0001f?Mathf.Clamp01(Vector3.Dot(p-previous,segment)/segment.sqrMagnitude):0;
            if(Vector3.Distance(p,previous+segment*t)<(giant?1.8f:.6f)*scale)
            {damaged=true;nextContact=Time.time+2;passUntil=Time.time+.7f;CalligraphyPlayerHitGate.Hit(player,damage,axis*2,"被水墨龍擊倒",previous+segment*t,source:transform);ink.Burst(p,1.2f);}
        }
        previous=centers[0];
        if(giant && diving && travel>=flightDuration && !Impacted)
        {
            Impacted=true;impactAge=age;ink.Burst(target,giant?2.8f:1.1f,26);
            if(!damaged && player && CanDamage && Vector3.Distance(player.transform.position,target)<(giant?impactRadius:2))
            {damaged=true;CalligraphyPlayerHitGate.Hit(player,damage,(player.transform.position-target).normalized*2,"被墨龍撞擊波擊倒",target,source:transform);}
        }
        if(Impacted && age-impactAge>Rings*bodyDelay*scale+.8f)Destroy(gameObject);
    }
}

// One unbroken curve from one close pass to the next. Only the timing of the
// crossings is shared. Each dragon has its own turn, height and swimming rhythm.
internal struct PaintingDragonSwim
{
    float period,spacing,offset,seed,bearing,bend;
    Vector3 focus,velocity;
    public Vector3 Position {get;private set;}
    public Vector3 Heading {get;private set;}
    public int Passes {get;private set;}
    public float SecondsFromPass {get;private set;}
    public bool Passing=>(Passes>0 || SecondsFromPass<0) && Mathf.Abs(SecondsFromPass)<Mathf.Min(.5f,spacing*.33f);

    public void Begin(Vector3 center,int index,int count)
    {
        period=Mathf.Clamp(count*2.02f,5.8f,12f);
        spacing=period/count;
        offset=period-Mathf.Min(2.1f,spacing*.72f)-index*spacing;
        seed=.53f+index*2.39996f;
        focus=center;
        velocity=Vector3.zero;
        Passes=0;
        bend=Turn(0);
        // Start at different points along the curves, keeping the spawn bearings evenly spaced.
        bearing=0;
        var local=Curve(0,offset/period);
        bearing=index*2*Mathf.PI/count-Mathf.Atan2(local.z,local.x);
        Position=focus+Curve(0,offset/period);
        Heading=(focus+Curve(.01f,Clock(.01f)/period)-Position).normalized;
        SecondsFromPass=offset>period*.5f?offset-period:offset;
    }

    // Bounded changes of pace keep adjacent passes apart without making anyone wait.
    float Clock(float age)=>offset+age+Mathf.Min(.18f,spacing*.09f)*
        Mathf.Sin(age*.68f+seed)*Mathf.SmoothStep(0,1,age*.7f);
    float Turn(int lap)
    {
        float phase=seed+lap*2.31f;
        return Mathf.Sign(Mathf.Cos(phase))*(1.56f+.187f*Mathf.Sin(phase*1.73f));
    }

    Vector3 Curve(float age,float u)
    {
        float a=u*Mathf.PI,s=Mathf.Sin(a),c=Mathf.Cos(a);
        // The head coasts beyond the player before most of the turn happens.
        // At the far end, sideways motion carries it through the bend at speed.
        float yaw=bearing+bend*(u-s*c/Mathf.PI);
        var outward=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
        var across=new Vector3(-outward.z,0,outward.x);
        float reach=period*5.35f*s*(1+.168f*c*c);
        float sway=c*(.91f+.11f*s*s)*Mathf.Sin(age*2.62f+seed);
        float rise=s*s*(9.2f+3.12f*Mathf.Sin(seed+age*1.16f))+.39f*Mathf.Sin(age*3.21f+seed)-.16f;
        return outward*reach+across*sway+Vector3.up*rise;
    }

    public void Step(Vector3 target,float age,float dt)
    {
        if(dt<=0)return;
        float clock=Clock(age);
        while(clock>=(Passes+1)*period)
        {
            // Both the radial and lateral axes reverse at the crossing. The position
            // and tangent therefore join continuously, even when the next bend changes side.
            bearing+=bend+Mathf.PI;
            bend=Turn(++Passes);
        }
        float elapsed=clock-Passes*period;
        SecondsFromPass=elapsed>period*.5f?elapsed-period:elapsed;
        // Respond to a runner with inertia. Near the body, a last-moment sidestep
        // should let the head glide past instead of dragging the whole path sideways.
        float steering=Mathf.SmoothStep(.15f,1,Mathf.Abs(SecondsFromPass)/.85f);
        var correction=Vector3.ClampMagnitude((target-focus)*4.6f,11.6f);
        velocity=Vector3.Lerp(velocity,correction*steering,1-Mathf.Exp(-dt*8));
        // A sprint against the returning dragon must never cancel its swimming speed.
        var local=Curve(age,elapsed/period);
        var stroke=local-(Position-focus);
        var drift=velocity*dt;
        var along=stroke.normalized;
        float against=-Vector3.Dot(drift,along);
        focus+=drift+along*Mathf.Max(0,against-.51f*stroke.magnitude);
        var point=focus+local;
        if((point-Position).sqrMagnitude>1e-10f)Heading=(point-Position).normalized;
        Position=point;
    }
}
