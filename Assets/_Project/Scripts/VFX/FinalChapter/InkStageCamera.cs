using System;
using UnityEngine;
using Unity.Cinemachine;
using static InkGesture;

/// Operates the actual game camera. The first move inherits the live aiming angle and FOV.
/// Pick a side with clearance once at each cut. Dolly inward on obstruction without orbit jitter.
public sealed class InkStageCamera:IDisposable
{
    public readonly Camera Eye;
    readonly ThirdPersonCamera orbit;
    readonly CinemachineBrain brain;
    readonly bool live,follow;
    readonly Vector3 position;
    readonly Quaternion rotation;
    readonly float startingFov,near;
    readonly InkboundStage stage;
    readonly Vector3 f,r,u,v;
    public int Index{get;private set;}=-1;
    public InkWelcome People{get;set;}
    public int Retakes{get;private set;}
    public Vector3 Subject{get;private set;}
    public float Distance{get;private set;}
    float azimuth,dolly;
    Vector3 greetingAxis,greetingCentre,avoid;
    float clearance;
    static readonly Vector3 Up=Vector3.up;

    public InkStageCamera(Camera eye,InkboundStage m)
    {
        Eye=eye;stage=m;
        orbit=eye.GetComponent<ThirdPersonCamera>();
        brain=eye.GetComponent<CinemachineBrain>();
        live=brain&&brain.enabled;
        follow=orbit&&orbit.enabled;
        near=eye.nearClipPlane;
        startingFov=eye.fieldOfView;
        position=eye.transform.position;rotation=eye.transform.rotation;
        if(live)brain.enabled=false;
        if(follow)orbit.enabled=false;
        eye.nearClipPlane=.069f;
        f=m.Face;r=m.Side;
        u=m.PlayerFace;v=m.PlayerSide;
    }
    public void Dispose()
    {
        if(!Eye)return;
        Eye.fieldOfView=startingFov;
        Eye.nearClipPlane=near;
        Eye.transform.SetPositionAndRotation(position,rotation);
        if(follow&&orbit){orbit.enabled=true;orbit.SnapToTarget();}
        if(live&&brain)brain.enabled=true;
    }

    Vector3 Around(Vector3 face,Vector3 side,float degrees,float length,float height)
        =>Rotate(face,side,degrees*Mathf.Deg2Rad)*length+Up*height;
    public Vector3 Frame(float t,float fall,Vector3 root,Vector3 tip,Vector3 mouth,Vector3 book,Vector3 core,Vector3 eyes,Vector3 sign)
    {
        var actor=root+Up*1.397f;
        var player=stage.User.Foot;
        var witness=player+Up*1.4f;
        bool indoor=stage.User.Inside;
        bool closed=stage.Pin.Inside;
        float pressure=stage.Pressure;
        var spike=stage.Impact;
        var anvil=stage.ForgeAxis;
        var apex=spike+anvil*stage.Drop;
        float heat=stage.Orb;
        float shake=0,bank=0,open=1;
        int shot;
        Vector3 subject,offset;
        float fov;
        bool free=false;
        clearance=0;
        if((t>=9.817f&&t<10.272f)||(t>=11.987f&&t<InkSwordRelay.Launch)||(t>35.78f&&t<37.338f))
        {
            avoid=actor;
            clearance=.95f;
        }
        if(fall>1.31f)
        {
            // Witnesses start from their day in the town, just beyond the player's shoulder.
            if(fall<5.2f)
            {
                shot=22;
                float h=Gate(fall,1.31f,5.2f);
                subject=witness+u*(1.13f*h)-Up*.139f;
                offset=Around(u,v,-147-18*h,3.38f+1.48f*h,.52f+.89f*h);
                fov=49+5*h;
            }
            else if(fall<9.73f&&People!=null&&People.FaceReady)
            {
                bool reply=fall>7.12f&&People.Answering;
                shot=reply?25:23;
                float h=reply?Gate(fall,7.12f,9.73f):Gate(fall,5.2f,7.12f);
                var eyesAt=reply?People.Response:People.Gaze;
                if(Index!=shot)
                {
                    greetingAxis=InkboundStage.Planar(witness-eyesAt,-u);
                    greetingCentre=eyesAt;
                }
                // Track an approaching resident without whipping around as they pass the player.
                var move=eyesAt-greetingCentre;
                var limit=reply?.84f:.29f;
                subject=eyesAt-Vector3.ClampMagnitude(move,limit)*(.42f+.2f*h);
                var gaze=greetingAxis;
                var sideways=Vector3.Cross(Up,gaze);
                offset=Around(gaze,sideways,reply?-17-14*h:14+7*h,reply?2.84f+.91f*h:2.23f-.421f*h,.094f+.174f*h);
                fov=reply?48:39;
            }
            else if(fall<9.73f)
            {
                shot=23;
                subject=witness+u*.81f;
                offset=Around(u,v,-166,3.72f,1.27f);
                fov=59;
            }
            else
            {
                shot=24;
                float h=Gate(fall,9.73f,14.61f);
                subject=witness-Up*(.287f*h);
                offset=Around(u,v,126-96*h,5.16f+4.91f*h,1.32f+4.26f*h);
                fov=54;
            }
        }
        else if(t<2.25f)
        {
            shot=0;
            float h=Gate(t,0,1.723f);
            subject=Vector3.Lerp(witness,book,h);
            offset=Around(u,v,116+9*h,1.37f-.24f*h,.41f);
            open=h;fov=37;
        }
        else if(t<4.7f)
        {
            shot=1;
            float h=Gate(t,2.25f,4.7f);
            subject=Vector3.Lerp(witness,core,.36f+.17f*h);
            offset=Around(u,v,76-35*h,2.39f+2.18f*h,.061f+.297f*h);
            fov=44+5*h;
        }
        else if(t<6.98f)
        {
            shot=2;
            float h=Gate(t,4.7f,6.98f);
            subject=indoor?Vector3.Lerp(witness,core,.6f):core;
            offset=indoor?Around(u,v,103-42*h,4.76f-.62f*h,.31f):
                Around(u,v,129-48*h,10.4f+7.5f*h,6.69f+12*h);
            fov=56;
        }
        else if(t<9.817f)
        {
            shot=3;
            float h=Gate(t,6.98f,9.71f);
            subject=core;
            offset=Around(u,v,142+38*h,(3.12f-.61f*h)*heat+.394f,.43f-.493f*h);
            fov=54-8*Gate(t,9.17f,9.729f);
            shake=.013f*Gate(t,8.7f,9.44f)*(1-Gate(t,9.45f,9.59f));
        }
        else if(t<10.272f)
        {
            shot=4;
            float h=1-Mathf.Exp(-(t-9.817f)*5.66f);
            subject=Vector3.Lerp(core,witness,.36f+.218f*h);
            offset=Around(u,v,-73+25*h,(indoor?1.731f:2.74f)*(1+h*1.379f),-.37f-.576f*h);
            fov=68-11*h;bank=6.41f*(1-h);
            shake=.067f*(1-Gate(t,9.817f,10.057f));
        }
        else if(t<10.623f)
        {
            shot=29;
            float h=Gate(t,10.212f,10.742f);
            subject=mouth+Up*.041f;
            offset=Around(f,r,-38+17*h,1.662f-.31f*h,.079f);
            fov=36-4*h;bank=2*h;
            avoid=witness;clearance=.7f;
        }
        else if(t<11.193f)
        {
            shot=30;
            float h=Gate(t,10.584f,11.21f);
            var from=InkboundStage.Planar(stage.Start-stage.Step,f);
            var across=Vector3.Cross(Up,from);
            var centre=Vector3.Lerp(stage.Start,stage.Step,.358f+.294f*h)+Up*1.14f;
            subject=Vector3.Lerp(centre,actor-Up*.291f,.29f);
            offset=Around(from,across,-68-12*h,4.074f+1.431f*h,.187f+.38f*h);
            fov=49+7*h;bank=2-8*h;
            shake=.037f*Pulse(t,10.64f,10.681f,10.717f,10.822f);
            avoid=witness;clearance=.79f;
        }
        else if(t<11.987f)
        {
            shot=5;
            float h=Gate(t,10.966f,12.227f);
            subject=player+Up*(9.35f+h*1.21f)-u*1.63f;
            offset=Around(u,v,-17+33*h,28.79f+7.24f*h,8.84f-6.02f*h);
            fov=56-7*h;free=true;bank=-6.45f+h*7;
        }
        else if(t<12.954f)
        {
            shot=26;
            float h=Gate(t,11.816f,12.964f);
            subject=Vector3.Lerp(eyes+Up*.05f+u*.063f,sign,.476f)-Up*.036f;
            offset=Around(u,v,-16+23*h,1.203f-.283f*h,-.038f+.088f*h);
            fov=34-6*h;bank=-4+3*h;
        }
        else if(t<InkSwordRelay.Launch)
        {
            shot=27;
            float h=Gate(t,12.954f,13.178f);
            subject=Vector3.Lerp(eyes,sign,.35f)+u*.064f;
            offset=Around(u,v,44+48*h,1.61f+.418f*h,-.16f-.113f*h);
            fov=38+h*7;bank=3-11*h;shake=.016f*Pulse(t,13.03f,13.094f,13.128f,13.212f);
        }
        else if(t<InkSwordRelay.Exit)
        {
            shot=28;
            var rail=stage.Relay;
            var centre=rail.At(t);
            var aim=rail.Heading(t);
            // Let the swords overtake each other across the lens. Never switch a
            // camera parent or inherit their local spin.
            offset=-aim*3.33f;
            subject=centre-offset;
            fov=InkSwordRelay.Field(t);
            bank=InkSwordRelay.Bank(t);
            free=true;
        }
        else if(t<16.641f)
        {
            shot=6;
            float h=Gate(t,16.21f,16.68f);
            subject=mouth+Up*.057f;
            offset=Around(f,r,-19+10*h,1.432f-.369f*h,-.098f+.058f*h);
            fov=37-h*5;bank=-3.81f+2.21f*h;
        }
        else if(t<18.716f)
        {
            shot=7;
            float h=Gate(t,16.641f,18.716f);
            subject=actor+f*.38f;
            offset=Around(f,r,59+27*h,5.43f-.462f*h,.683f+.344f*h);
            fov=49;bank=2-3*h;
            shake=.041f*Pulse(t,16.813f,16.943f,17.012f,17.391f)+.05f*Pulse(t,18,18.16f,18.21f,18.47f);
        }
        else if(t<21.925f)
        {
            shot=8;
            float h=Gate(t,18.716f,21.925f);
            subject=actor+f*.841f+Up*.125f;
            offset=Around(f,r,-21-48*h,5.24f-1.048f*h,.88f-.671f*h);
            fov=48;bank=-2*h;
        }
        else if(t<24.352f)
        {
            shot=9;
            float h=Gate(t,21.925f,24.352f);
            subject=actor;
            offset=Around(f,r,36-65*h,5.85f-.914f*h,1.367f-.635f*h);
            fov=53;bank=4*Mathf.Sin(h*Mathf.PI);
        }
        else if(t<26.713f)
        {
            shot=10;
            float h=Gate(t,24.352f,26.713f);
            subject=actor+Up*.072f;
            offset=Around(f,r,69-32*h,4.68f-1.37f*h,-.64f+.874f*h);
            fov=46;
        }
        else if(t<28.35f)
        {
            shot=11;
            float h=Gate(t,26.713f,28.35f);
            subject=actor+f*(.824f+pressure*2.05f*h);
            offset=Around(f,r,118-41*h,4.628f+1.477f*h,.524f+.672f*h);
            fov=55;bank=-3;
            shake=.057f*(1-Gate(t,26.921f,27.196f));
        }
        else if(t<30.67f)
        {
            shot=12;
            float h=Gate(t,28.35f,30.67f);
            subject=actor+f*.54f;
            offset=Around(f,r,-77+23*h,5.67f-.61f*h,.811f-.74f*h);
            fov=51;bank=2.4f;
            shake=.088f*Pulse(t,30,30.14f,30.19f,30.45f);
        }
        else if(t<32.63f)
        {
            shot=13;
            float h=Gate(t,30.67f,32.63f);
            subject=Vector3.Lerp(actor,mouth,.37f);
            offset=Around(f,r,-28+18*h,2.75f-.338f*h,.398f);
            fov=41;
        }
        else if(t<35.78f)
        {
            shot=14;
            float h=Gate(t,32.63f,35.78f);
            subject=apex+anvil*(stage.BladeSize*.44f);
            offset=Around(f,r,-63+48*h,21.73f-7.39f*h,10.84f-7.17f*h);
            fov=58;free=true;bank=-6+5*h;
        }
        else if(t<37.338f)
        {
            shot=15;
            float h=Gate(t,35.63f,37.62f);
            subject=Vector3.Lerp(eyes,sign,.24f)+v*.044f;
            offset=Around(u,v,-9-25*h,2.21f-.462f*h,-.193f);
            fov=40;bank=-2+4*h;
        }
        else if(t<39.18f)
        {
            shot=16;
            float h=Gate(t,37.338f,39.18f);
            subject=apex+anvil*(stage.BladeSize*.661f);
            offset=Around(f,r,51-24*h,13.78f-1.46f*h,-3.7f+2.42f*h);
            fov=62;free=true;
        }
        else if(t<39.5f)
        {
            shot=17;
            float h=Gate(t,39.18f,39.51f);
            subject=actor+Up*(.15f+(closed?.36f:2.1f)*(1-h));
            offset=Around(f,r,47,closed?4.64f:6.39f,.594f);
            fov=59;
        }
        else if(t<41.78f)
        {
            shot=18;
            float h=Gate(t,39.5f,41.78f);
            float stop=Gate(t,39.51f,39.793f);
            // Take the recoil first. Close the distance along the blade's edge
            // as the last shreds of ink drop, keeping the foreground clear.
            subject=actor+Up*(.021f-.377f*stop+.144f*h)+f*(.213f-.078f*h);
            offset=Around(f,r,54+17*h,4.18f+.476f*stop-1.969f*h,
                (stage.Pin.Foot.y>.63f?.841f:.194f)+.141f*stop-.14f*h);
            shake=.126f*(1-Gate(t,39.52f,39.91f));
            fov=51+4*stop-17*h;
            bank=-2.4f*(1-h);
        }
        else if(t<44.97f)
        {
            shot=19;
            float h=Gate(t,41.78f,44.97f);
            subject=mouth-Up*(.163f+.09f*h);
            offset=Around(f,r,-52+16*h,2.185f+.231f*h,.132f-.186f*h);
            fov=37+3*h;
        }
        else if(t<47.87f)
        {
            shot=20;
            subject=actor-Up*.304f*(1-Gate(t,45.52f,45.91f));
            offset=Around(f,r,-32,4.86f+.91f*Gate(t,45.49f,46.14f),.411f);
            fov=49;shake=.096f*Pulse(t,45.48f,45.56f,45.61f,45.9f);
        }
        else
        {
            shot=21;
            float h=Gate(t,47.87f,51.62f);
            subject=root+Up*(.84f-.26f*h)-f*.681f;
            offset=Around(f,r,51+31*h,4.91f+.63f*h,2.1f+.78f*h);
            fov=45;
        }
        Pose(shot,t,subject,offset,fov,open,bank,shake,free);
        return Subject;
    }

    float Reach(Vector3 subject,Vector3 offset)
    {
        float l=offset.magnitude;
        float free=stage.Street.Length(subject,offset/l,l,.147f);
        if(clearance>0)
        {
            var obstacle=avoid-subject;
            float depth=Vector3.Dot(obstacle,offset/l);
            if(depth>.21f&&depth<l+clearance&&Vector3.Cross(obstacle,offset/l).sqrMagnitude<clearance*clearance)
                free=Mathf.Min(free,Mathf.Max(.28f,depth-clearance));
        }
        if(offset.y>.15f)
        {
            var ground=subject-Up*1.27f;
            var roof=InkboundTownInkSettings.Current.Sources.Ceiling(ground,36);
            free=Mathf.Min(free,Mathf.Max(.21f,roof-1.47f)*l/offset.y);
        }
        return free;
    }
    void Pose(int shot,float t,Vector3 subject,Vector3 offset,float fov,float open,float bank,float shake,bool free)
    {
        bool cut=Index!=shot;
        if(cut)
        {
            Index=shot;azimuth=0;
            if(!free)
            {
                float best=Reach(subject,offset);
                if(best<offset.magnitude*.841f)
                {
                    for(int i=1;i<16;i++)
                    {
                        float turn=(i%2==0?1:-1)*((i+1)/2)*22.5f;
                        float span=Reach(subject,Quaternion.AngleAxis(turn,Up)*offset);
                        float score=span*(1-.31f*Mathf.Abs(turn)/180);
                        if(score>best+.083f){best=score;azimuth=turn;}
                    }
                    Retakes++;
                }
            }
        }
        offset=Quaternion.AngleAxis(azimuth,Up)*offset;
        float full=offset.magnitude;
        float spanNow=free?full:Reach(subject,offset);
        dolly=cut||free?spanNow:Mathf.Min(spanNow,Mathf.MoveTowards(dolly,spanNow,Time.unscaledDeltaTime*8));
        float length=Mathf.Max(.25f,dolly);
        fov=Mathf.Min(74,fov* Mathf.Pow(full/length,.33f));
        var pos=subject+offset*(length/full);
        float weight=orbit?orbit.cameraShakeIntensity:1;
        shake*=weight;
        bank*=Mathf.Clamp01(weight);
        pos+=shake*new Vector3(Mathf.Sin(t*147),Mathf.Cos(t*181),Mathf.Sin(t*227));
        var angle=Quaternion.LookRotation(subject-pos,Up)*Quaternion.AngleAxis(bank+shake*3.4f,Vector3.forward);
        if(open<1)
        {
            var approach=Vector3.Lerp(position,pos,open);
            Vector3 ray=approach-subject;
            float extent=ray.magnitude;
            if(extent>.14f)
            {
                float gap=stage.Street.Length(subject,ray/extent,extent,.114f);
                approach=subject+ray.normalized*Mathf.Max(.21f,gap);
            }
            pos=approach;
            angle=Quaternion.Slerp(rotation,Quaternion.LookRotation(subject-pos,Up),Gate(open,.03f,.82f));
            fov=Mathf.Lerp(startingFov,fov,open);
        }
        Eye.transform.SetPositionAndRotation(pos,angle);
        Eye.fieldOfView=fov;
        Subject=subject;
        Distance=Vector3.Distance(pos,subject);
    }
}
