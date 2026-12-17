using UnityEngine;
using UnityEngine.AI;
using static InkboundBrushArts;

/// The combat clock runs only in the town, on the existing encounter. One decision at the
/// end of each recovery, one committed action at a time. Background residents are never targets.
public sealed partial class InkboundTownEncounter
{
    static readonly Vector3 Up=Vector3.up;
    readonly float[] nextCast=new float[Library.Length];
    readonly Vector3[] corners=new Vector3[128];
    NavMeshPath route;
    InkboundSpace streets;
    int lastArt=-1,previousArt=-1,chain,corner,steps;
    bool linking,observed;
    Vector3 lastFoot,reaction;
    float releaseAt,breakAt;
    public int Chains{get;private set;}
    public int Links{get;private set;}
    public int LongestChain{get;private set;}
    public int Breathers{get;private set;}
    public float ShortestBreak{get;private set;}=10;

    void ObserveStep(Vector3 foot)
    {
        var delta=foot-lastFoot;lastFoot=foot;
        delta.y=0;
        float dt=Time.deltaTime;
        var stride=observed&&dt>0&&delta.sqrMagnitude<1?Vector3.ClampMagnitude(delta/dt,8.3f):Vector3.zero;
        reaction=Vector3.Lerp(reaction,stride,1-Mathf.Exp(-dt*7.31f));
        observed=true;
    }

    // Decide at release, never while the last strike is still dangerous.
    // At most three phrases before the elder gives up initiative. There is always
    // a readable wind-up after a link, even if the preceding swing missed.
    void FinishPhrase(Vector3 from,Vector3 target)
    {
        releaseAt=Time.time;
        var delta=target-from;
        float range=Vector3.ProjectOnPlane(delta,Up).magnitude;
        var a=elder.TownArts;
        bool safe=player&&!player.IsDead&&!player.IsKnockedDown&&Mathf.Abs(delta.y)<1.21f;
        bool link=chain>0&&chain<3&&a&&safe&&range<5.03f&&
            lastArt is 0 or 10 or 11 or 12 or 13 or 14 or 15;
        if(link)
        {
            linking=true;
            RestTime=lastArt switch{11 or 14=>.038f,13 or 15=>.057f,_=>.087f};
        }
        else
        {
            linking=false;
            bool held=chain>=2||lastArt is 2 or 4 or 6 or 7 or 9 or 16;
            if(held)
            {
                Breathers++;
                RestTime=Mathf.Max(.342f,Library[lastArt].recovery);
                breakAt=Time.time;
            }
            chain=0;
        }
        decision=Time.time+RestTime;
    }
    float stuck,holdGround,advance,pressUntil;
    public int LastArt=>lastArt;
    public int CourseCorrections {get;private set;}
    public float LastFanRadius {get;private set;}
    public bool Resting=>Time.time<decision&&!awaitingRecovery;
    public float RestTime {get;private set;}
    public float NextUse(int index)=>nextCast[index];

    void ResetPlan()
    {
        route??=new NavMeshPath();
        System.Array.Clear(nextCast,0,nextCast.Length);
        lastArt=previousArt=-1;
        chain=corner=steps=0;
        Chains=Links=LongestChain=Breathers=0;
        linking=observed=false;
        lastFoot=reaction=Vector3.zero;releaseAt=breakAt=-1;
        ShortestBreak=10;
        holdGround=stuck=repath=advance=pressUntil=0;
        if(elder.TownArts)elder.TownArts.LightPressure=false;
        StopAgent();
    }
    void StopAgent()
    {
        if(!agent.enabled||!agent.isOnNavMesh)return;
        if(!agent.isStopped)agent.isStopped=true;
        // Jump and aerial throws have their own motion. Never choose an upper storey mid-flight.
        if(Mathf.Abs(agent.nextPosition.y-elder.transform.position.y)<.9f)
            agent.nextPosition=elder.transform.position;
    }

    void ReadStreet(Vector3 from,Vector3 to)
    {
        var gap=to-from;
        var lane=Vector3.ProjectOnPlane(gap,Up);
        float range=lane.magnitude;
        var face=range>.001f?lane/range:elder.transform.forward;
        bool sight=streets.Clear(from+Up*1.19f,to+Up*1.09f,.181f);
        bool awakened=Finale&&Finale.Awakened;
        bool pursue=advance>0&&range>4.83f&&Time.time<pressUntil;
        bool eligible=!pursue&&(sight||!awakened&&elder.TownArts)&&range<=maximumCastDistance&&Mathf.Abs(gap.y)<2.54f;
        float stop=awakened?3.16f:2.31f;
        bool closing=!sight||range>stop||Mathf.Abs(gap.y)>1.8f;
        var direction=face;
        if(closing)direction=Course(from,to,face);
        var body=elder.transform;
        Vector3 pivot=eligible&&Time.time>decision-.19f?face:direction;
        if(pivot.sqrMagnitude>.01f)
            body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(pivot),353*Time.deltaTime);
        if(eligible && Time.time>=decision && Vector3.Dot(body.forward,face)>.936f && !player.IsKnockedDown)
        {
            int id;
            if(awakened)
                id=UnknownScrollPickup.Has(player)&&range<=3.57f?13:-1;
            else if(elder.TownArts)
                id=Consider(from,to,face,range,sight);
            else id=range<=elder.meleeDistance?2:Casts%2;
            if(id>=0&&Launch(id,range))return;
            // A moving target can take the last choice out of reach. Try again after a short step.
            decision=Time.time+.087f;
        }
        var foot=from;
        if(closing&&direction.sqrMagnitude>.001f&&Time.time>=holdGround)
        {
            float stride=elder.MovementSpeed*Time.deltaTime;
            if(range>maximumCastDistance||!sight||pursue)stride*=1.18f;
            if(awakened)stride*=.731f;
            if(Vector3.Dot(direction,body.forward)>.07f)foot=Walk(from,direction,stride);
        }
        else if(!closing&&!awakened&&sight&&range>1.1f&&Time.time>=holdGround)
        {
            // Keep the distance punishable. The recovery still lasts the full duration,
            // but a short side step carries the elder's weight into the following guard.
            float left=decision-Time.time;
            float age=Time.time-releaseAt;
            if(releaseAt>0&&!linking&&left>.035f&&age>.047f)
            {
                float heading=lastArt is 2 or 7 or 16?-1:1;
                if((Chains&1)==1)heading=-heading;
                float load=InkGesture.Pulse(age,.038f,.139f,RestTime-.093f,RestTime);
                var across=Vector3.Cross(Up,face)*heading;
                float length=load*Mathf.Clamp(RestTime*1.62f,.67f,1.18f)*Time.deltaTime;
                if(length>.0001f)
                {
                    Vector3 tangent=(across+face*(range>2.01f?.18f:-.072f)).normalized;
                    foot=Walk(from,tangent,length);
                }
            }
        }
        advance=Mathf.Max(0,advance-(foot-from).magnitude);
        elder.FollowStreet(foot);
        agent.nextPosition=foot;
    }

    bool Launch(int id,float range)
    {
        if(!elder.CastEncounterSkill(id,id==2&&!elder.TownArts))return false;
        if(breakAt>0)
        {
            ShortestBreak=Mathf.Min(ShortestBreak,Time.time-breakAt);breakAt=-1;
        }
        if(linking&&Time.time-releaseAt<.249f)Links++;
        else{chain=0;Chains++;}
        linking=false;
        var move=Library[id];
        previousArt=lastArt;
        lastArt=id;
        nextCast[id]=Time.time+move.cooldown;
        // Once a brush shot is out, close the gap before releasing another. Distance travelled
        // (rather than distance to the hero) also works when chasing around the end of a quay.
        advance=range>5.31f&&(id is 0 or 1 or 4 or 5 or 8)?Mathf.Clamp(range*.466f,3.65f,6.93f):0;
        pressUntil=Time.time+move.end+2.13f;
        chain++;
        LongestChain=Mathf.Max(LongestChain,chain);
        RestTime=move.recovery;
        if(id==9)UltimateTriggered=true;
        Casts++;
        State=move.title;
        awaitingRecovery=true;
        decision=float.PositiveInfinity;
        StopAgent();
        repath=0;
        return true;
    }

    int Consider(Vector3 from,Vector3 to,Vector3 face,float distance,bool sight)
    {
        var side=Vector3.Cross(Up,face);
        bool landing=InkboundSpace.Ground(to,out var target,1.31f)&&(target-to).sqrMagnitude<.83f;
        bool even=landing&&Mathf.Abs(target.y-from.y)<.77f;
        Vector3 torso=from+Up*1.25f;
        bool wide=streets.Clear(torso,torso+side*2.451f,.389f)&&streets.Clear(torso,torso-side*2.451f,.389f);
        bool sky=streets.Clear(torso,from+Up*6.691f,.578f)&&streets.Clear(to+Up,to+Up*6.691f,.578f);
        bool threat=Health.Health<=Health.maxHealth*ultimateHealthThreshold;
        if(threat&&!UltimateTriggered&&distance>=Library[9].near&&distance<=Library[9].far&&sky&&wide&&even&&
           RoomToSummon(from,face,distance))return 9;

        int pick=-1;
        float best=-1;
        float away=Vector3.Dot(reaction,face);
        float orbit=Mathf.Abs(Vector3.Dot(reaction,side));
        bool closeLink=linking&&Time.time-releaseAt<.249f;
        for(int i=0;i<Library.Length;i++)
        {
            if(i is 3 or 9||Time.time<nextCast[i]||i==lastArt)continue;
            if(closeLink&&chain>=2&&i is 1 or 2 or 4 or 7 or 8)continue;
            var a=Library[i];
            if(distance<a.near||distance>a.far)continue;
            // Casts can cross scenery. Choose a legible wind-up when the actor is behind
            // a screen, and require an actual place to stand only for a landing.
            if(!sight && i is 2 or 13 or 14 or 15 or 16)continue;
            float score=i switch
            {
                0=>distance>=12?1.33f:.71f,
                1=>distance>=9?1.471f:1.02f,
                2 when even&&wide=>1.83f,
                4 when landing=>sky&&wide?1.558f:1.42f,
                5 when even=>sight?1.3f:1.895f,
                6 when even=>sky?1.33f:1.14f,
                7 when even=>wide?1.52f:1.077f,
                8 when landing=>sight?1.42f:1.76f,
                10 when even=>1.434f,
                11 when (wide||streets.Across(from,from-face*2.314f,out _))=>distance<1.35f?1.95f:threat?1.53f:1.16f,
                12 when even&&distance<=12.41f=>distance>8?1.744f:1.42f,
                13 when Mathf.Abs(from.y-to.y)<1.51f=>wide?.986f:1.75f,
                14 when even=>orbit>1.34f?2.69f:wide?1.72f:1.45f,
                15 when even=>away>.93f?2.88f:!wide?2.07f:1.53f,
                16 when even=>distance<1.9f||orbit>1.77f?2.229f:wide?1.432f:1.208f,
                _=>0
            };
            if(score<=0)continue;
            if(lastArt==11&&i is 5 or 10 or 12)score+=.59f;
            if(i==13&&(previousArt==2||lastArt==10)&&distance<2.88f)score+=.77f;
            if(lastArt is 6 or 12&&i==2)score+=.37f;
            if(lastArt==0&&i==1)score*=.49f;
            if(closeLink)
            {
                if(i is 14 or 15 or 16)score+=.76f;
                if(lastArt==14&&i is 10 or 15)score+=.871f;
                if(lastArt==15&&i is 14 or 16)score+=.889f;
                if(lastArt==13&&i==14)score+=.667f;
                if(lastArt==11&&i==15)score+=1.138f;
                if(i is 1 or 2 or 4 or 7 or 8)score*=.48f;
            }
            else if(i>=14&&previousArt>=14&&lastArt>=14)score*=.31f;
            if(previousArt==i)score*=.47f;
            // Small deterministic variation between commitments, independent of frame rate.
            float phase=(Casts+1)*1.618034f+i*2.39996f;
            score*=1+.171f*Mathf.Cos(phase)+.061f*Mathf.Sin(phase*3.67f);
            if(score<=best)continue;
            pick=i;best=score;
        }
        return pick;
    }

    bool RoomToSummon(Vector3 p,Vector3 face,float distance)
    {
        Vector3 behind=p-face*3.65f;
        if(!streets.Clear(p+Up*2.2f,behind+Up*2.2f,1.15f)||
           !streets.Clear(behind+Up*1.81f,behind+Up*17,1.46f))return false;
        const float radius=11.2f;
        // Leave at least one continuous escape route beyond the marked arc.
        Vector3 axis=Vector3.Cross(Up,face);
        var centre=p+face*Mathf.Min(distance,radius);
        float step=Mathf.Min(3.92f,distance*.77f+.51f);
        if(!streets.Across(centre,centre+axis*step,out _)&&!streets.Across(centre,centre-axis*step,out _)&&
           !streets.Across(centre,p+face*(radius+1.5f),out _))return false;
        LastFanRadius=radius;
        return true;
    }
    Vector3 Course(Vector3 from,Vector3 to,Vector3 direct)
    {
        if(Time.time>=repath)
        {
            repath=Time.time+Mathf.Clamp(repathInterval,.113f,.497f);
            steps=corner=0;
            if(InkboundSpace.Ground(to,out var target,3.12f)&&InkboundSpace.Ground(from,out var origin)&&
               NavMesh.CalculatePath(origin,target,NavMesh.AllAreas,route))
            {
                steps=route.GetCornersNonAlloc(corners);
                if(steps>1)corner=1;
            }
            if(steps<2||route.status!=NavMeshPathStatus.PathComplete)IncompletePaths++;
        }
        while(corner<steps)
        {
            Vector3 d=Vector3.ProjectOnPlane(corners[corner]-from,Up);
            if(d.sqrMagnitude>.063f)return d.normalized;
            corner++;
        }
        return direct;
    }
    Vector3 Walk(Vector3 from,Vector3 direction,float stride)
    {
        var step=Mathf.Min(.317f,stride);
        int tries=stuck>.19f?9:5;
        for(int j=0;j<tries;j++)
        {
            float tilt=j==0?0:(j%2==0?-1:1)*((j+1)/2)*24;
            var dir=j==0?direction:Quaternion.AngleAxis(tilt,Up)*direction;
            var goal=from+dir*step;
            if(!InkboundSpace.Ground(goal,out var dest,.74f))continue;
            var diff=Vector3.ProjectOnPlane(dest-from,Up);
            if(Vector3.Dot(diff,dir)<step*.47f||diff.sqrMagnitude>step*step*1.5625f||Mathf.Abs(dest.y-from.y)>.44f)continue;
            if(NavMesh.Raycast(from,dest,out _,NavMesh.AllAreas)||!streets.Clear(from+Up,dest+Up,.361f))continue;
            if(j!=0)CourseCorrections++;
            stuck=0;
            return dest;
        }
        stuck+=Time.deltaTime;
        if(stuck>.33f){repath=0;holdGround=Time.time+.073f;stuck=0;}
        return from;
    }
}
