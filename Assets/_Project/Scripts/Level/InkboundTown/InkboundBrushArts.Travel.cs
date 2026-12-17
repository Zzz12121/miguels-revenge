using UnityEngine;
using static InkGesture;

public sealed partial class InkboundBrushArts
{
    InkSlip slip;
    float jump,progress;
    Vector3 expected;
    void PlanTravel()
    {
        jump=0;progress=0;
        if(ActionId==11)
        {
            slip??=new InkSlip(hand);
            for(int i=0;i<6;i++)
            {
                float dx=sign*(i%2==0?1:-1);
                float d=3.61f-.61f*(i/2);
                var goal=start+right*dx*d-face*1.22f;
                if(!Street.Landing(start,goal,out var end))continue;
                finish=end;return;
            }
            if(Street.Landing(start,start-face*2.314f,out var back))finish=back;
            return;
        }
        float range=Vector3.ProjectOnPlane(focus-start,up).magnitude;
        float dist=Mathf.Clamp(range-(ActionId==6?1.893f:2.12f),0,ActionId==6?7.38f:9.13f);
        for(float d=dist;d>.6f;d-=.56f)
        {
            if(!Street.Landing(start,start+face*d,out var end))continue;
            finish=end;
            break;
        }
        expected=finish+face*(ActionId==6?1.993f:2.38f);
        if(InkboundSpace.Ground(expected,out var spot,1.07f))expected=spot;
        if(ActionId==6)
        {
            jump=2.876f;
            hand.useGroundHeightOverride=true;hand.groundHeightOverride=finish.y;
        }
    }

    void TravelPose()
    {
        if(ActionId==6)
        {
            progress=Gate(clock,.34f,1.345f);
            float x=Mathf.Clamp01((clock-.34f)/1.005f);
            Vector3 delta=Vector3.Lerp(start,finish,progress);
            delta.y+=jump*4*x*(1-x);
            transform.position=delta;
            Pose(10,clock,1.026f,.337f,.525f,.58f,.74f);
        }
        else if(ActionId==11)
        {
            progress=Gate(clock,.291f,.808f);
            float curve=Mathf.Sin(progress*Mathf.PI);
            var path=Vector3.Lerp(start,finish,progress);
            Vector3 wish=path+face*(.287f*curve);
            transform.position=wish+up*(.268f*curve);
            hand.SetCombatPose(sign>0?13:14,clock/pattern.end);
            Align(focus,Time.deltaTime,247);
        }
        else
        {
            progress=Gate(clock,.38f,.837f);
            var p=Vector3.Lerp(start,finish,progress);
            transform.position=p;
            if(clock<.816f)hand.SetCombatPose(6,clock*.61f);
            else Pose(4,clock-.816f,.364f,.154f,.406f,.34f,.48f);
        }
    }

    void DrawTravel()
    {
        if(progress>0 && (previousRoot-transform.position).sqrMagnitude>.000001f)
        {
            var centre=transform.position+up*1.18f;
            var prev=previousRoot+up*1.18f;
            float rate=Vector3.Distance(centre,prev)/Mathf.Max(.001f,Time.deltaTime);
            InkPerforations.Current?.Trace(prev,centre,.877f,rate);
        }
        if(ActionId==6)
        {
            if(Signal(0,.31f))InkFoley.Play(InkFoley.Sound.Spout,start,.517f,1.262f);
            if(clock<1.363f)
            {
                LoadBrush(Pulse(clock,.054f,.54f,1.26f,1.36f),1.9f);
                if(clock>.42f)
                {

                    if(clock>=renderNext)
                    {
                        renderNext=clock+.064f;
                        ink.Emit(Tip,-face*2+up,.83f,.686f);
                    }
                }
            }
            if(Signal(1,1.363f))
            {
                Vector3 landing=Tip;
                if(InkboundSpace.Ground(landing,out var floor,1.2f))landing=floor;
                if((landing-expected).sqrMagnitude<.34f)expected=landing;
                InkFoley.Play(InkFoley.Sound.Thump,expected,.813f);
                Contact(1,(Foot-expected).sqrMagnitude<1.94f*1.94f,finish+up,expected,boss.slamDamage,3.33f);
                boss.ink.Burst(expected,1.967f,16);
                CalligraphyVisualContact.Publish(transform,expected,expected+up,1.941f,up*8);
                for(int k=0;k<15;k++)
                {
                    var axis=Rotate(face,right,k*2.4f);
                    ink.Pool(expected+axis*.734f,axis,.116f,1.831f,.79f,3.61f);
                    ink.Emit(expected+axis*.63f,axis*3+up*(1.92f+Mathf.Sin(k)),.081f,.92f,false,false,true);
                }
            }
            if(Signal(6,1.363f))
            {
                for(int j=0;j<24;j++)
                {
                    var ray=Rotate(face,right,j*2.4f);
                    ink.Fling(expected+ray*.36f,ray*8.63f+up*(3.86f+1.8f*Mathf.Sin(j)),.28f,13,.69f,1);
                }
            }
            return;
        }

        var dir=finish-start;
        float distance=dir.magnitude;
        float t=clock/pattern.end;
        Vector3 path=distance>.01f?dir/distance:face;

        if(Signal(0,.199f))InkFoley.Play(InkFoley.Sound.Run,start,.568f);
        if(Signal(4,.291f))ReleaseInk(start+up*.78f,path*4.38f+up*1.81f,.36f,91);
        if(ActionId==11)
        {
            slip.Paint(marks,start,finish,t,Pulse(t,.013f,.39f,.604f,.953f));
            if(Signal(1,.773f))boss.ink.Burst(finish+up,.59f,6);
        }
        else
        {
            LoadBrush(Pulse(clock,.808f,1.033f,1.168f,1.337f),1.31f);
            if(Signal(3,1.171f))ReleaseInk(Tip,face*8.23f+up*1.25f,.29f,99,true);
            if(Signal(2,1.121f))InkFoley.Play(InkFoley.Sound.Drag,finish,.723f,1.18f);
            if(clock>=1.171f&&last<=1.395f)BrushPass(0,hand.brushPivot.position,.489f,boss.inkMelee.damage*1.08f);
            previousGrip=hand.brushPivot.position;
        }
        if(clock>=renderNext&&progress>0&&progress<1)
        {
            renderNext=clock+.037f;
            var p=transform.position+up*.092f;
            ink.Pool(p,path,.393f,.628f,.77f,3.412f);
            for(int j=0;j<5;j++)
            {
                var q=p+up*(.2f+.329f*j);
                ink.Fling(q,-path*3.72f+up*.5f,.238f,9,.45f);
                ink.Emit(q,-path*2.132f,.936f,.473f,false,j%2==0);
            }
            ink.Emit(p,-path*3+up*1.84f,.864f,.64f,false,true);
            CalligraphyVisualContact.Publish(transform,previousRoot+up,p+up,.783f,path*11);
        }
    }

    void FinishTravel()
    {
        slip?.Restore();
        if(hand&&ActionId==6)hand.useGroundHeightOverride=false;
    }
    void ReleaseTravel()=>slip?.Dispose();
}
