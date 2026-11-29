// Body-only Unity pipeline eval: environment screenshots, with no permanent camera changes.
if(!Application.isPlaying)throw new Exception("Enter Play mode first");
const string folder="output/inkbound-town/interior-gallery";
System.IO.Directory.CreateDirectory(folder);
var camera=new GameObject("Temporary interior gallery camera").AddComponent<Camera>();
camera.CopyFrom(Camera.main);camera.enabled=false;
var tea=UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
    .SelectMany(r=>r.GetComponentsInChildren<Transform>()).First(t=>t.name=="Riverside open tea house");
var shots=new[]{
    new{name="01-river-and-willows",position=new Vector3(-3.3f,2.8f,-50),focus=new Vector3(-1,2.1f,-21),fov=58f},
    new{name="02-market-street",position=new Vector3(-44,2.2f,-16),focus=new Vector3(-44,1.6f,8),fov=60f},
    new{name="03-market-stall-close",position=new Vector3(-44,1.8f,-8),focus=new Vector3(-39.9f,1.25f,-9),fov=62f},
    new{name="04-teahouse-front",position=new Vector3(17,2.3f,-24),focus=new Vector3(28,1.4f,-24),fov=58f},
    new{name="05-inside-teahouse",position=tea.TransformPoint(new Vector3(0,1.8f,-3)),focus=tea.TransformPoint(new Vector3(-3,1.3f,1)),fov=65f},
    new{name="06-stone-bridge-side",position=new Vector3(10,2.6f,-31),focus=new Vector3(0,1.4f,-21),fov=60f},
    new{name="07-view-from-bridge",position=new Vector3(1,4.7f,-21),focus=new Vector3(0,2,35),fov=60f},
    new{name="08-east-riverside-walk",position=new Vector3(11,2.2f,-8),focus=new Vector3(11,1.8f,30),fov=60f},
    new{name="09-old-tree-square",position=new Vector3(24,3.6f,12),focus=new Vector3(48,2,40),fov=60f},
    new{name="10-chess-table",position=new Vector3(49,2,39),focus=new Vector3(54,1.1f,43),fov=58f},
    new{name="11-lane-between-houses",position=new Vector3(-35,2,-28),focus=new Vector3(-27,2,-9),fov=60f},
    new{name="12-fishing-landing",position=new Vector3(-15.5f,1.8f,-43),focus=new Vector3(InkboundTownBuilder.RiverCenter(-40)-7.3f,1,-40),fov=60f},
    new{name="13-north-bridge",position=new Vector3(10,3,42),focus=new Vector3(InkboundTownBuilder.RiverCenter(53),1.3f,53),fov=60f},
    new{name="14-town-overview",position=new Vector3(-55,40,-45),focus=new Vector3(0,1,15),fov=60f}
};
void Capture(string name)
{
    UnityEngine.Object.FindAnyObjectByType<InkboundWaterReflection>()?.RefreshFor(camera);
    var target=RenderTexture.GetTemporary(1920,1080,24);var previous=RenderTexture.active;
    var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
    try
    {
        camera.targetTexture=target;camera.Render();RenderTexture.active=target;
        image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();
        System.IO.File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());
    }
    finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(image);}
}
async System.Threading.Tasks.Task Run()
{
    try
    {
        foreach(var shot in shots)
        {
            camera.fieldOfView=shot.fov;
            camera.transform.SetPositionAndRotation(shot.position,Quaternion.LookRotation(shot.focus-shot.position));
            Capture(shot.name);await System.Threading.Tasks.Task.Delay(15);
        }
        System.IO.File.WriteAllText(folder+"/capture-manifest.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{phase="captured",width=1920,height=1080,kind="Actual Unity environment camera renders; not concept art",shots=shots.Select(s=>new{s.name,position=s.position.ToString(),focus=s.focus.ToString(),s.fov}).ToArray()},Newtonsoft.Json.Formatting.Indented));
    }
    catch(Exception e){System.IO.File.WriteAllText(folder+"/capture-error.txt",e.ToString());Debug.LogException(e);}
    finally{UnityEngine.Object.Destroy(camera.gameObject);}
}
_ = Run();return "Capturing 14 interior views";
