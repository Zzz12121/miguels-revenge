using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 拿弓時的兩個連擊技（拿劍時同樣的按法是 LeapCleaveStrike / ShieldSlideStrike）。兩招射的都是藍紫色軌跡、射中會爆炸的箭：
///
///   前衝翻身三連射（按住衝刺時 跳躍 → 攻擊；PS4：按住 R2，△ 再 □）
///     衝向敵人 → 跳過敵人頭頂、在空中往前翻一圈 → 翻到頭下腳上、面朝敵人時（世界稍微變慢）連射三箭 → 落在敵人背後。
///     傷害：每支箭 = 弓箭一倍攻擊的 1.6 倍（BowCombatRules.SkillArrowDamage）
///
///   後翻三連射（翻滾 → 攻擊 → 翻滾；PS4：× □ ×）
///     往後翻滾離開敵人 → 轉身連射三箭 → 再往後跳一大步，拉開距離。
///     傷害：每支箭 = 弓箭一倍攻擊的 1.6 倍（BowCombatRules.SkillArrowDamage）
///
/// 整段無敵；附近沒有敵人時不會發動（照常跳 / 射箭 / 翻滾）。一般招式：不需要技能條，打中跟普攻一樣累積技能條。
/// 每射一支扣一支箭（PlayerLoadout）。不用在場景裡放東西：每個場景自動掛到玩家身上。
/// </summary>
[DefaultExecutionOrder(-300)]   // 要比 PlayerCombat / ThirdPersonController 早：最後一個按鍵在同一幀先被這裡接走
public sealed class BowStunts : MonoBehaviour
{
    [Header("按鍵判定")]
    [Tooltip("前衝翻身：按了跳躍之後，多久內按攻擊算數")]
    public float vaultComboWindow = .5f;
    [Tooltip("後翻：每一下之間最多隔幾秒（拿弓時常常翻滾後射箭再翻滾，太寬鬆會一直誤觸）")]
    public float retreatComboWindow = .4f;
    [Tooltip("後翻：敵人要在這個距離內才會發動（公尺）")]
    public float retreatRange = 30f;
    [Tooltip("冷卻時間（秒）：招式整段做完之後才開始算")]
    public float cooldown = 5f;
    [Tooltip("一招（三支箭）最多累積幾格技能條")]
    public int maxGaugeHits = 2;
    GaugeBudget gauge;
    public float searchRadius = 12f;

    [Header("箭")]
    [Tooltip("每支箭爆炸的半徑")]
    public float blastRadius = 1.4f;
    [Tooltip("三支箭之間隔多久（秒）")]
    public float shotInterval = .09f;

    [Header("前衝翻身三連射")]
    public float dashSeconds = .24f;
    public float vaultSeconds = .7f;
    [Tooltip("跳到敵人頭頂上方多高")]
    public float vaultAboveHead = 1.3f;
    [Tooltip("落在敵人背後多遠")]
    public float landBehind = 2f;
    [Tooltip("在頭頂射箭時世界變慢多少（1 = 不變慢）")]
    [Range(.2f, 1f)] public float apexTimeScale = .5f;

    [Header("後翻三連射")]
    public float rollSeconds = .38f;
    public float rollDistance = 2.6f;
    public float hopSeconds = .42f;
    public float hopDistance = 3.6f;
    public float hopHeight = 1.1f;

    public bool Playing { get; private set; }

    public enum Stunt { None, Vault, Retreat }
    /// <summary>正在做哪一招（沒在做 = None）：新手教學用來判斷玩家做對了哪一招</summary>
    public Stunt Current { get; private set; }
    /// <summary>某一招的冷卻剩幾秒（兩招各自冷卻；招式進行中 = 整段 cooldown）。給 MoveCooldownHud 畫圓形倒數</summary>
    public float CooldownRemainingFor(Stunt s) => Playing && Current == s ? cooldown : Mathf.Max(0f, nextUseBy[(int)s] - Time.unscaledTime);
    /// <summary>兩招裡比較久的那個冷卻</summary>
    public float CooldownRemaining => Mathf.Max(CooldownRemainingFor(Stunt.Vault), CooldownRemainingFor(Stunt.Retreat));

    ThirdPersonController motor;
    PlayerCombat combat;
    PlayerHealth health;
    CharacterController body;
    PlayerVisualAnimator visualDriver;
    Animator animator;
    Transform model;
    Vector3 modelPos;
    Quaternion modelRot;
    bool bodyWasEnabled, driverWasEnabled, slowed;
    float savedTimeScale = 1f, groundOffset;
    readonly float[] nextUseBy = new float[3];   // 依 Stunt 編號：前衝翻身、後翻各自冷卻

    float jumpAt = float.NegativeInfinity;
    int rollStep;
    float rollStepAt;

    static bool hooked;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => hooked = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
        Attach();
    }

    static void Attach()
    {
        foreach (var c in FindObjectsByType<PlayerCombat>(FindObjectsInactive.Exclude))
            if (c.GetComponent<PlayerHealth>() != null && c.GetComponent<BowStunts>() == null)
                c.gameObject.AddComponent<BowStunts>();
    }

    void Awake()
    {
        motor = GetComponent<ThirdPersonController>();
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<PlayerHealth>();
        body = GetComponent<CharacterController>();
        visualDriver = GetComponent<PlayerVisualAnimator>();
    }

    // ---------------- 按鍵判定 ----------------

    void Update()
    {
        if (Playing) return;
        if (combat == null || !combat.bowMode || Time.timeScale <= 0f || GameUI.OverlayOpen || RangeInputSettings.InputBlocked)
        { jumpAt = float.NegativeInfinity; rollStep = 0; return; }

        // 前衝翻身：按住衝刺 → 跳躍 → 攻擊
        bool sprintHeld = InputBindings.Held(GameAction.Sprint);
        if (sprintHeld && InputBindings.Pressed(GameAction.Jump)) jumpAt = Time.unscaledTime;
        if (sprintHeld && InputBindings.Pressed(GameAction.Attack) && Time.unscaledTime - jumpAt <= vaultComboWindow)
        {
            jumpAt = float.NegativeInfinity;
            if (FindTarget(out var t, out var d) && CanStart(Stunt.Vault))
            {
                InputBindings.SuppressActionsThisFrame();   // 這一下 □ 不要再射一支普通箭
                Current = Stunt.Vault;
                StartCoroutine(Vault(t, d));
                return;
            }
        }

        // 後翻：翻滾 → 攻擊 → 翻滾
        if (rollStep > 0 && Time.unscaledTime - rollStepAt > retreatComboWindow) rollStep = 0;
        bool roll = InputBindings.Pressed(GameAction.Roll);
        bool attack = InputBindings.Pressed(GameAction.Attack);
        if (roll && rollStep == 2)
        {
            rollStep = 0;
            if (FindTarget(out var t, out var d, retreatRange) && CanStart(Stunt.Retreat))
            {
                InputBindings.SuppressActionsThisFrame();   // 第三下 × 不要再翻滾一次
                Current = Stunt.Retreat;
                StartCoroutine(Retreat(t, d));
            }
            return;
        }
        if (attack && rollStep == 1) { rollStep = 2; rollStepAt = Time.unscaledTime; return; }
        if (roll) { rollStep = 1; rollStepAt = Time.unscaledTime; }
    }

    bool CanStart(Stunt s)
    {
        if (Time.unscaledTime < nextUseBy[(int)s] || motor == null || health == null || health.IsDead) return false;
        if (!PlayerSkillAvailability.CanStartWeaponMove(motor, visualDriver)) return false;
        if (PlayerLoadout.Current == WeaponLoadout.BowKnife && PlayerLoadout.Arrows <= 0) return false;
        foreach (var skill in FindObjectsByType<VoidRendSkillDemo>(FindObjectsInactive.Exclude))
            if (skill.IsPlaying) return false;
        return true;
    }

    bool FindTarget(out Transform target, out IDamageable damageable) => FindTarget(out target, out damageable, searchRadius);

    bool FindTarget(out Transform target, out IDamageable damageable, float radius)
    {
        target = null; damageable = null;
        Vector3 me = transform.position;
        Vector3 look = motor.cameraTransform != null ? motor.cameraTransform.forward : transform.forward;
        look = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
        float best = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(me + Vector3.up, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform)) continue;
            var d = c.GetComponentInParent<IDamageable>();
            if (d == null || d.IsDead || !(d is Component owner) || owner == null || owner.GetComponent<PlayerHealth>() != null) continue;
            if (BossHealth.IsUntouchable(d) || !BowCombatRules.IsEnemy(d)) continue;   // 只找敵人，樹、石頭不算
            Vector3 to = Vector3.ProjectOnPlane(owner.transform.position - me, Vector3.up);
            float score = to.magnitude * (1.6f - .6f * Vector3.Dot(look, to.normalized));
            if (score < best) { best = score; target = owner.transform; damageable = d; }
        }
        return target != null;
    }

    // ---------------- 前衝翻身三連射 ----------------

    IEnumerator Vault(Transform target, IDamageable damageable)
    {
        Begin();
        float perArrow = BowCombatRules.SkillArrowDamage(combat);
        gauge = new GaugeBudget(maxGaugeHits);   // 三支箭合計最多累積兩格技能條   // 每支箭 = 弓箭一倍攻擊 ×1.6
        var skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        try
        {
            float r = Radius(target, out float top);
            Vector3 dir = Flat(target.position - transform.position, transform.forward);

            // 1. 衝刺到起跳點
            float ground = GroundY(transform.position, out float gy) ? gy : transform.position.y - groundOffset;
            Vector3 start = transform.position;
            Vector3 takeoff = target.position - dir * Mathf.Max(2.4f, r + 1.4f);
            float dashLen = Vector3.ProjectOnPlane(takeoff - start, Vector3.up).magnitude;
            bool grounded = transform.position.y - ground < groundOffset + .3f;
            if (grounded && dashLen > .6f && Vector3.Dot(takeoff - start, dir) > 0f)
            {
                PlayState("Run", .05f);
                float seconds = Mathf.Lerp(dashSeconds * .6f, dashSeconds, Mathf.Clamp01(dashLen / 8f));
                float nextFx = 0f;
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    if (Gone(target, damageable)) yield break;
                    MoveOnGround(Vector3.Lerp(start, takeoff, t / seconds));
                    FaceTo(target.position);
                    if (t >= nextFx)
                    {
                        nextFx = t + .05f;
                        PlayerInkSpatter.Puff(this, transform.position - Vector3.up * groundOffset + Vector3.up * .05f, -dir, new Color(.78f, .72f, .62f, .5f));
                        if (skins.Length > 0) PlayerInkSpatter.Ghost(this, skins, new Color(.55f, .5f, 1f, .4f), .22f);
                    }
                    yield return null;
                }
            }

            // 2. 跳過敵人頭頂、往前翻一圈，翻到頭頂時連射三箭
            PlayState("Jump", .05f);
            GameAudio.Play("SFX/Gen/jump_whoosh_1", transform.position, .9f, 1f, .05f, 1f, 25f);
            PlayerInkSpatter.Ring(this, transform.position - Vector3.up * groundOffset + Vector3.up * .05f, new Color(.6f, .55f, 1f), 1.2f);
            Vector3 from = transform.position;
            Vector3 land = target.position + dir * (r + landBehind);
            land.y = LandingGround(land, target, from.y - groundOffset) + groundOffset;
            float apexY = Mathf.Max(top, target.position.y + 1.6f) + vaultAboveHead + groundOffset;
            int shots = 0;
            float[] shotAt = { .4f, .4f + shotInterval / vaultSeconds, .4f + 2f * shotInterval / vaultSeconds };
            float nextGhost = 0f;
            for (float t = 0f; t < vaultSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / vaultSeconds);
                Vector3 p = Vector3.Lerp(from, land, u);
                float baseY = Mathf.Lerp(from.y, land.y, u);
                float lift = apexY - Mathf.Max(from.y, land.y);
                p.y = baseY + lift * 4f * u * (1f - u);
                transform.position = p;
                transform.rotation = Quaternion.LookRotation(dir);
                // 往前翻一圈（繞著腰轉）：翻到一半頭下腳上、臉朝下對著敵人
                Flip(360f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .9f, u)));

                // 頭頂那段世界變慢
                bool apex = u > .32f && u < .72f;
                if (apex && !slowed && apexTimeScale < .999f && Time.timeScale > .99f)
                { savedTimeScale = CombatHitStop.CaptureTimeScale(); Time.timeScale = apexTimeScale; slowed = true; }
                else if (!apex && slowed) { Time.timeScale = savedTimeScale; slowed = false; }

                while (shots < 3 && u >= shotAt[shots])
                {
                    if (!Gone(target, damageable)) Shoot(target, perArrow, shots == 2);
                    shots++;
                }
                if (t >= nextGhost && skins.Length > 0) { nextGhost = t + .06f; PlayerInkSpatter.Ghost(this, skins, new Color(.5f, .45f, 1f, .35f), .25f); }
                yield return null;
            }
            if (slowed) { Time.timeScale = savedTimeScale; slowed = false; }
            transform.position = land;
            Flip(0f);

            // 3. 落地：轉身面向敵人，蹲低緩衝
            PlayState("Land", .05f);
            PlayerInkSpatter.Puff(this, transform.position - Vector3.up * groundOffset + Vector3.up * .05f, Vector3.up, new Color(.78f, .72f, .62f, .5f));
            Quaternion from2 = transform.rotation;
            Quaternion face = target != null ? Quaternion.LookRotation(Flat(target.position - transform.position, -dir)) : from2;
            for (float t = 0f; t < .28f; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / .28f);
                transform.rotation = Quaternion.Slerp(from2, face, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 2f)));
                if (model != null) model.localPosition = modelPos + Vector3.down * (.22f * (1f - u) * (1f - u));
                yield return null;
            }
        }
        finally { Cleanup(); }
    }

    // ---------------- 後翻三連射 ----------------

    IEnumerator Retreat(Transform target, IDamageable damageable)
    {
        Begin();
        float perArrow = BowCombatRules.SkillArrowDamage(combat);
        gauge = new GaugeBudget(maxGaugeHits);   // 三支箭合計最多累積兩格技能條   // 每支箭 = 弓箭一倍攻擊 ×1.6
        var skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        try
        {
            Vector3 dir = Flat(target.position - transform.position, transform.forward);   // 朝敵人

            // 1. 往後翻滾：背對敵人滾出去
            Vector3 start = transform.position;
            Vector3 rollTo = start - dir * rollDistance;
            transform.rotation = Quaternion.LookRotation(-dir);
            bool rollAnim = HasFloat("RollTime") && PlayState("Roll", .04f);   // 翻滾動畫的進度由 RollTime 控制
            GameAudio.Play("SFX/RPG/cloth4", transform.position, .8f, 1.1f, .1f, 1f, 20f);
            for (float t = 0f; t < rollSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / rollSeconds);
                MoveOnGround(Vector3.Lerp(start, rollTo, 1f - (1f - u) * (1f - u)));
                if (rollAnim && animator != null) animator.SetFloat("RollTime", u);
                else Flip(360f * Mathf.SmoothStep(0f, 1f, u), .5f);   // 沒有翻滾動畫：用程序化前滾
                if (skins.Length > 0 && Mathf.Repeat(t, .07f) < Time.deltaTime) PlayerInkSpatter.Ghost(this, skins, new Color(.5f, .45f, 1f, .3f), .2f);
                yield return null;
            }
            Flip(0f);

            // 2. 轉身連射三箭
            PlayState("Idle", .08f);
            Quaternion fromRot = transform.rotation;
            for (float t = 0f; t < .1f; t += Time.deltaTime)
            {
                if (target != null) transform.rotation = Quaternion.Slerp(fromRot, Quaternion.LookRotation(Flat(target.position - transform.position, dir)), t / .1f);
                yield return null;
            }
            for (int i = 0; i < 3; i++)
            {
                if (Gone(target, damageable)) break;
                FaceTo(target.position);
                Shoot(target, perArrow, i == 2);
                for (float t = 0f; t < shotInterval + .03f; t += Time.deltaTime) yield return null;
            }

            // 3. 往後跳一大步，拉開距離
            PlayState("Jump", .05f);
            GameAudio.Play("SFX/Gen/jump_whoosh_1", transform.position, .8f, 1.1f, .05f, 1f, 25f);
            Vector3 back = target != null ? -Flat(target.position - transform.position, dir) : -dir;
            Vector3 hopFrom = transform.position;
            float dist = hopDistance;
            if (Physics.SphereCast(hopFrom + Vector3.up * .2f, .35f, back, out var hit, hopDistance, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<IDamageable>() == null)
                dist = Mathf.Max(0f, hit.distance - .2f);   // 後面有牆：跳短一點
            Vector3 hopTo = hopFrom + back * dist;
            hopTo.y = (GroundY(hopTo, out float g) ? g : hopFrom.y - groundOffset) + groundOffset;
            for (float t = 0f; t < hopSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / hopSeconds);
                Vector3 p = Vector3.Lerp(hopFrom, hopTo, Mathf.Sin(u * Mathf.PI * .5f));
                p.y = Mathf.Lerp(hopFrom.y, hopTo.y, u) + hopHeight * 4f * u * (1f - u);
                transform.position = p;
                if (target != null) FaceTo(target.position);
                Flip(-16f * Mathf.Sin(u * Mathf.PI));   // 往後仰一點
                yield return null;
            }
            transform.position = hopTo;
            Flip(0f);
            PlayState("Land", .05f);
            PlayerInkSpatter.Puff(this, transform.position - Vector3.up * groundOffset + Vector3.up * .05f, back, new Color(.78f, .72f, .62f, .5f));
            for (float t = 0f; t < .2f; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / .2f);
                if (model != null) model.localPosition = modelPos + Vector3.down * (.18f * (1f - u) * (1f - u));
                yield return null;
            }
        }
        finally { Cleanup(); }
    }

    // ---------------- 射箭 ----------------

    void Shoot(Transform target, float damage, bool last)
    {
        if (PlayerLoadout.ArrowsAvailable <= 0) return;   // 箭袋空了：剩下的不射（每射一支扣一支）
        Vector3 aim = AimPoint(target);
        var arrow = combat.FireArrowAt(aim);
        if (arrow == null) return;
        arrow.volley = true;
        arrow.style = PlayerArrow.Style.BlueViolet;
        arrow.damage = 0f;
        arrow.blastDamage = damage;
        arrow.blastRadius = blastRadius;
        arrow.blastSource = null;       // 一般招式：沒有強敵上限
        arrow.reportAsMove = true;
        arrow.gaugeBudget = gauge;      // 打中跟普攻一樣回報（頓幀、噴血、累積技能條）
        arrow.homing = true;            // 一路追著敵人身上那一點（人在空中翻、敵人在動也打得到）
        arrow.homingPoint = aim;
        arrow.homingTarget = target;    // 敵人移動 / 被前一箭炸退：瞄準點跟著他走，箭停在敵人身上，不會掉在原本的位置
        arrow.homingDelay = 0f;
        arrow.homingTurn = 900f;
        // 撿得回來：箭在敵人身上炸開後掉在敵人腳邊（ArrowRecover）。不要 Destroy 它：會在玩家腳邊掉一支
        combat.NotifyVolleyShot();      // 每射一支扣一支箭、播放箭動作
        PadRumble.Pulse(last ? .5f : .3f, last ? .6f : .35f, .06f);
    }

    static Vector3 AimPoint(Transform target)
    {
        bool has = false; var b = new Bounds(target.position, Vector3.zero);
        foreach (var c in target.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;
            if (!has) { b = c.bounds; has = true; } else b.Encapsulate(c.bounds);
        }
        return has ? new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, .6f), b.center.z) : target.position + Vector3.up * 1.1f;
    }

    // ---------------- 開始 / 結束 ----------------

    void Begin()
    {
        Playing = true;
        nextUseBy[(int)Current] = Time.unscaledTime + cooldown;
        motor.LockActions();
        motor.ResetMotion();
        combat.CancelTransientActions();
        health.SetSkillInvulnerability(this, true);
        bodyWasEnabled = body != null && body.enabled;
        groundOffset = GroundY(transform.position, out float g0) && transform.position.y - g0 < 1.4f ? transform.position.y - g0 : 1.04f;
        if (body != null) body.enabled = false;
        driverWasEnabled = visualDriver != null && visualDriver.enabled;
        if (visualDriver != null) visualDriver.enabled = false;
        animator = visualDriver != null ? visualDriver.GetComponentInChildren<Animator>() : GetComponentInChildren<Animator>();
        model = animator != null ? animator.transform : null;
        modelPos = model != null ? model.localPosition : Vector3.zero;
        modelRot = model != null ? model.localRotation : Quaternion.identity;
    }

    /// <summary>被擊倒等外力打斷：馬上停下招式、還原（PlayerSkillAvailability.CancelActive）</summary>
    public void Interrupt() { if (!Playing) return; StopAllCoroutines(); Cleanup(); }

    void Cleanup()
    {
        if (!Playing) return;
        Playing = false;
        nextUseBy[(int)Current] = Time.unscaledTime + cooldown;   // 冷卻從招式結束才開始算（只算這一招）
        Current = Stunt.None;
        PadRumble.Release();
        if (slowed) { Time.timeScale = savedTimeScale; slowed = false; }
        if (model != null) { model.localPosition = modelPos; model.localRotation = modelRot; }
        if (health != null) health.SetSkillInvulnerability(this, false);
        if (body != null) body.enabled = bodyWasEnabled || body.enabled;
        if (visualDriver != null) visualDriver.enabled = driverWasEnabled;
        if (animator != null && animator.isActiveAndEnabled) animator.CrossFadeInFixedTime("Idle", .15f, 0, 0f);
        if (motor != null) { motor.ResetMotion(); motor.UnlockActions(); }
    }

    void OnDisable() { StopAllCoroutines(); Cleanup(); }

    // ---------------- 小工具 ----------------

    /// <summary>整個人繞著腰（離腳 pivot 公尺）往前翻 degrees 度；0 = 還原</summary>
    void Flip(float degrees, float pivot = .95f)
    {
        if (model == null) return;
        Quaternion q = Quaternion.AngleAxis(degrees, Vector3.right);
        Vector3 center = modelPos + Vector3.up * pivot;
        model.localRotation = q * modelRot;
        model.localPosition = center + q * (modelPos - center);
    }

    bool HasFloat(string name)
    {
        if (animator == null) return false;
        foreach (var p in animator.parameters) if (p.type == AnimatorControllerParameterType.Float && p.name == name) return true;
        return false;
    }

    bool PlayState(string state, float fade)
    {
        if (animator == null) return false;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return false;
        animator.CrossFadeInFixedTime(hash, fade, 0, 0f);
        return true;
    }

    void MoveOnGround(Vector3 position)
    {
        Vector3 from = transform.position;
        Vector3 step = position - from; step.y = 0f;
        float len = step.magnitude;
        if (len > .001f && Physics.SphereCast(from + Vector3.up * .3f, .35f, step / len, out var hit, len, ~0, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<IDamageable>() == null)
            position = from + step / len * Mathf.Max(0f, hit.distance - .05f);
        position.y = from.y;
        if (GroundY(position, out float g))
        {
            float dy = g + groundOffset - from.y;
            if (dy > .45f) { position.x = from.x; position.z = from.z; }
            else if (dy > -1.2f) position.y = g + groundOffset;
        }
        transform.position = position;
    }

    float LandingGround(Vector3 landing, Transform target, float fallback)
    {
        float feet = target.position.y;
        var cc = target.GetComponentInParent<CharacterController>();
        if (cc != null) feet = cc.bounds.min.y;
        float from = Mathf.Max(feet, fallback) + 1.5f;
        float y = float.NegativeInfinity, best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(new Vector3(landing.x, from, landing.z), Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.IsChildOf(transform) || h.transform.IsChildOf(target) || h.collider is CharacterController) continue;
            if (h.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        if (SkeletonCentipedeBossAI.TerrainY(landing, out float terrain)) y = Mathf.Max(y, terrain);
        return float.IsNegativeInfinity(y) ? fallback : y;
    }

    bool GroundY(Vector3 at, out float y)
    {
        y = 0f;
        float best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.IsChildOf(transform) || h.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return best < float.MaxValue;
    }

    void FaceTo(Vector3 point)
    {
        Vector3 d = point - transform.position; d.y = 0f;
        if (d.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(d.normalized);
    }

    static Vector3 Flat(Vector3 v, Vector3 fallback)
    {
        v.y = 0f;
        if (v.sqrMagnitude < .0001f) { v = fallback; v.y = 0f; }
        return v.sqrMagnitude > .0001f ? v.normalized : Vector3.forward;
    }

    static bool Gone(Transform target, IDamageable d) => target == null || d == null || !(d is Component c) || c == null || d.IsDead || BossHealth.IsUntouchable(d);

    static float Radius(Transform target, out float top)
    {
        bool has = false; var b = new Bounds(target.position, Vector3.zero);
        foreach (var c in target.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;
            if (!has) { b = c.bounds; has = true; } else b.Encapsulate(c.bounds);
        }
        top = has ? b.max.y : target.position.y + 1.8f;
        return has ? Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z), .3f, 2f) : .5f;
    }
}

/// <summary>
/// 拿弓時的共用規則：
///   - 技能（大招五連爆裂箭、前衝翻身 / 後翻三連射）只打敵人：樹、石頭、可破壞的障礙、木桶木箱火把、船身都不算
///   - 傷害（只在拿弓時有效）：弓箭一倍攻擊 = 大刀揮砍 × 0.8（拉弓力道再乘 1.0 ~ 3）、
///     連擊技每支箭 = 一倍攻擊 × 1.6（一次三支，合計比拉滿的普通箭 3 倍痛）、大招 = 劍大招 × 0.3（原本 0.5 再降為 0.6 倍）
/// </summary>
public static class BowCombatRules
{
    /// <summary>弓箭一倍攻擊是大刀揮砍的幾倍</summary>
    public static float ArrowOfSlash = .8f;
    /// <summary>普通箭（普攻）額外的倍率；連擊技和大招不乘這個</summary>
    public static float NormalArrowScale = 1.2626f;   // 沒拉弓的一支 = 80（沒升級：63.36 × 1.2626），拉到一半 160、拉滿 240
    /// <summary>連擊技每支箭是一倍攻擊的幾倍</summary>
    public static float SkillScale = 1.6f;   // 一次三支合計 = 一倍攻擊 ×4.8：遠高於拉滿的普通箭（3 倍，還要蓄力 1.5 秒），但低於繞背斬（揮砍 ×7.2）

    /// <summary>連擊技每支箭的傷害 = 弓箭一倍攻擊 × SkillScale（含鐵匠鋪升級、角色傷害倍率）</summary>
    public static float SkillArrowDamage(PlayerCombat combat) => PlayerLoadout.OneXArrowDamage(combat) * SkillScale;
    /// <summary>弓大招 = 劍大招的幾倍（0.5 × 0.6）</summary>
    public static float UltimateScale = .3f;

    /// <summary>這個 IDamageable 是敵人（不是場景擺設）</summary>
    public static bool IsEnemy(IDamageable d)
    {
        if (d == null || !(d is Component c) || c == null) return false;
        return !(d is ForestFallingTree || d is ForestDestructibleRock || d is ShuraBreakable || d is Knockable
                 || d is EnemyBoat || d is FinisherMark);
    }
}
