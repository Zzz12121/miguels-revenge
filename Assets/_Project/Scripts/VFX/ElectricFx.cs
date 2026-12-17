using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 閃電的序列圖動畫（素材：Electricity Effects FX Electric，只拿用得到的四張放在 Resources/VFX/Electric）：
///   Streak = ElectricityFX26（橫的一道電流，順著槍桿）、Branch = ElectricityFX10（分岔的閃電）、
///   Bolt = ElectricityFX9（直的落雷）、Burst = ElectricityFX14（一團電球炸開）。
/// 每一張都是 256×256 一格的序列圖（Sprite 切好了），這裡自己一格一格播（不用套件的 Animator），播完就刪掉。
/// 一直轉向鏡頭；給 along 的話，圖的橫向會順著那個方向（例如槍桿），只轉不歪。
/// </summary>
public sealed class ElectricFx : MonoBehaviour
{
    public const string Streak = "ElectricityFX26", Branch = "ElectricityFX10", Bolt = "ElectricityFX9", Burst = "ElectricityFX14";

    static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();
    static Material additive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => cache.Clear();

    Sprite[] frames;
    SpriteRenderer sr;
    float fps, age, size;
    Transform follow;
    Vector3 offset, along;
    System.Func<Vector3> alongGetter;

    /// <summary>
    /// 在 position 播一次。size = 一格在畫面上多寬 (m)；follow 不是 null 就一直跟著它（offset 是世界座標的偏移）；
    /// along = 圖的橫向要順著的方向（零向量 = 照原本的方向轉向鏡頭）
    /// </summary>
    public static ElectricFx Play(string sheet, Vector3 position, float size, Color tint, float fps = 30f,
                                  Transform follow = null, Vector3 along = default)
    {
        // 墨風格（目前只有玩家的長槍會用到電）：改成焦墨＋霜白火星
        var ink = PlayerInkSpatter.Hero();
        if (ink)
        {
            Vector3 dir = along.sqrMagnitude > .0001f ? along.normalized : Vector3.up;
            if (sheet == Streak) ink.Streak(position - dir * size * .3f, position + dir * size * .3f, Vector3.up, .45f);
            else if (sheet == Bolt) { ink.Streak(position + Vector3.up * size * .5f, position - Vector3.up * size * .5f, Vector3.right, .8f); ink.Burst(position - Vector3.up * size * .45f, .7f); }
            else if (sheet == Burst) ink.Burst(position, Mathf.Clamp(size * .35f, .35f, 1.2f));
            else ink.Puff(position, .4f);
            return null;
        }
        var frames = Frames(sheet);
        if (frames == null || frames.Length == 0) return null;
        var go = new GameObject("VFX_Electric_" + sheet);
        go.transform.position = position;
        var fx = go.AddComponent<ElectricFx>();
        fx.frames = frames;
        fx.fps = fps;
        fx.size = size;
        fx.follow = follow;
        fx.offset = follow != null ? position - follow.position : Vector3.zero;
        fx.along = along;
        fx.sr = go.AddComponent<SpriteRenderer>();
        fx.sr.sprite = frames[0];
        fx.sr.color = tint;
        fx.sr.sharedMaterial = Additive();   // 電光圖本身是透明底的藍白光
        fx.sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fx.sr.receiveShadows = false;
        fx.sr.sortingOrder = 30;
        fx.Face();
        return fx;
    }

    /// <summary>順著的方向每一幀重新算（例如一直在轉的槍）</summary>
    public ElectricFx AlongWith(System.Func<Vector3> getter) { alongGetter = getter; Face(); return this; }

    static Sprite[] Frames(string sheet)
    {
        if (cache.TryGetValue(sheet, out var f)) return f;
        var all = Resources.LoadAll<Sprite>("VFX/Electric/" + sheet);
        // 照名字後面的編號排（ElectricityFX26_0、_1 …）
        System.Array.Sort(all, (a, b) => Index(a.name).CompareTo(Index(b.name)));
        cache[sheet] = all;
        return all;
    }

    static int Index(string name)
    {
        int k = name.LastIndexOf('_');
        return k >= 0 && int.TryParse(name.Substring(k + 1), out int i) ? i : 0;
    }

    /// <summary>
    /// Sprites/Default（內建，一定會被打包）：SpriteRenderer 的圖會綁到它的 _MainTex。
    /// URP 的粒子 shader 讀的是 _BaseMap，拿來畫 Sprite 會變成白色方塊，所以不用
    /// </summary>
    static Material Additive()
    {
        if (additive != null) return additive;
        additive = new Material(Shader.Find("Sprites/Default")) { name = "VFX_Electric" };
        return additive;
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        int i = Mathf.FloorToInt(age * fps);
        if (i >= frames.Length) { Destroy(gameObject); return; }
        sr.sprite = frames[i];
        if (follow != null) transform.position = follow.position + offset;
        Face();
    }

    void Face()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 f = transform.position - cam.transform.position;
        if (f.sqrMagnitude < 1e-6f) return;
        f.Normalize();
        Vector3 dir = alongGetter != null ? alongGetter() : along;
        Vector3 up = cam.transform.up;
        if (dir.sqrMagnitude > 1e-6f)
        {
            // 圖的橫向（right）= 順著的方向投影到跟視線垂直的平面
            Vector3 r = Vector3.ProjectOnPlane(dir, f);
            if (r.sqrMagnitude > 1e-6f) up = Vector3.Cross(f, r.normalized);
        }
        transform.rotation = Quaternion.LookRotation(f, up);
        float unitsPerFrame = frames[0].rect.width / frames[0].pixelsPerUnit;   // 一格在 scale 1 時多寬
        transform.localScale = Vector3.one * (size / Mathf.Max(1e-4f, unitsPerFrame));
    }
}
