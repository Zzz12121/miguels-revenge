using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家揮刀的動畫風刀氣（取代原本的刀尖拖尾和判定時的空氣扭曲波）：
/// 每一刀從刀柄到刀尖取樣，把刀掃過的整片弧面做成網格，疊三層發光的帶子：
///   1. 外層：寬的青色柔光，往刀身外延伸（刀氣比刀大）
///   2. 核心：靠近刀尖的白色亮帶
///   3. 流光：外圈幾條細亮線，稍微落後刀一點，像速度線
///   4. 切開空氣：沿著刀弧一條看不見的扭曲帶，把背後的畫面往兩側推開、微微晃動（shader：Resources/SlashDistortion；
///      需要 URP 的 Opaque Texture，沒開時不產生）
/// 弧面在剛揮過的地方最寬、往尾端收尖（新月形），揮完很快淡掉。取樣點之間用曲線內插，刀很快時也是圓滑的弧。
/// 只看刀的位置畫圖：不改連擊、判定、傷害；命中火花（ImpactFx）照舊。
/// 墨風格（PlayerInkSpatter.Enabled，預設開）：不畫上面的發光弧，改成跟技能 2~4 一樣的墨刀光——
///   刀掃過的青玉墨幕（會被筆觸蝕開）＋刀尖霜白刀芯＋沿路甩出的焦墨點，由 PlayerInkSpatter 畫。
/// PlayerVisualAnimator 會自動掛上；全部用程式產生（材質、貼圖、網格），不需要外部素材。
/// </summary>
[DefaultExecutionOrder(31600)]   // 在 PlayerWeaponPresenter（31000）擺好刀、LeapCleavePose（31500）轉完刀之後才取樣
public sealed class AnimeSwordArc : MonoBehaviour
{
    public static bool Enabled = true;

    /// <summary>刀柄端、刀尖（世界座標）；回傳 false = 照原本的刀（PlayerWeaponPresenter 的 BladePivot / BladeTip）</summary>
    public delegate bool BladeSource(out Vector3 hilt, out Vector3 tip);
    /// <summary>
    /// 手上換成別的武器（長槍、小刀）時由 PlayerLoadout 設定：刀氣照真正拿在手上的武器畫。
    /// 沒設定、或回傳 false 時跟原本一樣取大刀的刀身（拿長槍時大刀藏起來了，刀氣會畫在看不見的大刀上）
    /// </summary>
    public BladeSource bladeOverride;

    /// <summary>
    /// true = 自己的 LateUpdate（31600）不取樣，改由別人在所有擺姿勢的程式之後呼叫 LateTick（PlayerLoadout 掛的 ArcLateSampler 設定）：
    /// 31600 之後 PlayerLoadout（32000，長槍雙手 IK）、SwingBodyAccent（32100，揮刀時轉身體）還會動手和武器，
    /// 太早取樣的刀氣會畫在刀「還沒轉過去」的地方，跟畫面上的刀錯開。預設 false，跟原本一樣
    /// </summary>
    [System.NonSerialized] public bool sampleLate;
    bool lateTicking;

    /// <summary>sampleLate 時由外部在這一幀最後呼叫：取樣、更新刀氣（就是原本 LateUpdate 做的事）</summary>
    public void LateTick()
    {
        lateTicking = true;
        try { LateUpdate(); }
        finally { lateTicking = false; }
    }

    [Header("形狀（以刀柄→刀尖的長度為 1）")]
    [Tooltip("外層柔光從哪裡開始、延伸到多遠（>1 = 超出刀尖）")]
    public float glowInner = .35f, glowOuter = 1.55f;
    [Tooltip("白色核心的範圍")]
    public float coreInner = .7f, coreOuter = 1.08f;
    [Tooltip("流光細線的位置（>1 = 刀尖外面）")]
    public float[] streaks = { 1.18f, 1.34f, 1.48f };
    public float streakWidth = .028f;

    [Header("時間（秒，真實時間）")]
    [Tooltip("刀掃過的每一段亮多久（越短尾巴越短）")]
    public float segmentLife = .17f;
    [Tooltip("刀停下之後，整道刀光在幾秒內一起淡掉（不會一段一段斷掉）")]
    public float closeFade = .1f;
    [Tooltip("兩端的漸層長度（佔整道弧的比例）：靠刀那端、尾端都慢慢淡出，不會像被切斷一樣有一個切口")]
    [Range(0f, .5f)] public float headFade = .22f, tailFade = .25f;
    [Tooltip("流光細線比刀慢多少（只畫到這麼舊的那一段為止）")]
    public float streakLag = .03f;

    [Header("切開空氣的扭曲")]
    public bool airCut = true;
    [Tooltip("扭曲帶的範圍（以刀柄→刀尖的長度為 1），比刀氣寬一點")]
    public float cutInner = .25f, cutOuter = 1.8f;
    [Tooltip("扭曲留多久（秒）：比刀氣晚一點消失，像空氣被切開之後慢慢合回去")]
    public float cutLife = .38f;
    [Tooltip("推開多少（畫面寬度的比例）")]
    [Range(0f, .08f)] public float cutStrength = .042f;

    [Header("顏色（HDR，配合 Bloom 會發光）")]
    [ColorUsage(true, true)] public Color glowColor = new Color(.35f, .9f, 1.1f, .7f);
    [ColorUsage(true, true)] public Color coreColor = new Color(1.25f, 1.35f, 1.4f, .95f);
    [ColorUsage(true, true)] public Color streakColor = new Color(.7f, 1.6f, 1.8f, .9f);

    [Header("墨風格的顏色（PlayerInkSpatter.Enabled 開著時用；形狀、時間跟上面一樣）")]
    [Tooltip("刀氣本體：濃淡不均的焦墨帶青玉色（一般透明混合）")]
    public Color inkBodyColor = new Color(.018f, .07f, .068f, .92f);
    [Tooltip("刀芯：靠刀尖那條霜白（HDR，配合 Bloom 微微發光）")]
    [ColorUsage(true, true)] public Color inkCoreColor = new Color(1.05f, 1.45f, 1.55f, .9f);
    [Tooltip("流光細線：細的焦墨線")]
    public Color inkStreakColor = new Color(.01f, .02f, .02f, .85f);
    [Tooltip("墨風格的刀芯範圍（細一點，貼著刀尖外緣）")]
    public float inkCoreInner = .86f, inkCoreOuter = 1.06f;

    const int Subdivide = 5;          // 每兩個取樣點之間補幾個點
    const int MaxSamples = 96;

    struct Sample { public Vector3 hilt, tip; public float time; }

    /// <summary>一刀的刀氣：取樣點 + 三層網格；刀停了之後留著淡出</summary>
    sealed class Arc
    {
        public readonly List<Sample> samples = new List<Sample>();
        public GameObject go;
        public Mesh glow, core, lines, cut;
        public bool open = true;
        public float closedAt;
    }

    PlayerWeaponPresenter weapon;
    PlayerCombat combat;
    Arc current;
    readonly List<Arc> arcs = new List<Arc>();
    readonly Stack<Arc> pool = new Stack<Arc>();
    static Material glowMat, coreMat, lineMat, cutMat;
    static bool? cutSupported;
    static Texture2D bandTex, lineTex;

    // 網格暫存（每幀重建，不配置新記憶體）
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Color> cols = new List<Color>();
    readonly List<Vector3> crossDirs = new List<Vector3>();
    readonly List<int> tris = new List<int>();
    readonly List<Sample> smooth = new List<Sample>();
    float arcFade = 1f;   // 這一道弧整體的淡出（刀停下之後）
    [Header("墨風格刀光")]
    [Tooltip("墨刀光留在畫面上幾秒（從出現到完全淡掉）")]
    public float inkTrailLife = .5f;
    [Tooltip("判定結束後刀光再多跟刀幾秒（收刀的餘勢）")]
    public float inkFollowThrough = .09f;
    PlayerInkSpatter ink;
    InkSpatter.Edge inkEdge;
    Transform inkTip;

    void Awake()
    {
        weapon = GetComponentInChildren<PlayerWeaponPresenter>(true);
        combat = GetComponent<PlayerCombat>();
    }

    void OnDisable()
    {
        foreach (var a in arcs) Recycle(a);
        arcs.Clear();
        current = null;
    }

    void OnDestroy()
    {
        foreach (var a in pool) if (a.go != null) Destroy(a.go);
    }

    void LateUpdate()
    {
        if (sampleLate && !lateTicking) return;
        float now = Time.unscaledTime;
        if (weapon == null) weapon = GetComponentInChildren<PlayerWeaponPresenter>(true);
        Vector3 overrideHilt = default, overrideTip = default;
        bool overridden = bladeOverride != null && bladeOverride(out overrideHilt, out overrideTip);
        bool drawing = Enabled && weapon != null && combat != null && (overridden || weapon.BladeTip != null && weapon.BladePivot != null) && weapon.IsDrawn
                       && combat.IsAttacking && !combat.bowMode
                       && (combat.Phase == MeleeCombat.AttackPhase.Active || combat.IsDashSlash || combat.IsAirSlash || combat.IsPlunging);

        // 墨風格：刀光交給 PlayerInkSpatter（刀換了就重新登記）
        if (PlayerInkSpatter.Enabled && weapon != null && weapon.BladeTip != null && weapon.BladePivot != null)
        {
            if (!ink) ink = PlayerInkSpatter.For(this);
            if (ink && (inkEdge == null || inkTip != weapon.BladeTip))
            {
                ink.Release(inkEdge);
                inkTip = weapon.BladeTip;
                float length = Vector3.Distance(weapon.BladePivot.position, weapon.BladeTip.position);
                inkEdge = ink.Track(weapon.BladePivot, weapon.BladeTip, Mathf.Clamp(length / 1.2f, .45f, 1.4f), life: inkTrailLife);
                inkEdge.SprayOnly = true;   // 刀光形狀照原本的新月弧（下面畫），墨筆只負責沿路甩墨點
            }
            // 判定結束後再多拖一小段（收刀的餘勢），刀光才不會在刀還在動時就停住
            if (ink && drawing) ink.Emit(inkEdge, inkFollowThrough, combat.IsPlunging || combat.IsDashSlash ? 1.4f : 1f);
        }
        else if (ink) { ink.Release(inkEdge); inkEdge = null; ink = null; }

        if (drawing)
        {
            var s = overridden ? new Sample { hilt = overrideHilt, tip = overrideTip, time = now }
                               : new Sample { hilt = weapon.BladePivot.position, tip = weapon.BladeTip.position, time = now };
            if (current == null) { current = Take(); arcs.Add(current); }
            var list = current.samples;
            // 刀幾乎沒動（頓幀）：只更新最後一點的時間，不堆重複的點
            if (list.Count > 0 && (list[list.Count - 1].tip - s.tip).sqrMagnitude < 1e-4f) list[list.Count - 1] = s;
            else if (list.Count < MaxSamples) list.Add(s);
        }
        else if (current != null)
        {
            current.open = false;
            current.closedAt = now;
            current = null;
        }

        for (int i = arcs.Count - 1; i >= 0; i--)
        {
            var a = arcs[i];
            if (!a.open && now - a.closedAt > Mathf.Max(closeFade, a.cut != null ? cutLife : 0f)) { Recycle(a); arcs.RemoveAt(i); continue; }
            Build(a, now);
        }
    }

    // ---------------- 網格 ----------------

    void Build(Arc a, float now)
    {
        Smooth(a.samples);
        int n = smooth.Count;
        a.go.SetActive(n >= 2);
        if (n < 2) return;

        // 刀停下之後整道一起淡掉（平滑），不是一段一段消失
        float c01 = a.open ? 0f : Mathf.Clamp01((now - a.closedAt) / Mathf.Max(.01f, closeFade));
        arcFade = 1f - c01 * c01 * (3f - 2f * c01);
        // 弧面：u = 0（最舊）→ 1（最新，刀現在的位置）
        if (inkLook)
        {
            Band(a.glow, glowInner, glowOuter, inkBodyColor, now, true, 0f);
            Band(a.core, inkCoreInner, inkCoreOuter, inkCoreColor, now, true, 0f);
        }
        else
        {
            Band(a.glow, glowInner, glowOuter, glowColor, now, true, 0f);
            Band(a.core, coreInner, coreOuter, coreColor, now, true, 0f);
        }
        Lines(a.lines, now);
        if (a.cut != null) Cut(a.cut, now, a.open ? 1f : 1f - Mathf.Clamp01((now - a.closedAt) / Mathf.Max(.01f, cutLife)));
    }

    static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>兩端的漸層：靠刀那端（u = 1）和尾端（u = 0）都慢慢淡出，乘上整道弧的淡出</summary>
    float Ends(float u) => Smooth01((1f - u) / Mathf.Max(.001f, headFade) + .08f) * Smooth01(u / Mathf.Max(.001f, tailFade)) * arcFade;

    /// <summary>切開空氣的扭曲帶：橫跨帶子的方向放在 uv1，shader 往兩側推開；剛切開時最強，之後慢慢合回去</summary>
    void Cut(Mesh mesh, float now, float close)
    {
        Clear();
        int n = smooth.Count;
        float mid = (cutInner + cutOuter) * .5f;
        for (int i = 0; i < n; i++)
        {
            var s = smooth[i];
            float u = n > 1 ? i / (float)(n - 1) : 1f;
            float age = now - s.time;
            float k = age < 0f ? 0f : Mathf.Clamp01(1f - age / cutLife);
            k = k * k * (3f - 2f * k);
            k *= Smooth01(u / .3f) * Smooth01((1f - u) / .15f + .15f) * close;   // 兩端也是漸層
            float shape = Mathf.Pow(u, .45f);
            float r0 = Mathf.Lerp(mid, cutInner, shape), r1 = Mathf.Lerp(mid, cutOuter, shape);
            Vector3 axis = s.tip - s.hilt;
            Vector3 crossLocal = transform.InverseTransformDirection(axis.normalized);
            verts.Add(transform.InverseTransformPoint(s.hilt + axis * r0));
            verts.Add(transform.InverseTransformPoint(s.hilt + axis * r1));
            uvs.Add(new Vector2(u, 0f));
            uvs.Add(new Vector2(u, 1f));
            crossDirs.Add(crossLocal); crossDirs.Add(crossLocal);
            var c = new Color(1f, 1f, 1f, k);
            cols.Add(c); cols.Add(c);
            if (i > 0)
            {
                int q = i * 2;
                tris.Add(q - 2); tris.Add(q - 1); tris.Add(q);
                tris.Add(q - 1); tris.Add(q + 1); tris.Add(q);
            }
        }
        Apply(mesh);
        mesh.SetUVs(1, crossDirs);
    }

    /// <summary>一條帶子：從 hilt + (tip-hilt)*inner 到 hilt + (tip-hilt)*outer。taper = 尾端往內收（新月形）</summary>
    void Band(Mesh mesh, float inner, float outer, Color color, float now, bool taper, float lag)
    {
        Clear();
        int n = smooth.Count;
        float mid = (inner + outer) * .5f;
        for (int i = 0; i < n; i++)
        {
            var s = smooth[i];
            float u = n > 1 ? i / (float)(n - 1) : 1f;
            float age = now - s.time - lag;
            float alpha = age < 0f ? 0f : Mathf.Clamp01(1f - age / segmentLife);
            alpha *= alpha;   // 淡得快一點：尾巴乾淨
            alpha *= Ends(u);
            float shape = taper ? Mathf.Pow(u, .55f) : 1f;   // 最舊那端收成尖的
            float r0 = Mathf.Lerp(mid, inner, shape), r1 = Mathf.Lerp(mid, outer, shape);
            Vector3 axis = s.tip - s.hilt;
            verts.Add(transform.InverseTransformPoint(s.hilt + axis * r0));
            verts.Add(transform.InverseTransformPoint(s.hilt + axis * r1));
            uvs.Add(new Vector2(u, 0f));
            uvs.Add(new Vector2(u, 1f));
            var c = new Color(1f, 1f, 1f, alpha * color.a);
            cols.Add(c); cols.Add(c);
            if (i > 0)
            {
                int k = i * 2;
                tris.Add(k - 2); tris.Add(k - 1); tris.Add(k);
                tris.Add(k - 1); tris.Add(k + 1); tris.Add(k);
            }
        }
        Apply(mesh);
    }

    /// <summary>流光細線：外圈幾條細的亮帶，比刀稍微落後</summary>
    void Lines(Mesh mesh, float now)
    {
        Clear();
        int n = smooth.Count;
        for (int l = 0; l < streaks.Length; l++)
        {
            float r = streaks[l], w = streakWidth * (1f - l * .2f);
            float lag = streakLag * (l + 1);
            int start = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var s = smooth[i];
                float u = n > 1 ? i / (float)(n - 1) : 1f;
                float age = now - s.time - lag;
                // 還沒追上刀的那一段不畫：線比刀慢一點
                float alpha = age < 0f ? 0f : Mathf.Clamp01(1f - age / (segmentLife * .85f));
                alpha *= Mathf.SmoothStep(0f, 1f, u * 3f);   // 最舊那端淡入（線是從中段長出來的）
                alpha *= Ends(u);
                Vector3 axis = s.tip - s.hilt;
                verts.Add(transform.InverseTransformPoint(s.hilt + axis * (r - w)));
                verts.Add(transform.InverseTransformPoint(s.hilt + axis * (r + w)));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                var c = new Color(1f, 1f, 1f, alpha * streakColor.a);
                cols.Add(c); cols.Add(c);
                if (i > 0)
                {
                    int k = start + i * 2;
                    tris.Add(k - 2); tris.Add(k - 1); tris.Add(k);
                    tris.Add(k - 1); tris.Add(k + 1); tris.Add(k);
                }
            }
        }
        Apply(mesh);
    }

    /// <summary>取樣點之間用 Catmull-Rom 補點（刀柄、刀尖各自一條曲線）：刀很快、一幀只取到幾個點也是圓的弧</summary>
    void Smooth(List<Sample> src)
    {
        smooth.Clear();
        int n = src.Count;
        if (n < 3) { smooth.AddRange(src); return; }
        for (int i = 0; i < n - 1; i++)
        {
            var p0 = src[Mathf.Max(0, i - 1)]; var p1 = src[i]; var p2 = src[i + 1]; var p3 = src[Mathf.Min(n - 1, i + 2)];
            for (int j = 0; j < Subdivide; j++)
            {
                float t = j / (float)Subdivide;
                smooth.Add(new Sample
                {
                    hilt = CatmullRom(p0.hilt, p1.hilt, p2.hilt, p3.hilt, t),
                    tip = CatmullRom(p0.tip, p1.tip, p2.tip, p3.tip, t),
                    time = Mathf.Lerp(p1.time, p2.time, t),
                });
            }
        }
        smooth.Add(src[n - 1]);
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return .5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    void Clear() { verts.Clear(); uvs.Clear(); cols.Clear(); tris.Clear(); crossDirs.Clear(); }

    void Apply(Mesh mesh)
    {
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
    }

    // ---------------- 物件池 ----------------

    Arc Take()
    {
        var a = pool.Count > 0 ? pool.Pop() : Create();
        a.samples.Clear();
        a.open = true;
        a.go.SetActive(false);
        return a;
    }

    void Recycle(Arc a)
    {
        if (a.go != null) a.go.SetActive(false);
        a.samples.Clear();
        pool.Push(a);
    }

    Arc Create()
    {
        EnsureMaterials();
        var a = new Arc { go = new GameObject("VFX_AnimeSwordArc") };
        // 掛在玩家底下、用玩家的座標（玩家移動時刀氣跟著）；不讓 Animator 的縮放影響
        a.go.transform.SetParent(transform, false);
        a.glow = Layer(a.go.transform, "Glow", glowMat, 0);
        a.core = Layer(a.go.transform, "Core", coreMat, 1);
        a.lines = Layer(a.go.transform, "Streaks", lineMat, 2);
        if (airCut && CutSupported()) a.cut = Layer(a.go.transform, "AirCut", cutMat, 3);
        return a;
    }

    static Mesh Layer(Transform parent, string name, Material mat, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = new Mesh { name = "AnimeSwordArc_" + name };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingOrder = order;
        return mesh;
    }

    /// <summary>扭曲要讀鏡頭已經畫好的畫面（URP Opaque Texture）：沒開、或找不到 shader 就不做</summary>
    bool CutSupported()
    {
        if (cutSupported == true && cutMat == null) cutSupported = null;   // 換 Play 後材質被刪了：重建
        if (cutSupported == null)
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var shader = Shader.Find("GeminiGrowUp/SlashDistortion");
            if (shader == null) shader = Resources.Load<Shader>("SlashDistortion");
            cutSupported = urp != null && urp.supportsCameraOpaqueTexture && shader != null && shader.isSupported;
            if (cutSupported.Value) cutMat = new UnityEngine.Material(shader) { name = "SlashDistortion (runtime)" };
        }
        if (cutSupported.Value) cutMat.SetFloat("_Strength", cutStrength);
        return cutSupported.Value;
    }

    /// <summary>材質是用墨風格建的（第一次建材質時看 PlayerInkSpatter.Enabled 決定）</summary>
    static bool inkLook;

    void EnsureMaterials()
    {
        if (glowMat != null) return;
        inkLook = PlayerInkSpatter.Enabled;
        if (inkLook)
        {
            // 墨風格：同樣的新月弧，換成濃淡不均、有飛白的墨帶（一般透明混合才畫得出黑色），刀芯霜白、細線焦墨
            bandTex = InkBandTexture(false);
            lineTex = InkBandTexture(true);
            glowMat = Material(bandTex, inkBodyColor, 3000, false);
            coreMat = Material(BandTexture(false), inkCoreColor, 3001, false);
            lineMat = Material(lineTex, inkStreakColor, 3002, false);
            return;
        }
        bandTex = BandTexture(false);
        lineTex = BandTexture(true);
        // 光帶用一般的透明混合：亮的背景上也看得到實心的白青色刀氣（加亮混合在亮背景上會被洗掉）；細線用加亮，發光
        glowMat = Material(bandTex, glowColor, 3000, false);
        coreMat = Material(bandTex, coreColor, 3001, false);
        lineMat = Material(lineTex, streakColor, 3002, true);
    }

    static Material Material(Texture2D tex, Color color, int queue, bool additive)
    {
        var m = BossRageEffect.CreateParticleMaterial(tex, additive);   // URP Particles/Unlit
        m.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 1f));
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);          // 兩面都畫（從背後也看得到）
        m.renderQueue = queue;
        return m;
    }

    /// <summary>
    /// 帶子的貼圖：v（橫跨帶子）方向邊緣柔和、靠外側最亮；沿著帶子方向（u）有一條條深淺不同的細紋 = 速度線。
    /// line = 流光細線用：中間亮、兩邊很快淡掉
    /// </summary>
    /// <summary>
    /// 墨帶貼圖：橫跨帶子（v）方向濃淡不均——一條條沿著刀路的筆毛紋、偶爾斷開的飛白，外緣濃、往刀柄那側慢慢化開。
    /// line = 細線用：中間濃、兩側很快淡掉，也有斷續
    /// </summary>
    static Texture2D InkBandTexture(bool line)
    {
        const int W = 4, H = 128;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = line ? "InkArcLine" : "InkArcBand" };
        var rng = new System.Random(19);
        float fiber = 1f;
        for (int y = 0; y < H; y++)
        {
            float v = y / (H - 1f);
            // 筆毛：相鄰幾格相關（一束一束），偶爾一條空白（飛白）
            if (y % 3 == 0) fiber = rng.NextDouble() < .14 ? .12f : .55f + .45f * (float)rng.NextDouble();
            float a;
            if (line) a = Mathf.Pow(1f - Mathf.Abs(v * 2f - 1f), 1.2f) * (fiber > .2f ? 1f : .3f);
            else
            {
                float body = Mathf.Pow(Mathf.Clamp01(v / .85f), 1.4f);                 // 往刀柄那側化開
                float e = Mathf.Clamp01((v - .9f) / .1f);
                float edge = 1f - e * e * (3f - 2f * e);                               // 外緣收得比較俐落（筆鋒）
                float rim = Mathf.Exp(-Mathf.Pow((v - .86f) / .05f, 2f)) * .35f;     // 外緣一條濃墨
                a = Mathf.Clamp01((body * .85f + rim) * edge) * fiber;
            }
            for (int x = 0; x < W; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }

    static Texture2D BandTexture(bool line)
    {
        const int W = 4, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = line ? "AnimeArcLine" : "AnimeArcBand" };
        var rng = new System.Random(7);
        float[] stripes = new float[H];
        for (int y = 0; y < H; y++) stripes[y] = .75f + .25f * (float)rng.NextDouble();
        for (int y = 0; y < H; y++)
        {
            float v = y / (H - 1f);
            float a;
            if (line) a = Mathf.Pow(1f - Mathf.Abs(v * 2f - 1f), 1.5f);
            else
            {
                // 內側淡淡的、往外越來越亮，靠外緣有一條亮邊，最外面柔和地收掉
                float body = Mathf.SmoothStep(0f, 1f, v / .8f);
                float rim = Mathf.Exp(-Mathf.Pow((v - .84f) / .06f, 2f)) * .6f;
                // 注意：Mathf.SmoothStep(a, b, t) 是在 a、b 之間內插，不是「t 從 a 到 b 時 0→1」，這裡自己算
                float e = Mathf.Clamp01((v - .86f) / .14f);
                float edge = 1f - e * e * (3f - 2f * e);
                a = Mathf.Clamp01((body * .75f + rim) * edge) * stripes[y];
            }
            for (int x = 0; x < W; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }
}
