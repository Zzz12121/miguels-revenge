using UnityEngine;

/// <summary>
/// 盾牌與弓箭的動畫（貓戰士 PlayerVisualAnimator 的補充，掛在同一個物件上，會自動加上）：
///   ShieldBash   右鍵按一下舉盾衝撞（整段播完）
///   BlockIdle    右鍵按住舉盾格擋
///   BlockHit     用盾牌擋下攻擊（破防的那一下由 PlayerVisualAnimator 播受擊）
///   盾反突刺     身體用 ShieldBash 往前頂，右手由 ShieldCounterPose 擺成突刺（會自動加上）
///   BowDraw      第二關在船上拉弓：瞄準時停在拉滿弓、射箭時放手（Mixamo Longbow 的拉弓放箭）
/// 動畫狀態在 AC_PlayerCatWarrior.controller（用聖騎士的 Mixamo 動畫，Humanoid 可以直接套用）。
/// 弓箭模式時左手拿敵艦弓箭手的弓（PlayerArcherBow，會自動加上），光劍收在腰上。
/// 盾牌是原本聖騎士的盾牌模型，由 PlayerPaladinShield 負責。
/// 播這些動畫的時候 Overriding = true，PlayerVisualAnimator 不會切去待機 / 移動動畫。
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerShieldBowAnimator : MonoBehaviour
{
    [Tooltip("拉弓動畫播到多少比例算「拉滿弓」，瞄準時停在這裡")]
    [Range(0.2f, 0.9f)] public float bowFullDraw = 0.55f;
    [Tooltip("放箭時動畫的播放速度")]
    public float bowReleaseSpeed = 1.8f;
    [Tooltip("盾牌擋下攻擊的動畫要播多久 (秒)")]
    public float blockHitDuration = 0.35f;

    Animator animator;
    PlayerCombat combat;
    PlayerHealth health;
    PlayerWeaponPresenter weaponPresenter;
    PlayerVisualAnimator visual;
    /// <summary>刀劍格擋（PlayerCombat.swordParry）：不播舉盾 / 盾牌擋下的動畫，姿勢交給 SwordParryPose</summary>
    bool SwordParry => combat != null && combat.swordParry;

    string current;          // 目前由這裡播的狀態（null = 交給 PlayerVisualAnimator）
    float busyUntil;         // 盾擊 / 擋下 / 放箭還沒播完
    bool bowAiming, bowShown;
    float redrawAt = float.PositiveInfinity;

    /// <summary>
    /// 拉弓時照樣播平常的站立 / 走路動畫，不換成 BowDraw（那個站姿兩腳張開、人會矮一截）：
    /// 弓與小刀的手臂和側身由 PlayerLoadout 擺、腳步由 BowAimFootwork 處理。船戰那一關維持原本的 BowDraw。PlayerLoadout 設定
    /// </summary>
    [System.NonSerialized] public bool keepLocomotionWhileAiming;

    /// <summary>正在播盾牌 / 弓箭動畫：PlayerVisualAnimator 不要切別的動畫</summary>
    public bool Overriding => current != null;

    void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<PlayerHealth>();
        animator = GetComponentInChildren<Animator>(true);
        weaponPresenter = GetComponentInChildren<PlayerWeaponPresenter>(true);
        if (GetComponent<PlayerArcherBow>() == null) gameObject.AddComponent<PlayerArcherBow>();
        if (GetComponent<ShieldCounterPose>() == null) gameObject.AddComponent<ShieldCounterPose>();
        if (GetComponent<SwordParryPose>() == null) gameObject.AddComponent<SwordParryPose>();   // 刀劍格擋的姿勢
        visual = GetComponent<PlayerVisualAnimator>();
    }

    void OnEnable()
    {
        if (combat != null)
        {
            combat.OnShieldBash += HandleShieldBash;
            combat.OnBlockChanged += HandleBlockChanged;
            combat.OnBlockedHit += HandleBlockedHit;
            combat.OnShieldCounter += HandleShieldCounter;
            combat.OnShieldParry += HandleShieldParry;
            combat.OnBowAim += HandleBowAim;
            combat.OnBowShot += HandleBowShot;
        }
        if (health != null) health.OnDied += Release;
    }

    void OnDisable()
    {
        if (combat != null)
        {
            combat.OnShieldBash -= HandleShieldBash;
            combat.OnBlockChanged -= HandleBlockChanged;
            combat.OnBlockedHit -= HandleBlockedHit;
            combat.OnShieldCounter -= HandleShieldCounter;
            combat.OnShieldParry -= HandleShieldParry;
            combat.OnBowAim -= HandleBowAim;
            combat.OnBowShot -= HandleBowShot;
        }
        if (health != null) health.OnDied -= Release;
        Release();
    }

    bool CanAnimate => animator != null && animator.enabled && animator.runtimeAnimatorController != null && (health == null || !health.IsDead) && !(GetComponent<CalligraphyPlayerControl>()?.Active ?? false);

    void Play(string state, float fade, float speed = 1f)
    {
        if (!CanAnimate) return;
        animator.speed = speed;
        animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        current = state;
    }

    /// <summary>交還給 PlayerVisualAnimator（回到待機）</summary>
    void Release()
    {
        if (current == null) return;
        current = null;
        bowAiming = false;
        redrawAt = float.PositiveInfinity;
        if (animator == null || !animator.isActiveAndEnabled) return; // 關掉 / 離開場景時 Animator 已經停用
        animator.speed = 1f;
        if (health == null || !health.IsDead) animator.CrossFadeInFixedTime("Idle", 0.15f, 0, 0f);
    }

    void Update()
    {
        if (!CanAnimate) { current = null; return; }

        // 拉弓瞄準：播到拉滿弓就停住
        if (current == "BowDraw" && bowAiming && Time.time >= busyUntil)
        {
            var st = animator.GetCurrentAnimatorStateInfo(0);
            animator.speed = st.IsName("BowDraw") && st.normalizedTime >= bowFullDraw ? 0f : 1f;
        }
        // 放完箭：還在瞄準就重新拉弓，沒有就回到待機
        if (Time.time >= redrawAt)
        {
            redrawAt = float.PositiveInfinity;
            if (bowAiming) Play("BowDraw", 0.15f);
            else Release();
        }

        if (Time.time < busyUntil) return;

        // 盾擊 / 擋下播完：還舉著盾就回到格擋姿勢，不然交還
        if (current == "ShieldBash" || current == "BlockHit")
        {
            if (combat != null && combat.IsBlocking && !SwordParry) Play("BlockIdle", 0.1f);
            else Release();
        }
        else if (current == "BlockIdle" && (combat == null || !combat.IsBlocking))
        {
            Release();
        }
    }

    // ---------------- 盾牌 ----------------

    void HandleShieldBash()
    {
        Play("ShieldBash", 0.06f);
        busyUntil = Time.time + combat.shieldBashWindup + combat.shieldBashActive + combat.shieldBashRecovery;
    }

    void HandleBlockChanged(bool blocking)
    {
        if (blocking && Time.time >= busyUntil && !SwordParry) Play("BlockIdle", 0.1f);
    }

    void HandleBlockedHit(bool broke)
    {
        if (broke)
        {
            // 破防：放下盾牌，受擊動畫交給 PlayerVisualAnimator
            busyUntil = 0f;
            Release();
            return;
        }
        if (combat.IsShieldBashing) return; // 盾擊中擋到不打斷盾擊動畫
        if (SwordParry) return;             // 刀劍格擋：架開的動作由 SwordParryPose 擺
        Play("BlockHit", 0.05f, 1.2f);
        busyUntil = Time.time + blockHitDuration;
    }

    void HandleShieldCounter(float duration)
    {
        if (SwordParry)
        {
            // 刀劍格擋的反擊：第一刀的斜斬（時間跟 PlayerCombat 的反擊判定一樣）
            Release();
            if (visual != null) visual.PlaySwordAttack(0);
            return;
        }
        // 身體往前頂（盾擊的動作，播快一點）；右手的突刺姿勢由 ShieldCounterPose 疊上去
        Play("ShieldBash", 0.05f, 1.35f);
        busyUntil = Time.time + duration;
    }

    void HandleShieldParry(Vector3 point, Vector3 from) => ShieldParryVFX.Spawn(point, from);

    // ---------------- 弓箭 ----------------

    void HandleBowAim(bool aiming)
    {
        bowAiming = aiming;
        if (keepLocomotionWhileAiming)
        {
            if (current == "BowDraw") Release();
            bowAiming = aiming;
            return;
        }
        if (aiming) Play("BowDraw", 0.1f);
        else if (Time.time >= busyUntil) Release();
    }

    void HandleBowShot()
    {
        // 平常射箭不換動畫；連擊技（BowStunts 會先關掉 PlayerVisualAnimator）照舊播放箭
        if (keepLocomotionWhileAiming && (bowAiming || visual == null || visual.enabled)) return;
        // 已經拉滿：直接放手往下播；沒瞄準就射：從頭快速拉弓放箭
        if (current != "BowDraw") Play("BowDraw", 0.05f, bowReleaseSpeed);
        else animator.speed = bowReleaseSpeed;
        busyUntil = Time.time + 0.45f;
        redrawAt = busyUntil;
    }

    void LateUpdate()
    {
        bool want = combat != null && combat.bowMode && (health == null || !health.IsDead);
        if (want == bowShown) return;
        bowShown = want;
        if (want && weaponPresenter != null) weaponPresenter.SheatheNow(); // 拿弓時光劍收在腰上
        if (!want && current == "BowDraw") Release();
    }
}
