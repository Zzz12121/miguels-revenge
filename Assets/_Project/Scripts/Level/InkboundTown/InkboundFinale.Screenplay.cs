using UnityEngine;
using static InkGesture;

public sealed partial class InkboundFinale
{
    public InkboundStage Space{get;private set;}
    public Vector3 Framing {get;private set;}
    public bool Directing=>shots!=null;
    public int Shot=>shots?.Index??-1;
    public int AbsorptionPeak=>breath?.Peak??0;
    public int VisualOverflows=0;
    public Vector3 Knot{get;private set;}
    public Vector3 Leaf{get;private set;}
    public InkSwordSign Sign=>hands?.Sign;
    public bool JoinedHands=>hands!=null&&hands.Mapped;
    Transform painting;
    CalligraphyBrushPresentation pose;
    InkArms hands;
    InkStageCamera shots;
    InkManuscript manuscript;
    InkConfluence breath;
    InkStripBatch omen;
    InkboundTownInkSettings townInk;
    float awakenedAt,previousPose=-1;
    static readonly Vector3 High=Vector3.up;

    partial void ShowAwakening()
    {
        if(!hero||Playing)return;
        awakenedAt=Time.time;
        omen??=new InkStripBatch(transform,"無名卷 • 逆流",3200,7);
        GameAudio.Play("SFX/Magic/wind_short",hero.transform.position,.514f,.814f);
    }
    void Omen()
    {
        if(omen==null||!hero)return;
        var eye=Camera.main;
        if(!eye||hero.IsDead){omen.Hide();return;}
        var root=hero.transform;
        var belt=root.position-root.right*.263f-root.forward*.127f+High*.083f;
        float age=Time.time-awakenedAt;
        float strength=1-Gate(age,1.58f,3.64f);
        float light=.38f+.25f*Mathf.Cos(age*5);
        omen.Begin(eye);
        if(UnknownScrollPickup.Has(hero))
        {
            omen.Billow(belt,.143f,.178f,age*.43f,InkBladeBatch.Hue(3,light+.27f),new Vector4(InkStripBatch.Cloud,.34f,.53f,age));
            for(int i=0;i<5;i++)
            {
                float a=i*1.276f+age*2.5f;
                var dir=Rotate(root.forward,root.right,a);
                Filament(omen,belt+dir*.269f-High*.44f,belt+dir*.34f,belt-dir*.154f+High*.1f,belt,
                    0,.96f,.038f,i%2==0?Chalk(light):InkBladeBatch.Hue(3,light+.124f),InkStripBatch.Hair,i*.214f,13);
            }
        }
        if(strength>0)for(int i=0;i<34;i++)
        {
            float a=i*2.4f;
            float u=Mathf.Repeat(i*.618034f+age*.67f,1);
            var dir=Rotate(root.forward,root.right,a+u);
            var side=Vector3.Cross(High,dir);
            var p=belt-High*.918f+dir*(3.9f-u*3.74f)+High*(u*(1.17f+.728f*Mathf.Cos(a)));
            var width=.058f*Mathf.Sin(u*Mathf.PI);
            var ink=i%5==0?InkBladeBatch.Hue(3):i%4==2?Chalk():Soot();
            var tint=Fade(ink,strength*.86f);
            omen.Card(p,(High+side*Mathf.Cos(a+age*7))*width,(side-dir*2)*width,tint,new Vector4(InkStripBatch.Foil,i*.344f,u,age));
            Filament(omen,p,p+dir*.22f,p+dir*.327f-High*.123f,p+dir*.48f-High*.141f,0,1,width*.77f,tint,InkStripBatch.Hair,i*.173f,10);
        }
        omen.Submit();
    }

    partial void BeginPerformance()
    {
        omen?.Hide();
        var actor=performer;
        pose=actor.brush;
        townInk=InkboundTownInkSettings.Current;
        Space=new InkboundStage(hero.transform,actor.transform);
        painting=InkCraft.Nest(transform,"萬劍歸宗 • 畫盡");
        painting.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        hands=new InkArms(hero.transform);
        var blade=hero.GetComponentInChildren<PlayerWeaponPresenter>();
        if(blade)blade.SheatheNow();
        shots=new InkStageCamera(Camera.main,Space);
        var prefab=Resources.Load<GameObject>("FinalChapter/BoundScroll");
        manuscript=Instantiate(prefab,painting).GetComponent<InkManuscript>();
        breath=new InkConfluence(painting,Space.User.Foot){MaximumSize=Space.Orb};
        previousPose=-1;
        StartBlades();
        StartVoices();
    }

    Vector3 ActorPosition(float t)
    {
        var m=Space;
        float step=InkboundStage.Retreat(t);
        float transfer=Gate(t,22.51f,23.67f);
        float returnStep=Gate(t,24.17f,24.942f);
        Vector3 p=Vector3.Lerp(m.Start,m.Step,step);
        p=Vector3.Lerp(p,m.Slip,transfer);
        p=Vector3.Lerp(p,m.Pin.Foot,returnStep);
        float turn=Pulse(t,22.21f,22.61f,23.48f,23.978f);
        float height=.577f*Mathf.Sin(Mathf.PI*transfer)*turn+.321f*Mathf.Sin(Mathf.PI*returnStep);
        return p+High*(height+Mathf.Min(.193f,m.RetreatLength*.058f)*Mathf.Sin(Mathf.PI*step));
    }

    partial void Present(float dt)
    {
        if(painting==null||!hero)return;
        var m=Space;
        float t=Clock;
        float salute=Gate(FarewellTime,2.53f,6.34f);
        var turn=Quaternion.LookRotation(m.PlayerFace);
        hero.transform.rotation=Quaternion.Slerp(m.PlayerTurn,turn,Gate(t,0,.687f));
        hero.transform.rotation*=Quaternion.Euler(0,16*salute*Mathf.Sin(FarewellTime*1.38f),0);
        if(!resolved&&pose)
        {
            float bend=Gate(t,22.448f,23.861f);
            float recoil=-21*Pulse(t,24.63f,25.12f,25.96f,26.63f)+18*Pulse(t,26.711f,27,27.61f,28.19f);
            float turnAside=Pulse(t,10.483f,10.86f,10.968f,11.348f);
            var spin=Quaternion.AngleAxis(360*bend+recoil+49*turnAside,High);
            var rot=Quaternion.Slerp(m.StartTurn,Quaternion.LookRotation(m.Face),Gate(t,0,1.22f));
            var point=ActorPosition(t);
            performer.transform.SetPositionAndRotation(point,spin*rot);
            if(fight&&fight.agent&&fight.agent.isOnNavMesh)fight.agent.nextPosition=point;
            pose.Resist(t);
        }
        Score(dt);
        Gather(dt);
    }

    void Unroll()
    {
        float t=Clock;
        var m=Space;
        float open=Gate(t,.13f,1.617f),rise=Gate(t,1.79f,7.28f);
        Vector3 origin=m.User.Foot;
        var start=hands.Mapped?hands.Right.Palm:origin+High*1.18f+m.PlayerSide*.38f;
        var centre=origin+m.PlayerFace*Mathf.Min(.683f,.72f*m.User.Range(m.PlayerFace))+High*(1.478f+.046f*Mathf.Sin(3*t)+rise*.386f);
        Leaf=Vector3.Lerp(start+High*.074f,centre,open);
        Knot=Vector3.Lerp(Leaf,m.Focus,rise);
        if(!manuscript||!manuscript.gameObject.activeSelf)return;
        if(t>6.487f){manuscript.gameObject.SetActive(false);return;}
        var facing=Quaternion.LookRotation(m.PlayerFace);
        var angle=Quaternion.Euler(-34-open*24+.83f*Mathf.Cos(t*6),-27*(1-open)+5*Mathf.Sin(t*1.8f),62*(1-open));
        manuscript.transform.SetPositionAndRotation(Leaf,facing*angle);
        manuscript.Sample(Mathf.Max(0,t-.22f),.29f*rise,Gate(t,0,.37f)*(1-Gate(t,4.87f,6.27f)));
    }

    void LateUpdate()
    {
        if(!Playing){if(Awakened)Omen();return;}
        if(shots==null||!hero||!shots.Eye||!townInk)return;
        float t=Clock;
        bool fresh=previousPose!=t;
        if(fresh)
        {
            hands.Seal(t,FarewellTime);
            Unroll();
            previousPose=t;
        }
        if(Skipped)
        {
            manuscript.gameObject.SetActive(false);
            breath.Hide();
            HideBlades();
            return;
        }
        var anchor=pose?pose.transform.position:Space.Pin.Foot;
        var hand=pose&&pose.brushTip?pose.brushTip.position:anchor+High*1.35f;
        var mouth=pose?pose.Mouth:anchor+High*2;
        if(fresh)Welcome?.Pose(FarewellTime);
        var sign=hands.Sign;
        var tip=sign.Mapped?sign.Tip:hands.Right.Palm;
        Framing=shots.Frame(t,FarewellTime,anchor,hand,mouth,Leaf,Knot,hands.Eyes,tip);
        River.Guide=tip;River.Pointing=sign.Mapped?sign.Direction:Space.PlayerFace;
        if(t<=11.61f)
        {
            breath.Paint(shots.Eye,t,Knot);
        }
        else
        {
            breath.Hide();
            float pull=.117f+.076f*Pulse(t,30,38.81f,40,43);
            townInk.SetPainting(Space.User.Foot,pull,Gate(FarewellTime,7.5f,14.47f),337);
        }
        PaintBlades(t,fresh);
        if(!practice)DrawFarewell(fresh);
    }

    partial void EndPerformance()
    {
        omen?.Dispose();omen=null;
        if(!painting&&shots==null&&hands==null)return;
        FreeBlades();
        FreeVoices();
        FreeWelcome();
        if(pose&&!pose.Defeated)pose.ClearCombatPose();
        if(townInk&&townInk.isActiveAndEnabled)townInk.SetPainting(Vector3.zero,0,0);
        breath?.Dispose();breath=null;
        shots?.Dispose();shots=null;
        hands?.Dispose();hands=null;
        if(painting)Destroy(painting.gameObject);
        painting=null;pose=null;Space=null;
    }

    public InkSwordRiver River{get;private set;}
    void StartBlades()=>River=new InkSwordRiver(painting,Space,shots.Eye,pose,townInk.skyBlades);
    void PaintBlades(float t,bool fresh)
    {
        River.Paint(t,fresh);
        VisualOverflows=River.Overflow+breath.Overflow;
    }
    void HideBlades()=>River?.Hide();
    void FreeBlades(){River?.Dispose();River=null;}
    partial void StartVoices();
    partial void Score(float dt);
    partial void DrawFarewell(bool fresh);
    partial void FreeVoices();
}
