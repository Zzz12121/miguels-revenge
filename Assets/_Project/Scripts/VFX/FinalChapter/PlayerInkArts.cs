using UnityEngine;
using UnityEngine.InputSystem;

/// Direct, ground-based arts. The motion clip supplies the stride, hand path and impact frames.
/// The ordinary attack, roll, inventory and charge systems keep their existing input ownership.
[DefaultExecutionOrder(-3100), DisallowMultipleComponent]
public sealed partial class PlayerInkArts : MonoBehaviour
{
    public enum Form { Dash, Return, Lotus, Cascade }
    public readonly struct Score
    {
        public readonly string title;
        public readonly int cost;
        public readonly float duration, cooldown, cancelFrame, power, stop;
        public Score(string name,int pips,float seconds,float rest,float rollAt,float damage,float impact)
        {
            title=name;cost=pips;duration=seconds;cooldown=rest;cancelFrame=rollAt;power=damage;stop=impact;
        }
    }
    // One full 10-pip charge of Void Rend is worth 3700 base. A second cut risks staying in melee.
    /// <summary>技能 2（踏風＋回斬）的傷害倍率（原本 490 / 345）</summary>
    public const float DashDamageScale=.6f;
    /// <summary>技能 3（墨蓮）的傷害倍率（原本 783）</summary>
    public const float LotusDamageScale=.4f;
    /// <summary>技能 4（斷嶽）的傷害倍率（原本主斬 2760、地面劍波 513）</summary>
    public const float CascadeDamageScale=.4f;
    /// <summary>技能 4 斬完往前推出去的地面劍波傷害</summary>
    public const float CascadeWaveDamage=513*CascadeDamageScale;
    public static readonly Score[] Forms={
        new("踏風",3,.674f,1.66f,41,490*DashDamageScale,.039f),
        new("回斬",0,.567f,0,42,345*DashDamageScale,.047f),
        new("墨蓮",6,1.187f,3.81f,50,783*LotusDamageScale,.032f),
        new("斷嶽",10,1.924f,6.42f,52,2760*CascadeDamageScale,.071f)
    };
    [Range(.08f,.16f)] public float inputBuffer=.143f;
    public Form Motion {get;private set;}
    public GameAction Action=>Motion==Form.Cascade?GameAction.Skill4:Motion==Form.Lotus?GameAction.Skill3:GameAction.Skill2;
    public Score Current=>Forms[(int)Motion];
    public bool Playing {get;private set;}
    public int Starts {get;private set;}
    public int Returns {get;private set;}
    public int Connects {get;private set;}
    public int Finishes {get;private set;}
    public int Dodges {get;private set;}
    public float Frame {get;private set;}
    public float Prior {get;private set;}
    public Vector3 Face {get;private set;}
    public Vector3 Side=>Vector3.Cross(Vector3.up,Face);
    public Vector3 Floor
    {
        get { var p=transform.position;p.y=hero.FeetY;return p; }
    }
    public Vector3 Birth {get;private set;}
    public float Drove {get;private set;}
    public float Reach {get;private set;}
    public bool Returning=>Playing&&Motion==Form.Dash&&Frame>=31&&Frame<53;
    public float Remaining(Form form)=>Mathf.Max(0,recharge[(int)form]-Time.time);
    public static float Ambience
    {
        get
        {
            if(!falling||!falling.Playing||falling.Motion!=Form.Cascade)return 1;
            return 1-.47f*InkGesture.Pulse(falling.Frame,16,33,40,51);
        }
    }
    static PlayerInkArts falling,ward;
    readonly float[] recharge=new float[4];
    PlayerHealth hero;
    CharacterController body;
    ThirdPersonController motor;
    PlayerCombat melee;
    InkStance stance;
    CombatInputBuffer intent,avoid;
    Form requested;
    Vector3 course,evade,heading;
    float advance,clock;
    bool range,ownsLock,stopped,done;
    int cast;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetActive()=>falling=ward=null;
    void Awake()
    {
        hero=GetComponent<PlayerHealth>();
        body=GetComponent<CharacterController>();
        motor=GetComponent<ThirdPersonController>();
        melee=GetComponent<PlayerCombat>();
        if(!hero||!motor||!melee||!body||motor.aiControlled){enabled=false;return;}
        range=RangeInputSettings.IsRange(this);
        stance=gameObject.AddComponent<InkStance>();
        stance.Prepare(this);
    }
    void OnEnable()
    {
        if(!hero)return;
        hero.OnDied+=Interrupt;hero.OnRespawned+=Restore;
        // 手把 L2 ＋ □ / △ / ○ = 技能 2~4：只在持刀時開（拿弓時 L2 是拉弓、□ 是射箭）
        InputBindings.PadChordsAllowed=ChordsAllowed;
    }
    bool ChordsAllowed()=>this&&isActiveAndEnabled&&melee&&WeaponSkillGate.SwordArtsAllowed(melee);
    void OnDisable()
    {
        if(InputBindings.PadChordsAllowed==(System.Func<bool>)ChordsAllowed)InputBindings.PadChordsAllowed=null;
        Interrupt();
        if(!hero)return;
        hero.OnDied-=Interrupt;hero.OnRespawned-=Restore;
    }
    void OnDestroy()
    {
        SkillDamageCap.EndCast(this);
        if(stance)Destroy(stance);
    }

    void Restore()
    {
        Interrupt();
        System.Array.Clear(recharge,0,recharge.Length);
        refusedAt=-10;
    }
    public void Interrupt()
    {
        intent.Clear();avoid.Clear();
        if(Playing)End(false);
        if(stance)stance.StopPaint();
    }
    void End(bool complete)
    {
        if(complete)Finishes++;
        if(falling==this)falling=null;
        if(ward==this)ward=null;
        Playing=false;
        if(hero)hero.SetSkillInvulnerability(this,false);
        if(ownsLock&&motor){motor.SwordFootwork=false;motor.UnlockActions();}
        ownsLock=false;
        if(stance)stance.End();
        avoid.Clear();
        SkillDamageCap.EndCast(this);
    }
    bool CanStart=>WeaponSkillGate.SwordArtsAllowed(melee)&&!motor.ActionsLocked&&!motor.IsRolling&&!motor.IsAirDashing&&!motor.IsBallistic&&
        motor.IsGrounded&&!motor.HasBufferedDodge&&melee.CanDodgeCancel&&!melee.ShieldUp&&!melee.IsAimingBow&&
        !melee.IsChargingAttack&&!SkillAimCancellation.IsAiming&&stance.Ready;
    void Update()
    {
        if(!hero||hero.IsDead||!body||!body.enabled||!motor||!motor.isActiveAndEnabled||!melee||!melee.enabled||
            motor.IsStunned||motor.IsScriptedMoving||motor.IsBallistic||!motor.inputEnabled||
            StoryDialogue.Active||InkboundFinale.InSequence||CalligraphyPaintingWorld.BlocksTether)
        {
            if(Playing||intent.Pending)Interrupt();
            return;
        }
        if(GameUI.OverlayOpen||RangeInputSettings.InputBlocked||Time.timeScale<=0)
        {
            intent.Clear();avoid.Clear();return;
        }
        bool input=!InputBindings.ActionsSuppressedThisFrame;
        bool dodge=false;
        var dir=input?motor.SwordInput(out dodge):Vector3.zero;
        if(dodge)
        {
            intent.Clear();
            if(Playing){avoid.Queue(inputBuffer);evade=dir;}
        }
        else if(input&&WeaponSkillGate.SwordArtsAllowed(melee)&&!SkillAimCancellation.IsAiming&&
            !(Keyboard.current!=null&&InputBindings.KeyboardEnabled&&Keyboard.current.digit1Key.wasPressedThisFrame)&&
            !InputBindings.PadPressed(GameAction.Skill1)&&!InputBindings.PadShouldersChorded)
        {
            if(InputBindings.Pressed(GameAction.Skill2))Queue(Form.Dash,dir);
            else if(InputBindings.Pressed(GameAction.Skill3))Queue(Form.Lotus,dir);
            else if(InputBindings.Pressed(GameAction.Skill4))Queue(Form.Cascade,dir);
        }
        if(Playing)
        {
            if(avoid.Pending&&Frame>=Current.cancelFrame)
            {
                avoid.Clear();
                if(motor.RollOutOfSwordArt(evade))
                {
                    End(true);intent.Clear();Dodges++;
                    return;
                }
            }
            if(Returning&&intent.Pending&&requested==Form.Dash)
            {
                intent.Clear();
                StartStroke(Form.Return);return;
            }
            if(!done)
            {
                Prior=Frame;
                previousWard=Floor;
                clock+=Time.deltaTime;
                Frame=Mathf.Min(60,60*clock/Current.duration);
                if(Frame<=10&&Motion!=Form.Return)
                {
                    Face=Vector3.RotateTowards(Face,heading,Time.deltaTime*24f,0);
                    motor.FaceDirection(Face);
                }
                Advance();
                done=Frame>=60;
                return;
            }
            End(true);
        }
        if(!intent.Pending||!CanStart||!input||dodge)return;
        intent.Clear();
        if(!PlayerSkillAvailability.TryUse())return;
        if(!range&&Remaining(requested)>.001f)
        {
            Denied(requested);return;
        }
        if(!SkillGauge.SpendPips(this,requested)){Denied(requested);return;}
        cast=CalligraphyAttackContext.NewCast();
        SkillDamageCap.BeginCast(this);
        melee.CancelTransientActions();motor.StopHorizontalMotion();
        motor.LockActions();ownsLock=true;motor.SwordFootwork=true;
        Starts++;
        recharge[(int)requested]=Time.time+Forms[(int)requested].cooldown;
        StartStroke(requested);
    }
    void Queue(Form which,Vector3 dir)
    {
        if(Playing&&Motion==Form.Return&&which==Form.Dash)return;
        requested=which;course=dir;intent.Queue(inputBuffer);
    }
    void StartStroke(Form which)
    {
        Motion=which;
        if(which==Form.Cascade)falling=this;
        if(which==Form.Return)
        {
            Returns++;
            // A small step back across the line of the first cut. No snap to a new opponent.
            heading=Face;
        }
        else
        {
            var lens=motor.cameraTransform;
            var orbit=lens?lens.GetComponent<ThirdPersonCamera>():null;
            var target=orbit?orbit.LockedTarget:null;
            Vector3 view=orbit?orbit.PlanarForward:lens?Vector3.ProjectOnPlane(lens.forward,Vector3.up).normalized:transform.forward;
            heading=target?Vector3.ProjectOnPlane(target.position-transform.position,Vector3.up).normalized:view;
            if(course.sqrMagnitude>.067f&&(!target||which==Form.Dash&&Vector3.Dot(heading,course.normalized)<.79f))
                heading=course.normalized;
            if(heading.sqrMagnitude<.01f)heading=transform.forward;
            Face=Vector3.RotateTowards(transform.forward,heading,.57f,0);
            motor.FaceDirection(Face);
        }
        Birth=Floor;
        Playing=true;stopped=done=false;
        previousWard=Birth;
        if(which!=Form.Cascade)ward=this;
        hero.SetSkillInvulnerability(this,which!=Form.Cascade);
        Prior=-.01f;Frame=advance=Drove=clock=0;
        BeginContacts();
        stance.Begin(which);
    }
    void Advance()
    {
        float travel=stance.Sample(Frame);
        float step=Mathf.Max(0,travel-advance);
        advance=Mathf.Max(advance,travel);
        if(stopped||step<.0001f)return;
        Vector3 along=Motion==Form.Return?(-Face*.816f+Side*.578f).normalized:Face;
        // Sample short intervals even if the render thread stalls at the leading edge.
        while(step>.0001f&&!stopped&&Playing)
        {
            float requestedStep=Mathf.Min(.23f,step);
            float safe=SafeStride(along,requestedStep);
            if(safe<requestedStep-.001f)stopped=true;
            if(safe>.0001f)
            {
                var from=transform.position;
                body.Move(along*safe+Vector3.down*Mathf.Min(.036f,safe*.45f));
                float covered=Vector3.Dot(transform.position-from,along);
                Drove+=Mathf.Max(0,covered);
                if(safe>.025f&&covered<safe*.43f)stopped=true;
            }
            step-=requestedStep;
        }
    }
}
