using UnityEngine;
using static InkGesture;

public sealed partial class InkboundBrushArts
{
    InkBrushMotion[] shortForms;
    InkBrushMotion variation;

    float applied;
    public float LastReach {get;private set;}
    public float LastTurn {get;private set;}
    public float LastSpeed {get;private set;}
    public float LastContact {get;private set;}
    public float CommittedAt {get;private set;}
    public bool ShortFormReady=>shortForms!=null;
    Quaternion fixedFacing;

    void BindShortForms()
    {
        var score=InkFolio.Read("Brushwork");
        shortForms=new[]{
            new InkBrushMotion(transform,score,"Crosswind"),
            new InkBrushMotion(transform,score,"Needle"),
            new InkBrushMotion(transform,score,"Wheel")
        };
    }
    void ReleaseShortForms()
    {
        if(shortForms==null)return;
        foreach(var m in shortForms)if(m.Root)Destroy(m.Root.gameObject);
        shortForms=null;
    }
    void StartShortForm()
    {
        variation=shortForms[ActionId-14];
        edgeAt=pattern.lead;
        edgeEnd=edgeAt+pattern.active;
        applied=LastReach=LastTurn=LastSpeed=0;
        CommittedAt=LastContact=-1;
        previousGrip=hand.brushPivot.position;

        InkFoley.Play(ActionId==15?InkFoley.Sound.Loaded:InkFoley.Sound.Sigh,Tip,.263f,ActionId==16?.94f:1.219f);
    }
    void ShortForm()
    {
        float phase=clock/pattern.end;
        float advance=variation.Sample(phase);
        hand.PaintStroke(variation,phase);
        if(clock>=edgeAt*.59f)
        {
            if(CommittedAt<0){fixedFacing=transform.rotation;CommittedAt=clock;}
            LastTurn=Mathf.Max(LastTurn,Quaternion.Angle(transform.rotation,fixedFacing));
        }
        else
        {
            focus=Foot;
        }
        // Motion is spent even if a wall checked the step. It cannot be banked up
        // and released as an extra lunge when the player moves away.
        float step=Mathf.Max(0,advance-applied);
        applied=advance;
        var from=transform.position;
        float allowed=Vector3.Dot(Foot-from,face)-1.413f;
        step=Mathf.Min(step,allowed);
        if(step<.001f)return;
        if(!Street.Across(from,from+face*step,out var goal,.396f)||Mathf.Abs(goal.y-from.y)>.183f)return;
        if(Vector3.Dot(goal-from,face)<.003f||(goal-from).sqrMagnitude>step*step+.06f)return;
        transform.position=goal;
        finish=goal;
        if(town&&town.agent&&town.agent.isOnNavMesh)town.agent.nextPosition=goal;
    }
    // Interpolate the difference between the baked grip and the two *constrained* poses.
    // Interpolating the tip directly would cut across the centre of a fast circular stroke.
    void ShortArc(Vector3 grip,Vector3 end,float width,float damage)
    {
        var actor=transform.rotation;
        var along=Quaternion.Inverse(hand.brushPivot.rotation)*(end-grip);
        float begin=Mathf.Max(edgeAt,last),finishAt=Mathf.Min(edgeEnd,clock);
        int count=Mathf.Clamp(Mathf.CeilToInt((finishAt-begin)*90),1,40);
        bool interpolate=count>1 || last<edgeAt || clock>edgeEnd;
        Vector3 offsetA=default,offsetB=default;
        if(interpolate)
        {
            variation.ReadArc(last/pattern.end,out offsetA,out _);
            variation.ReadArc(clock/pattern.end,out offsetB,out _);
        }
        var a=previousGrip;
        var b=previousTip;
        float prior=last;
        int first=last<edgeAt?0:1;
        for(int i=first;i<=count;i++)
        {
            float at=i==count?finishAt:Mathf.Lerp(begin,finishAt,i/(float)count);
            Vector3 h=grip,p=end;
            if(at<clock)
            {
                float f=Mathf.InverseLerp(last,clock,at);
                variation.ReadArc(at/pattern.end,out var offset,out var rotation);
                h=Vector3.Lerp(previousGrip,grip,f)+actor*(offset-Vector3.Lerp(offsetA,offsetB,f));
                p=h+actor*(rotation*along);

            }
            LastReach=Mathf.Max(LastReach,Vector3.ProjectOnPlane(p-start,up).magnitude);
            float interval=Mathf.Max(.001f,at-prior);
            if(i==0){a=h;b=p;}
            LastSpeed=Mathf.Max(LastSpeed,Vector3.Distance(p,b)/interval);
            int prev=Tests;
            // Use the same interpolated arc as the contact sweep. Shed individual
            // drops over the outward part of the shaft, then let momentum carry them.
            var delta=p-b;
            int parcels=Mathf.Clamp(Mathf.CeilToInt(delta.magnitude/.109f),0,14);
            for(int j=0;j<parcels;j++)
            {
                float f=(j+.5f)/parcels;
                float u=.57f+.43f*Mathf.Repeat(at*47.31f+j*.61803f,1);
                var point=Vector3.Lerp(Vector3.Lerp(a,h,f),Vector3.Lerp(b,p,f),u);
                var wind=Vector3.ClampMagnitude(delta/interval*.29f,9);
                if(ActionId==16)wind+=Vector3.Cross(wind,up)*.48f+up*2.7f;
                ink.Fling(point,wind,.146f,6,.421f,ActionId==14?1:0);
            }
            BrushSegment(0,a,b,h,p,width,damage,interval);
            if(prev!=Tests)LastContact=at;
            a=h;b=p;prior=at;
        }
        if(interpolate)variation.Sample(clock/pattern.end);
    }
    void DrawShortForm()
    {
        bool wheel=ActionId==16;
        bool stab=ActionId==15;
        var grip=hand.brushPivot.position;
        var end=Tip;
        LoadBrush(Pulse(clock,0,edgeAt*.664f,edgeAt,edgeAt+.057f),wheel?1.4f:1);
        if(Signal(7,edgeAt-.047f))
        {
            InkFoley.Play(stab?InkFoley.Sound.Spout:wheel?InkFoley.Sound.Drag:InkFoley.Sound.Bristle,
                end,wheel?.571f:.49f,stab?1.39f:wheel?1.06f:1.144f);
            ink.Pool(transform.position,face,.428f,.624f,.516f,1.048f);
        }

        var tipDirection=end-previousTip;
        if(clock>=edgeAt&&last<edgeEnd)
            ShortArc(grip,end,stab?.287f:wheel?.361f:.349f,boss.inkMelee.damage*(stab?.83f:wheel?.926f:.697f));
        previousGrip=grip;
        if(Signal(8,edgeAt+pattern.active*.43f))
        {
            var dir=tipDirection.sqrMagnitude>.00001f?tipDirection.normalized:face;
            ink.Swirl(end,dir*8.4f,.517f,.085f);
            if(wheel)InkFoley.Play(InkFoley.Sound.Bristle,end,.47f,1.223f);
            if(stab)
            {
                ReleaseInk(end,face*11.7f,.123f,108);
                ReleaseInk(end,-face*3.18f+up*.722f,.24f,39);
            }
            else ReleaseInk(end,dir*7.8f+up*1.27f,.34f,82,wheel);
        }
        if(wheel&&clock>=edgeAt&&clock<edgeEnd&&clock>=renderNext)
        {
            renderNext=clock+.026f;
            var radial=InkboundStage.Planar(end-grip,face);
            ink.Fling(transform.position+radial*1.58f+up*.19f,
                Vector3.Cross(up,radial)*6.1f+up*3.23f,.348f,26,.49f);
        }
    }
}
