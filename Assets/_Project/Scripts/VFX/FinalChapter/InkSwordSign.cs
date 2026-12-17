using UnityEngine;
using static UnityEngine.HumanBodyBones;

/// Finger constraints in the animated palm frame. Different rig axes on each phalanx
/// are common, so aim each segment by its child instead of hard coding Euler angles.
public sealed class InkSwordSign
{
    readonly struct Digit
    {
        readonly Transform first,second,third,end;
        public bool Bound=>first&&second&&third&&end;
        public Vector3 Tip=>Bound?end.position:Vector3.zero;
        public Vector3 Knuckle=>Bound?first.position:Vector3.zero;
        public Digit(Animator body,HumanBodyBones baseBone)
        {
            first=body.GetBoneTransform(baseBone);
            second=body.GetBoneTransform(baseBone+1);
            third=body.GetBoneTransform(baseBone+2);
            end=third&&third.childCount>0?third.GetChild(0):null;
        }
        static void Direct(Transform bone,Transform child,Vector3 dir,float w)
        {
            var angle=Quaternion.FromToRotation(child.position-bone.position,dir);
            bone.rotation=Quaternion.SlerpUnclamped(Quaternion.identity,angle,w)*bone.rotation;
        }
        public void Shape(Vector3 a,Vector3 b,Vector3 c,float weight)
        {
            if(!Bound)return;
            Direct(first,second,a,weight);
            Direct(second,third,b,weight);
            Direct(third,end,c,weight);
        }
    }
    readonly Digit index,middle,ring,little,thumb;
    public bool Mapped=>index.Bound&&middle.Bound&&ring.Bound&&little.Bound&&thumb.Bound;
    public Vector3 Tip=>(index.Tip+middle.Tip)*.5f;
    public Vector3 Direction=>(Tip-(index.Knuckle+middle.Knuckle)*.5f).normalized;
    public float Gap=>Vector3.Distance(index.Tip,middle.Tip);
    public float Curl=>Vector3.Distance(ring.Tip,ring.Knuckle);
    public InkSwordSign(Animator body)
    {
        if(!body||!body.isHuman)return;
        index=new Digit(body,RightIndexProximal);
        middle=new Digit(body,RightMiddleProximal);
        ring=new Digit(body,RightRingProximal);
        little=new Digit(body,RightLittleProximal);
        thumb=new Digit(body,RightThumbProximal);
    }
    public void Shape(Vector3 direction,Vector3 back,float weight)
    {
        if(!Mapped||weight<.001f)return;
        var d=direction.normalized;
        var n=Vector3.ProjectOnPlane(back,d).normalized;
        var s=Vector3.Cross(d,n);
        // Slightly offset blade fingers. Fold the two short fingers into the palm first,
        // then lay the thumb pad across the bent knuckles.
        index.Shape(d-s*.021f+n*.015f,d-s*.017f,d-n*.04f,weight);
        middle.Shape(d+s*.032f,d+s*.019f,d-n*.049f,weight);
        ring.Shape(d*.239f-n,-d-n*.31f,-d*.26f+n,weight);
        little.Shape(d*.117f-n-s*.11f,-d-n*.217f,-d*.19f+n,weight);
        thumb.Shape(d*.68f-n+s*.264f,d*.791f-n*.35f-s*.63f,-s+d*.22f+n*.088f,weight);
    }
}
