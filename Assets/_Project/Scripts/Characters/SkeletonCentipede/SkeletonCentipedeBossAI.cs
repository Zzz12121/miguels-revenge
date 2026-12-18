using System.Collections;
using UnityEngine;

/// <summary>
/// 百足駭骨自己的 Boss AI（不依賴石像 Boss 的 BossController）。
///
/// 戰鬥流程：玩家進到競技場 → 吼叫開場、顯示血條、播 Boss 音樂 → 追擊並依距離選招：
///   近距離：右鐮橫掃 Slash / 四連斬 SweepCombo / 撲咬 Bite；玩家繞到側後方 → 甩尾 TailWhip（可以跳過）
///   中距離：衝刺 Dash（蓄力後直線衝過去，收尾雙鐮上撈）
///   遠距離：遠程能量彈 Ranged
///   技能：殘影圍殺（SkeletonCentipedeEncircleSkill）、蝠群襲擊（SkeletonCentipedeBatSwarmSkill），
///         蝠群護體（SkeletonCentipedeBatGuardSkill）由血量門檻自動發動，AI 會等它結束。
///   血量低於 phase2Threshold → 吼叫進入二階段：移動更快、冷卻更短。
///   血量低於 phase3Threshold → 三階段：吼叫召喚兩隻分身（血量、攻擊較低），本體退到離玩家最遠的那側休息；
///         兩隻分身都被打倒後本體回到戰場。OnPhase3Started / OnFightReset / OnDefeated 給天色等演出用。
/// 傷害判定時機用動畫事件（driver.AttackImpact），全部走 PlayerHealth.TakeDamage（翻滾無敵 / 格擋照常有效）。
/// 玩家死亡重生 → Boss 回到起點、補滿血，玩家回到場內後重新開打。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SkeletonCentipedeAnimationDriver))]
[RequireComponent(typeof(BossHealth))]
public class SkeletonCentipedeBossAI : MonoBehaviour
{
    [Header("競技場")]
    [Tooltip("競技場中心（通常是 ArenaFloor 的位置）")]
    public Vector3 arenaCenter;
    [Tooltip("競技場半徑，Boss 不會走出（半徑 - edgeMargin）")]
    public float arenaRadius = 36f;
    public float edgeMargin = 5f;
    [Tooltip("玩家進入（半徑 + 這個值）以內就開打")]
    public float aggroPadding = 0f;
    public float startDelay = 1.5f;

    [Header("移動")]
    public float moveSpeed = 6f;
    public float turnSpeed = 140f;
    [Tooltip("和玩家保持的最近距離（從 Boss 中心算）")]
    public float stopDistance = 5f;
    public Vector2 chaseTimeRange = new Vector2(1.2f, 2.6f);
    public Vector2 recoverTimeRange = new Vector2(0.25f, 0.7f);

    [Header("近戰")]
    public float meleeRange = 8f;
    public float slashDamage = 18f;
    public float slashRange = 8f;
    public float slashHalfAngle = 70f;
    public float sweepDamage = 12f;
    public float sweepFinisherDamage = 26f;
    public float sweepCooldown = 7f;
    [Tooltip("四連斬：玩家離 Boss 超過這個距離，就邊揮邊往前追到這個距離（讓每一下都砍得到）")]
    public float sweepReach = 5.5f;
    public float sweepLungeSpeed = 11f;
    [Tooltip("四連斬前三下的擊退（很輕，玩家才不會被推出範圍）；第四下重砍用 meleeKnockback")]
    public float sweepLightKnockback = 1.5f;
    public float biteDamage = 22f;
    public float biteRange = 7.5f;
    public float tailDamage = 20f;
    public float tailRadius = 9f;
    [Tooltip("甩尾時玩家腳底離地超過這個高度就算跳過")]
    public float tailJumpFeetClearance = 0.6f;
    public float tailCooldown = 5f;
    public float meleeKnockback = 9f;

    [Header("衝刺")]
    public float dashMinDistance = 9f;
    public float dashMaxDistance = 26f;
    public float dashSpeed = 24f;
    public float dashDamage = 24f;
    public float dashContactRadius = 3.5f;
    public float dashCooldown = 6f;
    [Tooltip("衝刺前眼睛先亮強烈紅光幾秒（前搖，提示玩家準備翻滾閃開）")]
    public float dashEyeTell = 0.2f;

    [Header("遠程")]
    public float rangedMinDistance = 10f;
    [Tooltip("超過這個距離不用遠程（能量彈射程 45m）")]
    public float rangedMaxDistance = 40f;
    [Tooltip("發射時預判玩家位置的比例（0 = 不預判、1 = 完整預判飛行時間內的移動）")]
    [Range(0f, 1f)] public float rangedLead = 0.8f;
    [Tooltip("能量彈飛行中，落點每秒最多往玩家修正幾公尺（0 = 不追蹤）")]
    public float rangedHomingRate = 7f;
    [Tooltip("三顆能量彈依序射出的間隔（要大於玩家受傷無敵時間 0.1 秒，每一顆才都打得到）")]
    public float rangedLaunchInterval = 0.15f;
    [Tooltip("能量彈命中的擊退（輕，玩家才不會被第一顆推出後面幾顆的落點）")]
    public float rangedKnockback = 2f;
    public float rangedDamage = 14f;
    public float rangedSplashRadius = 2.5f;
    public float rangedCooldown = 4.5f;

    [Header("技能冷卻（秒）")]
    public float encircleCooldown = 16f;
    public float encircleMinDistance = 7f;
    public float batSwarmCooldown = 20f;
    public float firstSkillDelay = 8f;

    [Header("二階段")]
    [Range(0f, 1f)] public float phase2Threshold = 0.5f;
    public float phase2SpeedMultiplier = 1.25f;
    public float phase2CooldownMultiplier = 0.7f;

    [Header("三階段：分身")]
    [Range(0f, 1f)] public float phase3Threshold = 0.2f;
    [Tooltip("分身數量")]
    public int cloneCount = 2;
    [Tooltip("分身血量 = 本體最大血量 × 這個比例")]
    [Range(0.01f, 1f)] public float cloneHealthFraction = 0.12f;
    [Tooltip("分身所有攻擊的傷害倍率")]
    [Range(0.05f, 1f)] public float cloneDamageMultiplier = 0.5f;
    [Tooltip("分身的體型（相對本體）")]
    public float cloneScale = 0.85f;
    [Tooltip("分身出現在本體左右多遠")]
    public float cloneSpawnOffset = 8f;
    [Tooltip("分身還活著時本體無敵（躲在後方休息）")]
    public bool restInvulnerable = true;
    [Tooltip("本體休息時移動到的位置和目前位置差超過這個距離才重新移動（避免一直抖動）")]
    public float restRepositionDistance = 4f;
    public float cloneSpawnEffectScale = 3f;

    [Header("音樂")]
    public AudioClip bossMusic;
    public float musicVolume = 0.5f;

    // 動畫片段長度（秒），和 Animations/SkeletonCentipede 的片段一致
    const float SlashLen = 1.4f, SweepLen = 3f, BiteLen = 1.27f, TailLen = 1.8f, DashLen = 2f, RangedLen = 1.6f, RoarLen = 2.2f;

    public bool FightActive { get; private set; }
    public string CurrentAction { get; private set; } = "沉睡";
    public event System.Action OnFightStarted;
    public event System.Action OnDefeated;
    /// <summary>三階段開始（天色轉暗紅、召喚分身）</summary>
    public event System.Action OnPhase3Started;
    /// <summary>玩家重生、戰鬥重來</summary>
    public event System.Action OnFightReset;

    public bool IsClone => isClone;
    public bool IsDead => dead;
    public bool InPhase3 => phase3;

    SkeletonCentipedeAnimationDriver driver;
    BossHealth health;
    SkeletonCentipedeEncircleSkill encircle;
    SkeletonCentipedeBatSwarmSkill batSwarm;
    SkeletonCentipedeEyeGlow eyeGlow;
    SkeletonCentipedeBatGuardSkill batGuard;
    SkeletonCentipedeRangedVfx rangedVfx;
    PlayerHealth player;

    Vector3 homePos;
    Quaternion homeRot;
    float homeY;
    /// <summary>軸心離地形表面多高（開場位置量的）。移動時用「這個位置的地形高度 + 它」當高度，爬坡不會鑽進地底</summary>
    float groundOffset;
    /// <summary>身體在自己座標裡往前 / 往後伸多長（開場時從模型量的）：頭和尾巴伸到坡上時整隻抬高，不會埋進去</summary>
    float bodyFront, bodyBack;
    bool dead, phase2, dashing, dashHit;
    bool phase3, phase3Pending, isClone;
    float damageMultiplier = 1f;
    System.Collections.Generic.List<SkeletonCentipedeBossAI> clones = new System.Collections.Generic.List<SkeletonCentipedeBossAI>();
    Vector3 dashDir;
    float inArenaTimer;
    float nextSweep, nextTail, nextDash, nextRanged, nextEncircle, nextBatSwarm;
    Coroutine brain;
    Vector3 playerVelocity, lastPlayerPos;
    CharacterController playerController;
    float rangedProjectileSpeed = 22f;

    float Speed => moveSpeed * (phase2 ? phase2SpeedMultiplier : 1f);
    float Cd(float seconds) => seconds * (phase2 ? phase2CooldownMultiplier : 1f);
    // ===== 被玩家大招打中：僵持（SkillStun） =====
    float stunUntil = float.NegativeInfinity;
    bool inPhaseChange;
    Coroutine stunRoutine;
    /// <summary>正在僵持：不能動、不能出招 / 放技能，攻擊判定也不算</summary>
    public bool Stunned => Time.time < stunUntil && !dead;
    /// <summary>任何一隻百足駭骨（本體或分身）正在僵持：這段時間蝙蝠也不能攻擊</summary>
    public static bool AnyStunned => stunnedCount > 0;
    static int stunnedCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStunStatics() => stunnedCount = 0;

    /// <summary>
    /// 被玩家的大招（虛空連斬、技能 2~4）打中：僵持 seconds 秒，不能移動、出招、放技能（殘影圍殺中斷），蝙蝠也不攻擊。
    /// 連續打中會一直延長到最後一下之後 seconds 秒。換階段（二、三階段的吼叫 / 召喚分身）時不會被打斷。
    /// </summary>
    public void SkillStun(float seconds)
    {
        if (dead || !FightActive || inPhaseChange || seconds <= 0f || health.Untouchable) return;   // 繞圈中打不到，也不會被打斷
        stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
        if (stunRoutine == null) stunRoutine = StartCoroutine(StunRoutine());
    }

    IEnumerator StunRoutine()
    {
        stunCounted = true;
        stunnedCount++;
        if (brain != null) { StopCoroutine(brain); brain = null; }
        if (encircle != null && encircle.IsRunning) encircle.Stop();
        dashing = false;
        CurrentAction = "僵持";
        driver.SetMoveSpeed(0f);
        driver.PlayHit();
        driver.Animator.speed = 0.55f;   // 受擊動作放慢，看起來是被打到動彈不得
        while (Stunned && FightActive) yield return null;
        stunRoutine = null;
        ClearStun();
        // 僵持正常結束或中途被停用，都由 Update 在能行動時接回同一條攻擊流程。
    }

    /// <summary>解除僵持（結束、死亡、玩家倒下、重置時都會呼叫；StopAllCoroutines 不會跑 finally，所以要另外清）</summary>
    void ClearStun()
    {
        if (stunRoutine != null) { StopCoroutine(stunRoutine); stunRoutine = null; }
        stunUntil = float.NegativeInfinity;
        if (stunCounted) { stunCounted = false; stunnedCount = Mathf.Max(0, stunnedCount - 1); }
        if (driver != null && driver.Animator != null) driver.Animator.speed = 1f;
    }
    bool stunCounted;

    bool SkillBusy => (encircle != null && encircle.IsRunning) || (batSwarm != null && batSwarm.IsRunning) || (batGuard != null && batGuard.IsRunning);
    bool PlayerAlive => player != null && !player.IsDead;

    void Awake()
    {
        driver = GetComponent<SkeletonCentipedeAnimationDriver>();
        health = GetComponent<BossHealth>();
        encircle = GetComponent<SkeletonCentipedeEncircleSkill>();
        batSwarm = GetComponent<SkeletonCentipedeBatSwarmSkill>();
        batGuard = GetComponent<SkeletonCentipedeBatGuardSkill>();
        rangedVfx = GetComponent<SkeletonCentipedeRangedVfx>();
        homePos = transform.position;
        homeRot = transform.rotation;
        homeY = homePos.y;
        groundOffset = TerrainY(homePos, out float g) ? homeY - g : 0f;
        MeasureBody();
        // 死亡事件在 Awake 就訂閱、不跟著 OnEnable / OnDisable：
        // 被玩家大招挑起來時這個元件會被暫時關掉，如果在空中被打死，大招結束後「死掉的敵人」不會再被打開，
        // 用 OnEnable 訂閱就永遠收不到死亡 → 本體死了分身不會跟著倒、分身死了也不會沉下去。
        health.OnDied += OnBossDied;
        if (GetComponent<SkeletonCentipedeNoStand>() == null) gameObject.AddComponent<SkeletonCentipedeNoStand>();   // 玩家不能站在身上
        if (GetComponent<SkeletonCentipedeSeeThrough>() == null) gameObject.AddComponent<SkeletonCentipedeSeeThrough>();   // 擋住玩家時變淡、可透視
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= OnBossDied;
        UnbindPlayer();
    }

    void MeasureBody()
    {
        bodyFront = bodyBack = 0f;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
            Bounds b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float z = transform.InverseTransformPoint(corner).z;
                bodyFront = Mathf.Max(bodyFront, z);
                bodyBack = Mathf.Min(bodyBack, z);
            }
        }
        // 只算到 8 成：模型最尖端（鐮刀、尾巴尖）擦到草地沒關係，不要為了一點點就整隻浮起來
        bodyFront *= 0.8f;
        bodyBack *= 0.8f;
    }

    void OnEnable()
    {
        // 重載腳本會遺失委派，普通挑飛則只會暫停元件。兩種情況都只訂閱一次。
        health.OnDied -= OnBossDied;
        health.OnDied += OnBossDied;
        if (player) BindPlayer();
        driver.AttackImpact += OnAttackImpact;
        driver.DashStart += OnDashStart;
        driver.DashEnd += OnDashEnd;
        health.OnDamaged += OnBossDamaged;
        if (rangedVfx != null) rangedVfx.ProjectileHit += OnProjectileHit;
        // 被大招挑起來時這個元件會暫時關掉，關著的時候被打死就收不到 OnDied：重新開啟時補走死亡流程
        if (health.IsDead && !dead && FightActive) OnBossDied();
    }

    void OnDisable()
    {
        driver.AttackImpact -= OnAttackImpact;
        driver.DashStart -= OnDashStart;
        driver.DashEnd -= OnDashEnd;
        health.OnDamaged -= OnBossDamaged;
        if (rangedVfx != null) rangedVfx.ProjectileHit -= OnProjectileHit;
        ClearStun();
        // 暫時關閉 AI 不會停止 Unity 的協程，停用整隻角色才會。
        if (!gameObject.activeInHierarchy)
        {
            brain = null;
            UnbindPlayer();
        }
    }

    void UnbindPlayer()
    {
        if (!player) return;
        player.OnDied -= OnPlayerDied;
        player.OnRespawned -= OnPlayerRespawned;
    }

    void BindPlayer()
    {
        UnbindPlayer();
        if (!player) player = PlayerHealth.Find();
        if (player != null)
        {
            player.OnDied += OnPlayerDied;
            player.OnRespawned += OnPlayerRespawned;
        }
        if (rangedVfx != null)
        {
            rangedProjectileSpeed = rangedVfx.projectileSpeed;
            rangedVfx.homingTarget = player != null ? player.transform : null;
            rangedVfx.homingRate = rangedHomingRate;
            rangedVfx.launchInterval = rangedLaunchInterval;
            // 玩家的軸心在膠囊中間（不是腳底），追蹤要對準身體中心
            if (player != null) rangedVfx.homingOffset = PlayerBodyCenter() - player.transform.position;
        }
        if (player != null) lastPlayerPos = player.transform.position;
    }

    void Start()
    {
        BindPlayer();
        driver.SetMoveSpeed(0f);
    }

    void Update()
    {
        if (dead) return;
        if (!player) BindPlayer();
        TrackPlayerVelocity();

        if (!FightActive)
        {
            // 玩家在場內待滿 startDelay 秒就開打
            if (PlayerAlive && FlatDistance(player.transform.position, arenaCenter) <= arenaRadius + aggroPadding)
            {
                inArenaTimer += Time.deltaTime;
                if (inArenaTimer >= startDelay) BeginFight();
            }
            else inArenaTimer = 0f;
            return;
        }

        if (Stunned || stunRoutine != null) return;

        // 開戰旗標可能比攻擊協程活得久（僵持期間被挑飛、停用或重載腳本）。
        // 直接從目前血量、階段與冷卻繼續，不再吼叫或重複觸發開戰事件。
        if (brain == null && PlayerAlive && Time.deltaTime > 0f && !SkillBusy)
        {
            dashing = false;
            brain = StartCoroutine(Brain(false));
        }

        if (dashing)
        {
            Vector3 p = transform.position + dashDir * dashSpeed * Time.deltaTime;
            p = ClampToArena(p);
            p.y = Mathf.Max(p.y, RestY(p));   // 衝刺上坡：貼著地面，不鑽進去
            transform.position = p;
            if (!dashHit && PlayerAlive && FlatDistance(player.transform.position, transform.position) < dashContactRadius)
            {
                dashHit = true;
                Hurt(dashDamage * 0.6f, dashDir, "被百足駭骨撞飛");
            }
        }
        else if (!SkillBusy)
        {
            // 貼著地形走：比地面低（爬坡）→ 直接拉上來；比地面高（技能跳起來、下坡）→ 往下落
            var pos = transform.position;
            float want = RestY(pos);
            if (pos.y < want) transform.position = new Vector3(pos.x, want, pos.z);
            else if (pos.y - want > 0.001f) transform.position = new Vector3(pos.x, Mathf.MoveTowards(pos.y, want, 20f * Time.deltaTime), pos.z);
        }
    }

    // ===================== 戰鬥流程 =====================

    public void BeginFight()
    {
        if (FightActive || dead) return;
        FightActive = true;
        float t = Time.time;
        nextEncircle = nextBatSwarm = t + firstSkillDelay;
        nextSweep = nextTail = nextDash = nextRanged = t;
        if (!isClone)
        {
            health.ShowBar = true;
            GameAudio.PlayBattleMusic(GameAudio.Pick(bossMusic, "Music/boss_fight_music"), musicVolume, 1.5f);
            OnFightStarted?.Invoke();
        }
        brain = StartCoroutine(Brain(true));
    }

    IEnumerator Brain(bool opening)
    {
        if (!opening && inPhaseChange)
        {
            // 換階段中斷時，還有分身就等分身倒下，否則解除過場無敵。
            if (phase3 && !isClone && AnyCloneAlive()) yield return RestBehindClones();
            health.Invulnerable = false;
            inPhaseChange = false;
        }
        if (opening && !isClone)
        {
            CurrentAction = "開場吼叫";
            yield return FacePlayer(0.6f);
            driver.PlayRoar();
            ThirdPersonCamera.ShakeMain(0.25f, 1f);
            yield return Wait(RoarLen);
        }

        while (FightActive && !dead)
        {
            if (!PlayerAlive || SkillBusy)
            {
                driver.SetMoveSpeed(0f);
                CurrentAction = SkillBusy ? "技能中" : "等待";
                yield return null;
                continue;
            }

            if (phase3Pending && !phase3)
            {
                inPhaseChange = true;
                yield return EnterPhase3();
                inPhaseChange = false;
                continue;
            }

            if (!isClone && !phase2 && health.Health <= health.maxHealth * phase2Threshold)
            {
                inPhaseChange = true;
                yield return EnterPhase2();
                inPhaseChange = false;
                continue;
            }

            yield return ChooseAndAct();
            if (!SkillBusy) yield return Wait(Random.Range(recoverTimeRange.x, recoverTimeRange.y) * (phase2 ? 0.7f : 1f));
        }
    }

    IEnumerator ChooseAndAct()
    {
        float t = Time.time;
        float dist = FlatDistance(player.transform.position, transform.position);
        float angle = SignedAngleToPlayer();

        // 技能
        if (encircle != null && t >= nextEncircle && dist >= encircleMinDistance && Random.value < 0.45f)
        {
            nextEncircle = t + Cd(encircleCooldown);
            CurrentAction = "殘影圍殺";
            if (encircle.TryStart()) { yield return WaitWhileSkill(); yield break; }
        }
        if (batSwarm != null && t >= nextBatSwarm && Random.value < 0.35f)
        {
            nextBatSwarm = t + Cd(batSwarmCooldown);
            CurrentAction = "蝠群襲擊";
            yield return FacePlayer(0.5f);
            if (batSwarm.TryStart()) { yield return WaitWhileSkill(); yield break; }
        }

        // 近距離
        if (dist <= meleeRange)
        {
            if (Mathf.Abs(angle) > 95f && t >= nextTail)
            {
                nextTail = t + Cd(tailCooldown);
                CurrentAction = "甩尾";
                driver.PlayTailWhip(angle > 0f ? SkeletonCentipedeAnimationDriver.TailWhipSide.Right : SkeletonCentipedeAnimationDriver.TailWhipSide.Left);
                yield return Wait(TailLen);
                yield break;
            }

            yield return FacePlayer(0.45f);
            float roll = Random.value;
            if (t >= nextSweep && roll < 0.35f)
            {
                nextSweep = t + Cd(sweepCooldown);
                CurrentAction = "四連斬";
                driver.PlaySweepCombo();
                yield return SweepComboAdvance();
            }
            else if (roll < 0.7f)
            {
                CurrentAction = "鐮刀橫掃";
                driver.PlaySlash();
                yield return TrackWhile(SlashLen, 0.4f, 1f);
            }
            else
            {
                CurrentAction = "撲咬";
                driver.PlayBite();
                yield return TrackWhile(BiteLen, 0.4f, 1f);
            }
            yield break;
        }

        // 中距離：衝刺
        if (dist >= dashMinDistance && dist <= dashMaxDistance && t >= nextDash && Random.value < 0.55f)
        {
            nextDash = t + Cd(dashCooldown);
            CurrentAction = "衝刺";
            yield return FacePlayer(0.5f);
            // 前搖：眼睛亮起強烈紅光 dashEyeTell 秒，之後才開始衝刺動作
            if (dashEyeTell > 0f && !dead)
            {
                if (eyeGlow == null) eyeGlow = GetComponent<SkeletonCentipedeEyeGlow>();
                if (eyeGlow == null) eyeGlow = gameObject.AddComponent<SkeletonCentipedeEyeGlow>();
                eyeGlow.Flash(dashEyeTell);
                yield return Wait(dashEyeTell);
                if (dead) yield break;
            }
            driver.PlayDash();
            yield return TrackWhile(DashLen, 0.45f, 1f); // 蓄力時繼續瞄準，DashStart 之後鎖定方向
            yield break;
        }

        // 遠距離：能量彈
        if (dist >= rangedMinDistance && dist <= rangedMaxDistance && t >= nextRanged && Random.value < 0.6f)
        {
            nextRanged = t + Cd(rangedCooldown);
            CurrentAction = "遠程能量彈";
            yield return FacePlayer(0.5f);
            driver.PlayRanged(PredictedAimPoint());
            float start = Time.time;
            while (Time.time - start < RangedLen && !dead)
            {
                // 發射（AttackImpact "Ranged"）之前每一幀都更新預判的瞄準點
                if (PlayerAlive) driver.RangedTargetPoint = PredictedAimPoint();
                if (Time.time - start < 0.75f) TurnTowardsPlayer(1.2f);
                yield return null;
            }
            yield break;
        }

        yield return Chase(Random.Range(chaseTimeRange.x, chaseTimeRange.y));
    }

    IEnumerator EnterPhase2()
    {
        phase2 = true;
        CurrentAction = "二階段";
        driver.SetMoveSpeed(0f);
        health.Invulnerable = true;
        yield return FacePlayer(0.5f);
        driver.PlayRoar();
        ThirdPersonCamera.ShakeMain(0.4f, 1.4f);
        yield return Wait(RoarLen);
        health.Invulnerable = false;
        nextEncircle = Mathf.Min(nextEncircle, Time.time + 2f);
    }

    // ===================== 三階段：分身＋本體退後休息 =====================

    void OnBossDamaged(float amount)
    {
        // 記下來就好，等目前的動作 / 技能（例如蝠群護體回血）結束後 Brain 再處理，回血回到門檻以上也照樣發動
        if (!isClone && !phase3 && !dead && health.Health <= health.maxHealth * phase3Threshold) phase3Pending = true;
    }

    IEnumerator EnterPhase3()
    {
        phase3 = true;
        phase3Pending = false;
        phase2 = true;
        CurrentAction = "三階段：召喚分身";
        driver.SetMoveSpeed(0f);
        health.Invulnerable = true;
        OnPhase3Started?.Invoke();

        yield return FacePlayer(0.5f);
        driver.PlayRoar();
        ThirdPersonCamera.ShakeMain(0.5f, 1.6f);
        yield return Wait(0.55f); // 吼叫動畫裡張嘴的那一格
        SpawnClones();
        yield return Wait(RoarLen - 0.55f);

        health.Invulnerable = restInvulnerable;
        yield return RestBehindClones();
        health.Invulnerable = false;
        if (dead) yield break;

        // 分身全滅：本體回到戰場
        CurrentAction = "三階段：回到戰場";
        yield return FacePlayer(0.6f);
        driver.PlayRoar();
        ThirdPersonCamera.ShakeMain(0.35f, 1f);
        yield return Wait(RoarLen);
        nextEncircle = Mathf.Min(nextEncircle, Time.time + 1.5f);
    }

    void SpawnClones()
    {
        clones.Clear();
        for (int i = 0; i < cloneCount; i++)
        {
            float side = cloneCount == 1 ? 1f : Mathf.Lerp(-1f, 1f, i / (float)(cloneCount - 1));
            Vector3 pos = ClampToArena(transform.position + transform.right * side * cloneSpawnOffset + transform.forward * 2f);
            pos.y = RestY(pos);

            if (TryGetComponent(out SkeletonCentipedeSeeThrough seeThrough)) seeThrough.ForceOpaque();   // 先換回原本的材質再複製
            var go = Instantiate(gameObject, pos, transform.rotation);
            go.name = $"{name} (Clone {i + 1})";
            go.transform.localScale = transform.localScale * cloneScale;
            var clone = go.GetComponent<SkeletonCentipedeBossAI>();
            clone.InitAsClone(this, health.maxHealth * cloneHealthFraction, cloneDamageMultiplier);
            clones.Add(clone);
            // 分身的血條：浮在頭上（本體的血條在畫面下方）
            var bar = go.GetComponent<SkeletonCentipedeCloneHealthBar>();
            if (bar == null) bar = go.AddComponent<SkeletonCentipedeCloneHealthBar>();
            bar.label = cloneCount == 1 ? "分身" : $"分身 {i + 1}";

            var sweep = GetComponent<SkeletonCentipedeSweepVfx>();
            if (sweep != null && sweep.inkStyle)
            {
                // 骨灰墨：分身從地底竄出（畫在本體的筆上，分身自己的筆還沒建好）
                var ink = SkeletonCentipedeAshInk.For(this);
                ink.Erupt(pos, cloneSpawnEffectScale * 1.2f, ink.BodyScale * cloneScale);
            }
            else if (batSwarm != null && batSwarm.summonEffectPrefab != null)
            {
                var fx = Instantiate(batSwarm.summonEffectPrefab, pos, Quaternion.identity);
                fx.transform.localScale = Vector3.one * cloneSpawnEffectScale;
                Destroy(fx, 4f);
            }
        }
    }

    /// <summary>由本體呼叫：把這個複製出來的物件設定成分身並立刻開打。</summary>
    void InitAsClone(SkeletonCentipedeBossAI owner, float maxHealth, float damageScale)
    {
        isClone = true;
        damageMultiplier = damageScale;
        phase2 = owner.phase2;
        phase3 = true; // 分身不會再觸發任何階段
        homePos = transform.position;
        homeRot = transform.rotation;
        homeY = owner.homeY;
        groundOffset = owner.groundOffset;
        bodyFront = owner.bodyFront;   // 自己座標的長度：分身縮小了，換成世界座標時會自動跟著變短
        bodyBack = owner.bodyBack;

        health.maxHealth = maxHealth;
        health.ResetHealth();
        health.ShowBar = false;
        health.Invulnerable = false;
        if (batGuard != null) { batGuard.enabled = false; batGuard = null; }   // 分身不會回血
        if (batSwarm != null) { batSwarm.enabled = false; batSwarm = null; }   // 也不會召喚蝠群
        if (encircle != null) encircle.damage *= damageScale;
        driver.Revive();
        BeginFight();
    }

    bool AnyCloneAlive()
    {
        foreach (var c in clones) if (c != null && !c.dead && !c.health.IsDead) return true;   // 也直接看血量（漏接死亡事件時不會卡住）
        return false;
    }

    /// <summary>分身還活著時：退到競技場上離玩家最遠的那一側，面向玩家待著。</summary>
    IEnumerator RestBehindClones()
    {
        CurrentAction = "三階段：後方休息";
        bool moving = true;
        while (!dead && AnyCloneAlive())
        {
            if (!PlayerAlive) { driver.SetMoveSpeed(0f); yield return null; continue; }

            Vector3 target = RestPoint();
            Vector3 to = target - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > restRepositionDistance) moving = true;
            else if (dist < 1.5f) moving = false;

            if (moving)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turnSpeed * Time.deltaTime);
                float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized));
                float speed = Speed * Mathf.Lerp(0.3f, 1f, facing);
                transform.position = ClampToArena(transform.position + transform.forward * Mathf.Min(speed * Time.deltaTime, dist));
                driver.SetMoveSpeed(speed / Mathf.Max(0.01f, moveSpeed * phase2SpeedMultiplier));
            }
            else
            {
                driver.SetMoveSpeed(0f);
                TurnTowardsPlayer(0.6f);
            }
            yield return null;
        }
        driver.SetMoveSpeed(0f);
    }

    Vector3 RestPoint()
    {
        Vector3 away = arenaCenter - player.transform.position;
        away.y = 0f;
        if (away.magnitude < 3f) { away = transform.position - player.transform.position; away.y = 0f; }
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        return ClampToArena(arenaCenter + away.normalized * arenaRadius);
    }

    void DespawnClones(bool kill)
    {
        foreach (var c in clones)
        {
            if (c == null) continue;
            if (kill && !c.dead) c.health.SetHealth(0f); // 播死亡動畫後自己消失
            else Destroy(c.gameObject);
        }
        clones.Clear();
    }

    IEnumerator Chase(float duration)
    {
        CurrentAction = "追擊";
        float end = Time.time + duration;
        while (Time.time < end && PlayerAlive && !SkillBusy)
        {
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist <= meleeRange * 0.8f) break;
            TurnTowardsPlayer(1f);
            float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized));
            float speed = dist > stopDistance ? Speed * Mathf.Lerp(0.3f, 1f, facing) : 0f;
            transform.position = ClampToArena(transform.position + transform.forward * speed * Time.deltaTime);
            driver.SetMoveSpeed(speed / Mathf.Max(0.01f, moveSpeed * phase2SpeedMultiplier));
            yield return null;
        }
        driver.SetMoveSpeed(0f);
    }

    // ===================== 傷害 =====================

    void OnAttackImpact(string attack)
    {
        if (!FightActive || dead || !PlayerAlive || Stunned) return;
        switch (attack)
        {
            case "Slash":
                if (InFan(slashRange, slashHalfAngle)) Hurt(slashDamage, transform.forward, "被鐮刀斬殺");
                break;
            case "Sweep1":
            case "Sweep2":
            case "Sweep3":
                if (InFan(sweepReach + 2.5f, 85f)) Hurt(sweepDamage, transform.forward, "被四連斬撕碎", sweepLightKnockback, 0.5f);
                break;
            case "Sweep4":
                if (InFan(sweepReach + 3f, 60f)) Hurt(sweepFinisherDamage, transform.forward, "被雙鐮重砍劈開");
                break;
            case "Bite":
                if (InFan(biteRange, 35f)) Hurt(biteDamage, transform.forward, "被百足駭骨咬碎");
                break;
            case "TailWhip":
            {
                float d = FlatDistance(player.transform.position, transform.position);
                bool jumped = player.FeetY - (TerrainY(player.transform.position, out float pg) ? pg : homeY - groundOffset) > tailJumpFeetClearance;
                if (d <= tailRadius && !jumped)
                {
                    Vector3 away = player.transform.position - transform.position;
                    Hurt(tailDamage, away, "被尾巴掃飛");
                }
                break;
            }
            case "Dash":
                if (InFan(slashRange, 70f)) Hurt(dashDamage, transform.forward, "被衝刺上撈挑飛");
                break;
            // "Ranged" 的傷害在能量彈爆炸時算（OnProjectileHit）；"Pounce" 由殘影圍殺技能自己處理
        }
    }

    void OnProjectileHit(Vector3 pos, Collider hit)
    {
        if (!FightActive || dead || !PlayerAlive) return;
        bool direct = hit != null && hit.GetComponentInParent<PlayerHealth>() == player;
        bool splash = Vector3.Distance(pos, PlayerBodyCenter()) <= rangedSplashRadius;
        if (direct || splash) Hurt(rangedDamage, player.transform.position - pos, "被能量彈炸飛", rangedKnockback, 1.5f);
    }

    void OnDashStart()
    {
        dashing = true;
        dashHit = false;
        Vector3 to = PlayerAlive ? player.transform.position - transform.position : transform.forward;
        to.y = 0f;
        dashDir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(dashDir);
    }

    void OnDashEnd() => dashing = false;

    void Hurt(float damage, Vector3 pushDir, string reason, float knockback = -1f, float knockUp = 4f)
    {
        pushDir.y = 0f;
        if (knockback < 0f) knockback = meleeKnockback;
        Vector3 knock = (pushDir.sqrMagnitude > 0.001f ? pushDir.normalized : transform.forward) * knockback + Vector3.up * knockUp;
        if (player.TakeDamage(damage * damageMultiplier, knock, false, reason)) ThirdPersonCamera.ShakeMain(0.2f, 0.25f);
    }

    bool InFan(float range, float halfAngle)
    {
        Vector3 to = player.transform.position - transform.position;
        to.y = 0f;
        return to.magnitude <= range && Vector3.Angle(transform.forward, to) <= halfAngle;
    }

    // ===================== 死亡 / 重置 =====================

    void OnBossDied()
    {
        if (dead) return;
        ClearStun();
        inPhaseChange = false;
        dead = true;
        FightActive = false;
        dashing = false;
        StopAllCoroutines();
        brain = null;
        if (encircle != null) encircle.Stop();
        driver.PlayDeath();
        CurrentAction = "擊敗";
        if (isClone)
        {
            // 死亡動畫播完後碎成灰消散，然後消失（SkeletonCentipedeDissolveVfx）
            StartCoroutine(SkeletonCentipedeDissolveVfx.For(gameObject).Run(cloneDissolveDelay));
            return;
        }
        health.Invulnerable = false;
        DespawnClones(true);       // 本體倒下，分身一起倒下
        GameAudio.StopMusic(2f);
        ThirdPersonCamera.ShakeMain(0.4f, 0.8f);
        OnDefeated?.Invoke();
    }

    [Header("三階段：分身倒下後消散")]
    [Tooltip("倒下後等多久才開始消散（讓死亡動畫先播完）")]
    public float cloneDissolveDelay = 2.8f;

    void OnPlayerDied()
    {
        ClearStun();
        inPhaseChange = false;
        if (dead) return;
        FightActive = false;
        dashing = false;
        StopAllCoroutines();
        brain = null;
        if (encircle != null) encircle.Stop();
        driver.SetMoveSpeed(0f);
        CurrentAction = "等待玩家";
    }

    void OnPlayerRespawned()
    {
        if (dead || isClone) return; // 分身由本體清掉
        if (FightActive || brain != null || stunRoutine != null) OnPlayerDied();
        // 重新來過：回到起點、補滿血，玩家再進場就重新開打
        transform.SetPositionAndRotation(homePos, homeRot);
        health.ResetHealth();
        health.ShowBar = false;
        health.Invulnerable = false;
        if (batGuard != null) batGuard.ResetThresholds();
        driver.Revive();
        phase2 = false;
        phase3 = phase3Pending = false;
        DespawnClones(false);
        inArenaTimer = 0f;
        GameAudio.StopMusic(1f);
        CurrentAction = "沉睡";
        OnFightReset?.Invoke();
    }

    // ===================== 小工具 =====================

    IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end && !dead) yield return null;
    }

    IEnumerator WaitWhileSkill()
    {
        driver.SetMoveSpeed(0f);
        yield return null;
        while (SkillBusy && !dead) yield return null;
    }

    /// <summary>播動作 duration 秒；前 trackTime 秒以 trackFactor 的轉速繼續轉向玩家。</summary>
    IEnumerator TrackWhile(float duration, float trackTime, float trackFactor)
    {
        float start = Time.time;
        while (Time.time - start < duration && !dead)
        {
            if (Time.time - start < trackTime && !dashing) TurnTowardsPlayer(trackFactor);
            yield return null;
        }
    }

    IEnumerator FacePlayer(float maxTime)
    {
        float end = Time.time + maxTime;
        while (Time.time < end && PlayerAlive && Mathf.Abs(SignedAngleToPlayer()) > 6f)
        {
            TurnTowardsPlayer(1.6f);
            yield return null;
        }
    }

    /// <summary>
    /// 四連斬：動畫原地揮砍，Boss 一邊轉向一邊往前追到 sweepReach，
    /// 每一刀之間玩家被輕推開也會被追上（第四下 1.88 秒之後就不再移動）。
    /// </summary>
    IEnumerator SweepComboAdvance()
    {
        const float lastHit = 1.88f;
        float start = Time.time;
        while (Time.time - start < SweepLen && !dead)
        {
            float t = Time.time - start;
            if (t < lastHit && PlayerAlive)
            {
                TurnTowardsPlayer(1.3f);
                Vector3 to = player.transform.position - transform.position;
                to.y = 0f;
                float gap = to.magnitude - sweepReach;
                if (gap > 0f)
                {
                    float step = Mathf.Min(gap, sweepLungeSpeed * (phase2 ? phase2SpeedMultiplier : 1f) * Time.deltaTime);
                    transform.position = ClampToArena(transform.position + to.normalized * step);
                }
            }
            yield return null;
        }
    }

    void TrackPlayerVelocity()
    {
        if (player == null || Time.deltaTime <= 0f) return;
        Vector3 p = player.transform.position;
        Vector3 v = (p - lastPlayerPos) / Time.deltaTime;
        v.y = 0f;
        if (v.magnitude > 30f) v = Vector3.zero; // 重生 / 瞬移
        playerVelocity = Vector3.Lerp(playerVelocity, v, 1f - Mathf.Exp(-8f * Time.deltaTime));
        lastPlayerPos = p;
    }

    /// <summary>玩家身體（CharacterController 膠囊）的中心。玩家物件的軸心本來就在膠囊中間，不能再往上加。</summary>
    Vector3 PlayerBodyCenter()
    {
        if (playerController == null && player != null) playerController = player.GetComponent<CharacterController>();
        return playerController != null ? playerController.bounds.center : player.transform.position;
    }

    /// <summary>瞄準玩家胸口，並依能量彈飛行時間預判玩家會走到哪裡。</summary>
    Vector3 PredictedAimPoint()
    {
        Vector3 chest = PlayerBodyCenter();
        float flight = FlatDistance(chest, transform.position) / Mathf.Max(1f, rangedProjectileSpeed);
        return chest + playerVelocity * flight * rangedLead;
    }

    void TurnTowardsPlayer(float factor)
    {
        if (!PlayerAlive) return;
        Vector3 to = player.transform.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turnSpeed * factor * Time.deltaTime);
    }

    float SignedAngleToPlayer()
    {
        if (player == null) return 0f;
        Vector3 to = player.transform.position - transform.position;
        to.y = 0f;
        return Vector3.SignedAngle(transform.forward, to, Vector3.up);
    }

    /// <summary>站在 p 這個位置時軸心該在的高度（地形表面 + groundOffset；不在地形上就用開場高度）</summary>
    /// 沿著身體前後取幾個點，用最高的那個：頭伸到坡上（例如玩家站在場地邊的土坡上）時整隻抬高，頭不會埋進坡裡
    public float RestY(Vector3 p)
    {
        if (!TerrainY(p, out float best)) return homeY;
        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude > 0.0001f)
        {
            fwd.Normalize();
            float scale = transform.lossyScale.z;
            for (int i = 0; i < 4; i++)
            {
                float z = i switch { 0 => bodyFront, 1 => bodyFront * 0.5f, 2 => bodyBack * 0.5f, _ => bodyBack } * scale;
                if (TerrainY(p + fwd * z, out float g)) best = Mathf.Max(best, g);
            }
        }
        return best + groundOffset;
    }

    /// <summary>p 正下方的地形（Terrain）表面高度</summary>
    public static bool TerrainY(Vector3 p, out float y)
    {
        y = 0f;
        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 o = t.transform.position, size = t.terrainData.size;
            if (p.x < o.x || p.z < o.z || p.x > o.x + size.x || p.z > o.z + size.z) continue;
            y = t.SampleHeight(p) + o.y;
            return true;
        }
        return false;
    }

    Vector3 ClampToArena(Vector3 p)
    {
        Vector3 off = p - arenaCenter;
        off.y = 0f;
        float max = Mathf.Max(1f, arenaRadius - edgeMargin);
        if (off.magnitude > max) off = off.normalized * max;
        return new Vector3(arenaCenter.x + off.x, p.y, arenaCenter.z + off.z);
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, meleeRange);
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.4f);
        Gizmos.DrawWireSphere(arenaCenter, arenaRadius - edgeMargin);
    }
}
