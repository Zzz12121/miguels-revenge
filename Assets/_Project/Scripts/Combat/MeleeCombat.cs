using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 近戰連擊的共用邏輯。玩家（PlayerCombat）和小怪（EnemyCombat）都繼承這個類別，
/// 所以兩邊的揮劍動作、連擊節奏、往前踏步、判定方式完全一樣。
///
/// 子類別只需要決定三件事：
///   - GetAimDirection：每一刀要朝哪裡砍（玩家 = 鏡頭方向，小怪 = 玩家方向）
///   - WantsNextHit   ：要不要接下一段（玩家 = 有沒有再按左鍵，小怪 = 這輪還剩幾下）
///   - TryDamage      ：打到什麼東西才算數（玩家打敵人，小怪只打玩家）
/// 沒有指定武器模型時，會自動用一個長方體當劍。
/// </summary>
[DefaultExecutionOrder(200)]
[RequireComponent(typeof(ThirdPersonController))]
public abstract class MeleeCombat : MonoBehaviour
{
    [Header("連擊")]
    [Tooltip("每一段的傷害，數量 = 連擊段數")]
    public float[] comboDamage = { 12f, 12f, 32f };
    [Tooltip("抬手時間 (秒)")]
    public float windupTime = 0.1f;
    [Tooltip("揮劍、有傷害判定的時間 (秒)")]
    public float swingTime = 0.14f;
    [Tooltip("揮完之後的硬直 (秒)；這段時間內可以接下一段")]
    public float recoveryTime = 0.3f;
    [Tooltip("最後一段的硬直 (秒)")]
    public float finisherRecoveryTime = 0.5f;

    /// <summary>
    /// 每一段各自的抬手 / 揮劍 / 硬直時間（有填就優先用，沒填就用上面共用的數值）。
    /// 玩家的三段動畫長短不一樣，PlayerVisual 會依照每個動畫「砍到」的時間填進來，
    /// 傷害判定才會對上畫面上劍砍到的那一刻
    /// </summary>
    [System.NonSerialized] public float[] stepWindup, stepSwing, stepRecovery;
    /// <summary>硬直過了多少比例之後，有預約下一段就可以提早接（玩家設成接近 1，讓動畫播完整）</summary>
    [System.NonSerialized] public float chainAfter = 0.4f;
    /// <summary>硬直結束後再等多久 (秒) 讓玩家按下一段（接招容錯）；等待中可以正常移動</summary>
    [System.NonSerialized] public float comboGraceTime = 0f;

    float StepValue(float[] arr, int index, float fallback) =>
        arr != null && index >= 0 && index < arr.Length && arr[index] > 0f ? arr[index] : fallback;
    /// <summary>
    /// 攻擊速度倍率（1 = 原本，1.3 = 快 30%）：抬手、揮劍、硬直、空中刀全部一起縮短。
    /// 敵人都是 1；玩家由 PlayerCombat.attackSpeed 決定。揮刀的動畫（PlayerVisualAnimator）也照這個倍率播，判定和畫面才會對上
    /// </summary>
    public virtual float AttackSpeed => 1f;
    public virtual float NormalAttackIntervalMultiplier => 1f;
    float Fast(float seconds) => seconds / Mathf.Max(0.1f, AttackSpeed);
    /// <summary>第 index 段的抬手時間（已套用攻擊速度）</summary>
    public float WindupFor(int index) => Fast(StepValue(stepWindup, index, windupTime));
    /// <summary>第 index 段有傷害判定的時間（已套用攻擊速度）</summary>
    public float SwingFor(int index) => Fast(StepValue(stepSwing, index, swingTime));
    /// <summary>第 index 段揮完之後的硬直（已套用攻擊速度）</summary>
    public float RecoveryFor(int index,bool normalAttack=true) => Fast(StepValue(stepRecovery, index, index >= comboDamage.Length - 1 ? finisherRecoveryTime : recoveryTime))*(normalAttack?NormalAttackIntervalMultiplier:1);

    [Header("判定")]
    [Tooltip("判定球離角色中心往前多遠")]
    public float hitForwardOffset = 1.3f;
    [Tooltip("判定球半徑")]
    public float hitRadius = 1.4f;

    [Header("手感")]
    [Tooltip("攻擊時的移動速度倍率")]
    [Range(0f, 1f)] public float attackMoveMultiplier = 0.15f;
    [Tooltip("揮刀時腳踩穩、不移動（忽略 attackMoveMultiplier）：避免揮刀時腳在地上滑")]
    public bool plantFeetWhenAttacking = true;
    float AttackMove => plantFeetWhenAttacking ? 0f : attackMoveMultiplier;
    [Tooltip("每一段往前踏步的力道")]
    public float lungeForce = 5f;

    [Header("武器外觀（可留空）")]
    public Transform weaponPivot;
    [Tooltip("沒有指定武器時，自動產生的劍的顏色")]
    public Color weaponColor = new Color(0.8f, 0.85f, 0.95f);

    [Header("空中攻擊（只有玩家會用到）")]
    [Tooltip("跳起來時按攻擊：單手由上往下輕砍。傷害 = 第一段傷害 × 這個倍率")]
    public float airSlashDamageScale = 0.5f;
    [Tooltip("空中輕砍的抬手 / 判定 / 硬直時間 (秒)")]
    public float airSlashWindup = 0.12f, airSlashSwing = 0.2f, airSlashRecovery = 0.18f;
    [Tooltip("最後一刀蓄力時跳起來：變成一路劈到落地的跳劈。傷害 = 最後一段傷害 × 這個倍率")]
    public float plungeDamageScale = 1.6f;
    [Tooltip("跳劈最多在空中維持多久 (秒)，超過就直接收刀（掉下懸崖時不會一直卡著）")]
    public float plungeMaxAirTime = 2.5f;
    [Tooltip("跳劈落地時的衝擊判定半徑倍率（× hitRadius）")]
    public float plungeLandingRadiusScale = 1.4f;
    [Tooltip("空中攻擊時的移動速度倍率")]
    [Range(0f, 1f)] public float airAttackMoveMultiplier = 0.6f;
    [Tooltip("突進斬（幻影分身突進 / 剪刀斬）的判定半徑倍率（× hitRadius）；人在衝刺，判定球放在身體前面一點、大一點")]
    public float dashSlashRadiusScale = 1.15f;

    public enum AttackPhase { Idle, Anticipation, Active, Recovery }
    public AttackPhase Phase { get; private set; }
    public float RecoveryProgress { get; private set; }
    [Header("動作銜接")]
    [Range(0f, 1f)] public float dodgeCancelRecovery = .3f;   // 12/10：.55 → .3，收招三成就能翻滾 / 格擋 / 放技能取消（只有玩家用得到）
    public bool CanDodgeCancel => !IsAttacking || Phase == AttackPhase.Recovery && RecoveryProgress >= dodgeCancelRecovery;
    protected virtual bool CanContinueAttack => true;
    protected virtual void FaceAttack(Vector3 direction) => controller.FaceDirection(direction);
    protected virtual void TrackAnticipation(float deltaTime) { }
    protected virtual void BeginHitWindow(float damage) { }
    protected virtual void EndHitWindow() { }
    protected virtual bool UsesWeaponSweep => false;

    public bool IsAttacking { get; private set; }
    /// <summary>這一刀是空中單手輕砍（OnSwing 之前就設好，動畫用）</summary>
    public bool IsAirSlash { get; private set; }
    /// <summary>這一刀是突進斬（幻影分身突進 / 剪刀斬；OnSwing 之前就設好，動畫用）</summary>
    public bool IsDashSlash { get; private set; }
    /// <summary>突進斬的樣式：0 = 分身突進的橫砍（由右往左）、1 = 剪刀斬（從左腰拔刀、由左往右）。動畫用</summary>
    public int DashSlashStyle { get; private set; }
    /// <summary>最後一刀蓄力時跳起來，正在一路劈到落地（動畫用：揮到一半停住，落地才砍完）</summary>
    public bool IsPlunging { get; private set; }
    /// <summary>跳劈落地的那一刻（位置）通知外面（特效 / 鏡頭用）</summary>
    public event System.Action<Vector3> OnPlungeLanded;
    /// <summary>子類別可以關掉空中攻擊（小怪不會跳）</summary>
    protected virtual bool AllowAirAttacks => true;

    protected ThirdPersonController controller;
    protected readonly HashSet<object> hitThisSwing = new HashSet<object>();
    readonly Collider[] overlap = new Collider[32];
    Coroutine chain;

    // 武器的姿勢（相對角色）：x = 俯仰, y = 左右
    protected static readonly Vector3 RestPose = new Vector3(60f, 25f, 0f);

    protected virtual void Awake()
    {
        controller = GetComponent<ThirdPersonController>();
        if (weaponPivot == null) weaponPivot = CreateDefaultWeapon(transform, weaponColor);
        weaponPivot.localRotation = Quaternion.Euler(RestPose);
    }

    protected virtual void OnDisable()
    {
        CancelAttack();
    }

    // ---------------- 子類別要實作的部分 ----------------

    /// <summary>每一刀開始時要面向的方向</summary>
    protected abstract Vector3 GetAimDirection();
    /// <summary>這一刀之後要不要接下一段</summary>
    protected abstract bool WantsNextHit();
    /// <summary>判定球碰到 c 時要不要造成傷害；有打到就回傳 true。alreadyHit 用來避免一刀打同一個目標兩次</summary>
    protected abstract bool TryDamage(Collider c, float damage, Vector3 hitPoint, HashSet<object> alreadyHit);

    [Header("音效")]
    [Tooltip("揮劍聲（不填 = Kenney RPG Audio 的 knifeSlice / drawKnife）")]
    public AudioClip[] swingSounds;
    [Tooltip("打中的聲音（不填 = chop）")]
    public AudioClip hitSound;
    /// <summary>沒在 Inspector 指定揮刀聲時用的預設（Resources/Audio 底下的路徑）。PlayerCombat 換成揮刀的「咻」聲</summary>
    protected virtual string[] DefaultSwingSounds => new[] { "SFX/RPG/knifeSlice", "SFX/RPG/knifeSlice2", "SFX/RPG/drawKnife2" };
    /// <summary>沒在 Inspector 指定命中聲時用的預設。PlayerCombat 換成打到身體的悶響</summary>
    protected virtual string[] DefaultHitSounds => new[] { "SFX/RPG/chop" };
    /// <summary>命中聲之外再疊一層（例如刀刃劃過的聲音）。預設不疊</summary>
    protected virtual void PlayHitLayer(Vector3 point) { }
    AudioClip PickHitSound() => hitSound != null ? hitSound : GameAudio.RandomClip(DefaultHitSounds);
    [Range(0f, 1f)] public float soundVolume = 0.7f;
    [Tooltip("音高（小怪預設比較低沉）")]
    public float soundPitch = 1f;
    /// <summary>子類別可以改預設音高（小怪 0.85）</summary>
    protected virtual float PitchScale => 1f;
    /// <summary>每一刀開始時呼叫（index = 第幾段，從 0 開始）</summary>
    protected virtual void OnSwingStart(int index) { }

    /// <summary>
    /// 每一刀「判定傷害」的那一刻呼叫一次（不管有沒有打到）：一般刀是判定時間的正中間，跳劈是落地那一下。
    /// center / radius = 判定球；index = 第幾刀（空中斬、突進斬是 0）；landing = 跳劈落地。PlayerCombat 用它放空氣波動。
    /// </summary>
    protected virtual void OnStrikeMoment(Vector3 center, float radius, int index, bool landing) { }
    Vector3 HitCenter(float forward = -1f) => transform.position + transform.forward * (forward >= 0f ? forward : hitForwardOffset);
    /// <summary>每一刀開始時通知外面（模型動畫用）</summary>
    public event System.Action<int> OnSwing;
    public event System.Action<int> OnSwingActive;
    public event System.Action OnAttackCanceled;

    // ---------------- 對外 ----------------

    /// <summary>開始一輪連擊；已經在攻擊中就回傳 false</summary>
    protected bool BeginAttack()
    {
        if (IsAttacking || !isActiveAndEnabled || comboDamage == null || comboDamage.Length == 0) return false;
        chain = StartCoroutine(AttackChain());
        return true;
    }

    /// <summary>中斷攻擊（被打到硬直、死亡時使用）</summary>
    public virtual void CancelAttack()
    {
        bool wasAttacking = IsAttacking;
        EndHitWindow();
        Phase = AttackPhase.Idle;
        RecoveryProgress = 0f;
        if (chain != null) StopCoroutine(chain);
        chain = null;
        if (weaponPivot != null) weaponPivot.localRotation = Quaternion.Euler(RestPose);
        if (IsAttacking && controller != null)
        {
            controller.speedMultiplier = 1f;
            controller.lockRotation = false;
        }
        IsAttacking = false;
        IsAirSlash = false;
        IsDashSlash = false;
        IsPlunging = false;
        if (wasAttacking) OnAttackCanceled?.Invoke();
    }

    /// <summary>
    /// 突進斬（幻影分身突進 / 剪刀斬用）：一刀由右往左的水平橫斬，duration 秒內揮完。
    /// face = 要面向的方向（零向量 = 照 GetAimDirection）；damageScale = 第一段傷害的倍率
    /// </summary>
    public void BeginDashSlash(float duration, Vector3 face, float damageScale, int style = 0)
    {
        if (!isActiveAndEnabled) return;
        CancelAttack();
        DashSlashStyle = style;
        chain = StartCoroutine(DashSlashRoutine(duration, face, damageScale));
    }

    /// <summary>在 center 附近 radius 內打一下（分身的刀用；hitSet 用來避免同一刀打同一個目標兩次）</summary>
    public int StrikeArea(Vector3 center, float radius, float damage, HashSet<object> hitSet)
    {
        int hits = 0;
        int count = Physics.OverlapSphereNonAlloc(center, radius, overlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            var c = overlap[i];
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            bool supportsClosestPoint = c is BoxCollider || c is SphereCollider || c is CapsuleCollider
                || (c is MeshCollider meshCollider && meshCollider.convex);
            Vector3 hitPoint = supportsClosestPoint ? c.ClosestPoint(center) : c.bounds.ClosestPoint(center);
            if (TryDamage(c, damage, hitPoint, hitSet))
            {
                hits++;
                GameAudio.PlayAt(PickHitSound(), hitPoint, soundVolume,
                                 soundPitch * PitchScale * Random.Range(1.05f, 1.2f), 1f, 30f);
                PlayHitLayer(hitPoint);
            }
        }
        return hits;
    }

    IEnumerator DashSlashRoutine(float duration, Vector3 face, float damageScale)
    {
        IsAttacking = true;
        IsDashSlash = true;
        controller.lockRotation = true;
        controller.speedMultiplier = airAttackMoveMultiplier;
        controller.FaceDirection(face.sqrMagnitude > .0001f ? face : GetAimDirection());
        OnSwingStart(0);
        OnSwing?.Invoke(0);

        // 由右往左一刀水平橫斬，劍掃過身體前方（衝過去的時候，經過的敵人都會被砍到）
        Vector3 from = new Vector3(10f, 120f, 0f), to = new Vector3(10f, -120f, 0f);
        float prep = Mathf.Min(.06f, duration * .2f), cut = Mathf.Max(.08f, duration * .7f);
        yield return RotateWeapon(weaponPivot.localEulerAngles, from, prep);
        OnSwingActive?.Invoke(0);
        GameAudio.PlayAt(GameAudio.Pick(swingSounds, DefaultSwingSounds),
                         transform.position + Vector3.up, soundVolume * 0.8f,
                         soundPitch * PitchScale * Random.Range(1.1f, 1.25f), 1f, 30f);
        hitThisSwing.Clear();
        float damage = (comboDamage.Length > 0 ? comboDamage[0] : 0f) * damageScale;
        float t = 0f;
        bool struck = false;
        while (t < cut)
        {
            t += Time.deltaTime;
            weaponPivot.localRotation = Quaternion.Euler(Vector3.Lerp(from, to, Mathf.Clamp01(t / cut)));
            DoHitCheck(damage, hitRadius * dashSlashRadiusScale, hitForwardOffset * .45f);
            if (!struck && t >= cut * .5f) { struck = true; OnStrikeMoment(HitCenter(hitForwardOffset * .45f), hitRadius * dashSlashRadiusScale, 0, false); }
            yield return null;
        }
        float r = 0f;
        while (r < Fast(airSlashRecovery)) { r += Time.deltaTime; yield return null; }
        yield return RotateWeapon(weaponPivot.localEulerAngles, RestPose, 0.1f);
        IsDashSlash = false;
        controller.speedMultiplier = 1f;
        controller.lockRotation = false;
        IsAttacking = false;
        Phase = AttackPhase.Idle;
        chain = null;
    }

    // ---------------- 連擊流程 ----------------

    IEnumerator AttackChain()
    {
        IsAttacking = true;
        controller.lockRotation = true;

        // 跳起來時按攻擊：只砍一刀單手輕砍，不接連擊
        if (AllowAirAttacks && !controller.IsGrounded)
        {
            controller.speedMultiplier = airAttackMoveMultiplier;
            yield return AirSlash();
            float r = 0f;
            while (r < Fast(airSlashRecovery)) { r += Time.deltaTime; yield return null; }
            yield return RotateWeapon(weaponPivot.localEulerAngles, RestPose, 0.1f);
            IsAirSlash = false;
            controller.speedMultiplier = 1f;
            controller.lockRotation = false;
            IsAttacking = false;
            chain = null;
            yield break;
        }

        // 出刀時腳踩住：把跑過來的慣性清掉、揮刀中不移動（不然腳踩著地面往前滑）
        controller.StopHorizontalMotion();
        controller.speedMultiplier = AttackMove;

        int index = 0;
        while (true)
        {
            yield return Swing(index);

            bool last = index >= comboDamage.Length - 1;
            float recovery = RecoveryFor(index);
            Phase = AttackPhase.Recovery;
            float t = 0f;
            while (t < recovery)
            {
                // 硬直過了 chainAfter（預設 40%）之後，如果要接下一段就提早接
                RecoveryProgress = recovery > 0f ? Mathf.Clamp01(t / recovery) : 1f;
                if (!CanContinueAttack) { CancelAttack(); yield break; }
                if (!last && t >= recovery * chainAfter && WantsNextHit()) break;
                t += Time.deltaTime;
                yield return null;
            }

            RecoveryProgress = 1f;

            // 接招容錯：硬直結束了還沒按，再多等一下；這段時間先把移動還給玩家
            if (!last && !WantsNextHit() && comboGraceTime > 0f)
            {
                controller.speedMultiplier = 1f;
                controller.lockRotation = false;
                float g = 0f;
                while (g < comboGraceTime && !WantsNextHit() && controller.IsGrounded)
                {
                    g += Time.deltaTime;
                    yield return null;
                }
                controller.StopHorizontalMotion();
                controller.speedMultiplier = AttackMove;
                controller.lockRotation = true;
            }
            if (!last && WantsNextHit()) { index++; continue; }
            break;
        }

        // Visual settling continues without an extra invisible control lock.
        controller.speedMultiplier = 1f;
        controller.lockRotation = false;
        yield return RotateWeapon(weaponPivot.localEulerAngles, RestPose, 0.06f);
        controller.speedMultiplier = 1f;
        controller.lockRotation = false;
        IsAttacking = false;
        Phase = AttackPhase.Idle;
        chain = null;
    }

    IEnumerator Swing(int index)
    {
        FaceAttack(GetAimDirection());
        OnSwingStart(index);
        OnSwing?.Invoke(index);

        // 三種揮法：右→左橫砍、左→右橫砍、由上往下重劈
        Vector3 from, to;
        switch (index % 3)
        {
            case 0: from = new Vector3(15f, 110f, 0f); to = new Vector3(15f, -110f, 0f); break;
            case 1: from = new Vector3(15f, -110f, 0f); to = new Vector3(15f, 110f, 0f); break;
            default: from = new Vector3(-80f, 0f, 0f); to = new Vector3(80f, 0f, 0f); break;
        }

        Phase = AttackPhase.Anticipation;
        RecoveryProgress = 0f;
        // 抬手（最後一刀蓄力時如果跳起來，就變成跳劈）
        bool last = index >= comboDamage.Length - 1;
        Vector3 startPose = weaponPivot.localEulerAngles;
        float windup = WindupFor(index);
        float w = 0f;
        while (w < windup)
        {
            if (!CanContinueAttack) { CancelAttack(); yield break; }
            TrackAnticipation(Time.deltaTime);
            w += Time.deltaTime;
            weaponPivot.localRotation = Quaternion.Euler(LerpAngles(startPose, from, Mathf.SmoothStep(0f, 1f, w / windup)));
            if (last && AllowAirAttacks && !IsPlunging && controller.VerticalVelocity > 0.5f && !controller.IsGrounded)
                IsPlunging = true;
            yield return null;
        }
        weaponPivot.localRotation = Quaternion.Euler(from);

        // 揮下去 + 往前踏步 + 判定
        OnSwingActive?.Invoke(index);
        GameAudio.PlayAt(GameAudio.Pick(swingSounds, DefaultSwingSounds),
                         transform.position + Vector3.up, soundVolume * 0.8f,
                         soundPitch * PitchScale * Random.Range(0.92f, 1.08f) * (index % 3 == 2 ? 0.85f : 1f), 1f, 30f);
        hitThisSwing.Clear();
        controller.AddImpulse(transform.forward * lungeForce);
        float damage = comboDamage[Mathf.Clamp(index, 0, comboDamage.Length - 1)];
        if (IsPlunging) damage *= plungeDamageScale;
        float t = 0f;
        float swing = SwingFor(index);
        bool plungeHeld = false, struck = false;
        Phase = AttackPhase.Active;
        BeginHitWindow(damage);
        while (t < swing)
        {
            t += Time.deltaTime;
            // 跳劈：揮到一半停住，一路往下劈到落地（中途碰到的也算），落地才把後半刀砍完
            if (IsPlunging && !plungeHeld && t >= swing * 0.5f)
            {
                plungeHeld = true;
                t = swing * 0.5f;
                float air = 0f;
                while (!controller.IsGrounded && air < plungeMaxAirTime)
                {
                    air += Time.deltaTime;
                    DoHitCheck(damage);
                    yield return null;
                }
                IsPlunging = false;
                if (controller.IsGrounded)
                {
                    // 落地衝擊：範圍大一點
                    DoHitCheck(damage, hitRadius * plungeLandingRadiusScale);
                    OnPlungeLanded?.Invoke(transform.position);
                    OnStrikeMoment(HitCenter(), hitRadius * plungeLandingRadiusScale, index, true);
                    struck = true;
                }
            }
            float k = Mathf.Clamp01(t / swing);
            // 用一般 Lerp（不是 LerpAngle），揮劍才會經過前方而不是從背後繞
            weaponPivot.localRotation = Quaternion.Euler(Vector3.Lerp(from, to, k));
            DoHitCheck(damage);
            if (!struck && !IsPlunging && t >= swing * .5f) { struck = true; OnStrikeMoment(HitCenter(), hitRadius, index, false); }
            yield return null;
        }
        IsPlunging = false;
    }

    /// <summary>空中單手輕砍：由上往下一刀，傷害較低</summary>
    IEnumerator AirSlash()
    {
        IsAirSlash = true;
        FaceAttack(GetAimDirection());
        OnSwingStart(0);
        OnSwing?.Invoke(0);

        Vector3 from = new Vector3(-70f, 10f, 0f), to = new Vector3(70f, -10f, 0f);
        yield return RotateWeapon(weaponPivot.localEulerAngles, from, Fast(airSlashWindup));

        OnSwingActive?.Invoke(0);
        GameAudio.PlayAt(GameAudio.Pick(swingSounds, DefaultSwingSounds),
                         transform.position + Vector3.up, soundVolume * 0.6f,
                         soundPitch * PitchScale * Random.Range(1.05f, 1.2f), 1f, 30f);
        hitThisSwing.Clear();
        float damage = (comboDamage.Length > 0 ? comboDamage[0] : 0f) * airSlashDamageScale;
        float t = 0f;
        bool struck = false;
        float airSwing = Fast(airSlashSwing);
        while (t < airSwing)
        {
            t += Time.deltaTime;
            weaponPivot.localRotation = Quaternion.Euler(Vector3.Lerp(from, to, Mathf.Clamp01(t / airSwing)));
            DoHitCheck(damage);
            if (!struck && t >= airSwing * .5f) { struck = true; OnStrikeMoment(HitCenter(), hitRadius, 0, false); }
            yield return null;
        }
    }

    void DoHitCheck(float damage, float radius = -1f, float forward = -1f)
    {
        if (UsesWeaponSweep && radius < 0f && forward < 0f && !IsAirSlash && !IsDashSlash && !IsPlunging) return;
        Vector3 center = transform.position + transform.forward * (forward >= 0f ? forward : hitForwardOffset);
        int count = Physics.OverlapSphereNonAlloc(center, radius > 0f ? radius : hitRadius, overlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            var c = overlap[i];
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            // ClosestPoint does not support terrain or non-convex mesh colliders.
            // Keep the existing damage filtering, using a safe approximate hit position for those shapes.
            bool supportsClosestPoint = c is BoxCollider || c is SphereCollider || c is CapsuleCollider
                || (c is MeshCollider meshCollider && meshCollider.convex);
            Vector3 hitPoint = supportsClosestPoint ? c.ClosestPoint(center) : c.bounds.ClosestPoint(center);
            if (TryDamage(c, damage, hitPoint, hitThisSwing))
            {
                GameAudio.PlayAt(PickHitSound(), hitPoint, soundVolume,
                                 soundPitch * PitchScale * Random.Range(0.9f, 1.1f), 1f, 30f);
                PlayHitLayer(hitPoint);
            }
        }
    }

    IEnumerator RotateWeapon(Vector3 from, Vector3 to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            weaponPivot.localRotation = Quaternion.Euler(LerpAngles(from, to, Mathf.SmoothStep(0f, 1f, t / duration)));
            yield return null;
        }
        weaponPivot.localRotation = Quaternion.Euler(to);
    }

    static Vector3 LerpAngles(Vector3 a, Vector3 b, float t) =>
        new Vector3(Mathf.LerpAngle(a.x, b.x, t), Mathf.LerpAngle(a.y, b.y, t), Mathf.LerpAngle(a.z, b.z, t));

    /// <summary>
    /// 用長方體做一把簡單的劍，掛在角色右肩。
    /// material 留空時會在執行中建立一個臨時材質（編輯器工具做 Prefab 時要傳入材質資產）。
    /// </summary>
    public static Transform CreateDefaultWeapon(Transform owner, Color color, Material material = null)
    {
        var pivot = new GameObject("WeaponPivot").transform;
        pivot.SetParent(owner, false);
        pivot.localPosition = new Vector3(0.45f, 0.2f, 0.1f); // 右肩附近

        var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blade.name = "Blade";
        DestroyImmediate(blade.GetComponent<Collider>()); // 劍本身不需要碰撞
        blade.transform.SetParent(pivot, false);
        blade.transform.localPosition = new Vector3(0f, 0f, 0.8f);
        blade.transform.localScale = new Vector3(0.1f, 0.25f, 1.4f);

        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                material = new Material(shader);
                material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.8f);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.7f);
            }
        }
        if (material != null) blade.GetComponent<MeshRenderer>().sharedMaterial = material;
        pivot.localRotation = Quaternion.Euler(RestPose);
        return pivot;
    }

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position + transform.forward * hitForwardOffset, hitRadius);
    }
}
