using UnityEngine;
using static InkGesture;

// Free particles in world space. Mesh fragments, pigment and vapour have separate
// inertia, fall speed and surface response. No physics bodies or per-particle objects.
public sealed partial class InkPlayerPaint
{
    const int MaxGrains=3600;
    enum Kind:byte { Willow,Snow,Rouge,Aubergine,Shale,Flint,Drop,Spark,Mist,Clot }
    struct Grain
    {
        public Vector3 position,velocity,curl;
        public Color tint;
        public Kind kind;
        public float spin,seed,age,life,radius,drag,gravity,height;
        public bool settled;
    }
    sealed class GrainGroup
    {
        public readonly Mesh mesh;
        public readonly Matrix4x4[] batch=new Matrix4x4[256];
        public int count;
        public GrainGroup(Mesh mesh)=>this.mesh=mesh;
    }
    readonly Grain[] grains=new Grain[MaxGrains];
    readonly RaycastHit[] groundHits=new RaycastHit[16];
    int live;
    uint seed=2987993;
    float R()
    {
        unchecked{seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;}
        return (seed>>8)*(1f/16777216);
    }
    float Signed()=>R()*2-1;
    Vector3 Scatter()=>new(Signed(),Signed(),Signed());
    Vector3 Radial(float radians)=>Rotate(face,side,radians);

    void Shed(Kind kind,Vector3 p,Vector3 speed,Color tint,float radius,float life,float drag,float gravity,float ground)
    {
        if(live>=MaxGrains){Overflow++;return;}
        float turn=Signed();
        grains[live++]=new Grain
        {
            position=p,velocity=speed,kind=kind,spin=(turn>0?3:-3)+turn*12,seed=R(),
            curl=Scatter(),life=life,radius=radius,drag=drag,gravity=gravity,height=ground,tint=tint
        };
        Issued++;
    }
    void Drop(Vector3 p,Vector3 v,Color c,float size,float life,float fall=11,float friction=4)=>
        Shed(Kind.Drop,p,v,c,size,life,friction,fall,floor.y);
    void Spark(Vector3 p,Vector3 v,Color c,float size,float life)=>
        Shed(Kind.Spark,p,v,c,size,life,4.27f,5,floor.y);
    void Cloud(Vector3 p,Vector3 v,Color c,float size,float life,bool clot=false)=>
        Shed(clot?Kind.Clot:Kind.Mist,p,v,c,size,life,4.51f,-.64f,floor.y-.04f);
    void Flake(Kind kind,Vector3 p,Vector3 v,float size,float life,float h)
    {
        bool hard=kind>=Kind.Shale;
        Shed(kind,p,v,default,size,life,hard?1.89f:3.04f,hard?24:5.93f,h);
    }

    // One test per impact or launch site, reused by its entire spray.
    bool Ground(ref Vector3 at)
    {
        float best=float.PositiveInfinity;
        int n=Physics.RaycastNonAlloc(at+up*.842f,Vector3.down,groundHits,2.12f,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<n;i++)
        {
            ref var hit=ref groundHits[i];
            if(hit.normal.y<.59f||hit.distance>=best)continue;
            var c=hit.collider;
            if(!c||c.gameObject.layer==4||c.transform.IsChildOf(player.transform)||
                c.GetComponentInParent<InkboundEcho>()||c.GetComponentInParent<IDamageable>()!=null)continue;
            best=hit.distance;
            at.y=hit.point.y+.034f;
        }
        return best<float.PositiveInfinity;
    }

    // Impart momentum to particles already passing through the gesture. The impulse
    // reaches slow petals as well as fresh paint. It does not move or damage actors.
    void Air(Vector3 p,float radius,Vector3 push,float fan,float twist=0)
    {
        float inv=1/(radius*radius);
        for(int i=0;i<live;i++)
        {
            ref var g=ref grains[i];
            Vector3 d=g.position-p;
            float strength=1-d.sqrMagnitude*inv;
            if(strength<=0)continue;
            d*=1/Mathf.Sqrt(.038f+d.sqrMagnitude);
            g.velocity+=(push+fan*d+twist*new Vector3(d.z,0,-d.x))*strength;
            if(g.velocity.y>1.3f)g.settled=false;
        }
    }

    void Advance(float dt)
    {
        if(dt<=0||live==0)return;
        for(int i=live-1;i>=0;i--)
        {
            ref var g=ref grains[i];
            g.age+=dt;
            if(g.age>=g.life){grains[i]=grains[--live];continue;}
            if(g.settled)continue;
            // First order drag, small lighter pieces carried by the rotating gust.
            var v=g.velocity;
            if(g.kind<=Kind.Aubergine || g.kind>=Kind.Mist)
            {
                float phase=g.spin*g.age+6.28f*g.seed;
                float lift=Mathf.Sin(phase);
                v+=(g.curl*lift+new Vector3(-g.curl.z,.25f*lift,g.curl.x)*Mathf.Cos(phase))
                    *(dt*(g.kind<=Kind.Aubergine?8.93f:2.24f));
            }
            v.y-=g.gravity*dt;
            g.velocity=v/(1+g.drag*dt);
            g.position+=g.velocity*dt;
            float floorY=g.height+(g.kind<=Kind.Flint?g.radius*.105f:0);
            if(g.position.y>=floorY)continue;
            g.position.y=floorY;
            if(g.velocity.y>=0)continue;
            if(g.kind>=Kind.Mist){g.velocity.y=0;continue;}
            if(g.kind==Kind.Drop)
            {
                g.velocity=Vector3.zero;
                g.life=Mathf.Min(g.life,g.age+.053f);
                g.settled=true;
            }
            else
            {
                g.velocity.y*=-.287f;
                g.velocity.x*=.642f;g.velocity.z*=.642f;
                if(g.velocity.sqrMagnitude<.49f){g.velocity=Vector3.zero;g.settled=true;}
            }
        }
    }

    void DrawGrains()
    {
        foreach(var group in shapes)group.count=0;
        int pieces=0;
        for(int i=0;i<live;i++)
        {
            ref var g=ref grains[i];
            float a=g.age/g.life;
            float fade=1-Gate(a,.596f,1);
            float r=g.radius;
            float phase=g.seed*6.283f+g.spin*g.age;
            if(g.kind<=Kind.Flint)
            {
                var group=shapes[(int)g.kind];
                if(group.count==group.batch.Length){Overflow++;continue;}
                float size=r*fade*(.62f+.38f*Gate(g.age,0,.044f));
                if(size<.004f)continue;
                Quaternion q=g.settled?Quaternion.Euler(0,300*g.seed,0):
                    Quaternion.Euler(phase*43,phase*62+g.curl.x*73,g.seed*250-g.spin*g.age*29);
                group.batch[group.count++]=Matrix4x4.TRS(g.position,q,new Vector3(1+g.curl.z*.21f,1,1)*size);
                pieces++;
            }
            else if(g.kind>=Kind.Mist)
            {
                float width=r*(.465f+.724f*(2-a)*a);
                bool dense=g.kind==Kind.Clot;
                float strength=fade*Gate(g.age,-.032f,dense?.029f:.07f)*(1-.34f*a);
                wash.Drift(g.position,width,width*(.799f+.24f*g.curl.x),
                    g.seed*6.28f+g.spin*g.age*.226f,Fade(g.tint,strength),g.seed,.043f+.934f*a,now,dense);
            }
            else
            {
                bool hot=g.kind==Kind.Spark;
                float x=Vector3.Dot(g.velocity,spray.Side),y=Vector3.Dot(g.velocity,spray.Up);
                float speed=Mathf.Sqrt(x*x+y*y);
                // Fine drops outrun a few torn clusters. Keep most sparks down to a few pixels,
                // using the short shutter angle of each separate drop, never a continuous wake.
                r*=hot?.382f+.517f*g.seed*g.seed:.367f+.981f*g.seed*g.seed;
                float len=r*(1.07f+.57f*g.curl.z)+Mathf.Min(r*(hot?1.232f:3.64f),speed*.00576f);
                float angle=speed>.6f?Mathf.Atan2(y,x):phase;
                var tint=Fade(g.tint,fade*(hot?.945f:.977f));
                spray.Billow(g.position,len,r,angle,tint,new Vector4(hot?1:0,g.seed,a,0));
            }
        }
        Pieces=Mathf.Max(Pieces,pieces);
        if(pieces==0)return;
        var setup=Setup(dye);
        foreach(var group in shapes)
        {
            if(group.count==0)continue;
            if(instanced)Graphics.RenderMeshInstanced(setup,group.mesh,0,group.batch,group.count);
            else for(int i=0;i<group.count;i++)Graphics.RenderMesh(setup,group.mesh,0,group.batch[i]);
        }
    }
}
