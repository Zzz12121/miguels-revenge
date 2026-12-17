using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

/// Travelling wetness map. Strokes remain fixed in the world as the draw window follows
/// the player in integer texel steps. Red is absorption, green wet meniscus, blue edge.
internal sealed class InkSeepage : System.IDisposable
{
    const float Extent=52;
    const int Max=384,Pixels=1536;
    struct Patch
    {
        public Vector3 centre,side,along;
        public float born,duration,seed;
        public Color32 strength;
    }
    readonly Patch[] patches=new Patch[Max];
    readonly List<Vector3> vertices=new(4*Max);
    readonly List<Vector4> masks=new(4*Max);
    readonly List<Color32> tint=new(4*Max);
    readonly List<int> indices=new(6*Max);
    static readonly int Region=Shader.PropertyToID("_IT_Seep");
    static readonly int Map=Shader.PropertyToID("_IT_SeepMap");
    readonly RenderTexture texture;
    readonly Mesh mesh;
    readonly Material material;
    readonly CommandBuffer buffer;
    int head;
    float last;
    public int Active {get;private set;}

    public InkSeepage()
    {
        var shader=Resources.Load<Shader>("FinalChapter/Ink/Seepage");
        if(!shader||!shader.isSupported)return;
        material=new Material(shader);
        buffer=new CommandBuffer{name="飛墨浸石"};
        mesh=new Mesh{name="局部沉澱"};mesh.MarkDynamic();
        texture=new RenderTexture(Pixels,Pixels,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
            {name="故城 • 石上散墨",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        texture.Create();
    }

    public void Mark(Vector3 p,Vector3 velocity,float width,float length,float alpha,float duration,float seed)
    {
        if(!texture||width<.005f||duration<=0)return;
        Vector3 dir=Vector3.ProjectOnPlane(velocity,Vector3.up);
        if(dir.sqrMagnitude<.002f)dir=new Vector3(Mathf.Cos(seed*6.28f),0,Mathf.Sin(seed*6.28f));
        else dir.Normalize();
        ref var spot=ref patches[head];
        head=(head+1)%Max;
        spot=new Patch{centre=p,side=Vector3.Cross(Vector3.up,dir)*width,along=dir*length,
            strength=new Color(alpha,Mathf.Min(1,alpha*1.3f),seed,1),born=Time.time,duration=duration,seed=seed};
        last=Mathf.Max(last,Time.time+duration);
    }

    static float Snap(float p)=>Mathf.Round(p*Pixels/Extent)*(Extent/Pixels);

    public void Draw(Vector3 target)
    {
        if(!texture)return;
        float t=Time.time;
        var at=new Vector3(Snap(target.x),0,Snap(target.z));
        if(t>=last)
        {
            if(Active>0){Shader.SetGlobalVector(Region,Vector4.zero);Active=0;}
            return;
        }
        vertices.Clear();indices.Clear();tint.Clear();masks.Clear();
        for(int i=0;i<Max;i++)
        {
            ref var patch=ref patches[i];
            float elapsed=t-patch.born;
            if(elapsed<0 || elapsed>=patch.duration)continue;
            Vector3 p=patch.centre;
            if(Mathf.Max(Mathf.Abs(at.x-p.x),Mathf.Abs(at.z-p.z))>Extent*.6f)continue;
            float age=elapsed/patch.duration;
            float r=Mathf.Lerp(.48f,1,Mathf.SmoothStep(0,1,elapsed*9.1f));
            var u=patch.side*r;var v=patch.along*r;
            int j=vertices.Count;
            vertices.Add(p-u-v);vertices.Add(p+u-v);vertices.Add(p-u+v);vertices.Add(p+u+v);
            masks.Add(new Vector4(-1,-1,age,patch.seed));masks.Add(new Vector4(1,-1,age,patch.seed));
            masks.Add(new Vector4(-1,1,age,patch.seed));masks.Add(new Vector4(1,1,age,patch.seed));
            for(int k=0;k<4;k++)tint.Add(patch.strength);
            indices.Add(j);indices.Add(j+1);indices.Add(j+2);indices.Add(j+2);indices.Add(j+1);indices.Add(j+3);
        }
        Active=vertices.Count/4;
        if(Active==0){Shader.SetGlobalVector(Region,Vector4.zero);return;}
        mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,masks);mesh.SetColors(tint);
        mesh.SetTriangles(indices,0,false);mesh.bounds=new Bounds(Vector3.zero,Vector3.one*512);
        buffer.Clear();
        buffer.SetRenderTarget(texture);
        buffer.ClearRenderTarget(false,true,Color.clear);
        buffer.SetGlobalVector(Region,new Vector4(at.x,at.z,1/Extent,1));
        buffer.DrawMesh(mesh,Matrix4x4.identity,material);
        buffer.SetGlobalTexture(Map,texture);
        Graphics.ExecuteCommandBuffer(buffer);
    }
    public void Clear()
    {
        last=0;Active=0;
        System.Array.Clear(patches,0,patches.Length);
        Shader.SetGlobalVector(Region,Vector4.zero);
    }
    public void Dispose()
    {
        Clear();
        Shader.SetGlobalTexture(Map,null);
        buffer?.Release();
        if(texture){texture.Release();Object.Destroy(texture);}
        if(material)Object.Destroy(material);
        if(mesh)Object.Destroy(mesh);
    }
}
