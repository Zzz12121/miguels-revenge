using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一般招式的劍技特效（全部用程式產生：網格、材質、貼圖，不需要外部素材；播完自己刪掉）：
///   跳躍劈擊
///     LeapBladeAura(刀, 秒數)             蓄力時刀身冒藍光
///     LeapSlash(刀) / EndSlash()          沿著刀尖實際走過的路徑畫細的藍色刀光＋藍白色劍氣，沿著刀光切開空氣
///     ArrowBlast(位置, 半徑, 藍紫?) 爆裂箭射中：紅綠或藍紫（弓的連擊技）的小爆炸
///     ToxicBlast(位置, 半徑) 弓的大招命中：黃紅色的粒子大爆炸（帶一點紫）
///     LeapImpact(地面點, 前方, 半徑, 玩家) 細微的藍色火焰往地上散開、地面裂痕、碎石、藍色火星
///   滑剷繞背斬（水平四方斬）
///     QuadSlash(中心, 前方, 半邊長, 第幾刀) 每一刀一條水平的直線刀光；四刀依序畫成一個方框（四個角稍微交叉出去）把敵人框在中間，
///                                          四刀砍完一起淡掉
/// 時間用真實時間（頓幀時特效照樣動）。只負責畫面，不碰傷害、判定。
/// </summary>
[DefaultExecutionOrder(31600)]   // 在 PlayerWeaponPresenter（31000）、LeapCleavePose（31500）擺好刀之後才取刀尖位置
public sealed class SkillBurstFx : MonoBehaviour
{
    // ---------------- 顏色（HDR，配合 Bloom 會發光） ----------------

    static readonly Color Blue = new Color(.3f, .8f, 3f, 1f);
    static readonly Color BlueLine = new Color(.55f, 1.3f, 2.8f, 1f);
    static readonly Color White = new Color(1.6f, 1.75f, 1.9f, 1f);

    // ---------------- 對外 ----------------

    /// <summary>
    /// 跳劈下劈：沿著刀尖「實際走過的路徑」畫一道細的藍色刀光，外面包一層藍白色劍氣（從正面、背面看是直直劈下，從側面看是弧線）。
    /// 開始劈的時候呼叫，劈完呼叫回傳物件的 EndSlash()（之後刀再怎麼動都不會畫進去，刀光照時間淡掉）
    /// </summary>
    public static SkillBurstFx LeapSlash(PlayerWeaponPresenter weapon, Transform owner)
    {
        if (weapon == null || weapon.BladePivot == null || weapon.BladeTip == null) return null;
        var ink = PlayerInkSpatter.For(owner);
        if (ink)
        {
            // 墨風格：整把刀拖出又寬又濃的墨幕＋霜白刀芯，沿路甩墨（跟技能 2~4 同一套）
            var inked = new GameObject("VFX_LeapSlash (ink)").AddComponent<SkillBurstFx>();
            inked.born = Time.unscaledTime;
            inked.lifetime = 3f;
            inked.ink = ink;
            inked.inkEdge = ink.Track(weapon.BladePivot, weapon.BladeTip, 1.15f);
            ink.Emit(inked.inkEdge, float.MaxValue, 1.8f);
            return inked;
        }
        var fx = New("VFX_LeapSlash", 3f);
        fx.trailWeapon = weapon;
        // 劈砍的平面：角色的前方 + 上方。刀尖的左右晃動投影掉，正面、背面看是一條直直劈下的線
        fx.planeNormal = owner != null ? Flat(owner.right) : Vector3.zero;
        fx.bow = .75f;   // 頭頂那段往持刀的右手邊彎：有弧度，越往下越直，最後直直劈進地面
        fx.recording = true;
        // 光帶：寬度（公尺）、往旁邊偏多少、亮多久、比刀晚多久、顏色、圖層
        // 劈下去途中有頓幀（約 0.15 秒）：亮的時間要夠長，刀落地時從頭頂到地面整道都還看得到
        fx.trailLayers.Add(new TrailLayer(.5f, 0f, .6f, 0f, Blue * 1.3f, Glow));
        fx.trailLayers.Add(new TrailLayer(.13f, 0f, .5f, 0f, White, Core));
        fx.trailLayers.Add(new TrailLayer(1.5f, 0f, .65f, .01f, new Color(.25f, .5f, 1.1f, 1f), Glow));   // 劍氣：淡淡的寬光
        fx.trailLayers.Add(new TrailLayer(.03f, .32f, .55f, .02f, White, Line));
        fx.trailLayers.Add(new TrailLayer(.03f, -.3f, .5f, .03f, BlueLine, Line));
        fx.trailLayers.Add(new TrailLayer(.022f, .6f, .45f, .045f, BlueLine, Line));
        fx.trailLayers.Add(new TrailLayer(.02f, -.55f, .4f, .06f, White, Line));
        fx.trailLayers.Add(new TrailLayer(2.6f, 0f, .7f, 0f, Color.white, Cut));   // 切開空氣
        var wisps = fx.Particles("AuraWisps", weapon.BladeTip.position, Quaternion.identity, addDotMat, 3f);
        var wm = wisps.main;
        wm.startLifetime = new ParticleSystem.MinMaxCurve(.2f, .45f);
        wm.startSize = new ParticleSystem.MinMaxCurve(.04f, .1f);
        wm.maxParticles = 200;
        FadeOnly(wisps);
        Stretch(wisps, .05f, 2.5f);
        wisps.Play();
        fx.trailWisps = wisps;
        return fx;
    }

    /// <summary>劈完：停止記錄刀的路徑，刀光照時間淡掉後自己刪掉</summary>
    public void EndSlash()
    {
        if (inkEdge != null) { ink.Release(inkEdge); inkEdge = null; lifetime = Time.unscaledTime - born + .05f; return; }
        if (!recording) return;
        recording = false;
        float t = Time.unscaledTime - born;
        float longest = 0f;
        foreach (var l in trailLayers) longest = Mathf.Max(longest, l.life + l.lag);
        lifetime = t + longest + .6f;
    }

    /// <summary>跳劈蓄力：刀身整把冒藍光（真實時間 seconds 秒，之後自己收掉）</summary>
    public static void LeapBladeAura(PlayerWeaponPresenter weapon, float seconds)
    {
        if (weapon == null || weapon.BladePivot == null || weapon.BladeTip == null) return;
        var ink = PlayerInkSpatter.For(weapon);
        if (ink)
        {
            // 墨風格：蓄力時刀身一直滴墨、冒霜白細絲
            var e = ink.Track(weapon.BladePivot, weapon.BladeTip, .9f, silk: true);
            ink.Emit(e, seconds, 2.5f);
            ink.Release(e, false);
            return;
        }
        EnsureMaterials();
        var go = new GameObject("VFX_LeapBladeAura");
        var aura = go.AddComponent<BladeAura>();
        aura.Init(weapon, seconds);
    }

    /// <summary>
    /// 跳劈砍到地上：敵人腳邊冒細微的藍色火焰，火舌落回地上往四周散開淡掉；
    /// 地面裂開（裂縫先發藍光再變暗慢慢消失）、碎石彈起來，地上留藍色火星（血往兩側噴是 HitBloodSpray.BurstSides）
    /// </summary>
    public static void LeapImpact(Vector3 ground, Vector3 forward, float radius, Transform ignore)
    {
        forward = Flat(forward);
        var ink = ignore ? PlayerInkSpatter.For(ignore) : PlayerInkSpatter.Hero();
        if (ink)
        {
            // 墨風格：重擊落地，墨柱往前掀起、地上留墨環、碎墨片彈起
            ink.Slam(ground, forward, 1f, radius);
            ink.Slash(ground + Vector3.up * .3f, forward + Vector3.up * .6f, forward, .9f, true);
            return;
        }
        var cam = Camera.main;
        Vector3 side = cam != null ? Flat(cam.transform.right) : Vector3.Cross(Vector3.up, forward);
        var fx = New("VFX_LeapImpact", 2.8f);
        Quaternion wallRot = Quaternion.LookRotation(Vector3.up, -Flat(cam != null ? cam.transform.forward : forward));

        // 細微的藍色火焰：敵人腳邊冒出幾條小火舌，很快就往下、往外貼著地面散開
        var flame = fx.Particles("Flame", ground + Vector3.up * .05f, wallRot, flameAddMat, 1.2f);
        var fm = flame.main;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(.3f, .55f);
        fm.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);
        fm.startSize = new ParticleSystem.MinMaxCurve(.2f, .45f);
        fm.gravityModifier = .6f;   // 往上竄一點就落回地上
        fm.maxParticles = 120;
        fm.duration = .35f;
        RandomColors(flame, new[] { new Color(.5f, 1.4f, 3f, 1f), new Color(.25f, .7f, 2.6f, 1f), new Color(1.2f, 1.9f, 3f, 1f) });
        var fe = flame.emission;
        fe.rateOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        fe.rateOverTimeMultiplier = 70f;
        fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
        var fsh = flame.shape; fsh.shapeType = ParticleSystemShapeType.Box; fsh.scale = new Vector3(.9f, .5f, .05f);
        var fn = flame.noise; fn.enabled = true; fn.strength = .5f; fn.frequency = 1.4f; fn.scrollSpeed = 1.5f;
        FlameFade(flame);
        Stretch(flame, .08f, 1.4f);
        flame.Play();

        // 火舌落地後往外散：貼著地面往四周流出去的小火舌，越走越淡
        var spread = fx.Particles("FlameSpread", ground + Vector3.up * .08f, Quaternion.Euler(-90f, 0f, 0f), flameAddMat, 1.4f);
        var sm = spread.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(.5f, .9f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        sm.startSize = new ParticleSystem.MinMaxCurve(.18f, .4f);
        sm.maxParticles = 120;
        RandomColors(spread, new[] { new Color(.4f, 1.2f, 3f, 1f), new Color(.2f, .6f, 2.4f, 1f), new Color(1f, 1.7f, 3f, 1f) });
        var se = spread.emission; se.rateOverTime = 0f;
        se.SetBursts(new[] { new ParticleSystem.Burst(.12f, 45), new ParticleSystem.Burst(.25f, 25) });
        var ssh = spread.shape; ssh.shapeType = ParticleSystemShapeType.Circle; ssh.radius = .4f; ssh.radiusThickness = 0f;
        var sl = spread.limitVelocityOverLifetime; sl.enabled = true; sl.limit = .8f; sl.dampen = .08f;
        FlameFade(spread);
        Stretch(spread, .12f, 1.2f);
        spread.Play();

        // 地上的藍色火星：往外彈，慢慢往上飄、淡掉
        var embers = fx.Particles("Embers", ground + Vector3.up * .15f, Quaternion.Euler(-90f, 0f, 0f), addDotMat, 2.5f);
        SetupBurst(embers, 70, new Vector2(1.5f, 5f), new Vector2(.04f, .11f), new Vector2(.8f, 1.8f), -.05f);
        RandomColors(embers, new[] { new Color(.5f, 1.4f, 3f, 1f), new Color(1.2f, 1.9f, 3f, 1f), new Color(.2f, .6f, 2.6f, 1f) });
        var es = embers.shape; es.shapeType = ParticleSystemShapeType.Circle; es.radius = radius * .5f;
        var el = embers.limitVelocityOverLifetime; el.enabled = true; el.limit = .6f; el.dampen = .1f;
        var en = embers.noise; en.enabled = true; en.strength = .5f; en.frequency = .8f;

        // 地面破碎：裂痕 + 碎石
        fx.Cracks(ground, radius * 1.1f, ignore);
        var rocks = fx.Particles("Debris", ground + Vector3.up * .1f, Quaternion.Euler(-90f, 0f, 0f), rockMat, 2f);
        SetupBurst(rocks, 26, new Vector2(3.5f, 8f), new Vector2(.07f, .24f), new Vector2(.9f, 1.5f), 2.4f);
        var rm = rocks.main;
        rm.startColor = new ParticleSystem.MinMaxGradient(new Color(.22f, .2f, .18f, 1f), new Color(.45f, .41f, .36f, 1f));
        rm.startRotation3D = true;
        rm.startRotationX = rm.startRotationY = rm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rot = rocks.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
        rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        var rs = rocks.shape; rs.shapeType = ParticleSystemShapeType.Cone; rs.angle = 35f; rs.radius = radius * .35f;
        var col = rocks.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
        col.dampen = .45f; col.bounce = .25f; col.quality = ParticleSystemCollisionQuality.Low; col.radiusScale = .5f;
        var rr = rocks.GetComponent<ParticleSystemRenderer>();
        rr.renderMode = ParticleSystemRenderMode.Mesh;
        rr.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
    }

    /// <summary>
    /// 水平四方斬的第 index 刀（0~3）：一條水平的直線刀光，四刀依序是方框的 近 → 右 → 遠 → 左 四條邊
    /// （順著同一個方向轉一圈，像把敵人框起來）。每條邊往兩端多延伸一點，四個角交叉出去
    /// </summary>
    public static void QuadSlash(Vector3 center, Vector3 forward, float half, int index)
    {
        forward = Flat(forward);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        int i = Mathf.Abs(index) % 4;
        // 四條邊：邊的中心在哪個方向、刀從哪邊砍到哪邊（順時針繞一圈）
        Vector3 normal = i == 0 ? -forward : i == 1 ? right : i == 2 ? forward : -right;   // 邊往外的方向
        Vector3 along = Vector3.Cross(Vector3.up, normal);                                // 沿著邊、順時針
        Vector3 mid = center + normal * half + Vector3.up * ((i % 2 == 0 ? 1f : -1f) * .06f);
        float ext = half * 1.35f;   // 超出角落一點
        Vector3 from = mid - along * ext, to = mid + along * ext;
        // 每一邊畫出來之後一直亮著，等 QuadRelease（四刀砍完、血爆出來的時候）四邊一起淡掉：方框完整出現
        var ink = PlayerInkSpatter.Hero();
        if (ink)
        {
            // 墨風格：每一刀留下一道水平的斬痕（四刀框成方框，等 QuadRelease 一起蝕開），沿邊甩墨
            inkQuads.Add((ink, ink.Cut(from, to, .3f, float.MaxValue, .07f)));
            ink.Streak(from, to, normal, .75f);
            ink.Slash(mid, along, normal, .55f, false);
            return;
        }
        const float hold = 4f;
        var fx = New("VFX_QuadSlash", hold + 1f);
        quads.Add(fx);
        fx.Strip(from, to, normal, .95f, .07f, hold, 0f, Blue, Glow);
        fx.Strip(from, to, Vector3.up, .4f, .07f, hold, 0f, Blue, Glow);         // 豎起來的一片：鏡頭很低時也看得到
        fx.Strip(from, to, normal, .26f, .07f, hold, 0f, White, Core);
        fx.Strip(from, to, Vector3.up, .14f, .07f, hold, 0f, White, Core);
        fx.Strip(from - normal * .45f, to - normal * .45f, normal, .05f, .09f, hold, .02f, BlueLine, Line);
        fx.Strip(from + normal * .55f, to + normal * .55f, normal, .04f, .1f, hold, .035f, BlueLine, Line);
        fx.Strip(from, to, Vector3.up, 1f, .07f, .45f, 0f, Color.white, Cut);
    }

    static readonly List<SkillBurstFx> quads = new List<SkillBurstFx>();

    /// <summary>四方斬結束：還亮著的四條邊一起淡掉</summary>
    static readonly List<(InkSpatter ink, InkSpatter.Scar scar)> inkQuads = new();

    public static void QuadRelease(float fade = .22f)
    {
        foreach (var (ink, scar) in inkQuads) if (ink) ink.Heal(scar, fade + .2f);
        inkQuads.Clear();
        foreach (var q in quads)
        {
            if (q == null) continue;
            float t = Time.unscaledTime - q.born;
            q.releaseAt = t;
            q.releaseFade = fade;
            q.lifetime = Mathf.Min(q.lifetime, t + fade + .02f);
        }
        quads.Clear();
    }

    // ---------------- 一個特效實體 ----------------

    const int Glow = 0, Core = 1, Line = 2, Cut = 3;   // 圖層：加亮光帶 / 透明白色核心 / 加亮細線 / 切開空氣的扭曲

    sealed class Rib
    {
        public bool straight;
        public Vector3 center, a, b;      // 弧：圓心、平面的兩個軸
        public Vector3 from, to, across;  // 直線：起點、終點、寬度方向
        public float start, sweep, r0, r1, expand, width, draw, life, delay, offset;
        public Color color;
        public int layer;
    }

    readonly List<Rib> ribs = new List<Rib>();
    readonly Mesh[] layers = new Mesh[4];
    float born, lifetime;
    float releaseAt = -1f, releaseFade = .2f;   // 整個特效一起淡掉（QuadRelease）

    PlayerInkSpatter ink;
    InkSpatter.Edge inkEdge;

    /// <summary>墨風格的箭爆：一團炸開的焦墨、青玉墨點、霜白火星，地上留墨環</summary>
    static bool InkBlast(Vector3 at, float radius, float k)
    {
        var ink = PlayerInkSpatter.Hero();
        if (!ink) return false;
        ink.Burst(at, Mathf.Max(.5f, radius * .45f) * k);
        ink.Shock(at, radius, .55f * k);
        ink.Mark(at, radius * .7f, 1.4f);
        return true;
    }

    static SkillBurstFx New(string name, float lifetime)
    {
        var go = new GameObject(name);
        var fx = go.AddComponent<SkillBurstFx>();
        fx.born = Time.unscaledTime;
        fx.lifetime = lifetime;
        EnsureMaterials();
        fx.layers[Glow] = fx.Layer("Glow", glowMat);
        fx.layers[Core] = fx.Layer("Core", coreMat);
        fx.layers[Line] = fx.Layer("Lines", lineMat);
        if (CutSupported()) fx.layers[Cut] = fx.Layer("AirCut", cutMat);
        return fx;
    }

    Mesh Layer(string name, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var mesh = new Mesh { name = "SkillBurst_" + name };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return mesh;
    }

    void Ribbon(Vector3 center, Vector3 a, Vector3 b, float start, float sweep, float r0, float r1, float expand, float width,
                float draw, float life, float delay, Color color, int layer, float offset)
    {
        ribs.Add(new Rib
        {
            center = center, a = a.normalized, b = b.normalized, start = start, sweep = sweep, r0 = r0, r1 = r1, expand = Mathf.Max(.01f, expand),
            width = width, draw = Mathf.Max(.01f, draw), life = Mathf.Max(.01f, life), delay = delay, color = color, layer = layer, offset = offset,
        });
    }

    void Strip(Vector3 from, Vector3 to, Vector3 across, float width, float draw, float life, float delay, Color color, int layer)
    {
        ribs.Add(new Rib
        {
            straight = true, from = from, to = to, across = across.normalized, width = width,
            draw = Mathf.Max(.01f, draw), life = Mathf.Max(.01f, life), delay = delay, color = color, layer = layer,
        });
    }

    // ---------------- 沿著刀尖路徑的刀光 ----------------

    readonly struct TrailLayer
    {
        public readonly float width, offset, life, lag; public readonly Color color; public readonly int layer;
        public TrailLayer(float width, float offset, float life, float lag, Color color, int layer)
        { this.width = width; this.offset = offset; this.life = life; this.lag = lag; this.color = color; this.layer = layer; }
    }

    PlayerWeaponPresenter trailWeapon;
    bool recording;
    Vector3 planeNormal;   // 不是零：刀尖投影到這個法線的平面上（穿過第一個取樣點）
    float bow;             // 頭頂那段往 planeNormal 方向彎出去多少公尺（越往下越直）
    readonly List<TrailLayer> trailLayers = new List<TrailLayer>();
    readonly List<Vector3> trailPos = new List<Vector3>();
    readonly List<float> trailTime = new List<float>();
    readonly List<Vector3> smoothPos = new List<Vector3>();
    readonly List<float> smoothTime = new List<float>();
    ParticleSystem trailWisps;

    void Record(float t)
    {
        if (!recording) return;
        if (trailWeapon == null || trailWeapon.BladeTip == null || trailWeapon.BladePivot == null) { EndSlash(); return; }
        Vector3 hilt = trailWeapon.BladePivot.position, tip = trailWeapon.BladeTip.position;
        Vector3 p = tip + (tip - hilt) * .08f;   // 刀光在刀尖稍微外面
        int n = trailPos.Count;
        if (n > 0 && planeNormal != Vector3.zero) p -= planeNormal * Vector3.Dot(p - trailPos[0], planeNormal);
        if (n > 0 && (trailPos[n - 1] - p).sqrMagnitude < 1e-4f) { trailTime[n - 1] = t; return; }
        if (n > 0 && trailWisps != null)
        {
            // 劍氣的碎光：沿著這一段往兩側飄散的藍白色細絲
            var ep = new ParticleSystem.EmitParams();
            Vector3 seg = p - trailPos[n - 1];
            Vector3 cam = Camera.main != null ? Camera.main.transform.position : p - Vector3.forward * 5f;
            Vector3 across = Vector3.Cross(seg, cam - p).normalized;
            int count = Mathf.Clamp(Mathf.CeilToInt(seg.magnitude * 14f), 2, 16);
            for (int i = 0; i < count; i++)
            {
                ep.position = Vector3.Lerp(trailPos[n - 1], p, Random.value) + across * Random.Range(-.2f, .2f);
                ep.velocity = across * Random.Range(-3f, 3f) + Vector3.up * Random.Range(-.5f, 1f);
                ep.startColor = Random.value < .45f ? new Color(1.5f, 1.8f, 2.2f, 1f) : new Color(.4f, 1f, 2.8f, 1f);
                trailWisps.Emit(ep, 1);
            }
        }
        trailPos.Add(p); trailTime.Add(t);
    }

    /// <summary>取樣點之間用 Catmull-Rom 補點：刀很快、一幀只取到幾個點也是平順的曲線</summary>
    void SmoothTrail()
    {
        smoothPos.Clear(); smoothTime.Clear();
        int n = trailPos.Count;
        if (n < 3) { smoothPos.AddRange(trailPos); smoothTime.AddRange(trailTime); return; }
        const int sub = 6;
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = trailPos[Mathf.Max(0, i - 1)], p1 = trailPos[i], p2 = trailPos[i + 1], p3 = trailPos[Mathf.Min(n - 1, i + 2)];
            for (int j = 0; j < sub; j++)
            {
                float t = j / (float)sub, t2 = t * t, t3 = t2 * t;
                smoothPos.Add(.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                smoothTime.Add(Mathf.Lerp(trailTime[i], trailTime[i + 1], t));
            }
        }
        smoothPos.Add(trailPos[n - 1]); smoothTime.Add(trailTime[n - 1]);
        if (bow == 0f || planeNormal == Vector3.zero) return;
        // 弧度：依高度往旁邊推，最高的地方推最多（h²：上面彎、下面直）
        float top = float.MinValue, bottom = float.MaxValue;
        foreach (var p in smoothPos) { top = Mathf.Max(top, p.y); bottom = Mathf.Min(bottom, p.y); }
        if (top - bottom < .2f) return;
        for (int i = 0; i < smoothPos.Count; i++)
        {
            float h = (smoothPos[i].y - bottom) / (top - bottom);
            smoothPos[i] += planeNormal * bow * h * h;
        }
    }

    /// <summary>沿著路徑的一條光帶：寬度方向永遠面向鏡頭（從哪個角度看都看得到），兩端收尖漸層，每一段被刀劃過之後亮 life 秒再淡掉</summary>
    void AppendTrail(TrailLayer l, float now, Vector3 cam)
    {
        int n = smoothPos.Count;
        if (n < 2) return;
        int start = verts.Count;
        for (int i = 0; i < n; i++)
        {
            float u = i / (n - 1f);
            Vector3 p = smoothPos[i];
            Vector3 tangent = smoothPos[Mathf.Min(n - 1, i + 1)] - smoothPos[Mathf.Max(0, i - 1)];
            Vector3 across = Vector3.Cross(tangent, cam - p);
            across = across.sqrMagnitude > 1e-8f ? across.normalized : Vector3.right;
            float age = now - smoothTime[i] - l.lag;
            float alpha = age < 0f ? 0f : 1f - Smooth01(age / l.life);
            alpha *= Smooth01(u / .15f) * Smooth01((1f - u) / .12f + (recording ? .4f : 0f));
            float w = l.width * (.25f + .75f * Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp(u, .02f, .98f))));
            Vector3 mid = p + across * l.offset;
            verts.Add(mid - across * w * .5f);
            verts.Add(mid + across * w * .5f);
            uvs.Add(new Vector2(u, 0f)); uvs.Add(new Vector2(u, 1f));
            crosses.Add(across); crosses.Add(across);
            var c = l.color; c.a = alpha;
            cols.Add(c); cols.Add(c);
            if (i > 0)
            {
                int q = start + i * 2;
                tris.Add(q - 2); tris.Add(q - 1); tris.Add(q);
                tris.Add(q - 1); tris.Add(q + 1); tris.Add(q);
            }
        }
    }

    void LateUpdate()
    {
        float t = Time.unscaledTime - born;
        if (t > lifetime) { Destroy(gameObject); return; }
        Record(t);
        bool hasTrail = trailLayers.Count > 0;
        Vector3 cam = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        if (hasTrail) SmoothTrail();
        for (int layer = 0; layer < layers.Length; layer++)
        {
            var m = layers[layer];
            if (m == null) continue;
            verts.Clear(); uvs.Clear(); cols.Clear(); tris.Clear(); crosses.Clear();
            foreach (var r in ribs) if (r.layer == layer) Append(r, t);
            if (hasTrail) foreach (var l in trailLayers) if (l.layer == layer) AppendTrail(l, t, cam);
            m.Clear();
            if (verts.Count == 0) continue;
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            if (layer == Cut) m.SetUVs(1, crosses);
            m.RecalculateBounds();
        }
    }

    void Update()
    {
        if (crackDark == null) return;
        // 裂縫：藍光很快退掉；暗的裂痕跟火舌一起淡掉
        float t = Time.unscaledTime - born - crackBorn;
        // 跟貼地散開的火舌同時消失（火舌大約 1.1 秒散完）
        float glow = Mathf.Clamp01(1f - t / .9f); glow *= glow;
        float dark = 1f - Smooth01((t - .5f) / .65f);
        Tint(crackGlow, crackGlowBase, crackGlowCols, glow);
        Tint(crackDark, crackDarkBase, crackDarkCols, dark);
    }

    void OnDestroy()
    {
        if (inkEdge != null && ink) ink.Release(inkEdge);
        foreach (var m in layers) if (m != null) Destroy(m);
        if (crackDark != null) Destroy(crackDark);
        if (crackGlow != null) Destroy(crackGlow);
    }

    // ---------------- 光帶網格 ----------------

    static readonly List<Vector3> verts = new List<Vector3>();
    static readonly List<Vector2> uvs = new List<Vector2>();
    static readonly List<Color> cols = new List<Color>();
    static readonly List<Vector3> crosses = new List<Vector3>();
    static readonly List<int> tris = new List<int>();
    const int Segments = 40;

    /// <summary>
    /// 一條光帶：刀頭從起點掃到終點（越來越慢），每一點被掃過之後亮 life 秒再淡掉（舊的先消失 = 尾巴往前追）；
    /// 兩端寬度收尖、亮度漸層，不會有切口
    /// </summary>
    void Append(Rib r, float now)
    {
        float t = now - r.delay;
        if (t <= 0f || t > r.draw + r.life) return;
        float head = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / r.draw), 2f);
        float x = Mathf.Clamp01(t / (r.draw + r.expand));
        float radius = Mathf.Lerp(r.r0, r.r1, 1f - Mathf.Pow(1f - x, 3f)) + r.offset;
        int start = verts.Count;
        int n = Mathf.Max(2, Mathf.CeilToInt(Segments * head));
        for (int k = 0; k <= n; k++)
        {
            float p = head * k / n;
            float birth = (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - p))) * r.draw;   // 刀頭掃到這一點的時間
            float alpha = 1f - Smooth01((t - birth) / r.life);
            alpha *= Smooth01(p / .2f) * Smooth01((1f - p) / .2f) * Smooth01((head - p) / .06f + .45f);
            if (releaseAt >= 0f) alpha *= 1f - Smooth01((now - releaseAt) / releaseFade);
            float w = r.width * (.2f + .8f * Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp(p, .02f, .98f))));
            Vector3 mid, across;
            if (r.straight) { mid = Vector3.Lerp(r.from, r.to, p); across = r.across; }
            else
            {
                float ang = (r.start + r.sweep * p) * Mathf.Deg2Rad;
                across = r.a * Mathf.Cos(ang) + r.b * Mathf.Sin(ang);
                mid = r.center + across * radius;
            }
            verts.Add(mid - across * w * .5f);
            verts.Add(mid + across * w * .5f);
            uvs.Add(new Vector2(p, 0f)); uvs.Add(new Vector2(p, 1f));
            crosses.Add(across); crosses.Add(across);
            var c = r.color; c.a = alpha;
            cols.Add(c); cols.Add(c);
            if (k > 0)
            {
                int q = start + k * 2;
                tris.Add(q - 2); tris.Add(q - 1); tris.Add(q);
                tris.Add(q - 1); tris.Add(q + 1); tris.Add(q);
            }
        }
    }


    // ---------------- 五連爆裂箭（拿弓時的大招） ----------------

    static readonly Color BlastRed = new Color(3f, .45f, .3f, 1f), BlastGreen = new Color(.45f, 3f, .6f, 1f);

    /// <summary>
    /// 大招的箭射中：紅綠色的小爆炸。中間一下白黃色閃光 → 紅綠火球往外鼓起來 → 紅綠火花四散、空氣震波。
    /// 傷害由 PlayerArrow 處理，這裡只有特效
    /// </summary>
    public static void ArrowBlast(Vector3 at, float radius, bool blueViolet = false)
    {
        if (InkBlast(at, radius, .7f)) return;
        var fx = New("VFX_ArrowBlast", 1.4f);
        Color[] palette = blueViolet
            ? new[] { new Color(.35f, .8f, 3f, 1f), new Color(1.6f, .45f, 3f, 1f), new Color(.6f, .3f, 2.4f, 1f), new Color(1f, 1.4f, 3f, 1f) }
            : new[] { BlastRed, BlastGreen, new Color(2.2f, .25f, .15f, 1f), new Color(.2f, 2.2f, .35f, 1f) };
        // 五支箭幾乎同時炸在同一個地方：閃光和震波只給第一下，後面的只有紅綠火球、火花（不然疊成一團白光）
        bool first = Time.unscaledTime - lastArrowBlast > .2f || (at - lastArrowBlastAt).sqrMagnitude > radius * radius;
        lastArrowBlast = Time.unscaledTime; lastArrowBlastAt = at;

        if (first)
        {
            var flash = fx.Particles("Flash", at, Quaternion.identity, addDotMat, .2f);
            SetupBurst(flash, 1, Vector2.zero, new Vector2(radius * .7f, radius * .8f), new Vector2(.07f, .1f), 0f);
            var flm = flash.main; flm.startColor = new Color(1.4f, 1.3f, 1f, .8f);
        }

        // 火球：紅綠兩色往外鼓、變大、淡掉
        var ball = fx.Particles("Fireball", at, Quaternion.identity, flameAddMat, .3f);
        SetupBurst(ball, 14, new Vector2(1.5f, radius * 2f), new Vector2(.4f, .85f), new Vector2(.25f, .5f), -.15f);
        RandomColors(ball, palette);
        var bsh = ball.shape; bsh.shapeType = ParticleSystemShapeType.Sphere; bsh.radius = .25f;
        var bsz = ball.sizeOverLifetime; bsz.enabled = true;
        bsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .4f), new Keyframe(.25f, 1f), new Keyframe(1f, 1.4f)));
        var blim = ball.limitVelocityOverLifetime; blim.enabled = true; blim.limit = .5f; blim.dampen = .15f;

        // 火花：細長、往四面八方噴，帶一點重力
        var sparks = fx.Particles("Sparks", at, Quaternion.identity, addDotMat, .2f);
        SetupBurst(sparks, 35, new Vector2(5f, 13f), new Vector2(.05f, .11f), new Vector2(.25f, .55f), .8f);
        RandomColors(sparks, palette);
        var ssh = sparks.shape; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = .1f;
        Stretch(sparks, .05f, 1.6f);

        // 留下的紅綠餘燼：慢慢往上飄
        var ember = fx.Particles("Embers", at, Quaternion.identity, addDotMat, .3f);
        SetupBurst(ember, 24, new Vector2(.5f, 2f), new Vector2(.04f, .09f), new Vector2(.6f, 1.1f), -.15f);
        RandomColors(ember, palette);
        var esh = ember.shape; esh.shapeType = ParticleSystemShapeType.Sphere; esh.radius = radius * .5f;

        if (first) ShockwaveFx.Spawn(at, radius * 1.2f, .3f, .2f);
    }

    /// <summary>
    /// 大招的箭命中：黃紅色的粒子爆炸（帶一點點紫），跟其他技能一樣用發光粒子，不是手繪風。
    ///   白黃色的熱核一閃 → 黃、橘、紅的火焰粒子往外鼓、變大、轉暗紅淡掉 → 幾縷柔和的暗紅煙往上飄
    ///   + 細長的火花往外噴 + 慢慢往上飄的餘燼 + 空氣震波。粒子用真實時間播放：大招慢動作時爆炸照樣綻放
    /// </summary>
    public static void ToxicBlast(Vector3 at, float radius)
    {
        if (InkBlast(at, radius, 1f)) return;
        var fx = New("VFX_UltimateBlast", 2f);
        EnsureBlastMaterials();
        float k = Mathf.Max(.6f, radius / 2.2f);
        Color[] fire =
        {
            new Color(2.6f, 1.9f, .6f, 1f), new Color(2.6f, 1.25f, .3f, 1f), new Color(2.4f, .6f, .18f, 1f),
            new Color(2.2f, .35f, .12f, 1f), new Color(2.6f, 1.5f, .4f, 1f), new Color(2.3f, .8f, .2f, 1f),
            new Color(1.5f, .35f, 1.3f, 1f),   // 那一點點紫
        };

        // 1. 熱核：白黃色的一閃
        var flash = fx.Particles("Flash", at, Quaternion.identity, addDotMat, .2f);
        SetupBurst(flash, 1, Vector2.zero, new Vector2(2.4f * k, 2.8f * k), new Vector2(.08f, .12f), 0f);
        var flm = flash.main; flm.startColor = new Color(2.4f, 2.1f, 1.5f, .9f);

        // 2. 熱核火焰：亮白黃、很小、很快長大再變橘
        var core = fx.Particles("Core", at, Quaternion.identity, softAddMat, .2f);
        SetupBurst(core, 8, new Vector2(.3f, 1.8f * k), new Vector2(.6f * k, 1f * k), new Vector2(.15f, .28f), 0f);
        var cm = core.main; cm.startColor = new Color(2.8f, 2.4f, 1.6f, 1f);
        BlastFade(core, new Color(1f, .5f, .2f), .2f, 1.6f);
        var csh = core.shape; csh.shapeType = ParticleSystemShapeType.Sphere; csh.radius = .15f * k;

        // 3. 主火球：火焰粒子往外鼓、變大，顏色轉暗紅淡掉
        var ball = fx.Particles("Fireball", at, Quaternion.identity, flameAddMat, .3f);
        SetupBurst(ball, 26, new Vector2(1.6f * k, 5f * k), new Vector2(.6f * k, 1.2f * k), new Vector2(.35f, .7f), -.2f);
        RandomColors(ball, fire);
        BlastFade(ball, new Color(.7f, .18f, .1f), .35f, 1.7f);
        var bsh = ball.shape; bsh.shapeType = ParticleSystemShapeType.Sphere; bsh.radius = .3f * k;
        var blim = ball.limitVelocityOverLifetime; blim.enabled = true; blim.limit = .6f; blim.dampen = .16f;
        RandomRotation(ball);

        // 4. 柔和的暗紅煙：晚一點冒出來、往上飄、慢慢散掉（一般混合，讓爆炸有點重量）
        var smoke = fx.Particles("Smoke", at, Quaternion.identity, softSmokeMat, .3f);
        SetupBurst(smoke, 10, new Vector2(.6f * k, 2f * k), new Vector2(1f * k, 1.7f * k), new Vector2(.8f, 1.3f), -.15f);
        var sem = smoke.emission; sem.SetBursts(new[] { new ParticleSystem.Burst(.12f, 10) });
        RandomColors(smoke, new[] { new Color(.32f, .1f, .07f, .5f), new Color(.26f, .09f, .1f, .5f), new Color(.24f, .08f, .2f, .45f) });
        BlastFade(smoke, new Color(.5f, .45f, .45f), .2f, 1.8f);
        var ssh2 = smoke.shape; ssh2.shapeType = ParticleSystemShapeType.Sphere; ssh2.radius = .45f * k;
        var slim = smoke.limitVelocityOverLifetime; slim.enabled = true; slim.limit = .3f; slim.dampen = .12f;
        RandomRotation(smoke);

        // 5. 火花：細長、往外噴、帶一點重力
        var sparks = fx.Particles("Sparks", at, Quaternion.identity, addDotMat, .2f);
        SetupBurst(sparks, 45, new Vector2(7f * k, 16f * k), new Vector2(.05f, .11f), new Vector2(.22f, .5f), .8f);
        RandomColors(sparks, new[] { new Color(2.8f, 2.3f, 1.2f, 1f), new Color(2.8f, 1.4f, .4f, 1f), new Color(2.8f, .6f, .3f, 1f), new Color(2.8f, 2.6f, 2f, 1f), new Color(2.2f, .8f, 2f, 1f) });
        var spsh = sparks.shape; spsh.shapeType = ParticleSystemShapeType.Sphere; spsh.radius = .1f;
        Stretch(sparks, .05f, 2f);

        // 6. 餘燼：小亮點慢慢往上飄
        var ember = fx.Particles("Embers", at, Quaternion.identity, addDotMat, .3f);
        SetupBurst(ember, 26, new Vector2(.5f, 2.2f), new Vector2(.04f, .09f), new Vector2(.7f, 1.3f), -.15f);
        RandomColors(ember, fire);
        var esh = ember.shape; esh.shapeType = ParticleSystemShapeType.Sphere; esh.radius = radius * .5f;

        ShockwaveFx.Spawn(at, radius * 1.5f, .32f, .3f);
    }

    static Material softAddMat, softSmokeMat;

    static void EnsureBlastMaterials()
    {
        EnsureMaterials();
        if (softAddMat != null) return;
        var dot = BossRageEffect.SoftDot();
        softAddMat = Mat(dot, true, 3003);
        softSmokeMat = Mat(dot, false, 2999);
    }

    /// <summary>顏色：一出來是原色 → 慢慢變成 darkTo，fadeFrom 之後淡掉；大小從 0.5 長到 grow 倍</summary>
    static void BlastFade(ParticleSystem ps, Color darkTo, float fadeFrom, float grow)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, .15f), new GradientColorKey(darkTo, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeFrom), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .5f), new Keyframe(.25f, 1f), new Keyframe(1f, grow)));
    }

    static void RandomRotation(ParticleSystem ps)
    {
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
    }

    static float lastArrowBlast = -10f;
    static Vector3 lastArrowBlastAt;

    // ---------------- 粒子共用 ----------------

    ParticleSystem Particles(string name, Vector3 at, Quaternion rot, Material mat, float duration)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(at, rot);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        var em = ps.emission; em.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    static void SetupBurst(ParticleSystem ps, int count, Vector2 speed, Vector2 size, Vector2 life, float gravity)
    {
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.gravityModifier = gravity;
        main.maxParticles = count + 8;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ps.Play();
    }

    static void FadeOnly(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    /// <summary>火舌：一出來最亮，往上飄的時候變寬、淡掉（漸層散去）</summary>
    static void FlameFade(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.7f, .85f, 1f), .5f), new GradientColorKey(new Color(.4f, .55f, 1f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(.7f, .45f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .6f), new Keyframe(.3f, 1f), new Keyframe(1f, 1.3f)));
    }

    static void RandomColors(ParticleSystem ps, Color[] palette)
    {
        var g = new Gradient();
        int n = Mathf.Min(8, palette.Length);
        var keys = new GradientColorKey[n];
        for (int i = 0; i < n; i++) keys[i] = new GradientColorKey(palette[i], n > 1 ? i / (n - 1f) : 0f);
        g.mode = GradientMode.Fixed;
        g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
    }

    static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = velocityScale;
        r.lengthScale = lengthScale;
    }

    // ---------------- 地面裂痕 ----------------

    Mesh crackDark, crackGlow;
    Color[] crackDarkBase, crackGlowBase, crackDarkCols, crackGlowCols;
    float crackBorn = -1f;

    void Cracks(Vector3 center, float radius, Transform ignore)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var vg = new List<Vector3>();
        int branches = 10;
        for (int i = 0; i < branches; i++)
        {
            float ang = i * (360f / branches) + Random.Range(-14f, 14f);
            Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * Vector3.forward;
            CrackLine(center + dir * Random.Range(.15f, .4f), dir, radius * Random.Range(.55f, 1.1f), Random.Range(.16f, .22f), 6, ignore, v, uv, tri, vg, true);
        }
        // 中間的凹坑
        int c0 = v.Count;
        Vector3 cc = Ground(center, ignore);
        float cr = Mathf.Min(1.3f, radius * .45f);
        v.Add(cc); uv.Add(new Vector2(.5f, .5f)); vg.Add(cc);
        for (int i = 0; i <= 16; i++)
        {
            float a = i / 16f * Mathf.PI * 2f;
            Vector3 p = Ground(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * cr * Random.Range(.85f, 1.1f), ignore);
            v.Add(p); uv.Add(new Vector2(.5f, 0f)); vg.Add(p);
            if (i > 0) { tri.Add(c0); tri.Add(c0 + i); tri.Add(c0 + i + 1); }
        }
        var darkCols = new Color[v.Count]; var glowCols = new Color[v.Count];
        for (int i = 0; i < v.Count; i++)
        {
            bool crater = i >= c0;
            darkCols[i] = crater ? new Color(.05f, .045f, .04f, i == c0 ? .7f : 0f) : new Color(.04f, .035f, .03f, .92f);
            glowCols[i] = crater ? new Color(.4f, 1.1f, 2.6f, i == c0 ? .9f : 0f) : new Color(.45f, 1.3f, 3f, 1f);
        }
        crackDark = CrackMesh("CrackDark", v, uv, tri, crackDarkMat);
        crackGlow = CrackMesh("CrackGlow", vg, uv, tri, crackGlowMat);
        crackDarkBase = darkCols; crackGlowBase = glowCols;
        crackDarkCols = new Color[v.Count]; crackGlowCols = new Color[v.Count];
        crackBorn = Time.unscaledTime - born;
        Tint(crackDark, crackDarkBase, crackDarkCols, 1f);
        Tint(crackGlow, crackGlowBase, crackGlowCols, 1f);
    }

    /// <summary>一條鋸齒狀的裂縫：每段轉一點角度、越往外越細；先畫完整條主線，再畫中途長出來的分岔</summary>
    void CrackLine(Vector3 from, Vector3 dir, float len, float width, int segs, Transform ignore,
                   List<Vector3> v, List<Vector2> uv, List<int> tri, List<Vector3> vg, bool canBranch)
    {
        var branches = new List<(Vector3 p, Vector3 d, float w)>();
        Vector3 p = from;
        float step = len / segs;
        int start = v.Count;
        for (int s = 0; s <= segs; s++)
        {
            float k = s / (float)segs;
            float w = Mathf.Lerp(width, .015f, k);
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 l = Ground(p - side * w * .5f, ignore), r = Ground(p + side * w * .5f, ignore);
            v.Add(l); v.Add(r);
            vg.Add(Vector3.Lerp(l, r, .3f)); vg.Add(Vector3.Lerp(l, r, .7f));   // 發光的那層細一點，在裂縫中間
            uv.Add(new Vector2(k, 0f)); uv.Add(new Vector2(k, 1f));
            if (s > 0)
            {
                int q = start + s * 2;
                tri.Add(q - 2); tri.Add(q - 1); tri.Add(q);
                tri.Add(q - 1); tri.Add(q + 1); tri.Add(q);
            }
            if (canBranch && s > 1 && s < segs - 1 && Random.value < .3f)
                branches.Add((p, Quaternion.AngleAxis(Random.Range(25f, 50f) * (Random.value < .5f ? -1f : 1f), Vector3.up) * dir, w * .8f));
            if (s < segs)
            {
                dir = Quaternion.AngleAxis(Random.Range(-28f, 28f), Vector3.up) * dir;
                p += dir * step * Random.Range(.8f, 1.2f);
            }
        }
        foreach (var br in branches)
            CrackLine(br.p, br.d, len * Random.Range(.25f, .4f), br.w, 3, ignore, v, uv, tri, vg, false);
    }

    Mesh CrackMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> tri, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var m = new Mesh { name = "SkillBurst_" + name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return m;
    }

    static void Tint(Mesh m, Color[] baseCols, Color[] cols, float k)
    {
        for (int i = 0; i < cols.Length; i++) { var c = baseCols[i]; c.a *= k; cols[i] = c; }
        m.colors = cols;
    }

    /// <summary>地面上的點（往上浮一點避免跟地面打架）；玩家、敵人不算地面</summary>
    static Vector3 Ground(Vector3 p, Transform ignore)
    {
        var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; Vector3 point = p, normal = Vector3.up;
        foreach (var h in hits)
        {
            if (ignore != null && h.transform.IsChildOf(ignore)) continue;
            if (h.collider is CharacterController || h.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; }
        }
        return point + normal * .035f;
    }

    // ---------------- 材質與貼圖 ----------------

    static Material glowMat, coreMat, lineMat, cutMat, flameAddMat, flameAlphaMat, addDotMat, rockMat, crackDarkMat, crackGlowMat;
    static bool? cutSupported;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { glowMat = null; cutMat = null; cutSupported = null; softAddMat = null; quads.Clear(); }

    static void EnsureMaterials()
    {
        if (glowMat != null) return;
        var band = BandTexture(false);
        var line = BandTexture(true);
        glowMat = Mat(band, true, 3000);
        coreMat = Mat(band, false, 3001);
        lineMat = Mat(line, true, 3002);
        var flameTex = FlameTexture();
        flameAddMat = Mat(flameTex, true, 3004);
        flameAlphaMat = Mat(flameTex, false, 2998);
        addDotMat = Mat(BossRageEffect.SoftDot(), true, 3003);
        rockMat = Mat(Texture2D.whiteTexture, false, 2996);
        var crack = CrackTexture();
        crackDarkMat = Mat(crack, false, 2990);
        crackGlowMat = Mat(crack, true, 2991);
    }

    /// <summary>火舌：細長、上端尖、底部圓，有幾條縱向的深淺紋（粒子沿速度方向拉長，貼圖的 y 是火舌的長邊）</summary>
    static Texture2D FlameTexture()
    {
        const int W = 32, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BurstFlame" };
        var rng = new System.Random(11);
        float[] stripe = new float[W];
        for (int x = 0; x < W; x++) stripe[x] = .65f + .35f * (float)rng.NextDouble();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = y / (H - 1f), u = Mathf.Abs(x / (W - 1f) * 2f - 1f);
                float halfWidth = Mathf.Lerp(.15f, 1f, Mathf.Sin(Mathf.Clamp01(v * 1.15f) * Mathf.PI * .5f + .2f)) * (1f - Mathf.Pow(v, 4f) * .2f);
                float a = Mathf.Clamp01(1f - u / Mathf.Max(.05f, halfWidth));
                a = a * a * (3f - 2f * a);
                a *= Smooth01(v / .15f) * Smooth01((1f - v) / .5f) * stripe[x];
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }

    static Texture2D CrackTexture()
    {
        const int H = 32;
        var tex = new Texture2D(4, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BurstCrack" };
        for (int y = 0; y < H; y++)
        {
            float d = Mathf.Abs(y / (H - 1f) * 2f - 1f);
            float a = 1f - Smooth01((d - .45f) / .55f);
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }

    /// <summary>切開空氣的扭曲（AnimeSwordArc 同一個 shader）：要讀 URP 的 Opaque Texture，沒開就不做</summary>
    static bool CutSupported()
    {
        if (cutSupported == true && cutMat == null) cutSupported = null;
        if (cutSupported == null)
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var shader = Shader.Find("GeminiGrowUp/SlashDistortion");
            if (shader == null) shader = Resources.Load<Shader>("SlashDistortion");
            cutSupported = urp != null && urp.supportsCameraOpaqueTexture && shader != null && shader.isSupported;
            if (cutSupported.Value)
            {
                cutMat = new Material(shader) { name = "SkillBurst AirCut (runtime)" };
                cutMat.SetFloat("_Strength", .05f);
            }
        }
        return cutSupported.Value;
    }

    static Material Mat(Texture2D tex, bool additive, int queue)
    {
        var m = BossRageEffect.CreateParticleMaterial(tex, additive);
        m.SetColor("_BaseColor", Color.white);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        m.renderQueue = queue;
        return m;
    }

    /// <summary>光帶：橫跨方向中間亮、兩側柔和；細線：中間亮、很快淡掉</summary>
    static Texture2D BandTexture(bool line)
    {
        const int H = 64;
        var tex = new Texture2D(4, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = line ? "BurstLine" : "BurstBand" };
        for (int y = 0; y < H; y++)
        {
            float v = y / (H - 1f), d = Mathf.Abs(v * 2f - 1f);
            float a = line ? Mathf.Pow(1f - d, 1.6f) : Mathf.Clamp01(Mathf.Exp(-d * d * 4.5f) * 1.1f - .04f) * (1f - Smooth01((d - .85f) / .15f));
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }

    static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }
}

/// <summary>跳劈蓄力時刀身冒的藍光：沿著刀柄→刀尖一直冒小光點，加一條貼著刀身的光帶；時間到自己收掉</summary>
public sealed class BladeAura : MonoBehaviour
{
    PlayerWeaponPresenter weapon;
    ParticleSystem ps;
    float until, born;
    LineRenderer glow;

    public void Init(PlayerWeaponPresenter w, float seconds)
    {
        weapon = w;
        born = Time.unscaledTime;
        until = born + seconds;
        ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.playOnAwake = false; main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .35f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(.1f, .26f);
        main.maxParticles = 300;
        var em = ps.emission; em.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = BossRageEffect.CreateParticleMaterial(BossRageEffect.SoftDot(), true);
        ps.Play();

        var lgo = new GameObject("BladeGlow");
        lgo.transform.SetParent(transform, false);
        glow = lgo.AddComponent<LineRenderer>();
        glow.useWorldSpace = true;
        glow.positionCount = 2;
        glow.widthMultiplier = .22f;
        glow.numCapVertices = 4;
        glow.sharedMaterial = r.sharedMaterial;
        glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        bool alive = now < until && weapon != null && weapon.BladeTip != null && weapon.BladePivot != null;
        if (!alive)
        {
            if (glow != null) Destroy(glow.gameObject);
            glow = null;
            if (ps != null && ps.particleCount == 0) { Destroy(gameObject); return; }
            if (now > until + .6f) Destroy(gameObject);
            return;
        }
        Vector3 a = weapon.BladePivot.position, b = weapon.BladeTip.position;
        float k = Mathf.Clamp01((now - born) / .12f);
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < 6; i++)
        {
            ep.position = Vector3.Lerp(a, b, Random.Range(.15f, 1.05f)) + Random.insideUnitSphere * .05f;
            ep.velocity = Vector3.up * Random.Range(.3f, 1.2f) + Random.insideUnitSphere * .3f;
            ep.startColor = Random.value < .3f ? new Color(1.4f, 1.9f, 2.6f, 1f) : new Color(.3f, .8f, 2.8f, 1f);
            ps.Emit(ep, 1);
        }
        glow.SetPosition(0, Vector3.Lerp(a, b, .1f));
        glow.SetPosition(1, b + (b - a).normalized * .1f);
        var c = new Color(.4f, 1f, 3f, .85f * k);
        glow.startColor = c; glow.endColor = c;
    }
}
