using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 雙極能量牽引：中鍵進入五秒緩速瞄準、左鍵鎖定，滾輪上拉自己、下拉目標。
/// 手把（PS4）：R1 進入瞄準，準心對著目標直接按 R1 = 拉自己過去、L2 = 把目標拉過來、R2 = 甩出去（不用先鎖定）。
/// 第一次左鍵鎖定；第二次可在畫面任意位置按住拖甩，放開投擲。
/// 外觀（look）：Rope = 麻繩 + 三爪鉤爪（TetherRopeVisual），先從右手丟出鉤爪、勾住了才開始拉；Energy = 原本的紅藍能量光束。
/// 精力：每拉一次（拉自己、拉目標、甩出去）照距離扣精力，貼著目標 minStaminaCost、最遠射程 maxStaminaCost；
/// 施放失敗會提示原因，保留一秒緩速後自動取消。拉的時候武器收起來（PlayerLoadout.Holster，立刻收），拉完再拔出來。
/// 輔助瞄準：游標只差一點點（assistRadius 像素以內）沒對準時自動吸過去——旁邊有拉得動的東西 / 敵人就吸到它身上，
/// 游標指著空氣就吸到最近的表面（準星直接畫在吸過去的位置）。
/// </summary>
[DisallowMultipleComponent]
public sealed class EnergyTetherSkill : MonoBehaviour
{
    [Header("瞄準")]
    [Range(.01f, .2f)] public float aimingTimeScale = .05f;
    [Min(1f)] public float aimingDuration = 5f;
    [Min(5f)] public float maximumRange = 90f;
    [Min(1f)] public float emptySpaceDistance = 30f;
    public LayerMask aimMask = ~0;

    [Header("牽引")]
    [Min(1f)] public float playerPullSpeed = 24f;
    [Min(1f)] public float objectPullSpeed = 19f;
    [Min(.1f)] public float objectHoverDistance = 2.4f;
    [Min(0f)] public float skillCooldown = .35f;
    [Header("滑鼠拖甩")]
    [Min(5f)] public float minimumThrowSpeed = 9f;
    [Min(5f)] public float maximumThrowSpeed = 32f;
    [Min(100f)] public float mouseSpeedForMaximumForce = 1800f;
    Vector2 dragStart, dragLast, dragVelocity;
    Vector2 dragDisplacement;
    float dragPeakSpeed;
    Vector3 dragCameraRight, dragCameraUp;
    bool dragging;
    string feedback;
    float feedbackUntil;
    const float FailureFeedbackSeconds = 1f;
    bool failurePending;
    float failureEndsAt;
    TetherThrownMotion activeMotion;
    bool pullingPlayerControls, playerInputBeforePull;

    [Header("精力")]
    [Tooltip("拉索一次消耗的精力（佔上限的比例）：貼著目標 = 最少，最遠射程（maximumRange）= 最多，中間照距離")]
    [Range(0f, 1f)] public float minStaminaCost = .25f;
    [Range(0f, 1f)] public float maxStaminaCost = .75f;

    public enum TetherLook { Rope, Energy }
    [Header("視覺")]
    [Tooltip("Rope = 麻繩 + 鉤爪（先丟出鉤爪，勾住再拉）；Energy = 原本的紅藍能量光束")]
    public TetherLook look = TetherLook.Rope;
    [Tooltip("鉤爪飛出去的速度 (m/s)")]
    [Min(5f)] public float hookSpeed = 70f;
    [Range(5, 32)] public int beamSegments = 18;
    [Min(.01f)] public float beamWidth = .085f;
    [Min(0f)] public float beamJitter = .18f;
    [Min(.05f)] public float reticleRadius = .28f;
    [Header("輔助瞄準")]
    [Tooltip("游標離物體多近（像素，以 1080p 為準）就自動吸過去；0 = 不輔助")]
    [Min(0f)] public float assistRadius = 48f;

    struct AimPoint
    {
        public Collider collider;
        public Vector3 localPoint;
        public Vector3 localNormal;
        public Vector3 fallbackPoint;
        public bool hitSomething;

        public Vector3 Point => collider != null ? collider.transform.TransformPoint(localPoint) : fallbackPoint;
        public Vector3 Normal => collider != null ? collider.transform.TransformDirection(localNormal).normalized : Vector3.up;
    }

    ThirdPersonController movement;
    CharacterController body;
    PlayerHealth health;
    PlayerStamina stamina;
    TetherRopeVisual rope;
    Vector3 hookBiteDir;
    Camera aimCamera;
    ThirdPersonCamera orbitCamera;
    Animator animator;
    Transform leftHand, rightHand;
    LineRenderer reticle;
    readonly LineRenderer[] beams = new LineRenderer[4];
    Material lineMaterial;

    AimPoint hovered;
    AimPoint locked;
    bool aiming;
    bool selectionLocked;
    bool executing;
    bool aimingThrowDestination;
    float aimingStartedAt;
    float nextUseTime;
    float savedTimeScale = 1f;
    float savedFixedDelta = .02f;
    bool savedInputEnabled;
    CursorLockMode savedCursorLock;
    bool savedCursorVisible;

    Transform heldChunk;
    Rigidbody heldChunkBody;
    TetherInteractable heldChunkMarker;

    public bool IsAiming => aiming;
    public bool IsExecuting => executing;

    void Awake()
    {
        movement = GetComponent<ThirdPersonController>();
        body = GetComponent<CharacterController>();
        health = GetComponent<PlayerHealth>();
        stamina = GetComponent<PlayerStamina>();
        rope = GetComponent<TetherRopeVisual>();
        if (rope == null) rope = gameObject.AddComponent<TetherRopeVisual>();
        ResolveCameraAndHands();
        CreateVisuals();
    }

    void ResolveCameraAndHands()
    {
        if (Camera.main != null)
        {
            aimCamera = Camera.main;
            orbitCamera = aimCamera.GetComponent<ThirdPersonCamera>();
        }
        animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman)
        {
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
    }

    void Update()
    {
        // This deadline uses real time and runs before ordinary aim/input guards, so
        // neither repeated scrolling nor a disappearing camera can leave the clock slow.
        if (failurePending)
        {
            if (Time.realtimeSinceStartup >= failureEndsAt || (health && health.IsDead)) CancelForExternalTransition();
            return;
        }
        if(RangeInputSettings.InputBlocked)return;
        if (Time.timeScale <= 0f) return;
        if (aimCamera == null) ResolveCameraAndHands();
        Mouse mouse = Mouse.current;
        // 滑鼠中鍵 / 手把 RB 開始瞄準
        bool begin = InputBindings.Pressed(GameAction.Tether); // 預設 滑鼠中鍵 / 手把 RB
        if(CalligraphyPaintingWorld.BlocksTether)
        {
            if(aiming || executing)CancelForExternalTransition();
            if(begin && (health == null || !health.IsDead)) FailAiming(PlayerSkillAvailability.PaintingMessage);
            return;
        }

        if (!aiming && !executing && heldChunk == null && Cursor.lockState == CursorLockMode.Locked &&
            begin && (health == null || !health.IsDead))
        {
            if (movement != null && movement.ActionsLocked) { FailAiming("目前動作中，無法使用牽引"); return; }
            if (Time.unscaledTime < nextUseTime) { FailAiming("牽引技能冷卻中"); return; }
            if (aimCamera == null) { FailAiming("目前無法瞄準"); return; }
            if (StaminaAllowsAiming()) BeginAiming(false);
            return;
        }
        if (aimCamera == null) { if (aiming) FailAiming("目前無法瞄準"); return; }

        if (heldChunk != null) UpdateHeldChunkPosition();
        if (!aiming) return;

        if (orbitCamera != null && !dragging)
            orbitCamera.PanFromScreenEdge(PadInput.PointerPosition, Time.unscaledDeltaTime);

        hovered = FindAimPoint(PadInput.PointerPosition);
        if (selectionLocked && !ValidateActionPoint(locked, false)) return;
        UpdateReticle(selectionLocked ? locked : hovered, selectionLocked || ValidPoint(hovered));
        // 準心對到敵人：整隻變紅（跟技能瞄準一樣；沒對到時 VoidRendAimHighlight 會自己清掉）
        Transform aimEnemy = AimEnemy(selectionLocked ? locked : hovered);
        if (aimEnemy != null) VoidRendAimHighlight.Show(aimEnemy, true);

        if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || PadInput.CancelPressed)
        {
            SkillAimCancellation.CancelForEscape();
            return;
        }
        if (!dragging && Time.unscaledTime - aimingStartedAt >= aimingDuration)
        {
            FailAiming("瞄準逾時，牽引已取消");
            return;
        }

        // 手把：不用先鎖定，準心對著目標直接選做法——R1 再按一次 = 拉自己過去、L2 = 把目標拉過來、
        // R2 = 抓住目標（按著推右搖桿再放開甩出；沒推就往鏡頭前方甩）
        if (!selectionLocked && !dragging && !aimingThrowDestination && PadDirectAction()) return;

        if (PadInput.PointerPressed) // 滑鼠左鍵 / 手把 R2
        {
            if (!selectionLocked)
            {
                if (!ValidateActionPoint(hovered, false)) return;
                locked = hovered;
                selectionLocked = true;
                CalligraphyAudio.TetherLock(transform.position);
                aimingStartedAt = Time.unscaledTime;
                // First click only selects. Its hold/release must never count as a throw.
                dragging = false;
                dragVelocity = Vector2.zero;
                UpdateReticle(locked, true);
                return;
            }
            if (aimingThrowDestination)
            {
                if (!ValidateActionPoint(hovered, false)) return;
                Vector3 destination = hovered.Point;
                EndAiming(false);
                ThrowHeldChunk(destination);
                return;
            }
            if (!ValidateActionPoint(locked, true)) return;
            dragging=true; dragStart=dragLast=PadInput.PointerPosition; dragVelocity=Vector2.zero;
            dragDisplacement=Vector2.zero;
            dragPeakSpeed=0f;
            dragCameraRight=aimCamera.transform.right;
            dragCameraUp=aimCamera.transform.up;
        }

        // 甩出：按住左鍵移動滑鼠（手把：按住 X 推右搖桿），放開甩出
        if (dragging && (PadInput.PointerHeld || PadInput.PointerReleased))
        {
            Vector2 current=PadInput.PointerPosition;
            Vector2 delta=PadInput.PointerDelta;
            // Raw motion still works at the screen edge; position is a fallback.
            if (delta.sqrMagnitude<.001f) delta=current-dragLast;
            dragDisplacement+=delta;
            Vector2 speed=delta/Mathf.Max(.001f,Time.unscaledDeltaTime);
            dragVelocity=Vector2.Lerp(dragVelocity,speed,1-Mathf.Exp(-18*Time.unscaledDeltaTime));
            dragPeakSpeed=Mathf.Max(dragPeakSpeed,dragVelocity.magnitude);
            dragLast=current;
        }
        if (dragging && PadInput.PointerReleased)
        {
            dragging=false;
            aimingStartedAt=Time.unscaledTime;
            Vector2 gesture=dragDisplacement;
            if (gesture.magnitude>=8f)
            {
                if (!ValidateActionPoint(locked, true)) return;
                AimPoint thrownPoint=locked;
                float force=Mathf.Lerp(minimumThrowSpeed,maximumThrowSpeed,Mathf.Clamp01(dragPeakSpeed/mouseSpeedForMaximumForce));
                // Screen-relative swipe only: never re-raycast a destination or require
                // the pointer to remain over the locked target. Gravity handles landing.
                Vector3 direction=(dragCameraRight*gesture.x + dragCameraUp*gesture.y).normalized;
                if (!PayStamina(thrownPoint)) return;
                EndAiming(false);
                CalligraphyAudio.TetherThrow(transform.position);
                StartCoroutine(ThrowTarget(thrownPoint,direction*force));
                return;
            }
            if (padThrow && !IsStaticAnchor(locked))
            {
                // 手把按了 R2 但沒推右搖桿：往鏡頭前方（稍微往上）甩出，力道取中間
                AimPoint thrownPoint=locked;
                Vector3 forward=Vector3.ProjectOnPlane(aimCamera.transform.forward,Vector3.up).normalized;
                if (forward.sqrMagnitude<.01f) forward=transform.forward;
                Vector3 direction=(forward+Vector3.up*.35f).normalized;
                if (!PayStamina(thrownPoint)) return;
                EndAiming(false);
                StartCoroutine(ThrowTarget(thrownPoint,direction*Mathf.Lerp(minimumThrowSpeed,maximumThrowSpeed,.5f)));
                return;
            }
            FailAiming("未能甩出目標：請按住左鍵移動滑鼠後再放開");
            return;
        }

        float scroll = mouse != null && InputBindings.KeyboardEnabled ? mouse.scroll.ReadValue().y : 0f;
        // 手把：牽引鍵（預設 R1）= 滾輪往上（拉自己過去）、拉弓瞄準鍵（預設 L2）= 滾輪往下（把目標拉過來）
        // （R2 是瞄準確認 / 甩出，不能再拿來拉目標）
        if (InputBindings.PadPressed(GameAction.Tether)) scroll = 1f;
        else if (InputBindings.PadPressed(GameAction.BowAim)) scroll = -1f;
        if (Mathf.Abs(scroll) < .01f) return;
        if (!selectionLocked) { FailAiming("請先鎖定牽引目標"); return; }
        AimPoint chosen = locked;
        if (!ValidateActionPoint(chosen, scroll < 0)) return;
        if (!PayStamina(chosen)) return;
        bool pullSelf = scroll > 0f;
        EndAiming(false);
        CalligraphyAudio.TetherPull(transform.position);
        StartCoroutine(pullSelf ? PullPlayer(chosen) : PullTarget(chosen));
    }

    /// <summary>準心對到的是不是活著的敵人（有血量、不是玩家自己）：是的話回傳整隻敵人</summary>
    static Transform AimEnemy(AimPoint p)
    {
        if (!p.hitSomething || p.collider == null) return null;
        if (p.collider.GetComponentInParent<PlayerHealth>() != null) return null;
        var d = p.collider.GetComponentInParent<IDamageable>();
        if (d == null || d.IsDead || BossHealth.IsUntouchable(d) || !(d is Component c)) return null;
        return c.transform;
    }

    bool padThrow;   // 這次甩出是手把 R2 直接抓的（沒有先鎖定）

    /// <summary>手把直接對準心下的目標出招（R1 拉自己 / L2 拉目標 / R2 抓住準備甩）。回傳 true = 這一幀處理掉了</summary>
    bool PadDirectAction()
    {
        if (!PadInput.Connected) return false;
        bool pullSelf = InputBindings.PadPressed(GameAction.Tether);
        bool pullTarget = !pullSelf && InputBindings.PadPressed(GameAction.BowAim);
        bool grab = !pullSelf && !pullTarget && InputBindings.PadPressed(GameAction.AimConfirm);
        if (!pullSelf && !pullTarget && !grab) return false;
        if (!ValidateActionPoint(hovered, pullTarget || grab)) return true;
        locked = hovered;
        if (grab)
        {
            selectionLocked = true; padThrow = true;
            aimingStartedAt = Time.unscaledTime;
            dragging = true; dragStart = dragLast = PadInput.PointerPosition; dragVelocity = Vector2.zero;
            dragDisplacement = Vector2.zero; dragPeakSpeed = 0f;
            dragCameraRight = aimCamera.transform.right; dragCameraUp = aimCamera.transform.up;
            UpdateReticle(locked, true);
            return true;
        }
        if (!PayStamina(locked)) return true;
        // EndAiming 會把 hovered / locked 清空：先記下目標再結束瞄準（不然拉的目標變成空氣，手把永遠拉不動）
        AimPoint chosen = locked;
        EndAiming(false);
        CalligraphyAudio.TetherPull(transform.position);
        StartCoroutine(pullSelf ? PullPlayer(chosen) : PullTarget(chosen));
        return true;
    }

    void BeginAiming(bool throwDestination, bool feedbackOnly = false)
    {
        if (!feedbackOnly && !PlayerSkillAvailability.TryUse()) { FailAiming(PlayerSkillAvailability.PaintingMessage); return; }
        if (aiming || executing || Time.timeScale <= 0f || !SkillAimCancellation.Register(CancelAiming)) return;
        aiming = true;
        aimingThrowDestination = throwDestination;
        selectionLocked = false; padThrow = false;
        dragging=false;
        aimingStartedAt = Time.unscaledTime;
        savedTimeScale = CombatHitStop.CaptureTimeScale();
        savedFixedDelta = Time.fixedDeltaTime;
        savedCursorLock = Cursor.lockState;
        savedCursorVisible = Cursor.visible;
        savedInputEnabled = movement == null || movement.inputEnabled;
        if (movement != null)
        {
            movement.inputEnabled = false;
            if (!feedbackOnly) movement.ResetMotion();
        }
        Time.timeScale = aimingTimeScale;
        Time.fixedDeltaTime = Mathf.Max(.0001f, savedFixedDelta * aimingTimeScale / Mathf.Max(.0001f, savedTimeScale));
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        PadInput.CenterPointer();
        CalligraphyAudio.TetherAim(transform.position);
    }

    void EndAiming(bool restoreHeldChunk)
    {
        if (!aiming) return;
        aiming = false;
        failurePending = false;
        failureEndsAt = 0f;
        SkillAimCancellation.Release(CancelAiming);
        aimingThrowDestination = false;
        selectionLocked = false;
        padThrow = false;
        hovered = locked = default;
        Time.timeScale = savedTimeScale;
        dragging=false;
        Time.fixedDeltaTime = savedFixedDelta;
        Cursor.lockState = savedCursorLock;
        Cursor.visible = savedCursorVisible;
        if (movement != null) movement.inputEnabled = savedInputEnabled;
        UpdateReticle(default, false);
        VoidRendAimHighlight.Clear();
        if (restoreHeldChunk) ReleaseHeldChunk(false, Vector3.zero);
    }

    void CancelAiming()
    {
        bool release = aimingThrowDestination && heldChunk != null;
        EndAiming(release);
    }

    /// <summary>
    /// 輔助瞄準：游標正下方是拉得動的東西 / 敵人就直接用；不是的話，在游標周圍一圈圈（由近到遠）找：
    ///   1. 有拉得動的東西 / 敵人 → 吸到最近的那一個
    ///   2. 游標正下方什麼都沒有（空氣）→ 吸到最近的表面
    /// 都沒有就照原本的。
    /// </summary>
    AimPoint FindAimPoint(Vector2 pointer)
    {
        AimPoint raw = RawAimPoint(pointer);
        if (assistRadius <= 0f || (raw.hitSomething && IsAssistTarget(raw))) return raw;
        float scale = Screen.height / 1080f;
        const int Rings = 4, Spokes = 12;
        AimPoint surface = default;
        bool haveSurface = false;
        for (int ring = 1; ring <= Rings; ring++)
        {
            float r = assistRadius * scale * ring / Rings;
            for (int k = 0; k < Spokes; k++)
            {
                float a = (k + (ring & 1) * 0.5f) * Mathf.PI * 2f / Spokes;
                AimPoint p = RawAimPoint(pointer + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                if (!ValidPoint(p)) continue;
                if (IsAssistTarget(p)) return p;           // 最近的一圈裡有目標：直接吸過去
                if (!haveSurface && !raw.hitSomething) { surface = p; haveSurface = true; }
            }
        }
        return haveSurface ? surface : raw;
    }

    /// <summary>值得吸過去的目標：拉得動的東西（有 Rigidbody、標成可拉 / 浮空地塊）或敵人（IDamageable）</summary>
    bool IsAssistTarget(AimPoint p)
    {
        if (p.collider == null) return false;
        var marker = p.collider.GetComponentInParent<TetherInteractable>();
        if (marker != null && marker.mode != TetherInteractable.TetherMode.Auto) return marker.mode != TetherInteractable.TetherMode.StaticAnchor || p.collider.GetComponentInParent<IDamageable>() != null;
        return !IsStaticAnchor(p);
    }

    AimPoint RawAimPoint(Vector2 pointer)
    {
        Ray ray = aimCamera.ScreenPointToRay(pointer);
        // Inspect the first real surface even beyond casting range so a failed cast can
        // report its distance and close aiming, rather than treating it as empty air.
        RaycastHit[] hits = Physics.RaycastAll(ray, Mathf.Infinity, aimMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (heldChunk != null && hit.transform.IsChildOf(heldChunk)) continue;
            // Ignore interaction volumes, VFX triggers and empty fallback aim zones.
            if (hit.collider.isTrigger && !(hit.collider.name == "SkillAimZone" && hit.collider.GetComponentInParent<IDamageable>() != null)) continue;
            return new AimPoint
            {
                collider = hit.collider,
                localPoint = hit.collider.transform.InverseTransformPoint(hit.point),
                localNormal = hit.collider.transform.InverseTransformDirection(hit.normal),
                fallbackPoint = hit.point,
                hitSomething = true
            };
        }
        return new AimPoint
        {
            fallbackPoint = ray.GetPoint(Mathf.Min(emptySpaceDistance, maximumRange)),
            localNormal = -ray.direction,
            hitSomething = false
        };
    }

    bool ValidPoint(AimPoint p, bool allowHeldTarget = false) => p.hitSomething && p.collider != null &&
        (p.collider.enabled || (allowHeldTarget && activeMotion && p.collider.transform.IsChildOf(activeMotion.transform))) &&
        p.collider.gameObject.activeInHierarchy && Vector3.Distance(transform.position,p.Point)<=maximumRange;
    bool ValidateActionPoint(AimPoint point, bool moveTarget, bool allowHeldTarget = false)
    {
        if (CancelIfOutOfRange(point)) return false;
        if (!ValidPoint(point, allowHeldTarget))
        { FailAiming(point.hitSomething ? "目標已失效，無法使用牽引" : "請瞄準實際物件，不能鎖定空氣"); return false; }
        var damageable = point.collider.GetComponentInParent<IDamageable>();
        if (damageable != null && (damageable.IsDead || BossHealth.IsUntouchable(damageable)))
        { FailAiming(damageable.IsDead ? "目標已死亡，無法使用牽引" : "目前無法牽引此目標"); return false; }
        if (moveTarget && IsStaticAnchor(point)) { FailAiming("無法拖動此目標"); return false; }
        return true;
    }
    bool CancelIfOutOfRange(AimPoint point)
    {
        if (!point.hitSomething || point.collider == null ||
            Vector3.Distance(transform.position,point.Point)<=maximumRange) return false;
        FailAiming("距離過遠");
        return true;
    }
    void Notify(string message) { feedback=message; feedbackUntil=Time.unscaledTime+2f; }

    void FailAiming(string message)
    {
        if (failurePending) return; // Repeated invalid input must not extend the one-second delay.
        if (activeMotion) { activeMotion.Interrupt(); activeMotion = null; }
        if (heldChunk) ReleaseHeldChunk(false, Vector3.zero);
        if (pullingPlayerControls && movement) movement.inputEnabled = playerInputBeforePull;
        pullingPlayerControls = false;
        executing = false;
        PlayerLoadout.Unholster(this);
        if (!aiming) BeginAiming(false, true);
        Notify(message);
        if (!aiming) return; // Another targeting owner or pause retains its own clock.
        failurePending = true;
        failureEndsAt = Time.realtimeSinceStartup + FailureFeedbackSeconds;
        feedbackUntil = Time.unscaledTime + FailureFeedbackSeconds;
        dragging = false;
        UpdateReticle(default, false);
        VoidRendAimHighlight.Clear();
    }

    /// <summary>拉到 point 這一下要花的精力（佔上限的比例）：照距離在 minStaminaCost ~ maxStaminaCost 之間</summary>
    public float StaminaCostFor(Vector3 point) =>
        Mathf.Lerp(minStaminaCost, maxStaminaCost, Mathf.Clamp01(Vector3.Distance(transform.position, point) / Mathf.Max(1f, maximumRange)));

    /// <summary>扣這一下的精力；不足時不扣除，立刻取消瞄準、恢復正常時間，只跳出「精力不足」提示（不留在慢動作裡）。</summary>
    bool PayStamina(AimPoint point)
    {
        if (stamina == null) stamina = GetComponent<PlayerStamina>();
        if (stamina == null) return true;
        float cost = StaminaCostFor(point.Point);
        if (stamina.TrySpendRatio(cost)) return true;
        StaminaDenied($"精力不足：這一下要 {cost * 100f:0}% 精力");
        return false;
    }

    /// <summary>按下牽引時精力連最少的一下都不夠：直接提示，不進瞄準的慢動作</summary>
    bool StaminaAllowsAiming()
    {
        if (stamina == null) stamina = GetComponent<PlayerStamina>();
        if (stamina == null || stamina.CanAfford(minStaminaCost)) return true;
        StaminaDenied("精力不足，休息一下再用拉索");
        return false;
    }

    /// <summary>精力不足：精力條閃紅、取消瞄準（時間馬上恢復），提示顯示一下就好。其他失敗照原本的「停一秒再取消」。</summary>
    void StaminaDenied(string message)
    {
        stamina?.FlashDenied();
        if (aiming || executing) CancelForExternalTransition();
        feedback = message;
        feedbackUntil = Time.unscaledTime + FailureFeedbackSeconds + 0.2f;
    }

    /// <summary>甩鉤的時間（秒，真實時間）：鉤爪從手裡放出來、在右手邊繞 1.25 圈，越轉越快</summary>
    const float HookSpinTime = .42f;

    /// <summary>
    /// 丟出鉤爪（Rope 外觀）：先甩鉤（右手舉到肩膀外側，鉤爪在手邊繞一圈多、越轉越快），
    /// 轉到最上面往前的那一刻放手，從那裡飛到 target（目標會動就跟著），飛的時候繩子鬆鬆的甩動，勾住後很快拉直。
    /// Energy 外觀直接跳過（光束是瞬間連上的）。
    /// </summary>
    IEnumerator ThrowHook(System.Func<Vector3> target, System.Func<bool> targetValid = null)
    {
        hookBiteDir = Vector3.zero;
        if (look != TetherLook.Rope || rope == null) yield break;
        FaceFlat(target() - transform.position); // 先轉向目標再丟
        // 甩鉤：從手後面開始（-2.5π ≡ 正後方）轉到正上方（0）放手；角速度從 0 一路加快
        const float startAngle = -Mathf.PI * 2.5f;
        bool whooshed = false;
        for (float t = 0f; t < HookSpinTime; t += Time.unscaledDeltaTime)
        {
            if (targetValid != null && !targetValid()) yield break;
            float u = Mathf.Clamp01(t / HookSpinTime);
            Vector3 aim = target() - transform.position;
            rope.Spin(aim, startAngle * (1f - Mathf.Pow(u, 1.5f)), Mathf.Lerp(.12f, .62f, Mathf.SmoothStep(0f, 1f, u * 2.2f)));
            if (!whooshed && u > .55f)
            {
                whooshed = true;
                GameAudio.Play("SFX/Gen/swing_whoosh_2", rope.HandPoint, 0.45f, 1.25f, 0.08f, 1f, 25f);
            }
            yield return null;
        }
        rope.Spin(target() - transform.position, 0f, .62f);
        yield return null;   // 讓鉤爪擺到放手的位置（TetherRopeVisual 在 LateUpdate 才算出鉤爪在哪）
        Vector3 start = rope.HookPoint, prev = start;
        float distance = Vector3.Distance(start, target());
        float duration = Mathf.Clamp(distance / hookSpeed, .12f, .5f);
        float arc = Mathf.Min(1.5f, distance * .06f);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            if (targetValid != null && !targetValid()) yield break;
            float u = Mathf.Clamp01(t / duration);
            Vector3 head = Vector3.Lerp(start, target(), u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * arc);
            if ((head - prev).sqrMagnitude > 1e-6f) hookBiteDir = (head - prev).normalized;
            rope.Show(head, hookBiteDir, 1f - u * .7f);
            prev = head;
            yield return null;
        }
        if (hookBiteDir.sqrMagnitude < .5f) hookBiteDir = (target() - start).normalized;
        GameAudio.Play("SFX/RPG/metalClick", target(), 0.6f, 1.1f, 0.1f, 1f, 30f); // 鉤爪勾住
        const float tighten = .08f;
        for (float t = 0f; t < tighten; t += Time.unscaledDeltaTime)
        {
            if (targetValid != null && !targetValid()) yield break;
            rope.Show(target(), hookBiteDir, .3f * (1f - t / tighten));
            yield return null;
        }
    }

    IEnumerator ThrowTarget(AimPoint point, Vector3 velocity)
    {
        Transform root=ResolveTargetRoot(point);
        if (!ValidateActionPoint(point, true)) yield break;
        if (!root) { FailAiming("無法拖動此目標"); yield break; }
        if (CalligraphyAttackContext.Evades(root, CalligraphyAttackContext.NewCast(), 5)) { FailAiming("目標已閃避牽引"); yield break; }
        executing=true;
        activeMotion=root.GetComponent<TetherThrownMotion>() ?? root.gameObject.AddComponent<TetherThrownMotion>();
        activeMotion.Hold();
        PlayerLoadout.Holster(this, true); // 拉的時候不拿武器
        yield return ThrowHook(() => point.Point, () => ValidPoint(point, true));
        if (!ValidateActionPoint(point, true, true)) yield break;
        // Brief tension build; do not teleport the target to the destination.
        for(float t=0;t<.1f;t+=Time.deltaTime)
        { if (!ValidateActionPoint(point, true, true)) yield break; UpdateBeams(point.Point); yield return null; }
        if (activeMotion) activeMotion.Release(velocity,true);
        activeMotion=null; SetBeams(false); executing=false;
        PlayerLoadout.Unholster(this);
        nextUseTime=Time.unscaledTime+skillCooldown;
    }

    bool IsStaticAnchor(AimPoint point)
    {
        if (point.collider == null) return true;
        TetherInteractable marker = point.collider.GetComponentInParent<TetherInteractable>();
        if (marker != null)
        {
            if (marker.mode == TetherInteractable.TetherMode.StaticAnchor) return true;
            if (marker.mode == TetherInteractable.TetherMode.Pullable || marker.mode == TetherInteractable.TetherMode.FloatingTerrainChunk) return false;
        }
        if (point.collider.attachedRigidbody != null && !point.collider.attachedRigidbody.isKinematic) return false;
        if (point.collider.GetComponentInParent<IDamageable>() != null) return false;
        return point.collider.GetComponentInParent<ThirdPersonController>() == null;
    }

    IEnumerator PullPlayer(AimPoint targetPoint)
    {
        if (!ValidateActionPoint(targetPoint, false)) yield break;
        if (CalligraphyAttackContext.Evades(ResolveTargetRoot(targetPoint), CalligraphyAttackContext.NewCast(), 5)) { FailAiming("目標已閃避牽引"); yield break; }
        executing = true;
        nextUseTime = Time.unscaledTime + skillCooldown;
        bool previousInput = movement == null || movement.inputEnabled;
        playerInputBeforePull=previousInput; pullingPlayerControls=true;
        if (movement != null) { movement.inputEnabled = false; movement.ResetMotion(); }
        PlayerLoadout.Holster(this, true); // 拉的時候不拿武器
        yield return ThrowHook(() => targetPoint.Point, () => ValidPoint(targetPoint)); // 先丟出鉤爪，勾住了才拉
        if (!ValidateActionPoint(targetPoint, false)) yield break;
        Vector3 start = transform.position;
        Vector3 normal = targetPoint.Normal.sqrMagnitude > .001f ? targetPoint.Normal : Vector3.up;
        float stop = 1.05f;
        if (targetPoint.collider != null)
        {
            TetherInteractable marker = targetPoint.collider.GetComponentInParent<TetherInteractable>();
            if (marker != null) stop = marker.playerStopDistance;
        }
        Vector3 destination = targetPoint.Point + normal * stop;
        float distance = Vector3.Distance(start, destination);
        float duration = Mathf.Clamp(distance / playerPullSpeed, .16f, 1.35f);
        SetBeams(true);
        float blockedSeconds = 0f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            if (!ValidateActionPoint(targetPoint, false)) yield break;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            Vector3 desired = Vector3.Lerp(start, destination, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * Mathf.Min(1.4f, distance * .08f));
            Vector3 before = transform.position;
            MovePlayer(desired - transform.position);
            Vector3 wanted = desired-before, moved = transform.position-before;
            bool blocked = Vector3.ProjectOnPlane(wanted,Vector3.up).magnitude > .08f
                ? Vector3.ProjectOnPlane(moved,Vector3.up).magnitude < .01f
                : wanted.magnitude > .08f && moved.magnitude < .01f;
            blockedSeconds = blocked
                ? blockedSeconds + Time.unscaledDeltaTime : 0f;
            if (blockedSeconds >= .15f) { FailAiming("前方有障礙，無法牽引到目的地"); yield break; }
            FaceFlat(destination - transform.position);
            UpdateBeams(targetPoint.Point);
            yield return null;
        }
        SetBeams(false);
        if (movement != null) movement.inputEnabled = previousInput;
        pullingPlayerControls=false;
        executing = false;
        PlayerLoadout.Unholster(this);
    }

    IEnumerator PullTarget(AimPoint targetPoint)
    {
        Transform targetRoot = ResolveTargetRoot(targetPoint);
        if (!ValidateActionPoint(targetPoint, true)) yield break;
        if (targetRoot == null) { FailAiming("無法拖動此目標"); yield break; }
        if (CalligraphyAttackContext.Evades(targetRoot, CalligraphyAttackContext.NewCast(), 5)) { FailAiming("目標已閃避牽引"); yield break; }
        executing = true;
        nextUseTime = Time.unscaledTime + skillCooldown;
        Rigidbody rb = targetRoot.GetComponent<Rigidbody>();
        TetherInteractable marker = targetRoot.GetComponent<TetherInteractable>() ?? targetRoot.GetComponentInChildren<TetherInteractable>();
        activeMotion=targetRoot.GetComponent<TetherThrownMotion>() ?? targetRoot.gameObject.AddComponent<TetherThrownMotion>();
        activeMotion.Hold();
        PlayerLoadout.Holster(this, true); // 拉的時候不拿武器
        Vector3 hookLocal = targetRoot.InverseTransformPoint(targetPoint.Point); // 鉤爪勾在目標身上的位置
        yield return ThrowHook(() => targetRoot ? targetRoot.TransformPoint(hookLocal) : targetPoint.Point, () => ValidPoint(targetPoint, true));
        if (!ValidateActionPoint(targetPoint, true, true)) yield break;

        Vector3 start = targetRoot.position;
        Vector3 destination = transform.position + transform.forward * objectHoverDistance + Vector3.up * 1.15f;
        float duration = Mathf.Clamp(Vector3.Distance(start, destination) / objectPullSpeed, .18f, 1.25f);
        SetBeams(true);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            if (!ValidateActionPoint(targetPoint, true, true)) yield break;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            targetRoot.position = Vector3.Lerp(start, destination, u);
            UpdateBeams(look == TetherLook.Rope ? targetRoot.TransformPoint(hookLocal) : targetRoot.position);
            yield return null;
        }
        SetBeams(false);

        // Pulling completes this cast, including floating chunks. Throwing is chosen
        // with the second left-button drag while the initial target remains locked.
        if (activeMotion) activeMotion.Release(Vector3.zero,false);
        activeMotion=null;
        executing = false;
        PlayerLoadout.Unholster(this);
    }

    Transform ResolveTargetRoot(AimPoint point)
    {
        if (point.collider == null) return null;
        TetherInteractable marker = point.collider.GetComponentInParent<TetherInteractable>();
        if (marker != null) return marker.transform;
        if (point.collider.attachedRigidbody != null) return point.collider.attachedRigidbody.transform;
        IDamageable damageable = point.collider.GetComponentInParent<IDamageable>();
        if (damageable is Component owner) return owner.transform;
        ThirdPersonController controller = point.collider.GetComponentInParent<ThirdPersonController>();
        return controller != null ? controller.transform : null;
    }

    void ThrowHeldChunk(Vector3 destination)
    {
        if (heldChunk == null) { FailAiming("目標已失效，無法投擲"); return; }
        Vector3 origin = heldChunk.position;
        Vector3 direction = (destination - origin).normalized;
        float speed = heldChunkMarker != null ? heldChunkMarker.throwSpeed : 24f;
        ReleaseHeldChunk(true, direction * speed);
        CalligraphyAudio.TetherThrow(transform.position);
        ThirdPersonCamera.ShakeMain(.18f, .18f);
        nextUseTime = Time.unscaledTime + skillCooldown;
    }

    void ReleaseHeldChunk(bool throwIt, Vector3 velocity)
    {
        if (activeMotion) { activeMotion.Release(throwIt ? velocity : Vector3.zero,throwIt); activeMotion=null; }
        else
        if (heldChunkBody != null)
        {
            heldChunkBody.isKinematic = !throwIt;
            heldChunkBody.useGravity = throwIt;
            if (throwIt) heldChunkBody.linearVelocity = velocity;
        }
        heldChunk = null;
        heldChunkBody = null;
        heldChunkMarker = null;
    }

    void UpdateHeldChunkPosition()
    {
        if (heldChunk == null) return;
        Vector3 hover = transform.position + transform.forward * objectHoverDistance + Vector3.up * 1.15f;
        heldChunk.position = Vector3.Lerp(heldChunk.position, hover, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        heldChunk.Rotate(Vector3.up, 38f * Time.unscaledDeltaTime, Space.World);
    }

    void MovePlayer(Vector3 delta)
    {
        if (body != null && body.enabled) body.Move(delta);
        else transform.position += delta;
    }

    void FaceFlat(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    void CreateVisuals()
    {
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null) lineMaterial = new Material(shader) { name = "Runtime_BipolarTether" };

        GameObject ring = new GameObject("EnergyTether_Reticle");
        ring.transform.SetParent(transform, false);
        reticle = ring.AddComponent<LineRenderer>();
        ConfigureLine(reticle, .04f, true);
        reticle.positionCount = 48;
        reticle.startColor = reticle.endColor = new Color(1f, .05f, .04f, .95f);
        reticle.enabled = false;

        for (int i = 0; i < beams.Length; i++)
        {
            GameObject beam = new GameObject("EnergyTether_Beam_" + i);
            beam.transform.SetParent(transform, false);
            beams[i] = beam.AddComponent<LineRenderer>();
            ConfigureLine(beams[i], i >= 2 ? beamWidth * .5f : beamWidth * 1.2f, false);
            beams[i].positionCount = Mathf.Max(5, beamSegments);
            beams[i].colorGradient = CreateBeamGradient(i % 2 == 0);
            beams[i].widthCurve = new AnimationCurve(new Keyframe(0,.25f),new Keyframe(.12f,1f),new Keyframe(.85f,.7f),new Keyframe(1,.12f));
            if(i>=2) beams[i].startColor = beams[i].endColor = new Color(1f, .96f, 1f, 1f);
            beams[i].enabled = false;
            if (i < 2) beam.AddComponent<LightningFilamentBundle>().Initialize(beams[i], 22, .19f);
        }
    }

    void ConfigureLine(LineRenderer line, float width, bool loop)
    {
        line.useWorldSpace = true;
        line.loop = loop;
        line.widthMultiplier = width;
        line.numCornerVertices = 3;
        line.numCapVertices = 3;
        line.sharedMaterial = lineMaterial;
    }

    static Gradient CreateBeamGradient(bool redFirst)
    {
        Gradient gradient = new Gradient();
        Color red = new Color(1f, .035f, .04f, 1f);
        Color blue = new Color(.02f, .35f, 1f, 1f);
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(redFirst ? red : blue, 0f),
                new GradientColorKey(Color.white, .48f),
                new GradientColorKey(redFirst ? blue : red, 1f)
            },
            new[] { new GradientAlphaKey(.95f, 0f), new GradientAlphaKey(1f, .5f), new GradientAlphaKey(.85f, 1f) });
        return gradient;
    }

    void UpdateReticle(AimPoint point, bool visible)
    {
        if (reticle == null) return;
        reticle.enabled = visible;
        if (!visible) { SetBeams(false); return; }
        Vector3 normal = point.Normal.sqrMagnitude > .001f ? point.Normal.normalized : Vector3.up;
        Vector3 tangent = Vector3.Cross(normal, Vector3.up);
        if (tangent.sqrMagnitude < .001f) tangent = Vector3.Cross(normal, Vector3.right);
        tangent.Normalize();
        Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;
        Vector3 center = point.Point + normal * .025f;
        float pulse = reticleRadius * (1f + Mathf.Sin(Time.unscaledTime * 8f) * .08f);
        for (int i = 0; i < reticle.positionCount; i++)
        {
            float angle = i / (float)reticle.positionCount * Mathf.PI * 2f;
            reticle.SetPosition(i, center + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * pulse);
        }
        Color color = selectionLocked ? new Color(1f, .8f, .12f, 1f) : new Color(1f, .04f, .035f, .95f);
        reticle.startColor = reticle.endColor = color;
        if (selectionLocked && look == TetherLook.Energy) UpdateBeams(point.Point);
        else SetBeams(false);
    }

    void SetBeams(bool enabled)
    {
        bool energy = enabled && look == TetherLook.Energy;
        foreach (LineRenderer beam in beams) if (beam != null) beam.enabled = energy;
        if (!enabled && rope != null) rope.Hide();
        BeamHum(energy);
    }

    // 電光牽引線出現時，一直有劈哩啪啦的電流聲（線消失、或換成繩子外觀就停）
    AudioSource beamHum;
    void BeamHum(bool on)
    {
        if (on)
        {
            if (beamHum == null) { beamHum = CalligraphyAudio.AttachLoop(gameObject, "SFX/Ink/tether_crackle_loop", .3f, 1f, .3f, 40f); return; }
            if (!beamHum.isPlaying) beamHum.Play();
        }
        else if (beamHum != null && beamHum.isPlaying) beamHum.Stop();
    }

    void UpdateBeams(Vector3 targetPoint)
    {
        if (look == TetherLook.Rope)
        {
            // 繩子拉直、鉤爪插在勾住的地方（方向維持勾住那一刻）
            if (rope != null) rope.Show(targetPoint, hookBiteDir.sqrMagnitude > .5f ? hookBiteDir : targetPoint - rope.HandPoint, 0f);
            return;
        }
        SetBeams(true);
        Vector3 fallbackLeft = transform.position + transform.up * 1.25f - transform.right * .25f;
        Vector3 fallbackRight = transform.position + transform.up * 1.25f + transform.right * .25f;
        UpdateBeamPair(0, leftHand != null ? leftHand.position : fallbackLeft, targetPoint, -1f);
        UpdateBeamPair(1, rightHand != null ? rightHand.position : fallbackRight, targetPoint, 1f);
    }

    void UpdateBeamPair(int side, Vector3 start, Vector3 end, float phase)
    {
        Vector3 direction = end - start;
        Vector3 sideAxis = Vector3.Cross(direction.normalized, aimCamera != null ? aimCamera.transform.forward : Vector3.forward);
        if (sideAxis.sqrMagnitude < .001f) sideAxis = transform.right;
        sideAxis.Normalize();
        Vector3 upAxis = Vector3.Cross(direction.normalized, sideAxis).normalized;
        int count = Mathf.Max(5, beamSegments);
        for (int layer = 0; layer < 2; layer++)
        {
            LineRenderer line = beams[side + layer * 2];
            line.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                float envelope = Mathf.Sin(u * Mathf.PI);
                // Hold branching contours briefly rather than boiling every frame.
                float tick = Mathf.Floor(Time.unscaledTime * 22f);
                float noiseA = Mathf.PerlinNoise(i * .73f + side * 7f, tick*.37f) * 2f - 1f;
                float noiseB = Mathf.PerlinNoise(i * 1.17f + 14f, tick*.41f + side * 5f) * 2f - 1f;
                // Core and colored envelope share the same path so they read as one bolt.
                float amount = beamJitter * .65f;
                Vector3 point = Vector3.Lerp(start, end, u) + (sideAxis * noiseA + upAxis * noiseB) * amount * envelope;
                line.SetPosition(i, point);
            }
        }
    }

    void OnGUI()
    {
        if (failurePending || Time.unscaledTime<feedbackUntil)
        {
            float width = Mathf.Min(640f, Screen.width - 24f);
            var rect = new Rect((Screen.width-width)*.5f, Screen.height*.4f, width, 64f);
            using (GameUI.PaperPanel(rect))
                GUI.Label(rect, feedback, new GUIStyle(GameUI.Center) { wordWrap = true });
        }
        if (!aiming || failurePending) return;
        PadInput.DrawPointer();
        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        string N(GameAction a) => InputBindings.DisplayName(a, true);
        string text = PadInput.UsingPadRecently
            ? aimingThrowDestination
                ? $"浮空地塊：{N(GameAction.AimConfirm)} 指定投擲位置　{InputBindings.PadName("buttonEast")} 取消"
                : padThrow
                    ? $"按住 {N(GameAction.AimConfirm)} 推右搖桿再放開甩出（沒推就往前甩）"
                    : $"右搖桿對準目標　{N(GameAction.Tether)} 拉自己過去　{N(GameAction.BowAim)} 把目標拉過來　{N(GameAction.AimConfirm)} 甩出去"
            : aimingThrowDestination
            ? "浮空地塊：左鍵指定投擲位置　Esc 取消"
            : selectionLocked
                ? "已鎖定：任意位置按住左鍵甩動後放開　滾輪↑ 拉自己／↓ 拉目標"
                : "第一次左鍵只鎖定目標　游標移到左右邊緣可轉視角";
        // 跟選單、拿到物品的提示同一塊布：字自動變成墨色的標楷體（圖載不到時是深色面板）
        // 放在畫面上方：下方是 Boss 血條和對話框，提示會被蓋住
        var hintRect = new Rect(Screen.width * .5f - 270f, 18f, 540f, 42f);
        using (GameUI.PaperPanel(hintRect))
            GUI.Label(hintRect, text, style);
    }

    void OnDisable()
    { CancelForExternalTransition(); BeamHum(false); }

    public void CancelForExternalTransition()
    {
        StopAllCoroutines();
        if (aiming) EndAiming(true);
        if (activeMotion) activeMotion.Release(Vector3.zero,false);
        activeMotion=null; executing=false; dragging=false;
        if (pullingPlayerControls && movement) movement.inputEnabled=playerInputBeforePull;
        pullingPlayerControls=false;
        PlayerLoadout.Unholster(this);
        SetBeams(false);
        UpdateReticle(default, false);
    }

    // Read-only integration point for the ink arena's W-intent ledge climb.
    public bool IsPullingPlayer => pullingPlayerControls;

    void OnDestroy()
    {
        if (lineMaterial != null) Destroy(lineMaterial);
    }
}
