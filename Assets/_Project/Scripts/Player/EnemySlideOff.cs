using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家不能站在敵人身上：跳到敵人頭上、背上時往最近的空地滑下來（不用在場景裡放東西，自動建立、跨場景存在）。
///   - 腳底下踩到的是敵人的碰撞體、而且腳邊沒有真的地面時才推（站在敵人旁邊、貼著牠不算）
///   - 往「離開牠身體最近」的方向推；被牆或其他東西擋住、maxStay 秒還沒滑下去，就暫時不跟牠碰撞，直接掉下去
///   - 技能、過場控制玩家位置的時候不管（跳劈落地、長槍大招、最後一擊），做完還在敵人身上才滑下來
///   - 場景擺設（樹、石頭、木箱、船）和騎乘的雙尾虎不算敵人；書法老者畫出來的墨階可以站
/// ThirdPersonController 是隊友的，這裡不改它：在它移動完之後多推一小段。
/// </summary>
[DefaultExecutionOrder(60)]
public sealed class EnemySlideOff : MonoBehaviour
{
    [Tooltip("滑下來的速度 (m/s)")]
    public float slideSpeed = 6.5f;
    [Tooltip("踩在敵人身上超過幾秒還沒滑下去，就暫時穿過牠掉下去")]
    public float maxStay = 0.8f;

    static EnemySlideOff host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => host = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (host != null) return;
        host = new GameObject("EnemySlideOff").AddComponent<EnemySlideOff>();
        DontDestroyOnLoad(host.gameObject);
    }

    PlayerHealth player;
    ThirdPersonController motor;
    CharacterController body;
    Component enemy;           // 現在踩著的敵人
    Vector3 direction;
    float stay, offFor, nextDirection, passUntil;
    readonly List<Collider> passing = new List<Collider>();   // 暫時不碰撞的
    readonly RaycastHit[] hits = new RaycastHit[24];
    readonly Collider[] near = new Collider[48];

    void OnDisable() => StopPassing();

    void Update()
    {
        if (player == null)
        {
            passing.Clear();
            enemy = null;
            player = PlayerHealth.Find();
            if (player == null) return;
            motor = player.GetComponent<ThirdPersonController>();
            body = player.GetComponent<CharacterController>();
        }
        if (passing.Count > 0) TryStopPassing();
        if (!Usable()) { enemy = null; stay = 0f; return; }

        var under = EnemyUnderfoot(out bool ground);
        if (under != null)
        {
            offFor = 0f;
            if (under != enemy) { enemy = under; nextDirection = 0f; }
        }
        else
        {
            // 踩到真的地面 = 下來了；滑的途中、勾在身體側邊時會離開表面幾幀，短短的空檔不算下來，照樣繼續推
            offFor += Time.deltaTime;
            if (ground || offFor > 0.35f) enemy = null;
        }
        if (enemy == null) { stay = 0f; return; }
        stay += Time.deltaTime;
        if (stay > maxStay) { StartPassing(enemy); stay = 0f; return; }

        if (Time.time >= nextDirection)
        {
            nextDirection = Time.time + 0.25f;
            direction = WayOff(enemy);
        }
        float step = body.stepOffset;
        body.stepOffset = 0f;   // 推的時候不要又踩上旁邊更高的地方
        body.Move(direction * (slideSpeed * Time.deltaTime));
        body.stepOffset = step;
    }

    bool Usable() =>
        motor != null && body != null && body.enabled && motor.isActiveAndEnabled && Time.timeScale > 0f && Time.deltaTime > 0f &&
        !player.IsDead && motor.inputEnabled && !motor.ActionsLocked && !motor.IsScriptedMoving && motor.VerticalVelocity <= 0.01f &&
        !VitalsHud.Hidden && !InkboundFinale.InSequence && !CalligraphyPaintingWorld.BlocksTether;

    float Radius => body.radius * Mathf.Max(player.transform.lossyScale.x, player.transform.lossyScale.z);
    Vector3 Feet => player.transform.TransformPoint(body.center) + Vector3.down * (body.height * 0.5f * player.transform.lossyScale.y);

    /// <summary>腳底下踩著的敵人；腳邊有真的地面撐著、或踩的不是敵人就是 null</summary>
    Component EnemyUnderfoot(out bool ground)
    {
        const float Up = 0.4f, Reach = 0.35f;   // 從腳底上面一點開始往下掃；兩個 CharacterController 疊著時中間會隔著兩層外皮（約 0.26 m）
        // 跟膠囊外皮一樣寬：停在身體的邊角上（膠囊側面勾住）也算踩著
        float r = Radius + body.skinWidth * 0.5f;
        int n = Physics.SphereCastNonAlloc(Feet + Vector3.up * (r + Up), r, Vector3.down, hits, Up + Reach, ~0, QueryTriggerInteraction.Ignore);
        Component found = null;
        float foundAt = float.MaxValue, groundAt = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.distance <= 0f || h.collider.transform.IsChildOf(player.transform) || Physics.GetIgnoreCollision(body, h.collider)) continue;
            var owner = EnemyOf(h.collider);
            if (owner == null) { if (h.normal.y > 0.6f) groundAt = Mathf.Min(groundAt, h.distance); }
            else if (h.normal.y > 0.05f && h.distance < foundAt) { foundAt = h.distance; found = owner; }
        }
        ground = groundAt < float.MaxValue;
        return found != null && groundAt > foundAt + 0.12f ? found : null;
    }

    /// <summary>這塊碰撞體是哪個敵人的身體（不是敵人就是 null）</summary>
    static Component EnemyOf(Collider c)
    {
        var d = c.GetComponentInParent<IDamageable>();
        if (d == null || d is TigerBeast || !BowCombatRules.IsEnemy(d)) return null;
        if (c.GetComponentInParent<CalligraphyInkPlatform>() != null) return null;
        return d as Component;
    }

    /// <summary>往哪個方向滑最快離開牠的身體（四周 12 個方向各往外找，最近的空地）；滑的途中偏好維持原本的方向</summary>
    Vector3 WayOff(Component owner)
    {
        Vector3 feet = Feet;
        Vector3 away = Vector3.ProjectOnPlane(player.transform.position - owner.transform.position, Vector3.up);
        away = away.sqrMagnitude > 0.01f ? away.normalized : -player.transform.forward;
        Vector3 best = away;
        float bestScore = float.MaxValue;
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(i * 30f, Vector3.up) * away;
            float free = 0f;
            for (float d = 0.4f; d <= 6f; d += 0.4f)
                if (!Covered(feet + dir * d, owner)) { free = d; break; }
            if (free <= 0f) continue;
            float score = free - Vector3.Dot(dir, away) * 0.3f - (direction.sqrMagnitude > 0f ? Vector3.Dot(dir, direction) * 0.6f : 0f);
            if (score < bestScore) { bestScore = score; best = dir; }
        }
        return best;
    }

    /// <summary>這個位置的腳邊或正下方還是牠的身體</summary>
    bool Covered(Vector3 feet, Component owner)
    {
        int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.down * 0.8f, feet + Vector3.up * 0.5f, Radius * 0.9f, near, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!near[i].transform.IsChildOf(player.transform) && EnemyOf(near[i]) == owner) return true;
        return false;
    }

    // ---------------- 滑不下去：暫時穿過牠 ----------------

    void StartPassing(Component owner)
    {
        foreach (var c in owner.GetComponentsInChildren<Collider>())
        {
            if (c == null || !c.enabled || c.isTrigger || c == body || Physics.GetIgnoreCollision(body, c)) continue;
            Physics.IgnoreCollision(body, c, true);
            passing.Add(c);
        }
        passUntil = Time.time + 0.8f;
        enemy = null;
    }

    /// <summary>掉下去、離開牠的身體之後恢復碰撞（還疊在一起就再等，最多多等 3 秒）。畫中世界自己會記住 / 還原碰撞，等它結束再還原</summary>
    void TryStopPassing()
    {
        if (Time.time < passUntil || CalligraphyPaintingWorld.BlocksTether) return;
        if (Time.time < passUntil + 3f && body != null && body.enabled)
            foreach (var c in passing)
                if (c != null && c.enabled && c.gameObject.activeInHierarchy && c.bounds.Intersects(body.bounds)) return;
        StopPassing();
    }

    void StopPassing()
    {
        foreach (var c in passing)
            if (c != null && body != null) Physics.IgnoreCollision(body, c, false);
        passing.Clear();
    }
}
