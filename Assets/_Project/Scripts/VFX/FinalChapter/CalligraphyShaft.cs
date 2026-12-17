using UnityEngine;

/// Wrap the posed digits around the measured shaft. The hand may slide along
/// the lacquered section for reach, the brush and its gameplay trace never move.
public sealed partial class CalligraphyBrushPresentation
{
    // Pivot-space cross-sections from GiantBrush, in metres. This is a generic
    // skeleton. The left hand's joint axes are mirrored, not humanoid muscles.
    sealed class Grip
    {
        readonly Transform[] bone=new Transform[20];
        readonly Quaternion[] rest=new Quaternion[15];
        readonly int side;
        public bool Bound{get;private set;}
        public Grip(Transform hand,bool right)
        {
            if(!hand)return;
            side=right?1:-1;
            string[] names={"Index","Middle","Ring","Pinky","Thumb"};
            var joints=hand.GetComponentsInChildren<Transform>(true);
            for(int digit=0;digit<5;digit++)
            {
                string id=(right?"Right_":"Left_")+names[digit]+"Proximal";
                Transform root=null;
                foreach(var t in joints)if(t.name==id){root=t;break;}
                for(int segment=0;segment<4;segment++)
                {
                    if(!root)return;
                    bone[digit*4+segment]=root;
                    if(segment<3)rest[3*digit+segment]=root.localRotation;
                    root=root.childCount==0?null:root.GetChild(0);
                }
            }
            Bound=true;
        }

        // Intersect each phalanx with the next cross-section of the cylinder.
        // Use the opposite winding for the thumb and bias it toward the index.
        public float Close(Vector3 centre,Vector3 axis,float radius,float blend)
        {
            float worst=0;
            for(int digit=0;digit<5;digit++)
            for(int segment=0;segment<3;segment++)
            {
                int index=4*digit+segment;
                var first=bone[index];
                var next=bone[index+1];
                first.localRotation=rest[3*digit+segment];
                var offset=next.position-first.position;
                float length=offset.magnitude;
                Vector3 delta=first.position-centre;
                float along=Vector3.Dot(delta,axis);
                var radial=delta-axis*along;
                float d=radial.magnitude;
                if(d<.0001f || length<.001f)continue;
                bool thumb=digit==4;
                float lead=thumb?(segment==0?-.011f:.0061f):.0005f*(1-digit);
                float r=radius+(thumb?.016f:.012f);
                if(thumb&&segment==2)r+=.006f;
                float cosine=Mathf.Clamp((r*r+d*d+lead*lead-length*length)/(2*r*d),-.997f,.9996f);
                float sine=Mathf.Sqrt(1-cosine*cosine)*side*(thumb?-1:1);
                var target=(radial*cosine+Vector3.Cross(axis,radial)*sine)*(r/d)-radial+axis*lead;
                var turn=Quaternion.FromToRotation(offset,target);
                first.rotation=Quaternion.SlerpUnclamped(Quaternion.identity,turn,blend)*first.rotation;
                float error=(next.position-centre-axis*(along+lead)).magnitude-r;
                worst=Mathf.Max(worst,Mathf.Abs(error));
            }
            return worst;
        }
    }

    Grip leading,support;
    internal bool TownGrip;
    public float GripGap{get;private set;}
    public bool HandsBound=>leading!=null&&support!=null&&leading.Bound&&support.Bound;

    bool WrapShaft()
    {
        if(!TownGrip&&!(combatStroke==FilmStroke&&combatWeight>0))return false;
        leading??=new Grip(rightHand,true);
        support??=new Grip(leftHand,false);
        if(!HandsBound)return false;
        var shaft=brushPivot.position+brushPivot.right*.0146f+brushPivot.up*.0124f;
        GripGap=Mathf.Max(Clasp(leading,shaft,1,rightUpper,rightLower,rightHand,rightPalmBasis),
                          Clasp(support,shaft,-1,leftUpper,leftLower,leftHand,leftPalmBasis));
        return true;
    }

    float Clasp(Grip grip,Vector3 centre,float side,Transform upper,Transform lower,Transform hand,Quaternion basis)
    {
        Vector3 axis=brushPivot.forward;
        float radius=side>0?.0483f:.0406f;
        float length=Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,hand.position)-.002f;
        float slide=gripSpacing*.5f*side;
        var turn=Quaternion.AngleAxis(side>0?-44:1,axis);
        Vector3 wrist=turn*(brushPivot.right*((radius+.016f)*side)-brushPivot.up*.109f);
        // Reach by turning around the handle before allowing the grip to drift
        // lengthwise. Keep the changes continuous across overhead poses.
        Vector3 from=centre+wrist+axis*slide-upper.position;
        float reach=Mathf.Clamp01((from.magnitude-length+.014f)/.095f);
        if(reach>0)
        {
            var near=Vector3.ProjectOnPlane(upper.position-centre,axis);
            float angle=Mathf.Clamp(Vector3.SignedAngle(wrist,near,axis),-51,51);
            var twist=Quaternion.AngleAxis(reach*angle,axis);
            turn=twist*turn;
            wrist=twist*wrist;
            var aim=centre+wrist-upper.position;
            float a=Vector3.Dot(aim,axis);
            float range=Mathf.Sqrt(Mathf.Max(0,length*length-(aim-axis*a).sqrMagnitude));
            float limited=Mathf.Clamp(slide,-a-range,-a+range);
            slide+=Mathf.Clamp(limited-slide,-.107f,.107f);
        }
        var to=centre+axis*slide+wrist;
        var pose=turn*Quaternion.LookRotation(brushPivot.up,brushPivot.right)*basis;
        Solve(upper,lower,hand,to,transform.TransformDirection(new Vector3(side,-.7f,0)),pose);
        return grip.Close(centre,axis,radius,gripWeight);
    }
}
