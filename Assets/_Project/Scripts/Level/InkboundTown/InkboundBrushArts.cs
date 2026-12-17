using UnityEngine;
using static InkGesture;

/// Timing owner for the elder inside the painting. CalligraphyBossCombat calls Prepare
/// during Update. Contact and VFX run after the two-hand constraint, on the very same frame.
[DisallowMultipleComponent,DefaultExecutionOrder(243)]
public sealed partial class InkboundBrushArts : MonoBehaviour
{
    public readonly struct Pattern
    {
        public readonly string title;
        public readonly float near,far,lead,active,end,recovery,cooldown;
        public Pattern(string name,float min,float max,float pre,float valid,float post,float gap,float cd)
        {
            title=name;near=min;far=max;lead=pre;active=valid;end=pre+valid+post;recovery=gap;cooldown=cd;
        }
    }
    // Keep the existing encounter indices. The original painting world (3) belongs to the dojo.
    public static readonly Pattern[] Library=
    {
        new("飛墨一筆",2.2f,18,.61f,.11f,.265f,.27f,1.4f),
        new("連筆四式",4.7f,17,.52f,1.92f,.27f,.42f,6),
        new("行筆三疊",0,3.69f,.389f,1.97f,.422f,.43f,3.49f),
        default,
        new("游龍取勢",5.23f,17,1.85f,.85f,.83f,.71f,11.4f),
        new("一筆開河",3.06f,15,.89f,.76f,.26f,.46f,5.35f),
        new("躍筆重砸",3.7f,9.37f,.55f,.878f,.46f,.63f,7.87f),
        new("墨海回潮",1.18f,7.83f,.65f,1.981f,.217f,.42f,9.7f),
        new("千點墨雨",4.17f,18,.81f,1.64f,.37f,.47f,8.93f),
        new("鎮畫巨筆",2,11,2.13f,5,1.38f,.86f,10000),
        new("逆鋒挑墨",.71f,5.86f,.49f,.597f,.279f,.275f,3.3f),
        new("墨霧折身",0,5.73f,.32f,.436f,.39f,.21f,5.2f),
        new("破紙穿影",4.35f,14,.38f,.94f,.42f,.34f,4.49f),
        new("試鋒",0,3.6f,.346f,.201f,.288f,.365f,.91f),
        new("橫掃落花",.84f,3.31f,.354f,.251f,.281f,.127f,2.56f),
        new("點破春水",2.51f,4.57f,.417f,.214f,.335f,.139f,3.66f),
        new("回筆旋風",0,3.05f,.524f,.423f,.469f,.314f,5.63f)
    };
    // Void Rend adds generous aim volumes for each limb. Ordering an overlap by the
    // first of those volumes can place a lock marker more than a metre off the elder.
    // Keep them intact for skill 1. Close combat and camera lock use the town capsule.
    internal static bool LimbProxy(Component actor,Collider shape) =>
        shape.isTrigger && actor && actor.TryGetComponent<CalligraphyBossCombat>(out var elder) &&
        elder.TownArts && actor.TryGetComponent<CapsuleCollider>(out var body) &&
        body.enabled && !body.isTrigger;

    public bool Playing {get;private set;}
    public int ActionId {get;private set;}
    public int Receipts {get;private set;}
    public int Tests {get;private set;}
    public int ThroughPaint {get;private set;}
    public int PeakVertices {get;private set;}
    public int Overflow {get;private set;}
    public int Waves {get;private set;}
    public string Title=>Library[ActionId].title;
    public bool LightPressure {get;set;}
    public bool CanBePunished=>Playing&&clock>=pattern.lead+pattern.active;
    public float Clock=>clock;
    internal bool Winding=>Playing&&clock<(ActionId switch
    {
        1=>shotWind>0?shotStart+shotWind:.445f,
        2=>cut<0?pattern.lead:edgeAt,
        6=>.34f,
        11=>.291f,
        _=>pattern.lead
    });
    internal bool Crossing=>Playing&&(ActionId is 6 or 11 or 12)&&progress>0&&progress<1;
    internal void Reel(Vector3 delta)
    {
        var at=transform.position;
        if(!Street.Across(at,at+delta,out var goal))return;
        transform.position=goal;
        if(town&&town.agent&&town.agent.isOnNavMesh)town.agent.nextPosition=goal;
    }
    public Vector3 Destination=>finish;
    public InkboundSpace Street {get;private set;}
    public InkDragonRig Dragon=>spirit;
    InkboundTownEncounter town;
    CalligraphyBossCombat boss;
    CalligraphyBrushPresentation hand;
    PlayerHealth hero;
    InkboundSumi ink;
    InkStripBatch marks;
    InkDragonRig spirit;
    Camera lens;
    Vector3 start,finish,focus,face,right,previousTip,previousRoot,origin;
    static readonly Vector3 up=Vector3.up;
    float clock,last,renderNext,nextLiveHit;
    int cut,frame,sign=1;
    uint taken,fired;
    Pattern pattern;
    Vector3 Body=>CalligraphyBossCombat.Abdomen(hero);
    Vector3 Foot=>new(hero.transform.position.x,hero.FeetY,hero.transform.position.z);
    Vector3 Tip=>hand.brushTip.position;
    public void Bind(InkboundTownEncounter encounter)
    {
        town=encounter;
        Bind(town.elder,town.player,town.transform);
    }
    internal InkboundTownSweepDissolve Sweep {get;private set;}
    internal void Bind(CalligraphyBossCombat elder,PlayerHealth player,Transform parent)
    {
        boss=elder;hand=boss.brush;hero=player;
        Sweep=parent.GetComponent<InkboundTownSweepDissolve>();
        ink=InkboundSumi.Current;
        Street=new InkboundSpace(hero.transform,transform);
        marks=new InkStripBatch(parent,"行筆 • 預示、筆勢、落款",27316,5);
        marks.PrepareDrift();
        spirit=new InkDragonRig(parent);
        lens=Camera.main;
        BindShortForms();
        boss.TownArts=this;
        if(hand)hand.TownGrip=true;
        boss.proximityWaveEnabled=false;
    }
    public bool StartStroke(int id,bool quick)
    {
        if(Playing || id<0 || id>=Library.Length || id==3 || id==9)return false;
        ActionId=id==2&&quick?13:id;
        pattern=Library[ActionId];
        clock=last=renderNext=nextLead=0;
        taken=fired=0;cut=-1;sign=-sign;
        frame=-1;
        origin=start=finish=transform.position;
        focus=Foot;
        face=Direction(focus);
        right=Vector3.Cross(up,face);
        previousTip=Tip;
        previousRoot=transform.position;
        Playing=true;
        Plan();
        // Readable even when a wall hides the elder. The tip gives a small intake before the release.
        switch(ActionId)
        {
            case 4:InkFoley.Play(InkFoley.Sound.Coil,Tip,.683f,.92f);break;
            case 7:InkFoley.Play(InkFoley.Sound.Surge,Tip,.464f,1.25f);break;
            case 5:case 8:case 10:InkFoley.Play(InkFoley.Sound.Loaded,Tip,.437f,ActionId==10?1.29f:.837f);break;
            case 2:case 13:InkFoley.Play(InkFoley.Sound.Sigh,Tip,.294f,1.163f);break;
        }
        return true;
    }
    Vector3 Direction(Vector3 goal)
    {
        var d=Vector3.ProjectOnPlane(goal-transform.position,up);
        return d.sqrMagnitude>.0001f?d.normalized:transform.forward;
    }
    public void Prepare(float delta)
    {
        if(!Playing||delta<=0)return;
        frame=Time.frameCount;
        last=clock;
        clock=Mathf.Min(pattern.end,clock+delta);
        // Track only in the beginning of a wind-up. Once a stroke moves, do not turn
        // after a dodge. A subsequent cut gets a fresh but limited aiming window.
        if(ActionId is 0 or 1 or 2 or 10 or 13 or 14 or 15 or 16)
        {
            if(clock<pattern.lead*.59f||ActionId==2&&(clock>.79f&&clock<.932f||clock>1.441f&&clock<1.657f))
                Align(Foot,delta,ActionId==2?144:176);
        }
        else if(last==0)transform.rotation=Quaternion.LookRotation(face);
        StrokePose(delta);
    }
    void Align(Vector3 goal,float dt,float turn)
    {
        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(Direction(goal)),turn*dt);
        face=transform.forward;right=transform.right;
    }
    void LateUpdate()
    {
        if(!Playing||frame!=Time.frameCount||!boss||!boss.Active||Time.deltaTime<=0)return;
        if(!lens)lens=Camera.main;
        if(!lens)return;
        marks.Begin(lens);
        WarnThroughPainting();
        Draw();
        marks.Submit();
        Overflow+=marks.Overflow;
        PeakVertices=Mathf.Max(PeakVertices,marks.Count);
        previousTip=Tip;previousRoot=transform.position;
        if(clock>=pattern.end)
        {
            End();
            boss.EndTownStroke();
        }
    }
    void End()
    {
        Playing=false;
        spirit?.Hide();
        marks?.Hide();
        FinishTravel();
    }
    public void Abort()
    {
        if(!Playing)return;
        if((ActionId is 6 or 11 or 12) && progress>0&&progress<1)
        {
            // A 5% awakening can interrupt a crossing. Re-form on the nearer safe
            // endpoint, never inside the wall or below the bridge.
            Vector3 safe=progress<.5f?start:finish;
            transform.position=safe;
            if(town&&town.agent&&town.agent.isOnNavMesh)town.agent.nextPosition=safe;
            if(ink)ink.Burst(safe+up,.832f,7);
        }
        End();
    }
    void OnDestroy()
    {
        End();
        ReleaseTravel();
        ReleaseShortForms();
        marks?.Dispose();
        spirit?.Dispose();
        if(boss&&boss.TownArts==this)
        {
            if(hand)hand.TownGrip=false;
            boss.TownArts=null;
        }
    }
    bool Signal(int id,float at)
    {
        uint flag=1u<<id;
        if(clock<at||(fired&flag)!=0)return false;
        fired|=flag;Waves++;return true;
    }
    bool Contact(int id,bool crossed,Vector3 from,Vector3 point,float damage,float push,float minGap=.271f)
    {
        uint flag=1u<<id;
        if(!crossed||(taken&flag)!=0)return false;
        if(!Street.Clear(from,Body,.113f))ThroughPaint++;
        taken|=flag;Tests++;
        // Entering the iframe consumes the contact, not another chance later in the same stroke.
        if(Time.time<nextLiveHit)return false;
        var d=Vector3.ProjectOnPlane(Body-from,up);
        if(d.sqrMagnitude<.01f)d=face;
        bool hit=CalligraphyPlayerHitGate.Hit(hero,LightPressure?Mathf.Min(6,damage):damage,d.normalized*push,
            "被遊墨行者的"+Title+"擊倒",point,source:transform,feedbackParent:boss.EffectsRoot,allowOrdinaryStun:!LightPressure);
        if(!hit)return false;
        Receipts++;nextLiveHit=Time.time+minGap;
        if(hero.TryGetComponent<PlayerCombat>(out var guard)&&guard.LastHitGuarded)return true;
        ink.Burst(point,.632f,6);
        ink.Fling(point,d.normalized*6.73f+up*1.49f,.17f,61,.393f,1);
        return true;
    }
    void Pose(int stroke,float elapsed,float wind,float active,float recovery,float at=.38f,float through=.66f)
    {
        float phase=elapsed<wind?at*elapsed/wind:elapsed<wind+active?
            Mathf.Lerp(at,through,(elapsed-wind)/active):Mathf.Lerp(through,1,(elapsed-wind-active)/recovery);
        hand.SetCombatPose(stroke,Mathf.Clamp01(phase));
    }
    void Plan()
    {
        switch(ActionId)
        {
            case 0:case 1: shotWind=shotStart=0;lockPoint=Body;break;
            case 4: PrepareDragon();break;
            case 5: PlanBlade();break;
            case 6:case 11:case 12: PlanTravel();break;
            case 8: AimRain();break;
            case 14:case 15:case 16: StartShortForm();break;
        }
    }
    void StrokePose(float dt)
    {
        switch(ActionId)
        {
            case 0:case 1: AimShot(dt);break;
            case 2:case 13: Fencing();break;
            case 4:
                if(clock<1.06f)hand.SetCombatPose(2,clock/1.06f);
                else Pose(3,clock-1.06f,.79f,.32f,.608f);
                break;
            case 5: Pose(0,clock,.89f,.297f,.49f);break;
            case 7:
                if(clock<1.35f)Pose(3,clock,.61f,.19f,.538f);
                else Pose(2,clock-1.35f,.51f,.18f,.59f);
                break;
            case 8:hand.SetAimPoint(focus+up*4);hand.SetCombatPose(12,Mathf.Repeat(clock,.654f)/.654f);break;
            case 10: Pose(6,clock,.49f,.212f,.52f);break;
            case 6:case 11:case 12: TravelPose();break;
            case 14:case 15:case 16: ShortForm();break;
        }
    }
    // Read the hand, not the floor. Pigment gathers in a small, ragged volume
    // around the tip and breaks free with the actual swing.
    void LoadBrush(float amount,float width=1)
    {
        if(amount<.01f)return;
        var point=Tip;
        Vector3 along=(hand.brushPivot.position-point).normalized;
        var x=marks.Normal(point,along);
        var y=Vector3.Cross(along,x);
        for(int i=0;i<31;i++)
        {
            float seed=Mathf.Repeat(i*.61803f,1);
            float f=Mathf.Repeat(i*.753f+clock*(1.77f+seed),1);
            float theta=i*2.4f+f*1.42f;
            var radial=Rotate(x,y,theta);
            var p=point+width*(radial*((1-f)*(.163f+.46f*seed))+along*(.09f+seed*(.83f-.58f*f)));
            float r=width*(.029f+.125f*seed)*(.42f+.58f*amount);
            var pigment=i%8==1?new Color(.82f,.627f,.29f,.87f):Soot(.92f);
            marks.Drift(p,r,r*.79f,theta,Fade(pigment,Mathf.Sin(f*Mathf.PI)*amount),seed,f,clock,true);
        }
    }

    void ReleaseInk(Vector3 point,Vector3 heading,float width,int count,bool heavy=false)
    {
        ink.Fling(point,heading,width,count,heavy?.63f:.416f,heavy?1:0);
        for(int i=0;i<(heavy?11:5);i++)
        {
            float seed=Mathf.Repeat(i*.618034f+.32f,1);
            var fan=Rotate(right,up,i*2.4f+clock);
            var spray=heading*(.18f+.336f*seed)+fan*(1.327f+seed*1.47f);
            ink.Emit(point+fan*(width*seed),spray,(.431f+seed*.72f)*(heavy?1.23f:.81f),
                .31f+.31f*seed,false,i%3!=0);
        }
    }

    // Only the nearby wall soaks up pigment before a strike through it.
    float nextLead;
    void WarnThroughPainting()
    {
        if(ActionId is 8 or 11)return;
        float phase=ActionId is 0 or 1?clock-shotStart:clock;
        float wind=ActionId is 0 or 1?shotWind:pattern.lead;
        if(phase<0||phase>wind+.065f)return;
        Vector3 source=transform.position+up*1.36f;
        Vector3 target=ActionId is 0 or 1?lockPoint:focus+up;
        if(Street.Clear(source,target,.16f))return;
        float w=ActionId is 5 or 7?1.23f:.73f;
        if(Time.time>=nextLead)
        {
            nextLead=Time.time+.171f;
            InkPerforations.Current?.Trace(source,target,w,16,true);
            if(phase<.14f)InkFoley.Play(InkFoley.Sound.Sigh,target,.342f,1.043f);
        }
    }
    void Draw()
    {
        switch(ActionId)
        {
            case 0:case 1: ReleaseShot();break;
            case 2:case 13: Quill();break;
            case 4: DrawDragon();break;
            case 5:case 10: CutWater(ActionId==10);break;
            case 7: Tide();break;
            case 8: Rain();break;
            case 6:case 11:case 12: DrawTravel();break;
            case 14:case 15:case 16: DrawShortForm();break;
        }
    }
}
