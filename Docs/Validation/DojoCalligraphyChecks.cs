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

public static class DojoCalligraphyChecks
{
    static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Invoke(object o,string m)=>o.GetType().GetMethod(m,flags).Invoke(o,null);
    static async Task Until(Func<bool> condition,float timeout,string message)
    {float end=Time.realtimeSinceStartup+timeout;while(!condition()){Check(Time.realtimeSinceStartup<end,message);await Task.Delay(20);}}
    static async Task Wait(float t){float end=Time.time+t;await Until(()=>Time.time>=end,Mathf.Max(10,t*5),"Time stopped advancing");}
    static void Shot(string name,Vector3 at,Vector3 target,float fov=50)
    {
        var go=new GameObject("Temporary dojo encounter capture");var cam=go.AddComponent<Camera>();go.AddComponent<UniversalAdditionalCameraData>();cam.nearClipPlane=.03f;cam.farClipPlane=600;cam.fieldOfView=fov;go.transform.SetPositionAndRotation(at,Quaternion.LookRotation(target-at));
        var rt=RenderTexture.GetTemporary(1440,900,24);var prior=RenderTexture.active;
        try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("output/dojo-building/"+name+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);}
        finally{cam.targetTexture=null;RenderTexture.active=prior;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(go);}
    }
    static void ActorShot(string name,Transform actor){Shot(name,actor.position+actor.forward*5+actor.right*2+Vector3.up*2,actor.position+Vector3.up*1.2f);}
    public static async Task<string> Opening()
    {
        Check(Application.isPlaying,"Play mode required");var cut=Object.FindAnyObjectByType<DojoOpeningCutscene>();var p=PlayerHealth.Find();var motor=p.GetComponent<ThirdPersonController>();var cc=p.GetComponent<CharacterController>();
        var encounter=cut.master.GetComponent<DojoCalligraphyEncounter>();Check(encounter&&encounter.formPrefab&&cut.wineFlaskPrefab,"Encounter authoring missing");
        var kb0=Keyboard.current;var mouse0=Mouse.current;var behavior=InputSystem.settings.editorInputBehaviorInPlayMode;Keyboard kb=null;Mouse mouse=null;float timescale=Time.timeScale;
        var pump=typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null);
        Action<Key[]> keys=pressed=>{InputSystem.QueueStateEvent(kb,new KeyboardState(pressed));InputSystem.QueueStateEvent(mouse,new MouseState());pump.Invoke(null,new object[]{InputUpdateType.Dynamic});kb.MakeCurrent();mouse.MakeCurrent();};
        try
        {
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            kb=InputSystem.AddDevice<Keyboard>("Dojo story check");mouse=InputSystem.AddDevice<Mouse>("Dojo story mouse");InputSystem.EnableDevice(kb);InputSystem.EnableDevice(mouse);keys(Array.Empty<Key>());
            await Wait(.2f);Check(cut.master.GetComponentsInChildren<Transform>().Any(t=>t.name=="WineFlask_Master"),"Wine gourd must be held before opening");
            ActorShot("34-master-holding-wine",cut.master);
            var gate=cut.gate;cc.enabled=false;p.transform.position=new Vector3(0,1,1.5f);cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();await Wait(.2f);
            keys(Array.Empty<Key>());Invoke(gate,"Update");var prompt=Object.FindAnyObjectByType<InteractPrompt>();if(prompt)Invoke(prompt,"LateUpdate");keys(new[]{Key.E});Invoke(gate,"Update");keys(Array.Empty<Key>());Invoke(cut,"Update");
            Check(gate.IsOpen&&cut.IsPlaying,"Actual E must open gate and start story");Time.timeScale=3;
            float minZ=float.MaxValue,end=Time.realtimeSinceStartup+40;
            while(!StoryDialogue.Active){Check(Time.realtimeSinceStartup<end,"Opening never reached dialogue");minZ=Mathf.Min(minZ,cut.master.position.z);await Task.Delay(20);}
            Check(minZ>=76.5f&&Vector3.Distance(cut.master.position,cut.terraceStop.position)<.2f,"Master must stop on terrace: "+cut.master.position+" minZ="+minZ);
            Check(!encounter.Transformed&&!encounter.Form,"Transformation must wait until dialogue finishes");ActorShot("35-master-terrace-dialogue",cut.master);
            for(int i=0;i<30&&StoryDialogue.Active;i++)
            {
                var dialogue=Object.FindAnyObjectByType<StoryDialogue>();keys(new[]{Key.Enter});Invoke(dialogue,"Update");keys(Array.Empty<Key>());await Task.Delay(25);
            }
            Check(!StoryDialogue.Active,"Dialogue must finish via normal advance");
            await Until(()=>encounter.Phase=="Throwing flask"||encounter.Transformed,8,"No straighten / flask throw");ActorShot("36-master-straightening-and-throw",cut.master);
            await Until(()=>encounter.Transformed&&!cut.IsPlaying,10,"No brush transformation / player handoff");
            Check(encounter.Form&&encounter.Form.Active&&cut.master.GetComponent<DojoMasterBoss>().FightActive,"Boss must use calligraphy combat");
            Check(motor.inputEnabled&&!motor.ActionsLocked,"Cutscene must release player actions");Check(!cut.master.GetComponentsInChildren<Transform>().Any(t=>t.name=="WineFlask_Master"),"Thrown wine gourd must be gone");
            Check(encounter.Form.brush.brushPivot.gameObject.activeInHierarchy,"Brush must appear");ActorShot("37-transformed-brush-master",encounter.Form.transform);
            var result=new{success=true,gateE=true,minStoryMasterZ=minZ,terraceStop=cut.master.position.ToString(),dialogueBeforeTransformation=true,wineThenBrush=true,playerUnlocked=true,form=encounter.Form.name};
            var json=Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented);File.WriteAllText("output/dojo-building/dojo-opening-calligraphy-checks.json",json);return json;
        }
        finally
        {
            if(kb!=null&&mouse!=null)keys(Array.Empty<Key>());if(kb!=null)InputSystem.RemoveDevice(kb);if(mouse!=null)InputSystem.RemoveDevice(mouse);if(kb0!=null&&kb0.added)kb0.MakeCurrent();if(mouse0!=null&&mouse0.added)mouse0.MakeCurrent();
            InputSystem.settings.editorInputBehaviorInPlayMode=behavior;if(!StoryDialogue.Active)Time.timeScale=timescale;
        }
    }
    public static async Task<string> Combat()
    {
        var encounter=Object.FindAnyObjectByType<DojoCalligraphyEncounter>();var form=encounter.Form;Check(form&&encounter.Running,"Run Opening first");
        var owner=encounter.GetComponent<DojoMasterBoss>();var health=owner.GetComponent<BossHealth>();var p=PlayerHealth.Find();float timescale=Time.timeScale;
        var protection=new GameObject("Temporary dojo combat check protection");p.SetPracticeProtection(protection,true);
        try
        {
            Time.timeScale=4;
            await Until(()=>encounter.CastHistory.Where(i=>i>=0).Distinct().Count()>=9,110,"All nine ordinary skills must be cast in order: "+string.Join(",",encounter.CastHistory)+" phase="+encounter.Phase);
            var order=encounter.CastHistory.Where(i=>i>=0).Take(9).ToArray();Check(order.SequenceEqual(Enumerable.Range(0,9)),"Wrong ordinary skill order");Check(!encounter.UltimateTriggered&&!encounter.CastHistory.Contains(9),"Ultimate cannot appear at full HP");
            Check(encounter.CastHistory.Contains(-1)&&encounter.Teleports>0,"Need interleaved melee and teleports");
            await Until(()=>!form.IsCasting,25,"Current cast must finish");
            // Isolate one real teleport to inspect its exact arrival and one-second afterimage.
            encounter.StopFight();owner.BeginFight(); // Existing fight stays active; restart the adapter explicitly.
            encounter.BeginFight(p);encounter.StopAllCoroutines(); // Stop only its automatic scheduler during the visual probe.
            var teleport=encounter.TeleportBehindPlayer();encounter.StartCoroutine(teleport);
            await Until(()=>encounter.Phase=="Ink teleport materializing",3,"No teleport materialization");
            Time.timeScale=1;float arrivalAt=Time.time;var from=encounter.LastTeleportFrom;var to=encounter.LastTeleportTo;
            Check(Object.FindObjectsByType<DojoInkSilhouette>(FindObjectsSortMode.None).Length>0,"Departure afterimage missing");
            await Wait(.1f);Shot("38-ink-teleport-arrival",to+Vector3.up*2+Vector3.forward*5,to+Vector3.up);
            await Until(()=>encounter.Phase=="Teleport ready",3,"Materialization never finishes");float materialize=Time.time-arrivalAt;
            Check(materialize<.65f,"Arrival should take about 0.3 seconds");await Wait(1.05f);Check(Object.FindObjectsByType<DojoInkSilhouette>(FindObjectsSortMode.None).Length==0,"Afterimage must disappear within one second");
            encounter.BeginFight(p);Time.timeScale=4;health.SetHealth(health.maxHealth*.26f);await Wait(.4f);Check(!encounter.UltimateTriggered,"26% HP must not trigger ultimate");
            health.SetHealth(health.maxHealth*.25f);await Until(()=>encounter.UltimateTriggered&&encounter.CastHistory.Contains(9),20,"25% HP must trigger ultimate");
            await Until(()=>Object.FindAnyObjectByType<CalligraphyInkAvatarUltimate>(),8,"Ultimate presentation missing");var ultimate=Object.FindAnyObjectByType<CalligraphyInkAvatarUltimate>();
            await Until(()=>ultimate.CurrentPhase!=CalligraphyInkAvatarUltimate.Phase.Roar,12,"Ultimate stuck in roar");
            Shot("39-dojo-quarter-health-avatar",form.transform.position+Vector3.up*35+Vector3.forward*75,form.transform.position+Vector3.up*22,72);
            await Until(()=>!form.IsCasting,40,"Ultimate must finish / restore arena");await Wait(3);
            Check(encounter.CastHistory.Count(i=>i==9)==1,"Ultimate must be once per encounter");
            Check(!CalligraphyPaintingWorld.BlocksTether&&!p.GetComponent<ThirdPersonController>().ActionsLocked,"Skills must release player control");
            // Recheck damage uses the existing dojo knockback/feedback path.
            float before=p.Health;owner.DeliverBrushHit(3,Vector3.forward,p.transform.position+Vector3.up);Check(p.Health<=before,"Existing hit path must remain callable");
            Invoke(owner,"OnPlayerDied");Check(!encounter.Running&&!form.Active,"Player death must stop skill loop");
            Invoke(owner,"OnPlayerRespawned");Check(health.Health==health.maxHealth&&!encounter.UltimateTriggered,"Rematch must reset boss HP and threshold trigger");
            var result=new{success=true,ordinaryOrder=order,interleavedMelee=true,teleports=encounter.Teleports,arrivalSeconds=materialize,afterimageGone=true,ultimateAt25PercentOnly=true,ultimateOnce=true,playerDeathCleanup=true,rematchReset=true};
            var json=Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented);File.WriteAllText("output/dojo-building/dojo-calligraphy-combat-checks.json",json);return json;
        }
        finally{Time.timeScale=timescale;p.SetPracticeProtection(protection,false);Object.Destroy(protection);}
    }
}
