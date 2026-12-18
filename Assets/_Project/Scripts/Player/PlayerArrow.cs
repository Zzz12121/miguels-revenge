using UnityEngine;

/// <summary>
/// 玩家射出的箭（陸地、船上都用這個）：
///   - 直線飛、帶一點點重力，箭頭跟著飛行方向
///   - 射中一般目標（IDamageable：敵人、弓箭手、Boss、木樁人偶）→ 造成 damage 的傷害
///   - 射中其他東西就插在上面（ArrowRecovery 撿回來）
///   - 飛行時拖一條淡黃色的光；射中會流血的敵人會噴血（HitBloodSpray.Pierce）
///   - 爆裂箭（volley）：射中敵人爆炸。大招五連箭是紅綠色（範圍傷害走 SkillDamageCap），弓的連擊技三連箭是藍紫色（BowStunts）
/// 船戰（場景裡有 VikingBoat）的額外規則：
///   - 射中敵艦的船員（BoatCrewMember）→ 船員受傷 / 倒下；同一段路徑同時碰到船身和船員時算船員
///   - 射中敵艦船身 → 無效（插在船上，跳出「無效」）
///   - 低於海面（waterLevel）→ 掉進海裡濺起水花。陸地上 PlayerCombat 會把 waterLevel 設成負無限大（不做這個判定）
/// </summary>
public class PlayerArrow : MonoBehaviour
{
    public Vector3 velocity;
    public float gravity = 4f;
    public float lifeTime = 4f;
    [Tooltip("海面高度：箭低於這個高度就當成落海消失（只有船戰用；陸地上由 PlayerCombat 關掉）")]
    public float waterLevel = 1.3f;
    [HideInInspector] public Transform owner;      // 射箭的玩家（不會射到自己）
    [HideInInspector] public Transform ownerBoat;  // 玩家搭的船
    [HideInInspector] public PlayerCombat shooter; // 射中時通知準心顯示命中
    [HideInInspector] public float damage;         // 射中一般目標（IDamageable）的傷害

    // 爆裂箭：大招五連箭（VoidRendBowVolley，紅綠）、弓的連擊技三連箭（BowStunts，藍紫）
    public enum Style { Normal, Ultimate, BlueViolet }
    [HideInInspector] public Style style;           // 軌跡、爆炸的顏色
    [HideInInspector] public bool volley;           // 爆裂箭：射中敵人會爆炸（範圍傷害 blastDamage）
    [HideInInspector] public float blastDamage;     // 爆炸範圍內每個敵人受到的傷害
    [HideInInspector] public float blastRadius = 2.2f;
    [HideInInspector] public Object blastSource;    // 大招：這次施放（SkillDamageCap 強敵上限）；null = 一般招式，沒有上限
    [HideInInspector] public bool reportAsMove;     // 一般招式：打中跟普攻一樣回報（頓幀、震動、噴血、累積技能條）
    [HideInInspector] public float poisonDps, poisonSeconds;
    [HideInInspector] public GaugeBudget gaugeBudget;   // 連擊技：同一招的箭合計最多累積幾格技能條（null = 不限）   // 大招：爆炸範圍內的敵人中毒（每秒扣 poisonDps，持續 poisonSeconds 秒）

    /// <summary>爆裂箭爆炸了（位置、炸到幾個敵人）：大招的慢動作鏡頭用來切到敵人身上</summary>
    public static event System.Action<PlayerArrow, Vector3> Blasted;
    [HideInInspector] public bool homing;           // 先扇形散開，再轉向 homingPoint（準心那一點）收攏
    [HideInInspector] public Vector3 homingPoint;
    [HideInInspector] public Transform homingTarget;   // 有的話：homingPoint 跟著這個敵人移動
    [HideInInspector] public float homingDelay = .08f, homingTurn = 480f;   // 散開多久後開始轉、每秒最多轉幾度

    float spawnTime;
    Vector3 lastHomingTargetPos;
    bool stuck;
    static readonly RaycastHit[] hits = new RaycastHit[16];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Blasted = null;

    /// <summary>飛到一半才開始追敵人（例如大招的流星雨箭）：瞄準點跟著敵人移動</summary>
    public void HomeOn(Transform target, Vector3 point)
    {
        homing = true;
        homingPoint = point;
        homingTarget = target;
        if (target != null) lastHomingTargetPos = target.position;
    }

    void Start()
    {
        spawnTime = Time.time;
        if (homingTarget != null) lastHomingTargetPos = homingTarget.position;
        // 墨風格：箭拖一條霜白細絲，沿路甩焦墨點（跟技能 2~4 同一套），不畫發光拖尾
        inkTrail = PlayerInkSpatter.Hero();
        if (inkTrail)
        {
            inkEdge = inkTrail.Track(transform, transform, style == Style.Ultimate ? .85f : style == Style.BlueViolet ? .65f : .5f, silk: true);
            inkTrail.Emit(inkEdge, float.MaxValue, .7f);
            return;
        }
        var glow = new GameObject("ArrowTrailGlow");
        glow.transform.SetParent(transform, false);
        if (style == Style.BlueViolet)
        {
            // 連擊技的箭：藍色的亮線拖成紫色，外面一層紫色的寬光，中間細的白芯
            Trail(gameObject, .3f, .035f, new Color(.85f, .9f, 1f, .95f));
            Trail(glow, .45f, .14f, new Color(.25f, .55f, 1f, .9f), new Color(.65f, .2f, 1f, .9f));
            var violet = new GameObject("ArrowTrailViolet");
            violet.transform.SetParent(transform, false);
            Trail(violet, .55f, .34f, new Color(.55f, .25f, 1f, .45f), new Color(.3f, .15f, .9f, .4f));
            return;
        }
        if (style == Style.Ultimate)
        {
            // 大招的箭：白色的亮芯 + 金黃色的光帶 + 外面一層淡淡的暖黃光暈
            Trail(gameObject, .32f, .045f, new Color(1.6f, 1.55f, 1.35f, 1f));
            Trail(glow, .45f, .16f, new Color(1.5f, 1.2f, .45f, .9f), new Color(1.2f, .7f, .2f, .9f));
            var halo = new GameObject("ArrowTrailHalo");
            halo.transform.SetParent(transform, false);
            Trail(halo, .3f, .34f, new Color(1f, .85f, .45f, .3f), new Color(1f, .6f, .2f, .3f));
            return;
        }
        // 淡黃色的飛行軌跡：細的亮線 + 外面一層很淡的寬光（加亮混合，配合 Bloom 會微微發光）
        Trail(gameObject, .38f, .055f, new Color(1.6f, 1.45f, .75f, .95f));
        Trail(glow, .3f, .2f, new Color(1f, .85f, .4f, .35f));
    }

    static Material trailMat;

    static void Trail(GameObject go, float time, float width, Color color) => Trail(go, time, width, color, color);

    static void Trail(GameObject go, float time, float width, Color color, Color tail)
    {
        if (trailMat == null) trailMat = BossRageEffect.CreateParticleMaterial(Texture2D.whiteTexture, true);
        var trail = go.AddComponent<TrailRenderer>();
        trail.time = time;
        trail.startWidth = width;
        trail.endWidth = 0f;
        trail.minVertexDistance = .05f;
        trail.numCapVertices = 2;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.sharedMaterial = trailMat;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(tail, 1f) },
                  new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a * .5f, .4f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
    }

    void Update()
    {
        if (stuck) return;
        if (Time.time - spawnTime > lifeTime) { Destroy(gameObject); return; }

        Vector3 from = transform.position;
        if (homingTarget != null && homing)
        {
            homingPoint += homingTarget.position - lastHomingTargetPos;   // 敵人走了多少，瞄準點就跟著移多少
            lastHomingTargetPos = homingTarget.position;
        }
        if (homing && Time.time - spawnTime >= homingDelay)
        {
            Vector3 to = homingPoint - from;
            if (to.sqrMagnitude < .25f || Vector3.Dot(to, velocity) <= 0f)
            {
                // 到了 / 已經飛過頭，卻沒碰到敵人的碰撞體（敵人剛好被擊退、往旁邊走）：
                // 追著敵人的技能箭直接在敵人身上炸開，不要變成普通箭往下掉在地上
                if (volley && homingTarget != null && to.sqrMagnitude < 4f)
                {
                    var victim = homingTarget.GetComponentInParent<IDamageable>();
                    if (victim != null && !victim.IsDead) { transform.position = homingPoint; Explode(homingPoint); return; }
                }
                homing = false;   // 之後直線飛
            }
            else velocity = Vector3.RotateTowards(velocity, to.normalized * velocity.magnitude, homingTurn * Mathf.Deg2Rad * Time.deltaTime, 0f);
        }
        velocity += Vector3.down * (homing ? 0f : gravity) * Time.deltaTime;
        Vector3 step = velocity * Time.deltaTime;
        float len = step.magnitude;
        if (len > 0.0001f)
        {
            int n = Physics.RaycastNonAlloc(from, step / len, hits, len, ~0, QueryTriggerInteraction.Ignore);
            if (n > 0 && Resolve(n)) return;
        }

        transform.position = from + step;
        if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);

        if (transform.position.y < waterLevel)
        {
            PlayerInkSpatter.Puff(null, transform.position, Vector3.up, new Color(0.8f, 0.9f, 1f, 0.7f));
            GameAudio.Play("SFX/RPG/cloth4", transform.position, 0.5f, 1.4f, 0.1f, 1f, 30f);
            Destroy(gameObject);
        }
    }

    /// <summary>處理這一步碰到的東西；回傳 true = 箭停下來了</summary>
    bool Resolve(int n)
    {
        // 1. 船員優先
        BoatCrewMember crew = null;
        RaycastHit crewHit = default;
        float crewDist = float.MaxValue;
        // 2. 其他擋住箭的東西（最近的那個）
        RaycastHit block = default;
        float blockDist = float.MaxValue;

        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            Transform t = h.collider.transform;
            if (owner != null && t.IsChildOf(owner)) continue;
            if (ownerBoat != null && t.IsChildOf(ownerBoat)) continue;
            if (ArrowPassThrough.On(h.collider)) continue;   // 吊橋的隱形扶手：箭穿過去

            var c = h.collider.GetComponentInParent<BoatCrewMember>();
            if (c != null && !c.IsDead)
            {
                if (h.distance < crewDist) { crew = c; crewHit = h; crewDist = h.distance; }
                continue;
            }
            if (h.distance < blockDist) { block = h; blockDist = h.distance; }
        }

        if (volley && crew != null) { Explode(crewHit.point); return true; }
        if (crew != null)
        {
            crew.TakeDamage(1f, crewHit.point);
            HitBloodSpray.Pierce(crew, crewHit.point, velocity);   // 命中流血
            if (shooter != null) shooter.NotifyArrowHit(true);
            Destroy(gameObject);
            return true;
        }
        if (blockDist < float.MaxValue)
        {
            var boat = block.collider.GetComponentInParent<EnemyBoat>();
            var target = damage > 0f || volley ? block.collider.GetComponentInParent<IDamageable>() : null;
            if (volley && !BowCombatRules.IsEnemy(target)) target = null;   // 技能的箭只打敵人：射到樹、石頭就插在上面，不爆炸、不扣血
            if (volley && boat == null && target != null && !target.IsDead) { Explode(block.point); return true; }
            if (boat != null)
            {
                boat.ShowInvalidHit(block.point); // 射到船身：無效
                if (shooter != null) shooter.NotifyArrowHit(false);
            }
            else if (target != null && !target.IsDead)
            {
                float dealt = damage * BossHealth.ArrowScale(target);
                target.TakeDamage(dealt, block.point);
                HitBloodSpray.Pierce(target, block.point, velocity);   // 命中流血
                if (shooter != null) shooter.NotifyArrowHit(true, damage: dealt);   // 技能條照這支箭真正的傷害累積
                GameAudio.Play("SFX/RPG/knifeSlice", block.point, 0.6f, 1.3f, 0.1f, 1f, 30f);
                Destroy(gameObject);
                return true;
            }
            else GameAudio.Play("SFX/RPG/chop", block.point, 0.5f, 1.5f, 0.1f, 1f, 30f);
            Stick(block);
            return true;
        }
        return false;
    }

    /// <summary>爆裂箭射中敵人：爆炸，範圍內每個敵人都受傷、噴血</summary>
    void Explode(Vector3 at)
    {
        if (style == Style.Ultimate) SkillBurstFx.ToxicBlast(at, blastRadius);   // 大招：黃紅色粒子大爆炸（帶一點紫）
        else SkillBurstFx.ArrowBlast(at, blastRadius, style == Style.BlueViolet);
        Blasted?.Invoke(this, at);
        var recover = GetComponent<ArrowRecover>();
        if (recover != null) recover.HitAt(at);   // 撿得回來的箭掉在敵人身邊
        GameAudio.Play("SFX/Gen/hit_heavy_" + Random.Range(1, 3), at, 1f, 1.1f, 0.08f, 1f, 40f);
        ThirdPersonCamera.ShakeMain(0.16f, 0.12f);
        PadRumble.Hit(1f);
        var seen = new System.Collections.Generic.HashSet<IDamageable>();
        bool any = false;
        foreach (var c in Physics.OverlapSphere(at, blastRadius, ~0, QueryTriggerInteraction.Collide))
        {
            if (owner != null && c.transform.IsChildOf(owner)) continue;
            var t = c.GetComponentInParent<IDamageable>();
            if (t == null || t.IsDead || !seen.Add(t) || !BowCombatRules.IsEnemy(t)) continue;   // 爆炸只傷敵人（樹、石頭不算）
            if (t is Component tc && owner != null && tc.transform.IsChildOf(owner)) continue;
            Vector3 point = c.bounds.ClosestPoint(at);
            if (reportAsMove && shooter != null)
            {
                // 一般招式：沒有強敵上限；跟普攻一樣回報（噴血由 HitBloodSpray 聽 OnHitLanded 處理）
                float dealt = blastDamage * BossHealth.ArrowScale(t);
                t.TakeDamage(dealt, point);
                shooter.ReportSkillHit(dealt, t, point, false, countsAsSkill: false, gainsGauge: gaugeBudget == null || gaugeBudget.Take());
                any = true;
                continue;
            }
            if (poisonDps > 0f) ArrowPoison.Apply(t, poisonDps, poisonSeconds);   // 箭毒的 Boss 倍率在 ArrowPoison 裡乘   // 中毒：持續慢慢扣血
            if (SkillDamageCap.Deal(blastSource, t, blastDamage * BossHealth.ArrowScale(t), point) <= 0f) continue;
            HitBloodSpray.Pierce(t, point, (point - at).sqrMagnitude > 1e-4f ? point - at : velocity);
            any = true;
        }
        // 只顯示命中提示：大招（blastSource）的爆炸不累積技能條；連擊技（reportAsMove）上面 ReportSkillHit 已經算過一次
        if (shooter != null && any) shooter.NotifyArrowHit(true, dealtHit: false);
        Destroy(gameObject);
    }

    /// <summary>插在打到的東西上，過幾秒消失</summary>
    PlayerInkSpatter inkTrail;
    InkSpatter.Edge inkEdge;
    void OnDestroy() { if (inkTrail) inkTrail.Release(inkEdge); }

    void Stick(RaycastHit hit)
    {
        if (inkTrail) { inkTrail.Release(inkEdge); inkEdge = null; }
        stuck = true;
        transform.position = hit.point - transform.forward * 0.3f;
        transform.SetParent(hit.collider.transform, true);
        Destroy(gameObject, 3f);
    }
}
