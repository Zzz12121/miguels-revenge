using UnityEngine;
using static InkGesture;

/// Same elder, animated hands, quill, face, sounds and hit gate as the original incarnation.
/// Town-only choreography stays on the street with two low sweeps and a stamped point of impact.
public sealed partial class CalligraphyInkAvatarUltimate
{
    // Owned by the caster for this scene only. Never capture input or force a new facing.
    internal static CalligraphyInkAvatarUltimate StreetGiant {get;private set;}
    internal float StreetPresence(Vector3 playerPosition,Vector3 sight)
    {
        if(!townDissolve||cleaned||!avatar)return 0;
        Vector3 aim=entryBoss+Vector3.up*2.6f-playerPosition;
        float visible=Gate(Vector3.Dot(aim.normalized,sight),.26f,.8f);
        return visible*(1-Gate(aim.magnitude,16,24))*Gate(Age,.08f,1.32f)*
            (CurrentPhase==Phase.Dissolve?1-Gate(phaseClock,0,1.2f):1);
    }
    InkStripBatch townWash;

    float nextSpray,stampedAt;

    void ConfigureTown(CalligraphyBossCombat.InkAvatarUltimateSettings source)
    {
        if(InkboundSpace.Ground(entryBoss,out var onStreet))groundY=onStreet.y;
        const float radius=11.2f;
        float target=Vector3.ProjectOnPlane(entryPlayer-entryBoss,Vector3.up).magnitude;
        s=new CalligraphyBossCombat.InkAvatarUltimateSettings();
        StreetGiant=this;
        s.roarSeconds=2.13f;
        s.avatar.material=source.avatar.material;
        s.avatar.size=12+radius*.463f;
        s.avatar.distanceBehind=3.65f;
        s.avatar.appearSeconds=1.82f;
        s.avatar.dissolveSeconds=1.38f;
        s.avatar.opacity=.874f;
        s.avatar.flowStrength=1.11f;
        s.avatar.robeAmplitude=1.4f;
        s.sweep.angle=84;
        s.sweep.radius=radius;
        s.sweep.brushLengthMultiplier=1;
        s.sweep.trajectoryWidth=.714f;
        s.sweep.contactHeight=1.54f;
        s.sweep.seconds=1.355f;
        s.sweep.interval=.419f;
        s.sweep.firstDamage=Mathf.Min(18,source.sweep.firstDamage);
        s.sweep.secondDamage=Mathf.Min(21,source.sweep.secondDamage);
        s.sweep.firstKnockback=s.sweep.secondKnockback=false;
        s.slam.seconds=1.84f;
        s.slam.forwardDistance=Mathf.Clamp(target,2.2f,radius*.87f);
        s.slam.radius=Mathf.Clamp(radius*.34f,1.7f,3.2f);
        s.slam.damage=Mathf.Min(28,source.slam.damage);
        s.sea.fadeSeconds=.6f;
        s.roarShake=new(.033f,.31f,11);
        s.summonShake=new(.059f,.24f,15);
        s.firstSweepShake=new(.059f,.245f,18);
        s.secondSweepShake=new(.078f,.256f,19);
        s.slamShake=new(.257f,.39f,21);
        townWash=new InkStripBatch(transform,"鎮畫 • 疊峰與逆筆",12412,4);

        townWash.PrepareDrift();
    }

    void TownImpact(Vector3 point)
    {
        stampedAt=Age;
        InkPerforations.Current?.Trace(point+Vector3.up*10.4f,point,1.53f,34);
        var spot=entryBoss+forward*s.slam.forwardDistance;
        spot.y=groundY+.06f;
        ImpactPoint=spot;
        float distance=Vector3.ProjectOnPlane(player.transform.position-spot,Vector3.up).magnitude;
        if(distance<s.slam.radius && player.FeetY<groundY+1.31f)
            Hit(s.slam.damage,player.transform.position-spot,"被鎮畫巨筆震倒",Vector2.zero);
        boss.ink.Burst(point,2.94f,18);
        var bath=InkboundSumi.Current;
        if(!bath)return;
        bath.Swirl(spot,Vector3.up*6,s.slam.radius,.37f);
        for(int j=0;j<27;j++)
        {
            var ray=Rotate(forward,right,j*2.4f);
            float d=Range(.43f,1)*s.slam.radius;
            bath.Pool(spot+ray*(d*.51f),ray,Range(.04f,.435f),d,.88f,Range(2.75f,5.7f));
            bath.Fling(spot+ray*(d*.29f),ray*9.7f+Vector3.up*(2.2f+.94f*d),.396f,19,.87f,1);
            bath.Emit(spot+ray*d*.28f,ray*6+Vector3.up*Range(.8f,4.7f),Range(.53f,1.6f),.86f,j%6==2);
        }
        CalligraphyVisualContact.Publish(boss.transform,spot,spot+Vector3.up*1.3f,s.slam.radius,Vector3.up*9);
    }

    void PaintTownFan()
    {
        var eye=Camera.main;
        if(!eye||townWash==null||Time.deltaTime<=0)return;
        var b=townWash;
        b.Begin(eye);
        var centre=new Vector3(entryBoss.x,groundY+.062f,entryBoss.z);
        float r=s.sweep.radius;
        float until=CurrentPhase==Phase.Dissolve?1-Gate(phaseClock,.01f,s.avatar.dissolveSeconds):1;
        float appear=Gate(Age,.03f,1.51f)*until;
        float half=s.sweep.angle*.5f;
        bool active=CurrentPhase==Phase.FirstSweep||CurrentPhase==Phase.SecondSweep;

        for(int i=0;i<23;i++)
        {
            float a=i*2.4f+.23f*Age;
            var ray=Rotate(forward,right,a);
            float u=Mathf.Repeat(i*.677f+Age*.41f,1);
            float h=(2.71f+1.25f*Mathf.Cos(31*i))*appear;
            var baseQ=centre-forward*2.35f;
            var q=baseQ+ray*(2.2f+.73f*Mathf.Cos(4*a));
            var billow=q+Vector3.up*(u*h);
            float size=.68f+.731f*u;
            b.Drift(billow,size,size*1.19f,a,Soot(appear*Mathf.Sin(u*Mathf.PI)*.833f),Mathf.Repeat(i*.327f,1),u,Age,true);
            b.Billow(q+Vector3.up*(u*h*.675f),.48f+u,1.13f,Age*.3f+i,Mist(appear*.318f),new Vector4(InkStripBatch.Cloud,a,u,Age));
        }
        if(active)
        {
            float p=phaseClock/s.sweep.seconds;
            float d=CurrentPhase==Phase.FirstSweep?1:-1;
            float yaw=d*Mathf.Lerp(half,-half,previousSweep);
            var ray=Rotate(forward,right,yaw*Mathf.Deg2Rad);
            var n=Vector3.Cross(Vector3.up,ray);
            float a=Pulse(p,.05f,.2f,.8f,.965f);
            for(int j=0;j<197;j++)
            {
                float seed=Mathf.Repeat(j*.618034f,1);
                float u=Mathf.Repeat(Age*1.914f+j*.732f,1);
                float v=Mathf.Repeat(j*.416f,1);
                var at=centre+ray*(r*(.09f+.91f*seed))+n*(d*u*u*2.37f)+Vector3.up*(.17f+v*1.23f+u*.48f);
                float size=.26f+.517f*v;
                b.Drift(at,size,size*.89f,j+u,Soot(a*.86f*Mathf.Sin(u*Mathf.PI)),seed,u,Age,j%4!=0);
            }
            if(Age>=nextSpray&&a>.13f&&p<.83f)
            {
                nextSpray=Age+.044f;
                var ink=InkboundSumi.Current;
                if(ink)
                {
                    for(int j=0;j<5;j++)
                    {
                        var spot=centre+ray*(r*Range(.188f,1));
                        ink.Pool(spot,n,.128f,.864f,.79f,3.12f);
                        ink.Fling(spot+Vector3.up*.71f,n*(-d*7.38f)+Vector3.up*3.17f,.39f,17,.51f);
                        ink.Emit(spot+Vector3.up*Range(.06f,1.19f),n*(d*3.8f)+Vector3.up*Range(.32f,2.17f),Range(.2f,.9f),.83f);
                    }
                }
            }
        }
        if(impacted)
        {
            float u=Mathf.Clamp01((Age-stampedAt)/1.05f);
            for(int i=0;i<143;i++)
            {
                float seed=Mathf.Repeat(i*.618034f,1);
                float height=u*(1.51f+5.41f*seed-7.06f*u);
                if(height<0)continue;
                var ray=Rotate(forward,right,i*2.4f);
                var pos=ImpactPoint+ray*((.42f+u*4.59f)*(.49f+seed))+Vector3.up*height;
                float width=.172f+.38f*seed;
                b.Drift(pos,width,width*1.21f,i+u,Soot((1-u)*.93f),seed,u,Age,i%3!=0);
            }
        }
        b.Submit();
    }
}
