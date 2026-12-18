#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Only compiled by Docs/Validation/FinalChapterBuild.cs with the QA flag. Real game cameras and combat.
[DefaultExecutionOrder(31000)]
public sealed partial class FinalChapterProbe : MonoBehaviour
{
    const BindingFlags InstanceField=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    public static string SaveDirectory
    {
        get
        {
            string path=Path.GetFullPath(Path.Combine(Arg("-evidence","output/final-update/qa"),"saves"));
            Directory.CreateDirectory(path);
            return path;
        }
    }
    public static bool Isolated
    {
        get
        {
#if UNITY_EDITOR
            return !string.IsNullOrEmpty(UnityEditor.SessionState.GetString("ChapterQA.mode",""));
#else
            return true;
#endif
        }
    }
    static string Arg(string key,string fallback="")
    {
#if UNITY_EDITOR
        string field=key=="-chapterProbe"?"mode":key=="-evidence"?"folder":key.Substring(1);
        return UnityEditor.SessionState.GetString("ChapterQA."+field,fallback);
#else
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,key);
        return i>=0&&i+1<args.Length?args[i+1]:fallback;
#endif
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartProbe()
    {
        if(Arg("-chapterProbe")=="") return;
        var go=new GameObject("Isolated final chapter validation");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<FinalChapterProbe>();
    }
    string folder,mode;
    float stopAt;
    int errors;
    InputSettings priorSettings;
    InputSettings.BackgroundBehavior priorFocus;
#if UNITY_EDITOR
    InputSettings.EditorInputBehaviorInPlayMode priorEditorBehavior;
#endif
    Keyboard kb;
    Mouse mouse;
    KeyboardState desired;
    MouseState pointer;
    void DriveInput()
    {
        if (InputState.currentUpdateType!=InputUpdateType.Dynamic || kb==null || !kb.added) return;
        kb.MakeCurrent();mouse.MakeCurrent();
        InputState.Change(kb,desired);
        InputState.Change(mouse,pointer);
    }
    void OnDestroy()
    {
        ResetProbeInput();
        FinishTake();
        EndRenderCheck();
#if UNITY_EDITOR
        EndCoverage();
#endif
        InputSystem.onAfterUpdate-=DriveInput;
        Application.logMessageReceived-=Error;
    }
    static PlayerHealth P=>PlayerHealth.Find();
    static InkboundTownEncounter Town=>Object.FindAnyObjectByType<InkboundTownEncounter>();
    static string Scene=>SceneManager.GetActiveScene().name;
    static ThirdPersonCamera Orbit=>Camera.main.GetComponent<ThirdPersonCamera>();
    void Note(string value)
    {
        string line=$"{Time.realtimeSinceStartup:F2} {Scene} {value}";
        File.AppendAllText(Path.Combine(folder,"probe.txt"),line+"\n");
        Debug.Log("[ChapterQA] "+line);
    }
    void Error(string msg,string stack,LogType type)
    {
        if(type!=LogType.Error&&type!=LogType.Exception&&type!=LogType.Assert)return;
#if UNITY_EDITOR
        if(stack.Contains("UnityEditor.Search.SearchDatabase"))
        {
            File.AppendAllText(Path.Combine(folder,"editor-indexer.txt"),msg+"\n"+stack+"\n");
            return;
        }
#endif
        errors++;
        if(errors<30)File.AppendAllText(Path.Combine(folder,"errors.txt"),msg+"\n"+stack+"\n");
    }
    void Update()
    {
        if(Time.realtimeSinceStartup>stopAt&&stopAt>0){Note("WATCHDOG timeout");Stop(2);stopAt=0;}
    }
    static void Field(object obj,string name,object value)=>obj.GetType().GetField(name,InstanceField)?.SetValue(obj,value);
    static T Read<T>(object obj,string name)=>(T)obj.GetType().GetField(name,InstanceField).GetValue(obj);
    IEnumerator Start()
    {
        mode=Arg("-chapterProbe");
#if UNITY_EDITOR
        coverageRequested=Arg("-coverage")=="1";
#endif
        folder=Path.GetFullPath(Arg("-evidence","output/final-update/"+mode));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"probe.txt"),"");
        File.WriteAllText(Path.Combine(folder,"errors.txt"),"");
        Application.logMessageReceived+=Error;
        Application.runInBackground=true;
        StartRenderCheck();
        AudioListener.volume=0f;
        stopAt=Time.realtimeSinceStartup+float.Parse(Arg("-watchdog","350"));
        SaveSystem.ActiveSlot=-1;
        priorSettings=InputSystem.settings;
        var settings=priorSettings;
        priorFocus=settings.backgroundBehavior;
        settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        priorEditorBehavior=settings.editorInputBehaviorInPlayMode;
        settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        kb=InputSystem.AddDevice<Keyboard>(); mouse=InputSystem.AddDevice<Mouse>();
        kb.MakeCurrent();mouse.MakeCurrent();
        pointer=new MouseState {position=new Vector2(Screen.width*.5f,Screen.height*.5f)};
        InputSystem.onAfterUpdate+=DriveInput;
        yield return null;
        yield return new WaitForSecondsRealtime(.6f);
        Note($"{mode} {Screen.width}x{Screen.height} {Application.unityVersion} {SystemInfo.processorType} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {QualitySettings.names[QualitySettings.GetQualityLevel()]} {QualitySettings.vSyncCount} vSync cap {Application.targetFrameRate} {(Application.isEditor?"editor":Application.isBatchMode?"batch":"player")}");
        if(mode=="baseline"||mode=="village")
        {
            yield return Shot("00-menu");
            yield return Load(VillageReturn.VillageScene);
            yield return Shot("01-village");
            yield return Bench("village",120);
        }
        if(mode=="baseline"||mode=="island")yield return Island();
        if(mode=="baseline"||mode=="town"||mode=="skills"||mode=="ending")
        {
            yield return Load(InkboundTownJourney.Scene);
            var t=Town;
            if(mode=="baseline"||mode=="town")
            {
                Audit();
                yield return Views();
                yield return Bench("street",240);
            }
            if(mode=="baseline"||mode=="skills")yield return FirstSkill();
            if(mode=="baseline"||mode=="ending"||mode=="town")yield return Combat(mode!="town");
        }
        var extra=new List<IEnumerator>();
        MoreChecks(extra);
        foreach(var test in extra)yield return test;
        FinishTake();
        if(monitor)Check(failedReads==0&&pendingMax<128,$"GPU markers={sent}, max pending={pendingMax}, failed markers={failedReads}");
        Note($"DONE collectedErrors={errors} timeScale={Time.timeScale} slot={SaveSystem.ActiveSlot}");
        yield return new WaitForSecondsRealtime(.5f);
        Application.logMessageReceived-=Error;
        Stop(errors>0?1:0);
    }

    void ResetProbeInput()
    {
        if(!priorSettings)return;
        InputSystem.onAfterUpdate-=DriveInput;
        if(kb!=null&&kb.added)InputSystem.RemoveDevice(kb);
        if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
        priorSettings.backgroundBehavior=priorFocus;
#if UNITY_EDITOR
        priorSettings.editorInputBehaviorInPlayMode=priorEditorBehavior;
#endif
        priorSettings=null;
    }
    void Stop(int code)
    {
        ResetProbeInput();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit(code);
#endif
    }
    partial void MoreChecks(List<IEnumerator> extra);
    IEnumerator Load(string name)
    {
        Note("loading "+name);
        Time.timeScale=1;SaveSystem.ActiveSlot=-1;
        yield return SceneManager.LoadSceneAsync(name);
        yield return null;
        yield return new WaitForSecondsRealtime(1.2f);
        if(StoryDialogue.Active) yield return Until(()=>!StoryDialogue.Active,18,"scene opening",true);
        var p=P;
        Note($"loaded pos={p?.transform.position}, spawn={(p&&p.respawnPoint?p.respawnPoint.name:"scene start")}, camera={Camera.main?.name} fov={Camera.main?.fieldOfView} playerCount={FindObjectsByType<PlayerHealth>().Length} managerCount={FindObjectsByType<GameManager>().Length} time={Time.timeScale}");
    }
    void Press(params Key[] keys)
    {
        kb.MakeCurrent();
        desired=new KeyboardState(keys);
    }
    IEnumerator Tap(Key key)
    {
        Press(key);yield return null;Press();yield return null;
    }
    IEnumerator Until(Func<bool> done,float timeout,string label,bool dialogue=false)
    {
        // Offline capture advances by one simulated frame regardless of GPU readback or JPEG cost.
        // Keep the realtime watchdog in Update as an independent guard against a stalled run.
        int step=take!=null?Time.captureFramerate:0;
        int last=Time.frameCount+Mathf.CeilToInt(timeout*step);
        float until=Time.realtimeSinceStartup+timeout;
        while(!done()&&(step>0?Time.frameCount<last:Time.realtimeSinceStartup<until))
        {
            if(dialogue&&StoryDialogue.Active){yield return Tap(Key.Enter);yield return new WaitForSecondsRealtime(.24f);}
            else yield return null;
        }
        if(done()) Note("OK "+label);
        else { Note("TIMEOUT "+label); errors++; }
    }
    void Move(PlayerHealth p,Vector3 pos,float yaw=0,float pitch=12)
    {
        var cc=p.GetComponent<CharacterController>();bool enabled=cc.enabled;
        pos.y+=p.transform.position.y-p.FeetY;
        cc.enabled=false;p.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
        p.GetComponent<ThirdPersonController>().ResetMotion();
        cc.enabled=enabled;Physics.SyncTransforms();
        if(Orbit){Field(Orbit,"yaw",yaw);Field(Orbit,"pitch",pitch);Orbit.SnapToTarget();}
    }
    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var tex=ReadFrame();
        if(tex){File.WriteAllBytes(Path.Combine(folder,name+".jpg"),tex.EncodeToJPG(94));Destroy(tex);}
#if UNITY_EDITOR
        CaptureCoverage(name);
#endif
        Note($"frame {name}, player={P?.transform.position}, camera={Camera.main?.transform.position}, fov={Camera.main?.fieldOfView}");
    }
    IEnumerator Island()
    {
        if(mode!="pilgrimage")
        {
            StoryProgress.Current.cycleStep=1;
            yield return Load(BossRematch.IslandScene);
        }
        else Check(Scene==BossRematch.IslandScene&&StoryProgress.Current.cycleStep==1,"actual path retains chapter");
        var boss=FindObjectsByType<SkeletonCentipedeBossAI>().First(b=>!b.IsClone);
        var hp=boss.GetComponent<BossHealth>();
        Vector3 centre=GameObject.Find("ArenaCenter (r=24m)")?.transform.position??boss.transform.position;
        Vector3 pos=centre+Vector3.back*10;
        foreach(var hit in Physics.RaycastAll(pos+Vector3.up*60,Vector3.down,160)) if(hit.collider is TerrainCollider)pos=hit.point+Vector3.up*.1f;
        P.SetPracticeProtection(this,true);
        Move(P,pos,Quaternion.LookRotation(boss.transform.position-pos).eulerAngles.y);
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("02-centipede");
        int kills=0;boss.OnDefeated+=()=>kills++;
        if(mode=="brood")
        {
            yield return FightCentipede(boss,hp,centre);
            if(!hp.IsDead)yield break;
        }
        else hp.SetHealth(0);
        yield return new WaitForSecondsRealtime(1f);
        yield return Shot("03-centipede-death");
        yield return Until(()=>ForestInkboundPortal.Current&&ForestInkboundPortal.Current.State==ForestInkboundPortal.Stage.Ready,38,"portal",true);
        yield return Until(()=>!StoryDialogue.Active,5,"monologue",true);
        Note($"centipede deaths={kills} step={BossRematch.Step} wins={BossRematch.CentipedeWins}");
        if(ForestInkboundPortal.Current)
        {
            var to=ForestInkboundPortal.Current.PortalPosition-P.transform.position;
            Move(P,new Vector3(P.transform.position.x,P.FeetY+.08f,P.transform.position.z),Quaternion.LookRotation(to).eulerAngles.y,14);
            yield return new WaitForSecondsRealtime(.7f);
        }
        yield return Shot("04-portal");
    }
    static string PathOf(Transform x)=>x.parent?PathOf(x.parent)+"/"+x.name:x.name;
    void Audit()
    {
        var t=Town;
        var renderers=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Renderer>(true)).Where(r=>r is MeshRenderer||r is SkinnedMeshRenderer).ToList();
        var echoes=FindObjectsByType<InkboundEcho>(FindObjectsInactive.Include);
        var groups=FindObjectsByType<InkboundPassableGroup>(FindObjectsInactive.Include);
        var lines=new List<string>{"name\tvisible\tlayer\tgroup\techo\tshader\tposition\tsize\tsolidOnObject"};
        foreach(var r in renderers)
            lines.Add($"{PathOf(r.transform)}\t{r.gameObject.activeInHierarchy&&r.enabled}\t{r.gameObject.layer}\t{r.GetComponentInParent<InkboundPassableGroup>(true)?.name}\t{r.GetComponentInParent<InkboundEcho>(true)?.name}\t{r.sharedMaterial?.shader?.name}\t{r.bounds.center}\t{r.bounds.size}\t{r.GetComponents<Collider>().Any(c=>c.enabled&&!c.isTrigger)}");
        File.WriteAllLines(Path.Combine(folder,"renderers.tsv"),lines);
        int marked=renderers.Count(r=>r.GetComponentInParent<InkboundPassableGroup>(true));
        int covered=renderers.Count(r=>r.GetComponentInParent<InkboundPassableGroup>(true)&&r.GetComponentInParent<InkboundEcho>(true));
        Note($"elder={t.elder.transform.position} hp={t.Health.Health}/{t.Health.maxHealth} renderers={renderers.Count}, marked={marked}, withEchoAncestor={covered} groups={groups.Length} echoes={echoes.Length} npcs={FindObjectsByType<NpcRoutine>().Length}");
    }
    IEnumerator Views()
    {
        var p=P;
        Move(p,new Vector3(-40,.16f,-12),0,9);
        yield return new WaitForSecondsRealtime(1.4f);
        yield return Shot("10-player-street");
        var camera=new GameObject("QA fixed comparison").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);camera.enabled=false;
        var shots=new(string name,Vector3 at,Vector3 target)[]{
            ("11-street",new(-44,2.2f,-16),new(-44,1.6f,8)),("12-cloth",new(-43,1.9f,-16),new(-49.4f,1.6f,-11)),
            ("13-veranda",new(17,2.3f,-24),new(28,1.4f,-24)),("14-interior",new(27,1.9f,-24),new(30,1.4f,-27)),
            ("15-river",new(-3.3f,2.8f,-50),new(-1,2.1f,-21)),("16-quay",new(-10.8f,2.5f,-39),new(-12,2,5)),
            ("17-overview",new(-55,40,-45),new(0,1,15)),("18-chess",new(49,2,39),new(54,1.1f,43)),
            ("19-bridge",new(-7,3.2f,-24),new(9,2.5f,-24)),("20-alley",new(-44,2,0),new(-57,1.7f,0)),
            ("21-square",new(29,2.6f,17),new(38,1.8f,34)),
            ("22-waterside",new(-8,1.73f,-52),new(-4,1.23f,-32)),
            ("23-net",new(-14,1.97f,-42),new(-8,-.16f,-39)),
            ("24-landing",new(3.2f,1.79f,-46),new(1.65f,.69f,-27)),
            ("25-moongate",new(49.5f,2.06f,28),new(51,2.12f,37)),
            ("26-crescent",new(-1.7f,.025f,-33),new(-1.23f,1.83f,-19)),
            ("27-pass",new(26.73f,1.935f,-35),new(26.8f,1.54f,4)),
            ("28-lane",new(-32.4f,1.84f,-18),new(-29.9f,2.49f,6)),
            ("29-steps",new(-5.48f,1.44f,-41.7f),new(-10.88f,.34f,-39.6f)),
            ("30-stalls",new(5.75f,2.11f,-46.95f),new(4.11f,1.33f,-50.62f)),
            ("31-alleys",new(-58.77f,2.21f,-15.73f),new(-54.84f,1.4f,-3.77f)),
            ("32-exit",new(-56.47f,2.09f,-3.28f),new(-70.3f,2.85f,6.6f)),
            ("33-rise",new(-44.64f,15.29f,-4.75f),new(-62.64f,1.2f,12.31f)),
            ("34-slope",new(-69.64f,2.12f,-30.75f),new(-30.48f,1.94f,9.34f)),
            ("35-pines",new(70.365f,1.92f,36.314f),new(79.486f,2.13f,69.27f)),
            ("36-settlement",new(-46.29f,22.42f,-6.84f),new(-93.64f,4.34f,13.28f)),
            ("37-passInside",new(27.1f,1.93f,-26.8f),new(30.41f,1.423f,-24.81f)),
            ("38-dusk",new(-36.28f,2.15f,-69.367f),new(-41.6f,2.1f,-79.28f)),
            ("39-southern",new(39.64f,7.86f,-68.31f),new(29.748f,.765f,-93.49f)),
            ("40-rivergate",new(-14,1.84f,-74.15f),new(-14,1.39f,-52)),
            ("41-threshold",new(-14.51f,1.79f,-61.18f),new(-14,3.526f,-52)),
            ("42-couplet",new(-20.122f,1.907f,-55.896f),new(-18.326f,2.568f,-52)),
            ("43-GardenWall",new(-19.212f,2.27f,-60.638f),new(-23.582f,1.41f,-52)),
            ("44-GateReturn",new(-14.317f,2.48f,-41.684f),new(-14.17f,2.338f,-54.6f)),
            ("45-approach",new(-19.724f,5.61f,-65.81f),new(-12.817f,2.66f,-49.292f)),
            ("46-upstream",new(-13.964f,2.487f,-67.82f),new(-3.19f,1.09f,-63.1f)),
            ("47-ferry",new(-14.64f,1.487f,-35.14f),new(-9.827f,1.478f,-40.66f)),
            ("48-bank",new(-14.21f,2.47f,-68.51f),new(-21.377f,2.83f,-79.258f)),
            ("49-shade",new(34.32f,2.478f,-66.72f),new(47.14f,2.54f,-76.828f))};
        var rt=RenderTexture.GetTemporary(1920,1080,24);
        var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        foreach(var s in shots)
        {
            camera.transform.SetPositionAndRotation(s.at,Quaternion.LookRotation(s.target-s.at));
            var previous=RenderTexture.active;
            camera.targetTexture=rt;
            FindAnyObjectByType<InkboundWaterReflection>()?.RefreshFor(camera);
            camera.Render(); RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();
            RenderTexture.active=previous;
            File.WriteAllBytes(Path.Combine(folder,s.name+".jpg"),tex.EncodeToJPG(94));
            yield return null;
        }
        camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(tex);Destroy(camera.gameObject);
        yield return new WaitForSecondsRealtime(.6f);
    }
    IEnumerator Bench(string name,int count)
    {
        int renders=viewsRendered;
        var times=new List<float>(count);
        var timings=new FrameTiming[1];
        var rows=new double[count,7];
        using var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
        using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
        using var main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",1);
        using var render=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Render Thread",1);
        using var tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
        for(int i=0;i<count;i++)
        {
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            times.Add(Time.unscaledDeltaTime*1000);
            if(FrameTimingManager.GetLatestTimings(1,timings)>0){rows[i,0]=timings[0].gpuFrameTime;rows[i,1]=timings[0].cpuFrameTime;}
            rows[i,2]=draws.Valid?draws.LastValue:-1;rows[i,3]=gc.Valid?gc.LastValue:-1;
            rows[i,4]=main.Valid?main.LastValue*.000001:-1;rows[i,5]=render.Valid?render.LastValue*.000001:-1;
            rows[i,6]=tris.Valid?tris.LastValue:-1;
        }
        var output=new List<string>{"frameMs,gpuMs,cpuMs,drawCalls,gcBytes,mainMs,renderMs,tris"};
        for(int i=0;i<count;i++)output.Add(times[i]+","+string.Join(",",Enumerable.Range(0,7).Select(j=>rows[i,j])));
        File.WriteAllLines(Path.Combine(folder,name+".csv"),output);
        if(offscreen)Check(viewsRendered>=renders+count-2,$"{name} renders={viewsRendered-renders}/{count}");
        times.Sort();Note($"{name} mean={times.Average():F3}ms median={times[count/2]:F3} p95={times[(int)(count*.95f)]:F3} fps={1000/times.Average():F1} memory={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}MB");
    }
    IEnumerator FirstSkill()
    {
        var t=Town;var p=t.player;var boss=t.elder;
        p.SetPracticeProtection(this,true);
        t.BeginFight();t.enabled=false;boss.CancelCast();boss.proximityWaveEnabled=false;
        boss.transform.position=new Vector3(-39.8f,.09f,7);t.agent.Warp(boss.transform.position);
        Move(p,new Vector3(-39.8f,.1f,-1),0,3);
        yield return new WaitForSecondsRealtime(.8f);
        yield return Until(()=>!StoryDialogue.Active,7,"town dialogue",true);
        var one=FindObjectsByType<VoidRendSkillDemo>().FirstOrDefault(s=>s.caster==p.transform);
        if(!one){Note("no skill found");t.enabled=true;yield break;}
        Note($"skills retired {InputBindings.Retired(GameAction.Skill2)}/{InputBindings.Retired(GameAction.Skill3)}/{InputBindings.Retired(GameAction.Skill4)}; charge={one.chargeSeconds}, damage={one.voidRendDamage}, dash={one.voidRendDashDamage}, slashCount={one.teleportCount}");
        SkillGauge.Fill();
        if(InputBindings.Retired(GameAction.Skill2))
        {
            foreach(var key in new[]{Key.Digit2,Key.Digit3,Key.Digit4}){yield return Tap(key);Note($"{key} active={one.IsPlaying} gauge={SkillGauge.Value}");}
        }
        float hp=t.Health.Health;
        Press(Key.Digit1);yield return new WaitForSecondsRealtime(1.2f);
        yield return Shot("22-charge");
        Note($"charge={one.ChargeProgress} input={kb.digit1Key.isPressed} active={one.enabled}");
        mouse.MakeCurrent();
        pointer.buttons=1;
        yield return null;pointer.buttons=0;Press();
        yield return new WaitForSecondsRealtime(.5f);
        yield return Shot("23-void");
        yield return Until(()=>!one.IsPlaying,18,"skill1 finish");
        Note($"skill1 hp delta={hp-t.Health.Health},gauge={SkillGauge.Value} remaining={t.Health.Health}");
        Check(Mathf.Abs(hp-t.Health.Health-3700*WeaponSkillBalance.Sword)<.1f&&SkillGauge.Value==0&&one.chargeSeconds==.9f&&one.voidRendDamage==1400&&one.voidRendDashDamage==100&&one.teleportCount==6&&!one.IsPlaying&&!one.IsCharging,"original skill and cost");
        t.enabled=true;boss.proximityWaveEnabled=true;
    }
    IEnumerator Combat(bool end)
    {
        var t=Town;var p=t.player;var boss=t.elder;
        p.SetPracticeProtection(this,true);
        t.BeginFight();boss.CancelCast();
        boss.transform.position=new Vector3(-39.8f,.09f,7);t.agent.Warp(boss.transform.position);
        Move(p,new Vector3(-39.8f,.1f,1),0,8);
        float start=Time.time,idle=0,active=0,worst=0,gap=0;
        int count=t.Casts;
        float until=Time.realtimeSinceStartup+65f;
        bool shot=false;
        while(Time.time-start<24 && Time.realtimeSinceStartup<until)
        {
            if(boss.IsCasting){active+=Time.deltaTime;gap=0;}
            else{idle+=Time.deltaTime;gap+=Time.deltaTime;worst=Mathf.Max(worst,gap);}
            if(t.Casts!=count)
            {
                count=t.Casts;Note($"cast {count} skill {boss.SelectedSkill} t={Time.time-start:F3} distance={(p.transform.position-boss.transform.position).magnitude:F2}");
                if(!shot){shot=true;yield return new WaitForSeconds(.46f);yield return Shot("24-combat");}
            }
            if(StoryDialogue.Active)yield return Tap(Key.Enter);
            yield return null;
        }
        Note($"combat casting={active:F2} nonCasting={idle:F2} longestNonCast={worst:F2} casts={t.Casts}");
        yield return Shot("25-fight");
        if(!end)yield break;
        int deaths=0;t.Health.OnDied+=()=>deaths++;
        t.Health.SetHealth(0);
        yield return new WaitForSecondsRealtime(1.6f);yield return Shot("26-death");
        yield return Until(()=>VictoryCongratulations.Showing,15,"victory",true);
        if(!VictoryCongratulations.Showing)yield break;
        yield return new WaitForSecondsRealtime(3);yield return Shot("27-victory");
        for(int i=0;i<32&&VictoryCongratulations.Showing;i++){yield return Tap(Key.Enter);yield return new WaitForSecondsRealtime(.25f);}
        yield return new WaitForSecondsRealtime(6);yield return Shot("28-credits");
        yield return Tap(Key.Enter);
        yield return new WaitForSecondsRealtime(1);yield return Shot("29-thanks");
        yield return Until(()=>Scene==VillageReturn.VillageScene,26,"village return");
        Note($"elder deaths={deaths} wins={BossRematch.ElderWins} cycles={BossRematch.Cycles}");
    }
}
#endif
