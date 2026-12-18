using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 拿弓時的大招：五連爆裂箭。輸入、技能條跟劍的大招（虛空連斬）完全一樣，只是拿弓時換成這招：
///   手把：L1 + R1 選好 → 放開 → 按住 L1 拉弓瞄準 → R1 一次射出五支箭（先扇形散開，再收攏到準心那一點）
///   鍵盤：按住 1 拉弓瞄準 → 左鍵射出
/// 先往天空射五支（流星雨，ArrowMeteor），慢動作中再直接對敵人射五支；直射的依序先炸，流星雨再一支支從天上砸下來。
/// 每支箭拖黃白色軌跡。射出去時播慢動作運鏡（BowVolleyCinematic）：五支一支比一支慢，依序命中、依序在敵人身上炸開
/// 黃紅色的粒子爆炸（帶一點紫）（SkillBurstFx.ToxicBlast），炸到的敵人中毒 10 秒、慢慢扣血（ArrowPoison）。
/// 傷害：五支全部打中同一個敵人 = 劍的大招打一個敵人的總傷害（挑起 + 22 次突進 + 最後爆炸）× BowCombatRules.UltimateScale（0.3），
/// 一樣走 SkillDamageCap（強敵一次最多 30%）。只打敵人（樹、石頭不算）
/// </summary>
public sealed partial class VoidRendSkillDemo
{
    [Header("拿弓時的大招：五連爆裂箭")]
    [Range(1, 9)] public int volleyArrows = 5;
    [Tooltip("五支箭一射出去左右展開的總角度（度）；之後會轉回來，收攏到準心那一點")]
    [Range(0f, 60f)] public float volleySpreadDegrees = 30f;
    [Min(.5f)] public float volleyBlastRadius = 2.2f;
    [Tooltip("至少瞄準多久才能射（秒）：避免剛按下就射出去")]
    [Min(0f)] public float volleyMinAimSeconds = .2f;
    [Tooltip("五支箭的飛行速度倍率（依序命中：第一支最快，後面越來越慢）")]
    public float[] volleySpeedSteps = { 1f, .8f, .65f, .54f, .45f };
    [Tooltip("中毒秒數")]
    [Min(0f)] public float volleyPoisonSeconds = 10f;
    [Tooltip("中毒總共扣多少血：大招傷害的幾成（0.12 = 12%，分散在中毒的秒數裡慢慢扣）")]
    [Range(0f, 1f)] public float volleyPoisonFraction = .12f;
    [Tooltip("射出去時播慢動作運鏡（BowVolleyCinematic）")]
    public bool volleyCinematic = true;
    [Header("流星雨：先往天空射，再從天上砸到敵人身上")]
    [Range(0, 9)] public int volleySkyArrows = 5;
    [Tooltip("往天空射完之後，隔多久（真實秒）才直接對敵人射")]
    [Min(0f)] public float volleyDirectDelay = .45f;
    [Tooltip("流星雨飛多高（公尺）")]
    [Min(2f)] public float volleyMeteorHeight = 16f;
    [Tooltip("第一支流星最快多久砸到（遊戲時間；慢動作 0.2 倍時 × 5 才是真實時間）")]
    [Min(.1f)] public float volleyMeteorMinSeconds = .45f;
    [Tooltip("流星一支接一支砸下來的間隔（遊戲時間）")]
    [Min(0f)] public float volleyMeteorStagger = .06f;
    const float volleySlowScaleHint = .2f;   // BowVolleyCinematic.slowScale：把直射延遲換成遊戲時間

    /// <summary>弓的大招射出去了（新手教學用來判斷完成）</summary>
    public static event System.Action BowVolleyFired;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetBowVolleyEvents() => BowVolleyFired = null;

    bool bowVolleyAiming, bowVolleyPad;
    float bowVolleyStart;
    PlayerCombat bowCombat;

    PlayerCombat BowCombat
    {
        get
        {
            if (bowCombat == null && caster != null) bowCombat = caster.GetComponent<PlayerCombat>();
            return bowCombat;
        }
    }

    /// <summary>現在拿著弓：大招換成五連爆裂箭</summary>
    bool BowEquipped => BowCombat != null && BowCombat.bowMode;

    /// <summary>劍的大招打一個敵人的總傷害：挑起 + 每次突進 + 最後的爆炸</summary>
    float SwordUltimateDamagePerTarget => launchDamage + 22 * voidRendDashDamage + voidRendDamage;

    string UltimateName => BowEquipped ? "五連爆裂箭" : "虛空連斬";

    void BeginBowVolley(bool pad)
    {
        if (playing || charging || bowVolleyAiming) return;
        if (!SkillGauge.TryBegin(this)) return;
        if (!SkillAimCancellation.Register(CancelBowVolley)) return;
        bowVolleyAiming = true;
        bowVolleyPad = pad;
        bowVolleyStart = Time.time;
        BowCombat.volleyAiming = true;   // PlayerCombat：當成按住拉弓（鏡頭拉近、拉弓動作），但不射普通箭
        Stage = "Aiming BowVolley";
        GameAudio.Play("SFX/Magic/charge_hold", caster.position, .35f, 1.3f, 0f, .3f);
    }

    void UpdateBowVolley()
    {
        if (!BowEquipped || !PlayerSkillAvailability.TryUse() || GameUI.OverlayOpen || (practiceController != null && practiceController.IsStunned))
        { CancelBowVolley(); return; }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { SkillAimCancellation.CancelForEscape(); return; }
        bool fire;
        if (bowVolleyPad)
        {
            if (PadInput.CancelPressed) { CancelBowVolley(); SetPadVoidRendArmed(false); return; }
            if (!PadL1Held) { CancelBowVolley(); return; }   // 放開 L1 = 不射（大招仍然選著，可以再按住 L1）
            fire = PadR1Pressed;
            if (fire) padChordPending = false;
        }
        else
        {
            if (Keyboard.current == null || !Keyboard.current.digit1Key.isPressed) { CancelBowVolley(); return; }
            fire = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        }
        if (fire && Time.time - bowVolleyStart >= volleyMinAimSeconds) FireBowVolley();
    }

    void FireBowVolley()
    {
        padChordPending = false;   // 按住 L1 再按 R1 會被當成 L1 + R1 一起按：射出去之後不要又拿去選一次大招
        EndBowVolleyAim();
        SetPadVoidRendArmed(false);
        SkillGauge.Consume(this);          // 射出去了：技能條用掉（瞄準到一半取消不會扣）
        SkillDamageCap.BeginCast(this);    // 這次施放對強敵的傷害重新計算（五支箭合計一次最多 30%）
        int n = Mathf.Max(1, volleyArrows);
        int sky = Mathf.Max(0, volleySkyArrows);
        float total = SwordUltimateDamagePerTarget * BowCombatRules.UltimateScale;   // 拿弓的大招傷害 = 劍大招 ×0.3（直射 + 流星雨合計）
        float poisonDps = volleyPoisonSeconds > 0f ? total * volleyPoisonFraction / volleyPoisonSeconds * WeaponMastery.CurrentScale : 0f;   // 毒不經過 SkillDamageCap.Deal：精熟度在這裡乘
        Transform victim = VolleyTarget(BowCombat.LastAimPointOrAhead(), out Vector3 victimChest);
        if (victim != null) victimStartPos = victim.position;
        if (victim == null) sky = 0;   // 沒有敵人：流星雨沒東西可以砸，只直射
        float perArrow = total / (n + sky);   // 傷害照完整的 10 支分；箭不夠時少射幾支，傷害也跟著少
        // 射幾支扣幾支：箭袋不夠的話先保直射，剩下的才射流星雨
        int avail = PlayerLoadout.ArrowsAvailable;
        n = Mathf.Min(n, avail);
        sky = Mathf.Min(sky, Mathf.Max(0, avail - n));
        Vector3 aimPoint = victim != null ? victimChest : BowCombat.LastAimPoint;

        // 1. 先往天空射流星雨的箭（有目標才射：沒有敵人就沒有東西可以砸）
        var meteors = new System.Collections.Generic.List<PlayerArrow>();
        if (victim != null && sky > 0)
        {
            float dist = Vector3.Distance(caster.position, victimChest);
            // 直射的最後一支大約多久到（遊戲時間）：流星雨在它之後才一支一支砸下來
            float slowest = volleySpeedSteps != null && volleySpeedSteps.Length > 0 ? Mathf.Min(volleySpeedSteps) : 1f;
            float lastDirect = volleyDirectDelay * volleySlowScaleHint + dist / Mathf.Max(1f, BowCombat.arrowSpeed * slowest);
            for (int i = 0; i < sky; i++)
            {
                float yaw = sky > 1 ? Mathf.Lerp(-volleySpreadDegrees * .4f, volleySpreadDegrees * .4f, i / (sky - 1f)) : 0f;
                var arrow = BowCombat.FireVolleyArrow(yaw);
                if (arrow == null) continue;
                SetupVolleyArrow(arrow, perArrow, poisonDps, null, aimPoint, true);
                arrow.homing = false;
                Vector3 side = Vector3.Cross(Vector3.up, (victimChest - caster.position).normalized);
                Vector3 scatter = side * Mathf.Lerp(-6f, 6f, sky > 1 ? i / (sky - 1f) : .5f) + Vector3.Scale(Random.insideUnitSphere, new Vector3(1.5f, 0f, 1.5f));
                float seconds = Mathf.Max(volleyMeteorMinSeconds, lastDirect + .12f) + volleyMeteorStagger * i;
                ArrowMeteor.Launch(arrow, victim, victimChest, seconds, volleyMeteorHeight, scatter);
                meteors.Add(arrow);
            }
            BowCombat.NotifyVolleyShot();   // 第一輪：往天空拉弓（扣一支箭）
            PlayerLoadout.SpendArrows(meteors.Count - 1);   // 射幾支扣幾支
            GameAudio.Play("SFX/Gen/swing_whoosh_2", caster.position, .9f, .9f, .05f, 1f, 25f);
        }
        if (volleyCinematic && victim != null) BowVolleyCinematic.Play(caster, victim, meteors, n);
        BowVolleyFired?.Invoke();
        GameAudio.Play("SFX/Magic/charge_full", caster.position, .6f, 1.2f, 0f, .3f);
        PadRumble.Pulse(.4f, .5f, .1f);
        Stage = "Ready";

        // 2. 慢動作中再直接對敵人射五支
        if (meteors.Count > 0) directVolleyRoutine = StartCoroutine(FireDirectVolleyLater(n, perArrow, poisonDps, victim, aimPoint));
        else FireDirectVolley(n, perArrow, poisonDps, victim, aimPoint);
    }

    System.Collections.IEnumerator FireDirectVolleyLater(int n, float perArrow, float poisonDps, Transform victim, Vector3 aimPoint)
    {
        yield return new WaitForSecondsRealtime(volleyDirectDelay);
        directVolleyRoutine = null;
        if (BowCombat == null || caster == null) yield break;
        if (victim != null) aimPoint += victim.position - victimStartPos;   // 敵人在這段時間走了多少
        FireDirectVolley(n, perArrow, poisonDps, victim, aimPoint);
    }

    Vector3 victimStartPos;
    Coroutine directVolleyRoutine;

    void FireDirectVolley(int n, float perArrow, float poisonDps, Transform victim, Vector3 aimPoint)
    {
        var fired = new System.Collections.Generic.List<PlayerArrow>();
        // 命中順序：中間那支先到，再往兩邊交錯（扇形左右輪流炸開）
        int[] order = { 2, 1, 3, 0, 4 };
        Vector3 face = victim != null ? Vector3.ProjectOnPlane(victim.position - caster.position, Vector3.up) : Vector3.zero;
        if (face.sqrMagnitude > .01f) BowCombat.transform.rotation = Quaternion.LookRotation(face);   // 轉身面向敵人再射
        for (int i = 0; i < n; i++)
        {
            float yaw = n > 1 ? Mathf.Lerp(-volleySpreadDegrees * .5f, volleySpreadDegrees * .5f, i / (n - 1f)) : 0f;
            var arrow = victim != null ? BowCombat.FireArrowAt(aimPoint) : BowCombat.FireVolleyArrow(yaw);
            if (arrow == null) continue;
            if (victim != null) arrow.velocity = Quaternion.AngleAxis(yaw, Vector3.up) * arrow.velocity;   // 扇形散開
            int rank = n == 5 ? System.Array.IndexOf(order, i) : i;
            float speedStep = volleySpeedSteps != null && volleySpeedSteps.Length > 0 ? volleySpeedSteps[Mathf.Clamp(rank, 0, volleySpeedSteps.Length - 1)] : 1f;
            arrow.velocity *= speedStep;   // 依序命中：一支比一支慢
            SetupVolleyArrow(arrow, perArrow, poisonDps, victim, aimPoint, true);
            fired.Add(arrow);
        }
        BowVolleyCinematic.AddDirect(fired);
        if (fired.Count > 0)
        {
            BowCombat.NotifyVolleyShot();   // 第二輪：直射（扣一支箭）
            PlayerLoadout.SpendArrows(fired.Count - 1);   // 射幾支扣幾支
        }
        GameAudio.Play("SFX/Gen/swing_whoosh_2", caster.position, .9f, 1.3f, .05f, 1f, 25f);
        ThirdPersonCamera.ShakeMain(.12f, .1f);
        PadRumble.Pulse(.5f, .7f, .12f);
    }

    /// <summary>大招的箭共用設定。keepPickup：炸開後撿得回來（掉在敵人腳邊）；現在射幾支扣幾支，每支都撿得回來</summary>
    void SetupVolleyArrow(PlayerArrow arrow, float perArrow, float poisonDps, Transform victim, Vector3 aimPoint, bool keepPickup)
    {
        arrow.poisonDps = poisonDps;
        arrow.poisonSeconds = volleyPoisonSeconds;
        arrow.volley = true;
        arrow.style = PlayerArrow.Style.Ultimate;
        arrow.damage = 0f;
        arrow.blastDamage = perArrow;
        arrow.blastRadius = volleyBlastRadius;
        arrow.blastSource = this;
        arrow.homing = true;                 // 扇形散開後收攏到敵人身上
        arrow.homingPoint = aimPoint;
        arrow.homingTarget = victim;         // 追著敵人身上（敵人在慢動作裡走動也打得到）
        var recover = arrow.GetComponent<ArrowRecover>();
        if (recover != null && !keepPickup) recover.noPickup = true;
    }

    /// <summary>準心附近（3.5 公尺內）最近的活著的敵人；找不到 = null（照樣射，只是不播運鏡）</summary>
    Transform VolleyTarget(Vector3 aim, out Vector3 chest)
    {
        chest = aim;
        Transform best = null; float bestD = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(aim, 3.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (caster != null && c.transform.IsChildOf(caster)) continue;
            var d = c.GetComponentInParent<IDamageable>();
            if (d == null || d.IsDead || !BowCombatRules.IsEnemy(d) || BossHealth.IsUntouchable(d) || !(d is Component owner)) continue;
            float dist = (c.ClosestPoint(aim) - aim).sqrMagnitude;
            if (dist < bestD) { bestD = dist; best = owner.transform; }
        }
        if (best == null) return null;
        bool has = false; var b = new Bounds(best.position, Vector3.zero);
        foreach (var col in best.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger) continue;
            if (!has) { b = col.bounds; has = true; } else b.Encapsulate(col.bounds);
        }
        chest = has ? new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, .6f), b.center.z) : best.position + Vector3.up * 1.2f;
        return best;
    }

    /// <summary>
    /// 被擊倒：弓大招整個中斷（還在瞄準、天空那輪射完還沒直射、慢動作運鏡中都算）。
    /// 已經射出去的箭照樣飛（不會憑空消失），只是不再直射第二輪、鏡頭和時間馬上還給玩家
    /// </summary>
    public void InterruptBowVolley()
    {
        CancelBowVolley();
        if (directVolleyRoutine != null) { StopCoroutine(directVolleyRoutine); directVolleyRoutine = null; }
        BowVolleyCinematic.Stop();
    }

    void CancelBowVolley()
    {
        if (!bowVolleyAiming) return;
        EndBowVolleyAim();
        Stage = "Ready";
    }

    void EndBowVolleyAim()
    {
        bowVolleyAiming = false;
        SkillAimCancellation.Release(CancelBowVolley);
        if (BowCombat != null) BowCombat.volleyAiming = false;
    }

    /// <summary>瞄準中：準心下方的提示</summary>
    void DrawBowVolleyUI()
    {
        if (!bowVolleyAiming) return;
        Vector2 c = new Vector2(Screen.width * .5f, Screen.height * .5f);
        GUIStyle hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, normal = { textColor = new Color(1f, .9f, .75f, .95f) } };
        string text = bowVolleyPad
            ? $"{InputBindings.PadName("rightShoulder")}：五連爆裂箭（放開 {InputBindings.PadName("leftShoulder")} 取消）"
            : "左鍵：五連爆裂箭（放開 1 取消）";
        GUI.Label(new Rect(c.x - 180f, c.y + 34f, 360f, 24f), text, hint);
    }
}
