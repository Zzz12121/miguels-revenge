using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 打完第 3 輪之後：跟道士切磋過的五個人（老漁夫、女鐵匠、藥師、女書生、僧侶）都找過一遍（BossRematch.VillageLines 記下
/// final.met.名字），大家約好在海邊集合（村子裡沒有河，海灘就是殭屍上岸的地方）。BossRematchScene.SetupVillage 裝上。
///
/// 集合：海灘上立著道人的那幅畫，畫面上方一行「到海邊沙灘集合」；走到畫前面就開始播：
///   1. 米格爾走在最前面，停下來望著天空裡盤旋的黑龍
///   2. 五個人一個接一個從後面走過來，站到米格爾兩旁，各說一句要結束這場長年的爭鬥
///   3. 排好之後，畫上的墨暈開，玄清道人從畫裡走出來
///   4. 黑龍朝村子飛過來、在海灘上空低低掠過怒吼（VillageBlackDragon.BeginAssault），開始下雨（VillageStorm）
///   5. 淺水裡冒出殭屍漁夫（ZombieFisherman），一波一波上岸——開打
/// 戰鬥：打倒黑龍就贏（血量跟道士差不多，畫面上方有血條）。黑龍隔一陣子下來地面打一輪
/// （玩家腳下出現黑影、龍砸下來停在地上，追擊、擺尾來回掃重複 2 ~ 3 次，再飛回天上，VillageBlackDragon.GroundAttack）；
/// 停在地上時近戰砍得到，飛在天上只有弓箭射得到。殭屍一批一批從海裡爬上來（場上少於 3 隻就再來 3 ~ 4 隻，越來越硬）。
///   女書生、僧侶、老漁夫在地上跟殭屍纏鬥（跑過去打，殭屍也會去打他們）；
///   道人、藥師用法術打天上的黑龍（藥師在玩家血少時改替玩家補血），女鐵匠拉弓射黑龍。
///   黑龍剩不到 10%：殭屍全部沉回海裡、不再出現，大家一起打黑龍（龍在地上就衝過去砍，在天上就丟遠程招式）。
/// 倒下了：殭屍沉回海裡、龍飛回海上、雨停，大家回去做自己的事；畫還立在海灘上，再走過去就再來一次（短版開場）。
/// 打贏了：黑龍倒在海灘上，雨慢慢停了（final.beach，跟著存檔；之後村子裡不再有黑龍）。
/// 沒有匯入黑龍的模型時：照舊打三波殭屍（4 / 6 / 8 隻）就算贏。
/// </summary>
public sealed class FinalGathering : MonoBehaviour
{
    public static readonly string[] Partners = { "老漁夫", "女鐵匠", "藥師", "女書生", "僧侶" };
    public const string GatheredFlag = "final.gathered", WonFlag = "final.beach", ToldFlag = "final.allmet.told";
    public static string MetFlag(string name) => "final.met." + name;
    public static bool AllMet { get { foreach (var p in Partners) if (!StoryProgress.Has(MetFlag(p))) return false; return true; } }
    public static bool Won => StoryProgress.Has(WonFlag);
    public static bool Running { get; private set; }
    /// <summary>正在跟黑龍 / 屍潮打（開打 → 龍倒下或屍潮退走；最後一擊的過場也算）：WafuBattleMusic 這段時間播龍戰的曲子</summary>
    public static bool Fighting => current != null && current.battle;
    /// <summary>黑龍終戰正在播動畫（開場、暴怒、最後一擊）：HUD 都藏起來</summary>
    public static bool Cinematic => current != null && current.inCutscene;
    static FinalGathering current;

    static readonly int[] Waves = { 4, 6, 8 };
    /// <summary>黑龍的血量：原本跟道場的道士一樣（15000），2026-12 改成六成（9000），後來 ×1.2 兩次（12960），10500，現在 8400，最後照打完幾輪加成</summary>
    const float DragonBaseHealth = 8400f;
    /// <summary>
    /// 黑龍剩兩成血時回彈一次：整個畫面暫停，只有牠在動——前腳抬起來重重砸到地上，
    /// 把沙裡的殭屍震出來、一隻一隻咬起來吞掉，接著噴火，
    /// 邊噴邊變大到 1.2 倍，血條跟著補回最大血量的三成（動作在 VillageBlackDragon.BeginRage）。之後傷害再 ×1.2。
    /// 補完停一下才打得到（回彈的這段時間打不到）。一場只有一次，倒下重來會再有
    /// </summary>
    const float ReboundAt = 0.2f, ReboundAmount = 0.3f, ReboundStall = 0.7f;
    bool roarFreeze;
    CleanShot cleanShot;
    bool reboundDone, rebounding;
    /// <summary>黑龍剩這麼多血以下（一半）：殭屍退走、不再上岸，大家全力打龍</summary>
    const float FinalPhaseRatio = 0.5f;
    bool finalPhase;
    const float TriggerRadius = 6f;
    static readonly Color BannerColor = new Color(0.75f, 0.85f, 1f);

    Vector3 gather, sea = Vector3.back, east = Vector3.right;
    Transform painting;
    readonly List<Ally> allies = new List<Ally>();
    Ally taoist;
    PlayerHealth player;
    ThirdPersonController motor;
    VillageBlackDragon dragon;
    bool battle, aborted, inCutscene, locked;
    float nextSwoop;

    // 鏡頭、畫面
    CinemachineCamera vcam;
    System.Func<(Vector3 pos, Vector3 look)> shot;
    float black, blackTarget;
    bool vcamSnap;
    bool letterbox;

    sealed class Ally
    {
        public string name;
        public Transform t;
        public MerchantNPC npc;
        public NpcRoutine routine;
        public Animator anim;   // 道人
        public Vector3 slot, homePos;
        public Quaternion homeRot;
        public float cooldown;
        public Color color;
        public float damage, interval;
        public bool healer;
        public Role role;
        /// <summary>在地上纏鬥的人：正在打哪一隻殭屍、站在目標的哪個方向（幾個人圍著打，不會疊在一起）</summary>
        public ZombieFisherman foe;
        public float aroundAngle;
        /// <summary>出招的動作（AllyMoves）、女書生的連招第幾下</summary>
        public AllyMoves moves;
        public int combo;
        /// <summary>武僧的輕功：從哪裡跳到哪裡、跳了多久、多高</summary>
        public bool leaping;
        public Vector3 leapFrom, leapTo;
        public float leapT, leapDur, leapH;
        /// <summary>被龍尾 / 龍火 / 落地震飛：飛出去、躺一下、爬起來</summary>
        public bool knocked, airborne;
        public Vector3 knockVel, knockFace;
        public float knockT;
        public int lastSweep = int.MinValue;
    }

    /// <summary>Melee = 在地上跟殭屍纏鬥；Magic = 用法術打黑龍；Bow = 拉弓射黑龍</summary>
    enum Role { Melee, Magic, Bow }

    // ---------------------------------------------------------------- 裝上

    /// <summary>村子裡：打完第 3 輪、還沒打贏海邊這一戰才裝</summary>
    public static void Install()
    {
        if (!BossRematch.ReadyForFinal || Won || FindAnyObjectByType<FinalGathering>() != null) return;
        new GameObject("FinalGathering").AddComponent<FinalGathering>();
    }

    /// <summary>關卡模式的「黑龍終戰」：劇情進度直接設成打完第 3 輪、五個人都答應了（短版開場，走到畫前面就開打）</summary>
    public static void PrepareStage()
    {
        var p = StoryProgress.Current;
        p.cycles = p.elderWins = p.centipedeWins = BossRematch.FinalCycles;
        p.cycleStep = 0;
        p.centipedeDefeated = true;
        foreach (var name in Partners) StoryProgress.Set(MetFlag(name));
        StoryProgress.Set(ToldFlag);
        StoryProgress.Set(GatheredFlag);
    }

    /// <summary>關卡模式：從海灘邊開始（離畫 11 m，還不會馬上開打），倒下也從這裡重來</summary>
    IEnumerator EnterStage()
    {
        Vector3 feet = Ground(gather - sea * 11f);
        PlacePlayer(feet, sea);
        var spot = new GameObject("Dragon stage start").transform;
        spot.SetParent(transform, false);
        spot.SetPositionAndRotation(player.transform.position, player.transform.rotation);
        player.respawnPoint = spot;
        while (GameManager.Instance != null && GameManager.Instance.IsLoading) yield return null;
        // 載入完可能又被放回別的地方
        if (player == null || Running) yield break;
        player.respawnPoint = spot;
        if (Vector3.Distance(player.transform.position, spot.position) > 3f) Residence.MovePlayer(player, spot);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Running = false; current = null; }

    void Start()
    {
        player = PlayerHealth.Find();
        gather = PickGather();
        east = Vector3.Cross(Vector3.up, sea);
        if (AllMet) BuildPainting();
        ShrineTrial.Override = Quest;
        // 最後一戰有自己的結尾（勝利對話、討伐黑龍的大標題）：不要跳「Congratulations!!」把過場停住
        VictoryCongratulations.Skip = SkipCongratulations;
        if (SaveSystem.IsStageMode && player != null) StartCoroutine(EnterStage());
    }

    bool SkipCongratulations(BossHealth h) =>
        Running || (h != null && ((dragon != null && h == dragon.Health) || (VillageBlackDragon.Instance != null && h == VillageBlackDragon.Instance.Health)));

    /// <summary>左上的任務框（取代祠堂的試煉那一格）：先找齊五個人，再到海邊集合</summary>
    ShrineTrial.Quest Quest()
    {
        if (Running || Won || this == null || !isActiveAndEnabled) return null;
        if (!AllMet)
        {
            var done = new bool[Partners.Length];
            var lines = new string[Partners.Length];
            for (int i = 0; i < Partners.Length; i++) { lines[i] = "找" + Partners[i] + "說話"; done[i] = StoryProgress.Has(MetFlag(Partners[i])); }
            return new ShrineTrial.Quest { title = "出海之前", lines = lines, done = done, hint = "道人要帶大家出海打黑龍。去找當年跟他切磋過的人" };
        }
        float dist = player != null ? Vector3.Distance(player.transform.position, gather) : 0f;
        return new ShrineTrial.Quest { title = "出海", lines = new[] { "到海邊沙灘集合（道人的畫前）" }, hint = $"還有 {dist:0} m。村裡其他人都躲到村長家了" };
    }

    /// <summary>海岸線（跟 JapaneseVillageBuilder.ShoreZ 一樣）：z 小於這個值就是海</summary>
    static float ShoreZ(float x) => -70f + 9f * Mathf.Sin(x * 0.018f + 0.6f) + 4f * Mathf.Sin(x * 0.05f + 1.1f);

    /// <summary>集合的地方：行商攤子南邊的沙灘（離海邊 12 m），四周 4 m 內沒有東西（小船、魚乾架）</summary>
    static Vector3 PickGather()
    {
        float[] xs = { -6f, 2f, -14f, 8f, -22f };
        foreach (float x in xs)
        {
            Vector3 p = Ground(new Vector3(x, 0f, ShoreZ(x) + 12f));
            bool clear = true;
            foreach (var c in Physics.OverlapSphere(p + Vector3.up * 1.3f, 4f, ~0, QueryTriggerInteraction.Ignore))
                if (!(c is TerrainCollider) && c.GetComponentInParent<PlayerHealth>() == null) { clear = false; break; }
            if (clear) return p;
        }
        return Ground(new Vector3(xs[0], 0f, ShoreZ(xs[0]) + 12f));
    }

    static Vector3 Ground(Vector3 at, Transform ignore = null)
    {
        float best = float.MaxValue;
        Vector3 found = new Vector3(at.x, at.y, at.z);
        foreach (var h in Physics.RaycastAll(new Vector3(at.x, at.y + 60f, at.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.normal.y < 0.5f || h.distance >= best) continue;
            if (h.collider.GetComponentInParent<PlayerHealth>() != null || h.collider.GetComponentInParent<MerchantNPC>() != null
                || h.collider.GetComponentInParent<ZombieFisherman>() != null || h.collider.GetComponentInParent<VillageBlackDragon>() != null) continue;
            if (ignore != null && h.transform.IsChildOf(ignore)) continue;
            best = h.distance;
            found = h.point;
        }
        return found;
    }

    /// <summary>海灘上道人的那幅畫：兩根捲軸夾著一張水墨（跟道場那幅一樣的材質），面向村子</summary>
    void BuildPainting()
    {
        if (painting != null) return;
        // 擺在集合點的左前方（不擋在鏡頭正中間），畫面朝向集合點
        Vector3 at = Ground(gather - east * 8.5f + sea * 3.5f);
        Vector3 face = gather - at;
        face.y = 0f;
        painting = new GameObject("TaoistPainting (Beach)").transform;
        painting.SetPositionAndRotation(at, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : -sea));
        var material = Resources.Load<Material>("InkboundTown/M_IT_EntryScroll");
        var roller = Resources.Load<Material>("InkboundTown/M_IT_EntryRoller");
        for (int side = -1; side <= 1; side += 2)
        {
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Scroll roller";
            Destroy(pole.GetComponent<Collider>());
            pole.transform.SetParent(painting, false);
            pole.transform.localPosition = new Vector3(0f, side < 0 ? 0.25f : 3.85f, 0f);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pole.transform.localScale = new Vector3(0.13f, 1.55f, 0.13f);
            if (roller != null) pole.GetComponent<Renderer>().sharedMaterial = roller;
        }
        // 兩根細竹竿把畫撐在沙灘上
        for (int side = -1; side <= 1; side += 2)
        {
            var stake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stake.name = "Stake";
            Destroy(stake.GetComponent<Collider>());
            stake.transform.SetParent(painting, false);
            stake.transform.localPosition = new Vector3(side * 1.5f, 2f, -0.06f);
            stake.transform.localScale = new Vector3(0.06f, 2.1f, 0.06f);
            if (roller != null) stake.GetComponent<Renderer>().sharedMaterial = roller;
        }
        var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
        sheet.name = "Ink painting";
        Destroy(sheet.GetComponent<Collider>());
        sheet.transform.SetParent(painting, false);
        sheet.transform.localPosition = Vector3.up * 2.05f;
        sheet.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // Quad 的正面朝 -Z：轉過來面向村子
        sheet.transform.localScale = new Vector3(2.8f, 3.6f, 1f);
        if (material != null) sheet.GetComponent<Renderer>().sharedMaterial = material;
    }

    // ---------------------------------------------------------------- 平常：等大家都找過、等玩家走到畫前面

    void Update()
    {
        if (Running || Won) return;
        if (player == null) player = PlayerHealth.Find();
        if (!AllMet || player == null) return;
        if (painting == null) BuildPainting();
        bool busy = StoryDialogue.Active || GameUI.OverlayOpen || MonkLessonCutscene.Running || player.IsDead || AnyConversation();
        if (busy) return;
        // 剛找完最後一個人：自言自語一句
        if (!StoryProgress.Has(ToldFlag))
        {
            StoryProgress.Set(ToldFlag);
            StoryDialogue.Play(BossCycleStory.Monologue(BossCycleStory.AllGathered, player.transform));
            return;
        }
        // 大家都答應出海了：其他村民先躲進村長家（打輸了被放回去，也再躲一次）
        if (sheltered.Count == 0) HideVillagers();
        Vector3 d = player.transform.position - gather;
        d.y = 0f;
        if (d.magnitude < TriggerRadius) StartCoroutine(Run());
    }

    static bool AnyConversation()
    {
        foreach (var n in FindObjectsByType<MerchantNPC>(FindObjectsSortMode.None)) if (n.InConversation) return true;
        return false;
    }

    void OnGUI()
    {
        // 沒有祠堂的試煉那一格可以借（場景裡沒有 ShrineTrial）：畫在畫面上方
        if (!Running && !Won && AllMet && player != null && !StoryDialogue.Active && !GameUI.OverlayOpen && !MonkLessonCutscene.Running
            && (shrine ??= FindAnyObjectByType<ShrineTrial>()) == null)
        {
            float dist = Vector3.Distance(player.transform.position, gather);
            GameUI.PaperLine(Screen.height * 0.09f, $"到海邊沙灘集合（道人的畫前）　{dist:0} m", Color.white, 20);
        }
        if (!string.IsNullOrEmpty(caption) && black < 0.5f)
            GameUI.PaperLine(Screen.height * 0.78f, caption, Color.white, 28);
        if (black > 0.001f)
        {
            GUI.depth = -1250;
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }

    // ---------------------------------------------------------------- 開場

    IEnumerator Run()
    {
        Running = true;
        current = this;
        aborted = false;
        finalPhase = false;
        reboundDone = rebounding = false;
        bool first = !StoryProgress.Has(GatheredFlag);
        player = PlayerHealth.Find();
        motor = player.GetComponent<ThirdPersonController>();
        dragon = VillageBlackDragon.Spawn();
        CollectAllies();
        LockPlayer(true);
        player.OnDied += OnPlayerDied;

        yield return FadeTo(1f);
        BeginCamera();
        letterbox = true;
        var bars = gameObject.AddComponent<Letterbox>();

        if (first) yield return LongIntro();
        else yield return ShortIntro();
        if (aborted) yield break;
        StoryProgress.Set(GatheredFlag);

        // 黑龍飛過來、下雨
        if (dragon != null)
        {
            dragon.BeginAssault(gather);
            shot = () =>
            {
                Vector3 cam = gather - sea * 5f + Vector3.up * 1.3f + east * 1.5f;
                return (cam, dragon != null ? dragon.transform.position : gather + sea * 30f + Vector3.up * 20f);
            };
            yield return Wait(2.2f);
            VillageStorm.Begin();
            yield return Say(BossCycleStory.Gather.dragonComing);
            yield return Wait(5.5f);
        }
        else VillageStorm.Begin();
        yield return Say(BossCycleStory.Gather.dragonRoared);

        // 淺水裡冒出殭屍
        Vector3 shoreLook = new Vector3(gather.x, gather.y - 1f, ShoreZ(gather.x) - 3f);
        shot = () => (gather + east * 7f + sea * 2f + Vector3.up * 2.6f, shoreLook);   // 從側面拍（畫不擋住）
        yield return SpawnWave(Waves[0], 1f);
        yield return Wait(1.6f);
        yield return Say(first ? BossCycleStory.Gather.zombies : BossCycleStory.Gather.zombiesAgain);
        if (aborted) yield break;

        // 開打
        EndCamera();
        Destroy(bars);
        letterbox = false;
        PlaceAlliesAtSlots(false);
        LockPlayer(false);
        battle = true;
        nextSwoop = Time.time + 9f;
        StartCoroutine(Battle());
    }

    IEnumerator LongIntro()
    {
        // 1. 米格爾走在最前面，望著天上的龍
        Vector3 start = Ground(gather - sea * 6f);
        PlacePlayer(start, sea);
        foreach (var a in allies) if (a.t != null) HideAt(a, Ground(gather - sea * 16f + east * Random.Range(-5f, 5f)));
        shot = () =>
        {
            Vector3 p = player.transform.position;
            return (p - sea * 3.6f + Vector3.up * 0.9f + east * 0.8f, p + sea * 22f + Vector3.up * 5f);
        };
        yield return FadeTo(0f);
        yield return WalkPlayer(gather, 0.42f);
        yield return Wait(1.2f);
        shot = () =>
        {
            Vector3 p = player.transform.position;
            Vector3 sky = dragon != null ? dragon.transform.position : p + sea * 60f + Vector3.up * 30f;
            return (p + sea * 2.2f + Vector3.up * 0.6f + east * 1.2f, Vector3.Lerp(p + Vector3.up * 1.6f, sky, 0.12f));
        };
        yield return Wait(1.4f);
        yield return Say(BossCycleStory.Gather.lookUp);

        // 2. 五個人一個接一個走過來
        for (int i = 0; i < allies.Count; i++)
        {
            var a = allies[i];
            if (a == taoist || a.t == null) continue;
            bool monk = a.name == "僧侶";
            // 武僧用輕功從遠處直接跳過來，其他人走過來
            Vector3 from = Ground(a.slot - sea * (monk ? 17f : 9f) + east * Mathf.Sign(Vector3.Dot(a.slot - gather, east)) * (monk ? 5f : 2f));
            Show(a, from);
            var ally = a;
            shot = () => (gather + sea * 5.5f + Vector3.up * 1.5f + east * 0.5f, ally.t.position + Vector3.up * 1.5f);
            if (monk) yield return LeapIn(a, a.slot);
            else yield return WalkAlly(a, a.slot, 1.45f);
            Face(a, -sea);
            yield return Wait(0.3f);
            yield return Say(BossCycleStory.Gather.Arrive(a.name), a);
            Face(a, sea);
            if (aborted) yield break;
        }

        // 3. 道人從畫裡走出來
        Vector3 pPos = painting != null ? painting.position : gather + sea * 7f;
        Vector3 pFwd = painting != null ? painting.forward : -sea;
        shot = () => (pPos + pFwd * 7f + east * 2.5f + Vector3.up * 1.8f, pPos + Vector3.up * 1.6f);
        yield return Wait(0.6f);
        yield return TaoistEmerges();
        shot = () => (gather + sea * 5.5f + Vector3.up * 1.6f, taoist != null ? taoist.t.position + Vector3.up * 1.5f : gather);
        yield return Say(BossCycleStory.Gather.taoist, taoist);
        if (taoist != null)
        {
            yield return WalkAlly(taoist, taoist.slot, 1.2f);
            Face(taoist, sea);
        }
    }

    bool stageTried;

    IEnumerator ShortIntro()
    {
        PlacePlayer(gather, sea);
        PlaceAlliesAtSlots(true);
        if (taoist == null) SpawnTaoist(taoistSlot, false);
        StartCoroutine(VanishPainting());
        shot = () => (gather + sea * 5.5f + Vector3.up * 1.6f + east * 1f, gather + Vector3.up * 1.4f);
        yield return FadeTo(0f);
        // 關卡模式第一次開打還沒輸過：不說「再來一次」
        var again = BossCycleStory.Gather.retry;
        bool firstTry = SaveSystem.IsStageMode && !stageTried;
        stageTried = true;
        yield return Say(firstTry ? new[] { again[again.Length - 1] } : again, taoist);
    }

    // ---------------------------------------------------------------- 一起作戰的人

    Vector3 taoistSlot;

    void CollectAllies()
    {
        allies.Clear();
        east = Vector3.Cross(Vector3.up, sea);   // 面向海時的右手邊
        // 站位：米格爾兩旁輪流排開（右、左、右、左……），稍微往後半步；道人站最左邊
        float[] offsets = { 1.9f, -1.9f, 3.8f, -3.8f, 5.7f };
        int k = 0;
        foreach (var name in Partners)
        {
            MerchantNPC npc = null;
            foreach (var n in FindObjectsByType<MerchantNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (n.speakerName == name) { npc = n; break; }
            if (npc == null) continue;
            var a = new Ally
            {
                name = name,
                t = npc.transform,
                npc = npc,
                routine = npc.GetComponent<NpcRoutine>(),
                slot = Ground(gather + east * offsets[k] - sea * 0.8f, npc.transform),
                homePos = npc.transform.position,
                homeRot = npc.transform.rotation,
            };
            a.moves = AllyMoves.For(a.t);
            Style(a);
            allies.Add(a);
            k++;
        }
        taoistSlot = Ground(gather - east * 5.7f - sea * 0.8f);
    }

    /// <summary>每個人的遠程招式：顏色、傷害、間隔</summary>
    static void Style(Ally a)
    {
        // damage：打殭屍是固定的傷害；打黑龍是龍最大血量的千分比（DragonShare）
        switch (a.name)
        {
            case "女書生": a.color = new Color(0.08f, 0.08f, 0.1f); a.damage = 12f; a.interval = 1.3f; a.role = Role.Melee; break;
            case "僧侶": a.color = new Color(1f, 0.82f, 0.35f); a.damage = 16f; a.interval = 1.4f; a.role = Role.Melee; break;
            case "老漁夫": a.color = new Color(0.55f, 0.4f, 0.25f); a.damage = 15f; a.interval = 1.5f; a.role = Role.Melee; break;
            case "藥師": a.color = new Color(0.45f, 0.85f, 0.4f); a.damage = 2f; a.interval = 4f; a.healer = true; a.role = Role.Magic; break;
            case "女鐵匠": a.color = new Color(0.5f, 0.36f, 0.2f); a.damage = 1.8f; a.interval = 2.6f; a.role = Role.Bow; break;
            default: a.color = new Color(0.12f, 0.12f, 0.2f); a.damage = 3f; a.interval = 3.6f; a.role = Role.Magic; break;   // 道人
        }
        a.cooldown = Random.Range(1f, a.interval);
    }

    void Take(Ally a, bool on)
    {
        if (a.routine != null)
        {
            if (on) { a.routine.Scripted = true; a.routine.ScriptedSpeed = 0f; }
            else a.routine.ResumeRoutine();
        }
        if (a.npc != null) a.npc.enabled = !on;   // 打仗的時候不要跳出「對話」提示
    }

    void HideAt(Ally a, Vector3 at)
    {
        Take(a, true);
        a.t.position = at;
        foreach (var r in a.t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
    }

    void Show(Ally a, Vector3 at)
    {
        a.t.position = at;
        foreach (var r in a.t.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = false; r.enabled = true; }
    }

    void PlaceAlliesAtSlots(bool snap)
    {
        foreach (var a in allies)
        {
            if (a.t == null) continue;
            if (a != taoist) Take(a, true);
            if (snap || (a.t.position - a.slot).sqrMagnitude > 1f) Show(a, a.slot);
            Face(a, sea);
            if (a.routine != null) a.routine.ScriptedSpeed = 0f;
        }
    }

    static void Face(Ally a, Vector3 dir)
    {
        dir.y = 0f;
        if (a.t != null && dir.sqrMagnitude > 0.001f) a.t.rotation = Quaternion.LookRotation(dir);
    }

    /// <summary>輕功：一個大跳從遠處落到 to（縮腿、張手），落地揚起塵土</summary>
    IEnumerator LeapIn(Ally a, Vector3 to)
    {
        Vector3 from = a.t.position;
        Face(a, to - from);
        GameAudio.Play("SFX/Magic/wind_short", from, 0.8f, 1.3f, 0.05f, 0.7f, 40f);
        if (a.moves != null) a.moves.Leaping = true;
        const float dur = 1.25f, height = 6f;
        for (float t = 0f; t < dur && !aborted; t += Time.deltaTime)
        {
            float k = t / dur;
            a.t.position = Vector3.Lerp(from, to, k) + Vector3.up * height * 4f * k * (1f - k);
            yield return null;
        }
        a.t.position = to;
        if (a.moves != null) a.moves.Leaping = false;
        for (int i = 0; i < 5; i++) CombatVFX.Puff(to + Random.insideUnitSphere * 0.6f, Vector3.up, new Color(0.75f, 0.68f, 0.55f));
        GameAudio.Play("SFX/Gen/hit_heavy_1", to, 0.6f, 1.2f, 0.05f, 0.7f, 40f);
        ThirdPersonCamera.ShakeMain(0.15f, 0.25f);
    }

    IEnumerator WalkAlly(Ally a, Vector3 to, float speed)
    {
        if (a.t == null) yield break;
        if (a.anim != null) { a.anim.CrossFade("Walk", 0.15f); a.anim.speed = speed / 0.71f; }
        for (float guard = 0f; guard < 15f && !aborted; guard += Time.deltaTime)
        {
            Vector3 d = to - a.t.position;
            d.y = 0f;
            if (d.magnitude < 0.08f) break;
            float step = Mathf.Min(d.magnitude, speed * Time.deltaTime);
            Vector3 p = a.t.position + d.normalized * step;
            p.y = Ground(p, a.t).y;
            a.t.position = p;
            a.t.rotation = Quaternion.RotateTowards(a.t.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
            if (a.routine != null) a.routine.ScriptedSpeed = speed;
            yield return null;
        }
        if (a.routine != null) a.routine.ScriptedSpeed = 0f;
        if (a.anim != null) { a.anim.speed = 1f; a.anim.CrossFade("Talk", 0.2f); }
    }

    // ---------------------------------------------------------------- 道人

    IEnumerator TaoistEmerges()
    {
        Vector3 at = painting != null ? Ground(painting.position + painting.forward * 0.6f) : Ground(gather + sea * 6f);
        // 畫上的墨暈開：墨點往外噴，人從墨裡現身
        for (int i = 0; i < 10; i++)
        {
            CombatVFX.Puff(at + Vector3.up * Random.Range(0.4f, 2.8f) + east * Random.Range(-1f, 1f), -sea + Random.insideUnitSphere * 0.5f, new Color(0.05f, 0.05f, 0.07f));
            if (i == 0) GameAudio.Play("SFX/Ink/ink_wave", at, 0.9f, 0.9f, 0.05f, 0.7f, 60f);
            yield return new WaitForSeconds(0.08f);
        }
        GameAudio.Play("SFX/Ink/ink_splash_l", at, 0.8f, 0.8f, 0.05f, 0.7f, 60f);
        SpawnTaoist(at, true);
        StartCoroutine(VanishPainting());
        if (taoist == null) yield break;
        yield return Wait(0.5f);
        yield return WalkAlly(taoist, Ground(gather + sea * 2.6f), 1.1f);
        Face(taoist, -sea);
    }

    /// <summary>道人走出來之後，畫捲起來（上面的捲軸往下捲、畫面縮成一條），化成墨點散掉</summary>
    IEnumerator VanishPainting()
    {
        var p = painting;
        painting = null;
        if (p == null) yield break;
        Transform sheet = null, top = null;
        foreach (Transform c in p)
        {
            if (c.name == "Ink painting") sheet = c;
            if (c.name == "Scroll roller" && c.localPosition.y > 1f) top = c;
        }
        Vector3 s0 = sheet != null ? sheet.localScale : Vector3.one, p0 = sheet != null ? sheet.localPosition : Vector3.zero;
        Vector3 t0 = top != null ? top.localPosition : Vector3.zero;
        float bottomY = 0.25f;
        GameAudio.Play("SFX/RPG/cloth2", p.position, 0.7f, 0.8f, 0.05f, 0.7f, 40f);
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            float h = Mathf.Lerp(s0.y, 0.02f, k);
            if (sheet != null)
            {
                sheet.localScale = new Vector3(s0.x, h, s0.z);
                sheet.localPosition = new Vector3(p0.x, bottomY + h * 0.5f, p0.z);
            }
            if (top != null) top.localPosition = new Vector3(t0.x, bottomY + h, t0.z);
            yield return null;
        }
        for (int i = 0; i < 10; i++)
            CombatVFX.Puff(p.position + Vector3.up * Random.Range(0.2f, 2.5f) + p.right * Random.Range(-1.4f, 1.4f), Vector3.up, new Color(0.05f, 0.05f, 0.07f));
        GameAudio.Play("SFX/Ink/ink_splash_s", p.position, 0.8f, 1f, 0.05f, 0.7f, 40f);
        Destroy(p.gameObject);
    }

    void SpawnTaoist(Vector3 at, bool fromPainting)
    {
        var prefab = Resources.Load<GameObject>("Characters/PF_TaoistNpc");
        if (prefab == null) return;
        var go = Instantiate(prefab, at, Quaternion.LookRotation(fromPainting ? -sea : sea));
        go.name = "玄清道人（海邊）";
        foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        taoist = new Ally
        {
            name = BossCycleStory.Elder,
            t = go.transform,
            anim = go.GetComponentInChildren<Animator>(),
            slot = taoistSlot,
        };
        taoist.moves = AllyMoves.For(go.transform);
        Style(taoist);
        if (taoist.anim != null) taoist.anim.Play("Talk", 0, 0f);
        allies.Add(taoist);
    }

    // ---------------------------------------------------------------- 戰鬥

    IEnumerator Battle()
    {
        ZombieFisherman.Decoys.Clear();
        foreach (var a in allies) if (a.role == Role.Melee && a.t != null) ZombieFisherman.Decoys.Add(a.t);
        // 道具：老漁夫拿魚叉、女鐵匠拿弓
        foreach (var a in allies)
        {
            if (a.moves == null) continue;
            if (a.name == "老漁夫") a.moves.HoldSpear(true);
            if (a.name == "女鐵匠") a.moves.HoldBow(true);
        }
        bool dragonFight = dragon != null && dragon.Health != null && !dragon.Dead;
        if (!dragonFight)
        {
            // 沒有黑龍：打三波殭屍就算贏
            for (int w = 0; w < Waves.Length; w++)
            {
                VictoryBanner.ShowSmall("屍潮", $"第 {w + 1} 波　共 {Waves.Length} 波", BannerColor);
                if (w > 0) yield return SpawnWave(Waves[w], 1f + 0.2f * w);
                yield return null;
                while (!aborted && ZombieFisherman.AliveCount > 0) yield return null;
                if (aborted) yield break;
                yield return new WaitForSeconds(2.5f);
            }
            battle = false;
            yield return Victory();
            yield break;
        }

        dragon.ArmForBattle(DragonBaseHealth * BossRematch.HealthScale(SaveSystem.IsStageMode ? 0 : BossRematch.Cycles));
        dragon.TailSwept += OnTailSwept;
        dragon.Landed += OnDragonLanded;
        dragon.Health.OnDamaged += OnDragonDamaged;
        HideVillagers();
        VictoryBanner.ShowSmall("黑龍來襲", "在地上用刀砍，飛在天上用弓箭射", BannerColor);
        float nextWave = Time.time + 8f;
        int wave = 1;
        while (!aborted && !dragon.Dead)
        {
            var hp = dragon.Health;
            // 血快沒了：進最後一擊的過場
            if (finisherPending && !finisherRunning) { yield return Finisher(); continue; }
            if (!finalPhase && hp.Health <= hp.maxHealth * FinalPhaseRatio) yield return FinalPhase();
            // 殭屍一批一批上岸：場上少於 3 隻就再來一批
            if (!finalPhase && ZombieFisherman.AliveCount < 3 && Time.time >= nextWave)
            {
                wave++;
                StartCoroutine(SpawnWave(Random.Range(3, 5), 1f + 0.12f * wave));
                nextWave = Time.time + 9f;
            }
            yield return null;
        }
        if (aborted) yield break;
        battle = false;
        yield return new WaitForSeconds(finisherRunning ? 0.5f : 4.5f);   // 龍倒在地上
        yield return Victory();
    }

    /// <summary>黑龍剩不到一半：殭屍沉回海裡、不再來，大家全力打龍</summary>
    IEnumerator FinalPhase()
    {
        finalPhase = true;
        foreach (var z in ZombieFisherman.All.ToArray()) if (z != null) z.Retreat();
        ZombieFisherman.Decoys.Clear();
        VictoryBanner.ShowSmall("黑龍重傷", "殭屍退回海裡了——全體攻擊！", BannerColor);
        yield return Say(BossCycleStory.Gather.allIn, taoist);
        nextSwoop = Time.time + 2f;
    }

    IEnumerator SpawnWave(int count, float hpScale)
    {
        if (!ZombieFisherman.Available) yield break;
        for (int i = 0; i < count && !aborted; i++)
        {
            float x = gather.x + Random.Range(-20f, 20f);
            Vector3 p = Ground(new Vector3(x, 0f, ShoreZ(x) - Random.Range(2.5f, 6.5f)));
            ZombieFisherman.Spawn(p, gather - p, hpScale);
            yield return new WaitForSeconds(Random.Range(0.25f, 0.6f));
        }
    }

    void LateUpdate()
    {
        if (inCutscene && motor != null && !motor.aiControlled) motor.inputEnabled = false;   // 對話播完會把輸入打開：動畫中再關掉
        if (vcam != null && shot != null)
        {
            var s = shot();
            Vector3 dir = s.look - s.pos;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion want = Quaternion.LookRotation(dir);
                float k = vcamSnap ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f);   // 換鏡頭的那一幀直接切過去
                vcamSnap = false;
                vcam.transform.SetPositionAndRotation(Vector3.Lerp(vcam.transform.position, s.pos, k), Quaternion.Slerp(vcam.transform.rotation, want, k));
            }
        }
        black = Mathf.MoveTowards(black, blackTarget, Time.unscaledDeltaTime / 0.45f);
        if (!battle || aborted) return;

        float dt = Time.deltaTime;
        if (finisherRunning) return;
        foreach (var a in allies)
        {
            if (a.t == null) continue;
            a.cooldown -= dt;
            if (a.knocked) { UpdateKnock(a, dt); continue; }
            if (a.role == Role.Melee) { MeleeAlly(a, dt); continue; }
            if (a.cooldown > 0f) continue;
            // 藥師：玩家血少時改補血
            if (a.moves != null && a.moves.Busy) continue;
            if (a.healer && player != null && !player.IsDead && player.Health < player.maxHealth * 0.7f)
            {
                // 藥師：朝玩家丟一瓶藥，砸開來替玩家補血
                a.cooldown = 9f;
                var pl = player;
                Face(a, pl.transform.position - a.t.position);
                Perform(a, pl.transform.position + Vector3.up, () =>
                    AllyShot.Fire(HandPoint(a), () => pl != null ? pl.transform.position + Vector3.up : Vector3.zero, () => pl != null && !pl.IsDead,
                        at => { pl.Heal(12f); CombatVFX.Heal(pl.transform); MagicVFX.HealMist(at, new Color(0.45f, 0.95f, 0.5f)); GameAudio.Play("SFX/Magic/power_up", pl.transform.position, 0.5f, 1.3f, 0.05f, 0.4f, 40f); },
                        new Color(0.45f, 0.95f, 0.5f), 0.2f, 14f, AllyShot.Kind.Bottle, 2.2f, true));
                continue;
            }
            // 道人、藥師（法術）、女鐵匠（弓箭）：打黑龍；沒有黑龍就打殭屍
            if (DragonTargetable(a.t.position, 90f)) FireAtDragon(a, a.role == Role.Bow);
            else
            {
                var z = NearestZombie(a.t.position, 26f);
                if (z == null) { a.cooldown = 0.5f; continue; }
                a.cooldown = a.interval * Random.Range(0.85f, 1.2f);
                Face(a, z.transform.position - a.t.position);
                var me = a;
                Perform(a, z.transform.position + Vector3.up * 1.1f, () =>
                    AllyShot.Fire(HandPoint(me), z, Mathf.Max(10f, me.damage * 3f), me.color, me == taoist ? 0.45f : 0.22f, ShotKind(me)));
            }
        }

        // 黑龍：飛回天上之後隔 8 ~ 12 秒（最後關頭 4 ~ 6 秒），再下來地面打一輪（黑影砸下來 → 追擊、擺尾幾次 → 飛走）
        if (dragon != null && dragon.Busy) nextSwoop = Time.time + (finalPhase ? Random.Range(4f, 6f) : Random.Range(8f, 12f));
        else if (dragon != null && player != null && !player.IsDead && Time.time >= nextSwoop && dragon.InAssault)
            dragon.GroundAttack(player.transform);
    }

    bool DragonTargetable(Vector3 from, float range) =>
        dragon != null && !dragon.Dead && dragon.Health != null && !dragon.Health.Invulnerable && (dragon.AimPoint - from).sqrMagnitude < range * range;

    /// <summary>同伴（村民、道人）打黑龍的傷害倍率：打龍的主力是玩家</summary>
    const float AllyDragonScale = 0.5f;
    /// <summary>正在算同伴打中黑龍的那一下（OnDragonDamaged：龍在天上也算）</summary>
    bool allyHit;

    /// <summary>同伴打中黑龍</summary>
    void AllyDamageDragon(float amount, Vector3 at)
    {
        if (dragon == null || dragon.Dead || dragon.Health == null) return;
        allyHit = true;
        try { dragon.Health.TakeDamage(amount * AllyDragonScale, at); }
        finally { allyHit = false; }
    }

    /// <summary>
    /// 玩家正在出招（長槍的招式、跳躍劈擊、盾滑、幻影、虛空連斬、一般的揮砍）：
    /// 黑龍飛在天上時，這些招式（龍還在地上時就出手的）都打不到牠——天上只有箭、擲出去的長槍打得到
    /// </summary>
    bool PlayerInMove()
    {
        if (player == null) return false;
        var spear = player.GetComponentInChildren<SpearArts>();
        if (spear != null && spear.Playing) return true;
        var leap = player.GetComponentInChildren<LeapCleaveStrike>();
        if (leap != null && leap.Playing) return true;
        var slide = player.GetComponentInChildren<ShieldSlideStrike>();
        if (slide != null && slide.Playing) return true;
        var phantom = player.GetComponentInChildren<PhantomStrike>();
        if (phantom != null && phantom.Busy) return true;
        var melee = player.GetComponentInChildren<MeleeCombat>();
        if (melee != null && melee.IsAttacking) return true;
        foreach (var s in FindObjectsByType<VoidRendSkillDemo>(FindObjectsSortMode.None)) if (s.IsPlaying) return true;
        return false;
    }

    /// <summary>對黑龍丟一發（法術 / 箭）：傷害 = 龍最大血量 × damage‰（× AllyDragonScale）</summary>
    void FireAtDragon(Ally a, bool arrow)
    {
        a.cooldown = a.interval * Random.Range(0.85f, 1.2f);
        Face(a, dragon.AimPoint - a.t.position);
        var d = dragon;
        var me = a;
        float dmg = d.Health.maxHealth * a.damage / 1000f;
        var kind = ShotKind(a);
        Perform(a, d.AimPoint, () =>
            AllyShot.Fire(HandPoint(me), () => d != null ? d.AimPoint : Vector3.zero, () => d != null && !d.Dead, at => AllyDamageDragon(dmg, at),
                me.color, kind == AllyShot.Kind.Arrow ? 0.12f : me == taoist ? 0.5f : 0.3f, kind == AllyShot.Kind.Arrow ? 60f : kind == AllyShot.Kind.Bottle ? 26f : 38f, kind,
                kind == AllyShot.Kind.Bottle ? 3f : 0f));
    }

    /// <summary>遠程丟出去的東西：女鐵匠射箭、藥師丟藥瓶，其他人（道人的掌風、墨符、棍氣、魚叉）是一顆光球</summary>
    static AllyShot.Kind ShotKind(Ally a) =>
        a.role == Role.Bow ? AllyShot.Kind.Arrow : a.healer ? AllyShot.Kind.Bottle : a.name == BossCycleStory.Elder ? AllyShot.Kind.Ink : AllyShot.Kind.Orb;

    /// <summary>從哪裡丟出去：大約是手的位置（胸口前方）</summary>
    static Vector3 HandPoint(Ally a) => a.t.position + Vector3.up * 1.5f + a.t.forward * 0.5f;

    /// <summary>先做動作，動作打出去的那一刻才 release（每個人用自己的招式）</summary>
    void Perform(Ally a, Vector3 aimAt, System.Action release)
    {
        if (a.moves == null) { release(); return; }
        switch (a.name)
        {
            case "女鐵匠": a.moves.Play(AllyMoves.Move.Draw, aimAt, 1.05f, release, 0.78f); break;
            case "藥師": a.moves.Play(AllyMoves.Move.Throw, aimAt, 0.8f, release, 0.55f); break;
            case "女書生": a.moves.Play(AllyMoves.Move.Punch, aimAt, 0.5f, release, 0.45f, (a.combo++ % 2 == 0) ? 1 : -1); break;
            case "僧侶": a.moves.Play(AllyMoves.Move.Jab, aimAt, 0.7f, release, 0.3f); break;
            case "老漁夫": a.moves.Play(AllyMoves.Move.Thrust, aimAt, 0.8f, release, 0.5f); break;
            default: a.moves.Play(AllyMoves.Move.Palm, aimAt, 0.85f, release, 0.5f); break;   // 道人
        }
    }

    /// <summary>
    /// 在地上纏鬥的人（女書生、僧侶、老漁夫）：跑到最近的殭屍旁邊揮打；沒有殭屍就回到原本的位置。
    /// 最後關頭：龍在地上就衝過去砍龍，在天上就丟原本的遠程招式（墨符、棍氣、魚叉）
    /// </summary>
    void MeleeAlly(Ally a, float dt)
    {
        Vector3 goal = a.slot;
        float reach = 0.3f;
        ZombieFisherman z = null;
        bool atDragon = false;
        if (finalPhase && DragonTargetable(a.t.position, 90f))
        {
            if (dragon.Grounded) { goal = dragon.AimPoint; reach = dragon.size * 0.2f; atDragon = true; }
            else
            {
                if (a.cooldown <= 0f) { FireAtDragon(a, false); a.cooldown = 3.2f; }
                Walk(a, a.slot, 0.3f, dt);
                return;
            }
        }
        else
        {
            // 優先挑別人沒在打的殭屍；都有人打了才一起圍一隻
            if (a.foe == null || a.foe.IsDead || !a.foe.Targetable) a.foe = PickFoe(a);
            z = a.foe;
            if (z != null) { goal = z.transform.position; reach = 1.7f; }
        }
        Vector3 center = goal;
        if (z != null || atDragon)
        {
            // 站在目標四周不同的方向
            int idx = allies.IndexOf(a);
            float ang = idx * 2.1f + a.aroundAngle;
            float r = atDragon ? dragon.size * 0.22f : 1.4f;
            goal = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
            reach = 0.5f;
        }
        // 出招中不移動
        if (a.moves != null && a.moves.Busy) { if (a.routine != null) a.routine.ScriptedSpeed = 0f; return; }
        bool there = a.name == "僧侶" ? Leap(a, goal, reach, dt) : Walk(a, goal, reach, dt);
        if (!there || (z == null && !atDragon)) return;
        goal = center;
        Face(a, goal - a.t.position);
        if (a.cooldown > 0f) return;
        a.cooldown = a.interval * Random.Range(0.85f, 1.2f);
        var foe = z;
        bool hitDragon = atDragon;
        var me = a;
        Vector3 aimAt = foe != null ? foe.transform.position + Vector3.up * 1.2f : dragon.AimPoint;
        System.Action strike = () =>
        {
            // 打中的那一刻：拳風 / 指勁 / 叉影、聲音、傷害
            Vector3 at = me.t.position + Vector3.up * 1.3f + me.t.forward * 0.9f;
            CombatVFX.Slash(at, me.t.forward, me.color);
            GameAudio.Play("SFX/Gen/hit_impact_" + Random.Range(1, 5), at, 0.5f, 1.15f, 0.1f, 0.8f, 30f);
            if (foe != null && !foe.IsDead)
            {
                foe.AllyHit(me.damage, foe.transform.position + Vector3.up * 1.1f);
                // 武僧點穴：殭屍被定住一陣子，身上冒出金色的光點
                if (me.name == "僧侶" && !foe.IsDead)
                {
                    foe.Stun(1.8f);
                    CombatVFX.Puff(foe.transform.position + Vector3.up * 1.4f, Vector3.up, new Color(1f, 0.85f, 0.35f), true);
                }
            }
            else if (hitDragon && dragon != null && !dragon.Dead && dragon.Grounded) AllyDamageDragon(dragon.Health.maxHealth * 0.003f, at);   // 出手時龍已經飛走：打空
        };
        if (a.moves == null) { strike(); return; }
        switch (a.name)
        {
            case "女書生":
            {
                // 拳、拳、腿
                bool kick = a.combo % 3 == 2;
                a.moves.Play(kick ? AllyMoves.Move.Kick : AllyMoves.Move.Punch, aimAt, kick ? 0.7f : 0.45f, strike, kick ? 0.5f : 0.45f, a.combo % 2 == 0 ? 1 : -1);
                a.combo++;
                break;
            }
            case "僧侶": a.moves.Play(AllyMoves.Move.Jab, aimAt, 0.75f, strike, 0.3f); break;
            default: a.moves.Play(AllyMoves.Move.Thrust, aimAt, 0.75f, strike, 0.5f); break;   // 老漁夫
        }
    }

    /// <summary>武僧的輕功：離目標 3.5 m 以上就一個跳躍過去（最遠 10 m），近了才用走的</summary>
    bool Leap(Ally a, Vector3 goal, float reach, float dt)
    {
        if (a.leaping)
        {
            a.leapT += dt;
            float k = Mathf.Clamp01(a.leapT / a.leapDur);
            a.t.position = Vector3.Lerp(a.leapFrom, a.leapTo, k) + Vector3.up * a.leapH * 4f * k * (1f - k);
            if (k >= 1f)
            {
                a.leaping = false;
                if (a.moves != null) a.moves.Leaping = false;
                CombatVFX.Puff(a.leapTo + Vector3.up * 0.1f, Vector3.up, new Color(0.75f, 0.68f, 0.55f));
            }
            return false;
        }
        Vector3 d = goal - a.t.position;
        d.y = 0f;
        if (d.magnitude <= 3.5f) return Walk(a, goal, reach, dt);
        float dist = Mathf.Min(d.magnitude - reach, 10f);
        Vector3 to = a.t.position + d.normalized * dist;
        Vector3 off = to - gather;
        off.y = 0f;
        if (off.magnitude > 30f) to = gather + off.normalized * 30f;
        a.leapFrom = a.t.position;
        a.leapTo = Ground(to, a.t);
        a.leapT = 0f;
        a.leapDur = 0.45f + dist * 0.045f;
        a.leapH = 1.4f + dist * 0.2f;
        a.leaping = true;
        if (a.moves != null) a.moves.Leaping = true;
        if (a.routine != null) a.routine.ScriptedSpeed = 0f;
        a.t.rotation = Quaternion.LookRotation(d.normalized);
        GameAudio.Play("SFX/Magic/wind_short", a.t.position, 0.6f, 1.4f, 0.05f, 0.7f, 30f);
        return false;
    }

    ZombieFisherman PickFoe(Ally me)
    {
        ZombieFisherman best = null, bestTaken = null;
        float bd = 30f * 30f, bdt = bd;
        foreach (var z in ZombieFisherman.All)
        {
            if (z == null || z.IsDead || !z.Targetable) continue;
            float d = (z.transform.position - me.t.position).sqrMagnitude;
            bool taken = allies.Exists(o => o != me && o.foe == z);
            if (!taken && d < bd) { bd = d; best = z; }
            if (taken && d < bdt) { bdt = d; bestTaken = z; }
        }
        me.aroundAngle = Random.Range(-0.4f, 0.4f);
        return best ?? bestTaken;
    }

    /// <summary>朝 goal 跑過去（不離開集合點 30 m）；到了（reach 以內）回傳 true</summary>
    bool Walk(Ally a, Vector3 goal, float reach, float dt)
    {
        Vector3 off = goal - gather;
        off.y = 0f;
        if (off.magnitude > 30f) goal = gather + off.normalized * 30f;
        Vector3 d = goal - a.t.position;
        d.y = 0f;
        if (d.magnitude <= reach)
        {
            if (a.routine != null) a.routine.ScriptedSpeed = 0f;
            return true;
        }
        const float run = 3.2f;
        Vector3 p = a.t.position + d.normalized * Mathf.Min(d.magnitude - reach * 0.9f, run * dt);
        p.y = Ground(p, a.t).y;
        a.t.position = p;
        a.t.rotation = Quaternion.RotateTowards(a.t.rotation, Quaternion.LookRotation(d), 540f * dt);
        if (a.routine != null) a.routine.ScriptedSpeed = run;
        return false;
    }

    static ZombieFisherman NearestZombie(Vector3 from, float range)
    {
        ZombieFisherman best = null;
        float bd = range * range;
        foreach (var z in ZombieFisherman.All)
        {
            if (z == null || z.IsDead || !z.Targetable) continue;
            float d = (z.transform.position - from).sqrMagnitude;
            if (d < bd) { bd = d; best = z; }
        }
        return best;
    }

    IEnumerator Victory()
    {
        yield return new WaitForSeconds(1f);
        LockPlayer(true);
        bool slain = dragon != null && dragon.Dead;
        if (dragon != null && !slain) dragon.EndAssault();
        foreach (var z in ZombieFisherman.All.ToArray()) if (z != null) z.Retreat();
        ZombieFisherman.Decoys.Clear();
        if (slain)
        {
            // 雲散開、陽光照下來：雨很快停掉，等天亮了再講話
            VillageStorm.Clear();
            yield return new WaitForSecondsRealtime(2.5f);
        }
        else VillageStorm.End();
        yield return Say(slain ? BossCycleStory.Gather.dragonSlain : BossCycleStory.Gather.victory, taoist);
        StoryProgress.Set(WonFlag);
        if (slain) VictoryBanner.Show("討伐黑龍", "重見天日", BannerColor);
        else VictoryBanner.ShowSmall("擊退屍潮", "黑龍退回了海裡", BannerColor);
        AutoSave.Request(slain ? "在海邊打倒了黑龍" : "在海邊擊退了屍潮");
        yield return FadeTo(1f);
        Release();
        if (painting != null) Destroy(painting.gameObject);
        yield return FadeTo(0f);
        Destroy(gameObject, 0.5f);
    }

    // ---------------------------------------------------------------- 被龍擊飛

    void OnTailSwept(Vector3 a, Vector3 b, float reach, Vector3 knock, int id)
    {
        foreach (var al in allies)
        {
            if (al.t == null || al.knocked || al.lastSweep == id) continue;
            Vector3 p = al.t.position + Vector3.up * 0.9f;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            Vector3 d = p - (a + ab * t);
            d.y *= 0.5f;
            if (d.magnitude > reach) continue;
            al.lastSweep = id;
            Knock(al, knock);
        }
    }

    void OnDragonLanded(Vector3 at, float radius)
    {
        foreach (var al in allies)
        {
            if (al.t == null || al.knocked) continue;
            Vector3 d = al.t.position - at;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            Knock(al, (d.sqrMagnitude > 0.01f ? d.normalized : -sea) * 8f + Vector3.up * 5f);
        }
    }

    void Knock(Ally a, Vector3 vel)
    {
        a.knocked = a.airborne = true;
        a.knockVel = vel;
        a.knockT = 0f;
        Vector3 f = -vel;
        f.y = 0f;
        a.knockFace = f.sqrMagnitude > 0.01f ? f.normalized : a.t.forward;
        a.leaping = false;
        if (a.moves != null) a.moves.Leaping = false;
        if (a.routine != null) a.routine.ScriptedSpeed = 0f;
        CombatVFX.Impact(a.t.position + Vector3.up * 1.1f, new Color(1f, 0.8f, 0.6f));
        GameAudio.Play("SFX/Gen/hit_heavy_" + Random.Range(1, 3), a.t.position, 0.6f, 1.05f, 0.05f, 0.8f, 40f);
    }

    /// <summary>擊飛：往後飛出去（身體往後倒）、落地躺一下、爬起來</summary>
    void UpdateKnock(Ally a, float dt)
    {
        a.knockT += dt;
        float tilt;
        if (a.airborne)
        {
            a.knockVel.y -= 20f * dt;
            Vector3 p = a.t.position + a.knockVel * dt;
            float g = Ground(p, a.t).y;
            if (p.y <= g && a.knockVel.y < 0f)
            {
                p.y = g;
                a.airborne = false;
                a.knockT = 0f;
                CombatVFX.Puff(p + Vector3.up * 0.2f, Vector3.up, new Color(0.75f, 0.68f, 0.55f));
            }
            a.t.position = p;
            tilt = Mathf.Min(80f, 60f + a.knockT * 60f);
        }
        else if (a.knockT < 0.9f) tilt = 80f;                                           // 躺著
        else if (a.knockT < 1.5f) tilt = Mathf.Lerp(80f, 0f, (a.knockT - 0.9f) / 0.6f); // 爬起來
        else { a.knocked = false; tilt = 0f; }
        a.t.rotation = Quaternion.LookRotation(a.knockFace) * Quaternion.Euler(-tilt, 0f, 0f);
    }

    // ---------------------------------------------------------------- 沒參戰的村民躲到村長家

    readonly List<(Transform t, Vector3 pos, Quaternion rot, NpcRoutine routine, Behaviour walker)> sheltered = new List<(Transform, Vector3, Quaternion, NpcRoutine, Behaviour)>();

    /// <summary>開打之後：其他村民（不一起打的人、路上走動的村民）都躲進村長家，圍在村長身邊</summary>
    void HideVillagers()
    {
        if (sheltered.Count > 0) return;
        MerchantNPC elder = null;
        foreach (var n in FindObjectsByType<MerchantNPC>(FindObjectsSortMode.None)) if (n.speakerName == "村長") { elder = n; break; }
        if (elder == null) return;
        Vector3 e = elder.transform.position;
        Vector3 right = elder.transform.right, back = -elder.transform.forward;
        int i = 0;
        void Put(Transform t, NpcRoutine r, Behaviour w)
        {
            sheltered.Add((t, t.position, t.rotation, r, w));
            if (r != null) { r.Scripted = true; r.ScriptedSpeed = 0f; }
            if (w != null) w.enabled = false;
            int col = i % 4, row = i / 4;
            i++;
            Vector3 at = e + right * (col - 1.5f) * 1.3f + back * (row + 1) * 1.3f;
            // 地板：從村長站的高度往下找（屋子裡，不能從屋頂上往下打）
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance < best && h.normal.y > 0.6f && h.collider.GetComponentInParent<MerchantNPC>() == null && h.collider.GetComponentInParent<PlayerHealth>() == null)
                { best = h.distance; at = h.point; }
            if (best == float.MaxValue) at.y = e.y;
            Vector3 look = e - at;
            look.y = 0f;
            t.SetPositionAndRotation(at, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : t.rotation);
        }
        foreach (var n in FindObjectsByType<MerchantNPC>(FindObjectsSortMode.None))
        {
            if (n == elder || System.Array.IndexOf(Partners, n.speakerName) >= 0 || n.gameObject.scene != gameObject.scene) continue;
            // 路上走動的村民（VillagerWalker）也掛著 MerchantNPC：走路的腳本要一起關掉，
            // 不然被放進村長家之後會直接朝原本的路線走回去，一路穿過村長家的牆和房子
            Put(n.transform, n.GetComponent<NpcRoutine>(), n.GetComponent<VillagerWalker>());
        }
        foreach (var w in FindObjectsByType<VillagerWalker>(FindObjectsSortMode.None))
            if (w.GetComponent<MerchantNPC>() == null) Put(w.transform, w.GetComponent<NpcRoutine>(), w);
    }

    void RestoreVillagers()
    {
        foreach (var s in sheltered)
        {
            if (s.t == null) continue;
            s.t.SetPositionAndRotation(s.pos, s.rot);
            if (s.walker != null) s.walker.enabled = true;
            if (s.routine != null) s.routine.ResumeRoutine();
        }
        sheltered.Clear();
    }

    // ---------------------------------------------------------------- 最後一擊

    /// <summary>黑龍剩這麼多血就停住（不會死），進最後一擊的過場</summary>
    const float FinisherRatio = 0.02f;
    /// <summary>大家一起喊的那一幕：一排人離龍頭多遠、每人間隔、鏡頭離那一排多遠（拍得到全部的人，不要太近）</summary>
    const float RowDistance = 10f, RowGap = 1.3f, RowCameraDistance = 7f;
    bool finisherPending, finisherRunning;
    string caption;
    AudioSource finisherVoice;

    void OnDragonDamaged(float amount)
    {
        if (dragon == null || dragon.Health == null || finisherPending || rebounding) return;
        var h = dragon.Health;
        // 龍飛在天上（包括被暈眩、正在往下掉）：龍還在地上時就出手的招式打不到牠，這一下的血還回去（BossHealth 在這之後才判斷死掉）
        if (!dragon.Grounded && !allyHit && !SpearArts.ThrownHit && PlayerInMove())
        {
            h.SetHealth(Mathf.Min(h.maxHealth, h.Health + amount));
            return;
        }
        // 剩兩成：回彈（這一下會打死牠也先留一口氣，BossHealth 在這之後才判斷死掉）
        if (!reboundDone && h.Health <= h.maxHealth * ReboundAt)
        {
            if (h.Health <= 0f) h.SetHealth(1f);
            reboundDone = true;
            StartCoroutine(Rebound());
            return;
        }
        if (h.Health > h.maxHealth * FinisherRatio) return;
        // 這一下會打死牠：先把血補回一點（BossHealth 在這之後才判斷死掉），最後一擊留給玩家
        if (h.Health <= 0f) h.SetHealth(1f);
        h.Invulnerable = true;
        finisherPending = true;
    }

    /// <summary>剩兩成血時的回彈：畫面暫停，龍砸地、噴火、變大，噴火的同時血條補回三成；畫面恢復後停一下才又打得到</summary>
    IEnumerator Rebound()
    {
        var h = dragon != null ? dragon.Health : null;
        if (h == null) yield break;
        rebounding = true;
        h.Invulnerable = true;
        // 玩家正在放技能、對話中、慢動作：等那個做完再暫停（最多 8 秒），不會把招式切掉
        yield return null;
        for (float w = 0f; w < 8f && RoarMustWait(); w += Time.unscaledDeltaTime) yield return null;
        if (aborted || h == null || h.IsDead || dragon == null) { rebounding = false; yield break; }
        float from = h.Health, to = Mathf.Min(h.maxHealth, from + h.maxHealth * ReboundAmount);
        BeginRoarFreeze();
        while (dragon != null && dragon.Raging)
        {
            yield return null;
            if (h == null || h.IsDead || aborted) { EndRoarFreeze(); rebounding = false; yield break; }
            if (GameUI.OverlayOpen) continue;   // 暫停選單開著：等它關掉再繼續
            Time.timeScale = 0f;
            h.SetHealth(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, dragon.RageProgress)));
        }
        h.SetHealth(to);
        EndRoarFreeze();
        yield return new WaitForSeconds(ReboundStall);   // 跟載入條一樣：跳完停一下
        if (h != null && !h.IsDead && !aborted && !finisherPending && dragon != null && !dragon.Dead) h.Invulnerable = false;
        rebounding = false;
    }

    bool RoarMustWait() => inCutscene || StoryDialogue.Active || GameUI.OverlayOpen || (motor != null && (motor.ActionsLocked || !motor.inputEnabled))
        || (Time.timeScale < 0.99f && !CombatHitStop.Active);

    /// <summary>整個世界停下來（timeScale = 0），龍開始砸地、噴火；鏡頭先低低地拍牠抬起來的前腳，砸下去之後退開拍整條龍噴火、變大</summary>
    void BeginRoarFreeze()
    {
        if (roarFreeze) return;
        roarFreeze = true;
        CombatHitStop.CaptureTimeScale();
        LockPlayer(true);
        Time.timeScale = 0f;
        BeginCamera();
        vcamSnap = true;
        dragon.BeginRage(player.transform);
        // 站的位置、方向在 BeginRage 裡就決定了：兩個鏡頭都照那個位置擺，不跟著龍動（看得出牠在變大）
        Vector3 at = dragon.RageAt, fwd = dragon.RageFacing, right = Vector3.Cross(Vector3.up, fwd);
        float size = dragon.size;
        // 畫面乾淨：定格的人、半空中的箭和打擊特效先藏起來，只留龍和牠震出來的殭屍
        var people = new List<Transform> { player.transform };
        foreach (var a in allies) people.Add(a.t);
        foreach (var z in ZombieFisherman.All) if (z != null) people.Add(z.transform);
        cleanShot = CleanShot.Begin(gameObject, dragon.transform, at, 70f, people);
        // 左右兩邊挑一邊：鏡頭到龍之間沒有房子、石頭擋著
        int first = 0;   // 三個鏡頭盡量在同一邊
        Vector3 Side(float ahead, float aside, float up, float lookUp)
        {
            Vector3 look = at + Vector3.up * lookUp, best = look;
            for (int i = 0; i < 2; i++)
            {
                int s = (i + first) % 2;
                Vector3 p = at + fwd * ahead + right * (s == 0 ? aside : -aside);
                p.y = Mathf.Max(Ground(p).y, at.y) + up;
                if (i == 0) best = p;
                if (ClearView(p, look)) { first = s; return p; }
            }
            return best;
        }
        Vector3 wide = Side(size * 0.6f, size * 0.72f, size * 0.16f, size * 0.25f), low = Side(size * 0.72f, size * 0.36f, 1.5f, size * 0.25f);
        // 身體稍微轉向鏡頭（看得到臉），不要整個側面
        dragon.RageTurn = 20f * Mathf.Sign(Vector3.Dot(wide - at, right));
        Vector3 face = Quaternion.AngleAxis(dragon.RageTurn, Vector3.up) * fwd;
        Vector3 bite = Side(size * 0.66f, size * 0.4f, size * 0.1f, size * 0.12f);
        bool far = false, eating = false;
        shot = () =>
        {
            if (dragon == null) return (low, at);
            if (dragon.RageEating != eating) { eating = dragon.RageEating; vcamSnap = true; }   // 吃殭屍：切到頭旁邊
            if (dragon.RageFiring && !far) { far = true; vcamSnap = true; }   // 開始噴火：切到拍全身的鏡頭
            Vector3 shake = Random.insideUnitSphere * dragon.RageShake;
            if (eating && !far) return (bite + shake, at + face * size * 0.34f + Vector3.up * size * 0.11f + shake * 0.5f);
            return far ? (wide + shake, at + face * size * 0.22f + Vector3.up * size * 0.22f + shake * 0.5f)
                       // 從天上落下來：鏡頭跟著牠往下看
                       : (low + shake, at + face * size * 0.12f + Vector3.up * Mathf.Max(size * 0.26f, dragon.AimPoint.y - at.y) + shake * 0.5f);
        };
    }

    /// <summary>a 到 b 之間沒有東西擋著（玩家、村民、殭屍、龍不算）</summary>
    static bool ClearView(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        foreach (var h in Physics.RaycastAll(a, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider.GetComponentInParent<PlayerHealth>() == null && h.collider.GetComponentInParent<MerchantNPC>() == null
                && h.collider.GetComponentInParent<ZombieFisherman>() == null && h.collider.GetComponentInParent<VillageBlackDragon>() == null) return false;
        return true;
    }

    void EndRoarFreeze()
    {
        if (!roarFreeze) return;
        roarFreeze = false;
        Time.timeScale = 1f;
        if (cleanShot != null) { cleanShot.enabled = false; Destroy(cleanShot); cleanShot = null; }
        if (dragon != null) dragon.EndRage();
        EndCamera();
        LockPlayer(false);
    }

    /// <summary>
    /// 最後一擊：畫面暗下來，龍倒在大家面前的沙灘上；鏡頭一個一個拍每個人的臉，各喊一句、出最後一招；
    /// （每個人都轉向龍、看著龍）→ 大家排成一排站在一起（米格爾在中間），鏡頭退開拍全部的人，喊「這就是我們的復仇！」→
    /// 米格爾拿著刀衝過去、跳到半空中往龍頭劈下（跳躍劈擊），劈中那一下龍倒下（慢動作）
    /// </summary>
    IEnumerator Finisher()
    {
        finisherRunning = true;
        foreach (var z in ZombieFisherman.All.ToArray()) if (z != null) z.Retreat();
        ZombieFisherman.Decoys.Clear();
        LockPlayer(true);
        yield return FadeTo(1f);

        // 擺位：龍趴在海灘上、頭朝村子；大家圍成半圈站在龍頭前面，米格爾站在正前方
        Vector3 inland = -sea;
        Vector3 dpos = Ground(gather + sea * 9f);
        dragon.Downed(dpos, inland);
        Vector3 head = dpos + inland * dragon.size * 0.32f;
        var order = new List<Ally>();
        foreach (var n in new[] { "老漁夫", "女鐵匠", "藥師", "女書生", "僧侶" })
        {
            var a = allies.Find(x => x.name == n);
            if (a != null && a.t != null) order.Add(a);
        }
        if (taoist != null && taoist.t != null) order.Add(taoist);
        for (int i = 0; i < order.Count; i++)
        {
            var a = order[i];
            a.knocked = a.leaping = false;
            if (a.moves != null) a.moves.Leaping = false;
            float ang = Mathf.Lerp(-75f, 75f, order.Count > 1 ? i / (float)(order.Count - 1) : 0.5f);
            Vector3 at = Ground(head + Quaternion.AngleAxis(ang, Vector3.up) * inland * 7f, a.t);
            a.t.position = at;
            Face(a, head - at);
            if (a.routine != null) a.routine.ScriptedSpeed = 0f;
        }
        Vector3 playerAt = Ground(head + inland * 10f);
        PlacePlayer(playerAt, -inland);
        BeginCamera();
        var bars = gameObject.AddComponent<Letterbox>();
        yield return FadeTo(0f);
        GameAudio.Play("SFX/dragon_roar", head, 0.7f, 0.6f, 0.02f, 0.6f, 200f);

        // 每個人都轉向龍頭、頭也看著牠（不會因為站位、待機動作看別的地方）
        var lookers = new List<FinisherLook>();
        foreach (var a in order) lookers.Add(FinisherLook.Attach(a.t, a.moves != null ? a.moves.Head : null, () => dragon != null && dragon.HeadBone != null ? dragon.HeadBone.position : head));
        lookers.Add(FinisherLook.Attach(player.transform, PlayerHead(), () => dragon != null && dragon.HeadBone != null ? dragon.HeadBone.position : head, turnBody: false));

        // 每個人的臉、喊一句、出招
        foreach (var a in order)
        {
            var me = a;
            Transform face = a.moves != null && a.moves.Head != null ? a.moves.Head : a.t;
            shot = () =>
            {
                Vector3 hpos = face == me.t ? me.t.position + Vector3.up * 1.6f : face.position;
                Vector3 toDragon = (dragon != null && dragon.HeadBone != null ? dragon.HeadBone.position : head) - hpos;
                toDragon.y = 0f;
                Vector3 fwd = toDragon.sqrMagnitude > 0.01f ? toDragon.normalized : me.t.forward;
                Vector3 side = Vector3.Cross(Vector3.up, fwd);
                // 道人出掌時整個人往前彎：鏡頭放低、退遠一點，從下往上拍才看得到臉
                // 鏡頭退到腰部以上的中景（太近的話雨絲、衣服貼圖的細節會很明顯）
                if (me == taoist) return (hpos + fwd * 2.25f + side * 0.72f - Vector3.up * 0.5f, hpos - Vector3.up * 0.25f);
                return (hpos + fwd * 1.65f + side * 0.55f + Vector3.up * 0.05f, hpos - Vector3.up * 0.16f);
            };
            vcamSnap = true;
            string shout = BossCycleStory.Gather.FinalShout(a.name);
            caption = $"{a.name}：{shout}";
            DialogueVoice.PlayCue(gameObject, ref finisherVoice, shout);
            yield return Wait(0.7f);
            Vector3 aimAt = dragon.HeadBone != null ? dragon.HeadBone.position : head;
            var kind = ShotKind(a);
            Perform(a, aimAt, () =>
            {
                if (a.role == Role.Melee)
                {
                    // 近身的人：一道勁打在龍頭上
                    AllyShot.Fire(HandPoint(me), () => aimAt, () => true, at => CombatVFX.Impact(at, me.color), me.color, 0.3f, 30f, AllyShot.Kind.Orb);
                }
                else AllyShot.Fire(HandPoint(me), () => aimAt, () => true, _ => { }, me.color, kind == AllyShot.Kind.Arrow ? 0.12f : 0.4f, 40f, kind);
            });
            yield return Wait(1.3f);
        }
        caption = null;

        // 大家站在一起：畫面暗一下，排成一排面對龍頭（米格爾在正中間），鏡頭退開拍全部的人，喊「這就是我們的復仇！」
        yield return FadeTo(1f);
        var row = new List<Ally>();
        foreach (var n in new[] { "老漁夫", "女鐵匠", "藥師" }) { var a = order.Find(x => x.name == n); if (a != null) row.Add(a); }
        int playerSlot = row.Count;
        foreach (var n in new[] { "女書生", "僧侶" }) { var a = order.Find(x => x.name == n); if (a != null) row.Add(a); }
        if (taoist != null && taoist.t != null) row.Add(taoist);
        int slots = row.Count + 1;
        Vector3 across = Vector3.Cross(Vector3.up, inland);
        Vector3 rowCenter = Ground(head + inland * RowDistance);
        for (int s = 0; s < slots; s++)
        {
            float off = (s - (slots - 1) * 0.5f) * RowGap;
            // 兩頭稍微往前彎一點（淺淺的弧），每個人都看得到龍
            Vector3 at = rowCenter + across * off - inland * (Mathf.Abs(off) * 0.15f);
            if (s == playerSlot) { PlacePlayer(Ground(at), -inland); continue; }
            var a = row[s < playerSlot ? s : s - 1];
            at = Ground(at, a.t);
            a.t.position = at;
            Face(a, head - at);
        }
        shot = () => (rowCenter - inland * RowCameraDistance + Vector3.up * 1.25f, rowCenter + Vector3.up * 1.35f);
        vcamSnap = true;
        bool barShown = dragon.Health != null && dragon.Health.ShowBar;
        if (barShown) dragon.Health.ShowBar = false;
        yield return FadeTo(0f);
        GameAudio.Play("SFX/dragon_roar", head, 0.5f, 0.5f, 0.02f, 0.6f, 200f);
        yield return Wait(0.5f);
        caption = BossCycleStory.Gather.Revenge;
        DialogueVoice.PlayCue(gameObject, ref finisherVoice, caption);
        yield return Wait(3f);
        caption = null;
        if (barShown && dragon.Health != null) dragon.Health.ShowBar = true;

        // 米格爾拿著刀衝過去、跳到半空中，往龍頭劈下去（跳躍劈擊的動作）
        shot = () =>
        {
            Vector3 mid = (player.transform.position + head) * 0.5f;
            return (mid + Vector3.Cross(Vector3.up, inland) * 13f + Vector3.up * 3.5f, mid + Vector3.up * 2.6f);
        };
        vcamSnap = true;
        Vector3 dir = head - player.transform.position;
        dir.y = 0f;
        bool struck = false;
        void Strike()
        {
            if (struck) return;
            struck = true;
            VictoryBanner.SlowMotion(0.25f, 1.6f);
            ThirdPersonCamera.ShakeMain(0.9f, 1.2f);
            CombatVFX.Slash(head + Vector3.up * 1.5f, dir.normalized, new Color(1f, 0.9f, 0.6f));
            CombatVFX.Impact(dragon.HeadBone != null ? dragon.HeadBone.position : head, new Color(1f, 0.85f, 0.5f));
            GameAudio.Play("SFX/Gen/hit_heavy_2", head, 1f, 0.8f, 0.02f, 0.6f, 120f);
            dragon.Health.Invulnerable = false;
            dragon.Health.SetHealth(0f);
        }
        foreach (var l in lookers) if (l != null && l.transform == player.transform) Destroy(l);
        // 拿長槍（或拿著弓、近戰武器是長槍）：最後一擊用長槍大招「燃槍處刑」
        bool spear = PlayerLoadout.Current == WeaponLoadout.Spear
            || (PlayerLoadout.Current == WeaponLoadout.BowKnife && PlayerLoadout.LastMelee == WeaponLoadout.Spear);
        if (spear && PlayerLoadout.Current != WeaponLoadout.Spear) PlayerLoadout.Equip(WeaponLoadout.Spear);
        yield return Wait(0.3f);
        bool started = spear && FinisherMark.Spear(player, Ground(head), Strike);
        if (!started && !FinisherMark.Leap(player, Ground(head), (dragon.HeadBone != null ? dragon.HeadBone.position.y : head.y + 2f) + 1f, Strike))
        {
            // 跳躍劈擊用不了（沒有這個招式）：照原本衝上去砍一刀
            yield return WalkPlayer(Ground(head + inland * 3.2f), 1f);
            var melee = player.GetComponent<MeleeCombat>();
            if (motor != null) motor.UnlockActions();
            if (melee != null) melee.BeginDashSlash(0.35f, dir.normalized, 3f);
            yield return Wait(0.2f);
            if (motor != null) motor.LockActions();
            Strike();
        }
        for (float t = 0f; t < 6f && !struck; t += Time.unscaledDeltaTime) yield return null;
        Strike();
        foreach (var l in lookers) if (l != null) Destroy(l);
        yield return new WaitForSecondsRealtime(3.2f);
        EndCamera();
        Destroy(bars);
        LockPlayer(false);
        finisherPending = false;
    }

    /// <summary>玩家的頭（人形骨架的 Head）</summary>
    Transform PlayerHead()
    {
        foreach (var an in player.GetComponentsInChildren<Animator>())
            if (an.isHuman && an.GetBoneTransform(HumanBodyBones.Head) != null) return an.GetBoneTransform(HumanBodyBones.Head);
        return null;
    }

    // ---------------------------------------------------------------- 倒下 / 結束

    void OnPlayerDied()
    {
        if (!Running || aborted) return;
        aborted = true;
        battle = false;
        StopAllCoroutines();
        EndRoarFreeze();
        foreach (var z in ZombieFisherman.All.ToArray()) if (z != null) z.Retreat();
        ZombieFisherman.Decoys.Clear();
        finalPhase = false;
        if (dragon != null) { dragon.Disarm(); dragon.EndAssault(); }
        finisherPending = finisherRunning = false;
        reboundDone = rebounding = false;
        caption = null;
        VillageStorm.End();
        EndCamera();
        var bars = GetComponent<Letterbox>();
        if (bars != null) Destroy(bars);
        letterbox = false;
        blackTarget = 0f;
        Release();
    }

    /// <summary>大家回去做自己的事（道人回到畫裡），玩家可以動</summary>
    void Release()
    {
        if (finisherVoice) finisherVoice.Stop();
        foreach (var a in allies)
        {
            if (a.t == null) continue;
            if (a == taoist) { Destroy(a.t.gameObject); continue; }
            if (a.moves != null) Destroy(a.moves);
            a.leaping = a.knocked = false;
            foreach (var r in a.t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            // 直接放回原本的位置（畫面暗著的時候）：不從海灘一路走回去（走的路上高低不平會陷進地裡）
            a.t.SetPositionAndRotation(a.homePos, a.homeRot);
            Take(a, false);
        }
        allies.Clear();
        if (dragon != null)
        {
            dragon.TailSwept -= OnTailSwept;
            dragon.Landed -= OnDragonLanded;
            if (dragon.Health != null) dragon.Health.OnDamaged -= OnDragonDamaged;
        }
        RestoreVillagers();
        caption = null;
        taoist = null;
        LockPlayer(false);
        if (player != null) player.OnDied -= OnPlayerDied;
        Running = false;
        inCutscene = false;
    }

    ShrineTrial shrine;

    void OnDestroy()
    {
        if (current == this) current = null;
        if (ShrineTrial.Override == (System.Func<ShrineTrial.Quest>)Quest) ShrineTrial.Override = null;
        if (VictoryCongratulations.Skip == (System.Func<BossHealth, bool>)SkipCongratulations) VictoryCongratulations.Skip = null;
        if (player != null) player.OnDied -= OnPlayerDied;
        if (roarFreeze) { roarFreeze = false; Time.timeScale = 1f; }
        if (Running)
        {
            foreach (var a in allies) if (a.t != null && a != taoist) foreach (var r in a.t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            RestoreVillagers();
            if (locked) LockPlayer(false);
            if (vcam != null) Destroy(vcam.gameObject);
        }
        Running = false;
    }

    // ---------------------------------------------------------------- 玩家、鏡頭、對話

    void LockPlayer(bool on)
    {
        if (player == null) return;
        if (motor == null) motor = player.GetComponent<ThirdPersonController>();
        inCutscene = on;
        if (on && !locked)
        {
            locked = true;
            if (motor != null) { motor.LockActions(); motor.inputEnabled = false; motor.StopHorizontalMotion(); }
            player.SetSkillInvulnerability(this, true);
            VitalsHud.Hidden = true;
            InteractPrompt.Block(this);
        }
        else if (!on && locked)
        {
            locked = false;
            if (motor != null)
            {
                motor.aiControlled = false;
                motor.UnlockActions();
                if (!player.IsDead) motor.inputEnabled = true;
            }
            player.SetSkillInvulnerability(this, false);
            VitalsHud.Hidden = false;
            InteractPrompt.Unblock(this);
        }
    }

    void PlacePlayer(Vector3 feet, Vector3 forward)
    {
        var body = player.GetComponent<CharacterController>();
        float lift = body != null ? body.height * 0.5f - body.center.y + body.skinWidth : 0.9f;
        var marker = new GameObject("GatherSpot").transform;
        marker.SetPositionAndRotation(feet + Vector3.up * (lift + 0.05f), Quaternion.LookRotation(forward));
        Residence.MovePlayer(player, marker);
        Destroy(marker.gameObject);
    }

    /// <summary>米格爾自己走過去（用 AI 輸入走，腳步動畫照常）</summary>
    IEnumerator WalkPlayer(Vector3 to, float input)
    {
        if (motor == null) yield break;
        motor.aiControlled = true;
        motor.inputEnabled = true;
        for (float t = 0f; t < 8f && !aborted; t += Time.deltaTime)
        {
            Vector3 d = to - player.transform.position;
            d.y = 0f;
            if (d.magnitude < 0.35f) break;
            motor.SetAIInput(d.normalized * input);
            yield return null;
        }
        motor.SetAIInput(Vector3.zero);
        yield return null;
        motor.aiControlled = false;
        motor.inputEnabled = false;
        motor.StopHorizontalMotion();
    }

    IEnumerator Say(BossCycleStory.Say[] says, Ally speaker = null)
    {
        if (says == null || says.Length == 0) yield break;
        var list = new List<StoryDialogue.Line>();
        foreach (var s in says)
        {
            if (s.player) list.Add(StoryDialogue.L(BossCycleStory.Me, player.transform, false, s.text, PlanetStory.PlayerColor));
            else
            {
                // 說話的人：指定的人 → 道人 → 名字對得上的人
                Ally who = speaker;
                if (!string.IsNullOrEmpty(s.who)) who = allies.Find(a => a.name == s.who) ?? who;
                string name = !string.IsNullOrEmpty(s.who) ? s.who : who != null ? who.name : BossCycleStory.Elder;
                Color color = name == BossCycleStory.Elder ? BossCycleStory.ElderColor : new Color(0.95f, 0.85f, 0.65f);
                list.Add(StoryDialogue.L(name, who != null ? who.t : null, true, s.text, color));
            }
        }
        bool done = false;
        StoryDialogue.Play(list, () => done = true);
        while (!done && !aborted) yield return null;
        if (inCutscene && motor != null) motor.inputEnabled = false;
    }

    IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds && !aborted; t += Time.deltaTime) yield return null;
    }

    IEnumerator FadeTo(float a)
    {
        blackTarget = a;
        while (Mathf.Abs(black - a) > 0.01f) yield return null;
    }

    void BeginCamera()
    {
        var tpc = FindAnyObjectByType<ThirdPersonCamera>();
        vcam = new GameObject("CM FinalGathering").AddComponent<CinemachineCamera>();
        if (tpc != null && tpc.cinemachineCamera != null) vcam.Lens = tpc.cinemachineCamera.Lens;
        var lens = vcam.Lens;
        lens.FieldOfView = 46f;
        vcam.Lens = lens;
        vcam.Priority = 1000;
        vcam.Prioritize();
        var c = Camera.main;
        if (c != null) vcam.transform.SetPositionAndRotation(c.transform.position, c.transform.rotation);
    }

    void EndCamera()
    {
        shot = null;
        if (vcam != null) Destroy(vcam.gameObject);
        vcam = null;
        var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.SnapToTarget();
    }

    /// <summary>上下的黑邊（畫在對話框後面）</summary>
    sealed class Letterbox : MonoBehaviour
    {
        float k;
        void Update() => k = Mathf.MoveTowards(k, 1f, Time.unscaledDeltaTime * 2f);
        void OnGUI()
        {
            GUI.depth = 50;
            float h = Screen.height * 0.085f * k;
            var prev = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}

/// <summary>
/// 一起作戰的人丟出去的遠程招式，追著目標飛過去，打中算傷害：
///   Orb = 帶尾巴的光球（掌風、墨符、棍氣、魚叉的勁）；Arrow = 一支箭（JV_Arrow）；Bottle = 轉著飛的藥瓶，畫一道弧線，砸中冒出一團藥霧
/// </summary>
public sealed class AllyShot : MonoBehaviour
{
    public enum Kind { Orb, Arrow, Bottle, Ink }

    System.Func<Vector3> aim;
    System.Func<bool> valid;
    System.Action<Vector3> onHit;
    float speed = 20f, life = 4f, arc, startDist = -1f;
    bool healing;
    float size;
    Vector3 basePos;
    Kind kind;
    Color color;
    Transform visual;
    static Material mat;

    /// <summary>打殭屍</summary>
    public static void Fire(Vector3 from, ZombieFisherman target, float damage, Color color, float size, Kind kind = Kind.Orb) =>
        Fire(from, () => target != null ? target.transform.position + Vector3.up * 1.1f : Vector3.zero, () => target != null && !target.IsDead,
             at => target.AllyHit(damage, at), color, size, kind == Kind.Arrow ? 40f : kind == Kind.Bottle ? 14f : 20f, kind, kind == Kind.Bottle ? 1.8f : 0f);

    /// <summary>aim = 每一幀要飛向哪裡；valid = 目標還在；onHit = 打中時（位置）；arc = 弧線多高</summary>
    public static void Fire(Vector3 from, System.Func<Vector3> aim, System.Func<bool> valid, System.Action<Vector3> onHit, Color color, float size, float speed, Kind kind, float arc = 0f, bool healing = false)
    {
        var go = new GameObject(kind == Kind.Arrow ? "AllyArrow" : kind == Kind.Bottle ? "AllyBottle" : "AllyShot");
        go.transform.position = from;
        var s = go.AddComponent<AllyShot>();
        s.aim = aim;
        s.valid = valid;
        s.onHit = onHit;
        s.color = color;
        s.speed = speed;
        s.kind = kind;
        s.arc = arc;
        s.healing = healing;
        s.basePos = from;
        s.size = size;
        s.BuildVisual(size);
        GameAudio.Play(kind == Kind.Arrow ? "SFX/Gen/swing_whoosh_" + Random.Range(1, 4) : "SFX/Gen/swing_short_" + Random.Range(1, 4), from, 0.5f, kind == Kind.Arrow ? 1.6f : 1.2f, 0.1f, 0.8f, 40f);
    }

    static Material Unlit()
    {
        if (mat == null) mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
        return mat;
    }

    static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = Unlit();
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        r.SetPropertyBlock(block);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    void BuildVisual(float size)
    {
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        switch (kind)
        {
            case Kind.Arrow:
            {
                // JV_Arrow：模型沿 +Y（飛的方向）；沒有就是一根細長的棍子
                var prefab = Resources.Load<GameObject>("Weapons/JV_Arrow");
                if (prefab != null)
                {
                    var m = Instantiate(prefab, visual, false);
                    foreach (var c in m.GetComponentsInChildren<Collider>(true)) Destroy(c);
                }
                else Prim(PrimitiveType.Capsule, visual, Vector3.zero, new Vector3(0.04f, 0.45f, 0.04f), color);
                break;
            }
            case Kind.Bottle:
            {
                // 藥瓶：綠色的瓶身、細瓶頸、木塞
                Prim(PrimitiveType.Sphere, visual, Vector3.zero, new Vector3(1f, 1.15f, 1f) * size, color);
                Prim(PrimitiveType.Cylinder, visual, Vector3.up * size * 0.7f, new Vector3(0.35f, 0.3f, 0.35f) * size, color * 0.8f);
                Prim(PrimitiveType.Cylinder, visual, Vector3.up * size * 1.0f, new Vector3(0.3f, 0.12f, 0.3f) * size, new Color(0.5f, 0.35f, 0.2f));
                break;
            }
            case Kind.Ink:
                // 墨汁：一團黑墨（幾顆大小不一的墨珠）拖著墨線
                Prim(PrimitiveType.Sphere, visual, Vector3.zero, Vector3.one * size, new Color(0.03f, 0.03f, 0.05f));
                Prim(PrimitiveType.Sphere, visual, new Vector3(0.12f, -0.1f, 0.05f) * size * 2f, Vector3.one * size * 0.55f, new Color(0.05f, 0.05f, 0.08f));
                Prim(PrimitiveType.Sphere, visual, new Vector3(-0.1f, 0.12f, -0.08f) * size * 2f, Vector3.one * size * 0.4f, new Color(0.05f, 0.05f, 0.08f));
                MagicVFX.InkTrail(transform, size);
                break;
            default:
                Prim(PrimitiveType.Sphere, visual, Vector3.zero, Vector3.one * size, color);
                CombatVFX.Trail(transform, color, size * 0.8f);
                break;
        }
    }

    void Update()
    {
        life -= Time.deltaTime;
        if (valid == null || !valid() || life <= 0f) { Destroy(gameObject); return; }
        Vector3 target = aim();
        Vector3 d = target - basePos;
        if (startDist < 0f) startDist = Mathf.Max(0.5f, d.magnitude);
        float step = speed * Time.deltaTime;
        if (d.magnitude <= step + 0.4f)
        {
            onHit?.Invoke(target);
            if (kind == Kind.Bottle)
            {
                // 藥瓶砸開：補血的是藥霧，打敵人的是火花 + 煙
                if (healing) MagicVFX.HealMist(target, color);
                else MagicVFX.Sparks(target, color);
                GameAudio.Play("SFX/Ink/ink_splash_s", target, 0.6f, 1.6f, 0.1f, 0.8f, 40f);
            }
            else if (kind == Kind.Ink)
            {
                MagicVFX.InkSplash(target, size > 0.35f ? 1.3f : 1f);
                GameAudio.Play("SFX/Ink/ink_splash_l", target, 0.7f, 1.1f, 0.1f, 0.8f, 50f);
            }
            else CombatVFX.Impact(target, color);
            Destroy(gameObject);
            return;
        }
        Vector3 prev = transform.position;
        basePos += d.normalized * step;
        float p = 1f - Mathf.Clamp01((target - basePos).magnitude / startDist);
        transform.position = basePos + Vector3.up * arc * 4f * p * (1f - p);
        Vector3 vel = transform.position - prev;
        if (kind == Kind.Bottle) visual.Rotate(540f * Time.deltaTime, 0f, 300f * Time.deltaTime, Space.Self);   // 轉著飛
        else if (vel.sqrMagnitude > 1e-6f) transform.up = vel.normalized;   // 箭頭朝前（模型的長軸是 Y）
    }
}
