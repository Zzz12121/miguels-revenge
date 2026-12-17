#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Position the player at travel checkpoints. Only the initial spawn moves the elder.
public sealed partial class FinalChapterProbe
{
    IEnumerator Tactics()
    {
        yield return PrepareTown(false);
        var t=Town;
        var boss=t.elder;
        var pawn=P;
        var arts=boss.TownArts;
        Check(arts,"town move table installed");
        if(!arts)yield break;
        pawn.SetPracticeProtection(this,true);
        t.BeginFight();
        t.agent.Warp(new Vector3(-39.8f,.09f,7));
        Move(pawn,new Vector3(-39.8f,.1f,1),0,8);
        if(mode=="pressure")BeginTake();
        var times=new float[InkboundBrushArts.Library.Length];
        var distinct=new HashSet<int>();
        int casts=t.Casts,doubled=0,previous=-1,illegal=0,escaped=0,giants=0;
        float start=Time.time,lead=0,active=0,recovery=0,idle=0,longest=0,gap=0,rest=0,casting=0,none=0;
        int physical=0;
        Vector3 last=boss.transform.position;
        bool wasCasting=false;
        void Sample(string segment)
        {
            float dt=Time.deltaTime;
            var at=boss.transform.position;
            if(t.Casts!=casts)
            {
                int id=t.LastArt;
                float range=Vector3.ProjectOnPlane(pawn.transform.position-at,Vector3.up).magnitude;
                Note($"decision {segment} at={at} n={t.Casts} id={id} {t.State} d={range:F2} t={Time.time-start:F2} cdRemain={times[id]-Time.time:F3}");
                if(times[id]>Time.time+.01f)illegal++;
                if(id==9)giants++;
                if(previous==id)doubled++;
                previous=id;
                distinct.Add(id);
                times[id]=t.NextUse(id);
                casts=t.Casts;
            }
            if(boss.IsCasting)
            {
                gap=0;casting+=dt;
                var move=InkboundBrushArts.Library[t.LastArt];
                if(arts.Playing&&arts.Clock<move.lead)lead+=dt;
                else if(arts.CanBePunished)recovery+=dt;
                else active+=dt;
            }
            else
            {
                gap+=dt;longest=Mathf.Max(gap,longest);
                none+=dt;
                if(t.Resting)rest+=dt;
                if((at-last).sqrMagnitude<.000001f)idle+=dt;
            }
            if(!wasCasting&&!boss.IsCasting&&Vector3.Distance(at,last)>.005f)
            {
                if(!arts.Street.Clear(last+Vector3.up,at+Vector3.up,.245f))physical++;
                if(!InkboundSpace.Ground(at,out _,.6f))escaped++;
            }
            wasCasting=boss.IsCasting;
            last=at;
        }
        if(mode!="roads")
        {
            using(var timing=Track())
            {
                while(Time.time-start<24)
                {
                    Sample("duel");
                    timing?.Read(Time.time-start,boss.IsCasting?t.LastArt:-1);
                    yield return null;
                }
            }
            Note($"duel n={casts} unique={distinct.Count} lead={lead:F3} active={active:F3} recovery={recovery:F3} cooldown={rest:F3} casting={casting:F3} nonCasting={none:F3} still={idle:F3} longestNonCast={longest:F3} landed={arts.Receipts}/{arts.Tests}");
            Check(casts>=8&&distinct.Count>=4&&longest<1.7f&&arts.Overflow==0,"24 s cadence");
            int additional=0;
            for(int j=14;j<=16;j++)if(distinct.Contains(j))additional++;
            Note($"strings={t.Chains} connections={t.Links} longest={t.LongestChain} breaks={t.Breathers} minimum break={t.ShortestBreak:F3} new={additional} idle={idle:F3}");
            Check(t.Links>=2&&t.LongestChain<=3&&t.ShortestBreak>.32f&&t.Breathers>=2&&illegal==0&&doubled==0,"chains and breaks");
            yield return Shot("00-duel");
            if(mode=="pressure")
            {
                FinishTake();
                pawn.SetPracticeProtection(this,false);
                yield break;
            }
        }
        float expected=t.Health.Health;
        var destinations=new (string name,Vector3 spot,float tolerance,float budget)[]
        {
            ("west",new(-17,.3f,-22),4.6f,27),
            ("crest",new(-1.3f,2.5f,-22),3.47f,24),
            ("east",new(15,.33f,-22),4.51f,27),
            ("tea",new(28,.25f,-24),3.31f,22),
            ("lane",new(29,.21f,6),4.65f,34),
            ("square",new(41,.11f,24),4.41f,32),
            ("north",new(17,.15f,53),5.3f,33),
            ("cross",new(-14,.13f,53),4.1f,42)
        };
        Time.timeScale=1.57f;
        float high=0;
        int step=0;
        foreach(var item in destinations)
        {
            var p=item.spot;
            bool valid=InkboundSpace.Ground(p,out var surface,2.1f);
            Note($"target {item.name} valid={valid} nearest={surface}");
            if(valid)p=surface;
            float angle=Quaternion.LookRotation(Vector3.ProjectOnPlane(last-p,Vector3.up)).eulerAngles.y;
            Move(pawn,p+Vector3.up*.126f,angle,12);
            float began=Time.time,closest=999,inRange=0,period=0;
            bool reached=false,opportunity=false;
            var prev=last;
            int shots=0;
            while(Time.time-began<item.budget)
            {
                Sample(item.name);
                float distance=Vector3.Distance(last,pawn.transform.position-Vector3.up);
                closest=Mathf.Min(closest,distance);
                if((item.name=="crest"||item.name=="east")&&(!boss.IsCasting||t.LastArt!=6))high=Mathf.Max(high,last.y);
                if(distance<item.tolerance)
                {
                    inRange+=Time.deltaTime;
                    reached=true;
                    if(!opportunity)
                    {
                        opportunity=true;
                        if(item.name=="crest")
                        {
                            t.Health.SetHealth(t.Health.maxHealth*.24f);
                            expected=t.Health.Health;
                        }
                        yield return Shot($"{++step:00}-{item.name}");
                    }
                }
                if(item.name=="crest"&&last.x>=-5&&last.x<=3&&t.UltimateTriggered)illegal++;
                if(item.name=="square"&&reached)
                {
                    if(boss.IsCasting&&t.LastArt==9&&shots<3)
                    {
                        if(shots==0){period=Time.time-began+2.46f;shots++;}
                        else if(Time.time-began>=period)
                        {
                            yield return Shot($"fan-{shots++}");
                            period=Time.time-began+2.29f;
                        }
                    }
                    if(giants>0&&!boss.IsCasting||inRange>16.4f)break;
                    yield return null;
                    continue;
                }
                if(inRange>(item.name=="crest"?3.1f:item.name=="tea"?4.7f:1.18f))break;
                if(Time.time-began>=period)
                {
                    if(Vector3.Distance(prev,last)<.18f&&!boss.IsCasting&&period>0&&shots++<3)
                    {
                        Note($"no progress {item.name} at={last} player={pawn.transform.position} step={t.CourseCorrections} partial={t.IncompletePaths}");
                        yield return Shot($"stuck-{item.name}-{shots}");
                    }
                    period+=2.1f;prev=last;
                }
                if(StoryDialogue.Active)yield return Tap(UnityEngine.InputSystem.Key.Enter);
                else yield return null;
            }
            Check(reached&&Mathf.Approximately(t.Health.Health,expected)&&t.FightStarted,$"reach {item.name} min={closest:F2} time={Time.time-began:F2} last={last} hp={t.Health.Health} upper={high:F2} corrections={t.CourseCorrections} partial={t.IncompletePaths}");
            if(!reached)yield return Shot("fail-"+item.name);
        }
        Time.timeScale=1;
        Check(illegal==0&&escaped==0&&physical==0&&high>1.8f,$"clearance illegal={illegal} airborne={escaped} wall={physical} crest={high:F2}");
        Check(giants==1&&t.LastFanRadius>=6.43f,$"fan once with exits, r={t.LastFanRadius}, count={giants}");
        Note($"travelling attacks={casts} unique={distinct.Count} adjacent repeats={doubled} hits={arts.Receipts}/{arts.Tests} contactsThroughPaint={arts.ThroughPaint}");
        t.Health.TakeDamage(expected,boss.transform.position);
        yield return null;
        Check(t.Finale.Awakened&&!boss.IsCasting&&!t.Finale.Playing,"5% cancels town AI action");
        yield return Pickup();
        int before=t.Casts;
        yield return new WaitForSeconds(6.1f);
        Check(t.Casts-before<3&&t.Finale.Awakened&&!t.Finale.Playing,"limited pressure after awakening");
        P.SetPracticeProtection(this,false);
    }
}
#endif
