using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static InkGesture;

/// <summary>
/// 戰鬥用的墨特效核心（風格跟玩家技能 2~4 的 InkPlayerPaint 同一套），配色由子類別決定：
///   - SkeletonCentipedeAshInk：百足駭骨的骨灰墨＋暗紅
///   - PlayerInkSpatter：玩家普攻、格擋、各種招式、技能 1、弓箭的焦墨＋青玉＋霜白
/// 以下說明以百足為例：
///   - 墨點、骨灰霧、餘燼火星、骨片全部在這裡模擬（世界座標、無物理元件），一次畫完：墨霧一批、墨點一批、骨片用 GPU instancing
///   - 刀光 = 鐮刀掃過的半透明墨幕（會隨時間被筆觸蝕開）＋ 刀尖的骨白刀芯筆觸，取樣後用曲線補點，低幀率也不會變折線
///   - 地面墨痕：重擊落地留下一圈破碎的墨環，暗紅一筆，慢慢淡掉
///   - 遠程墨彈、衝刺 / 繞圈的腳下骨灰、分身消散的骨灰都走同一套
///   - 玩家身邊保留一個看得清楚的窗（keepClear），墨霧不會把玩家蓋掉
/// 配色：焦黑墨（Soot）＋ 骨灰白霧 ＋ 暗紅墨 ＋ 少量 HDR 餘燼紅 / 骨白高光（跟技能 2~4「黑墨＋一個發亮重點色」同一套邏輯）。
///
/// 用法：SkeletonCentipedeAshInk.For(boss) / PlayerInkSpatter.For(player) 取得（每隻百足一個，獨立物件，不在 Boss 底下：分身被刪掉後骨灰仍會飄完）。
/// 只負責畫面，不做傷害判定。拿掉不影響 Boss 邏輯（各特效腳本的 inkStyle 關掉就回到原本的 Hovl 特效）。
/// </summary>
[DefaultExecutionOrder(32000)]
public abstract class InkSpatter : MonoBehaviour
{
    [Header("配色（骨灰墨＋暗紅）")]
    [Tooltip("骨灰霧（偏暖的灰白）")]
    public Color ash = new Color(.47f, .44f, .40f);
    [Tooltip("暗紅墨（墨幕、墨點裡混的紅）")]
    public Color crimson = new Color(.20f, .017f, .019f);
    [Tooltip("餘燼火星（HDR，越亮越像燒紅的骨灰）")]
    [ColorUsage(false, true)] public Color ember = new Color(2.7f, .36f, .12f);
    [Tooltip("骨片顏色")]
    public Color boneChip = new Color(.86f, .80f, .70f);
    [Tooltip("刀尖刀芯的顏色（透明度 0 = 用暗紅墨）")]
    [ColorUsage(true, true)] public Color bladeCore = new Color(0, 0, 0, 0);

    [Header("份量")]
    [Tooltip("粒子數量倍率（效能不夠就調低）")]
    [Range(.25f, 2f)] public float density = 1f;
    [Tooltip("刀光留在畫面上的秒數")]
    public float edgeLife = .34f;
    [Tooltip("玩家身邊保持清楚的半徑（公尺）：墨霧不會蓋住玩家")]
    public float keepClear = .62f;

    public Transform Owner { get; private set; }
    /// <summary>還在飛、會用這支筆的蝙蝠數（蝙蝠比本體活得久時，等牠們散完再收）</summary>
    internal int bats;
    /// <summary>這隻百足的墨特效大小（SkeletonCentipedeSweepVfx 用鐮刀長度設定；其他特效沒有自己的尺寸時拿這個）</summary>
    public float BodyScale { get; set; } = 3f;
    public int Live => live;
    public int Overflow { get; private set; }

    static readonly Dictionary<(Transform, System.Type), InkSpatter> byOwner = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() => byOwner.Clear();

    /// <summary>取得 owner 的這種墨（沒有就建一個，獨立物件）。owner 傳角色根物件上的元件，同一個角色就共用一支筆</summary>
    protected static T For<T>(Component owner) where T : InkSpatter
    {
        if (!owner) return null;
        var root = owner.transform;
        var key = (root, typeof(T));
        if (byOwner.TryGetValue(key, out var found) && found) return (T)found;
        var go = new GameObject(typeof(T).Name);
        var ink = go.AddComponent<T>();
        ink.Owner = root;
        ink.ownerKey = key;
        byOwner[key] = ink;
        return ink;
    }

    /// <summary>墨霧那一批最多幾個頂點（斬擊殘留多的子類別調大）</summary>
    protected virtual int WashCapacity => 14000;

    /// <summary>在建立繪圖資源之前呼叫：子類別在這裡換配色</summary>
    protected virtual void Tint() { }

    // ───────────────────────── 繪圖資源 ─────────────────────────

    InkStripBatch wash, spray;
    Material chipPaint, ghostPaint;
    Mesh[] chips;
    readonly Matrix4x4[][] chipBatch = { new Matrix4x4[256], new Matrix4x4[256] };
    readonly int[] chipCount = new int[2];
    bool instanced, ready;
    (Transform, System.Type) ownerKey;
    Vector4 keep;
    float now;
    static readonly Vector3 up = Vector3.up;

    void OnEnable()
    {
        // 重新編譯後舊的批次已不存在。按角色重新登記，避免舊筆跟替代筆一起畫。
        if (Owner)
        {
            ownerKey = (Owner, GetType());
            if (byOwner.TryGetValue(ownerKey, out var other) && other && other != this)
            {
                Destroy(gameObject);
                return;
            }
            byOwner[ownerKey] = this;
        }
        if (wash != null && spray != null) return;
        Tint();
        instanced = SystemInfo.supportsInstancing;
        wash = new InkStripBatch(transform, "骨灰墨 • 霧", WashCapacity, 4);
        wash.PrepareDrift();
        spray = new InkStripBatch(transform, "骨灰墨 • 飛沫", MaxGrains * 4, 5,
            Resources.Load<Shader>("FinalChapter/Ink/Spindrift"), Resources.Load<Texture2D>("FinalChapter/Ink/Spatter"));
        var scatter = InkFolio.Read("Scatter");
        if (scatter != null) chips = new[] { scatter["Shale"], scatter["Flint"] };
        chipPaint = InkCraft.Make("骨灰墨 • 骨片", .07f, .74f, instanced);
        chipPaint.SetColor(InkCraft.Body, boneChip);
        chipPaint.SetColor(InkCraft.Light, new Color(.42f, .33f, .30f));
        ready = true;
    }

    void OnDisable()
    {
        ready = false;
        // 用 Transform 當 key：Unity 物件被刪掉後 == null，但字典裡的參照本身還在，照樣能移除
        if (ownerKey.Item1 is not null && byOwner.TryGetValue(ownerKey, out var ink) && ink == this) byOwner.Remove(ownerKey);
        wash?.Dispose();
        spray?.Dispose();
        wash = spray = null;
        if (chipPaint) Destroy(chipPaint);
        if (ghostPaint) Destroy(ghostPaint);
        chipPaint = ghostPaint = null;
    }

    // ───────────────────────── 隨機 ─────────────────────────

    uint seed = 1934521;
    float R()
    {
        unchecked { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; }
        return (seed >> 8) * (1f / 16777216);
    }
    float Signed() => R() * 2 - 1;
    Vector3 Scatter() => new Vector3(Signed(), Signed(), Signed());
    int Count(float n) => Mathf.Max(1, Mathf.RoundToInt(n * density));

    // ───────────────────────── 粒子 ─────────────────────────

    const int MaxGrains = 3400;
    enum Kind : byte { Shale, Flint, Drop, Spark, Mist, Clot }
    struct Grain
    {
        public Vector3 position, velocity, curl;
        public Color tint;
        public Kind kind;
        public float spin, seed, age, life, radius, drag, gravity, floor;
        public bool settled;
    }
    readonly Grain[] grains = new Grain[MaxGrains];
    int live;

    void Shed(Kind kind, Vector3 p, Vector3 v, Color tint, float radius, float life, float drag, float gravity, float floor)
    {
        if (live >= MaxGrains) { Overflow++; return; }
        float turn = Signed();
        grains[live++] = new Grain
        {
            position = p, velocity = v, kind = kind, tint = tint, radius = radius, life = life,
            drag = drag, gravity = gravity, floor = floor, seed = R(), curl = Scatter(),
            spin = (turn > 0 ? 3 : -3) + turn * 12,
        };
    }
    void Drop(Vector3 p, Vector3 v, Color c, float size, float life, float floor, float fall = 11, float friction = 4) =>
        Shed(Kind.Drop, p, v, c, size, life, friction, fall, floor);
    void Spark(Vector3 p, Vector3 v, float size, float life, float floor) =>
        Shed(Kind.Spark, p, v, ember, size, life, 4.27f, 5, floor);
    void Cloud(Vector3 p, Vector3 v, Color c, float size, float life, float floor, bool clot = false, float rise = .64f) =>
        Shed(clot ? Kind.Clot : Kind.Mist, p, v, c, size, life, 4.51f, -rise, floor - .04f);
    void Chip(Vector3 p, Vector3 v, float size, float life, float floor)
    {
        if (chips == null) return;
        Shed(R() < .55f ? Kind.Shale : Kind.Flint, p, v, default, size, life, 1.89f, 24, floor);
    }
    Color Ash(float a) => new Color(ash.r, ash.g, ash.b, a);
    /// <summary>中性的淡墨灰（墨煙、墨霧用；不帶配色的色偏）</summary>
    static Color Smoke(float a) => new Color(.27f, .29f, .29f, a);
    Color Red(float a) => new Color(crimson.r, crimson.g, crimson.b, a);

    /// <summary>把附近已經在飛的墨點往 push 方向吹（不影響角色）</summary>
    void Air(Vector3 p, float radius, Vector3 push, float fan, float twist = 0)
    {
        float inv = 1 / (radius * radius);
        for (int i = 0; i < live; i++)
        {
            ref var g = ref grains[i];
            Vector3 d = g.position - p;
            float strength = 1 - d.sqrMagnitude * inv;
            if (strength <= 0) continue;
            d *= 1 / Mathf.Sqrt(.038f + d.sqrMagnitude);
            g.velocity += (push + fan * d + twist * new Vector3(d.z, 0, -d.x)) * strength;
            if (g.velocity.y > 1.3f) g.settled = false;
        }
    }

    void Advance(float dt)
    {
        if (dt <= 0 || live == 0) return;
        for (int i = live - 1; i >= 0; i--)
        {
            ref var g = ref grains[i];
            g.age += dt;
            if (g.age >= g.life) { grains[i] = grains[--live]; continue; }
            if (g.settled) continue;
            var v = g.velocity;
            if (g.kind >= Kind.Mist)
            {
                float phase = g.spin * g.age + 6.28f * g.seed;
                float lift = Mathf.Sin(phase);
                v += (g.curl * lift + new Vector3(-g.curl.z, .25f * lift, g.curl.x) * Mathf.Cos(phase)) * (dt * 2.24f);
            }
            v.y -= g.gravity * dt;
            g.velocity = v / (1 + g.drag * dt);
            g.position += g.velocity * dt;
            float floorY = g.floor + (g.kind <= Kind.Flint ? g.radius * .105f : 0);
            if (g.position.y >= floorY || g.velocity.y >= 0) continue;
            g.position.y = floorY;
            if (g.kind >= Kind.Mist) { g.velocity.y = 0; continue; }
            if (g.kind == Kind.Drop || g.kind == Kind.Spark)
            {
                g.velocity = Vector3.zero;
                g.life = Mathf.Min(g.life, g.age + (g.kind == Kind.Drop ? .09f : .03f));
                g.settled = true;
            }
            else
            {
                g.velocity.y *= -.287f;
                g.velocity.x *= .642f; g.velocity.z *= .642f;
                if (g.velocity.sqrMagnitude < .49f) { g.velocity = Vector3.zero; g.settled = true; }
            }
        }
    }

    void DrawGrains()
    {
        chipCount[0] = chipCount[1] = 0;
        for (int i = 0; i < live; i++)
        {
            ref var g = ref grains[i];
            float a = g.age / g.life;
            float fade = 1 - Gate(a, .596f, 1);
            float r = g.radius;
            float phase = g.seed * 6.283f + g.spin * g.age;
            if (g.kind <= Kind.Flint)
            {
                int k = (int)g.kind;
                if (chipCount[k] == 256) { Overflow++; continue; }
                float size = r * fade * (.62f + .38f * Gate(g.age, 0, .044f));
                if (size < .004f) continue;
                Quaternion q = g.settled ? Quaternion.Euler(0, 300 * g.seed, 0) :
                    Quaternion.Euler(phase * 43, phase * 62 + g.curl.x * 73, g.seed * 250 - g.spin * g.age * 29);
                chipBatch[k][chipCount[k]++] = Matrix4x4.TRS(g.position, q, new Vector3(1 + g.curl.z * .21f, 1, 1) * size);
            }
            else if (g.kind >= Kind.Mist)
            {
                float width = r * (.465f + .724f * (2 - a) * a);
                bool dense = g.kind == Kind.Clot;
                float strength = fade * Gate(g.age, -.032f, dense ? .029f : .07f) * (1 - .34f * a);
                wash.Drift(g.position, width, width * (.799f + .24f * g.curl.x), g.seed * 6.28f + g.spin * g.age * .226f,
                    Fade(g.tint, strength), g.seed, .043f + .934f * a, now, dense);
            }
            else
            {
                bool hot = g.kind == Kind.Spark;
                float x = Vector3.Dot(g.velocity, spray.Side), y = Vector3.Dot(g.velocity, spray.Up);
                float speed = Mathf.Sqrt(x * x + y * y);
                r *= hot ? .382f + .517f * g.seed * g.seed : .367f + .981f * g.seed * g.seed;
                float len = r * (1.07f + .57f * g.curl.z) + Mathf.Min(r * (hot ? 1.232f : 3.64f), speed * .00576f * Mathf.Max(1, r * 20));
                float angle = speed > .6f ? Mathf.Atan2(y, x) : phase;
                spray.Billow(g.position, len, r, angle, Fade(g.tint, fade * (hot ? .945f : .977f)), new Vector4(hot ? 1 : 0, g.seed, a, 0));
            }
        }
        if (chips == null) return;
        var setup = new RenderParams(chipPaint)
        {
            shadowCastingMode = ShadowCastingMode.Off, lightProbeUsage = LightProbeUsage.Off,
            reflectionProbeUsage = ReflectionProbeUsage.Off, receiveShadows = false,
            motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
        };
        for (int k = 0; k < 2; k++)
        {
            if (chipCount[k] == 0 || !chips[k]) continue;
            if (instanced) Graphics.RenderMeshInstanced(setup, chips[k], 0, chipBatch[k], chipCount[k]);
            else for (int i = 0; i < chipCount[k]; i++) Graphics.RenderMesh(setup, chips[k], 0, chipBatch[k][i]);
        }
    }

    // ───────────────────────── 刀光（鐮刀 / 尾巴） ─────────────────────────

    /// <summary>一條會拖出刀光的邊：root → tip 是鐮刀（或尾巴末段）的刀身</summary>
    public sealed class Edge
    {
        internal const int Size = 64;
        internal Transform root, tip;
        internal readonly Vector3[] a = new Vector3[Size], b = new Vector3[Size];
        internal readonly float[] t = new float[Size];
        internal readonly int[] stroke = new int[Size];   // 第幾道刀光：不同道的樣本不連在一起（新的一刀開始時，上一刀照樣慢慢淡掉，不會被清掉）
        internal int head = -1, count, strokeId;
        internal float life;   // 這條刀光的樣本留多久（0 = 用 edgeLife）
        internal float until, seed, scale, shed, groundY;
        internal bool silk, scrape, released;
        /// <summary>只沿路甩墨點，不畫墨幕和刀芯（刀光本身由別的元件畫，例如 AnimeSwordArc）</summary>
        public bool SprayOnly;
        internal Vector3 lastTip;
        internal bool hasLast;
        public bool Emitting => Time.time < until;
    }
    readonly List<Edge> edges = new();

    /// <summary>
    /// 登記一條刀光。scale = 大小倍率（大約 = 刀身長度 / 1.2 公尺）。
    /// silk = 尾巴用的細絲筆觸（餘燼色），否則是鐮刀的骨白刀芯；scrape = 貼地時刮起骨灰和骨片（甩尾）
    /// </summary>
    public Edge Track(Transform root, Transform tip, float scale, bool silk = false, bool scrape = false, float life = 0)
    {
        var e = new Edge { root = root, tip = tip, scale = Mathf.Max(.2f, scale), silk = silk, scrape = scrape, seed = R(), shed = 1, life = life };
        edges.Add(e);
        return e;
    }

    /// <summary>開始拖刀光 seconds 秒（float.MaxValue = 直到 Stop）。shed = 沿路甩出墨點的份量</summary>
    public void Emit(Edge e, float seconds, float shed = 1)
    {
        if (e == null) return;
        if (!e.Emitting) { e.strokeId++; e.hasLast = false; }
        e.until = seconds >= float.MaxValue * .5f ? float.MaxValue : Time.time + seconds;
        e.shed = shed;
    }
    public void Stop(Edge e) { if (e != null) e.until = Mathf.Min(e.until, Time.time); }
    /// <summary>不再用這條刀光：停止拖光（stop = false：讓它照 Emit 設的秒數拖完），畫完剩下的就移除</summary>
    public void Release(Edge e, bool stop = true) { if (e == null) return; if (stop) Stop(e); e.released = true; }

    /// <summary>一道直線的墨刀氣（四方斬、槍的電流、落雷）：沿線甩出焦墨點、墨霧和霜白火星，往線的兩側噴開</summary>
    public void Streak(Vector3 from, Vector3 to, Vector3 side, float k)
    {
        float floor = GroundY((from + to) * .5f);
        Vector3 along = to - from;
        float length = along.magnitude;
        if (length < .01f) return;
        along /= length;
        side = Vector3.ProjectOnPlane(side, along).normalized;
        if (side.sqrMagnitude < .01f) side = Vector3.Cross(along, up).normalized;
        int n = Count(Mathf.Clamp(length / (.12f * k), 6, 40));
        for (int i = 0; i < n; i++)
        {
            float x = (i + R()) / n;
            Vector3 p = Vector3.Lerp(from, to, x) + Scatter() * .05f * k;
            float s = R() < .5f ? -1 : 1;
            Vector3 v = (along * (3 + 6 * R()) + side * s * (1 + 3 * R()) + up * R()) * k;
            float r = R();
            if (r < .12f) Spark(p, v * 1.3f, (.03f + .05f * R()) * k, .15f + .2f * R(), floor);
            else if (r < .3f) Cloud(p, v * .3f, r < .2f ? Fade(crimson, .55f) : Ash(.45f), (.3f + .35f * R()) * k, .3f + .25f * R(), floor, r < .17f, .3f);
            else Drop(p, v, r < .55f ? Red(1) : Soot(.9f), (.012f + .04f * R() * R()) * k, .2f + .3f * R(), floor, 10, 4);
        }
    }

    void SampleEdge(Edge e, float dt)
    {
        if (!e.root || !e.tip) return;
        Vector3 a = e.root.position, b = e.tip.position;
        // 刀幾乎沒動（頓幀、揮到頂停一下）：只更新最新那一點，不堆重複的點（重複點會讓曲線補點打結、刀光扭來扭去）
        bool still = e.count > 0 && e.stroke[e.head] == e.strokeId && (e.b[e.head] - b).sqrMagnitude < .0004f * e.scale * e.scale
                     && (e.a[e.head] - a).sqrMagnitude < .0004f * e.scale * e.scale;
        if (!still) { e.head = (e.head + 1) % Edge.Size; e.count = Mathf.Min(e.count + 1, Edge.Size); }
        e.a[e.head] = a; e.b[e.head] = b; e.t[e.head] = now; e.stroke[e.head] = e.strokeId;

        // 沿著刀尖這一幀走過的路徑甩出墨點（距離越長甩越多，跟幀率無關）
        if (!e.hasLast) { e.lastTip = b; e.hasLast = true; e.groundY = GroundY(b); return; }
        Vector3 from = e.lastTip;
        e.lastTip = b;
        Vector3 v = dt > 0 ? (b - from) / dt : Vector3.zero;
        float travelled = Vector3.Distance(from, b);
        float k = e.scale;
        if (travelled < .02f * k) return;
        if (Time.frameCount % 6 == 0) e.groundY = GroundY(b);
        int steps = Mathf.Min(10, Mathf.CeilToInt(travelled / (.22f * k) * e.shed * density));
        Vector3 blade = (b - a);
        for (int i = 0; i < steps; i++)
        {
            float x = (i + R()) / steps;
            Vector3 along = Vector3.Lerp(from, b, x);
            Vector3 p = Vector3.Lerp(along - blade * .35f, along, R()) + Scatter() * (.06f * k);
            Vector3 fling = v * (.16f + .22f * R()) + Scatter() * (1.4f * k) + up * (R() * 1.6f * k);
            float r = R();
            if (r < .09f) Spark(p, fling * 1.2f, (.03f + .05f * R()) * k, .12f + .2f * R(), e.groundY);
            else if (r < .16f) Cloud(p, fling * .3f, r < .13f ? Fade(crimson, .52f) : Ash(.5f), (.32f + .4f * R()) * k, .26f + .22f * R(), e.groundY, r < .12f);
            else Drop(p, fling, r < .42f ? Red(1) : Soot(.82f), (.012f + .04f * R() * R()) * k, .2f + .28f * R(), e.groundY, 11 * Mathf.Sqrt(k));
        }
        // 甩尾貼地：刮起骨灰、骨片
        if (e.scrape && b.y - e.groundY < .55f * k)
        {
            Vector3 g = new Vector3(b.x, e.groundY + .05f, b.z);
            Vector3 flat = Vector3.ProjectOnPlane(v, up);
            int n = Count(Mathf.Min(6, travelled / (.3f * k)));
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.Lerp(new Vector3(from.x, g.y, from.z), g, R()) + Scatter() * (.15f * k);
                Vector3 kick = flat * (.25f + .3f * R()) + up * ((1.5f + 3f * R()) * k) + Scatter() * k;
                if (i % 3 == 0) Cloud(p, kick * .35f, Ash(.62f), (.5f + .5f * R()) * k, .55f + .4f * R(), g.y);
                else if (i % 3 == 1) Chip(p, kick, (.06f + .1f * R()) * k, .7f + .5f * R(), g.y);
                else Drop(p, kick, Soot(.85f), (.015f + .03f * R()) * k, .3f + .25f * R(), g.y, 13);
            }
        }
    }

    void DrawEdge(Edge e)
    {
        if (e.count < 2 || e.SprayOnly) return;
        float life = e.life > 0 ? e.life : edgeLife;
        // 由新到舊走一遍，同一道刀光的樣本收成一段畫；換到上一道就另外畫一段（各自照年齡淡掉）
        int n = 0, current = int.MinValue;
        for (int i = 0; i < e.count; i++)
        {
            int j = (e.head - i + Edge.Size) % Edge.Size;
            if (now - e.t[j] > life) break;
            if (n > 0 && e.stroke[j] != current) { DrawRun(e, n, life); n = 0; }
            current = e.stroke[j];
            tmpA[n] = e.a[j]; tmpB[n] = e.b[j]; tmpT[n] = e.t[j]; n++;
        }
        DrawRun(e, n, life);
    }

    void DrawRun(Edge e, int n, float life)
    {
        if (n < 2) return;
        const int Sub = 3;
        int pairs = (n - 1) * Sub + 1;
        float k = e.scale;

        // 1) 掃過的墨幕 + 筆觸蝕開（年齡越大越破），最後一段平滑淡到完全透明，不會一下子斷掉
        if (!e.silk && wash.Reserve(pairs))
        {
            var stamp = new Vector4(InkStripBatch.Stroke, e.seed, 0, now);
            for (int i = 0; i < pairs; i++)
            {
                Sample(i, Sub, n, out var a, out var b, out float t);
                float age = Mathf.Clamp01((now - t) / life);
                float fade = 1 - age * age * (3 - 2 * age);
                Vector3 mid = (a + b) * .5f;
                stamp.z = age * .85f;
                wash.Pair(mid, (b - mid) * (1.02f - .25f * age), age, Fade(crimson, .78f * fade), stamp);
            }
        }
        // 2) 刀尖：鐮刀 / 刀 = 刀芯（Blade）、尾巴 / 槍尖 / 箭 = 細絲（Silk）
        if (wash.Reserve(pairs))
        {
            int kind = e.silk ? InkStripBatch.Silk : InkStripBatch.Blade;
            var stamp = new Vector4(kind, e.seed, 0, now);
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < pairs; i++)
            {
                Sample(i, Sub, n, out var a, out var b, out float t);
                float age = Mathf.Clamp01((now - t) / life);
                float fade = 1 - age * age * (3 - 2 * age);
                float w = (e.silk ? .2f : .13f) * k * (.35f + .65f * fade);
                Color body = e.silk ? Fade(ember * .35f, .9f * fade) : bladeCore.a > 0 ? Fade(bladeCore, fade) : Red(.95f * fade);
                Vector3 normal;
                Vector3 blade = b - a;
                if (!e.silk && blade.sqrMagnitude > .0001f)
                {
                    // 刀芯的寬度沿著刀身方向（貼在刀掃過的那片面上）：從上往下劈、刀路對著鏡頭時也不會翻來翻去
                    normal = blade.normalized;
                    wash.Pair(b - normal * (w * .5f), normal * (w * .5f), age, body, stamp);
                    continue;
                }
                Sample(Mathf.Min(i + 1, pairs - 1), Sub, n, out _, out var b2, out _);
                Sample(Mathf.Max(i - 1, 0), Sub, n, out _, out var b0, out _);
                normal = wash.Normal(b, b2 - b0);
                if (Vector3.Dot(prev, normal) < 0) normal = -normal;
                prev = normal;
                wash.Pair(b, normal * w, age, body, stamp);
            }
        }
    }

    readonly Vector3[] tmpA = new Vector3[Edge.Size], tmpB = new Vector3[Edge.Size];
    readonly float[] tmpT = new float[Edge.Size];
    void Sample(int i, int sub, int n, out Vector3 a, out Vector3 b, out float t)
    {
        int seg = Mathf.Min(i / sub, n - 2);
        float u = i / (float)sub - seg;
        int i0 = Mathf.Max(seg - 1, 0), i1 = seg, i2 = seg + 1, i3 = Mathf.Min(seg + 2, n - 1);
        a = CatmullRom(tmpA[i0], tmpA[i1], tmpA[i2], tmpA[i3], u);
        b = CatmullRom(tmpB[i0], tmpB[i1], tmpB[i2], tmpB[i3], u);
        t = Mathf.Lerp(tmpT[i1], tmpT[i2], u);
    }
    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
    {
        float u2 = u * u, u3 = u2 * u;
        return .5f * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u2 + (3 * p1 - p0 - 3 * p2 + p3) * u3);
    }

    // ───────────────────────── 命中 / 落地 ─────────────────────────

    /// <summary>鐮刀砍中：沿揮砍方向噴出一束墨（墨霧、墨點、暗紅、少量餘燼）。swing = 刀尖運動方向</summary>
    public void Slash(Vector3 point, Vector3 swing, Vector3 face, float k, bool heavy)
    {
        float floor = GroundY(point);
        if (swing.sqrMagnitude < .0001f) swing = Vector3.Cross(up, face);
        Vector3 axis = swing.normalized;
        Vector3 cross = Vector3.Cross(axis, face).normalized;
        float strength = heavy ? 1.2f : .93f;
        Air(point, (heavy ? 2.4f : 1.9f) * k, (axis * 6.2f + face * 1.7f) * k, 4.9f * k);
        int clusters = Count(heavy ? 12 : 8);
        for (int j = 0; j < clusters; j++)
        {
            float turn = (j < 3 ? -1 : 1) * (.62f + R() * .59f);
            Vector3 v = (axis * (turn * (8.1f + R() * 8f)) + cross * (Signed() * 6.2f) - face * (R() * 4.2f)) * strength * k;
            var root = point + axis * (turn * (.08f + R() * .33f) * k);
            Cloud(root, v * .5f, j % 4 == 0 ? Fade(crimson, .63f) : j % 4 == 1 ? Ash(.55f) : Soot(.84f),
                (.3f + R() * .48f) * strength * k, .2f + R() * .18f, floor, j % 2 == 0);
            for (int i = 0; i < 15; i++)
            {
                var p = root + Scatter() * (.11f * k);
                var speed = v * (.52f + R() * .77f) + Scatter() * ((1.3f + R() * 5.9f) * k);
                if (i % 5 == 0) Spark(p, speed * 1.35f, (.035f + .06f * R()) * k, .085f + .17f * R(), floor);
                else Drop(p, speed, i % 4 == 2 ? Red(1) : Soot(), (.013f + .052f * R() * R()) * strength * k, .12f + .24f * R(), floor, 12 * Mathf.Sqrt(k), 5.7f);
            }
            if (heavy && j % 3 == 0) Chip(root, v * .6f, (.05f + .08f * R()) * k, .6f + .4f * R(), floor);
        }
        // 命中的一瞬間：一小團燒紅的灰，幾幀內熄掉
        for (int j = 0; j < Count(12); j++)
            Spark(point + Scatter() * (.15f * k), Scatter() * (6.8f * k), (.13f + .15f * R()) * k, .045f + .035f * R(), floor);
    }

    /// <summary>
    /// 重擊落地（雙鐮重砍、甩尾、衝刺收尾）：往外炸開的墨點和骨片、貼地翻滾的骨灰、地上留一圈破碎墨環。
    /// face = 攻擊方向（往前多噴一點）
    /// </summary>
    public void Slam(Vector3 ground, Vector3 face, float k, float radius)
    {
        ground.y = GroundY(ground);
        float floor = ground.y;
        face.y = 0;
        face = face.sqrMagnitude > .001f ? face.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(up, face);
        Air(ground, radius * 1.4f, up * (4 * k), 7 * k);
        Mark(ground, radius, 1.6f + .3f * R());
        int rays = Count(34);
        for (int i = 0; i < rays; i++)
        {
            float ang = (i + R() * .6f) / rays * Mathf.PI * 2;
            Vector3 d = Rotate(face, side, ang);
            float forward = .6f + .4f * Mathf.Max(0, Vector3.Dot(d, face));
            Vector3 p = ground + d * (radius * (.15f + .35f * R())) + up * (.05f * k);
            Vector3 v = (d * (5 + 9 * R()) * forward + up * (3 + 7 * R())) * k;
            if (i % 3 == 0) Cloud(p, v * .32f + up * k, i % 2 == 0 ? Ash(.7f) : Fade(crimson, .55f), (.55f + .6f * R()) * k, .5f + .45f * R(), floor, i % 6 == 0, .9f);
            if (i % 2 == 0) Chip(p, v * (.8f + .4f * R()), (.07f + .13f * R()) * k, .9f + .6f * R(), floor);
            for (int j = 0; j < 4; j++)
            {
                var q = p + Scatter() * (.12f * k);
                var w = v * (.6f + .7f * R()) + Scatter() * (2.2f * k);
                if (j == 0 && R() < .35f) Spark(q, w * 1.2f, (.04f + .06f * R()) * k, .15f + .25f * R(), floor);
                else Drop(q, w, j == 1 ? Red(1) : Soot(.9f), (.016f + .06f * R() * R()) * k, .3f + .35f * R(), floor, 14 * Mathf.Sqrt(k), 3.6f);
            }
        }
        // 貼地往外滾的骨灰環
        for (int i = 0; i < Count(14); i++)
        {
            Vector3 d = Rotate(face, side, R() * Mathf.PI * 2);
            Cloud(ground + d * radius * .3f + up * (.2f * k), (d * (6 + 4 * R()) + up * (.6f + R())) * k, Ash(.5f), (.8f + .7f * R()) * k, .7f + .5f * R(), floor, false, .25f);
        }
        for (int j = 0; j < Count(16); j++)
            Spark(ground + up * (.3f * k) + Scatter() * (.3f * k), (Scatter() * 7 + up * 4) * k, (.12f + .16f * R()) * k, .05f + .05f * R(), floor);
    }

    /// <summary>腳下 / 路徑上的骨灰（衝刺、繞圈）：每走 step 公尺冒一團，haze = 額外很淡、飄比較高的塵霧</summary>
    public void Trail(ref float carried, Vector3 ground, Vector3 velocity, float k, bool haze)
    {
        float speed = velocity.magnitude;
        carried += speed * Time.deltaTime;
        float step = .55f * k / density;
        if (carried < step) return;
        carried %= step;
        float floor = ground.y;
        Vector3 back = speed > .01f ? -velocity / speed : Vector3.zero;
        Vector3 side = Vector3.Cross(up, back);
        Vector3 p = ground + side * (Signed() * .5f * k) + up * (.12f * k);
        Cloud(p, (back * (1.5f + 2 * R()) + up * (.6f + .8f * R())) * k, R() < .3f ? Fade(crimson, .38f) : Ash(.52f), (.45f + .5f * R()) * k, .55f + .35f * R(), floor, false, .35f);
        for (int i = 0; i < 4; i++)
            Drop(p + Scatter() * (.2f * k), (back * (2 + 4 * R()) + up * (1.5f + 3 * R()) + Scatter()) * k, i == 0 ? Red(1) : Soot(.85f), (.012f + .03f * R()) * k, .25f + .2f * R(), floor, 12);
        if (R() < .45f) Spark(p + up * (.3f * k), (back * 1.5f + up * (2 + 2 * R()) + Scatter()) * k, (.025f + .035f * R()) * k, .3f + .3f * R(), floor);
        if (R() < .2f) Chip(p, (back * 2 + up * (2 + 2 * R())) * k, (.04f + .06f * R()) * k, .5f + .3f * R(), floor);
        if (haze && R() < .35f && HazeCount() < 40)
            Cloud(p + up * ((1 + 1.5f * R()) * k), (Scatter() * .6f + up * .3f) * k, Ash(.16f), (1.8f + 1.5f * R()) * k, 1.6f + 1.2f * R(), floor, false, .15f);
    }
    int HazeCount()
    {
        int n = 0;
        for (int i = 0; i < live; i++) if (grains[i].kind == Kind.Mist && grains[i].life > 1.5f) n++;
        return n;
    }

    /// <summary>蓄力：往 at 吸進來的骨灰和暗紅墨（衝刺蓄力、遠程聚能）</summary>
    public void Gather(Vector3 at, float radius, float k, float amount = 1)
    {
        float floor = GroundY(at);
        int n = Count(10 * amount);
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Random.onUnitSphere;
            Vector3 p = at + d * radius * (.7f + .5f * R());
            float life = .25f + .2f * R();
            Vector3 v = -d * (radius / life) * 1.3f;
            if (i % 3 == 0) Cloud(p, v * .5f, i % 2 == 0 ? Fade(crimson, .45f) : Ash(.4f), (.25f + .3f * R()) * k, life, floor, true, 0);
            else Drop(p, v, i % 2 == 0 ? Red(1) : Soot(.8f), (.012f + .025f * R()) * k, life, floor, 0, 1);
        }
    }

    // ───────────────────────── 地面墨痕 ─────────────────────────

    struct Stain { public Vector3 at; public float radius, born, life, seed; }
    readonly List<Stain> stains = new();
    /// <summary>地上一圈破碎墨環（暗紅一筆），radius 公尺，life 秒</summary>
    public void Mark(Vector3 ground, float radius, float life)
    {
        if (stains.Count >= 12) stains.RemoveAt(0);
        stains.Add(new Stain { at = ground, radius = radius, born = now > 0 ? now : Time.time, life = life, seed = R() });
    }
    void DrawStains()
    {
        for (int i = stains.Count - 1; i >= 0; i--)
        {
            var s = stains[i];
            float age = (now - s.born) / s.life;
            if (age >= 1) { stains.RemoveAt(i); continue; }
            float grow = Gate(now - s.born, 0, .14f);
            float alpha = 1 - Gate(age, .35f, 1);
            float r = s.radius * (.55f + .45f * grow);
            Vector3 p = s.at + up * .06f;
            float w = Mathf.Clamp(r * .12f, .12f, .9f);
            // 破碎的外圈（三段）、暗紅一筆、內圈細碎筆觸
            for (int j = 0; j < 3; j++)
                Arc(wash, p, Vector3.forward, Vector3.right, j * 120 + s.seed * 200, 95 + 18 * Mathf.Sin(j + s.seed * 7), r, w * (1.1f - .25f * j), Soot(alpha * .9f), s.seed + j, .04f * r, 0, InkStripBatch.Stroke, 22);
            Arc(wash, p, Vector3.forward, Vector3.right, s.seed * 360, 150, r * .86f, w * .55f, Fade(crimson, alpha * .95f), s.seed + 3, .03f * r, 0, InkStripBatch.Stroke, 26);
            for (int j = 0; j < 4; j++)
                Arc(wash, p, Vector3.forward, Vector3.right, j * 90 + s.seed * 130, 55, r * (.35f + .12f * j), w * .35f, Soot(alpha * .7f), s.seed + 5 + j, .05f * r, 0, InkStripBatch.Stroke, 12);
        }
    }

    // ───────────────────────── 遠程墨彈 ─────────────────────────

    sealed class Comet
    {
        public readonly Vector3[] path = new Vector3[24];
        public readonly float[] when = new float[24];
        public int head = -1, count;
        public float radius, charge, seen, seed, floor;
        public Vector3 last;
    }
    readonly Dictionary<Object, Comet> comets = new();
    readonly List<Object> expired = new();

    /// <summary>
    /// 每幀呼叫一次：在 p 畫一顆墨彈（id = 墨彈物件本身），radius 公尺，charge 0~1（聚能中慢慢長大）。
    /// 飛行中會在身後拉出墨跡並甩出墨點；不再呼叫時尾巴自己淡掉
    /// </summary>
    public void Orb(Object id, Vector3 p, float radius, float charge)
    {
        if (!comets.TryGetValue(id, out var c))
        {
            c = new Comet { seed = R(), last = p, floor = GroundY(p) };
            comets[id] = c;
        }
        float dt = Mathf.Max(Time.deltaTime, .0001f);
        Vector3 v = (p - c.last) / dt;
        float moved = Vector3.Distance(p, c.last);
        c.last = p; c.radius = radius; c.charge = charge; c.seen = Time.time;
        if (c.head < 0 || moved > radius * .15f || c.count < 2)
        {
            c.head = (c.head + 1) % c.path.Length;
            c.path[c.head] = p; c.when[c.head] = Time.time;
            c.count = Mathf.Min(c.count + 1, c.path.Length);
        }
        float k = radius * 2.2f;
        if (moved > radius * .3f)
        {
            if (Time.frameCount % 5 == 0) c.floor = GroundY(p);
            int n = Mathf.Min(8, Count(moved / (radius * .5f)));
            for (int i = 0; i < n; i++)
            {
                Vector3 q = Vector3.Lerp(p - v * dt, p, R()) + Scatter() * radius * .5f;
                Vector3 w = -v * (.05f + .08f * R()) + Scatter() * (1.2f * k);
                float r = R();
                if (r < .12f) Spark(q, w, (.04f + .05f * R()) * k, .15f + .15f * R(), c.floor);
                else if (r < .3f) Cloud(q, w * .4f, r < .2f ? Fade(crimson, .5f) : Ash(.45f), (.35f + .35f * R()) * k, .3f + .25f * R(), c.floor, true, .2f);
                else Drop(q, w, r < .55f ? Red(1) : Soot(.9f), (.015f + .03f * R()) * k, .25f + .25f * R(), c.floor, 9);
            }
        }
        else if (R() < .5f * density)
        {
            // 聚能中：表面冒出細碎墨點，往外一點再被吸回
            Vector3 d = Random.onUnitSphere;
            Drop(p + d * radius, d * (1.5f * k) , R() < .4f ? Red(1) : Soot(.85f), (.012f + .02f * R()) * k, .18f, c.floor, 0, 7);
        }
    }

    void DrawComets()
    {
        expired.Clear();
        foreach (var pair in comets)
        {
            var c = pair.Value;
            bool alive = now - c.seen < .06f;
            if (!alive && now - c.seen > edgeLife) { expired.Add(pair.Key); continue; }
            float r = c.radius;
            // 尾巴：一筆由粗到細的焦墨，外面包一層暗紅
            int n = 0;
            for (int i = 0; i < c.count; i++)
            {
                int j = (c.head - i + c.path.Length) % c.path.Length;
                if (now - c.when[j] > edgeLife * .9f) break;
                tmpA[n] = c.path[j]; tmpT[n] = c.when[j]; n++;
            }
            if (n >= 2)
            {
                for (int layer = 0; layer < 2; layer++)
                {
                    if (!wash.Reserve(n)) break;
                    var stamp = new Vector4(layer == 0 ? InkStripBatch.Stroke : InkStripBatch.Blade, c.seed + layer, 0, now);
                    Vector3 prev = Vector3.zero;
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 tangent = tmpA[Mathf.Max(i - 1, 0)] - tmpA[Mathf.Min(i + 1, n - 1)];
                        var normal = wash.Normal(tmpA[i], tangent);
                        if (Vector3.Dot(prev, normal) < 0) normal = -normal;
                        prev = normal;
                        float age = Mathf.Clamp01((now - tmpT[i]) / (edgeLife * .9f));
                        stamp.z = age;
                        float w = r * (layer == 0 ? 1.1f : .55f) * (1 - .8f * age);
                        Color tint = layer == 0 ? Soot(.92f) : Red(.95f);
                        wash.Pair(tmpA[i], normal * w, age, tint, stamp);
                    }
                }
            }
            if (!alive) continue;
            // 墨彈本體：幾團翻滾的濃墨 + 中心一點燒紅
            Vector3 p = c.last;
            float size = r * (.35f + .65f * c.charge);
            for (int i = 0; i < 3; i++)
            {
                float ang = now * (5 + i * 2.3f) + c.seed * 20 + i * 2.1f;
                Vector3 off = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang * 1.3f), Mathf.Sin(ang)) * size * .18f;
                wash.Drift(p + off, size * (1.5f - .2f * i), size * (1.35f - .15f * i), ang, i == 1 ? Fade(crimson, .95f) : Soot(.97f), c.seed + i * .31f, .12f + .1f * i, now, true);
            }
            spray.Billow(p, size * .55f, size * .5f, now * 3, Fade(ember, .9f), new Vector4(1, c.seed, .2f, 0));
        }
        foreach (var id in expired) comets.Remove(id);
    }

    /// <summary>墨彈炸開：一圈濃墨、暗紅墨點、骨灰，貼近地面就在地上留墨痕</summary>
    public void Burst(Vector3 p, float k)
    {
        float floor = GroundY(p);
        bool low = p.y - floor < 1.2f * k;
        Air(p, 2.2f * k, Vector3.zero, 8 * k);
        for (int i = 0; i < Count(26); i++)
        {
            Vector3 d = Random.onUnitSphere;
            if (low && d.y < 0) d.y = -d.y * .3f;
            Vector3 v = d * ((5 + 8 * R()) * k);
            if (i % 3 == 0) Cloud(p + d * .2f * k, v * .3f, i % 2 == 0 ? Fade(crimson, .6f) : Soot(.85f), (.4f + .45f * R()) * k, .3f + .3f * R(), floor, i % 6 == 0);
            for (int j = 0; j < 3; j++)
            {
                if (j == 0 && R() < .3f) Spark(p, v * 1.25f + Scatter() * k, (.04f + .06f * R()) * k, .1f + .2f * R(), floor);
                else Drop(p + Scatter() * .1f * k, v * (.6f + .6f * R()) + Scatter() * 2 * k, j == 1 ? Red(1) : Soot(), (.015f + .05f * R() * R()) * k, .25f + .3f * R(), floor, 11, 4.5f);
            }
        }
        for (int j = 0; j < Count(10); j++)
            Spark(p + Scatter() * .2f * k, Scatter() * 6 * k, (.12f + .14f * R()) * k, .05f + .04f * R(), floor);
        if (low) Mark(new Vector3(p.x, floor, p.z), 1.1f * k, 1.2f);
    }

    // ───────────────────────── 消散 / 殘影 ─────────────────────────

    /// <summary>骨頭碎成灰：從 p 往上、往外飄的骨灰、焦墨點、餘燼和骨片（rate 0~1 = 這一幀的份量）</summary>
    public void Crumble(Vector3 p, float k, float rate)
    {
        if (R() > rate) return;
        float floor = GroundY(p);
        Vector3 drift = Scatter() * .6f + up * (.4f + .6f * R());
        float r = R();
        if (r < .45f) Cloud(p, drift * k, R() < .25f ? Fade(crimson, .4f) : Ash(.6f), (.35f + .45f * R()) * k, 1.1f + .9f * R(), floor, false, .55f);
        else if (r < .65f) Spark(p, (drift + up * .8f) * k, (.025f + .035f * R()) * k, .6f + .7f * R(), floor - 50);
        else if (r < .8f) Chip(p, (Scatter() * 1.5f + up) * k, (.04f + .07f * R()) * k, 1.2f + .6f * R(), floor);
        else Drop(p, (Scatter() * 1.2f + up * .5f) * k, Soot(.8f), (.012f + .02f * R()) * k, .6f + .4f * R(), floor, 3, 2);
    }

    /// <summary>殘影材質：跟技能 2~4 踏風殘影同一支 shader（黑墨身影，邊緣透出 tone 色，從邊緣蒸散）</summary>
    public Material GhostMaterial()
    {
        if (!ghostPaint) ghostPaint = InkAfterimages.Paper();
        return ghostPaint;
    }
    /// <summary>殘影的逐幀參數：age 0~1、strength 不透明度</summary>
    public void GhostBlock(MaterialPropertyBlock block, Color tone, float age, float strength)
    {
        block.SetColor("_Tone", tone);
        block.SetVector("_Beat", new Vector4(1, age, 2, strength * (1 - Gate(age, .43f, 1))));
        block.SetVector(InkCraft.Sight, keep);
    }

    // ───────────────────────── 召喚 / 蝙蝠 / 眼睛 / 警示圈 ─────────────────────────

    /// <summary>從地面竄出（召喚蝙蝠、召喚分身）：一柱往上噴的骨灰墨、暗紅墨點、骨片，地上留墨環</summary>
    public void Erupt(Vector3 ground, float radius, float k)
    {
        ground.y = GroundY(ground);
        float floor = ground.y;
        Mark(ground, radius, 1.8f);
        Air(ground, radius * 1.5f, up * (6 * k), 3 * k, 5 * k);
        for (int i = 0; i < Count(30); i++)
        {
            Vector2 c = Random.insideUnitCircle * radius * .6f;
            Vector3 p = ground + new Vector3(c.x, .1f * k, c.y);
            Vector3 v = (new Vector3(c.x, 0, c.y) / Mathf.Max(radius, .01f) * (2 + 3 * R()) + up * (6 + 9 * R())) * k;
            if (i % 2 == 0) Cloud(p, v * .35f, i % 4 == 0 ? Fade(crimson, .6f) : i % 4 == 2 ? Ash(.6f) : Soot(.85f), (.5f + .6f * R()) * k, .6f + .5f * R(), floor, i % 6 == 0, 1.2f);
            if (i % 3 == 0) Chip(p, v * .7f, (.06f + .1f * R()) * k, .8f + .5f * R(), floor);
            for (int j = 0; j < 3; j++)
            {
                if (j == 0 && R() < .3f) Spark(p, v * 1.1f + Scatter() * k, (.04f + .05f * R()) * k, .25f + .3f * R(), floor);
                else Drop(p + Scatter() * .15f * k, v * (.6f + .6f * R()) + Scatter() * 1.5f * k, j == 1 ? Red(1) : Soot(.9f), (.015f + .05f * R() * R()) * k, .35f + .35f * R(), floor, 12, 3);
            }
        }
    }

    /// <summary>骨灰墨的光環 / 衝擊圈（回血被打斷之類）：一圈往外推的墨環和墨點</summary>
    public void Shock(Vector3 center, float radius, float k)
    {
        float floor = GroundY(center);
        Air(center, radius * 1.3f, Vector3.zero, 9 * k);
        for (int i = 0; i < Count(28); i++)
        {
            float ang = (i + R()) / 28f * Mathf.PI * 2;
            Vector3 d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            Vector3 p = center + d * radius * .4f + up * (Signed() * .4f * k);
            Vector3 v = (d * (7 + 5 * R()) + up * (R() * 2)) * k;
            if (i % 2 == 0) Cloud(p, v * .4f, i % 4 == 0 ? Fade(crimson, .6f) : Soot(.8f), (.35f + .35f * R()) * k, .3f + .25f * R(), floor, true, .3f);
            Drop(p, v, i % 3 == 0 ? Red(1) : Soot(.9f), (.015f + .035f * R()) * k, .25f + .25f * R(), floor, 8);
            if (i % 4 == 0) Spark(p, v * 1.2f, (.04f + .04f * R()) * k, .15f + .15f * R(), floor);
        }
    }

    /// <summary>蝙蝠飛行的墨跡：翅尖甩出的焦墨點和淡灰霧（每幀呼叫，份量照飛的距離）</summary>
    public void Wisp(Vector3 p, Vector3 velocity, float k, ref float carried)
    {
        carried += velocity.magnitude * Time.deltaTime;
        float step = .9f * k / density;
        if (carried < step) return;
        carried %= step;
        float floor = p.y - 30f;
        Vector3 side = Vector3.Cross(up, velocity).normalized;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 q = p + side * (s * .45f * k) + Scatter() * .08f * k;
            Drop(q, -velocity * .15f + Scatter() * k + up * .5f * k, R() < .3f ? Red(1) : Soot(.85f), (.012f + .02f * R()) * k, .25f + .2f * R(), floor, 4, 3);
        }
        if (R() < .45f) Cloud(p, -velocity * .1f + Scatter() * .3f * k, R() < .3f ? Fade(crimson, .35f) : Ash(.32f), (.35f + .3f * R()) * k, .35f + .25f * R(), floor, false, .2f);
    }

    /// <summary>蝙蝠被打散 / 散開：一小團焦墨和骨灰</summary>
    public void Puff(Vector3 p, float k)
    {
        float floor = p.y - 30f;
        for (int i = 0; i < Count(8); i++)
        {
            Vector3 v = Scatter() * (3.5f * k);
            if (i % 3 == 0) Cloud(p, v * .3f, i % 2 == 0 ? Ash(.5f) : Soot(.8f), (.3f + .3f * R()) * k, .3f + .25f * R(), floor, true, .4f);
            Drop(p, v, i % 2 == 0 ? Red(1) : Soot(.9f), (.012f + .025f * R()) * k, .25f + .2f * R(), floor, 9);
            if (i % 4 == 0) Spark(p, v, (.03f + .03f * R()) * k, .12f + .1f * R(), floor);
        }
    }

    struct Glint { public Vector3 at; public float size, strength; }
    readonly List<Glint> glints = new();
    /// <summary>每幀呼叫：一點燒紅的光（眼睛）——中心餘燼、外面一圈暗紅墨暈，偶爾冒出細墨絲</summary>
    public void Glow(Vector3 p, float size, float strength)
    {
        if (strength <= .01f) return;
        glints.Add(new Glint { at = p, size = size, strength = strength });
        if (R() < .35f * strength)
        {
            float floor = p.y - 30f;
            Cloud(p + Scatter() * size * .3f, (up * .8f + Scatter() * .4f) * size, Fade(crimson, .55f * strength), size * (.5f + .4f * R()), .3f + .2f * R(), floor, true, .5f);
            if (R() < .5f) Spark(p, (up + Scatter()) * size * 2f, size * (.12f + .1f * R()), .2f + .2f * R(), floor);
        }
    }
    void DrawGlints()
    {
        foreach (var g in glints)
        {
            float flicker = .9f + .1f * Mathf.Sin(now * 70 + g.at.x);
            wash.Drift(g.at, g.size * 1.6f, g.size * 1.25f, now * 1.7f, Fade(crimson, .9f * g.strength), .37f, .2f, now, true);
            spray.Billow(g.at, g.size * .55f * flicker, g.size * .42f * flicker, now * 4, Fade(ember * 1.4f, g.strength), new Vector4(1, .5f, .15f, 0));
        }
        glints.Clear();
    }

    // ───────────────────────── 時空斬裂 ─────────────────────────

    sealed class Tear { public Vector3[] points; public float born, life, width, seed, shed, glow; }
    readonly List<Tear> rifts = new();

    /// <summary>
    /// 時空斬裂：空間被砍開的一道裂縫（墨風格）。沿著 points 一條鋸齒狀的裂口：
    /// 中間是濃到發黑的焦墨（裂開的「虛空」），兩側霜白的裂邊（發亮、配合 Bloom），外面一層青玉墨暈；
    /// 一瞬間裂開 → 撐住 → 從兩端往中間合起來，合的時候裂邊被筆觸蝕碎；開著的時候裂邊一直剝落墨點和霜白火星。
    /// jag = 自動加的鋸齒幅度（公尺，0 = 照原本的點）
    /// </summary>
    public void Rift(IReadOnlyList<Vector3> points, float width, float life, float jag = 0, float glow = 1.3f)
    {
        if (points == null || points.Count < 2) return;
        // 每段再細分，加上鋸齒（頭尾不動），裂口才像被撕開而不是一條直線
        const int Sub = 3;
        var list = new Vector3[(points.Count - 1) * Sub + 1];
        Vector3 view = Camera.main ? Camera.main.transform.forward : Vector3.forward;
        for (int i = 0; i < list.Length; i++)
        {
            int seg = Mathf.Min(i / Sub, points.Count - 2);
            float u = i / (float)Sub - seg;
            Vector3 p = Vector3.Lerp(points[seg], points[seg + 1], u);
            if (jag > 0 && i > 0 && i < list.Length - 1)
            {
                Vector3 side = Vector3.Cross(points[seg + 1] - points[seg], view).normalized;
                p += side * (Signed() * jag);
            }
            list[i] = p;
        }
        rifts.Add(new Tear { points = list, born = now > 0 ? now : Time.time, life = Mathf.Max(.2f, life), width = width, seed = R(), shed = 0, glow = glow });
    }

    void DrawRifts(float dt)
    {
        for (int r = rifts.Count - 1; r >= 0; r--)
        {
            var rift = rifts[r];
            float age = (now - rift.born) / rift.life;
            if (age >= 1) { rifts.RemoveAt(r); continue; }
            var pts = rift.points;
            int n = pts.Length;
            float open = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .08f));
            float closing = Mathf.Clamp01((age - .62f) / .38f);          // 最後 38% 從兩端往中間合起來
            float erode = .1f + .8f * closing;
            float pulse = 1 + .08f * Mathf.Sin(now * 31 + rift.seed * 20);

            // 開著的時候，裂邊一直剝落墨點和霜白火星
            rift.shed += dt * 60 * (1 - closing) * open * density;
            while (rift.shed >= 1)
            {
                rift.shed -= 1;
                int i = Mathf.Min(n - 2, (int)(R() * (n - 1)));
                Vector3 p = Vector3.Lerp(pts[i], pts[i + 1], R());
                Vector3 side = Vector3.Cross(pts[i + 1] - pts[i], Camera.main ? Camera.main.transform.forward : Vector3.forward).normalized;
                float s = R() < .5f ? -1 : 1;
                Vector3 v = side * s * (1.5f + 3 * R()) * rift.width + Scatter() * .6f;
                float floor = p.y - 30;
                if (R() < .25f) Spark(p + side * s * rift.width * .4f, v * 1.4f, (.03f + .04f * R()), .2f + .25f * R(), floor);
                else Drop(p + side * s * rift.width * .3f, v, R() < .4f ? Red(1) : Soot(.95f), .012f + .03f * R(), .3f + .3f * R(), floor, 2, 1);
            }

            // 三層：外圈青玉墨暈 → 霜白裂邊 → 中間發黑的虛空
            for (int layer = 0; layer < 3; layer++)
            {
                if (!wash.Reserve(n)) break;
                int kind = InkStripBatch.Stroke;
                var stamp = new Vector4(kind, rift.seed + layer * .37f, erode, now);
                Vector3 prev = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    float x = i / (n - 1f);
                    // 裂口中間最寬、兩端尖；合起來時兩端先收
                    float taper = Mathf.Sin(x * Mathf.PI);
                    taper = Mathf.Pow(taper, .6f) * Mathf.Clamp01((taper - closing * .95f) / Mathf.Max(.05f, 1 - closing * .95f) + .02f);
                    float w = rift.width * open * taper * pulse;
                    Vector3 normal = wash.Normal(pts[i], pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]);
                    if (Vector3.Dot(prev, normal) < 0) normal = -normal;
                    prev = normal;
                    // 霜白只留一圈細邊（太寬會像金屬框），外暈混進墨色
                    Color tone = layer == 0 ? Fade(Color.Lerp(crimson, Soot(1), .35f), .65f) : layer == 1 ? ember * rift.glow : Soot(.98f);
                    float half = layer == 0 ? w * 1.7f : layer == 1 ? w * .76f : w * .64f;
                    wash.Pair(pts[i], normal * half, x, tone, stamp);
                }
            }
        }
    }

    // ───────────────────────── 斬擊殘留 ─────────────────────────

    /// <summary>一道留在空中的斬痕（Cut 回傳，Heal 收掉）</summary>
    public sealed class Scar
    {
        internal Vector3 from, to;
        internal float born, width, until, healAt = -1, healFade, grow, seed, glow = 1;
    }
    readonly List<Scar> scars = new();

    /// <summary>
    /// 斬擊殘留：一道直的斬痕留在空中（不是粒子，是一筆墨）——外層青玉墨暈、中間焦墨、正中一條霜白的細刀痕。
    /// grow 秒內從 from 畫到 to（像刀劃過去），留 hold 秒（float.MaxValue = 直到 Heal），收的時候被筆觸蝕開淡掉。
    /// </summary>
    public Scar Cut(Vector3 from, Vector3 to, float width, float hold = float.MaxValue, float grow = .06f, float glow = 1)
    {
        var s = new Scar { from = from, to = to, born = now > 0 ? now : Time.time, width = width, grow = Mathf.Max(.001f, grow), seed = R(), glow = glow };
        s.until = hold >= float.MaxValue * .5f ? float.MaxValue : s.born + grow + hold;
        scars.Add(s);
        return s;
    }

    /// <summary>收掉一道斬痕：fade 秒內蝕開淡掉</summary>
    public void Heal(Scar s, float fade = .25f)
    {
        if (s == null || s.healAt >= 0) return;
        s.healAt = Time.time;
        s.healFade = Mathf.Max(.02f, fade);
    }

    void DrawScars()
    {
        const int N = 9;
        for (int r = scars.Count - 1; r >= 0; r--)
        {
            var s = scars[r];
            if (s.healAt < 0 && now >= s.until) Heal(s, .35f);
            float gone = s.healAt < 0 ? 0 : Mathf.Clamp01((now - s.healAt) / s.healFade);
            if (gone >= 1) { scars.RemoveAt(r); continue; }
            float reach = Mathf.Clamp01((now - s.born) / s.grow);
            reach = 1 - (1 - reach) * (1 - reach);
            if (reach <= .01f) continue;
            float alpha = 1 - gone * gone;
            float erode = .3f + .6f * gone;   // 平常就帶一點乾筆飛白，收的時候蝕得更碎
            Vector3 end = Vector3.Lerp(s.from, s.to, reach);
            Vector3 tangent = s.to - s.from;
            bool thin = s.width < .1f;
            // 細的斬痕只畫一筆焦墨（乾筆），不加青玉墨暈和霜白刀芯：一大片細線才不會像玻璃、金屬絲
            for (int layer = thin ? 1 : 0; layer < (thin ? 2 : 3); layer++)
            {
                if (!wash.Reserve(N)) return;
                int kind = InkStripBatch.Stroke;   // 全部用平的筆觸（Blade 在細線上會像金屬絲）
                var stamp = new Vector4(kind, s.seed + layer * .29f, erode, now);
                Vector3 normal = wash.Normal((s.from + end) * .5f, tangent);
                for (int i = 0; i < N; i++)
                {
                    float x = i / (N - 1f);
                    float taper = Mathf.Pow(Mathf.Sin(x * Mathf.PI), .55f) * (1 - .35f * x);   // 起筆粗、收筆尖
                    float w = s.width * taper;
                    Color tone = layer == 0 ? Fade(Color.Lerp(crimson, Soot(1), .6f), .6f * alpha)
                               : layer == 1 ? Soot((thin ? .85f : .97f) * alpha) : Fade(ember * s.glow, .8f * alpha);
                    float half = layer == 0 ? w * 1.5f : layer == 1 ? w * (thin ? .5f : .7f) : w * .1f;
                    wash.Pair(Vector3.Lerp(s.from, end, x), normal * half, x, tone, stamp);
                }
            }
        }
    }

    // ───────────────────────── 墨煙 / 墨霧爆 ─────────────────────────

    /// <summary>沿著一道斬擊冒出的墨煙：濃淡不一的焦墨、青玉墨、淡青灰霧，慢慢往外飄、變大、散掉</summary>
    public void Haze(Vector3 from, Vector3 to, float k, float amount = 1)
    {
        float length = Vector3.Distance(from, to);
        int n = Count(Mathf.Clamp(length / (.6f * Mathf.Max(.3f, k)), 2, 12) * amount);
        Vector3 along = length > .01f ? (to - from) / length : Vector3.forward;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, (i + R()) / n) + Scatter() * .12f * k;
            Vector3 v = (Vector3.ProjectOnPlane(Scatter(), along) * 1.6f + along * Signed() * .8f + up * (.3f + .5f * R())) * k;
            float r = R();
            Color tone = r < .55f ? Soot(.6f + .25f * R()) : r < .8f ? Fade(crimson, .5f + .2f * R()) : Smoke(.3f + .15f * R());
            Cloud(p, v, tone, (.45f + .55f * R()) * k, 1.1f + .9f * R(), p.y - 30, r < .2f, .25f + .25f * R());
        }
    }

    /// <summary>
    /// 墨霧爆：收招的爆炸——中心一團濃墨猛地炸開，大片焦墨、青玉墨、淡青灰的墨霧往外翻湧、越飄越大、慢慢往上散去；
    /// 墨點往四周甩出去，最後只剩一層淡淡的霧氣淡掉。radius = 墨霧翻出去的大概半徑（公尺）
    /// </summary>
    public void InkBloom(Vector3 at, float radius, float k = 1)
    {
        float floor = GroundY(at);
        Air(at, radius * 1.5f, Vector3.zero, 12 * k);
        // 1) 中心的濃墨核：一下子很大、很濃，然後被外圈推開
        for (int i = 0; i < Count(10); i++)
            Cloud(at + Scatter() * radius * .12f, Scatter() * radius * 1.2f, i % 2 == 0 ? Soot(.95f) : Fade(crimson, .9f),
                  radius * (.45f + .3f * R()), .9f + .5f * R(), floor, true, .2f);
        // 2) 翻湧出去的墨霧（主體）：越往外越淡、越大，往上飄散
        for (int i = 0; i < Count(48); i++)
        {
            Vector3 d = Random.onUnitSphere;
            d.y = d.y * .55f + .15f;
            d.Normalize();
            float speed = radius * (3.2f + 3.8f * R());
            float r = R();
            Color tone = r < .58f ? Soot(.72f + .2f * R()) : r < .78f ? Fade(crimson, .6f + .2f * R()) : Smoke(.35f + .2f * R());
            Cloud(at + d * radius * .15f, d * speed, tone, radius * (.18f + .22f * R()), 1.4f + 1.1f * R(), floor, r < .2f, .35f + .45f * R());
        }
        // 3) 甩出去的墨點和少量霜白火星
        for (int i = 0; i < Count(70); i++)
        {
            Vector3 d = Random.onUnitSphere;
            d.y = Mathf.Abs(d.y) * .7f;
            Vector3 v = d * radius * (4 + 7 * R()) * (.6f + .4f * k);
            if (i % 9 == 0) Spark(at, v * 1.2f, (.04f + .05f * R()) * k, .25f + .3f * R(), floor);
            else Drop(at + d * radius * .1f, v, i % 3 == 0 ? Red(1) : Soot(.95f), (.02f + .07f * R() * R()) * k, .45f + .5f * R(), floor, 9, 2.6f);
        }
        // 4) 最後留下的一層大片淡霧，慢慢往上散去
        for (int i = 0; i < Count(14); i++)
        {
            Vector3 d = Random.onUnitSphere;
            d.y *= .4f;
            Cloud(at + d * radius * (.4f + .6f * R()), d * radius * .8f + up * .4f, R() < .6f ? Smoke(.2f) : Soot(.25f),
                  radius * (.45f + .35f * R()), 2.6f + 1.4f * R(), floor, false, .5f);
        }
    }

    // ───────────────────────── 黑洞 ─────────────────────────

    sealed class Hole { public Vector3 at; public float born, life, radius, seed, feed; }
    readonly List<Hole> holes = new();

    /// <summary>
    /// 黑洞（墨風格）：一顆實心的焦墨圓（虛空）瞬間張開，邊緣一圈發亮的霜白事件視界；
    /// 外面三條青玉墨、焦墨的旋臂繞著轉、越轉越往裡收，四周的墨點和墨霧一直被吸進去；
    /// 最後整顆往中心塌縮成一點，啪一下噴一小圈墨就消失（往內收，不往外炸）。
    /// 畫面一律朝向鏡頭。radius = 黑洞本體半徑（公尺），life = 秒
    /// </summary>
    public void Singularity(Vector3 at, float radius, float life, float glow = 2.6f)
    {
        holes.Add(new Hole { at = at, born = now > 0 ? now : Time.time, life = Mathf.Max(.4f, life), radius = radius, seed = R(), feed = glow });
    }

    void DrawHoles(float dt)
    {
        var lens = Camera.main;
        if (!lens) return;
        Vector3 right = lens.transform.right, upv = lens.transform.up;
        for (int h = holes.Count - 1; h >= 0; h--)
        {
            var o = holes[h];
            float t = (now - o.born) / o.life;
            if (t >= 1)
            {
                // 塌縮完：中心啪一下噴一小圈墨和霜白火星
                Puff(o.at, o.radius * .6f);
                Shock(o.at, o.radius * 1.2f, o.radius * .35f);
                holes.RemoveAt(h);
                continue;
            }
            float open = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .1f), 3);
            float collapse = Mathf.Clamp01((t - .78f) / .22f);
            float r = o.radius * open * (1 - collapse * collapse * (3 - 2 * collapse)) * (1 + .04f * Mathf.Sin(now * 23));
            if (r < .01f) continue;
            float spin = (now - o.born) * (3.2f + 5f * t);
            float glow = o.feed;

            // 四周一直被吸進去的墨點、墨霧（塌縮時停）
            if (collapse <= 0) Gather(o.at, o.radius * 3.4f, Mathf.Clamp(o.radius * .45f, .4f, 1.2f), 2.2f * dt * 60f * .25f);

            // 1) 旋臂：從外圈螺旋往內，越內越細
            for (int arm = 0; arm < 3; arm++)
            {
                const int Steps = 26;
                if (!wash.Reserve(Steps)) break;
                var stamp = new Vector4(InkStripBatch.Stroke, o.seed + arm * .31f, .12f + .5f * collapse, now);
                for (int i = 0; i < Steps; i++)
                {
                    float x = i / (Steps - 1f);                          // 0 = 外端，1 = 貼著視界
                    float ang = spin + arm * 2.094f + x * 3.6f;
                    float rad = Mathf.Lerp(r * 3.1f, r * 1.05f, Mathf.Pow(x, .8f));
                    Vector3 dir = right * Mathf.Cos(ang) + upv * Mathf.Sin(ang);
                    Vector3 tangent = -right * Mathf.Sin(ang) + upv * Mathf.Cos(ang);
                    Vector3 normal = Vector3.Cross(tangent, lens.transform.forward).normalized;
                    float w = r * (.06f + .28f * Mathf.Sin(x * Mathf.PI)) * open;
                    Color tone = arm == 1 ? Soot(.85f * Mathf.Sin(x * Mathf.PI)) : Fade(crimson, .8f * Mathf.Sin(x * Mathf.PI));
                    wash.Pair(o.at + dir * rad, normal * w, x, tone, stamp);
                }
            }
            // 2) 吸積的霜白細絲（亮，配合 Bloom）
            for (int arm = 0; arm < 2; arm++)
                Arc(wash, o.at, upv, right, (spin * Mathf.Rad2Deg + arm * 180) % 360, 140, r * (1.35f + .25f * arm), r * .035f,
                    Fade(ember * glow * .7f, .9f * (1 - collapse)), o.seed + arm, .01f * r, 0, InkStripBatch.Blade, 30);
            // 3) 虛空本體：實心焦墨圓
            const int Seg = 40;
            if (wash.Reserve(Seg + 1))
            {
                var stamp = new Vector4(InkStripBatch.Stroke, o.seed + .77f, .02f, now);
                for (int i = 0; i <= Seg; i++)
                {
                    float a = i / (float)Seg * Mathf.PI * 2;
                    Vector3 dir = right * Mathf.Cos(a) + upv * Mathf.Sin(a);
                    wash.Pair(o.at + dir * r * .5f, dir * r * .52f, i / (float)Seg, Soot(1), stamp);
                }
            }
            // 4) 事件視界：貼著邊緣一圈很亮的霜白，外面一圈青玉墨暈
            Arc(wash, o.at, upv, right, 0, 360, r * 1.12f, r * .22f, Fade(crimson, .75f), o.seed, .015f * r, 0, InkStripBatch.Stroke, 56);
            Arc(wash, o.at, upv, right, 0, 360, r * 1.02f, r * .07f, ember * glow * (1 + .25f * Mathf.Sin(now * 40)), o.seed + .5f, .006f * r, 0, InkStripBatch.Blade, 56);
        }
    }

    struct Warning { public Vector3 at; public float radius, progress; }
    readonly List<Warning> warnings = new();
    /// <summary>
    /// 每幀呼叫：地上的墨警示圈（撲擊落點）。progress 0~1：外圈焦墨、骨白細線、暗紅一筆照進度繞滿，越接近越亮、閃得越快
    /// </summary>
    public void Warn(Vector3 center, float radius, float progress)
    {
        center.y = GroundY(center);
        warnings.Add(new Warning { at = center, radius = radius, progress = progress });
    }
    void DrawWarnings()
    {
        foreach (var w in warnings)
        {
            Vector3 p = w.at + up * .07f;
            float r = w.radius, t = Mathf.Clamp01(w.progress);
            float width = Mathf.Clamp(r * .07f, .1f, .5f);
            float pulse = .65f + .35f * Mathf.Sin(now * Mathf.Lerp(6f, 28f, t));
            Arc(wash, p, Vector3.forward, Vector3.right, 0, 360, r, width * 1.2f, Soot(.92f), .71f, .02f * r, 0, InkStripBatch.Stroke, 64);
            Arc(wash, p, Vector3.forward, Vector3.right, 0, 360, r - width * .75f, width * .22f, Chalk(.8f), .41f, .01f * r, 0, InkStripBatch.Ring, 64);
            Arc(wash, p, Vector3.forward, Vector3.right, 90, -360 * t, r, width * .7f,
                Fade(Color.Lerp(crimson * 2.5f, ember * .6f, t * pulse), .95f), 1.3f, .015f * r, 0, InkStripBatch.Stroke, 64);
            for (int i = 0; i < 3; i++)
                Arc(wash, p, Vector3.forward, Vector3.right, i * 120 + t * 115, 92, (.25f + .6f * t) * r, width * (.3f + .25f * t), Soot(.7f), i, .03f * r, 0, InkStripBatch.Stroke, 16);
        }
        warnings.Clear();
    }

    // ───────────────────────── 每幀 ─────────────────────────

    readonly RaycastHit[] hits = new RaycastHit[16];
    /// <summary>往下找地面（略過百足自己和角色）</summary>
    public float GroundY(Vector3 at)
    {
        float best = float.PositiveInfinity, y = at.y - 50;
        int n = Physics.RaycastNonAlloc(at + up * 3f, Vector3.down, hits, 60f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.normal.y < .5f || h.distance >= best) continue;
            var c = h.collider;
            if (!c || (Owner && c.transform.IsChildOf(Owner)) || c.GetComponentInParent<IDamageable>() != null || c.GetComponentInParent<PlayerHealth>()) continue;
            best = h.distance; y = h.point.y + .03f;
        }
        return y;
    }

    void LateUpdate()
    {
        if (!ready) return;
        float dt = Time.deltaTime;
        now = Time.time;
        var lens = Camera.main;
        bool ownerGone = !Owner;
        if (ownerGone && live == 0 && comets.Count == 0 && stains.Count == 0 && rifts.Count == 0 && scars.Count == 0 && holes.Count == 0 && bats == 0) { Destroy(gameObject); return; }
        if (!lens) { wash.Hide(); spray.Hide(); return; }

        var hero = PlayerHealth.Find();
        keep = hero ? new Vector4(hero.transform.position.x, hero.FeetY + .867f, hero.transform.position.z, keepClear) : Vector4.zero;
        wash.Begin(lens); wash.Protect(keep);
        spray.Begin(lens); spray.Protect(keep);
        chipPaint.SetVector(InkCraft.Sight, keep);

        for (int i = edges.Count - 1; i >= 0; i--)
        {
            var e = edges[i];
            if (!e.root || !e.tip || e.released && !e.Emitting && (e.count == 0 || now - e.t[e.head] > edgeLife)) { edges.RemoveAt(i); continue; }
            if (e.Emitting) SampleEdge(e, dt);
            else e.hasLast = false;
        }
        // 固定步長推進粒子：低幀率時軌跡一樣
        for (float left = dt; left > 0; left -= 1 / 60f) Advance(Mathf.Min(left, 1 / 60f));

        foreach (var e in edges) DrawEdge(e);
        DrawStains();
        DrawRifts(dt);
        DrawScars();
        DrawHoles(dt);
        DrawWarnings();
        DrawComets();
        DrawGlints();
        DrawGrains();
        wash.Submit();
        spray.Submit();
        Overflow += wash.Overflow + spray.Overflow;
    }
}
