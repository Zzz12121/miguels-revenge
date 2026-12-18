using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 新手教學（Tutorial 場景）：照順序一項一項教按鍵，玩家真的做出動作才會進到下一項；最後打倒一隻骷髏騎士。
///   - 順序：共通操作（移動、鎖定、攻擊、格擋、牽引、道具、地圖、選單）→ 三種武器各自的全部招式（大刀 → 弓與小刀 → 長槍）→ 實戰
///   - 武器的章節在提示布上畫三格，現在教的那一格刷朱紅；武器由這裡換好，切走了會換回來
///   - 小地圖、漁村地圖在這裡真的打得開
///   - 按鍵名稱全部問 InputBindings：玩家在設定改過按鍵、換成手把時，畫面會跟著變
///   - 敵人平常站著讓玩家練習（打不死、不還手）；教格擋時才會攻擊，最後一項才打得死
///   - 玩家在這裡不會死（SetPracticeProtection），藥水、石粉、箭、技能條都由這裡補
///   - 鍵盤 ↑ 上一項（第一項不動作）、↓ 下一項、Enter 結束教學、← → 換一種武器（武器章節）；PS4 手把按一下中間的觸控板跳過一項
/// 離開場景時把武器、技能條還原，也不會寫進存檔（ActiveSlot 設成沒有選存檔欄）。
/// 場景由選單 GeminiGrowUp > 建立新手教學場景 產生（TutorialSceneBuilder）。
/// </summary>
[DefaultExecutionOrder(-400)]   // 比各招式早讀按鍵：招式開始之前就記下「這一下按的是哪個技能」
public sealed class TutorialDirector : MonoBehaviour
{
    public const string SceneName = "Tutorial";
    public static TutorialDirector Instance { get; private set; }
    public static bool Active => Instance != null;

    [Tooltip("練習用的敵人")]
    public EnemyAI enemy;
    [Tooltip("互動練習用的石碑")]
    public Transform stele;
    public float steleRange = 3f;
    [Tooltip("最後一戰要打中幾下")]
    public int finalHits = 6;
    [Tooltip("完成一項之後停多久才換下一項（秒）")]
    public float completeDelay = 1f;
    [Tooltip("目前的操作方式按不到的動作：說明顯示幾秒（秒）")]
    public float unreachableSeconds = 4f;

    sealed class Step
    {
        public string title, hint;
        public Func<string> keys;
        public GameAction[] needs = Array.Empty<GameAction>();
        public Action begin, tick, end;
        public Func<bool> done;
        public string chapter;
        /// <summary>這一項要拿的武器（null = 不管）：開始時換好，玩家中途切走就換回來</summary>
        public WeaponLoadout? weapon;
        /// <summary>練小刀：箭射完的狀態，不補箭</summary>
        public bool noArrows;
    }

    const string CommonChapter = "共通操作";
    static readonly string[] WeaponChapters = { "大刀", "弓與小刀", "長槍" };
    // BuildSteps 用：接下來加的項目屬於哪一章、拿哪種武器
    string chapter;
    WeaponLoadout? weapon;
    readonly HashSet<int> learned = new HashSet<int>();   // 做完（或跳過）的項目
    Minimap minimap;
    bool mapOpened;

    const float ImmortalHealth = 100000f;

    readonly List<Step> steps = new List<Step>();
    int index = -1;
    bool completed, finished, unreachable;
    float completedAt, begunAt, progress;
    float suspendedAt = -1f;

    PlayerHealth player;
    ThirdPersonController motor;
    PlayerCombat combat;
    PlayerItems items;
    PlayerStamina stamina;
    ThirdPersonCamera cam;
    EnergyTetherSkill tether;
    VoidRendSkillDemo skill;
    SpearArts spear;
    EnemyHealth enemyHealth;
    EnemyCombat enemyCombat;
    Vector3 enemyHome;
    GameManager.Level registration;

    // 這一項裡發生的事（每一項開始時清掉）
    int hits;
    bool rolled, airDashed, blocked, countered, shot, read, wasPlaying, castThis;
    GameAction lastSkill = GameAction.Skill1;
    Vector3 lastPos;
    float lastYaw;

    // 離開時還原
    WeaponLoadout savedWeapon, savedMelee;
    bool savedBow, gaugeTouched, loadoutRestored;
    int savedArrows;

    public int StepIndex => index;
    public int StepCount => steps.Count;
    public bool Finished => finished;
    public bool CanResume => finished && suspendedAt >= 0f;
    public string StepTitle => index >= 0 && index < steps.Count ? steps[index].title : "";
    /// <summary>「大刀　3 / 7」：這一章的第幾項</summary>
    string StepProgress
    {
        get
        {
            string name = steps[index].chapter;
            int first = First(name), count = steps.Count(x => x.chapter == name);
            return count > 1 ? $"{name}　{index - first + 1} / {count}" : name;
        }
    }

    int First(string name) => steps.FindIndex(x => x.chapter == name);
    /// <summary>現在在哪一種武器的章節（-1 = 不是武器章節）</summary>
    int WeaponChapter => index >= 0 && index < steps.Count ? Array.IndexOf(WeaponChapters, steps[index].chapter) : -1;

    // ---------------- 開始 / 結束 ----------------

    void Awake()
    {
        Instance = this;
        SaveSystem.ActiveSlot = -1;   // 教學不寫進任何存檔
        savedWeapon = PlayerLoadout.Current;
        savedMelee = PlayerLoadout.LastMelee;
        savedBow = PlayerLoadout.BowUnlocked;
        savedArrows = PlayerLoadout.Arrows;
    }

    void Start()
    {
        player = PlayerHealth.Find();
        if (player == null || enemy == null)
        {
            Debug.LogError("[Tutorial] 場景裡缺少玩家或敵人");
            enabled = false;
            return;
        }
        motor = player.GetComponent<ThirdPersonController>();
        combat = player.GetComponent<PlayerCombat>();
        items = player.GetComponent<PlayerItems>();
        stamina = player.GetComponent<PlayerStamina>();
        cam = FindAnyObjectByType<ThirdPersonCamera>();
        tether = player.GetComponent<EnergyTetherSkill>();
        skill = FindAnyObjectByType<VoidRendSkillDemo>();
        spear = player.GetComponent<SpearArts>();
        enemyHealth = enemy.GetComponent<EnemyHealth>();
        enemyCombat = enemy.GetComponent<EnemyCombat>();
        enemyHome = enemy.transform.position;
        player.SetPracticeProtection(this, true);

        // 登記成可以暫停的場景（Esc / Start 才叫得出暫停選單）
        var gm = GameManager.Instance;
        if (gm != null && gm.FindLevel(gameObject.scene.name) == null)
        {
            registration = new GameManager.Level { sceneName = gameObject.scene.name, title = "新手教學", music = "" };
            gm.storyLevels = gm.storyLevels.Concat(new[] { registration }).ToArray();
        }

        motor.OnRollStarted += OnRolled;
        motor.OnAirDashStarted += OnAirDashed;
        combat.OnBlockedHit += OnBlocked;
        combat.OnShieldCounter += OnCounter;
        combat.OnBowShot += OnShot;
        PlayerCombat.OnHitLanded += OnHit;
        VoidRendSkillDemo.BowVolleyFired += OnBowVolley;

        UseGreatsword();
        EnemyPassive();
        BuildSteps();
        Begin(0);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (items) items.PractisingScroll = false;
        VillageMapScreen.EndPractice();
        PlayerCombat.OnHitLanded -= OnHit;
        VoidRendSkillDemo.BowVolleyFired -= OnBowVolley;
        if (motor != null) { motor.OnRollStarted -= OnRolled; motor.OnAirDashStarted -= OnAirDashed; }
        if (combat != null) { combat.OnBlockedHit -= OnBlocked; combat.OnShieldCounter -= OnCounter; combat.OnBowShot -= OnShot; }
        if (player != null) player.SetPracticeProtection(this, false);
        var gm = GameManager.Instance;
        if (gm != null && registration != null) gm.storyLevels = gm.storyLevels.Where(l => l != registration).ToArray();
        RestoreLoadout();
    }

    void RestoreLoadout()
    {
        if (steps.Count == 0) return;   // 沒有真的開始過
        if (loadoutRestored) return;
        loadoutRestored = true;
        PlayerLoadout.RestoreSaved(savedWeapon, savedMelee, savedBow, savedArrows);
        if (gaugeTouched) SkillGauge.Clear();
    }

    /// <summary>真正離開教學前才清理臨時武器與技能條，返回練習則保留原狀。</summary>
    public void PrepareToLeave() => RestoreLoadout();

    void OnRolled() => rolled = true;
    void OnAirDashed() => airDashed = true;
    void OnBlocked(bool broke) { if (!broke) blocked = true; }
    void OnCounter(float duration) => countered = true;
    void OnShot() => shot = true;
    void OnBowVolley() => castThis = true;
    void OnHit(IDamageable target, Vector3 point, float damage, bool heavy) { if (ReferenceEquals(target, enemyHealth)) hits++; }

    // ---------------- 教學內容 ----------------

    static bool Pad => PadInput.Connected && (InputBindings.Scheme == InputScheme.Gamepad || PadInput.UsingPadRecently);

    /// <summary>鍵盤滑鼠的按鍵名稱。系統用注音鍵盤時，Input System 會回傳「ㄍ」這種名稱：改用鍵帽上的英數字</summary>
    static string KeyboardName(GameAction a)
    {
        string name = InputBindings.DisplayName(a, false), path = InputBindings.KeyboardPath(a);
        const string device = "<Keyboard>/";
        if (string.IsNullOrEmpty(path) || !path.StartsWith(device)) return name;
        string key = path.Substring(device.Length);
        // 單一字元的鍵（字母、數字）一律用鍵帽上的；其他只有顯示成注音時才換
        if (key.Length != 1 && !name.Any(c => c >= '\u3100' && c <= '\u312F')) return name;
        return char.ToUpperInvariant(key[0]) + key.Substring(1);
    }

    /// <summary>畫面上的按鍵名稱；手把沒綁的動作改顯示鍵盤的鍵</summary>
    static string K(GameAction a)
    {
        if (!Pad) return KeyboardName(a);
        if (!string.IsNullOrEmpty(InputBindings.PadPath(a))) return InputBindings.DisplayName(a, true);
        return InputBindings.KeyboardEnabled ? $"鍵盤 {KeyboardName(a)}（手把未綁定）" : "手把未綁定";
    }

    /// <summary>目前的操作方式按不按得到這個動作</summary>
    static bool Reachable(GameAction a) =>
        (InputBindings.KeyboardEnabled && !string.IsNullOrEmpty(InputBindings.KeyboardPath(a))) ||
        (PadInput.Connected && !string.IsNullOrEmpty(InputBindings.PadPath(a)));

    void Add(string title, Func<string> keys, string hint, Func<bool> done, Action begin = null, Action tick = null, Action end = null, params GameAction[] needs) =>
        steps.Add(new Step { title = title, keys = keys, hint = hint, done = done, begin = begin, tick = tick, end = end, needs = needs, chapter = chapter, weapon = weapon });

    void BuildSteps()
    {
        // ================= 共通：拿什麼武器都一樣的操作 =================
        chapter = CommonChapter;
        weapon = WeaponLoadout.Greatsword;

        // ── 移動 ──
        Add("移動", () => Pad ? "左搖桿" : "W A S D", "四處走走", () => progress >= 4f,
            tick: () => { if (motor.DesiredMoveDirection.sqrMagnitude > .01f) progress += FlatStep(); });
        Add("轉動鏡頭", () => Pad ? "右搖桿" : "移動滑鼠", "看看四周", () => progress >= 120f,
            tick: () =>
            {
                float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
                progress += Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
                lastYaw = yaw;
            });
        Add("衝刺", () => $"按住 {K(GameAction.Sprint)} ＋ 移動", "衝刺會消耗精力", () => progress >= 1f,
            tick: () => { if (InputBindings.Held(GameAction.Sprint) && motor.DesiredMoveDirection.sqrMagnitude > .01f) progress += Time.deltaTime; },
            needs: GameAction.Sprint);
        Add("跳躍", () => K(GameAction.Jump), "面向較高的平台、按住前進，落下時會抓住邊緣爬上去", () => progress >= 1f,
            tick: () => { if (InputBindings.Pressed(GameAction.Jump)) progress = .5f; if (progress >= .5f && !motor.IsGrounded) progress = 1f; },
            needs: GameAction.Jump);
        Add("翻滾", () => K(GameAction.Roll), "翻滾途中不會受傷", () => rolled, needs: GameAction.Roll);
        Add("空中閃避", () => $"{K(GameAction.Jump)} → 空中按 {K(GameAction.Roll)}", "跳起來之後往想去的方向閃", () => airDashed,
            needs: new[] { GameAction.Jump, GameAction.Roll });
        Add("互動", () => K(GameAction.Interact), "走到發光的石碑旁閱讀它", () => read,
            tick: () =>
            {
                if (stele == null) { read = true; return; }
                float d = Flat(stele.position - player.transform.position).magnitude;
                if (d > steleRange) return;
                InteractPrompt.Offer(this, d, "閱讀石碑");
                if (InteractPrompt.Pressed(this)) read = true;
            }, needs: GameAction.Interact);

        // ── 戰鬥 ──
        Add("鎖定目標", () => K(GameAction.LockOn), "面向骷髏騎士鎖定它；再按一次解除", () => cam != null && cam.LockedTarget != null, needs: GameAction.LockOn);
        Add("切換鎖定目標", () => K(GameAction.SwitchTarget), "鎖定中有多個敵人時用來換目標（這裡按一下就好）",
            () => InputBindings.Pressed(GameAction.SwitchTarget), needs: GameAction.SwitchTarget);
        Add("攻擊", () => K(GameAction.Attack), "連按接成連擊，打中骷髏騎士 4 下。\n普攻命中會累積技能條，打得越重加得越多，各招各自最多存 10 格。", () => hits >= 4, needs: GameAction.Attack);
        Add("格擋", () => $"按住 {K(GameAction.Block)}", "面向骷髏騎士，按住格擋來減少傷害。\n試著擋下它的一擊。", () => blocked,
            begin: EnemyAggressive, end: EnemyPassive, needs: GameAction.Block);
        Add("盾反", () => combat.CounterReady
                ? $"彈反成功！馬上按 {K(GameAction.Attack)} 反擊"
                : $"快被擊中時按 {K(GameAction.Block)} → 馬上按 {K(GameAction.Attack)}",
            "先放開格擋，面向骷髏騎士，等它的劍快碰到你時再按格擋。\n看到火花就立刻按攻擊，接上雙倍傷害的反擊。",
            () => countered, begin: EnemyAggressive, end: EnemyPassive,
            needs: new[] { GameAction.Block, GameAction.Attack });

        // ── 道具 ──
        Add("治癒藥水", () => K(GameAction.HealPotion), "受傷時喝，恢復生命", () => items.IsDrinking,
            begin: () => { if (items.Count(PlayerItems.HealingPotion) <= 0) items.Add(PlayerItems.HealingPotion, 1); },
            // 讓血量不滿，藥水才喝得下去
            tick: () => { if (player.Health >= player.maxHealth) player.TakeDamage(player.maxHealth * .4f, Vector3.zero, true, "教學", false); },
            needs: GameAction.HealPotion);
        Add("精力藥水", () => K(GameAction.StaminaPotion), "精力不足時喝，精力全滿", () => items.IsDrinking,
            begin: () => { if (items.Count(PlayerItems.StaminaPotion) <= 0) items.Add(PlayerItems.StaminaPotion, 1); },
            tick: () => { if (stamina != null && stamina.Stamina01 > .6f) stamina.TrySpendRatio(.3f); },
            needs: GameAction.StaminaPotion);
        Add("撒石粉", () => K(GameAction.BatPowder), "撿取發亮的石頭補充石粉，使用一次消耗一份。\n撒出後蝙蝠暫時找不到你。墨蓮也能打散來襲的蝙蝠。", () => BatPowder.Active,
            begin: () => { if (BatPowder.Stock <= 0) BatPowder.AddStone(player); }, needs: GameAction.BatPowder);

        // ── 牽引、卷軸、換武器 ──
        Add("牽引", () => Pad ? $"{K(GameAction.Tether)} 瞄準 → {K(GameAction.Tether)} 拉自己 / {K(GameAction.BowAim)} 拉目標"
                              : $"{K(GameAction.Tether)} 瞄準 → 左鍵鎖定 → 滾輪上拉自己、下拉目標",
            "對準木樁把自己拉過去，或選中可拉動的敵人把它拉近。\n牽引不花技能條，練習時會補滿精力。", () => tether != null && tether.IsExecuting, tick: () => { if (stamina != null && tether != null && !tether.IsExecuting) stamina.Refill(); },
            needs: GameAction.Tether);
        Add("卷軸感應", () => $"看到右下卷軸發光時，按 {K(GameAction.UseScroll)} 展卷",
            "卷軸有感應才會發亮、輕顫。沒有反應時使用也不會消耗。\n正式冒險中展卷後會自動演出。此處只練習按鍵，不消耗物品。",
            () => !GameUI.OverlayOpen && InputBindings.Pressed(GameAction.UseScroll),
            begin: () => items.PractisingScroll = true, end: () => items.PractisingScroll = false,
            needs: GameAction.UseScroll);

        Add("切換武器", () => K(GameAction.SwitchWeapon), "在刀和弓之間切換，換成弓。\n冒險中要換成長槍，到漁村的鐵匠鋪找女鐵匠。", () => PlayerLoadout.Current == WeaponLoadout.BowKnife,
            begin: () => PlayerLoadout.RestoreSaved(WeaponLoadout.Greatsword, WeaponLoadout.Greatsword, true, -1), end: UseGreatsword, needs: GameAction.SwitchWeapon);
        steps[^1].weapon = null;   // 這一項就是要換武器：不幫忙換回來

        // ── 介面 ──
        Add("小地圖", () => minimap != null && minimap.Visible ? "看看右上角的小地圖" : K(GameAction.Map),
            "按一下打開，再按一下收起來。中間的箭頭是你，上方就是你面對的方向。\n紅點是敵人，藍點是傳送門，黃點是檢查點。",
            () => progress >= 3f, begin: () => minimap = Minimap.ForPractice(),
            tick: () => { if (minimap == null || minimap.Visible) progress += Time.deltaTime; }, needs: GameAction.Map);
        Add("漁村地圖", () => mapOpened ? "看完了" : $"{K(GameAction.VillageMap)} 打開，看完再按一次關掉",
            "打開的是漁村的全村地圖，標著漁港、市街、村長宅院和後山祠堂。\n數字鍵或手把十字鍵切換區域。冒險中跟巡邏的村丁要到地圖才能看。",
            () => mapOpened && !VillageMapScreen.IsOpen, begin: () => { mapOpened = false; VillageMapScreen.BeginPractice(); },
            end: VillageMapScreen.EndPractice, needs: GameAction.VillageMap);
        Add("操作說明", () => Pad ? InputBindings.PadName("select") : "F1", "隨時查看按鍵",
            () => (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) || (PadInput.Pad != null && PadInput.Pad.selectButton.wasPressedThisFrame));
        Add("暫停 / 設定", () => Pad ? InputBindings.PadName("start") : "Esc", "可以調整靈敏度與自訂按鍵，再按一次返回",
            () => GameManager.Instance != null && GameManager.Instance.IsPaused);

        // ================= 三種武器：每一種的全部招式 =================
        chapter = "大刀";
        weapon = WeaponLoadout.Greatsword;
        Add("滑剷繞背斬", () => $"{K(GameAction.Roll)} → {K(GameAction.Attack)} → {K(GameAction.Roll)}", "靠近敵人後快速連按三鍵，滑到背後連斬四刀。全程無敵。\n不用技能條，命中最多累積 2 格，收招後冷卻 5 秒。",
            () => Playing<ShieldSlideStrike>(s => s.Playing), needs: new[] { GameAction.Roll, GameAction.Attack });
        Add("跳躍劈擊", () => $"按住 {K(GameAction.Sprint)}，{K(GameAction.Jump)} → {K(GameAction.Attack)}", "靠近敵人，衝刺起跳後按攻擊，自動蓄勢再往下劈。\n不用技能條，命中能累積格數，收招後冷卻 5 秒。",
            () => Playing<LeapCleaveStrike>(s => s.Playing), needs: new[] { GameAction.Sprint, GameAction.Jump, GameAction.Attack });
        Add("幻影突進", () => $"{K(GameAction.Jump)} → {K(GameAction.Roll)} → {K(GameAction.Attack)}", "跳起後在空中閃避，趁還沒落地按攻擊。\n分身會向前突斬。趁分身還在時再按攻擊，可接剪刀斬。",
            () => combat.IsDashSlash, needs: new[] { GameAction.Jump, GameAction.Roll, GameAction.Attack });
        AddSkill("技能 1　虛空連斬", GameAction.Skill1, UltimateKeys);
        AddSkill("技能 2　流影・踏風回斬", GameAction.Skill2, DashKeys);
        AddSkill("技能 3　墨蓮・回天劍環", GameAction.Skill3, LotusKeys);
        AddSkill("技能 4　天瀑・斷嶽", GameAction.Skill4, () => $"對準前方{Press(GameAction.Skill4)}，自動蓄勢重劈");

        chapter = "弓與小刀";
        weapon = WeaponLoadout.BowKnife;
        Add("拉弓射箭", () => $"按住 {K(GameAction.BowAim)} 瞄準，{(Pad ? K(GameAction.AimConfirm) : K(GameAction.Attack))} 射出", "瞄準時持續拉弓，拉得越滿傷害越高。每箭消耗 1 支箭。\n普通箭命中能累積技能條。走近射出的箭可以撿回。",
            () => shot, needs: GameAction.BowAim);
        Add("前衝翻身三連射", () => $"按住 {K(GameAction.Sprint)}，{K(GameAction.Jump)} → {K(GameAction.Attack)}", "持弓靠近敵人，翻過頭頂連射三支爆裂箭，落在敵人身後。\n每發扣 1 支箭，整招最多累積 2 格。全程無敵，冷卻 5 秒。",
            () => Playing<BowStunts>(s => s.Current == BowStunts.Stunt.Vault),
            needs: new[] { GameAction.Sprint, GameAction.Jump, GameAction.Attack });
        Add("後翻三連射", () => $"{K(GameAction.Roll)} → {K(GameAction.Attack)} → {K(GameAction.Roll)}", "持弓靠近敵人，快速依序按下三鍵。後翻連射三箭，再跳開。\n每發扣 1 支箭，整招最多累積 2 格。全程無敵，冷卻 5 秒。",
            () => Playing<BowStunts>(s => s.Current == BowStunts.Stunt.Retreat),
            needs: new[] { GameAction.Roll, GameAction.Attack });
        Add("大招　五連爆裂箭", () => Pad
                ? $"{InputBindings.PadName("leftShoulder")}＋{InputBindings.PadName("rightShoulder")} 選取後放開 → 按住 {InputBindings.PadName("leftShoulder")} 瞄準 → {InputBindings.PadName("rightShoulder")} 射出"
                : "按住 1 拉弓瞄準 → 左鍵射出",
            "普攻命中累積 10 格後才能用，教學會補滿。瞄準敵人射出。\n先落五支流星箭，再直射五箭。爆炸附毒 10 秒。\n每發扣 1 支箭，箭少時優先直射。大招命中不回格。",
            () => BowVolleyDone(),
            tick: () => { if (!SkillGauge.Ready && BowVolleyCinematic.Active == null) { SkillGauge.Fill(); gaugeTouched = true; } });
        Add("小刀", () => $"連按 {K(GameAction.Attack)}", "箭射完會自動換成小刀：直刺、反手橫斬、反握下刺。\n距離短、出手快，沒有招式和大招。撿回箭或到鐵匠鋪補箭就換回弓。",
            () => hits >= 3, begin: () => PlayerLoadout.RestoreSaved(WeaponLoadout.BowKnife, WeaponLoadout.Greatsword, true, 0),
            end: UseBow, needs: GameAction.Attack);
        steps[^1].noArrows = true;

        chapter = "長槍";
        weapon = WeaponLoadout.Spear;
        Add("長槍連刺", () => $"連按 {K(GameAction.Attack)}", "雙手連刺兩下，第三下換單手，刺得更遠、更痛。\n刺得比大刀遠、出手快，但左右很窄，要對準敵人。", () => hits >= 3,
            needs: GameAction.Attack);
        Add("破陣突刺", () => $"按住 {K(GameAction.Sprint)} ＋ {K(GameAction.Attack)}", "對準前方敵人，衝刺中按攻擊，一路貫穿沿途敵人。\n整段無敵，不用技能條，收招後冷卻 1.5 秒。",
            () => Playing<SpearArts>(s => s.ChargePlaying), needs: new[] { GameAction.Sprint, GameAction.Attack });
        Add("釘槍亂拳", () => $"{K(GameAction.Attack)} → {K(GameAction.Block)} → {K(GameAction.Attack)}", "靠近敵人，快速依序按攻擊、格擋、攻擊。\n把敵人釘住連續出拳，最後直刺一下再往後跳開。不用技能條，冷卻 5 秒。",
            () => Playing<SpearArts>(s => s.PinPlaying), needs: new[] { GameAction.Attack, GameAction.Block });
        Add("大招　燃槍處刑", UltimateKeys, "長槍的大招只要 7 格，普攻命中就累積，教學自動補滿。\n擲槍刺中讓敵人暈眩，飛踢取槍，最後點燃長槍往下刺。\n整段無敵。提前放開蓄力鍵會取消，不扣格。", () => SpearUltimateDone(),
            tick: () =>
            {
                var arts = player.GetComponent<SpearArts>();
                if (!SkillGauge.Ready && (!arts || !arts.Playing) && (!skill || !skill.IsPlaying)) { SkillGauge.Fill(); gaugeTouched = true; }
            });

        // ── 實戰（從大刀開始，大刀和弓可以用換武器鍵切換） ──
        chapter = "實戰";
        weapon = null;
        Add("實戰：打倒骷髏騎士", () => "用學到的招式", $"這次它會還手，也打得倒。\n先拿大刀，可以按 {K(GameAction.SwitchWeapon)} 換成弓。", () => enemyHealth.IsDead,
            begin: () =>
            {
                UseGreatsword();
                enemy.ResetEnemy();
                enemyHealth.hitsToKill = finalHits;
                enemyHealth.HealFull();
                EnemyAggressive();
            });
    }

    /// <summary>技能條大招的按法（大刀的技能 1、長槍大招同一套）</summary>
    static string UltimateKeys() => Pad
            ? $"{InputBindings.PadName("leftShoulder")}＋{InputBindings.PadName("rightShoulder")} 選取後放開 → 按住 {InputBindings.PadName("leftShoulder")} 蓄滿 → {InputBindings.PadName("rightShoulder")} 出招"
            : "按住 1 蓄滿 → 瞄準敵人 → 按滑鼠左鍵";

    string DashKeys()
    {
        string key = K(GameAction.Skill2);
        var arts = player.GetComponent<PlayerInkArts>();
        if (arts && arts.Returning) return $"現在再按 {key} 回斬！";
        if (arts && arts.Playing && arts.Motion == PlayerInkArts.Form.Return) return "回斬成功";
        if (arts && !arts.Playing && arts.Remaining(PlayerInkArts.Form.Dash) > 0)
            return $"等踏風亮起再試一次，斬出後再按 {key}";
        string direction = Pad ? "推左搖桿" : "用 WASD";
        return $"{direction}選方向，{Press(GameAction.Skill2)}突進，看到「回斬」再按一次";
    }

    string LotusKeys()
    {
        var arts = player.GetComponent<PlayerInkArts>();
        if (arts && arts.Playing && arts.Motion == PlayerInkArts.Form.Lotus) return "看花瓣向前合擊，把命中的敵人拉回";
        float distance = Flat(enemy.transform.position - player.transform.position).magnitude;
        string aim = distance < 3.5f ? "退幾步，對準騎士" : distance > 5.8f ? "靠近到約五公尺，對準騎士" : "對準騎士";
        return $"{aim}，{Press(GameAction.Skill3)}讓花瓣合擊";
    }

    /// <summary>
    /// 「按 ○○」的說法。手把組合鍵（技能 2~4 預設 L2 ＋ □ / △ / ○）寫成「按住 L2 不放，再按 □」，比較看得懂要先按哪顆
    /// </summary>
    static string Press(GameAction a)
    {
        string path = Pad ? InputBindings.PadPath(a) : null;
        int plus = string.IsNullOrEmpty(path) ? -1 : path.IndexOf('+');
        if (plus <= 0) return $"按 {K(a)}";
        return $"按住 {InputBindings.PathName(path.Substring(0, plus))} 不放，再按 {InputBindings.PathName(path.Substring(plus + 1))}";
    }

    void AddSkill(string title, GameAction action, Func<string> keys) =>
        Add(title, keys, action switch
        {
            GameAction.Skill2 => "普攻命中各招一起累積，打得越重越多，教學自動補滿。只扣踏風 3 格，回斬免費。\n踏風和回斬期間都無敵、免控，能打散沿途飛來的攻擊。\n斬中前方敵人就能擊飛，趁敵人起手時命中還能打斷出招。",
            GameAction.Skill3 => "普攻命中各招一起累積，打得越重越多，教學自動補滿。只扣墨蓮 6 格。\n施放時無敵、免控。五瓣旋轉護身，打散碰到的飛行攻擊與追擊蝙蝠。\n花瓣命中能打斷起手，最後向前合擊才會把敵人拉近。",
            GameAction.Skill4 => "普攻命中各招一起累積，打得越重越多，教學自動補滿。只扣斷嶽 10 格。\n先重劈，再放出一道向前推進的劍氣。趁敵人收招時出手。\n全程免控，仍會受傷。留足血量，收招前可翻滾離開。",
            _ => "消耗 10 格。普攻命中就累積，打得越重越多，教學自動補滿。\n蓄滿後讓準心對準敵人再出招，瞬身連斬選中的目標。\n提前放開蓄力鍵會取消，不扣格。技能命中不會回格。"
        }, () => SkillDone(action),
            tick: () =>
            {
                if (!SkillGauge.AllFull && !motor.SwordFootwork && (!skill || !skill.IsPlaying)) { SkillGauge.Fill(); gaugeTouched = true; }
            },
            needs: action == GameAction.Skill1 ? Array.Empty<GameAction>() : new[] { action });

    /// <summary>這一項的技能放出來、而且整段演完了（演完才換下一項，提示不會蓋在演出上）</summary>
    bool SkillDone(GameAction action)
    {
        if (action != GameAction.Skill1)
        {
            var arts = player.GetComponent<PlayerInkArts>();
            if (!arts) return false;
            if (arts.Playing && arts.Action == action &&
                (action != GameAction.Skill2 || arts.Motion == PlayerInkArts.Form.Return)) castThis = true;
            return castThis && !arts.Playing;
        }
        if (skill == null) return true;
        if (skill.IsPlaying && !wasPlaying && lastSkill == action) castThis = true;
        wasPlaying = skill.IsPlaying;
        return castThis && !skill.IsPlaying;
    }

    void TrackSkillKey()
    {
        if (InputBindings.Pressed(GameAction.Skill2)) lastSkill = GameAction.Skill2;
        else if (InputBindings.Pressed(GameAction.Skill3)) lastSkill = GameAction.Skill3;
        else if (InputBindings.Pressed(GameAction.Skill4)) lastSkill = GameAction.Skill4;
        else if ((Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame) || InputBindings.PadShouldersChorded ||
                 InputBindings.PadPressed(GameAction.Skill1)) lastSkill = GameAction.Skill1;
    }

    bool Playing<T>(Func<T, bool> check) where T : Component
    {
        var c = player.GetComponent<T>();
        return c == null || check(c);   // 這個招式不存在：不要卡住
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    float FlatStep()
    {
        Vector3 p = player.transform.position;
        float d = Flat(p - lastPos).magnitude;
        lastPos = p;
        return Mathf.Min(d, .5f);
    }

    /// <summary>換成弓、箭補滿</summary>
    static void UseBow() => PlayerLoadout.RestoreSaved(WeaponLoadout.BowKnife, WeaponLoadout.Greatsword, true, -1);

    /// <summary>長槍大招從頭演完了</summary>
    bool SpearUltimateDone()
    {
        var arts = player.GetComponent<SpearArts>();
        if (arts == null || skill == null) return true;   // 招式不存在：不要卡住
        if (arts.UltimatePlaying) castThis = true;
        return castThis && !arts.Playing && !skill.IsPlaying;
    }

    /// <summary>手上換成這一項要練的武器（弓順便補滿箭）</summary>
    void EquipFor(Step s)
    {
        if (s.weapon is not WeaponLoadout want) return;
        if (want == WeaponLoadout.BowKnife) UseBow();
        else if (PlayerLoadout.Current == want) return;
        else if (want == WeaponLoadout.Spear) PlayerLoadout.Equip(WeaponLoadout.Spear);
        else UseGreatsword();
    }

    /// <summary>練到一半切走武器、把箭射光：等手上的招做完就換回來，不會卡在做不出來的項目</summary>
    void KeepWeapon(Step s)
    {
        if (s.weapon is not WeaponLoadout want) return;
        bool wrong = PlayerLoadout.Current != want || s.noArrows && PlayerLoadout.Arrows > 0;   // 練小刀時撿到箭：再收起來
        bool empty = want == WeaponLoadout.BowKnife && !s.noArrows && PlayerLoadout.Arrows <= 0;
        if (!wrong && !empty || combat.IsAttacking || WeaponSkillGate.Busy(player.gameObject)) return;
        EquipFor(s);
        if (s.noArrows) s.begin?.Invoke();
    }

    /// <summary>弓的大招射出去了、慢動作運鏡也演完了（演完才換下一項，提示不會蓋在演出上）</summary>
    bool BowVolleyDone() => castThis && BowVolleyCinematic.Active == null;

    static void UseGreatsword() => PlayerLoadout.RestoreSaved(WeaponLoadout.Greatsword, WeaponLoadout.Greatsword, PlayerLoadout.BowUnlocked, -1);

    // ---------------- 敵人 ----------------

    /// <summary>站著讓玩家練習：不移動、不還手、打不死</summary>
    void EnemyPassive()
    {
        enemyCombat.CancelAttack();
        enemy.enabled = false;
        var m = enemy.GetComponent<ThirdPersonController>();
        if (m.isActiveAndEnabled) m.SetAIInput(Vector3.zero);
        enemyHealth.hitsToKill = 0;
        enemyHealth.weakPointHitsToKill = 0;
        enemyHealth.maxHealth = ImmortalHealth;
        enemyHealth.ForceShowBar = false;
        enemyHealth.HealFull();
    }

    void EnemyAggressive() => enemy.enabled = true;

    /// <summary>被牽引、技能帶太遠就放回原位</summary>
    void BringEnemyBack(float limit)
    {
        if (enemyHealth.IsDead || (skill != null && skill.IsPlaying) || (tether != null && tether.IsExecuting)) return;
        if (Flat(enemy.transform.position - enemyHome).magnitude > limit || enemy.transform.position.y < -2f) enemy.ResetEnemy();
    }

    // ---------------- 流程 ----------------

    string announced = CommonChapter;

    void Begin(int i)
    {
        suspendedAt = -1f;
        index = i;
        completed = false;
        progress = 0f;
        hits = 0;
        rolled = airDashed = blocked = countered = shot = read = castThis = false;
        wasPlaying = skill != null && skill.IsPlaying;
        lastPos = player.transform.position;
        lastYaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        if (index >= steps.Count)
        {
            finished = true;
            // 先清掉教學的臨時武器與技能條，避免卸載教學時蓋回快速模式的新遊戲設定。
            RestoreLoadout();
            GameManager.Instance?.ShowTutorialCompletion();
            return;
        }
        loadoutRestored = false;
        var s = steps[index];
        // 目前的操作方式按不到（例如「只用手把」但手把沒綁）：只顯示說明，看幾秒就換下一項
        unreachable = s.needs.Any(a => !Reachable(a));
        begunAt = Time.unscaledTime;
        if (!player.IsDead && player.Health < player.maxHealth) player.Heal(player.maxHealth);
        BringEnemyBack(6f);
        EquipFor(s);
        if (!unreachable) s.begin?.Invoke();
        // 進到新的一章：報一下接下來教什麼
        if (s.chapter != announced)
        {
            announced = s.chapter;
            int n = Array.IndexOf(WeaponChapters, s.chapter);
            if (n >= 0) VictoryBanner.ShowSmall(s.chapter, $"三種武器　第 {n + 1} 種", new Color(1f, .85f, .45f));
        }
    }

    /// <summary>完成（或跳過）目前這一項</summary>
    public void Complete()
    {
        if (completed || finished || index < 0 || index >= steps.Count) return;
        completed = true;
        learned.Add(index);
        completedAt = Time.unscaledTime;
        if (!unreachable) steps[index].end?.Invoke();
        GameAudio.Play("SFX/RPG/bookPlace1", player.transform.position, .8f, 1.4f, 0f, 0f);
    }

    /// <summary>切換練習項目，結束當前練習並重新準備敵人與武器。</summary>
    public void JumpTo(int i)
    {
        if (!completed && !finished && index >= 0 && index < steps.Count && !unreachable) steps[index].end?.Invoke();
        SkillAimCancellation.Cancel();
        player.GetComponent<PlayerInkArts>()?.Interrupt();
        if (tether != null) tether.CancelForExternalTransition();
        int target = Mathf.Clamp(i, 0, steps.Count);
        if (target < steps.Count)
        {
            if (enemyHealth.IsDead) enemy.ResetEnemy();
            EnemyPassive();
        }
        finished = false;
        Begin(target);
    }

    /// <summary>提早結束時暫存當前訓練；最後一項已完成則視為正式完成。</summary>
    public void FinishTutorial()
    {
        if (finished || steps.Count == 0) return;
        if (index == steps.Count - 1 && (completed || (!unreachable && steps[index].done())))
        {
            JumpTo(steps.Count);
            return;
        }
        SkillAimCancellation.Cancel();
        if (tether != null) tether.CancelForExternalTransition();
        suspendedAt = Time.unscaledTime;
        finished = true;
        GameManager.Instance?.ShowTutorialCompletion(canResume: true);
    }

    public void ResumeTutorial()
    {
        if (!CanResume) return;
        float elapsed = Time.unscaledTime - suspendedAt;
        begunAt += elapsed;
        if (completed) completedAt += elapsed;
        suspendedAt = -1f;
        lastPos = player.transform.position;
        lastYaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        finished = false;
    }

    void Update()
    {
        if (player == null || enemy == null || finished) return;
        if (!GameUI.OverlayOpen && !VillageMapScreen.IsOpen && !Cinematic && !motor.SwordFootwork && Keyboard.current != null)
        {
            var keyboard = Keyboard.current;
            if (keyboard.enterKey.wasPressedThisFrame) { FinishTutorial(); return; }
            if (keyboard.upArrowKey.wasPressedThisFrame)
            {
                if (index > 0) JumpTo(index - 1);
                return;
            }
            if (keyboard.downArrowKey.wasPressedThisFrame) { JumpTo(index + 1); return; }
            // ← →：直接換一種武器從頭練
            int other = WeaponChapter + (keyboard.rightArrowKey.wasPressedThisFrame ? 1 : keyboard.leftArrowKey.wasPressedThisFrame ? -1 : 0);
            if (WeaponChapter >= 0 && other != WeaponChapter && other >= 0 && other < WeaponChapters.Length && !combat.IsAttacking
                && (SkillAimCancellation.IsAiming || !WeaponSkillGate.Busy(player.gameObject)))
            {
                JumpTo(First(WeaponChapters[other]));
                return;
            }
        }
        if (completed)
        {
            // 選單開著時先不換（暫停那一項：關掉選單才繼續）
            if (Time.unscaledTime - completedAt >= completeDelay && !GameUI.OverlayOpen && !VillageMapScreen.IsOpen) Begin(index + 1);
            return;
        }
        if (spear == null) spear = player.GetComponent<SpearArts>();
        var s = steps[index];
        if (VillageMapScreen.IsOpen) { mapOpened = true; return; }   // 看地圖時時間停著，按鍵是地圖的
        bool overlay = GameUI.OverlayOpen;
        if (!overlay && !player.IsDead)
        {
            TrackSkillKey();
            BringEnemyBack(18f);
            KeepWeapon(s);
            if (!unreachable) s.tick?.Invoke();
            if (SkipPressed()) { Complete(); return; }
        }
        if (unreachable ? Time.unscaledTime - begunAt >= unreachableSeconds : s.done()) Complete();
    }

    /// <summary>技能演出中（劍和長槍的大招、弓大招的慢動作運鏡）：不顯示教學、不能切換項目</summary>
    bool Cinematic => (skill != null && skill.IsPlaying) || BowVolleyCinematic.Active != null || (spear != null && spear.UltimatePlaying);

    bool SkipPressed()
    {
        if (Cinematic || motor.SwordFootwork) return false;
        var touchpad = Touchpad;
        return touchpad != null && touchpad.wasPressedThisFrame;
    }

    // ---------------- 畫面 ----------------

    void OnGUI()
    {
        if (index < 0 || GameUI.OverlayOpen || VillageMapScreen.IsOpen || Cinematic) return;
        GUI.depth = -900;
        float hud = Screen.width >= 960 ? 358f : 12f;
        float w = Mathf.Min(664f, Screen.width - hud - 16f), x = Mathf.Max(hud, (Screen.width - w) * .5f);
        float y = SkillAimCancellation.IsAiming ? 102f : 14f;   // 瞄準時讓開技能的提示（y 24~96）
        if (Screen.width < 960) y = Mathf.Max(142f, y);
        if (minimap != null && minimap.Visible && Screen.width >= 960)
        {
            // 小地圖開著：不要蓋到右上角
            float right = minimap.ScreenLeft - 8f;
            if (x + w > right) x = Mathf.Max(hud, right - w);
            w = Mathf.Max(360f, Mathf.Min(w, right - x));
        }
        float extra = 0;
        if (!finished && !unreachable)
            foreach (char ch in steps[index].hint) if (ch == '\n') extra += 23f;
        var panel = new Rect(x, y, w, 118f + extra);
        if (MenuSkin.Available) { DrawCloth(new Rect(x, y, w, 140f + extra + (!finished && WeaponChapter >= 0 ? TabsHeight : 0f))); return; }   // 布的毛邊佔掉上下各十幾 px，布做高一點
        if (finished)
        {
            GameUI.Panel(panel, GameUI.Good);
            GUI.Label(new Rect(x, y + 14f, w, 36f), "教學完成", Text(26, GameUI.Good, true));
            GUI.Label(new Rect(x, y + 56f, w, 26f), FinishedHint, Text(18, GameUI.TextColor, false));
            return;
        }
        var s = steps[index];
        GameUI.Panel(panel, completed ? GameUI.Good : GameUI.Accent);
        GUI.Label(new Rect(x + 16f, y + 8f, w - 32f, 22f), StepProgress, Left(Text(14, GameUI.MutedColor, false)));
        GUI.Label(new Rect(x, y + 8f, w, 22f), s.title, Text(18, completed ? GameUI.Good : GameUI.Accent, true));
        Fit(new Rect(x + 10f, y + 32f, w - 20f, 36f), completed && !unreachable ? "完成！" : s.keys(), Text(22, completed ? GameUI.Good : Color.white, true));
        Fit(new Rect(x + 10f, y + 68f, w - 20f, 22f + extra), unreachable ? "目前的操作方式沒有這個按鍵，可以到「設定」綁定" : s.hint, Text(15, GameUI.TextColor, false));
        Fit(new Rect(x + 10f, panel.yMax - 26f, w - 20f, 20f), SkipHint, Text(12, GameUI.MutedColor, false));
    }

    string FinishedHint => $"按 {(Pad ? InputBindings.PadName("start") : "Esc")} 打開選單，可以回主選單";
    /// <summary>PS4 手把中間的觸控板（按下去算一個鍵）；不是 PS4 手把就沒有</summary>
    static UnityEngine.InputSystem.Controls.ButtonControl Touchpad =>
        (PadInput.Pad as UnityEngine.InputSystem.DualShock.DualShockGamepad)?.touchpadButton;

    string SkipHint => (Pad && Touchpad != null ? "按觸控板跳過　｜　" : "") + "↑ 上一個訓練　｜　↓ 下一個訓練　｜　" +
        (WeaponChapter >= 0 ? "← → 換武器　｜　" : "") + "Enter 結束新手教學";

    const float TabsHeight = 38f;

    /// <summary>三格武器：現在教的那一格刷一筆朱紅，每格寫著學了幾招</summary>
    void DrawWeaponTabs(Rect row, Color ink)
    {
        const float gap = 10f;
        float w = (row.width - gap * 2f) / 3f;
        for (int i = 0; i < WeaponChapters.Length; i++)
        {
            string name = WeaponChapters[i];
            bool on = i == WeaponChapter;
            var r = new Rect(row.x + i * (w + gap), row.y, w, row.height);
            if (on) Stroke(new Rect(r.x + 6f, r.y + 2f, r.width - 12f, r.height - 4f));
            GUI.color = new Color(ink.r, ink.g, ink.b, on ? .7f : .3f);
            foreach (var line in new[] { new Rect(r.x, r.y, r.width, 1f), new Rect(r.x, r.yMax - 1f, r.width, 1f), new Rect(r.x, r.y, 1f, r.height), new Rect(r.xMax - 1f, r.y, 1f, r.height) })
                GUI.DrawTexture(line, Texture2D.whiteTexture);
            GUI.color = Color.white;
            int count = 0, known = 0;
            for (int k = 0; k < steps.Count; k++)
                if (steps[k].chapter == name) { count++; if (learned.Contains(k)) known++; }
            Fit(r, $"{name}　{known} / {count}", Ink(17, on ? ink : new Color(ink.r, ink.g, ink.b, .62f), on));
        }
    }

    /// <summary>
    /// 跟選單、拿到物品的提示同一個風格（MenuSkin）：一塊破布（九宮格，毛邊不拉長）、墨色的標楷體、
    /// 標題底下刷一筆朱紅；這一步完成時布染成朱紅（跟選單裡選到的布一樣）
    /// </summary>
    void DrawCloth(Rect panel)
    {
        var cloth = MenuSkin.Cloth;
        clothStyle ??= new GUIStyle { border = new RectOffset(56, 56, 40, 40) };
        clothStyle.normal.background = cloth.texture;
        bool done = finished || completed;
        Color ink = MenuSkin.Ink, faint = new Color(ink.r, ink.g, ink.b, .62f);
        // 淡淡的影子，再疊上布
        GUI.color = new Color(0f, 0f, 0f, .28f);
        GUI.Box(new Rect(panel.x + 4f, panel.y + 5f, panel.width, panel.height), GUIContent.none, clothStyle);
        GUI.color = done ? MenuSkin.ClothChosen : MenuSkin.ClothNormal;
        GUI.Box(panel, GUIContent.none, clothStyle);
        GUI.color = Color.white;

        float x = panel.x, y = panel.y, w = panel.width;
        if (finished)
        {
            Stroke(new Rect(x + w * .5f - 110f, y + 52f, 220f, 18f));
            GUI.Label(new Rect(x, y + 26f, w, 36f), "教學完成", Ink(28, ink, true));
            GUI.Label(new Rect(x, y + 76f, w, 26f), FinishedHint, Ink(18, ink, false));
            return;
        }
        var s = steps[index];
        GUI.Label(new Rect(x + 40f, y + 22f, w - 80f, 22f), StepProgress, InkLeft(15, faint));
        Stroke(new Rect(x + w * .5f - 70f, y + 30f, 140f, 12f));
        GUI.Label(new Rect(x, y + 20f, w, 24f), s.title, Ink(20, done ? ink : MenuSkin.Cinnabar, true));
        Fit(new Rect(x + 30f, y + 45f, w - 60f, 36f), completed && !unreachable ? "完成！" : s.keys(), Ink(24, ink, true));
        float tabs = WeaponChapter >= 0 ? TabsHeight : 0f;
        if (tabs > 0f) DrawWeaponTabs(new Rect(x + 40f, panel.yMax - 41f - tabs + 4f, w - 80f, TabsHeight - 10f), ink);
        Fit(new Rect(x + 30f, y + 79f, w - 60f, panel.height - 118f - tabs), unreachable ? "目前的操作方式沒有這個按鍵，可以到「設定」綁定" : s.hint, Ink(17, ink, false));
        Fit(new Rect(x + 40f, panel.yMax - 41f, w - 80f, 20f), SkipHint, Ink(13, faint, false));
    }

    static void Fit(Rect box, string text, GUIStyle face)
    {
        var content = new GUIContent(text);
        int normal = face.fontSize;
        float width = face.CalcSize(content).x;
        if (width > box.width) face.fontSize = Mathf.Max(10, Mathf.FloorToInt(normal * box.width / width));
        GUI.Label(box, content, face);
        face.fontSize = normal;
    }

    /// <summary>標題底下那一筆朱紅（主畫面選到選項時後面那一筆）</summary>
    static void Stroke(Rect r)
    {
        var brush = MenuSkin.BrushStroke;
        if (brush == null) return;
        GUI.color = new Color(MenuSkin.Cinnabar.r, MenuSkin.Cinnabar.g, MenuSkin.Cinnabar.b, .35f);
        GUI.DrawTexture(r, brush, ScaleMode.StretchToFill);
        GUI.color = Color.white;
    }

    [System.NonSerialized] GUIStyle clothStyle, inkStyle, inkLeft;

    GUIStyle Ink(int size, Color color, bool bold)
    {
        inkStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
        if (MenuSkin.Font != null) inkStyle.font = MenuSkin.Font;
        inkStyle.fontSize = size;
        inkStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        inkStyle.normal.textColor = color;
        return inkStyle;
    }

    GUIStyle InkLeft(int size, Color color)
    {
        inkLeft ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
        if (MenuSkin.Font != null) inkLeft.font = MenuSkin.Font;
        inkLeft.fontSize = size;
        inkLeft.normal.textColor = color;
        return inkLeft;
    }

    static GUIStyle style, left;
    static GUIStyle Left(GUIStyle s)
    {
        left ??= new GUIStyle(s) { alignment = TextAnchor.MiddleLeft };
        return left;
    }

    static GUIStyle Text(int size, Color color, bool bold)
    {
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
        style.fontSize = size;
        style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.normal.textColor = color;
        return style;
    }
}
