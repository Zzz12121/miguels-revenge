using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// 最後一擊的過場（FinalGathering.Finisher）用到的小東西：
///   FinisherLook  — 每個人轉向龍頭、頭也看著牠（不管待機動作、站位原本看哪裡）
///   FinisherMark  — 米格爾的最後一刀：用跳躍劈擊（LeapCleaveStrike）衝過去、跳到半空、往龍頭劈下，劈中那一下通知過場
/// </summary>
[DefaultExecutionOrder(32400)]   // 在 AllyMoves（32300）擺完手腳之後才轉頭
public sealed class FinisherLook : MonoBehaviour
{
    Transform head;
    System.Func<Vector3> target;
    bool turnBody;
    const float MaxHeadAngle = 45f;

    public static FinisherLook Attach(Transform body, Transform head, System.Func<Vector3> target, bool turnBody = true)
    {
        if (body == null || target == null) return null;
        var l = body.gameObject.AddComponent<FinisherLook>();
        l.head = head != null ? head : FindHead(body);
        l.target = target;
        l.turnBody = turnBody;
        return l;
    }

    public static Transform FindHead(Transform body)
    {
        foreach (var an in body.GetComponentsInChildren<Animator>())
            if (an.isHuman && an.GetBoneTransform(HumanBodyBones.Head) != null) return an.GetBoneTransform(HumanBodyBones.Head);
        foreach (var t in body.GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            if (n.EndsWith("head") && !n.Contains("top") && !n.Contains("end")) return t;
        }
        return null;
    }

    void Update()
    {
        if (!turnBody) return;
        Vector3 d = target() - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 400f * Time.unscaledDeltaTime);
    }

    void LateUpdate()
    {
        if (head == null) return;
        Vector3 want = target() - head.position;
        if (want.sqrMagnitude < 0.01f) return;
        // 頭本來看著身體的正前方：轉過去看龍頭（最多 45 度，脖子不會扭斷）
        Quaternion delta = Quaternion.FromToRotation(transform.forward, want.normalized);
        delta.ToAngleAxis(out float ang, out Vector3 axis);
        if (ang > 180f) ang -= 360f;
        if (float.IsNaN(axis.x)) return;
        head.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -MaxHeadAngle, MaxHeadAngle), axis) * head.rotation;
    }
}

/// <summary>
/// 米格爾的最後一刀：借跳躍劈擊（LeapCleaveStrike）的動作——衝刺 → 跳到半空蓄力 → 往下劈。
/// 目標是龍頭前面的一根看不見的細柱子（高度 = 龍頭再高一點，跳得夠高）；劈中它的那一下呼叫 onHit。
/// 拿長槍：改放長槍大招「燃槍處刑」（Spear），最後往下刺的那一下呼叫 onHit。
/// </summary>
public sealed class FinisherMark : MonoBehaviour, IDamageable
{
    System.Action onHit;
    bool hit;
    public bool IsDead => false;

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (hit) return;
        hit = true;
        onHit?.Invoke();
    }

    // LeapCleaveStrike 有兩個 Play：要的是 Play(Transform, IDamageable)
    static readonly MethodInfo PlayMethod = typeof(LeapCleaveStrike).GetMethod("Play", BindingFlags.Instance | BindingFlags.NonPublic,
        null, new[] { typeof(Transform), typeof(IDamageable) }, null);

    /// <summary>長槍大招「燃槍處刑」打龍頭（at = 龍頭底下的地面）：擲槍 → 飛踢 → 燃槍往下刺，刺中那一下呼叫 onHit；放不了回傳 false</summary>
    public static bool Spear(PlayerHealth player, Vector3 at, System.Action onHit)
    {
        var arts = player != null ? player.GetComponentInChildren<SpearArts>() : null;
        if (arts == null) return false;
        var go = new GameObject("黑龍");
        go.layer = 2;   // Ignore Raycast
        go.transform.position = at;
        var mark = go.AddComponent<FinisherMark>();
        mark.onHit = onHit;
        if (!arts.PlayFinisher(go.transform, mark, () => mark.TakeDamage(1f, at)))
        {
            Destroy(go);
            return false;
        }
        Destroy(go, 10f);
        return true;
    }

    /// <summary>跳到 at（地面）上方 topY 高的地方往下劈；這個招式用不了回傳 false</summary>
    public static bool Leap(PlayerHealth player, Vector3 at, float topY, System.Action onHit)
    {
        if (player == null || PlayMethod == null) return false;
        var leap = player.GetComponent<LeapCleaveStrike>();
        if (leap == null || leap.Playing) return false;
        var go = new GameObject("黑龍");
        go.layer = 2;   // Ignore Raycast：鏡頭、落地找地面都不會碰到它
        go.transform.position = at;
        var box = go.AddComponent<BoxCollider>();
        float h = Mathf.Max(1.5f, topY - at.y);
        box.size = new Vector3(0.3f, h, 0.3f);
        box.center = new Vector3(0f, h * 0.5f, 0f);
        var mark = go.AddComponent<FinisherMark>();
        mark.onHit = onHit;
        try
        {
            var routine = (IEnumerator)PlayMethod.Invoke(leap, new object[] { go.transform, mark });
            leap.StartCoroutine(routine);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[FinisherMark] 跳躍劈擊用不了：{e.Message}");
            Destroy(go);
            return false;
        }
        Destroy(go, 10f);
        return true;
    }
}
