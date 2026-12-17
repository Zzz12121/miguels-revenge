using UnityEngine;
using UnityEngine.SceneManagement;

/// The real foot bones and ground normals drive loose grit and footprints. One mesh for
/// all contact marks, drifting leaves and mist, with no per-step GameObjects.
public sealed partial class Wayside
{
    struct Print
    {
        public Vector3 p,axis,cross;
        public float seed,age,speed,sand;
        public bool live;
    }
    readonly RaycastHit[] hits=new RaycastHit[16];
    readonly Print[] history=new Print[24];
    CharacterController controller;
    InkStripBatch wind;
    PlayerHealth actor;
    Animator rig;
    Transform left,right;
    FootPlantDetector gait;
    int stepIndex;
    float idle,age,stepGap;
    Vector3 oldPosition;
    string place;
    public int Steps {get;private set;}
#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
    public string LastPlant {get;private set;}
    public int Sandy {get;private set;}
#endif
    public int Plants {get;private set;}
    public int Standing {get;private set;}
    public int Overdrawn=>wind?.Overflow??0;

    void Weather(Scene scene)
    {
        var shader=Resources.Load<Shader>(Art+"Footfall");
        if(!shader||!shader.isSupported)return;
        place=scene.name;
        wind=new InkStripBatch(transform,"風物 • 行跡",4256,-1,shader);
    }

    bool Locate()
    {
        if(actor && rig && left && right)return true;
        if(Time.unscaledTime<idle)return false;
        idle=Time.unscaledTime+.72f;
        actor=PlayerHealth.Find();
        if(!actor||actor.gameObject.scene!=gameObject.scene)return false;
        foreach(var animator in actor.GetComponentsInChildren<Animator>())
        {
            if(!animator.isHuman || !animator.isActiveAndEnabled)continue;
            var a=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var b=animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if(!a||!b)continue;
            controller=actor.GetComponent<CharacterController>();
            rig=animator;left=a;right=b;
            gait=new FootPlantDetector(actor.transform,a,b);
            oldPosition=actor.transform.position;
            return true;
        }
        return false;
    }

    bool Floor(Vector3 p,out RaycastHit ground)
    {
        var ray=p+Vector3.up*.39f;
        int count=Physics.RaycastNonAlloc(ray,Vector3.down,hits,1.42f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        ground=default;
        float best=5;
        for(int i=0;i<count;i++)
        {
            var sample=hits[i];
            if(sample.distance>best||sample.normal.y<.62f||sample.transform.IsChildOf(actor.transform))continue;
            ground=sample;best=sample.distance;
        }
        return best<5;
    }

    static Vector3 Tangent(Vector3 direction,Vector3 n)
    {
        var horizontal=Vector3.ProjectOnPlane(direction,n);
        if(horizontal.sqrMagnitude<.00003f)return Vector3.right;
        return horizontal.normalized;
    }

    void Ground(Transform foot,float h)
    {
        Vector3 anchor=foot.position;
        if(!Floor(anchor,out var hit))return;
        var dir=Tangent(rig.transform.forward,hit.normal);
        float height=anchor.y-hit.point.y;
        float press=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.119f,.397f,height));
        if(press<=.01f)return;
        float dist=Vector3.Distance(actor.transform.position,wind.Eye);
        Vector3 center=hit.point+dir*.046f+hit.normal*(h+Mathf.Min(.011f,dist*.00034f));
        wind.Card(center,Vector3.Cross(hit.normal,dir)*.215f,dir*.347f,new Color(.043f,.029f,.019f,.535f*press),default);
        Standing++;
    }

    void Walk(float dt)
    {
        var pos=actor.transform.position;
        var move=pos-oldPosition;
        oldPosition=pos;
        move.y=0;
        float speed=move.magnitude/Mathf.Max(.001f,dt);
        if(move.sqrMagnitude>9)
        {
            for(int i=0;i<history.Length;i++)history[i].live=false;
            // A warp or respawn changes the pose and ground at once. Forget the old stride.
            gait.Reset();
            stepGap=dt+.105f;
        }
        bool planted=gait.Step(dt,out var at);
        stepGap-=dt;
        if(planted)
        {
            Plants++;
#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
            bool hit=Floor(at,out var h);
            LastPlant=$"{stepGap:F3} {speed:F2} {dt:F4} {controller && controller.isGrounded} {at} {hit} {at.y-h.point.y:F3} {h.collider?.name}";
#endif
        }
        if(!actor.IsDead && Floor(new Vector3(pos.x,actor.FeetY,pos.z),out var b))
        {
            float up=actor.FeetY-b.point.y;
            float alpha=.296f*(1-Mathf.Clamp01((up-.03f)*1.24f));
            if(alpha>.002f)
            {
                var dir=Tangent(rig.transform.forward,b.normal);
                wind.Card(b.point+b.normal*.023f,Vector3.Cross(b.normal,dir)*.572f,dir*.46f,
                    new Color(.055f,.039f,.031f,alpha),default);
            }
            Ground(left,.019f);
            Ground(right,.019f);
        }
        // The feet use animation samples, with the controller's ground flag as the jump gate.
        if(planted && dt>0 && !actor.IsDead && stepGap<=0 && speed>.62f && speed<=11f && controller && controller.isGrounded &&
            Floor(at,out var floor) && at.y-floor.point.y<.418f)
        {
                stepGap=.119f;
                Vector3 dir=Tangent(rig.transform.forward,floor.normal);
                Vector3 side=Vector3.Cross(floor.normal,dir);
                history[stepIndex]=new Print
                {
                    p=floor.point+dir*.057f+floor.normal*.018f,
                    axis=dir,cross=side,seed=(left.position-at).sqrMagnitude<.021f?-1:1,age=0,
                    sand=place=="JapaneseVillage" && floor.collider is TerrainCollider && at.z<-47 ? (floor.point.y>.111f?1:-1) : 0,
                    speed=Mathf.InverseLerp(1.3f,8f,speed),live=true
                };
                #if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
                if(history[stepIndex].sand>0)Sandy++;
#endif
                stepIndex=(stepIndex+1)%history.Length;
                Steps++;
        }
        for(int i=0;i<history.Length;i++)
        {
            ref Print item=ref history[i];
            if(!item.live)continue;
            item.age+=dt;
            if(item.age>(item.sand>0?6.15f:.68f)) {item.live=false;continue;}
            if(item.sand>0)
            {
                var tint=new Color(.12f,.053f,.021f,.566f*(1-Mathf.SmoothStep(0,1,item.age/6.15f)));
                wind.Card(item.p,item.cross*.104f,item.axis*.197f,tint,new Vector4(1,item.seed,item.age*.16f,0));
            }
            if(item.age>.661f||place=="ForestIsland")continue;
            float t=item.age/.661f;
            if(item.sand<0)
            {
                SurfaceStep(item,t);
                continue;
            }
            for(int k=0;k<3;k++)
            {
                float reach=(.176f+t*(.54f+item.speed*.44f))*(k-1);
                Vector3 q=item.p+Vector3.up*(.028f+t*(.067f+.116f*item.speed))+
                    item.cross*reach*t*.69f-item.axis*(t*(.22f+.58f*item.speed));
                float width=.068f+t*(.21f+.31f*item.speed);
                var tint=new Color(.86f,.613f,.381f);
                tint.a=(.082f+.108f*item.speed+.157f*item.sand)*Mathf.Sin(t*3.14159f)*(1-t);
                wind.Card(q,wind.Side*width,wind.Up*width*.578f,tint,new Vector4(2,k*.284f+item.seed,t,0));
            }
        }
    }

    void SurfaceStep(Print step,float t)
    {
        Vector3 at=step.p;
        at.y=.115f;
        float size=.153f+(.624f+.245f*step.speed)*(1-(1-t)*(1-t));
        wind.Card(at,Vector3.right*size,Vector3.forward*size,new Color(.847f,.938f,.924f,.68f*(1-t)),
            new Vector4(5,step.seed,t,0));
        for(int j=0;j<11;j++)
        {
            float clock=t*(1.49f+.037f*j);
            if(clock>=1)break;
            float a=j*2.41f+step.seed;
            var offset=(step.cross*Mathf.Sin(a)+step.axis*(Mathf.Cos(a)-.53f))*(.11f+clock*.426f);
            offset.y=clock*(1-clock)*(.45f+step.speed*.67f+j*.014f);
            float r=(.013f+(j%3)*.008f)*(1-clock*.74f);
            wind.Card(at+offset,wind.Side*r,wind.Up*(r*1.51f),new Color(.95f,.991f,1,.933f*(1-clock)),
                new Vector4(2,clock+a,t,0));
        }
    }

    static float Repeat(float n)=>n-Mathf.Floor(n);
    void Air(Vector3 at)
    {
        // Continuous, world-anchored parcels wrap only beyond the visible range.
        bool salt=place=="JapaneseVillage";
        bool maple=place==Dojo;
        bool mist=place=="ForestIsland";
        const float span=32;
        int count=maple?98:66;
        for(int j=0;j<count;j++)
        {
            float u=Repeat(j*.6647f+.142f);
            float b=Repeat(j*.337f+j*j*.0362f);
            float v=Repeat(j*.1783f+.016f);
            float x=Repeat(v-at.x/span+age*.023f*(.68f+b))-.5f;
            float z=Repeat(b-at.z/span+age*(-.016f)*(.93f+u))-.5f;
            float t=Repeat(age*(.072f+v*.072f)+u);
            float radius=x*x+z*z;
            if(radius>.219f)continue;
            Vector3 p=at+new Vector3(x*span,0,z*span);
            {
                p.y=at.y-1.21f+8.44f*(1-t);
                p+=new Vector3(Mathf.Cos(t*14+v*10)*.618f,Mathf.Sin(t*12)*.227f,Mathf.Sin(t*11)*.84f);
            }
            Vector3 to=p-wind.Eye;
            if(Vector3.Dot(to,wind.View)<.83f)continue;
            float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01((.217f-radius)*12))*
                Mathf.SmoothStep(0,1,Mathf.Clamp01((to.sqrMagnitude-4)*.128f));
            if(fade<.01f)continue;
            float tilt=age*(.47f+u*2.3f)+v*7;
            if(maple || salt)
            {
                if(place==Dojo&&p.z>6)continue;
                if(salt&&p.z<-49)continue;
                float size=(.038f+.059f*u)*(salt?.47f:1);
                var color=salt?new Color(1,.753f,.69f):Color.Lerp(new Color(.36f,.082f,.018f),new Color(1,.384f,.044f),b);
                color.a=.91f*fade*Mathf.Min(1,Mathf.Min(t,1-t)*10);
                var dir=wind.Side*Mathf.Cos(tilt)+wind.Up*Mathf.Sin(tilt);
                var axis=Vector3.Cross(dir,wind.View);
                wind.Card(p,dir*size,axis*(size*(.19f+.561f*Mathf.Abs(Mathf.Sin(tilt*1.71f)))),
                    color,new Vector4(4,u,t,age));
            }
            else if(mist)
            {
                float q=.024f+v*.025f;
                wind.Card(p,wind.Side*q,wind.Up*q,new Color(.641f,.841f,1,
                    .346f*fade*Mathf.Sin(t*3.14159f)),new Vector4(3,v,t,age));
            }
        }
    }

    void LateUpdate()
    {
        Camera eye=Camera.main;
        DrawSpan(eye);
        if(wind==null)return;
        if(!eye || !Locate() || CalligraphyPaintingWorld.BlocksTether || !rig.gameObject.activeInHierarchy)
        {wind.Hide();return;}
        float dt=Mathf.Min(Time.deltaTime,.09f);
        age+=dt;
        Sails();
        wind.Begin(eye);
        Standing=0;
        Walk(dt);
        Air(actor.transform.position);
        wind.Submit();
    }
}
