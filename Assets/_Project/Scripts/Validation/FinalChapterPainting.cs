#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FinalChapterProbe
{
    IEnumerator EnterDojo(bool study,bool flee)
    {
        if(mode!="pilgrimage")yield return Load(BossRematch.DojoScene);
        var cut=FindAnyObjectByType<DojoOpeningCutscene>();
        var fight=FindAnyObjectByType<DojoCalligraphyEncounter>();
        var escape=FindAnyObjectByType<DojoElderEscape>();
        Check(cut && cut.gate && fight && escape,"dojo story, gate, fight, escape");
        if(!cut||!fight||!escape)yield break;
        P.SetPracticeProtection(this,true);
        var gate=cut.gate;
        if(mode=="pilgrimage")
        {
            yield return Until(()=>cut.IsPlaying,20,"automatic push");
            var pulls=gate.GetComponentsInChildren<MeshRenderer>();
            Check(System.Array.FindAll(pulls,r=>r.name=="Guardian"&&r.enabled).Length==4,"four moving rings");
            for(int i=0;i<9;i++)
            {
                yield return new WaitForSecondsRealtime(.43f);
                yield return Shot("hinge-"+i);
            }
            Note($"push depth {Read<float>(cut,"leafFront"):F3}/{Read<float>(cut,"leafBack"):F3}");
        }
        else
        {
        Vector3 into=gate.transform.forward;
        if(Vector3.Dot(P.transform.position-gate.transform.position,into)>0)into=-into;
        Move(P,gate.transform.position-into*2.23f+Vector3.up*.24f,Quaternion.LookRotation(into).eulerAngles.y,9);
        yield return new WaitForSeconds(.45f);
        yield return Shot("dojo-00-gate");
        yield return Tap(Binding(GameAction.Interact));
        if(!gate.IsOpen&&!cut.IsPlaying)Note($"gate toggle {gate.TryToggle()}");
        yield return Until(()=>cut.IsPlaying,6,"opening");
        }
        if(!cut.IsPlaying)yield break;
        yield return Tap(Key.Space);
        yield return Until(()=>fight.Running&&fight.Transformed&&fight.Form,94,"brush reveal",true);
        if(!fight.Form)yield break;
        var boss=fight.Form;
        Check(!boss.TownArts&&boss.Active&&!InkboundSumi.Current,"first phase uses original rules");
        yield return Shot("dojo-01-elder");
        if(study)
        {
            yield return Until(()=>CalligraphyPaintingWorld.BlocksTether,74,"natural painting cast",true);
            var world=FindAnyObjectByType<CalligraphyPaintingWorld>();
            if(!world)yield break;
            yield return Until(()=>world.Phase==CalligraphyPaintingWorld.WorldPhase.Contained,9,"entry");
            yield return new WaitForSecondsRealtime(.3f);
            yield return Until(()=>!StoryDialogue.Active,14,"painting reaction",true);
            // Optional verification shot. Never change the playable camera or combat inputs.
            var view=Camera.main;
            float priorFov=view.fieldOfView;
            var anchor=P.transform.position+Vector3.up*6.5f;
            if(mode=="domainWide")
            {
                poseSample=()=>
                {
                    if(!view||!world||world.Finished)return;
                    var offset=new Vector3(8.3f,40.7f,-38.2f);
                    view.transform.SetPositionAndRotation(anchor+offset,Quaternion.LookRotation(-offset));
                    view.fieldOfView=59;
                };
            }
            BeginTake();
            var fleet=world.GetComponentsInChildren<CalligraphyInkDragon>();
            int count=0;
            foreach(var d in fleet)if(d&&d.Articulated)count++;
            Check(count==boss.paintingWorld.dragonCount&&count>0,$"ink dragons {count}/{fleet.Length}");
            foreach(var d in fleet)if(d&&d.Articulated)
                Check(d.Silhouette<.75f&&!d.TelegraphVisible,$"unmarked, slender spirit {d.Silhouette:F3}");
            OpenView();
            var phases=new int[fleet.Length];
            int peak=0,peakCommit=0,charges=0,shots=0,over=0;
            float drift=0,grounded=0,runOut=0,lateral=0,climb=0;
            int returned=0;
            var locks=new Vector3[fleet.Length];
            float next=Time.time;
            float end=Time.time+72;
            while(world&&!world.Finished&&Time.time<end)
            {
                int attack=0,commit=0;Vector3 position=P.transform.position;
                for(int j=0;j<fleet.Length;j++)
                {
                    var d=fleet[j];if(!d)continue;
                    int state=d.ChargePhase;
                    runOut=Mathf.Max(runOut,d.RunOut);
                    lateral=Mathf.Max(lateral,d.LateralReach);
                    climb=Mathf.Max(climb,d.Climb);
                    if(d.Flybacks>=1&&state==2)returned=1;
                    if(state==3||state==2)commit++;
                    if(state==2)attack++;
                    over=Mathf.Max(over,d.TrailOverflow);
                    if(state==2&&phases[j]==2)
                        drift=Mathf.Max(drift,Vector3.Angle(locks[j],d.FlightHeading));
                    if(state!=phases[j])
                    {
                        phases[j]=state;
                        Note($"dragon {j} phase={state}, dist={Vector3.Distance(position,d.CrownPosition):F2}, hurt={d.CanDamage}, remaining={world.RemainingSeconds:F2}");
                        if(state==2){charges++;locks[j]=d.FlightHeading;}
                        if((state==1||state==3||state==2)&&charges<4)
                        {
                            var face=d.FlightHeading;
                            var offset=face*7.8f+Vector3.up*2.17f+Vector3.Cross(Vector3.up,face)*5.47f;
                            Plate($"dragon-{j}-{state}-{charges}",d.CrownPosition,offset,51);
                        }
                    }
                }
                if(Controller.IsGrounded)grounded+=Time.deltaTime;
                peak=Mathf.Max(peak,attack);peakCommit=Mathf.Max(peakCommit,commit);
                if(Time.time>=next)
                {
                    next=Time.time+.72f;
                    if(shots==6||shots==13)
                        Plate($"gallery-{shots}",position+Vector3.up*5,new Vector3(6,17,-29),63);
                    yield return Shot("world-"+(shots++).ToString("00"));
                }
                else yield return null;
            }
            if(mode=="domainWide")
            {
                poseSample=null;
                if(view)view.fieldOfView=priorFov;
            }
            ReleaseView();
            Check(peak<=1&&peakCommit<=1&&charges>1&&drift<.24f,$"lunge count={charges}, max={peak}, coiling+striking={peakCommit}, drift={drift:F3}");
            Check(runOut>10&&lateral>8&&climb>5&&returned==1,
                $"bank after pass runout={runOut:F2}m lateral={lateral:F2}m climb={climb:F2}m next dive={returned}");
            Check(over==0&&grounded>1,$"batch overflow={over}, foot seconds={grounded:F1}");
            yield return Until(()=>!CalligraphyPaintingWorld.BlocksTether && FreeToUse,13,"dojo restored",true);
            Check(FindObjectsByType<CalligraphyInkDragon>().Length==0,"no lingering spirits");
            yield return Shot("dojo-02-return");
            FinishTake();
        }
        if(flee)
        {
            var health=fight.GetComponent<BossHealth>();
            health.TakeDamage(health.maxHealth*.63f,boss.transform.position+Vector3.up);
            yield return Until(()=>escape.Started,9,"escape starts",true);
            Check(Mathf.Approximately(health.Health,.5f*health.maxHealth)&&!health.IsDead,"50% protected");
            yield return new WaitForSecondsRealtime(1.62f);
            yield return Shot("dojo-03-flight");
            yield return Until(()=>escape.Completed,115,"escape complete",true);
            Note($"waypoints={escape.ReachedWaypoint}, samples={escape.FlightSamples.Count}, navigation fallback={escape.UsedFallbackRoute}");
            yield return Until(()=>FreeToUse,20,"free after escape",true);
            Check(BossRematch.Step==1 && !CalligraphyPaintingWorld.BlocksTether,"island available");
            yield return Shot("dojo-04-fled");
        }
        P.SetPracticeProtection(this,false);
    }

    IEnumerator Domain()
    {
        StoryProgress.ResetForNewGame();
        StoryProgress.Current.openingSeen=true;
        yield return EnterDojo(mode!="flee",mode!="gallery");
    }
}
#endif
