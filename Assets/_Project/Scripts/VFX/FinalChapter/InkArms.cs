using System;
using UnityEngine;
using static InkGesture;
using static UnityEngine.HumanBodyBones;

/// World-space hand constraints layered once after the existing humanoid animation.
/// Used for the call to the swords and for the civilian applause, never normal combat.
public sealed class InkArms:IDisposable
{
    public sealed class Arm
    {
        readonly Transform shoulder,elbow,hand,mid,index,pinky;
        readonly bool isRight;
        public bool CanClap=>mapped;
        // Reconstruct from the posed knuckles, independently of the requested wrist turn.
        public Vector3 PalmNormal=>mapped?Vector3.Cross(index.position-pinky.position,mid.position-hand.position).normalized*(isRight?-1:1):Vector3.zero;
        public Vector3 Pad=>mapped?Vector3.Lerp(hand.position,mid.position,.74f):Palm;
        readonly Quaternion wrist;
        readonly bool mapped;
        public Vector3 Palm=>hand?hand.position:Vector3.zero;
        public Arm(Animator a,bool right)
        {
            if(!a||!a.isHuman)return;
            shoulder=a.GetBoneTransform(right?RightUpperArm:LeftUpperArm);
            elbow=a.GetBoneTransform(right?RightLowerArm:LeftLowerArm);
            hand=a.GetBoneTransform(right?RightHand:LeftHand);
            isRight=right;
            mid=a.GetBoneTransform(right?RightMiddleProximal:LeftMiddleProximal);
            index=a.GetBoneTransform(right?RightIndexProximal:LeftIndexProximal);
            pinky=a.GetBoneTransform(right?RightLittleProximal:LeftLittleProximal);
            if(!hand||!mid||!index||!pinky)return;
            Vector3 axis=mid.position-hand.position;
            Vector3 broad=Vector3.Cross(index.position-pinky.position,axis)*(right?1:-1);
            if(broad.sqrMagnitude<1e-9f||axis.sqrMagnitude<.0001f)return;
            mapped=true;
            wrist=Quaternion.Inverse(Quaternion.LookRotation(axis,broad))*hand.rotation;
        }
        public void Reach(Vector3 p,Vector3 pole,Vector3 fingers,Vector3 normal,float weight)
        {
            if(!hand||!shoulder||!elbow||weight<=.001f)return;
            Solve(shoulder,elbow,hand,p,pole,weight);
            if(mapped&&Vector3.Cross(fingers,normal).sqrMagnitude>.00001f)
                hand.rotation=Quaternion.Slerp(hand.rotation,Quaternion.LookRotation(fingers,normal)*wrist,weight);
        }
    }
    public static void Solve(Transform a,Transform b,Transform c,Vector3 p,Vector3 pole,float amount)
    {
        if(!a||!b||!c||amount<=0)return;
        Vector3 target=Vector3.Lerp(c.position,p,amount)-a.position;
        float l=Vector3.Distance(a.position,b.position),r=Vector3.Distance(b.position,c.position);
        float d=Mathf.Clamp(target.magnitude,Mathf.Abs(l-r)+.001f,l+r-.002f);
        Vector3 line=target.normalized;
        Vector3 bend=Vector3.ProjectOnPlane(pole,line);
        if(bend.sqrMagnitude<.0001f||d<.002f)return;
        float x=(l*l-r*r+d*d)/(2*d);
        Vector3 fold=line*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,l*l-x*x));
        a.rotation=Quaternion.FromToRotation(b.position-a.position,fold)*a.rotation;
        b.rotation=Quaternion.FromToRotation(c.position-b.position,a.position+line*d-b.position)*b.rotation;
    }
    public readonly Arm Left,Right;
    public readonly Transform Chest,Face,Root;
    public readonly InkSwordSign Sign;
    readonly Animator body;
    readonly AnimatorCullingMode policy;
    public bool Mapped=>Chest&&Face;
    public Vector3 Heart=>Chest?Chest.position:Root.position+Vector3.up*.392f;
    public Vector3 Eyes=>Face?Face.position:Root.position+Vector3.up*.78f;

    public InkArms(Transform root)
    {
        Root=root;
        body=root.GetComponentInChildren<Animator>();
        if(body)
        {
            policy=body.cullingMode;
            body.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            if(body.isHuman)
            {
                Chest=body.GetBoneTransform(UpperChest)??body.GetBoneTransform(HumanBodyBones.Chest);
                Face=body.GetBoneTransform(Head);
            }
        }
        Left=new Arm(body,false);Right=new Arm(body,true);
        Sign=new InkSwordSign(body);
    }
    public void Resume(){if(body)body.cullingMode=AnimatorCullingMode.AlwaysAnimate;}
    public void Dispose(){if(body)body.cullingMode=policy;}
    public static void Twist(Transform bone,Vector3 axis,float angle)
    {
        if(bone)bone.rotation=Quaternion.AngleAxis(angle,axis)*bone.rotation;
    }
    public void Seal(float t,float goodbye)
    {
        if(!Mapped)return;
        var forward=Root.forward;
        var right=Root.right;
        var up=Vector3.up;
        float w=Gate(t,.02f,.52f)*(1-Gate(t,41.12f,44.39f));
        float growth=Pulse(t,.91f,2.15f,3.87f,5);
        float seal=Pulse(t,3.86f,5.37f,8.51f,9.77f);
        float rise=Pulse(t,1.35f,5.31f,8.27f,9.39f)+.71f*Pulse(t,9.58f,10.27f,13.77f,14.92f);
        float release=Pulse(t,9.37f,9.989f,12.63f,15.23f);
        float fight=Pulse(t,14.6f,16.58f,30.39f,31.74f);
        float command=Pulse(t,15.87f,16.66f,17.44f,18.24f)+Pulse(t,23.1f,24.4f,26.42f,27.2f)+Pulse(t,27.33f,27.98f,29.33f,30.4f);
        float final=Pulse(t,30.11f,35.87f,39.19f,39.61f);
        float lower=Pulse(t,39.17f,39.58f,40.49f,42.47f);
        float wave=Mathf.Sin(t*1.84f)*fight;
        float call=Pulse(t,11.542f,12.184f,13.39f,14.419f);
        float draw=Pulse(t,12.49f,12.914f,12.927f,13.113f);
        float fling=Pulse(t,12.933f,13.135f,13.421f,15.123f);
        float gesture=Pulse(t,11.36f,11.952f,39.786f,41.71f);
        Twist(Chest,right,6*Pulse(t,0,.62f,1.32f,2.1f)-6*rise-7*release-9*final+14*lower);
        Twist(Chest,up,-8*growth-19*release+wave*21-29*command+25*final-27*lower);
        Twist(Face,right,13*growth-19*rise-8*fight-26*final-9*lower);
        Twist(Face,up,(-wave*13+13*command-15*final)+Mathf.Sin(goodbye*1.88f)*17*Pulse(goodbye,.79f,2.76f,9.74f,12.61f));
        Twist(Chest,up,31*call+15*draw-46*fling);
        Twist(Chest,right,9*call-8*draw+18*fling);
        Twist(Face,up,-23*call-9*draw+28*fling);
        Twist(Face,right,17*call+5*draw-12*fling+17*final);
        // The first returned look is almost a bow. Uneven hands mirror the wrist
        // of the villagers without turning the last movement into another cast.
        float thanks=Pulse(goodbye,6.02f,7.69f,10.18f,12.81f);
        if(thanks>.001f)
        {
            float bow=Pulse(goodbye,7.43f,8.65f,8.91f,10.23f);
            Twist(Chest,right,bow*13);
            Twist(Face,right,bow*9-4*thanks);
            Right.Reach(Heart-right*.081f+up*.043f+forward*.193f,right-up*1.36f,up-right*.7f,-forward,thanks);
            Left.Reach(Heart-right*.168f-up*.258f+forward*.293f,-right-up*1.21f,forward+right*.48f,up,thanks*.61f);
        }
        if(w<.001f)return;
        for(int sign=-1;sign<=1;sign+=2)
        {
            bool main=sign>0;
            var side=right*sign;
            float spread=.131f+.181f*growth-.092f*seal+.387f*release+.094f*fight;
            float height=-.124f+.198f*rise+.094f*growth+.059f*seal+.18f*release;
            height+=main?(.13f*command+.057f*wave+.779f*final-.32f*lower):(-.217f*fight-.21f*final+.149f*lower);
            float reach=.398f-.082f*seal-.146f*release+(main?.28f*command-.17f*final+.143f*lower:-.2f*fight);
            Vector3 dest=Heart+side*spread+up*(height+.019f*Mathf.Sin(t*4.2f+sign))+forward*reach;
            var along=Vector3.Lerp(forward-side*.39f,up+forward*.17f,Mathf.Max(seal,main?final:0));
            var normal=Vector3.Lerp(up,-side,Mathf.Max(seal,command));
            if(main)
            {
                var highGuard=Eyes+right*(.177f+.077f*draw)+up*(-.108f+.038f*draw)+forward*(.21f-.069f*draw);
                dest=Vector3.Lerp(dest,highGuard,call);
                var point=Heart+forward*.679f+up*(.159f-.047f*fling)+right*(.087f-.154f*fling);
                dest=Vector3.Lerp(dest,point,fling);
                dest+=right*(final*.197f)+forward*(final*.043f);
                var straight=forward+right*(.52f*wave-.12f*command)+up*(.067f+.3f*wave);
                along=Vector3.Lerp(along,straight,fight);
                along=Vector3.Lerp(along,up+forward*.097f-right*(.089f+.128f*draw),call);
                along=Vector3.Lerp(along,forward+up*.237f-right*.112f,fling);
                along=Vector3.Lerp(along,forward-up*.629f,lower);
                normal=Vector3.Lerp(normal,forward+right*(.068f+.318f*draw),Mathf.Max(call,final));
                normal=Vector3.Lerp(normal,up+right*.63f,Mathf.Max(fling,lower));
                Right.Reach(dest,right-up*1.63f-forward*.51f,along,normal,w);
                Sign.Shape(along,normal,w*gesture);
            }
            else
            {
                dest=Vector3.Lerp(dest,Heart+side*.341f-up*.317f-forward*.092f,call);
                dest=Vector3.Lerp(dest,Heart+side*.445f-forward*.476f-up*.161f,fling);
                Left.Reach(dest,side-up*1.76f-forward*.42f,along,normal,w);
            }
        }
    }
}
