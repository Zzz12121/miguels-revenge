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
    // Footprints and combat spatters recycle the pool. The approach must survive a long detour.
    readonly List<(Patch ink,float metres)> trail=new();
    float fadeTrailAt=float.PositiveInfinity;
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

    public void ResetTrail()
    {
        trail.Clear();
        fadeTrailAt=float.PositiveInfinity;
    }
    public void FadeTrail()=>fadeTrailAt=Time.time;

    // Lay a broken brush belly, a finer split bristle and occasional satellite drops.
    // All three sink into the same stone and earth shaders as the elder's combat ink.
    public void TrailStroke(Vector3 foot,Vector3 forward,float metres)
    {
        var side=Vector3.Cross(Vector3.up,forward);
        float seed=Mathf.Repeat(Mathf.Sin(metres*37.12f+5.71f)*941.7f,1);
        float pressure=Mathf.PerlinNoise(metres*.47f,3.19f);
        float bend=.18f*Mathf.Sin(metres*.83f)+.074f*Mathf.Sin(metres*1.753f);
        Vector3 at=foot+side*bend;
        void Deposit(Vector3 p,float width,float length,float alpha)
        {
            trail.Add((new Patch{centre=p,side=side*width,along=forward*length,
                strength=new Color(alpha,Mathf.Min(1,alpha*1.3f),seed,1),seed=seed},metres));
        }
        Deposit(at,.24f+.53f*pressure,1.19f+.53f*seed,.62f+.34f*pressure);
        float sign=seed<.5f?-1:1;
        if(seed>.28f)Deposit(at+side*(.28f*sign)+forward*.19f,.079f+.11f*pressure,.83f,.59f);
        if(pressure>.49f)
        {
            Deposit(at-side*(sign*(.37f+.31f*seed)),.11f+.173f*seed,.21f+.234f*pressure,.84f);
            Deposit(at-side*(sign*(.58f+.23f*seed))+forward*.32f,.093f,.139f,.71f);
        }
    }

    void Append(in Patch patch,float age,float scale)
    {
        var p=patch.centre;
        var u=patch.side*scale;var v=patch.along*scale;
        int j=vertices.Count;
        vertices.Add(p-u-v);vertices.Add(p+u-v);vertices.Add(p-u+v);vertices.Add(p+u+v);
        masks.Add(new Vector4(-1,-1,age,patch.seed));masks.Add(new Vector4(1,-1,age,patch.seed));
        masks.Add(new Vector4(-1,1,age,patch.seed));masks.Add(new Vector4(1,1,age,patch.seed));
        for(int k=0;k<4;k++)tint.Add(patch.strength);
        indices.Add(j);indices.Add(j+1);indices.Add(j+2);indices.Add(j+2);indices.Add(j+1);indices.Add(j+3);
    }

    public void Draw(Vector3 target)
    {
        if(!texture)return;
        float t=Time.time;
        var at=new Vector3(Snap(target.x),0,Snap(target.z));
        float drying=Mathf.Clamp01((t-fadeTrailAt)/1.27f);
        if(drying>=1)ResetTrail();
        if(t>=last&&trail.Count==0)
        {
            if(Active>0){Shader.SetGlobalVector(Region,Vector4.zero);Active=0;}
            return;
        }
        vertices.Clear();indices.Clear();tint.Clear();masks.Clear();
        foreach(var (ink,metres) in trail)
        {
            var p=ink.centre;
            if(Mathf.Max(Mathf.Abs(at.x-p.x),Mathf.Abs(at.z-p.z))>Extent*.54f)continue;
            // Only the sheen travels towards the elder. The stain itself stays on the ground.
            float glint=Mathf.Pow(.5f+.5f*Mathf.Cos(metres*.69f-t*3.18f),5);
            Append(ink,Mathf.Lerp(.46f-.36f*glint,1,drying),1);
        }
        for(int i=0;i<Max;i++)
        {
            ref var patch=ref patches[i];
            float elapsed=t-patch.born;
            if(elapsed<0 || elapsed>=patch.duration)continue;
            Vector3 p=patch.centre;
            if(Mathf.Max(Mathf.Abs(at.x-p.x),Mathf.Abs(at.z-p.z))>Extent*.6f)continue;
            float age=elapsed/patch.duration;
            float r=Mathf.Lerp(.48f,1,Mathf.SmoothStep(0,1,elapsed*9.1f));
            Append(patch,age,r);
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
