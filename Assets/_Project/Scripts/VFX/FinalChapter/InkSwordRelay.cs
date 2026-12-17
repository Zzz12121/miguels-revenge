using UnityEngine;
using static InkGesture;

/// One continuous camera move. A, B and C have distinct courses in the local frame
/// of a uniform cubic spline. The same tips enter the elder's first three parries.
public sealed class InkSwordRelay
{
    public const float Launch=13.205f,FirstPass=14.242f,SecondPass=15.314f,Exit=16.257f;
    const float Beat=.342f;
    static readonly Vector3 Up=Vector3.up;
    readonly Vector3[] knots={
        new(.63f,.96f,17.6f),new(.96f,1.12f,12.1f),
        new(1.35f,1.31f,7.93f),new(1.16f,2.28f,1.11f),new(-.43f,10.84f,-6.94f),
        new(-1.24f,18.73f,-15.63f),new(8.87f,19.72f,-20.64f),
        new(19.23f,12.27f,-10.1f),new(17.72f,9.47f,6.63f),
        new(7.68f,9.65f,15.32f),new(-.19f,12.71f,13.46f),
        new(-.79f,7.13f,6.67f),new(.78f,1.4f,.39f),new(1.86f,1.33f,-6.1f),
        new(1.44f,2.11f,-11.3f)
    };
    public readonly bool LowStart,LowExit;
    public readonly Vector3 Axis,Side;
    public readonly float Clearance;
    public InkSwordRelay(InkboundStage stage)
    {
        // The scene may have been entered from any direction. Keep the reveal over
        // open paving when possible. Otherwise pick up the lead sword above the roof.
        var roof=InkboundTownInkSettings.Current.Sources;
        var origin=stage.Step;
        var desired=InkboundStage.Planar(stage.User.Foot-origin,stage.Face);
        float best=-100;
        for(int i=0;i<9;i++)
        {
            float angle=13.5f*((i+1)/2)*(i%2==1?1:-1);
            var axis=Quaternion.AngleAxis(angle,Up)*desired;
            var side=Vector3.Cross(Up,axis);
            bool low=!stage.Guard.Inside;
            for(int j=-3;j<=9&&low;j++)
            {
                var p=origin+axis*j+side*(j<0?.08f*j+.77f:1.28f);
                low=roof.Rooftop(p,.61f)<origin.y+2.76f;
                if(j>=1&&(p-stage.User.Foot).sqrMagnitude<.67f)low=false;
            }
            if(low)
            {
                var a=origin+axis*8.7f+Up*1.57f+side*1.25f;
                var b=origin+axis*1.64f+Up*2.96f+side*1.06f;
                low=stage.Street.Clear(a,b,.34f)&&stage.Street.Clear(b,origin-axis*3.8f+Up*7.4f,.36f);
            }
            bool descend=!stage.Guard.Inside;
            for(int j=4;j<=12&&descend;j++)
                descend=roof.Rooftop(origin+axis*j-side*.38f,.78f)<origin.y+6;
            float score=(low?7:0)+(descend?3:0)-Mathf.Abs(angle)*.044f;
            if(score<=best)continue;
            best=score;Axis=axis;Side=side;
            LowStart=low;LowExit=descend;
            if(low&&descend)break;
        }
        for(int i=0;i<knots.Length;i++)
        {
            var p=knots[i];
            if(i<=4&&!LowStart)p.y=i<3?11.4f:i==3?10.28f:14.39f;
            if(i>=10&&!LowExit)p.y=i==10?14.52f:i==11?10.94f:9.91f;
            knots[i]=origin+Axis*p.z+Side*p.x+Up*p.y;
        }
        // Only the camera must clear the real silhouette. A sword can peel off, perforate
        // a gallery and return. Raise all four supports of a span together for C2 motion.
        float clearance=100;
        for(int pass=0;pass<2;pass++)
        {
            clearance=100;
            for(int s=0;s<=68;s++)
            {
                float time=Mathf.Lerp(Launch,Exit,s/68f);
                float k=Parameter(time);
                var at=At(time);
                float floor=roof.Rooftop(at,.81f);
                if(floor<.1f)continue;
                float gap=at.y-floor;
                clearance=Mathf.Min(clearance,gap);
                if(pass==1||gap>=1.39f)continue;
                for(int j=(int)k-1;j<=(int)k+2;j++)knots[j].y+=1.39f-gap;
            }
        }
        Clearance=clearance;
    }

    static float Parameter(float t)=>Mathf.Clamp(2+(t-Launch)/Beat,1,11.999f);
    public Vector3 At(float t)
    {
        float k=Parameter(t);
        int i=(int)k;
        float u=k-i,v=1-u;
        float a=v*v*v,b=4-6*u*u+3*u*u*u,c=4-6*v*v+3*v*v*v,d=u*u*u;
        return (knots[i-1]*a+knots[i]*b+knots[i+1]*c+knots[i+2]*d)/6;
    }
    public Vector3 Heading(float t)=>(At(t+.093f)-At(t-.083f)).normalized;
    public static float Bank(float t)=>
        8-26*Gate(t,13.18f,13.971f)+51*Gate(t,13.968f,14.597f)
        -19*Gate(t,14.717f,15.282f)-41*Gate(t,15.287f,15.948f)+21*Gate(t,15.934f,16.365f);
    public static float Field(float t)=>
        54+14*Gate(t,13.22f,13.714f)-15*Pulse(t,13.881f,14.221f,14.261f,14.636f)
        -13*Pulse(t,14.991f,15.309f,15.34f,15.609f)+4*Gate(t,15.779f,16.26f);

    // The crossing blades share a composition for only a beat. Each arrives in
    // a different plane and continues moving independently after the hand-off.
    public Vector3 Tip(int id,float t)
    {
        float p=Gate(t,FirstPass-.252f,FirstPass+.247f);
        float q=Gate(t,SecondPass-.238f,SecondPass+.244f);
        float a=Gate(t,FirstPass+.039f,FirstPass+.753f);
        float b=Gate(t,SecondPass+.023f,SecondPass+.636f);
        float x,y,z;
        if(id==0)
        {
            x=-1.19f+.623f*Gate(t,13.23f,13.862f)+1.83f*p+5.9f*a;
            y=-.42f-.29f*Mathf.Sin(6*(t-Launch))+.87f*p+2.71f*a;
            z=3.42f+.32f*Mathf.Sin((t-Launch)*5.6f)+5.86f*a;
        }
        else if(id==1)
        {
            float come=1-Gate(t,13.668f,14.208f);
            x=1.348f-2.31f*p+come*6.11f+1.91f*q-6.82f*b;
            y=-.467f-come*2.87f+.228f*Mathf.Sin(t*6.14f)+.462f*q+2.19f*b;
            z=3.54f+come*5+.428f*Mathf.Cos(t*6.12f)+3.58f*b;
        }
        else
        {
            float come=1-Gate(t,14.831f,15.305f);
            x=1.241f-1.992f*q+come*7.817f+.76f*Gate(t,15.797f,16.287f);
            y=-.714f-come*1.13f+.28f*Mathf.Cos(t*7.3f)+.48f*Gate(t,15.59f,16.284f);
            z=3.48f+come*4.41f+.627f*Mathf.Cos(t*4.3f);
        }
        var f=Heading(t);
        var r=Vector3.Cross(Up,f).normalized;
        var h=Vector3.Cross(f,r);
        return At(t)+f*z+r*x+h*y;
    }
    public Vector3 Velocity(int id,float t)=>(Tip(id,t+.012f)-Tip(id,t-.012f))/.024f;
}
