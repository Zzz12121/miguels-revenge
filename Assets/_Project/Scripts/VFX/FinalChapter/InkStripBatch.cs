using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// One dynamic stream for a collection of swept surfaces. All vertices use world coordinates.
/// Short history, wake, blades, paint strokes and filaments share the same atlas and buffers.
public sealed class InkStripBatch : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Vertex
    {
        public Vector3 world;
        public Color color;
        public Vector2 uv;
        public Vector4 brush;
        public Vector4 frame;
        public Vertex(Vector3 p,Color tint,float x,float y,Vector4 shape)
        {
            world=p;color=tint;uv=new Vector2(x,y);brush=shape;frame=default;
        }
    }
    readonly GameObject holder;
    bool suspended;
    readonly MeshRenderer renderer;
    readonly Mesh mesh;
    readonly Material pigment;
    readonly Vertex[] data;
    readonly ushort[] indices;
    readonly Bounds fixedBounds;
    const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
    int cursor,index,last;
    public int Count=>cursor;
    public int Remaining=>data.Length-cursor;
    public int Overflow {get;private set;}
    public Vector3 View {get;private set;}
    public Vector3 Side {get;private set;}
    public Vector3 Up {get;private set;}
    public Vector3 Eye {get;private set;}
    public const int Wet=0, Cloud=1, Hair=2, Blade=3, Mote=4, Stroke=5, Ring=6, Foil=7, Smoke=8, Silk=12;

    public InkStripBatch(Transform owner,string name,int vertexLimit=36000,int priority=0,Shader surface=null,Texture2D weather=null)
    {
        int size=Mathf.Clamp(vertexLimit,128,65528);
        data=new Vertex[size];indices=new ushort[size*3];
        fixedBounds=new Bounds(Vector3.zero,Vector3.one*4096);
        holder=new GameObject(name);
        holder.transform.SetParent(owner,false);
        mesh=new Mesh{name=name+" • strip geometry"};
        mesh.MarkDynamic();
        mesh.SetVertexBufferParams(size,new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.Float32,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4));
        mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
        mesh.subMeshCount=1;
        mesh.bounds=fixedBounds;
        holder.AddComponent<MeshFilter>().sharedMesh=mesh;
        renderer=holder.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        renderer.enabled=false;
        pigment=new Material(surface?surface:Resources.Load<Shader>("FinalChapter/Ink/Capillary")){name="墨沉 • "+name};
        if(!surface)
        {
            pigment.SetTexture("_IT_Xuan",Resources.Load<Texture2D>("FinalChapter/Ink/Xuan"));
            pigment.SetTexture("_IT_Swirls",Resources.Load<Texture2D>("FinalChapter/Ink/Swirls"));
            pigment.SetTexture("_IT_Billow",Resources.Load<Texture2D>("FinalChapter/Ink/Billow"));
        }
        else pigment.SetTexture("_Weather",weather?weather:Resources.Load<Texture2D>("FinalChapter/Ink/Porphyry"));
        pigment.renderQueue=3001+priority;
        renderer.sharedMaterial=pigment;
    }
    public void FloatAbovePaper()=>pigment.SetFloat("_IT_Floating",1);
    public void Protect(Vector4 focus)=>pigment.SetVector(InkCraft.Sight,focus);
    public void Begin(Camera eye)
    {
        cursor=index=Overflow=0;
        var tr=eye.transform;
        View=tr.forward;Side=tr.right;Up=tr.up;Eye=tr.position;
    }

    public Vector3 Normal(Vector3 p,Vector3 tangent)
    {
        Vector3 v=Vector3.Cross(tangent,Eye-p);
        return v.sqrMagnitude<.00001f?Side:v.normalized;
    }
    public bool Reserve(int pairs)
    {
        if(cursor+pairs*2>data.Length){Overflow++;return false;}
        last=cursor;
        return true;
    }
    public void Pair(Vector3 center,Vector3 halfWidth,float u,Color tint,Vector4 brush)
    {
        int i=cursor;
        data[i]=new Vertex(center-halfWidth,tint,u,0,brush);
        data[i+1]=new Vertex(center+halfWidth,tint,u,1,brush);
        if(i>last)
        {
            indices[index++]=(ushort)(i-2);indices[index++]=(ushort)(i-1);indices[index++]=(ushort)i;
            indices[index++]=(ushort)i;indices[index++]=(ushort)(i-1);indices[index++]=(ushort)(i+1);
        }
        cursor+=2;
    }
    public void Card(Vector3 p,Vector3 right,Vector3 up,Color color,Vector4 stamp)
    {
        if(color.a<.003f || !Reserve(2))return;
        Pair(p-right,up,0,color,stamp);Pair(p+right,up,1,color,stamp);
    }

    // The quad's axes are rebuilt for the rendering camera. This supports an angled cutaway,
    // reflection probe or cinematic shot independently of the current Camera.main orientation.
    public void Billow(Vector3 p,float wide,float high,float radians,Color tint,Vector4 stamp)
    {
        if(tint.a<.003f||!Reserve(2))return;
        Pair(p,Vector3.zero,0,tint,stamp);Pair(p,Vector3.zero,1,tint,stamp);
        Vector4 rotation=new(wide,high,Mathf.Cos(radians),Mathf.Sin(radians));
        for(int i=cursor-4;i<cursor;i++)data[i].frame=rotation;
    }

    // Four independent density fields in one sequence. Never draw a line back to
    // the emitter. Different parcels can leave the same piece of wood at different times.
    public void Drift(Vector3 p,float width,float height,float radians,Color tint,float seed,float age,float clock,bool broken=false)
    {
        PrepareDrift();
        Billow(p,width,height,radians,tint,new Vector4(broken?10:9,seed,age,clock));
    }
    public void PrepareDrift()
    {
        if(suspended)return;
        pigment.SetTexture("_Suspension",Resources.Load<Texture2D>("FinalChapter/Ink/Suspension"));
        suspended=true;
    }
    public void Submit()
    {
        if(!renderer)return;
        renderer.enabled=cursor>0;
        if(cursor==0)return;
        mesh.SetVertexBufferData(data,0,0,cursor,0,Flags);
        mesh.SetIndexBufferData(indices,0,0,index,Flags);
        mesh.SetSubMesh(0,new SubMeshDescriptor(0,index){vertexCount=cursor,bounds=fixedBounds},Flags);
    }
    public void Hide(){if(renderer)renderer.enabled=false;}
    public void Dispose()
    {
        if(holder)UnityEngine.Object.Destroy(holder);
        if(mesh)UnityEngine.Object.Destroy(mesh);
        if(pigment)UnityEngine.Object.Destroy(pigment);
    }
}
