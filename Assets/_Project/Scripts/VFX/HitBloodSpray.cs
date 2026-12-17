using UnityEngine;

/// <summary>
/// 玩家砍中有血肉的敵人時噴血花（BloodSprayVFX：血滴、血霧、地上血跡），加強打擊感。
/// 只聽 PlayerCombat.OnHitLanded（普攻、招式、技能的命中都會經過這裡），不改判定與傷害；不用在場景裡放東西。
///   - 噴的方向：往左右其中一側、往上，稍微往敵人身後（鏡頭在玩家背後也看得到）
///   - 量：一般 0.8、重擊 1.3、打死的那一下 2.2
///   - 多段技能一次打很多下：minInterval 秒內只噴一次，避免一下生出一大堆粒子
/// 只有「活的敵人」會噴（含老頭、百足駭骨）：木樁、石頭、樹、墨分身、機械、練習對象不噴；埋伏弓箭手自己會噴，不重複。
/// 體型大的敵人噴得多（SizeScale）。
/// </summary>
public static class HitBloodSpray
{
    public static bool Enabled = true;
    public static float LightStrength = 0.8f, HeavyStrength = 1.3f, FinishStrength = 2.2f;
    /// <summary>兩次噴血最少隔幾秒（真實時間）</summary>
    public static float MinInterval = 0.05f;

    // 會流血的敵人（類型名稱）：小怪、Boss（含百足駭骨）、老頭（道場 / 河鎮的 CalligraphyBossCombat）、老虎、殭屍漁夫、船上的敵人、沙蟲
    static readonly string[] BleedingTypes =
        { "EnemyHealth", "BossHealth", "CalligraphyBossCombat", "TigerBeast", "ZombieFisherman", "BoatCrewMember", "SandWormTail" };
    /// <summary>體型越大噴越多：身高 / 這個值 = 倍率（人大約 2 m = 1 倍），最多 MaxSizeScale 倍</summary>
    public static float HumanHeight = 2f, MaxSizeScale = 2.5f;
    static readonly System.Collections.Generic.Dictionary<Component, float> sizeScale = new System.Collections.Generic.Dictionary<Component, float>();

    static float nextAt;
    /// <summary>暫時不噴（多段招式想把血留到最後一起爆時用，例如水平四方斬）</summary>
    public static bool Hold;
    static Transform player;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { nextAt = 0f; player = null; Hold = false; sizeScale.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        PlayerCombat.OnHitLanded -= Handle;
        PlayerCombat.OnHitLanded += Handle;
    }

    static void Handle(IDamageable target, Vector3 point, float dealt, bool heavy)
    {
        if (!Enabled || Hold || dealt <= 0f || !(target is Component c) || c == null) return;
        if (target is IImpactSurface s && s.Surface != ImpactSurface.Flesh) return;
        if (System.Array.IndexOf(BleedingTypes, c.GetType().Name) < 0) return;
        // The three brush arts already paint their own contact, with the direction of the cut.
        if (PlayerCombat.ReportingSkillHit && CalligraphyAttackContext.Current.skill is 2 or 3 or 4 &&
            InkboundSumi.At(c) && c.GetComponentInParent<CalligraphyBossCombat>()) return;
        if (Time.unscaledTime < nextAt) return;
        nextAt = Time.unscaledTime + MinInterval;

        if (player == null)
        {
            var hp = PlayerHealth.Find();
            if (hp != null) player = hp.transform;
        }
        Vector3 from = player != null ? player.position + Vector3.up * 1.1f : point - c.transform.forward;
        // 用真正打中的點（百足駭骨這種大傢伙，打中的地方離牠的中心很遠也是對的）；只有貼在地上時往上抬一點
        Vector3 at = point;
        if (at.y < c.transform.position.y + 0.2f) at.y = c.transform.position.y + 0.9f;
        // 方向：往左右其中一側（像刀掃過去帶出來）、往上，只稍微往敵人身後。
        // 只往身後噴的話，鏡頭在玩家背後，血會被敵人自己擋住
        Vector3 away = at - from; away.y = 0f;
        away = away.sqrMagnitude > 1e-4f ? away.normalized : c.transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, away) * (Random.value < 0.5f ? -1f : 1f);
        Vector3 dir = side + Vector3.up * 0.55f + away * 0.35f;
        float strength = (target.IsDead ? FinishStrength : heavy ? HeavyStrength : LightStrength) * SizeScale(c);
        BloodSprayVFX.Spawn(at, dir, strength);
    }

    /// <summary>
    /// 一次爆出大量的血：往 forward 的前後左右四個方向（稍微往上）各噴一道，再往上噴一道。
    /// 只有會流血的敵人才噴（規則跟命中時一樣）
    /// </summary>
    public static void Burst(IDamageable target, Vector3 at, Vector3 forward, float strength = 1.7f)
    {
        if (!Enabled || !(target is Component c) || c == null) return;
        if (target is IImpactSurface s && s.Surface != ImpactSurface.Flesh) return;
        if (System.Array.IndexOf(BleedingTypes, c.GetType().Name) < 0) return;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        float k = strength * SizeScale(c);
        for (int i = 0; i < 4; i++)
        {
            Vector3 d = Quaternion.AngleAxis(45f + i * 90f + Random.Range(-15f, 15f), Vector3.up) * forward;
            BloodSprayVFX.Spawn(at, d + Vector3.up * .5f, k);
        }
        BloodSprayVFX.Spawn(at + Vector3.up * .2f, Vector3.up + Random.insideUnitSphere * .3f, k * .8f);
        nextAt = Time.unscaledTime + MinInterval;
    }

    /// <summary>
    /// 箭射中：血順著箭飛的方向往前（從傷口另一邊）噴出去、稍微往上。
    /// 箭不經過 PlayerCombat.OnHitLanded，所以 PlayerArrow 命中時直接呼叫這裡；規則（誰會流血、間隔、體型倍率）跟近戰一樣
    /// </summary>
    public static void Pierce(IDamageable target, Vector3 point, Vector3 arrowDirection)
    {
        if (!Enabled || Hold || !(target is Component c) || c == null) return;
        if (target is IImpactSurface s && s.Surface != ImpactSurface.Flesh) return;
        if (System.Array.IndexOf(BleedingTypes, c.GetType().Name) < 0) return;
        if (Time.unscaledTime < nextAt) return;
        nextAt = Time.unscaledTime + MinInterval;
        Vector3 at = point;
        if (at.y < c.transform.position.y + 0.2f) at.y = c.transform.position.y + 0.9f;
        Vector3 dir = arrowDirection.sqrMagnitude > 1e-4f ? arrowDirection.normalized : c.transform.forward;
        dir += Vector3.up * 0.35f + Vector3.Cross(Vector3.up, dir) * Random.Range(-0.35f, 0.35f);
        float strength = (target.IsDead ? FinishStrength : LightStrength) * SizeScale(c);
        BloodSprayVFX.Spawn(at, dir, strength);
    }

    /// <summary>血往左右兩側噴（side = 往右的方向，例如鏡頭的右邊）：兩道一樣大、稍微往上。只有會流血的敵人才噴</summary>
    public static void BurstSides(IDamageable target, Vector3 at, Vector3 side, float strength = 1.6f)
    {
        if (!Enabled || !(target is Component c) || c == null) return;
        if (target is IImpactSurface s && s.Surface != ImpactSurface.Flesh) return;
        if (System.Array.IndexOf(BleedingTypes, c.GetType().Name) < 0) return;
        side.y = 0f;
        side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
        float k = strength * SizeScale(c);
        BloodSprayVFX.Spawn(at, side + Vector3.up * .45f, k);
        BloodSprayVFX.Spawn(at, -side + Vector3.up * .45f, k);
        nextAt = Time.unscaledTime + MinInterval;
    }

    /// <summary>這隻敵人的體型倍率（看身上碰撞體的高度；第一次算完記起來）</summary>
    static float SizeScale(Component c)
    {
        if (sizeScale.TryGetValue(c, out float k)) return k;
        bool has = false; var b = new Bounds(c.transform.position, Vector3.zero);
        foreach (var col in c.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger) continue;
            if (!has) { b = col.bounds; has = true; } else b.Encapsulate(col.bounds);
        }
        k = has ? Mathf.Clamp(b.size.y / HumanHeight, 1f, MaxSizeScale) : 1f;
        if (sizeScale.Count > 256) sizeScale.Clear();   // 換場景後舊敵人已經不在：別一直累積
        sizeScale[c] = k;
        return k;
    }
}
