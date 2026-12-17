using UnityEngine;
using static InkGesture;

/// Additive track for the town finale only. The same two-hand constraints that deliver
/// ordinary brush cuts bind every key to the real shaft, pivot and tip after animation.
public sealed partial class CalligraphyBrushPresentation
{
    const int FilmStroke=19;
    float film;
    Footing leftAnkle,rightAnkle;

    Transform[] finalBones;
    Quaternion[] lastAngles;
    Vector3 lastOrigin;
    float releaseTime;

    // The authored defeat clip starts standing. Sample the last supported frame
    // before combat cleanup resets the rig and blend into the original fall.
    internal void KeepPinForDefeat()
    {
        if(combatStroke!=FilmStroke||film<44.68f||!visual||!rightHand||!brushPivot)return;
        finalBones??=new[]{leftThigh,leftShin,leftAnkle.ankle,rightThigh,rightShin,rightAnkle.ankle,
            chest,neck,head,rightUpper,rightLower,rightHand,leftUpper,leftLower,leftHand};
        lastAngles??=new Quaternion[finalBones.Length];
        for(int i=0;i<finalBones.Length;i++)
            if(finalBones[i])lastAngles[i]=finalBones[i].localRotation;
        lastOrigin=visual.localPosition;
        releaseTime=.681f;
        falling=new FallingBrush{active=true};
        defeatBrushOffset=Quaternion.Inverse(rightHand.rotation)*(brushPivot.position-rightHand.position);
        defeatBrushRotation=Quaternion.Inverse(rightHand.rotation)*brushPivot.rotation;
    }

    void ReleasePin()
    {
        if(releaseTime<=0)return;
        var weight=Gate(releaseTime,0,.681f);
        for(int i=0;i<finalBones.Length;i++)
        {
            var bone=finalBones[i];
            if(bone)bone.localRotation=Quaternion.Slerp(bone.localRotation,lastAngles[i],weight);
        }
        visual.localPosition=Vector3.Lerp(visualPosition,lastOrigin,weight);
        releaseTime-=Time.deltaTime;
    }

    // Once the fingers open in defeat_03 the old weapon attachment drives
    // the entire head through the floor. Keep it on the same fading renderer,
    // but let the two weighted ends tumble and settle on the actual stone.
    struct FallingBrush
    {
        public bool active,loose;
        public float clock;
        public Vector3 ferrule,hair,heelVelocity,hairVelocity;
        public Quaternion orientation;
    }
    FallingBrush falling;
    const float Heel=.79f,Hair=1.29f;
    float Support(Vector3 point)
    {
        point.y=transform.position.y;
        if(Physics.Raycast(point+Vector3.up*.84f,Vector3.down,out var step,1.67f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&step.normal.y>.45f
            &&step.collider.gameObject.isStatic)return step.point.y;
        return InkboundSpace.Ground(point,out var nearest,1.16f)?nearest.y:point.y;
    }
    void GroundBrush(float dt)
    {
        ref var f=ref falling;
        f.clock+=dt;
        if(!f.loose)
        {
            if(f.clock<.928f)return;
            f.loose=true;
            var shaft=brushPivot.position+brushPivot.right*.0146f+brushPivot.up*.0124f;
            f.orientation=brushPivot.rotation;
            f.ferrule=shaft-brushPivot.forward*Heel;
            f.hair=shaft+brushPivot.forward*Hair;
            f.heelVelocity=transform.right*.831f+transform.forward*.37f+Vector3.up*.73f;
            f.hairVelocity=transform.right*.48f-transform.forward*.28f;
            dt=Mathf.Min(dt,f.clock-.928f);
        }
        // Substep the short bounce independently of the refresh rate. Project
        // the rod back to its rest length after each step, then solve contacts.
        int count=Mathf.Clamp(Mathf.CeilToInt(dt*120),1,40);
        float step=dt/count;
        for(int j=0;step>.00001f&&j<count&&f.clock<3.78f;j++)
        {
            var a=f.ferrule;var b=f.hair;
            var g=Vector3.down*(9.81f*step);
            f.ferrule+=(f.heelVelocity+g)*step;
            f.hair+=(f.hairVelocity+g)*step;
            float low=Support(f.ferrule)+.078f,high=Support(f.hair)+.142f;
            for(int pass=0;pass<5;pass++)
            {
                var rod=f.hair-f.ferrule;
                var correction=rod-rod.normalized*(Heel+Hair);
                f.hair-=correction*.43f;
                f.ferrule+=correction*.57f;
                f.ferrule.y=Mathf.Max(f.ferrule.y,low);
                f.hair.y=Mathf.Max(f.hair.y,high);
            }
            Contact(ref f.heelVelocity,(f.ferrule-a)/step,f.ferrule,low,step,false);
            Contact(ref f.hairVelocity,(f.hair-b)/step,f.hair,high,step,true);
        }
        var axis=(f.hair-f.ferrule).normalized;
        f.orientation=Quaternion.FromToRotation(f.orientation*Vector3.forward,axis)*f.orientation;
        var origin=f.ferrule+axis*Heel-f.orientation*new Vector3(.0146f,.0124f,0);
        brushPivot.SetPositionAndRotation(origin,f.orientation);
    }
    static void Contact(ref Vector3 speed,Vector3 solved,Vector3 at,float plane,float step,bool wet)
    {
        float incoming=-speed.y;
        speed=solved;
        if(at.y>plane+.00001f)return;
        if(incoming>1.51f)
            InkFoley.Play(wet?InkFoley.Sound.Touch2:InkFoley.Sound.Thump,at,wet?.215f:.134f,wet?.88f:1.25f);
        speed*=Mathf.Exp(-step*(wet?12:8));
        speed.y=incoming>.54f?incoming*(wet?.085f:.219f):0;
    }

    readonly struct Footing
    {
        public readonly Transform ankle;
        public readonly Vector3 position;
        public readonly Quaternion rotation;

        public Footing(Transform foot,Transform root)
        {
            ankle=foot;
            position=root.InverseTransformPoint(foot.position);
            rotation=Quaternion.Inverse(root.rotation)*foot.rotation;
        }
    }

    // Slide along the blade with one knee giving way. Keep the ankle rotations
    // independent of the leg bend, so the boots cannot swing through the deck.
    void Plant(Footing foot,Transform thigh,Transform calf,float side,float weight)
    {
        if(!foot.ankle||!thigh||!calf)return;
        Vector3 goal=transform.TransformPoint(foot.position)+side*(transform.right*.096f-transform.forward*.155f);
        var current=foot.ankle;
        Solve(thigh,calf,current,Vector3.Lerp(current.position,goal,weight),
            transform.forward+transform.right*(side*.283f),
            Quaternion.Slerp(current.rotation,transform.rotation*foot.rotation,weight));
    }

    // The brush is supported by the floor after the impact. Iterate a short
    // reach projection so neither hand can be pulled loose as the chest folds.
    void SettleBristles()
    {
        float weight=Gate(film,39.7f,40.13f);
        var p=brushTip.position;
        float floor=transform.position.y;
        for(int k=0;k<7;k++)
        {
            // Pitch changes the horizontal distance of the tip. Re-sample
            // the actual bridge deck there, not a point on the navigation mesh
            // at the previous pitch, which can jump across its search radius.
            if(k<4||k==6)
            {
                floor=Support(brushTip.position);
            }
            float y=Mathf.Lerp(p.y,floor+.044f,weight);
            var center=brushPivot.position;
            var tip=brushTip.position-center;
            float length=tip.magnitude;
            if(length<.01f)return;
            float h=Mathf.Clamp(center.y-y,0,length*.985f);
            var along=Vector3.ProjectOnPlane(tip,Vector3.up).normalized;
            var goal=along*Mathf.Sqrt(length*length-h*h)-Vector3.up*h;
            brushPivot.rotation=Quaternion.FromToRotation(tip,goal)*brushPivot.rotation;
            var wrist=-brushPivot.up*.075f-brushPivot.right*.025f;
            var span=brushPivot.forward*(gripSpacing*.5f);
            FitGrip(ref center,rightUpper,rightLower,rightHand,wrist+span);
            FitGrip(ref center,leftUpper,leftLower,leftHand,wrist-span);
            brushPivot.position=center;
        }
    }
    public Vector3 Mouth=>head?head.position+transform.forward*.196f+Vector3.down*.052f:transform.position+Vector3.up*1.94f;
    public Vector3 Heart=>chest?chest.position+transform.forward*.09f:transform.position+Vector3.up*1.48f;
    public void Resist(float clock)
    {
        if(defeated)return;
        swingClock=-1;film=clock;
        SetCombatPose(FilmStroke,0);
    }
    readonly struct Key
    {
        public readonly float time;
        public readonly Quaternion shaft;
        public readonly Vector3 hands,body,look;
        public Key(float t,float pitch,float yaw,float roll,float x,float y,float z,
                   float lean,float twist,float shift,float tilt,float turn,float bank=0)
        {
            time=t;shaft=Quaternion.Euler(pitch,yaw,roll);
            hands=new(x,y,z);body=new(lean,twist,shift);look=new(tilt,turn,bank);
        }
    }
    // time | shaft pitch/yaw/bank | grip offset | hips/torso | gaze and lateral lean
    static readonly Key[] Resistance=
    {
        new(0,-22,64,0, 0,0,0, 0,0,0, 0,0),
        new(2.15f,-17,72,6, .08f,-.08f,-.03f, 6,9,.025f, 8,-13),
        new(6.1f,-26,57,-6, .04f,.08f,.08f, -3,-8,0, -14,18),
        new(8.81f,-32,36,0, .03f,.11f,.11f, -8,-17,.027f, -17,12),
        new(9.81f,-19,49,-12, -.04f,.23f,.08f, -3,12,.09f, -14,-12),
        new(10.18f,-51,76,21, .02f,.36f,.13f, -18,26,.177f, -9,-6,9),
        new(10.44f,-58,73,7, .18f,.28f,.01f, -4,8,.059f, -11,-9),
        new(10.669f,3,28,-29, -.12f,-.11f,.09f, 19,-31,.271f, -26,24,-9),
        new(10.893f,16,-68,-11, -.07f,-.091f,.068f, 7,-39,.094f, -14,-12,-13),
        new(11.131f,-17,-33,18, -.06f,.13f,.128f, 14,-28,.263f, -23,14,7),
        new(11.643f,-68,81,11, .16f,.19f,.03f, -8,15,.035f, -21,-18),
        new(13.46f,-32,67,-9, .14f,.09f,-.06f, -11,27,.057f, -15,16),
        new(15.23f,-52,-14,0, -.08f,.21f,.14f, -5,-22,.107f, -13,11),
        new(16.41f,9,-81,-32, -.19f,-.17f,-.13f, 11,-42,.239f, -6,18,12),
        // Two opposing parries with a shoulder recovery between sets of blades.
        new(16.79f,-4,-44,-14, -.09f,.06f,.19f, 5,-26,.13f, -13,16),
        new(17.27f,-49,71,12, .17f,.38f,.12f, -11,36,.018f, -7,-22,-12),
        new(17.77f,-31,93,26, .16f,.25f,-.05f, 0,49,.073f, -11,-27,-6),
        new(18.34f,5,-68,-16, -.21f,-.03f,.22f, 15,-38,.184f, -17,25,7),
        new(18.93f,17,-42,-7, -.23f,-.21f,.21f, 19,-21,.24f, -23,18),
        new(19.51f,-38,34,14, .06f,.26f,.26f, 0,19,.088f, -11,-22),
        new(20.16f,-53,66,17, .09f,.23f,.03f, -8,28,.134f, -8,-15,-8),
        new(21.44f,-72,47,-9, -.02f,.29f,.18f, 9,21,.211f, -17,-21),
        new(22.38f,-69,-36,-8, -.19f,.23f,-.02f, -12,-37,.12f, -8,-32,-6),
        new(22.94f,12,-92,-8, -.17f,-.13f,-.06f, 23,-38,.23f, 4,35,19),
        new(23.71f,-36,71,24, .17f,.21f,-.03f, -13,27,.03f, -6,-25,-13),
        new(24.32f,33,67,8, .19f,-.16f,-.11f, 25,44,.249f, -15,-30,-19),
        new(24.96f,24,-7,-14, .03f,-.19f,.26f, 26,-9,.24f, -14,-7),
        new(25.43f,-46,-83,-16, -.13f,.32f,.12f, -12,-37,.014f, -14,26,9),
        // Gather, lunge and release a counter-current.
        new(26.18f,-72,-38,14, -.07f,.47f,-.11f, -7,-42,.13f, 3,38,6),
        new(26.62f,-48,-18,-16, -.12f,.35f,-.16f, -14,-38,.18f, 2,25),
        new(26.94f,3,5,3, .06f,.014f,.34f, 23,23,.147f, -14,-15,-9),
        new(27.58f,-4,4,6, .06f,.07f,.27f, 16,16,.08f, -13,-19),
        new(28.3f,-46,52,23, .12f,.24f,-.09f, -15,31,.18f, -11,-29,-12),
        new(28.93f,-69,-36,-12, -.09f,.29f,.16f, 6,-16,.159f, -23,7,9),
        new(29.99f,-66,-17,-17, -.12f,.38f,.21f, 11,-23,.23f, -27,16),
        new(30.34f,-73,82,31, .21f,.21f,-.12f, -18,39,.18f, -13,-19,-15),
        new(31.31f,16,64,11, .17f,-.24f,.07f, 34,18,.24f, 8,-25,-12),
        new(33.71f,23,43,14, .11f,-.13f,.02f, 21,17,.175f, 14,-16,-7),
        new(35.77f,12,63,-6, .11f,-.16f,.039f, 14,23,.156f, -38,-12,-5),
        new(37.88f,-29,64,-15, .02f,.29f,.12f, -12,-12,.089f, -28,17),
        new(39.27f,-5,76,-8, -.11f,.55f,.161f, -13,-25,.124f, -22,11),
        new(39.50f,-9,76,2, -.09f,.52f,.13f, -16,-22,.073f, -19,16),
        new(39.66f,18,72,17, .14f,-.17f,.23f, 32,17,.286f, 9,-24,-7),
        new(40.31f,27,78,22, .19f,-.21f,.11f, 24,13,.237f, 13,-14,-3),
        new(41.87f,24,68,19, .14f,-.24f,.17f, 12,7,.196f, -16,-4),
        new(42.44f,23,77,16, .16f,-.21f,.11f, 7,11,.177f, -21,-18),
        new(42.81f,34,69,21, .18f,-.27f,.19f, 33,6,.283f, 17,-7,-11),
        new(43.48f,31,71,14, .16f,-.217f,.19f, 21,8,.234f, 6,-13,-7),
        new(44.86f,28,76,17, .22f,-.262f,.12f, 28,12,.261f, 18,-17,-9),
        new(45.51f,29,79,14, .23f,-.261f,.131f, 32,14,.274f, 22,-19,-8)
    };
    void FilmPosture(Vector3 neutral,ref Vector3 center,ref Quaternion q)
    {
        int i=1;
        while(i<Resistance.Length-1&&film>Resistance[i].time)i++;
        ref readonly var a=ref Resistance[i-1];
        ref readonly var b=ref Resistance[i];
        float f=Gate(film,a.time,b.time);
        Vector3 hips=Vector3.Lerp(a.body,b.body,f),gaze=Vector3.Lerp(a.look,b.look,f);
        float effort=Pulse(film,19.4f,19.7f,21.57f,21.93f)+Pulse(film,28.71f,28.99f,30,30.26f);
        float shiver=effort*Mathf.Sin(film*44)*.034f;
        float breath=Mathf.Sin(film*2.71f)*(.018f+.026f*Pulse(film,30.33f,31.45f,38,39));
        center=neutral+Vector3.Lerp(a.hands,b.hands,f)+new Vector3(shiver,breath,-Mathf.Abs(shiver)*2);
        float drop=Gate(film,39.512f,40.074f);
        float quiver=Pulse(film,39.521f,39.622f,39.664f,40.32f)*Mathf.Sin(film*42);
        center+=new Vector3(.053f*drop,-.138f*drop+.035f*quiver,-.073f*drop);
        q=Quaternion.Slerp(a.shaft,b.shaft,f)*Quaternion.Euler(9*drop+quiver*4,6*drop,shiver*91);
        var right=transform.right;
        var forward=transform.forward;
        var up=Vector3.up;
        void Twist(Transform bone,Quaternion rest,float pitch,float yaw,float roll)
        {
            if(!bone)return;
            bone.localRotation=rest;
            bone.rotation=Quaternion.AngleAxis(yaw,up)*Quaternion.AngleAxis(roll,forward)*Quaternion.AngleAxis(pitch,right)*bone.rotation;
        }
        float sink=Gate(film,39.508f,39.834f);
        float gasp=Pulse(film,40.63f,41.961f,42.384f,42.79f);
        float buckle=sink*(.255f-.102f*gasp)+.078f*Gate(film,42.51f,42.807f)
            +.049f*Gate(film,43.781f,45.375f)-quiver*.018f;
        center+=new Vector3(-.061f,-.738f,.422f)*buckle;
        Twist(chest,chestRest,hips.x+shiver*147+breath*44+sink*13-6*gasp,hips.y+5*sink,gaze.z-6*sink);
        Twist(neck,neckRest,gaze.x*.48f,gaze.y*.45f,0);
        Twist(head,headRest,gaze.x*.52f,gaze.y*.55f,-gaze.z*.37f);
        float load=hips.z;
        float lead=Pulse(film,10.51f,10.688f,10.904f,11.23f)+Pulse(film,24.01f,24.19f,24.31f,24.54f);
        Twist(leftThigh,leftThighRest,-load*126-lead*17,0,-load*28);
        Twist(rightThigh,rightThighRest,-load*85,0,load*19);
        Twist(leftShin,leftShinRest,load*198+lead*23,0,0);
        Twist(rightShin,rightShinRest,load*162,0,0);
        visual.localPosition=visualPosition+Vector3.down*load*.738f;
        if(sink>.0001f)
        {
            visual.position+=buckle*(forward*.408f-up);
            Plant(leftAnkle,leftThigh,leftShin,-1,sink);
            Plant(rightAnkle,rightThigh,rightShin,1,sink);
        }
    }
}
