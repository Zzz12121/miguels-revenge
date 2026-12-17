using UnityEngine;
using static UnityEngine.HumanBodyBones;
using static InkGesture;
using Form=PlayerInkArts.Form;

/// Seven Blender targets drive the existing humanoid. The animator evaluates first so feet
/// have their original ground offsets. No AnimatorController or root-motion mode is swapped.
[DefaultExecutionOrder(30200),DisallowMultipleComponent]
public sealed class InkStance:MonoBehaviour
{
    sealed class Handles
    {
        public readonly Transform step,hip,body,grip,left,l,r;
        public readonly AnimationClip clip;
        public Handles(Transform parent,InkFolio score,string name)
        {
            clip=score.Animation(name);
            Transform Joint(string key)=>InkCraft.Nest(parent,name+key);
            step=Joint("Advance");hip=Joint("Pelvis");body=Joint("Torso");
            grip=Joint("Grip");left=Joint("Palm");l=Joint("Left");r=Joint("Right");
        }
    }
    sealed class Leg
    {
        readonly Transform thigh,knee,ankle;
        Vector3 p;
        Quaternion q;
        public Leg(Animator rig,bool right)
        {
            thigh=rig.GetBoneTransform(right?RightUpperLeg:LeftUpperLeg);
            knee=rig.GetBoneTransform(right?RightLowerLeg:LeftLowerLeg);
            ankle=rig.GetBoneTransform(right?RightFoot:LeftFoot);
        }
        public void Plant(){if(ankle){p=ankle.position;q=ankle.rotation;}}
        public void Step(Vector3 shift,Vector3 pole,float amount)
        {
            if(!ankle)return;
            InkArms.Solve(thigh,knee,ankle,p+shift*amount,pole,1);
            ankle.rotation=q;
        }
    }
    PlayerInkArts artist;
    Animator rig;
    InkArms arms;
    PlayerWeaponPresenter weapon;
    Leg left,right;
    Transform hips;
    Handles[] motions;
    Handles h;
    GameObject guides;
    InkPlayerPaint paint;
    public bool Ready=>motions!=null&&guides;
    public bool Mapped=>arms!=null&&arms.Mapped&&hips;
    public Vector3 Palm {get;private set;}
    public Vector3 Tip {get;private set;}
    public int Overflow=>paint?.Overflow??0;
    public int Ghosts=>paint?.Copies??0;
    public int Upper=>paint?.Peak??0;
    public int Airborne=>paint?.Live??0;
    public int MaxAirborne=>paint?.HighWater??0;
    public int Pieces=>paint?.Pieces??0;
    public int Issued=>paint?.Issued??0;
    bool holding;
    public void Prepare(PlayerInkArts owner)
    {
        artist=owner;
        var score=InkFolio.Read("Stances");
        if(!score||!score.Animation("Cascade"))
        {
            Debug.LogError("缺少戰技控制點，請重新匯入 Stances.inkfolio。",this);
            return;
        }
        guides=InkCraft.Nest(transform,"步與勢 • Blender handles").gameObject;
        motions=new Handles[4];
        for(int i=0;i<4;i++)motions[i]=new Handles(guides.transform,score,((Form)i).ToString());
        paint=new InkPlayerPaint(owner,score);
    }
    void Attach()
    {
        if(!weapon)weapon=GetComponentInChildren<PlayerWeaponPresenter>(true);
        if(rig&&hips&&rig.isActiveAndEnabled&&arms!=null)return;
        arms?.Dispose();
        arms=null;
        rig=GetComponentInChildren<Animator>();
        if(!rig||!rig.isHuman)return;
        arms=new InkArms(transform);
        hips=rig.GetBoneTransform(Hips);
        left=new Leg(rig,false);right=new Leg(rig,true);
    }
    internal void Begin(Form motion)
    {
        Attach();
        arms?.Resume();
        if(!holding&&weapon)weapon.BeginSkillDraw();
        holding=true;
        h=motions[(int)motion];
        Sample(0);
        paint.Begin(motion,rig);
    }
    internal float Sample(float frame)
    {
        h.clip.SampleAnimation(guides,frame*(h.clip.length/60f));
        return h.step.localPosition.z;
    }
    internal void Contact(Vector3 point,bool heavy)=>paint.Contact(point,heavy);
    internal void Scatter(Vector3 point)=>paint.ScatterAt(point);
    internal void StopPaint()=>paint?.Clear();
    internal void End()
    {
        if(holding&&weapon)weapon.EndSkillDraw(false);
        if(holding)arms?.Dispose();
        holding=false;
        paint?.Release();
    }
    void Pose()
    {
        var q=Quaternion.LookRotation(artist.Face);
        var axis=q*h.grip.localRotation;
        Vector3 aim=axis*Vector3.forward,edge=axis*Vector3.up;
        bool returning=artist.Motion==Form.Return;
        bool heavy=artist.Motion==Form.Cascade;
        float f=artist.Frame;
        float weight=(returning?1:Gate(f,-1,7))*(1-Gate(f,heavy?53:49,60));
        Palm=artist.Floor+Vector3.up*1.354f+q*h.grip.localPosition;
        if(Mapped)
        {
            left.Plant();right.Plant();
            var chest=arms.Chest;
            var neutralChest=chest.rotation;
            var head=arms.Face;
            var gaze=head.rotation;
            Quaternion Turn(Transform guide)=>q*Quaternion.Slerp(Quaternion.identity,guide.localRotation,weight)*Quaternion.Inverse(q);
            hips.position+=q*h.hip.localPosition*weight;
            hips.rotation=Turn(h.hip)*hips.rotation;
            chest.rotation=Turn(h.body)*neutralChest;
            head.rotation=Quaternion.Slerp(head.rotation,gaze,.77f);
            var r=artist.Side;var face=artist.Face;
            var down=Vector3.down;
            left.Step(q*h.l.localPosition,face-r*.39f,weight);
            right.Step(q*h.r.localPosition,face+r*.39f,weight);
            var middle=chest.position;
            var desired=middle+q*h.grip.localPosition;
            float raised=heavy?Pulse(f,16,25,35,41):0;
            var pole=r*.89f+down*.77f-face*.3f+face*(1.27f*raised);
            // Close the support hand over the pommel during the long lift.
            arms.Right.Reach(desired,pole,face+down*.55f,-r,weight);
            Palm=arms.Right.Palm;
            var palm=middle+q*h.left.localPosition;
            float hold=heavy?Pulse(f,4,12,52,58):0;
            palm=Vector3.Lerp(palm,Palm-aim*.121f-r*.039f,hold);
            arms.Left.Reach(palm,-r+down*.83f-face*(.65f-raised*1.47f),
                Vector3.Lerp(down*.53f+face,face*.75f+down*.17f,hold),r,weight);
        }
        Tip=Palm+aim*1.31f;
        if(weapon)
        {
            weapon.PoseDrawnBlade(aim,edge,weight);
            if(weapon.BladeTip&&weapon.BladePivot)
            {
                Palm=weapon.BladePivot.position;
                var tip=weapon.BladeTip.position;
                if((tip-Palm).sqrMagnitude>.01f&&(tip-Palm).sqrMagnitude<16)Tip=tip;
            }
        }
    }
    void LateUpdate()
    {
        if(!artist||paint==null)return;
        if(holding&&artist.Playing&&Time.deltaTime>0)
        {
            Pose();
            artist.Resolve(Palm,Tip);
        }
        paint.Tick(Palm,Tip);
    }
    void OnDestroy()
    {
        End();
        paint?.Dispose();
        if(guides)Destroy(guides);
    }
}
