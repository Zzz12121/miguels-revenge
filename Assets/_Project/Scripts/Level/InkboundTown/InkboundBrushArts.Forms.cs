using UnityEngine;
using static InkGesture;

public sealed partial class InkboundBrushArts
{
    Vector3 previousGrip;
    float edgeAt,edgeEnd,reach,reachBefore,nextSprayAt;
    const float First=.761f,Second=1.426f;

    void Fencing()
    {
        bool quick=ActionId==13;
        int step=quick||clock<First?0:clock<Second?1:2;
        if(step!=cut)
        {
            cut=step;
            previousGrip=hand.brushPivot.position;

        }
        if(quick)
        {
            edgeAt=.346f;edgeEnd=.547f;
            Pose(4,clock,.346f,.158f,.331f,.34f,.48f);
            return;
        }
        if(step==0)
        {
            edgeAt=.389f;edgeEnd=.623f;
            Pose(0,clock,.389f,.217f,.155f);
        }
        else if(step==1)
        {
            edgeAt=First+.266f;edgeEnd=edgeAt+.201f;
            Pose(1,clock-First,.266f,.191f,.208f);
        }
        else
        {
            edgeAt=Second+.624f;edgeEnd=edgeAt+.289f;
            Pose(10,clock-Second,.624f,.288f,.424f,.58f,.74f);
        }

        float force=step==0?.249f:step==1?.197f:.349f;
        float shift=(Gate(clock,edgeAt-.115f,edgeEnd)-Gate(last,edgeAt-.115f,edgeEnd))*force;
        if(shift>0&&(Foot-transform.position).sqrMagnitude>3.1f&&
           Street.Across(transform.position,transform.position+face*shift,out var stepTo))transform.position=stepTo;
    }

    void Quill()
    {
        Vector3 grip=hand.brushPivot.position;
        float ready=Pulse(clock,edgeAt-(cut==2?.546f:.257f),edgeAt-.063f,edgeAt,edgeAt+.135f);
        LoadBrush(ready,cut==2?1.71f:1.18f);
        if(Signal(4+cut,edgeAt+.054f))
        {
            var wind=(Tip-previousTip).normalized;
            ReleaseInk(Tip,wind*6.91f+up*1.37f,.21f,ActionId==13?73:96,cut==2);
        }
        if(Signal(cut,edgeAt-.032f))
            InkFoley.Play(cut==2?InkFoley.Sound.Drag:InkFoley.Sound.Bristle,Tip,.631f,cut==2?.876f:cut==1?1.197f:.928f);
        if(clock>=edgeAt&&last<edgeEnd)
        {
            float width=Mathf.Min(boss.inkMelee.hitRadius,cut==2?.526f:.433f);
            BrushPass(cut,grip,width,boss.inkMelee.damage*(cut==0?.77f:cut==1?.68f:1.17f));
        }
        if(cut==2&&Signal(7,edgeEnd-.024f))
        {
            var p=Tip;
            if(InkboundSpace.Ground(p,out var floor,1.24f))p=floor;
            ink.Burst(p,1.21f,13);
            InkFoley.Play(InkFoley.Sound.Thump,p,.624f,1.217f);
            Contact(cut,(Foot-p).sqrMagnitude<1.16f,start+up,p,boss.inkMelee.damage*1.17f,1.53f);
        }

        previousGrip=grip;
    }
    void BrushPass(int id,Vector3 grip,float width,float damage)
        => BrushSegment(id,previousGrip,previousTip,grip,Tip,width,damage,Time.deltaTime);

    void BrushSegment(int id,Vector3 fromGrip,Vector3 fromTip,Vector3 grip,Vector3 tip,float width,float damage,float dt)
    {
        // Sweep the distal portion of the brush, including intermediate poses on a long frame.
        float length=Vector3.Distance(fromTip,tip);
        float velocity=Mathf.Max(12,length/Mathf.Max(.002f,dt));
        int slices=Mathf.Clamp(Mathf.CeilToInt(length/Mathf.Max(.13f,width)),1,15);
        for(int i=0;i<slices;i++)
        {
            float f=(i+1f)/slices;
            var end=Vector3.Lerp(fromTip,tip,f);
            var mid=Vector3.Lerp(Vector3.Lerp(fromGrip,grip,f),end,.32f);
            // The tip may already be beyond a thin screen. The bristles and moving
            // shaft occupy a volume, so sample its underside and top rim too.
            var pierce=InkPerforations.Current;
            if(pierce)
            {
                pierce.Trace(mid,end,width,velocity);
                var lip=up*(width*.77f);
                pierce.Trace(mid-lip,end-lip,width*.641f,velocity);
                pierce.Trace(mid+lip,end+lip,width*.641f,velocity);
            }
            Vector3 p=InkboundDisturbanceSource.Closest(Body,mid,end);
            if(Contact(id,CalligraphyPlayerHitGate.Touches(hero,mid,end,width),transform.position+up,p,damage,1.462f))
                break;
        }
        CalligraphyVisualContact.Publish(transform,fromTip,tip,width,(tip-fromTip)/Mathf.Max(.001f,dt));
    }
    bool divided;
    void PlanBlade()
    {
        divided=false;
        reachBefore=nextSprayAt=0;
        reach=16;
    }
    void CutWater(bool rising)
    {
        if(divided)return;
        float wind=pattern.lead;
        float prep=Pulse(clock,0,wind*.46f,wind,wind+.11f);
        float size=rising?.58f:1.31f;
        if(rising&&clock<=wind)reach=6.41f;
        Vector3 from=start+up*.074f;
        LoadBrush(prep,rising?1.48f:1.961f);
        if(clock<wind)return;
        bool first=Signal(0,wind);
        if(first)
        {
            reachBefore=0;
            boss.ink.Burst(Tip,.62f,5);
            ReleaseInk(Tip,face*8.1f+up*(rising?4.86f:1.83f),.36f,112,true);
            InkFoley.Play(rising?InkFoley.Sound.Spout:InkFoley.Sound.Divide,Tip,.746f);
        }
        float dist=Mathf.Min(reach,(clock-wind)*(rising?12.3f:23.2f)+.831f);
        float before=reachBefore;
        reachBefore=dist;
        Vector3 foot=from+dist*face;
        Vector3 center=foot+up*(rising?.41f+dist*.131f:1.06f);
        if(before<reach)
        {
            var trail=center-(face+(rising?up*.131f:Vector3.zero))*(dist-before);
            if(PlayerInkArts.ScatterIncoming(trail,center,size))
            {
                divided=true;
                ReleaseInk(center,up*3.21f,.43f,53);
                return;
            }
            Vector3 to=Foot-start;
            float along=Vector3.Dot(to,face);
            float side=Mathf.Abs(Vector3.Dot(to,right));
            bool inRange=along>=before-.25f&&along<=dist+.25f&&side<size+.224f&&
                Mathf.Abs(Body.y-center.y)<(rising?1.44f:.96f);
            Contact(0,inRange,start+up,Body,rising?boss.inkMelee.damage*.927f:Mathf.Min(boss.beamDamage*1.67f,21),2.47f);
            float rate=rising?12.3f:23.2f;
            CalligraphyVisualContact.Publish(transform,trail,center,size,face*rate);
            if(!rising)for(int edge=-1;edge<=1;edge+=2)
            {
                var offset=right*(size*.812f*edge);
                InkPerforations.Current?.Trace(trail+offset,center+offset,.61f,rate);
            }
            if(clock>renderNext)
            {
                renderNext=clock+.043f;
                ink.Pool(foot,face,.29f,1.117f,.76f,2.78f);
                ink.Emit(center+right*Mathf.Sin(clock*29)*size,up*(rising?3.71f:.827f)-face*2,.84f,.53f);
            }
            if(dist>=reach)boss.ink.Burst(center,.774f,7);
        }
        var axis=rising?up:right*.986f+up*.287f*sign;
        var sideVector=rising?right:Vector3.Cross(face,axis);
        float life=1-Gate((clock-wind)*(rising?12.3f:23.2f)+.831f,reach,reach+3.1f);
        if(life<=0)return;
        // A thin breaking crest, scattered across its real swept plane. The tip
        // curls back and sheds a cloud while the central mass travels forwards.
        for(int i=0;i<164;i++)
        {
            float phase=Mathf.Repeat(i*.618034f,1);
            float x=2*phase-1;
            float u=Mathf.Repeat(i*.731f+clock*(1.73f+.28f*Mathf.Cos(i)),1);
            float s=Mathf.Sin(u*Mathf.PI);
            float roll=i*2.4f+u*3.8f;
            float depth=(.94f*x*x+u*u*1.48f)*Mathf.Min(1,dist*.72f);
            var crest=center+axis*(x*1.52f)-face*depth;
            var curl=sideVector*(Mathf.Sin(roll)*(.13f+.29f*u));
            var p=crest+curl+axis*(Mathf.Cos(roll)*(.039f+.274f*u));
            float w=(.128f+.35f*Mathf.Repeat(i*.413f,1))*(1-.52f*x*x);
            var tint=i%12==0?new Color(.71f,.62f,.433f,.67f):i%5==1?Mist(.728f):Soot(.915f);
            marks.Drift(p,w,w*.86f,roll,Fade(tint,s*life),phase,u,clock,i%4!=2);
        }
        if(clock>=nextSprayAt&&dist<reach)
        {
            nextSprayAt=clock+.018f;
            for(int j=0;j<13;j++)
            {
                float x=Mathf.Repeat(j*.618f+clock*1.13f,1)*2-1;
                var p=center+axis*(x*1.39f)-face*(.92f*x*x);
                ink.Fling(p,face*(rising?3.45f:6.74f)+axis*(x*3.71f)+up*(rising?4.51f:.95f),
                    .13f,5,.349f,rising?1:0);
            }
        }
    }
}
