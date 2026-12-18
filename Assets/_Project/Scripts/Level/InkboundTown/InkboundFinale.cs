using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>One owner for the 5% gate, clock, death signal and hand-off. Presentation never deals damage.</summary>
[DefaultExecutionOrder(280)]
public sealed partial class InkboundFinale : MonoBehaviour
{
    public enum Beat
    {
        Battle, ScrollAwakened, ActivationCommitted, Absorption, SwordBirth, SwordFormation,
        ElderResistance, FinalBlade, Pinned, InkCough, ExistingDeath, Applause, Dissolving, FishingVillageReturn
    }
    public const string AwakeFlag="ink.scroll.awake";
    public static InkboundFinale Current {get;private set;}
    public static bool TransactionOpen => Current && Current.Playing && !Current.resolved;
    public static bool InSequence => (Current && Current.Playing) || CentipedeCredits.Returning;
    public Beat Stage {get;private set;}
    public bool Awakened => Stage==Beat.ScrollAwakened;
    public bool Playing => Stage>=Beat.ActivationCommitted;
    public bool Skipped {get;private set;}
    public bool ReadyForVillage => Stage==Beat.FishingVillageReturn;
    public float Clock {get;private set;}
    public float FarewellTime {get;private set;}
    public int AwakeningCount {get;private set;}
    public int Activations {get;private set;}
    public float PaperAlpha {get;private set;}
    public static readonly Color Paper = new Color(.955f,.944f,.902f,1f);
    InkboundTownEncounter fight;
    CalligraphyBossCombat performer;
    bool practice;
    float impactHold;
    BossHealth health;
    PlayerHealth hero;
    ThirdPersonController motor;
    bool priorInput, priorHud, locked, resolved, skipReady;
    float timeBefore, goneAt=-1;
    const float DeathAt=45.5f;

    // Poses, impacts, particles and cuts share authored seconds. Only the retreat
    // and the actual exchange are compressed. Keep the two spans in sync with
    // resonance.py, which places each onset on the new score without pitch shifting.
    public const float ResistanceSpeed=2.2f;
    const float Snap=10.18f,Land=11.64f,Reply=InkSwordRelay.Exit,Seal=30.67f;
    const float Saved=1-1/ResistanceSpeed;
    static float Compress(float t,float a,float b)=>Mathf.Clamp(t-a,0,b-a)*Saved;
    public static float FilmSeconds(float t)=>t-Compress(t,Snap,Land)-Compress(t,Reply,Seal);

    // Split a frame exactly at each boundary, even at low frame rates. This
    // leaves the 72 ms landing hold, pause logic and the old death clip alone.
    static float Advance(float from,float dt)
    {
        if(from>=Seal || from+dt<=Snap || dt<=0)return dt;
        float t=from;
        Pass(ref t,ref dt,Snap,1);
        Pass(ref t,ref dt,Land,ResistanceSpeed);
        Pass(ref t,ref dt,Reply,1);
        Pass(ref t,ref dt,Seal,ResistanceSpeed);
        return t-from+dt;
    }
    static void Pass(ref float t,ref float dt,float end,float rate)
    {
        if(dt<=0||t>=end)return;
        float used=Mathf.Min(dt,(end-t)/rate);
        t+=used*rate;
        dt-=used;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => Current=null;

    public void Bind(InkboundTownEncounter owner)
    {
        fight=owner;hero=owner.player;health=owner.Health;performer=owner.elder;
        motor=hero.GetComponent<ThirdPersonController>();
        Current=this;
        health.OnDamaged+=ObserveHealth;
        hero.OnDied+=Interrupted;
        PrepareScore();
        if (health.Health<=health.SurvivalFloor) Awaken(true);
        StartCoroutine(RecoverItem());
    }

    IEnumerator RecoverItem()
    {
        yield return null;
        while ((GameManager.Instance && GameManager.Instance.IsLoading) || ForestInkboundPortal.Current ||
               (hero && (hero.IsDead || !motor || !motor.inputEnabled))) yield return null;
        if (!hero || Playing) yield break;
        UnknownScrollPickup.RestoreCheckpoint(hero.gameObject);
        UnknownScrollPickup.OfferAtFeet(hero,Awakened);
        if (Awakened) ShowAwakening();
    }

    void ObserveHealth(float damage)
    {
        if (Stage!=Beat.Battle || damage<=0 || health.IsDead || health.Health<=0) return;
        if (health.Health<=health.SurvivalFloor) Awaken(false);
    }

    void Awaken(bool resumed)
    {
        Stage=Beat.ScrollAwakened;
        AwakeningCount++;
        StoryProgress.Set(AwakeFlag);
        fight.ReducePressure();
        if (resumed) return;
        UnknownScrollPickup.OfferAtFeet(hero,true);
        ShowAwakening();
        if (GameManager.Instance && !GameManager.Instance.IsLoading) GameManager.Instance.SaveGame("卷軸正在回應……");
    }

    public void AfterRetry()
    {
        if (Awakened) fight.ReducePressure();
        StartCoroutine(RecoverItem());
    }

    public bool TryActivate(PlayerHealth player)
    {
        if (this!=Current || !Awakened || !enabled || !hero || hero!=player || hero.IsDead || hero.IsKnockedDown ||
            SkillAimCancellation.IsAiming || BowVolleyCinematic.Active ||
            !health || health.IsDead || health.Health>health.SurvivalFloor || !fight || !fight.elder ||
            !motor || !motor.inputEnabled || motor.ActionsLocked || motor.IsStunned || motor.IsControlImmune ||
            motor.IsBallistic || !motor.IsGrounded || Time.timeScale<=0 || StoryDialogue.Active || GameUI.OverlayOpen ||
            (GameManager.Instance && GameManager.Instance.IsLoading) || !UnknownScrollPickup.Has(hero) ||
            gameObject.scene.name!=InkboundTownJourney.Scene || (fight.elder.GetComponent<TetherThrownMotion>()?.IsActive??false))
            return false;
        return Commit(0);
    }

    // The range borrows the camera, choreography and actor only. No BossHealth, item or save listener.
    internal bool Project(PlayerHealth player,CalligraphyBossCombat actor,bool burst)
    {
        if(Current||!RangeInputSettings.IsRange(this)||!actor||!player||player.IsDead||!Camera.main)return false;
        hero=player;performer=actor;
        motor=hero.GetComponent<ThirdPersonController>();
        if(!motor)return false;
        practice=true;
        Current=this;
        return Commit(burst?InkConfluence.BurstTime-.32f:0);
    }

    internal void CloseProjection()
    {
        if(!practice)return;
        Stage=Beat.Battle;
        if(Current==this)Current=null;
        Release();
    }

    bool Commit(float cue)
    {
        // Commit before cancelling casts. A buffered press or a cancellation callback may re-enter.
        Stage=Beat.ActivationCommitted;
        Activations++;
        Clock=cue;
        impactHold=FarewellTime=PaperAlpha=0;
        skipReady=Skipped=false;
        goneAt=-1;
        priorInput=motor.inputEnabled;
        priorHud=VitalsHud.Hidden;
        timeBefore=CombatHitStop.CaptureTimeScale();
        try
        {
            PlayerSkillAvailability.CancelActive(hero);
            InputBindings.SuppressActionsThisFrame();
            motor.LockActions();
            locked=true;
            motor.inputEnabled=false;
            motor.BeginScriptedMove();
            hero.SetSkillInvulnerability(this,true);
            InteractPrompt.Block(this);
            VitalsHud.Hidden=true;
            Time.timeScale=1;
            if(!practice)fight.FinishApproach();
            performer.HoldForFinale();
            if(!practice)
            {
                health.Untouchable=true;
                health.ShowBar=false;
                if (fight.agent && fight.agent.isOnNavMesh) fight.agent.isStopped=true;
            }
            BeginPerformance();
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
            if(practice)CloseProjection();else Interrupted();
            return false;
        }
    }

    void Update()
    {
        if (!Playing || ReadyForVillage)return;
        if(GameUI.OverlayOpen || StoryDialogue.Active || Time.timeScale<=0 || GameManager.Instance&&GameManager.Instance.IsLoading)
        {
            PauseScore();
            return;
        }
        if (practice)
        {
            if(!hero||hero.IsDead||!performer){CloseProjection();return;}
        }
        else if (!resolved && (!hero || hero.IsDead || !health || !UnknownScrollPickup.Has(hero))) { Interrupted(); return; }
        var keys=Keyboard.current;
        bool held=(keys!=null && (keys.spaceKey.isPressed || keys.enterKey.isPressed)) || PadInput.Pad?.buttonSouth.isPressed==true;
        if (!held) skipReady=true;
        if (skipReady && Clock>.75f && ((keys!=null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)) || PadInput.ConfirmPressed))
        {
            Skipped=true;
            InputBindings.SuppressActionsThisFrame();
        }
        float step=Mathf.Min(.12f,Time.captureDeltaTime>0?Time.captureDeltaTime:Time.unscaledDeltaTime);
        // Hold the contact frame on our own clock. Pause, menus and audio stay independent.
        float heldSeconds=Mathf.Min(step,impactHold);
        step-=heldSeconds;
        impactHold-=heldSeconds;
        step=Advance(Clock,step);
        if(Clock<InkSwordRiver.Landing&&Clock+step>=InkSwordRiver.Landing)
        {
            impactHold=Mathf.Max(0,.072f-(Clock+step-InkSwordRiver.Landing));
            step=InkSwordRiver.Landing-Clock;
        }
        Clock+=step;
        if(practice&&(Skipped||performer.Vanished||Clock>DeathAt+12)){CloseProjection();return;}
        if (!resolved)
        {
            if (Skipped) Clock=Mathf.Max(Clock,DeathAt);
            if (Clock>=DeathAt)
            {
                if(!Skipped&&pose)pose.KeepPinForDefeat();
                if(practice)
                {
                    Stage=Beat.ExistingDeath;
                    resolved=true;
                    performer.EndEncounterDefeated();
                }
                else ResolveOnce();
            }
            else Stage=Clock<2?Beat.ActivationCommitted:Clock<8?Beat.Absorption:Clock<10?Beat.SwordBirth:
                       Clock<16?Beat.SwordFormation:Clock<31?Beat.ElderResistance:Clock<39.5f?Beat.FinalBlade:
                       Clock<42?Beat.Pinned:Beat.InkCough;
        }
        else if (!practice && (Skipped || !fight.elder || fight.elder.Vanished || Clock>DeathAt+12))
        {
            if (goneAt<0) goneAt=Clock;
            FarewellTime=Clock-goneAt;
            if (Skipped) FarewellTime=13.5f+Mathf.Min(1.5f,(Clock-goneAt)*2.2f);
            if (FarewellTime>=1.5f) Stage=FarewellTime<7.5f?Beat.Applause:Beat.Dissolving;
            PaperAlpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(13.5f,15f,FarewellTime));
            if (FarewellTime>=15f) Stage=Beat.FishingVillageReturn;
        }
        Present(step);
    }

    void ResolveOnce()
    {
        if (resolved || Stage>=Beat.ExistingDeath) return;
        if (!UnknownScrollPickup.Spend(hero)) { Interrupted(); return; }
        resolved=true;
        Stage=Beat.ExistingDeath;
        StoryProgress.Current.flags?.Remove(AwakeFlag);
        StoryProgress.Set(CentipedeCredits.ReturnFlag);
        health.SurvivalFloor=0;
        health.SetHealth(0); // Existing OnDied listeners own the explosion, cycle credit and roll.
        if (GameManager.Instance) GameManager.Instance.SaveGame("擊敗畫中河鎮的老者");
    }

    void Interrupted()
    {
        if (!Playing || resolved) return;
        Stage=Beat.ScrollAwakened;
        Release();
        if (health) { health.Untouchable=false; health.ShowBar=fight.FightStarted; }
        if (fight && fight.elder && hero && !hero.IsDead)
        {
            if (fight.FightStarted) fight.elder.BeginEncounter(hero,health);
            fight.ReducePressure();
            UnknownScrollPickup.OfferAtFeet(hero,true);
        }
    }

    void Release()
    {
        EndPerformance();
        InteractPrompt.Unblock(this);
        if (!locked) return;
        locked=false;
        if (hero) hero.SetSkillInvulnerability(this,false);
        if (motor)
        {
            motor.EndScriptedMove(Vector3.zero); motor.UnlockActions();
            if (hero && !hero.IsDead) motor.inputEnabled=priorInput;
            motor.SuppressJump(.24f);
        }
        if (!CentipedeCredits.Returning) VitalsHud.Hidden=priorHud;
        if ((practice||!resolved) && !GameUI.OverlayOpen && !(GameManager.Instance && GameManager.Instance.IsLoading))
            Time.timeScale=Mathf.Max(.01f,timeBefore);
    }

    void OnDisable()
    {
        if (practice){CloseProjection();return;}
        if (Playing && !resolved && hero && hero.isActiveAndEnabled && gameObject.scene.isLoaded) Interrupted();
        else Release();
    }
    void OnDestroy()
    {
        if (Current==this) Current=null;
        if (health) health.OnDamaged-=ObserveHealth;
        if (hero) hero.OnDied-=Interrupted;
        Release();
    }
    void OnGUI()
    {
        if (!Playing || GameUI.OverlayOpen || StoryDialogue.Active) return;
        GUI.depth=-1150;
        if (!practice && !Skipped && Clock<5f)
        {
            float a=Mathf.Clamp01((5f-Clock)*1.5f)*.86f;
            var key=PadInput.UsingPadRecently?InputBindings.PadName("buttonSouth"):"Space";
            GameUI.Shadowed(new Rect(0,Screen.height-68,Screen.width-42,40),"自動演出　"+key+" 跳過",GameUI.SmallRight,new Color(1,.97f,.87f,a));
        }
        Caption();
        if (PaperAlpha>0) DrawPaper(PaperAlpha);
    }
    public static void DrawPaper(float opacity)
    {
        GUI.depth=-1500;
        Color c=Paper; c.a=opacity;
        GUI.color=c;
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        GUI.color=Color.white;
    }

    partial void ShowAwakening();
    partial void BeginPerformance();
    partial void Present(float dt);
    partial void EndPerformance();
}
