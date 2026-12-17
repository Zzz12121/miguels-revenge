using System.Collections.Generic;
using UnityEngine;
using static InkGesture;

/// A town has just one set of sources. Only the selection is rebuilt at the actual point of use.
/// Each architectural source is a surface vertex, never an arbitrary point in a bounding box.
public sealed class InkboundTributaries
{
    public enum Kind {Street,Wall,Tile,Foliage,Water,Hill,Citizen}
    public struct Feed
    {
        public Vector3 start,away;
        public Transform person;
        public Kind kind;
        public float offset;
        public Vector3 Origin=>person?person.position+Vector3.up*(.812f+offset*.48f):start;
    }
    readonly List<Feed> city=new(2900);
    readonly List<Feed> selected=new(192);
    readonly Feed[] choice=new Feed[88];
    readonly float[] rank=new float[88];
    readonly int[] counts=new int[7];
    public int Known=>city.Count;
    public int Count=>selected.Count;
    public int Sources(Kind k)=>counts[(int)k];
    public Feed this[int index]=>selected[index];
    readonly List<Bounds> eaves=new();
    readonly List<Bounds> skyline=new();
    public float Rooftop(Vector3 p,float radius)
    {
        float h=0;
        foreach(var b in skyline)
        {
            if(b.max.y<=h||p.x<b.min.x-radius||p.x>b.max.x+radius||p.z<b.min.z-radius||p.z>b.max.z+radius)continue;
            h=b.max.y;
        }
        return h;
    }
    // Several houses pack roofs and gallery floors into a single decorative mesh.
    // Their lower eave is a conservative ceiling even where no physics shape is needed.
    public float Ceiling(Vector3 p,float height=34,float margin=.26f)
    {
        foreach(var b in eaves)
        {
            if(b.min.y-p.y<1.74f||b.min.y>=p.y+height)continue;
            if(p.x<b.min.x-margin||p.x>b.max.x+margin||p.z<b.min.z-margin||p.z>b.max.z+margin)continue;
            height=b.min.y-p.y;
        }
        return height;
    }
    public float WaterLevel{get;private set;}=-1.25f;
    public static float Coast(float z)=>3.8f*Mathf.Sin((z+12)*.035f);

    public InkboundTributaries(InkboundTownInkSettings settings)
    {
        if(RangeInputSettings.IsRange(settings))
        {
            // Let the practice hall supply the distant strands. Do not invent a river here.
            foreach(var item in Object.FindObjectsByType<MeshRenderer>())
            {
                if(!item.enabled||item.gameObject.scene!=settings.gameObject.scene||item.bounds.size.y<1.6f||
                    item.GetComponentInParent<CalligraphyBossCombat>()||item.GetComponentInParent<PlayerHealth>())continue;
                var b=item.bounds;
                Include(b.center+Vector3.up*b.extents.y*.76f,b.size.y>7?Kind.Tile:Kind.Wall);
            }
            return;
        }
        // Renderer and geometry queries are amortised at scene start. No find or mesh read in flight.
        var all=settings.transform.root.GetComponentsInChildren<MeshRenderer>(true);
        var probes=new Dictionary<Mesh,Vector3[]>();
        var points=new List<Vector3>(17000);
        var pattern=Shader.PropertyToID("_Pattern");
        var townShader=Shader.Find("Project/InkboundTown/Painted Surface");
        foreach(var renderer in all)
        {
            Material m=renderer.sharedMaterial;
            if(!m)continue;
            if(m.shader!=townShader)
            {
                if(m.shader&&m.shader.name=="Project/InkboundTown/Painted River")WaterLevel=renderer.bounds.center.y;
                continue;
            }
            int mask=Mathf.RoundToInt(m.GetFloat(pattern));
            Kind source=mask switch {6=>Kind.Foliage,5=>Kind.Hill,2=>Kind.Tile,_=>Kind.Wall};
            var extent=renderer.bounds.size;
            if(source!=Kind.Hill&&renderer.bounds.max.y>4.1f&&extent.y<25&&extent.x*extent.z<790)
                skyline.Add(renderer.bounds);
            if(source==Kind.Tile&&extent.x>1.84f&&extent.z>1.84f)eaves.Add(renderer.bounds);
            if(source==Kind.Wall&&(mask!=1&&mask!=0||extent.y<1.39f||extent.y>17))continue;
            if(source==Kind.Foliage&&extent.sqrMagnitude<1.8f)continue;
            if(!renderer.TryGetComponent<MeshFilter>(out var filter))continue;
            var mesh=filter.sharedMesh;
            if(!mesh||!mesh.isReadable||mesh.vertexCount<4)continue;
            if(!probes.TryGetValue(mesh,out Vector3[] samples))
            {
                points.Clear();
                mesh.GetVertices(points);
                samples=new Vector3[source==Kind.Hill?170:source==Kind.Foliage?2:3];
                for(int n=0;n<samples.Length;n++)
                    samples[n]=points[(int)(Mathf.Repeat(.187f+.618034f*n,1)*points.Count)%points.Count];
                probes[mesh]=samples;
            }
            foreach(var local in samples)
            {
                Vector3 p=renderer.transform.TransformPoint(local);
                if(p.y<(source==Kind.Hill?11:source==Kind.Tile?2.15f:.46f))continue;
                Include(p,source);
            }
        }
        foreach(var resident in Object.FindObjectsByType<NpcRoutine>())
            Include(resident.transform.position,Kind.Citizen,resident.transform);
        for(int j=0;j<87;j++)
        {
            float z=-78+j*2.06f;
            float offset=Mathf.Sin(j*4.67f)*3.42f;
            Include(new Vector3(Coast(z)+offset,WaterLevel+.033f,z),Kind.Water);
        }
    }
    void Include(Vector3 p,Kind kind,Transform target=null)
    {
        city.Add(new Feed{start=p,person=target,kind=kind,offset=Mathf.Repeat((city.Count+531)*.7548776f,1)});
    }

    public void DrawFrom(Vector3 home)
    {
        System.Array.Clear(counts,0,counts.Length);
        selected.Clear();
        for(int i=0;i<rank.Length;i++)rank[i]=float.MaxValue;
        // Nearest and middle distance in each azimuth. The hill ring and winding river are
        // independent: standing on the other side of town does not exclude those contributions.
        for(int i=0;i<city.Count;i++)
        {
            var f=city[i];
            Vector3 delta=f.Origin-home;
            float d=delta.magnitude;
            int count=8;
            int key;
            float score;
            if(f.kind==Kind.Water)
            {
                key=64+Mathf.Clamp(Mathf.FloorToInt(delta.z*.118f)+7,0,15);
                score=d*.073f+f.offset;
            }
            else
            {
                int slot=Mathf.Clamp((int)((Mathf.Atan2(delta.x,delta.z)+Mathf.PI)*1.2732395f),0,count-1);
                if(f.kind==Kind.Hill){key=80+slot;score=-f.Origin.y*.066f+f.offset;}
                else if(f.kind==Kind.Citizen){key=48+slot;score=d*.38f+f.offset;}
                else
                {
                    int offset=f.kind==Kind.Wall?0:f.kind==Kind.Tile?16:32;
                    key=offset+slot+(d>19?8:0);
                    score=d*(.19f+f.offset*.061f)+f.offset;
                }
            }
            if(score>=rank[key])continue;
            choice[key]=f;
            rank[key]=score;
        }
        for(int i=0;i<choice.Length;i++)
        {
            if(rank[i]==float.MaxValue)continue;
            var f=choice[i];
            f.away=(f.Origin-home).normalized;
            Add(f);
        }
        for(int i=0;i<24;i++)
        {
            float a=2.399963f*i;
            var ray=Rotate(Vector3.forward,Vector3.right,a);
            float r=1.05f+Mathf.Repeat(i*.387f,1)*6.52f;
            if(!InkboundSpace.Ground(home+ray*r,out Vector3 step,1.2f))continue;
            Add(new Feed{start=step+Vector3.up*.033f,away=ray,kind=Kind.Street,offset=Mathf.Repeat(i*.438f,1)});
        }
    }
    void Add(Feed f)
    {
        counts[(int)f.kind]++;
        selected.Add(f);
    }
}
