using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// 兩個 Boss（道士、百足）都打倒之後回到村莊：一條黑龍在村子南邊的海上盤旋（BossRematchScene.SetupVillage 叫 Spawn）。
///   - 繞著海灣外面一個橢圓飛（離岸邊約 75 ~ 185 m、離海面約 30 m），高度慢慢起伏，轉彎時身體往內側傾；
///     翅膀拍得慢慢的（flapSpeed），飛得重、飛得穩
///   - 偶爾（每 40 ~ 80 秒，在離村子遠的那半圈）潛進海裡：頭朝下扎進海面、濺起大片水花，在水底游一段（看不到），
///     再從前面一點的地方衝出海面、甩一身水、爬升回原本的高度
///   - 動畫：FlyForward 為主，轉彎時混一點 FlyLeft（往左繞圈）；不用 Animator Controller，直接用 Playable 播
///   - 每繞一圈，飛到離村子最近的地方時遠遠吼一聲（SFX/dragon_roar）
///   - 最後一戰（FinalGathering）：BeginAssault 飛向村子、從海灘上空低低掠過吼一聲，之後改繞著海灘盤旋（不再潛水）；
///     GroundAttack 下來地面打一輪（每次結束、飛回天上之後隔一陣子再來）：
///       1. 玩家腳下出現一團黑影（越來越大），龍從天上直直衝下來砸在黑影上，停在地面（落地那一下在範圍內會被震飛）
///       2. 在地上追著玩家跑（頭或身體撞到會被撞飛）
///       3. 擺尾：尾巴慢慢往一邊捲起來、低吼（前搖），停一下，再整條甩過去、甩回來（尾巴掃到會被打飛），收回來後在地上停 2.6 秒
///       （有時候改成噴火：轉向玩家、張嘴蓄力，一道火從嘴裡往前噴兩秒多，火裡的人一直被燒）
///       2、3 重複 2 ~ 3 次之後吼一聲，往上飛回天上
///   在地上：腳（四隻腳掌、腳趾）貼著地面；跑的時候動畫的步伐照實際的移動速度播（量 RunForward_RM 一個循環走多遠），不會滑行。
///   倒下的屍體也是身體貼地。尾巴掃到的不只玩家，一起作戰的村民也會被擊飛（TailSwept 事件，FinalGathering 處理）
///     EndAssault 飛回海上
///   最後一戰時可以打（ArmForBattle）：血量跟道士差不多（BossHealth，畫面上方有血條），身上沿著骨頭掛幾顆球形碰撞
///   （骨盆、背、胸、脖子、頭、尾巴）；在地上時近戰砍得到，飛在天上只有弓箭射得到（太高了刀砍不到）。
///   剩兩成血時狂暴一次（BeginRage，FinalGathering.Rebound 叫）：前腳砸地 → 咬起震出來的殭屍吞掉 → 噴火，邊噴邊變大到 1.2 倍、補血；之後傷害再 ×1.2
///   血量歸零：在天上就一路摔下來砸在地上，在地上就倒下（Death / DeathHitTheGround），不再起來
///   擺尾沒有現成的動畫，是在待機動畫上用程式只轉尾巴的骨頭（LateUpdate 每一節繞上方轉一點，越到尾巴尖轉越多），身體只微微扭一下
///
/// 模型是 Asset Store 的付費素材（Heroic Fantasy Creatures - Black Dragon），repo 是公開的所以不放進 git：
/// 放在 Resources/Creatures/BlackDragon（.gitignore 有寫）。沒有匯入就什麼都不做。
/// </summary>
public sealed class VillageBlackDragon : MonoBehaviour
{
    const string Folder = "Creatures/BlackDragon/FBX/";
    const string ModelPath = Folder + "SK_BlackDragon";

    [Header("飛行路線（世界座標，村子在原點附近，海在南邊 z < -70）")]
    public Vector3 center = new Vector3(0f, 0f, -200f);
    [Tooltip("橢圓的半徑：x = 東西向、y = 南北向")]
    public Vector2 radii = new Vector2(85f, 55f);
    [Tooltip("離海面多高")]
    public float altitude = 30f;
    public float altitudeWave = 6f;
    [Tooltip("飛行速度 (m/s)")]
    public float speed = 16f;

    [Header("外觀")]
    [Tooltip("龍的大小：模型最長的那一邊（翅膀張開 / 頭到尾）有幾公尺")]
    public float size = 24f;
    [Tooltip("轉彎時最多傾斜幾度")]
    public float maxBank = 28f;
    [Tooltip("翅膀拍動的速度（動畫播放速度）")]
    public float flapSpeed = 0.5f;

    [Header("潛水")]
    [Tooltip("隔多久潛一次水（秒，隨機）")]
    public Vector2 diveInterval = new Vector2(40f, 80f);
    [Tooltip("潛到海面下多深")]
    public float diveDepth = 18f;
    public float diveDownTime = 3.2f, diveUpTime = 3.6f;
    [Tooltip("在水底游多久（秒，隨機）")]
    public Vector2 underTime = new Vector2(5f, 9f);

    [Header("吼叫")]
    public float roarVolume = 0.9f;
    public float roarMinInterval = 45f;

    public static VillageBlackDragon Instance { get; private set; }

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    // 動畫：0 飛、1 往左飛、2 待機、3 跑、4 下墜、5 怒吼
    enum Anim { Fly, FlyLeft, Idle, Run, Fall, Roar, Death, DeathFall, Count }
    static readonly string[] AnimFiles = { "FlyForward", "FlyLeft", "IdleBreathe", "RunForward", "Falling", "RoarSpreadLightningBeam", "Death", "DeathHitTheGround" };
    readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[(int)Anim.Count];
    readonly float[] weights = new float[(int)Anim.Count];
    Anim pose = Anim.Fly;
    float runRate = 1f;
    float leftBlend, flap, poseFade = 0.3f;
    // 骨頭：頭、骨盆、尾巴根、尾巴尖（打人的判定）
    Transform boneHead, bonePelvis, boneTailBase, boneTailTip, boneChest;
    readonly System.Collections.Generic.List<Collider> hitBoxes = new System.Collections.Generic.List<Collider>();

    /// <summary>最後一戰的血量（ArmForBattle 之後才打得到）</summary>
    public BossHealth Health { get; private set; }
    /// <summary>停在地上（近戰砍得到）</summary>
    public bool Grounded { get; private set; }
    public bool Dead { get; private set; }
    /// <summary>尾巴掃過的那一段（每一幀）：a、b = 尾巴上兩節骨頭的位置、reach = 判定的半徑、knock = 擊飛的速度、sweepId = 第幾次掃（同一次只擊飛一次）</summary>
    public event System.Action<Vector3, Vector3, float, Vector3, int> TailSwept;
    int sweepId;
    /// <summary>落地那一下（位置、半徑）：村民也會被震開</summary>
    public event System.Action<Vector3, float> Landed;
    /// <summary>頭（臉）的位置：最後一擊的鏡頭用</summary>
    public Transform HeadBone => boneHead;
    /// <summary>跑的動畫一個循環實際走多遠（公尺 / 秒，照模型縮放）：跑的速度 / 這個 = 動畫播放速度</summary>
    float runStrideSpeed = -1f;
    // 貼地用的骨頭：腳掌、腳趾（直接貼地）和身體（倒下時，留一點厚度）
    readonly System.Collections.Generic.List<Transform> feet = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Transform> bodyBones = new System.Collections.Generic.List<Transform>();
    ParticleSystem flame;

    /// <summary>瞄準的位置（背中間）</summary>
    public Vector3 AimPoint => boneChest != null ? boneChest.position : bonePelvis != null ? bonePelvis.position : transform.position;
    Transform model;
    Renderer[] renderers;
    float theta, seaY, bank, lastYaw, lastRoar = -999f;
    bool hasLeft;
    Vector3 lastPos;

    // 潛水
    enum Dive { None, Down, Under, Up }
    Dive dive;
    float diveTime, diveUnder, nextDiveAt, diveOffset;
    bool wasBelow;

    // 最後一戰
    bool scripted, assault;
    Vector3 homeCenter;
    Vector2 homeRadii;
    float homeAltitude;
    public bool InAssault => assault;

    /// <summary>有沒有匯入黑龍的模型</summary>
    public static bool Available => Resources.Load<GameObject>(ModelPath) != null;

    public static VillageBlackDragon Spawn()
    {
        var existing = FindAnyObjectByType<VillageBlackDragon>();
        if (existing != null) return existing;
        var prefab = Resources.Load<GameObject>(ModelPath);
        if (prefab == null) return null;
        var go = new GameObject("VillageBlackDragon");
        var dragon = go.AddComponent<VillageBlackDragon>();
        dragon.Build(prefab);
        return dragon;
    }

    void Awake() => Instance = this;

    void Build(GameObject prefab)
    {
        var water = FindAnyObjectByType<WaterSystem.Water>();
        seaY = water != null ? water.transform.position.y : 0f;
        homeCenter = center;
        homeRadii = radii;
        homeAltitude = altitude;

        model = Instantiate(prefab, transform).transform;
        model.name = "BlackDragon";
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        model.localScale = Vector3.one;

        // 模型朝哪裡：用綁定姿勢的骨盆 → 頭（水平方向）判斷，轉到 +Z（不管匯出時朝哪個軸都對）
        Transform pelvis = null, head = null;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (pelvis == null && t.name.EndsWith(" Pelvis")) pelvis = t;
            if (head == null && t.name.EndsWith(" Head")) head = t;
        }
        if (pelvis != null && head != null)
        {
            Vector3 f = model.InverseTransformDirection(head.position - pelvis.position);
            f.y = 0f;
            if (f.sqrMagnitude > 1e-6f) model.localRotation = Quaternion.FromToRotation(f.normalized, Vector3.forward);
        }

        // 大小：最長的一邊 = size，模型的中心放在這個物件的位置
        renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float k = longest > 1e-3f ? size / longest : 1f;
            model.localScale = Vector3.one * k;
            // 外框是在縮放前量的（這個物件在原點、沒有旋轉），中心到模型原點的距離照比例縮放
            model.localPosition = -(b.center - transform.position) * k;
        }
        foreach (var r in renderers)
        {
            if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;   // 動畫會把翅膀拉出原本的外框，不要被切掉
        }
        modelRestPos = model.localPosition;
        modelRestRot = model.localRotation;

        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.gameObject.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.runtimeAnimatorController = null;

        if (Clip("BlackDragon@FlyForward") != null)
        {
            graph = PlayableGraph.Create("VillageBlackDragon");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, (int)Anim.Count);
            for (int i = 0; i < (int)Anim.Count; i++)
            {
                var c = Clip("BlackDragon@" + AnimFiles[i]);
                if (c == null) continue;
                clips[i] = AnimationClipPlayable.Create(graph, c);
                graph.Connect(clips[i], 0, mixer, i);
            }
            hasLeft = clips[(int)Anim.FlyLeft].IsValid();
            weights[0] = 1f;
            mixer.SetInputWeight(0, 1f);
            flap = flapSpeed;
            var output = AnimationPlayableOutput.Create(graph, "Dragon", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        // 打人用的骨頭：頭、骨盆、尾巴根（Tail）、尾巴尖（編號最大的 TailN）
        int tipNo = -1;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.EndsWith(" Head")) boneHead = t;
            else if (n.EndsWith(" Pelvis")) bonePelvis = t;
            else if (n.EndsWith(" Tail")) boneTailBase = t;
            int i = n.LastIndexOf(" Tail");
            if (i >= 0 && int.TryParse(n.Substring(i + 5), out int no) && no > tipNo) { tipNo = no; boneTailTip = t; }
            if (n.EndsWith(" Spine3")) boneChest = t;
        }
        // 尾巴：Tail、Tail1、Tail2……照編號排好
        var tails = new System.Collections.Generic.SortedDictionary<int, Transform>();
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            int i = t.name.LastIndexOf(" Tail");
            if (i < 0) continue;
            string num = t.name.Substring(i + 5);
            if (num.Length == 0) tails[0] = t;
            else if (int.TryParse(num, out int no)) tails[no + 1] = t;
        }
        tailChain.AddRange(tails.Values);
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.EndsWith(" Foot") || n.EndsWith(" Hand") || n.Contains(" Toe")) feet.Add(t);
            else if (n.EndsWith(" Pelvis") || n.EndsWith(" Spine2") || n.EndsWith(" Spine5") || n.EndsWith(" Head") || n.EndsWith(" Neck3") || n.EndsWith(" Tail6")) bodyBones.Add(t);
        }
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.Contains(" Spine") && !n.EndsWith(" Spine")) spineChain.Add(t);
            else if (n.Contains(" Neck")) neckChain.Add(t);
            else if (n.EndsWith(" UpperArm")) frontLegs.Add(t);
            else if (n.EndsWith(" Hand")) frontHands.Add(t);
        }
        MeasureStride();
        BuildHitBoxes();

        // 血量（最後一戰才打得到）
        Health = gameObject.AddComponent<BossHealth>();
        Health.bossName = "黑龍";
        Health.ShowBar = false;
        Health.Invulnerable = true;
        Health.OnDied += OnDied;

        // 從東南方的遠處飛進畫面
        theta = -0.5f;
        nextDiveAt = Time.time + Random.Range(diveInterval.x, diveInterval.y) * 0.6f;
        transform.position = PathPoint(theta);
        lastPos = transform.position;
        Orient(PathPoint(theta + 0.02f) - transform.position, 0f);
    }

    /// <summary>
    /// 跑的動畫一個循環走多遠：把帶位移的 RunForward_RM 在模型上取頭尾兩個時間點，量骨盆往前移了多少（再還原姿勢）。
    /// 量不到就用 clip.averageSpeed，再不行就是 -1（照原本的速度播）
    /// </summary>
    void MeasureStride()
    {
        var rm = Clip("BlackDragon@RunForward_RM");
        if (rm == null || bonePelvis == null) return;
        float speed = 0f;
        try
        {
            var root = model.gameObject;
            Vector3 p0, p1;
            rm.SampleAnimation(root, 0f);
            p0 = bonePelvis.position;
            rm.SampleAnimation(root, rm.length);
            p1 = bonePelvis.position;
            Vector3 d = p1 - p0;
            d.y = 0f;
            speed = d.magnitude / Mathf.Max(0.01f, rm.length);
        }
        catch { speed = 0f; }
        if (speed < 0.5f) speed = rm.averageSpeed.magnitude * model.localScale.x;
        var idle = Clip("BlackDragon@FlyForward");
        if (idle != null) idle.SampleAnimation(model.gameObject, 0f);
        model.localPosition = modelRestPos;
        model.localRotation = modelRestRot;
        runStrideSpeed = speed > 0.5f ? speed : -1f;
    }

    Vector3 modelRestPos;
    Quaternion modelRestRot;

    /// <summary>沿著骨頭掛幾顆球形碰撞（跟著動畫動）：玩家的刀、箭靠這些打到龍</summary>
    void BuildHitBoxes()
    {
        var spots = new (string bone, float radius)[]
        {
            (" Pelvis", 0.1f), (" Spine2", 0.1f), (" Spine5", 0.09f), (" Neck2", 0.05f), (" Neck5", 0.05f), (" Head", 0.06f),
            (" Tail4", 0.05f), (" Tail9", 0.04f), (" Tail14", 0.03f),
        };
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            foreach (var (bone, radius) in spots)
                if (t.name.EndsWith(bone))
                {
                    var go = new GameObject("HitBox" + bone.Trim());
                    go.transform.SetParent(t, false);
                    var c = go.AddComponent<SphereCollider>();
                    float s = Mathf.Max(1e-4f, t.lossyScale.x);
                    c.radius = size * radius / s;
                    c.enabled = false;
                    hitBoxes.Add(c);
                }
    }

    /// <summary>最後一戰開打：打得到了、畫面上方顯示血條（maxHealth 跟道士差不多）。玩家穿得過龍的身體（不會被卡住）</summary>
    public void ArmForBattle(float maxHealth)
    {
        if (Health == null || Dead) return;
        Enraged = false;
        SetGrowth(1f);
        Health.maxHealth = maxHealth;
        Health.ResetHealth();
        Health.Invulnerable = false;
        Health.ShowBar = true;
        var cc = PlayerHealth.Find()?.GetComponent<CharacterController>();
        foreach (var c in hitBoxes)
        {
            c.enabled = true;
            if (cc != null) Physics.IgnoreCollision(cc, c, true);
        }
    }

    /// <summary>戰鬥中斷（玩家倒下）：收起血條、打不到</summary>
    public void Disarm()
    {
        if (Health == null) return;
        Health.ShowBar = false;
        Health.Invulnerable = true;
        foreach (var c in hitBoxes) c.enabled = false;
    }

    static AnimationClip Clip(string file)
    {
        foreach (var c in Resources.LoadAll<AnimationClip>(Folder + file))
            if (c != null && !c.name.StartsWith("__preview__")) return c;
        return null;
    }

    // ---------------------------------------------------------------- 動畫

    /// <summary>換動作（fade 秒淡入）；Fly = 飛（跟 FlyLeft 照轉彎混合）</summary>
    void Play(Anim a, float fade = 0.3f, bool restart = false)
    {
        if (restart && clips[(int)a].IsValid()) clips[(int)a].SetTime(0f);
        pose = a;
        poseFade = fade;
    }

    // ---------------------------------------------------------------- 狂暴：剩兩成血、補回一大截的那段動畫

    /// <summary>黑龍打玩家的傷害倍率（砸下來、撞、尾巴、噴火全部）；狂暴之後再乘 EnragedDamage</summary>
    const float DamageScale = 1.4f, EnragedDamage = 1.2f;
    /// <summary>狂暴之後的體型</summary>
    const float EnragedSize = 1.2f;
    /// <summary>動畫每一段幾秒：站起來（前腳離地）、停在最高點、前腳砸下去、砸完停一下、張嘴蓄力、噴火（邊噴邊變大、補血）、收尾</summary>
    const float RearTime = 0.95f, RearHold = 0.22f, SlamTime = 0.16f, SlamPause = 0.55f, InhaleTime = 0.6f, RageFireTime = 2.3f, RageEndTime = 0.45f;
    /// <summary>站起來時脊椎往上彎幾度</summary>
    const float RearAngle = 62f;
    /// <summary>噴火時脖子抬起幾度</summary>
    const float NeckUpAngle = 40f;

    /// <summary>吃殭屍：幾隻、冒出來幾秒、仰頭、咬下去、叼起來吞掉各幾秒</summary>
    const int MealCount = 3;
    const float MealRise = 0.75f, BiteWind = 0.22f, BiteTime = 0.15f, SwallowTime = 0.62f;
    sealed class Meal { public ZombieFisherman z; public float delay, age; public bool held; }
    readonly System.Collections.Generic.List<Meal> meals = new System.Collections.Generic.List<Meal>();
    Meal mouthful;          // 正咬在嘴裡的
    Vector3 biteAt, mouthLocal;
    float bite;             // 嘴往 biteAt 伸過去多少（0~1）
    /// <summary>正在吃殭屍（過場的鏡頭切到頭旁邊）</summary>
    public bool RageEating { get; private set; }

    /// <summary>過場時身體往鏡頭那邊多轉幾度（BeginRage 之後設定；RageFacing 不變，鏡頭照它擺）</summary>
    public float RageTurn;
    float growth = 1f, rear, rageShake, neckUp;
    bool rageRise;
    readonly System.Collections.Generic.List<Transform> spineChain = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Transform> neckChain = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Transform> frontLegs = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Transform> frontHands = new System.Collections.Generic.List<Transform>();

    /// <summary>正在播狂暴的動畫（畫面暫停中，只有龍在動）</summary>
    public bool Raging { get; private set; }
    /// <summary>狂暴的噴火噴到哪裡（0 ~ 1）：血條跟著補</summary>
    public float RageProgress { get; private set; }
    /// <summary>砸完地、開始張嘴噴火了（鏡頭換到拍全身）</summary>
    public bool RageFiring { get; private set; }
    /// <summary>狂暴時站的位置（地面）、面向（水平）：過場的鏡頭照這個擺</summary>
    public Vector3 RageAt { get; private set; }
    public Vector3 RageFacing { get; private set; }
    /// <summary>狂暴動畫的震動（公尺），過場的鏡頭加上去</summary>
    public float RageShake => rageShake;
    /// <summary>狂暴了：體型、傷害都變大，直到這一戰結束</summary>
    public bool Enraged { get; private set; }

    float Hurt(float damage) => damage * DamageScale * (Enraged ? EnragedDamage : 1f);

    /// <summary>體型：k = 原本的幾倍（打得到的範圍、貼地的厚度、步伐一起照比例）</summary>
    void SetGrowth(float k)
    {
        size *= k / growth;
        if (runStrideSpeed > 0f) runStrideSpeed *= k / growth;
        growth = k;
        transform.localScale = Vector3.one * k;
    }

    /// <summary>過場用的時間：不受 timeScale 影響；暫停選單開著就停住</summary>
    static float RageDelta => GameUI.OverlayOpen ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    /// <summary>
    /// 開始狂暴（呼叫的人把 timeScale 停在 0，等 Raging 變成 false 再恢復）：手上的動作全部停掉，
    /// 在天上就落到玩家前面的地上 → 前腳抬起來、重重砸到地上 → 往前上方噴火，邊噴邊變大到 1.2 倍。
    /// 播完從地上繼續打一輪再飛走。這段時間傷不到人
    /// </summary>
    public bool BeginRage(Transform target)
    {
        if (Raging || Dead || downed || !assault || target == null) return false;
        StopAllCoroutines();
        ClearAction();
        Stunned = false;
        scripted = true;
        Busy = true;
        Raging = true;
        RageFiring = RageEating = false;
        RageProgress = RageTurn = 0f;
        if (graph.IsValid()) graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);   // 動畫自己照 RageDelta 推（Update）
        StartCoroutine(RageRun(target));
        return true;
    }

    /// <summary>動畫中斷（戰鬥結束、倒下）或播完：動畫改回平常的時間</summary>
    public void EndRage()
    {
        if (!Raging) return;
        Raging = false;
        rear = rageShake = neckUp = bite = 0f;
        RageEating = false;
        mouthful = null;
        foreach (var m in meals) if (m.z != null) Destroy(m.z.gameObject);
        meals.Clear();
        CombatVFX.UnscaledTime = false;
        if (graph.IsValid())
        {
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            graph.Play();   // 從 Manual 換回來不會自己繼續播：不叫的話動畫停格，擺尾的角度每一幀疊上去，整條龍捲成一團
        }
    }

    /// <summary>做到一半的動作收掉：黑影、火、尾巴和身體的扭轉</summary>
    void ClearAction()
    {
        if (shadow != null) Destroy(shadow);
        if (flame != null) { flame.Stop(true, ParticleSystemStopBehavior.StopEmitting); Destroy(flame.transform.parent.gameObject, 1.5f); flame = null; }
        tailSwing = bodyTwist = 0f;
        runRate = 1f;
    }

    /// <summary>狂暴時站的位置：玩家前面 18 m 左右（原本那個方向優先），不要在海裡、也不要高低差太多</summary>
    Vector3 RageSpot(Vector3 playerAt)
    {
        Vector3 away = transform.position - playerAt;
        away.y = 0f;
        float dist = Grounded ? Mathf.Clamp(away.magnitude, size * 0.75f, 30f) : size * 0.8f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
        float floor = GroundAt(playerAt).y;
        for (int i = 0; i < 12; i++)
        {
            // 0、30、-30、60、-60……度
            float ang = (i + 1) / 2 * 30f * (i % 2 == 0 ? 1f : -1f);
            Vector3 at = GroundAt(playerAt + Quaternion.AngleAxis(ang, Vector3.up) * away * dist);
            if (at.y > seaY && Mathf.Abs(at.y - floor) < 3f) return at;
        }
        return GroundAt(playerAt + away * dist);
    }

    IEnumerator RageRun(Transform target)
    {
        bool flying = !Grounded || transform.position.y - GroundAt(transform.position).y > size * 0.35f;
        Vector3 spot = RageSpot(target.position);
        Vector3 face = target.position - spot;
        face.y = 0f;
        float yawTo = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : transform.forward).eulerAngles.y;
        landPoint = spot;
        RageAt = spot;
        RageFacing = Quaternion.Euler(0f, yawTo, 0f) * Vector3.forward;
        Grounded = true;
        CombatVFX.UnscaledTime = true;

        // 1. 前腳抬起來：在地上就往後退一步站起來；在天上就從正上方落下來（後腳先著地，前腳還舉著）
        float yawFrom = flying ? yawTo : transform.eulerAngles.y;
        Vector3 from = flying ? spot + Vector3.up * 18f - face.normalized * 6f : transform.position;
        float stand = flying ? size * 0.16f : Mathf.Max(0f, transform.position.y - GroundAt(transform.position).y);
        Vector3 to = spot + Vector3.up * stand;
        if (flying) transform.SetPositionAndRotation(from, Quaternion.Euler(0f, yawTo, 0f));
        Play(Anim.Idle, flying ? 0f : 0.25f, true);
        Roar(0.62f, 1f);
        rageRise = flying;
        for (float t = 0f; t < RearTime; t += RageDelta)
        {
            float k = Mathf.Clamp01(t / RearTime), s = Mathf.SmoothStep(0f, 1f, k);
            rear = flying ? 1f : s;
            Vector3 at = Vector3.Lerp(from, to, flying ? k * k : s);
            if (!flying) at.y = Mathf.Max(at.y, GroundAt(at).y + stand);
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Mathf.LerpAngle(yawFrom, yawTo + RageTurn, s), 0f));
            yield return null;
        }
        transform.SetPositionAndRotation(to, Quaternion.Euler(0f, yawTo + RageTurn, 0f));
        rageRise = false;   // 之後後腳貼地
        rear = 1f;
        if (flying) { Stomp(transform.position - transform.forward * size * 0.2f, landRadius * 0.6f); rageShake = 0.35f; }
        for (float t = 0f; t < RearHold; t += RageDelta) { rageShake = Mathf.MoveTowards(rageShake, 0f, RageDelta); yield return null; }

        // 2. 前腳重重砸到地上
        for (float t = 0f; t < SlamTime; t += RageDelta)
        {
            float k = Mathf.Clamp01(t / SlamTime);
            rear = 1f - k * k;
            yield return null;
        }
        rear = 0f;
        yield return null;   // 等骨頭擺到地上，塵土才會在腳掌的位置
        rageShake = 0.9f;
        Vector3 mid = Vector3.zero;
        foreach (var h in frontHands) { Vector3 g = GroundAt(h.position); Stomp(g, landRadius * 0.55f); mid += g; }
        mid = frontHands.Count > 0 ? mid / frontHands.Count : GroundAt(transform.position + transform.forward * size * 0.2f);
        Stomp(mid, landRadius * 1.5f);
        GameAudio.Play("SFX/roar_rock_crumble", mid, 1f, 0.5f, 0.03f, 0.7f, 250f);
        GameAudio.Play("SFX/rock_hit", mid, 1f, 0.4f, 0.03f, 0.7f, 250f);
        ShakeOutMeals();
        for (float t = 0f; t < SlamPause; t += RageDelta)
        {
            rear = -0.1f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));   // 砸下去那一下身體往下沉一點再彈回來
            rageShake = Mathf.MoveTowards(rageShake, 0f, RageDelta * 1.8f);
            yield return null;
        }
        rear = 0f;

        // 3. 把剛剛震出來的殭屍一隻一隻咬起來吞掉
        yield return Devour();

        // 4. 張嘴蓄力，嘴邊冒火星
        RageFiring = true;
        Play(Anim.Roar, 0.2f, true);
        Roar(0.55f, 1f);
        for (float t = 0f; t < InhaleTime; t += RageDelta)
        {
            if (boneHead != null && Random.value < RageDelta * 24f) CombatVFX.Puff(boneHead.position + transform.forward * size * 0.05f, transform.forward + Vector3.up, new Color(1f, 0.55f, 0.15f), true);
            rageShake = 0.06f;
            neckUp = Mathf.SmoothStep(0f, 1f, t / InhaleTime);
            yield return null;
        }

        // 5. 往前上方噴火（越過玩家頭上，不燒人），邊噴邊變大，血條一起補
        Enraged = true;
        var holder = new GameObject("DragonFlameMouth").transform;
        holder.SetParent(transform, false);
        AimRageFlame(holder, 0f);
        flame = MagicVFX.Flame(holder, breathLength / FlameBaseReach);
        flame.transform.localRotation = Quaternion.identity;   // 跟著嘴的方向
        var fm = flame.main;
        fm.useUnscaledTime = true;
        float puff = 0f;
        for (float t = 0f; t < RageFireTime;)
        {
            float dt = RageDelta;
            t += dt;
            if (dt <= 0f) { if (flame.isPlaying) flame.Pause(true); yield return null; continue; }
            if (flame.isPaused) flame.Play(true);
            float k = Mathf.Clamp01(t / RageFireTime);
            RageProgress = k;
            // 變大：一陣一陣地脹（脹三次），最後停在 1.2 倍
            float swell = Mathf.Clamp01(k + Mathf.Sin(k * Mathf.PI * 6f) / (Mathf.PI * 6f) * 0.9f);
            SetGrowth(Mathf.Lerp(1f, EnragedSize, swell));
            AimRageFlame(holder, Mathf.Sin(t * 2.2f) * 10f);
            rageShake = 0.12f;
            puff -= dt;
            if (puff <= 0f)
            {
                puff = 0.16f;
                GameAudio.Play("SFX/Magic/wind_short", holder.position, 0.7f, 0.32f, 0.1f, 0.6f, 150f);
                // 傷口冒黑煙癒合、腳邊的沙被震起來
                CombatVFX.Puff(Vector3.Lerp(AimPoint, boneTailBase != null ? boneTailBase.position : AimPoint, Random.value) + Random.insideUnitSphere * size * 0.05f, Vector3.up, new Color(0.05f, 0.04f, 0.06f));
                if (frontHands.Count > 0) CombatVFX.Puff(GroundAt(frontHands[Random.Range(0, frontHands.Count)].position) + Vector3.up * 0.2f, Vector3.up, new Color(0.72f, 0.66f, 0.55f));
            }
            yield return null;
        }
        SetGrowth(EnragedSize);
        RageProgress = 1f;
        flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        flame = null;
        Destroy(holder.gameObject, 1.5f);
        Play(Anim.Idle, 0.4f);
        for (float t = 0f; t < RageEndTime; t += RageDelta)
        {
            rageShake = Mathf.MoveTowards(rageShake, 0f, RageDelta * 0.4f);
            neckUp = 1f - Mathf.SmoothStep(0f, 1f, t / RageEndTime);
            yield return null;
        }
        EndRage();

        // 時間恢復：喘一口氣，追上去再打一輪，飛回天上
        yield return null;
        yield return StayGrounded(1.2f);
        yield return Rounds(target, 1);
        yield return TakeOff();
    }

    /// <summary>砸地把埋在沙裡的殭屍震出來：龍頭前面一排（沒有殭屍的模型就沒有）</summary>
    void ShakeOutMeals()
    {
        if (boneHead == null || neckChain.Count == 0 || !ZombieFisherman.Available) return;
        Vector3 fwd = transform.forward, right = transform.right;
        // 嘴：頭骨前面一點（頭朝前的時候量，之後跟著頭骨轉）
        Vector3 mouth = boneHead.position + fwd * size * 0.05f;
        mouthLocal = boneHead.InverseTransformPoint(mouth);
        float ahead = Vector3.Dot(mouth - transform.position, fwd) - size * 0.015f;
        for (int i = 0; i < MealCount; i++)
        {
            float side = i == 0 ? -1f : i == 1 ? 1f : 0f;   // 左、右、中間
            Vector3 at = GroundAt(transform.position + fwd * (ahead - Mathf.Abs(side) * size * 0.03f) + right * side * size * 0.12f);
            var z = ZombieFisherman.SpawnMeal(at, fwd + right * side * 0.3f);
            if (z != null) meals.Add(new Meal { z = z, delay = i * 0.12f });
        }
    }

    /// <summary>殭屍的動作（畫面暫停中）：冒出來、被叼在嘴裡</summary>
    void TickMeals(float dt)
    {
        foreach (var m in meals)
        {
            if (m.z == null) continue;
            m.age += dt;
            m.z.MealTick(dt, Mathf.Clamp01((m.age - m.delay) / MealRise), m.held);
        }
    }

    IEnumerator Devour()
    {
        if (meals.Count == 0) yield break;
        RageEating = true;
        for (float t = 0f; t < MealRise * 0.6f; t += RageDelta) yield return null;   // 等牠們都站起來
        foreach (var m in meals)
        {
            if (m.z == null) continue;
            float h = m.z.height;
            biteAt = m.z.transform.position + Vector3.up * h * 0.6f;
            // 仰頭
            for (float t = 0f; t < BiteWind; t += RageDelta)
            {
                neckUp = 0.45f * Mathf.SmoothStep(0f, 1f, t / BiteWind);
                yield return null;
            }
            // 咬下去
            for (float t = 0f; t < BiteTime; t += RageDelta)
            {
                float k = Mathf.Clamp01(t / BiteTime);
                bite = k * k;
                neckUp = 0.45f * (1f - bite);
                yield return null;
            }
            bite = 1f;
            neckUp = 0f;
            yield return null;
            m.held = true;
            mouthful = m;
            rageShake = 0.3f;
            GameAudio.Play("SFX/Gen/hit_heavy_" + Random.Range(1, 3), biteAt, 1f, 0.7f, 0.05f, 0.7f, 150f);
            for (int i = 0; i < 6; i++) CombatVFX.Puff(biteAt + Random.insideUnitSphere * 0.6f, Random.insideUnitSphere + Vector3.up, new Color(0.12f, 0.2f, 0.16f));
            // 叼起來甩一下，仰頭吞掉
            for (float t = 0f; t < SwallowTime; t += RageDelta)
            {
                float k = Mathf.Clamp01(t / SwallowTime);
                bite = 1f - Mathf.SmoothStep(0f, 1f, k / 0.45f);
                neckUp = Mathf.SmoothStep(0f, 1f, k / 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, (k - 0.8f) / 0.2f) * 0.6f);
                rageShake = Mathf.MoveTowards(rageShake, 0f, RageDelta * 1.5f);
                if (m.z != null)
                {
                    m.z.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, Mathf.SmoothStep(0f, 1f, (k - 0.45f) / 0.35f));
                    if (k > 0.82f)
                    {
                        Destroy(m.z.gameObject);
                        m.z = null;
                        mouthful = null;
                        GameAudio.Play("SFX/Ink/ink_splash_s", boneHead.position, 0.9f, 0.5f, 0.05f, 0.7f, 120f);
                        CombatVFX.Puff(boneHead.position, Vector3.up, new Color(0.05f, 0.04f, 0.06f));
                    }
                }
                yield return null;
            }
            bite = 0f;
            mouthful = null;
        }
        // 吞完：頭放回來
        float up = neckUp;
        for (float t = 0f; t < 0.2f; t += RageDelta) { neckUp = Mathf.Lerp(up, 0f, t / 0.2f); yield return null; }
        neckUp = 0f;
        meals.Clear();
        RageEating = false;
    }

    /// <summary>脖子一節一節彎過去，讓嘴碰到 at；w = 彎多少（0~1）</summary>
    void NeckReach(Vector3 at, float w)
    {
        int n = neckChain.Count;
        if (w <= 0.001f || n == 0 || boneHead == null) return;
        if (neckRest == null || neckRest.Length != n) neckRest = new Quaternion[n];
        for (int i = 0; i < n; i++) neckRest[i] = neckChain[i].localRotation;
        for (int pass = 0; pass < 6; pass++)
            for (int i = n - 1; i >= 0; i--)
            {
                var b = neckChain[i];
                Quaternion turn = Quaternion.FromToRotation(boneHead.TransformPoint(mouthLocal) - b.position, at - b.position);
                b.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, 10f) * b.rotation;
            }
        for (int i = 0; i < n; i++)
        {
            neckChain[i].localRotation = Quaternion.Slerp(neckRest[i], neckChain[i].localRotation, w);
            bends.Add((neckChain[i], neckRest[i], neckChain[i].localRotation));
        }
    }
    Quaternion[] neckRest;

    void AimRageFlame(Transform holder, float sweep)
    {
        Vector3 mouth = boneHead != null ? boneHead.position + transform.forward * size * 0.05f : transform.position + transform.forward * size * 0.3f;
        holder.SetPositionAndRotation(mouth, transform.rotation * Quaternion.Euler(-16f, sweep, 0f));
    }

    /// <summary>踩到地上那一下：一圈塵土（傷不到人）</summary>
    static void Stomp(Vector3 at, float radius)
    {
        CombatVFX.Ring(at + Vector3.up * 0.2f, new Color(0.75f, 0.68f, 0.55f), radius);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            CombatVFX.Puff(at + o * radius * 0.5f + Vector3.up * 0.3f, o + Vector3.up * 1.2f, new Color(0.72f, 0.66f, 0.55f));
        }
    }

    /// <summary>站起來的姿勢（疊在動畫上）：脊椎一節一節往上彎，脖子往回彎讓臉還是朝前，前腳收在胸前；後腳留在地上</summary>
    void RagePose()
    {
        Vector3 right = transform.right;
        if (Mathf.Abs(rear) > 0.001f)
        {
            foreach (var b in spineChain) Bend(b, -RearAngle * rear / spineChain.Count, right);
            foreach (var b in neckChain) Bend(b, RearAngle * 0.75f * rear / neckChain.Count, right);
            if (rear > 0f) foreach (var b in frontLegs) Bend(b, -25f * rear, right);
        }
        // 噴火的時候脖子抬起來（怒吼的動畫頭會壓到地上，把整個身體頂起來）
        if (neckUp > 0.001f) foreach (var b in neckChain) Bend(b, -NeckUpAngle * neckUp / neckChain.Count, right);
        if (!rageRise) StickToGround(1f);
        NeckReach(biteAt, bite);
        if (mouthful != null && mouthful.z != null)
        {
            // 橫咬在嘴裡：腰在嘴的位置，頭腳往兩邊垂
            Quaternion lie = Quaternion.LookRotation(Vector3.up, Vector3.Cross(Vector3.up, transform.forward)) * Quaternion.Euler(0f, 0f, 12f * Mathf.Sin(Time.unscaledTime * 18f));
            mouthful.z.transform.SetPositionAndRotation(boneHead.TransformPoint(mouthLocal) - lie * Vector3.up * mouthful.z.height * 0.55f * mouthful.z.transform.localScale.x, lie);
        }
    }

    void Animate(float dt)
    {
        if (!mixer.IsValid()) return;
        float step = poseFade > 0f ? dt / poseFade : 1f;
        float sum = 0f;
        for (int i = 0; i < weights.Length; i++)
        {
            float want;
            if (pose == Anim.Fly) want = i == 0 ? 1f - leftBlend : i == 1 ? leftBlend : 0f;
            else want = i == (int)pose ? 1f : 0f;
            if (!clips[i].IsValid()) want = 0f;
            weights[i] = Mathf.MoveTowards(weights[i], want, step);
            sum += weights[i];
        }
        for (int i = 0; i < weights.Length; i++)
        {
            mixer.SetInputWeight(i, sum > 0f ? weights[i] / sum : 0f);
            if (clips[i].IsValid()) clips[i].SetSpeed(i <= 1 ? flap : i == (int)Anim.Run ? runRate : 1f);   // 飛的動畫照拍翅速度、跑的照實際速度
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (Raging)
        {
            // 畫面暫停中：動畫自己推
            float step = RageDelta;
            if (step > 0f) Animate(step);
            if (graph.IsValid()) graph.Evaluate(step);
            TickMeals(step);
        }
        else if (dt > 0f) Animate(dt);
        // 這一戰結束了：慢慢縮回原本的大小
        if (!Enraged && growth > 1f && dt > 0f) SetGrowth(Mathf.MoveTowards(growth, 1f, dt * 0.1f));
        if (dt <= 0f || scripted) return;
        float prev = theta;
        // 橢圓上每一段的長度不一樣：照弧長前進，速度才固定
        float dl = Mathf.Sqrt(Sq(radii.x * Mathf.Sin(theta)) + Sq(radii.y * Mathf.Cos(theta)));
        theta += speed * dt / Mathf.Max(1f, dl);
        UpdateDive(dt);
        Vector3 p = PathPoint(theta) + Vector3.up * diveOffset;
        transform.position = p;
        Orient(p - lastPos, dt);
        lastPos = p;
        SplashCheck();

        // 離村子最近（橢圓的北邊，θ = 90°）的時候吼一聲
        float near = Mathf.PI * 0.5f;
        if (!assault && dive == Dive.None && Crossed(prev, theta, near) && Time.time - lastRoar > roarMinInterval) Roar(0.72f);
        if (theta > Mathf.PI * 2f) theta -= Mathf.PI * 2f;
    }

    void Roar(float pitch, float volume = -1f)
    {
        lastRoar = Time.time;
        GameAudio.Play("SFX/dragon_roar", transform.position, volume > 0f ? volume : roarVolume, pitch, 0.05f, 0.65f, 450f);
    }

    // ---------------------------------------------------------------- 潛水

    void UpdateDive(float dt)
    {
        float deep = -(altitude + diveDepth);
        switch (dive)
        {
            case Dive.None:
                diveOffset = Mathf.MoveTowards(diveOffset, 0f, dt * 4f);
                // 只在離村子遠的那半圈（橢圓的南半邊）潛水，最後一戰的時候不潛
                if (!assault && !FinalGathering.Running && Time.time >= nextDiveAt && Mathf.Sin(theta) < -0.2f)
                {
                    dive = Dive.Down;
                    diveTime = 0f;
                }
                break;
            case Dive.Down:
                diveTime += dt;
                diveOffset = deep * EaseIn(diveTime / diveDownTime);
                if (diveTime >= diveDownTime) { dive = Dive.Under; diveTime = 0f; diveUnder = Random.Range(underTime.x, underTime.y); }
                break;
            case Dive.Under:
                diveTime += dt;
                diveOffset = deep;
                if (diveTime >= diveUnder) { dive = Dive.Up; diveTime = 0f; }
                break;
            case Dive.Up:
                diveTime += dt;
                diveOffset = deep * (1f - EaseOut(diveTime / diveUpTime));
                if (diveTime >= diveUpTime)
                {
                    dive = Dive.None;
                    diveOffset = 0f;
                    nextDiveAt = Time.time + Random.Range(diveInterval.x, diveInterval.y);
                    if (Time.time - lastRoar > 12f) Roar(0.8f, roarVolume * 0.8f);
                }
                break;
        }
        // 拍翅：往下扎的時候收著（慢），衝出水面爬升的時候用力拍（快）
        {
            float want = dive == Dive.Down ? flapSpeed * 0.45f : dive == Dive.Up ? flapSpeed * 1.7f : flapSpeed;
            flap = Mathf.MoveTowards(flap, want, dt * 0.8f);
        }
        // 整條都在水底：不畫（水面看不到，也不會穿模）
        bool hide = transform.position.y < seaY - size * 0.45f;
        if (renderers != null) foreach (var r in renderers) if (r != null && r.enabled == hide) r.enabled = !hide;
    }

    static float EaseIn(float t) { t = Mathf.Clamp01(t); return t * t; }
    static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }

    /// <summary>身體中心穿過海面：濺起一大片水花</summary>
    void SplashCheck()
    {
        bool below = transform.position.y < seaY;
        if (below != wasBelow) Splash(new Vector3(transform.position.x, seaY, transform.position.z), !below);
        wasBelow = below;
    }

    void Splash(Vector3 at, bool rising)
    {
        var white = new Color(0.86f, 0.93f, 1f);
        for (int i = 0; i < 14; i++)
        {
            Vector2 d = Random.insideUnitCircle * size * 0.35f;
            Vector3 dir = (Vector3.up * 2.2f + new Vector3(d.x, 0f, d.y).normalized).normalized;
            CombatVFX.Puff(at + new Vector3(d.x, 0.3f, d.y), dir, white);
        }
        CombatVFX.Ring(at + Vector3.up * 0.2f, white, size * 0.6f);
        GameAudio.Play("SFX/Ink/ink_splash_l", at, 1f, rising ? 0.42f : 0.36f, 0.05f, 0.7f, 500f);
    }

    // ---------------------------------------------------------------- 方向

    void Orient(Vector3 move, float dt)
    {
        if (move.sqrMagnitude < 1e-6f) return;
        Vector3 flat = new Vector3(move.x, 0f, move.z);
        float yaw = flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat).eulerAngles.y : lastYaw;
        if (dt > 0f)
        {
            // 往左轉（偏航角變小）→ 身體往左傾（繞前進方向正轉）
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            float target = Mathf.Clamp(-yawRate * 2.2f, -maxBank, maxBank);
            bank = Mathf.Lerp(bank, target, 1f - Mathf.Exp(-dt * 2f));
            if (hasLeft) leftBlend = Mathf.Clamp01(Mathf.Max(0f, -yawRate) / 18f) * 0.6f;
        }
        lastYaw = yaw;
        // 往下扎 / 往上衝的時候頭跟著朝下 / 朝上（最多 70 度）
        float pitch = Mathf.Atan2(move.y, Mathf.Max(0.001f, flat.magnitude)) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, -70f, 70f);
        transform.rotation = Quaternion.Euler(-pitch, yaw, 0f) * Quaternion.AngleAxis(bank, Vector3.forward);
    }

    static float Sq(float v) => v * v;

    static bool Crossed(float a, float b, float target)
    {
        const float Tau = Mathf.PI * 2f;
        float ka = Mathf.Floor((a - target) / Tau), kb = Mathf.Floor((b - target) / Tau);
        return kb > ka;
    }

    Vector3 PathPoint(float t)
    {
        // 橢圓再加一點起伏，不要繞得太工整
        float wobble = 1f + 0.1f * Mathf.Sin(t * 2f + 0.7f);
        return new Vector3(center.x + radii.x * wobble * Mathf.Cos(t),
                           seaY + altitude + altitudeWave * Mathf.Sin(t * 3f + 1.3f),
                           center.z + radii.y * wobble * Mathf.Sin(t));
    }

    // ---------------------------------------------------------------- 最後一戰

    /// <summary>飛向村子：從海上直直朝 focus（海灘）飛過來，在上空低低掠過、大吼一聲，之後繞著海灘盤旋</summary>
    public void BeginAssault(Vector3 focus)
    {
        StopAllCoroutines();
        StartCoroutine(AssaultIn(focus));
    }

    IEnumerator AssaultIn(Vector3 focus)
    {
        scripted = true;
        assault = true;
        Busy = false;
        Play(Anim.Fly);
        dive = Dive.None;
        diveOffset = 0f;
        if (renderers != null) foreach (var r in renderers) if (r != null) r.enabled = true;
        // 新的盤旋路線：海灘前面的海上，比較小、比較低
        Vector3 newCenter = new Vector3(focus.x, 0f, focus.z - 38f);
        Vector2 newRadii = new Vector2(52f, 30f);
        float newAltitude = Mathf.Max(18f, focus.y - seaY + 16f);

        // 1. 先飛到海灘正南方的遠處，對準村子
        Vector3 start = transform.position;
        Vector3 approach = new Vector3(focus.x + 10f, seaY + 24f, focus.z - 110f);
        Vector3 over = new Vector3(focus.x, focus.y + 14f, focus.z + 6f);
        yield return Fly(start, start + transform.forward * 40f, approach - Vector3.forward * 40f, approach, speed * 1.4f);
        // 2. 低低掠過海灘上空，掠過的時候吼一聲、鏡頭震
        bool roared = false;
        yield return Fly(approach, approach + Vector3.forward * 40f, over - Vector3.forward * 30f, over, speed * 1.5f, t =>
        {
            if (!roared && t > 0.75f)
            {
                roared = true;
                Roar(0.68f, 1f);
                ThirdPersonCamera.ShakeMain(0.6f, 1.6f);
            }
        });
        // 3. 往北拉高再繞回海上，接上新的盤旋路線
        center = newCenter;
        radii = newRadii;
        altitude = newAltitude;
        yield return Rejoin(over, Vector3.forward, Mathf.PI * 0.5f);
        scripted = false;
    }

    // ---------------------------------------------------------------- 下來地面打一輪

    [Header("地面攻擊（最後一戰）")]
    public float landDamage = 25f, landRadius = 7f;   // 傷害都還沒乘 DamageScale（Hurt）
    public float chaseSpeed = 9f, chaseTime = 3.5f, bodyDamage = 18f;
    public float tailDamage = 22f, tailReach = 3.4f;
    GameObject shadow;
    float hitCooldownUntil;
    Vector3 landPoint;

    /// <summary>正在下來打（落地、追、擺尾、起飛的途中）</summary>
    public bool Busy { get; private set; }

    /// <summary>下來地面打一輪：黑影 → 砸下來 → （追擊 → 擺尾）× 2 ~ 3 → 飛回天上</summary>
    public void GroundAttack(Transform target)
    {
        if (!assault || scripted || Busy || Dead || target == null) return;
        StartCoroutine(GroundRun(target));
    }

    IEnumerator GroundRun(Transform target)
    {
        scripted = true;
        Busy = true;
        Roar(0.85f, roarVolume * 0.9f);

        // 1. 飛到玩家正上方的高空，地上出現黑影，直直衝下來砸在黑影上
        landPoint = GroundAt(target.position);
        Vector3 from = transform.position;
        Vector3 dir = landPoint - from;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 1f ? dir.normalized : transform.forward;
        Vector3 high = landPoint - dir * 14f + Vector3.up * 34f;
        float d = Vector3.Distance(from, high);
        yield return Fly(from, from + transform.forward * d * 0.35f, high - dir * d * 0.3f + Vector3.up * 6f, high, speed * 1.7f);
        shadow = WarningRing.Show(landPoint, landRadius, 2.2f, new Color(0f, 0f, 0f, 0.45f), new Color(0.03f, 0.01f, 0.01f, 0.7f), true);
        Play(Anim.Fall, 0.3f, true);
        float bodyH = size * 0.16f;   // 落地時身體中心大概離地多高（之後照模型的外框貼地）
        Vector3 top = transform.position, bottom = landPoint + Vector3.up * bodyH;
        const float fall = 1.5f;
        for (float t = 0f; t < fall; t += Time.deltaTime)
        {
            float k = t / fall;
            k *= k;   // 越掉越快
            transform.position = Vector3.Lerp(top, bottom, k);
            float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            transform.rotation = Quaternion.Euler(Mathf.Lerp(55f, 0f, Mathf.Sqrt(t / fall)), yaw, 0f);   // 頭朝下衝，落地前擺平
            yield return null;
        }
        transform.position = bottom;
        Grounded = true;
        if (shadow != null) Destroy(shadow);
        Impact(landPoint, landRadius, landDamage, "被黑龍砸中了");
        Landed?.Invoke(landPoint, landRadius);
        Play(Anim.Roar, 0.15f, true);
        Roar(0.7f, 1f);
        yield return StayGrounded(2.2f);

        // 2、3 重複幾次
        yield return Rounds(target, Random.Range(2, 4));
        yield return TakeOff();
    }

    /// <summary>在地上追著玩家打 rounds 次：追 → 噴火或擺尾</summary>
    IEnumerator Rounds(Transform target, int rounds)
    {
        for (int r = 0; r < rounds; r++)
        {
            yield return Chase(target);
            // 玩家離頭比較遠就噴火，近了擺尾（各有一點機會換另一招）
            float far = target != null && boneHead != null ? Vector3.Distance(target.position, boneHead.position) : 0f;
            bool breath = far > 9f ? Random.value < 0.8f : Random.value < 0.25f;
            if (breath) yield return FireBreath(target);
            else yield return TailSweep();
        }
    }

    /// <summary>從地上飛回天上：怒吼一聲、拍翅膀往前上方飛，接回盤旋路線（地面攻擊打完、暈眩醒來）</summary>
    IEnumerator TakeOff()
    {
        Play(Anim.Roar, 0.2f, true);
        Roar(0.75f, 1f);
        yield return StayGrounded(1.8f);
        tailSwing = bodyTwist = 0f;
        Play(Anim.Fly, 0.25f);
        Grounded = false;
        flap = flapSpeed * 1.8f;
        Vector3 up0 = transform.position;
        Vector3 fwd = transform.forward;
        Vector3 up1 = up0 + fwd * 20f + Vector3.up * 30f;
        for (int i = 0; i < 8; i++) CombatVFX.Puff(landPoint + Random.insideUnitSphere * 5f, Vector3.up, new Color(0.72f, 0.66f, 0.55f));
        GameAudio.Play("SFX/Magic/wind_short", up0, 1f, 0.5f, 0.05f, 0.6f, 150f);
        lastPos = up0;
        yield return Fly(up0, up0 + Vector3.up * 14f, up1 - fwd * 8f, up1, speed * 1.1f);
        flap = flapSpeed;
        yield return Rejoin(up1, fwd, NearestTheta(up1));
        Busy = false;
        scripted = false;
    }

    // ---------------------------------------------------------------- 暈眩（長槍大招插中、釘槍亂拳定住）

    /// <summary>暈眩中：在天上就直直摔到地面，趴著不動（近戰打得到），時間到怒吼、飛回天上</summary>
    public bool Stunned { get; private set; }
    bool downed, stunLanded;
    float stunFor, stunUntil;

    /// <summary>
    /// 暈眩 seconds 秒（從落地那一刻算；PositiveInfinity = 等 EndStun）。最後一戰盤旋、下來打、起飛的途中都可以；
    /// 飛進來的開場、最後一擊的過場、死掉之後不行。已經在暈眩：時間取比較長的那個
    /// </summary>
    public void Stun(float seconds)
    {
        if (Dead || downed || Raging || !assault || (scripted && !Busy) || seconds <= 0f) return;
        if (Stunned)
        {
            stunFor = Mathf.Max(stunFor, seconds);
            if (stunLanded) stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
            return;
        }
        StopAllCoroutines();
        if (shadow != null) Destroy(shadow);
        if (flame != null) { flame.Stop(true, ParticleSystemStopBehavior.StopEmitting); flame = null; }
        tailSwing = bodyTwist = 0f;
        runRate = 1f;
        stunFor = seconds;
        StartCoroutine(StunRun());
    }

    /// <summary>沒有時間限制的暈眩（釘槍亂拳）放開：馬上醒過來</summary>
    public void EndStun()
    {
        if (!Stunned) return;
        stunFor = 0f;
        if (stunLanded) stunUntil = Time.time;
    }

    IEnumerator StunRun()
    {
        Stunned = true;
        stunLanded = false;
        scripted = true;
        Busy = true;
        Roar(1.05f, roarVolume * 0.8f);
        Vector3 ground = GroundAt(transform.position);
        if (!Grounded || transform.position.y - ground.y > size * 0.35f)
        {
            // 在天上：翅膀收起來，頭朝下直直摔到地面（往前滑一點）；底下是海就摔回岸上（玩家那邊）
            Grounded = false;
            Play(Anim.Fall, 0.15f, true);
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 from = transform.position;
            Vector3 land = GroundAt(from + fwd * 6f);
            if (land.y < seaY)
            {
                var hp = PlayerHealth.Find();
                if (hp != null)
                {
                    Vector3 away = from - hp.transform.position;
                    away.y = 0f;
                    land = GroundAt(hp.transform.position + (away.sqrMagnitude > 0.01f ? away.normalized : -fwd) * 10f);
                }
            }
            Vector3 bottom = land + Vector3.up * size * 0.16f;
            float fall = Mathf.Clamp((from.y - bottom.y) / 22f, 0.5f, 1.4f);
            float yaw = transform.eulerAngles.y;
            for (float t = 0f; t < fall; t += Time.deltaTime)
            {
                float k = t / fall;
                transform.position = Vector3.Lerp(from, bottom, k * k);   // 越掉越快
                transform.rotation = Quaternion.Euler(Mathf.Lerp(40f, 0f, Mathf.Sqrt(k)), yaw, 0f);
                yield return null;
            }
            transform.SetPositionAndRotation(bottom, Quaternion.Euler(0f, yaw, 0f));
            lastPos = bottom;
            landPoint = land;
            Grounded = true;
            Impact(land, landRadius, 0f, "");
            Landed?.Invoke(land, landRadius);
        }
        Grounded = true;
        Play(Anim.Idle, 0.2f);
        stunLanded = true;
        stunUntil = Time.time + stunFor;   // PositiveInfinity：等 EndStun
        float nextFx = 0f;
        while (Time.time < stunUntil)
        {
            StickToGround(Time.deltaTime);
            // 頭上繞著紅電、冒煙（跟一般敵人被長槍大招暈眩一樣）
            if (boneHead != null && Time.time >= nextFx)
            {
                nextFx = Time.time + 0.25f;
                Vector3 top = boneHead.position + Vector3.up * size * 0.06f;
                var o = Quaternion.Euler(0f, Time.time * 400f % 360f, 0f) * Vector3.forward * size * 0.04f;
                ElectricFx.Play(ElectricFx.Branch, top + o, 1.6f, new Color(1f, 0.2f, 0.15f), 34f, null, Vector3.Cross(Vector3.up, o).normalized);
                CombatVFX.Puff(top - o, Vector3.up, new Color(1f, 0.3f, 0.2f, 0.6f), true);
            }
            yield return null;
        }
        Stunned = false;
        yield return TakeOff();
    }

    /// <summary>在地上待著（seconds 秒）：身體貼著地面</summary>
    IEnumerator StayGrounded(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            StickToGround(Time.deltaTime);
            yield return null;
        }
    }

    /// <summary>追著玩家跑：轉向玩家、往前衝，頭或身體撞到玩家就撞飛；追到面前或時間到就停</summary>
    IEnumerator Chase(Transform target)
    {
        Play(Anim.Run, 0.25f);
        float v = 0f;
        for (float t = 0f; t < chaseTime; t += Time.deltaTime)
        {
            if (target == null) break;
            float dt = Time.deltaTime;
            // 起步慢慢加速；動畫的步伐照實際速度播（不會滑行）
            v = Mathf.MoveTowards(v, chaseSpeed, chaseSpeed * 1.6f * dt);
            runRate = runStrideSpeed > 0f ? Mathf.Clamp(v / runStrideSpeed, 0.25f, 2.2f) : v / chaseSpeed;
            Vector3 to = target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, Quaternion.LookRotation(to).eulerAngles.y, 110f * dt);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            // 不要追離海灘太遠
            Vector3 next = transform.position + transform.forward * v * dt;
            Vector3 off = next - landPoint;
            off.y = 0f;
            if (off.magnitude < 40f) transform.position = next;
            StickToGround(dt);
            if (boneHead != null && bonePelvis != null) TryHit(boneHead.position, bonePelvis.position, 3.2f * growth, bodyDamage, transform.forward * 10f + Vector3.up * 4f, "被黑龍撞飛了");
            if (boneHead != null)
            {
                Vector3 h = target.position - boneHead.position;
                h.y = 0f;
                if (h.magnitude < 4.5f) break;
            }
            if (Random.value < dt * 6f) CombatVFX.Puff(transform.position - transform.forward * size * 0.15f + Vector3.down * size * 0.12f, Vector3.up, new Color(0.72f, 0.66f, 0.55f));
            yield return null;
        }
        // 煞車：腳步跟著慢下來
        for (float t = 0f; t < 0.5f && v > 0.1f; t += Time.deltaTime)
        {
            v = Mathf.MoveTowards(v, 0f, chaseSpeed * 2.5f * Time.deltaTime);
            runRate = runStrideSpeed > 0f ? Mathf.Clamp(v / runStrideSpeed, 0.25f, 2.2f) : v / chaseSpeed;
            transform.position += transform.forward * v * Time.deltaTime;
            StickToGround(Time.deltaTime);
            yield return null;
        }
        runRate = 1f;
        Play(Anim.Idle, 0.3f);
    }

    [Header("噴火")]
    public float breathDamage = 9f, breathLength = 26f, breathAngle = 20f, breathTime = 2.4f;   // 噴得更遠：17 → 26 m（火的特效一起拉長）
    /// <summary>MagicVFX.Flame 原本的火大約噴到這麼遠（m）：breathLength 比它長多少，火的特效就拉長多少</summary>
    const float FlameBaseReach = 17f;

    /// <summary>噴火：轉向玩家、張嘴蓄力（嘴邊冒火星），一道火往前噴，火裡的玩家一直被燒；村民被火掃到也會被推開</summary>
    IEnumerator FireBreath(Transform target)
    {
        Play(Anim.Idle, 0.25f);
        // 轉向玩家（慢慢轉）
        for (float t = 0f; t < 0.9f && target != null; t += Time.deltaTime)
        {
            Vector3 to = target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, Quaternion.LookRotation(to).eulerAngles.y, 70f * Time.deltaTime), 0f);
            StickToGround(Time.deltaTime);
            yield return null;
        }
        Play(Anim.Roar, 0.2f, true);
        GameAudio.Play("SFX/dragon_roar", transform.position, roarVolume * 0.7f, 0.95f, 0.05f, 0.7f, 150f);
        // 蓄力：嘴邊冒火星
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            if (boneHead != null && Random.value < Time.deltaTime * 14f) CombatVFX.Puff(boneHead.position + transform.forward * 1.2f, transform.forward, new Color(1f, 0.55f, 0.15f), true);
            StickToGround(Time.deltaTime);
            yield return null;
        }
        var holder = new GameObject("DragonFlameMouth").transform;
        holder.SetParent(transform, false);
        flame = MagicVFX.Flame(holder, breathLength / FlameBaseReach);
        flame.transform.localRotation = Quaternion.identity;   // 跟著嘴的方向（不設的話火永遠往世界的 +Z 噴）
        var roar = GameAudio.Play("SFX/Magic/wind_short", transform.position, 1f, 0.35f, 0.02f, 0.6f, 150f);
        float tick = 0f;
        for (float t = 0f; t < breathTime; t += Time.deltaTime)
        {
            // 嘴的位置、往玩家那邊慢慢掃
            Vector3 mouth = boneHead != null ? boneHead.position + transform.forward * size * 0.05f : transform.position + transform.forward * size * 0.3f;
            Vector3 dir = transform.forward;
            if (target != null)
            {
                Vector3 want = (target.position + Vector3.up * 0.5f - mouth).normalized;
                dir = Vector3.Slerp(transform.forward - Vector3.up * 0.25f, want, 0.6f).normalized;
            }
            holder.SetPositionAndRotation(mouth, Quaternion.LookRotation(dir));
            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick = 0.3f;
                if (Random.value < 0.5f) GameAudio.Play("SFX/Magic/wind_short", mouth, 0.6f, 0.3f, 0.1f, 0.6f, 120f);
                var hp = PlayerHealth.Find();
                if (hp != null && !hp.IsDead)
                {
                    Vector3 d = hp.transform.position + Vector3.up - mouth;
                    if (d.magnitude < breathLength && Vector3.Angle(dir, d) < breathAngle)
                        hp.TakeDamage(Hurt(breathDamage), dir * 2f, true, "被黑龍的火燒倒了", false);
                }
                // 火裡的村民也被推開（跟尾巴一樣的事件，從嘴到火的盡頭）
                TailSwept?.Invoke(mouth, mouth + dir * breathLength * 0.8f, 2.5f, dir * 6f + Vector3.up * 3f, -sweepId - 1000);
                // 地上燒起來
                if (Physics.Raycast(mouth, dir, out var hit, breathLength, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<VillageBlackDragon>() == null
                    && !ArrowPassThrough.On(hit.collider))   // 岸邊的隱形牆上不要冒火
                    CombatVFX.Puff(hit.point + Vector3.up * 0.2f, Vector3.up, new Color(1f, 0.45f, 0.1f), true);
            }
            StickToGround(Time.deltaTime);
            yield return null;
        }
        if (flame != null) { flame.Stop(true, ParticleSystemStopBehavior.StopEmitting); Destroy(holder.gameObject, 1.5f); flame = null; }
        Play(Anim.Idle, 0.4f);
        yield return StayGrounded(1.6f);
    }

    /// <summary>
    /// 擺尾（只動尾巴，身體幾乎不動）：尾巴慢慢往一邊捲起來、壓低身子低吼（前搖，玩家看得出來要掃了），
    /// 停一下，再整條甩過去、甩回來（尾巴掃到的被打飛），最後收回來，在地上喘一陣子
    /// </summary>
    IEnumerator TailSweep()
    {
        Play(Anim.Idle, 0.25f);
        float side = Random.value < 0.5f ? 1f : -1f;
        GameAudio.Play("SFX/dragon_roar", transform.position, roarVolume * 0.45f, 1.15f, 0.05f, 0.7f, 120f);
        yield return TailTo(115f * side, 1.5f, false, -10f * side);  // 前搖：尾巴慢慢捲到一邊
        yield return StayGrounded(0.4f);                            // 蓄力停頓
        GameAudio.Play("SFX/Magic/wind_short", transform.position, 1f, 0.45f, 0.05f, 0.6f, 120f);
        sweepId++;
        yield return TailTo(-150f * side, 0.55f, true, 8f * side);   // 掃過去
        yield return StayGrounded(0.3f);
        GameAudio.Play("SFX/Magic/wind_short", transform.position, 1f, 0.5f, 0.05f, 0.6f, 120f);
        sweepId++;
        yield return TailTo(125f * side, 0.6f, true, -8f * side);   // 掃回來
        yield return TailTo(0f, 0.8f, false, 0f);                   // 收回來
        yield return StayGrounded(2.6f);                            // 停在地上（破綻）
    }

    /// <summary>尾巴擺到 degrees（左右，0 = 原本的位置），seconds 秒；body = 身體跟著微微扭幾度；sweep = 掃到的玩家被打飛</summary>
    IEnumerator TailTo(float degrees, float seconds, bool sweep, float body)
    {
        float from = tailSwing, bodyFrom = bodyTwist;
        bool hit = false;
        Vector3 lastTip = boneTailTip != null ? boneTailTip.position : transform.position;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            tailSwing = Mathf.Lerp(from, degrees, k);
            bodyTwist = Mathf.Lerp(bodyFrom, body, k);
            StickToGround(Time.deltaTime);
            if (sweep && !hit && tailChain.Count > 1)
            {
                Vector3 tipVel = boneTailTip != null ? boneTailTip.position - lastTip : Vector3.zero;
                tipVel.y = 0f;
                Vector3 knock = (tipVel.sqrMagnitude > 1e-4f ? tipVel.normalized : transform.right) * 11f + Vector3.up * 5f;
                // 沿著整條尾巴（每隔幾節一段）判定；村民也一起判定（FinalGathering 擊飛他們）
                for (int i = 0; i + 3 < tailChain.Count; i += 3)
                {
                    if (!hit) hit = TryHit(tailChain[i].position, tailChain[i + 3].position, tailReach * growth, tailDamage, knock, "被黑龍的尾巴掃飛了");
                    TailSwept?.Invoke(tailChain[i].position, tailChain[i + 3].position, tailReach * growth, knock, sweepId);
                }
                if (boneTailTip != null && Random.value < 0.35f)
                    CombatVFX.Puff(new Vector3(boneTailTip.position.x, landPoint.y + 0.3f, boneTailTip.position.z), Vector3.up, new Color(0.72f, 0.66f, 0.55f));
            }
            if (boneTailTip != null) lastTip = boneTailTip.position;
            yield return null;
        }
        tailSwing = degrees;
        bodyTwist = body;
    }

    // 尾巴往左右甩的角度（整條加起來）、身體跟著扭的角度：動畫擺完之後在 LateUpdate 疊上去
    float tailSwing, bodyTwist;
    readonly System.Collections.Generic.List<Transform> tailChain = new System.Collections.Generic.List<Transform>();

    // 疊在動畫上的彎曲：記下彎之前、之後的角度。動畫那一幀沒有更新（遊戲暫停、頓幀）時先還原再彎，不會越疊越多
    readonly System.Collections.Generic.List<(Transform bone, Quaternion before, Quaternion after)> bends
        = new System.Collections.Generic.List<(Transform, Quaternion, Quaternion)>();

    /// <summary>骨頭繞世界的 axis 多轉 degrees 度（疊在動畫的姿勢上）</summary>
    void Bend(Transform bone, float degrees, Vector3 axis)
    {
        Quaternion before = bone.localRotation;
        bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        bends.Add((bone, before, bone.localRotation));
    }

    void UndoBends()
    {
        for (int i = bends.Count - 1; i >= 0; i--)
        {
            var (bone, before, after) = bends[i];
            if (bone != null && bone.localRotation.Equals(after)) bone.localRotation = before;   // 動畫已經寫過新的姿勢就不用還原
        }
        bends.Clear();
    }

    void LateUpdate()
    {
        UndoBends();
        if (Raging) { RagePose(); return; }
        if (Mathf.Abs(bodyTwist) > 0.01f && boneChest != null)
            Bend(boneChest, bodyTwist, Vector3.up);
        if (Mathf.Abs(tailSwing) < 0.01f || tailChain.Count == 0) return;
        // 每一節都繞著世界的上方轉一點，從尾巴根到尾巴尖累加起來 = 整條往一邊捲；越到尾巴尖轉得越多（像鞭子）
        int n = tailChain.Count;
        float sum = n * (n + 1) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            float share = (i + 1) / sum;
            Bend(tailChain[i], tailSwing * share, Vector3.up);
        }
    }

    // ---------------------------------------------------------------- 倒下

    void OnDied()
    {
        if (Dead) return;
        Dead = true;
        Stunned = false;
        StopAllCoroutines();
        EndRage();
        if (shadow != null) Destroy(shadow);
        StartCoroutine(DieRun());
    }

    IEnumerator DieRun()
    {
        tailSwing = bodyTwist = 0f;
        scripted = true;
        Busy = true;
        Health.ShowBar = false;
        Roar(0.55f, 1f);
        ThirdPersonCamera.ShakeMain(0.6f, 1.5f);
        Vector3 ground = GroundAt(transform.position);
        if (!Grounded || transform.position.y - ground.y > size * 0.35f)
        {
            // 在天上：一路摔下來（往前滑一段），砸在地上
            Play(Anim.Fall, 0.2f, true);
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 from = transform.position;
            Vector3 land = GroundAt(from + fwd * 25f);
            // 掉進海裡的話落點拉回岸上
            if (land.y < seaY) land = GroundAt(from - fwd * 10f);
            Vector3 to = land + Vector3.up * size * 0.12f;
            float d = Vector3.Distance(from, to);
            lastPos = from;
            yield return Fly(from, from + fwd * d * 0.4f, to + Vector3.up * d * 0.25f, to, Mathf.Max(speed, d / 2.2f));
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Impact(land, landRadius, 0f, "");
            Play(Anim.DeathFall, 0.1f, true);
        }
        else Play(Anim.Death, 0.2f, true);
        Grounded = true;
        if (flame != null) { flame.Stop(true, ParticleSystemStopBehavior.StopEmitting); flame = null; }
        // 倒在地上（動畫播到最後一格停住）：用模型現在的樣子找最低的那一點，貼著沙灘（不是骨頭估的厚度）
        for (float t = 0f; t < 10f; t += 0.1f)
        {
            StickCorpse(t < 1.5f ? 0.5f : 1f);
            yield return new WaitForSeconds(0.1f);
        }
        foreach (var c in hitBoxes) c.enabled = false;
        Busy = false;
        // 之後每隔一陣子再貼一次地（屍體不會飄起來或陷進去）
        while (true)
        {
            StickCorpse(1f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------------------------------------------------------------- 最後一擊之前：倒在地上動不了

    /// <summary>血快沒了：停下所有動作，放到 at（面向 face），趴在地上喘（最後一擊的過場用）</summary>
    public void Downed(Vector3 at, Vector3 face)
    {
        if (Dead) return;
        StopAllCoroutines();
        downed = true;
        Stunned = false;
        EndRage();
        if (shadow != null) Destroy(shadow);
        if (flame != null) { flame.Stop(true, ParticleSystemStopBehavior.StopEmitting); flame = null; }
        tailSwing = bodyTwist = 0f;
        scripted = true;
        Busy = true;
        Grounded = true;
        runRate = 1f;
        face.y = 0f;
        transform.SetPositionAndRotation(at + Vector3.up * size * 0.15f, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward));
        lastPos = transform.position;
        Play(Anim.Idle, 0.1f);
        StartCoroutine(DownedRun());
    }

    IEnumerator DownedRun()
    {
        while (!Dead)
        {
            StickCorpse(0.6f);
            yield return new WaitForSeconds(0.1f);
        }
    }

    Mesh bakeMesh;
    readonly System.Collections.Generic.List<Vector3> bakeVerts = new System.Collections.Generic.List<Vector3>();

    /// <summary>
    /// 趴著、倒下的時候貼地：把蒙皮網格照現在的姿勢烤出來，找離地面最近的那些點（肚子、下巴、翅膀），
    /// 讓最低的一點剛好碰到地面。地面用地形的高度（旁邊的樹、雜物頂端不算地面），k = 這次要修正多少（0~1）
    /// </summary>
    void StickCorpse(float k)
    {
        float lowest = float.MaxValue;
        bool any = false;
        if (bakeMesh == null) bakeMesh = new Mesh();
        foreach (var r in renderers)
        {
            if (!(r is SkinnedMeshRenderer smr) || !smr.enabled || smr.sharedMesh == null) continue;
            smr.BakeMesh(bakeMesh, true);
            bakeMesh.GetVertices(bakeVerts);
            int step = Mathf.Max(1, bakeVerts.Count / 2500);
            var tr = smr.transform;
            Vector3 pos = tr.position;
            Quaternion rot = tr.rotation;
            for (int i = 0; i < bakeVerts.Count; i += step)
            {
                Vector3 w = pos + rot * bakeVerts[i];
                float clear = w.y - FloorAt(w);
                if (clear < lowest) lowest = clear;
                any = true;
            }
        }
        if (!any) { StickToGround(k); return; }
        transform.position += Vector3.down * (lowest - 0.03f) * Mathf.Clamp01(k);
    }

    /// <summary>地面高度：地形；地形上面低矮的東西（石頭、木板）也算，太高的（樹、屋頂、柵欄）不算</summary>
    static float FloorAt(Vector3 at)
    {
        var terrain = Terrain.activeTerrain;
        if (terrain == null) return GroundAt(at).y;
        Vector3 tp = terrain.transform.position, size = terrain.terrainData.size;
        if (at.x < tp.x || at.z < tp.z || at.x > tp.x + size.x || at.z > tp.z + size.z) return GroundAt(at).y;
        return terrain.SampleHeight(at) + tp.y;
    }

    /// <summary>身體貼著地面：模型外框的最低點對齊腳下的地面</summary>
    void StickToGround(float dt)
    {
        // 腳掌、腳趾直接貼地；身體（骨盆、背、頭、尾巴）留一點厚度——站著時是腳最低、倒下時是身體最低
        float lift = float.MinValue;
        float footPad = size * 0.012f, bodyPad = size * 0.055f;
        foreach (var f in feet)
        {
            if (f == null) continue;
            float g = GroundAt(f.position).y;
            lift = Mathf.Max(lift, g + footPad - f.position.y);
        }
        foreach (var b in bodyBones)
        {
            if (b == null) continue;
            float g = GroundAt(b.position).y;
            lift = Mathf.Max(lift, g + bodyPad - b.position.y);
        }
        if (lift == float.MinValue)
        {
            if (renderers == null || renderers.Length == 0) return;
            float minY = float.MaxValue;
            foreach (var r in renderers) if (r != null && r.enabled) minY = Mathf.Min(minY, r.bounds.min.y);
            if (minY == float.MaxValue) return;
            lift = GroundAt(transform.position).y - minY;
        }
        // 最低的那一點剛好碰到地面（往上推或往下放）
        transform.position += Vector3.up * lift * Mathf.Clamp01(dt * 12f);
    }

    /// <summary>玩家在 a-b 這一段（骨頭連線）reach 公尺內：打中（有冷卻）。回傳有沒有打中</summary>
    bool TryHit(Vector3 a, Vector3 b, float reach, float damage, Vector3 knock, string reason)
    {
        if (Time.time < hitCooldownUntil) return false;
        var hp = PlayerHealth.Find();
        if (hp == null || hp.IsDead) return false;
        Vector3 p = hp.transform.position + Vector3.up * 0.9f;
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        Vector3 c = a + ab * t;
        Vector3 d = p - c;
        // 高度放寬一點（龍很大，骨頭在身體裡面）
        d.y *= 0.5f;
        if (d.magnitude > reach) return false;
        hitCooldownUntil = Time.time + 1.2f;
        hp.TakeDamage(Hurt(damage), knock, false, reason);
        ThirdPersonCamera.ShakeMain(0.5f, 0.6f);
        return true;
    }

    /// <summary>落地那一下：塵土、震動，範圍內的玩家被震飛</summary>
    void Impact(Vector3 at, float radius, float damage, string reason)
    {
        ThirdPersonCamera.ShakeMain(0.9f, 1.2f);
        CombatVFX.Ring(at + Vector3.up * 0.2f, new Color(0.75f, 0.68f, 0.55f), radius * 1.3f);
        for (int i = 0; i < 14; i++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            CombatVFX.Puff(at + new Vector3(r.x, 0.3f, r.y), (Vector3.up * 2f + new Vector3(r.x, 0f, r.y).normalized).normalized, new Color(0.72f, 0.66f, 0.55f));
        }
        GameAudio.Play("SFX/roar_rock_crumble", at, 1f, 0.6f, 0.05f, 0.7f, 200f);
        GameAudio.Play("SFX/rock_hit", at, 1f, 0.5f, 0.05f, 0.7f, 200f);
        var hp = PlayerHealth.Find();
        if (hp == null || hp.IsDead || damage <= 0f) return;
        Vector3 d = hp.transform.position - at;
        d.y = 0f;
        if (d.magnitude > radius) return;
        Vector3 away = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.back;
        hp.TakeDamage(Hurt(damage), away * 10f + Vector3.up * 6f, false, reason);
        hitCooldownUntil = Time.time + 1.2f;
    }

    static Vector3 GroundAt(Vector3 at)
    {
        float best = float.MaxValue;
        Vector3 found = at;
        foreach (var h in Physics.RaycastAll(new Vector3(at.x, at.y + 40f, at.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.normal.y < 0.5f || h.distance >= best) continue;
            if (h.collider.GetComponentInParent<PlayerHealth>() != null || h.collider.GetComponentInParent<MerchantNPC>() != null
                || h.collider.GetComponentInParent<ZombieFisherman>() != null || h.collider.GetComponentInParent<VillageBlackDragon>() != null) continue;
            best = h.distance;
            found = h.point;
        }
        return found;
    }

    /// <summary>最後一戰結束：飛回原本的海上，照常盤旋、潛水</summary>
    public void EndAssault()
    {
        if (Dead) return;
        StopAllCoroutines();
        EndRage();
        ClearAction();
        Enraged = false;
        Grounded = false;
        Stunned = false;
        tailSwing = bodyTwist = 0f;
        StartCoroutine(AssaultOut());
    }

    IEnumerator AssaultOut()
    {
        scripted = true;
        Busy = false;
        if (shadow != null) Destroy(shadow);
        Play(Anim.Fly, 0.3f);
        flap = flapSpeed;
        lastPos = transform.position;
        Roar(0.66f, 1f);
        center = homeCenter;
        radii = homeRadii;
        altitude = homeAltitude;
        Vector3 from = transform.position;
        Vector3 dir = transform.forward;
        dir.y = 0f;
        yield return Rejoin(from, dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back, Mathf.PI * 1.5f);
        assault = false;
        nextDiveAt = Time.time + 20f;
        scripted = false;
    }

    /// <summary>從 from（往 dir 飛）接回目前的盤旋路線（θ = joinTheta 那一點，方向跟路線一樣）</summary>
    IEnumerator Rejoin(Vector3 from, Vector3 dir, float joinTheta)
    {
        theta = joinTheta;
        Vector3 end = PathPoint(theta);
        Vector3 tangent = (PathPoint(theta + 0.02f) - end).normalized;
        float d = Vector3.Distance(from, end);
        yield return Fly(from, from + dir * d * 0.4f, end - tangent * d * 0.4f, end, speed * 1.2f, null);
        lastPos = transform.position;
    }

    float NearestTheta(Vector3 p)
    {
        float t = Mathf.Atan2((p.z - center.z) / Mathf.Max(1f, radii.y), (p.x - center.x) / Mathf.Max(1f, radii.x));
        return t + 0.35f;   // 往前一點接上，不要急轉彎
    }

    /// <summary>沿著三次貝茲曲線飛（等速）：onT 收到曲線上的進度 0 ~ 1</summary>
    IEnumerator Fly(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float sp, System.Action<float> onT = null)
    {
        float t = 0f;
        while (t < 1f)
        {
            float dt = Time.deltaTime;
            Vector3 deriv = 3f * (1f - t) * (1f - t) * (p1 - p0) + 6f * (1f - t) * t * (p2 - p1) + 3f * t * t * (p3 - p2);
            t = Mathf.Min(1f, t + sp * dt / Mathf.Max(1f, deriv.magnitude));
            float u = 1f - t;
            Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
            transform.position = p;
            Orient(p - lastPos, dt);
            lastPos = p;
            SplashCheck();
            onT?.Invoke(t);
            yield return null;
        }
    }

    void OnDestroy()
    {
        if (Raging) CombatVFX.UnscaledTime = false;
        if (Instance == this) Instance = null;
        if (graph.IsValid()) graph.Destroy();
    }
}

/// <summary>地上的紅色警示圈（龍要俯衝的位置）：一圈慢慢縮小的紅環 + 淡淡的紅色圓面，seconds 秒後消失</summary>
public sealed class WarningRing : MonoBehaviour
{
    static Mesh disc;
    readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
    void OnDestroy() { foreach (var m in materials) if (m != null) Destroy(m); }
    float radius, life, born;
    Transform inner;

    Color fillColor = new Color(1f, 0.1f, 0.05f, 0.22f), pulseColor = new Color(1f, 0.2f, 0.1f, 0.35f);
    bool grow;
    Transform fill;

    public static GameObject Show(Vector3 at, float radius, float seconds) =>
        Show(at, radius, seconds, new Color(1f, 0.1f, 0.05f, 0.22f), new Color(1f, 0.2f, 0.1f, 0.35f), false);

    /// <summary>grow = 整塊從小慢慢變大（龍從天上掉下來的影子）；否則外圈固定、裡面那圈往內縮</summary>
    public static GameObject Show(Vector3 at, float radius, float seconds, Color fillColor, Color pulseColor, bool grow)
    {
        var go = new GameObject("WarningRing");
        // 貼著地面的坡度放（沙灘是斜的，平放的話有一半會埋進沙裡）
        // （往下找地面時略過玩家、殭屍、村民：站在圈裡的人會把圓片帶歪）
        Vector3 n = Vector3.up;
        float best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(at + Vector3.up * 3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.GetComponentInParent<PlayerHealth>() != null || h.collider.GetComponentInParent<ZombieFisherman>() != null
                || h.collider.GetComponentInParent<MerchantNPC>() != null || h.collider.GetComponentInParent<VillageBlackDragon>() != null) continue;
            best = h.distance;
            n = h.normal;
            at = h.point;
        }
        go.transform.SetPositionAndRotation(at + n * 0.12f, Quaternion.FromToRotation(Vector3.up, n));
        var w = go.AddComponent<WarningRing>();
        w.radius = radius;
        w.life = seconds;
        w.born = Time.time;
        w.fillColor = fillColor;
        w.pulseColor = pulseColor;
        w.grow = grow;
        w.Build();
        Destroy(go, seconds);
        return go;
    }

    void Build()
    {
        if (disc == null) disc = MakeDisc(48);
        fill = Piece("Fill", fillColor);
        fill.localScale = Vector3.one * radius;
        inner = Piece("Pulse", pulseColor);
    }

    Transform Piece(string name, Color c)
    {
        var t = new GameObject(name).transform;
        t.SetParent(transform, false);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = disc;
        var r = t.gameObject.AddComponent<MeshRenderer>();
        // Sprites/Default：本來就是透明、不寫深度、兩面都畫（URP 的 Unlit 在程式裡改成透明不一定生效）
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(shader) { color = c, renderQueue = 3001 };
        r.sharedMaterial = m;
        materials.Add(m);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }

    void Update()
    {
        // 裡面那一圈從外往內縮（越縮越快），提醒還剩多少時間
        float k = Mathf.Clamp01((Time.time - born) / Mathf.Max(0.1f, life));
        if (grow)
        {
            // 影子：越來越大、越來越黑（裡面那塊比較深）
            if (fill != null) fill.localScale = Vector3.one * radius * Mathf.Lerp(0.25f, 1f, k);
            if (inner != null) inner.localScale = Vector3.one * radius * Mathf.Lerp(0.1f, 0.65f, k * k);
            return;
        }
        if (inner != null) inner.localScale = Vector3.one * radius * Mathf.Max(0.05f, k);
    }

    static Mesh MakeDisc(int n)
    {
        var m = new Mesh { name = "WarningDisc" };
        var v = new Vector3[n + 1];
        var tri = new int[n * 3];
        v[0] = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            tri[i * 3] = 0;
            tri[i * 3 + 1] = (i + 1) % n + 1;
            tri[i * 3 + 2] = i + 1;
        }
        m.vertices = v;
        m.triangles = tri;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
