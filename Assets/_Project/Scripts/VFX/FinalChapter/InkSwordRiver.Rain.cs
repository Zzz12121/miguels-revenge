using UnityEngine;
using static InkGesture;
using static InkBladeBatch;

public sealed partial class InkSwordRiver
{
    // Keep droplets in the air after the hilt has turned. A metre of travel leaves
    // the same amount of pigment at 30, 60 or 120 Hz. Time is the director clock.
    struct Pen
    {
        public Vector3 nib;
        public float time,remainder;
        public int sequence;
        public bool live;
    }

    struct Grain
    {
        public Vector3 at,jet;
        public Color colour;
        public float since,life,gravity,drag,size,aspect,seed;
        public bool spark;
    }
    const int GrainLimit=3072;
    readonly Grain[] drops=new Grain[GrainLimit];
    readonly InkStripBatch rain;
    int grains;
    public int PeakRain{get;private set;}
    public int LostRain{get;private set;}
    static float Hash(int i)
    {
        unchecked
        {
            uint x=(uint)i*0x45d9f3bu;
            x=(x^(x>>16))*0x45d9f3bu;
            return ((x^(x>>16))&0x7fffff)*(1f/8388608);
        }
    }
    void Speck(Vector3 p,Vector3 jet,Color colour,float size,float life,float drag,float gravity,float seed,bool spark,float age=0)
    {
        if(grains>=drops.Length){LostRain++;return;}
        if(colour.a<.038f)return;
        drops[grains++]=new Grain
        {
            at=p,jet=jet,since=clock-age,life=life,colour=colour,size=size,
            drag=drag,gravity=gravity,seed=seed,spark=spark,
            aspect=spark?1.24f+seed*1.71f:1.09f+seed*.76f
        };
    }

    void Fall(Vector4 focus)
    {
        rain.Begin(lens);
        if(clock<36)rain.Protect(focus);
        else
        {
            Vector3 at=actor.Mouth;
            rain.Protect(new Vector4(at.x,at.y,at.z,clock<42?.39f:0));
        }
        PeakRain=Mathf.Max(PeakRain,grains);
        for(int i=grains-1;i>=0;i--)
        {
            ref var grain=ref drops[i];
            float time=clock-grain.since;
            if(time>grain.life)
            {
                drops[i]=drops[--grains];
                continue;
            }
            float u=time/grain.life;
            // Exponential braking. Broader flakes lose their tangential component first.
            float flow=(1-Mathf.Exp(-grain.drag*time))/grain.drag;
            Vector3 at=grain.at+grain.jet*flow-Up*(time*time*.5f*grain.gravity);
            Vector3 to=at-rain.Eye;
            float depth=Vector3.Dot(to,rain.View);
            if(depth<.22f || depth>81 || to.sqrMagnitude>depth*depth*4.8f) continue;
            Vector3 v=grain.jet*(1-grain.drag*flow)-Up*(grain.gravity*time);
            float turn=Mathf.Atan2(Vector3.Dot(v,rain.Up),Vector3.Dot(v,rain.Side));
            float w=grain.size*(1-.63f*u);
            float aspect=1+(grain.aspect-1)*(1-u);
            Color col=grain.colour;
            col.a*=1-Gate(u,.52f,1);
            rain.Billow(at,w*aspect,w,turn,col,new Vector4(grain.spark?1:0,grain.seed,u,0));
        }
        rain.Submit();
    }

    void Shed(ref Pen pen,Flight sword,float weight,float stride,float size,float key)
    {
        Vector3 nib=sword.Hilt;
        float elapsed=clock-pen.time;
        if(pen.live && elapsed==0)return;
        Vector3 old=pen.nib,delta=nib-old;
        pen.nib=nib;
        pen.time=clock;
        bool valid=pen.live;
        pen.live=true;
        float gap=delta.magnitude;
        if(!valid || elapsed<=0 || elapsed>.205f || gap>6.7f || weight<.067f)
        {pen.remainder=0;return;}
        if(gap<.002f)return;
        float speed=gap/elapsed;
        float strong=Mathf.Min(1,speed*.077f);
        float carry=pen.remainder;
        pen.remainder=Mathf.Repeat(gap+carry,stride);
        Vector3 across=sword.Attitude*Vector3.right;
        Vector3 normal=sword.Attitude*Up;
        Vector3 forward=delta/gap;
        var tint=Hue(sword.Kind);
        for(float d=stride-carry;d<=gap;d+=stride)
        {
            int n=pen.sequence++ + (int)(key*28741);
            float a=Hash(n),b=Hash(n+4318),s=Hash(11*n+37);
            var direction=across*(2*a-1)+normal*(b*2-1);
            float w=(.017f+.057f*s*s)*size;
            bool spark=(n&3)==0;
            Color tone=spark?Color.Lerp(tint,new Color(1.837f,1.38f,.62f),.404f+.34f*a):
                Color.Lerp(tint,Soot(),.321f+.649f*a);
            tone.a=(.52f+.43f*s)*weight;
            Vector3 p=old+forward*d+direction*(.023f+.071f*a);
            Vector3 jet=forward*(speed*(.021f+.144f*b))+direction*(.346f+strong*(.61f+2.21f*s));
            Speck(p,jet,tone,w*(spark?1.37f:1),.182f+.435f*a,3.48f+2.36f*s,1.951f+3.64f*b,s,spark,
                elapsed*(1-d/gap));
        }
    }

    void Clash(Cut cut)
    {
        bool batted=cut.action==Event.Parry;
        Vector3 normal=batted?(quill-baseQuill).normalized:plane*Up;
        Vector3 flank=Vector3.Cross(normal,cut.outward).normalized;
        int source=(int)(cut.seed*4096);
        int count=batted?104:63;
        for(int i=0;i<count;i++)
        {
            float a=Hash(i+source),b=Hash(i*17+119+source),s=Hash(i*263+source);
            float f=Hash(i*92+source);
            bool light=i%4==0 || (batted&&i%3==1);
            Vector3 fan=Rotate(normal,flank,a*Turn);
            Vector3 jet=(fan*(.37f+1.016f*s)+cut.outward*(.264f+1.36f*a)-.26f*cut.incoming).normalized;
            jet*=1.93f+(batted?12.27f:8.81f)*b*b;
            float w=(light?.067f:.031f)+.092f*f*f;
            Color col=light?new Color(2.42f,1.513f,.567f,.943f):
                Color.Lerp(Soot(),Hue(cut.soul.Kind),.421f*s);
            Speck(cut.spot+fan*(.016f+s*.108f),jet+Up*.724f,col,w,.234f+.53f*s,
                  2.14f+a*2.44f,7.73f+b*4.27f,f,light);
        }
    }

    void BladeRain()
    {
        // A low outward curtain of heavy drops and a much faster upward jet.
        for(int i=0;i<974;i++)
        {
            float a=Hash(i+873),b=Hash(i*42+17),k=Hash(5*i+9),s=Hash(i*101+431);
            Vector3 dir=Rotate(axis,right,a*Turn);
            float arc=.076f+.644f*b*b*b;
            bool light=i%6==1;
            var jet=(dir*(1-arc)+Up*arc)*(2.73f+18.724f*k);
            var tone=light?new Color(1.94f,1.17f,.367f,.92f):i%5==4?Chalk(.763f):Soot(.92f);
            Speck(space.Pin.Foot+dir*(.191f+.318f*a)+Up*(.068f+s*.14f),jet,tone,
                  (.029f+.124f*s*s)*(light?1.39f:1),.42f+1.105f*b,1.63f+3.179f*s,9.71f+k*4.264f,a,light);
        }
        for(int i=0;i<147;i++)
        {
            float a=Hash(633+i),b=Hash(1331+i),s=Salt(i);
            var edge=Rotate(axis,right,b*Turn);
            var jet=edge*(1.4f+2.74f*b)+Up*(.421f+3.371f*s);
            Speck(actor.Heart+edge*.167f,jet,i%8==0?Hue(3):Soot(),
                  .027f+.114f*a*a,.62f+b*.566f,2.93f,8.733f,s,false);
        }
    }

    void Exhale()
    {
        var front=actor.transform.forward;
        for(int i=0;i<107;i++)
        {
            float s=Hash(3*i+5),q=Hash(i*57),a=Hash(i+41);
            Vector3 jet=front*(.66f+q*2.7f)+right*(-.473f+s*1.206f)+Up*(a*1.37f-.68f);
            Speck(cough,jet,Soot(.641f+.314f*q),.008f+.027f*s*s,
                  .394f+.41f*q,.694f+s*1.14f,7.18f,q,false);
        }
    }
}
