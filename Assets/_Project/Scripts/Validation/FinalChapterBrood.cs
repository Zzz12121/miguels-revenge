#if UNITY_EDITOR || FINAL_CHAPTER_CHECKS
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FinalChapterProbe
{
    IEnumerator Brood()
    {
        StoryProgress.ResetForNewGame();
        StoryProgress.Current.openingSeen=true;
        yield return Island();
        if(!ForestInkboundPortal.Current)yield break;
        Check(BossRematch.CentipedeWins==1&&BossRematch.Step==2,"one centipede win");
        yield return Pickup();
        Check(Stock==1,"earned scroll");
    }

    // Use the existing protected-player setup and top up focus to isolate boss
    // transitions. No writes to health, boss state, damage, cooldowns or position.
    IEnumerator FightCentipede(SkeletonCentipedeBossAI boss,BossHealth hp,Vector3 center)
    {
        var arts=P.GetComponent<PlayerInkArts>();
        yield return Until(()=>boss.FightActive&&FreeToUse,27,"centipede engages",true);
        var clones=new HashSet<BossHealth>();
        float end=Time.realtimeSinceStartup+184;
        float peak=0,lastScan=0,nextReport=0;
        int hit=arts.Connects,finished=arts.Finishes,steps=0;
        bool captured=false,awaitedSummons=false;
        while(boss&&!hp.IsDead&&Time.realtimeSinceStartup<end)
        {
            float now=Time.realtimeSinceStartup;
            // A sequence of staggers can kill the main body before its AI has a
            // decision frame. Stop attacking on the crossing and let it summon.
            if(!awaitedSummons&&hp.Health<=hp.maxHealth*boss.phase3Threshold)
            {
                awaitedSummons=true;
                Press();
                yield return Until(()=>boss.InPhase3,28,"phase three after stagger",true);
                continue;
            }
            if(now-lastScan>.25f)
            {
                foreach(var b in FindObjectsByType<SkeletonCentipedeBossAI>())
                    if(b.IsClone)clones.Add(b.GetComponent<BossHealth>());
                lastScan=now;
            }
            if(now>nextReport)
            {
                Note($"island combat {boss.CurrentAction} hp={hp.Health}/{hp.maxHealth} shield={hp.Invulnerable}/{hp.Untouchable} clones={clones.Count(h=>h&&!h.IsDead)} position={P.transform.position}");
                nextReport=now+4;
            }
            var target=clones.Where(c=>c&&!c.IsDead&&!c.Invulnerable&&!c.Untouchable)
                .OrderBy(c=>(c.transform.position-P.transform.position).sqrMagnitude).FirstOrDefault();
            if(!target&&!hp.Invulnerable&&!hp.Untouchable)target=hp;
            if(!target||!FreeToUse||arts.Playing)
            {
                Press();
                yield return null;
                continue;
            }
            var delta=Vector3.ProjectOnPlane(target.transform.position-P.transform.position,Vector3.up);
            if(delta.sqrMagnitude>.01f)
            {
                Field(Orbit,"yaw",Quaternion.LookRotation(delta).eulerAngles.y);
                Orbit.SnapToTarget();
            }
            if(!captured&&clones.Count>0){captured=true;yield return Shot("clone-fight");}
            if(delta.magnitude>4.57f&&(P.transform.position-center).magnitude<21)
            {
                Press(Key.W);
                yield return null;
                continue;
            }
            Press();
            if(!target)continue;
            var order=target==hp&&boss.Stunned&&arts.Remaining(PlayerInkArts.Form.Cascade)<=0?GameAction.Skill4:
                arts.Remaining(PlayerInkArts.Form.Lotus)<=0?GameAction.Skill3:GameAction.Skill2;
            if(order==GameAction.Skill2&&arts.Remaining(PlayerInkArts.Form.Dash)>0)
            {
                yield return null;continue;
            }
            SkillGauge.Fill();
            var before=hp.Health;
            yield return Tap(Binding(order));
            if(!arts.Playing){yield return new WaitForSecondsRealtime(.12f);continue;}
            if(steps++<3)yield return Shot("strike-"+steps);
            bool follow=false;
            while(arts.Playing&&Time.realtimeSinceStartup<end)
            {
                if(arts.Returning&&!follow){Press(Binding(GameAction.Skill2));follow=true;}
                else Press();
                yield return null;
            }
            Press();
            peak=Mathf.Max(peak,before-hp.Health);
            Note($"actual cast {order} body={before-hp.Health:F2} remaining={hp.Health:F2} contacts={arts.Connects-hit}");
            yield return new WaitForSecondsRealtime(.12f);
        }
        Press();
        Check(peak>.01f&&peak<=SkillDamageCap.MaxFraction*hp.maxHealth+.02f,$"largest single-cast health loss {peak:F2} of {hp.maxHealth}");
        Check(clones.Count>=2&&clones.All(c=>!c||c.IsDead),$"all {clones.Count} clones defeated");
        Check(hp.IsDead&&arts.Connects>hit,$"defeat from inputs, {steps} casts, {arts.Finishes-finished} recoveries");
    }
}
#endif
