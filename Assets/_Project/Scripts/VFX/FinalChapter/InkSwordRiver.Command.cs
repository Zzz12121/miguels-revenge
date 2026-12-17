using UnityEngine;
using static InkGesture;
using static InkBladeBatch;

public sealed partial class InkSwordRiver
{
    public Vector3 Guide,Pointing;
    readonly InkTrail fingertip=new(46){Interval=.012f,MaxJump=.573f,MaxStep=.051f};

    // Two banks of three staggered sweeps. The inner swords begin to pivot on the hand
    // before the tips of the wings have finished rising.
    Vector3 Unfurl(int i,float t,float q,int band,float u,out Vector3 aim)
    {
        float side=(band&1)==0?1:-1;
        int tier=band/2;
        float height=Gate(t,10.26f+.38f*u,11.513f+.29f*u);
        float release=Gate(t,12.861f+u*.483f,13.374f+u*.64f);
        float sweep=.29f*Mathf.Sin(6*u+q*1.1f+t*1.079f)+.32f*Mathf.Sin(14*u-3*t+side);
        float x=(.51f+u*(23.69f-3.431f*tier)+sweep)*side;
        float y=5.197f+(2-tier)*2.173f+u*(3.67f+6.7f*height)
            +1.68f*Mathf.Sin(u*7.03f+t*.583f)+.714f*q+side*.371f;
        y+=.48f*Mathf.Sin(t*3.6f+u*11+side)+.39f*Mathf.Sin(i*11.47f);
        y+=tier==2?Mathf.Sin(u*9.36f+1.27f)*.76f:0;
        float z=-4.46f+2.19f*tier+u*u*6.91f+q*.864f+Mathf.Sin(u*6.84f+side+t)*1.27f;
        var point=space.User.Foot+bank*x+Up*y+stream*z;
        var sweepUp=(bank*(side*(.186f+.634f*u+.067f*q))+Up*(1.27f-u*.528f)+stream*(sweep+.346f*Salt(i))).normalized;
        var pursue=(stream+Up*(.28f+.37f*q)-bank*(x*.041f)).normalized;
        aim=Vector3.Slerp(sweepUp,pursue,Gate(t,11.717f+.321f*u,12.937f+.167f*u));
        return point+aim*(release*(9.47f+2*q))+Up*(height*(t-11.4f)*(.614f+.31f*q));
    }

    void Dodge(float t)
    {
        if(t<10.54f||t>11.823f||space.RetreatLength<.1f)return;
        for(int j=0;j<3;j++)
        {
            float snap=InkboundStage.Flee+.015f+.127f*j;
            if(before<snap&&t>=snap)retreat.Stamp(j,t);
        }
        var foot=actor.transform.position;
        var q=foot+Up*1.046f;
        retreat.Draw(t,.651f,new Color(.27f,.328f,.377f),.98f,new Vector4(q.x,q.y,q.z,.39f));
        var along=(space.Step-space.Start).normalized;
        var flank=Vector3.Cross(Up,along);
        float breath=Pulse(t,10.547f,10.706f,11.098f,11.672f);
        for(int j=0;j<36;j++)
        {
            float seed=Salt(j),s=Golden(j);
            float u=Mathf.InverseLerp(10.546f+s*.427f,11.283f+s*.38f,t);
            float alpha=Mathf.Sin(u*Mathf.PI)*breath;
            if(alpha<.015f)continue;
            var p=Vector3.Lerp(space.Start,foot,s);
            p+=flank*((j%2==0?1:-1)*(.091f+.594f*seed+u*.366f));
            p+=Up*(.047f+.147f*seed+.173f*u+Mathf.Pow(seed,6)*1.013f);
            float spread=.177f+.34f*seed+.286f*u;
            var tone=j%5==1?Chalk(.537f*alpha):Soot(alpha*.856f);
            plumes.Drift(p,spread,spread*.796f,seed*5.81f,tone,s,u,t,j%3==1);
            if(j%3==1)
            {
                var end=Vector3.Lerp(p,foot+Up*(.368f+seed*1.22f),.66f);
                var a=p+Up*(.068f+.48f*seed)+flank*seed*.38f;
                var b=Vector3.Lerp(a,end,.67f)+along*.087f;
                Filament(plumes,a,b,b-flank*.52f,end,0,1,.062f*alpha,tone,InkStripBatch.Hair,seed,19);
            }
        }
        if(before<11.084f&&t>=11.084f)InkboundSumi.Current?.Swirl(foot+Up*.39f,along*6.21f,.56f,.18f);
    }

    void Call(float t)
    {
        float command=Pulse(t,11.748f,12.172f,13.096f,13.372f);
        float end=Pulse(t,34.97f,36.171f,39.36f,39.583f);
        float strength=Mathf.Max(command,end);
        if(strength<=0)return;
        var knot=Guide+Pointing*.035f;
        var a=Vector3.Cross(Pointing,bank);
        if(a.sqrMagnitude<.001f)return;
        a.Normalize();
        var b=Vector3.Cross(a,Pointing);
        float fast=Pulse(t,12.691f,13.072f,13.096f,13.252f);
        float flare=.0044f+.0112f*fast+.006f*end;
        fingertip.Follow(t,knot,strength);
        fingertip.Draw(contact,t,.26f,.59f,.031f,Hue(3,.971f*strength),InkStripBatch.Blade,.486f,26);
        var glow=new Vector4(InkStripBatch.Mote,.54f,.51f,t);
        contact.Billow(knot,flare*2.28f,flare*2.46f,t,new Color(1.86f,1.31f,.48f,.328f*strength),glow);
        contact.Billow(knot,flare,flare,t,Chalk(strength),glow);
        var glint=Pointing*(.046f+.018f*Mathf.Cos(t*16));
        Line(contact,knot-glint*.43f,knot+glint,b,.0026f,Chalk(strength),.166f,InkStripBatch.Blade);
        for(int i=0;i<13;i++)
        {
            float seed=Golden(i);
            float phase=Mathf.Repeat(t*.814f+seed,1);
            var dir=Rotate(a,b,t*3.71f+seed*Turn);
            var toward=Vector3.Cross(Pointing,dir);
            float gap=(1-phase)*(.267f+.162f*Salt(i));
            var p=knot+dir*gap-Pointing*gap*.58f;
            var tint=Hue(3,strength*Mathf.Sin(Mathf.PI*phase));
            if(i%3==0)tint=Chalk(tint.a);
            float r=.004f+.005f*seed;
            contact.Card(p,toward*r,dir*r*1.22f,tint,new Vector4(InkStripBatch.Foil,seed,phase,t));
            if(i%2==0)
                Filament(contact,knot,knot+Pointing*.047f+dir*gap*.568f,
                    knot-Pointing*gap+toward*.038f+dir*gap*.79f,p,0,1,.005f,
                    Fade(tint,.717f),InkStripBatch.Hair,seed,12);
        }
        if(fast>.01f)
        {
            float dart=Gate(t,13.006f,13.182f);
            var hit=knot+Pointing*(.173f+dart*2.31f);
            Line(contact,knot,hit,b,.013f,Chalk(fast),.56f,InkStripBatch.Blade);
        }
    }
}
