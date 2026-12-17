using System.Collections.Generic;
using UnityEngine;

/// Two-sided intersections of a brush stroke with the actual painted triangles. This is a
/// visual index only. Large combined facades have doors and several layers in the same mesh.
/// Neither the collider bounds nor a single hit at the centre of a shop would work here.
internal sealed class InkPassageMap
{
    const float CellsPerMetre=.25f;
    const int Leaf=22;
    readonly Dictionary<int,List<Instance>> cells=new(1700);
    readonly Dictionary<Mesh,Surface> shapes=new(460);
    int serial;
    public int Instances{get;private set;}
    public int Triangles{get;private set;}
    public int Unreadable{get;private set;}
    public int Visits{get;private set;}
    struct Node
    {
        public Bounds box;
        public int first,count,other;
    }
    sealed class Surface
    {
        readonly Vector3[] v;
        readonly int[] tri;
        Node[] nodes;
        int used;
        public int Count=>tri.Length/3;
        public Surface(Mesh m)
        {
            v=m.vertices;tri=m.triangles;
        }
        public void Build()
        {
            nodes=new Node[Count/6+5];
            Partition(0,Count,0);
        }
        float Mid(int t,int dim)
        {
            int j=t*3;
            return v[tri[j]][dim]+v[tri[j+1]][dim]+v[tri[j+2]][dim];
        }
        int Partition(int begin,int end,int depth)
        {
            if(used>=nodes.Length)System.Array.Resize(ref nodes,nodes.Length*2);
            int id=used++;
            var bounds=new Bounds(v[tri[begin*3]],Vector3.zero);
            for(int k=begin*3;k<end*3;k++)bounds.Encapsulate(v[tri[k]]);
            bounds.Expand(.001f);
            var n=new Node{box=bounds,first=begin*3,count=(end-begin)*3};
            if(end-begin>Leaf&&depth<26)
            {
                var span=bounds.size;
                int dim=span.x>span.z?0:2;
                if(span.y>span[dim])dim=1;
                float cut=bounds.center[dim]*3;
                int head=begin,tail=end-1;
                while(head<=tail)
                {
                    if(Mid(head,dim)<=cut)head++;
                    else
                    {
                        for(int a=0;a<3;a++)
                        {
                            int i=head*3+a,j=tail*3+a;
                            (tri[i],tri[j])=(tri[j],tri[i]);
                        }
                        tail--;
                    }
                }
                if(head==begin||head==end)head=(begin+end)/2;
                n.count=0;
                n.first=Partition(begin,head,depth+1);
                n.other=Partition(head,end,depth+1);
            }
            nodes[id]=n;
            return id;
        }
        public void Trace(int id,Vector3 origin,Vector3 delta,in Bounds span,ref Crossing hits)
        {
            ref Node n=ref nodes[id];
            if(!n.box.Intersects(span))return;
            if(n.count==0)
            {
                Trace(n.first,origin,delta,span,ref hits);
                Trace(n.other,origin,delta,span,ref hits);
                return;
            }
            for(int k=n.first;k<n.first+n.count;k+=3)
            {
                Vector3 p=v[tri[k]],u=v[tri[k+1]]-p,w=v[tri[k+2]]-p;
                Vector3 a=Vector3.Cross(delta,w);
                float det=Vector3.Dot(a,u);
                if(Mathf.Abs(det)<1e-10f)continue;
                Vector3 d=origin-p;
                float x=Vector3.Dot(a,d)/det;
                if(x<0||x>1)continue;
                Vector3 b=Vector3.Cross(d,u);
                float y=Vector3.Dot(b,delta)/det;
                if(y<0||x+y>1)continue;
                float f=Vector3.Dot(w,b)/det;
                if(f<0||f>1)continue;
                if(f<hits.first){hits.a=Vector3.Cross(u,w);hits.first=f;}
                if(f>hits.last){hits.b=Vector3.Cross(u,w);hits.last=f;}
            }
        }
    }

    struct Crossing {public float first,last;public Vector3 a,b;}
    sealed class Instance
    {
        public int visit,pattern;
        public Bounds box;
        public Matrix4x4 toLocal;
        public Surface shape;
    }
    static int Cell(float x)=>Mathf.FloorToInt(x*CellsPerMetre);
    static int Key(int x,int z)=>x+(z<<16);

    public InkPassageMap(Transform root)
    {
        var paint=Shader.Find("Project/InkboundTown/Painted Surface");
        int property=Shader.PropertyToID("_Pattern");
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var material=r.sharedMaterial;
            if(!material||material.shader!=paint||!r.TryGetComponent<MeshFilter>(out var filter))continue;
            int family=Mathf.RoundToInt(material.GetFloat(property));
            Bounds box=r.bounds;
            if(family==5||box.size.y<.068f||box.size.sqrMagnitude<.052f||box.size.sqrMagnitude>3400)continue;
            if(r.transform.parent&&r.transform.parent.name.StartsWith("Distant simplified"))continue;
            if(r.GetComponentInParent<NpcRoutine>()||r.GetComponentInParent<InkboundBoat>())continue;
            var mesh=filter.sharedMesh;
            if(!mesh||mesh.vertexCount<3||mesh.subMeshCount==0||mesh.GetTopology(0)!=MeshTopology.Triangles)continue;
            if(!mesh.isReadable){Unreadable++;continue;}
            if(!shapes.TryGetValue(mesh,out var s))
            {
                if(mesh.GetIndexCount(0)<3)continue;
                s=new Surface(mesh);
                shapes.Add(mesh,s);
                Triangles+=s.Count;
            }
            var sheet=new Instance{shape=s,box=box,pattern=family,toLocal=r.worldToLocalMatrix};
            var a=box.min;var b=box.max;
            int x0=Cell(a.x),x1=Cell(b.x),z0=Cell(a.z),z1=Cell(b.z);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {
                int key=Key(x,z);
                if(!cells.TryGetValue(key,out var bin))cells.Add(key,bin=new List<Instance>());
                bin.Add(sheet);
            }
            Instances++;
        }
        // Mesh access stays on the main thread. Parallelise only partitioning of the
        // private vertex/index copies, sharing each tree between all repeated models.
        var budget=new System.Threading.Tasks.ParallelOptions
            {MaxDegreeOfParallelism=Mathf.Clamp(SystemInfo.processorCount-3,1,14)};
        System.Threading.Tasks.Parallel.ForEach(shapes.Values,budget,s=>s.Build());
        shapes.Clear();
    }

    public delegate void Mark(Vector3 point,Vector3 normal,int family);
    public void Cross(Vector3 a,Vector3 b,Mark paint)
    {
        Vector3 delta=b-a;
        if(delta.sqrMagnitude<.000001f)return;
        var span=new Bounds(a,Vector3.zero);
        span.Encapsulate(b);span.Expand(.003f);
        var min=span.min;var max=span.max;
        int x0=Cell(min.x),x1=Cell(max.x),z0=Cell(min.z),z1=Cell(max.z);
        serial++;
        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
        {
            if(!cells.TryGetValue(Key(x,z),out var list))continue;
            foreach(var leaf in list)
            {
                if(leaf.visit==serial)continue;
                leaf.visit=serial;
                if(!leaf.box.Intersects(span))continue;
                Visits++;
                var inv=leaf.toLocal;
                var p=inv.MultiplyPoint3x4(a);
                var d=inv.MultiplyVector(delta);
                var box=new Bounds(p,Vector3.zero);
                box.Encapsulate(p+d);
                var h=new Crossing{first=2,last=-1};
                leaf.shape.Trace(0,p,d,box,ref h);
                if(h.first>1)continue;
                var normal=inv.transpose;
                paint(a+delta*h.first,normal.MultiplyVector(h.a).normalized,leaf.pattern);
                if((h.last-h.first)*(h.last-h.first)*delta.sqrMagnitude>.01f)
                    paint(a+delta*h.last,normal.MultiplyVector(h.b).normalized,leaf.pattern);
            }
        }
    }
}
