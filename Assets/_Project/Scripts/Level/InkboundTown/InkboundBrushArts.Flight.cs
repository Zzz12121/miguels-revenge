using UnityEngine;
using static InkGesture;

public sealed partial class InkboundBrushArts
{
    const float DiveAt=1.85f,DiveEnd=2.534f;
    Vector3 departure,horn,high,wake,locked,lockPoint,oldSnout;
    bool arrived;
    float crash;
    readonly CalligraphyBossCombat.ProjectileSettings shot=new()
    {
        maximumDistance=21,collisionRadius=.286f,homingEndPercentage=.135f,
        homingStrength=.46f,turnRate=38
    };
    int arrow;
    float shotStart,shotWind;

    void AimShot(float dt)
    {
        bool one=ActionId==0;
        arrow=one?0:Mathf.Clamp((int)((clock+.076f)/.592f),0,3);
        shotStart=one?0:arrow*.592f;
        shotWind=one?.61f:.445f;
        float u=clock-shotStart;
        if(u<shotWind-.186f)
        {
            var goal=Body;
            if(!one)
            {
                Align(goal,dt,138);
                goal+=right*((arrow==1?-.73f:arrow==2?.71f:0)*sign);
            }
            lockPoint=goal;
        }
        Pose(arrow%2,u,shotWind-.141f,.167f,.183f);
    }
    void ReleaseShot()
    {
        float local=clock-shotStart;
        float strength=Pulse(local,0,.151f,shotWind-.025f,shotWind+.084f);
        var p=Tip;

        var to=lockPoint-p;
        float d=to.magnitude;
        Vector3 heading=d>.001f?to/d:face;
        LoadBrush(strength,ActionId==0?1.48f:1.19f);
        if(!Signal(arrow,shotStart+shotWind))return;
        InkPerforations.Current?.Trace(transform.position+up*1.45f,p,.32f,14);
        var obj=InkCraft.Nest(boss.EffectsRoot,"穿紙飛墨");
        obj.gameObject.AddComponent<CalligraphyInkProjectile>().Launch(boss.ink,transform,p,heading,
            Mathf.Clamp(boss.projectileSpeed,12,17),boss.projectileDamage*(ActionId==1?.71f:1),hero,shot,boss.EffectsRoot);
        ReleaseInk(p,heading*7.23f,.16f,62);
        boss.ink.Burst(p,.421f,5);
        InkFoley.Play(InkFoley.Sound.Spit0,p,.613f,ActionId==1?1+arrow*.067f:.912f);
    }

    void PrepareDragon()
    {
        arrived=divided=false;crash=0;
        locked=focus;
        departure=start+up*1.085f+face*.73f;
        Vector3 delta=locked-start;
        float side=Mathf.Min(2.74f,delta.magnitude*.261f)*sign;
        horn=start+up*4.32f+right*side+face*1.361f;
        high=start+up*5.84f+delta*.582f-right*side*.74f;
        wake=high+(delta*.253f+right*side*.549f)-up*1.283f;
        oldSnout=departure;
    }

    Vector3 RiverPath(float t)
    {
        if(t<1.054f)
        {
            float u=Gate(t,.153f,1.054f);
            return Curve(departure,departure+up*2.21f-right*sign*1.272f,
                horn-right*1.36f*sign+up*.61f,horn,u);
        }
        if(t<DiveAt)
        {
            float u=Mathf.Clamp01((t-1.054f)/(DiveAt-1.054f));
            return Curve(horn,horn+right*1.36f*sign-up*.61f,high-(wake-high)*1.18f,high,u);
        }
        float f=Mathf.Clamp01((t-DiveAt)/(DiveEnd-DiveAt));
        return Curve(high,wake,locked+up*2.63f-face*1.682f,locked,f*(.639f+.361f*f));
    }

    void DrawDragon()
    {
        if(divided||clock<.15f)return;
        if(!spirit.Visible)
        {
            departure=Tip;
            oldSnout=departure;
            spirit.Begin(departure,up-right*.731f*sign);
        }
        if(Signal(5,DiveAt))InkFoley.Play(InkFoley.Sound.Wake,high,.879f,.814f);
        float t=clock-.15f;
        float show=Gate(t,0,.531f);
        if(arrived)show*=1-Gate(clock-crash,.076f,.65f);
        Vector3 front=RiverPath(clock);
        Vector3 dir=(RiverPath(clock+.027f)-RiverPath(clock-.027f)).normalized;
        bool strike=!arrived&&clock>=DiveEnd;
        if(arrived)
        {
            float d=(clock-crash);
            front=locked+(face-up*1.7f)*d*6;
            dir=face-up*1.7f;
        }
        if(!arrived&&clock>DiveAt&&PlayerInkArts.ScatterIncoming(oldSnout,front,.613f))
        {
            divided=true;
            spirit.Hide();
            ink.Swirl(front,up*3.2f,1.76f,.35f);
            return;
        }
        var centre=Body;
        spirit.Protect(new Vector4(centre.x,centre.y,centre.z,.834f));
        float breath=Pulse(clock,1.26f,2.21f,2.34f,2.62f);
        spirit.Shine=.017f+breath*.132f;
        spirit.Pose(front,dir,t,show,breath);
        spirit.Fringe(marks,t,show);
        if(!arrived)
        {
            if(clock<1.38f)LoadBrush(show);
            if(clock>DiveAt)
            {
                bool touched=CalligraphyPlayerHitGate.Touches(hero,oldSnout,front,.613f);
                Contact(0,touched,oldSnout,front,Mathf.Min(29,boss.giantDragonDamage),2.4f);
            }
            CalligraphyVisualContact.Publish(transform,oldSnout,front,.74f,(front-oldSnout)/Mathf.Max(.002f,Time.deltaTime));
            if(clock>=renderNext)
            {
                renderNext=clock+.041f;
                ink.Emit(spirit.Back(5),-dir*2.112f,.84f,.931f,false,true);
                ink.Emit(spirit.Back(16),-dir*3.12f,1.21f,.72f);
            }
        }
        if(strike)
        {
            arrived=true;crash=clock;
            Contact(0,(Body-front).sqrMagnitude<4.81f,front+up*.44f,front,Mathf.Min(29,boss.giantDragonDamage),2.4f);
            boss.onDragonImpact.Invoke(front);
            boss.ink.Burst(front,2.36f,18);
            ink.Swirl(front,up*4.46f,3.28f,.537f);
            InkFoley.Play(InkFoley.Sound.Breaker,front,.833f);
            for(int i=0;i<18;i++)
            {
                Vector3 d=Rotate(face,right,i*2.4f);
                ink.Pool(front+d*.783f,d,.066f+.041f*Mathf.Cos(i),1.3f+.61f*Mathf.Cos(i*2.4f),.875f,4.474f);
            }
        }
        if(strike)ReleaseInk(front,up*6.7f+face*3.6f,.71f,220,true);
        oldSnout=front;
    }
}
