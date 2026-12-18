using UnityEngine;

/// <summary>
/// 戰鬥中自動鎖定敵人（接在 ThirdPersonCamera.LockOn.cs 的手動鎖定上，鎖定之後的鏡頭和按鍵都照原本的）：
///   - 進入戰鬥（強敵的血條亮起來、一般敵人追過來、或玩家打中敵人）：沒有鎖定就自動鎖最近的那一個，強敵優先
///   - 放技能 / 大招、喝藥、被定住時原本的鎖定會解除；結束、玩家拿回控制之後，立刻鎖回剛才那個敵人，鏡頭轉回牠身上。
///     玩家自己鎖定的也一樣（練習場、新手教學也算）
///   - 鎖定的敵人倒下：換下一個正在打的敵人；自動鎖的一般敵人離遠了、旁邊有近很多的就換過去
///   - 玩家按鎖定鍵解除：尊重玩家，這一場打完之前不再自動鎖（再按一次鎖定就恢復）
///   - 飛在空中的（天上的黑龍、離地超過 AirborneHeight 的敵人）不自動鎖；鎖著的飛起來就放開，落地再鎖回去。玩家自己按的鎖定不受影響
///   - 新手教學、過場、瞄準、選單、對話時不自動鎖；滑鼠 / 右搖桿轉鏡頭照樣優先（放開 0.6 秒後才轉回去）
/// </summary>
public partial class ThirdPersonCamera
{
    [Header("戰鬥中自動鎖定敵人")]
    [Tooltip("開著：進入戰鬥時自動鎖定敵人，放完技能鎖回敵人身上")]
    public bool autoCombatLock = true;

    const float CombatScanEvery = .25f;
    /// <summary>附近這麼久沒有正在打的敵人 = 這一場打完了（玩家解除鎖定的記號清掉）</summary>
    const float CombatOverAfter = 4f;
    /// <summary>身體最低的地方離下面的地面超過這麼高（公尺）= 在空中</summary>
    const float AirborneHeight = 2.5f;
    /// <summary>自動鎖著的敵人在空中這麼久才放開（跳一下、被打飛一下不算）</summary>
    const float AirborneRelease = .7f;
    float foeAirborneSince = -1f;

    Component lockBefore;        // 上一幀鎖定的對象
    Component lockToRestore;     // 技能把鎖定解除掉的對象：技能結束鎖回去
    bool lockedByCombat;         // 現在的鎖定是自動鎖的（不是玩家按的）
    bool combatLockRefused;      // 玩家這一場自己解除了鎖定
    bool lostControl;            // 剛才在放技能（不能動作）
    float nextCombatScan, lastFoeSeen = -100f;

    /// <summary>LateUpdate 裡接在 UpdateLockOn 後面：看鎖定是不是剛被解除，需要的話自動鎖定</summary>
    void UpdateCombatLock()
    {
        bool pressed = InputBindings.Pressed(GameAction.LockOn);
        if (lockOwner)
        {
            if (lockOwner != lockBefore) { lockedByCombat = false; lockToRestore = null; combatLockRefused = false; }   // 玩家自己鎖的 / 換了目標
            if (lockOwner != lockBefore) foeAirborneSince = -1f;
            lockBefore = lockOwner;
            if (lockedByCombat) PreferCloserFoe();
            return;
        }

        if (lockBefore)
        {
            // 剛解除：玩家按的就尊重；技能、喝藥（不能動作）造成的記下來，結束時鎖回去
            if (pressed && CanCombatLock()) combatLockRefused = true;
            else if (!ControlFree()) lockToRestore = lockBefore;
        }
        else if (pressed) combatLockRefused = false;   // 想鎖但鏡頭前面沒有人：交給自動鎖定找
        lockBefore = null;
        if (!lockOnEnabled || !autoCombatLock || !target) { lockToRestore = null; return; }
        if (!ControlFree()) lostControl = true;
        if (!CanCombatLock()) return;
        if (lostControl)
        {
            // 技能剛結束：馬上找敵人，放技能時轉過鏡頭也不等，直接轉回敵人身上
            lostControl = false;
            nextCombatScan = 0f;
            if (lockToRestore || Time.unscaledTime - lastFoeSeen < CombatOverAfter && !combatLockRefused) lastManualLook = -10f;
        }

        if (lockToRestore)
        {
            bool byCombat = lockedByCombat;
            var foe = lockToRestore;
            lockToRestore = null;
            if (!(byCombat && Airborne(foe)) && LockOnTo(foe, lockRetainRange))
            {
                lockedByCombat = byCombat;
                return;
            }
        }

        if (Time.unscaledTime < nextCombatScan) return;
        nextCombatScan = Time.unscaledTime + CombatScanEvery;
        if (TutorialDirector.Active) return;
        var next = FindCombatFoe(out bool fighting);
        if (fighting) lastFoeSeen = Time.unscaledTime;
        else if (Time.unscaledTime - lastFoeSeen > CombatOverAfter) combatLockRefused = false;
        if (next && !combatLockRefused && LockOnTo(next, lockAcquireRange)) lockedByCombat = true;
    }

    /// <summary>玩家可以自由行動（沒有在放技能、喝藥、被定住；水墨劍招的步法算自由）</summary>
    bool ControlFree() => targetMotor && targetMotor.inputEnabled && !targetMotor.LockedOutsideSwordArt;

    bool CanCombatLock()
    {
        if (!ControlFree() || aiming || aimBlend > .05f || SkillAimCancellation.IsAiming) return false;
        if (Cursor.lockState != CursorLockMode.Locked || GameUI.OverlayOpen || Time.timeScale <= 0f) return false;
        if (StoryDialogue.Active || VitalsHud.Hidden || InkboundFinale.InSequence || BossFocusCamera.Active) return false;
        var hp = target.GetComponent<PlayerHealth>();
        return !hp || !hp.IsDead;
    }

    /// <summary>自動鎖的一般敵人離遠了，而旁邊有近很多的：換過去（強敵不換）</summary>
    void PreferCloserFoe()
    {
        if (Time.unscaledTime < nextCombatScan) return;
        nextCombatScan = Time.unscaledTime + CombatScanEvery;
        if (!Airborne(lockOwner)) foeAirborneSince = -1f;
        else if (foeAirborneSince < 0f) foeAirborneSince = Time.unscaledTime;
        else if (Time.unscaledTime - foeAirborneSince > AirborneRelease)
        {
            // 飛到天上了：放開，之後照平常的掃描找地上的敵人，牠落地再鎖回去
            foeAirborneSince = -1f;
            ClearLock();
            lockBefore = lockToRestore = null;
            return;
        }
        if (!CanCombatLock() || lockOwner is BossHealth || lockOwner is CalligraphyBossCombat) return;
        var next = FindCombatFoe(out _);
        if (!next || next == lockOwner) return;
        float now = Vector3.Distance(target.position, lockOwner.transform.position);
        bool boss = next is BossHealth || next is CalligraphyBossCombat;
        if (!boss && (now < 5f || Vector3.Distance(target.position, next.transform.position) > now * .5f)) return;
        if (LockOnTo(next, lockAcquireRange)) lockedByCombat = true;
    }

    /// <summary>正在跟玩家打、鎖得到的敵人裡最近的一個（強敵優先）。fighting = 附近有正在打的敵人（不管鎖不鎖得到）</summary>
    Component FindCombatFoe(out bool fighting)
    {
        Component best = null;
        float bestScore = float.MaxValue;
        bool any = false;
        void Offer(Component c, float bonus)
        {
            if (!c || !c.gameObject.activeInHierarchy || !(c is IDamageable d) || d.IsDead) return;
            float away = Vector3.Distance(target.position, c.transform.position);
            if (away > 40f) return;
            any = true;
            if (away > lockAcquireRange || away - bonus >= bestScore) return;
            if (BossHealth.IsUntouchable(d) || !CalligraphyWorldIsolation.Allows(c.transform) || Airborne(c) || !LockBody(c)) return;
            bestScore = away - bonus;
            best = c;
        }

        var forms = FindObjectsByType<CalligraphyBossCombat>(FindObjectsSortMode.None);
        foreach (var b in FindObjectsByType<BossHealth>(FindObjectsSortMode.None))
        {
            if (!b.ShowBar || IsPractice(b)) continue;
            // 書法老者變身之後，身體是另一個物件（血量還是 BossHealth 的）：鎖在身體上
            Component body = b;
            foreach (var form in forms) if (form.encounterHealth == b) { body = form; break; }
            Offer(body, 100f);
        }
        foreach (var e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)) if (e.ForceShowBar) Offer(e, 0f);
        foreach (var e in FindObjectsByType<ClockEnemyHealth>(FindObjectsSortMode.None)) if (e.ShowBar) Offer(e, 100f);
        foreach (var z in ZombieFisherman.All) if (z && z.Targetable) Offer(z, 0f);
        // 剛打中的敵人（弓箭手、分身……沒有上面那些記號的）
        var hit = PadCameraRecenter.LastHitEnemy;
        if (hit && BowCombatRules.IsEnemy(hit as IDamageable) && !IsPractice(hit)) Offer(hit, 0f);
        fighting = any;
        return best;
    }

    static readonly RaycastHit[] groundHits = new RaycastHit[32];

    /// <summary>在空中：黑龍看牠有沒有停在地上，其他的看身體最低的地方下面有沒有地面</summary>
    static bool Airborne(Component c)
    {
        var dragon = c.GetComponentInParent<VillageBlackDragon>();
        if (dragon) return !dragon.Grounded;
        bool any = false, solid = false;
        Bounds body = default;
        foreach (var col in c.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || !BelongsTo(col, c) || solid && col.isTrigger) continue;
            if (!any || !solid && !col.isTrigger) { body = col.bounds; any = true; solid = !col.isTrigger; }   // 有實體的身體就不看偵測範圍
            else body.Encapsulate(col.bounds);
        }
        if (!any) return false;
        // 從身體中間往下找：身體有一截在地面下（百足）也找得到地面
        int n = Physics.RaycastNonAlloc(body.center, Vector3.down, groundHits, body.extents.y + AirborneHeight, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!groundHits[i].transform.IsChildOf(c.transform) && groundHits[i].collider.GetComponentInParent<IDamageable>() == null) return false;
        return true;
    }

    static bool IsPractice(Component c) =>
        c.GetComponent<TrainingDummy>() || c.GetComponent<MonkSparring>() || c.GetComponent<CalligraphyPracticeTarget>() || c is TigerBeast;

    /// <summary>這塊碰撞體屬於這個敵人（不是掛在牠底下的另一個敵人；同一個物件上有兩種血量元件也算）</summary>
    static bool BelongsTo(Collider c, Component owner) =>
        c.GetComponentInParent<IDamageable>() is Component d && d.gameObject == owner.gameObject;

    /// <summary>敵人身上看得到的最大一塊碰撞體（身體）；都被擋住就是 null</summary>
    Collider LockBody(Component owner)
    {
        Collider best = null;
        float bestSize = 0f;
        foreach (var c in owner.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || InkboundBrushArts.LimbProxy(owner, c) || !BelongsTo(c, owner)) continue;
            Vector3 e = c.bounds.extents;
            float size = e.x * e.y * e.z * (c.isTrigger ? .001f : 1f);   // 偵測範圍用的觸發區很大，有實體的身體就不用它
            if (size <= bestSize || !LockVisible(owner, c.bounds.center)) continue;
            bestSize = size;
            best = c;
        }
        return best;
    }

    /// <summary>鎖定指定的敵人（不管鏡頭現在朝哪邊）。太遠、倒下、被擋住就不鎖</summary>
    bool LockOnTo(Component foe, float range)
    {
        if (!foe || !foe.gameObject.activeInHierarchy || !(foe is IDamageable d) || d.IsDead) return false;
        if (Vector3.Distance(target.position, foe.transform.position) > range) return false;
        var body = LockBody(foe);
        if (!body) return false;
        lockOwner = lockBefore = foe;
        lockedDamageable = d;
        Bounds bounds = body.bounds;
        lockLocalAnchor = foe.transform.InverseTransformPoint(bounds.center);
        lockBodyRadius = Mathf.Clamp(Mathf.Max(bounds.extents.y, bounds.extents.x), .6f, 5f);
        lockOccludedSince = -1f;
        return true;
    }
}
