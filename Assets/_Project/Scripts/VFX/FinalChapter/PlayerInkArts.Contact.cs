using System.Collections.Generic;
using UnityEngine;
using static InkGesture;

internal interface ISwordArtTarget
{
    void ReceiveSwordArt(Vector3 delta,float lift);
}

// Actors with authored movement keep their own ground, wall and arena constraints.
// Sample the same displacement curve regardless of frame rate or hit stop.
internal struct SwordArtRecoil
{
    Vector3 travel;
    float elapsed, duration, peak, initialHeight;
    public bool Active=>elapsed<duration;
    public float Height {get;private set;}
    public Vector3 Travel=>travel;
    public float Peak=>peak;

    public void Begin(Vector3 delta,float lift)
    {
        travel=delta;
        initialHeight=Height;
        elapsed=0;
        peak=lift;
        duration=lift>0?.38f:.265f;
    }

    public Vector3 Advance(float dt)
    {
        if(!Active)return Vector3.zero;
        float a=elapsed/duration;
        elapsed=Mathf.Min(duration,elapsed+dt);
        float b=elapsed/duration;
        Height=initialHeight*(1-b)+4*peak*b*(1-b);
        // A slash throws immediately. The flower accelerates inward before settling.
        float fraction=peak>0?(b-a)*(2-a-b):Ease(b)-Ease(a);
        return travel*fraction;
    }

    public Vector3 AdvanceWithLift(float dt)
    {
        float oldHeight=Height;
        Vector3 step=Advance(dt);
        return step+Vector3.up*(Height-oldHeight);
    }
}

public sealed partial class PlayerInkArts
{
    readonly RaycastHit[] tests=new RaycastHit[40];
    readonly Collider[] overlap=new Collider[80];
    readonly HashSet<IDamageable> first=new(14), second=new(14);
    static readonly Vector3 up=Vector3.up;
    int serial;
    bool rang,answered;
    Vector3 oldGrip,oldEdge,oldFloor;
    public float Inflicted {get;private set;}
    public int Handled {get;private set;}
    public int Impacts {get;private set;}
    public int Contacts {get;private set;}
    public const int Petals=5;
    const float CutGuardReach=1.55f;
    const float CutGuardRadius=1.25f;
    const float LotusPullDistance=3.1f;
    const float LotusStopDistance=1.35f;
    public int Dispersed {get;private set;}
    Vector3 previousWard;

    // Sweep both objects over the same time interval. A fast arrow can cross a moving
    // petal between rendered frames, even when neither endpoint overlaps it.
    static bool Crosses(Vector3 a,Vector3 b,Vector3 u,Vector3 v,float radius,out Vector3 hit)
    {
        var offset=a-u;
        var velocity=(b-a)-(v-u);
        float t=Mathf.Clamp01(-Vector3.Dot(offset,velocity)/Mathf.Max(.000001f,velocity.sqrMagnitude));
        hit=Vector3.Lerp(a,b,t);
        return (offset+velocity*t).sqrMagnitude<=radius*radius;
    }
    internal static bool ScatterIncoming(Vector3 a,Vector3 b,float radius)
    {
        return ward&&ward.Playing&&Time.deltaTime>0&&ward.TryScatter(a,b,radius);
    }
    // Wide beams and waves already have live geometry. Test only the blade or
    // the five real petal positions against that geometry, never the whole ring.
    internal static PlayerInkArts Ward=>ward&&ward.Playing&&Time.deltaTime>0?ward:null;
    internal int GuardPoints=>Motion==Form.Lotus?(Frame>=3&&Frame<=57.2f?Petals:0):
        Motion==Form.Return&&Frame>=15&&Frame<=32?3:Frame>=9&&Frame<=37?2:1;
    internal Vector3 GuardPoint(int index)=>Motion==Form.Lotus?Petal(index,Frame):
        index==2?ReturnSpray(Frame):Floor+up*1.02f+Face*(CutGuardReach*index);
    internal float GuardSize=>Motion==Form.Lotus?.813f:CutGuardRadius;

    // The swordsman steps back on the second cut. Carry the ink forward from the turn
    // so the follow-up can still catch the target thrown by the first slash.
    internal Vector3 ReturnSpray(float frame)
    {
        float t=Gate(frame,15,32);
        return Birth+up*(1.42f-.55f*t)+Face*Mathf.Min(Reach,Mathf.Lerp(.86f,3.95f,t));
    }
    bool TryScatter(Vector3 a,Vector3 b,float radius)
    {
        if(Motion==Form.Lotus)
        {
            if(Frame<3||Prior>57.2f)return false;
            float range=7.9f+radius;
            if((InkboundDisturbanceSource.Closest(Birth+up,a,b)-Birth-up).sqrMagnitude>range*range)return false;
            for(float f=Mathf.Max(3,Prior),end=Mathf.Min(Frame,57.2f);f<end;)
            {
                float g=Mathf.Min(f+1.5f,end);
                var start=Vector3.Lerp(a,b,Mathf.InverseLerp(Prior,Frame,f));
                var finish=Vector3.Lerp(a,b,Mathf.InverseLerp(Prior,Frame,g));
                for(int i=0;i<Petals;i++)
                    if(Crosses(start,finish,Petal(i,f),Petal(i,g),radius+.813f,out var hit))
                        return Scatter(hit);
                f=g;
            }
            return false;
        }
        // The leading cut extends ahead of the body only while the blade is out.
        var from=previousWard+up*1.02f;
        var to=Floor+up*1.02f;
        if(Crosses(a,b,from,to,radius+CutGuardRadius,out var p))return Scatter(p);
        if(Motion==Form.Return && Frame>=15 && Prior<=32 &&
           Crosses(a,b,ReturnSpray(Prior),ReturnSpray(Frame),radius+CutGuardRadius,out p))return Scatter(p);
        var lead=Face*CutGuardReach;
        return Frame>=9&&Prior<=37&&Crosses(a,b,from+lead,to+lead,radius+CutGuardRadius,out p)&&Scatter(p);
    }
    internal bool Scatter(Vector3 point)
    {
        Dispersed++;
        stance.Scatter(point);
        return true;
    }

    bool Obstacle(Collider s)=>s&&!s.transform.IsChildOf(transform)&&!s.GetComponentInParent<InkboundEcho>();
    float SafeStride(Vector3 along,float step)
    {
        var foot=Floor;
        float r=body.radius*.963f;
        var low=foot+up*(r+.217f);
        var high=foot+up*(body.height-r-.02f);
        float margin=body.skinWidth+.017f;
        int n=Physics.CapsuleCastNonAlloc(low,high,r,along,tests,step+margin,~0,QueryTriggerInteraction.Ignore);
        if(n==tests.Length)return 0;
        for(int i=0;i<n;i++)
        {
            ref var h=ref tests[i];
            if(h.normal.y>.68f||!Obstacle(h.collider))continue;
            step=Mathf.Min(step,Mathf.Max(0,h.distance-margin));
        }
        if(step<.0001f)return 0;
        // A solid cliff lip must arrest a dash even if a player normally can jump off it.
        Vector3 ahead=foot+along*(step+r*.68f);
        n=Physics.RaycastNonAlloc(ahead+up*.39f,Vector3.down,tests,.87f,~0,QueryTriggerInteraction.Ignore);
        if(n==tests.Length)return 0;
        for(int i=0;i<n;i++)
        {
            ref var h=ref tests[i];
            if(h.normal.y<.61f||!Obstacle(h.collider)||h.collider.GetComponentInParent<IDamageable>()!=null)continue;
            if(h.collider.gameObject.layer==4)continue; // Water
            return step;
        }
        return 0;
    }
    float Space(Vector3 p,Vector3 d,float length)
    {
        int n=Physics.RaycastNonAlloc(p,d,tests,length,~0,QueryTriggerInteraction.Ignore);
        if(n==tests.Length)return 0;
        for(int i=0;i<n;i++)
        {
            ref var h=ref tests[i];
            if(!Obstacle(h.collider)||h.collider.GetComponentInParent<IDamageable>()!=null)continue;
            length=Mathf.Min(length,h.distance);
        }
        return length;
    }
    void BeginContacts()
    {
        if(Motion!=Form.Return){serial=0;Inflicted=0;Contacts=Impacts=Dispersed=0;}
        first.Clear();second.Clear();rang=answered=false;
        oldFloor=Birth;
        Reach=Motion==Form.Cascade?8.19f:Motion==Form.Lotus?6.45f:2.34f;
        if(Motion==Form.Return)Reach=Space(Birth+up*1.02f,Face,3.95f);
    }
    // Both the display and the sweep ask for the same point, including the unequal height and phase.
    public Vector3 Petal(int i,float f)
    {
        float a=i*1.256637f-.691f;
        float start=Gate(f,3+i,16), throwOut=Gate(f,16,26.6f),draw=Gate(f,28,35);
        float fling=Gate(f,34,45-i*.438f);
        float gather=Gate(f,45,57.2f);
        float radius=.46f+start*.91f+throwOut*2.007f-draw*1.64f;
        float turn=a+f*.033f+Gate(f,14,30)*2.33f+Gate(f,31,49)*3.93f+gather*2.7f;
        float rise=1.102f+Mathf.Sin(a*2+turn*1.47f)*(.164f+.228f*start);
        var anchor=Birth+Face*.27f;
        Vector3 outwards=Rotate(Face,Side,turn);
        var fountain=anchor+outwards*radius+up*rise;
        float fan=(i-2)*.435f;
        var cross=anchor+Face*(5.48f+.58f*Mathf.Cos(a))+Side*(fan*2.57f)+up*(1.14f+.59f*Mathf.Sin(a));
        var needle=Vector3.Lerp(fountain,cross,fling)+up*(Mathf.Sin(fling*Mathf.PI)*(.63f-i*.181f));
        var folded=anchor+outwards*.738f+up*(1.48f+.282f*Mathf.Cos(a));
        return Vector3.Lerp(needle,folded,gather);
    }
    public float Wave(float frame)=>Reach*Gate(frame,40.6f,49.6f);
    internal void Resolve(Vector3 grip,Vector3 edge)
    {
        if(!Playing||Time.deltaTime<=0||Frame==Prior)return;
        if(Prior<0){oldGrip=grip;oldEdge=edge;oldFloor=Floor;}
        var floor=Floor;
        if(Motion==Form.Dash||Motion==Form.Return)
        {
            bool returning=Motion==Form.Return;
            float start=returning?15:12,end=returning?32:34;
            if(Frame>=start&&Prior<=end)
            {
                // Split a long dropped frame at the start/end of contact, never extend into the dry tail.
                float a=Mathf.InverseLerp(Prior,Frame,start);
                float b=Mathf.InverseLerp(Prior,Frame,end);
                Vector3 src=Vector3.Lerp(oldFloor,floor,a)+up*1.02f;
                Vector3 dest=Vector3.Lerp(oldFloor,floor,b)+up*1.02f;
                float extension=returning?.69f:.64f;
                Sweep(src,dest+Face*extension,.681f,Current.power);
                if(returning)Sweep(ReturnSpray(Prior),ReturnSpray(Frame),.98f,Current.power);
                int steps=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(edge,oldEdge)*3),1,24);
                for(int k=0;k<=steps&&Playing;k++)
                {
                    float t=Mathf.Lerp(a,b,k/(float)steps);
                    Vector3 h=Vector3.Lerp(oldGrip,grip,t),tip=Vector3.Lerp(oldEdge,edge,t);
                    Sweep(h,tip+(tip-h).normalized*.345f,.375f,Current.power);
                }
            }
        }
        else if(Motion==Form.Lotus)
        {
            bool town=InkboundTownInkSettings.Current;
            for(int i=0;i<Petals&&Playing;i++)
            {
                float from=Mathf.Max(Prior,16),end=Mathf.Min(Frame,46);
                for(float a=from;a<end&&Playing;)
                {
                    float b=Mathf.Min(end,a+1.9f);
                    if(a<32)b=Mathf.Min(32,b);
                    else if(a<34)b=Mathf.Min(34,b);
                    var u=Petal(i,a);var v=Petal(i,b);
                    if(town)InkPerforations.Current?.Trace(u,v,.229f,Vector3.Distance(u,v)*60/((b-a)*Current.duration),flower:true);
                    if(a<32||a>=34)Sweep(u,v,a<32?.81f:.91f,Current.power,a>=34,town);
                    a=b;
                }
            }
        }
        else
        {
            if(Frame<=41||Prior<41)Reach=Space(floor+up*.83f,Face,8.19f);
            if(Frame>=38.1f&&Prior<=41.3f)
            {
                var a=floor+up*1.34f;
                Sweep(a,a+Face*Mathf.Min(Reach,3.69f)-up*.49f,1.01f,Current.power);
            }
            if(Frame>=40.6f&&Prior<49.6f)
            {
                var a=floor+up*.57f;
                Sweep(a+Face*Wave(Prior),a+Face*Wave(Frame),1.153f,CascadeWaveDamage,true);
            }
        }
        oldFloor=floor;oldGrip=grip;oldEdge=edge;
    }
    void Sweep(Vector3 a,Vector3 b,float radius,float damage,bool later=false,bool through=false)
    {
        int n=Physics.OverlapCapsuleNonAlloc(a,b,radius,overlap,~0,QueryTriggerInteraction.Collide);
        var found=overlap;
        if(n==overlap.Length)
        {
            found=Physics.OverlapCapsule(a,b,radius,~0,QueryTriggerInteraction.Collide);
            n=found.Length;
        }
        var seen=later?second:first;
        for(int i=0;i<n&&Playing;i++)
        {
            var c=found[i];
            if(!c||c.transform.IsChildOf(transform))continue;
            var victim=c.GetComponentInParent<IDamageable>();
            if(victim==null||victim.IsDead||!(victim is Component owner)||!owner||seen.Contains(victim)||
                !CalligraphyWorldIsolation.Allows(owner.transform)||InkboundBrushArts.LimbProxy(owner,c)||
                owner.GetComponentInParent<InkboundEcho>())continue;
            var delta=b-a;
            var near=a+delta*Mathf.Clamp01(Vector3.Dot(c.bounds.center-a,delta)/Mathf.Max(.0001f,delta.sqrMagnitude));
            var point=c is MeshCollider mesh&&!mesh.convex?c.bounds.ClosestPoint(near):c.ClosestPoint(near);
            var from=Floor+up*1.13f;
            var ray=point-from;
            if(!through&&Space(from,ray.normalized,ray.magnitude)+.026f<ray.magnitude)continue;
            if(Motion==Form.Cascade&&Vector3.Dot(point-from,Face)<-.31f)continue;
            seen.Add(victim);Handled++;
            var elder=owner.GetComponentInParent<CalligraphyBossCombat>();
            var health=elder?elder.encounterHealth:victim as BossHealth;
            if(health&&(health.Invulnerable||health.Untouchable||health.Health<=health.SurvivalFloor))continue;
            if(elder&&elder.TownArts&&elder.TownArts.Playing&&elder.TownArts.ActionId==11&&
                elder.TownArts.Clock>.371f&&elder.TownArts.Clock<.74f)continue;
            int number=Motion==Form.Lotus?3:Motion==Form.Cascade?4:2;
            if(elder&&elder.TryEvade(cast,number))continue;
            float before=Life(victim);
            int previousHits=HitCount(victim);
            using var attack=CalligraphyAttackContext.Enter(cast,number,++serial,voiced:true);
            float dealt=SkillDamageCap.Deal(this,victim,damage*WeaponSkillBalance.Sword,point);
            if(dealt<=0||!Playing||(previousHits>=0 && owner && previousHits==HitCount(victim)))continue;
            if(before>=0&&owner)dealt=before-Life(victim);
            if(dealt<.0001f)continue;
            Contacts++;Connects++;Inflicted+=dealt;
            if(Motion!=Form.Cascade&&owner&&!victim.IsDead&&(!health||health.Health>health.SurvivalFloor))
                ApplySwordImpact(owner,elder,later);
            bool heavy=Motion==Form.Cascade&&!later||Motion==Form.Return;
            if(elder && elder.brush && !elder.IsDead)
            {
                // The upper-body response is independent of displacement and windup interruption.
                float hand=Motion==Form.Return||later?-1:1;
                Vector3 cut=Motion==Form.Cascade?Face-up*.72f:Face*.79f+Side*(.91f*hand);
                if(Motion==Form.Lotus&&later)cut=Floor-elder.transform.position;
                elder.brush.YieldToCut(cut,heavy,hand);
                var ink=InkboundSumi.At(elder);
                if(ink)ink.Slash(point,cut.normalized,heavy);
            }
            bool strike=later?!answered:!rang;
            if(strike)
            {
                if(later)answered=true;else rang=true;
                Impacts++;
                if(PlayerHitFeedback.Enabled)
                    CombatHitStop.Request(later?.031f:Current.stop,.048f,.117f);
                stance.Contact(point,heavy);
            }
            melee.ReportSkillHit(dealt,victim,point,heavy);
        }
    }
    void PlanSwordImpact(Vector3 position,bool later,out Vector3 displacement,out float lift)
    {
        displacement=Vector3.zero;
        lift=0;
        if(Motion==Form.Lotus)
        {
            // Only the forward bloom draws enemies in. The orbit can still break a windup.
            if(later)
            {
                var toPlayer=Vector3.ProjectOnPlane(Floor-position,up);
                float distance=Mathf.Clamp(toPlayer.magnitude-LotusStopDistance,0,LotusPullDistance);
                displacement=toPlayer.normalized*distance;
            }
        }
        else if(Vector3.Dot(position-Birth,Face)>.01f)
        {
            bool returning=Motion==Form.Return;
            displacement=Face*(returning?2.9f:2.4f);
            lift=returning?.9f:.68f;
        }
    }
    // A killing hit disables the motor inside TakeDamage, before Sweep can launch it.
    // Only carry an enemy defeated by this cast through its own death animation.
    internal static SwordArtRecoil DefeatRecoil(Component owner)
    {
        var attack=CalligraphyAttackContext.Current;
        if(!ward||!ward.Playing||attack.cast!=ward.cast||attack.skill is not (2 or 3)||
           !(owner is IDamageable target)||owner.GetComponentInParent<SkeletonCentipedeBossAI>())return default;
        bool later=ward.second.Contains(target);
        if(!later&&!ward.first.Contains(target))return default;
        ward.PlanSwordImpact(owner.transform.position,later,out var delta,out var lift);
        SwordArtRecoil arc=default;
        if(delta.sqrMagnitude>=.0001f)arc.Begin(ward.ClipRecoil(owner.transform,delta),lift);
        return arc;
    }
    void ApplySwordImpact(Component owner,CalligraphyBossCombat elder,bool later)
    {
        if(owner.GetComponentInParent<SkeletonCentipedeBossAI>())return;
        PlanSwordImpact(owner.transform.position,later,out var displacement,out var lift);
        if(elder)
        {
            elder.ReceiveSwordArt(displacement,lift);
            return;
        }
        if(displacement.sqrMagnitude<.0001f)return;
        if(owner is ISwordArtTarget target)
        {
            target.ReceiveSwordArt(ClipRecoil(owner.transform,displacement),lift);
            return;
        }
        if(!(owner is EnemyHealth) || !owner.TryGetComponent<ThirdPersonController>(out var mover) ||
           !mover.isActiveAndEnabled)return;

        // Launch owns horizontal speed until landing, so ordinary ground braking cannot
        // erase the pull. Give returning petals a shallow hop instead of a second uppercut.
        if(lift>0)
            mover.Launch(mover.LaunchVelocityTo(owner.transform.position+displacement,lift));
        else
        {
            const float drawTime=.27f;
            mover.Launch(displacement/drawTime-up*(mover.gravity*drawTime*.5f));
        }
    }
    // Custom enemies move their own transforms. Sweep the whole proposed path once,
    // including during a long frame, before handing movement back to each actor.
    Vector3 ClipRecoil(Transform victim,Vector3 delta)
    {
        float length=delta.magnitude;
        var heading=delta/length;
        int n=Physics.SphereCastNonAlloc(victim.position+up*.88f,.37f,heading,tests,length+.04f,~0,QueryTriggerInteraction.Ignore);
        if(n==tests.Length)return Vector3.zero;
        for(int i=0;i<n;i++)
        {
            ref var hit=ref tests[i];
            if(hit.transform.IsChildOf(victim)||hit.normal.y>.68f||hit.collider.GetComponentInParent<InkboundEcho>())continue;
            length=Mathf.Min(length,Mathf.Max(0,hit.distance-.04f));
        }
        return heading*length;
    }
    // These encounters count successful hits instead of health. A block or recovery
    // window must not count as an accepted sword hit or start forced movement.
    static int HitCount(IDamageable target)=>target switch
    {
        TrainingDummy dummy=>dummy.Hits,
        MonkSparring monk=>monk.Rounds,
        TigerBeast tiger=>tiger.Hits,
        _=>-1
    };
    static float Life(IDamageable target)=>target switch
    {
        EnemyHealth e=>e.Health,
        ZombieFisherman zombie=>zombie.Health,
        BossHealth b=>b.Health,
        CalligraphyBossCombat c=>c.Health,
        _=>-1
    };
}
