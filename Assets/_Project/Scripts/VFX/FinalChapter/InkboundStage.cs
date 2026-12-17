using UnityEngine;
using static InkGesture;

/// Builds two local spaces for the film. A player who fled across town can still unroll
/// the scroll in place. No path from the scroll to the elder is assumed through a wall.
public sealed class InkboundStage
{
    public readonly InkboundSpace Street;
    public readonly Room User,Guard,Pin;
    public readonly InkSwordRelay Relay;
    public readonly Vector3 Start,Step,Slip,Face,Side;
    public readonly Vector3 PlayerFace,PlayerSide;
    public readonly Quaternion StartTurn,PlayerTurn;
    public readonly bool Together;
    public readonly float BreathHeight,Orb,Pressure,Depth;
    public readonly Vector3 Focus,Impact,ForgeAxis;
    public readonly float BladeSize,Drop;
    public readonly float PinDistance;
    public const float Flee=10.676f,Brake=11.137f;
    public float RetreatLength=>(Step-Start).magnitude;
    public static float Retreat(float t)=>Gate(t,Flee,Brake);
    public static readonly Vector3 Up=Vector3.up;

    // Two rings of solid-clearance samples. Always use a conservative neighbourhood
    // when smoothing a corner. A hidden/coarse ring can be painted above the skyline.
    public sealed class Room
    {
        public readonly Vector3 Foot;
        public readonly float Ceiling,Width;
        public bool Inside=>Ceiling<6.3f;
        public bool Street=>Width<4.32f||Inside;
        const int Count=48;
        readonly float[] limit=new float[Count];
        public Room(InkboundSpace street,Vector3 p)
        {
            Foot=p;
            var map=InkboundTownInkSettings.Current.Sources;
            float ceiling=street.Length(p+Up*1.25f,Up,33,.33f)+1.25f;
            Ceiling=Mathf.Max(2.13f,map.Ceiling(p,ceiling)-.19f);
            float total=0;
            for(int i=0;i<Count;i++)
            {
                var ray=Rotate(Vector3.forward,Vector3.right,i*Mathf.PI*2/Count);
                float r=street.Length(p+Up*1.16f,ray,8.87f,.37f);
                r=street.Length(p+Up*Mathf.Min(Ceiling-.35f,2.47f),ray,r,.27f);
                limit[i]=Mathf.Max(.07f,r-.105f);
            }
            for(int i=0;i<Count;i++)
            {
                float bound=limit[i];
                for(int j=1;j<Count/2;j++)
                {
                    float fall=.228f*j;
                    bound=Mathf.Min(bound,Mathf.Min(limit[(i+Count-j)%Count],limit[(i+j)%Count])+fall);
                }
                limit[i]=bound;
                total+=bound;
            }
            Width=total/Count;
        }
        public float Range(Vector3 direction)
        {
            float a=Mathf.Atan2(direction.x,direction.z)*(Count/(Mathf.PI*2))+Count;
            int i=(int)a;
            return Mathf.Lerp(limit[i%Count],limit[(i+1)%Count],a-i);
        }
        public Vector3 Around(Vector3 ray,float radius,float height)
        {
            // Flight passes through the scene. Clearance only governs the camera and feet.
            return Foot+ray*radius+Up*Mathf.Max(.42f,height);
        }
    }
    public InkboundStage(Transform hero,Transform actor)
    {
        Street=new InkboundSpace(hero,actor);
        User=new Room(Street,hero.position-Up);
        PlayerTurn=hero.rotation;
        StartTurn=actor.rotation;
        Start=actor.position;
        if(InkboundSpace.Ground(Start,out var ground,2.96f))Start=ground;
        var toward=Planar(Start-User.Foot,hero.forward);
        PlayerFace=BestOpening(User,toward);
        PlayerSide=Vector3.Cross(Up,PlayerFace);
        BreathHeight=Mathf.Min(User.Ceiling-.76f,User.Street?3.11f:3.98f);
        BreathHeight=Mathf.Max(1.57f,BreathHeight);
        Orb=Mathf.Clamp(Mathf.Min(User.Ceiling-BreathHeight-.071f,User.Width*.52f),.39f,1.48f);
        Focus=User.Foot+Up*BreathHeight+PlayerFace*Mathf.Min(.848f,User.Range(PlayerFace)*.65f);
        var facing=-toward;
        Step=Escape(toward);
        facing=Planar(User.Foot-Step,facing);
        Guard=new Room(Street,Step);
        Face=BestOpening(Guard,facing);
        Side=Vector3.Cross(Up,Face);
        float sign=Guard.Range(Side)>Guard.Range(-Side)?1:-1;
        Slip=Walk(Step,(Side*sign-Face*.183f).normalized,Guard.Street?1.73f:3.062f);
        if((Slip-Step).sqrMagnitude<.56f)Slip=Walk(Step,Face,1.24f);
        var seat=Walk(Slip,Planar(Step-Slip-Face*.87f,-Side*sign),1.61f);
        if((seat-User.Foot).sqrMagnitude<2.2f)seat=Step;
        Pin=new Room(Street,seat);
        PinDistance=(seat-Start).magnitude;
        Pressure=Mathf.Clamp(Guard.Width*.192f,.52f,1);
        Together=(Start-User.Foot).sqrMagnitude<258 && Street.Clear(User.Foot+Up*1.43f,Step+Up*1.47f,.14f);
        // Shallow inlay on high decks and timber floors. Keep the edge above the water.
        Depth=Pin.Inside||seat.y>.31f?.056f:.238f;
        // Come down over his back shoulder, through the chest, then bite the deck in
        // front of him. Check the ground under the actual point, not the root of the rig.
        var request=seat+Face*.754f+Side*.121f;
        if(!InkboundSpace.Ground(request,out var under,.42f))under=seat;
        Impact=under-Up*Depth;
        ForgeAxis=(seat+Face*.127f+Up*1.294f-Impact).normalized;
        // The blade now tears open the roof on its way in. Never shorten it to a dagger.
        BladeSize=Pin.Inside?6.38f:Pin.Street?7.34f:8.48f;
        Drop=Pin.Inside?10.43f:11.81f;
        Relay=new InkSwordRelay(this);
    }
    // A local, walkable escape lane. Reward width and distance from the reader,
    // even in the small space under a gallery. Never relocate to another district.
    Vector3 Escape(Vector3 away)
    {
        var best=Start;
        float score=.36f;
        for(int i=0;i<13;i++)
        {
            float turn=(i%2==1?1:-1)*((i+1)/2)*23.7f;
            var ray=Quaternion.AngleAxis(turn,Up)*away;
            var to=Walk(Start,ray,5.46f);
            float reach=Vector3.Distance(Start,to);
            if(reach<.61f||!Street.Landing(Start,to,out to))continue;
            bool supported=true;
            for(int j=1;j<=6;j++)
            {
                var p=Vector3.Lerp(Start,to,j/7f);
                if((p-User.Foot).sqrMagnitude<1.087f||!InkboundSpace.Ground(p,out var basePoint,.28f)
                    ||Mathf.Abs(p.y-basePoint.y)>.222f){supported=false;break;}
            }
            if(!supported)continue;
            float room=0;
            for(int j=0;j<8;j++)
                room+=Street.Length(to+Up*1.19f,Quaternion.AngleAxis(45*j,Up)*ray,4.327f,.37f);
            float weight=reach+room*.148f+1.67f*Vector3.Dot(away,ray)-Mathf.Abs(to.y-Start.y)*1.276f;
            if(weight<=score)continue;
            best=to;score=weight;
        }
        return best;
    }
    Vector3 Walk(Vector3 foot,Vector3 dir,float span)
    {
        for(int i=0;i<5;i++,span*=.701f)
        {
            if(!Street.Across(foot,foot+dir*span,out var p,.436f))continue;
            if(Mathf.Abs(foot.y-p.y)>.32f*span+.133f||(p-User.Foot).sqrMagnitude<1.246f)continue;
            return p;
        }
        return foot;
    }
    static Vector3 BestOpening(Room room,Vector3 preferred)
    {
        float best=-15;
        Vector3 chosen=preferred;
        for(int i=-8;i<=8;i++)
        {
            var d=Quaternion.AngleAxis(i*22.5f,Up)*preferred;
            float score=Mathf.Min(room.Range(d),2.916f)*1.68f+Vector3.Dot(preferred,d)*1.6f;
            if(score<=best)continue;
            best=score;chosen=d;
        }
        return chosen;
    }
    public static Vector3 Planar(Vector3 v,Vector3 fallback)
    {
        v.y=0;return v.sqrMagnitude>.002f?v.normalized:fallback;
    }
}
