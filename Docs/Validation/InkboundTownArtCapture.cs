// Body-only Unity pipeline eval. Run after entering Play mode in InkboundTown_Exploration.
System.IO.Directory.CreateDirectory("output/inkbound-town/art-revision");
void Capture(Camera camera,string name)
{
    UnityEngine.Object.FindAnyObjectByType<InkboundWaterReflection>()?.RefreshFor(camera);
    var texture=RenderTexture.GetTemporary(1600,900,24);
    var previousTarget=camera.targetTexture;var previousActive=RenderTexture.active;
    var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
    try
    {
        camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;
        image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
        System.IO.File.WriteAllBytes("output/inkbound-town/art-revision/"+name+".png",image.EncodeToPNG());
    }
    finally{camera.targetTexture=previousTarget;RenderTexture.active=previousActive;RenderTexture.ReleaseTemporary(texture);UnityEngine.Object.Destroy(image);}
}
Capture(Camera.main,"01-player-arrival");
var overview=new GameObject("Temporary town review camera").AddComponent<Camera>();
overview.CopyFrom(Camera.main);overview.enabled=false;
try
{
    foreach(var shot in new[]{
        new {name="02-side-bank",position=new Vector3(-10.8f,2.5f,-39),focus=new Vector3(-12,2,5)},
        new {name="07-bridge-view",position=new Vector3(1,4.7f,-21),focus=new Vector3(0,2,35)},
        new {name="03-river-bridge",position=new Vector3(-3.3f,2.8f,-50),focus=new Vector3(-1,2.1f,-21)},
        new {name="04-market-street",position=new Vector3(-44,2.3f,-20),focus=new Vector3(-44,1.7f,12)},
        new {name="05-old-tree-square",position=new Vector3(24,3.6f,12),focus=new Vector3(48,2,40)},
        new {name="06-riverside-tea",position=new Vector3(17,2.3f,-24),focus=new Vector3(28,1.4f,-24)}})
    {
        overview.transform.SetPositionAndRotation(shot.position,Quaternion.LookRotation(shot.focus-shot.position));
        Capture(overview,shot.name);
    }
}
finally{UnityEngine.Object.Destroy(overview.gameObject);}
return "Captured arrival and five environmental review views";
