using System;
using UnityEngine;
using static InkGesture;
using Kind=InkboundTributaries.Kind;
using Object=UnityEngine.Object;

/// Formation of the seal. Source and destination are both world positions so the parallax,
/// extraction on the actual painted materials and the converging filaments agree at every cut.
public sealed class InkConfluence : IDisposable
{
    readonly InkboundTownInkSettings settings;
    readonly InkboundTributaries city;
    readonly InkStripBatch sweeps;
    readonly Material mist;
    readonly Transform heart;
    readonly Vector3 home;
    static readonly Vector3 Up=Vector3.up;
    static readonly int PulseId=Shader.PropertyToID("_Pulse");
    public float Intensity {get;private set;}
    public int Overflow {get;private set;}
    public int Peak {get;private set;}
    public int Feeds=>city.Count;
    public float Size {get;private set;}
    public float MaximumSize {get;set;}=1.53f;
    public Vector3 Focus {get;private set;}
    public float Heat {get;private set;}
    public const float BurstTime=9.817f;

    public InkConfluence(Transform parent,Vector3 origin)
    {
        home=origin;
        settings=InkboundTownInkSettings.Current;
        city=settings.Sources;
        city.DrawFrom(home);
        sweeps=new InkStripBatch(parent,"千山入卷 • 江流與飛白",44600,6);
        mist=new Material(Resources.Load<Shader>("FinalChapter/Ink/AssembledBreath")){name="丹心 • 墨氣"};
        mist.SetTexture("_IT_Swirls",Resources.Load<Texture2D>("FinalChapter/Ink/Swirls"));
        mist.SetTexture("_IT_Xuan",Resources.Load<Texture2D>("FinalChapter/Ink/Xuan"));
        heart=InkCraft.Part(parent,InkFolio.Read("Currents")["Confluence"],mist);
        heart.gameObject.SetActive(false);
    }

    public void Paint(Camera lens,float t,Vector3 focus)
    {
        Focus=focus;
        Intensity=Pulse(t,1.441f,7.32f,9.37f,9.93f);
        Heat=Pulse(t,6.71f,9.66f,9.85f,10.11f);
        float ebb=1-.638f*Gate(t,BurstTime,11.474f);
        settings.SetPainting(home,Mathf.Max(Intensity*.92f,.311f*Gate(t,4,8)*ebb),0,361);
        float pace=Gate(t,1.94f,7.81f);
        float collapse=Gate(t,9.235f,9.756f);
        float shape=Gate(t,2.31f,9.302f);
        float breath=1+.062f*Mathf.Sin(t*6.63f)+.046f*Mathf.Cos(t*10.47f);
        Size=MaximumSize*(.069f+shape*shape*.98f)*breath*(1-.923f*collapse);
        Size*=Gate(t,1.744f,2.756f);
        float weight=Pulse(t,2.18f,3.36f,9.84f,10.065f);
        float v=t-BurstTime;
        if(weight>0)
        {
            if(!heart.gameObject.activeSelf)heart.gameObject.SetActive(true);
            Vector3 scale=new(1.336f-.33f*pace,.713f+.26f*pace,.994f);
            heart.localScale=scale*(Size+(v>0?Mathf.Sqrt(v)*1.72f:0));
            heart.SetPositionAndRotation(Focus,Quaternion.Euler(9+12*pace,t*32,-8*Mathf.Cos(t*2.56f)));
            mist.SetVector(PulseId,new Vector4(t,pace,Heat,weight));
        }
        else if(heart.gameObject.activeSelf)heart.gameObject.SetActive(false);
        sweeps.Begin(lens);
        sweeps.Protect(new Vector4(home.x,home.y+1,home.z,.611f));
        if(t>1.43f&&t<9.951f)
        {
            float q=Pulse(t,1.43f,2.617f,9.33f,9.918f);
            for(int i=0;i<city.Count;i++)Estuary(i,city[i],t,pace,q);
            if(t>2.174f)Whorl(t,pace,q);
        }
        if(t>=BurstTime&&v<=1.72f)Break(v);
        sweeps.Submit();
        Overflow+=sweeps.Overflow;
        Peak=Mathf.Max(Peak,sweeps.Count);
    }

    void Estuary(int i,InkboundTributaries.Feed source,float t,float strength,float opacity)
    {
        Vector3 start=source.Origin;
        Vector3 delta=Focus-start;
        float range=delta.magnitude;
        bool floor=source.kind==Kind.Street;
        bool waves=source.kind==Kind.Water;
        bool trees=source.kind==Kind.Foliage;
        bool remote=source.kind==Kind.Hill;
        bool person=source.kind==Kind.Citizen;
        bool near=range<19;
        float u=source.offset;
        float seed=1.237f+u*25.1f;
        float launch=(floor?1.493f:waves?2.014f:remote?3.217f:person?3.74f:2.23f)+u*.904f;
        float age=t-launch;
        if(age<=0||range<.307f)return;
        float rate=(floor?.763f:near?.579f:remote?.288f:.417f)*(1+u*.457f);
        // Continuous phase, increasing speed: never interpolate two unrelated random splats.
        float phase=(age+.0324f*age*age)*rate+.053f;
        float head=Mathf.Repeat(phase,1);
        float alpha=opacity*Gate(age,0,.593f);
        float wash=alpha*(person?.29f:remote?.403f:floor?.621f:near?.631f:.534f);
        float span=remote?3.682f:waves?(.365f+.017f*range):(.078f+.0093f*range);
        span*=.61f+.81f*u;
        if(trees)span*=.73f;
        if(person)span=Mathf.Min(span,.116f);
        if(floor)span=.091f+u*.053f;
        float height=remote?range*.19f:waves?Mathf.Min(39,8+range*.39f):floor?.37f:near?1.014f:Mathf.Min(24,range*.3f);
        var radial=Vector3.ProjectOnPlane(source.away,Up).normalized;
        var side=Vector3.Cross(Up,radial);
        float angle=seed+age*(.944f+.269f*u);
        var drift=Rotate(side,Up,angle);
        var peel=Up*height+drift*Mathf.Min(.031f*range,1.83f);
        var a=start;
        var b=start+peel-side*(Mathf.Min(range*.207f,6.17f)+.13f);
        if(floor)b=start+delta*.167f+side*.79f+Up*.097f;
        if(trees)b-=radial*.316f;
        if(waves)
        {
            // Gutter curls turn up from broken reflections. A standing stem connects the
            // disturbance in the water to its moving crest instead of pulsing in free air.
            var above=a+Up*Mathf.Min(5.4f,height*.43f)-radial*.639f;
            float turn=phase*3.62f;
            float live=alpha*(.613f+.239f*Mathf.Cos(turn));
            for(int strand=-1;strand<=1;strand++)
            {
                var flow=side*strand;
                var eddy=flow+drift*.46f;
                Filament(sweeps,a+flow*.47f,a+Up*.14f+eddy*1.56f,above-eddy*.793f,above,
                    0,Gate(age,0,.872f),strand==0?.506f:.184f,
                    strand==0?Soot(live*.753f):strand<0?Mist(live):Chalk(live*.69f),
                    strand==0?InkStripBatch.Wet:InkStripBatch.Hair,u,27,.099f,turn);
                float bubble=Mathf.Repeat(phase*1.24f+strand*.39f,1);
                Vector3 lift=Vector3.Lerp(a,above,bubble)+eddy*.689f;
                sweeps.Billow(lift,1.13f,1.86f,turn*.24f, Mist(live*Mathf.Sin(Mathf.PI*bubble)),
                    new Vector4(InkStripBatch.Cloud,u,bubble,t));
            }
            a=above;
            b=a+peel*.63f+Up*1.391f;
        }
        float bend=remote?18:near?1.69f:6.15f;
        var c=Focus+(radial*.788f+side*(1.689f-.86f*u))*bend+Up*(near?.37f:height*.411f);
        c+=drift*Mathf.Min(1.164f,range*.061f);
        var d=Focus+drift*(Size*.49f);
        var dye=remote?Mist(wash):i%7==3&&!floor?Chalk(wash*.691f):Soot(wash);
        float end=head*(.493f+.507f*head);
        float runner=near?.49f:.528f;
        // Keep the tail of the preceding stroke on the curve as the next head starts at source.
        float flutter=Mathf.Clamp(span*.471f,.056f,.653f);
        for(int j=0;j<2;j++)
        {
            float h=head+j;
            if(j==1&&(phase<1||h-runner>=1))break;
            float tail=Mathf.Max(0,h-runner);
            float low=tail*(.493f+.507f*tail);
            float high=j==0?end:1;
            float ink=Gate(h,0,.211f)*(1-Gate(h,1.03f,1.47f));
            float width=span*(1-.331f*h)*(1-.34f*Gate(h,.68f,1.17f));
            if(near||waves||remote)
                Filament(sweeps,a,b,c,d,low,high,width*1.73f,Fade(dye,ink*.4f),
                    InkStripBatch.Wet,u,near?28:35,flutter,angle);
            Filament(sweeps,a,b,c,d,low,high,width,Fade(dye,ink),
                i%3==1?InkStripBatch.Wet:InkStripBatch.Hair,u,near?24:34,flutter,angle);
            if(j==0&&i%3!=1)
                Filament(sweeps,a,b+drift*span,c-drift*span,d,low,high,width*.543f,
                    i%4==0?Chalk(ink*wash*.69f):Soot(ink*wash*.86f),InkStripBatch.Hair,u+.279f,27,flutter*.78f,angle+.47f);
        }
        // Evolving wet fringe at the emission site, followed by brush flakes, leaves and droplets.
        if(near||waves||remote)
        {
            float radius=waves?.91f:remote?4.83f:floor?.344f:.553f;
            sweeps.Billow(a+drift*(.22f*radius)+peel*(.037f*head),radius,radius*(waves?1.11f:.78f),angle,
                Fade(dye,Mathf.Sin(head*Mathf.PI)*.753f),new Vector4(InkStripBatch.Cloud,u,head,t));
            if(waves)Arc(sweeps,start,Vector3.forward,Vector3.right,seed*14,267,.19f+1.23f*head,
                    .064f,Mist(wash*(1-head)),u,.014f,.013f,InkStripBatch.Stroke,21);
        }
        for(int k=0;k<(near?5:3);k++)
        {
            float f=Mathf.Repeat(phase+.167f*k,1);
            float g=f*(.493f+.507f*f);
            float h=Mathf.Sin(Mathf.PI*g);
            var p=Curve(a,b,c,d,g)+drift*((.22f+.13f*k)*h*(near?.47f:1.81f));
            var q=Tangent(a,b,c,d,g).normalized;
            var n=sweeps.Normal(p,q);
            float size=Mathf.Clamp(span,.051f,1.19f)*(.31f+.067f*k);
            var col=k==1?Chalk(wash*h):Fade(dye,h);
            if(trees||source.kind==Kind.Tile)
                sweeps.Card(p,q*(size*1.38f),(n+drift*.61f)*size*.47f,col,new Vector4(InkStripBatch.Stroke,u,.163f,t));
            else
                sweeps.Card(p,n*(size*.416f),q*size,col,new Vector4(InkStripBatch.Mote,u,g,t));
            if(near&&k%2==0||waves&&k==2)
                sweeps.Billow(p,size*1.93f,size*2.74f,angle+f*4,Fade(dye,h*.854f),
                    new Vector4(InkStripBatch.Cloud,u,f,t));
        }
    }

    void Whorl(float t,float pressure,float opacity)
    {
        // Each turn is a differently tilted orbit with a broken outer edge. Broad, slow arms
        // form first, the innermost threads accelerate as the heart contracts.
        float speed=t*(1.21f+.079f*t);
        for(int j=0;j<33;j++)
        {
            float u=Mathf.Repeat(j*.618034f,1);
            float angle=j*2.39996f;
            float q=angle+speed*(1.1f+.84f*u);
            float strength=Gate(t,2.13f+u*3,3.17f+u*4.12f)*opacity;
            if(strength<=0)continue;
            bool bright=j%6==1||j%11==5;
            var tone=bright?new Color(1.692f,1.048f,.435f,.811f*strength):j%5==0?new Color(.922f,.921f,.854f,strength*.719f):Soot(strength*.871f);
            var p=Rotate(Vector3.right,Vector3.forward,angle);
            var side=Vector3.Cross(p,Up);
            var normal=Rotate(side,Up,(u-.54f)*2.73f+.37f*Mathf.Cos(t*.731f+angle));
            var axis=Vector3.Cross(p,normal).normalized;
            int points=j<12?53:32;
            float extent=(j<12?3.843f:2.217f)*(1+.23f*Mathf.Sin(speed+angle));
            float distance=Size*(1.077f+.256f*Mathf.Sin(angle+t*.93f));
            float thickness=Size*(bright?.048f:j%5==0?.091f:j%4==0?.261f:.123f);
            if(!sweeps.Reserve(points))break;
            var stamp=new Vector4(j<9?InkStripBatch.Wet:j%2==1?InkStripBatch.Hair:InkStripBatch.Stroke,u,0,t);
            for(int k=0;k<points;k++)
            {
                float f=(float)k/(points-1);
                float a=q-extent*f;
                var ray=Rotate(p,normal,a);
                float loose=Mathf.Sin(Mathf.PI*f);
                float r=distance*(.724f+.511f*f*f+.069f*Mathf.Cos(5*a+q));
                var at=Focus+ray*r+axis*(Size*(.267f*Mathf.Sin(2*a+q)-.121f));
                var width=(ray*.338f+axis*.796f)*(thickness*(.163f+loose*.926f));
                sweeps.Pair(at,width,f,tone,stamp);
            }
            for(int k=0;k<4;k++)
            {
                float f=Mathf.Repeat(u*2.513f+t*(.531f+j*.003f)+k*.247f,1);
                float a=q+f*2.14f;
                var ray=Rotate(p,normal,a);
                var at=Focus+ray*distance*(1.71f-f*.987f)+axis*(.417f*Size*Mathf.Sin(a*7));
                float w=Mathf.Sin(Mathf.PI*f)*strength;
                var dir=Vector3.Cross(ray,axis);
                float spread=Size*(.053f+.037f*Mathf.Cos(j));
                sweeps.Card(at,ray*spread*.28f,dir*spread*1.16f,Fade(tone,w),new Vector4(InkStripBatch.Mote,u,f,t));
                if(k==0||k==1&&j<5)
                    sweeps.Billow(at,Size*.335f,Size*.497f,q,bright?Fade(tone,w*.438f):Soot(w*.86f),new Vector4(InkStripBatch.Cloud,u,f,t));
            }
        }
    }
    void Break(float t)
    {
        float fade=1-Gate(t,.142f,1.347f);
        for(int j=0;j<11;j++)
        {
            float begin=j*.019f;
            float f=Gate(t,begin,begin+.917f);
            if(f<.001f)continue;
            float r=.06f+Mathf.Sqrt(f)*(4.53f+j*.343f)*Mathf.Min(1,MaximumSize);
            var side=Rotate(Vector3.forward,Vector3.up,.147f*Mathf.Sin(j*2.45f)-.084f);
            var color=j%3==0?Chalk((1-f)*.75f):Soot(.82f*(1-f));
            Arc(sweeps,Focus,Vector3.right,side,137*j,133+36*Mathf.Sin(j),r,.127f+.152f*f,
                color,j*.23f,.114f,(1-f)*.237f,InkStripBatch.Wet,49);
        }
        for(int j=0;j<163;j++)
        {
            float f=Mathf.Repeat(.618034f*j,1);
            float theta=f*6.283185f;
            var radial=Rotate(Vector3.forward,Vector3.right,theta);
            var side=Vector3.Cross(Up,radial);
            float pitch=.903f*Mathf.Cos(j*.3197f)+.613f;
            var axis=Rotate(radial,Up,pitch);
            float force=3.84f+Mathf.Repeat(j*.72839f,1)*11.3f;
            float u=1-Mathf.Exp(-t*2.26f);
            var p=Focus+axis*(force*u)+Up*(.28f*t-1.13f*t*t);
            float alpha=fade*(1-Gate(t,.091f+.396f*f,1.38f-f*.52f));
            var tone=j%4==0?Chalk(alpha):j%7==3?new Color(2.58f,1.74f,.71f,alpha):Soot(alpha);
            if(j%3==0)
                Filament(sweeps,Focus,Focus+axis*2,p-axis*force*.17f+side*.41f,p,Gate(t,0,1.14f),1,
                    .11f*(.477f+u),tone,InkStripBatch.Hair,f,24,.129f,t*3);
            float w=.054f+f*.117f;
            sweeps.Card(p,side*w*.31f,axis*w*1.68f,tone,new Vector4(InkStripBatch.Mote,f,0,t));
            if(j%5==0)
                sweeps.Billow(p,w*4,w*5,t*8,Fade(tone,.511f),new Vector4(InkStripBatch.Cloud,f,u,t));
        }
    }
    public void Hide()
    {
        sweeps.Hide();
        if(heart)heart.gameObject.SetActive(false);
    }
    public void Dispose()
    {
        sweeps.Dispose();
        if(heart)Object.Destroy(heart.gameObject);
        if(mist)Object.Destroy(mist);
    }
}
