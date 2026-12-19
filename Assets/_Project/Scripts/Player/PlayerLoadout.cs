using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>玩家可以在鐵匠鋪換的武器組合</summary>
public enum WeaponLoadout
{
    /// <summary>大刀（原本的武器）：橫掃、範圍大，可以舉盾</summary>
    Greatsword,
    /// <summary>弓 + 小刀：右鍵瞄準、左鍵射箭，箭有 MaxArrows 支；射完只能用小刀（距離短、出手快）</summary>
    BowKnife,
    /// <summary>長槍：戳擊，打得最遠、範圍窄</summary>
    Spear,
}

/// <summary>
/// 玩家目前帶的武器（鐵匠鋪換）。自動掛在每個場景的玩家身上，選的武器和剩下的箭跨場景保留（只存在記憶體，不寫存檔）。
/// 不改戰鬥的程式，只調 PlayerCombat 現成的欄位：
///   - 判定的距離 / 範圍（hitForwardOffset、hitRadius）、每段的出手時間（stepWindup / stepSwing / stepRecovery）、傷害倍率（weaponDamageScale）
///   - 鐵匠鋪用虎皮、虎牙升級過（WeaponForge）：近戰和箭的傷害再乘上 WeaponForge.DamageScale，武器發橘光（WeaponForgeGlow）
///   - 弓：打開 PlayerCombat.bowMode（和維京村莊海戰同一套：右鍵瞄準、左鍵射箭），每射一支扣一支，射完自動換回近戰（小刀）
///     射出去的箭插在地上 / 牆上、或射中敵人掉在地上，走過去就撿回來（ArrowRecover / ArrowPickup），撿到箭會換回弓
///     右鍵按住瞄準：先從腰間的箭筒抽一支箭搭上弦，接著蓄力——畫面中央的大圓往內收，收到跟小圓重合時放箭最準、威力最大，
///     太早或太晚放都會變差；沒瞄準直接射（左鍵）會亂飄。射出去的箭換成 Resources/Weapons/JV_Arrow（真的箭的樣子）
///   - 外觀：小刀、長槍換掉手上的大刀模型（交給 PlayerWeaponPresenter 一樣聚合 / 散開）；弓換成 Resources/Weapons/JV_Bow
///   - 長槍雙手拿：平常槍放低在腰間、槍頭朝前稍微往上（右手在右腰後面、左手在肚子前面握著槍桿）；出招時雙手往前推（戳擊）
///   - 小刀有自己的三段招式（直刺、反手橫斬、反握下刺），都蓋在原本揮刀的動作上
///   - 小刀、長槍一直拿在手上：不播大刀那種聚合 / 散開的收刀特效（大刀照舊）
///   - 蓄力時右手把弓弦從弓上慢慢拉到臉頰旁（拉滿 = 兩個圓重合），弓弦跟著右手拉開；拉太久手會開始抖
/// 在有 VikingBoat 的關卡（船戰）不碰弓箭模式，交給船自己控制。
/// 打擊回饋：打中東西（近戰、盾擊、箭）時鏡頭輕微震一下、畫面頓一下（頓幀），有手把的話手把也震一下。
/// </summary>
[DefaultExecutionOrder(32000)] // 在 PlayerWeaponPresenter（31000）、PlayerArcherBow 擺完之後
[DisallowMultipleComponent]
public class PlayerLoadout : MonoBehaviour
{
    public const int MaxArrows = 40;   // 箭的上限，一開始就給滿（原本 100 → 50）
    /// <summary>
    /// 一支箭「一倍」的基本傷害 = 大刀揮砍的 0.8 倍（BowCombatRules.ArrowOfSlash）；拉弓的力道再乘 1.0 ~ 3 倍（ChargeTime 秒拉滿；沒瞄準直接射 1.0 倍）。
    /// 不含鐵匠鋪升級、角色傷害倍率
    /// </summary>
    float ArrowDamage => BowCombatRules.ArrowOfSlash * SlashBase(combat);

    /// <summary>大刀揮砍一下（連擊第一刀）的基本傷害：comboDamage[0] × 大刀的 0.6 倍。不含鐵匠鋪升級、角色傷害倍率</summary>
    static float SlashBase(PlayerCombat c) => (c != null && c.comboDamage != null && c.comboDamage.Length > 0 ? c.comboDamage[0] : 12f) * GreatswordStats.damage;

    /// <summary>大刀揮砍一下的實際傷害（含鐵匠鋪升級、角色傷害倍率）：跳劈、繞背斬、弓的傷害都以它為基準</summary>
    public static float SlashDamage(PlayerCombat c) => SlashBase(c) * WeaponForge.DamageScale * (c != null ? c.damageMultiplier : 1f);

    /// <summary>弓箭「一倍」攻擊的實際傷害 = 揮砍 × 0.8（含鐵匠鋪升級、角色傷害倍率）：弓的連擊技用來算傷害</summary>
    public static float OneXArrowDamage(PlayerCombat c) => SlashDamage(c) * BowCombatRules.ArrowOfSlash;
    /// <summary>拉弓力道 0（剛搭上弦）→ 1（拉滿）的傷害倍率</summary>
    // 蓄滿 = 沒蓄力的 3 倍（要蓄力 ChargeTime 秒）；弓的連擊技一次三支 ×1.6 合計還是比較痛
    const float DrawDamageMin = 1.0f, DrawDamageMax = 3f;

    public static WeaponLoadout Current { get; private set; } = WeaponLoadout.Greatsword;
    public static int Arrows { get; private set; } = MaxArrows;
    /// <summary>換了武器、或箭的數量變了</summary>
    public static event System.Action Changed;
    public static PlayerLoadout Instance { get; private set; }

    /// <summary>現在近戰用的是小刀（弓的箭射完了）</summary>
    public static bool UsingKnife => Current == WeaponLoadout.BowKnife && Arrows <= 0;
    public static bool HasArrows => Current == WeaponLoadout.BowKnife && Arrows > 0;

    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Current = WeaponLoadout.Greatsword;
        Arrows = MaxArrows;
        restockPending = false;
        BowUnlocked = false;
        ReboundKick = 0f;
        Loose = default;
        Fists = default;
        lastMelee = WeaponLoadout.Greatsword;
        Changed = null;
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => Attach();
        }
        Attach();
    }

    static void Attach()
    {
        foreach (var c in FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None))
            if (c.GetComponent<PlayerHealth>() != null && c.GetComponent<PlayerLoadout>() == null)
                c.gameObject.AddComponent<PlayerLoadout>();
    }

    /// <summary>武器的數值重新套一次（鐵匠鋪升級之後）</summary>
    public static void Refresh()
    {
        if (Instance != null) Instance.Apply();
        Changed?.Invoke();
    }

    /// <summary>手上 / 背上的弓模型（日式村莊的 JV_Bow；沒有就是 null）</summary>
    public GameObject BowModel => tripoBow;

    /// <summary>換武器。換成弓的時候箭補滿</summary>
    public static void Equip(WeaponLoadout loadout)
    {
        Current = loadout;
        if (loadout == WeaponLoadout.BowKnife) Arrows = MaxArrows;
        if (Instance != null) Instance.Apply();
        Changed?.Invoke();
    }

    // ---------------- 弓箭技能（投降的埋伏弓箭手把弓交給玩家） ----------------

    /// <summary>拿到弓箭技能了：可以用「切換武器」鍵（預設 Tab / 手把 RT）在近戰武器和弓之間切換</summary>
    public static bool BowUnlocked { get; private set; }
    static WeaponLoadout lastMelee = WeaponLoadout.Greatsword;
    float bowGrantedNotice = -100f, switchNotice = -100f;

    /// <summary>獲得弓箭技能：馬上換成弓、箭補滿</summary>
    public static void GrantBow()
    {
        BowUnlocked = true;
        if (Current != WeaponLoadout.BowKnife) lastMelee = Current;
        Equip(WeaponLoadout.BowKnife);
        if (Instance != null) Instance.bowGrantedNotice = Time.unscaledTime;
    }

    /// <summary>切到弓之前拿的近戰武器（存檔用）</summary>
    public static WeaponLoadout LastMelee => lastMelee;

    /// <summary>讀檔：武器、弓、箭換成存檔裡的（arrows &lt; 0 = 舊存檔，箭補滿）</summary>
    public static void RestoreSaved(WeaponLoadout current, WeaponLoadout melee, bool bowUnlocked, int arrows)
    {
        BowUnlocked = bowUnlocked;
        lastMelee = melee == WeaponLoadout.BowKnife ? WeaponLoadout.Greatsword : melee;
        Current = current == WeaponLoadout.BowKnife && !bowUnlocked ? lastMelee : current;
        Arrows = arrows < 0 ? MaxArrows : Mathf.Clamp(arrows, 0, MaxArrows);
        restockPending = false;   // 讀檔：照存檔裡的數量
        if (Instance != null) Instance.Apply();
        Changed?.Invoke();
    }

    static bool restockPending;

    /// <summary>重新開始（倒下重來、重新開始本關）：等玩家重生 / 場景重新載入好，箭補滿、之前射出去的箭全部清掉</summary>
    public static void RestockOnRestart() => restockPending = true;

    void Restock()
    {
        if (!restockPending) return;
        restockPending = false;
        ArrowPickup.ClearAll();
        Arrows = MaxArrows;
        Apply();   // 箭射完換成小刀的：換回弓
        Changed?.Invoke();
    }

    /// <summary>開新遊戲：大刀、沒有弓、箭補滿</summary>
    public static void ResetForNewGame() => RestoreSaved(WeaponLoadout.Greatsword, WeaponLoadout.Greatsword, false, MaxArrows);

    /// <summary>正式遊戲切換近戰和弓，快速遊戲與關卡模式可直接輪替三種武裝。切換不補箭。</summary>
    public static bool ToggleBow()
    {
        if (!BowUnlocked) return false;
        if (SaveSystem.FullLoadout)
        {
            Current = Current switch
            {
                WeaponLoadout.Greatsword => WeaponLoadout.BowKnife,
                WeaponLoadout.BowKnife => WeaponLoadout.Spear,
                _ => WeaponLoadout.Greatsword
            };
            lastMelee = Current == WeaponLoadout.Spear ? WeaponLoadout.Spear : WeaponLoadout.Greatsword;
        }
        else if (Current == WeaponLoadout.BowKnife) Current = lastMelee;
        else { lastMelee = Current; Current = WeaponLoadout.BowKnife; }
        if (Instance != null) { Instance.Apply(); Instance.switchNotice = Time.unscaledTime; }
        Changed?.Invoke();
        return true;
    }

    void UpdateWeaponSwitch()
    {
        if (!BowUnlocked || boatLevel || Dead || GameUI.OverlayOpen || Cursor.lockState != CursorLockMode.Locked) return;
        if (!InputBindings.Pressed(GameAction.SwitchWeapon)) return;
        if (combat.IsAttacking || combat.IsShieldCountering || (GetComponent<ThirdPersonController>()?.SwordFootwork ?? false)
            || WeaponSkillGate.Busy(gameObject)) return;   // 出招、蓄力、瞄準中不換：動作不會被切斷，也不會拿別的武器放出這一招
        if (ToggleBow())
            GameAudio.Play("SFX/RPG/clothBelt2", transform.position, 0.7f, Current == WeaponLoadout.BowKnife ? 1.25f : 0.95f, 0.05f, 1f, 20f);
    }

    void DrawBowSkillNotice()
    {
        float since = Time.unscaledTime - bowGrantedNotice;
        if (since < 5f)
        {
            float a = Mathf.Clamp01(5f - since);
            GameUI.Banner("獲得技能：弓箭", new Color(1f, 0.85f, 0.45f), a);
            var r = new Rect(0f, Screen.height * 0.32f + 46f, Screen.width, 30f);
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            st.normal.textColor = new Color(1f, 1f, 1f, a);
            GUI.Label(r, $"【{InputBindings.DisplayName(GameAction.SwitchWeapon)}】切換刀 / 弓　【{InputBindings.DisplayName(GameAction.Block)}】按住瞄準、【{InputBindings.DisplayName(GameAction.Attack)}】射箭", st);
            return;
        }
        since = Time.unscaledTime - switchNotice;
        if (since < 1.2f)
        {
            string name = Current == WeaponLoadout.BowKnife ? (Arrows > 0 ? "弓" : "小刀（沒有箭了）") : Current == WeaponLoadout.Spear ? "長槍" : "大刀";
            var r = new Rect(0f, Screen.height * 0.72f, Screen.width, 30f);
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
            st.normal.textColor = new Color(1f, 0.92f, 0.7f, Mathf.Clamp01((1.2f - since) * 2f));
            GUI.Label(r, name, st);
        }
    }

    /// <summary>撿回地上的箭（ArrowPickup）：拿著弓、箭還沒滿才收；箭射完換成小刀的時候撿到會換回弓。回傳 true = 收下了</summary>
    public static bool AddArrows(int count)
    {
        if (Current != WeaponLoadout.BowKnife || Arrows >= MaxArrows || count <= 0) return false;
        bool wasEmpty = Arrows <= 0;
        int before = Arrows;
        Arrows = Mathf.Min(MaxArrows, Arrows + count);
        if (Instance != null && wasEmpty) Instance.Apply(); // 小刀 → 弓
        ItemToast.Show("箭", Arrows - before, $"撿回來了　{Arrows} / {MaxArrows}");   // 跟其他拿到東西的提示同一套（連著撿會合在一起）
        Changed?.Invoke();
        return true;
    }

    // ---------------- 各武器的數值（相對原本大刀的判定 / 出手時間） ----------------

    enum Melee { Greatsword, Knife, Spear }

    struct Stats
    {
        public float offset, radius, time, damage;
        public Stats(float offset, float radius, float time, float damage) { this.offset = offset; this.radius = radius; this.time = time; this.damage = damage; }
    }

    // 原本：判定中心在前方 1.3 m、半徑 1.4 m（最遠 2.7 m）
    static readonly Stats GreatswordStats = new Stats(1.25f, 1.15f, 1f, .6f);   // 揮砍傷害 ×0.6   // 前方 1.6 m、半徑 1.6 m：最遠約 3.2 m，比原本多 0.5 m
    static readonly Stats KnifeStats = new Stats(0.72f, 0.75f, 0.6f, 0.42f);    // 最遠約 2 m；出手快 40%、每下傷害 42%（原本 70%，再 ×0.6）
    // time = 出手時間的倍率（相對大刀），乘在 PlayerCombat.attackSpeed（全部武器共用的攻擊速度，現在 1.3 倍）上面
    static readonly Stats SpearStats = new Stats(2.15f, 0.85f, 0.8f, 0.68f);   // 前方 2.8 m、半徑 1.2 m：1.6 ~ 4.0 m，左右窄；比大刀快 20%（再乘攻擊速度 1.3，約原本的 1.6 倍）、每下傷害 68%（原本 85%，普攻再 ×0.8）

    static Stats StatsFor(Melee m) => m == Melee.Knife ? KnifeStats : m == Melee.Spear ? SpearStats : GreatswordStats;

    static Melee MeleeFor(WeaponLoadout w) => w == WeaponLoadout.Spear ? Melee.Spear : w == WeaponLoadout.BowKnife ? Melee.Knife : Melee.Greatsword;

    // ---------------- 玩家身上 ----------------

    PlayerCombat combat;
    PlayerWeaponPresenter presenter;
    PlayerArcherBow archerBow;
    Animator animator;
    bool boatLevel, managingBow;

    float baseOffset, baseRadius;
    bool baseCaptured;
    float baseAttackSpeed = -1f;

    Renderer[] saberRenderers;
    Transform tip;
    Vector3 tipRest;
    bool tipCaptured;
    readonly Dictionary<Melee, GameObject> weapons = new Dictionary<Melee, GameObject>();
    readonly Dictionary<Melee, Vector3> weaponTips = new Dictionary<Melee, Vector3>();
    Melee shownMelee = Melee.Greatsword;

    GameObject tripoBow;
    Renderer erikaBow;

    float attackStart = -1f, swingAt = -1f, thrustWeight;
    Vector3 spearRestPos, knifeRestPos;
    Quaternion spearRestRot, knifeRestRot;
    float knifeWeight;
    Vector3 knifeUpper, knifeFore, knifeBlade;
    float knifeLean, knifeTwist;
    Transform spine;
    Texture2D bowIcon, arrowIcon, knifeIcon;
    int swingIndex;
    Transform upperArm, foreArm, hand;
    float notice = -1f;
    GUIStyle hudStyle;

    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    void Awake()
    {
        Instance = this;
        combat = GetComponent<PlayerCombat>();
        if (GetComponent<WeaponForgeGlow>() == null) gameObject.AddComponent<WeaponForgeGlow>(); // 升級過的武器發橘光
        if (GetComponent<BladeRebound>() == null) gameObject.AddComponent<BladeRebound>();       // 砍到石頭、木頭、牆壁：刀被彈回來
        if (GetComponent<AttackFlow>() == null) gameObject.AddComponent<AttackFlow>();           // 攻擊輸入緩衝：招式一個接一個
        if (GetComponent<FinisherForm>() == null) gameObject.AddComponent<FinisherForm>();
        if (GetComponent<PlayerDynamicBones>() == null) gameObject.AddComponent<PlayerDynamicBones>(); // 頭髮、尾巴用 Dynamic Bone 晃動       // 第三刀：兩腳內收、大刀拉到背後再劈
        // 翻滾距離（蓋掉 ThirdPersonController 的 rollDistance；翻滾時間、無敵時間不變）
        var move = GetComponent<ThirdPersonController>();
        if (move != null && !move.aiControlled) move.rollDistance = rollDistance;
        presenter = GetComponentInChildren<PlayerWeaponPresenter>(true);
        archerBow = GetComponent<PlayerArcherBow>();
        combat.OnSwing += i => { swingAt = Time.time; swingIndex = i; };
        combat.OnBowShot += OnBowShot;

        combat.OnArrowSpawned += OnArrowSpawned;
    }

    [Tooltip("翻滾距離 (m)，開場時蓋掉 ThirdPersonController 的 rollDistance（原本 3.8）")]
    [Min(0.5f)] public float rollDistance = 4.8f;

    [Header("長槍第三下：單手戳")]
    [Tooltip("判定中心往前推的倍數（判定球也放大，近的照樣打得到）")]
    public float spearFinisherReach = 1.25f, spearFinisherRadius = 1.4f;
    [Tooltip("傷害倍數")]
    public float spearFinisherDamage = 1.5f;

    // ---------------- 打擊回饋 ----------------

    /// <summary>
    /// 這一下是刀 / 長槍砍到的（不是射箭）：PlayerHitFeedback 用來決定頓幀要不要加上「砍進去變慢」「抽出來變慢」兩段
    /// （CombatHitStop.BladeEnter* / BladeExit*）。頓幀本身統一由 CombatHitStop 管
    /// </summary>
    public static bool BladeHit => Instance != null && !(Current == WeaponLoadout.BowKnife && Arrows > 0 && Instance.combat != null && Instance.combat.IsAimingBow);

    PlayerShieldBowAnimator shieldBow;
    static readonly int BowDrawHash = Animator.StringToHash("BowDraw");

    /// <summary>
    /// 拉弓瞄準時，PlayerShieldBowAnimator 的 BowDraw（Mixamo 的拉弓）會從第 0 格播起：前半段是動畫自己伸手拿箭、轉身，
    /// 跟這裡用程式擺的抽箭 / 拉弦手臂打架，每次一開始拉弓動作都會跑掉一下。弓與小刀的手臂全部由這裡擺，
    /// 所以直接跳到「拉滿弓」那一格（全身的站姿），交叉淡入，不播前面那段。放箭（播放速度 > 1.2）不動。
    /// </summary>
    void SnapBowDrawPose()
    {
        if (!managingBow || boatLevel || !(combat.IsAimingBow || PreviewAimPose)) return;
        if (animator == null) animator = presenter != null ? presenter.GetComponentInChildren<Animator>(true) : GetComponentInChildren<Animator>(true);
        if (shieldBow == null) shieldBow = GetComponent<PlayerShieldBowAnimator>();
        if (animator == null || shieldBow == null || !animator.isActiveAndEnabled || animator.speed > 1.2f) return;
        float full = shieldBow.bowFullDraw;
        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == BowDrawHash && next.normalizedTime < full - 0.03f) animator.CrossFade(BowDrawHash, 0.12f, 0, full);
        }
        else
        {
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            if (cur.shortNameHash == BowDrawHash && cur.normalizedTime < full - 0.03f) animator.Play(BowDrawHash, 0, full);
        }
    }

    void Update()
    {
        TrackSpearFinisher();
        if (shieldBow == null) shieldBow = GetComponent<PlayerShieldBowAnimator>();
        if (shieldBow != null) shieldBow.keepLocomotionWhileAiming = managingBow && !boatLevel;   // 拉弓時維持平常的身高和走路動畫
        SnapBowDrawPose();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (guardHooked && combat != null) combat.OnSwordSidestep -= GuardPushed;
        if (health != null) { health.OnDied -= RestockOnRestart; health.OnRespawned -= Restock; }
    }

    void Start()
    {
        boatLevel = FindFirstObjectByType<VikingBoat>() != null;
        Apply();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (health != null) { health.OnDied += RestockOnRestart; health.OnRespawned += Restock; }
        Restock();   // 倒下後重新載入場景的（孤島、道場）在這裡補
    }

    float baseHipSpread, baseArrowSpeed;

    void CaptureBase()
    {
        if (baseCaptured) return;
        baseCaptured = true;
        baseOffset = combat.hitForwardOffset;
        baseRadius = combat.hitRadius;
        baseHipSpread = combat.hipFireSpread;
        baseArrowSpeed = combat.arrowSpeed;
    }

    /// <summary>依目前的武器設定判定、出手時間、外觀、弓箭模式</summary>
    void Apply()
    {
        CaptureBase();
        var melee = MeleeFor(Current);
        ApplyHitStats();
        combat.arrowDamage = Current == WeaponLoadout.BowKnife ? ArrowDamage * WeaponForge.DamageScale : 0f;
        combat.hideBowHint = !boatLevel; // 「只有射中船上的弓箭手才有效」是船戰的說明，這裡的弓不用
        ApplyTiming();

        if (!boatLevel)
        {
            bool wantBow = HasArrows;
            if (wantBow != combat.bowMode)
            {
                if (!wantBow) StopAiming();
                combat.bowMode = wantBow;
            }
            managingBow = wantBow;
            if (!wantBow) ResetBowTuning();
        }
        ShowMelee(melee);
    }

    bool spearFinisher;

    /// <summary>判定距離、範圍、傷害：長槍第三下（單手戳）戳得更遠、更痛</summary>
    void ApplyHitStats()
    {
        var s = StatsFor(MeleeFor(Current));
        bool fin = spearFinisher && Current == WeaponLoadout.Spear;
        combat.hitForwardOffset = baseOffset * s.offset * (fin ? spearFinisherReach : 1f);
        combat.hitRadius = baseRadius * s.radius * (fin ? spearFinisherRadius : 1f);
        // 鐵匠鋪升級過（虎皮、虎牙）：每種武器都多一點傷害
        combat.weaponDamageScale = s.damage * WeaponForge.DamageScale * (fin ? spearFinisherDamage : 1f);
    }

    /// <summary>長槍第三下出招中就換成單手戳的判定，出完換回來</summary>
    void TrackSpearFinisher()
    {
        bool fin = Current == WeaponLoadout.Spear && combat.IsAttacking && swingIndex % 3 == 2
                   && !combat.IsAirSlash && !combat.IsPlunging && !combat.IsDashSlash;
        if (fin == spearFinisher) return;
        spearFinisher = fin;
        if (baseCaptured) ApplyHitStats();
    }

    /// <summary>
    /// 出手快慢以隊友的攻擊速度（PlayerCombat.attackSpeed）為主：抬手、揮刀、收招和揮刀動畫都照它一起變快，判定跟畫面同步。
    /// 武器的倍率（長槍、小刀比大刀快）乘在它上面，不再自己改每一段的時間（以前直接縮短 stepWindup 這些，動畫不知道、會對不上）
    /// </summary>
    void ApplyTiming()
    {
        if (baseAttackSpeed < 0f) baseAttackSpeed = combat.attackSpeed;
        float k = StatsFor(MeleeFor(Current)).time;
        combat.attackSpeed = baseAttackSpeed / Mathf.Max(0.1f, k);
    }

    /// <summary>技能一次射好幾支箭：射幾支扣幾支（箭射完一樣換成小刀）。不管箭的場景（沒有拿弓 / 沒有 PlayerLoadout）不扣</summary>
    public static void SpendArrows(int count)
    {
        if (Instance == null || count <= 0 || !Instance.managingBow) return;
        Arrows = Mathf.Max(0, Arrows - count);
        if (Arrows == 0)
        {
            Instance.notice = Time.unscaledTime;
            Instance.Apply();
        }
        Changed?.Invoke();
    }

    /// <summary>技能現在還能射幾支箭（不管箭的場景 = 不限）</summary>
    public static int ArrowsAvailable => Instance != null && Instance.managingBow ? Arrows : int.MaxValue;

    void OnBowShot()
    {
        if (!managingBow) return;
        // 沒瞄準直接射：弓舉起來一下（平常的站立 / 走路動畫不變）
        if (!combat.IsAimingBow && !boatLevel) hipShotUntil = Time.time + 0.35f;
        Arrows = Mathf.Max(0, Arrows - 1);
        if (Arrows == 0)
        {
            notice = Time.unscaledTime;
            GameAudio.Play("SFX/RPG/drawKnife2", transform.position, 0.8f, 1.1f, 0f, 0f);
            Apply(); // 箭射完：關掉弓箭模式，換成小刀
        }
        Changed?.Invoke();
    }

    /// <summary>還在瞄準時關掉弓箭模式：鏡頭、瞄準狀態要一起收回來（PlayerCombat 的瞄準只在弓箭模式裡更新）</summary>
    void StopAiming()
    {
        if (!combat.IsAimingBow) return;
        var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.SetAiming(false, transform);
        typeof(PlayerCombat).GetField("<IsAimingBow>k__BackingField", Private)?.SetValue(combat, false);
        var evt = typeof(PlayerCombat).GetField("OnBowAim", Private)?.GetValue(combat) as System.Action<bool>;
        evt?.Invoke(false);
    }

    // ---------------- 外觀：近戰武器 ----------------

    void ShowMelee(Melee melee)
    {
        if (presenter == null || presenter.BladePivot == null) return;
        var pivot = presenter.BladePivot;
        var field = typeof(PlayerWeaponPresenter).GetField("weaponRenderers", Private);
        if (saberRenderers == null)
        {
            // 第一次：記下原本大刀的網格（PlayerWeaponPresenter 自己也會找一次，這裡用同樣的規則）
            var list = new List<Renderer>();
            foreach (var r in pivot.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer) && !(r is LineRenderer)) list.Add(r);
            saberRenderers = list.ToArray();
            tip = presenter.BladeTip;
        }
        if (tip != null && !tipCaptured)
        {
            tipCaptured = true;
            tipRest = tip.localPosition;
        }

        bool drawn = presenter.IsDrawn;
        GameObject want = melee == Melee.Greatsword ? null : GetWeapon(melee, pivot);
        foreach (var kv in weapons) if (kv.Value != null) kv.Value.SetActive(kv.Key == melee);
        foreach (var r in saberRenderers)
        {
            if (r == null) continue;
            bool on = want == null && drawn;
            r.enabled = on;
            r.forceRenderingOff = !on;
        }

        Renderer[] shown = saberRenderers;
        if (want != null)
        {
            shown = want.GetComponentsInChildren<Renderer>(true);
            foreach (var r in shown) { r.enabled = drawn; r.forceRenderingOff = !drawn; }
        }
        field?.SetValue(presenter, shown); // 聚合 / 散開、溶解效果都改成作用在現在的武器上
        if (tip != null) tip.localPosition = want != null && weaponTips.TryGetValue(melee, out var t) ? t : tipRest;
        shownMelee = melee;
    }

    GameObject GetWeapon(Melee melee, Transform pivot)
    {
        if (weapons.TryGetValue(melee, out var existing) && existing != null) return existing;
        var prefab = Resources.Load<GameObject>(melee == Melee.Knife ? "Weapons/JV_Knife" : "Weapons/JV_Spear");
        if (prefab == null)
        {
            Debug.LogWarning($"[PlayerLoadout] 找不到 Resources/Weapons 裡的 {melee}（日式村莊的 Builder 會建立），先用原本的大刀");
            return null;
        }
        var go = Instantiate(prefab, pivot, false);
        go.name = $"Loadout_{melee}";
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = pivot.gameObject.layer;

        // 武器模型沿 +Y（握把在原點）；轉成跟原本刀身同一個方向（握把 → 刀尖）
        Vector3 bladeDir = tip != null ? pivot.InverseTransformPoint(tip.parent.TransformPoint(tipRest)).normalized : Vector3.forward;
        if (bladeDir.sqrMagnitude < 0.5f) bladeDir = Vector3.forward;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, bladeDir);
        go.transform.localScale = Vector3.one / Mathf.Max(0.0001f, pivot.lossyScale.x); // 模型是公尺，掛點可能有縮放
        if (melee == Melee.Spear) { spearRestPos = go.transform.localPosition; spearRestRot = go.transform.localRotation; }
        if (melee == Melee.Knife) { knifeRestPos = go.transform.localPosition; knifeRestRot = go.transform.localRotation; }
        var tipMarker = go.transform.Find("Tip");
        if (tip != null && tipMarker != null) weaponTips[melee] = tip.parent.InverseTransformPoint(tipMarker.position);
        weapons[melee] = go;
        return go;
    }

    // ---------------- 每幀 ----------------

    void LateUpdate()
    {
        if (combat == null) return;
        UpdateWeaponSwitch();

        // 換關卡 / 船戰之後弓箭模式被別人關掉了：恢復成小刀以外的狀態一致
        if (!boatLevel && managingBow && !combat.bowMode) managingBow = false;

        var melee = MeleeFor(Current);
        if (melee != shownMelee) ShowMelee(melee);
        if (holster == HolsterPhase.None || holster == HolsterPhase.Drawing && holsterT >= RevealAt) KeepWeaponInHand(melee);
        TrackAttack(melee);
        UpdateSpearThrust(melee);
        UpdateSpearGuard(melee);
        ApplyFists();
        ApplyLooseSpear(melee);   // 最後：槍掛在手底下，手擺完再把槍放到要的地方
        UpdateKnifeMoves(melee);
        UpdateBowModel();
        UpdateArrowDraw();
        UpdateBowString();
        UpdateHolster(melee);
        HookArc();
    }

    // ---------------- 刀氣（AnimeSwordArc）照手上真正的武器畫 ----------------

    AnimeSwordArc arc;
    /// <summary>長槍的刀氣只畫槍頭那一段（從槍尖往後這麼長）：整支槍那麼長的刀氣會把人整個蓋住</summary>
    const float SpearArcReach = 0.85f;

    /// <summary>
    /// 刀氣接到這裡：拿長槍 / 小刀時照手上那把武器畫（不是藏起來的大刀）；
    /// 取樣時間改到所有擺姿勢的程式之後（ArcLateSampler），刀氣才會貼著畫面上的刀
    /// </summary>
    void HookArc()
    {
        if (arc != null) return;
        arc = GetComponent<AnimeSwordArc>() ?? GetComponentInChildren<AnimeSwordArc>(true);
        if (arc == null) return;
        arc.bladeOverride = ArcBlade;
        var late = arc.GetComponent<ArcLateSampler>() ?? arc.gameObject.AddComponent<ArcLateSampler>();
        late.arc = arc;
    }

    /// <summary>拿長槍 / 小刀時：武器的握把端（長槍是槍頭那一段的後端）、尖端（Tip）現在在哪。拿大刀時回傳 false，照原本的刀身</summary>
    bool ArcBlade(out Vector3 hilt, out Vector3 tip)
    {
        hilt = tip = default;
        var melee = MeleeFor(Current);
        if (melee == Melee.Greatsword || !weapons.TryGetValue(melee, out var go) || go == null || !go.activeInHierarchy) return false;
        var tipMarker = go.transform.Find("Tip");
        if (tipMarker == null) return false;
        Vector3 grip = go.transform.position, tipW = tipMarker.position;
        Vector3 axis = tipW - grip;
        float len = axis.magnitude;
        if (len < 0.05f) return false;
        tip = tipW;
        hilt = melee == Melee.Spear ? tipW - axis / len * Mathf.Min(len, SpearArcReach) : grip;
        return true;
    }

    // ---------------- 收武器 / 拿出武器（劇情動作：喝藥、睡覺、看書…） ----------------

    static readonly HashSet<Object> holsterOwners = new HashSet<Object>();

    /// <summary>
    /// 開始做劇情動作之前呼叫：右手的武器（大刀、小刀、長槍）先收起來（手往左腰 / 背後一收、武器消失），
    /// 左手的弓也背到背上。owner 是誰要求的（好幾個同時要求也可以）。
    /// </summary>
    public static void Holster(Object owner) => holsterOwners.Add(owner);

    /// <summary>instant = 不做收武器的手勢，這一幀就收好（拉索：手要馬上丟出鉤爪）</summary>
    public static void Holster(Object owner, bool instant)
    {
        holsterOwners.Add(owner);
        if (instant) instantHolsterOwners.Add(owner);
    }

    /// <summary>劇情動作做完：再把武器拿出來（手從腰間 / 背後拔出來，原本拿在手上的才拿）</summary>
    public static void Unholster(Object owner)
    {
        holsterOwners.Remove(owner);
        instantHolsterOwners.Remove(owner);
    }

    static readonly HashSet<Object> instantHolsterOwners = new HashSet<Object>();

    /// <summary>武器收好了（測試用、等收好再做動作用）</summary>
    public static bool WeaponsAway { get; private set; }

    enum HolsterPhase { None, Sheathing, Away, Drawing }
    HolsterPhase holster;
    float holsterT;
    bool hadRight, hadBow;
    Transform hipsBoneH, chestBoneH;
    const float SheatheTime = 0.45f, DrawTime = 0.5f, HideAt = 0.7f, RevealAt = 0.22f;

    void UpdateHolster(Melee melee)
    {
        holsterOwners.RemoveWhere(o => o == null);
        instantHolsterOwners.RemoveWhere(o => o == null || !holsterOwners.Contains(o));
        bool want = holsterOwners.Count > 0;
        bool instant = instantHolsterOwners.Count > 0;
        float dt = Time.deltaTime;
        switch (holster)
        {
            case HolsterPhase.None:
                if (!want) return;
                hadRight = presenter != null && presenter.IsDrawn;
                hadBow = tripoBow != null && tripoBow.activeSelf;
                holster = HolsterPhase.Sheathing;
                holsterT = 0f;
                if (instant || !hadRight && !hadBow) { HideWeapons(true); holster = HolsterPhase.Away; WeaponsAway = true; }
                break;
            case HolsterPhase.Sheathing:
                if (instant) { HideWeapons(true); holster = HolsterPhase.Away; WeaponsAway = true; break; }
                holsterT += dt / SheatheTime;
                if (holsterT >= HideAt) HideWeapons(true);
                if (holsterT >= 1f) { holster = HolsterPhase.Away; WeaponsAway = true; }
                break;
            case HolsterPhase.Away:
                HideWeapons(true);
                if (!want)
                {
                    WeaponsAway = false;
                    holster = hadRight || hadBow ? HolsterPhase.Drawing : HolsterPhase.None;
                    holsterT = 0f;
                }
                break;
            case HolsterPhase.Drawing:
                if (want && instant) { HideWeapons(true); holster = HolsterPhase.Away; WeaponsAway = true; break; }
                if (want) { holster = HolsterPhase.Sheathing; holsterT = 1f - holsterT; break; }
                bool before = holsterT < RevealAt;
                holsterT += dt / DrawTime;
                if (before && holsterT >= RevealAt) RevealWeapons(melee);
                else if (holsterT < RevealAt) HideWeapons(true);
                if (holsterT >= 1f) holster = HolsterPhase.None;
                break;
        }
        PoseHolster(melee);
    }

    void HideWeapons(bool hide)
    {
        if (!hide) return;
        if (presenter != null && presenter.IsDrawn) presenter.SheatheNow();
        if (tripoBow != null && tripoBow.activeSelf) tripoBow.SetActive(false);
        if (bowString != null) bowString.enabled = false;
    }

    void RevealWeapons(Melee melee)
    {
        if (hadRight && presenter != null)
        {
            if (melee == Melee.Greatsword) presenter.DrawForSeconds(1.2f); // 大刀照原本的方式聚合出來，過一下再收
            else presenter.SetDrawnImmediate(true);
        }
        if (hadBow && tripoBow != null) tripoBow.SetActive(true);
        if (bowString != null) bowString.enabled = true;
    }

    /// <summary>
    /// 收 / 拔的手勢：右手往左腰（刀）或右肩後面（長槍）伸過去再回來；拿弓的左手往左肩後面伸。
    /// 收的時候手伸過去、武器消失、手回來；拔的時候手從那裡拔出來、武器出現、手回到原本的姿勢
    /// </summary>
    void PoseHolster(Melee melee)
    {
        if (holster != HolsterPhase.Sheathing && holster != HolsterPhase.Drawing) return;
        if (animator == null || !animator.isHuman) return;
        if (hipsBoneH == null) { hipsBoneH = animator.GetBoneTransform(HumanBodyBones.Hips); chestBoneH = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine); }
        if (rArmBone == null)
        {
            rArmBone = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rForeBone = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
        if (lUpperArm == null) { lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); lForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); }
        if (leftHand == null) leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (hipsBoneH == null || chestBoneH == null) return;
        float t = Mathf.Clamp01(holsterT);
        // 收：0 → HideAt 伸過去、停一下、再回來；拔：一開始就在那裡（很快混進去），拔出來、慢慢回到原本的姿勢
        float k = holster == HolsterPhase.Sheathing
            ? (t < 0.55f ? Mathf.SmoothStep(0f, 1f, t / 0.55f) : t < HideAt + 0.05f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - HideAt - 0.05f) / (0.95f - HideAt)))
            : (t < 0.12f ? Mathf.SmoothStep(0f, 1f, t / 0.12f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.12f) / 0.88f));
        if (k <= 0.001f) return;
        Vector3 up = Vector3.up, fwd = transform.forward, side = transform.right;
        if (hadRight && rArmBone != null && rForeBone != null && rHandBone != null)
        {
            Vector3 at = melee == Melee.Spear
                ? chestBoneH.position + up * 0.28f - fwd * 0.12f + side * 0.12f      // 長槍：背到右肩後面
                : hipsBoneH.position - side * 0.14f + fwd * 0.14f + up * 0.02f;      // 刀：插回左腰
            TwoBoneIK(rArmBone, rForeBone, rHandBone, at, rArmBone.position - up * 0.4f + side * 0.45f - fwd * 0.1f, k);
        }
        if (hadBow && lUpperArm != null && lForeArm != null && leftHand != null)
        {
            Vector3 at = chestBoneH.position + up * 0.3f - fwd * 0.16f - side * 0.1f; // 弓背到左肩後面
            TwoBoneIK(lUpperArm, lForeArm, leftHand, at, lUpperArm.position - up * 0.4f - side * 0.45f - fwd * 0.1f, k);
        }
    }

    static FieldInfo drawUntilField, skillDrawField;
    PlayerHealth health;

    bool Dead
    {
        get
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            return health != null && health.IsDead;
        }
    }

    /// <summary>技能（VoidRend）正在用手上的武器：這時候不擺持槍的姿勢</summary>
    bool SkillDrawing
    {
        get
        {
            if (presenter == null) return false;
            skillDrawField ??= typeof(PlayerWeaponPresenter).GetField("skillDrawActive", Private);
            return skillDrawField != null && (bool)skillDrawField.GetValue(presenter);
        }
    }

    /// <summary>
    /// 大刀、小刀、長槍一直拿在手上：沒拿著就直接放到手上（不播聚合的特效），
    /// 並且一直延後 PlayerWeaponPresenter 收刀的時間（不會散成霧收起來）。拿弓的時候照原本的。
    /// 大刀在過場（萬劍歸宗、僧侶修行）裡照過場收起來。
    /// </summary>
    void KeepWeaponInHand(Melee melee)
    {
        if (presenter == null || combat.bowMode || Dead) return;
        if (melee == Melee.Greatsword && (InkboundFinale.InSequence || MonkLessonCutscene.Running)) return;
        if (!presenter.IsDrawn) presenter.SetDrawnImmediate(true);
        drawUntilField ??= typeof(PlayerWeaponPresenter).GetField("drawUntilUnscaledTime", Private);
        if (drawUntilField != null && (float)drawUntilField.GetValue(presenter) < Time.unscaledTime + 1f)
            drawUntilField.SetValue(presenter, Time.unscaledTime + 1f);
    }

    /// <summary>
    /// 兩節骨頭的 IK：把 a → b → c（上臂、前臂、手）擺成 c 到 target，手肘往 pole 那邊彎。
    /// </summary>
    static void TwoBoneIK(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float w)
    {
        if (a == null || b == null || c == null || w <= 0.001f) return;
        float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
        Vector3 toT = target - a.position;
        if (la < 1e-4f || lb < 1e-4f || toT.sqrMagnitude < 1e-6f) return;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
        Vector3 dirT = toT.normalized;
        Vector3 toP = Vector3.ProjectOnPlane(pole - a.position, dirT);
        if (toP.sqrMagnitude < 1e-6f) toP = Vector3.ProjectOnPlane(Vector3.down, dirT);
        toP.Normalize();
        float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
        Vector3 elbow = a.position + (dirT * cosA + toP * Mathf.Sqrt(1f - cosA * cosA)) * la;
        Aim(a, b, elbow - a.position, w);
        Aim(b, c, target - b.position, w);
    }

    // ---------------- 出招的進度 ----------------

    bool attacking;
    /// <summary>這一刀是跳劈：落地後（IsPlunging 已經關掉）剩下的半刀和收招也還算跳劈，長槍不會突然換成單手戳</summary>
    bool plungeLatch;
    float plungeLatchSwing = -1f;

    void TrackAttack(Melee melee)
    {
        if (combat.IsPlunging) { plungeLatch = true; plungeLatchSwing = swingAt; }
        else if (!combat.IsAttacking || swingAt != plungeLatchSwing) plungeLatch = false;
        attacking = melee != Melee.Greatsword && combat.IsAttacking && !combat.IsAirSlash && !combat.IsPlunging && !combat.IsDashSlash && !plungeLatch;
        if (attacking && attackStart < 0f) attackStart = Time.time;
        if (!attacking) attackStart = -1f;
        if (animator == null) animator = presenter != null ? presenter.GetComponentInChildren<Animator>(true) : GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman && upperArm == null)
        {
            upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            spine = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
        }
    }

    /// <summary>
    /// 這一段出招進行到哪：OnSwing 在抬手「之前」發出，之後依序是抬手（windup）、出手（swing）、收招（recovery）。
    /// pull / strike / recover 都是 0 ~ 1。還沒出第一招時回傳 false。
    /// </summary>
    bool Phase(out int index, out float pull, out float strike, out float recover)
    {
        index = swingIndex;
        pull = strike = recover = 0f;
        if (!attacking || swingAt < attackStart) return false;
        float t = Time.time - swingAt;
        float wu = Mathf.Max(0.02f, combat.WindupFor(index)), sw = Mathf.Max(0.02f, combat.SwingFor(index));
        float rec = combat.RecoveryFor(index);
        if (t < wu) { pull = Mathf.SmoothStep(0f, 1f, t / wu); return true; }
        pull = 1f;
        t -= wu;
        if (t < sw) { strike = Mathf.SmoothStep(0f, 1f, t / sw); return true; }
        strike = 1f;
        recover = Mathf.Clamp01((t - sw) / Mathf.Max(0.05f, rec));
        return true;
    }

    /// <summary>刀尖 / 槍尖的標記（拖尾特效用）跟著換過位置的武器</summary>
    void FollowTip(GameObject weapon)
    {
        if (tip == null) return;
        var marker = weapon.transform.Find("Tip");
        if (marker != null) tip.position = marker.position;
    }

    /// <summary>+Y 朝 dir 的旋轉（武器模型都沿 +Y）；flat = 刀面朝哪邊</summary>
    static Quaternion AlongY(Vector3 dir, Vector3 flat) =>
        Quaternion.LookRotation(dir.normalized, flat.sqrMagnitude > 1e-6f ? flat : Vector3.up) * Quaternion.Euler(90f, 0f, 0f);

    float spearHoldW;

    /// <summary>
    /// 長槍的組合技（SpearArts）要的持槍姿勢：weight 0~1 混進來；pull 往後收、extend 往前推（跟普攻的戳一樣）、
    /// raise 雙手抬到胸口以上（往下刺用）、dir 槍指的方向（世界座標，0 = 照原本的）。組合技每幀設定，結束時 weight 設回 0
    /// </summary>
    public struct SpearArtPose { public float weight, pull, extend, raise; public Vector3 dir; }
    public static SpearArtPose ArtPose;
    /// <summary>長槍戳到牆被彈回來的程度（0 ~ 1，BladeRebound 每幀設定、慢慢減到 0）</summary>
    public static float ReboundKick;
    Transform hipsBone, lUpperArm, lForeArm, lHandBone, rPalmBone, lPalmBone, lThigh, rThigh;

    Transform lowerSpine, rClavicle;

    /// <summary>
    /// 長槍戳的方向 = 鏡頭看的方向：左右最多偏離身體正面 40°；上下照鏡頭比平常（ThirdPersonCamera.startPitch，往下看 15°）
    /// 抬高 / 壓低多少，最多 25°（鏡頭平常就往下看，直接照鏡頭的話每一下都會戳到地上）
    /// </summary>
    static Vector3 SpearAim(Vector3 fwd)
    {
        var cam = Camera.main;
        Vector3 flatFallback = (fwd - Vector3.up * 0.04f).normalized;
        if (cam == null) return flatFallback;
        Vector3 c = cam.transform.forward;
        Vector3 flat = Vector3.ProjectOnPlane(c, Vector3.up);
        if (flat.sqrMagnitude < 1e-4f) return flatFallback;
        float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, flat.normalized, Vector3.up), -40f, 40f);
        var tpc = cam.GetComponent<ThirdPersonCamera>();
        float neutral = tpc != null ? tpc.startPitch : 15f;
        float down = Mathf.Asin(Mathf.Clamp(-c.y, -1f, 1f)) * Mathf.Rad2Deg;   // 鏡頭往下看幾度
        float elevation = Mathf.Clamp(neutral - down, -25f, 25f) - 2.3f;          // 平常稍微往下一點（原本的 -0.04）
        Vector3 h = Quaternion.AngleAxis(yaw, Vector3.up) * fwd;
        Vector3 side = Vector3.Cross(Vector3.up, h).normalized;
        return (Quaternion.AngleAxis(-elevation, side) * h).normalized;
    }

    float specialW, specialPull, specialExtend, specialRaise;

    /// <summary>
    /// 長槍的空中攻擊 / 跳劈 / 衝刺斬用的雙手持槍姿勢（跟 SpearArts 的往下刺同一套 ArtPose）：
    /// 抬手時往後收、出手時往前推、收招時收回來；空中攻擊和跳劈把槍舉到胸口、槍尖朝前下方，跳劈一路舉著往下刺到落地
    /// </summary>
    SpearArtPose SpecialSpearPose(float dt)
    {
        Vector3 fwd = transform.forward;
        bool plunge = combat.IsPlunging || plungeLatch;
        var ph = combat.Phase;
        float rec = ph == MeleeCombat.AttackPhase.Recovery ? Mathf.Clamp01(combat.RecoveryProgress) : 0f;
        float pull = ph == MeleeCombat.AttackPhase.Anticipation ? 1f : 0f;
        float extend = ph == MeleeCombat.AttackPhase.Active ? 1f : ph == MeleeCombat.AttackPhase.Recovery ? 1f - rec : 0f;
        float raise = combat.IsDashSlash ? 0f : plunge ? 1f - .5f * rec : .75f * (1f - rec);
        // 跳劈在空中停住的那段：槍舉著、半推出去，落地才刺到底
        if (combat.IsPlunging && ph == MeleeCombat.AttackPhase.Active) { pull = .25f; extend = .55f; }
        specialW = Mathf.MoveTowards(specialW, 1f, dt * 10f);
        specialPull = Mathf.MoveTowards(specialPull, pull, dt * 9f);
        specialExtend = Mathf.MoveTowards(specialExtend, extend, dt * 12f);
        specialRaise = Mathf.MoveTowards(specialRaise, raise, dt * 7f);
        Vector3 dir = combat.IsDashSlash ? SpearAim(fwd)
                    : plunge ? (fwd * .38f - Vector3.up * .92f).normalized
                    : (fwd * .7f - Vector3.up * .72f).normalized;
        return new SpearArtPose { weight = specialW, pull = specialPull, extend = specialExtend, raise = specialRaise, dir = dir };
    }

    /// <summary>長槍的盾反：抬手時往後收，接著往正前方（轉向被彈開的敵人）刺到底，再收回架式</summary>
    SpearArtPose CounterSpearPose()
    {
        combat.CounterPhase(out float pull, out float extend, out float fade);
        float start = Mathf.Clamp01(Mathf.Max(pull, extend) * 3f);
        return new SpearArtPose { weight = Mathf.Min(start, fade), pull = pull, extend = extend, raise = 0f, dir = (transform.forward - Vector3.up * 0.04f).normalized };
    }

    /// <summary>手掌中心（手腕往手指方向 60%）：槍桿要穿過這裡，看起來才是握在手裡</summary>
    static Vector3 Palm(Transform wrist, Transform finger) => finger != null ? Vector3.Lerp(wrist.position, finger.position, 0.6f) : wrist.position;

    /// <summary>
    /// 長槍雙手拿：右手（後手）在右腰稍後、左手（前手）在肚子前面握著槍桿，槍放低在腰間、槍頭朝前稍微往上（備戰的架式）。
    /// 出招：抬手時雙手往後收，出手時雙手一起往前推、槍放平朝前（戳擊），收招時收回來。
    /// 右手握在離槍尾 0.3 m 的地方（模型原點往後 0.6 m）。
    /// </summary>
    void UpdateSpearThrust(Melee melee)
    {
        float dt = Time.deltaTime;
        thrustWeight = Mathf.MoveTowards(thrustWeight, melee == Melee.Spear && attacking ? 1f : 0f, dt * 10f);
        if (!weapons.TryGetValue(Melee.Spear, out var spear) || spear == null) return;
        // 每幀先回到掛在手上的樣子，再擺成雙手拿
        spear.transform.SetLocalPositionAndRotation(spearRestPos, spearRestRot);
        bool special = combat.IsAttacking && !attacking; // 空中攻擊、下劈、衝刺斬
        var art = ArtPose;
        bool artOn = art.weight > 0.001f && melee == Melee.Spear;   // 長槍組合技：一定雙手拿著、照它要的姿勢
        // 長槍的空中攻擊、跳劈、衝刺斬：以前交給大刀的單手動作（看起來變成拿刀），現在一樣雙手拿槍，改成往下 / 往前刺
        if (!artOn && special && melee == Melee.Spear) { art = SpecialSpearPose(dt); artOn = true; }
        // 盾反的反擊：身體照揮刀的動作，槍雙手往前一刺
        else if (!artOn && combat.IsShieldCountering && melee == Melee.Spear) { art = CounterSpearPose(); artOn = art.weight > 0.001f; }
        else specialW = specialPull = specialExtend = specialRaise = 0f;
        // 槍離手（丟出去 / 插在敵人身上）、兩手都沒握著：手放開，照動畫擺
        bool looseFree = Loose.weight > 0.5f && Mathf.Max(Loose.rightGrab, Loose.leftGrab) < 0.5f;
        bool hold = melee == Melee.Spear && presenter != null && (presenter.IsDrawn || artOn) && spear.activeInHierarchy && !Dead && !SkillDrawing && (!special || artOn) && !looseFree;
        spearHoldW = Mathf.MoveTowards(spearHoldW, hold ? 1f : 0f, dt * 6f);
        if (spearHoldW <= 0.001f || melee != Melee.Spear || upperArm == null) return;
        if (hipsBone == null && animator != null && animator.isHuman)
        {
            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            lHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rPalmBone = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            lPalmBone = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            lThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        }
        if (hipsBone == null || lUpperArm == null) return;

        Phase(out int moveIndex, out float pull, out float strike, out float recover);
        // 出得快、收得快：出手時間的前 60% 就戳到底，收招的前 40% 就收回架式（後面停在架式上等下一招）
        strike = Mathf.Clamp01(strike * 1.65f);
        recover = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(recover / 0.4f));
        float extend = strike * (1f - recover);
        pull *= 1f - strike;
        // 戳到石頭、木頭、牆壁被彈回來（BladeRebound）：雙手一下子往回收
        if (ReboundKick > 0f) { extend *= 1f - ReboundKick; pull = Mathf.Max(pull, ReboundKick); }
        float t = thrustWeight, w = spearHoldW;
        if (artOn)
        {
            pull = Mathf.Lerp(pull, art.pull, art.weight);
            extend = Mathf.Lerp(extend, art.extend, art.weight);
            t = Mathf.Lerp(t, 1f, art.weight);
        }
        Vector3 fwd = transform.forward, up = Vector3.up, right = transform.right;
        // 第三下：單手戳。戳出去的時候左手放開、往後擺，身體轉向左邊（右肩到前面）、右肩往前送、右手伸到最長，
        // 槍滑到握住槍尾，戳得更遠
        float one = !artOn && attacking && moveIndex % 3 == 2 ? extend * t : 0f;

        // 戳出去時身體往前壓一點（先轉身體，再擺手，手才會對到槍上）
        if (spine != null && extend > 0f) spine.rotation = Quaternion.AngleAxis(10f * extend * t * w, right) * spine.rotation;
        if (one > 0f)
        {
            // 負的角度 = 往左轉：腰轉 15°、胸口再轉 20°（加起來 35°），胸口往前壓一點
            if (lowerSpine == null && animator != null) lowerSpine = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (lowerSpine != null && lowerSpine != spine) lowerSpine.rotation = Quaternion.AngleAxis(-15f * one * w, up) * lowerSpine.rotation;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-20f * one * w, up) * Quaternion.AngleAxis(8f * one * w, right) * spine.rotation;
            // 右肩往前送（鎖骨繞垂直軸往前轉），手才伸得到最遠
            if (rClavicle == null && animator != null) rClavicle = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            if (rClavicle != null) rClavicle.rotation = Quaternion.AngleAxis(-18f * one * w, up) * rClavicle.rotation;
        }

        // 架式的兩隻手離身體多遠，照這個角色實際的身材量（兩個肩關節、兩個髖關節的距離），手才不會穿進腰和肚子：
        //   後手（右手）在右腰外側——髖關節外面再留大腿和手的厚度、稍微往後
        //   前手（左手）在肚臍高度、身體正前方，離骨盆中心往前 0.36（× 身材），左手的前臂從肚子前面過去，不貼著肚子
        float shoulderHalf = 0.5f * Vector3.Distance(upperArm.position, lUpperArm.position);
        float body = Mathf.Clamp(shoulderHalf / 0.16f, 0.7f, 1.8f);
        float hipHalf = lThigh != null && rThigh != null ? 0.5f * Vector3.Distance(lThigh.position, rThigh.position) : shoulderHalf * 0.6f;
        Vector3 rearReady = hipsBone.position + right * (hipHalf + 0.12f * body) + up * 0.08f * body - fwd * 0.03f * body;
        Vector3 frontReady = hipsBone.position + right * 0.08f * body + up * 0.24f * body + fwd * 0.36f * body;
        // 槍的方向：平常從右腰往左前方斜斜往上（照兩隻手的位置）；戳的時候朝鏡頭看的方向
        Vector3 ready = (frontReady - rearReady).normalized;
        Vector3 thrust = SpearAim(fwd);   // 戳向鏡頭看的方向
        Vector3 dir = Vector3.Slerp(ready, thrust, t).normalized;
        if (artOn && art.dir.sqrMagnitude > 1e-4f) dir = Vector3.Slerp(dir, art.dir.normalized, art.weight).normalized;
        // 後手在右腰稍後面；戳的時候先往後收，再往前推到肚子前面
        Vector3 rear = rearReady;
        rear += t * (-fwd * 0.2f * pull + (fwd * 0.42f + up * 0.12f - right * 0.08f) * extend);
        // 往下刺：雙手抬到胸口以上、往身體前面收（槍從手往下指）
        if (artOn && art.raise > 0f) rear += (up * 0.55f + fwd * 0.12f + right * 0.02f) * art.raise * art.weight;
        // 單手戳：右手跟肩膀同高、手臂伸直往前
        if (one > 0f && foreArm != null && hand != null)
        {
            float arm = Vector3.Distance(upperArm.position, foreArm.position) + Vector3.Distance(foreArm.position, hand.position);
            rear = Vector3.Lerp(rear, upperArm.position + dir * arm * 0.995f, one);
        }
        // 前手在後手往前 0.48 m 的槍桿上（大約在肚子前面）；單手戳時放開、往左後方伸出去平衡
        Vector3 front = rear + dir * Mathf.Lerp(Vector3.Distance(rearReady, frontReady), 0.48f * body, t);
        float lArm = Vector3.Distance(lUpperArm.position, lForeArm.position) + Vector3.Distance(lForeArm.position, lHandBone.position);
        Vector3 balance = lUpperArm.position + (-fwd * 0.85f - up * 0.45f - right * 0.15f).normalized * lArm * 0.95f;   // 左手往後擺、伸直
        // 手腕的目標 = 手掌要握的地方往回退半個手掌（手掌中心才會在槍桿上）。
        // 擺完手臂手掌的方向會變，所以照新的方向再擺一次
        for (int pass = 0; pass < 3; pass++)
        {
            Vector3 rOff = hand != null && rPalmBone != null ? Palm(hand, rPalmBone) - hand.position : Vector3.zero;
            Vector3 lOff = lHandBone != null && lPalmBone != null ? Palm(lHandBone, lPalmBone) - lHandBone.position : Vector3.zero;
            TwoBoneIK(upperArm, foreArm, hand, rear - rOff, upperArm.position - up * 0.7f - fwd * 0.4f + right * 0.45f, pass == 0 ? w : 1f);
            TwoBoneIK(lUpperArm, lForeArm, lHandBone, Vector3.Lerp(front - lOff, balance, one), lUpperArm.position - up * 0.8f - right * 0.5f + fwd * 0.25f, pass == 0 ? w : 1f);
            if (w < 0.999f) break; // 還在換姿勢的途中：擺一次就好
        }

        Vector3 grip = hand != null && rPalmBone != null ? Palm(hand, rPalmBone) : hand != null ? hand.position : rear;
        spear.transform.SetPositionAndRotation(Vector3.Lerp(spear.transform.position, grip + dir * Mathf.Lerp(0.6f, 0.9f, one), w),
            Quaternion.Slerp(spear.transform.rotation, AlongY(dir, up), w));
        FollowTip(spear);
    }

    // ---------------- 長槍格擋：雙手伸直，把槍橫著舉在身前 ----------------

    float guardW, guardPushAt = -10f;
    bool guardWrote, guardHooked, parryPoseOffByUs;
    LooseSpearPose guardPose;   // 上一幀寫進 Loose 的格擋姿勢（招式開始時：Loose 還是它就清掉）
    SwordParryPose parryPose;
    SpearArts spearArts;
    /// <summary>雙手往前上方舉多高（往前 1、往上這麼多）</summary>
    const float GuardRaise = 0.45f;
    /// <summary>格擋擋到攻擊時，槍往前一推的距離、持續秒數</summary>
    const float GuardPush = 0.14f, GuardPushSeconds = 0.25f;

    void GuardPushed(float side) => guardPushAt = Time.time;

    /// <summary>
    /// 拿長槍按住格擋：兩隻手臂伸直往前上方舉，雙手握著槍桿中段，槍橫在身前（槍尖朝左）；擋到攻擊時往前一推。
    /// 用 Loose（槍離開持槍的架式、照指定的位置放，手握在槍桿上），刀劍格擋的側身姿勢（隊友的 SwordParryPose）拿長槍時先關掉。
    /// 出招、反擊、SpearArts 的招式進行中不擺。
    /// </summary>
    void UpdateSpearGuard(Melee melee)
    {
        bool spear = melee == Melee.Spear && !combat.bowMode;
        if (parryPose == null) parryPose = combat.GetComponentInChildren<SwordParryPose>(true);
        if (parryPose != null)
        {
            if (spear && parryPose.enabled) { parryPose.enabled = false; parryPoseOffByUs = true; }
            else if (!spear && parryPoseOffByUs) { parryPose.enabled = true; parryPoseOffByUs = false; }
        }
        if (!guardHooked) { combat.OnSwordSidestep += GuardPushed; guardHooked = true; }
        if (spearArts == null) spearArts = combat.GetComponent<SpearArts>();
        bool artsBusy = spearArts != null && spearArts.Playing;

        bool guarding = spear && combat.IsBlocking && !combat.IsAttacking && !combat.IsShieldCountering && !artsBusy
                        && !Dead && holster == HolsterPhase.None;
        guardW = Mathf.MoveTowards(guardW, guarding ? 1f : 0f, Time.deltaTime * (guarding ? 14f : 8f));
        if (combat.IsAttacking || combat.IsShieldCountering) guardW = 0f;   // 出招：槍馬上回到手上的架式
        if (artsBusy)
        {
            // Loose 交給招式；招式還沒寫自己的姿勢（例如突刺不用 Loose）：把格擋的清掉
            if (guardWrote && Loose.weight == guardPose.weight && Loose.tip == guardPose.tip) Loose = default;
            guardWrote = false; guardW = 0f;
            return;
        }
        if (guardW <= 0.001f || !CacheArmBones() || lUpperArm == null)
        {
            if (guardWrote) { Loose = default; guardWrote = false; }
            return;
        }

        Vector3 fwd = transform.forward, right = transform.right, up = Vector3.up;
        // 手臂伸直：手掌離肩膀差不多一整隻手臂的長度（上臂 + 前臂，手掌再多一點點）
        float armR = Vector3.Distance(upperArm.position, foreArm.position) + Vector3.Distance(foreArm.position, hand.position);
        float armL = Vector3.Distance(lUpperArm.position, lForeArm.position) + Vector3.Distance(lForeArm.position, lHandBone.position);
        Vector3 armDir = (fwd + up * GuardRaise).normalized;
        float pushT = Mathf.Clamp01((Time.time - guardPushAt) / GuardPushSeconds);
        Vector3 push = fwd * (GuardPush * (pushT >= 1f ? 0f : Mathf.Sin(pushT * Mathf.PI)));
        Vector3 handR = upperArm.position + (armDir * 0.98f + right * 0.12f).normalized * (armR + 0.04f) + push;
        Vector3 handL = lUpperArm.position + (armDir * 0.98f - right * 0.12f).normalized * (armL + 0.04f) + push;
        Vector3 dir = handL - handR;
        float gap = dir.magnitude;
        if (gap < 0.05f) return;
        dir /= gap;
        // 雙手握在槍桿的正中間，左右對稱
        float half = SpearLength * 0.5f;
        Vector3 mid = (handR + handL) * 0.5f;
        Loose = new LooseSpearPose
        {
            weight = guardW, tip = mid + dir * half, dir = dir,
            rightGrab = guardW, rightAt = half + gap * 0.5f,
            leftGrab = guardW, leftAt = half - gap * 0.5f,
        };
        guardPose = Loose;
        guardWrote = true;
    }

    // ---------------- 長槍離手、空手揮拳（SpearArts 的擲槍、長槍大招） ----------------

    /// <summary>長槍模型：槍尖在模型原點往前 SpearTipY，整支長 SpearLength（槍尾在原點往後 0.96 m）</summary>
    public const float SpearTipY = 1.83f, SpearLength = 2.79f;

    /// <summary>
    /// 長槍離手：weight 0~1 把槍從手上的樣子移到 tip（槍尖，世界座標）、dir（槍尖指的方向）；
    /// rightGrab / leftGrab 0~1 = 右 / 左手握在槍桿上離槍尖 rightAt / leftAt m 的地方（0 = 手不管槍，照原本的姿勢）。
    /// 兩手都沒握著時雙手持槍的姿勢會放掉。用的人每幀設定，結束時設回 default
    /// </summary>
    public struct LooseSpearPose { public float weight, rightGrab, leftGrab, rightAt, leftAt; public Vector3 tip, dir; }
    public static LooseSpearPose Loose;

    /// <summary>
    /// 空手的姿勢（揮拳、伸手瞄準、踢）：rightW / leftW 0~1 把右 / 左手腕擺到 right / left（世界座標），
    /// curl 0~1 手指握拳；twist 胸口往左（負）/ 右（正）轉幾度，lean 上身往前壓幾度；kickW 0~1 把右腳踝擺到 kick（膝蓋往 kickKnee 那邊彎；沒給就往前上方）
    /// </summary>
    public struct FistPose { public float rightW, leftW, curl, twist, lean, kickW; public Vector3 right, left, kick, kickKnee; }
    public static FistPose Fists;

    /// <summary>現在畫面上長槍的槍尖、槍尖指的方向（拿長槍、槍有出現時才有）</summary>
    public static bool SpearTip(out Vector3 tipPos, out Vector3 dir)
    {
        tipPos = dir = default;
        if (Instance == null || !Instance.weapons.TryGetValue(Melee.Spear, out var go) || go == null || !go.activeInHierarchy) return false;
        var marker = go.transform.Find("Tip");
        if (marker == null) return false;
        tipPos = marker.position;
        dir = (marker.position - go.transform.position).normalized;
        return dir.sqrMagnitude > 0.5f;
    }

    bool CacheArmBones()
    {
        if (animator == null || !animator.isHuman) return false;
        if (upperArm == null)
        {
            upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            spine = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
        }
        if (lUpperArm == null)
        {
            lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            lHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        }
        if (rPalmBone == null) rPalmBone = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (lPalmBone == null) lPalmBone = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        return upperArm != null && foreArm != null && hand != null && lUpperArm != null && lForeArm != null && lHandBone != null;
    }

    /// <summary>長槍離手：槍放到 Loose 指定的地方，要握的手握到槍桿上（從現在手的位置慢慢移過去）</summary>
    void ApplyLooseSpear(Melee melee)
    {
        var p = Loose;
        if (p.weight <= 0.001f || melee != Melee.Spear || Dead) return;
        if (!weapons.TryGetValue(Melee.Spear, out var spear) || spear == null || !spear.activeInHierarchy) return;
        if (p.dir.sqrMagnitude < 1e-6f) return;
        Vector3 d = p.dir.normalized, up = Vector3.up;
        Vector3 flat = Mathf.Abs(d.y) > 0.95f ? transform.forward : up;
        float w = Mathf.Clamp01(p.weight);
        // 槍最後的位置（weight < 1：從手上的樣子移過去的途中）。槍掛在手底下，所以先擺手、最後再放槍
        Vector3 pos = Vector3.Lerp(spear.transform.position, p.tip - d * SpearTipY, w);
        Quaternion rot = Quaternion.Slerp(spear.transform.rotation, AlongY(d, flat), w);
        Vector3 axis = rot * Vector3.up, tipNow = pos + axis * SpearTipY;
        if ((p.rightGrab > 0.001f || p.leftGrab > 0.001f) && CacheArmBones())
        {
            Vector3 fwd = transform.forward, right = transform.right;
            for (int pass = 0; pass < 2; pass++)
            {
                if (p.rightGrab > 0.001f)
                {
                    Vector3 off = rPalmBone != null ? Palm(hand, rPalmBone) - hand.position : Vector3.zero;
                    Vector3 at = Vector3.Lerp(hand.position + off, tipNow - axis * p.rightAt, Mathf.Clamp01(p.rightGrab)) - off;
                    TwoBoneIK(upperArm, foreArm, hand, at, upperArm.position - up * 0.7f - fwd * 0.3f + right * 0.45f, 1f);
                }
                if (p.leftGrab > 0.001f)
                {
                    Vector3 off = lPalmBone != null ? Palm(lHandBone, lPalmBone) - lHandBone.position : Vector3.zero;
                    Vector3 at = Vector3.Lerp(lHandBone.position + off, tipNow - axis * p.leftAt, Mathf.Clamp01(p.leftGrab)) - off;
                    TwoBoneIK(lUpperArm, lForeArm, lHandBone, at, lUpperArm.position - up * 0.7f - fwd * 0.3f - right * 0.45f, 1f);
                }
            }
        }
        spear.transform.SetPositionAndRotation(pos, rot);
        FollowTip(spear);
    }

    static readonly HumanBodyBones[] RightFingers =
    {
        HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
        HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
        HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
        HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
    };
    static readonly HumanBodyBones[] LeftFingers =
    {
        HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
        HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
        HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
        HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
    };
    Transform[] rFingerBones, lFingerBones;
    Transform rUpperLeg, rLowerLeg, rFootBone;

    /// <summary>空手的姿勢：上身轉 / 壓，手腕擺到指定的地方（手肘往外下方彎），手指握拳</summary>
    void ApplyFists()
    {
        var f = Fists;
        if (f.kickW > 0.001f && !Dead && animator != null && animator.isHuman)
        {
            if (rUpperLeg == null)
            {
                rUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                rLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                rFootBone = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            if (rUpperLeg != null)
                TwoBoneIK(rUpperLeg, rLowerLeg, rFootBone, f.kick, f.kickKnee.sqrMagnitude > 0.0001f ? f.kickKnee : rUpperLeg.position + transform.forward * 0.6f + Vector3.up * 0.35f, Mathf.Clamp01(f.kickW));
        }
        if (f.rightW <= 0.001f && f.leftW <= 0.001f || Dead || !CacheArmBones()) return;
        Vector3 fwd = transform.forward, up = Vector3.up, right = transform.right;
        if (spine != null && (Mathf.Abs(f.twist) > 0.01f || Mathf.Abs(f.lean) > 0.01f))
            spine.rotation = Quaternion.AngleAxis(f.twist, up) * Quaternion.AngleAxis(f.lean, right) * spine.rotation;
        if (f.rightW > 0.001f)
            TwoBoneIK(upperArm, foreArm, hand, f.right, upperArm.position - up * 0.6f - fwd * 0.25f + right * 0.55f, Mathf.Clamp01(f.rightW));
        if (f.leftW > 0.001f)
            TwoBoneIK(lUpperArm, lForeArm, lHandBone, f.left, lUpperArm.position - up * 0.6f - fwd * 0.25f - right * 0.55f, Mathf.Clamp01(f.leftW));
        if (f.curl <= 0.001f) return;
        rFingerBones ??= System.Array.ConvertAll(RightFingers, b => animator.GetBoneTransform(b));
        lFingerBones ??= System.Array.ConvertAll(LeftFingers, b => animator.GetBoneTransform(b));
        if (f.rightW > 0.001f) Curl(hand, rFingerBones, true, f.curl * Mathf.Clamp01(f.rightW));
        if (f.leftW > 0.001f) Curl(lHandBone, lFingerBones, false, f.curl * Mathf.Clamp01(f.leftW));
    }

    /// <summary>
    /// 手指往掌心彎（握拳）：手指的方向 = 手腕 → 中指根部，手掌的寬 = 小指根部 → 食指根部，
    /// 掌心的方向右手是 手指 × 寬、左手反過來；每一節往掌心轉 amount × 80°
    /// </summary>
    static void Curl(Transform wrist, Transform[] bones, bool rightHand, float amount)
    {
        if (wrist == null || bones == null || bones.Length < 12 || bones[3] == null || bones[0] == null || bones[9] == null) return;
        Vector3 along = (bones[3].position - wrist.position).normalized;
        Vector3 width = (bones[0].position - bones[9].position).normalized;
        Vector3 palm = Vector3.Cross(along, width).normalized * (rightHand ? 1f : -1f);
        Vector3 axis = Vector3.Cross(along, palm).normalized;
        if (axis.sqrMagnitude < 0.5f) return;
        var turn = Quaternion.AngleAxis(80f * amount, axis);
        // 每一節都轉同一個世界角度：從根部開始轉，下一節跟著走，再自己轉一次
        foreach (var b in bones) if (b != null) b.rotation = turn * b.rotation;
    }

    /// <summary>小刀一招的姿勢：上臂、前臂、刀身的方向（角色座標：x = 右、y = 上、z = 前），身體前傾 / 扭轉的角度</summary>
    struct KnifePose
    {
        public Vector3 upper, fore, blade, flat;
        public float lean, twist;
        public KnifePose(Vector3 upper, Vector3 fore, Vector3 blade, Vector3 flat, float lean, float twist)
        { this.upper = upper; this.fore = fore; this.blade = blade; this.flat = flat; this.lean = lean; this.twist = twist; }
    }

    // 小刀的三段招式：(抬手姿勢, 出手姿勢)
    static readonly KnifePose[][] KnifeMoves =
    {
        // 1. 直刺：手收在腰間，往前一刺到底
        new[]
        {
            new KnifePose(new Vector3(0.3f, -0.7f, -0.5f), new Vector3(0f, 0.1f, 1f), new Vector3(0f, 0f, 1f), Vector3.up, -4f, -18f),
            new KnifePose(new Vector3(0.05f, -0.05f, 1f), new Vector3(0f, 0f, 1f), new Vector3(0f, -0.05f, 1f), Vector3.up, 10f, 22f),
        },
        // 2. 反手橫斬：手收到左肩前，往右橫掃過胸前
        new[]
        {
            new KnifePose(new Vector3(-0.6f, 0.15f, 0.6f), new Vector3(-0.9f, 0.2f, 0.2f), new Vector3(-1f, 0.05f, 0.3f), Vector3.up, 4f, -32f),
            new KnifePose(new Vector3(0.8f, 0f, 0.5f), new Vector3(0.9f, 0f, 0.4f), new Vector3(0.8f, -0.05f, 0.6f), Vector3.up, 6f, 28f),
        },
        // 3. 反握下刺：刀反握高舉過頭，往前下方扎下去
        new[]
        {
            new KnifePose(new Vector3(0.2f, 0.9f, 0.25f), new Vector3(0f, 0.7f, 0.3f), new Vector3(0f, -0.5f, 0.85f), Vector3.forward, -10f, -8f),
            new KnifePose(new Vector3(0.15f, -0.35f, 0.9f), new Vector3(0f, -0.6f, 0.8f), new Vector3(0f, -0.85f, 0.5f), Vector3.forward, 24f, 6f),
        },
    };

    Vector3 ToWorld(Vector3 v) => (transform.right * v.x + Vector3.up * v.y + transform.forward * v.z).normalized;

    /// <summary>小刀：自己的三段招式，覆蓋原本揮大刀的手臂動作（腳步、身體位移照原本的）</summary>
    void UpdateKnifeMoves(Melee melee)
    {
        if (!weapons.TryGetValue(Melee.Knife, out var knife) || knife == null) return;
        knife.transform.SetLocalPositionAndRotation(knifeRestPos, knifeRestRot);

        float target = 0f;
        KnifePose pose = default;
        if (melee == Melee.Knife && Phase(out int index, out float pull, out float strike, out float recover))
        {
            var move = KnifeMoves[index % KnifeMoves.Length];
            target = (strike > 0f ? 1f : pull) * (1f - recover * 0.85f);
            float k = strike;
            pose = new KnifePose(
                Vector3.Slerp(move[0].upper.normalized, move[1].upper.normalized, k),
                Vector3.Slerp(move[0].fore.normalized, move[1].fore.normalized, k),
                Vector3.Slerp(move[0].blade.normalized, move[1].blade.normalized, k),
                k < 0.5f ? move[0].flat : move[1].flat,
                Mathf.Lerp(move[0].lean, move[1].lean, k),
                Mathf.Lerp(move[0].twist, move[1].twist, k));
        }
        knifeWeight = Mathf.MoveTowards(knifeWeight, target, Time.deltaTime * 12f);
        if (knifeWeight <= 0.001f) return;

        // 姿勢平滑一點（換下一招時不要瞬間跳過去）
        float a = 1f - Mathf.Exp(-60f * Time.deltaTime);
        if (target > 0f)
        {
            if (knifeUpper == Vector3.zero) { knifeUpper = pose.upper; knifeFore = pose.fore; knifeBlade = pose.blade; }
            knifeUpper = Vector3.Slerp(knifeUpper, pose.upper, a);
            knifeFore = Vector3.Slerp(knifeFore, pose.fore, a);
            knifeBlade = Vector3.Slerp(knifeBlade, pose.blade, a);
            knifeLean = Mathf.Lerp(knifeLean, pose.lean, a);
            knifeTwist = Mathf.Lerp(knifeTwist, pose.twist, a);
        }

        float w = knifeWeight;
        if (spine != null)
            spine.rotation = Quaternion.AngleAxis(knifeTwist * w, Vector3.up) * Quaternion.AngleAxis(knifeLean * w, transform.right) * spine.rotation;
        if (upperArm != null && foreArm != null && hand != null)
        {
            Aim(upperArm, foreArm, ToWorld(knifeUpper), w);
            Aim(foreArm, hand, ToWorld(knifeFore), w);
        }
        if (hand != null)
        {
            Vector3 flat = pose.flat == Vector3.forward ? transform.forward : Vector3.up;
            knife.transform.position = Vector3.Lerp(knife.transform.position, hand.position, w);
            knife.transform.rotation = Quaternion.Slerp(knife.transform.rotation, AlongY(ToWorld(knifeBlade), flat), w);
        }
        FollowTip(knife);
    }

    static void Aim(Transform bone, Transform child, Vector3 dir, float w)
    {
        if (bone == null || child == null || w <= 0.001f || dir.sqrMagnitude < 1e-6f) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, dir.normalized), w) * bone.rotation;
    }

    // ---------------- 外觀：弓 ----------------

    /// <summary>
    /// 弓箭模式時 PlayerArcherBow 會把維京船戰的弓（Erika 的弓）掛在左手；帶的是鐵匠鋪的弓時，
    /// 把那把弓藏起來、換成 Resources/Weapons/JV_Bow（擺在同一個位置、同一個方向、同樣長）。
    /// </summary>
    void UpdateBowModel()
    {
        if (archerBow == null) archerBow = GetComponent<PlayerArcherBow>();
        if (archerBow == null || !archerBow.Ready) return;
        bool want = Current == WeaponLoadout.BowKnife && !boatLevel;
        var mount = typeof(PlayerArcherBow).GetField("mount", Private)?.GetValue(archerBow) as Transform;
        var archer = typeof(PlayerArcherBow).GetField("archer", Private)?.GetValue(archerBow) as GameObject;
        if (mount == null || archer == null) return;

        if (erikaBow == null)
            foreach (var smr in archer.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in smr.sharedMaterials)
                    if (erikaBow == null && m != null && m.name.StartsWith(archerBow.bowMaterialName)) erikaBow = smr;
        if (erikaBow == null) return;

        if (want && tripoBow == null && mount.gameObject.activeInHierarchy) BuildTripoBow(mount, (SkinnedMeshRenderer)erikaBow);
        erikaBow.enabled = !(want && tripoBow != null);
        if (tripoBow != null) tripoBow.SetActive(want && (holster == HolsterPhase.None || holster == HolsterPhase.Sheathing && holsterT < HideAt || holster == HolsterPhase.Drawing && holsterT >= RevealAt));
        if (want && tripoBow != null && tripoBow.activeInHierarchy) PlaceBow();
    }

    /// <summary>測試 / 調位置用：開著時弓一直擺成瞄準的樣子</summary>
    public static bool PreviewAimPose;

    float aimBlend;
    float hipShotUntil = -1f;   // 沒瞄準直接射箭：弓舉到這個時間
    Transform leftHand;

    /// <summary>
    /// 弓的位置（左手握著弓的握把，弓的中心在手上）：
    ///   沒瞄準：弓斜斜地往前上方拿在身體左側，弓弦朝身體
    ///   瞄準中：弓直立在身體前方、稍微往右傾，弓背朝前（弓弦朝自己）
    /// </summary>
    void PlaceBow()
    {
        if (leftHand == null)
        {
            if (animator == null) animator = presenter != null ? presenter.GetComponentInChildren<Animator>(true) : GetComponentInChildren<Animator>(true);
            if (animator != null && animator.isHuman) leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (leftHand == null) return;
        }
        bool aiming = combat.IsAimingBow || PreviewAimPose || Time.time < hipShotUntil;
        aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, Time.deltaTime * 8f);
        Vector3 up = Vector3.up, fwd = transform.forward, side = transform.right;
        var cam = Camera.main;
        if (aiming && cam != null)
        {
            Vector3 cf = cam.transform.forward;
            cf.y = 0f;
            if (cf.sqrMagnitude > 0.01f) fwd = cf.normalized;
            side = Vector3.Cross(up, fwd);
        }
        // 瞄準時左手（拿弓的手）往瞄準的方向伸直，弓才會撐在身體前面、拉得開
        Vector3 bowFace = fwd;
        if (aimBlend > 0.001f && animator != null && animator.isHuman)
        {
            if (lUpperArm == null)
            {
                lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                lForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            }
            // 側身：上半身往右轉，左肩朝目標（射箭的站姿）；握弓的手在身體的左前方，箭的線還是對著準心
            TurnTorsoForAim(fwd, side, aimBlend);
            if (lUpperArm != null && lForeArm != null)
            {
                if (!aiming || !DrawLine(side, fwd, out var anchor, out var aim3))
                {
                    aim3 = BowAimLine(fwd, aiming);
                    DrawAnchor(side, aim3, out anchor);
                }
                float len = Vector3.Distance(lUpperArm.position, lForeArm.position) + Vector3.Distance(lForeArm.position, leftHand.position);
                Vector3 target = lUpperArm.position + aim3 * len * 0.96f;
                // 握弓的手放在箭的那條線上（從臉頰旁的靠弦點往準心那一點），右手沿著同一條線往後拉，射出去的箭也沿著這條線
                if (anchor != default)
                {
                    Vector3 o = anchor - lUpperArm.position;
                    float L = len * 0.96f, b = Vector3.Dot(o, aim3), disc = b * b - (o.sqrMagnitude - L * L);
                    if (disc >= 0f)
                    {
                        float along = -b + Mathf.Sqrt(disc);
                        if (along > 0.3f) target = anchor + aim3 * along;
                    }
                }
                TwoBoneIK(lUpperArm, lForeArm, leftHand, target, lUpperArm.position - up * 0.6f - side * 0.5f, Mathf.SmoothStep(0f, 1f, aimBlend));
                bowFace = Vector3.Slerp(fwd, aim3, aimBlend);
            }
        }
        // JV_Bow：弓身沿 +Y、弓背朝 +Z（瞄準時弓背朝箭飛的方向，抬頭低頭時弓跟著仰俯）
        // 沒瞄準：弓背朝前（稍微往外偏 bowCarryOutward 度），弓弦在後面靠近身體那側；弓身往前倒 bowCarryTilt 度
        Vector3 carryBack = Quaternion.AngleAxis(-bowCarryOutward, up) * fwd;
        Vector3 carryUp = Quaternion.AngleAxis(bowCarryTilt, Vector3.Cross(up, carryBack)) * up;
        Quaternion carry = Quaternion.LookRotation(carryBack, carryUp);
        Quaternion draw = Quaternion.LookRotation(bowFace, (up + side * 0.14f).normalized);
        // 左手掌心握在弓的握把（弓身中段）上：JV_Bow 的原點在弓弦那條線上，直接放在手上看起來像握著弦
        if (lMiddleFinger == null && animator != null && animator.isHuman) lMiddleFinger = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        Vector3 palm = Palm(leftHand, lMiddleFinger) + fwd * 0.04f * aimBlend;
        tripoBow.transform.rotation = Quaternion.Slerp(carry, draw, aimBlend);
        tripoBow.transform.position = palm - tripoBow.transform.TransformVector(bowGripLocal);
    }

    Transform lMiddleFinger;
    [Header("拿弓的角度（沒瞄準時）")]
    [Tooltip("弓背從正前方往左外側偏幾度（0 = 弓背正對前方，弓弦正對後方）")]
    [Range(-60f, 90f)] public float bowCarryOutward = 20f;
    [Tooltip("弓身往前倒幾度（0 = 直立）")]
    [Range(-30f, 60f)] public float bowCarryTilt = 15f;
    /// <summary>JV_Bow 握把（弓身中段）在弓自己座標裡的位置（BuildTripoBow 從網格算出來）</summary>
    Vector3 bowGripLocal;

    /// <summary>
    /// 握把的位置：弓身中段（上下各 6% 以內）、離弓弦那條線（z = 0）有一段距離的頂點平均 = 握把的中心。
    /// 網格讀不到時，用包圍盒估：弓背最外側往弓弦方向 30%。
    /// </summary>
    static Vector3 FindBowGrip(GameObject bow)
    {
        Vector3 sum = Vector3.zero; int n = 0;
        float half = BowPrefabLength * 0.06f;
        foreach (var mf in bow.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            foreach (var v in mesh.vertices)
            {
                Vector3 q = bow.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                if (Mathf.Abs(q.y) > half || q.z < 0.015f) continue;   // 只要中段、而且不是弓弦
                sum += q; n++;
            }
        }
        if (n > 0) return new Vector3(0f, sum.y / n, sum.z / n);
        float maxZ = 0f;
        foreach (var r in bow.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds;
            maxZ = Mathf.Max(maxZ, bow.transform.InverseTransformPoint(b.center + bow.transform.forward * b.extents.magnitude).z);
        }
        return new Vector3(0f, 0f, maxZ * 0.7f);
    }

    void BuildTripoBow(Transform mount, SkinnedMeshRenderer erika)
    {
        var prefab = Resources.Load<GameObject>("Weapons/JV_Bow");
        if (prefab == null) return;

        // Erika 的弓在掛點座標裡的形狀：主軸（弓身長的方向）、中心、長度
        var baked = new Mesh();
        erika.BakeMesh(baked, true);
        var toWorld = Matrix4x4.TRS(erika.transform.position, erika.transform.rotation, Vector3.one);
        var verts = baked.vertices;
        Destroy(baked);
        if (verts.Length == 0) return;
        var pts = new Vector3[verts.Length];
        Vector3 c = Vector3.zero;
        for (int i = 0; i < verts.Length; i++) { pts[i] = mount.InverseTransformPoint(toWorld.MultiplyPoint3x4(verts[i])); c += pts[i]; }
        c /= pts.Length;
        Vector3 axis = PrincipalAxis(pts, c);
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in pts) { float d = Vector3.Dot(p - c, axis); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
        float length = hi - lo;
        c += axis * ((lo + hi) * 0.5f);

        tripoBow = Instantiate(prefab, mount, false);
        tripoBow.name = "Loadout_Bow";
        foreach (var col in tripoBow.GetComponentsInChildren<Collider>(true)) Destroy(col);
        // JV_Bow：弓身沿 +Y、長 BowPrefabLength、弓背朝 +Z。弓背朝角色前方
        Quaternion toAxis = Quaternion.FromToRotation(Vector3.up, axis);
        Vector3 forwardLocal = Vector3.ProjectOnPlane(mount.InverseTransformDirection(transform.forward), axis);
        Vector3 backNow = toAxis * Vector3.forward;
        float twist = forwardLocal.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(backNow, forwardLocal, axis) : 0f;
        tripoBow.transform.localRotation = Quaternion.AngleAxis(twist, axis) * toAxis;
        tripoBow.transform.localPosition = c;
        tripoBow.transform.localScale = Vector3.one * (length / BowPrefabLength);
        bowGripLocal = FindBowGrip(tripoBow);
    }

    /// <summary>JV_Bow 的弓身長度（公尺，Builder 做 Prefab 時縮放成這個長度）</summary>
    public const float BowPrefabLength = 1.25f;

    static Vector3 PrincipalAxis(Vector3[] pts, Vector3 c)
    {
        // 共變異數矩陣的最大特徵向量（冪次法）
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var p0 in pts)
        {
            Vector3 p = p0 - c;
            xx += p.x * p.x; xy += p.x * p.y; xz += p.x * p.z; yy += p.y * p.y; yz += p.y * p.z; zz += p.z * p.z;
        }
        Vector3 v = new Vector3(0.3f, 1f, 0.2f).normalized;
        for (int i = 0; i < 32; i++)
        {
            v = new Vector3(xx * v.x + xy * v.y + xz * v.z, xy * v.x + yy * v.y + yz * v.z, xz * v.x + yz * v.y + zz * v.z);
            if (v.sqrMagnitude < 1e-12f) return Vector3.up;
            v.Normalize();
        }
        return v;
    }

    // ---------------- 弓：取箭、蓄力、箭的外觀 ----------------

    /// <summary>從腰間抽箭搭上弦要多久 (秒)</summary>
    public const float FetchTime = 0.5f;
    /// <summary>拉滿弓要多久 (秒)：大圓同時從最大收到跟小圓重合。拉越久越強，拉滿之後一直維持最強（不會因為拉太久變差、手也不會抖）</summary>
    public const float ChargeTime = 1.5f;
    const float BigRing = 70f, SmallRing = 12f; // 圓的半徑（像素，1080p）
    const float HipSpread = 9f, WorstAimSpread = 4f;
    bool fullDrawn;

    bool wasAiming;
    float fetchStart = -1f, chargeStart = -1f;
    GameObject quiver, quiverArrows, handArrow;
    static GUIStyle arrowCountStyle;
    Texture2D ringTex;

    /// <summary>拉弓的力道：0 = 剛搭上弦（最弱、最不準），1 = 拉滿（大圓跟小圓重合，最準、威力最大）；拉滿之後一直是 1</summary>
    public float ChargeQuality { get; private set; }
    /// <summary>正在從腰間抽箭</summary>
    public bool Fetching => fetchStart >= 0f;

    /// <summary>大圓現在的半徑（像素，1080p）：從 BigRing 往內收，ChargeTime 秒剛好收到 SmallRing，之後停在那裡</summary>
    float RingRadius()
    {
        if (chargeStart < 0f) return BigRing;
        float t = Mathf.Clamp01((Time.time - chargeStart) / ChargeTime);
        return SmallRing + (BigRing - SmallRing) * (1f - t);
    }

    void ResetBowTuning()
    {
        if (!baseCaptured) return;
        combat.hipFireSpread = baseHipSpread;
        combat.aimedSpread = 0f;
        combat.arrowSpeed = baseArrowSpeed;
        fetchStart = chargeStart = -1f;
        ChargeQuality = 0f;
        wasAiming = false;
        if (handArrow != null) handArrow.SetActive(false);
        if (quiver != null) quiver.SetActive(false);
    }

    void UpdateArrowDraw()
    {
        bool bow = managingBow && combat.bowMode && Current == WeaponLoadout.BowKnife;
        if (!bow)
        {
            if (quiver != null && quiver.activeSelf) quiver.SetActive(false);
            if (handArrow != null && handArrow.activeSelf) handArrow.SetActive(false);
            return;
        }
        EnsureQuiver();
        if (quiverArrows != null) quiverArrows.SetActive(Arrows > 1);

        bool aiming = combat.IsAimingBow || PreviewAimPose;
        if (aiming && !wasAiming) StartFetch();
        if (!aiming) { fetchStart = chargeStart = -1f; }
        wasAiming = aiming;

        if (fetchStart >= 0f && Time.time - fetchStart >= FetchTime)
        {
            fetchStart = -1f;
            chargeStart = Time.time; // 箭搭好了：開始蓄力，大圓往內收
        }

        // 拉弓的力道：拉越久越強（跟拉的時間成正比，ChargeTime 秒拉滿），拉滿之後一直維持最強
        if (aiming && chargeStart >= 0f) ChargeQuality = Mathf.Clamp01((Time.time - chargeStart) / ChargeTime);
        else ChargeQuality = 0f;
        float q = ChargeQuality;
        if (q >= 1f && !fullDrawn)
        {
            fullDrawn = true;   // 拉滿：弓弦繃緊的一聲
            GameAudio.Play("SFX/RPG/handleSmallLeather", transform.position, 0.5f, 1.35f, 0.04f, 1f, 15f);
        }
        if (q < 1f) fullDrawn = false;
        combat.hipFireSpread = HipSpread;
        combat.aimedSpread = Mathf.Lerp(WorstAimSpread, 0f, q);
        // 傷害：拉越久越高（1.0 → 3 倍）；沒瞄準直接射 1.0 倍。鐵匠鋪升級過再多一點
        combat.arrowDamage = (aiming ? ArrowDamage * Mathf.Lerp(DrawDamageMin, DrawDamageMax, q) : ArrowDamage * DrawDamageMin) * WeaponForge.DamageScale;
        combat.arrowSpeed = baseArrowSpeed * (aiming ? Mathf.Lerp(0.75f, 1.3f, q) : 0.85f);

        PoseFetch(aiming);
    }

    void StartFetch()
    {
        if (Arrows <= 0) return;
        fetchStart = Time.time;
        chargeStart = -1f;
        GameAudio.Play("SFX/RPG/drawKnife1", transform.position, 0.45f, 1.6f, 0.1f, 1f, 15f);
    }

    void OnArrowSpawned(GameObject arrow)
    {
        AlignShotWithDraw(arrow);
        AssistArrow(arrow);
        // 換成真的箭：藏起原本的圓柱和方塊，掛上 JV_Arrow（模型沿 +Y，箭飛的方向是 +Z）
        var prefab = Resources.Load<GameObject>("Weapons/JV_Arrow");
        if (prefab != null && Current == WeaponLoadout.BowKnife && managingBow)
        {
            foreach (var r in arrow.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var model = Instantiate(prefab, arrow.transform, false);
            model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            // 射出去的箭撿得回來（ArrowRecover）；沒有水的關卡箭不會因為飛得比 1.3 m 低就當成掉進水裡
            var pa = arrow.GetComponent<PlayerArrow>();
            if (pa != null)
            {
                string scene = gameObject.scene.name;
                if (scene == "JapaneseVillage") pa.waterLevel = 0.05f; // 漁村的海面在 0
                else if (!PlayerOxygen.SceneHasWater(scene)) pa.waterLevel = -1000f;
                arrow.AddComponent<ArrowRecover>();
            }
        }
        // 射出去了：還在瞄準的話再從腰間抽下一支
        if (handArrow != null) handArrow.SetActive(false);
        chargeStart = -1f;
        if (combat.IsAimingBow || PreviewAimPose) StartFetch();
    }

    /// <summary>剛射出去那支箭的起點 / 方向（測試用）</summary>
    public Vector3 LastShotStart { get; private set; }
    public Vector3 LastShotDir { get; private set; }
    public Vector3 LastDrawDir { get; private set; }

    /// <summary>
    /// 射出去的箭從弓上那支箭的位置出發（原本從腰前面出發），還是飛向同一個目標：
    /// 先沿著原本的方向找出它要射中的那一點，再從弓上的箭往那一點飛。拉弓的角度和射出去的角度就一樣了。
    /// </summary>
    void AlignShotWithDraw(GameObject arrow)
    {
        if (!managingBow || Current != WeaponLoadout.BowKnife || handArrow == null || !handArrow.activeSelf || aimBlend < 0.5f || chargeStart < 0f || fetchStart >= 0f) return; // 箭搭在弦上（拉弓中）才換
        var pa = arrow.GetComponent<PlayerArrow>();
        if (pa == null || pa.velocity.sqrMagnitude < 0.01f) return;
        Vector3 o = arrow.transform.position, d = pa.velocity.normalized;
        Vector3 target = o + d * 150f;
        float best = float.MaxValue;
        Transform boat = transform.parent;
        int n = Physics.RaycastNonAlloc(o, d, aimHits, 150f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = aimHits[i];
            if (h.collider.transform.IsChildOf(transform) || ArrowPassThrough.On(h.collider)) continue;
            if (boat != null && h.collider.transform.IsChildOf(boat)) continue;
            if (h.distance < best) { best = h.distance; target = h.point; }
        }
        // 弓上那支箭：模型沿 +Y，LookRotation(line) * Euler(90) 擺的，所以 up 就是箭的方向
        Vector3 start = handArrow.transform.position;
        Vector3 nd = target - start;
        if (nd.sqrMagnitude < 1f) return; // 目標貼在臉上：照原本的
        nd.Normalize();
        LastDrawDir = handArrow.transform.up;
        arrow.transform.SetPositionAndRotation(start, Quaternion.LookRotation(nd));
        pa.velocity = nd * pa.velocity.magnitude;
        foreach (var tr in arrow.GetComponentsInChildren<TrailRenderer>()) tr.Clear();
        LastShotStart = start;
        LastShotDir = nd;
    }

    // ---------------- 弓箭的輔助瞄準 ----------------

    /// <summary>箭的方向離敵人只差一點點（角度 AssistAngle 以內、或從敵人身邊 AssistMiss 公尺內擦過）就修正成正中敵人</summary>
    const float AssistAngle = 4f, AssistMiss = 0.75f, AssistRange = 60f;
    readonly Collider[] assistOverlap = new Collider[256];

    /// <summary>
    /// 輔助瞄準：箭射出去的那一下（已經算過準心、拉弓的偏移），如果這條線本來就會射中敵人（IDamageable）就不動；
    /// 沒射中但離某個敵人只差一點點，而且中間沒有東西擋著，就把箭改成朝那個敵人的身體中間飛（照距離補一點重力下墜）。
    /// 偏太多（沒瞄準亂射、蓄力太早或太晚放）一樣會射歪。不在船戰用。
    /// </summary>
    void AssistArrow(GameObject arrow)
    {
        if (boatLevel) return;
        var pa = arrow.GetComponent<PlayerArrow>();
        if (pa == null || pa.velocity.sqrMagnitude < 0.01f) return;
        Vector3 o = arrow.transform.position, d = pa.velocity.normalized;
        float speed = pa.velocity.magnitude;
        // 本來就會射中敵人：不動
        var first = FirstHit(o, d, AssistRange);
        if (first.HasValue && first.Value.collider.GetComponentInParent<IDamageable>() is IDamageable already && !already.IsDead) return;

        float bestScore = float.MaxValue;
        Vector3 bestPoint = default;
        int n = Physics.OverlapSphereNonAlloc(o + d * (AssistRange * 0.5f), AssistRange * 0.5f, assistOverlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = assistOverlap[i];
            if (c == null || c.transform.IsChildOf(transform) || ArrowPassThrough.On(c)) continue;
            var dmg = c.GetComponentInParent<IDamageable>();
            if (dmg == null || dmg.IsDead) continue;
            Vector3 p = c.bounds.center;
            Vector3 to = p - o;
            float along = Vector3.Dot(to, d);
            if (along < 1f || along > AssistRange) continue;
            float angle = Vector3.Angle(d, to);
            float miss = Vector3.Cross(d, to).magnitude; // 箭的直線離目標中心多遠
            // 目標本身的大小也算進去：大的敵人（老虎）離身體邊緣近就算
            float size = Mathf.Min(c.bounds.extents.x, c.bounds.extents.z);
            if (angle > AssistAngle && miss > AssistMiss + size) continue;
            // 中間沒有別的東西擋著
            var block = FirstHit(o, to.normalized, to.magnitude);
            var dmgRoot = (dmg as Component) != null ? ((Component)dmg).transform : c.transform;
            if (block.HasValue && !block.Value.collider.transform.IsChildOf(dmgRoot) && block.Value.collider != c) continue;
            float score = angle + miss * 2f;
            if (score < bestScore) { bestScore = score; bestPoint = p; }
        }
        if (bestScore == float.MaxValue) return;
        Vector3 aim = bestPoint - o;
        float t = aim.magnitude / Mathf.Max(1f, speed);
        aim += Vector3.up * (0.5f * pa.gravity * t * t); // 箭會往下掉：往上補一點
        Vector3 nd = aim.normalized;
        arrow.transform.rotation = Quaternion.LookRotation(nd);
        pa.velocity = nd * speed;
        foreach (var tr in arrow.GetComponentsInChildren<TrailRenderer>()) tr.Clear();
        LastShotDir = nd;
    }

    RaycastHit? FirstHit(Vector3 o, Vector3 d, float range)
    {
        int n = Physics.RaycastNonAlloc(o, d, aimHits, range, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? best = null;
        for (int i = 0; i < n; i++)
        {
            var h = aimHits[i];
            if (h.collider.transform.IsChildOf(transform) || ArrowPassThrough.On(h.collider)) continue;
            if (!best.HasValue || h.distance < best.Value.distance) best = h;
        }
        return best;
    }

    void EnsureQuiver()
    {
        if (quiver != null) { if (!quiver.activeSelf) quiver.SetActive(true); return; }
        if (animator == null) animator = presenter != null ? presenter.GetComponentInChildren<Animator>(true) : GetComponentInChildren<Animator>(true);
        var hipsBone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        var prefab = Resources.Load<GameObject>("Weapons/JV_Quiver");
        if (hipsBone == null || prefab == null) return;
        // 箭筒掛在右腰旁邊、貼著身體：開口朝上、稍微往後斜（照角色的方向擺，再掛到骨盆上跟著動）
        quiver = Instantiate(prefab);
        quiver.name = "Loadout_Quiver";
        foreach (var c in quiver.GetComponentsInChildren<Collider>()) Destroy(c);
        Vector3 up = Vector3.up, fwd = transform.forward, side = transform.right;
        quiver.transform.SetPositionAndRotation(hipsBone.position + side * 0.19f - fwd * 0.04f - up * 0.17f,
            Quaternion.LookRotation(fwd, (up - fwd * 0.3f + side * 0.05f).normalized));
        quiver.transform.SetParent(hipsBone, true);
        quiverArrows = quiver.transform.Find("Arrows")?.gameObject;
        foreach (var t in quiver.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;

        var arrowPrefab = Resources.Load<GameObject>("Weapons/JV_Arrow");
        if (arrowPrefab != null)
        {
            handArrow = Instantiate(arrowPrefab);
            handArrow.name = "Loadout_HandArrow";
            foreach (var c in handArrow.GetComponentsInChildren<Collider>()) Destroy(c);
            handArrow.SetActive(false);
        }
    }

    /// <summary>
    /// 抽箭：右手往後伸到右腰的箭筒 → 抽出一支往上帶到弓弦（之後交給拉弓的動畫）。
    /// 抽出來的箭跟著右手；搭上弦以後擺在右手和弓之間、朝瞄準的方向。
    /// </summary>
    void PoseFetch(bool aiming)
    {
        if (animator == null || !animator.isHuman) return;
        if (rArmBone == null)
        {
            rArmBone = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rForeBone = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (leftHand == null) leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        }
        if (rArmBone == null || rHandBone == null) return;
        Vector3 up = Vector3.up, fwd = transform.forward, side = transform.right;
        var cam = Camera.main;
        Vector3 aimDir = cam != null ? cam.transform.forward : fwd;

        if (fetchStart >= 0f)
        {
            float f = Mathf.Clamp01((Time.time - fetchStart) / FetchTime);
            float w = f < 0.15f ? f / 0.15f : f > 0.8f ? (1f - f) / 0.2f : 1f;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.8f, f)); // 0 = 手在箭筒，1 = 手到弓弦
            Vector3 reachArm = -up * 0.75f - fwd * 0.3f + side * 0.45f, reachFore = -up * 0.9f - fwd * 0.12f + side * 0.05f;
            Vector3 nockArm = fwd * 0.55f + up * 0.05f + side * 0.2f, nockFore = fwd * 0.25f + up * 0.25f - side * 0.7f;
            Aim(rArmBone, rForeBone, Vector3.Slerp(reachArm.normalized, nockArm.normalized, k), w);
            Aim(rForeBone, rHandBone, Vector3.Slerp(reachFore.normalized, nockFore.normalized, k), w);
            if (handArrow != null)
            {
                handArrow.SetActive(f > 0.2f); // 手伸到箭筒才抽出來
                // 抽出來時箭頭朝上（從箭筒拔出），帶到弓弦時轉成朝前
                Vector3 dir = Vector3.Slerp((up - fwd * 0.3f).normalized, aimDir, k);
                handArrow.transform.SetPositionAndRotation(rHandBone.position + dir * 0.3f, Quaternion.LookRotation(dir, up) * Quaternion.Euler(90f, 0f, 0f));
            }
        }
        else if (aiming && chargeStart >= 0f && handArrow != null)
        {
            // 拉弓：右手從弓上（搭箭的地方）沿著箭的方向直直往後拉到臉頰旁（靠弦點）；
            // 大概在兩個圓重合前拉滿，之後穩穩停在靠弦點（不抖）
            float since = Time.time - chargeStart;
            float draw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / (ChargeTime * 0.85f)));
            if (cam != null) { Vector3 cf = cam.transform.forward; cf.y = 0f; if (cf.sqrMagnitude > 0.01f) { fwd = cf.normalized; side = Vector3.Cross(up, fwd); } }
            // 箭的那條線：靠弦點 → 準心對著的那一點（PlaceBow 把握弓的手放在這條線上）；搭箭的地方在握弓的手往後 0.16 m
            if (!DrawLine(side, fwd, out var anchor, out var line))
            {
                line = BowAimLine(fwd, true);
                if (!DrawAnchor(side, line, out anchor)) anchor = rHandBone.position;
            }
            Vector3 grip = leftHand != null ? leftHand.position : anchor + line * 0.6f;
            float reach = Mathf.Max(0.3f, Vector3.Dot(grip - anchor, line));
            Vector3 nock = anchor + line * (reach - 0.16f);
            Vector3 target = Vector3.Lerp(nock, anchor, draw); // 整段都在箭的線上
            // 手肘往外屈、抬到跟肩膀一樣高（水平），拉滿時再往後收一點；不會垂下去。
            // pole 是「手肘要往哪邊彎」：從右肩往外側、稍微往後，高度跟肩膀一樣（不往下）
            Vector3 flatLine = Vector3.ProjectOnPlane(line, Vector3.up).normalized;
            Vector3 outward = (side - flatLine * Mathf.Lerp(0.1f, 0.35f, draw)).normalized;
            Vector3 elbow = rArmBone.position + outward * 0.6f + up * 0.04f;
            TwoBoneIK(rArmBone, rForeBone, rHandBone, target, elbow, 1f);

            // 搭在弦上：箭尾在右手，箭頭沿著同一條線朝前
            handArrow.SetActive(true);
            handArrow.transform.SetPositionAndRotation(rHandBone.position + line * 0.45f, Quaternion.LookRotation(line, up) * Quaternion.Euler(90f, 0f, 0f));
        }
        else if (handArrow != null && handArrow.activeSelf) handArrow.SetActive(false);
    }

    Transform rArmBone, rForeBone, rHandBone, headBone;
    Transform spineBone, chestBone, lShoulderBone, rShoulderBone;
    /// <summary>瞄準時上半身側過來：兩肩的連線比瞄準方向往右轉到這個角度（度；0 = 正對目標，90 = 完全側身）</summary>
    const float AimStanceYaw = 32f;
    /// <summary>最多額外轉多少（動畫本來就有側身的話轉少一點）</summary>
    const float AimStanceMaxTurn = 50f;
    public float LastTorsoTurn { get; private set; }

    /// <summary>
    /// 射箭的站姿：上半身（腰、胸）往右轉，左肩朝向目標，拿弓的左手就在身體的左前方伸直；頭轉回來看著目標。
    /// 動畫本來的肩膀方向已經側過來的話少轉一點（只補到 AimStanceYaw）。
    /// </summary>
    void TurnTorsoForAim(Vector3 fwd, Vector3 side, float blend)
    {
        LastTorsoTurn = 0f;
        if (animator == null || !animator.isHuman) return;
        if (spineBone == null)
        {
            spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            chestBone = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.UpperChest);
            lShoulderBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rShoulderBone = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (headBone == null) headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        }
        if (spineBone == null || lShoulderBone == null || rShoulderBone == null) return;
        Vector3 shoulders = rShoulderBone.position - lShoulderBone.position;
        shoulders.y = 0f;
        if (shoulders.sqrMagnitude < 1e-4f) return;
        // 兩肩連線跟「瞄準方向的右邊」的夾角：往右轉（從上面看順時針）是正的
        float now = Vector3.SignedAngle(side, shoulders, Vector3.up);
        float turn = Mathf.Clamp(AimStanceYaw - now, 0f, AimStanceMaxTurn) * Mathf.SmoothStep(0f, 1f, blend);
        if (turn < 0.05f) return;
        LastTorsoTurn = turn;
        Quaternion headWas = headBone != null ? headBone.rotation : Quaternion.identity;
        if (chestBone != null && chestBone != spineBone)
        {
            spineBone.rotation = Quaternion.AngleAxis(turn * 0.45f, Vector3.up) * spineBone.rotation;
            chestBone.rotation = Quaternion.AngleAxis(turn * 0.55f, Vector3.up) * chestBone.rotation;
        }
        else spineBone.rotation = Quaternion.AngleAxis(turn, Vector3.up) * spineBone.rotation;
        // 頭維持原本的方向（看著準心），只跟著轉一點點
        if (headBone != null) headBone.rotation = Quaternion.Slerp(headWas, headBone.rotation, 0.15f);
    }

    static readonly RaycastHit[] aimHits = new RaycastHit[32];
    Vector3 aimPoint;
    int aimPointFrame = -1;
    // 準心那一點的距離（倒數，平滑過）：弓、拉弓的手對著它
    float aimInvDist = -1f, aimInvVel;

    /// <summary>
    /// 準心對著的那一點：跟 PlayerCombat.ShootArrow 一樣從鏡頭正中央打一條線，第一個不是自己、不是自己的船的東西；
    /// 什麼都沒打到就是 150 m 外。一幀算一次。
    /// </summary>
    Vector3 AimPoint()
    {
        if (aimPointFrame == Time.frameCount) return aimPoint;
        aimPointFrame = Time.frameCount;
        var cam = Camera.main;
        if (cam == null) return aimPoint = transform.position + Vector3.up * 1.4f + transform.forward * 150f;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float best = 150f;
        Transform boat = transform.parent;
        int n = Physics.RaycastNonAlloc(ray, aimHits, 150f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = aimHits[i];
            if (h.collider.transform.IsChildOf(transform) || ArrowPassThrough.On(h.collider)) continue;
            if (boat != null && h.collider.transform.IsChildOf(boat)) continue;
            if (h.distance < best) best = h.distance;
        }
        // 距離平滑一下（用倒數平滑：弓轉的角度大約跟距離的倒數成正比，轉起來才均勻）：
        // 準心掃過遠近不同的東西（身邊的石頭 → 遠處的天空、跑來跑去的敵人）時，弓和拉弓的手不會一下跳好幾度（瞄準時的晃動）。
        // 只影響拉弓的姿勢；射出去的箭還是照準心實際打到的那一點飛（AlignShotWithDraw）
        float inv = 1f / Mathf.Max(0.5f, best);
        bool aiming = combat != null && (combat.IsAimingBow || PreviewAimPose);
        if (aimInvDist < 0f || !aiming) { aimInvDist = inv; aimInvVel = 0f; }
        else aimInvDist = Mathf.SmoothDamp(aimInvDist, inv, ref aimInvVel, 0.12f, Mathf.Infinity, Time.unscaledDeltaTime);
        return aimPoint = ray.GetPoint(1f / Mathf.Max(1f / 150f, aimInvDist));
    }

    /// <summary>
    /// 拉弓那條線（箭的方向）：從靠弦點對著準心那一點，射出去的箭也從弓上的箭沿著這條線飛（OnArrowSpawned），
    /// 拉弓的角度跟射出去的角度一樣。準心那一點太近（2 m 內）就用鏡頭的方向。
    /// </summary>
    bool DrawLine(Vector3 side, Vector3 fwd, out Vector3 anchor, out Vector3 line)
    {
        line = fwd;
        if (!DrawAnchor(side, fwd, out anchor)) return false;
        Vector3 to = AimPoint() - anchor;
        var cam = Camera.main;
        if (to.sqrMagnitude < 4f && cam != null) to = cam.transform.forward;
        if (to.sqrMagnitude < 1e-6f) return false;
        line = to.normalized;
        return true;
    }

    /// <summary>箭的方向（拉弓那條線）：朝鏡頭的方向，鏡頭上下看的時候只跟一半，手臂維持平平的</summary>
    Vector3 BowAimLine(Vector3 fwd, bool aiming)
    {
        var cam = Camera.main;
        Vector3 a = cam != null && aiming ? cam.transform.forward : fwd;
        return Vector3.Slerp(fwd, a.normalized, 0.5f).normalized;
    }

    /// <summary>靠弦點：拉滿時右手停的地方，臉頰旁、跟右肩差不多高（箭的那條線從這裡往前經過握弓的手）</summary>
    bool DrawAnchor(Vector3 side, Vector3 line, out Vector3 anchor)
    {
        anchor = default;
        if (animator == null || !animator.isHuman) return false;
        if (headBone == null) headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        if (rArmBone == null) rArmBone = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (headBone == null || rArmBone == null) return false;
        // 在下巴前面一點：右手停在肩膀前方（不是正內側），手肘才有空間往外屈、維持水平
        Vector3 flat = Vector3.ProjectOnPlane(line, Vector3.up).normalized;
        anchor = headBone.position + side * 0.06f + flat * 0.14f;
        anchor.y = rArmBone.position.y + 0.05f;
        return true;
    }
    LineRenderer bowString;
    Transform stringTop, stringBottom;

    /// <summary>JV_Bow 的弓弦（StringTop、StringBottom 是兩邊的弓梢）：拉弓時中間跟著右手拉開，平常拉直</summary>
    void UpdateBowString()
    {
        if (tripoBow == null || !tripoBow.activeInHierarchy) return;
        if (bowString == null)
        {
            stringTop = tripoBow.transform.Find("StringTop");
            stringBottom = tripoBow.transform.Find("StringBottom");
            if (stringTop == null || stringBottom == null) return;
            bowString = tripoBow.AddComponent<LineRenderer>();
            bowString.positionCount = 3;
            bowString.useWorldSpace = true;
            bowString.startWidth = bowString.endWidth = 0.006f;
            bowString.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "BowString" };
            var col = new Color(0.86f, 0.82f, 0.7f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            bowString.sharedMaterial = mat;
        }
        Vector3 a = stringTop.position, b = stringBottom.position;
        bool drawing = managingBow && (combat.IsAimingBow || PreviewAimPose) && chargeStart >= 0f && rHandBone != null;
        bowString.SetPosition(0, a);
        bowString.SetPosition(1, drawing ? rHandBone.position : (a + b) * 0.5f);
        bowString.SetPosition(2, b);
    }

    Texture2D Ring()
    {
        if (ringTex != null) return ringTex;
        const int N = 256;
        ringTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "AimRing" };
        var px = new Color32[N * N];
        float c = (N - 1) * 0.5f, r = N * 0.5f - 3f, half = 2.2f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Abs(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) - r);
                byte a = (byte)(Mathf.Clamp01(half + 0.8f - d) * 255f);
                px[y * N + x] = new Color32(255, 255, 255, a);
            }
        ringTex.SetPixels32(px);
        ringTex.Apply();
        return ringTex;
    }

    GUIStyle powerStyle;

    /// <summary>畫面中央的兩個圓：小圓固定、大圓往內收；重合時變成金色</summary>
    void DrawAimRings()
    {
        if (!managingBow || !(combat.IsAimingBow || PreviewAimPose) || Current != WeaponLoadout.BowKnife) return;
        float ui = Screen.height / 1080f;
        Vector2 c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        var tex = Ring();
        var prev = GUI.color;
        Color gold = GameUI.Accent;
        float q = ChargeQuality;
        // 小圓
        float rs = SmallRing * ui;
        GUI.color = new Color(gold.r, gold.g, gold.b, 0.95f);
        GUI.DrawTexture(new Rect(c.x - rs, c.y - rs, rs * 2f, rs * 2f), tex);
        // 大圓：還在抽箭時淡淡的，蓄力時越接近小圓越亮、越金
        if (fetchStart < 0f && chargeStart >= 0f || fetchStart >= 0f)
        {
            float rb = RingRadius() * ui;
            float alpha = fetchStart >= 0f ? 0.25f : Mathf.Lerp(0.5f, 1f, q);
            GUI.color = Color.Lerp(new Color(1f, 1f, 1f, alpha), new Color(gold.r, gold.g, gold.b, 1f), q * q);
            GUI.DrawTexture(new Rect(c.x - rb, c.y - rb, rb * 2f, rb * 2f), tex);
            if (q > 0.92f)
            {
                // 拉滿（最強）：小圓外面一圈穩定的光（不閃、不忽大忽小，準心不晃），再一圈一圈慢慢往外擴散
                float k = (q - 0.92f) / 0.08f;
                float rg = rs * 1.35f;
                GUI.color = new Color(1f, 0.95f, 0.7f, k * 0.8f);
                GUI.DrawTexture(new Rect(c.x - rg, c.y - rg, rg * 2f, rg * 2f), tex);
                float wave = Mathf.Repeat(Time.unscaledTime * 1.2f, 1f);
                float rw = rs * (1.3f + 1.4f * wave);
                GUI.color = new Color(gold.r, gold.g, gold.b, k * (1f - wave) * 0.6f);
                GUI.DrawTexture(new Rect(c.x - rw, c.y - rw, rw * 2f, rw * 2f), tex);
            }
            // 準心下面：現在的威力（傷害倍率），拉越久越高
            if (chargeStart >= 0f && fetchStart < 0f)
            {
                powerStyle ??= new GUIStyle(GameUI.Small) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
                float mult = Mathf.Lerp(DrawDamageMin, DrawDamageMax, q);
                var r = new Rect(c.x - 60f, c.y + BigRing * ui + 6f, 120f, 22f);
                powerStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
                GUI.color = Color.white;
                GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), $"威力 ×{mult:F1}", powerStyle);
                powerStyle.normal.textColor = Color.Lerp(new Color(1f, 1f, 1f, 0.85f), gold, q);
                GUI.Label(r, $"威力 ×{mult:F1}", powerStyle);
            }
        }
        GUI.color = prev;
    }

    // ---------------- 畫面：箭的數量 ----------------

    void OnGUI()
    {
        if (!boatLevel && !GameUI.OverlayOpen && !VitalsHud.Hidden) DrawBowSkillNotice();
        if (Current != WeaponLoadout.BowKnife || boatLevel || GameUI.OverlayOpen || CinematicView.Playing) return;   // 播動畫時藏起準心和箭數
        DrawAimRings();
        var hp = GetComponent<PlayerHealth>();
        if (hp != null && hp.IsDead) return;
        if (bowIcon == null)
        {
            bowIcon = Resources.Load<Texture2D>("UI/JV_Icon_Bow");
            arrowIcon = Resources.Load<Texture2D>("UI/JV_Icon_Arrow");
            knifeIcon = Resources.Load<Texture2D>("UI/JV_Icon_Knife");
        }

        // 右下角：弓（箭射完變小刀）+ 剩下幾支箭（箭有 40 支，畫不下一支一支的圖示：改成一支箭的圖示 + 數字）
        // 跟道具格同一塊布（PaperPanel），圖示用墨色畫；疊在道具格上面（道具多的時候往上推，不會蓋住）
        // 跟道具格一起照螢幕大小放大（GameUI.Hud）：下面都是放大前的像素
        using var hud = GameUI.Hud();
        const float ArrowW = 12f, ArrowH = 40f;
        float boxY = GameUI.HudH - 160f;
        if (PlayerItems.HudTop > 0f) boxY = Mathf.Min(boxY, PlayerItems.HudTop - 58f - 12f);
        var box = new Rect(GameUI.HudW - 250f, boxY, 230f, 58f);
        var prev = GUI.color;
        using (GameUI.PaperPanel(box))
        {
            Color ink = GameUI.OnPaperNow ? MenuSkin.Ink : Color.white;
            var icon = Arrows > 0 ? bowIcon : knifeIcon;
            GUI.color = ink;
            if (icon != null) GUI.DrawTexture(new Rect(box.x + 6f, box.y + 5f, 48f, 48f), icon, ScaleMode.ScaleToFit, true);
            var ar = new Rect(box.x + 66f, box.y + 9f, ArrowW, ArrowH);
            GUI.color = Arrows > 0 ? ink : new Color(ink.r, ink.g, ink.b, GameUI.OnPaperNow ? 0.2f : 0.25f);
            if (arrowIcon != null) GUI.DrawTexture(ar, arrowIcon, ScaleMode.ScaleToFit, true);
            else GUI.DrawTexture(new Rect(ar.x + 5f, ar.y, 2f, ar.height), Texture2D.whiteTexture);
            arrowCountStyle ??= new GUIStyle(GameUI.Small) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, richText = true };
            arrowCountStyle.normal.textColor = Color.white;
            // 箭用完：數字變紅（紙上用朱紅）
            GUI.color = Arrows > 0 ? ink : GameUI.OnPaperNow ? new Color(0.7f, 0.15f, 0.1f, 1f) : new Color(1f, .55f, .5f, 1f);
            GUI.Label(new Rect(box.x + 88f, box.y + 4f, box.width - 94f, 50f), $"{Arrows} <size=16>/ {MaxArrows}</size>", arrowCountStyle);
        }

        if (notice >= 0f && Time.unscaledTime - notice < 3f)
        {
            hudStyle ??= new GUIStyle(GameUI.Small) { fontSize = 17, alignment = TextAnchor.MiddleRight };
            GUI.color = new Color(GameUI.Accent.r, GameUI.Accent.g, GameUI.Accent.b, Mathf.Clamp01(3f - (Time.unscaledTime - notice)));
            GameUI.HudLabel(new Rect(box.x - 140f, box.y - 30f, box.width + 130f, 26f), "箭射完了，換成小刀（撿回地上的箭，或回鐵匠鋪補箭）", hudStyle);
        }
        GUI.color = prev;
    }
}

/// <summary>
/// 刀氣（AnimeSwordArc）在這一幀所有擺姿勢的程式（PlayerLoadout 32000、SwingBodyAccent 32100、TetherRopeVisual 32200、
/// BenchSeat 32350、PlayerDynamicBones 32500、喝藥 32600、WeaponForge 32650）都跑完之後才取樣、更新：
/// 刀氣貼著畫面上真正的刀 / 槍。拿掉或關掉這個元件，刀氣回到原本自己的時間取樣
/// </summary>
[DefaultExecutionOrder(32690)]
public sealed class ArcLateSampler : MonoBehaviour
{
    public AnimeSwordArc arc;

    void OnEnable() { if (arc != null) arc.sampleLate = true; }
    void OnDisable() { if (arc != null) arc.sampleLate = false; }

    void LateUpdate()
    {
        if (arc == null) { enabled = false; return; }
        arc.sampleLate = true;
        if (arc.isActiveAndEnabled) arc.LateTick();
    }
}
