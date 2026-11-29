using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class DojoEscapeRevisionChecks
{
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Invoke(object o,string name)=>o.GetType().GetMethod(name,Flags).Invoke(o,null);
    static async Task Until(Func<bool> ok,float seconds,string message)
    {float end=Time.realtimeSinceStartup+seconds;while(!ok()){Check(Time.realtimeSinceStartup<end,message);await Task.Delay(15);}}
    static async Task Wait(float seconds){float end=Time.time+seconds;await Until(()=>Time.time>=end,Mathf.Max(10,seconds*4),"Simulation stopped");}
    static Keyboard keyboard;static Mouse mouse;
    static void Keys(params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));InputSystem.QueueStateEvent(mouse,new MouseState());
        typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        keyboard.MakeCurrent();mouse.MakeCurrent();
    }
    static void AdvanceDialogue()
    {var story=Object.FindAnyObjectByType<StoryDialogue>();Keys(Key.Enter);Invoke(story,"Update");Keys();}
    static void Shot(string name,Vector3? position=null,Vector3? look=null)
    {
        var source=Camera.main;var go=new GameObject("Temporary revision verification camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(source);go.AddComponent<UniversalAdditionalCameraData>();
        cam.transform.SetPositionAndRotation(position??source.transform.position,position.HasValue?Quaternion.LookRotation(look.Value-position.Value):source.transform.rotation);
        var rt=RenderTexture.GetTemporary(1280,800,24);var previous=RenderTexture.active;
        try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("output/dojo-building/"+name+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);}
        finally{cam.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(go);}
    }
    public static async Task<string> Run()
    {
        Check(Application.isPlaying,"Play mode required");
        var cut=Object.FindAnyObjectByType<DojoOpeningCutscene>();var p=PlayerHealth.Find();var motor=p.GetComponent<ThirdPersonController>();var cc=p.GetComponent<CharacterController>();
        var encounter=cut.master.GetComponent<DojoCalligraphyEncounter>();var boss=cut.master.GetComponent<DojoMasterBoss>();var hp=boss.GetComponent<BossHealth>();var escape=boss.GetComponent<DojoElderEscape>();
        var mode=p.GetComponent<DojoTestMode>();Check(mode&&escape,"Authoring components missing");
        var oldKeyboard=Keyboard.current;var oldMouse=Mouse.current;var oldBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;float oldTime=Time.timeScale;
        var metrics=new Dictionary<string,object>();
        try
        {
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard=InputSystem.AddDevice<Keyboard>("Dojo revision checks");mouse=InputSystem.AddDevice<Mouse>("Dojo revision mouse");InputSystem.EnableDevice(keyboard);InputSystem.EnableDevice(mouse);Keys();
            Time.timeScale=1;await Wait(.2f);
            Keys(Key.P);Invoke(mode,"Update");Keys();Check(!mode.Active,"Single P must not activate testing");
            await Task.Delay(80);Keys(Key.P);Invoke(mode,"Update");Keys();Check(mode.Active,"Double P must activate testing");
            p.TakeDamage(100000,Vector3.zero,true,"Test floor");Check(p.Health==1&&!p.IsDead,"Test mode must hold at one HP");
            await Wait(4.6f);Check(p.Health==1,"Must not heal before five seconds");await Wait(.6f);Check(p.Health==p.maxHealth,"Must heal fully after five seconds");
            Keys(Key.P);Invoke(mode,"Update");Keys();await Task.Delay(80);Keys(Key.P);Invoke(mode,"Update");Keys();Check(!mode.Active,"Double P must disable testing");mode.SetActive(true);
            metrics["doublePHealthFloorAndFiveSecondHeal"]=true;
            cc.enabled=false;p.transform.position=new Vector3(0,1,1.5f);cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();await Wait(.2f);
            Keys();Invoke(cut.gate,"Update");var prompt=Object.FindAnyObjectByType<InteractPrompt>();if(prompt)Invoke(prompt,"LateUpdate");Keys(Key.E);Invoke(cut.gate,"Update");Keys();Invoke(cut,"Update");
            Check(cut.IsPlaying&&cut.gate.IsOpen,"Real E should start opening");Time.timeScale=3;
            await Until(()=>cut.Phase=="Exploring courtyard",12,"Exploration never started");
            float started=Time.time;float startZ=p.transform.position.z;Vector3 masterBefore=cut.master.position;float minGlance=999,maxGlance=-999;
            while(cut.Phase=="Exploring courtyard")
            {
                float glance=(float)typeof(DojoOpeningCutscene).GetField("glance",Flags).GetValue(cut);minGlance=Mathf.Min(minGlance,glance);maxGlance=Mathf.Max(maxGlance,glance);
                Check(Vector3.Distance(masterBefore,cut.master.position)<.1f,"Elder must wait while player explores");
                if(cut.ExplorationElapsed>2.5f&&!metrics.ContainsKey("explorationCapture")){Shot("40-player-exploring-stone-road");metrics["explorationCapture"]=true;}
                await Task.Delay(15);
            }
            metrics["explorationDuration"]=Time.time-started;metrics["playerTravel"]=p.transform.position.z-startZ;metrics["glanceRange"]=new[]{minGlance,maxGlance};
            Check(cut.ExplorationElapsed==5&&p.transform.position.z>30&&p.transform.position.z<40,"Player must walk five seconds to courtyard middle: "+p.transform.position);
            Check(minGlance<-25&&maxGlance>25,"Player should look both left and right");
            await Until(()=>StoryDialogue.Active,45,"Elder story did not start: "+cut.Phase);
            Check(Vector3.Distance(cut.master.position,cut.terraceStop.position)<.2f,"Elder must remain on terrace");
            Check(cut.Phase=="Dialogue from player view","Return camera before dialogue");Shot("41-player-view-terrace-dialogue");
            for(int i=0;i<30&&StoryDialogue.Active;i++){AdvanceDialogue();await Task.Delay(20);}
            await Until(()=>encounter.Running&&!cut.IsPlaying,15,"No calligraphy encounter after story");
            Check(motor.inputEnabled&&!motor.ActionsLocked,"Opening input locks must release");
            await Until(()=>encounter.CastHistory.Count>0,5,"No entrance attack");Check(encounter.CastHistory[0]==6,"First attack must be leap slam");
            await Wait(1.1f);Shot("42-leap-brush-slam-entrance");
            await Until(()=>encounter.EntranceComplete,8,"Entrance slam did not finish");
            await Until(()=>encounter.CastHistory.Count>=2,5,"No skill cycle after entrance");Check(encounter.CastHistory[1]==0,"Regular cycle must start with flying ink");
            metrics["entranceThenCycle"]=encounter.CastHistory.Take(2).ToArray();
            encounter.StopAllCoroutines();encounter.Form.CancelCast();var form=encounter.Form;
            // Authoritative far-range guard; the same skill remains manual in the preview range.
            cc.enabled=false;p.transform.position=form.transform.position+Vector3.forward*15+Vector3.up*.1f;cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();
            Check(!form.CastEncounterSkill(2,true)&&!form.CastEncounterSkill(2),"Master must not swing outside melee distance");
            cc.enabled=false;p.transform.position=form.transform.position+form.transform.forward*2.1f+Vector3.up*.1f;cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();await Wait(.7f);p.HealFull();
            Time.timeScale=1;int contacts=0;Action<float,Vector3,Vector3> receipt=(damage,direction,point)=>contacts++;form.EncounterMeleeContact+=receipt;
            float before=p.Health,peak=0;
            try
            {
                Check(form.CastEncounterSkill(2,true),"Nearby basic brush strike missing");
                float until=Time.realtimeSinceStartup+4;
                while(form.IsCasting&&Time.realtimeSinceStartup<until){peak=Mathf.Max(peak,motor.VerticalVelocity);await Task.Delay(10);}
            }
            finally{form.EncounterMeleeContact-=receipt;}
            Check(contacts==1&&p.Health<before&&peak>2,"Actual brush sweep should damage once and retain original launch");
            metrics["actualBrushContactAndLaunch"]=new{contacts,damage=before-p.Health,peak};
            Time.timeScale=3;
            cc.enabled=false;p.transform.position=form.transform.position+form.transform.forward*2.1f+Vector3.up*.1f;cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();await Wait(.2f);
            Check(form.CastEncounterSkill(2),"Nearby master must use left/right ink doubles");
            await Until(()=>Object.FindObjectsByType<CalligraphyClone>().Count(c=>c.IsFlanking)==2,5,"Two flank clones missing");
            var clones=Object.FindObjectsByType<CalligraphyClone>().Where(c=>c.IsFlanking).ToArray();
            Check(clones.Select(c=>c.FlankSide).OrderBy(n=>n).SequenceEqual(new[]{-1,1}),"Clones need front and rear roles");
            Check(clones.All(c=>Mathf.Approximately(c.ChaseSpeed,form.inkMelee.cloneMoveSpeed*2)),"Clone chase speed must double");
            // Teleport the test victim far away: no swings while the doubles chase.
            cc.enabled=false;p.transform.position+=Vector3.right*24;cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();await Wait(.1f);
            var counts=clones.Select(c=>c.Swings).ToArray();var positions=clones.Select(c=>c.transform.position).ToArray();await Wait(.5f);
            Check(clones.Select((c,i)=>c.Swings==counts[i]&&!c.WithinStrikeRange).All(v=>v),"Out-of-range clones must chase without swinging");
            Check(clones.Select((c,i)=>Vector3.Distance(c.transform.position,positions[i])>.5f).All(v=>v),"Both doubles must chase player");
            Shot("43-front-and-rear-ink-flankers",p.transform.position+new Vector3(8,10,10),p.transform.position+Vector3.up);
            metrics["flankRolesAndDoubleSpeed"]=true;metrics["noOutOfRangeSwings"]=true;
            var direction=new Vector3(.8f,0,.6f);var impact=DojoMeleeImpact.Play(encounter.meleeShockwave,p.transform.position+Vector3.up,direction);
            Check(impact&&Vector3.Dot(impact.transform.TransformDirection(Vector3.back),direction)>.999f,"Shockwave native -Z must follow strike direction");
            await Wait(.2f);Shot("44-directional-ying-yang-hit",p.transform.position+new Vector3(5,3,7),p.transform.position+Vector3.up);metrics["shockwaveAxisAligned"]=true;
            hp.SetHealth(hp.maxHealth*.51f);await Wait(.1f);Check(!escape.Started,"51% must not escape");
            hp.SetHealth(hp.maxHealth*.5f);await Until(()=>escape.Started&&escape.Cloud,3,"50% escape missing");
            Check(!encounter.Running&&!form.Active&&!boss.FightActive,"Escape must cancel attack scheduling");
            Check(motor.ActionsLocked&&!motor.inputEnabled,"Escape must lock player controls");
            Time.timeScale=2;await Wait(.6f);Shot("45-elder-twisting-into-ink");
            await Until(()=>escape.Phase=="Flying toward main house",5,"No flight toward main house");await Wait(.4f);Shot("46-ink-flying-toward-main-house");
            await Until(()=>escape.IndoorCutSampleIndex>=0,10,"Never cut from inside the hall to the rear view");await Wait(.15f);Shot("47-rear-courtyard-overhead-descent");float high=escape.RearCameraHeight;
            await Until(()=>escape.ReachedWaypoint>=7,10,"Never flew through the rear moon gate");Shot("48-ink-through-rear-side-gate");float low=escape.RearCameraHeight;
            Check(high>low&&low<15,"Rear camera should gradually descend");
            Check(escape.Cloud.transform.position.y>.65f,"Ink must fly above ground");
            Check(escape.Cloud.GetComponentsInChildren<ParticleSystem>().Sum(ps=>ps.particleCount)>0,"Flying core must remain visible between accent bursts");
            metrics["blackWhiteEffects"]=new[]{escape.Cloud.BlackEffects,escape.Cloud.WhiteEffects};
            Check(escape.Cloud.BlackEffects>0&&escape.Cloud.WhiteEffects>0,"Need visible black and white effects");
            await Until(()=>escape.Phase=="Player remarks on escape"&&StoryDialogue.Active,12,"No player reaction after mountain exit");
            Check(escape.ReachedWaypoint==escape.flightPath.Length-1,"Need complete house, rear gate and mountain route");
            Shot("49-player-reacts-to-escaped-elder");for(int i=0;i<4&&StoryDialogue.Active;i++){AdvanceDialogue();await Task.Delay(20);}
            await Until(()=>escape.Completed,4,"Escape finale did not finish");
            Check(!hp.ShowBar&&!hp.IsDead,"Escape must hide boss bar without reporting boss death");Check(motor.inputEnabled&&!motor.ActionsLocked,"Finale must restore player control");
            boss.BeginFight();Check(!boss.FightActive,"Escaped elder must not restart combat");
            metrics["halfHealthEscapeAndControlReturn"]=true;metrics["waypointsReached"]=escape.ReachedWaypoint+1;metrics["bossBarHidden"]=!hp.ShowBar;metrics["success"]=true;
            string json=Newtonsoft.Json.JsonConvert.SerializeObject(metrics,Newtonsoft.Json.Formatting.Indented);File.WriteAllText("output/dojo-building/dojo-escape-revision-checks.json",json);return json;
        }
        finally
        {
            if(keyboard!=null)InputSystem.RemoveDevice(keyboard);if(mouse!=null)InputSystem.RemoveDevice(mouse);if(oldKeyboard!=null&&oldKeyboard.added)oldKeyboard.MakeCurrent();if(oldMouse!=null&&oldMouse.added)oldMouse.MakeCurrent();
            InputSystem.settings.editorInputBehaviorInPlayMode=oldBehavior;if(!StoryDialogue.Active)Time.timeScale=oldTime;
        }
    }
}
