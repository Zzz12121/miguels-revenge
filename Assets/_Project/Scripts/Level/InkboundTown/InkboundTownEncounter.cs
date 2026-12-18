using UnityEngine;
using UnityEngine.AI;

/// <summary>City-wide director for the existing elder skills. No arena centre, radius or leash.</summary>
[DefaultExecutionOrder(260)]
public sealed partial class InkboundTownEncounter:MonoBehaviour
{
    public CalligraphyBossCombat elder;
    public PlayerHealth player;
    public NavMeshAgent agent;
    public float discoveryRadius=8,initialHealthFraction=.5f,repathInterval=.32f;
    public float maximumCastDistance=18;
    public string State {get;private set;}="Exploring";
    public int Casts {get;private set;}
    public int IncompletePaths {get;private set;}
    public bool FightStarted {get;private set;}
    public bool UltimateTriggered {get;private set;}
    [Range(.01f,1)] public float ultimateHealthThreshold=.25f;
    [Tooltip("對戰老頭時玩家的攻擊力倍率（普攻、技能、箭全部）")]
    public float playerDamageMultiplier=2f;
    [Tooltip("對戰老頭時玩家的箭（含爆裂箭、箭毒）再乘的倍率，疊在上面的攻擊力倍率之上")]
    public float bowDamageMultiplier=1.8f;
    public BossHealth Health {get;private set;}
    public InkboundFinale Finale { get; private set; }
    Vector3 home;
    float repath,decision,entryHealth;
    bool resetting,awaitingRecovery;

    void Start()
    {
        if(!elder||!player||!agent){enabled=false;return;}
        home=elder.transform.position;
        streets=new InkboundSpace(player.transform,elder.transform);
        Health=elder.GetComponent<BossHealth>();
        if(!Health)Health=elder.gameObject.AddComponent<BossHealth>();
        Health.maxHealth=InkboundTownJourney.Pending?InkboundTownJourney.MaximumHealth:elder.maxHealth;
        // 從符印進城：接著道場逃走時的比例（BossRematch.ElderEscapeFraction）；場景裡存的 initialHealthFraction 不再使用
        entryHealth=InkboundTownJourney.Pending?InkboundTownJourney.RemainingHealth:Health.maxHealth*BossRematch.ElderEscapeFraction;
        if(gameObject.scene.name==InkboundTownJourney.Scene)
        {
            Health.SurvivalFloor=Health.maxHealth*BossRematch.ElderAwakenFraction;
            if(StoryProgress.Has(InkboundFinale.AwakeFlag))entryHealth=Health.SurvivalFloor;
        }
        Health.ResetHealth();Health.SetHealth(entryHealth);Health.ShowBar=false;Health.bossName="遊墨行者";Health.flashTime=0;
        Health.DamageTakenMultiplier=playerDamageMultiplier;Health.ArrowDamageMultiplier=bowDamageMultiplier;   // 玩家打老頭的傷害全部 2 倍，箭再乘 bowDamageMultiplier（老頭只會被玩家打）
        elder.encounterHealth=Health;elder.externallySequenced=true;
        if(!GetComponent<InkboundTownSweepDissolve>())gameObject.AddComponent<InkboundTownSweepDissolve>();
        StandQuietly();
        agent.updatePosition=false;agent.updateRotation=false;agent.autoTraverseOffMeshLink=false;
        // Register the agent after the scene's navigation surface has published its data.
        if(NavMesh.SamplePosition(home,out var hit,2,NavMesh.AllAreas))
        {
            elder.transform.position=hit.position;
            agent.enabled=true;
            agent.Warp(hit.position);
        }
        player.OnRespawned+=ResetAfterDeath;Health.OnDamaged+=OnDamaged;Health.OnDied+=Defeated;
        ResetPlan();
        decision=Time.time+3;
        if(Health.SurvivalFloor>0)
        {
            if(InkboundSumi.Current)
            {
                var arts=elder.gameObject.GetComponent<InkboundBrushArts>()??elder.gameObject.AddComponent<InkboundBrushArts>();
                arts.Bind(this);
            }
            // Resolve the original death library behind the town loading screen.
            // Loading its particle dependencies on the fatal frame can stall D3D11.
            if(CalligraphyVfxLibrary.Current)CalligraphyAudio.PreloadDeath();
            Finale=gameObject.AddComponent<InkboundFinale>();
            Finale.Bind(this);
        }
        PrepareApproach();
    }
    public void ReducePressure()
    {
        UltimateTriggered=true;
        awaitingRecovery=false;
        elder.CancelCast();
        elder.proximityWaveEnabled=false;
        if(elder.TownArts)elder.TownArts.LightPressure=true;
        decision=Time.time+4.5f;
        State="卷軸正在回應……";
    }
    void OnDamaged(float damage){if(!FightStarted&&!resetting&&!Health.IsDead&&Health.Health>0)BeginFight();}
    public void BeginFight()
    {
        if(FightStarted||!player||player.IsDead||Health.IsDead||Health.Health<=0)return;
        FinishApproach();
        float remaining=Health.Health;
        elder.BeginEncounter(player,Health);Health.SetHealth(remaining);Health.ShowBar=true;
        elder.EncounterMeleeContact+=BrushHit;
        FightStarted=true;State="Fighting across town";decision=Time.time+.8f;
        if(Finale&&Finale.Awakened)ReducePressure();
    }
    void BrushHit(float damage,Vector3 direction,Vector3 point)
    {CalligraphyPlayerHitGate.Hit(player,damage,direction*2,"被遊墨行者的巨筆擊倒",point);}
    void Update()
    {
        if(!elder||!player||!Health||Time.deltaTime<=0)return;
        if(Health.IsDead || (Finale && Finale.Playing))return;
        if(player.IsDead){FinishApproach();if(elder.Active)elder.StopBattle();State="Waiting for retry";StopAgent();return;}
        Vector3 start=elder.transform.position;
        Vector3 target=player.transform.position;
        if(!FightStarted)
        {
            UpdateApproach();
            if(Time.time>decision&&!StoryDialogue.Active&&!GameUI.OverlayOpen&&CanMeetElder(discoveryRadius))BeginFight();
            return;
        }
        ObserveStep(target);
        bool held=!elder.enabled||(elder.TryGetComponent<TetherThrownMotion>(out var link)&&link.IsActive);
        if(held||elder.IsCasting||elder.SwordReeling)
        {
            repath=0;
            StopAgent();
            return;
        }
        if(awaitingRecovery)
        {
            awaitingRecovery=false;
            if(Finale&&Finale.Awakened)decision=Time.time+3.6f;
            else FinishPhrase(start,new Vector3(target.x,player.FeetY,target.z));
        }
        if(!agent.enabled||!agent.isOnNavMesh)
        {
            if(!InkboundSpace.Ground(start,out var onRoad))return;
            agent.enabled=true;
            if(!agent.Warp(onRoad))return;
            repath=0;
        }
        target.y=player.FeetY;
        ReadStreet(elder.transform.position,target);
    }
    void Defeated()
    {
        FinishApproach();
        FightStarted=false;State="Life continues";Health.ShowBar=false;
        elder.EncounterMeleeContact-=BrushHit;elder.EndEncounterDefeated();if(agent.isOnNavMesh)agent.isStopped=true;
        // The existing death owns its particles and animation. Farewell waits for Vanished.
    }
    void ResetAfterDeath()
    {
        if(Health.IsDead)return;
        FinishApproach();
        resetting=true;awaitingRecovery=false;UltimateTriggered=false;elder.EncounterMeleeContact-=BrushHit;elder.StopBattle();
        Health.ResetHealth();Health.SetHealth(Finale&&Finale.Awakened?Health.SurvivalFloor:entryHealth);Health.ShowBar=false;
        FightStarted=false;State="Exploring";decision=Time.time+3;elder.transform.position=home;StandQuietly();
        if(NavMesh.SamplePosition(home,out var h,2,NavMesh.AllAreas)){agent.Warp(h.position);agent.nextPosition=h.position;}
        ResetPlan();
        resetting=false;
        if(Finale)Finale.AfterRetry();
        PrepareApproach();
    }
    void StandQuietly()
    {
        var display=elder.GetComponent<CalligraphyInkPresentation>();if(display)display.enabled=false;
        elder.brush.showcase=false;int index=System.Array.IndexOf(elder.brush.animationStates,"standing_relax");if(index>=0)elder.brush.PlayAnimation(index);
    }
    void OnDestroy()
    {
        if(player)player.OnRespawned-=ResetAfterDeath;
        if(Health){Health.OnDamaged-=OnDamaged;Health.OnDied-=Defeated;}
        if(elder)elder.EncounterMeleeContact-=BrushHit;
    }
}
