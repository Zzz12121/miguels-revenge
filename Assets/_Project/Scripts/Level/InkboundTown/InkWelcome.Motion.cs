using UnityEngine;
using UnityEngine.AI;
using static InkGesture;
using Object=UnityEngine.Object;

public sealed partial class InkWelcome
{
    Walker near,second;
    bool settled;
    float lastClap=-2;
    public Vector3 Gaze {get;private set;}
    public Vector3 Response {get;private set;}
    public bool FaceReady=>near!=null;
    public bool Answering=>second!=null;
    public float VoiceAt {get;private set;}=-1;
    public void Step(float time,float dt)
    {
        if(dt<=0)return;
        if(time>=13.95f)DismissCat();
        for(int i=0;i<cast.Count;i++)
        {
            Walker w=cast[i];
            if(!w.routine||time<w.watch)continue;
            if(!w.started)Begin(w);
            float t=time-w.watch;
            if(w.hasCup)
            {
                float h=Gate(t,0,.56f);
                w.life.cup.position=Vector3.Lerp(w.serve,w.rest,h);
                w.life.cup.localScale=w.oldScale*(1-Gate(t,.33f,.631f));
                if(t>.636f&&w.life.cup.gameObject.activeSelf)w.life.cup.gameObject.SetActive(false);
            }
            if(time<w.walk)continue;
            if(w.arrive<0)
            {
                if(w.front&&Advance(w,i,dt,time))continue;
                w.arrive=time;
                w.routine.ScriptedSpeed=0;
                w.clap=time+.257f+w.bias*.38f;
                if(w.front)
                {
                    Joined++;
                    float error=Flat(w.Here-w.site).magnitude;
                    if(error<.48f)Reached++;
                    SiteError=Mathf.Max(error,SiteError);
                    LatestArrival=Mathf.Max(time,LatestArrival);
                    if(w.distance>.4f)Walking++;
                }
                else w.clap=Mathf.Max(w.clap,4.21f+2.41f*w.bias);
            }
            Turn(w,hero-w.Here,dt*201);
        }
        if(time>4.92f&&!settled)
        {
            near=Choose(null,false)??Choose(null,true);
            if(near!=null)
            {
                near.first=true;
                VoiceAt=Mathf.Max(5.28f,time+.105f);
                second=Choose(near,false)??Choose(near,true);
                settled=true;
            }
        }
        if(time>=5.28f&&VoiceAt<0)VoiceAt=5.28f;
        for(int i=0;i<cast.Count;i++)
        {
            var w=cast[i];
            if(!w.front||w.arrive<0||!w.routine)continue;
            for(int j=0;j<i;j++)
            {
                var k=cast[j];
                if(!k.front||k.arrive<0||!k.routine)continue;
                ClosestPair=Mathf.Min(ClosestPair,Vector3.Distance(w.Here,k.Here));
            }
        }
    }

    Walker Choose(Walker prior,bool cutaway)
    {
        Walker chosen=null;
        float best=100;
        foreach(var w in cast)
        {
            if(w==prior||!w.routine||w.arrive<0||!w.body.Mapped)continue;
            var spot=w.Here;
            if(!cutaway&&((spot-hero).sqrMagnitude>211||!stage.Clear(hero+Up*1.29f,spot+Up*1.32f,.138f)))continue;
            float cost=Vector3.Distance(hero,spot)-(w.hasExpression?1.14f:0)+
                (w.front?0:1.26f)-.87f*Vector3.Dot(forward,Flat(spot-hero).normalized);
            if(prior!=null)
            {
                float d=Vector3.Distance(prior.Here,spot);
                cost+=Mathf.Abs(d-2.51f)*.727f;
                if(prior.original&&prior.original==w.original)cost+=2.98f;
            }
            if(cost<best){best=cost;chosen=w;}
        }
        return chosen;
    }
    void Begin(Walker w)
    {
        w.started=true;
        w.routine.Scripted=true;
        w.routine.ScriptedSpeed=0;
        if(w.fromLane)w.Root.SetPositionAndRotation(w.start,Quaternion.LookRotation(Flat(w.site-w.start)));
        else w.start=w.Here;
        if(w.hasCup)
        {
            w.serve=w.life.cup.position;
            w.rest=w.Here+w.Root.forward*.48f+Up*.873f;
            w.oldScale=w.life.cup.localScale;
        }
        w.life.enabled=false;
        if(w.chore)w.chore.enabled=false;
        if(w.chat)w.chat.enabled=false;
        if(w.front&&w.route.Length>1&&InkboundSpace.Ground(w.Here,out var pos,.76f)&&
            !NavMesh.Raycast(pos,w.route[1],out _,NavMesh.AllAreas)&&
            stage.Clear(w.Here+Up,w.route[1]+Up,.179f))w.corner=1;
        if(!w.skin)return;
        w.original=w.skin.sharedMesh;
        if(!w.original)return;
        if(!expressions.TryGetValue(w.original,out var smile))
        {
            smile=Smile(w.original,w.routine.animator.name);
            expressions.Add(w.original,smile);
        }
        if(smile)
        {
            w.skin.sharedMesh=smile;
            w.hasExpression=true;
            Expressions++;
        }
    }

    static void Turn(Walker w,Vector3 direction,float degrees)
    {
        direction.y=0;
        if(direction.sqrMagnitude<.0001f)return;
        var rot=Quaternion.LookRotation(direction);
        w.Root.rotation=Quaternion.RotateTowards(w.Root.rotation,rot,degrees);
    }
    bool Advance(Walker w,int id,float dt,float time)
    {
        Vector3 p=w.Here;
        while(w.corner<w.route.Length&&Flat(w.route[w.corner]-p).sqrMagnitude<.0064f)w.corner++;
        if(w.corner>=w.route.Length)return false;
        Vector3 goal=w.route[w.corner];
        Vector3 travel=Flat(goal-p);
        float remaining=travel.magnitude;
        var dir=travel.normalized;
        Turn(w,dir,dt*418);
        float speed=w.stride*Gate(Vector3.Dot(w.Root.forward,dir),-.383f,.892f);
        if(w.corner==w.route.Length-1)speed*=Mathf.Lerp(.24f,1,Gate(remaining,0,1.22f));
        Vector3 nudge=Vector3.zero;
        for(int i=-1;i<cast.Count;i++)
        {
            if(i==id)continue;
            var other=i<0?null:cast[i];
            if(other!=null&&(!other.routine||!other.started))continue;
            Vector3 relative=Flat((other==null?hero:other.Here)-p);
            float r=relative.magnitude,space=i<0?1.03f:.72f;
            if(r>space+.33f||r<.001f)continue;
            float push=1-Gate(r,space*.65f,space+.33f);
            var apart=-relative/r;
            var side=Vector3.ProjectOnPlane(apart,dir);
            if(side.sqrMagnitude<.008f)side=Vector3.Cross(dir,Up);
            nudge+=push*(side.normalized*.867f+apart*.36f);
            if(i<id&&Vector3.Dot(dir,apart)<-.61f)speed*=1-.69f*push;
        }
        w.speed=Mathf.MoveTowards(w.speed,speed,dt*10.8f);
        float step=Mathf.Min(remaining,Mathf.Min(.32f,w.speed*dt));
        var heading=(dir+Vector3.ClampMagnitude(nudge,1.12f)*Gate(remaining,.12f,.84f)).normalized;
        if(!Supported(p,heading,step,out var next)&&!Supported(p,dir,step,out next))
        {
            w.delay+=dt;
            w.routine.ScriptedSpeed=0;
            if(w.delay<.62f)return true;
            Fouls++;return false;
        }
        w.delay=0;
        float distance=Flat(next-p).magnitude;
        w.routine.ScriptedSpeed=distance/dt;
        LargestStep=Mathf.Max(LargestStep,Vector3.Distance(next,p));
        w.Root.position=next;
        Furthest=Mathf.Max(Furthest,(w.start-next).magnitude);
        return time<10.34f;
    }

    bool Supported(Vector3 p,Vector3 d,float step,out Vector3 next)
    {
        next=p+d*step;
        if(!InkboundSpace.Ground(next,out var surface,.61f)||Flat(surface-next).sqrMagnitude>.025f)return false;
        float y=Floor(surface);
        if(Mathf.Abs(y-p.y)>.427f)return false;
        next.y=Mathf.MoveTowards(p.y,y,step*.63f+.012f);
        if(!stage.Clear(p+Up*.93f,next+Up*.93f,.126f))return false;
        return true;
    }

    public void Dispose()
    {
        DismissCat();
        foreach(var w in cast)
        {
            w.body.Dispose();
            if(!w.started||!w.routine)continue;
            if(w.hasExpression&&w.skin)w.skin.sharedMesh=w.original;
            if(w.life)
            {
                w.life.enabled=true;
                if(w.hasCup&&w.life.cup)
                {
                    w.life.cup.localScale=w.oldScale;
                    w.life.cup.gameObject.SetActive(true);
                }
            }
            if(w.chore)w.chore.enabled=true;
            if(w.chat)w.chat.enabled=true;
            if(w.fromLane)w.Root.SetPositionAndRotation(w.home,w.homeTurn);
            w.routine.ResumeRoutine();
        }
        foreach(var smile in expressions.Values)if(smile)Object.Destroy(smile);
        expressions.Clear();
        cast.Clear();
    }
}
