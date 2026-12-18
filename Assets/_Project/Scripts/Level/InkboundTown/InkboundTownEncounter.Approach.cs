using UnityEngine;
using UnityEngine.AI;

public sealed partial class InkboundTownEncounter
{
    enum Approach { None, Street, Running, Waiting }
    Approach approach;
    InkboundSumi guideInk;
    Vector3 lastMark;
    float marked,nextMark,runTime,previousSpeed,meetAt;
    int runCorner;
    Vector3[] runPath;

    // West bank from the entrance arch, around the tree at the bridgehead, into the
    // widened market. The geometric shortest path would go through the shop interiors.
    static readonly Vector3[] BankToMarket={
        new(-14,0,-52),new(-13.48f,0,-46),new(-12.48f,0,-32),new(-12.35f,0,-25.7f),
        new(-13,0,-22.95f),new(-15.65f,0,-21.88f),new(-21.25f,0,-21.85f),
        new(-24.8f,0,-20.47f),new(-27.1f,0,-20.08f),new(-30.65f,0,-21.33f),
        new(-35.87f,0,-21.69f),new(-38.57f,0,-20.02f),new(-39.375f,0,-16)
    };

    void PrepareApproach()
    {
        if(gameObject.scene.name!=InkboundTownJourney.Scene)return;
        var exploration=GetComponent<InkboundExploration>();
        guideInk=InkboundSumi.At(this);
        lastMark=exploration&&exploration.entrance?exploration.entrance.position:player.transform.position;
        marked=nextMark=0;
        if(guideInk)
        {
            guideInk.GroundInk.ResetTrail();
            foreach(var point in BankToMarket)TraceTo(point);
            TraceTo(home);
        }
        elder.transform.rotation=Quaternion.LookRotation(Vector3.back);
        Health.Untouchable=true;
        approach=Approach.Street;
        State="市街候客";
        StopAgent();
    }

    // Fixed spacing through corners and long frames. The last part only appears as he runs.
    void TraceTo(Vector3 end)
    {
        if(!guideInk)return;
        Vector3 delta=Vector3.ProjectOnPlane(end-lastMark,Up);
        float length=delta.magnitude;
        if(length<.001f)return;
        var dir=delta/length;
        while(nextMark<marked+length)
        {
            guideInk.GroundInk.TrailStroke(lastMark+dir*(nextMark-marked),dir,nextMark);
            nextMark+=.76f;
        }
        marked+=length;
        lastMark=end;
    }

    internal bool CanMeetElder(float radius)
    {
        if(approach is Approach.Street or Approach.Running||Time.time<meetAt||!player||!elder||streets==null)return false;
        var here=elder.transform.position;
        var foot=player.transform.position;
        foot.y=player.FeetY;
        return (foot-here).sqrMagnitude<=radius*radius&&streets.Clear(here+Up,foot+Up,.15f);
    }

    void UpdateApproach()
    {
        if(approach==Approach.None||StoryDialogue.Active||GameUI.OverlayOpen)return;
        var foot=player.transform.position;
        foot.y=player.FeetY;
        var actor=elder.transform;
        if(approach==Approach.Street)
        {
            // Entering from a side lane or from behind should still start the chase.
            bool inStreet=Mathf.Abs(foot.x-home.x)<4.56f&&foot.z>=-17.3f&&foot.z<=home.z+2.4f;
            if(Mathf.Abs(foot.y-home.y)>2.5f||(!inStreet&&(foot-home).sqrMagnitude>121)||
               !streets.Clear(actor.position+Up*1.27f,foot+Up*1.12f,.13f))return;
            StartRun();
        }
        if(approach==Approach.Running)AdvanceRun();
        if(approach==Approach.Waiting)TurnTo(foot-actor.position,Time.time<meetAt?820:185);
    }

    void TurnTo(Vector3 direction,float degrees)
    {
        direction.y=0;
        if(direction.sqrMagnitude<.01f)return;
        var tr=elder.transform;
        tr.rotation=Quaternion.RotateTowards(tr.rotation,Quaternion.LookRotation(direction),degrees*Time.deltaTime);
    }

    void StartRun()
    {
        var from=elder.transform.position;
        // The rear court is straight through the market paifang (z=25), on this bank.
        var centre=new Vector3(home.x,home.y,36);
        if(InkboundSpace.Ground(centre,out var goal,2)&&
           NavMesh.CalculatePath(from,goal,NavMesh.AllAreas,route)&&route.status==NavMeshPathStatus.PathComplete)
            runPath=route.corners;
        else if(streets.Clear(from+Up,centre+Up,.4f))
            runPath=new[]{from,centre};
        else runPath=null;
        if(runPath==null||runPath.Length<2){WaitInCourt();return;}
        runTime=0;runCorner=1;
        approach=Approach.Running;
        State="穿街入庭";
        var brush=elder.brush;
        int run=System.Array.IndexOf(brush.animationStates,"run");
        if(run>=0)brush.PlayAnimation(run);
        if(brush.animator)
        {
            previousSpeed=brush.animator.speed;
            brush.animator.speed=1.52f;
        }
        if(guideInk)guideInk.Burst(from+Up*.21f,.88f,8);
        InkFoley.Play(InkFoley.Sound.Run,from,.82f,1.08f);
    }

    void AdvanceRun()
    {
        runTime+=Time.deltaTime;
        var actor=elder.transform;
        var here=actor.position;
        var heading=runPath[runCorner]-here;
        TurnTo(heading,1260);
        // Plant and pivot before pushing off, then brake in the last few strides.
        float remaining=Vector3.Distance(here,runPath[^1]);
        float speed=Mathf.Lerp(3.8f,14.7f,Mathf.SmoothStep(0,1,remaining/3.8f));
        float stride=speed*Mathf.Max(0,Mathf.Min(Time.deltaTime,runTime-.128f));
        while(stride>0&&runCorner<runPath.Length)
        {
            var goal=runPath[runCorner];
            float distance=Vector3.Distance(here,goal);
            here=Vector3.MoveTowards(here,goal,stride);
            TraceTo(here);
            if(stride<distance)break;
            stride-=distance;
            runCorner++;
        }
        var step=here-actor.position;
        actor.position=here;
        if(agent.enabled&&agent.isOnNavMesh)agent.nextPosition=here;
        if(guideInk&&step.sqrMagnitude>.0001f)
        {
            var wake=-step.normalized;
            guideInk.Fling(here+Up*.08f,wake*3.8f+Up*1.72f,.19f,
                Mathf.Clamp(Mathf.CeilToInt(step.magnitude*28),1,28),.36f);
        }
        if(runCorner>=runPath.Length)WaitInCourt();
    }

    void WaitInCourt()
    {
        StopRun();
        approach=Approach.Waiting;
        State="庭中待戰";
        meetAt=Time.time+.32f;
        StopAgent();
        var at=elder.transform.position;
        if(guideInk)guideInk.Pool(at,Vector3.back,.95f,1.35f,.83f,3.2f);
        InkFoley.Play(InkFoley.Sound.Wake,at,.54f,.93f);
    }

    void StopRun()
    {
        if(approach!=Approach.Running)return;
        runPath=null;
        var brush=elder.brush;
        if(brush.animator)brush.animator.speed=previousSpeed;
        StandQuietly();
    }

    internal void FinishApproach()
    {
        if(approach==Approach.None)return;
        StopRun();
        approach=Approach.None;
        meetAt=0;
        Health.Untouchable=false;
        if(guideInk)guideInk.GroundInk.FadeTrail();
    }
}
