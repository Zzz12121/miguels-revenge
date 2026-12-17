using UnityEngine;

/// Arc-length limited history sampled in world space. The newest, unsampled tip stays attached
/// to the animated object between knots. Discontinuities clear the strip before any draw call.
public sealed class InkTrail
{
    struct Knot
    {
        public Vector3 point;
        public float time,pressure;
    }
    readonly Knot[] points;
    int index,count;
    public float Interval=.025f,MaxStep=.4f,MaxJump=4;
    public int Count=>count;
    public float Length {get;private set;}
    public InkTrail(int capacity=88){points=new Knot[Mathf.Max(4,capacity)];}
    public void Clear(){index=count=0;Length=0;}
    int At(int age)=>(index+points.Length-age)%points.Length;

    public void Follow(float now,Vector3 tip,float pressure=1)
    {
        if(count!=0)
        {
            var prev=points[index];
            float sqr=(prev.point-tip).sqrMagnitude;
            if(now<prev.time || now-prev.time>.29f || sqr>MaxJump*MaxJump)Clear();
            else if(count==1 || now-points[At(1)].time>=Interval ||
                    (tip-points[At(1)].point).sqrMagnitude>=MaxStep*MaxStep)
            {
                index=(index+1)%points.Length;
                count=Mathf.Min(count+1,points.Length);
            }
        }
        if(count==0)count=1;
        points[index]=new Knot{point=tip,time=now,pressure=pressure};
    }

    public void Draw(InkStripBatch batch,float now,float life,float reach,float width,Color color,
        int kind,float seed,int maxPairs=48,float split=0)
    {
        Length=0;
        if(count<2||life<=0||reach<=0||color.a<.001f)return;
        // Large unique identifiers are suitable for phases, never spatial frequency.
        seed=Mathf.Repeat(seed,1);
        float firstAge=(now-points[index].time)/life;
        if(firstAge>1)return; // Other layers can outlive the core.
        int available=count;
        var before=points[index].point;
        for(int k=1;k<count;k++)
        {
            ref var q=ref points[At(k)];
            float arc=Vector3.Distance(q.point,before);
            if(now-q.time>life || Length+arc>=reach)
            {
                available=k+1;
                Length=Mathf.Min(reach,Length+arc);
                break;
            }
            Length+=arc;
            before=q.point;
        }
        if(Length<.016f || available<2)return;
        int pairs=Mathf.Min(available,maxPairs);
        if(!batch.Reserve(pairs))return;
        Color dye=color;
        float lengthFactor=Mathf.Clamp01(Length/Mathf.Max(.08f,width*3.2f));
        Vector3 right=Vector3.zero;
        float cumulative=0;
        Vector3 prev=points[index].point;
        var stamp=new Vector4(kind,seed,firstAge,now);
        for(int j=0;j<pairs;j++)
        {
            // Downsample distant blades by walking the same time history, never by bridging a reset.
            int k=(j*(available-1))/(pairs-1);
            var sample=points[At(k)];
            Vector3 a=points[At(Mathf.Max(0,k-1))].point;
            Vector3 b=points[At(Mathf.Min(k+1,available-1))].point;
            var p=sample.point;
            if(j>0&&j<pairs-1)
            {
                // Compact five-tap filter on the interior only. Keep the leading grip
                // physically attached, easing the cusp left as it banks out of a parry.
                var newer=points[At(Mathf.Max(0,k-2))].point;
                var older=points[At(Mathf.Min(available-1,k+2))].point;
                p=kind is InkStripBatch.Blade or InkStripBatch.Silk?(p*6+(a+b)*4+newer+older)*.0625f:p*.58f+(a+b)*.21f;
            }
            float segment=Vector3.Distance(p,prev);
            if(cumulative+segment>reach)
            {
                p=Vector3.Lerp(prev,p,Mathf.Clamp01((reach-cumulative)/Mathf.Max(.0001f,segment)));
                segment=Vector3.Distance(p,prev);
            }
            cumulative+=segment;
            prev=p;
            var normal=batch.Normal(p,b-a);
            if(Vector3.Dot(right,normal)<0)normal=-normal;
            right=j==0?normal:Vector3.Lerp(right,normal,.63f).normalized;
            float age=Mathf.Clamp01((now-sample.time)/life);
            float u=Mathf.Clamp01(cumulative/Mathf.Max(.02f,Mathf.Min(Length,reach)));
            if(j==pairs-1)u=1;
            float breadth=(1-.79f*u)*(.81f+.19f*Mathf.Cos(9*u+seed));
            breadth*=.94f+.25f*Mathf.Sin(Mathf.PI*u);
            float fade=(1-age*age)*lengthFactor;
            p+=right*(width*split*Mathf.Sin(u*(8+seed)+now*1.65f+seed*6.283f)*Mathf.Sin(Mathf.PI*u));
            dye.a=color.a*fade*sample.pressure;
            batch.Pair(p,right*(width*breadth*(.33f+.67f*sample.pressure)),u,dye,stamp);
        }
    }
}
