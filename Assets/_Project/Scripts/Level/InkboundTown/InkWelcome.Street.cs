using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static InkGesture;
using Object=UnityEngine.Object;

// Real townspeople only. Assign different reachable places once, then let each follow
// the corners of their own route. Neither a NavMeshAgent nor a rigidbody is added to echo scenery.
public sealed partial class InkWelcome:IDisposable
{
    const int CrowdSize=24;
    sealed class Walker
    {
        public NpcRoutine routine;
        public InkboundResidentPhase life;
        public InkboundDailyLifeDetails chore;
        public TalkGestures chat;
        public InkArms body;
        public SkinnedMeshRenderer skin;
        public Mesh original;
        public Vector3[] route;
        public Vector3 start,site,toward,rest,oldScale,serve,home;
        public Quaternion homeTurn;
        public int corner,beats;
        public float watch,walk,arrive=-1,clap=-1,rate,stride,bias,height,speed,distance,delay;
        public bool started,front,first,hasExpression,hasCup,fromLane;
        public Transform Root=>routine.transform;
        public Vector3 Here=>Root.position;
    }
    readonly List<Walker> cast=new(32);
    readonly Dictionary<Mesh,Mesh> expressions=new();
    readonly Vector3 hero,forward,right;
    readonly InkboundSpace stage;
    static readonly Vector3 Up=Vector3.up;
    readonly RaycastHit[] groundHits=new RaycastHit[12];
    readonly AudioClip[] claps=new AudioClip[8];
    readonly List<Vector3> sites=new(70);
    readonly List<Bounds> props=new(100);
    readonly Vector3[] corners=new Vector3[32];
    readonly NavMeshPath path=new();
    public int Front{get;private set;}
    public int Clapping{get;private set;}
    public int Saluting{get;private set;}
    public int PalmSamples{get;private set;}
    public float Opposed{get;private set;}=1;
    public float Inward{get;private set;}=1;
    public float CushionGap{get;private set;}
    public int Joined{get;private set;}
    public int Reached{get;private set;}
    public float SiteError{get;private set;}
    public int Walking{get;private set;}
    public int Expressions{get;private set;}
    public int Sounds{get;private set;}
    public int Fouls{get;private set;}
    public float Furthest{get;private set;}
    public float ClosestPair{get;private set;}=100;
    public float FirstPair{get;private set;}=-1;
    public float LargestStep{get;private set;}
    public float PalmGap{get;private set;}
    public float LatestArrival{get;private set;}
    public int People=>cast.Count;
    public string Who(int i)
    {
        var w=cast[i];
        return $"{w.routine.name} {w.routine.animator.name} {w.start} -> {w.site} actual={w.Here} dist={w.distance:F2} start={w.watch:F2} arrived={w.arrive:F2} beats={w.beats} smile={w.hasExpression}";
    }
    public InkWelcome(InkboundStage space,Camera eye)
    {
        hero=space.User.Foot;
        forward=space.PlayerFace;
        right=space.PlayerSide;
        stage=space.Street;
        for(int i=0;i<claps.Length;i++)claps[i]=Resources.Load<AudioClip>("FinalChapter/Sound/Clap"+i);
        // A seat or a cup should never turn into the centre of the receiving party.
        foreach(var e in Object.FindObjectsByType<InkboundEcho>())
        {
            var box=e.Bounds;
            if(e.Moving||box.SqrDistance(hero)>60||box.max.y-hero.y<.316f||box.min.y-hero.y>1.52f||
                box.size.x*box.size.z>44)continue;
            props.Add(box);
        }
        Seats();
        var list=new List<NpcRoutine>();
        foreach(var r in Object.FindObjectsByType<NpcRoutine>())
        {
            if(!r.enabled||r.Hidden||r.AtDoor||r.Scripted||!r.animator||!r.animator.isHuman||!r.GetComponent<InkboundResidentPhase>())continue;
            list.Add(r);
        }
        list.Sort((a,b)=>(a.transform.position-hero).sqrMagnitude.CompareTo((b.transform.position-hero).sqrMagnitude));
        var frame=eye?GeometryUtility.CalculateFrustumPlanes(eye):null;
        int stationary=0;
        foreach(var r in list)
        {
            float d=(r.transform.position-hero).magnitude;
            if(Front==CrowdSize)break;
            var w=new Walker{routine=r,life=r.GetComponent<InkboundResidentPhase>(),start=r.transform.position};
            w.site=w.start;
            w.bias=Mathf.Repeat(w.life.phase+cast.Count*.27183f,1);
            w.hasCup=w.life.cup&&w.life.cup.gameObject.activeSelf;
            if(d<23)
            {
                w.front=Route(w);
                if(!w.front&&stationary++>=8)continue;
            }
            else
            {
                // Borrow distant, unseen pedestrians when the scroll was opened on a quiet street.
                // Both ends of this move must be outside the elder's last shot.
                if(w.hasCup||r.SitWeight>.02f||frame==null||OnScreen(frame,w.start))continue;
                if(!EnterFromLane(w,frame))break;
                w.fromLane=w.front=true;
            }
            if(w.front)Front++;
            w.body=new InkArms(r.transform);
            w.skin=r.animator.GetComponentInChildren<SkinnedMeshRenderer>();
            w.chore=r.GetComponent<InkboundDailyLifeDetails>();
            w.chat=r.GetComponent<TalkGestures>();
            float wave=Front/(float)CrowdSize;
            w.watch=w.fromLane?0:.05f+.34f*w.bias;
            w.walk=w.watch+(r.SitWeight>.16f||w.hasCup?.83f:.18f)+.87f*wave+.38f*w.bias;
            w.rate=.356f+.154f*w.bias;
            w.stride=Mathf.Clamp(w.distance/(2.31f+.75f*wave),2.87f+.61f*w.bias,4.76f);
            w.height=Mathf.Clamp((r.animator.GetBoneTransform(HumanBodyBones.Head).position-
                r.animator.GetBoneTransform(HumanBodyBones.Hips).position).magnitude*2.57f,1.23f,1.92f);
            cast.Add(w);
            if(w.fromLane)Begin(w);
        }
    }

    static bool OnScreen(Plane[] frame,Vector3 point)=>
        GeometryUtility.TestPlanesAABB(frame,new Bounds(point+Up, new Vector3(1.24f,2.3f,1.24f)));

    bool EnterFromLane(Walker w,Plane[] frame)
    {
        // Prefer the inner row, alternating sides of the street. A lane is a straight,
        // walkable run to an empty place, never a shortcut through a building.
        foreach(var seat in sites)
        {
            if(cast.Exists(other=>Flat(other.site-seat).sqrMagnitude<1.039f))continue;
            var outwards=Flat(seat-hero).normalized;
            for(int attempt=0;attempt<4;attempt++)
            {
                float angle=attempt==0?0:attempt==1?37:attempt==2?-37:0;
                float length=attempt==3?3.4f:5.6f+3.6f*w.bias;
                var from=seat+Quaternion.AngleAxis(angle,Up)*outwards*length;
                if(!stage.Across(seat,from,out var entry,.24f)||OnScreen(frame,entry)||
                    cast.Exists(other=>Flat(other.start-entry).sqrMagnitude<1.44f))continue;
                entry.y=Floor(entry);
                w.home=w.start;w.homeTurn=w.Root.rotation;
                w.start=entry;w.site=seat;w.distance=Vector3.Distance(entry,seat);
                w.route=new[]{seat};
                return true;
            }
        }
        return false;
    }

    void Seats()
    {
        // Fill from the middle out, keeping the over-the-shoulder camera side open.
        for(int row=0;row<4;row++)
        for(int slot=0;slot<21;slot++)
        {
            int i=10+((slot+1)/2)*(slot%2==0?1:-1);
            float a=(i-10)*.206f+.071f*Mathf.Sin(row*6.531f+i*3.932f);
            float reach=2.17f+row*1.01f+.235f*Mathf.Sin(i*1.54f+row*3.421f);
            var p=hero+Rotate(forward,right,a)*reach;
            if(!InkboundSpace.Ground(p,out var foot,.86f)||(foot-p).sqrMagnitude>.54f)continue;
            if(!stage.Clear(hero+Up*1.44f,foot+Up*1.36f,.146f))continue;
            bool occupied=false;
            foreach(var box in props)
            {
                if(box.SqrDistance(foot+Up*.636f)<.117f||box.SqrDistance(foot+Up*1.23f)<.093f){occupied=true;break;}
            }
            if(!occupied)sites.Add(foot);
        }
    }

    bool Route(Walker w)
    {
        if(!InkboundSpace.Ground(w.start,out var start,.83f)||Flat(w.start-start).sqrMagnitude>.434f)return false;
        float best=float.PositiveInfinity;
        Vector3 bestPoint=w.start;
        foreach(var p in sites)
        {
            float penalty=0;
            foreach(var other in cast)
            {
                float gap=(p-other.site).sqrMagnitude;
                if(gap<1.039f){penalty=1000;break;}
                penalty+=.371f/Mathf.Max(1,gap);
            }
            if(penalty>200)continue;
            float alignment=Vector3.Dot(forward,Flat(p-hero).normalized);
            float value=Vector3.Distance(p,w.start)+.69f*Vector3.Distance(p,hero)-alignment*1.913f+penalty;
            if(value>=best)continue;
            best=value;bestPoint=p;
        }
        if(float.IsInfinity(best))return false;
        if(!NavMesh.CalculatePath(start,bestPoint,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)return false;
        int count=path.GetCornersNonAlloc(corners);
        if(count<1||count>=corners.Length||(corners[count-1]-bestPoint).sqrMagnitude>.291f)return false;
        Vector3 past=w.start;
        var route=new List<Vector3>(count+3);
        for(int k=0;k<count;k++)
        {
            Vector3 step=corners[k];
            if(!stage.Clear(past+Up*.95f,step+Up*.95f,.146f))return false;
            // Bypass the player's personal space when a route crosses from behind.
            var close=InkboundDisturbanceSource.Closest(hero,past,step);
            if(Flat(close-hero).sqrMagnitude<1.535f && Flat(hero-past).sqrMagnitude>1.535f)
            {
                var tangent=Vector3.Cross(Up,Flat(step-past).normalized);
                if(Vector3.Dot(close-hero,tangent)<0)tangent=-tangent;
                for(int branch=0;branch<2;branch++)
                {
                    var bypass=hero+tangent*(branch==0?1.84f:-1.84f);
                    if(!InkboundSpace.Ground(bypass,out var bend,.72f)||NavMesh.Raycast(past,bend,out _,NavMesh.AllAreas)||
                       NavMesh.Raycast(bend,step,out _,NavMesh.AllAreas)||Flat(bend-hero).sqrMagnitude<1.4f)continue;
                    w.distance+=Vector3.Distance(past,bend);
                    route.Add(bend);past=bend;break;
                }
            }
            w.distance+=Vector3.Distance(past,step);
            route.Add(step);past=step;
        }
        if(w.distance>22.5f)return false;
        w.route=route.ToArray();
        w.site=bestPoint;
        return true;
    }
    static Vector3 Flat(Vector3 d)=>new(d.x,0,d.z);
    float Floor(Vector3 p)
    {
        float y=p.y;
        int n=Physics.RaycastNonAlloc(p+Up*.427f,Vector3.down,groundHits,.973f,~0,QueryTriggerInteraction.Ignore);
        float near=2;
        for(int i=0;i<n;i++)
        {
            ref var h=ref groundHits[i];
            if(h.normal.y<.686f||h.distance>near||!h.collider.gameObject.isStatic&&
               (h.collider.GetComponentInParent<PlayerHealth>()||h.collider.GetComponentInParent<CalligraphyBossCombat>()))continue;
            near=h.distance;y=h.point.y;
        }
        return y;
    }
}
