using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Non-destructive visual layer on the built town. Positions are relative to authored houses.
/// No doors, walls, bridge decks, navigation, chase limits or spawn points are edited here.
[DefaultExecutionOrder(-110)]
public sealed partial class InkboundRiverfront : MonoBehaviour
{
    public int Frontages {get;private set;}
    public int Decorations {get;private set;}
    public int NewReceivers {get;private set;}
    public int Carved {get;private set;}
    InkFolio houses;
    InkboundTownInkSettings settings;
    Material timber,fabric,lantern,green,stone,china;
    readonly List<Material> paints=new();
    readonly List<Movement> hanging=new();
    // The automatic mesh curve has a very conservative response on layered foliage.
    // A shot change must restore full detail on its very first frame. Bounds are static
    // in world space except for the small sway of pennants, lanterns and wakes.
    struct RangeDetail
    {
        public Vector3 centre;
        public Renderer renderer;
        public float radius;
        public int bias;
    }
    readonly List<RangeDetail> shapes=new(864);
    Vector3 sampleEye;
    float sampleFov;
    Camera eye;
    struct Movement
    {
        public Transform tr;
        public Quaternion basis;
        public float seed,rate,amplitude;
    }
    Material Family(string label,int pattern,float authored=1)
    {
        var mat=new Material(Shader.Find("Project/InkboundTown/Painted Surface")){name="故城 • "+label};
        mat.SetFloat("_Pattern",pattern);
        mat.SetFloat("_Authored",authored);
        mat.SetFloat("_Grain",.46f);
        mat.SetFloat("_Wash",.24f);
        mat.SetFloat("_FadeNear",73);
        mat.SetFloat("_FadeFar",163);
        mat.SetFloat("_Outline",.43f);
        mat.SetFloat("_ContactInk",.71f);
        paints.Add(mat);
        return mat;
    }

    void Start()
    {
        settings=GetComponent<InkboundTownInkSettings>();
        houses=InkFolio.Read("Riverfront");
        if(!houses){Debug.LogError("The Riverfront folio was not imported.",this);return;}
        timber=Family("烏木髹漆",1);
        fabric=Family("漿染綢布",4);
        lantern=Family("映燈素紙",0,2);
        green=Family("花葉點染",6);
        stone=Family("疊石",0);
        china=Family("青釉陶",0);
        eye=Camera.main;
        Transform row=transform.Find("02 Inhabited town architecture");
        if(!row)row=transform.root.Find("02 Inhabited town architecture");
        if(!row){Debug.LogWarning("No riverfront houses on the current root.",this);return;}
        LoadBooks();
        landscape=InkFolio.Read("Landscape");
        lanes=InkFolio.Read("Lanes");
        ScaleTownDetail(transform.root);
        int index=0;
        foreach(Transform unit in row)
        {
            if(unit.name=="Timber fishing landing")
            {
                // The original landing grew into the embankment. Continue the new pontoon
                // downstream without altering the stone steps, collision or navigation.
                if(!unit.GetComponentInChildren<Collider>())
                {
                    float z=unit.position.z;
                    int bank=z<0?-1:1;
                    float q=z+(bank<0?5.05f:-5.05f);
                    unit.SetPositionAndRotation(BankAt(bank,3.48f,q,-.764f),Quaternion.Euler(0,Along(q),0));
                }
                continue;
            }
            if(unit.name=="Market street timber paifang")
            {
                var ornament=Root(unit,"墨中故城 • 題字",Vector3.zero);
                Add(ornament,houses["PaifangTitle"],timber,new Vector3(0,5.51f,-.232f),0,new Vector3(.79f,1.14f,1),true);
                Finial(ornament);
                Range(ornament,135);
                continue;
            }
            bool tea=unit.name=="Riverside open tea house";
            const string prefix="PF_IT_V3_Shop";
            if(!tea&&!unit.name.StartsWith(prefix))continue;
            var p=unit.position;
            int type=tea?1:unit.name[prefix.Length]-'0';
            int style=tea?1:unit.name[prefix.Length+2]-'0';
            bool market=p.x>-54&&p.x<-26&&p.z>-18&&p.z<22;
            // All rows use the authored layout, including residential streets beyond the bridge.
            Frontage(unit,type,style,index++,market||tea);
        }
        District();
        Outskirts();
        RiverGate();
        RenderPipelineManager.beginCameraRendering+=FrameDetail;
    }

    // Preserve the original high meshes and colliders. Fade the existing distant geometry in
    // by *metres* for a 60 degree lens, including the actual quality profile's LOD multiplier.
    void ScaleTownDetail(Transform area)
    {
        float bias=QualitySettings.lodBias;
        foreach(var lod in area.GetComponentsInChildren<LODGroup>())
        {
            var levels=lod.GetLODs();
            if(levels.Length<2)continue;
            bool house=lod.name.StartsWith("PF_IT_V3_Shop")||lod.name=="Riverside open tea house";
            bool plant=lod.name.StartsWith("PF_IT_V3_")&&!house;
            if(!house&&!plant)continue;
            float size=lod.size*lod.transform.lossyScale.magnitude*.57735f;
            float length=house?44:Mathf.Clamp(18+size*.61f,20,32);
            var near=levels[0];
            near.screenRelativeTransitionHeight=Mathf.Clamp(size*bias/(1.1547f*length),
                levels[1].screenRelativeTransitionHeight+.018f,.94f);
            near.fadeTransitionWidth=.024f;
            levels[0]=near;
            lod.fadeMode=LODFadeMode.CrossFade;
            if(house && landscape)
            {
                // The old distant skyline contained three white squares. Give it a tiled
                // veranda and shutter silhouettes without restoring all the tiny pottery.
                string title=lod.name;
                int a="PF_IT_V3_Shop".Length;
                int type=title.StartsWith("PF_IT_V3_Shop")?title[a]-'0':1;
                int style=title.StartsWith("PF_IT_V3_Shop")?title[a+2]-'0':1;
                bool up=type==1||type==2||type==3||style==1;
                var tr=Add(lod.transform,landscape[up?"Gallery1":"Gallery0"],timber,Vector3.zero,0,
                    new Vector3(type==1?1.25f:1+style*.0625f,1,type==1?1.17647f:1),false,false);
                var prior=levels[1].renderers;
                System.Array.Resize(ref prior,prior.Length+1);
                prior[prior.Length-1]=tr.GetComponent<Renderer>();
                levels[1].renderers=prior;
            }
            lod.SetLODs(levels);
        }
        var lattice=new Dictionary<Material,Material>();
        foreach(var r in area.GetComponentsInChildren<MeshRenderer>())
        {
            if(!r.sharedMaterial||r.sharedMaterial.shader.name!="Project/InkboundTown/Painted Surface")continue;
            // Both the painted citizens and the old lattices use photographic cloth UVs.
            // Separate them without changing any authored material or breaking its texture.
            var mat=r.sharedMaterial;
            if(mat.name.Contains("DetailedLattice"))
            {
                if(!lattice.TryGetValue(mat,out var screens))
                {
                    screens=new Material(mat){name=mat.name+" • 花窗"};
                    screens.SetFloat("_Authored",-1);
                    lattice.Add(mat,screens);
                    paints.Add(screens);
                }
                r.sharedMaterial=screens;
            }
            // Small pottery and foliage are grounded in the town contact atlas.
            if(r.bounds.size.sqrMagnitude<1.8f || r.sharedMaterial.GetFloat("_Pattern")>4.5f ||
               r.name.Contains("Distant ") || r.name.Contains("LOD_"))
                r.shadowCastingMode=ShadowCastingMode.Off;
        }
    }

    static Transform Root(Transform parent,string name,Vector3 at)
    {
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        go.transform.localPosition=at;
        return go.transform;
    }
    public Transform Add(Transform parent,Mesh mesh,Material mat,Vector3 at,float yaw,Vector3 scale,
                         bool permeable=false,bool cast=true)
    {
        if(!mesh)return null;
        var tr=Root(parent,mesh.name,at);
        tr.localScale=scale;
        tr.localRotation=Quaternion.Euler(0,yaw,0);
        var mf=tr.gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh=mesh;
        var r=tr.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial=mat;
        r.shadowCastingMode=cast && mat!=green && mat!=china && mat!=lantern && mesh.bounds.size.sqrMagnitude>1.42f?ShadowCastingMode.On:ShadowCastingMode.Off;
        r.lightProbeUsage=LightProbeUsage.Off;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        if(mesh.lodCount>1)
        {
            Bounds b=r.bounds;
            shapes.Add(new RangeDetail{centre=b.center,radius=b.extents.magnitude,renderer=r});
        }
        if(permeable)
        {
            tr.gameObject.AddComponent<InkboundPassableGroup>();
            var echo=tr.gameObject.AddComponent<InkboundEcho>();
            echo.sampleCount=128;
            NewReceivers++;
        }
        Decorations++;
        return tr;
    }
    void Swing(Transform tr,float seed,float rate,float angle)
    {
        if(!tr)return;
        hanging.Add(new Movement{tr=tr,basis=tr.localRotation,seed=seed,rate=rate,amplitude=angle});
    }

    void Frontage(Transform unit,int type,int variant,int serial,bool close)
    {
        float w=type==1?9:7.2f+variant*.45f;
        float d=type==1?8:6.8f;
        bool upper=type>=1&&type<=3||variant==1;
        int shape=upper?(type==1?0:type==2?1:2):3;
        float side=unit.right.z<0?-1:1;
        var module=Root(unit,"簷市 • "+type,new Vector3(0,0,-d*.5f));
        ReplaceShutters(unit,module,w,d,shape);
        var detail=Root(module,"柱礎、窗櫺、飛簷",Vector3.zero);
        Add(detail,houses["Facade"+shape],timber,Vector3.zero,0,new Vector3(w/7.2f,1,d/6.8f));
        Range(detail,39);
        var dressing=Root(module,"市肆 • 風簾",Vector3.zero);
        float beam=(serial%3-1)*.16f;
        if(type!=7)
        {
            float signSide=side*(type==1?-1:1);
            var sign=Add(dressing,houses["Sign"+type],timber,new Vector3(signSide*w*.317f,2.04f,-2.886f),side*-78f,
                Vector3.one*(type==1?1.14f:1),true);
            Swing(sign,type*4+variant,.83f,.83f);
            if(type!=6&&type!=5)
            {
                float fabricWidth=close?1.04f:.96f;
                var awning=Add(dressing,houses["Awning"+(type+variant)%4],fabric,
                    new Vector3(-signSide*w*.153f+beam,3.116f,-1.524f),0,new Vector3(fabricWidth,.92f,1.04f),true);
                Swing(awning,serial,.7f,.48f);
            }
        }
        var fringe=Add(dressing,houses["Blind"],timber,new Vector3((serial%2==0?-1:1)*w*.288f,2.518f,-1.408f),0,
            new Vector3(.81f+.18f*variant,type==4?.63f:.81f,1),true);
        Swing(fringe,serial+3,.69f,1.2f);
        for(int i=-1;i<=1;i+=2)
        {
            var silk=Add(dressing,houses["SilkLantern"],lantern,new Vector3(i*w*.23f,2.425f,-1.68f),12*serial+i*8,
                Vector3.one*(i<0?.71f:.86f),true);
            Swing(silk,serial+i,.8f,2.7f);
        }
        DressSideWalls(unit,w,d,type,serial,upper);
        SignBracket(dressing,w,d,type,serial);
        Range(dressing,35);
        Showcase(module,type,serial,w,d,upper,close);
        Frontages++;
    }

    void Range(Transform tr,float range)
    {
        var items=tr.GetComponentsInChildren<Renderer>();
        if(items.Length==0)return;
        var bounds=items[0].bounds;
        for(int i=1;i<items.Length;i++)bounds.Encapsulate(items[i].bounds);
        var lod=tr.gameObject.AddComponent<LODGroup>();
        // Let each rendering camera choose, including the river and the cutscene detail cameras.
        lod.fadeMode=LODFadeMode.CrossFade;
        lod.SetLODs(new[]{new LOD(.09f,items){fadeTransitionWidth=.007f}});
        lod.localReferencePoint=tr.InverseTransformPoint(bounds.center);
        float scale=tr.lossyScale.magnitude*.57735f;
        lod.size=range*.103923f/Mathf.Max(.03f,QualitySettings.lodBias*scale);
    }
    void FrameDetail(ScriptableRenderContext context,Camera cam)
    {
        if(cam!=eye || cam.orthographic)return;
        Vector3 at=cam.transform.position;
        float view=cam.fieldOfView;
        if((sampleEye-at).sqrMagnitude<.72f && Mathf.Abs(sampleFov-view)<2)return;
        sampleFov=view;sampleEye=at;
        float scale=Mathf.Clamp(.57735f/Mathf.Tan(.5f*view*Mathf.Deg2Rad),.67f,2.4f);
        for(int i=0;i<shapes.Count;i++)
        {
            var source=shapes[i];
            float d=Vector3.Distance(at,source.centre)-source.radius;
            int next=d<scale*(source.bias>=1?11:14)?0:
                     d<scale*(source.bias>=2?24:28)?1:
                     d<scale*(source.bias>=3?46:52)?2:3;
            if(next==source.bias||!source.renderer)continue;
            source.renderer.meshLodSelectionBias=next;
            source.bias=next;
            shapes[i]=source;
        }
    }

    void LateUpdate()
    {
        if(!eye)eye=Camera.main;
        if(!eye)return;
        var at=eye.transform.position;
        foreach(var motion in hanging)
        {
            if(!motion.tr||(motion.tr.position-at).sqrMagnitude>26*26)continue;
            float a=Time.time*motion.rate+motion.seed;
            motion.tr.localRotation=motion.basis*Quaternion.Euler(Mathf.Sin(a)*motion.amplitude,0,Mathf.Cos(a*.74f)*motion.amplitude*.46f);
        }
        AnimateDistrict();
    }
    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering-=FrameDetail;
        foreach(var pair in casements)if(pair.Value&&pair.Key!=pair.Value)Destroy(pair.Value);
        ReleaseDistrict();
        foreach(var mat in paints)if(mat)Destroy(mat);
    }

    partial void Finial(Transform tr);
    partial void LoadBooks();
    partial void SignBracket(Transform tr,float w,float d,int type,int serial);
    partial void Showcase(Transform tr,int type,int serial,float w,float d,bool high,bool close);
    partial void District();
    partial void AnimateDistrict();
    partial void ReleaseDistrict();
}
