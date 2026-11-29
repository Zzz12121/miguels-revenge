// Body-only Unity pipeline eval. Play mode, InkboundTown_Exploration.
var world=UnityEngine.Object.FindAnyObjectByType<InkboundExploration>();
var player=world.player;
var body=player.GetComponent<CharacterController>();
var residents=UnityEngine.Object.FindObjectsByType<NpcRoutine>();
var echoes=UnityEngine.Object.FindObjectsByType<InkboundEcho>();
var boat=UnityEngine.Object.FindAnyObjectByType<InkboundBoat>();
var checks=new Dictionary<string,object>();var errors=new List<string>();var metrics=new Dictionary<string,object>();
Vector3 startPosition=player.transform.position;Quaternion startRotation=player.transform.rotation;
bool originalAI=player.aiControlled;
float originalScale=Time.timeScale;
var originalKeyboard=UnityEngine.InputSystem.Keyboard.current;
var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("Ink town traversal validation");
var originalBackground=UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior;
var originalInput=UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode;
string output="output/inkbound-town/runtime-checks.json";
void Save(string phase)
{
    System.IO.File.WriteAllText(output,Newtonsoft.Json.JsonConvert.SerializeObject(new {phase,checks,metrics,errors,
        context="Production PlayerRig. Virtual-keyboard entry and jump, controller-directed route traversal, real colliders and animated residents. No physical-device or GPU frame-time claim."},Newtonsoft.Json.Formatting.Indented));
}
void Check(bool ok,string message){if(!ok)throw new Exception(message);}
async System.Threading.Tasks.Task Wait(float seconds)
{float end=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<end)await System.Threading.Tasks.Task.Delay(10);}
void Place(Vector3 p)
{
    bool enabled=body.enabled;body.enabled=false;player.transform.position=p;player.ResetMotion();body.enabled=enabled;Physics.SyncTransforms();
}
async System.Threading.Tasks.Task Walk(Vector3 target,float seconds=12)
{
    float end=Time.realtimeSinceStartup+seconds;
    while(Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up).magnitude>.28f)
    {
        if(Time.realtimeSinceStartup>end)throw new Exception("Route blocked on the way to "+target+" at "+player.transform.position);
        Check(player.transform.position.y>-.7f,"Unexpected fall during dry-land traversal");
        player.SetAIInput(Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up).normalized);
        await System.Threading.Tasks.Task.Delay(10);
    }
    player.SetAIInput(Vector3.zero);await Wait(.08f);
}
async System.Threading.Tasks.Task Case(string name,Func<System.Threading.Tasks.Task> run)
{
    Save(name);try{await run();checks[name]=true;}catch(Exception ex){checks[name]=false;errors.Add(name+" — "+ex.GetBaseException().Message);}
    Save(name+" complete");
}
async System.Threading.Tasks.Task Run()
{
    try
    {
        UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
        UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        await Case("saved scene has sound shaders references and the existing player",async()=>
        {
            Check(world.gameObject.scene.path==InkboundTownBuilder.ScenePath,"Wrong scene");
            Check(UnityEngine.Object.FindObjectsByType<PlayerHealth>().Length==1,"Duplicate players");
            Check(UnityEngine.Object.FindObjectsByType<Camera>().Count(c=>c.CompareTag("MainCamera"))==1,"Duplicate main cameras");
            Check(UnityEngine.Object.FindObjectsByType<DojoMasterBoss>().Length==0 && UnityEngine.Object.FindObjectsByType<CalligraphyBossCombat>().Length==0,"Unexpected boss encounter");
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>())foreach(var material in renderer.sharedMaterials)
                Check(material && material.shader && material.shader.isSupported,"Missing or unsupported material");
            Check(UnityEngine.Object.FindObjectsByType<Transform>().All(t=>UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0),"Missing script");
            Check(residents.Length>=25 && echoes.Length>=30,"Residents missing");
            metrics["routineResidents"]=residents.Length;metrics["echoEntities"]=echoes.Length;
            await Wait(.03f);
        });
        await Case("virtual keyboard enters town and jumps",async()=>
        {
            player.aiControlled=false;Place(InkboundTownBuilder.Entrance);await Wait(.1f);
            Vector3 before=player.transform.position;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));keyboard.MakeCurrent();
            await Wait(1.3f);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());await Wait(.1f);
            Check(player.transform.position.z>before.z+3,"Forward key did not move the player");
            float y=player.transform.position.y;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space));await Wait(.15f);
            Check(player.transform.position.y>y+.12f,"Jump did not leave the ground");
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());await Wait(.9f);
        });
        await Case("entrance market tea house and square form a walkable route",async()=>
        {
            player.aiControlled=true;Place(new Vector3(-14,1.05f,-66));await Wait(.1f);
            foreach(var destination in new[]{new Vector3(-14,0,-39),new Vector3(-13,0,-22),new Vector3(-44,0,-22),new Vector3(-44,0,15.5f),new Vector3(-13,0,15.5f)})await Walk(destination);
            // Cross the near arch using the same CharacterController and its normal slope handling.
            await Walk(new Vector3(-13,0,-22));await Walk(new Vector3(InkboundTownBuilder.RiverCenter(-22)-10.4f,0,-22));
            for(int i=0;i<=10;i++)await Walk(new Vector3(InkboundTownBuilder.RiverCenter(-22)-10+i*2,0,-22),5);
            await Walk(new Vector3(15,0,-22));await Walk(new Vector3(21,0,-24));await Walk(new Vector3(25,0,-24));
            await Walk(new Vector3(17,0,-24));await Walk(new Vector3(15,0,5));await Walk(new Vector3(35,0,5));await Walk(new Vector3(35,0,29));
            Check(world.WaterReturns==0,"Dry-land traversal required a water rescue");
            metrics["finalRoutePosition"]=player.transform.position.ToString();
        });
        await Case("solid walls block and residents do not collide or take damage",async()=>
        {
            player.aiControlled=true;Place(new Vector3(-24,1.05f,-15));await Wait(.1f);
            Vector3 before=player.transform.position;player.SetAIInput(Vector3.forward);await Wait(1.2f);player.SetAIInput(Vector3.zero);
            Check(player.transform.position.z< -12,"Player passed through a house wall");
            foreach(var resident in residents)
            {
                Check(resident.GetComponentsInChildren<Collider>().Length==0,"A resident has a blocking collider");
                Check(resident.GetComponent<IDamageable>()==null,"A resident is a damage target");
                Check(resident.ignorePlayer,"A resident reacts to player proximity");
            }
        });
        await Case("moving resident disperses locally and returns at its current animated location",async()=>
        {
            player.aiControlled=false;
            var resident=residents.First(r=>r.name=="Waterfront passerby 0");var echo=resident.GetComponent<InkboundEcho>();
            Vector3 before=resident.transform.position;int contacts=echo.Contacts;
            for(int i=0;i<30;i++){Place(resident.transform.position+Vector3.up*.95f);await Wait(.025f);}
            Check(echo.Disturbance>.7f && echo.Contacts>contacts,"Touch did not disturb pigment");
            Check(echo.MaximumOffset>.04f,"Ink did not move away from its sampled shape");
            Check(Vector3.Distance(before,resident.transform.position)>.1f,"Resident stopped its route during disturbance");
            Place(new Vector3(-68,1.05f,-50));await Wait(echo.returnSeconds+1.0f);
            Check(echo.Disturbance<.01f,"Resident failed to re-form");
            Check(resident.GetComponentInChildren<Animator>().enabled,"Resident animation was disabled");
            metrics["maximumInkOffset"]=echo.MaximumOffset;
            for(int repetition=0;repetition<4;repetition++)
            {
                Place(resident.transform.position+Vector3.up*.95f);await Wait(.18f);
                Place(new Vector3(-68,1.05f,-50));await Wait(.12f);
            }
            await Wait(echo.returnSeconds+1f);Check(echo.Disturbance<.01f,"Repeated touch left a stuck echo");
        });
        await Case("residents boats and pigment pause and resume together",async()=>
        {
            var resident=residents.First(r=>r.Walking);Vector3 npc=resident.transform.position,boatPosition=boat.transform.position;
            Time.timeScale=0;await Wait(.25f);
            Check(Vector3.Distance(npc,resident.transform.position)<.001f && Vector3.Distance(boatPosition,boat.transform.position)<.001f,"Preserved lives advanced during pause");
            Time.timeScale=1;await Wait(.35f);Check(Vector3.Distance(boatPosition,boat.transform.position)>.03f,"Ferry did not resume");
            Check(GameManager.Instance.FindLevel(world.gameObject.scene.name)!=null,"Existing pause menu does not recognize the exploration scene");
        });
        await Case("water returns the player to a safe bank",async()=>
        {
            player.aiControlled=false;Place(new Vector3(-14,1.05f,-45));await Wait(.2f);int returns=world.WaterReturns;
            Place(new Vector3(0,-3.2f,0));await Wait(.25f);
            Check(world.WaterReturns==returns+1 && player.transform.position.y>-.2f,"River safety return failed");
            Check(!player.GetComponent<PlayerHealth>().IsDead,"Water return killed the visitor");
        });
        await Case("exploration has no active attack or skill controller",async()=>
        {
            Check(!player.GetComponent<PlayerCombat>().enabled,"Melee input is active");
            Check(player.GetComponentsInChildren<VoidRendSkillDemo>(true).All(s=>!s.enabled),"Cinematic skill is active");
            await Wait(.05f);
        });
        Save(errors.Count==0?"passed":"failed");
    }
    catch(Exception exception){errors.Add(exception.ToString());Save("failed");}
    finally
    {
        Time.timeScale=originalScale;player.SetAIInput(Vector3.zero);player.aiControlled=originalAI;
        Place(startPosition);player.transform.rotation=startRotation;
        UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);if(originalKeyboard!=null)originalKeyboard.MakeCurrent();
        UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior=originalBackground;
        UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode=originalInput;
    }
}
_ = Run();return "Inkbound town runtime checks started";
