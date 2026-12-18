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
            var playerMesh=P.GetComponent<MeshFilter>();
            if(playerMesh && playerMesh.sharedMesh)
                Check(!Array.Exists(world.GetComponentsInChildren<MeshFilter>(true),m=>m.sharedMesh==playerMesh.sharedMesh),
                    "painting does not copy the player capsule as ground");
            yield return Until(()=>world.Phase==CalligraphyPaintingWorld.WorldPhase.Contained,9,"entry");
            yield return new WaitForSecondsRealtime(.3f);
            Check(!world.transform.Find("Original ground visible below the transparent support"),
                "no outside terrain copied into the painting");
            for(int i=0;i<6;i++)
            {
                var sheet=world.transform.Find("Unfolding paper face "+i);
                Check(sheet&&sheet.TryGetComponent<Renderer>(out var panel)&&panel.enabled&&!panel.forceRenderingOff
                    &&panel.gameObject.activeInHierarchy&&panel.sharedMaterial&&sheet.localScale.x>=world.radius*1.99f
                    &&(i>=2||sheet.localScale.y>=world.radius*1.99f),
                    $"painting sheet {i} covers its side");
            }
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
            {
                Check(d.Silhouette<.75f&&!d.TelegraphVisible,$"unmarked, slender spirit {d.Silhouette:F3}");
                var skin=d.GetComponentInChildren<SkinnedMeshRenderer>();
                var ink=skin?skin.sharedMaterial:null;
                Check(ink&&ink.GetVector(InkCraft.Sight).w==0&&ink.GetColor(InkCraft.Body).maxColorComponent<.6f,
                    "painting dragon uses dark ink without the hero cutout");
            }
            OpenView();
            var previous=new Vector3[fleet.Length];
            var crossings=new int[fleet.Length];
            var crossedAt=new float[fleet.Length];
            var origins=new Vector3[fleet.Length];
            var headings=new Vector3[fleet.Length];
            int peak=0,passes=0,shots=0,over=0;
            float grounded=0,runOut=0,minSpeed=float.PositiveInfinity;
            bool returned=false;
            float next=Time.time,lastSample=Time.time;
            float end=Time.time+72;
            while(world&&!world.Finished&&Time.time<end)
            {
                int close=0;
                Vector3 position=P.transform.position;
                float dt=Time.time-lastSample;
                for(int j=0;j<fleet.Length;j++)
                {
                    var d=fleet[j];if(!d)continue;
                    if(d.Passing)close++;
                    if(dt>.0001f && dt<.2f)
                        minSpeed=Mathf.Min(minSpeed,Vector3.Distance(previous[j],d.CrownPosition)/dt);
                    previous[j]=d.CrownPosition;
                    over=Mathf.Max(over,d.TrailOverflow);
                    if(d.PassCount>crossings[j])
                    {
                        crossings[j]=d.PassCount;
                        returned|=d.PassCount>1;
                        crossedAt[j]=Time.time;
                        origins[j]=d.CrownPosition;
                        headings[j]=d.FlightHeading;
                        passes++;
                        Note($"dragon {j} pass={d.PassCount}, dist={Vector3.Distance(position,d.CrownPosition):F2}, hurt={d.CanDamage}, remaining={world.RemainingSeconds:F2}");
                        if(passes<=3)
                        {
                            var face=d.FlightHeading;
                            var offset=face*7.8f+Vector3.up*2.17f+Vector3.Cross(Vector3.up,face)*5.47f;
                            Plate($"dragon-{j}-pass-{passes}",d.CrownPosition,offset,51);
                        }
                    }
                    else if(crossings[j]>0 && Time.time-crossedAt[j]<1)
                        runOut=Mathf.Max(runOut,Vector3.Dot(d.CrownPosition-origins[j],headings[j]));
                }
                lastSample=Time.time;
                if(Controller.IsGrounded)grounded+=Time.deltaTime;
                peak=Mathf.Max(peak,close);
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
            Check(peak==1 && passes>1 && returned,$"swimming passes={passes}, simultaneous={peak}, returning={returned}");
            Check(minSpeed>1 && minSpeed<float.PositiveInfinity && runOut>9,
                $"continuous swimming min speed={minSpeed:F2}m/s forward travel={runOut:F2}m");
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
