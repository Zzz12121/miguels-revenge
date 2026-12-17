using System.Collections.Generic;
using UnityEngine;

/// A visual receiver. Only the wet area around a passing body or brush is transported.
/// There is no Update on the thousands of dry receivers. InkPigmentWorld queries spatial cells.
[DefaultExecutionOrder(12000)]
public sealed class InkboundEcho : MonoBehaviour
{
    [Header("局部散墨與回流")]
    [Range(.2f,2f)] public float touchRadius=.88f;
    [Range(.3f,8f)] public float returnSeconds=1.3f;
    [Range(.05f,2f)] public float playbackSpeed=1;
    [Range(32,320)] public int sampleCount=176;
    [Range(.1f,3f)] public float flowStrength=.9f;
    [Range(.3f,3f)] public float maximumDisplacement=1.35f;
    public Material plumeMaterial;
    public float Disturbance {get;private set;}
    public int Contacts {get;private set;}
    public float MaximumOffset {get;private set;}
    public float Offset {get;private set;}
    public int LiveSamples {get;private set;}
#if UNITY_EDITOR || FINAL_CHAPTER_CHECKS
    internal int MovedIn(Bounds region)
    {
        if(wet?.sheets==null||!Active)return 0;
        int moved=0;
        foreach(var sheet in wet.sheets)
        {
            if(sheet?.parcels==null)continue;
            foreach(var p in sheet.parcels)
                if(region.Contains(p.anchor)&&(p.position-p.anchor).sqrMagnitude>.000225f&&p.dye>.002f)moved++;
        }
        return moved;
    }
    internal float WetSpeed()
    {
        if(wet?.sheets==null||!Active)return 0;
        int count=0;
        float speed=0;
        foreach(var s in wet.sheets)
        {
            if(s?.parcels==null)continue;
            foreach(var p in s.parcels)
            {
                if(p.dye<.032f)continue;
                speed+=p.velocity.magnitude;
                count++;
            }
        }
        return count>0?speed/count:0;
    }
#endif
    public bool HighQuality {get;private set;}
    public int SurfaceCount=>surfaces?.Length??0;
    public int SkinBakes {get;private set;}
    public int Fallbacks {get;private set;}
    public int Returned {get;private set;}
    public static int HighQualityBudget=6,LightweightSamples=32;
    internal bool Registered,Moving,Active;
    internal int Query;
    internal Bounds Bounds;
    Renderer[] surfaces;
    bool skinned;
    WetArea wet;
    const int Slots=4;
    static readonly int FromId=Shader.PropertyToID("_InkFrom"),ToId=Shader.PropertyToID("_InkTo"),
        StrengthId=Shader.PropertyToID("_EchoStrength"),DirectionId=Shader.PropertyToID("_TouchDirection");

    struct Contact
    {
        public Vector3 low,high,first,velocity;
        public InkboundDisturbanceSource source;
        public int frame;
        public float radius,strength,drive,retained,drying;
    }
    struct Parcel
    {
        public Vector3 native,anchor,position,velocity;
        public float dye,age,key;
        public int vertex;
    }
    sealed class Samples
    {
        public Parcel[] parcels;
        public Transform space;
        public SkinnedMeshRenderer skin;
        public Mesh bake;
        public List<Vector3> vertices;
        public float lastBake;
    }
    sealed class WetArea
    {
        public Contact[] contacts=new Contact[Slots];
        public Vector4[] from=new Vector4[Slots],to=new Vector4[Slots];
        public Samples[] sheets;
        public float clock;
        public bool wrote,wasTouching;
        public Vector3 velocity;
    }
    void OnEnable()=>InkPigmentWorld.Register(this);
    void OnDisable()
    {
        InkPigmentWorld.Unregister(this);
        Restore();
    }
    void OnDestroy()
    {
        if(wet?.sheets==null)return;
        foreach(var sheet in wet.sheets)if(sheet?.bake)Destroy(sheet.bake);
    }

    internal void Prepare()
    {
        if(surfaces!=null)return;
        var owned=new List<Renderer>(2);
        foreach(var surface in GetComponentsInChildren<Renderer>(true))
        {
            if(!(surface is MeshRenderer || surface is SkinnedMeshRenderer))continue;
            if(surface.GetComponentInParent<InkboundEcho>(true)!=this)continue;
            owned.Add(surface);
            skinned|=surface is SkinnedMeshRenderer;
        }
        surfaces=owned.ToArray();
        Moving=skinned || GetComponentInParent<NpcRoutine>() || GetComponentInParent<InkboundBoat>() ||
            GetComponentInParent<InkboundHangingMotion>();
        Measure();
    }
    internal void Measure()
    {
        Bounds=surfaces.Length>0&&surfaces[0]?surfaces[0].bounds:new Bounds(transform.position,Vector3.zero);
        for(int i=1;i<surfaces.Length;i++)if(surfaces[i])Bounds.Encapsulate(surfaces[i].bounds);
        if(skinned)
        {
            // Import bounds sometimes include the entire traveller's route or an outstretched T-pose.
            var size=Bounds.size;
            if(size.sqrMagnitude>17 || size.y<.35f)Bounds=new Bounds(transform.position+Vector3.up*.87f,new Vector3(1.38f,1.93f,1.38f));
        }
    }
    internal void ContactWith(InkboundDisturbanceSource owner, int frame, float radius, float drive, Vector3 wind,Vector3 a,Vector3 b)
    {
        EnsureWet();
        var slots=wet.contacts;
        int choice=-1;
        float least=10;
        for(int k=0;k<Slots;k++)
        {
            ref var c=ref slots[k];
            if(c.source==owner && (transform.TransformPoint(c.first)-b).sqrMagnitude<radius*radius*.31f)
            {choice=k;break;}
            // Keep old contacts in object space while the wet crest travels away.
            float rank=c.strength+(c.frame==frame?2:0);
            if(rank<least){least=rank;choice=k;}
        }
        if(choice<0 || (slots[choice].frame==frame && slots[choice].source!=owner))return;
        ref var selected=ref slots[choice];
        bool continuing=selected.source==owner&&selected.frame>=frame-1&&
            (transform.TransformPoint(selected.first)-b).sqrMagnitude<radius*radius*.31f;
        if(!continuing)
        {
            selected.first=transform.InverseTransformPoint(b);
            selected.strength=Mathf.Min(.59f,drive*.83f);
        }
        selected.source=owner;
        selected.frame=frame;
        selected.low=transform.InverseTransformPoint(a);
        selected.high=transform.InverseTransformPoint(b);
        selected.radius=radius;
        selected.velocity=continuing?Vector3.Lerp(selected.velocity,wind,.43f):wind;
        selected.drive=drive;
    }
    void EnsureWet()=>wet??=new WetArea();

    static float Random01(ref uint x)
    {
        x^=x<<13;x^=x>>17;x^=x<<5;
        return (x&0xffffff)/16777216f;
    }
    void Seed(InkPigmentWorld world)
    {
        wet.sheets=new Samples[surfaces.Length];
        for(int j=0;j<surfaces.Length;j++)
        {
            var r=surfaces[j];
            if(!r)continue;
            var skin=r as SkinnedMeshRenderer;
            var filter=r.GetComponent<MeshFilter>();
            var mesh=skin?skin.sharedMesh:filter?filter.sharedMesh:null;
            if(!mesh || mesh.vertexCount==0)continue;
            var set=new Samples{skin=skin,space=r.transform,lastBake=Time.time};
            wet.sheets[j]=set;
            var s=r.bounds.size;
            float area=Mathf.Max(.055f,s.x*s.y+s.y*s.z+s.x*s.z);
            int count=Mathf.Clamp(Mathf.CeilToInt(area*42),11,sampleCount);
            if(skin)count=sampleCount;
            uint rng=0x347E2F43u+(uint)mesh.vertexCount*17u+
                (uint)(j*829+Mathf.RoundToInt((r.bounds.center.x+r.bounds.center.z*4.7f)*7289));
            var matrix=set.space.localToWorldMatrix;
            if(skin)
            {
                set.bake=new Mesh{name="Current pose • ink anchors"};
                set.bake.MarkDynamic();
                set.vertices=new List<Vector3>(mesh.vertexCount);
                skin.BakeMesh(set.bake);SkinBakes++;
                set.bake.GetVertices(set.vertices);
                if(set.vertices.Count==0)continue;
                set.parcels=new Parcel[count];
                // Uniformly stratified indices cover separate hair, sleeves, hems and footwear.
                for(int k=0;k<count;k++)
                {
                    int idx=Mathf.Min(set.vertices.Count-1,(int)((k+Random01(ref rng))*set.vertices.Count/count));
                    Vector3 p=matrix.MultiplyPoint3x4(set.vertices[idx]);
                    set.parcels[k]=new Parcel{position=p,anchor=p,vertex=idx,key=Random01(ref rng)};
                }
                continue;
            }
            set.parcels=new Parcel[count];
            var points=world.Points;
            var indices=world.Indices;
            var areas=world.Areas;
            points.Clear();indices.Clear();areas.Clear();
            if(mesh.isReadable)
            {
                mesh.GetVertices(points);
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    if(mesh.GetTopology(sub)!=MeshTopology.Triangles)continue;
                    mesh.GetTriangles(world.Triangles,sub);
                    indices.AddRange(world.Triangles);
                }
            }
            float total=0;
            for(int k=0;k+2<indices.Count;k+=3)
            {
                Vector3 a=points[indices[k]];
                total+=Vector3.Cross(matrix.MultiplyVector(points[indices[k+1]]-a),
                                     matrix.MultiplyVector(points[indices[k+2]]-a)).magnitude;
                areas.Add(total);
            }
            if(total<=.000001f)Fallbacks++;
            int triangle=0;
            for(int k=0;k<count;k++)
            {
                Vector3 local;
                if(total>.000001f)
                {
                    float target=(k+Random01(ref rng))*total/count;
                    while(triangle<areas.Count-1&&areas[triangle]<target)triangle++;
                    int a=triangle*3;
                    float v=Mathf.Sqrt(Random01(ref rng));
                    var b=Vector3.Lerp(points[indices[a+1]],points[indices[a+2]],Random01(ref rng));
                    local=Vector3.Lerp(points[indices[a]],b,v);
                }
                else
                {
                    // A non-readable mesh still has a local shell. Preserve proximity, never hide the group.
                    var x=new Vector3(Random01(ref rng),Random01(ref rng),Random01(ref rng))*2-Vector3.one;
                    x[k%3]=k%2==0?1:-1;
                    local=mesh.bounds.center+Vector3.Scale(mesh.bounds.extents,x);
                }
                var p=matrix.MultiplyPoint3x4(local);
                set.parcels[k]=new Parcel{native=local,position=p,anchor=p,key=Random01(ref rng)};
            }
        }
    }

    internal bool Simulate(InkPigmentWorld world,int frame,float step,bool high,bool visible)
    {
        if(wet==null)return false;
        float dt=Mathf.Min(.061f,step*Mathf.Clamp(playbackSpeed,.05f,2));
        wet.clock+=dt;
        bool touching=false;
        float strength=0;
        Vector3 velocity=Vector3.zero;
        var matrix=transform.localToWorldMatrix;
        float span=Mathf.Clamp(returnSeconds,.3f,8);
        for(int k=0;k<Slots;k++)
        {
            ref var c=ref wet.contacts[k];
            if(c.frame==frame&&c.source)
            {
                touching=true;
                c.strength=Mathf.MoveTowards(c.strength,c.drive,dt*14.7f);
                c.drying=0;
                c.retained=c.strength;
            }
            else
            {
                c.source=null;
                c.drying+=dt/span;
                c.strength=c.retained*(1-InkGesture.Gate(c.drying,.026f,.592f));
                if(c.strength<.012f)c.strength=0;
            }
            if(c.strength>strength){strength=c.strength;velocity=c.velocity;}
            Vector3 a=matrix.MultiplyPoint3x4(c.low),b=matrix.MultiplyPoint3x4(c.high);
            wet.from[k]=new Vector4(a.x,a.y,a.z,c.radius);
            wet.to[k]=new Vector4(b.x,b.y,b.z,c.strength);
        }
        if(touching&&!wet.wasTouching)Contacts++;
        wet.wasTouching=touching;
        wet.velocity=Vector3.Lerp(wet.velocity,velocity,dt*21);
        HighQuality=high;
        float advective=flowStrength*world.Settings.currentStrength;
        if(strength<=0&&Offset<.009f)
        {
            Restore();Returned++;return false;
        }

        if(visible&&wet.sheets==null)Seed(world);
        Offset=0;LiveSamples=0;
        if(wet.sheets!=null)
        {
            foreach(var set in wet.sheets)
            {
                if(set?.parcels==null||!set.space)continue;
                var map=set.space.localToWorldMatrix;
                int count=set.parcels.Length;
                int pieces=high?count:Mathf.Min(count,Mathf.Max(8,InkboundEcho.LightweightSamples));
                if(set.skin&&visible&&Time.time>=set.lastBake+(high?.025f:.079f))
                {
                    set.skin.BakeMesh(set.bake);SkinBakes++;
                    set.bake.GetVertices(set.vertices);
                    set.lastBake=Time.time;
                }
                int salt=0;
                for(int j=0;j<count;j++)
                {
                    ref var p=ref set.parcels[j];
                    salt+=pieces;
                    bool selected=salt>=count;
                    if(selected)salt-=count;
                    if(!selected&&p.dye<.001f)continue;
                    if(set.skin&&p.vertex>=set.vertices.Count)continue;
                    var goal=map.MultiplyPoint3x4(set.skin?set.vertices[p.vertex]:p.native);
                    Vector3 radial=Vector3.zero,transfer=Vector3.zero;
                    float influence=0;
                    if(touching&&selected)
                    {
                        for(int k=0;k<Slots;k++)
                        {
                            ref var c=ref wet.contacts[k];
                            if(!c.source)continue;
                            Vector3 offset=goal-InkboundDisturbanceSource.Closest(goal,wet.from[k],wet.to[k]);
                            float falloff=1-offset.sqrMagnitude/(c.radius*c.radius);
                            if(falloff<=0)continue;
                            float amount=c.strength*falloff*falloff*(3-2*falloff);
                            if(amount>influence){influence=amount;radial=offset;transfer=c.velocity;}
                        }
                    }
                    if(p.dye<.001f)
                    {
                        p.position=goal;p.anchor=goal;
                        if(influence<=.012f)continue;
                        p.age=0;
                        // Shear loose flecks past each other on first contact, then let
                        // the solver and the changing animated anchor take over.
                        Vector3 impulse=new(Mathf.Sin(31.42f*p.key),.53f+Mathf.Cos(77*p.key),Mathf.Sin(61*p.key));
                        p.velocity=(impulse*.77f+radial.normalized*.93f+Vector3.ClampMagnitude(transfer*.301f,2.43f))
                            *Mathf.Pow(influence,.69f)*advective;
                    }
                    var follow=goal-p.anchor;
                    if(follow.sqrMagnitude>4){p.position=goal;p.velocity=Vector3.zero;}
                    else p.position+=follow*(1-.88f*Mathf.Clamp01(p.dye*2));
                    p.anchor=goal;

                    p.age+=dt;
                    var axis=Vector3.Cross(Vector3.up,transfer);
                    var direction=axis.sqrMagnitude<.007f?radial.normalized:axis.normalized*Mathf.Sign(Vector3.Dot(radial,axis));
                    Vector3 flow=p.position;
                    float phase=wet.clock*3.56f;
                    // The components are independent of their own axis. The curl is divergence free.
                    var curl=new Vector3(Mathf.Sin(flow.y*5.3f+phase+flow.z*2.53f),
                        Mathf.Cos(flow.z*4.14f+flow.x*4.77f-phase*.78f),
                        Mathf.Sin(flow.x*5.19f-flow.y*3.4f+phase*.62f));
                    float spin=p.age*(4+2*p.key)+p.key*29.3f;
                    curl+=new Vector3(Mathf.Sin(flow.z*11.7f+spin),Mathf.Cos(flow.x*13+spin),
                        Mathf.Cos(flow.y*9-spin))*.627f;
                    Vector3 carriage=Vector3.ClampMagnitude(transfer*.284f,3.1f);
                    var jet=(carriage+radial.normalized*.85f+direction*1.11f+curl*1.25f+Vector3.up*.84f);
                    jet*=advective*influence*(6.36f+5.39f*p.key);
                    float spring=Mathf.Lerp(99f,32f,Mathf.Clamp01(influence*2.7f))/(span*span);
                    float drag=1.68f*Mathf.Sqrt(spring);
                    int steps=dt>.025f?3:dt>.013f?2:1;
                    float ds=dt/steps;
                    for(int i=0;i<steps;i++)
                    {
                        Vector3 error=goal-p.position;
                        p.velocity+=(jet+curl*(5.48f*p.dye)+spring*error-drag*p.velocity)*ds;
                        p.position+=p.velocity*ds;
                    }
                    Vector3 separation=p.position-goal;
                    float distance=separation.magnitude;
                    if(distance>maximumDisplacement)
                    {
                        p.position=goal+separation*(maximumDisplacement/distance);
                        distance=maximumDisplacement;
                    }
                    p.dye=Mathf.MoveTowards(p.dye,influence,dt*(influence>p.dye?13:1.91f/span));
                    if(distance>.018f)p.dye=Mathf.Max(.002f,p.dye);
                    if(p.dye<.001f){p.position=goal;p.velocity=Vector3.zero;continue;}
                    Offset=Mathf.Max(Offset,distance);
                    LiveSamples++;
                    if(!visible||distance<.006f)continue;
                    float alpha=Mathf.Clamp01(p.dye*1.53f+distance*1.09f)*Mathf.SmoothStep(0,1,distance/.079f);
                    float random=p.key;
                    float width=(.046f+.093f*Mathf.Min(.76f,distance)+.064f*Mathf.Repeat(random*8.41f,1))*world.Settings.bleedWidth;
                    world.Stream.DrawWake(p.position,p.velocity,curl,width,alpha,random,p.age,high);
                }
            }
        }
        MaximumOffset=Mathf.Max(MaximumOffset,Offset);
        Disturbance=strength;
        if(strength>0 || wet.wrote)
        {
            var block=world.Block;
            foreach(var r in surfaces)if(r)
            {
                r.GetPropertyBlock(block);
                block.SetVectorArray(FromId,wet.from);block.SetVectorArray(ToId,wet.to);
                block.SetFloat(StrengthId,strength);
                block.SetVector(DirectionId,wet.velocity);
                r.SetPropertyBlock(block);
            }
            wet.wrote=true;
        }
        return true;
    }

    void Restore()
    {
        Disturbance=Offset=0;LiveSamples=0;Active=false;
        if(wet==null)return;
        if(wet.wrote&&surfaces!=null)
        {
            foreach(var r in surfaces)if(r&&r.HasPropertyBlock())
            {
                // Only echo values are ours; leave animator, LOD and scripted tint overrides intact.
                var block=InkPigmentWorld.ClearingBlock;
                r.GetPropertyBlock(block);
                block.SetFloat(StrengthId,0);
                block.SetVector(DirectionId,Vector4.zero);
                r.SetPropertyBlock(block);
            }
        }
        wet.wrote=wet.wasTouching=false;
        wet.velocity=Vector3.zero;
        System.Array.Clear(wet.contacts,0,Slots);
        if(wet.sheets==null)return;
        foreach(var sheet in wet.sheets)
        {
            if(sheet?.parcels==null)continue;
            for(int j=0;j<sheet.parcels.Length;j++)sheet.parcels[j].dye=0;
        }
    }
}
