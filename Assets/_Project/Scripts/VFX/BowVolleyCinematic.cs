using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 弓的大招（五連爆裂箭）的慢動作運鏡。VoidRendBowVolley 射出去的時候建立，跑完自己刪掉：
///   0. 往天空射流星雨：世界變慢，鏡頭從玩家側前方低角度往上看，看著五支箭衝上天
///   1. 直射的箭在飛：鏡頭在箭群旁邊跟著飛，從玩家這側繞到敵人那側、越拉越近（環繞放大聚焦）
///   2. 第一支命中：鏡頭轉到敵人身上，繞著敵人慢慢轉；直射的五支依序炸開（每一下鏡頭往前一頂、震一下）
///   3. 流星雨：鏡頭壓低、往上看敵人頭頂的天空，看著箭一支支從天上砸下來炸開
///   4. 全部炸完：停一下讓爆炸綻放，時間恢復，鏡頭平順地混回玩家的鏡頭
/// 鏡頭在 Cinemachine 算完之後（LateUpdate，執行順序 32000）才套用，渲染前再套一次，不會被玩家鏡頭蓋掉。
/// 整段玩家不能出招、無敵。
/// </summary>
[DefaultExecutionOrder(32000)]
public sealed class BowVolleyCinematic : MonoBehaviour
{
    public static BowVolleyCinematic Active { get; private set; }

    [Tooltip("慢動作的時間倍率")]
    public float slowScale = .2f;
    [Tooltip("最後一支炸完之後再停多久（真實秒）")]
    public float holdAfterLast = .7f;
    [Tooltip("混回玩家鏡頭花多久（真實秒）")]
    public float handoffSeconds = .5f;

    Camera cam;
    Transform player, target;
    readonly List<PlayerArrow> arrows = new List<PlayerArrow>();    // 直射的箭（第一段鏡頭跟著它們飛）
    readonly List<PlayerArrow> meteors = new List<PlayerArrow>();   // 流星雨的箭
    int expected, hits;
    float start, firstHitAt = -1f, endAt = -1f, handoffAt = -1f;
    float savedTimeScale = 1f, punch, shake;
    bool slowed, locked;
    ThirdPersonController motor;
    PlayerHealth health;

    // 這一幀算好的技能鏡頭
    Vector3 shotPos; Quaternion shotRot; float shotFov;
    Vector3 smoothPos; Vector3 smoothVel; bool hasSmooth;
    Vector3 lastArrowFocus;
    float orbitAngle, lookUp, lookUpVel;
    Quaternion curRot; bool hasRot;
    // 第一段結束時的鏡頭（第二段從這裡轉過去）
    Vector3 cutFromPos; Quaternion cutFromRot; float cutFromFov;
    float savedFov;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Active = null;

    /// <param name="sky">已經往天空射出去的流星雨箭</param>
    /// <param name="directCount">等一下會直接對敵人射幾支（AddDirect 送進來）</param>
    public static void Play(Transform player, Transform target, List<PlayerArrow> sky, int directCount)
    {
        var cam = Camera.main;
        if (cam == null || player == null || target == null) return;
        if (Active != null) Destroy(Active.gameObject);
        var go = new GameObject("BowVolleyCinematic");
        var c = go.AddComponent<BowVolleyCinematic>();
        c.cam = cam; c.player = player; c.target = target;
        foreach (var a in sky) if (a != null) c.meteors.Add(a);
        c.expected = c.meteors.Count + directCount;
        c.directPending = directCount > 0;
        c.Begin();
    }

    /// <summary>馬上結束（玩家被擊倒）：時間、鏡頭、操作都還回去</summary>
    public static void Stop()
    {
        if (Active != null) Destroy(Active.gameObject);
    }

    /// <summary>直射的箭射出去了：鏡頭開始跟著它們</summary>
    public static void AddDirect(List<PlayerArrow> direct)
    {
        if (Active == null) return;
        foreach (var a in direct) if (a != null) Active.arrows.Add(a);
        Active.expected += direct.Count(a => a != null) - Active.pendingCount;
        Active.directPending = false;
    }

    bool directPending;
    int pendingCount => expected - meteors.Count;

    void Begin()
    {
        Active = this;
        start = Time.unscaledTime;
        savedFov = cam.fieldOfView;
        savedTimeScale = CombatHitStop.CaptureTimeScale();
        Time.timeScale = slowScale; slowed = true;
        motor = player.GetComponent<ThirdPersonController>();
        health = player.GetComponent<PlayerHealth>();
        if (motor != null) { motor.LockActions(); locked = true; }
        if (health != null) health.SetSkillInvulnerability(this, true);
        PlayerArrow.Blasted += OnBlast;
        RenderPipelineManager.beginCameraRendering += BeforeRender;
        // 起始角度：從玩家這側的側後方開始
        orbitAngle = -40f;
        lastArrowFocus = player.position + Vector3.up * 1.4f;
    }

    void OnBlast(PlayerArrow arrow, Vector3 at)
    {
        if (!arrows.Contains(arrow) && !meteors.Contains(arrow)) return;
        hits++;
        punch = 1f; shake = 1f;
        PadRumble.Pulse(.6f, .9f, .1f);
        if (firstHitAt < 0f)
        {
            firstHitAt = Time.unscaledTime;
            cutFromPos = shotPos; cutFromRot = shotRot; cutFromFov = shotFov;
        }
        if (hits >= expected && endAt < 0f) endAt = Time.unscaledTime + holdAfterLast;
    }

    void Update()
    {
        if (slowed) Time.timeScale = slowScale;   // 其他系統（頓幀…）改了也拉回慢動作
        float t = Time.unscaledTime - start;
        // 保險：箭射歪了 / 目標不見了也不會卡在慢動作裡
        if (endAt < 0f)
        {
            bool anyAlive = directPending;
            foreach (var a in arrows) if (a != null) { anyAlive = true; break; }
            foreach (var a in meteors) if (a != null) { anyAlive = true; break; }
            if (!anyAlive || t > 8f || (firstHitAt > 0f && Time.unscaledTime - firstHitAt > 5f) || target == null)
                endAt = Time.unscaledTime + (firstHitAt > 0f ? holdAfterLast : .1f);
        }
        if (endAt > 0f && Time.unscaledTime >= endAt && handoffAt < 0f)
        {
            handoffAt = Time.unscaledTime;
            RestoreTime();
        }
        if (handoffAt > 0f && Time.unscaledTime - handoffAt >= handoffSeconds) Destroy(gameObject);
    }

    void LateUpdate()
    {
        if (cam == null) { Destroy(gameObject); return; }
        ComputeShot();
        // 鏡頭方向平滑一點：段落切換（往天空看 → 跟箭）時不會一下子跳過去
        if (!hasRot) { curRot = shotRot; hasRot = true; }
        curRot = Quaternion.Slerp(curRot, shotRot, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        shotRot = curRot;
        punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 4f);
        shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 3f);
        if (handoffAt > 0f)
        {
            // 交接：這時相機上是 Cinemachine 剛算好的玩家鏡頭，從技能鏡頭混過去
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - handoffAt) / handoffSeconds));
            Transform ct = cam.transform;
            ct.SetPositionAndRotation(Vector3.Lerp(shotPos, ct.position, w), Quaternion.Slerp(shotRot, ct.rotation, w));
            cam.fieldOfView = Mathf.Lerp(shotFov, savedFov, w);
            return;
        }
        Apply();
    }

    void BeforeRender(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam && handoffAt < 0f) Apply();
    }

    void Apply()
    {
        Vector3 s = shake > 0f ? Random.insideUnitSphere * (.06f * shake) : Vector3.zero;
        cam.transform.SetPositionAndRotation(shotPos + s, shotRot);
        cam.fieldOfView = shotFov;
    }

    void ComputeShot()
    {
        float dt = Time.unscaledDeltaTime;
        Vector3 enemy = target != null ? Chest(target) : lastArrowFocus;
        Vector3 me = player != null ? player.position + Vector3.up * 1.3f : enemy;
        Vector3 d = enemy - me; d.y = 0f;
        Vector3 fwd = d.sqrMagnitude > .01f ? d.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        float total = Mathf.Max(1f, d.magnitude);

        if (firstHitAt < 0f && arrows.Count == 0)
        {
            // 第零段：往天空射。玩家側前方、低角度往上看，看著流星雨的箭衝上天
            Vector3 up = me;
            int m = 0; Vector3 msum = Vector3.zero;
            foreach (var a in meteors) if (a != null) { msum += a.transform.position; m++; }
            if (m > 0) up = Vector3.Lerp(me, msum / m, .3f);
            Vector3 camDir = Quaternion.AngleAxis(-55f, Vector3.up) * side;   // 側邊偏前
            Vector3 want0 = me + camDir * 4.2f - fwd * .5f + Vector3.up * -.55f;
            if (!hasSmooth) { smoothPos = want0; hasSmooth = true; }
            smoothPos = Vector3.SmoothDamp(smoothPos, want0, ref smoothVel, .12f, Mathf.Infinity, dt);
            shotPos = smoothPos;
            shotRot = Quaternion.LookRotation(up + Vector3.up * .6f - shotPos);
            shotFov = 58f;
            return;
        }

        if (firstHitAt < 0f)
        {
            // 第一段：跟著箭群飛。箭群中心 = 還在飛的箭的平均位置
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var a in arrows) if (a != null) { sum += a.transform.position; n++; }
            if (n > 0) lastArrowFocus = sum / n;
            Vector3 c = lastArrowFocus;
            float p = Mathf.Clamp01(Vector3.Dot(c - me, fwd) / total);
            orbitAngle = Mathf.Lerp(-40f, 28f, Mathf.SmoothStep(0f, 1f, p));        // 從側後方繞到側前方
            float dist = Mathf.Lerp(5.2f, 2.4f, p);                                   // 越拉越近
            float height = Mathf.Lerp(1.3f, .55f, p);
            Vector3 dir = Quaternion.AngleAxis(-orbitAngle, Vector3.up) * side;     // 正值 = 往敵人那側轉
            Vector3 want = c + dir * dist + Vector3.up * height;
            if (!hasSmooth) { smoothPos = want; hasSmooth = true; }
            smoothPos = Vector3.SmoothDamp(smoothPos, want, ref smoothVel, .08f, Mathf.Infinity, dt);
            Vector3 look = Vector3.Lerp(c, enemy, .25f + .45f * p);
            shotPos = smoothPos;
            shotRot = Quaternion.LookRotation(look - shotPos) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-4f, 3f, p));
            shotFov = Mathf.Lerp(55f, 40f, p);
            return;
        }

        // 第二段：繞著敵人慢慢轉、看著他身上一下一下炸開
        float since = Time.unscaledTime - firstHitAt;
        orbitAngle += 22f * dt;
        Vector3 odir = Quaternion.AngleAxis(-orbitAngle, Vector3.up) * side;
        float radius = Mathf.Lerp(4.6f, 3.8f, Mathf.Clamp01(since / 1.5f));
        // 直射的都炸完、流星雨還在天上：鏡頭壓低、拉遠一點、往上看敵人頭頂的天空
        bool directDone = !directPending;
        foreach (var a in arrows) if (a != null) { directDone = false; break; }
        bool meteorsLeft = false;
        foreach (var a in meteors) if (a != null) { meteorsLeft = true; break; }
        float upLook = Mathf.SmoothDamp(lookUp, directDone && meteorsLeft ? 1f : 0f, ref lookUpVel, .25f, Mathf.Infinity, dt);
        lookUp = upLook;
        Vector3 pos = enemy + odir * (radius + 1.8f * upLook) + Vector3.up * Mathf.Lerp(.9f, -.2f, upLook);
        Quaternion rot = Quaternion.LookRotation(enemy + Vector3.up * Mathf.Lerp(.15f, 2.2f, upLook) - pos);
        float fov = Mathf.Lerp(50f, 62f, upLook) - 9f * punch;
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / .22f));      // 從跟箭的鏡頭快速甩過去
        shotPos = Vector3.Lerp(cutFromPos, pos, blend);
        shotRot = Quaternion.Slerp(cutFromRot, rot, blend);
        shotFov = Mathf.Lerp(cutFromFov, fov, blend);
    }

    static Vector3 Chest(Transform t)
    {
        bool has = false; var b = new Bounds(t.position, Vector3.zero);
        foreach (var c in t.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;
            if (!has) { b = c.bounds; has = true; } else b.Encapsulate(c.bounds);
        }
        return has ? new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, .6f), b.center.z) : t.position + Vector3.up * 1.2f;
    }

    void RestoreTime()
    {
        if (!slowed) return;
        Time.timeScale = savedTimeScale;
        slowed = false;
    }

    void OnDestroy()
    {
        RestoreTime();
        PlayerArrow.Blasted -= OnBlast;
        RenderPipelineManager.beginCameraRendering -= BeforeRender;
        if (cam != null && handoffAt < 0f) cam.fieldOfView = savedFov;
        if (locked && motor != null) motor.UnlockActions();
        if (health != null) health.SetSkillInvulnerability(this, false);
        if (Active == this) Active = null;
    }
}
