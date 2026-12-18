#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed partial class FinalChapterProbe
{
    static int Stock=>P?P.GetComponent<PlayerItems>().Count(UnknownScrollPickup.Item):0;
    static GameManager GM=>GameManager.Instance;
    static ThirdPersonController Controller=>P.GetComponent<ThirdPersonController>();
    static bool FreeToUse=>P && !P.IsDead && !P.IsKnockedDown && Controller.inputEnabled &&
        !Controller.ActionsLocked && !Controller.IsStunned && Controller.IsGrounded &&
        !GameUI.OverlayOpen && !StoryDialogue.Active && !GM.IsLoading;
    void Check(bool result,string label)
    {
        Note((result?"PASS ":"FAIL ")+label);
        if (!result) errors++;
    }
    partial void MoreChecks(List<IEnumerator> extra)
    {
        if(mode=="flow"||mode=="retry"||mode=="skip"||mode=="cycle"||mode=="missing"||mode=="reload"||mode=="route"||mode=="pilgrimage")
            extra.Add(Route());
        if(mode is "range" or "rangeFilm" or "rangeArts")extra.Add(RangePreview());
        if(mode=="crossing")extra.Add(IslandBridge());
        if(mode=="gangway")extra.Add(Approach());
        if(mode=="weapons")extra.Add(SwitchWeapons());
        if(mode=="brood")extra.Add(Brood());
        if(mode=="breath")extra.Add(Breath());
        if(mode=="relics")extra.Add(Relics());
        if(mode is "tactics" or "roads" or "pressure")extra.Add(Tactics());
        if(mode=="regression")extra.Add(FlowCases());
        if(mode is "evade" or "shortEvade")extra.Add(Evasion());
        if(mode is "saber" or "saberRate" or "saberMoves" or "saberRules" or "saberFilm" or "saberLens" or "saberChain" or "saberPace" or "saberDefense")extra.Add(Saber());
        if(mode is "saberSchool" or "schools")extra.Add(SchoolSwords());
        if(mode is "domain" or "domainWide" or "gallery" or "flee")extra.Add(Domain());
        PresentationChecks(extra);
        ActionChecks(extra);
        ArtChecks(extra);
    }
    partial void PresentationChecks(List<IEnumerator> extra);
    partial void ActionChecks(List<IEnumerator> extra);
    partial void ArtChecks(List<IEnumerator> extra);
    static Key Binding(GameAction action)
    {
        var control=InputBindings.Resolve(InputBindings.KeyboardPath(action)) as UnityEngine.InputSystem.Controls.KeyControl;
        if(control==null)throw new InvalidOperationException("Expected a keyboard binding for "+action);
        return control.keyCode;
    }
    IEnumerator FlowCases()
    {
        foreach (var scenario in new[]{"missing","retry","cycle","reload","flow"})
        {
            mode=scenario;
            Note("CASE "+scenario);
            int prior=errors;
            yield return Route();
            Note($"CASE END {scenario} failures={errors-prior}");
            if (Scene!=VillageReturn.VillageScene || !FreeToUse) yield break;
        }
    }

    IEnumerator Pickup()
    {
        yield return Until(()=>UnknownScrollPickup.Current,6,"physical scroll",true);
        var drop=UnknownScrollPickup.Current;
        if(!drop)yield break;
        Check(FindObjectsByType<UnknownScrollPickup>().Length==1 && Stock==0,"one physical scroll before pickup");
        var pos=drop.transform.position;
        if ((pos-P.transform.position).sqrMagnitude>5)
            Move(P,pos-Vector3.forward+Vector3.up*.09f,0,18);
        yield return new WaitForSecondsRealtime(.95f);
        yield return Shot("05-found-"+Scene);
        yield return Tap(Binding(GameAction.Interact));
        yield return Until(()=>Stock==1,2,Binding(GameAction.Interact)+" pickup");
        Check(!UnknownScrollPickup.Current&&Stock==1,"inventory has one scroll");
    }
    IEnumerator PrepareTown(bool take=true)
    {
        StoryProgress.Current.cycleStep=2;
        StoryProgress.Current.centipedeDefeated=true;
        yield return Load(InkboundTownJourney.Scene);
        SaveSystem.ActiveSlot=0;
        yield return Until(()=>FreeToUse,12,"control on arrival",true);
        if(take&&Stock==0)yield return Pickup();
    }
    IEnumerator Gate(Vector3 player,Vector3 actor)
    {
        var t=Town;
        var director=t.Finale;
        Check(director&&director.Stage==InkboundFinale.Beat.Battle && Mathf.Approximately(t.Health.Health,t.Health.maxHealth*BossRematch.ElderEscapeFraction),
            "second phase starts at half health");
        Move(P,player,Quaternion.LookRotation(actor-player).eulerAngles.y,5f);
        t.elder.transform.position=actor;
        t.agent.Warp(actor);
        t.elder.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(player-actor,Vector3.up));
        yield return new WaitForSecondsRealtime(.3f);
        yield return Until(()=>!StoryDialogue.Active && FreeToUse,35,"elder story",true);
        t.BeginFight();
        if (Stock==1)
        {
            float gauge=SkillGauge.Value;
            yield return Tap(Binding(GameAction.UseScroll));
            var notice=Read<string>(P.GetComponent<PlayerItems>(),"message");
            Check(Stock==1 && !director.Playing && notice=="卷軸毫無反應。" && SkillGauge.Value==gauge,"early R leaves stock and gauge intact");
        }
        t.Health.SetHealth(.051f*t.Health.maxHealth);
        Check(!director.Awakened,"5.1 percent does not awaken");
        t.Health.TakeDamage(t.Health.maxHealth*4,t.elder.transform.position);
        t.Health.TakeDamage(t.Health.maxHealth*4,t.elder.transform.position);
        t.Health.SetHealth(-200);
        yield return new WaitForSecondsRealtime(.75f);
        Check(director.AwakeningCount==1 && director.Awakened && !t.Health.IsDead && Mathf.Approximately(t.Health.Health,t.Health.maxHealth*BossRematch.ElderAwakenFraction),
              $"overkill clamped, hp={t.Health.Health}/{t.Health.maxHealth} once");
        yield return Shot("09-awake-"+mode);
        Check(director.Activations==0,"no automatic activation");
    }
    IEnumerator SwitchWeapons()
    {
        yield return PrepareTown();
        var hero=P;
        var t=Town;
        hero.SetPracticeProtection(this,true);
        yield return Gate(new(-39.8f,.14f,-9),new(-39.8f,.14f,-2));
        yield return Until(()=>FreeToUse,9,"weapon input ready");
        var melee=hero.GetComponent<PlayerCombat>();
        var ink=hero.GetComponent<PlayerInkArts>();
        int stock=Stock,initial=ink.Starts;
        SkillGauge.Fill();
        PlayerLoadout.GrantBow();
        yield return Until(()=>melee.bowMode,4,"bow equipped");
        yield return new WaitForSecondsRealtime(.67f);
        yield return Shot("bow-controls");
        var use=Binding(GameAction.UseScroll);
        Press(Key.Digit1);
        yield return new WaitForSecondsRealtime(.46f);
        Check(melee.volleyAiming&&SkillAimCancellation.IsAiming,"bow skill on key one");
        Press(Key.Digit1,use,Binding(GameAction.Skill2));
        yield return new WaitForSecondsRealtime(.055f);
        Check(!t.Finale.Playing&&melee.volleyAiming&&SkillGauge.Ready&&Stock==stock,"aim cannot consume the scroll");
        Press();
        yield return new WaitForSecondsRealtime(.27f);
        Check(ink.Starts==initial&&!t.Finale.Playing&&!melee.volleyAiming&&SkillGauge.Ready,"no buffered sword or scroll after bow release");
        PlayerLoadout.Equip(WeaponLoadout.Greatsword);
        yield return Until(()=>!melee.bowMode&&FreeToUse,4,"sword equipped");
        yield return new WaitForSecondsRealtime(.57f);
        yield return Shot("sword-controls");
        yield return Tap(Binding(GameAction.Skill2));
        yield return Until(()=>ink.Starts==initial+1,1,"windstep after weapon change");
        yield return Until(()=>FreeToUse&&!ink.Playing,3,"windstep released");
        yield return Tap(use);
        yield return Until(()=>t.Finale.Playing,1,"scroll after new input");
        Check(t.Finale.Activations==1&&Stock==1,"only one transaction");
        hero.SetPracticeProtection(this,false);
    }

    IEnumerator BackGate()
    {
        yield return Load(VillageReturn.VillageScene);
        var doors=FindAnyObjectByType<DojoGate>();
        Check(doors&&doors.autoEnter&&doors.sceneName==BossRematch.DojoScene,"village back gate");
        if(!doors)yield break;
        // Set up just after the monk quest. Walk-up, push, paintings and the
        // next push animation all run on the live scene scripts.
        doors.Unlock(true);
        var outwards=doors.pushDirection.normalized;
        var foot=doors.transform.position-outwards*2.62f;
        foreach(var h in Physics.RaycastAll(foot+Vector3.up*4,Vector3.down,10,~0,QueryTriggerInteraction.Ignore))
            if(h.collider is TerrainCollider)foot.y=h.point.y;
        Move(P,foot+Vector3.up*.2f,Quaternion.LookRotation(outwards).eulerAngles.y,8);
        yield return new WaitForSecondsRealtime(.75f);
        yield return Shot("01-before");
        yield return Tap(Binding(GameAction.Interact));
        yield return Until(()=>doors&&doors.IsOpen,6,"village gate opens");
        if(!doors||!doors.IsOpen)yield break;
        yield return Until(()=>Scene==BossRematch.DojoScene&&!GM.IsLoading,70,"paintings to mountain");
    }

    IEnumerator MountainCrossing()
    {
        var exit=FindObjectsByType<SceneTransitionTrigger>().FirstOrDefault(g=>g.targetScene==BossRematch.IslandScene);
        Check(exit,"mountain east bridge");
        if(!exit)yield break;
        // At the plateau end, with no teleport across the transition or the valley.
        var target=exit.transform.position;
        var first=exit.transform.parent.Find("Plank");
        Vector3 start=first?first.position:target+new Vector3(-43,2.35f,0);
        if(first)foreach(Transform plank in exit.transform.parent)
            if(plank.name=="Plank" && plank.position.x<start.x)start=plank.position;
        start.z=target.z;
        Move(P,start+Vector3.up*.24f,90,6);
        yield return new WaitForSecondsRealtime(.72f);
        Check(FindObjectsByType<MeshFilter>().Count(m=>m.name=="Mooring")==2,"two bound posts at the pass");
        yield return Shot("path-start");
        float end=Time.realtimeSinceStartup+27;
        int shot=1;
        Press(Key.W);
        while(Scene==BossRematch.DojoScene&&!GM.IsLoading&&Time.realtimeSinceStartup<end)
        {
            if(P && P.transform.position.x-start.x>shot*9.3f)yield return Shot("path-"+shot++);
            yield return null;
        }
        Press();
        yield return Until(()=>Scene==BossRematch.IslandScene&&!GM.IsLoading&&P&&Controller,56,"trigger changes scene");
        if(Scene!=BossRematch.IslandScene)yield break;
        yield return IslandBridge();
    }

    IEnumerator Approach()
    {
        StoryProgress.ResetForNewGame();
        StoryProgress.Current.openingSeen=true;
        StoryProgress.Current.cycleStep=1;
        yield return Load(BossRematch.IslandScene);
        yield return Until(()=>FreeToUse,20,"walk on deck",true);
        // Isolate the handoff to the cliff. The separate bridge run has live enemies.
        foreach(var guard in FindObjectsByType<EnemyHealth>())
            if(guard.transform.parent&&guard.transform.parent.name=="BridgeSoldiers")
                guard.gameObject.SetActive(false);
        var cap=GameObject.Find("Gangway");
        Check(cap&&cap.GetComponentsInChildren<BoxCollider>().Length==2,"gangway has both surfaces");
        var props=FindObjectsByType<MeshFilter>();
        Check(props.Count(m=>m.name=="Mooring"&&m.transform.position.z>-70)==2&&
              props.Count(m=>m.name=="Splice"&&m.transform.position.z>-70)==4,"rail tension lines at the island");
        var anchors=props.Where(r=>r.name=="AnchorRope").Select(r=>r.transform).ToArray();
        var coils=props.Where(r=>r.name=="Mooring"&&r.transform.position.z>-70)
            .Select(r=>r.transform.position+r.transform.up*2.09f).ToArray();
        Check(anchors.Length==2&&coils.All(c=>anchors.Any(a=>Vector3.Distance(c,
            a.position-a.up*(a.lossyScale.y-a.lossyScale.x*.5f))<.012f)),"tethers meet upper coils");
        var hand=props.Where(r=>r.name=="HandRope"&&r.transform.position.z>-66).ToArray();
        Check(hand.Length>=6&&hand.All(r=>
            Mathf.Abs(r.transform.position.y-1.15f-Mathf.Lerp(-.866f,.364f,
                Mathf.InverseLerp(-66.84f,-62.96f,r.transform.position.z)))<.076f),"hand ropes follow the approach");
        foreach(int lane in new[]{0,-1,1})
        {
            Move(P,new Vector3(lane*.798f,-1.12f,-69.32f),0,14);
            yield return new WaitForSecondsRealtime(.58f);
            yield return Shot($"ramp{lane}-foot");
            foreach(int dir in new[]{1,-1})
            {
                Field(Orbit,"yaw",dir==1?0f:180f);
                Orbit.SnapToTarget();
                yield return null;
                float end=Time.realtimeSinceStartup+5;
                float target=dir==1?-56.37f:-69.16f;
                int snap=0;
                float airborne=0, longest=0, step=0, y=P.FeetY;
                Press(Key.W);
                while(Time.realtimeSinceStartup<end&&P&&!P.IsDead&&(target-P.transform.position.z)*dir>0)
                {
                    if(!Controller.IsGrounded)airborne+=Time.deltaTime;
                    else airborne=0;
                    longest=Mathf.Max(longest,airborne);
                    step=Mathf.Max(step,Mathf.Abs(P.FeetY-y));
                    y=P.FeetY;
                    if(snap==0&&P.transform.position.z*dir>(dir==1?-64f:60f))
                    {
                        snap++;
                        yield return Shot($"ramp{lane}-{dir}");
                    }
                    yield return null;
                }
                Press();
                if(!P)yield break;
                Note($"ramp {lane} dir={dir} arrival {P.transform.position} step={step:F3} air={longest:F3}");
                Check(!P.IsDead&&(P.transform.position.z-target)*dir>=0&&longest<.32f,"on foot, no jump");
                yield return new WaitForSecondsRealtime(.17f);
                if(dir==1)yield return Shot($"ramp{lane}-top");
            }
        }
    }

    bool reachedIsland;
    IEnumerator IslandBridge(int retries=0)
    {
        reachedIsland=false;
        if(mode=="crossing"&&retries==0)
        {
            StoryProgress.ResetForNewGame();
            StoryProgress.Current.openingSeen=true;
            StoryProgress.Current.cycleStep=1;
            yield return Load(BossRematch.IslandScene);
        }
        yield return Until(()=>FreeToUse,20,"island movement",true);
        var spawn=P.transform.position;
        var walker=P;
        Note($"island bridge arrival={spawn} hp={P.Health}/{P.maxHealth} kill={P.killY} lives={GM.Lives} t={Time.timeScale}");
        void Death()=>Note($"bridge death {Read<string>(walker,"deathReason")} at {walker.transform.position} grounded={Controller.IsGrounded} y={walker.FeetY} lives={GM.Lives}");
        void Hit(float number)=>Note($"bridge hit {number} hp={walker.Health} at {walker.transform.position}");
        walker.OnDied+=Death;
        walker.OnDamaged+=Hit;
        yield return Shot("span-arrival"+(retries>0?"-retry"+retries:""));
        var facing=Quaternion.LookRotation(Vector3.forward).eulerAngles.y;
        Field(Orbit,"yaw",facing);
        Field(Orbit,"pitch",9f);
        Orbit.SnapToTarget();
        yield return null;
        Press(Key.W);
        float end=Time.realtimeSinceStartup+118;
        int shot=1;
        var guards=FindObjectsByType<EnemyHealth>().Where(g=>g.transform.parent&&
            (g.transform.parent.name=="BridgeSoldiers"||g.name.StartsWith("SkeletonKnight_"))).ToArray();
        if(retries==0)Check(guards.Length>0,"live guards on bridge");
        var arts=walker.GetComponent<PlayerInkArts>();
        var cascade=Binding(GameAction.Skill4);
        var dash=Binding(GameAction.Skill2);
        var lotus=Binding(GameAction.Skill3);
        float pulse=0;
        int cast=arts.Starts,knights=guards.Length,initial=arts.Connects;
        var combat=walker.GetComponent<PlayerCombat>();
        float nextSample=0;
        var walk=new[]{Key.W};
        var moveLeft=new[]{Key.A,Key.W};
        var moveRight=new[]{Key.D,Key.W};
        var empty=Array.Empty<Key>();
        Note($"guards {knights} hp={guards.FirstOrDefault()?.Health}, attack={InputBindings.KeyboardPath(GameAction.Attack)} cursor={Cursor.lockState}");
        // Start this checkpoint with one charge. Fight the guards using real inputs.
        // No extra damage, practice protection, refills, enemy warps or disabling AI.
        if(retries==0)SkillGauge.Fill();
        while(P && P.transform.position.z<spawn.z+75 && Time.realtimeSinceStartup<end && !P.IsDead)
        {
            if(StoryDialogue.Active)
            {
                pointer.buttons=0;
                Press();
                yield return Until(()=>!StoryDialogue.Active,16,"resume after checkpoint dialogue",true);
                if(StoryDialogue.Active)break;
                continue;
            }
            float nearest=100;
            int near=0;
            EnemyHealth target=null;
            foreach(var foe in guards)
            {
                if(!foe||foe.IsDead)continue;
                var delta=foe.transform.position-P.transform.position;
                if(delta.z<-.93f)continue;
                if(delta.magnitude<nearest){nearest=delta.magnitude;target=foe;}
                if(delta.magnitude<5.4f)near++;
            }
            pointer.buttons=0;
            if(Time.time>nextSample)
            {
                nextSample=Time.time+1.3f;
                Note($"crossing {walker.transform.position} target={target?.name} range={nearest:F2} shield={target?.GetComponent<EnemyShieldBlock>()?.IsBlocking} attacking={combat.IsAttacking} gauge={SkillGauge.Value:F1} technique={arts.Motion} hits={arts.Connects-initial} cursor={Cursor.lockState} W={kb.wKey.isPressed} motor={Controller.inputEnabled}/{Controller.ActionsLocked}/{Controller.SwordFootwork}");
            }
            float x=walker.transform.position.x;
            // After a knockback onto the stone outside the ropes, walk around
            // the *outside* of the anchor before steering back to the road.
            bool around=Mathf.Abs(x)>1.62f&&walker.transform.position.z>-63.6f&&walker.transform.position.z<-57.92f;
            var forward=around?(Mathf.Abs(x)>2.53f?walk:x>0?moveRight:moveLeft):
                x>.23f?moveLeft:x<-.23f?moveRight:walk;
            Press(nearest>2.04f||around?forward:empty);
            if(Time.time>pulse)
            {
                if(!arts.Playing&&SkillGauge.CanAfford(PlayerInkArts.Form.Cascade)&&nearest<6.72f&&arts.Remaining(PlayerInkArts.Form.Cascade)<=0)
                {
                    Press(cascade);pulse=Time.time+.23f;
                }
                else if(arts.Playing&&arts.Motion==PlayerInkArts.Form.Dash&&arts.Frame>=34&&arts.Frame<48&&nearest<2.13f)
                {
                    Press(Key.W,dash);pulse=Time.time+.31f;
                }
                else if(!arts.Playing&&near>1&&nearest<3.08f&&SkillGauge.CanAfford(PlayerInkArts.Form.Lotus)&&arts.Remaining(PlayerInkArts.Form.Lotus)<=0)
                {
                    Press(Key.W,lotus);pulse=Time.time+.17f;
                }
                else if(!arts.Playing&&nearest<4.61f&&SkillGauge.CanAfford(PlayerInkArts.Form.Dash)&&arts.Remaining(PlayerInkArts.Form.Dash)<=0)
                {
                    Press(Key.W,dash);pulse=Time.time+.16f;
                }
                else if(!arts.Playing&&nearest<2.95f)
                {
                    pointer.buttons=1;pulse=Time.time+.144f;
                }
            }
            if(P.transform.position.z-spawn.z>shot*8.5f)yield return Shot("span-"+shot++);
            yield return null;
        }
        pointer.buttons=0;
        Press();
        Note($"guards defeated {guards.Count(g=>!g||g.IsDead)}/{knights}, casts={arts.Starts-cast}, hp={walker.Health}, progress={walker.transform.position.z-spawn.z:F2}");
        walker.OnDied-=Death;
        walker.OnDamaged-=Hit;
        reachedIsland=P&&!P.IsDead&&P.transform.position.z-spawn.z>73;
        if(!reachedIsland&&P&&P.IsDead&&retries<2&&GM.Lives>1)
        {
            yield return Until(()=>FreeToUse,25,"retry at the bridge checkpoint",true);
            if(FreeToUse&&Scene==BossRematch.IslandScene)
            {
                yield return IslandBridge(retries+1);
                yield break;
            }
        }
        Check(reachedIsland,"walk island span");
        yield return Shot("span-end");
    }

    IEnumerator Route()
    {
        StoryProgress.ResetForNewGame();
        StoryProgress.Current.openingSeen=true;
        if(mode=="cycle")StoryProgress.Current.cycles=2;
        if(mode=="pilgrimage")
        {
            yield return BackGate();
            if(Scene!=BossRematch.DojoScene)yield break;
            yield return EnterDojo(true,true);
            if(BossRematch.Step!=1)yield break;
            yield return MountainCrossing();
            if(Scene!=BossRematch.IslandScene||!reachedIsland)yield break;
        }
        if(mode=="route")yield return EnterDojo(true,true);
        if(mode is "flow" or "route" or "pilgrimage")
        {
            yield return Island();
            SaveSystem.ActiveSlot=0;
            yield return Pickup();
            yield return Tap(Binding(GameAction.UseScroll));
            Check(Stock==1&&Read<string>(P.GetComponent<PlayerItems>(),"message")=="卷軸毫無反應。","use on island");
            yield return Shot("06-early");
            var portal=ForestInkboundPortal.Current;
            if(!portal)yield break;
            Move(P,portal.PortalPosition+Vector3.up*.15f,0,10);
            yield return new WaitForSecondsRealtime(.7f);
            int transitDeaths=0, lives=GM.Lives;
            var departing=P;
            departing.OnDied+=CountFall;
            void CountFall()=>transitDeaths++;
            yield return Tap(Binding(GameAction.Interact));
            yield return Until(()=>Scene==InkboundTownJourney.Scene && !GM.IsLoading && !ForestInkboundPortal.Current,55,"manual island portal",true);
            if(!Town)yield break; // keep the failure in the probe log.
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Until(()=>FreeToUse,12,"town landing and story",true);
            if(departing)departing.OnDied-=CountFall;
            Check(transitDeaths==0&&GM.Lives==lives&&!P.IsDead&&Controller.IsGrounded,
                $"safe portal, deaths={transitDeaths}, lives={lives}->{GM.Lives}, feet={P.FeetY:F2}");
            Check(Stock==1&&!UnknownScrollPickup.Current,"carry stock into town");
        }
        else yield return PrepareTown(mode!="missing");
        yield return Gate(new Vector3(-39.8f,.14f,3),new Vector3(-39.8f,.14f,9));
        if (mode=="missing")
        {
            Check(Stock==0 && UnknownScrollPickup.Current && (UnknownScrollPickup.Current.transform.position-P.transform.position).magnitude<2.5f,
                "unclaimed drop returned to reach without auto-grant");
            yield return Tap(Binding(GameAction.UseScroll));
            Check(!Town.Finale.Playing,"no use when missing");
            yield return Pickup();
        }
        if (mode=="retry")
        {
            int prior=GM.Lives;
            P.Kill("retry test");
            yield return Until(()=>!P.IsDead && FreeToUse,18,"death and retry",true);
            Check(Stock==1 && Town.Finale.Awakened && Town.Health.Health==Town.Health.SurvivalFloor && GM.Lives==prior-1,
                "retry restores awakened HP and one scroll");
            Check(GM.SaveGame("卷軸測試") && GM.LoadSavedGame(),"checkpoint JSON round trip");
            yield return Until(()=>!GM.IsLoading && TownReady(),38,"load and restore control",true);
            Check(Stock==1 && Town.Finale.Awakened && !UnknownScrollPickup.Current,"checkpoint preserves item and phase");
        }
        var t=Town;
        var director=t.Finale;
        var hp=t.Health;
        int deaths=0;
        hp.OnDied+=()=>deaths++;
        int wins=BossRematch.ElderWins,cycles=BossRematch.Cycles;
        yield return Until(()=>FreeToUse,8,"grounded",true);
        Controller.Stun(.52f);
        yield return Tap(Binding(GameAction.UseScroll));
        yield return new WaitForSecondsRealtime(.67f);
        Check(!director.Playing,"stun rejects activation");
        yield return Until(()=>FreeToUse,8,"ready");
        if(mode is "flow" or "route")BeginTake();
        yield return Tap(Binding(GameAction.UseScroll));
        yield return Until(()=>director.Playing,1,"R starts automatic movie");
        if (!director.Playing)
        {
            Note($"stock={Stock} grounded={Controller.IsGrounded} actions={Controller.ActionsLocked} enabled={Controller.inputEnabled} cursor={Cursor.lockState} state={director.Stage} talk={StoryDialogue.Active}");
            yield break;
        }
        if(mode!="flow"&&mode!="route"&&mode!="pilgrimage")
        {
            yield return Tap(Binding(GameAction.UseScroll));yield return Tap(Binding(GameAction.UseScroll));
            Check(!director.TryActivate(P)&&director.Activations==1 && Stock==1,"duplicate use suppressed, not spent early");
            GM.Pause();
            float clock=director.Clock;
            yield return new WaitForSecondsRealtime(.42f);
            Check(Mathf.Approximately(clock,director.Clock),"pause freezes performance");
            GM.Resume();
            yield return new WaitForSecondsRealtime(1.3f);
            yield return Tap(Key.Space);
            Check(director.Skipped,"optional skip accepted");
        }
        yield return Until(()=>deaths>0,80,"existing death");
        Check(deaths==1 && Stock==0 && hp.IsDead && BossRematch.ElderWins==wins+1 && BossRematch.Cycles==cycles+1,
            $"one death, stock={Stock}, wins={BossRematch.ElderWins}, cycles={BossRematch.Cycles}");
        var save=SaveSystem.Load();
        Check(save!=null && save.sceneName==VillageReturn.VillageScene && save.story.flags.Contains(CentipedeCredits.ReturnFlag),
            "return point saved before credits");
        if(mode=="reload")Check(GM.LoadSavedGame(),"resume interrupted farewell");
        yield return Until(()=>Scene==VillageReturn.VillageScene && !GM.IsLoading,90,"automatic white transition");
        if(Scene!=VillageReturn.VillageScene)yield break;
        yield return new WaitForSecondsRealtime(2.4f);
        yield return Shot("30-village");
        Check(CentipedeCredits.Returning && Stock==0 && !Controller.inputEnabled,"village interlude");
        yield return Until(()=>VictoryCongratulations.Showing,12,"existing victory");
        yield return new WaitForSecondsRealtime(1.8f);
        yield return Shot("31-victory");
        yield return Until(()=>CentipedeCredits.CreditsVisible,10,"credits without confirm");
        yield return new WaitForSecondsRealtime(7);
        yield return Shot("32-roll");
        yield return new WaitForSecondsRealtime(13);
        yield return Shot("33-thanks");
        yield return Until(()=>!CentipedeCredits.Returning && !FindAnyObjectByType<CentipedeCredits>(),12,"credits auto close");
        yield return new WaitForSecondsRealtime(1);
        yield return Until(()=>!StoryDialogue.Active&&FreeToUse,75,"wake without confirm");
        save=SaveSystem.Load();
        Check(save!=null&&save.story.flags.Contains("ink.farewell.seen") && !save.story.flags.Contains(CentipedeCredits.ReturnFlag) &&
            !save.story.flags.Contains(InkboundFinale.AwakeFlag) && !VitalsHud.Hidden && !InteractPrompt.Blocked &&
            FindObjectsByType<PlayerHealth>().Length==1 && FindObjectsByType<GameManager>().Length==1 &&
            FindObjectsByType<AudioListener>().Count(x=>x.enabled)==1 && Time.timeScale==1 && !Controller.ActionsLocked,
            "ending saved, single player and listener, unlocked");
        yield return Shot("34-restored");
    }
    static bool TownReady()=>Town && Town.Finale && P && FreeToUse;
}
#endif
