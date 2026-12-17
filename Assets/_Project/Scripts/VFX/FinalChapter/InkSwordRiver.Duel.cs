using UnityEngine;
using static InkGesture;
using static InkBladeBatch;

public sealed partial class InkSwordRiver
{
    enum Event{Parry,Shield,Feint,Leap,Counter,Crack}
    sealed class Cut
    {
        public Flight soul;
        public Pen wake;
        public int relay=-1;
        public Event action;
        public Vector3 start,back,mid,spot,incoming,outward,landing;
        public float moment,seed,side,bounce;
        public bool met,arrived;
    }
    readonly Cut[] cuts=new Cut[41];
    Material wardInk;
    Transform ward;
    readonly Vector4[] strikes=new Vector4[6];
    static readonly int Chimes=Shader.PropertyToID("_Chimes");
    static readonly int Lift=Shader.PropertyToID("_Lift");
    int count,head;
    Vector3 direction,wall,previousBrush;
    Quaternion plane;
    Vector3 quill,baseQuill;
    float wallSize,lastSound;
    readonly InkTrail brushSwept=new(72){MaxJump=3.71f,Interval=.019f};
    void PrepareDuel(Transform parent)
    {
        wardInk=new Material(Resources.Load<Shader>("FinalChapter/Ink/BrushWard")){name="懸腕 • 長堤"};
        wardInk.SetTexture("_IT_Xuan",Resources.Load<Texture2D>("FinalChapter/Ink/Xuan"));
        wardInk.SetTexture("_IT_Swirls",Resources.Load<Texture2D>("FinalChapter/Ink/Swirls"));
        ward=InkCraft.Part(parent,InkFolio.Read("Currents")["BrushWard"],wardInk);
        ward.gameObject.SetActive(false);
        void Arrange(Event role,int n,float t,float step,int first,int second,int turn)
        {
            for(int j=0;j<n;j++)
            {
                int k=count++;
                var c=new Cut{action=role,side=turn==0?(j%2==0?1:-1):turn,
                    seed=Golden(k),moment=t+j*step,soul=new Flight(j%3==0?second:first,Salt(k))};
                cuts[k]=c;
                float fan=j/(float)Mathf.Max(1,n-1);
                Vector3 centre=role is Event.Parry or Event.Feint or Event.Shield?guard:space.Pin.Foot;
                if(role==Event.Leap)centre=space.Slip;
                Vector3 ray=Rotate(axis,right,c.side*(.227f+fan*.956f));
                float h=role switch
                {
                    Event.Parry=>2.442f+2.915f*c.seed,
                    Event.Shield=>4.217f+3.592f*c.seed,
                    Event.Feint=>.91f+3.14f*c.seed,
                    Event.Leap=>.54f,
                    Event.Counter=>1.319f+8.761f*fan,
                    _=>7.72f+3.26f*c.seed
                };
                c.start=centre+ray*(7.34f+4.17f*c.seed)+Up*h;
                c.back=c.start+right*(2.79f*c.side)+Up*(2.14f*(c.seed-.27f));
                c.mid=centre+ray*(3.27f+1.81f*c.seed)+Up*(role==Event.Leap?.59f:1.18f+h*.561f);
                bool diving=role is Event.Crack or Event.Shield;
                c.mid+=diving?Up*.779f:right*c.side*.646f;
            }
        }
        Arrange(Event.Parry,4,16.836f,.112f,0,1,-1);
        Arrange(Event.Parry,4,17.938f,.113f,2,3,1);
        Arrange(Event.Shield,9,19.651f,.216f,5,7,0);
        Arrange(Event.Feint,5,22.871f,.154f,6,1,0);
        Arrange(Event.Leap,4,24.329f,.136f,2,4,0);
        Arrange(Event.Counter,6,27.313f,.116f,4,3,0);
        Arrange(Event.Crack,9,28.946f,.141f,3,1,0);
        // Return to the figures on foot in reverse order. The silver blade we just
        // dived with is the first one to meet the moving brush.
        for(int i=0;i<3;i++)cuts[i].relay=2-i;
        cuts[1].soul.SetStyle(3);
        previousBrush=actor.brushTip.position;
    }
    void ClearDuel()
    {
        if(ward)Object.Destroy(ward.gameObject);
        if(wardInk)Object.Destroy(wardInk);
    }
    void HideDuel()
    {
        if(ward&&ward.gameObject.activeSelf)ward.gameObject.SetActive(false);
        doubleInk.Restore();
    }

    void Duel(float t,float dt)
    {
        if(t<12.85f||t>32)
        {
            if(t>=32)HideDuel();
            return;
        }
        Vector3 position=actor.transform.position;
        quill=actor.brushTip.position;
        baseQuill=actor.brushPivot.position;
        float duration=Pulse(t,18.832f,19.54f,21.654f,22.291f);
        float second=Pulse(t,28.281f,29.008f,30.098f,30.471f);
        float lift=duration+second;
        float broken=Gate(t,30.029f,30.527f);
        direction=(axis+Up*(.29f+.26f*second)+right*.058f*Mathf.Sin(t*3)).normalized;
        plane=Quaternion.LookRotation(direction,Up);
        wallSize=1.43f+.426f*second;
        wall=position+Up*1.289f+axis*1.072f;
        if(dt>.00001f)
        {
            brushSwept.Follow(t,quill);
            if(before>14&&(quill-previousBrush).sqrMagnitude>.0001f)
                InkPerforations.Current?.Trace(previousBrush,quill,.327f,(quill-previousBrush).magnitude/dt);
            previousBrush=quill;
        }
        float effort=Pulse(t,16.21f,16.79f,18.464f,18.934f)+Pulse(t,18.981f,19.41f,19.69f,20.04f)+
            Pulse(t,24.83f,25.29f,27.198f,27.97f)+Pulse(t,28.51f,28.76f,29.11f,29.45f);
        brushSwept.Draw(plumes,t,.42f,4.61f,.273f,Soot(.889f*effort),InkStripBatch.Wet,.71f);
        brushSwept.Draw(plumes,t,.32f,4.05f,.142f,Chalk(.6f*effort),InkStripBatch.Hair,.53f,36,-.47f);
        if(lift>.002f)
        {
            ward.gameObject.SetActive(true);
            ward.SetPositionAndRotation(wall,plane);
            ward.localScale=Vector3.one*wallSize;
            for(int i=0;i<7;i++)
            {
                float s=Salt(i),a=s*Turn+t*1.63f;
                var radial=Rotate(plane*Vector3.up,plane*Vector3.right,a);
                var around=Rotate(plane*Vector3.up,plane*Vector3.right,a+1.5708f);
                var edge=wall+radial*wallSize*.94f;
                float u=Mathf.Repeat(s+t*.932f,1);
                var from=Vector3.Lerp(baseQuill,quill,.48f+s*.52f);
                Filament(plumes,from,from+radial*.77f,edge-around*.861f,edge,u*.49f,u*.49f+.51f,.084f,Soot(lift),InkStripBatch.Hair,s,19,.097f,t*7);
            }
        }
        else if(ward.gameObject.activeSelf)ward.gameObject.SetActive(false);
        if(t>22.19f&&t<24.19f)
        {
            float blend=Mathf.InverseLerp(22.19f,24.19f,t);
            doubleInk.Paint(plumes,space.Step,space.Slip,blend,Pulse(blend,.016f,.355f,.655f,.958f));
        }
        else doubleInk.Restore();

        Retort(t,dt);
        for(int i=0;i<count;i++)CutIn(cuts[i],t);
        if(lift>.002f)
        {
            wardInk.SetVectorArray(Chimes,strikes);
            wardInk.SetVector(Lift,new Vector4(t,lift,broken,lift*(.611f+.39f*Mathf.Cos(t*17))));
        }
        if(t>=30.091f&&t<31.71f)Scatter(t-30.091f);
    }

    Vector3 Target(Cut c)
    {
        float x=.577f*c.side*Mathf.Cos(c.seed*13.23f);
        float y=.697f*Mathf.Sin(c.seed*13.44f);
        switch(c.action)
        {
            case Event.Parry:return Vector3.Lerp(baseQuill,quill,.37f+.546f*c.seed);
            case Event.Shield:case Event.Crack:
                return wall+plane*new Vector3(x,y,.41f*(1-x*x-y*y))*wallSize;
            case Event.Feint:return space.Step+Up*(.893f+.986f*c.seed)+right*x;
            case Event.Leap:return space.Slip+Up*(.223f+.441f*c.seed)+right*x;
            case Event.Counter:return stop+right*x+Up*y;
            default:return guard;
        }
    }

    void CutIn(Cut c,float t)
    {
        float elapsed=t-c.moment;
        bool rider=c.relay>=0;
        if((!rider&&elapsed< -1.353f)||elapsed>2.096f)return;
        float q=c.seed;
        float f=Gate(t,c.moment-1.353f,c.moment-.914f)*(1-Gate(elapsed,1.22f,2.096f));
        Vector3 aim=c.met?c.spot:Target(c);
        Vector3 p,tangent;
        float bankAngle;
        if(elapsed<0&&rider)
        {
            int id=c.relay;
            var rail=space.Relay;
            float entry=id==0?12.91f:id==1?13.553f:14.614f;
            if(t<=entry)return;
            f=Gate(t,entry,entry+.21f);
            const float cut=InkSwordRelay.Exit;
            if(t<cut)
            {
                p=rail.Tip(id,t);
                tangent=rail.Velocity(id,t);
                if(id==0&&t<InkSwordRelay.Launch)
                {
                    var dart=space.User.Foot+bank*.774f+Up*1.674f;
                    p=Vector3.Lerp(dart,p,Gate(t,entry,InkSwordRelay.Launch));
                }
            }
            else
            {
                float span=c.moment-cut;
                float u=Mathf.Clamp01((t-cut)/span);
                var start=rail.Tip(id,cut);
                var turn=start+Vector3.ClampMagnitude(rail.Velocity(id,cut)*(span/3),5.13f);
                c.mid=guard+rail.Axis*(id==2?2.78f:3.93f)+Up*(2.44f+(2-id)*1.26f)+rail.Side*((id-1)*2.34f);
                p=Curve(start,turn,c.mid,aim,u);
                tangent=Tangent(start,turn,c.mid,aim,u);
            }
            bankAngle=-36+48*Mathf.Sin(t*5.73f+id*1.77f)+17*Mathf.Cos(t*2.4f);
        }
        else if(elapsed<0)
        {
            float launch=Mathf.Clamp01(1+elapsed/.861f);
            // Freeze briefly at the head of the turn, commit, then accelerate into the brush.
            float u=launch*(.263f+.737f*launch);
            var back=Vector3.Lerp(c.back,c.start,Gate(elapsed,-1.353f,-.866f));
            p=Curve(back,c.start,c.mid,aim,u);
            tangent=Tangent(back,c.start,c.mid,aim,u);
            if(tangent.sqrMagnitude<.00001f)tangent=aim-back;
            bankAngle=c.side*(61+Mathf.Sin(q*11+u*5)*35);
        }
        else
        {
            if(!c.met)
            {
                c.met=true;c.spot=aim;c.bounce=t;
                c.incoming=(aim-c.mid).normalized;
                Contact(c);
            }
            // An actual frame of contact, even with a long frame. Different rebounds stay
            // independent. A feint crosses the abandoned position without turning to follow.
            bool missed=c.action is Event.Feint or Event.Leap;
            float flight=missed?elapsed:Mathf.Max(0,t-c.bounce-.044f);
            float u=Mathf.Clamp01(flight/(1.113f+.319f*q));
            float v=1-(1-u)*(1-u);
            var late=c.landing+Up*(flight*.69f)+right*(c.side*.53f*flight);
            var rise=aim+c.outward*(3.51f+1.953f*q);
            var bow=late-Up*3.88f+axis*.92f;
            if(missed){rise.y=aim.y;bow.y=Mathf.Max(aim.y+.105f,bow.y-3.41f);}
            p=Curve(aim,rise,bow,late,v);
            tangent=Tangent(aim,rise,bow,late,v);
            float rebank=Gate(elapsed,.045f,.351f);
            tangent=Vector3.Slerp(c.incoming,tangent.normalized,rebank);
            bankAngle=c.side*(62+rebank*193+q*82);
        }
        float size=Lengths[c.soul.Kind]*(.867f+.266f*q);
        float cover=Gate((p-lens.transform.position).sqrMagnitude,.332f,2.32f);
        float hero=rider?1-Gate(t,16.275f,c.moment-.072f):0;
        size*=1+.46f*hero;
        c.soul.Sail(fleet,contact,t,p,tangent,size*f*cover,bankAngle,1.187f+.29f*hero,
            f*cover,false,elapsed<.041f,.942f,.089f);
        Shed(ref c.wake,c.soul,f*cover,rider?.091f:.178f,1.16f+.3f*hero,q);
        if(elapsed>=0&&elapsed<.512f&&c.action is not(Event.Feint or Event.Leap))
            BrushSpark(c,elapsed);
        if(elapsed>1.169f&&!c.arrived){Returned++;c.arrived=true;}
    }

    void Contact(Cut c)
    {
        var dir=c.incoming;
        float k=c.seed;
        float toward=c.side;
        switch(c.action)
        {
            case Event.Parry:
                Parried++;
                var pole=(quill-baseQuill).normalized;
                float gap=(c.spot-InkboundDisturbanceSource.Closest(c.spot,baseQuill,quill)).magnitude;
                DeflectGap=Mathf.Max(DeflectGap,gap);
                c.outward=(Vector3.ProjectOnPlane(dir,pole)*.39f+right*Mathf.Sign(17.48f-c.moment)*1.82f+Up*(.74f+k)+axis*.66f).normalized;
                break;
            case Event.Shield:case Event.Crack:
                Blocked++;
                Vector3 local=Quaternion.Inverse(plane)*(c.spot-wall)/wallSize;
                strikes[head]=new Vector4(local.x,local.y,clock,1.21f);
                head=(head+1)%strikes.Length;
                var normal=plane*new Vector3(local.x*.82f,local.y*.82f,1).normalized;
                c.outward=(Vector3.Reflect(dir,normal)+Up*.64f+right*c.side*.4f).normalized;
                break;
            case Event.Counter:
                Reversed++;
                c.outward=(-axis+right*toward*1.43f+Up*(.59f+1.521f*k)).normalized;
                break;
            default:Missed++;c.outward=dir;break;
        }
        c.landing=c.spot+c.outward*5.34f+Up*(3.71f+2.79f*k)+right*(.173f+toward);
        if(c.action is Event.Feint or Event.Leap)
        {
            c.landing=guard+c.outward*7.95f+Up*(6.74f+1.37f*k);
            return;
        }
        var impact=c.spot;
        Clash(c);
        for(int i=0;i<8;i++)
        {
            float b=Golden(i);
            var jet=Rotate(Up,right,i*2.397f+k*Turn);
            ink.Emit(impact,jet*(1.74f+b*3.141f)+c.outward*2.09f,.083f+.043f*b,.617f+b*.379f,i==2,false,true);
        }
        ink.Emit(impact,c.outward*1.21f,.426f,.415f,false,true);
        if(clock>lastSound+.086f)
        {
            InkFoley.Wet(impact,.77f);
            lastSound=clock;
        }
    }

    void BrushSpark(Cut c,float age)
    {
        float v=age/.512f;
        Vector3 spot=c.spot;
        float light=1-Gate(v,.017f,.38f);
        float show=1-Gate(v,.029f,.91f);
        float a=c.seed*Turn;
        var tint=Hue(c.soul.Kind);
        plumes.Billow(spot,.451f,.521f,a,Chalk(light),new Vector4(InkStripBatch.Cloud,c.seed,v,clock));
        plumes.Drift(spot,.64f,.487f,a,Soot(.681f*show),c.seed,v,clock,true);
        for(int j=0;j<5;j++)
        {
            var direction=Rotate(plumes.Side,plumes.Up,a+j*2.39996f);
            float extent=Golden(j+3)*.691f+.448f;
            var tip=spot+(direction+c.outward*.46f)*(extent*(.3f+Mathf.Sqrt(v)));
            var bend=Vector3.Lerp(spot,tip,.47f)+direction*.15f;
            Filament(plumes,spot,bend,bend+Up*.12f,tip,.83f*v,1,.021f+extent*.017f,
                j%3==0?Fade(tint,show):j%3==1?Soot(show):Chalk(show),j%2==0?InkStripBatch.Stroke:InkStripBatch.Hair,c.seed+j,9);
        }
    }
}
