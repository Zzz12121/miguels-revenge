// Body-only pipeline eval. Four actual rendered stages of the moving-resident interaction.
var player=PlayerHealth.Find();var motor=player.GetComponent<ThirdPersonController>();var body=player.GetComponent<CharacterController>();
var resident=UnityEngine.Object.FindObjectsByType<NpcRoutine>().First(r=>r.name=="Waterfront passerby 0");
var echo=resident.GetComponent<InkboundEcho>();
Vector3 original=player.transform.position;Quaternion rotation=player.transform.rotation;
var camera=new GameObject("Temporary ink echo review camera").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
void Place(Vector3 p){body.enabled=false;player.transform.position=p;motor.ResetMotion();body.enabled=true;Physics.SyncTransforms();}
void Capture(string name)
{
    Vector3 focus=resident.transform.position+Vector3.up*.95f;
    camera.transform.SetPositionAndRotation(focus+new Vector3(-3.2f,1.2f,-3.2f),Quaternion.LookRotation(new Vector3(3.2f,-1.2f,3.2f)));
    var texture=RenderTexture.GetTemporary(1280,720,24);var previous=RenderTexture.active;
    var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
    try
    {
        camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
        System.IO.File.WriteAllBytes("output/inkbound-town/art-revision/"+name+".png",image.EncodeToPNG());
    }
    finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(texture);UnityEngine.Object.Destroy(image);}
}
async System.Threading.Tasks.Task Wait(float seconds)
{float end=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<end)await System.Threading.Tasks.Task.Delay(10);}
async System.Threading.Tasks.Task Run()
{
    try
    {
        Place(resident.transform.position+new Vector3(-2.5f,.98f,0));await Wait(.1f);Capture("07-echo-intact");
        for(int i=0;i<30;i++){Place(resident.transform.position+new Vector3(.2f,.98f,0));await Wait(.025f);}
        Capture("08-echo-contact");
        Place(resident.transform.position+new Vector3(-2.5f,.98f,0));await Wait(.5f);Capture("09-echo-returning");
        await Wait(1.4f);Capture("10-echo-reformed");
        System.IO.File.WriteAllText("output/inkbound-town/art-revision/echo-visual-check.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{phase="captured",echo.Contacts,echo.MaximumOffset,echo.Disturbance,residentPosition=resident.transform.position.ToString()},Newtonsoft.Json.Formatting.Indented));
    }
    finally{Place(original);player.transform.rotation=rotation;UnityEngine.Object.Destroy(camera.gameObject);}
}
_ = Run();return "Capturing moving resident intact, contact, return and re-formed stages";
