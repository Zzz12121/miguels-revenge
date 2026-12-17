using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

/// One short-lived bath, snapped to world cells. The previous texture is reprojected by an
/// integer cell offset. Far contacts retain detached dye and rolling billows, never a screen fog.
internal sealed class InkWakeVolume : IDisposable
{
    const int X=96,Y=64,Z=96,Capacity=2048;
    const float Cell=.048f;
    static readonly Vector3 Extents=new(X*Cell,Y*Cell,Z*Cell);
    static readonly Vector4 Dim=new(X,Y,Z,Cell);
    struct Drop {public Vector4 anchor,jet;}
    readonly Drop[] drops=new Drop[Capacity];
    readonly Transform owner;
    ComputeShader compute;
    ComputeBuffer source,injection;
    RenderTexture local,advected,pressureA,pressureB,div,corrected;
    GameObject box;
    Mesh mesh;
    MeshRenderer display;
    Material pigment;
    int clear,deposit,transport,diverge,iterate,project;
    bool supported,started;
    float expiry,clock;
    int count;
    Vector3 centre,focus,closest;
    float nearest;
    public bool Showing=>display&&display.enabled;

    public InkWakeVolume(Transform parent)
    {
        owner=parent;
        supported=SystemInfo.supportsComputeShaders&&SystemInfo.supports3DTextures&&
            SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)&&
            SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RFloat)&&
            SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RGFloat);
        if(!supported)return;
        var kernel=Resources.Load<ComputeShader>("FinalChapter/Ink/InkTransport");
        var shader=Resources.Load<Shader>("FinalChapter/Ink/InkDepth");
        if(!kernel||!shader||!shader.isSupported){supported=false;return;}
        compute=Object.Instantiate(kernel);
        pigment=new Material(shader){name="體積濕墨 • 濃芯與水暈"};
        clear=compute.FindKernel("Clear");deposit=compute.FindKernel("Deposit");
        transport=compute.FindKernel("Transport");diverge=compute.FindKernel("Divergence");
        iterate=compute.FindKernel("Jacobi");project=compute.FindKernel("Project");
        Create();
    }

    static RenderTexture Grid(string name,RenderTextureFormat format)
    {
        var tex=new RenderTexture(X,Y,0,format,RenderTextureReadWrite.Linear)
        {
            name="Ink • "+name,dimension=TextureDimension.Tex3D,volumeDepth=Z,
            enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
        };
        tex.Create();
        return tex;
    }
    void Create()
    {
        local=Grid("velocity & density",RenderTextureFormat.ARGBHalf);
        advected=Grid("backtrace",RenderTextureFormat.ARGBHalf);
        pressureA=Grid("pressure A",RenderTextureFormat.RFloat);
        pressureB=Grid("pressure B",RenderTextureFormat.RFloat);
        div=Grid("divergence",RenderTextureFormat.RFloat);
        corrected=Grid("edge-preserving dye and vorticity",RenderTextureFormat.RGFloat);
        source=new ComputeBuffer(Capacity,32);
        injection=new ComputeBuffer(X*Y*Z,16);
        compute.SetVector("_Dim",Dim);
        compute.SetBuffer(clear,"_Inject",injection);compute.SetTexture(clear,"_Next",local);
        compute.SetBuffer(deposit,"_Drops",source);compute.SetBuffer(deposit,"_Inject",injection);
        compute.SetBuffer(transport,"_Inject",injection);
        compute.SetTexture(transport,"_State",local);
        compute.SetTexture(transport,"_Next",advected);
        compute.SetTexture(diverge,"_State",advected);
        compute.SetTexture(diverge,"_PressureNext",pressureA);
        compute.SetTexture(diverge,"_Divergence",div);
        compute.SetTexture(diverge,"_Previous",local);
        compute.SetTexture(diverge,"_Corrected",corrected);
        compute.SetTexture(project,"_Corrected",corrected);
        compute.SetTexture(iterate,"_Divergence",div);
        compute.SetTexture(project,"_State",advected);
        compute.SetTexture(project,"_Next",local);
        compute.SetTexture(project,"_Pressure",pressureA);

        // Clockwise outer faces, back faces drawn. No primitive collider or participation in navigation.
        box=new GameObject("濕墨 • 運移與擴散");
        box.transform.SetParent(owner,false);
        box.transform.localScale=Extents;
        mesh=new Mesh{name="Ink • ray entry bounds"};
        mesh.vertices=new Vector3[]{new(-.5f,-.5f,-.5f),new(.5f,-.5f,-.5f),new(.5f,.5f,-.5f),new(-.5f,.5f,-.5f),
            new(-.5f,-.5f,.5f),new(.5f,-.5f,.5f),new(.5f,.5f,.5f),new(-.5f,.5f,.5f)};
        mesh.triangles=new[]{0,2,1,0,3,2, 4,5,6,4,6,7, 0,4,7,0,7,3, 5,1,2,5,2,6, 3,7,6,3,6,2, 0,1,5,0,5,4};
        mesh.RecalculateBounds();
        box.AddComponent<MeshFilter>().sharedMesh=mesh;
        display=box.AddComponent<MeshRenderer>();
        display.enabled=false;
        display.shadowCastingMode=ShadowCastingMode.Off;display.receiveShadows=false;
        display.lightProbeUsage=LightProbeUsage.Off;display.reflectionProbeUsage=ReflectionProbeUsage.Off;
        pigment.SetTexture("_InkBath",local);
        pigment.SetVector("_BathSize",new Vector4(Extents.x,Extents.y,Extents.z,Cell*1.26f));
        display.sharedMaterial=pigment;
    }
    public void Begin(Vector3 target)
    {
        focus=target;count=0;nearest=14*14;
    }
    public void Splat(Vector3 p,Vector3 velocity,float size,float alpha)
    {
        if(!supported||count==Capacity || alpha<.012f)return;
        float d=(focus-p).sqrMagnitude;
        if(d>14*14)return;
        if(d<nearest){closest=p;nearest=d;}
        drops[count++]=new Drop{
            anchor=new Vector4(p.x,p.y,p.z,.48f*alpha),
            jet=new Vector4(velocity.x,velocity.y,velocity.z,Mathf.Clamp(Cell*1.49f/size,.47f,2.2f))
        };
    }
    static float Round(float x)=>Mathf.Round(x/Cell)*Cell;
    void Dispatch(int kernel)=>compute.Dispatch(kernel,X/8,Y/4,Z/8);

    public void Step(float dt,bool enabled,float ink)
    {
        if(!supported)return;
        clock+=dt;
        if(!enabled||count==0&&clock>expiry)
        {
            display.enabled=false;started=false;
            return;
        }
        Vector3 next=centre;
        if(count>0)
        {
            expiry=clock+.71f;
            var at=nearest<2.25f?Vector3.Lerp(focus,closest,.23f):closest;
            next=new Vector3(Round(at.x),Round(at.y+.08f),Round(at.z));
        }
        if(!started||(next-centre).sqrMagnitude>6)
        {
            Dispatch(clear);
            centre=next;started=true;
        }
        Vector3 delta=next-centre;
        centre=next;
        var corner=centre-Extents*.5f;
        var origin=new Vector4(corner.x,corner.y,corner.z,clock);
        compute.SetVector("_Origin",origin);
        compute.SetVector("_Motion",new Vector4(delta.x/Extents.x,delta.y/Extents.y,delta.z/Extents.z,Mathf.Min(.046f,dt)));
        if(count>0)
        {
            source.SetData(drops,0,0,count);
            compute.SetInt("_Count",count);
            compute.Dispatch(deposit,count,1,1);
        }
        Dispatch(transport);
        Dispatch(diverge);
        for(int j=0;j<4;j++)
        {
            compute.SetTexture(iterate,"_Pressure",j%2==0?pressureA:pressureB);
            compute.SetTexture(iterate,"_PressureNext",j%2==0?pressureB:pressureA);
            Dispatch(iterate);
        }
        Dispatch(project);
        box.transform.position=centre;
        origin.w=ink*11.48f*Mathf.SmoothStep(0,1,(expiry-clock)/.47f);
        pigment.SetVector("_BathMin",origin);
        display.enabled=true;
    }
    static void Release(RenderTexture t){if(t){t.Release();Object.Destroy(t);}}
    public void Dispose()
    {
        Release(local);Release(advected);Release(pressureA);Release(pressureB);Release(div);Release(corrected);
        injection?.Release();source?.Release();
        if(box)Object.Destroy(box);
        if(mesh)Object.Destroy(mesh);if(pigment)Object.Destroy(pigment);if(compute)Object.Destroy(compute);
    }
}
