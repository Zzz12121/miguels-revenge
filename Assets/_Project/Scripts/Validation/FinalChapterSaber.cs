#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Form=PlayerInkArts.Form;

public sealed partial class FinalChapterProbe
{
    IEnumerator Saber()
    {
        yield return PrepareTown(mode=="saberDefense");
        Orbit.autoCombatLock=false; // the checks press the lock key themselves
        var t=Town;
        var player=P;var motor=Controller;var actor=t.elder;
        var skills=player.GetComponent<PlayerInkArts>();var driver=player.GetComponent<InkStance>();
        var stamina=player.GetComponent<PlayerStamina>();
        var guard=t.Health;
        var original=FindObjectsByType<VoidRendSkillDemo>().FirstOrDefault(s=>s.caster==player.transform);
        Check(skills&&driver&&driver.Ready&&original,"sword actors and pressure sheets");
        if(!skills||!driver||!driver.Ready)yield break;
        var spawn=new Vector3(-39.8f,.125f,-6.77f);
        Move(player,spawn,0,9);
        t.BeginFight();actor.CancelCast();
        t.enabled=false;t.agent.isStopped=true;actor.proximityWaveEnabled=false;
        yield return new WaitForSeconds(.314f);
        yield return Until(()=>!StoryDialogue.Active&&FreeToUse,26,"safe control",true);
        var orders=new[]{Binding(GameAction.Skill2),Binding(GameAction.Skill3),Binding(GameAction.Skill4)};
        int priorCap=Application.targetFrameRate;
        var combat=player.GetComponent<PlayerCombat>();
        Note($"skills {string.Join(", ",orders)} cost={SkillGauge.Value:F2} attack {string.Join(",",combat.comboDamage)} factor={combat.damageMultiplier}x{combat.weaponDamageScale}, rate={combat.AttackSpeed}, cooldown={motor.rollDuration}");
        Key roll=Binding(GameAction.Roll);
        var clock=new[]{Form.Dash,Form.Lotus,Form.Cascade};
        bool PipsAre(int dash,int lotus,int cascade)=>SkillGauge.Pips(Form.Dash)==dash&&
            SkillGauge.Pips(Form.Lotus)==lotus&&SkillGauge.Pips(Form.Cascade)==cascade;
        float ComboDamage(Form form)
        {
            float opening=PlayerInkArts.Forms[(int)form].power;
            float closing=form==Form.Dash?PlayerInkArts.Forms[(int)Form.Return].power:
                form==Form.Lotus?opening:PlayerInkArts.CascadeWaveDamage;
            return (opening+closing)*WeaponSkillBalance.Sword*guard.DamageTakenMultiplier;
        }
        int casts=0;
        IEnumerator ResetPair(float d,Form form,bool fill=true,bool wall=false)
        {
            Press();guard.Invulnerable=false;
            guard.SetHealth(7450);
            var at=wall?new Vector3(29.27f,.274f,-22.25f):spawn;
            var facing=wall?Vector3.right:Vector3.forward;
            var to=at+facing*d;
            if(wall)to.y=.08f;
            Move(player,at,wall?90:0,9);
            t.agent.Warp(to);actor.transform.SetPositionAndRotation(to,Quaternion.LookRotation(-facing));
            Physics.SyncTransforms();
            if(fill)SkillGauge.Fill();
            player.HealFull();stamina.Refill();
            yield return new WaitForSeconds(.473f);
            yield return Until(()=>FreeToUse&&skills.Remaining(form)<=0,12,"ready "+form);
        }
        if(mode=="saberDefense")
        {
            void TestStrike()
            {
                player.TakeDamage(8,Vector3.up*11+Vector3.right*5,false,"QA",true,PlayerHitReaction.KnockedFlying);
                motor.Stun(.8f);
            }
            yield return ResetPair(2.56f,Form.Dash);
            Check(actor.CastEncounterSkill(5),"elder begins windup");
            float startZ=actor.transform.position.z;
            int breaks=actor.SwordInterrupts;
            yield return Tap(orders[0]);
            yield return Until(()=>skills.Playing,1,"dash guard");
            var shot=new GameObject("QA incoming ink").AddComponent<CalligraphyInkProjectile>();
            shot.Launch(actor.ink,actor.transform,skills.Floor+Vector3.up+Vector3.forward*2,-Vector3.forward,13,8,player);
            TestStrike();
            float high=0;
            yield return Until(()=>
            {
                high=Mathf.Max(high,actor.brush.SwordLift);
                return !skills.Playing&&!actor.SwordReeling;
            },3,"dash landing");
            float shove=actor.transform.position.z-startZ;
            Check(!shot&&skills.Dispersed>0&&actor.SwordInterrupts>breaks&&!actor.IsCasting&&shove>1.8f&&
                high>.45f&&actor.brush.SwordLift<.01f&&!motor.IsStunned&&player.Health==player.maxHealth,
                $"dash scatter={skills.Dispersed} push={shove:F2} lift={high:F2} interrupt={actor.SwordInterrupts} hp={player.Health}");
            yield return ResetPair(5.16f,Form.Lotus);
            startZ=actor.transform.position.z;
            breaks=actor.SwordInterrupts;
            yield return Tap(orders[1]);
            yield return Until(()=>skills.Playing&&skills.Frame>20,2,"outer petals");
            Check(actor.CastEncounterSkill(5),"elder begins second windup");
            bool bitten=false;
            var bat=new GameObject("QA pursuing bat").AddComponent<SkeletonBat>();
            bat.transform.position=skills.Petal(0,skills.Frame);
            bat.StartDive(player.transform,Vector3.up,9,.62f,_=>bitten=true);
            TestStrike();
            yield return Until(()=>!skills.Playing&&!actor.SwordReeling,3,"lotus finish");
            float pull=startZ-actor.transform.position.z;
            Check(!bat&&!bitten&&skills.Dispersed>0&&pull>2.3f&&actor.SwordInterrupts>breaks&&
                player.Health==player.maxHealth&&!motor.IsStunned,$"lotus scatter={skills.Dispersed} bat gone={!bat} pull={pull:F2} interrupt={actor.SwordInterrupts} hp={player.Health}");
            yield return ResetPair(3.2f,Form.Cascade);
            yield return Tap(orders[2]);
            yield return Until(()=>skills.Playing&&skills.Frame>10,2,"heavy windup");
            TestStrike();
            yield return new WaitForSeconds(.23f);
            Check(player.Health<player.maxHealth&&skills.Playing&&!motor.IsStunned&&!player.IsKnockedDown&&!motor.IsBallistic,
                $"heavy hurt, no interruption, hp={player.Health}/{player.maxHealth}");
            yield return Until(()=>!skills.Playing,3,"heavy end");
            Check(!motor.ActionsLocked&&!motor.SwordFootwork&&skills.Contacts>0,"heavy lands and releases");
            yield return ResetPair(2.6f,Form.Dash);
            if(InputBindings.KeyboardPath(GameAction.Block)=="<Mouse>/rightButton")
            {
                int parries=0;
                void Parried(Vector3 at,Vector3 direction)=>parries++;
                combat.OnShieldParry+=Parried;
                pointer.buttons=2;
                yield return Until(()=>combat.IsBlocking,1,"guard input");
                float full=player.Health;
                CalligraphyPlayerHitGate.Hit(player,10,-player.transform.forward*2,"QA");
                Check(parries==1&&player.Health==full,"parry prevents damage");
                yield return new WaitForSeconds(Mathf.Max(combat.perfectParryWindow,player.invincibleTime)+.24f);
                CalligraphyPlayerHitGate.Hit(player,10,-player.transform.forward*2,"QA");
                Check(combat.LastHitGuarded&&parries==1&&Mathf.Approximately(full-player.Health,10*combat.guardDamageTaken),
                    $"held guard chip={full-player.Health:F2} of 10, parries={parries}");
                pointer.buttons=0;
                combat.OnShieldParry-=Parried;
                yield return Until(()=>!combat.IsBlocking,1,"guard released");
            }
            yield return Tap(Binding(GameAction.UseScroll));
            guard.TakeDamage(guard.maxHealth,actor.transform.position);
            yield return new WaitForSeconds(.6f);
            Check(t.Finale.Awakened&&Stock==1,"ready prompt replaces early message");
            yield return Shot("scroll-ready");
            yield break;
        }
        if(mode=="saberPace")
        {
            // No synchronous screenshots, video, scene reset or file IO inside the timed span.
            int limit=int.Parse(Arg("-paceLimit","-1"));
            int settle=int.Parse(Arg("-preface","0"));
            Application.targetFrameRate=limit;
            if(settle>0)
            {
                yield return ResetPair(5.32f,Form.Dash);
                yield return Bench("unarmed",settle);
            }
            var rows=new System.Collections.Generic.List<string>{
                "pass,form,action,frame,dt,particles,draws,gc,cpu,gpu,triangles,issued"};
            var data=new (int,int,float,float,int,long,long,double,double,long,int)[1200];
            var timing=new FrameTiming[1];
            using var draws=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Draw Calls Count",1);
            using var gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame",1);
            using var tris=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Triangles Count",1);
            yield return new WaitForSeconds(.65f);
#if !UNITY_EDITOR
            bool trace=Debug.isDebugBuild&&Arg("-traceArt","0")=="1";
            if(trace)
            {
                UnityEngine.Profiling.Profiler.logFile=System.IO.Path.Combine(folder,"actions.raw");
                UnityEngine.Profiling.Profiler.enableBinaryLog=true;
                UnityEngine.Profiling.Profiler.enabled=true;
            }
#endif
            using var details=Track();
            int rendered=viewsRendered, sampled=0;
            for(int lap=0;lap<3;lap++)
            {
                for(int i=0;i<3;i++)
                {
                    var form=clock[i];
                    yield return ResetPair(i==0?5.32f:i==1?2.97f:3.24f,form);
                    yield return new WaitForSeconds(.21f);
                    int startCount=skills.Starts;
                    int receipts=skills.Returns;
                    int frameCount=0;
                    bool back=false;
                    while(frameCount<data.Length&&(skills.Playing||startCount==skills.Starts))
                    {
                        bool follow=i==0&&skills.Motion==Form.Dash&&skills.Frame>=33&&!back&&skills.Playing;
                        if(frameCount==0||follow)Press(orders[i]);else Press();
                        back|=follow;
                        float tick=skills.Playing?skills.Frame:-1;
                        int action=skills.Playing?(int)skills.Motion:-1;
                        if(details==null)FrameTimingManager.CaptureFrameTimings();
                        yield return null;
                        details?.Read(tick,lap*10+action);
                        var valid=FrameTimingManager.GetLatestTimings(1,timing)>0;
                        data[frameCount++]=(i,action,tick,Time.unscaledDeltaTime*1000,driver.Airborne,
                            draws.Valid?draws.LastValue:-1,gc.Valid?gc.LastValue:-1,
                            valid?timing[0].cpuFrameTime:0,valid?timing[0].gpuFrameTime:0,
                            tris.Valid?tris.LastValue:-1,driver.Issued);
                        if(frameCount>40&&startCount==skills.Starts)break;
                    }
                    Press();
#if !UNITY_EDITOR
                    if(trace&&lap==0&&i==1)
                    {
                        UnityEngine.Profiling.Profiler.enabled=false;
                        UnityEngine.Profiling.Profiler.enableBinaryLog=false;
                        UnityEngine.Profiling.Profiler.logFile="";
                    }
#endif
                    sampled+=frameCount;
                    var times=new float[frameCount];
                    for(int k=0;k<frameCount;k++)
                    {
                        var (id,action,tick,delta,n,dc,bytes,cpu,gpu,tri,spawned)=data[k];
                        times[k]=delta;
                        rows.Add(System.FormattableString.Invariant($"{lap},{id},{action},{tick:F2},{delta:F3},{n},{dc},{bytes},{cpu:F3},{gpu:F3},{tri},{spawned}"));
                    }
                    System.Array.Sort(times);
                    Note($"pace {lap} {form} frames {frameCount} mean={times.Average():F2} median={times[frameCount/2]:F2} p95={times[(int)(frameCount*.95f)]:F2} worst={times[frameCount-1]:F2} max particles={driver.MaxAirborne}");
                    Check(!skills.Playing&&driver.Overflow==0&&skills.Starts==startCount+1&&skills.Contacts==2&&
                        (i!=0||skills.Returns==receipts+1)&&Mathf.Abs(skills.Inflicted-ComboDamage(form))<.01f,"paced "+form);
                }
            }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(folder,"sword.csv"),rows);
            if(offscreen)Check(viewsRendered-rendered>=sampled,
                $"combat rendered {viewsRendered-rendered} including pauses, {sampled} attack frames");
        }
        if(mode=="saberChain")
        {
            yield return ResetPair(5.36f,Form.Dash);
            int began=skills.Starts,returns=skills.Returns;
            var view=Orbit;
            yield return Tap(Binding(GameAction.LockOn));
            if(!view.LockedTarget&&Cursor.lockState!=CursorLockMode.Locked)
                view.GetType().GetMethod("AcquireLock",InstanceField).Invoke(view,new object[]{false});
            Check(view.LockedTarget==actor.transform,"lock through chain");
            BeginTake();
            yield return new WaitForSeconds(.44f);
            yield return Tap(orders[0]);
            yield return Until(()=>skills.Returning,1.4f,"reverse window");
            yield return Tap(orders[0]);
            yield return Until(()=>skills.Motion==Form.Return&&skills.Frame>51,1.7f,"buffer second art");
            int before=driver.Airborne;
            yield return Tap(orders[1]);
            yield return Until(()=>skills.Motion==Form.Lotus&&skills.Playing,1.4f,"buffered chain");
            int after=driver.Airborne;
            yield return Until(()=>!skills.Playing,3,"finish chain");
            float total=7450-guard.Health;
            float dash=ComboDamage(Form.Dash),lotus=ComboDamage(Form.Lotus)*.5f;
            Check(total>=dash+lotus-.01f&&total<=dash+lotus*2+.01f&&skills.Starts==began+2&&skills.Returns==returns+1&&
                view.LockedTarget==actor.transform&&PipsAre(7,4,10)&&SkillGauge.Value==1f,
                $"dash return into lotus confirmed {total} with separate charges, carried {before} -> {after}");
            yield return new WaitForSeconds(1.18f);
            Check(driver.Airborne==0&&driver.Overflow==0&&!motor.ActionsLocked&&Time.timeScale==1,
                $"grains settle {driver.Airborne} overflow {driver.Overflow}");
            view.ClearLock();
            FinishTake();
        }
        if(mode=="saberLens")
        {
            var orbit=Orbit;
            var eye=Camera.main;
            var rig=player.GetComponentInChildren<Animator>();
            var shake=orbit.cameraShakeIntensity;
            var zoom=orbit.distance;
            var lockKey=Binding(GameAction.LockOn);
            Note($"camera {eye.name} zoom {zoom} shake {shake} lock={lockKey} cursor={Cursor.lockState}");
            for(int i=0;i<6;i++)
            {
                bool still=i==3,indoor=i==4,free=i>=3;
                int id=still?0:indoor?2:i%3;
                Form form=clock[id];
                orbit.ClearLock();
                orbit.distance=i==5?orbit.minDistance:indoor?orbit.maxDistance:zoom;
                orbit.cameraShakeIntensity=still?0:.81f;
                yield return ResetPair(id==0?5.31f:indoor?1.63f:2.94f,form,true,indoor);
                var culling=rig.cullingMode;
                float startFov=eye.fieldOfView;
                if(!free)
                {
                    yield return Tap(lockKey);
                    if(!orbit.LockedTarget&&Cursor.lockState!=CursorLockMode.Locked)
                    {
                        Note("unfocused cursor, testing via actual AcquireLock");
                        orbit.GetType().GetMethod("AcquireLock",InstanceField).Invoke(orbit,new object[]{false});
                    }
                    Check(orbit.LockedTarget==actor.transform,"acquire on elder "+form);
                    var anchor=Read<Vector3>(orbit,"lockLocalAnchor");
                    Check(Vector3.ProjectOnPlane(anchor,Vector3.up).sqrMagnitude<.04f,"lock centred on body "+anchor);
                }
                float yaw=orbit.yaw,pitch=orbit.pitch,oldDistance=orbit.distance;
                float lowest=startFov,highest=lowest,bank=0,least=99,furthest=0,highestEye=0;
                bool kept=true,inFrame=true,rolled=false;
                float nextPhoto=9;
                int photos=0;
                float start=Time.time;
                yield return Tap(orders[id]);
                Check(skills.Playing,"entered "+form);
                while(skills.Playing&&Time.time-start<3.45f)
                {
                    float frame=skills.Frame;
                    if(id==0&&!rolled&&frame>33){rolled=true;Press(orders[0]);}
                    else Press();
                    kept&=free||orbit.LockedTarget==actor.transform;
                    lowest=Mathf.Min(lowest,eye.fieldOfView);
                    highest=Mathf.Max(highest,eye.fieldOfView);
                    bank=Mathf.Max(bank,Mathf.Abs(Mathf.DeltaAngle(0,eye.transform.eulerAngles.z)));
                    float rise=eye.transform.position.y-player.FeetY;
                    least=Mathf.Min(least,rise);highestEye=Mathf.Max(highestEye,rise);
                    furthest=Mathf.Max(furthest,Vector3.Distance(player.transform.position,eye.transform.position));
                    var pos=eye.WorldToViewportPoint(player.transform.position);
                    inFrame&=pos.z>0&&pos.x>.02f&&pos.x<.98f&&pos.y>.02f&&pos.y<.98f;
                    if(frame>=nextPhoto)
                    {
                        nextPhoto+=id==2?8:14;
                        yield return Shot($"follow{i}-{photos++:00}");
                    }
                    yield return null;
                }
                Press();
                yield return new WaitForSeconds(.51f);
                Note($"lens {i} {form} first={startFov:F1} range {lowest:F2}-{highest:F2} end {eye.fieldOfView:F1} roll {bank:F2} height {least:F2}-{highestEye:F2} boom {furthest:F2} centre {inFrame} lock {kept} aim {yaw}->{orbit.yaw} {pitch}->{orbit.pitch} actor {rig.cullingMode}");
                Check(kept&&inFrame&&least>.17f&&(!indoor||highestEye<3.74f&&furthest<4.75f),"subject and room "+i);
                Check(still?bank<.015f&&highest-lowest<.015f:bank>.17f&&highest-lowest>.45f,"motion conforms to setting "+i);
                Check(!skills.Playing&&Mathf.Abs(eye.fieldOfView-startFov)<.13f&&Mathf.Abs(Mathf.DeltaAngle(0,eye.transform.eulerAngles.z))<.02f&&
                    Mathf.Abs(orbit.distance-oldDistance)<.001f&&rig.cullingMode==culling&&
                    (!free||Mathf.Abs(yaw-orbit.yaw)+Mathf.Abs(pitch-orbit.pitch)<.01f),"restore camera and rig "+i);
            }
            orbit.distance=zoom;orbit.cameraShakeIntensity=shake;
            yield return ResetPair(12,Form.Dash);
            var regen=stamina.idleRegenPerSecond;stamina.idleRegenPerSecond=0;
            Check(stamina.TrySpendRatio(1)&&!stamina.CanAffordRoll,"exhausted roll");
            int prior=skills.Dodges;
            yield return Tap(orders[0]);
            yield return Until(()=>skills.Frame>=42,1,"cancel window");
            yield return Tap(roll);
            yield return Until(()=>!skills.Playing,2,"recovery with no stamina");
            Check(!motor.IsRolling&&skills.Dodges==prior&&skills.Frame>=60&&!motor.ActionsLocked,"denied roll does not shorten recovery");
            stamina.idleRegenPerSecond=regen;stamina.Refill();
        }
        if(mode is "saber" or "saberMoves" or "saberFilm" or "saberRate")
        {
            if(mode!="saberFilm")OpenView();
            var voices=mode=="saberFilm"?FindObjectsByType<AudioSource>():System.Array.Empty<AudioSource>();
            var playing=new AudioClip[voices.Length];
            if(voices.Length>0)Note($"voices={voices.Length}, master={AudioListener.volume:F2}, hurt={guard.hurtSound}");
            BeginTake();
            foreach(int fps in mode is "saber" or "saberRate"?new[]{60,30,120}:new[]{60})
            {
                Application.targetFrameRate=fps;
                for(int i=0;i<3;i++)
                {
                    var form=clock[i];
                    yield return ResetPair(i==0?5.32f:i==1?2.97f:3.24f,form);
                    int previous=skills.Starts;
                    var key=orders[i];
                    if(take==null)yield return Shot($"ready-{fps}-{i}");
                    int realtimeStops=0;
                    void Struck(float amount,IDamageable receiver)
                    {
                        if(PlayerCombat.ReportingSkillHit&&amount>0&&CombatHitStop.Active)realtimeStops++;
                    }
                    combat.OnDealtHit+=Struck;
                    Press(key);
                    yield return Until(()=>skills.Playing,1,"started "+form);
                    Press();
                    bool follow=false,active=skills.Playing,stop=false;
                    float frame=4,angle=0,first=Time.time,total=0;
                    int frames=0,id=0;
                    int receipts=0;
                    while(skills.Playing&&Time.time-first<4.1f)
                    {
                        float f=skills.Frame;
                        for(int channel=0;channel<voices.Length;channel++)
                        {
                            var s=voices[channel];
                            if(!s||!s.isPlaying){playing[channel]=null;continue;}
                            if(s.clip==playing[channel])continue;
                            playing[channel]=s.clip;
                            Note($"sound {form} {Time.time-first:F3} {s.name} {s.clip.name} vol={s.volume:F3} pitch={s.pitch:F3}");
                        }
                        if(i==0&&!follow&&f>32){Press(key);follow=true;}
                        else Press();
                        if(skills.Contacts>receipts)
                            Note($"hit {form} t={Time.time-first:F3} {skills.Motion} frame={f:F2}, x{skills.Contacts-receipts}, dmg={skills.Inflicted}, player={skills.Floor}, tip={driver.Tip}");
                        receipts=skills.Contacts;
                        if(fps==60&&take==null&&mode!="saberRate"&&f>=frame)
                        {
                            string file=$"blade{i}-{id++:00}";
                            yield return Shot(file+"a");
                            Vector3 c=player.transform.position+Vector3.up*(i==2?1.1f:.21f)+Vector3.forward*(i==2?1.417f:.757f);
                            var offset=i==2?new Vector3(2.734f,1.288f,2.035f):i==1?new Vector3(2.294f,2.93f,-4.27f):new Vector3(2.263f,.57f,1.684f);
                            Plate(file+"b",c,offset,i==2?75:57);
                            Note($"view {file} {skills.Motion} at={f:F2} travel={skills.Drove:F2} tip={driver.Tip} palm={driver.Palm}");
                            frame+=i==2?3.6f:5.1f;
                        }
                        if(skills.Motion==Form.Return&&frame>26&&f<8)frame=6;
                        angle=Mathf.Max(angle,Vector3.Angle(Vector3.forward,skills.Face));
                        stop|=CombatHitStop.Active;
                        total+=Time.unscaledDeltaTime;
                        frames++;
                        yield return null;
                    }
                    Press();yield return new WaitForSeconds(.327f);
                    combat.OnDealtHit-=Struck;
                    float damage=7450-guard.Health;
                    Note($"run {form} {fps} cap measured={frames/Mathf.Max(.001f,total):F1} duration={Time.time-first-.327f:F3} hit={damage} value={SkillGauge.Value:F2} events={skills.Contacts} pauses={skills.Impacts} stoppedOnContact={realtimeStops} nextUpdate={stop} photos={driver.Ghosts} handled={skills.Handled} step={skills.Drove:F2} balance={angle:F2} mapped={driver.Mapped} issued={driver.Issued} maxParticles={driver.MaxAirborne} maxGeometry={driver.Pieces} verts={driver.Upper} overflow={driver.Overflow}");
                    Check(active&&skills.Starts-previous==1&&!skills.Playing&&!motor.ActionsLocked&&Time.timeScale==1&&driver.Mapped,"single cast clears "+form);
                    Check(damage>0&&damage<=ComboDamage(form)+.01f&&Mathf.Abs(skills.Inflicted-damage)<.01f&&
                        realtimeStops>0&&skills.Contacts<=2&&skills.Impacts<=2,"damage receipts "+form+" at "+fps);
                    Check(PipsAre(i==0?7:10,i==1?4:10,i==2?0:10)&&SkillGauge.Value==1f&&
                        skills.Remaining(form)>0&&!original.IsPlaying&&!original.IsCharging,"independent cost and recovery "+form);
                    Check(driver.Overflow==0&&driver.Upper>0&&driver.Issued>260&&driver.Pieces>0,"stroke capacity "+form);
                    if(i==0)Check(driver.Ghosts==3&&skills.Motion==Form.Return&&skills.Contacts==2,"manual two and three stamps");
                    casts++;
                }
            }
            FinishTake();
            if(mode!="saberFilm")ReleaseView();
        }
        Application.targetFrameRate=priorCap;
        if(mode is "saber" or "saberRules")
        {
            yield return ResetPair(13,Form.Dash,false);
            SkillGauge.Clear();
            int old=skills.Starts;
            foreach(Key key in orders)yield return Tap(key);
            yield return new WaitForSeconds(.3f);
            Check(old==skills.Starts&&PipsAre(0,0,0)&&SkillGauge.Value==0,"empty gauges deny all");
            yield return ResetPair(13,Form.Dash);
            Press(orders[0]);yield return new WaitForSeconds(.965f);Press();
            Check(skills.Starts==old+1&&skills.Motion==Form.Dash&&skills.Drove>4.39f&&!skills.Playing&&
                skills.Contacts==0&&skills.Impacts==0,"hold produces one whiff");
            yield return Tap(orders[0]);yield return new WaitForSeconds(.191f);
            Check(skills.Starts==old+1&&PipsAre(7,10,10)&&SkillGauge.Value==1f,"cooldown denies repeat");
            yield return ResetPair(2.76f,Form.Lotus);
            guard.Invulnerable=true;
            yield return Tap(orders[1]);
            yield return Until(()=>!skills.Playing,3,"guard finishes");
            guard.Invulnerable=false;
            Check(guard.Health==7450&&skills.Contacts==0&&skills.Impacts==0,"immune target");
            yield return ResetPair(5.1f,Form.Dash,true,true);
            float barrier=actor.TownArts.Street.Length(player.transform.position,Vector3.right,7,.03f);
            Check(barrier>1&&barrier<4.4f,"rear wall verified "+barrier);
            yield return Tap(orders[0]);
            yield return Until(()=>!skills.Playing,2,"blocked step");
            Check(skills.Drove<barrier-.23f&&skills.Drove>1.05f&&guard.Health==7450&&player.transform.position.x<31.59f,$"wall travel {skills.Drove} at {skills.Floor}");
            yield return Shot("dash-wall");
            yield return ResetPair(4.114f,Form.Cascade,true,true);
            yield return Tap(orders[2]);
            yield return Until(()=>!skills.Playing,3,"walled cascade");
            Check(skills.Contacts==0&&skills.Reach<barrier&&guard.Health==7450,"heavy wave clips against rear plaster");
            yield return ResetPair(5.2f,Form.Lotus,true,true);
            int holes=InkPerforations.Current.Crossings;
            yield return Tap(orders[1]);
            yield return Until(()=>skills.Frame>42,2,"petals out");
            yield return Shot("petal-wall");
            yield return Until(()=>!skills.Playing,2,"return through wall");
            Check(InkPerforations.Current.Crossings>holes&&skills.Contacts>0,$"ink flowers through scenery delta={InkPerforations.Current.Crossings-holes} damage={skills.Inflicted}");
            float river=Mathf.Sin((5+12)*.035f)*3.8f;
            var bank=new Vector3(river-8.77f,.201f,5);
            Move(player,bank,90,10);
            yield return new WaitForSeconds(.59f);
            yield return Until(()=>FreeToUse&&skills.Remaining(Form.Dash)<=0,4,"bank");
            SkillGauge.Fill();
            yield return Tap(orders[0]);
            yield return Until(()=>!skills.Playing,2,"dash to water");
            yield return Shot("river-stop");
            Check(skills.Drove<3.05f&&skills.Drove>1&&player.FeetY>-.04f&&motor.IsGrounded,$"stays ashore {skills.Drove:F2} at {skills.Floor}");
            yield return ResetPair(4.366f,Form.Cascade);
            yield return Tap(orders[2]);
            yield return new WaitForSeconds(.377f);
            float at=skills.Frame;
            // Sample after the last pre-pause pose has submitted its particles in LateUpdate.
            Time.timeScale=0;yield return null;
            int floating=driver.Airborne;
            yield return new WaitForSecondsRealtime(.323f);
            Check(floating>0&&driver.Airborne==floating,$"no drift during pause {floating} -> {driver.Airborne}");
            Check(skills.Playing&&Mathf.Abs(at-skills.Frame)<.001f,"pause does not advance");
            Time.timeScale=1;
            player.TakeDamage(8,Vector3.up*11,false,"QA",true,PlayerHitReaction.KnockedFlying);
            yield return new WaitForSeconds(.448f);
            Check(skills.Playing&&player.Health<player.maxHealth&&!motor.IsStunned&&!motor.IsBallistic,"heavy takes damage, holds windup");
            yield return Until(()=>!skills.Playing,3,"finish heavy");
            yield return ResetPair(8,Form.Dash);
            yield return Tap(orders[0]);
            yield return Until(()=>skills.Frame>=33,2,"late recovery intent");
            int dodges=skills.Dodges;
            Press(Key.A,roll);yield return null;Press();
            yield return Until(()=>motor.IsRolling,1,"buffered roll started");
            Check(skills.Dodges==dodges+1&&motor.IsRolling&&skills.Frame>=41&&skills.Frame<55&&!skills.Playing,"cancel after commitment");
            yield return Until(()=>motor.IsRolling&&motor.RollNormalizedTime>.839f,2,"last frames of roll");
            yield return Tap(orders[1]);
            yield return Until(()=>skills.Playing,1,"buffered cast after roll");
            Check(skills.Playing&&skills.Motion==Form.Lotus&&PipsAre(7,4,10)&&SkillGauge.Value==1f,"roll buffered into lotus");
            yield return Until(()=>!skills.Playing,4,"chain release");
            SkillGauge.Fill();
            yield return Until(()=>FreeToUse&&skills.Remaining(Form.Lotus)<=0,6,"start before death");
            yield return Tap(orders[1]);yield return new WaitForSeconds(.152f);
            Check(skills.Playing,"death during an active art");
            player.Kill("QA");
            Check(!skills.Playing&&driver.Airborne==0&&!motor.SwordFootwork&&PlayerInkArts.Ambience==1,"death clears pose and footsteps");
            yield return Until(()=>!player.IsDead&&FreeToUse,14,"revive and unlock",true);
            SkillGauge.Fill();
            int before=skills.Starts;
            yield return Tap(orders[0]);
            yield return Until(()=>!skills.Playing,3,"recovery after death");
            Check(skills.Starts==before+1&&!motor.ActionsLocked&&Time.timeScale==1,"cast after death");
            t.BeginFight();actor.CancelCast();t.agent.isStopped=true;
            yield return ResetPair(3.07f,Form.Cascade);
            guard.SetHealth(guard.maxHealth*.051f);
            yield return Tap(orders[2]);
            yield return Until(()=>!skills.Playing,4,"finisher recovery");
            Check(t.Finale.Awakened&&!t.Finale.Playing&&guard.Health==guard.SurvivalFloor&&
                !guard.IsDead&&skills.Contacts==1&&skills.Inflicted<=16,$"skill4 crossing {skills.Inflicted}");
            yield return Shot("hold-awakened");
        }
        Note($"sword collection {casts} tests {skills.Starts} starts {skills.Returns} returns");
    }
}
#endif
