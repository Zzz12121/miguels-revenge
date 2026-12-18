using UnityEngine;

/// <summary>Scene-local visual timing. Does not change gameplay or resident animation time.</summary>
[DisallowMultipleComponent]
public sealed class InkboundTownInkSettings : MonoBehaviour
{
    [Header("散墨／回流播放速度")]
    [Tooltip("1 = 原速；0.5 = 半速、歷時兩倍；0.25 = 四倍慢動作。只影響散墨，不影響玩家、居民動畫或戰鬥。")]
    [Range(.05f,2f)] public float inkPlaybackSpeed=.5f;
    [Header("終幕送別")]
    public BlackCatGreeter farewellCat;
    [Header("穿透物件：老者命中黑墨")]
    [HideInInspector] public bool useProjectileHitEffect;
    public static InkboundTownInkSettings Current {get;private set;}
    [Header("宣紙與濕墨")]
    [Tooltip("接觸處使用即時三維墨流。關閉後保留曲面、墨團與回聚。")]
    public bool volumeInk=true;
    [Tooltip("高空飛劍數，另有 44 把近劍和分批出手的攻防劍")]
    [Range(32,186)] public int skyBlades=186;
    [Range(.3f,2)] public float inkDensity=1;
    [Range(.3f,2)] public float currentStrength=1;
    [Range(.3f,2)] public float bleedWidth=1;
    // Keep a scene reference across the loader's UnloadUnusedAssets pass.
    Texture2D xuan,swirls,billow;
    float pull,vanish;
    Vector4 centre;
    static readonly int Atmosphere = Shader.PropertyToID("_IT_Atmosphere");
    static readonly int Focus = Shader.PropertyToID("_IT_Focus");

    internal Collider PracticeFloor {get;private set;}
    void OnEnable()
    {
        Current=this;
        useProjectileHitEffect=false;
        xuan=Resources.Load<Texture2D>("FinalChapter/Ink/Xuan");
        swirls=Resources.Load<Texture2D>("FinalChapter/Ink/Swirls");
        billow=Resources.Load<Texture2D>("FinalChapter/Ink/Billow");
        Shader.SetGlobalTexture("_IT_Xuan",xuan);
        Shader.SetGlobalTexture("_IT_Swirls",swirls);
        Shader.SetGlobalTexture("_IT_Billow",billow);
        SetPainting(Vector3.zero,0,0);
        if(RangeInputSettings.IsRange(this))
        {
            // The range has a single flat collider and no navigation data or town to dress.
            var floor=GameObject.Find("Reflective Dark Floor");
            if(floor)PracticeFloor=floor.GetComponent<Collider>();
            Sources=new InkboundTributaries(this);
            return;
        }
        if(!GetComponent<InkPigmentWorld>())gameObject.AddComponent<InkPigmentWorld>();
        if(!GetComponent<InkboundRiverfront>())gameObject.AddComponent<InkboundRiverfront>();
        if(!GetComponent<InkboundGrounding>())gameObject.AddComponent<InkboundGrounding>();
        if(!GetComponent<InkPerforations>())gameObject.AddComponent<InkPerforations>();
        if(!GetComponent<InkboundSumi>())gameObject.AddComponent<InkboundSumi>();
    }

    public InkboundTributaries Sources {get;private set;}
    void Start()
    {
        if(Sources!=null)return;
        // Fronts, hills and bank dressing run earlier than this component.
        Sources=new InkboundTributaries(this);
    }

    public void SetPainting(Vector3 origin,float absorption,float farewell,float radius=225)
    {
        pull=Mathf.Clamp01(absorption);vanish=Mathf.Clamp01(farewell);
        centre=new Vector4(origin.x,origin.y,origin.z,radius);
        Shader.SetGlobalVector(Focus,centre);
        Apply();
    }
    void Apply()=>Shader.SetGlobalVector(Atmosphere,new Vector4(1,pull,vanish,Time.time));
    void LateUpdate()=>Apply();

    void OnDisable()
    {
        if(Current!=this)return;
        Current=null;
        Shader.SetGlobalVector(Atmosphere,Vector4.zero);
        Shader.SetGlobalVector(Focus,Vector4.zero);
        Shader.SetGlobalTexture("_IT_Xuan",null);
        Shader.SetGlobalTexture("_IT_Swirls",null);
        Shader.SetGlobalTexture("_IT_Billow",null);
    }
    [Tooltip("飛墨一筆／連筆四式命中的黑墨絲材質。")]
    public Material passThroughInkMaterial;
    [Tooltip("沿用飛墨一筆／連筆四式命中特效的大小倍率。")]
    [Range(.2f,2f)] public float passThroughEffectScale=1;
    [Tooltip("大型家具散墨點的分布間距；越小，分布越密。最多 12 點。居民固定涵蓋頭、胸腹、雙手與雙腳。")]
    [Range(.3f,1.5f)] public float passThroughPointSpacing=.7f;
    [Tooltip("每個散墨點的墨絲數量。整件物件總數最多 160，避免同時穿過多人時超量。")]
    [Range(6,20)] public int passThroughInkPerPoint=12;
    [Tooltip("黑墨播放完畢後，物件由下而上聚回的時間；再除以 Ink Playback Speed。")]
    [Range(.1f,3f)] public float reassembleSeconds=.65f;
    [Range(1,12)] public int maximumPassThroughEffects=8;

    public InkboundPassThroughImpact ImpactPlayer
    {
        get
        {
            var player=GetComponent<InkboundPassThroughImpact>();
            return player?player:gameObject.AddComponent<InkboundPassThroughImpact>();
        }
    }
}
