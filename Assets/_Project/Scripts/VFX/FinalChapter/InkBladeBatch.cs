using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

/// One matrix list per silhouette and detail level. No particle, GameObject, collider or
/// material per sword. The sprite at the end of a stroke is never the source of damage.
public sealed class InkBladeBatch : IDisposable
{
    public enum Shape{Reed,Rime,Dawn,Oracle,Obsidian,Bamboo,Violet,River,Union}
    public const int Families=8;
    public static readonly string[] Names={"青霧","霜玉","赤霞","金紋","玄墨","竹影","紫煙","雲水","歸宗"};
    public static readonly float[] Lengths={1.19f,1.28f,1.143f,1.17f,1.283f,.814f,1.114f,1.137f,1};
    static readonly float[] Handles={.28f,.31f,.26f,.29f,.33f,.37f,.27f,.301f,.334f};
    static readonly Color[] Hues=
    {
        new(.127f,.359f,.337f),new(.43f,.567f,.698f),new(.631f,.209f,.148f),new(.931f,.638f,.262f),
        new(.067f,.057f,.098f),new(.149f,.279f,.181f),new(.328f,.241f,.415f),new(.141f,.234f,.337f),
        new(1.274f,.918f,.353f)
    };
    public static Color Hue(int kind,float alpha=1)
    {
        var col=Hues[kind];col.a=alpha;return col;
    }
    sealed class Bucket
    {
        public readonly Mesh mesh;
        public readonly Matrix4x4[] matrices;
        public int count;
        public Bucket(Mesh model,int capacity)
        {
            mesh=model;
            matrices=new Matrix4x4[capacity];
        }
    }
    readonly Bucket[] lots=new Bucket[18];
    readonly Material die;
    readonly bool accelerated;
    public int Count{get;private set;}
    public int Overflow{get;private set;}
    public int Draws{get;private set;}
    public int Detailed{get;private set;}
    public Mesh ShapeAt(int index,bool coarse=false)=>lots[index+(coarse?9:0)].mesh;
    public InkBladeBatch(int perFamily=64)
    {
        var book=InkFolio.Read("Blades");
        accelerated=SystemInfo.supportsInstancing;
        die=InkCraft.Make("飛劍 • 金石",.274f,.427f,accelerated);
        for(int i=0;i<lots.Length;i++)
        {
            var key=((Shape)(i%9)).ToString()+(i>=9?"Air":"");
            lots[i]=new Bucket(book[key],Mathf.Clamp(perFamily,1,256));
        }
    }
    public void Begin(float glow=.206f)
    {
        Count=Overflow=Draws=Detailed=0;
        foreach(var lot in lots)lot.count=0;
        die.SetFloat(InkCraft.Glow,glow);
    }
    public static Quaternion Banking(Vector3 course,Vector3 normal,float bank)
    {
        if(course.sqrMagnitude<.00001f)course=Vector3.forward;
        course.Normalize();
        Vector3 up=Vector3.ProjectOnPlane(normal,course);
        if(up.sqrMagnitude<.00001f)up=Vector3.ProjectOnPlane(Mathf.Abs(course.y)>.88f?Vector3.right:Vector3.up,course);
        return Quaternion.LookRotation(course,up)*Quaternion.Euler(0,0,bank);
    }
    public void Present(int kind,Vector3 tip,Quaternion attitude,float size,bool coarse=false,float width=1)
    {
        if(size<.003f)return;
        Bucket style=lots[kind+(coarse?9:0)];
        if(style.count>=style.matrices.Length){Overflow++;return;}
        if(!coarse)Detailed++;
        Count++;
        Vector3 foot=tip-attitude*Vector3.forward*size;
        style.matrices[style.count++]=Matrix4x4.TRS(foot,attitude,new Vector3(size*width,size,size));
    }
    public void Submit()
    {
        RenderParams p=new(die){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                                  lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off};
        foreach(var lot in lots)
        {
            if(lot.count==0)continue;
            if(accelerated)Graphics.RenderMeshInstanced(p,lot.mesh,0,lot.matrices,lot.count);
            else for(int i=0;i<lot.count;i++)Graphics.RenderMesh(p,lot.mesh,0,lot.matrices[i]);
            Draws+=accelerated?1:lot.count;
        }
    }
    public void Dispose(){if(die)Object.Destroy(die);}

    /// World-space curve history persists while the sword fades or reforms. In close-up the
    /// outline, broken liquid core and loose trailing fibres have different ages and widths.
    public sealed class Flight
    {
        readonly InkTrail ribbon;
        readonly float seed;
        Quaternion orientation;
        float stamp=-10;
        public int Kind{get;private set;}
        public Vector3 Tip {get;private set;}
        public Vector3 Hilt {get;private set;}
        public float Span=>ribbon.Length;
        public Quaternion Attitude=>orientation;
        public Flight(int kind,float phase,bool far=false)
        {
            Kind=kind;
            seed=Mathf.Repeat(phase,1);
            ribbon=new InkTrail(far?38:92)
            {
                MaxJump=far?8.34f:5.64f,
                MaxStep=far?1.54f:.493f,
                Interval=far?.064f:.024f
            };
        }
        public void Reset()
        {
            ribbon.Clear();
            stamp=-10;
        }
        public void SetStyle(int kind)
        {
            if(Kind==kind)return;
            Kind=kind;
            Reset();
        }
        public void Sail(InkBladeBatch fleet,InkStripBatch trails,float clock,Vector3 tip,Vector3 tangent,
            float size,float bank,float breadth=1,float amount=1,bool far=false,bool direct=false,float halo=1,float wash=0)
        {
            float dt=clock-stamp;
            if(dt<0||dt>.257f||(tip-Tip).sqrMagnitude>ribbon.MaxJump*ribbon.MaxJump)Reset();
            if(stamp>=0&&dt>.00001f&&amount>.114f&&Mathf.Min(tip.y,Tip.y)<18)
            {
                float speed=Vector3.Distance(Tip,tip)/dt;
                if(speed>2.6f)
                    InkPerforations.Current?.Trace(Tip,tip,Mathf.Clamp(size*.263f*breadth,.149f,1.9f),speed,false,far);
            }
            // The broad enamelled side catches the sky. A cut to another camera must not
            // reorient the entire flock to face the viewer.
            Vector3 high=Vector3.up;
            if(stamp>=0&&Mathf.Abs(tangent.normalized.y)>.853f)
                high=orientation*Vector3.up;
            var aim=Banking(tangent,high,bank);
            if(stamp>=0&&Mathf.Abs(tangent.normalized.y)>.853f)
                aim=Banking(tangent,high,0);
            orientation=stamp<0||direct?aim:Quaternion.Slerp(orientation,aim,1-Mathf.Exp(-Mathf.Max(0,dt)*22));
            stamp=clock;
            Tip=tip;
            Hilt=tip-orientation*Vector3.forward*(size*(1+Handles[Kind]));
            if(amount>.014f)fleet.Present(Kind,tip,orientation,size,far,breadth);
            float pressure=Mathf.Clamp01(amount);
            if(pressure>.003f&&dt!=0)ribbon.Follow(clock,Hilt,pressure);
            if(trails==null||halo<=0)return;
            float width=(Kind==4?.153f:Kind==6?.117f:.102f)*Mathf.Clamp(size,.693f,1.81f)*breadth;
            float strength=halo*pressure;
            float reach=(far?9.3f:12.83f)*(.87f+.291f*seed);
            float life=(far?1.19f:1.82f)*(.83f+.41f*seed);
            if(!far)
            {
                var stain=Color.Lerp(InkGesture.Soot(),Hue(Kind),.317f);
                stain.a=.472f*strength;
                ribbon.Draw(trails,clock,life,reach,width*1.49f,stain,InkStripBatch.Wet,seed,48);
                ribbon.Draw(trails,clock,life*1.1f,reach*1.12f,width*.913f,
                    Kind==4?InkGesture.Soot(.91f*strength):Hue(Kind,.714f*strength),InkStripBatch.Hair,seed+.51f,58,-1.53f);
                if(Kind==6||Kind==7)
                    ribbon.Draw(trails,clock,life*1.19f,reach*1.03f,width,
                        Hue(Kind,.54f*strength),InkStripBatch.Hair,seed+.87f,38,1.884f);
            }
            var tint=Color.Lerp(Hue(Kind),new Color(.114f,.153f,.188f),wash);
            tint.a=strength*(far?.591f:.827f);
            ribbon.Draw(trails,clock,life*.811f,reach*.79f,width,tint,
                InkStripBatch.Silk,seed,far?13:42);
        }
    }
}
