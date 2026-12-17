using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class VoidRendSkillDemo
{
    enum PreviewSkill { None, VoidRend, CatPounce, CrescentDash, SkyfallCross }

    [Header("Target selection and practice movement")]
    [Range(0.01f, 0.15f)] public float targetingTimeScale = 0.035f;
    [Min(1f)] public float targetingTimeout = 5f;
    [Min(1f)] public float previewMoveSpeed = 4.2f;
    [Min(90f)] public float previewTurnSpeed = 720f;
    public bool followCasterOutsideSkills = true;

    [Header("Shared skill combat")]
    [Min(0f)] public float targetSkillDamage = 500f;
    [Min(0f)] public float voidRendDamage = 1400f;
    [Min(0f)] public float voidRendDashDamage = 100f;

    struct TargetSelection
    {
        public VoidRendTargetable marker;
        public Collider collider;
        public Vector3 localPoint;
        public Vector3 localNormal;

        public bool IsValid => marker != null;
        public Vector3 WorldPoint => collider != null ? collider.transform.TransformPoint(localPoint) : marker != null ? marker.AimPosition : Vector3.zero;
        public Vector3 WorldNormal => collider != null ? collider.transform.TransformDirection(localNormal).normalized : Vector3.up;
    }

    PreviewSkill pendingSkill;
    int calligraphyCast, calligraphyHit, calligraphySkill;
    VoidRendTargetable hoveredTarget;
    TargetSelection hoveredSelection;
    TargetSelection lockedSelection;
    LineRenderer targetingReticle;
    float targetingStarted;
    float timeScaleBeforeTargeting = 1f;
    Vector3 cameraFollowOffset;
    Vector3 cameraLookOffset;
    PlayerWeaponPresenter weaponPresenter;
    ThirdPersonController practiceController;
    CharacterController practiceBody;
    ThirdPersonCamera practiceOrbitCamera;
    PlayerVisualAnimator practiceAnimatorDriver;
    bool practiceControlsSuspended;

    bool IsTargeting => pendingSkill != PreviewSkill.None;

    void InitializeTargetingAndMovement()
    {
        if (caster == null) return;
        weaponPresenter = caster.GetComponentInChildren<PlayerWeaponPresenter>(true);
        if (casterAnimator == null) casterAnimator = caster.GetComponentInChildren<Animator>(true);
        practiceController = caster.GetComponent<ThirdPersonController>();
        practiceBody = caster.GetComponent<CharacterController>();
        practiceAnimatorDriver = caster.GetComponent<PlayerVisualAnimator>();
        if (skillCamera != null)
        {
            cameraFollowOffset = skillCamera.transform.position - caster.position;
            cameraLookOffset = Vector3.up * 1.25f;
            practiceOrbitCamera = skillCamera.GetComponent<ThirdPersonCamera>();
            if (practiceOrbitCamera != null)
            {
                practiceOrbitCamera.target = caster;
                practiceOrbitCamera.targetOffset = Vector3.up * 1.35f;
                practiceOrbitCamera.distance = Mathf.Clamp(cameraFollowOffset.magnitude, 4.5f, 7f);
                practiceOrbitCamera.SnapToTarget();
            }
        }
        if (practiceController != null && skillCamera != null)
            practiceController.cameraTransform = skillCamera.transform;
        CreateTargetingReticle();
    }

    [Header("技能接招緩衝")]
    [Range(.05f, .3f)] public float skillInputBufferSeconds = .16f;
    CombatInputBuffer skillInputBuffer;
    PreviewSkill queuedPreviewSkill;

    void UpdatePreviewInputAndTargeting()
    {
        TickPadShoulderChord();   // 手把 L1 + R1 一起按（每幀都要偵測，才知道什麼時候放開）
        if(RangeInputSettings.InputBlocked || InputBindings.ActionsSuppressedThisFrame) { skillInputBuffer.Clear(); return; }
        if(CalligraphyPaintingWorld.BlocksTether)
        {
            if(IsTargeting)CancelTargeting();
            if(charging)CancelCharge();
            SetPadVoidRendArmed(false);
            return;
        }
        if (Keyboard.current == null && !PadInput.Connected) return;
        if (Time.timeScale <= 0f) return;

        // 技能 1：按住 1 蓄力（蓄力中會鎖住跳躍 / 翻滾，所以要在下面的 ActionsLocked 檢查之前處理）
        if (charging)
        {
            UpdateCharge();
            return;
        }

        if (IsTargeting)
        {
            UpdateTargetSelection();
            return;
        }

        if (!playing)
        {
            // Dialogue/shop already owns movement input and the number keys.
            if (GameUI.OverlayOpen || (practiceController != null &&
                (!practiceController.inputEnabled || practiceController.ActionsLocked || practiceController.IsStunned)))
            { skillInputBuffer.Clear(); return; }
            PreviewSkill pressedSkill = PressedTargetSkill();
            if (pressedSkill != PreviewSkill.None)
            {
                queuedPreviewSkill = pressedSkill;
                skillInputBuffer.Queue(skillInputBufferSeconds);
            }
            var melee = practiceController ? practiceController.GetComponent<PlayerCombat>() : null;
            if (practiceController && (practiceController.IsRolling || melee && !melee.CanDodgeCancel)) return;
            if (skillInputBuffer.Pending)
            {
                skillInputBuffer.Clear();
                BeginTargeting(queuedPreviewSkill);
                return;
            }
            // 技能 1：鍵盤固定「按住 1 蓄力、左鍵出招」
            // 技能 2~4：預設 2~4 / 手把十字鍵 ← → ↓，可以在暫停選單「設定」裡改
            // 手把：L1 + R1 一起按（或十字鍵 ↑）選技能 1 → 放開 → 按住 L1 蓄力瞄準 → R1 發射（見 VoidRendCharge）
            if (Keyboard.current != null && InputBindings.KeyboardEnabled && Keyboard.current.digit1Key.wasPressedThisFrame) { SetPadVoidRendArmed(false); if (PlayerSkillAvailability.TryUse()) BeginCharge(); }
            else if (UpdatePadVoidRendSelection()) { }
            else if (PressedTargetSkill() is var skill && skill != PreviewSkill.None) BeginTargeting(skill);
            else UpdatePracticeMovement();
        }
    }

    /// <summary>這一幀按了哪個指定技（技能 2~4）；InputBindings.Retired 拿掉的技能不算</summary>
    static PreviewSkill PressedTargetSkill()
    {
        foreach (var (a, s) in new[] { (GameAction.Skill2, PreviewSkill.CatPounce), (GameAction.Skill3, PreviewSkill.CrescentDash), (GameAction.Skill4, PreviewSkill.SkyfallCross) })
            if (!InputBindings.Retired(a) && InputBindings.Pressed(a)) return s;
        return PreviewSkill.None;
    }

    void UpdatePracticeMovement()
    {
        if (caster == null || skillCamera == null) return;
        // 靶場有正式關卡同款的 ThirdPersonController 時，移動、重力和空白跳躍都交給它。
        if (practiceController != null) return;

        Vector2 input = Vector2.zero;
        if (Keyboard.current.wKey.isPressed) input.y += 1f;
        if (Keyboard.current.sKey.isPressed) input.y -= 1f;
        if (Keyboard.current.dKey.isPressed) input.x += 1f;
        if (Keyboard.current.aKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input, 1f);

        Vector3 forward = Vector3.ProjectOnPlane(skillCamera.transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(skillCamera.transform.right, Vector3.up).normalized;
        Vector3 move = forward * input.y + right * input.x;
        if (move.sqrMagnitude > 0.001f)
        {
            caster.position += move.normalized * (previewMoveSpeed * Time.deltaTime);
            caster.rotation = Quaternion.RotateTowards(caster.rotation, Quaternion.LookRotation(move), previewTurnSpeed * Time.deltaTime);
        }

        if (casterAnimator != null)
        {
            casterAnimator.SetBool("Grounded", true);
            casterAnimator.SetFloat("VerticalSpeed", 0f);
            casterAnimator.SetFloat("Speed", input.magnitude * 0.82f, 0.09f, Time.deltaTime);
        }
    }

    void UpdatePracticeCamera()
    {
        if (!followCasterOutsideSkills || playing || IsTargeting || skillCamera == null || caster == null) return;
        // 有 ThirdPersonCamera 時由滑鼠環繞鏡頭；下面只保留舊場景的固定鏡頭 fallback。
        // Disabled by dialogue/menu is still an owned camera, not a legacy preview camera.
        if (practiceOrbitCamera != null) return;
        Vector3 desired = caster.position + cameraFollowOffset;
        skillCamera.transform.position = Vector3.Lerp(skillCamera.transform.position, desired, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        Quaternion look = Quaternion.LookRotation(caster.position + cameraLookOffset - skillCamera.transform.position, Vector3.up);
        skillCamera.transform.rotation = Quaternion.Slerp(skillCamera.transform.rotation, look, 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime));
    }

    void BeginTargeting(PreviewSkill skill)
    {
        if(!PlayerSkillAvailability.TryUse())return;
        if (!playing && skill != PreviewSkill.None && !SkillGauge.TryBegin(this)) return;   // 技能條沒滿
        if (playing || skill == PreviewSkill.None || Time.timeScale <= 0f ||
            !SkillAimCancellation.Register(CancelTargeting)) return;
        pendingSkill = skill;
        targetingStarted = Time.unscaledTime;
        timeScaleBeforeTargeting = CombatHitStop.CaptureTimeScale();
        Time.timeScale = targetingTimeScale;
        Time.fixedDeltaTime = fixedDeltaStart * targetingTimeScale;
        SetTargetingControls(true);
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        PadInput.CenterPointer(); // 用手把瞄準時，準心從畫面中央開始
        hoveredSelection = FindTargetUnderPointer();
        hoveredTarget = hoveredSelection.marker;
        UpdateTargetingReticle(hoveredSelection);
        Stage = "Targeting " + skill;
    }

    void UpdateTargetSelection()
    {
        if(!PlayerSkillAvailability.TryUse()){CancelTargeting();return;}
        if (practiceOrbitCamera != null)
            practiceOrbitCamera.PanFromScreenEdge(PadInput.PointerPosition, Time.unscaledDeltaTime);
        hoveredSelection = FindTargetUnderPointer();
        hoveredTarget = hoveredSelection.marker;
        UpdateTargetingReticle(hoveredSelection);
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame || PadInput.CancelPressed) // 手把 B 取消
        {
            SkillAimCancellation.CancelForEscape();
            return;
        }
        if (Time.unscaledTime - targetingStarted >= targetingTimeout)
        {
            CancelTargeting();
            return;
        }

        if (PadInput.PointerPressed && hoveredTarget != null) // 滑鼠左鍵 / 手把 X、RT
        {
            PreviewSkill selectedSkill = pendingSkill;
            calligraphyCast = CalligraphyAttackContext.NewCast();
            calligraphySkill = (int)selectedSkill;
            calligraphyHit = 0;
            Transform selectedTarget = hoveredTarget.transform;
            lockedSelection = hoveredSelection;
            RestoreTargetingTime();
            pendingSkill = PreviewSkill.None;
            UpdateTargetingReticle(default);
            target = selectedTarget;
            PrepareSkillOrigin();
            SuspendPracticeControlsForSkill();
            SkillGauge.Consume(this);           // 真的放出去了：技能條用掉
            SkillDamageCap.BeginCast(this);

            switch (selectedSkill)
            {
                case PreviewSkill.VoidRend: if (!TrySpearUltimate()) StartCoroutine(GuardedSequence(PlaySequence())); break;
                case PreviewSkill.CatPounce: StartCoroutine(PlayCatPounce()); break;
                case PreviewSkill.CrescentDash: StartCoroutine(PlayCrescentDash()); break;
                case PreviewSkill.SkyfallCross: StartCoroutine(PlaySkyfallCross()); break;
            }
        }
    }

    TargetSelection FindTargetUnderPointer()
    {
        return FindTargetAt(PadInput.PointerPosition, 72f); // 滑鼠位置，或手把右搖桿推動的準心
    }

    /// <summary>畫面上 pointer 這個點對到的目標（先用射線，沒打到就找畫面上 pixels 像素內最近的目標）</summary>
    TargetSelection FindTargetAt(Vector2 pointer, float pixels)
    {
        // Outside actors remain in the scene but are not part of the player's painting space.
        if (CalligraphyPaintingWorld.BlocksTether) return default;
        if (skillCamera == null) return default;
        Ray ray = skillCamera.ScreenPointToRay(pointer);
        RaycastHit[] hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (caster != null && hit.transform.IsChildOf(caster)) continue;
            VoidRendTargetable marker = hit.transform.GetComponentInParent<VoidRendTargetable>();
            if (marker == null)
            {
                // 正式關卡的既有敵人已經用 IDamageable，無須逐隻手動加靶場標記。
                // 第一次被滑鼠指到時補上輕量標記，之後即可共用鎖定框與受擊動畫。
                IDamageable damageable = hit.transform.GetComponentInParent<IDamageable>();
                if (damageable != null && !damageable.IsDead && damageable is Component owner)
                    marker = owner.GetComponent<VoidRendTargetable>() ?? owner.gameObject.AddComponent<VoidRendTargetable>();
            }
            if (marker != null)
            {
                return new TargetSelection
                {
                    marker = marker,
                    collider = hit.collider,
                    localPoint = hit.collider.transform.InverseTransformPoint(hit.point),
                    localNormal = hit.collider.transform.InverseTransformDirection(hit.normal).normalized
                };
            }
        }

        // 小型或沒有完整碰撞器的互動物件，仍可用畫面上的最近標記選取。
        VoidRendTargetable best = null;
        float bestPixels = pixels;
        foreach (VoidRendTargetable marker in FindObjectsByType<VoidRendTargetable>(FindObjectsInactive.Exclude))
        {
            IDamageable damageable = marker.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsDead) continue;
            Vector3 screen = skillCamera.WorldToScreenPoint(marker.AimPosition);
            if (screen.z <= 0f) continue;
            float dist = Vector2.Distance(pointer, new Vector2(screen.x, screen.y));
            if (dist < bestPixels) { bestPixels = dist; best = marker; }
        }
        return new TargetSelection { marker = best };
    }

    void CreateTargetingReticle()
    {
        if (targetingReticle != null) return;
        GameObject go = new GameObject("VoidRend_TargetReticle");
        go.transform.SetParent(effectsRoot != null ? effectsRoot : transform, false);
        targetingReticle = go.AddComponent<LineRenderer>();
        targetingReticle.useWorldSpace = true;
        targetingReticle.loop = true;
        targetingReticle.positionCount = 48;
        targetingReticle.widthMultiplier = .035f;
        targetingReticle.numCornerVertices = 3;
        targetingReticle.sharedMaterial = slashMaterial;
        targetingReticle.startColor = new Color(1f, .04f, .025f, .98f);
        targetingReticle.endColor = targetingReticle.startColor;
        targetingReticle.enabled = false;
    }

    /// <summary>瞄準提示：被對到的敵人整個身體變紅（可以攻擊）；技能 1 蓄滿時鮮紅閃爍、還在蓄力時淡紅。原本貼在身上的小圓圈不再顯示</summary>
    void UpdateTargetingReticle(TargetSelection selection)
    {
        bool aiming = (IsTargeting || charging) && selection.IsValid;
        if (aiming) VoidRendAimHighlight.Show(selection.marker.transform, !charging || chargeFull);
        else VoidRendAimHighlight.Clear();
        if (targetingReticle != null) targetingReticle.enabled = false;
    }

    void CancelTargeting()
    {
        pendingSkill = PreviewSkill.None;
        hoveredTarget = null;
        hoveredSelection = default;
        UpdateTargetingReticle(default);
        RestoreTargetingTime();
        SetTargetingControls(false);
        Stage = "Ready";
    }

    void RestoreTargetingTime()
    {
        SkillAimCancellation.Release(CancelTargeting);
        Time.timeScale = timeScaleBeforeTargeting;
        Time.fixedDeltaTime = fixedDeltaStart;
    }

    void SetTargetingControls(bool targeting)
    {
        if (practiceController != null)
        {
            if (targeting) practiceController.GetComponent<PlayerCombat>()?.CancelTransientActions();
            practiceController.inputEnabled = !targeting;
        }
        if (practiceOrbitCamera != null)
        {
            practiceOrbitCamera.enabled = !targeting;
            if (!targeting)
            {
                practiceOrbitCamera.target = caster;
                practiceOrbitCamera.SnapToTarget();
            }
        }
        if (!targeting)
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    PlayerHealth castProtected;

    /// <summary>
    /// 施放技能（虛空連斬、技能 2~4）從出招到收招都無敵：PlayerHealth.TakeDamage 會擋掉所有傷害，
    /// 蝠群襲擊、護體蝙蝠、Boss 的招式都打不到。用 caster 當 owner，跟前搖的 SetWindupInvulnerability（owner = this）分開。
    /// </summary>
    void SetCastInvulnerability(bool value)
    {
        if (value && castProtected == null && caster) castProtected = caster.GetComponent<PlayerHealth>();
        if (castProtected) castProtected.SetSkillInvulnerability(caster ? (Object)caster : this, value);
        if (!value) castProtected = null;
    }

    void SuspendPracticeControlsForSkill()
    {
        if (practiceControlsSuspended) return;
        practiceControlsSuspended = true;
        SetCastInvulnerability(true);   // 大招整段無敵（蝙蝠、Boss 招式都打不到），收招時解除
        if (practiceController != null)
        {
            practiceController.inputEnabled = false;
            practiceController.ResetMotion();
            practiceController.enabled = false;
        }
        if (practiceBody != null) practiceBody.enabled = false;
        if (practiceAnimatorDriver != null) practiceAnimatorDriver.enabled = false;
        if (practiceOrbitCamera != null) practiceOrbitCamera.enabled = false;
    }

    /// <summary>收招結束前把玩家鏡頭打開（放在角色背後），讓技能鏡頭可以混過去。沒有玩家鏡頭就回傳 false</summary>
    bool BeginCameraHandoff()
    {
        cameraHandedOff = false;
        cameraHandoffWeight = 0f;
        if (practiceOrbitCamera == null || caster == null) return false;
        practiceOrbitCamera.target = caster;
        practiceOrbitCamera.yaw = caster.eulerAngles.y;
        practiceOrbitCamera.pitch = Mathf.Clamp(practiceOrbitCamera.pitch, 5f, 20f);
        practiceOrbitCamera.enabled = true;
        practiceOrbitCamera.SnapToTarget();
        cameraHandoffPivot = caster.position + Vector3.up * .4f;
        cameraHandedOff = true;
        return true;
    }

    void RestorePracticeControlsAfterSkill()
    {
        practiceControlsSuspended = false;
        SetCastInvulnerability(false);
        if (practiceBody != null) practiceBody.enabled = true;
        if (practiceController != null)
        {
            practiceController.enabled = true;
            practiceController.inputEnabled = true;
            practiceController.ResetMotion();
        }
        if (practiceAnimatorDriver != null) practiceAnimatorDriver.enabled = true;
        if (practiceOrbitCamera != null)
        {
            practiceOrbitCamera.target = caster;
            practiceOrbitCamera.enabled = true;
            // 收招時已經交接過（鏡頭已經在跟了）就不要再瞬間對準，不然會跳一下
            if (!cameraHandedOff) practiceOrbitCamera.SnapToTarget();
            cameraHandedOff = false;
        }
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void PrepareSkillOrigin()
    {
        if (caster == null) return;
        casterStartPosition = caster.position;
        casterStartRotation = caster.rotation;
        if (skillCamera != null)
        {
            cameraStartPosition = skillCamera.transform.position;
            cameraStartRotation = skillCamera.transform.rotation;
            cameraStartFov = skillCamera.fieldOfView;
            cameraFollowOffset = cameraStartPosition - casterStartPosition;
        }
    }

    IEnumerator PlayCatPounce()
    {
        SuspendPracticeControlsForSkill();
        playing = true;
        cinematicCamera = false;
        Vector3 origin = casterStartPosition;
        Quaternion originRotation = casterStartRotation;
        SetStage("CatPounceCharge");
        if (casterAnimator != null) casterAnimator.CrossFadeInFixedTime("Jump", 0.08f, 0, 0f);
        SpawnRing(origin + Vector3.up * 0.08f, 0.2f, 1.45f, 0.07f, 0.55f, cyan);
        yield return Wait(0.22f);

        if (weaponPresenter) weaponPresenter.BeginSkillDraw();
        SetStage("CatPounceLeap");
        Vector3 leapStart = caster.position;
        for (float t = 0f; t < 0.42f; t += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(t / 0.42f);
            Vector3 liveAim = TargetAimPosition();
            Vector3 flatDirection = Vector3.ProjectOnPlane(liveAim - leapStart, Vector3.up).normalized;
            Vector3 destination = liveAim - flatDirection * 1.05f;
            destination.y = origin.y;
            caster.position = Vector3.Lerp(leapStart, destination, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 1.25f);
            FaceCurrentTarget();
            yield return null;
        }

        SetStage("CatPounceDoubleCut");
        PlaySwordAnimation(0);
        EmitSkillCut(-1f);
        HitCurrentTarget();
        yield return Wait(0.42f);
        PlaySwordAnimation(1);
        EmitSkillCut(1f);
        HitCurrentTarget();
        yield return Wait(0.42f);

        SetStage("CatPounceReturn");
        Vector3 returnStart = caster.position;
        if (casterAnimator != null) casterAnimator.CrossFadeInFixedTime("Jump", 0.08f, 0, 0f);
        for (float t = 0f; t < 0.46f; t += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(t / 0.46f);
            caster.position = Vector3.Lerp(returnStart, origin, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 1.05f);
            Vector3 direction = origin - caster.position; direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f) caster.rotation = Quaternion.LookRotation(direction);
            yield return null;
        }
        FinishStandaloneSkill(origin, originRotation);
    }

    IEnumerator PlayCrescentDash()
    {
        SuspendPracticeControlsForSkill();
        playing = true;
        Vector3 origin = casterStartPosition;
        Quaternion originRotation = casterStartRotation;
        if (weaponPresenter) weaponPresenter.BeginSkillDraw();
        SetStage("CrescentDash");
        Vector3 start = caster.position;
        PlaySwordAnimation(0);
        for (float t = 0f; t < 0.36f; t += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(t / 0.36f);
            Vector3 aim = TargetAimPosition();
            Vector3 direction = Vector3.ProjectOnPlane(aim - start, Vector3.up).normalized;
            Vector3 destination = aim + direction * 1.2f; destination.y = origin.y;
            caster.position = Vector3.Lerp(start, destination, Mathf.SmoothStep(0f, 1f, u));
            FaceCurrentTarget();
            yield return null;
        }
        FracturedCut(start + Vector3.up, caster.position + Vector3.up, 0.09f, 1.4f, true);
        SpawnArc(TargetAimPosition(), Quaternion.LookRotation(caster.forward), 2.8f, -125f, 70f, .075f, .45f, cyan);
        SpawnSlashPair(TargetAimPosition(), caster.forward, 9f, .04f, .65f, pale);
        PunchCamera(.38f, 4f);
        SpawnRing(TargetAimPosition(), 0.15f, 2.5f, 0.09f, 0.7f, pale);
        HitCurrentTarget();
        yield return Wait(0.5f);
        FinishStandaloneSkill(caster.position, caster.rotation, false);
    }

    IEnumerator PlaySkyfallCross()
    {
        SuspendPracticeControlsForSkill();
        playing = true;
        Vector3 origin = casterStartPosition;
        Quaternion originRotation = casterStartRotation;
        if (weaponPresenter) weaponPresenter.BeginSkillDraw();
        SetStage("SkyfallRise");
        if (casterAnimator != null) casterAnimator.CrossFadeInFixedTime("Jump", 0.06f, 0, 0f);
        Vector3 start = caster.position;
        Vector3 above = TargetAimPosition() + Vector3.up * 4.2f;
        for (float t = 0f; t < 0.42f; t += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(t / 0.42f);
            above = TargetAimPosition() + Vector3.up * 4.2f;
            caster.position = Vector3.Lerp(start, above, Mathf.SmoothStep(0f, 1f, u));
            FaceCurrentTarget();
            yield return null;
        }
        SetStage("SkyfallCrossCut");
        PlaySwordAnimation(1);
        Vector3 impact = TargetAimPosition();
        Vector3 crossAxis = skillCamera != null ? skillCamera.transform.right : caster.right;
        SpawnSlashPair(impact, (crossAxis + Vector3.up).normalized, 8f, .055f, .75f, pale);
        SpawnSlashPair(impact, (-crossAxis + Vector3.up).normalized, 8f, .055f, .75f, cyan);
        SpawnRing(impact, .2f, 3.5f, .055f, .4f, pale);
        FracturedCut(impact + new Vector3(-2f, 2f, 0f), impact + new Vector3(2f, -1.2f, 0f), 0.12f, 1.6f, true);
        FracturedCut(impact + new Vector3(2f, 2f, 0f), impact + new Vector3(-2f, -1.2f, 0f), 0.12f, 1.6f, true);
        SpawnParticles(impact, 72, 1.1f, 10f, 0.025f, 0.11f, cyan);
        PunchCamera(0.65f, 7f);
        HitCurrentTarget();
        yield return Wait(0.3f);
        caster.position = origin;
        FinishStandaloneSkill(origin, originRotation);
    }

    Vector3 TargetAimPosition()
    {
        if (target == null) return caster.position + caster.forward * 2f;
        if (lockedSelection.IsValid && lockedSelection.marker != null && lockedSelection.marker.transform == target)
            return lockedSelection.WorldPoint;
        VoidRendTargetable marker = target.GetComponent<VoidRendTargetable>();
        return marker != null ? marker.AimPosition : target.position + Vector3.up;
    }

    void FaceCurrentTarget()
    {
        Vector3 direction = TargetAimPosition() - caster.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f) caster.rotation = Quaternion.LookRotation(direction.normalized);
    }

    void PlaySwordAnimation(int side)
    {
        // 短版程序化袈裟斬：只有抬刀、斜切、極短收勢，不再把長動畫整段加速播放。
        proceduralSlashSide = side;
        proceduralSlashStarted = FinisherClock;
    }

    void EmitSkillCut(float side)
    {
        Vector3 center = TargetAimPosition();
        Vector3 horizontal = skillCamera != null ? skillCamera.transform.right : caster.right;
        Vector3 vertical = Vector3.up * (1.25f * side);
        SpawnArc(center, Quaternion.LookRotation(caster.forward) * Quaternion.Euler(0,0,side*35f), 2f, -100f, 80f, .07f, .32f, cyan);
        SpawnSlashPair(center, (horizontal + Vector3.up * side * .65f).normalized, 5f, .035f, .5f, pale);
        FracturedCut(center - horizontal * 1.7f - vertical, center + horizontal * 1.7f + vertical, 0.085f, 1.25f, true);
        SpawnParticles(center, 24, 0.75f, 6f, 0.018f, 0.07f, pale);
        PunchCamera(0.28f, 2f);
    }

    void HitCurrentTarget()
    {
        if (target == null) return;
        if (CalligraphyAttackContext.Evades(target, calligraphyCast, calligraphySkill)) return;
        target.GetComponent<VoidRendTargetable>()?.PlayHitReaction();
        DamageCurrentTarget(targetSkillDamage);
    }

    void DamageCurrentTarget(float amount)
    {
        if(target && !CalligraphyWorldIsolation.Allows(target))return;
        if (target == null || amount <= 0f) return;
        IDamageable damageable = target.GetComponentInParent<IDamageable>();
        if (damageable == null || damageable.IsDead) return;
        float dealt;
        using (CalligraphyAttackContext.Enter(calligraphyCast, calligraphySkill, ++calligraphyHit))
            dealt = SkillDamageCap.Deal(this, damageable, amount, TargetAimPosition());   // 強敵的技能傷害上限
        if (dealt > 0f) PadRumble.Hit(1.2f);   // 手把震動
    }

    void FinishStandaloneSkill(Vector3 position, Quaternion rotation, bool sheathe = true)
    {
        caster.position = position;
        caster.rotation = rotation;
        if (casterAnimator != null) casterAnimator.CrossFadeInFixedTime("Idle", 0.16f, 0, 0f);
        if (weaponPresenter) weaponPresenter.EndSkillDraw(sheathe);
        playing = false;
        cinematicCamera = false;
        Stage = "Ready";
        CompletedRuns++;
        RestorePracticeControlsAfterSkill();
    }

    /// <summary>畫面下方的操作說明要不要展開（平常收起來，按 F1 / 手把 View 鍵切換）</summary>
    static bool controlsExpanded;
    static int controlsToggledFrame = -1;

    /// <summary>操作說明的技能那一行；暫時拿掉的技能（InputBindings.Retired）、手把沒綁的技能不列出來</summary>
    static string SkillHelpLine(bool pad, System.Func<GameAction, string> N)
    {
        if (!pad)
        {
            var kb = new System.Text.StringBuilder("1：虛空連斬（按住蓄力、左鍵出招）　");
            bool any = false;
            foreach (var (a, name) in new[] { (GameAction.Skill2, "貓躍雙斬"), (GameAction.Skill3, "月弧突進"), (GameAction.Skill4, "空中十字斬") })
                if (!InputBindings.Retired(a)) { kb.Append($"{N(a)}：{name}　"); any = true; }
            if (any) kb.Append("（技能需滑鼠選取）");
            return kb.ToString();
        }
        var line = new System.Text.StringBuilder();
        string L1 = InputBindings.PadName("leftShoulder"), R1 = InputBindings.PadName("rightShoulder");
        line.Append($"{L1}+{R1} 一起按選虛空連斬 → 按住 {L1} 蓄力、{R1} 出招　");
        bool others = false;
        foreach (var (a, name) in new[] { (GameAction.Skill2, "貓躍雙斬"), (GameAction.Skill3, "月弧突進"), (GameAction.Skill4, "空中十字斬") })
            if (!InputBindings.Retired(a) && !string.IsNullOrEmpty(InputBindings.PadPath(a))) { line.Append($"{N(a)}：{name}　"); others = true; }
        if (others) line.Append($"（右搖桿瞄準、{N(GameAction.AimConfirm)} 確認、{InputBindings.PadName("buttonEast")} 取消）");
        return line.ToString();
    }

    void DrawTargetingUI()
    {
        GUI.depth = -1100;
        GUIStyle controls = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            normal = { textColor = new Color(0.78f, 0.94f, 1f, 0.94f) }
        };
        // 暫停選單 / 設定畫面開著時不畫操作提示（OnGUI 會蓋在選單上面）
        if (GameUI.OverlayOpen || ControlsSettingsMenu.IsOpen) return;
        if (Event.current.type == EventType.Layout && controlsToggledFrame != Time.frameCount) // 一幀可能有好幾次 Layout，只切換一次
        {
            var kbd = UnityEngine.InputSystem.Keyboard.current;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            if ((kbd != null && kbd.f1Key.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame))
            {
                controlsExpanded = !controlsExpanded;
                controlsToggledFrame = Time.frameCount;
            }
        }
        // 跟選單、拿到物品的提示同一塊布（GameUI.PaperPanel）：範圍裡的字自動變成墨色的標楷體；圖載不到時退回深色面板
        // 左下角：跟其他角落的 HUD 一起照螢幕大小放大（GameUI.Hud，座標用 HudW / HudH）
        if (!controlsExpanded && !IsTargeting)
        {
            // 收起來時只留一個小標籤
            var tab = new GUIStyle(controls) { fontSize = 13 };
            using (GameUI.Hud())
            using (GameUI.PaperPanel(new Rect(18f, GameUI.HudH - 40f, 150f, 26f)))
                GameUI.HudLabel(new Rect(28f, GameUI.HudH - 38f, 140f, 22f), PadInput.UsingPadRecently ? "View：操作說明" : "F1：操作說明", tab);
            return;
        }
        using (GameUI.Hud())
        // 右邊留給右下角的道具格（寬 220 + 邊距 24）：放大之後才不會蓋在一起
        using (GameUI.PaperPanel(new Rect(18f, GameUI.HudH - 91f, Mathf.Min(1180f, GameUI.HudW - 290f), 67f)))
        {
            var owner=practiceController?practiceController:(Component)this;
            string sprint=RangeInputSettings.KeyName(RangeInputSettings.Binding(owner,RangeInputSettings.Action.Sprint));
            string jump=RangeInputSettings.KeyName(RangeInputSettings.Binding(owner,RangeInputSettings.Action.Jump));
            string roll=RangeInputSettings.KeyName(RangeInputSettings.Binding(owner,RangeInputSettings.Action.Roll));
            // 按鍵名稱照暫停選單「設定」裡的按鍵；最近用手把就顯示手把按鍵
            bool pad = PadInput.UsingPadRecently;
            string N(GameAction a) => InputBindings.DisplayName(a, pad);
            if (!RangeInputSettings.IsRange(owner) || pad) { sprint = N(GameAction.Sprint); jump = N(GameAction.Jump); roll = N(GameAction.Roll); }
            string moveLine = (pad ? "左搖桿 移動" : "WASD 移動") + $"　{sprint}：衝刺　{jump}：跳躍　{roll}：翻滾　{N(GameAction.Attack)}：攻擊　{N(GameAction.Block)}：格擋"
                + (RangeInputSettings.IsRange(owner) && !pad ? "　K：按鍵設定" : "　Esc / Start：暫停・設定");
            GameUI.HudLabel(new Rect(31f, GameUI.HudH - 83f, GameUI.HudW - 50f, 24f), moveLine, controls);
            GameUI.HudLabel(new Rect(31f, GameUI.HudH - 56f, GameUI.HudW - 50f, 24f),
                SkillHelpLine(pad, N), controls);
        }

        if (!IsTargeting) return;
        PadInput.DrawPointer();
        GUIStyle title = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            fontStyle = FontStyle.Bold,
            normal = { textColor = pale }
        };
        GUIStyle hint = new GUIStyle(title) { fontSize = 16, fontStyle = FontStyle.Normal };
        Rect panel = new Rect(Screen.width * 0.5f - 260f, 24f, 520f, 72f);
        using (GameUI.PaperPanel(panel))
        {
            if (GameUI.OnPaperNow)
            {
                // 布上：標題朱紅、說明墨色（不經過 PaperTint，朱紅才不會被壓暗）
                GUI.contentColor = Color.white;
                title.normal.textColor = MenuSkin.Cinnabar;
                hint.normal.textColor = MenuSkin.Ink;
            }
            GUI.Label(new Rect(panel.x, panel.y + 7f, panel.width, 30f), "時間凝結：用滑鼠選擇目標", title);
            GUI.Label(new Rect(panel.x, panel.y + 39f, panel.width, 24f), "左鍵確認｜Esc 取消｜5 秒後自動取消", hint);
        }

        if (hoveredTarget != null && skillCamera != null)
        {
            Vector3 screen = skillCamera.WorldToScreenPoint(hoveredSelection.IsValid ? hoveredSelection.WorldPoint : hoveredTarget.AimPosition);
            float y = Screen.height - screen.y;
            GUI.color = new Color(1f, .08f, .04f, 1f);
            GUI.Box(new Rect(screen.x - 28f, y - 28f, 56f, 56f), "◎");
            GUI.color = Color.white;
        }
    }
}
