using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class TetherFailureChecks
{
    const string Folder="output/tether-failure";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly Type Aim=typeof(EnergyTetherSkill).GetNestedType("AimPoint",BindingFlags.NonPublic);
    static readonly Dictionary<string,object> results=new();
    static object Call(EnergyTetherSkill skill,string method,params object[] args)=>typeof(EnergyTetherSkill).GetMethod(method,Private).Invoke(skill,args);
    static object Get(EnergyTetherSkill skill,string field)=>typeof(EnergyTetherSkill).GetField(field,Private).GetValue(skill);
    static void Set(EnergyTetherSkill skill,string field,object value)=>typeof(EnergyTetherSkill).GetField(field,Private).SetValue(skill,value);
    static object Point(Collider collider)
    {
        var point=Activator.CreateInstance(Aim);
        Aim.GetField("collider").SetValue(point,collider);Aim.GetField("hitSomething").SetValue(point,collider!=null);
        Aim.GetField("localNormal").SetValue(point,Vector3.back);
        return point;
    }
    static void Check(string name,bool pass,object detail)
    {
        results[name]=new{pass,detail};Save();
        if(!pass)throw new Exception(name+": "+Newtonsoft.Json.JsonConvert.SerializeObject(detail));
    }
    static void Save()=>File.WriteAllText(Folder+"/checks.json",Newtonsoft.Json.JsonConvert.SerializeObject(results,Newtonsoft.Json.Formatting.Indented));
    static async Task Until(Func<bool> ready,float timeout=3)
    {
        float until=Time.realtimeSinceStartup+timeout;
        while(!ready()&&Time.realtimeSinceStartup<until)await Task.Delay(20);
        if(!ready())throw new Exception("Tether check timed out");
    }
    static async Task Failure(EnergyTetherSkill skill,ThirdPersonController motor,string name,Action trigger,string text,bool repeat=false)
    {
        motor.inputEnabled=true;float priorScale=Time.timeScale,priorFixed=Time.fixedDeltaTime;
        CursorLockMode cursor=Cursor.lockState;bool visible=Cursor.visible;
        trigger();
        await Until(()=>(bool)Get(skill,"failurePending"));
        float started=Time.realtimeSinceStartup;
        Check(name+" immediate",skill.IsAiming&&!skill.IsExecuting&&!motor.inputEnabled&&SkillAimCancellation.IsAiming&&
            Mathf.Approximately(Time.timeScale,skill.aimingTimeScale)&&((string)Get(skill,"feedback")).Contains(text),new{feedback=Get(skill,"feedback"),Time.timeScale});
        await Task.Delay(500);
        if(repeat)Call(skill,"FailAiming","repeated invalid input");
        Check(name+" stays slow for feedback",skill.IsAiming&&Mathf.Approximately(Time.timeScale,skill.aimingTimeScale),new{seconds=Time.realtimeSinceStartup-started});
        await Until(()=>!skill.IsAiming);
        float seconds=Time.realtimeSinceStartup-started;
        Check(name+" auto cancel",seconds>=.9f&&seconds<1.3f&&!SkillAimCancellation.IsAiming&&motor.inputEnabled&&
            Mathf.Approximately(Time.timeScale,priorScale)&&Mathf.Approximately(Time.fixedDeltaTime,priorFixed)&&
            Cursor.lockState==cursor&&Cursor.visible==visible&&!(bool)Get(skill,"selectionLocked")&&!(bool)Get(skill,"dragging"),
            new{seconds,Time.timeScale,Time.fixedDeltaTime,motor.inputEnabled});
    }
    static void CaptureIfAvailable()
    {
        var type=typeof(Editor).Assembly.GetType("UnityEditor.GameView");var view=Resources.FindObjectsOfTypeAll(type).FirstOrDefault();
        var rt=view==null?null:(RenderTexture)type.GetField("m_RenderTexture",Private).GetValue(view);
        if(!rt||rt.width<10||rt.height<10){results["visual capture"]=new{available=false};Save();return;}
        var old=RenderTexture.active;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try
        {
            RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
            if(SystemInfo.graphicsUVStartsAtTop)
            {
                var bytes=image.GetRawTextureData<byte>();int row=rt.width*3;
                for(int y=0;y<rt.height/2;y++)for(int x=0;x<row;x++){int a=y*row+x,b=(rt.height-1-y)*row+x;byte t=bytes[a];bytes[a]=bytes[b];bytes[b]=t;}image.Apply();
            }
            File.WriteAllBytes(Folder+"/failure-prompt.png",image.EncodeToPNG());results["visual capture"]=new{available=true};Save();
        }
        finally{RenderTexture.active=old;Object.Destroy(image);}
    }
    public static string Prepare()
    {
        if(Application.isPlaying)throw new Exception("Prepare outside Play mode");
        var type=typeof(Editor).Assembly.GetType("UnityEditor.GameView");EditorWindow.GetWindow(type);
        return "Opened Game view for the isolated runtime check";
    }
    public static async Task<string> Run()
    {
        if(!Application.isPlaying)throw new Exception("Play mode required");
        Directory.CreateDirectory(Folder);results.Clear();
        var rig=new GameObject("Temporary tether failure check rig");
        var camera=new GameObject("Temporary tether check camera").AddComponent<Camera>();camera.tag="MainCamera";camera.gameObject.AddComponent<AudioListener>();
        camera.transform.SetPositionAndRotation(new Vector3(0,4,-8),Quaternion.LookRotation(new Vector3(0,-2,14)));
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.14f,.18f);
        rig.transform.position=Vector3.up;var motor=rig.AddComponent<ThirdPersonController>();motor.enabled=false;
        var stamina=rig.AddComponent<PlayerStamina>();var skill=rig.AddComponent<EnergyTetherSkill>();skill.look=EnergyTetherSkill.TetherLook.Energy;
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Static anchor for failure check";wall.transform.position=new Vector3(0,1,7);
        var collider=wall.GetComponent<Collider>();var point=Point(collider);
        float scale=Time.timeScale,fixedDelta=Time.fixedDeltaTime;
        int targetFrameRate=Application.targetFrameRate;Application.targetFrameRate=60;
        Mouse previousMouse=Mouse.current;var mouse=InputSystem.AddDevice<Mouse>("Tether failure verification mouse");
        try
        {
            Time.timeScale=1;Time.fixedDeltaTime=.02f;
            await Task.Delay(700); // Let the first rendered frame and shader warm-up finish before timing.
            await Failure(skill,motor,"static target",()=>Call(skill,"ValidateActionPoint",point,true,false),"無法拖動",true);
            await Failure(skill,motor,"actual wheel rejects static target",()=>
            {
                Call(skill,"BeginAiming",false,false);Set(skill,"locked",point);Set(skill,"selectionLocked",true);
                InputState.Change(mouse.scroll,new Vector2(0,-120));Call(skill,"Update");InputState.Change(mouse.scroll,Vector2.zero);
            },"無法拖動");
            await Failure(skill,motor,"wheel without a lock",()=>
            {
                Call(skill,"BeginAiming",false,false);InputState.Change(mouse.scroll,new Vector2(0,120));
                Call(skill,"Update");InputState.Change(mouse.scroll,Vector2.zero);
            },"請先鎖定");
            stamina.TrySpendRatio(1);
            await Failure(skill,motor,"insufficient stamina before aiming",()=>Call(skill,"StaminaAllowsAiming"),"精力不足");
            stamina.Refill();stamina.TrySpendRatio(.6f);wall.transform.position=new Vector3(0,1,80);float before=stamina.Stamina;
            await Failure(skill,motor,"insufficient distance cost",()=>
            {
                Call(skill,"BeginAiming",false,false);Set(skill,"locked",point);Set(skill,"selectionLocked",true);
                InputState.Change(mouse.scroll,new Vector2(0,120));Call(skill,"Update");InputState.Change(mouse.scroll,Vector2.zero);
            },"精力不足");
            Check("failed cost is not spent",Mathf.Approximately(before,stamina.Stamina),new{before,stamina.Stamina});stamina.Refill();
            wall.transform.position=new Vector3(0,1,100);
            await Failure(skill,motor,"out of range",()=>{Call(skill,"BeginAiming",false,false);Call(skill,"ValidateActionPoint",point,false,false);},"距離過遠");
            wall.transform.position=new Vector3(0,1,7);
            await Failure(skill,motor,"empty target",()=>{Call(skill,"BeginAiming",false,false);Call(skill,"ValidateActionPoint",Point(null),false,false);},"不能鎖定空氣");
            await Failure(skill,motor,"locked target disappears",()=>{Call(skill,"BeginAiming",false,false);Set(skill,"locked",point);Set(skill,"selectionLocked",true);collider.enabled=false;},"目標已失效");collider.enabled=true;
            var boss=wall.AddComponent<BossHealth>();boss.Untouchable=true;
            await Failure(skill,motor,"untouchable target",()=>Call(skill,"ValidateActionPoint",point,true,false),"目前無法牽引");boss.Untouchable=false;Object.Destroy(boss);await Task.Delay(50);
            await Failure(skill,motor,"aim timeout",()=>{Call(skill,"BeginAiming",false,false);Set(skill,"aimingStartedAt",Time.unscaledTime-6);Call(skill,"Update");},"瞄準逾時");
            Time.timeScale=.75f;Time.fixedDeltaTime=.015f;
            await Failure(skill,motor,"existing world clock",()=>Call(skill,"FailAiming","無法拖動此目標"),"無法拖動");
            Time.timeScale=1;Time.fixedDeltaTime=.02f;
            Call(skill,"BeginAiming",false,false);Call(skill,"FailAiming","無法拖動此目標");
            SkillAimCancellation.Cancel();Time.timeScale=0;await Task.Delay(1100);
            Check("pause owns clock after cancellation",Time.timeScale==0&&!skill.IsAiming&&!SkillAimCancellation.IsAiming,new{Time.timeScale});Time.timeScale=1;
            Call(skill,"FailAiming","無法拖動此目標");skill.enabled=false;
            Check("disable restores clock immediately",Time.timeScale==1&&!SkillAimCancellation.IsAiming&&motor.inputEnabled,new{Time.timeScale,motor.inputEnabled});skill.enabled=true;
            Call(skill,"BeginAiming",false,false);
            Check("static anchor still accepts pulling self",(bool)Call(skill,"ValidateActionPoint",point,false,false)&&!(bool)Get(skill,"failurePending"),new{skill.IsAiming});
            Call(skill,"EndAiming",false);skill.StartCoroutine((IEnumerator)Call(skill,"PullPlayer",point));await Until(()=>!skill.IsExecuting);
            Check("successful self pull",rig.transform.position.z>4&&!skill.IsAiming&&!(bool)Get(skill,"failurePending")&&Time.timeScale==1,new{position=rig.transform.position.ToString()});
            // Held character controllers are intentionally disabled by TetherThrownMotion;
            // validate ownership so that this legitimate pull is not mistaken for a lost target.
            rig.GetComponent<CharacterController>().enabled=false;rig.transform.position=Vector3.up;rig.GetComponent<CharacterController>().enabled=true;
            var target=new GameObject("Temporary movable character");target.transform.position=new Vector3(2,1,6);
            var targetMotor=target.AddComponent<ThirdPersonController>();targetMotor.enabled=false;
            target.AddComponent<TetherInteractable>().mode=TetherInteractable.TetherMode.Pullable;
            var targetPoint=Point(target.GetComponent<CharacterController>());
            skill.StartCoroutine((IEnumerator)Call(skill,"PullTarget",targetPoint));await Until(()=>!skill.IsExecuting);
            Check("successful held-controller pull",target.transform.position.z<3&&!skill.IsAiming&&!(bool)Get(skill,"failurePending"),new{position=target.transform.position.ToString()});
            target.GetComponent<TetherThrownMotion>()?.Interrupt();
            target.transform.position=new Vector3(2,1,6);targetMotor.enabled=true;skill.look=EnergyTetherSkill.TetherLook.Rope;
            skill.StartCoroutine((IEnumerator)Call(skill,"PullTarget",targetPoint));await Task.Delay(40);target.SetActive(false);
            await Until(()=>(bool)Get(skill,"failurePending"));
            Check("lost target releases owned motion",!skill.IsExecuting&&!target.GetComponent<TetherThrownMotion>().IsActive&&targetMotor.enabled,new{skill.IsExecuting,targetMotor.enabled});
            await Until(()=>!skill.IsAiming);Object.Destroy(target);skill.look=EnergyTetherSkill.TetherLook.Energy;
            rig.GetComponent<CharacterController>().enabled=false;rig.transform.position=Vector3.up;rig.GetComponent<CharacterController>().enabled=true;
            var obstruction=GameObject.CreatePrimitive(PrimitiveType.Cube);obstruction.transform.position=new Vector3(0,2,3);obstruction.transform.localScale=new Vector3(20,20,1);
            wall.transform.position=new Vector3(0,1,10);skill.StartCoroutine((IEnumerator)Call(skill,"PullPlayer",point));
            await Until(()=>(bool)Get(skill,"failurePending"));
            Check("blocked self pull fails with feedback",((string)Get(skill,"feedback")).Contains("前方有障礙")&&!skill.IsExecuting,new{feedback=Get(skill,"feedback")});
            await Until(()=>!skill.IsAiming);Object.Destroy(obstruction);
            Call(skill,"FailAiming","精力不足，休息一下再用拉索");await Task.Delay(250);CaptureIfAvailable();Call(skill,"CancelAiming");
            results["completed"]=true;Save();return "Tether failure timing, feedback, cleanup, interruption and successful pulls passed";
        }
        catch(Exception e){results["error"]=e.ToString();Save();throw;}
        finally
        {
            skill.CancelForExternalTransition();Time.timeScale=scale;Time.fixedDeltaTime=fixedDelta;Application.targetFrameRate=targetFrameRate;
            InputSystem.RemoveDevice(mouse);if(previousMouse!=null)previousMouse.MakeCurrent();
            Object.Destroy(rig);Object.Destroy(wall);Object.Destroy(camera.gameObject);
        }
    }
}
