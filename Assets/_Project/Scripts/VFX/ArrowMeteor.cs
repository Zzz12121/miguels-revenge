using UnityEngine;

/// <summary>
/// 弓大招的「流星雨」箭：先往天空射上去，在高空轉個彎，再像流星一樣從天上斜斜地砸到敵人身上。
/// 飛行路線是一條三次貝茲曲線（起點 → 頭頂高空 → 敵人上方高空 → 敵人胸口），敵人移動時終點跟著走。
/// 用遊戲時間（Time.deltaTime）走：大招的慢動作裡一樣變慢。
/// 快到敵人身上時把箭交還給 PlayerArrow（打開 homing 追著敵人），由它判定命中、爆炸、扣血。
/// </summary>
public sealed class ArrowMeteor : MonoBehaviour
{
    PlayerArrow arrow;
    Transform target;
    Vector3 targetOffset, p0, p1, p2Offset;
    float duration, t, speed;

    /// <param name="seconds">從射出到砸中要多久（遊戲時間）</param>
    /// <param name="apex">飛多高（公尺，從起點和敵人之間較高的那一點算）</param>
    /// <param name="scatter">從哪個方向砸下來（水平偏移，公尺）：每支不一樣，看起來像流星雨</param>
    public static ArrowMeteor Launch(PlayerArrow arrow, Transform target, Vector3 targetPoint, float seconds, float apex, Vector3 scatter)
    {
        var m = arrow.gameObject.AddComponent<ArrowMeteor>();
        m.arrow = arrow;
        m.target = target;
        m.targetOffset = targetPoint - target.position;
        m.duration = Mathf.Max(.1f, seconds);
        Vector3 start = arrow.transform.position;
        float top = Mathf.Max(start.y, targetPoint.y) + apex;
        Vector3 toTarget = targetPoint - start; toTarget.y = 0f;
        m.p0 = start;
        m.p1 = new Vector3(start.x, top, start.z) + toTarget * .15f + scatter * .3f;   // 往上衝
        m.p2Offset = new Vector3(0f, top - targetPoint.y, 0f) + scatter - toTarget.normalized * 2f;   // 敵人上方偏一點：斜斜砸下來
        arrow.lifeTime = Mathf.Max(arrow.lifeTime, seconds + 4f);
        arrow.homing = false;
        return m;
    }

    void Update()
    {
        if (arrow == null) { Destroy(this); return; }
        arrow.enabled = false;   // 路線由這裡控制（PlayerArrow.Start 已經跑過，軌跡都掛好了）
        Vector3 end = target != null ? target.position + targetOffset : p0;
        t += Time.deltaTime / duration;
        float u = Mathf.Clamp01(t);
        Vector3 pos = Bezier(u, end), next = Bezier(Mathf.Min(1f, u + .01f), end);
        Vector3 dir = next - pos;
        if (dir.sqrMagnitude > 1e-6f) arrow.transform.rotation = Quaternion.LookRotation(dir);
        float step = (pos - arrow.transform.position).magnitude;
        if (Time.deltaTime > 0f) speed = Mathf.Max(speed, step / Time.deltaTime);
        arrow.transform.position = pos;

        // 快到了：交給 PlayerArrow 追著敵人、判定命中爆炸
        if (u >= .93f || target == null)
        {
            Vector3 d = (end - pos).sqrMagnitude > 1e-4f ? (end - pos).normalized : arrow.transform.forward;
            arrow.velocity = d * Mathf.Clamp(speed, 25f, 90f);
            if (target != null) arrow.HomeOn(target, end); else arrow.homing = false;
            arrow.homingDelay = 0f;
            arrow.homingTurn = 900f;
            arrow.enabled = true;
            Destroy(this);
        }
    }

    Vector3 Bezier(float u, Vector3 end)
    {
        Vector3 p2 = end + p2Offset;
        float v = 1f - u;
        return v * v * v * p0 + 3f * v * v * u * p1 + 3f * v * u * u * p2 + u * u * u * end;
    }
}
