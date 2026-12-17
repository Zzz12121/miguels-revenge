using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 長槍的兩個組合技（拿長槍時才有；跟大刀的「跳劈」「盾滑」一樣是一般招式：不需要、也不消耗技能條，有冷卻）：
///
///   破陣突刺：按住衝刺 + 攻擊（PS4：按住 R2 按 □；鍵盤：按住 Shift 按左鍵）
///     蹲低、槍往後收（蓄勢）→ 朝前方的敵人直線爆衝（最遠 9.5 m），槍放平往前推，
///     一路貫穿：路上每個敵人都被刺中一次（傷害 baseDamage × chargeMultiplier），衝過頭一點再煞住
///
///   釘槍亂拳（SpearPin.cs）：攻擊 → 格擋 → 攻擊（每兩下之間 comboWindow 秒內）
///     跳到敵人頭上把槍往下釘、定住敵人 → 落到面前左右亂拳（鏡頭拉近）→ 拔槍蓄勢、全力刺進中心 → 往後跳開（鏡頭拉回來）
///   拿長槍時大刀的「跳劈」（LeapCleaveStrike）、「盾滑」（ShieldSlideStrike）都關掉，換回大刀再打開；
///   跳起來按攻擊就是一般的空中攻擊（MeleeCombat，PlayerLoadout.SpecialSpearPose 擺成雙手持槍）
///
///   長槍大招「燃槍處刑」（SpearUltimate.cs）：拿長槍時技能條的大招（虛空連斬）換成這招：蓄力放開直接把長槍丟出去，
///     插中的敵人暈眩 3 秒 → 飛身橫掃踢槍尾、拔回來 → 單手舉槍蓄力、槍燒起來，往下刺進中心。只要 7 成技能條。
///
/// 特效的基底色是紅色（大刀的跳劈是淡藍、小刀的幻影分身是藍）。
/// 整段無敵；附近（突刺：前方）沒有敵人時不會發動（照常攻擊 / 格擋）。
/// 傷害會乘上鐵匠鋪升級的倍率（WeaponForge.DamageScale）。
/// 不用在場景裡放東西：每個場景自動掛到玩家身上（跟 LeapCleaveStrike 一樣）。
/// 動作：手和槍交給 PlayerLoadout 的雙手持槍 IK（PlayerLoadout.ArtPose：往後收 / 往前推 / 舉高、槍指的方向），
///      槍離手（丟出去、插在敵人身上）用 PlayerLoadout.Loose，空手的姿勢（指著敵人、揮拳、踢）用 PlayerLoadout.Fists；
///      身體用 Run / Jump / Fall / Land 動畫當底，加上跳劈的程序化姿勢（LeapCleavePose：腰腹、腿）。
///      敵人定住借虛空連斬的 HoldVictim（VoidRendSpearHandoff.cs）。
/// </summary>
[DefaultExecutionOrder(-310)]   // 比 PlayerCombat、LeapCleaveStrike 早：□ 在同一幀先被這裡接走
public sealed partial class SpearArts : MonoBehaviour
{
    [Header("按鍵判定")]
    [Tooltip("釘槍亂拳：攻擊 → 格擋 → 攻擊，每兩下之間最多隔幾秒")]
    public float comboWindow = .7f;
    [Tooltip("冷卻時間（秒）：招式整段做完之後才開始算")]
    public float chargeCooldown = 1.5f, pinCooldown = 5f;

    [Header("找目標")]
    public float chargeRadius = 10f;
    [Tooltip("突刺只找前方這個角度內的敵人（鏡頭的前方）")]
    public float chargeAngle = 75f;
    [Tooltip("釘槍亂拳找多近的敵人（鏡頭前方 pinAngle 度內）")]
    public float pinRadius = 5.5f, pinAngle = 100f;

    [Header("破陣突刺")]
    public float windupSeconds = .16f;
    public float dashSeconds = .26f;
    public float skidSeconds = .24f;
    [Tooltip("衝過敵人多遠才停")]
    public float overshoot = 2.6f;
    public float maxDash = 9.5f;

    [Header("傷害")]
    public float baseDamage = 40f;
    public float chargeMultiplier = 1.8f;
    [Tooltip("槍釘下去、擲槍插中時地上震波（特效）的半徑")]
    public float shockRadius = 2.8f;

    // 長槍的特效基底色：紅（大刀的跳劈是淡藍、小刀的幻影分身是藍）
    static readonly Color Red = new Color(1f, .16f, .1f);
    static readonly Color RedHot = new Color(1f, .42f, .28f);        // 中心亮一點：拖尾、閃光
    static readonly Color RedDeep = new Color(.7f, .04f, .04f);
    static readonly Color RedDust = new Color(.72f, .42f, .36f, .5f); // 地上揚起的灰帶一點紅
    static readonly Color Ghost = new Color(1f, .25f, .18f, .4f);     // 殘影

    enum Move { Charge, Pin, Ultimate }

    /// <summary>現在拿的是長槍（這兩招可以用）</summary>
    public bool Active => PlayerLoadout.Current == WeaponLoadout.Spear && combat != null && !combat.bowMode;
    public bool Playing { get; private set; }
    /// <summary>冷卻剩幾秒（招式進行中 = 整段冷卻）。給 MoveCooldownHud 畫圓形倒數</summary>
    public float ChargeRemaining => Playing && playingMove == Move.Charge ? chargeCooldown : Mathf.Max(0f, nextCharge - Time.unscaledTime);
    public float PinRemaining => Playing && playingMove == Move.Pin ? pinCooldown : Mathf.Max(0f, nextPin - Time.unscaledTime);
    /// <summary>正在出釘槍亂拳（教學判定用）</summary>
    public bool PinPlaying => Playing && playingMove == Move.Pin;

    ThirdPersonController motor;
    PlayerCombat combat;
    PlayerHealth health;
    CharacterController body;
    PlayerVisualAnimator visualDriver;
    PlayerWeaponPresenter weapon;
    LeapCleaveStrike leap;
    ShieldSlideStrike slide;
    Animator animator;
    LeapCleavePose pose;
    Transform model;
    Vector3 modelPos;
    float nextCharge, nextPin, groundOffset;
    ParticleSystem tipTrail;   // 衝刺 / 往下插時槍尖拖的光：招式結束就停掉（掛在槍上不會自己消失）
    float attackAt = float.NegativeInfinity, blockAt = float.NegativeInfinity;   // 攻擊 → 格擋 → 攻擊
    bool bodyWasEnabled, driverWasEnabled, leapDisabledByUs, slideDisabledByUs;
    Move playingMove;
    Transform rShoulder, lShoulder;
    /// <summary>兩個肩關節的中間比角色原點高多少（招式開始時量；雙手握著插住的槍時用來決定身體放哪）</summary>
    float shoulderLift = .35f;
    SkinnedMeshRenderer[] skins;

    static bool hooked;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { hooked = false; PlayerLoadout.ArtPose = default; PlayerLoadout.Loose = default; PlayerLoadout.Fists = default; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
        Attach();
    }

    static void Attach()
    {
        foreach (var c in FindObjectsByType<PlayerCombat>(FindObjectsInactive.Exclude))
            if (c.GetComponent<PlayerHealth>() != null && c.GetComponent<SpearArts>() == null)
                c.gameObject.AddComponent<SpearArts>();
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
        UpdateSwordMoves();
        UpdateHold();
        if (Playing) return;
        if (Time.timeScale <= 0f || GameUI.OverlayOpen || RangeInputSettings.InputBlocked || motor == null) { attackAt = blockAt = float.NegativeInfinity; return; }
        if (!Active) return;
        float now = Time.unscaledTime;
        if (InputBindings.Pressed(GameAction.Block))
            blockAt = now - attackAt <= comboWindow ? now : float.NegativeInfinity;
        if (!InputBindings.Pressed(GameAction.Attack)) return;

        // 攻擊 → 格擋 → 攻擊：釘槍亂拳（附近沒有敵人 / 冷卻中：這一下照常是普攻，可以當成下一輪的第一下）
        if (now - blockAt <= comboWindow)
        {
            blockAt = float.NegativeInfinity;
            if (now >= nextPin && CanStart() && FindTarget(pinRadius, pinAngle, out var pt, out var pd))
            {
                attackAt = float.NegativeInfinity;
                StartCoroutine(Pin(pt, pd));
                return;
            }
        }
        attackAt = now;

        if (motor.IsGrounded && InputBindings.Held(GameAction.Sprint))
        {
            if (now < nextCharge || !CanStart()) return;
            if (FindTarget(chargeRadius, chargeAngle, out var t, out var d)) StartCoroutine(Charge(t, d));
        }
    }

    /// <summary>
    /// 一個武器兩招：拿長槍時把大刀的跳劈和盾滑關掉（跳起來按攻擊就是長槍的空中攻擊），換回別的武器再打開（只打開自己關掉的）
    /// </summary>
    void UpdateSwordMoves()
    {
        if (leap == null) leap = GetComponent<LeapCleaveStrike>();
        if (slide == null) slide = GetComponent<ShieldSlideStrike>();
        bool spear = Active;
        if (leap != null)
        {
            if (spear && leap.enabled && !leap.Playing) { leap.enabled = false; leapDisabledByUs = true; }
            else if (!spear && leapDisabledByUs) { leap.enabled = true; leapDisabledByUs = false; }
        }
        if (slide != null)
        {
            if (spear && slide.enabled && !slide.Playing) { slide.enabled = false; slideDisabledByUs = true; }
            else if (!spear && slideDisabledByUs) { slide.enabled = true; slideDisabledByUs = false; }
        }
    }

    bool CanStart()
    {
        if (health == null || health.IsDead || combat == null) return false;
        if (!motor.inputEnabled || motor.IsStunned || combat.bowMode || SkillAimCancellation.IsAiming) return false;
        if (slide != null && slide.Playing) return false;
        if (leap != null && leap.Playing) return false;
        return !SkillBusy();
    }

    static bool SkillBusy()
    {
        foreach (var skill in FindObjectsByType<VoidRendSkillDemo>(FindObjectsInactive.Exclude))
            if (skill.IsPlaying) return true;
        return false;
    }

    /// <summary>附近活著的敵人：越近、越在鏡頭（或角色）前方的越優先；maxAngle 以外的不算</summary>
    bool FindTarget(float radius, float maxAngle, out Transform target, out IDamageable damageable)
    {
        target = null; damageable = null;
        Vector3 me = transform.position;
        Vector3 look = motor.cameraTransform != null ? motor.cameraTransform.forward : transform.forward;
        look = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
        float best = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(me + Vector3.up, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform) || c.GetComponentInParent<PlayerHealth>() != null) continue;
            var d = c.GetComponentInParent<IDamageable>();
            if (d == null || d.IsDead || BossHealth.IsUntouchable(d) || !(d is Component owner)) continue;
            if (!CalligraphyWorldIsolation.Allows(owner.transform)) continue;
            Vector3 to = Vector3.ProjectOnPlane(owner.transform.position - me, Vector3.up);
            if (Mathf.Abs(owner.transform.position.y - me.y) > 4f) continue;
            float angle = to.sqrMagnitude > .01f ? Vector3.Angle(look, to) : 0f;
            if (angle > maxAngle) continue;
            float score = to.magnitude * (1f + angle / 90f);
            if (score < best) { best = score; target = owner.transform; damageable = d; }
        }
        return target != null;
    }

    // ---------------- 共用：開始 / 結束 ----------------

    void Begin(Move move)
    {
        Playing = true;
        playingMove = move;
        motor.LockActions();
        motor.ResetMotion();
        combat.CancelTransientActions();
        health.SetSkillInvulnerability(this, true);
        bodyWasEnabled = body != null && body.enabled;
        groundOffset = GroundY(transform.position, out float g0) && transform.position.y - g0 < 1.4f ? transform.position.y - g0 : 1.04f;
        if (body != null) body.enabled = false;
        if (visualDriver == null) visualDriver = GetComponent<PlayerVisualAnimator>();
        driverWasEnabled = visualDriver != null && visualDriver.enabled;
        if (visualDriver != null) visualDriver.enabled = false;
        animator = visualDriver != null ? visualDriver.GetComponentInChildren<Animator>() : GetComponentInChildren<Animator>();
        model = animator != null ? animator.transform : null;
        modelPos = model != null ? model.localPosition : Vector3.zero;
        pose = null;
        rShoulder = lShoulder = null;
        if (animator != null && animator.isHuman)
        {
            rShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (rShoulder != null && lShoulder != null)
                shoulderLift = Mathf.Clamp(.5f * (rShoulder.position.y + lShoulder.position.y) - transform.position.y, .1f, .8f);
            if (move != Move.Charge)
            {
                pose = animator.GetComponent<LeapCleavePose>();
                if (pose == null) pose = animator.gameObject.AddComponent<LeapCleavePose>();
                pose.Init(animator, transform);
            }
        }
        weapon = GetComponentInChildren<PlayerWeaponPresenter>(true);
        skins = GetComponentsInChildren<SkinnedMeshRenderer>();
    }

    void Cleanup()
    {
        CombatVFX.EndTrail(tipTrail); tipTrail = null;
        StopFlame();
        EndZoom();
        ultSkill = null;
        // 釘槍亂拳中斷：放開敵人；大招插中後的暈眩（有時間限制）留著，時間到 UpdateHold 再放
        if ((heldBy != null && float.IsPositiveInfinity(holdUntil)) || heldDragon != null) ReleaseHold();
        finisherHit = null;
        if (!Playing) return;
        Playing = false;
        PadRumble.Release();   // 招式做完：震動不要拖著
        float now = Time.unscaledTime;
        // 冷卻從招式結束才開始算（大招用的是技能條，沒有冷卻）
        if (playingMove == Move.Charge) nextCharge = now + chargeCooldown;
        else if (playingMove == Move.Pin) nextPin = now + pinCooldown;
        PlayerLoadout.ArtPose = default;
        PlayerLoadout.Loose = default;
        PlayerLoadout.Fists = default;
        if (pose != null) { pose.arch = 0f; pose.strike = 0f; }
        if (model != null) model.localPosition = modelPos;
        if (health != null) health.SetSkillInvulnerability(this, false);
        if (body != null) body.enabled = bodyWasEnabled || body.enabled;
        Unstick();   // 招式結束時卡在敵人的身體、大型物件裡：移到最近的空位
        if (visualDriver != null) visualDriver.enabled = driverWasEnabled;
        if (animator != null && animator.isActiveAndEnabled) animator.CrossFadeInFixedTime("Idle", .15f, 0, 0f);
        if (motor != null) { motor.ResetMotion(); motor.UnlockActions(); }
    }

    void OnDisable() { StopAllCoroutines(); Cleanup(); ReleaseHold(); }

    static void Art(float weight, float pull, float extend, float raise, Vector3 dir) =>
        PlayerLoadout.ArtPose = new PlayerLoadout.SpearArtPose { weight = weight, pull = pull, extend = extend, raise = raise, dir = dir };

    static void Loose(float weight, Vector3 tip, Vector3 dir, float rightGrab = 0f, float rightAt = 0f, float leftGrab = 0f, float leftAt = 0f) =>
        PlayerLoadout.Loose = new PlayerLoadout.LooseSpearPose { weight = weight, tip = tip, dir = dir, rightGrab = rightGrab, rightAt = rightAt, leftGrab = leftGrab, leftAt = leftAt };

    /// <summary>槍上的紅電：一道電流順著槍桿（從槍尖往後 0.8 m），偶爾槍尖冒一道分岔的閃電</summary>
    static void SpearLightning(Transform tip, Vector3 dir)
    {
        ElectricFx.Play(ElectricFx.Streak, tip.position - dir * .8f, 2.2f, Red, 40f, tip, dir);
        if (Random.value < .45f) ElectricFx.Play(ElectricFx.Branch, tip.position, 1.1f, RedHot, 40f, tip, dir);
    }

    Transform Tip => weapon != null && weapon.BladeTip != null ? weapon.BladeTip
        : animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : transform;

    float Damage(float multiplier) => baseDamage * multiplier * WeaponForge.DamageScale;

    Vector3 ShoulderR => rShoulder != null ? rShoulder.position : transform.position + Vector3.up * shoulderLift + transform.right * .17f;
    Vector3 ShoulderL => lShoulder != null ? lShoulder.position : transform.position + Vector3.up * shoulderLift - transform.right * .17f;

    /// <summary>雙手要握在 grip（兩手中間）時身體放哪：肩膀在手的後上方（手往前伸一點、低一點）</summary>
    Vector3 RootForGrip(Vector3 grip, Vector3 flatFwd) => grip - Vector3.up * (shoulderLift - .3f) - flatFwd * .4f;

    void Ghosts(float life = .22f) { if (skins != null && skins.Length > 0) AfterimageGhost.Spawn(skins, Ghost, life); }

    // ---------------- 破陣突刺 ----------------

    IEnumerator Charge(Transform target, IDamageable damageable)
    {
        Begin(Move.Charge);
        try
        {
            Vector3 dir = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            dir.Normalize();
            Vector3 level = (dir - Vector3.up * .03f).normalized;

            // ── 1. 蓄勢：蹲低、槍往後收 ──
            Play("Idle", .05f);
            GameAudio.Play("SFX/RPG/clothBelt2", transform.position, .8f, .8f, .05f, 1f, 20f);
            for (float t = 0f; t < windupSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / windupSeconds);
                FaceDir(dir);
                Art(Mathf.SmoothStep(0f, 1f, u * 1.6f), 1f, 0f, 0f, level);
                if (model != null) model.localPosition = modelPos + Vector3.down * (.14f * Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }

            // ── 2. 爆衝：直線衝過去，路上的敵人一個一個刺穿 ──
            Play("Run", .04f);
            GameAudio.Play("SFX/Gen/swing_whoosh_2", transform.position, 1f, 1.15f, .05f, 1f, 25f);
            ThirdPersonCamera.ShakeMain(.15f, .2f);
            Vector3 start = transform.position;
            float flat = Vector3.ProjectOnPlane(target.position - start, Vector3.up).magnitude;
            Vector3 end = start + dir * Mathf.Clamp(flat + overshoot, 4f, maxDash);
            var pierced = new HashSet<IDamageable>();
            if (Tip != null) tipTrail = CombatVFX.Trail(Tip, RedHot, .14f);
            if (Tip != null) ElectricFx.Play(ElectricFx.Burst, Tip.position, 1.3f, Red, 36f);
            float nextFx = 0f, nextSpark = 0f;
            Vector3 prev = transform.position;
            for (float t = 0f; t < dashSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / dashSeconds);
                MoveOnGround(Vector3.Lerp(start, end, 1f - (1f - u) * (1f - u) * (1f - u)));
                FaceDir(dir);
                Art(1f, 0f, Mathf.SmoothStep(0f, 1f, u * 3f), 0f, level);
                if (model != null) model.localPosition = modelPos + Vector3.down * (.14f * (1f - u));
                Pierce(prev, transform.position, dir, pierced);
                prev = transform.position;
                if (t >= nextSpark && Tip != null) { nextSpark = t + .07f; SpearLightning(Tip, dir); }
                if (t >= nextFx)
                {
                    nextFx = t + .04f;
                    CombatVFX.Puff(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, -dir, RedDust);
                    Ghosts();
                }
                PadRumble.Pulse(.35f, .25f, .05f);
                yield return null;
            }
            Pierce(prev, transform.position, dir, pierced);
            CombatVFX.EndTrail(tipTrail); tipTrail = null;

            // ── 3. 煞住：往前滑一小段，槍慢慢收回來 ──
            Vector3 skidFrom = transform.position;
            Vector3 skidTo = skidFrom + dir * .7f;
            for (float t = 0f; t < skidSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / skidSeconds);
                MoveOnGround(Vector3.Lerp(skidFrom, skidTo, 1f - (1f - u) * (1f - u)));
                Art(1f - u * u, 0f, 1f - Mathf.SmoothStep(0f, 1f, u), 0f, level);
                if (t < skidSeconds * .5f)
                    CombatVFX.Puff(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, -dir, new Color(RedDust.r, RedDust.g, RedDust.b, .4f));
                yield return null;
            }
        }
        finally { Cleanup(); }
    }

    /// <summary>從 a 衝到 b 的這一段（加上槍往前伸的長度）碰到的敵人：每個只刺一次</summary>
    void Pierce(Vector3 a, Vector3 b, Vector3 dir, HashSet<IDamageable> done)
    {
        Vector3 lift = Vector3.up * (1f - groundOffset);   // 從腳底往上 1 m（腰的高度）
        Vector3 p0 = a + lift, p1 = b + dir * 1.7f + lift;
        foreach (var c in Physics.OverlapCapsule(p0, p1, .95f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform) || c.GetComponentInParent<PlayerHealth>() != null) continue;
            var d = c.GetComponentInParent<IDamageable>();
            if (d == null || d.IsDead || !(d is Component owner) || !CalligraphyWorldIsolation.Allows(owner.transform)) continue;
            if (!done.Add(d)) continue;
            Vector3 point = c.ClosestPoint(b + Vector3.up * .3f);
            float dealt = Damage(chargeMultiplier);
            // 一般招式：沒有強敵的技能傷害上限；打中算普攻，會累積技能條
            d.TakeDamage(dealt, point);
            combat.ReportSkillHit(dealt, d, point, true, countsAsSkill: false);
            CombatVFX.Impact(point, Red);
            CombatVFX.Slash(point, dir, RedHot);
            GameAudio.Play("SFX/RPG/knifeSlice", point, 1f, .9f + .1f * done.Count, .05f, 1f, 35f);
            PadRumble.Pulse(.8f, .6f, .12f);
        }
    }

    // ---------------- 擲槍、釘槍共用 ----------------

    /// <summary>敵人身上要瞄的地方：腳底往上 1.05 m（矮的敵人：身高的 55%）、敵人的中心線上</summary>
    static Vector3 AimPoint(Transform target, float feet, float height) =>
        new Vector3(target.position.x, feet + Mathf.Min(1.05f, height * .55f), target.position.z);

    static Vector3 FlatOr(Vector3 d, Vector3 fallback)
    {
        d.y = 0f;
        return d.sqrMagnitude > .001f ? d.normalized : fallback;
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float u) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(b, c, u), u);
    static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, float u) => 2f * (1f - u) * (b - a) + 2f * u * (c - b);

    /// <summary>砸下去：地面震波、紅色落雷、地上炸開一團紅電、揚起的灰</summary>
    void SlamBurst(Vector3 groundPoint)
    {
        ShockwaveFx.Spawn(groundPoint + Vector3.up * .1f, shockRadius, .32f, .32f);
        ElectricFx.Play(ElectricFx.Bolt, groundPoint + Vector3.up * 1.7f, 3.6f, Red, 30f);
        ElectricFx.Play(ElectricFx.Burst, groundPoint + Vector3.up * .4f, shockRadius * 1.1f, RedHot, 30f);
        for (int i = 0; i < 3; i++)
        {
            var o = Quaternion.Euler(0f, i * 120f + Random.Range(-20f, 20f), 0f) * Vector3.forward;
            ElectricFx.Play(ElectricFx.Branch, groundPoint + o * shockRadius * .45f + Vector3.up * .25f, 1.4f, Red, 34f, null, o);
        }
        CombatVFX.Ring(groundPoint + Vector3.up * .05f, Red, shockRadius);
        for (int i = 0; i < 8; i++)
        {
            var o = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            CombatVFX.Puff(groundPoint + o * .5f + Vector3.up * .05f, o + Vector3.up * .6f, RedDust);
        }
        ThirdPersonCamera.ShakeMain(.4f, .3f);
        PadRumble.Pulse(1f, .8f, .3f);
        GameAudio.Play("SFX/Gen/hit_heavy_1", groundPoint, 1f, .8f, .05f, 1f, 35f);
    }

    // ---------------- 定住敵人（借虛空連斬的 HoldVictim） ----------------

    VoidRendSkillDemo heldBy;     // 誰幫忙定住的（放開也要找它）
    VillageBlackDragon heldDragon;   // 釘槍亂拳定住的黑龍（放開時叫醒牠）
    Transform heldVictim;
    IDamageable heldDamageable;
    float holdUntil, heldTop, nextStunFx;
    /// <summary>大招插中之後的暈眩還沒結束</summary>
    public bool Stunning => heldBy != null && !float.IsPositiveInfinity(holdUntil);

    static VoidRendSkillDemo FindHolder()
    {
        foreach (var s in FindObjectsByType<VoidRendSkillDemo>(FindObjectsInactive.Exclude))
            if (!s.IsPlaying) return s;
        return null;
    }

    /// <summary>定住敵人（AI、移動、攻擊、動畫都停）：seconds 秒後自己放開（0 = 招式自己放）。場景裡沒有虛空連斬：不定住</summary>
    bool Hold(VoidRendSkillDemo skill, Transform enemy, IDamageable d, float seconds)
    {
        ReleaseHold();
        if (enemy == null || d == null || d.IsDead) return false;
        // 黑龍：不用虛空連斬定住，牠自己暈眩（在天上就摔到地面、趴著不動），時間到 / 放開才飛回去
        var dragon = enemy.GetComponentInParent<VillageBlackDragon>();
        if (dragon != null)
        {
            dragon.Stun(seconds > 0f ? seconds : float.PositiveInfinity);
            if (seconds <= 0f) heldDragon = dragon;
            return true;
        }
        if (skill == null) skill = FindHolder();
        if (skill == null) return false;
        skill.HoldSpearVictim(enemy);
        heldBy = skill; heldVictim = enemy; heldDamageable = d;
        holdUntil = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
        Radius(enemy, out heldTop);
        nextStunFx = 0f;
        return true;
    }

    void ReleaseHold()
    {
        if (heldDragon != null) { heldDragon.EndStun(); heldDragon = null; }
        if (heldBy == null) { heldBy = null; return; }
        var skill = heldBy;
        heldBy = null; heldVictim = null; heldDamageable = null;
        // 虛空連斬自己正在放（換回大刀放的）：它結束時會一起放開，這裡不要搶著放掉它挑起來的敵人
        if (!skill.IsPlaying) skill.ReleaseSpearVictim();
    }

    /// <summary>暈眩時間到 / 敵人倒了：放開；暈眩中頭上冒紅電</summary>
    void UpdateHold()
    {
        if (heldBy == null) return;
        if (TargetGone(heldVictim, heldDamageable) || Time.time >= holdUntil) { ReleaseHold(); return; }
        if (!Stunning || Time.time < nextStunFx) return;
        nextStunFx = Time.time + .28f;
        Vector3 head = new Vector3(heldVictim.position.x, heldTop + .3f, heldVictim.position.z);
        var o = Quaternion.Euler(0f, Time.time * 400f % 360f, 0f) * Vector3.forward * .35f;
        ElectricFx.Play(ElectricFx.Branch, head + o, .7f, Red, 34f, null, Vector3.Cross(Vector3.up, o).normalized);
        CombatVFX.Puff(head - o, Vector3.up, new Color(1f, .3f, .2f, .6f), true);
    }

    // ---------------- 不要卡在敵人 / 大型物件裡 ----------------
    // 招式中角色的碰撞（CharacterController）是關掉的，位置照敵人的中心、半徑算；百足這種很長、很大的敵人或大型物件，
    // 身體比算出來的半徑大很多，人會站進它的身體裡，招式結束碰撞打開後就卡住出不來。

    static readonly Collider[] overlapBuf = new Collider[32];

    /// <summary>
    /// p（角色原點 = 膠囊中心）放得下角色嗎：跟角色一樣大的膠囊（底部抬高 0.25 m，不算腳下的地面、小台階），
    /// 碰到任何不是自己、不是觸發器的碰撞（敵人的身體、牆、石頭、建築）就不行
    /// </summary>
    bool Fits(Vector3 p)
    {
        float r = body != null ? body.radius : .35f, h = body != null ? body.height : 1.8f;
        Vector3 c = p + (body != null ? transform.rotation * body.center : Vector3.zero);
        float half = Mathf.Max(0f, h * .5f - r);
        Vector3 a = c - Vector3.up * (half - .25f), b = c + Vector3.up * half;
        if (a.y > b.y) a = b;
        int n = Physics.OverlapCapsuleNonAlloc(a, b, r * .9f, overlapBuf, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var col = overlapBuf[i];
            if (col == null || col == body || col.transform.IsChildOf(transform)) continue;
            return false;
        }
        return true;
    }

    /// <summary>p 放不下角色：沿著 back（水平）每 0.2 m 往後退，最多 maxBack；退到地面以下就放回地面上。都不行回傳原本的 p</summary>
    Vector3 ClearBack(Vector3 p, Vector3 back, float maxBack = 6f)
    {
        Physics.SyncTransforms();
        if (Fits(p)) return p;
        back.y = 0f;
        if (back.sqrMagnitude < 1e-4f) back = -transform.forward;
        back.Normalize();
        for (float s = .2f; s <= maxBack + .01f; s += .2f)
        {
            Vector3 q = p + back * s;
            if (GroundY(q, out float g)) q.y = Mathf.Max(q.y, g + groundOffset);
            if (Fits(q)) return q;
        }
        return p;
    }

    /// <summary>
    /// 招式結束：角色卡在東西裡就找最近的空位（地面上）：半徑 0.4 m 起每次多 0.4 m、最遠 8 m，
    /// 每一圈先試正後方、再往左右兩邊輪流試（每 22.5°）
    /// </summary>
    void Unstick()
    {
        Physics.SyncTransforms();
        Vector3 p = transform.position;
        if (Fits(p)) return;
        Vector3 back = -transform.forward; back.y = 0f;
        if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
        back.Normalize();
        for (float r = .4f; r <= 8f + .01f; r += .4f)
            for (int i = 0; i < 16; i++)
            {
                float ang = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 22.5f;
                Vector3 q = p + Quaternion.AngleAxis(ang, Vector3.up) * back * r;
                if (!GroundY(q, out float g)) continue;
                q.y = g + groundOffset;
                if (!Fits(q)) continue;
                bool was = body != null && body.enabled;
                if (body != null) body.enabled = false;
                transform.position = q;
                if (body != null) body.enabled = was;
                Physics.SyncTransforms();
                return;
            }
    }

    // ---------------- 小工具（跟 LeapCleaveStrike 一樣的做法） ----------------

    void Play(string state, float fade)
    {
        if (animator == null) return;
        int hash = Animator.StringToHash(state);
        if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, fade, 0, 0f);
    }

    /// <summary>沿著地面移動：撞到牆停下來（敵人不算牆，可以穿過去），坡太陡當成牆</summary>
    void MoveOnGround(Vector3 position)
    {
        Vector3 from = transform.position;
        Vector3 step = position - from; step.y = 0f;
        float len = step.magnitude;
        if (len > .001f)
        {
            float wall = float.MaxValue;
            foreach (var hit in Physics.SphereCastAll(from + Vector3.up * .3f, .35f, step / len, len, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<IDamageable>() != null || hit.collider is CharacterController) continue;
                if (hit.distance > 0f && hit.distance < wall) wall = hit.distance;
            }
            if (wall < float.MaxValue) position = from + step / len * Mathf.Max(0f, wall - .05f);
        }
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

    void FaceTo(Vector3 point) => FaceDir(point - transform.position);

    void FaceDir(Vector3 d)
    {
        d.y = 0f;
        if (d.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(d.normalized);
    }

    static bool TargetGone(Transform target, IDamageable d) => target == null || d == null || !(d is Component c) || c == null || d.IsDead || BossHealth.IsUntouchable(d);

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
