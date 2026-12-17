using UnityEngine;
using static InkGesture;

public sealed partial class InkWelcome
{
    public void Pose(float t)
    {
        foreach(var w in cast)
        {
            if(!w.started||!w.routine)continue;
            var rig=w.body;
            float age=t-w.watch;
            float response=w.first?1:0;
            float nod=Pulse(age,.137f,.51f,.613f,1.04f);
            var look=Flat(hero-w.Here);
            var side=w.Root.right;
            var face=w.Root.forward;
            float tilt=Vector3.SignedAngle(face,look,Up);
            float lean=Gate(age,0,.421f);
            float drift=w.bias*13+t*2.018f;
            InkArms.Twist(rig.Face,Up,Mathf.Clamp(tilt,-43,43)*lean);
            InkArms.Twist(rig.Face,side,lean*(14*nod+3*Mathf.Cos(drift)-4));
            if(w.arrive<0)continue;
            float ready=Gate(t,w.arrive-.17f,w.clap+.105f);
            if(w.hasExpression&&w.skin)w.skin.SetBlendShapeWeight(0,(56+22*w.bias+response*6)*ready);
            float speak=w.first?VoiceAt:second==w?VoiceAt+1.64f:-1;
            float bow=speak>0?Pulse(t,speak-.14f,speak+.45f,speak+.64f,speak+1.247f):0;
            InkArms.Twist(rig.Chest,side,(4.4f*bow+1.19f*Mathf.Sin(drift)+2.8f)*ready);
            InkArms.Twist(rig.Face,side,9.7f*bow);
            InkArms.Twist(rig.Face,face,(2.6f*Mathf.Sin(drift*.552f)+w.bias*5.7f-2.8f)*ready);

            float seconds=t-w.clap;
            float beat=Mathf.Max(0,seconds/w.rate+.027f*Mathf.Sin(seconds*4.16f+w.bias));
            float phase=Mathf.Repeat(beat,1);
            float closure=Pulse(phase,.154f,.49f,.585f,.961f);
            float open=1-closure;
            float h=w.height;
            if(!rig.Left.CanClap||!rig.Right.CanClap)
            {
                // The market grandmother has only one usable hand in her skin.
                // She acknowledges us with that palm over her heart and a slow bow.
                if(ready>.94f&&w.beats==0){w.beats++;Saluting++;}
                float salute=Pulse(seconds,.21f,1.36f,1.72f,3.06f)+Pulse(seconds,4.19f,4.96f,5.22f,6.43f);
                InkArms.Twist(rig.Chest,side,11.6f*salute);
                InkArms.Twist(rig.Face,side,6.1f*salute);
                rig.Right.Reach(rig.Heart+face*h*.104f+side*h*.029f-Up*h*.038f,side-Up*1.9f,Up-side*1.12f,face,ready);
                continue;
            }
            float width=h*(.0132f+open*(.076f+.026f*w.bias));
            var plane=rig.Eyes-Up*h*(.139f+.028f*w.bias+.011f*Mathf.Sin(drift*2.613f));
            var palm=plane+face*(h*(.181f+closure*.025f))+side*(.041f*Mathf.Sin(drift));
            Vector3 aim=(Up+face*.526f).normalized;
            Reach(rig.Left,-1);Reach(rig.Right,1);
            void Reach(InkArms.Arm arm,float sign)
            {
                Vector3 fingers=(aim-(.061f+.084f*open)*sign*side+sign*face*.145f).normalized;
                var wrist=palm+sign*side*width-fingers*(.045f*h)+Up*(sign*.0047f*h);
                var elbow=side*(sign*.972f)-Up*1.52f-face*.14f;
                // Arm.Reach takes the DORSAL normal. The palms face each other only
                // when the back of the left hand points left and the right points right.
                arm.Reach(wrist,elbow,fingers,sign*side+Up*.054f,ready);
            }
            if(closure>.94f&&ready>.987f)
            {
                var l=rig.Left.PalmNormal;
                var r=rig.Right.PalmNormal;
                PalmSamples++;
                Opposed=Mathf.Min(Opposed,-Vector3.Dot(l,r));
                Inward=Mathf.Min(Inward,Mathf.Min(Vector3.Dot(l,side),Vector3.Dot(r,-side)));
                CushionGap=Mathf.Max(CushionGap,Vector3.Distance(rig.Left.Pad,rig.Right.Pad));
            }
            if(beat<w.beats+.488f)continue;
            if(w.beats==0)Clapping++;
            w.beats++;
            if(FirstPair<0)FirstPair=t;
            var midpoint=(rig.Left.Palm+rig.Right.Palm)*.5f;
            if(ready>.96f&&closure>.94f&&w.front)
                PalmGap=Mathf.Max(PalmGap,Vector3.Distance(rig.Left.Palm,rig.Right.Palm));
            float volume=Pulse(t,1,3.778f,10.56f,13.472f);
            float d=Vector3.Distance(w.Here,hero);
            if(d>19||volume<.01f||t-lastClap<.015f)continue;
            var clip=claps[(w.beats+Mathf.FloorToInt(w.bias*8))%claps.Length];
            if(!clip)continue;
            float gain=(w.first?.589f:w.front?.403f:.227f)*volume*(.72f+.28f*Mathf.Cos(beat+w.bias));
            GameAudio.PlayAt(clip,midpoint,gain,.812f+.36f*w.bias+.026f*Mathf.Sin(drift),.71f,21);
            lastClap=t;
            Sounds++;
        }
        if(near!=null)Gaze=near.body.Eyes-Up*near.height*.049f;
        if(second!=null)Response=second.body.Eyes-Up*second.height*.063f;
    }
}
