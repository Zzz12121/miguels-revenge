// Body-only pipeline eval: reads the actual Game View buffer, including its gameplay HUD.
if(!Application.isPlaying)throw new Exception("Enter Play mode first");
var viewType=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
var view=Resources.FindObjectsOfTypeAll(viewType).FirstOrDefault();
if(view==null)throw new Exception("Open the Game View first");
var target=(RenderTexture)viewType.GetField("m_RenderTexture",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(view);
if(!target)throw new Exception("Game View has not rendered a frame yet");
var previous=RenderTexture.active;var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
try
{
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();
    if(SystemInfo.graphicsUVStartsAtTop)
    {
        var colors=pixels.GetPixels32();int width=target.width,height=target.height;
        for(int y=0;y<height/2;y++)for(int x=0;x<width;x++)
        {int a=y*width+x,b=(height-1-y)*width+x;var color=colors[a];colors[a]=colors[b];colors[b]=color;}
        pixels.SetPixels32(colors);pixels.Apply();
    }
    System.IO.File.WriteAllBytes("output/inkbound-town/art-revision/11-actual-game-view.png",pixels.EncodeToPNG());
}
finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(pixels);}
return new{width=target.width,height=target.height,kind="Actual Game View render target, including HUD"};
