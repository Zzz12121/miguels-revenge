using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 百足駭骨技能「殘影圍殺」：
///   1. 衝到玩家周圍的圓上（Dash 蓄力姿勢 + 快速位移）
///   2. 以極快速度繞玩家轉圈 encircleDuration 秒，沿路留下殘影（預設是本體貼圖的半透明殘影；naturalAfterimage 關掉 = 紅色發光殘影）（這時候還沒有警示圈）
///   3. 時間到 → 停下轉向玩家 → Pounce 撲擊。落地前 telegraphLead 秒（預設 0.5）在玩家腳下出現警示圈並鎖定位置，
///      Boss 撲向那個圈。落地時玩家還在圈裡、而且腳踩在地上才會受傷：這 0.5 秒內跳起來或跑出圈外就能躲過
///
/// 畫面（inkStyle 開著，預設）：殘影改成跟玩家技能 2「踏風」同一支墨殘影 shader（黑墨身影、邊緣透暗紅、從邊緣蒸散），
/// 腳下改成骨灰墨（SkeletonCentipedeAshInk），撲擊落地炸開骨灰墨環。只換畫面，繞圈 / 撲擊 / 傷害邏輯沒動。
/// 從衝到圓上到撲擊落地前，Boss 完全不能攻擊（BossHealth.Untouchable）：不扣血、玩家的追擊招式也不會追過去
/// （以前跳劈會追著繞圈的 Boss 跳出地圖）。落地後的收招硬直就可以打了。
/// 技能執行期間由這個元件直接移動 Boss 的 Transform，Boss AI 要等 IsRunning 變回 false 再接手。
/// 傷害走 PlayerHealth.TakeDamage，所以翻滾無敵、舉盾格擋都照常有效。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SkeletonCentipedeAnimationDriver))]
public class SkeletonCentipedeEncircleSkill : MonoBehaviour
{
    [Header("繞圈")]
    [Tooltip("繞圈半徑（公尺）")]
    public float orbitRadius = 8f;
    [Tooltip("繞圈角速度（度 / 秒）")]
    public float orbitDegreesPerSecond = 320f;
    [Tooltip("繞圈多久後撲擊（秒）")]
    public float encircleDuration = 3f;
    [Tooltip("繞圈時身體往內傾斜的角度")]
    public float leanAngle = 14f;
    [Tooltip("繞圈時爬行動畫的播放倍率")]
    public float crawlPlaybackRate = 3.2f;
    [Tooltip("衝到圓上花的時間（秒）")]
    public float entryDuration = 0.35f;

    [Header("撲擊")]
    public float damage = 30f;
    [Tooltip("落地傷害半徑（公尺）")]
    public float hitRadius = 4f;
    public float knockback = 9f;
    public float leapHeight = 4f;
    [Tooltip("要和 Pounce 動畫一致：觸發後幾秒離地、幾秒落地")]
    public float leapStart = 0.25f;
    public float leapEnd = 0.55f;
    public float recoverTime = 0.75f;
    [Tooltip("撲到玩家前方多少公尺停下（不要整隻疊在玩家身上）")]
    public float landShort = 2.5f;
    [Tooltip("落地前幾秒出現警示圈（圈的位置在出現時鎖定）")]
    public float telegraphLead = 0.5f;
    [Tooltip("落地那一刻玩家腳底離地超過這個高度 = 跳起來躲過")]
    public float jumpClearance = 0.6f;

    [Header("殘影")]
    public Material afterimageMaterial;
    [ColorUsage(true, true)] public Color afterimageColor = new Color(2.2f, 0.12f, 0.08f, 0.55f);
    public float afterimageInterval = 0.05f;
    public float afterimageLifetime = 0.4f;
    [Tooltip("勾起來 = 一般殘影：用本體的貼圖、半透明、慢慢淡掉；關掉 = 原本的紅色發光殘影（afterimageColor）")]
    public bool naturalAfterimage = true;
    [Tooltip("一般殘影的顏色（乘在本體貼圖上）與一開始的透明度")]
    public Color naturalAfterimageTint = new Color(0.85f, 0.85f, 0.9f, 0.45f);

    [Header("骨灰墨風格")]
    [Tooltip("開：墨殘影＋骨灰墨；關：原本的貼圖 / 紅光殘影和煙塵")]
    public bool inkStyle = true;
    [Tooltip("墨殘影邊緣透出的顏色")]
    [ColorUsage(false, true)] public Color inkGhostTone = new Color(.95f, .1f, .07f);
    [Tooltip("墨殘影的不透明度")]
    [Range(0f, 1.5f)] public float inkGhostStrength = .85f;

    [Header("警示圈 / 特效")]
    public Material telegraphMaterial;
    [ColorUsage(true, true)] public Color telegraphColor = new Color(3f, 0.15f, 0.1f, 1f);
    public GameObject landingSlamPrefab;
    public GameObject landingDebrisPrefab;
    public GameObject dustPrefab;
    public float landingEffectScale = 3f;
    public float dustInterval = 0.12f;
    public float dustScale = 1.6f;
    [Tooltip("繞圈時要不要噴原本的大團煙霧（dustPrefab）。關掉 = 改成只沿路徑貼地冒煙（同一張煙霧材質）+ 紅色火星（SkeletonCentipedeEncircleTrailFx），畫面不會被煙蓋滿")]
    public bool heavyDust = false;

    public bool IsRunning { get; private set; }

    /// <summary>技能開始。</summary>
    public event Action Started;

    /// <summary>撲擊落地：落地位置、這次有沒有打中玩家。</summary>
    public event Action<Vector3, bool> PounceLanded;

    /// <summary>技能結束（正常結束或被死亡打斷）。</summary>
    public event Action Finished;

    SkeletonCentipedeAnimationDriver driver;
    SkinnedMeshRenderer[] skins;
    readonly Queue<Ghost> ghostPool = new();
    readonly List<Ghost> activeGhosts = new();
    LineRenderer telegraph;
    float groundOffset;
    Coroutine routine;
    MaterialPropertyBlock block;
    Quaternion facingFix = Quaternion.identity;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    class Ghost
    {
        public GameObject go;
        public Mesh[] meshes;
        public MeshRenderer[] renderers;
        public float bornAt;
    }

    void Awake()
    {
        driver = GetComponent<SkeletonCentipedeAnimationDriver>();
        ai = GetComponent<SkeletonCentipedeBossAI>();
        health = GetComponent<BossHealth>();
        skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        block = new MaterialPropertyBlock();
        if (inkStyle) ink = SkeletonCentipedeAshInk.For(this);

        // 模型的頭不一定正對 +Z：用「尾 → 頭」算出偏差，轉向時補回來
        Transform head = null, tailEnd = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name.EndsWith("Head_0")) head = t;
            else if (t.name == "bone_7") tailEnd = t;
        }
        if (head != null && tailEnd != null)
        {
            Vector3 local = transform.InverseTransformDirection(head.position - tailEnd.position);
            local.y = 0f;
            if (local.sqrMagnitude > 0.0001f) facingFix = Quaternion.Inverse(Quaternion.LookRotation(local));
        }
    }

    void OnDisable()
    {
        Stop();
        // 殘影是靠 Update 慢慢淡掉的：元件被關掉（例如被玩家大招挑起來、在空中死掉）就不會再淡，
        // 會一直亮著停在原地，看起來像還有一堆分身沒死。關掉時直接收起來。
        foreach (var g in activeGhosts) if (g.go != null) { g.go.SetActive(false); ghostPool.Enqueue(g); }
        activeGhosts.Clear();
    }

    void OnDestroy()
    {
        foreach (var g in ghostPool) DestroyGhost(g);
        foreach (var g in activeGhosts) DestroyGhost(g);
        if (telegraph != null) Destroy(telegraph.gameObject);
        foreach (var m in naturalMats.Values) if (m != null) Destroy(m);
    }

    public bool TryStart()
    {
        if (IsRunning || driver.IsDead) return false;
        routine = StartCoroutine(Run());
        return true;
    }

    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        StopTrail();
        SetUntouchable(false);
        if (telegraph != null) telegraph.enabled = false;
        if (IsRunning)
        {
            IsRunning = false;
            if (driver != null && !driver.IsDead) driver.SetMoveSpeed(0f);
            Finished?.Invoke();
        }
    }

    SkeletonCentipedeBossAI ai;
    BossHealth health;

    void SetUntouchable(bool value)
    {
        if (health != null) health.Untouchable = value;
    }

    void Update()
    {
        FadeGhosts();
    }

    IEnumerator Run()
    {
        IsRunning = true;
        SetUntouchable(true);
        Started?.Invoke();
        groundOffset = transform.position.y - GroundY(transform.position);
        var player = PlayerHealth.Find();

        // 1. 衝到圓上：從玩家看過來 Boss 現在的方向，就是起始角度
        Vector3 center = Center(player);
        Vector3 fromCenter = transform.position - center;
        fromCenter.y = 0f;
        if (fromCenter.sqrMagnitude < 0.01f) fromCenter = -transform.forward;
        float angle = Mathf.Atan2(fromCenter.z, fromCenter.x) * Mathf.Rad2Deg;

        driver.SetMoveSpeed(1f);
        driver.SetCrawlPlaybackRate(crawlPlaybackRate);
        Vector3 entryFrom = transform.position;
        float nextGhost = 0f, nextDust = 0f;
        for (float t = 0f; t < entryDuration; t += Time.deltaTime)
        {
            if (driver.IsDead) { Stop(); yield break; }
            center = Center(player);
            Vector3 target = OrbitPoint(center, angle);
            Vector3 p = Vector3.Lerp(entryFrom, target, Mathf.SmoothStep(0f, 1f, t / entryDuration));
            Face(target - entryFrom, 0f);
            Place(p);
            TickTrail(ref nextGhost, ref nextDust);
            yield return null;
        }

        // 2. 高速繞圈 + 殘影（警示圈等到撲擊前才出現）
        float elapsed = 0f;
        while (elapsed < encircleDuration)
        {
            if (driver.IsDead) { Stop(); yield break; }
            elapsed += Time.deltaTime;
            angle += orbitDegreesPerSecond * Time.deltaTime;
            center = Center(player);
            Vector3 p = OrbitPoint(center, angle);
            // 切線方向（逆時針繞）＝ 頭朝的方向，身體往圓心傾
            Vector3 tangent = new Vector3(-Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad));
            Face(tangent, leanAngle);
            Place(p);
            TickTrail(ref nextGhost, ref nextDust);
            yield return null;
        }

        // 3. 撲擊：停下、轉向玩家、跳過去。落地前 telegraphLead 秒出現警示圈並鎖定位置
        StopTrail();
        driver.SetMoveSpeed(0f);
        center = Center(player);
        Vector3 start = transform.position;
        Vector3 toPlayer = center - start;
        toPlayer.y = 0f;
        Face(toPlayer, 0f);
        driver.PlayPounce();

        float showAt = Mathf.Max(0f, leapEnd - telegraphLead);
        bool shown = false;
        Vector3 zone = center;       // 警示圈的中心（出現時鎖定）
        Vector3 landing = start;
        bool leapLocked = false;
        float pounceT = 0f;
        while (pounceT < leapEnd)
        {
            if (driver.IsDead) { Stop(); yield break; }
            pounceT += Time.deltaTime;
            if (!shown && pounceT >= showAt)
            {
                shown = true;
                zone = Center(player);
                ShowTelegraph(true);
            }
            if (!leapLocked && pounceT >= leapStart)
            {
                // 離地那一刻往警示圈跳（落在圈的前緣，不整隻疊在圈中間）
                leapLocked = true;
                Vector3 aimAt = shown ? zone : Center(player);
                Vector3 dir = aimAt - start;
                dir.y = 0f;
                float dist = Mathf.Max(0f, dir.magnitude - landShort);
                landing = start + (dir.sqrMagnitude > 0.001f ? dir.normalized * dist : Vector3.zero);
                Face(dir, 0f);
            }
            if (leapLocked)
            {
                float u = Mathf.Clamp01((pounceT - leapStart) / Mathf.Max(0.01f, leapEnd - leapStart));
                Vector3 p = Vector3.Lerp(start, landing, u);
                // 跳躍的底線跟著路徑上的地形走（跳過土坡時不會穿過坡）
                float baseY = ai != null ? ai.RestY(p) : Mathf.Lerp(GroundY(start), GroundY(landing), u) + groundOffset;
                if (SkeletonCentipedeBossAI.TerrainY(landing, out float lg)) baseY = Mathf.Max(baseY, lg - 3f + groundOffset);   // 從崖邊起跳也不會先掉下去
                p.y = baseY + 4f * leapHeight * u * (1f - u);
                transform.position = p;
            }
            if (shown) UpdateTelegraph(zone, Mathf.Clamp01((pounceT - showAt) / Mathf.Max(0.01f, leapEnd - showAt)));
            yield return null;
        }
        if (!shown) zone = Center(player);

        Place(landing);
        SetUntouchable(false);   // 落地：可以打了
        ShowTelegraph(false);
        bool hit = DealDamage(player, zone);
        if (ink != null) ink.Slam(new Vector3(zone.x, GroundY(zone), zone.z), transform.forward, ink.BodyScale * 1.1f, hitRadius);
        else
        {
            Spawn(landingSlamPrefab, new Vector3(zone.x, GroundY(zone), zone.z), landingEffectScale);
            Spawn(landingDebrisPrefab, new Vector3(landing.x, GroundY(landing), landing.z), landingEffectScale * 0.8f);
        }
        ThirdPersonCamera.ShakeMain(0.35f, 0.35f);
        PounceLanded?.Invoke(landing, hit);

        yield return new WaitForSeconds(recoverTime);
        routine = null;
        IsRunning = false;
        Finished?.Invoke();
    }

    Vector3 Center(PlayerHealth player)
    {
        if (player != null && !player.IsDead) return player.transform.position;
        // 場景裡沒有玩家（純預覽）：繞自己前方的一個點
        return transform.position + transform.forward * orbitRadius;
    }

    Vector3 OrbitPoint(Vector3 center, float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
        // 玩家站在島邊 / 懸崖邊：繞圈的點如果在崖下（地面比玩家腳下低 3 公尺以上），半徑縮小，不要繞到懸崖外面掉下去
        // （整圈都在崖外的話用最小的半徑，高度由 Place 擋住，不會掉進海裡）
        if (SkeletonCentipedeBossAI.TerrainY(center, out float centerGround))
        {
            float r = orbitRadius;
            for (; r > orbitRadius * 0.3f; r -= orbitRadius * 0.15f)
                if (!SkeletonCentipedeBossAI.TerrainY(center + dir * r, out float g) || g > centerGround - 3f)
                    return center + dir * r;
            return center + dir * Mathf.Max(r, orbitRadius * 0.3f);
        }
        return center + dir * orbitRadius;
    }

    void Place(Vector3 p)
    {
        // 有 Boss AI：用它的高度（沿著身體前後取地形最高點，頭 / 尾伸到土坡上也不會埋進去）
        p.y = ai != null ? ai.RestY(p) : GroundY(p) + groundOffset;
        // 不要比玩家腳下低 3 公尺以上（玩家站在崖邊時，寧可在崖邊懸空一下，也不要掉下懸崖）
        var player = PlayerHealth.Find();
        if (player != null && !player.IsDead && SkeletonCentipedeBossAI.TerrainY(player.transform.position, out float pg))
            p.y = Mathf.Max(p.y, pg - 3f + groundOffset);
        transform.position = p;
    }

    void Face(Vector3 dir, float lean)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        // 逆時針繞時圓心在左邊，所以往左傾（繞 forward 正轉）
        transform.rotation = Quaternion.LookRotation(dir) * Quaternion.AngleAxis(lean, Vector3.forward) * facingFix;
    }

    /// <summary>落地：玩家在警示圈（zone，半徑 hitRadius）裡、而且腳踩在地上才算打中</summary>
    bool DealDamage(PlayerHealth player, Vector3 zone)
    {
        if (player == null || player.IsDead) return false;
        Vector3 away = player.transform.position - zone;
        away.y = 0f;
        if (away.magnitude > hitRadius) return false;                                          // 跑出圈外
        if (player.FeetY - GroundY(player.transform.position) > jumpClearance) return false;   // 跳起來了
        Vector3 push = (away.sqrMagnitude > 0.001f ? away.normalized : transform.forward) * knockback + Vector3.up * 4f;
        return player.TakeDamage(damage, push, false, "被百足駭骨撲殺");
    }

    // ───────── 殘影 ─────────

    void TickTrail(ref float nextGhost, ref float nextDust)
    {
        if (Time.time >= nextGhost)
        {
            nextGhost = Time.time + afterimageInterval;
            SpawnGhost();
        }
        Vector3 ground = new Vector3(transform.position.x, GroundY(transform.position), transform.position.z);
        if (ink != null)
        {
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            Vector3 velocity = inkHasLast ? (transform.position - inkLastPos) / dt : Vector3.zero;
            inkLastPos = transform.position; inkHasLast = true;
            ink.Trail(ref inkCarried, ground, velocity, ink.BodyScale * .7f, haze: true);
        }
        else if (!heavyDust)
        {
            if (trailFx == null) trailFx = SkeletonCentipedeEncircleTrailFx.Create(transform, SmokeMaterial(), haze: true);
            trailFx.Emit(true, ground);
        }
        else if (dustPrefab != null && Time.time >= nextDust)
        {
            nextDust = Time.time + dustInterval;
            Spawn(dustPrefab, new Vector3(transform.position.x, GroundY(transform.position), transform.position.z), dustScale);
        }
    }

    SkeletonCentipedeEncircleTrailFx trailFx;

    /// <summary>沿用原本大團煙霧（dustPrefab）的材質，路徑煙看起來跟以前同一種煙</summary>
    Material SmokeMaterial()
    {
        var r = dustPrefab != null ? dustPrefab.GetComponentInChildren<ParticleSystemRenderer>(true) : null;
        return r != null ? r.sharedMaterial : null;
    }

    void StopTrail() { inkHasLast = false; if (trailFx != null) trailFx.Emit(false, trailFx.transform.position); }

    SkeletonCentipedeAshInk ink;
    float inkCarried;
    Vector3 inkLastPos;
    bool inkHasLast;

    void SpawnGhost()
    {
        if ((afterimageMaterial == null && ink == null) || skins.Length == 0) return;
        var g = ghostPool.Count > 0 ? ghostPool.Dequeue() : CreateGhost();
        for (int i = 0; i < skins.Length; i++)
        {
            var skin = skins[i];
            // useScale 要用 false：Boss 被放大 5 倍時，true 烤出來的網格會小 5 倍（殘影變迷你）
            skin.BakeMesh(g.meshes[i], false);
            var t = g.renderers[i].transform;
            t.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        }
        g.bornAt = Time.time;
        g.go.SetActive(true);
        activeGhosts.Add(g);
    }

    readonly Dictionary<SkinnedMeshRenderer, Material> naturalMats = new Dictionary<SkinnedMeshRenderer, Material>();

    /// <summary>一般殘影的材質：拿 afterimageMaterial（URP 粒子 Unlit）複製一份，改成一般半透明混合，貼上本體的貼圖</summary>
    Material NaturalMaterial(SkinnedMeshRenderer skin)
    {
        if (naturalMats.TryGetValue(skin, out var cached) && cached != null) return cached;
        var src = skin.sharedMaterial;
        Texture tex = src == null ? null : src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
        var m = new Material(afterimageMaterial) { name = "SkeletonCentipede_AfterimageNatural", hideFlags = HideFlags.DontSave };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Blend", 0f);   // Alpha
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.DisableKeyword("_ALPHAMODULATE_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        naturalMats[skin] = m;
        return m;
    }

    Ghost CreateGhost()
    {
        var g = new Ghost
        {
            go = new GameObject("SkeletonCentipede_Afterimage"),
            meshes = new Mesh[skins.Length],
            renderers = new MeshRenderer[skins.Length],
        };
        for (int i = 0; i < skins.Length; i++)
        {
            var part = new GameObject($"Part{i}");
            part.transform.SetParent(g.go.transform, false);
            g.meshes[i] = new Mesh { name = "AfterimageMesh" };
            g.meshes[i].MarkDynamic();
            part.AddComponent<MeshFilter>().sharedMesh = g.meshes[i];
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ink != null ? ink.GhostMaterial() : naturalAfterimage ? NaturalMaterial(skins[i]) : afterimageMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            g.renderers[i] = mr;
        }
        return g;
    }

    void FadeGhosts()
    {
        for (int i = activeGhosts.Count - 1; i >= 0; i--)
        {
            var g = activeGhosts[i];
            float u = (Time.time - g.bornAt) / afterimageLifetime;
            if (u >= 1f)
            {
                g.go.SetActive(false);
                activeGhosts.RemoveAt(i);
                ghostPool.Enqueue(g);
                continue;
            }
            if (ink != null)
            {
                // 墨殘影：黑墨身影，邊緣透暗紅，從邊緣蒸散（shader 用 age 自己做淡出）
                ink.GhostBlock(block, inkGhostTone, u, inkGhostStrength);
                foreach (var r in g.renderers) r.SetPropertyBlock(block);
                continue;
            }
            float fade = 1f - u;
            Color c;
            if (naturalAfterimage)
            {
                c = naturalAfterimageTint;   // 一般殘影：顏色不變，只有透明度淡掉
                c.a *= fade * fade;
            }
            else
            {
                c = afterimageColor;
                c.a *= fade * fade;
                c.r *= fade;
                c.g *= fade;
                c.b *= fade;
            }
            block.SetColor(BaseColorId, c);
            foreach (var r in g.renderers) r.SetPropertyBlock(block);
        }
    }

    static void DestroyGhost(Ghost g)
    {
        if (g == null) return;
        foreach (var m in g.meshes) if (m != null) Destroy(m);
        if (g.go != null) Destroy(g.go);
    }

    // ───────── 警示圈 ─────────

    bool telegraphShown;
    void ShowTelegraph(bool show)
    {
        telegraphShown = show;
        if (ink != null) { if (telegraph != null) telegraph.enabled = false; return; }
        if (telegraph == null)
        {
            if (!show || telegraphMaterial == null) return;
            var go = new GameObject("SkeletonCentipede_EncircleTelegraph");
            telegraph = go.AddComponent<LineRenderer>();
            telegraph.sharedMaterial = telegraphMaterial;
            telegraph.loop = true;
            telegraph.useWorldSpace = true;
            telegraph.positionCount = 64;
            telegraph.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            telegraph.receiveShadows = false;
            telegraph.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 線面朝上，平貼地面
        }
        telegraph.enabled = show;
    }

    void UpdateTelegraph(Vector3 center, float progress)
    {
        if (ink != null)
        {
            // 墨警示圈：焦墨外圈、骨白細線、暗紅一筆照進度繞滿（LineRenderer 不畫）
            if (telegraph != null) telegraph.enabled = false;
            if (telegraphShown) ink.Warn(center, Mathf.Lerp(hitRadius * 1.25f, hitRadius, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.3f))), progress);
            return;
        }
        if (telegraph == null || !telegraph.enabled) return;
        // 出現時稍微大一點、0.15 秒內收到撲擊範圍（hitRadius = 實際判定範圍），越接近落地越亮、閃得越快
        float radius = Mathf.Lerp(hitRadius * 1.25f, hitRadius, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.3f)));
        float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * Mathf.Lerp(6f, 28f, progress));
        Color c = telegraphColor * Mathf.Lerp(0.4f, 1.3f, progress) * pulse;
        c.a = Mathf.Lerp(0.35f, 1f, progress);
        telegraph.startColor = telegraph.endColor = c;
        telegraph.widthMultiplier = Mathf.Lerp(0.12f, 0.3f, progress);
        float y = GroundY(center) + 0.06f;
        for (int i = 0; i < telegraph.positionCount; i++)
        {
            float a = i / (float)telegraph.positionCount * Mathf.PI * 2f;
            telegraph.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, y, center.z + Mathf.Sin(a) * radius));
        }
    }

    // ───────── 工具 ─────────

    float GroundY(Vector3 at)
    {
        // 在地形上：直接用地形高度。用射線的話，繞圈的點在土坡裡面時（玩家站在坡邊）射線從坡裡面出發、打不到地面，Boss 會埋進坡裡
        if (SkeletonCentipedeBossAI.TerrainY(at, out float terrainY)) return terrainY;
        var hits = Physics.RaycastAll(at + Vector3.up * 6f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = at.y - groundOffset;
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<PlayerHealth>() != null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return y;
    }

    void Spawn(GameObject prefab, Vector3 position, float scale)
    {
        if (prefab == null) return;
        var fx = Instantiate(prefab, position, Quaternion.LookRotation(Vector3.forward));
        fx.transform.localScale = Vector3.one * scale;
        Destroy(fx, 4f);
    }
}
