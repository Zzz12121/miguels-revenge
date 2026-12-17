using UnityEngine;
using UnityEngine.Rendering;

/// Assets exported by the Blender folios use linear vertex colours and finish in alpha.
public static class InkCraft
{
    public static readonly int Sight=Shader.PropertyToID("_SpiritSight");
    public static readonly int Glow=Shader.PropertyToID("_Glow"), Show=Shader.PropertyToID("_Show"),
        Body=Shader.PropertyToID("_Body"), Light=Shader.PropertyToID("_Light");
    public static Material Make(string label,float gloss=.09f,float wear=.67f,bool instanced=false)
    {
        var shader=Resources.Load<Shader>("FinalChapter/Ink/ChasedInk");
        var m=new Material(shader){name=label,enableInstancing=instanced};
        m.SetTexture("_IT_Xuan",Resources.Load<Texture2D>("FinalChapter/Ink/Xuan"));
        m.SetTexture("_IT_Swirls",Resources.Load<Texture2D>("FinalChapter/Ink/Swirls"));
        m.SetFloat("_Weather",wear);
        m.SetFloat(Glow,gloss);
        return m;
    }
    public static Transform Nest(Transform parent,string name)
    {
        var o=new GameObject(name);
        o.transform.SetParent(parent,false);
        return o.transform;
    }
    public static Transform Part(Transform parent,Mesh piece,Material paint)
    {
        var root=Nest(parent,piece.name);
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=piece;
        var r=root.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial=paint;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        return root;
    }
}
