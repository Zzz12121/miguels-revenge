using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家的攻擊：
/// - 滑鼠左鍵：近戰揮劍連擊（三段連擊），攻擊方向 = 鏡頭朝向
/// - 滑鼠右鍵（隻狼式）：按住 = 普通防禦（正面攻擊只減傷，不噴火花、不慢動作、不會被打出硬直）；
///   剛按下的 perfectParryWindow 秒內擋到 = 彈反：0 傷害、刀身火花、慢動作、側身、敵人後仰硬直。
///   彈反後 parryCounterWindow 秒內按攻擊 = 反擊（第一刀斜斬，拿長槍是往前一刺，傷害 counterDamage）；不按就沒有反擊。
///   連點右鍵：放下後 parryRepressLockout 秒內又按下，這次沒有彈反判定（不能亂按）。格擋本身不會傷到敵人（盾擊衝撞預設關閉：shieldBashEnabled）。
///   swordParry 關掉：彈反時改成原本的舉盾彈開（反擊是往前突刺）。
///   blockHitsBeforeBreak > 0 時連續擋到那一下會破防（預設 0 = 不限次數）
/// - shieldBashEnabled 打開時，右鍵按一下 = 舊的舉盾衝撞（盾擊）
/// - 弓箭（bowMode：船戰登船，或拿到弓箭技能 / 鐵匠鋪換弓）：右鍵按住瞄準、左鍵射箭，陸地和船上的敵人都射得到
/// </summary>
public partial class PlayerCombat : MeleeCombat
{
    [Header("測試與倍率")]
    [Tooltip("玩家攻擊力倍率")]
    public float damageMultiplier = 1f;
    [Tooltip("攻擊速度倍率：1 = 原本，1.3 = 快 30%。抬手、揮刀、收招、空中刀、揮刀動畫一起變快（判定和畫面一直對得上），接招容錯時間不變")]
    [Range(0.5f, 2f)] public float attackSpeed = 1.4f;   // 12/10：1.3 → 1.4，整體節奏加快
    public override float AttackSpeed => attackSpeed;
    [Range(.1f,2f),Tooltip("普通攻擊收招間隔倍率；不改抬手與命中時間。")]
    public float normalAttackIntervalMultiplier=.8f;
    public override float NormalAttackIntervalMultiplier => normalAttackIntervalMultiplier;

    [Header("盾擊（右鍵按一下，在陸地上）")]
    [Tooltip("打開：右鍵按一下 = 往前頂的盾擊（會傷到敵人）。關閉（預設）：舉盾不會造成傷害，傷害只來自盾反突刺")]
    public bool shieldBashEnabled = false;
    public float shieldBashDamage = 8f;
    [Tooltip("把敵人撞開的力道")]
    public float shieldBashKnockback = 10f;
    [Tooltip("舉起盾牌到撞出去的時間 (秒)")]
    public float shieldBashWindup = 0.22f;
    [Tooltip("有撞擊判定的時間 (秒)")]
    public float shieldBashActive = 0.15f;
    [Tooltip("撞完之後收盾的時間 (秒)")]
    public float shieldBashRecovery = 0.45f;
    [Tooltip("兩次盾擊之間的冷卻 (秒)")]
    public float shieldBashCooldown = 0.8f;
    [Tooltip("盾擊時往前衝的力道")]
    public float shieldBashLunge = 7f;
    [Tooltip("判定球離角色中心往前多遠 / 半徑")]
    public float shieldBashReach = 1.1f, shieldBashRadius = 1.3f;

    [Header("格擋（隻狼式：右鍵按住防禦，剛按下的瞬間擋到 = 彈反）")]
    [Tooltip("按下右鍵後多久內擋到算「彈反」(秒)。這段時間就算已經放開右鍵，防禦也會撐到它結束")]
    public float perfectParryWindow = 0.2f;
    [Tooltip("放下防禦後多快又按下，這次就沒有彈反判定 (秒)：避免一直連點右鍵")]
    public float parryRepressLockout = 0.25f;
    [Tooltip("普通防禦（不是彈反）擋到時，傷害剩下幾成（0.3 = 只扣 30%）")]
    [Range(0f, 1f)] public float guardDamageTaken = 0.3f;
    [Tooltip("普通防禦擋到時被往後推的力道倍率")]
    [Range(0f, 1f)] public float guardPushback = 0.35f;
    [Tooltip("彈反之後多久內按攻擊 = 反擊 (秒)")]
    public float parryCounterWindow = 0.9f;
    [Tooltip("連續擋幾下會破防：第幾下的攻擊會穿過盾牌扣血（3 = 擋兩下，第三下扣血）。0 = 不限次數，永遠不會破防")]
    public int blockHitsBeforeBreak = 0;
    /// <summary>格擋有沒有次數限制（blockHitsBeforeBreak ≤ 0 = 沒有，永遠不會破防）</summary>
    public bool BlockLimited => blockHitsBeforeBreak > 0;
    [Tooltip("舉盾時的移動速度倍率（0 = 站著不能動）。")]
    [Range(0f, 1f)] public float blockMoveMultiplier = 0.35f;
    [Tooltip("破防之後多久不能再舉盾 (秒)")]
    public float guardBreakTime = 0.8f;
    [Tooltip("攻擊要從正面多少範圍內來才擋得住（和面向的夾角餘弦，0.3 ≈ 前方 145 度）")]
    [Range(-1f, 1f)] public float blockFrontDot = 0.3f;

    [Header("盾反（擋下攻擊 → 彈開敵人 → 突刺）")]
    public bool parryEnabled = true;
    [Tooltip("在擋下的那個方向多遠內找攻擊的敵人 (m)")]
    public float parrySearchRadius = 3.6f;
    [Tooltip("把敵人彈開的力道")]
    public float parryKnockback = 9f;
    [Tooltip("敵人被彈開後硬直幾秒（不扣血）")]
    public float parryStagger = 0.75f;
    [Tooltip("彈開之後隔多久出突刺 (秒)")]
    public float counterDelay = 0.12f;
    [Tooltip("突刺往前衝的力道")]
    public float counterLunge = 10f;
    [Tooltip("突刺有判定的時間 / 刺完收招的時間 (秒)")]
    public float counterActive = 0.16f, counterRecovery = 0.32f;
    [Tooltip("突刺判定：離角色多遠 / 半徑")]
    public float counterReach = 1.7f, counterRadius = 0.9f;
    [Tooltip("反擊的傷害：不管拿哪一種武器都一樣（武器沒升級時；再乘鐵匠鋪升級、精熟度、攻擊力加成）")]
    public float counterDamage = 500f;
    [Tooltip("固定被打幾下就死的敵人：反擊算這麼多下")]
    public float counterDamageMultiplier = 2f;

    [Header("刀劍格擋（取代盾牌）")]
    [Tooltip("開著（預設）：格擋不拿盾牌，改用刀擋＋側身躲開；擋到時噴火花、時間變慢、敵人往後仰，接著反手一刀。\n關掉 = 原本的盾牌格擋與盾反突刺")]
    public bool swordParry = true;
    [Tooltip("擋到攻擊時時間變成幾倍（0.8 = 慢 20%）")]
    [Range(0.3f, 1f)] public float parrySlowScale = 0.8f;
    [Tooltip("慢動作維持幾秒（真實時間）")]
    public float parrySlowSeconds = 0.7f;
    [Tooltip("被擋下的敵人上身往後仰幾度")]
    public float enemyRecoilDegrees = 24f;
    [Tooltip("普通防禦（不是彈反）擋到時，敵人上身往後仰幾度（不會僵直）；0 = 不仰")]
    public float guardRecoilDegrees = 8f;
    [Tooltip("刀劍格擋時，敵人被推開的力道 = parryKnockback × 這個（盾反是整個彈飛；刀擋只推開一點，敵人留在反擊打得到的距離）")]
    [Range(0f, 1f)] public float swordParryPush = 0.3f;
    /// <summary>刀劍格擋擋到攻擊、往側邊跨步（+1 = 往右、-1 = 往左）：姿勢用</summary>
    public event System.Action<float> OnSwordSidestep;
    float nextSidestepSide = 1f;
    /// <summary>要不要顯示盾牌：刀劍格擋時只有盾擊會拿出盾牌</summary>
    public bool ShowShield => swordParry ? IsShieldBashing : ShieldUp;

    /// <summary>正在盾反突刺（彈開敵人後往前刺）</summary>
    public bool IsShieldCountering { get; private set; }
    /// <summary>盾反成功（盾牌上的位置、攻擊來的方向）：特效用</summary>
    public event System.Action<Vector3, Vector3> OnShieldParry;
    /// <summary>開始突刺（參數 = 突刺總長度秒數）：動畫用</summary>
    public event System.Action<float> OnShieldCounter;
    /// <summary>突刺目前的進度（0~1：0~delay 是準備、之後是刺出與收招）。姿勢用</summary>
    public float CounterProgress { get; private set; }
    Coroutine counterRoutine;
    readonly Collider[] parryOverlap = new Collider[32];

    /// <summary>正在盾擊（舉著盾牌往前頂）</summary>
    public bool IsShieldBashing { get; private set; }
    /// <summary>正在按住右鍵舉盾格擋</summary>
    public bool IsBlocking { get; private set; }
    /// <summary>盾牌舉著（格擋或盾擊中）：正面攻擊會被擋下</summary>
    public bool ShieldUp => IsBlocking || IsShieldBashing || IsShieldCountering;
    /// <summary>這一輪連續擋了幾下（放下盾牌或破防就歸零）</summary>
    public int BlockStreak { get; private set; }
    /// <summary>盾擊開始時通知外面（模型動畫用）</summary>
    public event System.Action OnShieldBash;
    /// <summary>玩家的近戰 / 盾擊打中目標（目標、命中點、傷害、是否重擊）。打擊感回饋（PlayerHitFeedback）用。</summary>
    public static event System.Action<IDamageable, Vector3, float, bool> OnHitLanded;
    /// <summary>開始 / 停止格擋</summary>
    public event System.Action<bool> OnBlockChanged;
    /// <summary>用盾牌擋下攻擊（參數 true = 這一下破防了）</summary>
    public event System.Action<bool> OnBlockedHit;
    float nextBashTime, guardBrokenUntil = float.NegativeInfinity, lastBlockTime = float.NegativeInfinity;
    bool lastBlockBroke;
    float parryWindowEnd = float.NegativeInfinity, guardMinUntil = float.NegativeInfinity, lastGuardLowered = float.NegativeInfinity;
    Component parryCounterTarget;
    float parryCounterUntil = float.NegativeInfinity;
    /// <summary>剛剛那一下是普通防禦擋到（減傷、不會僵直）：PlayerHealth 用</summary>
    public bool LastHitGuarded { get; private set; }
    /// <summary>剛彈反成功、還可以按攻擊反擊</summary>
    public bool CounterReady => parryCounterTarget != null && Time.time <= parryCounterUntil;
    Coroutine shieldBashRoutine;

    [Header("弓箭（VikingBoat 登船、或 PlayerLoadout 換成弓時打開）")]
    [Tooltip("打開後：右鍵按住瞄準（鏡頭拉近放大），左鍵射箭；不能揮劍")]
    public bool bowMode;
    public float arrowSpeed = 70f;
    [Tooltip("兩支箭之間的冷卻 (秒)")]
    public float arrowCooldown = 0.55f;
    [Tooltip("沒有瞄準直接射時，箭的散佈角度（度）")]
    public float hipFireSpread = 2.5f;
    [Tooltip("箭射中一般目標（IDamageable）時的傷害。拿弓時由 PlayerLoadout 依蓄力設定")]
    public float arrowDamage = 0f;
    [Tooltip("瞄準中（右鍵按住）射箭時的散佈角度（度）；0 = 正中準心。鐵匠鋪的弓依蓄力的程度設定")]
    public float aimedSpread = 0f;
    /// <summary>剛射出一支箭（箭的 GameObject）：換箭的外觀用</summary>
    public event System.Action<GameObject> OnArrowSpawned;

    /// <summary>正在按住右鍵瞄準</summary>
    public bool IsAimingBow { get; private set; }
    /// <summary>瞄準中、或剛射完箭：角色面向由弓箭控制（VikingBoat 不要把角色轉回船頭）</summary>
    public bool ControlsFacing => IsAttacking || ShieldUp || (bowMode && (IsAimingBow || Time.time < faceAimUntil));
    public event System.Action<bool> OnBowAim;   // true = 開始瞄準，false = 放開
    public event System.Action OnBowShot;

    float nextArrowTime, faceAimUntil;
    float hitMarkerTime = float.NegativeInfinity;
    bool hitMarkerValid;

    PlayerHealth health;
    [Header("輸入緩衝")]
    [Range(.05f, .3f)] public float attackBufferSeconds = .16f;
    [Range(0f, 90f)] public float initialAttackTurn = 35f;
    [Min(0f)] public float anticipationTurnSpeed = 540f;
    [Range(.05f, .3f)] public float blockBufferSeconds = .12f;
    CombatInputBuffer blockBuffer;
    CombatInputBuffer attackBuffer;
    bool attackQueued => attackBuffer.Pending;
    PlayerWeaponPresenter hitWeapon;
    bool hitWindow, sampledBlade;
    float swingDamage;
    Vector3 previousBladeBase, previousBladeTip;
    readonly Collider[] bladeOverlap = new Collider[96];
    [Header("武器掃掠")]
    [Range(.05f, .5f)] public float bladeRadius = .18f;

    protected override void Awake()
    {
        base.Awake();
        health = GetComponent<PlayerHealth>();
        if (!GetComponent<PlayerMeleeSweepDriver>()) gameObject.AddComponent<PlayerMeleeSweepDriver>();
        // 跳劈落地：地面衝擊 + 鏡頭震動
        OnPlungeLanded += p =>
        {
            PlayerInkSpatter.Impact(this, p + transform.forward * hitForwardOffset + Vector3.up * .1f, new Color(1f, .85f, .55f), .7f);
            var plungeInk = PlayerInkSpatter.For(this);
            if (plungeInk) plungeInk.Slam(p + transform.forward * hitForwardOffset, transform.forward, .7f, 1.8f);   // 墨風格：跳劈落地的墨環
            ThirdPersonCamera.ShakeMain(.28f, .22f);
            GameAudio.PlayAt(GameAudio.Pick(hitSound, "SFX/RPG/chop"), p, soundVolume, .7f, 1f, 30f);
        };
        // 所有場景都共用同一個玩家物件；缺少時自動補上雙極牽引技能，
        // 靶場與正式關卡不需要各自維護一份技能 Prefab。
        if (GetComponent<EnergyTetherSkill>() == null)
            gameObject.AddComponent<EnergyTetherSkill>();
        // 跳躍、落地、揮刀、打中的音效（只加聲音）
        var sfx = GetComponent<PlayerSfx>();
        if (sfx == null) sfx = gameObject.AddComponent<PlayerSfx>();
        // 揮刀 / 砍中的聲音由 PlayerSfx 的武士刀錄音負責；這裡只把落地的「咚」調小（原本 0.7 太震）
        sfx.landVolume = 0.4f;
        // 揮刀時上半身擺動更明顯（只疊在動作上面）
        if (GetComponent<SwingBodyAccent>() == null) gameObject.AddComponent<SwingBodyAccent>();
        // 拉弓瞄準時走路：腿輪流踏步，不會整個人在地上滑（只動腿）
        if (GetComponent<BowAimFootwork>() == null) gameObject.AddComponent<BowAimFootwork>();
        // 幻影分身突進（空中側閃時按左鍵）/ 剪刀斬：自動補上
        phantom = GetComponent<PhantomStrike>();
        if (phantom == null) phantom = gameObject.AddComponent<PhantomStrike>();
    }

    PhantomStrike phantom;

    void Update()
    {
        if (controller == null || !controller.inputEnabled || controller.ActionsLocked || Time.timeScale <= 0f ||
            GameUI.OverlayOpen || InputBindings.ActionsSuppressedThisFrame || RangeInputSettings.InputBlocked || health != null && health.IsDead)
        {
            ClearBufferedInput();
            return;
        }
        if (controller.IsRolling)
        {
            if (Cursor.lockState == CursorLockMode.Locked && InputBindings.Pressed(GameAction.Attack))
                attackBuffer.Queue(attackBufferSeconds);
            if (Cursor.lockState == CursorLockMode.Locked && InputBindings.Pressed(GameAction.Block))
                blockBuffer.Queue(blockBufferSeconds);
            return;
        }
        if (bowMode)
        {
            UpdateBow();
            return;
        }
        if (Cursor.lockState != CursorLockMode.Locked) return;

        // 攻擊 / 格擋的按鍵在暫停選單「設定」裡可以改（預設 滑鼠左鍵 / 右鍵，手把 X / LT）
        bool leftClick = InputBindings.Pressed(GameAction.Attack);
        if (InputBindings.Pressed(GameAction.Block)) blockBuffer.Queue(blockBufferSeconds);
        bool rightClick = blockBuffer.Pending && CanDodgeCancel;
        if (rightClick)
        {
            blockBuffer.Clear();
            if (IsAttacking) CancelAttack();
        }

        // 受擊僵直中不能攻擊 / 舉盾
        if (controller.IsStunned)
        {
            attackBuffer.Clear();
            if (IsBlocking) SetBlocking(false, true);
            return;
        }

        // 幻影分身突進進行中：交給它；空中側閃時按左鍵 = 分身突進、分身還在時按左鍵 = 剪刀斬
        if (phantom != null)
        {
            if (phantom.Busy) return;
            if (leftClick && !ShieldUp && (phantom.TryStartFromDash() || phantom.TryScissor())) return;
        }

        // 右鍵按一下：舉盾衝撞（揮劍連擊中、破防中不能用）
        bool guardBroken = Time.time < guardBrokenUntil;
        if (IsShieldCountering) return;   // 突刺中：交給盾反流程
        if (shieldBashEnabled && rightClick && !IsAttacking && !IsShieldBashing && !guardBroken && Time.time >= nextBashTime)
        {
            if (IsBlocking) SetBlocking(false, false);
            shieldBashRoutine = StartCoroutine(ShieldBash());
            return;
        }

        // 彈反之後按攻擊：反擊（第一刀斜斬）
        if (leftClick && CounterReady && !IsAttacking)
        {
            var target = parryCounterTarget;
            parryCounterTarget = null;
            attackBuffer.Clear();
            counterRoutine = StartCoroutine(ShieldCounter(target));
            return;
        }
        // 防禦中按攻擊：放下防禦直接出刀
        if (leftClick && IsBlocking) SetBlocking(false, false);

        // 右鍵（隻狼式）：按下就舉起防禦，剛按下的 perfectParryWindow 秒內擋到 = 彈反；按住就一直防禦
        bool blockHeld = InputBindings.Held(GameAction.Block);
        if (rightClick && !IsBlocking && !IsAttacking && !IsShieldBashing && !guardBroken)
        {
            // 連點：剛放下又馬上按，這次沒有彈反判定（只是普通防禦）
            bool spam = Time.time - lastGuardLowered < parryRepressLockout;
            parryWindowEnd = spam ? float.NegativeInfinity : Time.time + perfectParryWindow;
            guardMinUntil = Time.time + perfectParryWindow;   // 點一下也會撐過彈反的判定時間
            SetBlocking(true, false);
        }
        // 出完刀 / 翻滾完還按著右鍵：回到防禦（沒有彈反判定，要彈反得重新按）
        else if (blockHeld && !rightClick && !leftClick && !attackQueued && !IsBlocking && !IsAttacking && !IsShieldBashing && !guardBroken)
        {
            parryWindowEnd = float.NegativeInfinity;
            SetBlocking(true, false);
        }
        if (IsBlocking && ((!blockHeld && Time.time >= guardMinUntil) || IsAttacking || IsShieldBashing || guardBroken))
            SetBlocking(false, !blockHeld);
        if (IsBlocking) controller.FaceDirection(GetAimDirection());

        if (!IsAttacking && attackQueued && !ShieldUp)
        {
            attackBuffer.Clear();
            heavyChain = false;
            BeginAttack();
        }

        // 有「重擊」能力：沒在攻擊時按下左鍵先開始蓄力，放開才出手；按住超過 heavyHoldTime 就是重擊（舉盾時不能蓄力）
        if (heavyAttackEnabled && !IsAttacking && !ShieldUp)
        {
            bool held = InputBindings.Held(GameAction.Attack);
            if (leftClick) { charging = true; chargeStart = Time.time; chargeFull = false; }
            if (charging && !chargeFull && held && Time.time - chargeStart >= heavyHoldTime)
            {
                chargeFull = true;
                GameAudio.Play("SFX/Magic/charge_full", transform.position, 0.45f, 1.1f, 0f, 0.3f);
                PlayerInkSpatter.Impact(this, transform.position + Vector3.up, new Color(1f, 0.6f, 0.2f));
            }
            if (charging && !held)
            {
                charging = false;
                heavyChain = chargeFull;
                BeginAttack();
            }
            return;
        }
        charging = false;

        // 左鍵：近戰連擊（攻擊中再按 = 接下一段）；舉盾、盾擊時不能揮劍
        if (leftClick && !ShieldUp)
        {
            heavyChain = false;
            if (!BeginAttack()) attackBuffer.Queue(attackBufferSeconds);
        }
    }

    // ---------------- 格擋（右鍵按住） ----------------

    /// <summary>開始 / 停止舉盾。released = 玩家放開右鍵（連續格擋的次數歸零）</summary>
    void SetBlocking(bool on, bool released)
    {
        if (IsBlocking == on) return;
        IsBlocking = on;
        if (on)
        {
            controller.lockRotation = true;
            controller.speedMultiplier = blockMoveMultiplier;
            // 舉盾前若正在跑，不能讓既有的水平慣性繼續把角色往前滑。
            controller.StopHorizontalMotion();
            GameAudio.Play("SFX/RPG/clothBelt2", transform.position, 0.6f, 1.1f, 0.05f, 1f, 20f);
        }
        else
        {
            controller.lockRotation = false;
            controller.speedMultiplier = 1f;
            if (released) BlockStreak = 0;
            lastGuardLowered = Time.time;
            parryWindowEnd = float.NegativeInfinity;
        }
        OnBlockChanged?.Invoke(on);
    }

    /// <summary>
    /// 舉盾時擋下正面的攻擊（PlayerHealth 受傷時呼叫）：回傳實際要扣的傷害。
    /// 擋下 → 0；有次數限制時，連續擋到第 blockHitsBeforeBreak 下 → 破防，這一下照扣、盾牌放下一會兒。
    /// knockback = 攻擊把玩家推開的方向（用來判斷攻擊從哪裡來；沒有方向的攻擊例如光束擋不住）
    /// </summary>
    public float ApplyShieldBlock(float damage, Vector3 knockback)
    {
        LastHitGuarded = false;
        if (!ShieldUp || bowMode || knockback.sqrMagnitude < 0.0001f) return damage;
        Vector3 from = -knockback; // 攻擊從哪個方向來
        from.y = 0f;
        if (from.sqrMagnitude < 0.0001f || Vector3.Dot(from.normalized, transform.forward) < blockFrontDot) return damage;

        // 彈反：剛按下右鍵的瞬間擋到（隻狼式）。0 傷害、火花、慢動作、敵人硬直；反擊要自己按攻擊
        if (parryEnabled && IsBlocking && Time.time <= parryWindowEnd && !IsShieldBashing)
        {
            lastBlockTime = Time.time;
            lastBlockBroke = false;
            Vector3 parryPoint = swordParry ? SwordContactPoint() : transform.position + Vector3.up * 1.1f + transform.forward * 0.7f;
            var attacker = FindParryTarget(from.normalized);
            OnShieldParry?.Invoke(parryPoint, from.normalized);
            OnBlockedHit?.Invoke(false);
            if (swordParry) SwordBlockFeedback(parryPoint, from.normalized, attacker);
            else { PlayerInkSpatter.Impact(this, parryPoint, new Color(1f, 0.95f, 0.7f)); ThirdPersonCamera.ShakeMain(0.06f, 0.1f); }
            if (attacker != null)
            {
                ParryPush(attacker);
                // 彈反：敵人整段僵直都往後仰著，小怪再播受擊動作，看得出被彈開了（刀擋、盾擋都一樣）
                ParryRecoil.Play(attacker, attacker.transform.position - transform.position, enemyRecoilDegrees, parryStagger);
                var visual = attacker.GetComponent<EnemyVisual>();
                if (visual != null) visual.PlayStagger(parryStagger);
                parryCounterTarget = attacker;
                parryCounterUntil = Time.time + parryCounterWindow;
            }
            return 0f;
        }

        BlockStreak++;
        lastBlockTime = Time.time;
        Vector3 shieldPoint = transform.position + Vector3.up * 0.3f + transform.forward * 0.6f;
        if (BlockLimited && BlockStreak >= blockHitsBeforeBreak)
        {
            // 破防：這一下穿過盾牌，盾牌放下一會兒
            BlockStreak = 0;
            lastBlockBroke = true;
            guardBrokenUntil = Time.time + guardBreakTime;
            SetBlocking(false, false);
            PlayerInkSpatter.Impact(this, shieldPoint, new Color(1f, 0.45f, 0.3f));   // 盾牌不放金屬聲
            ThirdPersonCamera.ShakeMain(0.2f, 0.2f);
            OnBlockedHit?.Invoke(true);
            return damage;
        }

        // 普通防禦：只減傷，沒有火花、慢動作、反擊；只有一聲悶響、被往後推一點，不會被打出硬直（PlayerHealth 看 LastHitGuarded）
        lastBlockBroke = false;
        LastHitGuarded = true;
        // 普通防禦也讓敵人的上身被頂回去一點（只是動作，不僵直、不打斷它的連擊）
        var guarded = guardRecoilDegrees > 0f ? FindParryTarget(from.normalized) : null;
        if (guarded != null) ParryRecoil.Play(guarded, guarded.transform.position - transform.position, guardRecoilDegrees);
        GameAudio.Play("SFX/Gen/hit_impact_" + Random.Range(1, 5), transform.position + Vector3.up, 0.3f, 0.7f, 0.05f, 1f, 20f);
        ThirdPersonCamera.ShakeMain(0.04f, 0.08f);
        OnBlockedHit?.Invoke(false);
        return damage * guardDamageTaken;
    }

    // ---------------- 刀劍格擋 ----------------

    /// <summary>刀擋到攻擊的位置：刀身中段（找不到刀就用胸口前方）</summary>
    Vector3 SwordContactPoint()
    {
        var presenter = GetComponentInChildren<PlayerWeaponPresenter>(true);
        if (presenter != null && presenter.BladeTip != null && presenter.BladePivot != null && presenter.IsDrawn)
            return Vector3.Lerp(presenter.BladePivot.position, presenter.BladeTip.position, 0.55f);
        return transform.position + Vector3.up * 1.35f + transform.forward * 0.6f;
    }

    /// <summary>刀擋到攻擊：金屬火花 + 慢動作 + 側步 + 敵人往後仰</summary>
    void SwordBlockFeedback(Vector3 point, Vector3 from, Component attacker)
    {
        // 火花（ShieldParryVFX 的閃光 / 火花 / 震波由 OnShieldParry 播；這裡再補一團刀碰刀的白熱火星和金屬聲）
        PlayerInkSpatter.Impact(this, point, new Color(1f, 0.85f, 0.45f));
        PlayerInkSpatter.Slash(this, point, from, new Color(1f, 0.7f, 0.3f));
        GameAudio.Play("SFX/RPG/metalLatch", point, 0.9f, Random.Range(1.35f, 1.55f), 0f, 1f, 30f);
        GameAudio.Play("SFX/RPG/metalClick", point, 0.7f, Random.Range(0.75f, 0.9f), 0f, 1f, 30f);
        ParrySlowMotion.Play(parrySlowScale, parrySlowSeconds);

        // 側身躲開：身體往左右交替倒開（SwordParryPose 擺姿勢）。腳不移動：嚴禁在地上滑
        float side = nextSidestepSide;
        nextSidestepSide = -nextSidestepSide;
        OnSwordSidestep?.Invoke(side);

    }

    // ---------------- 盾反（擋下 → 彈開 → 突刺） ----------------

    /// <summary>擋下的那個方向上，離盾牌最近的敵人（小怪 / Boss，任何 IDamageable）</summary>
    Component FindParryTarget(Vector3 from)
    {
        Vector3 center = transform.position + Vector3.up + from * (parrySearchRadius * 0.5f);
        int n = Physics.OverlapSphereNonAlloc(center, parrySearchRadius * 0.6f, parryOverlap, ~0, QueryTriggerInteraction.Ignore);
        Component best = null; float bestD = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var c = parryOverlap[i];
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            var target = c.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead || !(target is Component comp)) continue;
            Vector3 to = comp.transform.position - transform.position; to.y = 0f;
            if (to.magnitude > parrySearchRadius || Vector3.Dot(to.normalized, from) < 0.2f) continue;
            if (to.magnitude < bestD) { bestD = to.magnitude; best = comp; }
        }
        return best;
    }

    void ParryPush(Component attacker)
    {
        Vector3 push = attacker.transform.position - transform.position; push.y = 0f;
        push = push.sqrMagnitude > 0.001f ? push.normalized : transform.forward;
        var move = attacker.GetComponent<ThirdPersonController>();
        // 刀劍格擋：只推開一點點（後仰交給 ParryRecoil），敵人留在反擊打得到的地方；盾反照舊把敵人彈飛
        if (move != null) move.AddImpulse(swordParry ? push * parryKnockback * swordParryPush : push * parryKnockback + Vector3.up * 2f);
        var ai = attacker.GetComponent<EnemyAI>();
        if (ai != null) ai.Parried(parryStagger);
    }

    System.Collections.IEnumerator ShieldCounter(Component target)
    {
        IsShieldCountering = true;
        if (IsBlocking) SetBlocking(false, false);
        controller.lockRotation = true;
        controller.speedMultiplier = 0f;
        // 刀劍格擋：反擊 = 第一刀的斜斬（抬手 / 揮 / 收的時間跟揮刀動畫一樣，也跟著攻擊速度）
        float delay = swordParry ? Mathf.Max(counterDelay, WindupFor(0)) : counterDelay;
        float active = swordParry ? SwingFor(0) : counterActive;
        float recovery = swordParry ? RecoveryFor(0,false) * 0.7f : counterRecovery;
        float radius = swordParry ? Mathf.Max(counterRadius, hitRadius) : counterRadius;
        float total = delay + active + recovery;
        OnShieldCounter?.Invoke(total);
        float start = Time.time;
        var presenter = GetComponentInChildren<PlayerWeaponPresenter>(true);
        if (presenter != null) presenter.DrawForSeconds(total + 0.3f);

        // 轉向被彈開的敵人，稍微蓄勢
        while (Time.time - start < delay)
        {
            FaceTarget(target);
            CounterProgress = (Time.time - start) / total;
            yield return null;
        }

        // 刺出：往前衝 + 判定（同一個敵人只算一次）
        FaceTarget(target);
        if (!swordParry) controller.AddImpulse(transform.forward * counterLunge);   // 刀劍格擋：原地反手一刀，不往前滑
        GameAudio.Play("SFX/RPG/drawKnife2", transform.position + Vector3.up, 0.9f, 1.25f, 0.05f, 1f, 30f);
        var hit = new HashSet<object>();
        while (Time.time - start < delay + active)
        {
            CounterHitCheck(hit, radius);
            CounterProgress = (Time.time - start) / total;
            yield return null;
        }

        // 收招
        while (Time.time - start < total)
        {
            CounterProgress = (Time.time - start) / total;
            yield return null;
        }
        EndCounter();
    }

    void FaceTarget(Component target)
    {
        if (target == null) return;
        Vector3 d = target.transform.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) controller.FaceDirection(d.normalized);
    }

    /// <summary>counterDamage 是玩家平常的攻擊力（PlayerRig 的 damageMultiplier = 10）打出來的數字，攻擊力變高時照比例變多</summary>
    const float NormalDamageMultiplier = 10f;

    /// <summary>反擊的傷害：每種武器一樣；鐵匠鋪升級、精熟度、壯力藥、能力植物照乘</summary>
    float CounterDamage(IDamageable target)
    {
        if (perks == null) perks = GetComponent<PlayerPerks>();
        return counterDamage * damageMultiplier / NormalDamageMultiplier * WeaponForge.DamageScale / WeaponForge.BaseWeaponDamage
               * (perks != null ? perks.DamageScaleFor(target) : 1f);
    }

    void CounterHitCheck(HashSet<object> alreadyHit, float radius)
    {
        Vector3 center = transform.position + Vector3.up * 1.1f + transform.forward * counterReach;
        // 長槍刺得比刀遠：判定一路延伸到普攻戳得到的距離（刀和小刀不變）
        Vector3 far = center + transform.forward * Mathf.Max(0f, hitForwardOffset - counterReach);
        int n = Physics.OverlapCapsuleNonAlloc(center, far, radius, parryOverlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = parryOverlap[i];
            if (!CalligraphyWorldIsolation.Allows(c.transform)) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            var target = c.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead || alreadyHit.Contains(target)) continue;
            alreadyHit.Add(target);

            bool supportsClosest = c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider mc && mc.convex);
            Vector3 point = supportsClosest ? c.ClosestPoint(center) : c.bounds.ClosestPoint(center);
            float dealt = CounterDamage(target);
            if (target is EnemyHealth eh) eh.TakeDamage(dealt, point, counterDamageMultiplier);
            else target.TakeDamage(dealt, point);
            AfterHit(dealt, target);
            OnHitLanded?.Invoke(target, point, dealt, true);
            GameAudio.Play("SFX/Gen/hit_heavy_" + Random.Range(1, 3), point, 1f, 1f, 0.05f, 1f, 35f);
            GameAudio.Play("SFX/RPG/knifeSlice2", point, 0.45f, 1.1f, 0.05f, 1f, 35f);
            PlayerInkSpatter.Impact(this, point, new Color(1f, 0.75f, 0.3f));
            ThirdPersonCamera.ShakeMain(0.18f, 0.14f);
        }
    }

    /// <summary>反擊進行到哪（給長槍擺姿勢）：pull 抬手往後收、extend 往前刺、fade 快結束時淡出，都是 0 ~ 1</summary>
    public void CounterPhase(out float pull, out float extend, out float fade)
    {
        float delay = Mathf.Max(counterDelay, WindupFor(0)), active = SwingFor(0), recovery = RecoveryFor(0, false) * 0.7f;
        float t = CounterProgress * (delay + active + recovery);
        float back = Mathf.Clamp01((t - delay - active) / Mathf.Max(0.01f, recovery));
        extend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - delay) / Mathf.Max(0.01f, active * 0.6f))) * (1f - Mathf.SmoothStep(0f, 1f, back / 0.6f));
        pull = t < delay ? Mathf.SmoothStep(0f, 1f, t / delay) : t < delay + active ? 1f - extend : 0f;
        fade = 1f - Mathf.SmoothStep(0f, 1f, (back - 0.5f) / 0.5f);
    }

    void EndCounter()
    {
        if (counterRoutine != null) { StopCoroutine(counterRoutine); counterRoutine = null; }
        if (!IsShieldCountering) return;
        IsShieldCountering = false;
        CounterProgress = 0f;
        if (controller != null) { controller.speedMultiplier = 1f; controller.lockRotation = false; }
    }

    [Header("重擊（能力植物「重擊」會打開）")]
    [Tooltip("打開後：長按左鍵蓄力，放開打出重擊")]
    public bool heavyAttackEnabled;
    [Tooltip("按住多久算重擊 (秒)")]
    public float heavyHoldTime = 0.4f;
    public float heavyDamageScale = 1.5f;

    bool charging, chargeFull, heavyChain, heavySwing;
    float chargeStart;
    public bool IsChargingAttack => charging;
    public float ChargeProgress => charging ? Mathf.Clamp01((Time.time - chargeStart) / Mathf.Max(.01f, heavyHoldTime)) : 0f;

    [Tooltip("手上武器的傷害倍率（鐵匠鋪換武器時由 PlayerLoadout 設定，不會跟著存檔 / 換關卡；大刀 = 1）")]
    [System.NonSerialized] public float weaponDamageScale = 1f;

    /// <summary>玩家造成傷害的總倍率：基本倍率 × 武器 × 能力植物（低血量狂暴）</summary>
    float DamageScale(bool heavy, IDamageable target)
    {
        if (perks == null) perks = GetComponent<PlayerPerks>();
        return damageMultiplier * weaponDamageScale * (heavy ? heavyDamageScale : 1f) * (perks != null ? perks.DamageScaleFor(target) : 1f);
    }

    /// <summary>打中東西的瞬間（近戰、盾擊、箭）：傷害、打中的目標（箭射中時是 null）。打擊回饋（震動）用</summary>
    public event System.Action<float, IDamageable> OnDealtHit;

    /// <summary>技能自己造成傷害之後呼叫：跟普攻打中一樣算進打擊回饋（頓幀、震動、音效、戰鬥紀錄、能力加成）</summary>
    /// <param name="countsAsSkill">true = 技能打的（不累積技能條）；false = 一般招式（例如 × □ × 滑剷繞背斬），跟普攻一樣累積</param>
    /// <param name="gainsGauge">false = 一般招式這一下不累積技能條（例如繞背斬、弓的連擊技一次最多累積兩格）</param>
    public void ReportSkillHit(float dealt, IDamageable target, Vector3 point, bool heavy, bool countsAsSkill = true, bool gainsGauge = true)
    {
        ReportingSkillHit = countsAsSkill;   // 技能條（SkillGauge）只算普攻 / 一般招式：技能打的不累積
        ReportingNoGauge = !gainsGauge;
        try
        {
            AfterHit(dealt, target);
            OnHitLanded?.Invoke(target, point, dealt, heavy);
        }
        finally { ReportingSkillHit = false; ReportingNoGauge = false; }
    }
    /// <summary>正在回報的這一下不累積技能條（SkillGauge 用）</summary>
    public static bool ReportingNoGauge { get; private set; }
    /// <summary>正在回報技能造成的傷害（OnDealtHit 的接收者用來分辨普攻 / 技能）</summary>
    public static bool ReportingSkillHit { get; private set; }

    void AfterHit(float dealt, IDamageable target)
    {
        if (perks != null) perks.OnDealtDamage(dealt, target);
        OnDealtHit?.Invoke(dealt, target);
    }

    PlayerPerks perks;

    // ---------------- 盾擊（右鍵） ----------------

    readonly Collider[] bashOverlap = new Collider[32];

    /// <summary>
    /// 翻滾、跳躍或外部技能接管角色時，統一清掉所有暫時動作鎖。
    /// 避免協程被中斷後殘留低速倍率或鎖定轉向，造成角色看似無法移動。
    /// </summary>
    public void CancelTransientActions()
    {
        CancelAttack();
        CancelShieldBash();
        EndCounter();
        if (IsBlocking) SetBlocking(false, true);
        charging = false;
        chargeFull = false;
        heavyChain = false;
        attackBuffer.Clear();

        if (IsAimingBow)
        {
            IsAimingBow = false;
            OnBowAim?.Invoke(false);
            var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
            if (cam != null) cam.SetAiming(false, transform);
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        CancelShieldBash();
        EndCounter();
        if (IsBlocking) SetBlocking(false, true);
        charging = false;
        attackBuffer.Clear();

        if (IsAimingBow)
        {
            IsAimingBow = false;
            OnBowAim?.Invoke(false);
        }
    }

    void CancelShieldBash()
    {
        if (shieldBashRoutine != null)
        {
            StopCoroutine(shieldBashRoutine);
            shieldBashRoutine = null;
        }

        IsShieldBashing = false;
        if (controller != null)
        {
            controller.speedMultiplier = 1f;
            controller.lockRotation = false;
        }
    }

    System.Collections.IEnumerator ShieldBash()
    {
        IsShieldBashing = true;
        nextBashTime = Time.time + shieldBashCooldown;
        controller.FaceDirection(GetAimDirection());
        controller.lockRotation = true;
        controller.speedMultiplier = 0.2f;
        OnShieldBash?.Invoke();
        GameAudio.Play("SFX/RPG/clothBelt", transform.position, 0.8f, 0.9f, 0.05f, 1f, 25f);

        // 舉盾
        yield return new WaitForSeconds(shieldBashWindup);

        // 往前頂 + 判定
        controller.AddImpulse(transform.forward * shieldBashLunge);
        var hit = new HashSet<object>();
        float t = 0f;
        while (t < shieldBashActive)
        {
            BashHitCheck(hit);
            t += Time.deltaTime;
            yield return null;
        }

        // 收盾
        yield return new WaitForSeconds(shieldBashRecovery);
        controller.speedMultiplier = 1f;
        controller.lockRotation = false;
        IsShieldBashing = false;
        shieldBashRoutine = null;
    }

    void BashHitCheck(HashSet<object> alreadyHit)
    {
        Vector3 center = transform.position + transform.forward * shieldBashReach;
        int n = Physics.OverlapSphereNonAlloc(center, shieldBashRadius, bashOverlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = bashOverlap[i];
            if (!CalligraphyWorldIsolation.Allows(c.transform)) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            var target = c.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead || alreadyHit.Contains(target)) continue;
            alreadyHit.Add(target);

            Vector3 point = c.ClosestPoint(center);
            float dealt = shieldBashDamage * DamageScale(false, target);
            target.TakeDamage(dealt, point);
            AfterHit(dealt, target);
            OnHitLanded?.Invoke(target, point, dealt, true);

            // 盾擊的重點是把敵人撞開：額外的大力擊退
            var enemyMove = (target as Component) != null ? ((Component)target).GetComponent<ThirdPersonController>() : null;
            if (enemyMove != null)
            {
                Vector3 push = enemyMove.transform.position - transform.position;
                push.y = 0f;
                enemyMove.AddImpulse(push.normalized * shieldBashKnockback + Vector3.up * 2.5f);
            }

            PlayerInkSpatter.Impact(this, point, new Color(0.85f, 0.9f, 1f));   // 盾擊打中：不放金屬聲
            ThirdPersonCamera.ShakeMain(0.15f, 0.15f);
        }
    }

    // ---------------- 弓箭（在船上） ----------------

    void UpdateBow()
    {
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        bool aim = locked && (InputBindings.Held(GameAction.BowAim) || volleyAiming);   // 預設 滑鼠右鍵 / 手把 L2；大招五連箭瞄準中也算
        if (aim != IsAimingBow)
        {
            IsAimingBow = aim;
            var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
            if (cam != null) cam.SetAiming(aim, transform);
            OnBowAim?.Invoke(aim);
        }
        if (IsAimingBow) FaceCamera();
        if (volleyAiming) return;   // 大招五連箭瞄準中：發射由 VoidRendSkillDemo（VoidRendBowVolley）處理，不射普通箭

        // 射箭：攻擊鍵（滑鼠左鍵 / □），或拉弓瞄準中按「瞄準確認」（手把 R2；沒瞄準時 R2 是衝刺，不射）
        bool fire = InputBindings.Pressed(GameAction.Attack) || (IsAimingBow && InputBindings.PadPressed(GameAction.AimConfirm));
        if (locked && fire && Time.time >= nextArrowTime)
            ShootArrow();
    }

    void FaceCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 f = cam.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(f);
    }

    /// <summary>拿弓時的大招（五連爆裂箭）瞄準中：當成按住拉弓，但普通射箭鍵不射（VoidRendBowVolley 設定）</summary>
    [System.NonSerialized] public bool volleyAiming;
    /// <summary>上一支箭瞄準的那一點（準心打到的地方）：五連箭往這裡收攏</summary>
    public Vector3 LastAimPoint { get; private set; }

    /// <summary>現在準心對到的那一點（還沒射箭也算）：鏡頭正中間往前打一條線，第一個不是自己的東西；什麼都沒打到 = 前方 150 公尺</summary>
    public Vector3 LastAimPointOrAhead()
    {
        var cam = Camera.main;
        Ray ray = cam != null ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)) : new Ray(transform.position + Vector3.up, transform.forward);
        Vector3 best = ray.GetPoint(150f); float bestD = float.MaxValue;
        foreach (var h in Physics.RaycastAll(ray, 150f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform) || ArrowPassThrough.On(h.collider)) continue;
            if (h.distance < bestD) { bestD = h.distance; best = h.point; }
        }
        return best;
    }

    void ShootArrow() => FireArrow(0f, false);

    /// <summary>
    /// 大招五連箭的其中一支：往準心射、水平偏 yawDegrees 度，不散佈、不扣箭（OnBowShot 由呼叫的人決定要不要觸發）。
    /// 回傳射出去的箭，讓呼叫的人設定爆炸 / 軌跡
    /// </summary>
    public PlayerArrow FireVolleyArrow(float yawDegrees) => FireArrow(yawDegrees, true);

    /// <summary>
    /// 弓的連擊技（BowStunts）：不管準心，直接往 aimPoint（敵人身上）射一支箭。換外觀（OnArrowSpawned）之後再對準 aimPoint。
    /// 不扣箭、不播拉弓動畫（呼叫的人用 NotifyVolleyShot）
    /// </summary>
    public PlayerArrow FireArrowAt(Vector3 aimPoint)
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f + transform.forward * 0.6f;
        Vector3 dir = (aimPoint - origin).sqrMagnitude > 0.01f ? (aimPoint - origin).normalized : transform.forward;
        LastAimPoint = aimPoint;
        var arrowObj = EnemyBoat.CreateArrow(origin, dir);
        Destroy(arrowObj.GetComponent<Collider>());
        var arrow = arrowObj.AddComponent<PlayerArrow>();
        arrow.velocity = dir * arrowSpeed;
        arrow.owner = transform;
        arrow.ownerBoat = transform.parent;
        arrow.shooter = this;
        if (FindFirstObjectByType<VikingBoat>() == null) arrow.waterLevel = float.NegativeInfinity;
        OnArrowSpawned?.Invoke(arrowObj);
        Vector3 to = aimPoint - arrowObj.transform.position;
        if (to.sqrMagnitude > 0.01f)
        {
            arrow.velocity = to.normalized * arrowSpeed;
            arrowObj.transform.rotation = Quaternion.LookRotation(to);
        }
        GameAudio.Play("SFX/RPG/drawKnife3", origin, 0.6f, 1.7f, 0.08f, 0.5f, 30f);
        return arrow;
    }

    /// <summary>大招五連箭射完：通知動畫 / 箭數（整輪只算射一支）</summary>
    public void NotifyVolleyShot() { nextArrowTime = Time.time + arrowCooldown; OnBowShot?.Invoke(); }

    PlayerArrow FireArrow(float yawDegrees, bool volley)
    {
        nextArrowTime = Time.time + arrowCooldown;
        faceAimUntil = Time.time + 0.5f;
        FaceCamera();

        var cam = Camera.main;
        Vector3 origin = transform.position + Vector3.up * 0.5f + transform.forward * 0.6f;
        Vector3 target;
        // 往畫面正中央（準心）射：從鏡頭打一條線，找第一個不是自己 / 自己船的東西
        Ray ray = cam != null ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)) : new Ray(origin, transform.forward);
        float spread = volley ? 0f : IsAimingBow ? aimedSpread : hipFireSpread;
        if (spread > 0f)
        {
            // 沒瞄準（或沒蓄滿力）：準心附近隨機偏一點
            ray.direction = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * ray.direction;
        }
        target = ray.GetPoint(150f);
        float best = float.MaxValue;
        var aimHits = Physics.RaycastAll(ray, 150f, ~0, QueryTriggerInteraction.Ignore);
        Transform boat = transform.parent;
        foreach (var h in aimHits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (boat != null && h.collider.transform.IsChildOf(boat)) continue;
            if (ArrowPassThrough.On(h.collider)) continue;
            if (h.distance < best) { best = h.distance; target = h.point; }
        }

        Vector3 dir = (target - origin).normalized;
        LastAimPoint = target;
        var arrowObj = EnemyBoat.CreateArrow(origin, dir);
        Destroy(arrowObj.GetComponent<Collider>()); // 玩家的箭用射線判定，不需要觸發碰撞體
        var arrow = arrowObj.AddComponent<PlayerArrow>();
        arrow.velocity = dir * arrowSpeed;
        arrow.owner = transform;
        arrow.ownerBoat = boat;
        arrow.shooter = this;
        arrow.damage = arrowDamage * damageMultiplier * (volley ? 1f : BowCombatRules.NormalArrowScale);   // 拿弓的普通箭：一倍攻擊 = 揮砍 ×0.8（PlayerLoadout 依拉弓力道設定 arrowDamage）
        // 海面判定（箭低於 waterLevel 就當成掉進海裡）只有船戰用得到：在陸地上地面大約在 y = 0，
        // 瞄準敵人胸口的箭一往下掉就會被當成落海、還沒碰到敵人就消失
        if (FindFirstObjectByType<VikingBoat>() == null) arrow.waterLevel = float.NegativeInfinity;
        OnArrowSpawned?.Invoke(arrowObj);
        // 五連箭：先照正中間射（PlayerLoadout 換外觀時會對齊拉弓那條線 / 輔助瞄準），之後再轉到扇形的角度
        if (yawDegrees != 0f)
        {
            arrow.velocity = Quaternion.AngleAxis(yawDegrees, Vector3.up) * arrow.velocity;
            if (arrow.velocity.sqrMagnitude > 0.01f) arrowObj.transform.rotation = Quaternion.LookRotation(arrow.velocity);
        }

        GameAudio.Play("SFX/RPG/drawKnife3", origin, volley ? 0.4f : 0.85f, 1.6f, 0.08f, 0.5f, 30f);
        PlayerInkSpatter.Puff(this, origin, dir, new Color(0.9f, 0.95f, 1f, 0.5f));
        if (!volley) OnBowShot?.Invoke();
        return arrow;
    }

    /// <summary>PlayerArrow 射中東西時呼叫：valid = 射中船員（準心閃紅色 ✕），false = 射到船身</summary>
    /// <param name="dealtHit">false = 只顯示命中的準心提示，不算一次普攻命中（弓大招的爆炸不累積技能條；連擊技已經用 ReportSkillHit 算過一次）</param>
    /// <param name="damage">這支箭真正的傷害（含拉弓力道）；不給就用現在的 arrowDamage</param>
    public void NotifyArrowHit(bool valid, bool dealtHit = true, float damage = -1f)
    {
        hitMarkerTime = Time.time;
        hitMarkerValid = valid;
        if (valid && dealtHit) OnDealtHit?.Invoke(damage >= 0f ? damage : arrowDamage, null);
    }

    /// <summary>不顯示畫面下方船戰用的射箭說明（日式村莊的弓由 PlayerLoadout 打開這個）</summary>
    [System.NonSerialized] public bool hideBowHint;

    void OnGUI()
    {
        if (health != null && health.IsDead) return;
        var gm = GameManager.Instance;
        if (gm != null && gm.IsOverlayOpen || VitalsHud.Hidden) return;
        if (!bowMode)
        {
            DrawShieldHud();
            return;
        }

        if (CinematicView.Playing) return;   // 播動畫時不畫準心

        // 準心：瞄準時比較小、比較亮
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float gap = IsAimingBow ? 4f : 10f, len = IsAimingBow ? 9f : 7f;
        GUI.color = IsAimingBow ? new Color(1f, 1f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.6f);
        GUI.DrawTexture(new Rect(cx - gap - len, cy - 1f, len, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx + gap, cy - 1f, len, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 1f, cy - gap - len, 2f, len), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 1f, cy + gap, 2f, len), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 1f, cy - 1f, 2f, 2f), Texture2D.whiteTexture);

        // 命中提示：射中船員 → 紅色 ✕
        float since = Time.time - hitMarkerTime;
        if (since < 0.35f && hitMarkerValid)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUI.color = new Color(1f, 0.25f, 0.2f, 1f - since / 0.35f);
            GUI.Label(new Rect(cx - 30f, cy - 30f, 60f, 60f), "✕", style);
        }

        if (!hideBowHint)
        {
            var hint = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            GUI.color = new Color(1f, 1f, 1f, 0.75f);
            GUI.Label(new Rect(0f, Screen.height - 70f, Screen.width, 30f), "右鍵按住瞄準　左鍵射箭　只有射中船上的弓箭手才有效", hint);
        }
        GUI.color = Color.white;
    }

    /// <summary>舉盾時畫面下方顯示盾牌還能擋幾下；破防時跳出「破防！」</summary>
    void DrawShieldHud()
    {
        float sinceBlock = Time.time - lastBlockTime;
        bool show = ShieldUp || sinceBlock < 1f;
        if (!show) return;

        var style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        float cx = Screen.width * 0.5f, y = Screen.height * 0.72f;
        if (lastBlockBroke && sinceBlock < 1f)
        {
            // 朱紅的破布（跟其他重要的提示一樣），慢慢淡掉
            var torn = new Rect(cx - 70f, y - 44f, 140f, 36f);
            using (GameUI.PaperPanel(torn, true, 1f - sinceBlock))
            {
                GUI.color = new Color(1f, 1f, 1f, 1f - sinceBlock);
                GUI.Label(torn, "破防！", style);
            }
        }
        if (!ShieldUp || !BlockLimited) { GUI.color = Color.white; return; }   // 不限次數：不用顯示耐久格

        // 盾牌耐久：亮的格子 = 還能完全擋下幾下
        int total = Mathf.Max(1, blockHitsBeforeBreak);
        int left = total - 1 - BlockStreak; // 最後一格是「破防的那一下」
        const float w = 26f, h = 10f, gap = 6f;
        float x0 = cx - (total * w + (total - 1) * gap) * 0.5f;
        for (int i = 0; i < total; i++)
        {
            bool lit = i < left;
            GUI.color = lit ? new Color(0.85f, 0.9f, 1f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.6f);
            GUI.DrawTexture(new Rect(x0 + i * (w + gap), y, w, h), Texture2D.whiteTexture);
        }
        GUI.color = new Color(1f, 1f, 1f, 0.8f);
        var small = new GUIStyle(style) { fontSize = 15, fontStyle = FontStyle.Normal };
        var guardHint = new Rect(cx - 110f, y + 16f, 220f, 28f);
        using (GameUI.PaperPanel(guardHint)) GUI.Label(guardHint, left > 0 ? $"格擋中：還能擋 {left} 下" : "再被打中就會破防！", small);
        GUI.color = Color.white;
    }

    [Header("揮刀的空氣波動（判定傷害的那一刻，打沒打到都有）")]
    [Tooltip("預設關：揮刀改用動畫風刀氣（AnimeSwordArc），不再有空氣扭曲波")]
    public bool strikeAirWave = false;
    [Tooltip("波動半徑 = 判定球半徑 × 這個")]
    [Range(.2f, 1.5f)] public float strikeWaveScale = .75f;
    [Tooltip("扭曲強度：一般刀 / 第三刀、重擊、跳劈落地")]
    [Range(0f, 1f)] public float strikeWaveStrength = .22f, heavyWaveStrength = .32f;
    [Tooltip("擴散時間（秒）")]
    public float strikeWaveTime = .28f, heavyWaveTime = .4f;

    /// <summary>每一刀判定傷害的那一刻（判定球的中心、半徑）。幻影分身用這個跟著本尊一起砍</summary>
    public event System.Action<Vector3, float> OnStrike;

    protected override void OnStrikeMoment(Vector3 center, float radius, int index, bool landing)
    {
        OnStrike?.Invoke(center, radius);
        if (!strikeAirWave || AnimeSwordArc.Enabled) return;   // 改用動畫風刀氣：不產生空氣扭曲波
        bool big = landing || index == 2 || heavySwing;
        Vector3 at = center + Vector3.up * (landing ? -.3f : .2f); // 判定球中心大約在腰的高度；跳劈落地放低一點
        float r = radius * strikeWaveScale * (big ? 1.3f : 1f);
        ShockwaveFx.Spawn(at, r, big ? heavyWaveTime : strikeWaveTime, big ? heavyWaveStrength : strikeWaveStrength);
        if (big) ShockwaveFx.Spawn(at, r * .55f, heavyWaveTime * .8f, strikeWaveStrength, .07f); // 第二圈
    }

    protected override void OnSwingStart(int index)
    {
        attackBuffer.Clear();
        heavySwing = index == 0 && heavyChain; // 重擊只算蓄力放開的那一刀

    }

    public void ClearBufferedInput()
    {
        attackBuffer.Clear();
        blockBuffer.Clear();
        charging = false;
        chargeFull = false;
    }

    public override void CancelAttack()
    {
        ClearBufferedInput();
        base.CancelAttack();
    }

    protected override bool WantsNextHit() => attackQueued && !controller.HasBufferedDodge;
    protected override bool CanContinueAttack => health == null || !health.IsDead;

    protected override void FaceAttack(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < .001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), initialAttackTurn);
    }

    protected override void TrackAnticipation(float deltaTime)
    {
        Vector3 direction = GetAimDirection();
        direction.y = 0f;
        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                anticipationTurnSpeed * deltaTime);
    }

    // ---------------- 音效 ----------------

    protected override Vector3 GetAimDirection()
    {
        Transform cam = controller != null ? controller.cameraTransform : null;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        var orbit = cam ? cam.GetComponent<ThirdPersonCamera>() : null;
        if (orbit && orbit.LockedTarget) return orbit.LockedTarget.position - transform.position;
        if (controller && controller.DesiredMoveDirection.sqrMagnitude > .01f) return controller.DesiredMoveDirection;
        return orbit ? orbit.PlanarForward : cam != null ? cam.forward : transform.forward;
    }

    protected override bool TryDamage(Collider c, float damage, Vector3 hitPoint, HashSet<object> alreadyHit)
    {
        if(!CalligraphyWorldIsolation.Allows(c.transform))return false;
        var target = c.GetComponentInParent<IDamageable>();
        if (target == null || target.IsDead || target is BossHealth boss && boss.Invulnerable || BossHealth.IsUntouchable(target) || alreadyHit.Contains(target)) return false;

        alreadyHit.Add(target);
        float dealt = damage * DamageScale(heavySwing, target);
        target.TakeDamage(dealt, hitPoint);
        AfterHit(dealt, target);
        OnHitLanded?.Invoke(target, hitPoint, dealt, heavySwing || IsDashSlash); // 幻影突進 / 剪刀斬：打中的手感算重擊（頓幀久一點）
        if (heavySwing) PlayerInkSpatter.Impact(this, hitPoint, new Color(1f, 0.6f, 0.2f));

        return true;
    }
}
