#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Exact cast and start position for repeatability. Player control, dodge cost, hit and invulnerability
// all come from the normal bindings. Do not use test protection, scripted moves or change hit windows.
public sealed partial class FinalChapterProbe
{
    IEnumerator Evasion()
    {
        yield return PrepareTown(false);
        var site=Town;var b=site.elder;var hero=P;
        var agent=site.agent;
        var art=b.TownArts;var actor=b.transform;
        var controller=Controller;
        var stamina=hero.GetComponent<PlayerStamina>();
        var origin=new Vector3(41,.1f,21);
        Move(hero,origin,0,8);
        site.BeginFight();b.CancelCast();site.enabled=false;
        agent.isStopped=true;
        yield return new WaitForSeconds(.236f);
        yield return Until(()=>!StoryDialogue.Active&&FreeToUse,25,"battle input",true);
        var key=Binding(GameAction.Roll);
        Note($"roll key={key} travel={controller.rollDistance} duration={controller.rollDuration} protection={controller.rollInvulnerabilityStart:F3}-{controller.rollInvulnerabilityEnd:F3}");
        int rolls=0,hits=0,caseIndex=0;
        float start=0,first=-1;
        void Rolled()
        {
            rolls++;
            Check(hero.TryGetComponent<PlayerVisualAnimator>(out var visual)&&visual.isActiveAndEnabled,
                $"roll {caseIndex} has an active animation driver");
            Note($"roll {caseIndex} began {Time.time-start:F3}");
        }
        void Received(float damage){hits++;if(first<0)first=Time.time-start;Note($"damage {caseIndex} {damage} at {Time.time-start:F3}");}
        hero.OnDamaged+=Received;
        controller.OnRollStarted+=Rolled;
        int cap=Application.targetFrameRate;
        BeginTake();
        (int art,float d,Key dir,float at,int rate)[] shortCases={
            (14,2.49f,Key.None,0,60),(14,2.49f,Key.S,.301f,60),
            (15,3.59f,Key.None,0,60),(15,3.59f,Key.D,.297f,60),
            (16,1.96f,Key.None,0,60),(16,1.96f,Key.S,.38f,60),
            (14,2.49f,Key.W,.363f,30),(15,3.59f,Key.W,.424f,120),
            (16,1.96f,Key.W,.492f,60)
        };
        foreach(var test in mode=="shortEvade"?shortCases:new (int art,float d,Key dir,float at,int rate)[]{
            (5,7.8f,Key.None,0,60),(5,7.8f,Key.W,.905f,60),(5,7.8f,Key.W,.905f,30),
            (5,7.8f,Key.W,.905f,120),(5,7.8f,Key.D,.694f,60),
            (10,4.58f,Key.D,.437f,60),(0,7.8f,Key.D,.49f,60),(4,7.8f,Key.D,1.94f,60),
            (6,7.8f,Key.D,.93f,60),(9,10,Key.S,1.63f,60)})
        {
            Application.targetFrameRate=test.rate;
            b.CancelCast();
            Press();Move(hero,origin,0,8);
            var dest=origin+Vector3.forward*test.d;
            agent.Warp(dest);
            actor.SetPositionAndRotation(dest,Quaternion.Euler(0,180,0));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.863f);
            yield return Until(()=>FreeToUse,3,"player actionable",true);
            hero.HealFull();stamina.Refill();
            first=-1;int oldHits=hits,oldRolls=rolls,checks=art.Tests;
            int seen=checks,frames=0;float trace=0,evadeClock=-1,recovery=0,wide=0;
            var eye=Camera.main;
            bool iframe=false;
            var ray=actor.forward;float swing=0;
            float marker=test.art==9?.68f:test.at;
            Note($"case {caseIndex} attack={test.art} fps={test.rate} at={hero.transform.position} dir={test.dir}");
            Check(b.CastEncounterSkill(test.art,false),"dispatch "+test.art);
            start=Time.time;
            bool release=false,pressed=false;
            while(b.IsCasting&&Time.time-start<13)
            {
                float elapsed=Time.time-start;
                if(test.dir!=Key.None&&!pressed&&elapsed>=test.at)
                {
                    Press(test.dir,key);pressed=true;release=true;
                }
                else if(release){Press();release=false;}
                if(art.Tests>seen)
                {
                    seen=art.Tests;
                    iframe|=controller.DodgeInvulnerable;
                    Note($"contact at {elapsed:F3} iframe={controller.DodgeInvulnerable} {controller.RollNormalizedTime:F3} received={hits-oldHits}");
                }
                if(controller.DodgeInvulnerable&&evadeClock<0)evadeClock=elapsed;
                if(art.CanBePunished)recovery+=Time.deltaTime;
                if(elapsed>.5f)swing=Mathf.Max(swing,Vector3.Angle(ray,actor.forward));else ray=actor.forward;
                wide=Mathf.Max(wide,eye.fieldOfView);
                if(elapsed>marker)
                {
                    if(test.art==9||test.rate==60)
                        yield return Shot($"evade-{caseIndex:00}-{marker:0.00}");
                    marker+=test.art==9?.51f:.397f;
                }
                frames++;trace+=Time.deltaTime;yield return null;
            }
            Press();yield return new WaitForSeconds(.72f);
            float distance=Vector3.ProjectOnPlane(hero.transform.position-origin,Vector3.up).magnitude;
            bool end=!b.IsCasting&&!controller.IsRolling&&!controller.DodgeInvulnerable&&Time.timeScale==1;
            Note($"result {caseIndex} fps={frames/Mathf.Max(trace,.001f):F1} attempts={art.Tests-checks} first={first:F3} protectedAt={evadeClock:F3} punish={recovery:F3} drift={swing:F2} wide={wide:F1}");
            if(test.dir==Key.None)Check(hits-oldHits==1&&first>InkboundBrushArts.Library[test.art].lead-.03f,
                "control takes exactly one hit after wind-up");
            else
            {
                bool clear=distance>2.2f;
                if(test.art>=14&&test.dir==Key.W)
                {
                    // The cast starts within one roll. The elder has a solid body.
                    // Require forward travel up to his capsule and verify no pass-through.
                    var travel=Vector3.ProjectOnPlane(hero.transform.position-origin,Vector3.up);
                    var gap=Vector3.ProjectOnPlane(actor.position-hero.transform.position,Vector3.up);
                    clear=travel.z>.56f&&gap.z>0&&gap.magnitude>.43f&&gap.magnitude<1.67f&&Mathf.Abs(travel.x)<.43f;
                    Note($"forward into occupied space {travel} remaining {gap}");
                }
                Check(end&&hits==oldHits&&rolls-oldRolls==1&&evadeClock>0&&clear,
                    $"dodge {caseIndex} rolls={rolls-oldRolls} receipts={hits-oldHits} displacement={distance:F2} hp={hero.Health}");
                if(test.dir==Key.W)Check(iframe&&art.Tests>checks,"swept contact consumed during invulnerability");
                if(test.art is 5 or 10 or 14 or 15 or 16)Check(swing<1&&recovery>.125f,"direction locked and recovery");
                if(test.art==9)Check(!CalligraphyInkAvatarUltimate.StreetGiant&&wide>65&&eye.fieldOfView<61,"giant framed and restored");
            }
            caseIndex++;
        }
        hero.OnDamaged-=Received;
        controller.OnRollStarted-=Rolled;
        Application.targetFrameRate=cap;
        FinishTake();
        Move(hero,new Vector3(26.48f,.235f,-25.94f),0,8);
        yield return new WaitForSeconds(1.2f);
        yield return Shot("tea-player");
        Check(Vector3.Distance(Camera.main.transform.position,hero.transform.position)<4.31f&&
            Camera.main.fieldOfView>63,"shop boom and ceiling");
    }
}
#endif
