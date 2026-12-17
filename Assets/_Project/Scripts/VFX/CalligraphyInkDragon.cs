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
    // 每條龍依自己的衝刺方向拉升折返，再依序進場。
    /// <summary>每隻龍兩次衝刺之間隔多久（畫中世界設：龍的數量 × 每隻錯開的秒數，讓全部的龍一隻接一隻輪流）</summary>
    [System.NonSerialized] public float chargeInterval=12.5f;
    // 蓄力（鎖定後頭往後縮一下）+ 衝過去至少要花的時間：鎖定那一刻起到打中至少 0.75 秒，看到龍縮頭再往旁邊跑來得及
    const float AimSeconds=1.1f,CoilSeconds=.3f,MinLungeSeconds=.45f,ChargeSpeedScale=1.6f,PassBeyond=12f;
    int chargeState;          // 0 回掠、1 鎖定前搖、3 蓄力、2 衝刺
    float chargeT,nextChargeAt,chargeSpeed;
    Vector3 chargeTarget,chargeDir;
    bool ChargeMode=>paintingWorld && !giant;
    /// <summary>同一個畫中世界：下一隻龍最早什麼時候可以開始鎖定（兩次衝刺至少隔 MinChargeGap 秒，不會兩隻一起衝）</summary>
    static readonly System.Collections.Generic.Dictionary<CalligraphyPaintingWorld,float> chargeSlot=new();
    const float MinChargeGap=2.4f;
    /// <summary>同一個畫中世界現在正在蓄力 / 衝刺的那一隻：牠掠過目標之前，下一隻鎖定完也要先等著（不會兩隻一起衝）</summary>
    static readonly System.Collections.Generic.Dictionary<CalligraphyPaintingWorld,CalligraphyInkDragon> lunging=new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetChargeSlots(){chargeSlot.Clear();lunging.Clear();}
    bool OtherLunging()=>lunging.TryGetValue(paintingWorld,out var d) && d && d!=this && d.chargeState>=2;
    void ReleaseLunge(){if(lunging.TryGetValue(paintingWorld,out var d) && (d==this || !d))lunging.Remove(paintingWorld);}
    bool TakeChargeSlot()
    {
        chargeSlot.TryGetValue(paintingWorld,out float free);
        if(Time.time<free)return false;
        chargeSlot[paintingWorld]=Time.time+MinChargeGap;
        return true;
    }
    /// <summary>現在這一下碰到會不會痛：畫中世界的龍只有在衝刺的時候才會</summary>
    bool ChargeHurts=>!ChargeMode || chargeState==2;
    public bool IsHoming=>!giant;
    public Vector3 TrackedPosition=>target;
    public float BodyScale=>scale;
    public float ThicknessMultiplier=>giant?2:1;
    public bool TelegraphVisible=>warning && warning.enabled;
    public bool IsDiving=>diving;
    public float LegThicknessMultiplier=>paintingWorld?3:1;
    public bool CanDamage=>!paintingWorld || paintingWorld.DragonsCanDamage;
    public void Initialize(CalligraphyInkField field,PlayerHealth victim,Vector3 from,Vector3 to,float size,float wait,bool large,float damageAmount=0,float diveSpeed=26,float blastRadius=6,CalligraphyPaintingWorld paintingOwner=null)
    {
        ink=field;player=victim;start=from;target=to;scale=size;delay=wait;giant=large;paintingWorld=paintingOwner;
        damage=damageAmount>0?damageAmount:large?35:15;speed=large?Mathf.Max(.1f,diveSpeed):18;impactRadius=blastRadius;
        axis=(target-start).normalized;side=Vector3.Cross(axis,Vector3.up).normalized;if(side.sqrMagnitude<.01f)side=Vector3.right;
        flightDuration=Vector3.Distance(start,target)/speed;previous=from;
        pursuitPosition=from;pursuitDirection=axis;
        for(int i=0;i<Rings;i++)centers[i]=Path(-i*.045f);
        if(ChargeMode)
        {
            SetFlight();
            if(MakeRiverSpirit(from))return;
        }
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
        // 第一次衝：也要排隊（排不到就先滑翔）
        if(ChargeMode){if(TakeChargeSlot()){chargeState=1;chargeT=0;}else{chargeState=0;chargeT=0;nextChargeAt=age;}}
    }
    // Keep the committed sweep straight through the victim. Beyond the body the
    // snout levels out so the full run-out remains visible above the paper.
    Vector3 coast,departureAxis,bankAxis;
    float homeAt,flightSeed,roll;
    int sorties;
    internal float RunOut {get;private set;}
    internal float LateralReach {get;private set;}
    internal float Climb {get;private set;}
    internal int Flybacks=>sorties;
    float PassDistance=>PassBeyond+flightSeed*3.6f;
    void SetFlight()
    {
        flightSeed=Mathf.Repeat(.179f+transform.GetSiblingIndex()*.618034f,.999f);
    }
    void Bank(Vector3 tangent,float dt)
    {
        float turn=Vector3.Dot(Vector3.Cross(pursuitDirection,tangent),Vector3.up);
        float bank=Mathf.Clamp(-turn/Mathf.Max(.001f,dt)*22,-37,37);
        roll=Mathf.Lerp(roll,bank,1-Mathf.Exp(-dt*4.3f));
        pursuitDirection=tangent;
    }
    void BeginFlyback()
    {
        coast=pursuitPosition;
        departureAxis=Vector3.ProjectOnPlane(chargeDir,Vector3.up);
        if(departureAxis.sqrMagnitude<.001f)departureAxis=Vector3.forward;
        else departureAxis.Normalize();
        float side=(transform.GetSiblingIndex()+sorties)%2==0?1:-1;
        bankAxis=Vector3.Cross(Vector3.up,departureAxis)*side;
        homeAt=age;
        RunOut=Vector3.Dot(coast-chargeTarget,departureAxis);
        sorties++;
        chargeState=0;chargeT=0;
        nextChargeAt=age+chargeInterval;
        ReleaseLunge();
    }
    void FlyBack(Vector3 playerNow,float dt)
    {
        if(sorties==0)
        {
            // An opening slot may already be occupied. Glide into position.
            Bank(Vector3.RotateTowards(pursuitDirection,(playerNow-pursuitPosition).normalized,dt,0),dt);
            pursuitPosition+=pursuitDirection*speed*.24f*dt;
            return;
        }
        float t=Mathf.Clamp01((age-homeAt)/Mathf.Max(1,chargeInterval));
        float spread=12.4f+7.9f*flightSeed;
        float height=7.14f+5.61f*flightSeed;
        var f=departureAxis;var lateral=bankAxis;var up=Vector3.up;
        // Do not drag the completed part of the path after a moving player. Only
        // the last approach sees the new position, with a bounded correction.
        var anchor=chargeTarget;
        var crest=anchor+f*(25.2f+flightSeed*4.8f)+lateral*(spread*.63f)+up*height;
        var pass=anchor+lateral*(spread*.76f)+up*(3.1f+flightSeed*2.91f);
        var far=anchor-f*(24.1f+flightSeed*5.3f)-lateral*(spread*.59f)+up*(height+3.8f);
        var goal=anchor-f*19.4f+lateral*(spread*.87f)+up*(height*.63f)
            +Vector3.ClampMagnitude(playerNow-anchor,12);
        var a=coast;var b=crest;
        var m=chargeSpeed*(f*.93f+up*.31f);
        var n=lateral*9.31f+up*2.35f-f*3.51f;
        float begin=0,end=.147f;
        var dive=-f*13.67f-lateral*4.8f-up*.61f;
        var rise=-lateral*1.83f+up*5.47f-f*6.41f;
        if(t>=.147f)
        {
            a=crest;b=pass;m=n;n=dive;begin=.147f;end=.41f;
            if(t>=.41f)
            {
                a=pass;b=far;m=dive;n=rise;begin=.41f;end=.652f;
                if(t>=.652f)
                {
                    a=far;b=goal;m=rise;n=(playerNow-goal).normalized*6.53f;begin=.652f;end=1;
                }
            }
        }
        float u=(t-begin)/(end-begin);
        float handle=(end-begin)*chargeInterval/3;
        var point=InkGesture.Curve(a,a+m*handle,b-n*handle,b,u);
        if(t>=1)point=pursuitPosition+(playerNow-pursuitPosition).normalized*(dt*3);
        var delta=point-pursuitPosition;
        if(delta.sqrMagnitude>1e-8f)Bank(delta.normalized,dt);
        pursuitPosition=point;
        LateralReach=Mathf.Max(LateralReach,Mathf.Abs(Vector3.Dot(point-anchor,lateral)));
        Climb=Mathf.Max(Climb,point.y-anchor.y);
    }
    void Approach(float dt)
    {
        // Staggered arrivals move in broad descending curves instead of hanging
        // motionless in the distance until their first turn.
        float u=Mathf.Clamp01(age/Mathf.Max(.01f,delay));
        float bend=(transform.GetSiblingIndex()%2==0?1:-1)*Mathf.Min(13,delay*2.07f);
        Vector3 inbound=(target-start).normalized;
        var cross=Vector3.Cross(inbound,Vector3.up).normalized;
        var point=start+cross*(bend*Mathf.Sin(u*Mathf.PI))+
            Vector3.up*(Mathf.Sin(u*Mathf.PI*1.25f)*Mathf.Abs(bend)*.53f)+
            inbound*(u*Mathf.Min(17,delay*2.41f));
        var delta=point-pursuitPosition;
        if(delta.sqrMagnitude>.0000001f)Bank(Vector3.RotateTowards(pursuitDirection,delta.normalized,dt*1.69f,0),dt);
        pursuitPosition=point;
    }
    void ChargeStep(float dt)
    {
        Vector3 pl=player.transform.position+Vector3.up;
        chargeT+=dt;
        Vector3 desired;
        float sp=speed,turn=2.3f;
        switch(chargeState)
        {
            case 0:
            {
                FlyBack(pl,dt);
                if(age>=nextChargeAt && TakeChargeSlot())
                {
                    chargeState=1;chargeT=0;
                    CalligraphyAudio.DragonDive(pursuitPosition,false);
                }
                return;
            }
            case 1:
                desired=(pl-pursuitPosition).normalized;
                sp=speed*.3f;turn=5f;
                if(chargeT>=AimSeconds && !OtherLunging())
                {
                    // 記下玩家這一刻的位置，之後方向就不再改
                    chargeTarget=pl;chargeDir=(chargeTarget-pursuitPosition).normalized;
                    pursuitDirection=chargeDir;chargeState=3;chargeT=0;damaged=false;lunging[paintingWorld]=this;
                    InkFoley.Play(InkFoley.Sound.Sigh,pursuitPosition,.481f,1.16f);
                }
                break;
            case 3:
                // 蓄力：頭往後縮一點（看到這一下就該閃了）
                desired=chargeDir;sp=-speed*.12f;turn=0;
                if(chargeT>=CoilSeconds)
                {
                    float dist=Vector3.Distance(pursuitPosition,chargeTarget);
                    chargeSpeed=Mathf.Clamp(dist/MinLungeSeconds,speed*.5f,speed*ChargeSpeedScale);
                    chargeState=2;chargeT=0;damaged=false;
                    InkFoley.Play(InkFoley.Sound.Wake,pursuitPosition,.674f,1.27f);
                }
                break;
            default:
                desired=chargeDir;sp=chargeSpeed;turn=0;
                if(Vector3.Dot(pursuitPosition-chargeTarget,chargeDir)>PassDistance || chargeT>4f)
                {
                    BeginFlyback();
                    return;
                }
                break;
        }
        if(turn>0)pursuitDirection=Vector3.RotateTowards(pursuitDirection,desired,turn*dt,0).normalized;
        roll=Mathf.MoveTowards(roll,0,dt*62);
        pursuitPosition+=pursuitDirection*sp*dt;
        if(chargeState==2)
        {
            float past=Vector3.Dot(pursuitPosition-chargeTarget,chargeDir);
            if(past>1.72f)
            {
                float ground=chargeTarget.y-.49f;
                float rise=Mathf.Max(0,past-2.16f);
                pursuitPosition.y=Mathf.Max(ground,pursuitPosition.y)+rise*dt*.044f*chargeSpeed;
            }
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
            if(ChargeMode&&!diving)Approach(Time.deltaTime);
            else if(diving && ChargeMode)ChargeStep(Time.deltaTime);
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
            if(Time.time>=nextContact)damaged=false;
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
        if(diving && !damaged && player && CanDamage && ChargeHurts)
        {
            // Only a released diving projectile can be split. The five domain dragons
            // have their own flight cycle and must return for their next attack.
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
