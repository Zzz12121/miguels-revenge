using System.Collections.Generic;
using UnityEngine;

/// Stationary props occupy a grid. Only live characters/boats, active disturbances and relevant
/// cells are consulted. Simulation always follows locomotion, gestures and the actual moving brush.
[DisallowMultipleComponent,DefaultExecutionOrder(12100)]
public sealed class InkPigmentWorld : MonoBehaviour
{
    static InkPigmentWorld instance;
    static readonly HashSet<InkboundEcho> waiting=new();
    static MaterialPropertyBlock clearing;
    internal static MaterialPropertyBlock ClearingBlock=>clearing??=new MaterialPropertyBlock();
    internal MaterialPropertyBlock Block {get;private set;}
    internal readonly List<Vector3> Points=new(1024);
    internal readonly List<int> Indices=new(4096),Triangles=new(4096);
    internal readonly List<float> Areas=new(1568);
    public InkboundTownInkSettings Settings {get;private set;}
    internal InkWakeStream Stream {get;private set;}
    public int Receivers {get;private set;}
    public int LastQueries {get;private set;}
    public int WetCount=>wet.Count;
    public int LiveParcels {get;private set;}
    public bool VolumeActive=>Stream!=null&&Stream.VolumeActive;
    public int Vertices=>Stream?.Vertices??0;
    public int CapacityDrops=>Stream?.CapacityDrops??0;
    const float Grid=.25f;
    int serial;
    readonly Dictionary<int,List<InkboundEcho>> blocks=new(500);
    readonly List<InkboundEcho> moving=new(170),wet=new(64),pending=new(3500);
    Transform visitor;
    Camera eye;
    InkboundTownEncounter encounter;
    static readonly int Caster=Shader.PropertyToID("_IT_Caster");
    static readonly int User=Shader.PropertyToID("_IT_User");
    static readonly int Lens=Shader.PropertyToID("_IT_Lens");

    public static void Register(InkboundEcho receiver)
    {
        if(instance)instance.pending.Add(receiver);
        else waiting.Add(receiver);
    }
    public static void Unregister(InkboundEcho receiver)
    {
        waiting.Remove(receiver);
        if(instance)instance.Remove(receiver);
    }

    void Awake()
    {
        instance=this;
        Settings=GetComponent<InkboundTownInkSettings>();
        foreach(var echo in waiting)if(echo)pending.Add(echo);
        waiting.Clear();
        Block=new MaterialPropertyBlock();
        Stream=new InkWakeStream(transform);
    }
    void Start()
    {
        var player=PlayerHealth.Find();
        if(player)visitor=player.transform;
        eye=Camera.main;
        encounter=FindFirstObjectByType<InkboundTownEncounter>();
    }
    static int Cell(float x)=>Mathf.FloorToInt(x*Grid);
    static int Key(int x,int z)=>x+(z<<16);

    void Index(InkboundEcho e,bool add)
    {
        var a=e.Bounds.min;var b=e.Bounds.max;
        int x0=Cell(a.x),x1=Cell(b.x),z0=Cell(a.z),z1=Cell(b.z);
        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
        {
            int key=Key(x,z);
            if(!blocks.TryGetValue(key,out var list))
            {
                if(!add)continue;
                blocks.Add(key,list=new List<InkboundEcho>());
            }
            if(add)list.Add(e);else list.Remove(e);
        }
    }

    void Remove(InkboundEcho r)
    {
        if(!r.Registered)return;
        r.Registered=false;Receivers--;
        if(r.Moving)moving.Remove(r);else Index(r,false);
        if(r.Active)wet.Remove(r);
    }
    void Query(InkboundDisturbanceSource s,Vector3 a,Vector3 b)
    {
        float radius=s.radius+(s.HasSweep?.198f:.105f);
        float speed=s.Velocity.magnitude;
        radius+=.063f*Mathf.Clamp01(speed/9);
        var min=Vector3.Min(a,b);var max=Vector3.Max(a,b);
        int x0=Cell(min.x-2*radius),x1=Cell(max.x+2*radius);
        int z0=Cell(min.z-2*radius),z1=Cell(max.z+2*radius);
        float pressure=Mathf.Clamp01(s.Intensity*Mathf.Lerp(.78f,1,Mathf.Min(1,speed*.21f)));
        serial++;
        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
        {
            if(!blocks.TryGetValue(Key(x,z),out var list))continue;
            foreach(var e in list)Consider(e,s,a,b,radius,pressure);
        }
        foreach(var e in moving)Consider(e,s,a,b,radius,pressure);
    }

    void Consider(InkboundEcho e,InkboundDisturbanceSource owner,Vector3 a,Vector3 b,float radius,float pressure)
    {
        if(e.Query==serial)return;
        e.Query=serial;
        LastQueries++;
        var bounds=e.Bounds;
        float r=radius*e.touchRadius/.88f;
        var nearest=InkboundDisturbanceSource.Closest(bounds.center,a,b);
        if(bounds.SqrDistance(nearest)>r*r)
        {
            // Angled segments near a wide object's corner can miss the centre projection.
            Vector3 point=bounds.ClosestPoint(nearest);
            nearest=InkboundDisturbanceSource.Closest(point,a,b);
            if(bounds.SqrDistance(nearest)>r*r)return;
        }
        if(!e.Active){e.Active=true;wet.Add(e);}
        e.ContactWith(owner,Time.frameCount,r,pressure,owner.Velocity,a,b);
    }
    void LateUpdate()
    {
        if(!Settings || !Settings.isActiveAndEnabled)return;
        if(!eye||!eye.isActiveAndEnabled)eye=Camera.main;
        if(eye && visitor)
        {
            var film=InkboundFinale.Current;
            Vector3 p=film&&film.Directing&&!film.Skipped?film.Framing-Vector3.up*.17f:visitor.position;
            var pos=eye.transform.position;
            Shader.SetGlobalVector(User,new Vector4(p.x,p.y+.17f,p.z,1));
            Shader.SetGlobalVector(Lens,new Vector4(pos.x,pos.y,pos.z,1));
            // Let foreground leaves part for a readable windup. Never reveal him through solid walls.
            Vector4 caster=Vector4.zero;
            if(encounter&&encounter.FightStarted&&encounter.elder&&!(film&&film.Directing))
            {
                var e=encounter.elder.transform.position;
                float d=(p-e).sqrMagnitude;
                if(d<24*24)
                {
                    var giant=CalligraphyInkAvatarUltimate.StreetGiant;
                    float g=giant?giant.StreetPresence(p,eye.transform.forward):0;
                    e.y+=1.16f+g*2.7f;
                    caster=new Vector4(e.x,e.y,e.z,(.86f+2.41f*g)*Mathf.InverseLerp(24*24,15*15,d));
                }
            }
            Shader.SetGlobalVector(Caster,caster);
        }
        if(Time.deltaTime<=0)return;
        foreach(var r in pending)
        {
            if(!r||!r.isActiveAndEnabled||r.Registered)continue;
            r.Prepare();r.Registered=true;Receivers++;
            if(r.Moving)moving.Add(r);else Index(r,true);
        }
        pending.Clear();
        LastQueries=0;
        var director=InkboundFinale.Current;
        bool bowing=director&&director.Playing&&director.FarewellTime>1.32f;
        foreach(var r in moving)r.Measure();
        foreach(var src in InkboundDisturbanceSource.Active)
        {
            if(bowing)break;
            if(!src || src.Intensity<.01f || !src.isActiveAndEnabled)continue;
            if(src.HasSweep)
            {
                int segments=Mathf.Min(6,Mathf.CeilToInt(Vector3.Distance(src.LastFrom,src.From)/.34f));
                for(int i=1;i<segments;i++)
                {
                    float f=i/(float)segments;
                    Query(src,Vector3.Lerp(src.LastFrom,src.From,f),Vector3.Lerp(src.LastTo,src.To,f));
                }
            }
            Query(src,src.From,src.To);
        }
        if(!eye)return;
        var focus=visitor?visitor.position:eye.transform.position;
        Stream.Begin(eye,focus,Settings);
        float step=Time.deltaTime*Settings.inkPlaybackSpeed;
        LiveParcels=0;
        int heavy=0;
        // Always serve close crossings before the avatar's distant fan, including every teacup.
        for(int pass=0;pass<2;pass++)
        for(int i=wet.Count-1;i>=0;i--)
        {
            var r=wet[i];
            float d=r.Bounds.SqrDistance(focus);
            bool close=d<12;
            if(close!=(pass==0))continue;
            bool visible=close||r.Bounds.SqrDistance(eye.transform.position)<34*34;
            bool high=close||visible&&d<11*11&&heavy<InkboundEcho.HighQualityBudget;
            if(high)heavy++;
            if(!r.Simulate(this,Time.frameCount,step,high,visible))wet.RemoveAt(i);
            else LiveParcels+=r.LiveSamples;
        }
        if(InkboundSumi.Current)InkboundSumi.Current.Feed(Stream,focus);
        Stream.End(step);
    }

    void OnDestroy()
    {
        if(instance==this)
        {
            instance=null;
            Shader.SetGlobalVector(User,Vector4.zero);
            Shader.SetGlobalVector(Caster,Vector4.zero);
        }
        Stream?.Dispose();
        Stream=null;
        waiting.RemoveWhere(r=>!r);
    }
}
