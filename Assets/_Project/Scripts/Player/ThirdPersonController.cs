using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 第三人稱角色移動（類似原神 / 艾爾登法環的自由移動）
/// - WASD：相對鏡頭方向移動，角色自動轉向移動方向
/// - 左 Shift：衝刺
/// - 空白鍵：跳躍（含 Coyote Time 與跳躍緩衝，手感較好）
/// 需要搭配 CharacterController。
///
/// 小怪也用這個元件移動（勾選 aiControlled），由 EnemyAI 呼叫 SetAIInput 給方向，
/// 所以小怪的走路、衝刺、跳躍、重力手感都跟玩家完全一樣。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("移動")]
    [Tooltip("走路速度 (m/s)")]
    public float walkSpeed = 4.5f;
    [Tooltip("按住左 Shift 的衝刺速度 (m/s)")]
    public float sprintSpeed = 8f;
    [Tooltip("加速 / 減速度，越大越靈敏 (m/s²)")]
    public float acceleration = 40f;
    [Tooltip("停止時的減速度 (m/s²)")]
    [Min(1f)] public float deceleration = 55f;
    [Tooltip("反向移動時的加速度倍率")]
    [Range(1f, 3f)] public float reversalAcceleration = 1.65f;
    [Header("鎖定敵人（L）時的移動")]
    [Tooltip("關（預設）：鎖定時站著不動就轉身面向敵人；一移動就照一般方式、一般速度往移動方向走 / 跑。\n" +
             "開：舊版的警戒移動（臉一直朝敵人、警戒姿勢、側併步 / 倒退，速度照下面三個倍率）")]
    public bool lockGuardMovement = false;
    // （欄位改過名字：舊版存在場景裡的 0.178 / 0.28 之類的值不會再蓋掉新的預設值）
    [Tooltip("鎖定時往前的速度倍率（臉朝敵人、持刀小跑，照法環）。動畫原速 = 3.15 m/s（走路 4.5 × 0.7）；要更快就按住衝刺")]
    [Range(0.05f, 1f)] public float lockForwardJogFactor = 0.7f;
    [Tooltip("鎖定時往側邊走的速度倍率（臉朝敵人、謹慎側走）。動畫原速 = 0.64 m/s（走路 4.5 × 0.142），差太多腳步會不準")]
    [Range(0.05f, 1f)] public float lockSideStepFactor = 0.142f;
    [Tooltip("鎖定時往後退的速度倍率（臉朝敵人、謹慎倒退）。動畫原速 = 0.64 m/s（走路 4.5 × 0.142）")]
    [Range(0.05f, 1f)] public float lockBackStepFactor = 0.142f;
    [Header("閃避緩衝與無敵窗口")]
    [Range(.05f, .3f)] public float dodgeBufferSeconds = .15f;
    [Min(0f)] public float rollInvulnerabilityStart = .025f;
    [Min(0f)] public float rollInvulnerabilityEnd = .42f;
    CombatInputBuffer dodgeBuffer;
    PlayerCombat playerCombat;
    PlayerHealth playerHealth;
    ThirdPersonCamera playerCamera;
    float rollElapsed, rollRequestedTravel;
    readonly float[] rollDistanceSamples = new float[49];
    public bool HasBufferedDodge => dodgeBuffer.Pending;
    public Vector3 DesiredMoveDirection { get; private set; }
    public float AnimationSpeed { get; private set; }
    public bool DodgeInvulnerable => IsAirDashing || IsRolling &&
        rollElapsed >= rollInvulnerabilityStart && rollElapsed <= Mathf.Min(rollDuration, rollInvulnerabilityEnd);
    [Tooltip("在空中時的操控比例 (0 = 空中完全無法改變方向, 1 = 跟地面一樣)")]
    [Range(0f, 1f)] public float airControl = 0.5f;
    [Tooltip("轉向平滑時間，越小轉身越快")]
    public float rotationSmoothTime = 0.08f;

    [Header("跳躍與重力")]
    [Tooltip("跳躍高度 (m)")]
    public float jumpHeight = 1.6f;
    [Tooltip("重力，比真實世界 (-9.81) 大一點跳躍比較不飄")]
    public float gravity = -25f;
    [Tooltip("離開平台後仍可起跳的寬限時間 (秒)")]
    public float coyoteTime = 0.12f;
    [Tooltip("落地前提早按跳躍仍會生效的時間 (秒)")]
    public float jumpBufferTime = 0.12f;
    [Tooltip("連續斜坡 / 下坡：腳下離地這個距離內就直接貼回地面，不會一直變成騰空、一頓一頓的 (m)")]
    public float groundSnapDistance = 0.6f;
    // 動作鎖定：對話、喝藥水時不能跳、翻滾、攻擊、用技能（可以多個來源同時鎖，全部解開才恢復）
    int actionLocks;
    float suppressJumpUntil = float.NegativeInfinity;
    /// <summary>不能跳躍 / 翻滾 / 攻擊 / 使用道具與技能</summary>
    public bool ActionsLocked => actionLocks > 0;
    public void LockActions()
    {
        actionLocks++;
        dodgeBuffer.Clear();
        playerCombat?.ClearBufferedInput();
        CombatHitStop.Cancel();
    }
    public void UnlockActions() => actionLocks = Mathf.Max(0, actionLocks - 1);
    /// <summary>接下來 seconds 秒內按空白鍵不會跳（關掉對話框的那一下不要順便跳起來）</summary>
    public void SuppressJump(float seconds) => suppressJumpUntil = Time.unscaledTime + seconds;

    PlayerStamina stamina;
    /// <summary>玩家的精力條（PlayerHealth 會自動加上；小怪沒有）</summary>
    PlayerStamina Stamina => stamina != null ? stamina : stamina = GetComponent<PlayerStamina>();

    [Tooltip("二段跳（能力植物「一步登天」會打開）：在空中可以再跳一次")]
    public bool doubleJumpEnabled = false;
    [Tooltip("二段跳的高度 (m)")]
    public float doubleJumpHeight = 1.8f;
    bool airJumpUsed;
    /// <summary>二段跳的瞬間通知外面（特效 / 動畫用）</summary>
    public event System.Action OnDoubleJump;

    [Header("狀態")]
    [Tooltip("關閉時角色不吃玩家輸入（死亡、過場時使用），但仍受重力影響")]
    public bool inputEnabled = true;
    [Tooltip("移動速度倍率（攻擊時會暫時降低）")]
    public float speedMultiplier = 1f;
    [Tooltip("鎖定面向，不會自動轉向移動方向（攻擊時使用）")]
    public bool lockRotation = false;

    [Header("翻滾閃避（V；靶場預設 C，可按 K 設定）")]
    [Min(0.2f)] public float rollDuration = 0.52f;
    [Tooltip("翻滾總共前進幾公尺（原本 5.2；平均速度 = 距離 / 時間，跟跑步速度差越多看起來越突兀）")]
    [Min(0.5f)] public float rollDistance = 3.8f;
    [Min(0f)] public float rollCooldown = 0.18f;
    [Tooltip("沒按方向鍵時翻滾：往鏡頭看的方向翻（關掉 = 往角色面向的方向）")]
    public bool rollTowardCameraWhenIdle = true;
    [Tooltip("翻滾結束時還按著方向鍵：保留多少走路速度直接接著跑（0 = 滾完停下來）")]
    [Range(0f, 1.2f)] public float rollExitSpeed = 0.9f;
    public bool IsRolling { get; private set; }
    /// <summary>翻滾已經滾了全程距離的幾成（0～1，動畫用：身體轉的角度跟著實際滾的距離）</summary>
    public float RollTravelFraction => IsRolling || rollPending ? Mathf.Clamp01(rollProgress / Mathf.Max(.01f, rollDistance)) : 0f;
    public float RollNormalizedTime => IsRolling ? Mathf.Clamp01(rollElapsed / Mathf.Max(.01f, rollDuration)) : 0f;
    public bool IsControlImmune => IsRolling || IsAirDashing || IsScriptedMoving || SwordFootwork;
    public event System.Action OnRollStarted;
    public event System.Action OnRollEnded;

    [Header("空中側閃（跳起來後按翻滾）")]
    [Tooltip("在空中按翻滾：往移動方向（沒按方向就往前）快速滑出一段（不攻擊）；側閃中按左鍵 = 幻影分身突進。每次離地只能用一次")]
    public bool airDashEnabled = true;
    [Tooltip("側閃的時間 (秒)；這段時間不受重力、無敵")]
    [Min(.1f)] public float airDashDuration = .3f;
    [Tooltip("側閃的距離 (m)")]
    [Min(.5f)] public float airDashDistance = 4.2f;
    [Tooltip("側閃結束時往上的速度：讓人在空中多停一下，好接空中攻擊 / 跳劈")]
    [Min(0f)] public float airDashEndLift = 2.5f;
    /// <summary>正在空中側閃</summary>
    public bool IsAirDashing { get; private set; }
    /// <summary>側閃的方向（世界座標、水平）</summary>
    public Vector3 AirDashDirection { get; private set; }
    public float AirDashNormalizedTime => IsAirDashing ? Mathf.Clamp01((Time.time - airDashStartedAt) / Mathf.Max(.01f, airDashDuration)) : 0f;
    public event System.Action OnAirDashStarted;
    public event System.Action OnAirDashEnded;
    /// <summary>上一次側閃結束的時間（側閃剛結束的一小段時間內按左鍵也能接幻影分身突進）</summary>
    public float LastAirDashEndTime { get; private set; } = float.NegativeInfinity;
    bool airDashUsed;
    float airDashStartedAt;

    /// <summary>由技能（幻影分身突進）直接控制位置中：不吃輸入、不受重力、無敵</summary>
    public bool IsScriptedMoving { get; private set; }
    /// <summary>技能控制移動時正在往哪個方向衝（動畫用，停住時是 0）</summary>
    public Vector3 ScriptedMoveDirection { get; set; }
    /// <summary>開始由技能控制位置（會中斷翻滾 / 側閃、清掉速度）</summary>
    public void BeginScriptedMove()
    {
        dodgeBuffer.Clear();
        EndRoll();
        EndAirDash(false);
        IsScriptedMoving = true;
        ScriptedMoveDirection = Vector3.zero;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        ballistic = false;
        // 動畫用的速度也要歸零：技能 / 演出控制期間 Update 不會重算它，不清掉的話會一直停在開始前的走 / 跑速度
        // （例如邊跑邊按 R 展卷，整段終局演出主角都在原地播跑步動畫）
        AnimationSpeed = 0f;
    }
    /// <summary>技能控制中：照 delta 移動（會被牆擋住）</summary>
    public CollisionFlags ScriptedMove(Vector3 delta)
    {
        if (controller == null || !controller.enabled) return CollisionFlags.None;
        float savedStepOffset = controller.stepOffset;
        try { controller.stepOffset = 0f; return controller.Move(delta); }
        finally { controller.stepOffset = savedStepOffset; }
    }
    /// <summary>結束技能控制，留下 velocity 的慣性</summary>
    public void EndScriptedMove(Vector3 velocity)
    {
        if (!IsScriptedMoving) return;
        IsScriptedMoving = false;
        ScriptedMoveDirection = Vector3.zero;
        horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        verticalVelocity = velocity.y;
    }
    /// <summary>中斷空中側閃（接幻影分身突進時用）</summary>
    public void CancelAirDash() => EndAirDash(false);

    [Header("參考")]
    [Tooltip("用來決定「前方」的鏡頭，留空會自動抓 Main Camera")]
    public Transform cameraTransform;

    [Header("推石頭")]
    [Tooltip("頂著可以推的岩石（ArenaRock）走時會把它推動，自己的速度會變慢。小怪（AI 控制）不會推")]
    public bool canPushRocks = true;

    float pushFactor = 1f;
    float pushUntil = float.NegativeInfinity;
    /// <summary>正在推石頭（之後做推的動畫時可以讀這個值）</summary>
    public bool IsPushing => Time.time < pushUntil;

    [Header("AI 控制（小怪用）")]
    [Tooltip("勾選後不讀鍵盤，改由程式（EnemyAI）呼叫 SetAIInput 控制")]
    public bool aiControlled = false;

    Vector3 aiMove;
    bool aiSprint;
    bool aiJump;

    readonly Dictionary<int, float> temporarySpeedMultipliers = new Dictionary<int, float>();
    int nextTemporarySpeedEffectId;
    int temporarySpeedEffectGeneration;
    float temporarySpeedMultiplier = 1f;
    // 加速效果（能力植物：翻滾後加速、惡魔型態）：和減速分開算，同時有好幾個時取最快的
    readonly Dictionary<int, float> temporarySpeedBoosts = new Dictionary<int, float>();
    float temporarySpeedBoost = 1f;

    CharacterController controller;
    Vector3 horizontalVelocity;

    [Header("腳步聲")]
    [Tooltip("腳步聲（不填 = Kenney RPG Audio 的 footstep00~09）")]
    public AudioClip[] footstepSounds;
    [Range(0f, 1f)] public float footstepVolume = 0.35f;
    [Tooltip("AI 控制（小怪）時腳步聲的音量倍率。小怪數量多，要比玩家小聲很多才不會吵")]
    [Range(0f, 1f)] public float aiFootstepScale = 0.2f;
    [Tooltip("走幾公尺響一次")]
    public float stepDistance = 1.9f;
    float stepTravel;
    bool wasGrounded = true;
    float fallSpeed;

    static readonly string[] DefaultSteps =
    {
        "SFX/RPG/footstep00", "SFX/RPG/footstep01", "SFX/RPG/footstep02", "SFX/RPG/footstep03", "SFX/RPG/footstep04",
        "SFX/RPG/footstep05", "SFX/RPG/footstep06", "SFX/RPG/footstep07", "SFX/RPG/footstep08", "SFX/RPG/footstep09",
    };

    // 玩家走路 / 跑步各用一半的 Kenney 腳步：走路用比較悶、柔的那幾個，跑步用比較清脆、有力的那幾個
    static readonly string[] WalkSteps = { "SFX/RPG/footstep02", "SFX/RPG/footstep04", "SFX/RPG/footstep05", "SFX/RPG/footstep06", "SFX/RPG/footstep09" };
    static readonly string[] RunSteps  = { "SFX/RPG/footstep00", "SFX/RPG/footstep01", "SFX/RPG/footstep03", "SFX/RPG/footstep07", "SFX/RPG/footstep08" };

    void Footstep(float volume)
    {
        // 小怪的腳步聲小一點、低一點，不然一群小怪會很吵（演出中玩家被 AI 帶著走也算玩家，不要變成小怪的聲音）
        bool npc = aiControlled && GetComponent<PlayerHealth>() == null;
        float v = volume * (npc ? aiFootstepScale : 1f);
        float pitch = (npc ? 0.85f : 1f) * Random.Range(0.94f, 1.06f);
        string[] pool = DefaultSteps;
        if (!npc)
        {
            // 玩家：走路＝低一點、輕一點、比較悶；跑步＝高一點、重一點、比較脆。聲音同一類，只是聽得出快慢
            float run = Mathf.InverseLerp(walkSpeed * .6f, sprintSpeed, horizontalVelocity.magnitude);
            bool running = run > .5f; // 走路 4.5 m/s 約 0.34、衝刺 8 m/s 是 1
            v *= running ? 1.2f : .8f;
            pitch *= running ? 1.1f : .92f;
            pool = running ? RunSteps : WalkSteps;
        }
        GameAudio.PlayAt(GameAudio.Pick(footstepSounds, pool), transform.position, v, pitch, 1f, 25f);
    }

    void UpdateFootsteps(float dt)
    {
        bool grounded = controller.isGrounded;
        if (grounded)
        {
            if (!wasGrounded && fallSpeed < -6f) // 落地
            {
                // 玩家落地的「咚」由 PlayerSfx 播（這裡再播一次會疊成兩倍大聲），這裡只留腳踩地的聲音
                Footstep(footstepVolume * (aiControlled ? 1.4f : 0.8f));
            }
            stepTravel += AnimationSpeed * dt;
            if (stepTravel >= stepDistance)
            {
                stepTravel = 0f;
                Footstep(footstepVolume);
            }
        }
        else fallSpeed = verticalVelocity;
        wasGrounded = grounded;
    }
    float verticalVelocity;
    float rotationVelocity;
    float lastGroundedTime = float.NegativeInfinity;
    float lastJumpPressedTime = float.NegativeInfinity;
    Vector3 rollDirection;
    float rollStartedAt;
    bool rollCommitted;
    bool rollPending;
    float rollTravel;
    float rollProgress, rollEntrySpeed, rollExitSpeedNow, rollPeak;
    float nextRollTime;

    // 之後做動畫 / UI 時可以讀這些值
    public bool IsGrounded => controller != null && controller.isGrounded && verticalVelocity <= 0f;
    public float CurrentSpeed => horizontalVelocity.magnitude;
    public Vector3 HorizontalVelocity => horizontalVelocity;
    /// <summary>
    /// 玩家鎖定敵人、而且沒有在衝刺：臉一直朝敵人，用警戒姿勢移動（PlayerVisualAnimator 切到 LockMove：警戒站姿、側併步、倒退）。
    /// 跟艾爾登法環一樣：鎖定中按住衝刺 = 照一般方式往移動方向跑（臉轉向跑的方向，鏡頭還是鎖著），放開就轉回來面對敵人。
    /// </summary>
    public bool LockOnStrafing { get; private set; }
    Vector3 lockFacing;

    /// <summary>回傳這一幀的速度倍率（沒鎖定或衝刺中 = 1）：鎖定時前後左右都是謹慎的警戒移動（往前稍快）</summary>
    float UpdateLockOnMove(Vector3 moveDir, bool sprint)
    {
        LockOnStrafing = false;
        if (aiControlled || !cameraTransform) return 1f;
        if (!playerCamera) playerCamera = cameraTransform.GetComponent<ThirdPersonCamera>();
        Transform target = playerCamera ? playerCamera.LockedTarget : null;
        if (!target) return 1f;
        bool moving = moveDir.sqrMagnitude > 0.001f;
        if (sprint && moving) return 1f;   // 衝刺：一般的跑步
        if (!lockGuardMovement && moving) return 1f;   // 12/17：移動時照一般方式（一般速度、轉向移動方向），只有站著時面向敵人
        Vector3 toTarget = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
        if (toTarget.sqrMagnitude < 0.01f) return 1f;
        LockOnStrafing = true;
        lockFacing = toTarget.normalized;
        if (!moving) return 1f;
        float forward = Vector3.Dot(moveDir.normalized, lockFacing); // 1 = 往敵人走、0 = 側邊、-1 = 往後退
        return forward >= 0f ? Mathf.Lerp(lockSideStepFactor, lockForwardJogFactor, forward)
                             : Mathf.Lerp(lockSideStepFactor, lockBackStepFactor, -forward);
    }
    public float VerticalVelocity => verticalVelocity;

    // 受擊僵直：這段時間內不吃移動 / 跳躍輸入（擊退照樣有效）
    float stunUntil = float.NegativeInfinity;
    /// <summary>正在受擊僵直</summary>
    public bool IsStunned => Time.time < stunUntil;
    /// <summary>僵直 seconds 秒（不能用翻滾取消：被打飛、毒氣、技能控制…）</summary>
    public void Stun(float seconds)
    {
        if (SwordFootwork) return;
        stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
        hitStunCancelable = false;
        dodgeBuffer.Clear();
        playerCombat?.ClearBufferedInput();
    }

    [Tooltip("一般受擊（站著被打的小硬直）之後多久可以按翻滾取消 (秒)。被打飛、毒氣、Boss 的控制技不受影響")]
    [Min(0f)] public float hitRollCancelAfter = 0.2f;
    float hitStunStartedAt = float.NegativeInfinity;
    bool hitStunCancelable;
    /// <summary>現在的僵直是一般受擊、而且已經過了 hitRollCancelAfter：可以翻滾取消</summary>
    public bool CanRollOutOfStun => IsStunned && hitStunCancelable && Time.time - hitStunStartedAt >= hitRollCancelAfter;

    /// <summary>
    /// 一般受擊的小硬直：跟 Stun 一樣不能移動，但過了 hitRollCancelAfter 秒可以翻滾取消；僵直中按的翻滾會記住，到時間自動翻。
    /// newHit = false：只是延長同一下的鎖（受擊動畫長度），不重新計算可取消的時間。
    /// </summary>
    public void HitStun(float seconds, bool newHit = true)
    {
        if (SwordFootwork) return;
        bool hardStun = IsStunned && !hitStunCancelable;   // 已經在不能取消的僵直裡：照舊
        stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
        playerCombat?.ClearBufferedInput();
        if (hardStun) return;
        if (newHit || !hitStunCancelable) hitStunStartedAt = Time.time;
        hitStunCancelable = true;
    }

    [Header("擊退：嚴禁在地上滑")]
    [Tooltip("被推的時候往上的力道至少要這麼大 (m/s)，才會被打飛到空中（帶著水平的力道飛出去，落地就停住）。\n" +
             "不夠的話就站在原地：水平的推力不算，也不會在地上滑")]
    public float knockbackLiftThreshold = 2.5f;
    bool knockbackAirborne;

    /// <summary>
    /// 給角色一個瞬間的推力（受擊擊退用）。被打只有三種結果：站在原地、被打飛到空中（落地就停住）、倒地（PlayerHealth 自己處理），
    /// 不會腳踩著地面滑出去：
    ///   - 在地上、往上的力道小於 knockbackLiftThreshold → 水平推力不算，連原本的移動也停掉（站在原地）
    ///   - 往上的力道夠大，或本來就在空中 → 照常推出去，落地那一刻水平速度歸零
    /// allowGroundSlide = true：不是受擊、確定要在地上推的特殊情況（例如敵人踩在玩家頭上要滑下來）
    /// </summary>
    public void AddImpulse(Vector3 impulse, bool allowGroundSlide = false)
    {
        if (IsControlImmune) return;
        Vector3 flat = new Vector3(impulse.x, 0f, impulse.z);
        if (!allowGroundSlide && flat.sqrMagnitude > 0.0001f)
        {
            bool grounded = controller != null && controller.isGrounded && verticalVelocity <= 0f;
            if (grounded && impulse.y < knockbackLiftThreshold)
            {
                horizontalVelocity = Vector3.zero;   // 站在原地（被打的那一下也不會往前滑）
                return;
            }
            knockbackAirborne = true;                // 飛出去：落地就停住
        }
        horizontalVelocity += flat;
        if (impulse.y > 0f) verticalVelocity = Mathf.Max(verticalVelocity, impulse.y);
    }

    /// <summary>
    /// 暫時套用額外移動倍率。效果由玩家自己計時，來源物件即使被銷毀也能正常解除。
    /// 多個效果重疊時採用最慢的倍率，且不會覆蓋攻擊使用的 speedMultiplier。
    /// </summary>
    public void ApplyTemporarySpeedMultiplier(float multiplier, float duration)
    {
        if (duration <= 0f || IsControlImmune) return;
        StartCoroutine(TemporarySpeedEffectRoutine(Mathf.Clamp01(multiplier), duration));
    }

    // A source-owned lease can be cancelled without clearing teammates' other buffs.
    public int AddSpeedMultiplierLease(float multiplier)
    {
        if(IsControlImmune)return 0;
        int id=++nextTemporarySpeedEffectId;
        temporarySpeedMultipliers[id]=Mathf.Clamp01(multiplier);
        RecalculateTemporarySpeedMultiplier();return id;
    }
    public void RemoveSpeedMultiplierLease(int id)
    {temporarySpeedMultipliers.Remove(id);RecalculateTemporarySpeedMultiplier();}

    IEnumerator TemporarySpeedEffectRoutine(float multiplier, float duration)
    {
        int id = ++nextTemporarySpeedEffectId;
        int generation = temporarySpeedEffectGeneration;
        temporarySpeedMultipliers[id] = multiplier;
        RecalculateTemporarySpeedMultiplier();

        yield return new WaitForSeconds(duration);

        if (generation != temporarySpeedEffectGeneration) yield break;
        temporarySpeedMultipliers.Remove(id);
        RecalculateTemporarySpeedMultiplier();
    }

    /// <summary>
    /// 暫時加速（multiplier > 1，例如 1.4 = 快 40%）。跟 ApplyTemporarySpeedMultiplier 的減速分開計算、互相相乘，
    /// 好幾個加速重疊時取最快的。翻滾中也可以套用（翻滾結束後才會用到）。
    /// </summary>
    public void ApplyTemporarySpeedBoost(float multiplier, float duration)
    {
        if (duration <= 0f || multiplier <= 1f) return;
        StartCoroutine(TemporarySpeedBoostRoutine(multiplier, duration));
    }

    IEnumerator TemporarySpeedBoostRoutine(float multiplier, float duration)
    {
        int id = ++nextTemporarySpeedEffectId;
        int generation = temporarySpeedEffectGeneration;
        temporarySpeedBoosts[id] = multiplier;
        RecalculateTemporarySpeedMultiplier();

        yield return new WaitForSeconds(duration);

        if (generation != temporarySpeedEffectGeneration) yield break;
        temporarySpeedBoosts.Remove(id);
        RecalculateTemporarySpeedMultiplier();
    }

    void RecalculateTemporarySpeedMultiplier()
    {
        temporarySpeedBoost = 1f;
        foreach (float boost in temporarySpeedBoosts.Values)
            temporarySpeedBoost = Mathf.Max(temporarySpeedBoost, boost);
        temporarySpeedMultiplier = 1f;
        foreach (float multiplier in temporarySpeedMultipliers.Values)
            temporarySpeedMultiplier = Mathf.Min(temporarySpeedMultiplier, multiplier);
    }

    public void ClearTemporarySpeedEffects()
    {
        temporarySpeedEffectGeneration++;
        temporarySpeedMultipliers.Clear();
        temporarySpeedMultiplier = 1f;
        temporarySpeedBoosts.Clear();
        temporarySpeedBoost = 1f;
    }

    void OnEnable() => UnityEngine.SceneManagement.SceneManager.activeSceneChanged += ClearSceneInput;

    void ClearSceneInput(UnityEngine.SceneManagement.Scene previous, UnityEngine.SceneManagement.Scene current)
    {
        dodgeBuffer.Clear();
        lastJumpPressedTime = float.NegativeInfinity;
        playerCombat?.ClearBufferedInput();
    }

    void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= ClearSceneInput;
        dodgeBuffer.Clear();
        DesiredMoveDirection = Vector3.zero;
        AnimationSpeed = 0f;
        EndRoll();
        EndAirDash(false);
        IsScriptedMoving = false;
        ClearTemporarySpeedEffects();
    }

    void EndRoll()
    {
        if (!IsRolling && !rollPending) return;
        bool committed=rollCommitted;rollCommitted=false;
        IsRolling = false;rollPending=false;
        horizontalVelocity = Vector3.zero;
        if(committed)OnRollEnded?.Invoke();
    }

    /// <summary>立刻轉向某個方向（攻擊時面向鏡頭前方）</summary>
    public void FaceDirection(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(direction);
        rotationVelocity = 0f;
    }

    /// <summary>AI 用：給一個世界座標的移動方向（長度 0~1）、要不要衝刺、要不要跳</summary>
    public void SetAIInput(Vector3 worldMove, bool sprint = false, bool jump = false)
    {
        worldMove.y = 0f;
        aiMove = Vector3.ClampMagnitude(worldMove, 1f);
        aiSprint = sprint;
        if (jump) aiJump = true;
    }

    /// <summary>清除所有速度（重生 / 傳送時使用）</summary>
    public void ResetMotion()
    {
        dodgeBuffer.Clear();
        playerCombat?.ClearBufferedInput();
        lastJumpPressedTime = float.NegativeInfinity;
        DesiredMoveDirection = Vector3.zero;
        AnimationSpeed = 0f;
        EndRoll();
        EndAirDash(false);
        IsScriptedMoving = false;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        ballistic = false;
        ClearTemporarySpeedEffects();
    }

    /// <summary>
    /// 只停止目前的水平移動，不影響跳躍、重力或其他暫時速度效果。
    /// 給舉盾等需要立刻站穩、但不該重設整個移動狀態的動作用。
    /// </summary>
    public void StopHorizontalMotion()
    {
        horizontalVelocity = Vector3.zero;
    }

    bool ballistic;
    /// <summary>正在拋物線飛行中（Launch 之後、落地之前）</summary>
    public bool IsBallistic => ballistic;

    /// <summary>
    /// 以指定的速度起跳（拋物線）。飛行中不受移動輸入影響，落地後恢復正常。
    /// 小怪跳過缺口 / 撲向玩家時使用。
    /// </summary>
    public void Launch(Vector3 velocity)
    {
        if (IsControlImmune) return;
        horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        verticalVelocity = velocity.y;
        ballistic = true;
        lastGroundedTime = float.NegativeInfinity;
        lastJumpPressedTime = float.NegativeInfinity;
    }

    /// <summary>
    /// 算出「跳到 target」需要的起跳速度。apex = 拋物線最高點比起跳點高多少 (m)。
    /// </summary>
    public Vector3 LaunchVelocityTo(Vector3 target, float apex)
    {
        float g = -gravity;
        Vector3 flat = target - transform.position;
        float rise = flat.y;               // 落點比起跳點高多少
        flat.y = 0f;
        apex = Mathf.Max(apex, rise + 0.5f, 0.5f);
        float vy = Mathf.Sqrt(2f * g * apex);
        float time = vy / g + Mathf.Sqrt(2f * (apex - rise) / g);
        return flat / Mathf.Max(time, 0.05f) + Vector3.up * vy;
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerCombat = GetComponent<PlayerCombat>();
        playerHealth = GetComponent<PlayerHealth>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    void Update()
    {
        if (!aiControlled)
        {
            if (!playerCombat) playerCombat = GetComponent<PlayerCombat>();
            if (!playerHealth) playerHealth = GetComponent<PlayerHealth>();
        }
        if (!aiControlled && (!inputEnabled || ActionsLocked || GameUI.OverlayOpen || Time.timeScale <= 0f ||
            RangeInputSettings.InputBlocked || playerHealth && playerHealth.IsDead))
        {
            dodgeBuffer.Clear();
            lastJumpPressedTime = float.NegativeInfinity;
            DesiredMoveDirection = Vector3.zero;
            if (Time.timeScale <= 0f || GameUI.OverlayOpen || RangeInputSettings.InputBlocked) return;
        }
        if (controller == null || !controller.enabled) return;
        if (IsScriptedMoving) return; // 技能（幻影分身突進）在控制位置
        float dt = Time.deltaTime;
        Vector3 moveDir;
        Vector3 rollInput = Vector3.zero;   // 翻滾方向：受擊僵直中 moveDir 是 0，翻滾取消時還是要往按的方向翻
        bool sprint, jumpPressed, rollPressed = false;

        if (aiControlled)
        {
            // ---- 1a. AI：直接用世界座標的方向 ----
            bool canAct = inputEnabled;
            moveDir = canAct ? aiMove : Vector3.zero;
            sprint = canAct && aiSprint;
            jumpPressed = canAct && aiJump;
            aiJump = false;
        }
        else
        {
            // ---- 1b. 玩家：以鏡頭方向換算移動方向 ----
            Vector2 input = ReadMoveInput(out sprint, out jumpPressed, out rollPressed);
            Vector3 camForward = Vector3.forward, camRight = Vector3.right;
            if (cameraTransform != null)
            {
                if (!playerCamera) playerCamera = cameraTransform.GetComponent<ThirdPersonCamera>();
                camForward = playerCamera ? playerCamera.PlanarForward : Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                camRight = Vector3.Cross(Vector3.up, camForward);
            }
            moveDir = camForward * input.y + camRight * input.x; // 長度 <= 1
            if (SwordFootwork) { moveDir = Vector3.zero; sprint = jumpPressed = rollPressed = false; }
            rollInput = moveDir;
            if (IsStunned)
            {
                moveDir = Vector3.zero; sprint = false; jumpPressed = false;
                // 一般受擊的小硬直：翻滾鍵記住，可以取消的那一刻自動翻
                if (hitStunCancelable && rollPressed)
                {
                    dodgeBuffer.Queue(Mathf.Max(dodgeBufferSeconds, hitRollCancelAfter - (Time.time - hitStunStartedAt) + dodgeBufferSeconds));
                    rollPressed = false;
                }
                else rollPressed = false;
            }
        }

        // 動作鎖定中（對話、喝藥水）或剛結束對話：這一下空白鍵不算跳躍
        if (ActionsLocked || Time.unscaledTime < suppressJumpUntil) jumpPressed = false;
        if (InputBindings.ActionsSuppressedThisFrame) { jumpPressed = false; rollPressed = false; }
        DesiredMoveDirection = moveDir;
        if (rollPressed) dodgeBuffer.Queue(dodgeBufferSeconds);
        if (dodgeBuffer.Pending && !IsRolling && !rollPending && !IsAirDashing)
        {
            if (!playerCombat) playerCombat = GetComponent<PlayerCombat>();
            if (!playerCombat || playerCombat.CanDodgeCancel)
            {
                if (!TryStartAirDash(moveDir)) TryStartRoll(aiControlled ? moveDir : rollInput);
                if (IsRolling || rollPending || IsAirDashing) dodgeBuffer.Clear();
            }
        }
        if (IsRolling || rollPending)
        {
            UpdateRoll(dt);
            return;
        }
        if (IsAirDashing)
        {
            UpdateAirDash(dt);
            return;
        }

        // 拉弓瞄準中不能衝刺：按著衝刺也是走路，不扣精力
        if (!aiControlled && playerCombat && playerCombat.bowMode && playerCombat.IsAimingBow) sprint = false;

        // 精力：用完就不能衝刺；衝刺中扣、在地上沒衝刺時（走路或站著）回復（小怪沒有精力）
        var playerStamina = aiControlled ? null : Stamina;
        if (playerStamina != null)
        {
            if (!playerStamina.CanSprint) sprint = false;
            bool moving = moveDir.sqrMagnitude > 0.01f;
            playerStamina.Tick(dt, !controller.isGrounded, sprint && moving);
        }
        if (jumpPressed) lastJumpPressedTime = Time.time;
        float lockSpeedFactor = UpdateLockOnMove(moveDir, sprint);

        // ---- 2. 水平速度（有加減速）----
        float targetSpeed = (sprint ? sprintSpeed : walkSpeed) * speedMultiplier * temporarySpeedMultiplier * temporarySpeedBoost
                          * (IsPushing ? pushFactor : 1f) * lockSpeedFactor;
        Vector3 targetVelocity = moveDir * targetSpeed;
        float groundAcceleration = moveDir.sqrMagnitude < .001f ? deceleration : acceleration;
        if (Vector3.Dot(horizontalVelocity, targetVelocity) < 0f) groundAcceleration *= reversalAcceleration;
        float accel = controller.isGrounded ? groundAcceleration : acceleration * airControl;
        if (ballistic)
        {
            // 拋物線飛行中：水平速度不變，落地（或撞到東西停下來）才恢復控制
            // 上升中 verticalVelocity > 0，所以起跳那一幀「還在地上」不會誤判成落地
            // 落地那一刻水平速度歸零：被打飛的人落地就倒在那裡，不會帶著速度在地上滑
            if (controller.isGrounded && verticalVelocity <= 0f) { ballistic = false; horizontalVelocity = Vector3.zero; knockbackAirborne = false; }
        }
        else
        {
            // 被打飛（AddImpulse 帶著往上的力道）落地：停住，不滑
            if (knockbackAirborne && controller.isGrounded && verticalVelocity <= 0f) { horizontalVelocity = Vector3.zero; knockbackAirborne = false; }
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, accel * dt);
        }

        // ---- 3. 角色轉向移動方向 ----
        // 鎖定敵人（沒在衝刺）：站著不動也一直轉向敵人
        if ((moveDir.sqrMagnitude > 0.001f || LockOnStrafing) && !lockRotation && !SwordFootwork)
        {
            Vector3 facing = LockOnStrafing ? lockFacing : moveDir;
            float targetAngle = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle,
                                                ref rotationVelocity, rotationSmoothTime);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        // ---- 4. 跳躍與重力 ----
        if (controller.isGrounded)
        {
            lastGroundedTime = Time.time;
            if (verticalVelocity < 0f) verticalVelocity = -2f; // 輕壓地面，下坡才不會一直判定騰空
        }

        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        bool wantsJump = Time.time - lastJumpPressedTime <= jumpBufferTime;
        if (playerCombat && playerCombat.IsAttacking && !playerCombat.CanDodgeCancel) wantsJump = false;
        // 精力不夠跳：這次按鍵作廢（也不會變成二段跳）
        if (wantsJump && (canJump || doubleJumpEnabled && !aiControlled && !airJumpUsed && !ballistic && !controller.isGrounded)
            && playerStamina != null && !playerStamina.TrySpendJump())
        {
            lastJumpPressedTime = float.NegativeInfinity;
            wantsJump = false;
        }
        if (canJump && wantsJump)
        {
            GetComponent<PlayerCombat>()?.CancelTransientActions();
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastJumpPressedTime = float.NegativeInfinity;
            lastGroundedTime = float.NegativeInfinity; // 防止連跳
        }
        else if (wantsJump && doubleJumpEnabled && !aiControlled && !airJumpUsed && !ballistic && !controller.isGrounded)
        {
            // 二段跳：空中再按一次跳躍（每次離地只能一次）
            verticalVelocity = Mathf.Sqrt(doubleJumpHeight * -2f * gravity);
            lastJumpPressedTime = float.NegativeInfinity;
            airJumpUsed = true;
            CombatVFX.Puff(transform.position + Vector3.down * 0.6f, Vector3.down, new Color(0.9f, 0.85f, 0.7f, 0.6f));
            OnDoubleJump?.Invoke(); // 起跳 / 二段跳的風聲由 PlayerSfx 播
        }
        if (controller.isGrounded && verticalVelocity <= 0f) { airJumpUsed = false; airDashUsed = false; }

        verticalVelocity += gravity * dt;

        // ---- 5. 實際移動 ----
        Vector3 positionBeforeMove = transform.position;
        bool wasGrounded = controller.isGrounded;
        // Step-up is a grounded walking aid, not an airborne landing. At sprint speed it can
        // snap a rising capsule onto an obstacle and prematurely replace Jump with Run.
        float savedStepOffset = controller.stepOffset;
        CollisionFlags flags;
        try
        {
            if (verticalVelocity > 0f || !controller.isGrounded) controller.stepOffset = 0f;
            flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
        }
        finally { controller.stepOffset = savedStepOffset; }

        // 撞到天花板時停止上升
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;

        // 下坡 / 坡度起伏時腳下突然離地：沒有在跳、也不是被打飛的話，直接貼回地面
        if (wasGrounded && !controller.isGrounded && verticalVelocity <= 0f && !ballistic)
            SnapToGround();

        AnimationSpeed = dt > 0f ? Vector3.ProjectOnPlane(transform.position - positionBeforeMove, Vector3.up).magnitude / dt : 0f;
        UpdateFootsteps(dt);
    }

    readonly RaycastHit[] snapHits = new RaycastHit[8];

    /// <summary>往下找地面（groundSnapDistance 以內、坡度不超過 slopeLimit），找到就把角色往下貼過去</summary>
    void SnapToGround()
    {
        float scale = transform.lossyScale.y;
        float radius = controller.radius * scale * 0.9f;
        Vector3 origin = transform.TransformPoint(controller.center);
        // 投射球的底部碰到「角色腳底那一層」時走過的距離
        float toBottom = controller.height * 0.5f * scale - radius;
        int n = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, snapHits, toBottom + groundSnapDistance,
                                           ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 normal = Vector3.up;
        for (int i = 0; i < n; i++)
        {
            var h = snapHits[i];
            if (h.collider == null || h.distance <= 0f || h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < best) { best = h.distance; normal = h.normal; }
        }
        if (best == float.MaxValue || Vector3.Angle(normal, Vector3.up) > controller.slopeLimit + 5f) return;
        float drop = best - toBottom;
        if (drop > 0f) controller.Move(Vector3.down * (drop + controller.skinWidth));
    }

    /// <summary>
    /// CharacterController 移動時撞到東西就會呼叫。
    /// 撞到木桶 / 木箱 / 掉在地上的火把（Knockable）：把它往前頂開、踢飛。
    /// 撞到可以推的岩石、而且是朝著它走：把岩石往前推一小段，並讓自己接下來一小段時間變慢（岩石越重越慢）。
    /// </summary>
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody hitBody = hit.collider.attachedRigidbody;
        if (hitBody == null) return;     // 地板、牆壁沒有 Rigidbody，馬上就跳過了

        // 木桶、木箱、掉在地上的火把：玩家和小怪用走的都能把它頂開 / 踢飛（不然翻倒的木桶會把路堵住）
        if (hitBody.TryGetComponent(out Knockable prop))
        {
            // 重的東西會把推的人拖慢（跟推岩石一樣的機制）
            float slow = prop.Shove(transform.position, horizontalVelocity, hit.normal, sprintSpeed);
            if (slow < 1f)
            {
                pushFactor = slow;
                pushUntil = Time.time + 0.15f;
            }
            return;
        }

        if (hit.normal.y > 0.6f) return; // 踩在上面，不是從旁邊推
        if (aiControlled || !canPushRocks || ballistic) return;
        var rock = ArenaRock.From(hit.collider);
        if (rock == null || !rock.pushable) return;
        if (hit.point.y > rock.transform.position.y + rock.height * 0.6f) return; // 站在石頭的肩膀上，不算推

        Vector3 move = horizontalVelocity;
        float speed = move.magnitude;
        if (speed < 0.2f) return;

        Vector3 toRock = rock.transform.position - transform.position;
        toRock.y = 0f;
        if (toRock.sqrMagnitude < 0.0001f) return;
        toRock.Normalize();
        if (Vector3.Dot(move / speed, toRock) < 0.35f) return; // 只是從旁邊擦過去

        // 岩石每一幀往前挪「比玩家這一幀想走的距離少一點」，玩家下一幀跟上去時一定還頂得到它，
        // 才不會推一下、空一幀、再推一下地卡頓
        float pushSpeed = Mathf.Min(speed, sprintSpeed * rock.pushSpeedFactor);
        if (rock.Push(toRock, pushSpeed * Time.deltaTime * 0.85f, controller))
        {
            pushFactor = rock.pushSpeedFactor;
            pushUntil = Time.time + 0.15f;
        }
    }

    // The skill owns only the horizontal step. Gravity, hurt response and the ordinary
    // roll payment / invulnerability window still belong to the controller.
    internal bool SwordFootwork { get; set; }
    internal bool LockedOutsideSwordArt => actionLocks > (SwordFootwork ? 1 : 0);
    internal Vector3 SwordInput(out bool dodge)
    {
        Vector2 input = ReadMoveInput(out _,out _,out dodge);
        if (!playerCamera && cameraTransform) playerCamera = cameraTransform.GetComponent<ThirdPersonCamera>();
        Vector3 forward = playerCamera ? playerCamera.PlanarForward :
            cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward,Vector3.up).normalized : transform.forward;
        return forward * input.y + Vector3.Cross(Vector3.up,forward) * input.x;
    }
    internal bool RollOutOfSwordArt(Vector3 direction)
    {
        if (!SwordFootwork || actionLocks != 1 || rollPending || IsRolling) return false;
        TryStartRoll(direction, true);
        return rollPending;
    }

    void TryStartRoll(Vector3 requestedDirection, bool cancelSwordArt = false)
    {
        if (playerCombat && !playerCombat.CanDodgeCancel) return;
        if (aiControlled || !isActiveAndEnabled || !inputEnabled ||
            (cancelSwordArt ? LockedOutsideSwordArt : ActionsLocked) || (IsStunned && !CanRollOutOfStun) || ballistic || IsRolling || rollPending ||
            !controller || !controller.enabled || !controller.isGrounded || Time.timeScale<=0 || GameUI.OverlayOpen ||
            (GetComponent<PlayerHealth>()?.IsDead??false) || Time.time < nextRollTime) return;
        // Affordability first; payment is committed only after the controller really moves.
        if (Stamina != null && !Stamina.CanAffordRoll){Stamina.TrySpendRoll();return;}
        // 用翻滾取消一般受擊的小硬直
        if (IsStunned) { stunUntil = Time.time; hitStunCancelable = false; }
        // 只在已公開的收招取消窗口進入閃避。先把攻擊整個取消（歸零攻擊幀、移動速度還原），下面的速度才不會用到攻擊時被壓低的速度
        GetComponent<PlayerCombat>()?.CancelTransientActions();
        requestedDirection.y = 0f;
        bool hasInput = requestedDirection.sqrMagnitude > .001f;
        // 沒按方向：往鏡頭看的方向翻（rollTowardCameraWhenIdle 關掉 = 原本的往角色正面翻）
        Vector3 idleDir = transform.forward;
        if (rollTowardCameraWhenIdle && cameraTransform != null)
        {
            Vector3 camFwd = playerCamera && cancelSwordArt ? playerCamera.PlanarForward :
                Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            if (camFwd.sqrMagnitude > .001f) idleDir = camFwd.normalized;
        }
        rollDirection = hasInput ? requestedDirection.normalized : idleDir;
        FaceDirection(rollDirection);
        // 速度曲線：從原本跑的速度接上去，一開始最快、之後慢慢減速，結束時剛好是走路速度（還按著方向鍵）→ 直接接著跑，不會停一下再起步
        rollEntrySpeed = Mathf.Max(0f, Vector3.Dot(horizontalVelocity, rollDirection));
        rollExitSpeedNow = walkSpeed * speedMultiplier * (hasInput ? rollExitSpeed : 0f); // 沒按方向鍵：滾完慢慢停下來
        rollPeak = SolveRollPeak();
        rollProgress = 0f;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = -2f;
        ballistic = false;
        GetComponent<PlayerCombat>()?.CancelTransientActions();
        rollStartedAt = Time.time;
        rollElapsed = 0f;
        rollRequestedTravel = 0f;
        rollCommitted=false;rollTravel=0;
        rollPending = true;
    }

    // ---------------- 空中側閃斬 ----------------

    /// <summary>空中按翻滾：開始側閃。不在空中（交給翻滾）或不能用時回傳 false</summary>
    bool TryStartAirDash(Vector3 requestedDirection)
    {
        if (!airDashEnabled || aiControlled || IsAirDashing || IsRolling || rollPending || !controller || !controller.enabled
            || controller.isGrounded || Time.time - lastGroundedTime <= coyoteTime && verticalVelocity <= 0f) return false;
        // 在空中但現在不能用（用過了、被打、對話中…）：這次按鍵作廢，也不要變成翻滾
        if (airDashUsed || !isActiveAndEnabled || !inputEnabled || ActionsLocked || IsStunned || ballistic || Time.timeScale <= 0
            || GameUI.OverlayOpen || (GetComponent<PlayerHealth>()?.IsDead ?? false)) return true;
        if (Stamina != null && !Stamina.TrySpendRoll()) return true; // 精力不夠（精力條會提示）
        requestedDirection.y = 0f;
        AirDashDirection = requestedDirection.sqrMagnitude > .001f ? requestedDirection.normalized : transform.forward;
        GetComponent<PlayerCombat>()?.CancelTransientActions();
        airDashUsed = true;
        IsAirDashing = true;
        airDashStartedAt = Time.time;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;

        CombatVFX.Puff(transform.position, -AirDashDirection, new Color(.85f, .9f, 1f, .55f));
        GameAudio.Play("SFX/Magic/dash_burst", transform.position, .7f, 1.1f, .05f, .3f);
        OnAirDashStarted?.Invoke();
        return true;
    }

    void UpdateAirDash(float dt)
    {
        if (dt <= 0f) return;
        if (!inputEnabled || ActionsLocked || IsStunned) { EndAirDash(false); return; }
        float u = Mathf.Clamp01((Time.time - airDashStartedAt) / Mathf.Max(.01f, airDashDuration));
        // 一開始最快、慢慢收（cos 曲線，整段積分剛好等於 airDashDistance）；不受重力
        float speed = airDashDistance / Mathf.Max(.01f, airDashDuration) * (Mathf.PI * .5f) * Mathf.Cos(u * Mathf.PI * .5f);
        float savedStepOffset = controller.stepOffset;
        try { controller.stepOffset = 0f; controller.Move(AirDashDirection * speed * dt); }
        finally { controller.stepOffset = savedStepOffset; }
        if (u >= 1f || controller.isGrounded) EndAirDash(true);
    }

    void EndAirDash(bool finished)
    {
        if (!IsAirDashing) return;
        IsAirDashing = false;
        LastAirDashEndTime = Time.time;
        // 留一點往前的慣性，再往上輕輕一推（在空中多停一下）
        horizontalVelocity = AirDashDirection * Mathf.Min(walkSpeed, airDashDistance / Mathf.Max(.01f, airDashDuration)) * .35f;
        if (finished && controller != null && !controller.isGrounded) verticalVelocity = airDashEndLift;
        OnAirDashEnded?.Invoke();
    }

    void UpdateRoll(float dt)
    {
        if (dt <= 0f || !IsRolling && !rollPending) return;
        if(!inputEnabled || ActionsLocked || IsStunned){EndRoll();return;}
        rollElapsed = Mathf.Min(rollDuration, rollElapsed + dt);
        float u = Mathf.Clamp01(rollElapsed / Mathf.Max(.01f, rollDuration));
        float sample = u * (rollDistanceSamples.Length - 1);
        int lower = Mathf.Min(rollDistanceSamples.Length - 2, Mathf.FloorToInt(sample));
        float wanted = Mathf.Lerp(rollDistanceSamples[lower], rollDistanceSamples[lower + 1], sample - lower);
        float travel = Mathf.Max(0f, wanted - rollRequestedTravel);
        rollRequestedTravel = wanted;
        Vector3 before=transform.position;
        controller.Move(rollDirection * travel + Vector3.down * (2f * dt));
        rollProgress += Mathf.Max(0f, Vector3.Dot(transform.position - before, rollDirection));
        if(!rollCommitted)
        {
            rollTravel+=Mathf.Max(0,Vector3.Dot(transform.position-before,rollDirection));
            if(rollTravel>=Mathf.Clamp(rollDistance*.01f,.005f,.05f))
            {
                if(Stamina!=null && !Stamina.TrySpendRoll()){EndRoll();return;}
                rollCommitted=true;rollPending=false;IsRolling=true;nextRollTime=rollStartedAt+rollDuration+rollCooldown;
                if(!aiControlled)
                {
                    // A committed roll owns the pose. Recover a driver left disabled by an interrupted move.
                    if(playerHealth && TryGetComponent<PlayerVisualAnimator>(out var visual) && !visual.enabled)
                        visual.enabled=true;
                    GameAudio.Play("SFX/RPG/cloth"+Random.Range(1,5),transform.position,.6f,Random.Range(.9f,1.05f),0f,.3f);
                    GameAudio.Play("SFX/Gen/jump_whoosh_"+Random.Range(1,3),transform.position,.35f,.75f,.05f,.3f);
                }
                OnRollStarted?.Invoke();
            }
            else if(u>.08f){EndRoll();return;}
        }
        if (u < 1f) return;
        EndRoll();
        horizontalVelocity = DesiredMoveDirection.sqrMagnitude > .001f ? DesiredMoveDirection.normalized * rollExitSpeedNow : Vector3.zero; // 滾完直接接著跑
    }

    /// <summary>翻滾速度（u = 0～1）：前 14% 從進場速度加速上去，之後一路減速到結束速度</summary>
    float RollSpeed(float u, float peak)
    {
        float burst = rollExitSpeedNow + (peak - rollExitSpeedNow) * Mathf.Pow(1f - u, 1.2f);
        return Mathf.Lerp(rollEntrySpeed, burst, Mathf.SmoothStep(0f, 1f, u / .14f));
    }

    /// <summary>算出最高速度，讓整段翻滾剛好前進 rollDistance</summary>
    float SolveRollPeak()
    {
        const int n = 48;
        float a = 0f, b = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = (i + .5f) / n;
            a += RollSpeed(u, 0f);
            b += RollSpeed(u, 1f);
        }
        a /= n; b = b / n - a;
        float target = rollDistance / Mathf.Max(.01f, rollDuration);
        float peak = Mathf.Max(rollExitSpeedNow, b > 1e-4f ? (target - a) / b : target);
        rollDistanceSamples[0] = 0f;
        for (int i = 1; i <= n; i++)
            rollDistanceSamples[i] = rollDistanceSamples[i - 1] + RollSpeed((i - .5f) / n, peak);
        float sum = Mathf.Max(.001f, rollDistanceSamples[n]);
        for (int i = 1; i <= n; i++) rollDistanceSamples[i] *= rollDistance / sum;
        return peak;
    }

    Vector2 ReadMoveInput(out bool sprint, out bool jumpPressed, out bool rollPressed)
    {
        sprint = false;
        jumpPressed = false;
        rollPressed = false;
        if (!inputEnabled || (RangeInputSettings.IsRange(this) && RangeInputSettings.InputBlocked)) return Vector2.zero;

        Vector2 input = Vector2.zero;
        var kb = Keyboard.current;
        if (kb != null && InputBindings.KeyboardEnabled)
        {
            if (kb.wKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;

            if (RangeInputSettings.IsRange(this))
            {
                // 靶場有自己的 K 改鍵面板
                sprint = kb[RangeInputSettings.Binding(this,RangeInputSettings.Action.Sprint)].isPressed;
                jumpPressed = kb[RangeInputSettings.Binding(this,RangeInputSettings.Action.Jump)].wasPressedThisFrame;
                rollPressed = kb[RangeInputSettings.Binding(this,RangeInputSettings.Action.Roll)].wasPressedThisFrame;
            }
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        else
        {
            input.x = Input.GetAxisRaw("Horizontal");
            input.y = Input.GetAxisRaw("Vertical");
            sprint = Input.GetKey(KeyCode.LeftShift);
            jumpPressed = Input.GetKeyDown(KeyCode.Space);
            rollPressed = Input.GetKeyDown(RangeInputSettings.IsRange(this) ? KeyCode.C : KeyCode.V);
        }
#endif
        // 暫停選單「設定」裡的按鍵（鍵盤 + 手把）；手把左搖桿移動（推一半 = 走慢一點）
        bool rangeKeys = RangeInputSettings.IsRange(this);
        sprint |= rangeKeys ? InputBindings.PadHeld(GameAction.Sprint) : InputBindings.Held(GameAction.Sprint);
        jumpPressed |= rangeKeys ? InputBindings.PadPressed(GameAction.Jump) : InputBindings.Pressed(GameAction.Jump);
        rollPressed |= rangeKeys ? InputBindings.PadPressed(GameAction.Roll) : InputBindings.Pressed(GameAction.Roll);
        Vector2 stick = PadInput.Move;
        if (stick.sqrMagnitude > input.sqrMagnitude) input = stick;
        return Vector2.ClampMagnitude(input, 1f); // 斜走不會比較快
    }
}
