using UnityEngine;
using UnityEngine.AI;

/// Solid occlusion and walkable support for the painted town. Echoes may move through a
/// brush stroke. Never infer that the building containing a cup is itself permeable.
public sealed class InkboundSpace
{
    readonly Transform hero,elder;
    readonly RaycastHit[] hits=new RaycastHit[48];
    public InkboundSpace(Transform hero,Transform elder){this.hero=hero;this.elder=elder;}

    bool Solid(Collider c)=>c && (!hero || !c.transform.IsChildOf(hero)) &&
        (!elder || !c.transform.IsChildOf(elder)) && !c.GetComponentInParent<InkboundEcho>();
    public float Length(Vector3 from,Vector3 dir,float distance,float radius=.17f)
    {
        if(distance<.001f)return 0;
        int n=Physics.SphereCastNonAlloc(from,radius,dir,hits,distance,~0,QueryTriggerInteraction.Ignore);
        float free=distance;
        for(int i=0;i<n;i++)
        {
            ref var h=ref hits[i];
            if(h.distance<free && Solid(h.collider))free=Mathf.Max(0,h.distance-.03f);
        }
        return n<hits.Length?free:0;
    }
    public bool Clear(Vector3 from,Vector3 to,float radius=.17f)
    {
        Vector3 d=to-from;
        float length=d.magnitude;
        return length<.001f||Length(from,d/length,length,radius)>=length-.001f;
    }
    public static bool Ground(Vector3 p,out Vector3 foot,float search=1.6f)
    {
        foot=p;
        var map=InkboundTownInkSettings.Current;
        if(map&&map.PracticeFloor)
        {
            var bounds=map.PracticeFloor.bounds;
            foot=bounds.ClosestPoint(p);
            return (foot-p).sqrMagnitude<=search*search;
        }
        if(!NavMesh.SamplePosition(p,out var surface,search,NavMesh.AllAreas))return false;
        foot=surface.position;
        return true;
    }
    // During a transformed technique, only the two planted stances require support.
    // We still require a valid navigable destination with foot and head clearance.
    public bool Landing(Vector3 from,Vector3 to,out Vector3 end)
    {
        if(!Ground(to,out end,.77f)||Mathf.Abs(end.y-from.y)>1.36f||
            Vector3.ProjectOnPlane(end-to,Vector3.up).sqrMagnitude>.26f)return false;
        if(hero&&Vector3.ProjectOnPlane(end-hero.position,Vector3.up).sqrMagnitude<.96f)return false;
        for(int j=0;j<8;j++)
        {
            Vector3 d=Quaternion.AngleAxis(j*45,Vector3.up)*Vector3.forward;
            if(Length(end+Vector3.up*1.05f,d,.31f,.171f)<.29f)return false;
        }
        return true;
    }
    public bool Across(Vector3 from,Vector3 to,out Vector3 end,float width=.44f)
    {
        end=from;
        if(!Ground(from,out var start)||!Ground(to,out var stop))return false;
        if((Vector3.ProjectOnPlane(stop-to,Vector3.up)).sqrMagnitude>.26f||
            (!FlatPractice&&NavMesh.Raycast(start,stop,out _,NavMesh.AllAreas)))return false;
        if(!Clear(start+Vector3.up,stop+Vector3.up,width))return false;
        end=stop;return true;
    }
    static bool FlatPractice=>InkboundTownInkSettings.Current && InkboundTownInkSettings.Current.PracticeFloor;
    public float Sector(Vector3 foot,Vector3 face,float half,float maximum)
    {
        Vector3 high=foot+Vector3.up;
        float r=maximum;
        for(int i=-6;i<=6;i++)
        {
            var d=Quaternion.AngleAxis(half*i/6,Vector3.up)*face;
            r=Length(high,d,r,.41f);
            if(!FlatPractice&&NavMesh.Raycast(foot,foot+d*r,out var edge,NavMesh.AllAreas))
                r=Mathf.Min(r,Mathf.Max(0,edge.distance-.22f));
            if(r<4)break;
        }
        return r;
    }
}
