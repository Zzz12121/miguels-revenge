using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第一次看片尾名單（CentipedeCredits）：名單捲到一半，名單紙從右下角燒起來。
/// 焦痕先出現，接著一圈發亮的火線往外吃，燒過的地方變成焦黑；火線上飄出火星、後面飄起紙灰，最後整張紙燒成黑色。
/// 用一張低解析度的遮罩（距離起火點 + 雜訊）每幀重畫，蓋在名單上面；跟著名單的黑底一起淡出。
/// </summary>
public sealed class CreditsBurn
{
    const int W = 240, H = 135;
    const float Seconds = 4.6f;          // 從起火到整張燒完
    const float From = -.09f, To = 1.1f; // 燒的進度（遮罩值小於進度 = 燒掉了）

    readonly float[] field = new float[W * H];
    readonly Color32[] pixels = new Color32[W * H];
    readonly Texture2D mask;
    float t;

    struct Bit { public Vector2 pos, vel; public float age, life, size; public bool ash; }
    readonly List<Bit> bits = new List<Bit>();

    static Texture2D dot;

    public bool Done => t >= Seconds + .6f;
    float Progress => From + (To - From) * Mathf.Pow(Mathf.Clamp01(t / Seconds), 1.55f);

    public CreditsBurn()
    {
        mask = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        // 起火點：右下角；另一個小火點在左邊偏上，晚一點燒到
        Vector2 a = new Vector2(.82f, .8f), b = new Vector2(.12f, .35f);
        float sx = Random.Range(0f, 100f), sy = Random.Range(0f, 100f);
        float min = float.MaxValue, max = float.MinValue;
        for (int j = 0; j < H; j++)
        for (int i = 0; i < W; i++)
        {
            // GUI 座標：y 往下（貼圖的第 0 列在最下面，寫進去時翻過來）
            var p = new Vector2(i / (W - 1f), j / (H - 1f));
            var q = new Vector2(p.x * 16f / 9f, p.y);
            float da = Vector2.Distance(q, new Vector2(a.x * 16f / 9f, a.y));
            float db = Vector2.Distance(q, new Vector2(b.x * 16f / 9f, b.y)) + .55f;
            float n = Mathf.PerlinNoise(sx + p.x * 4.5f, sy + p.y * 2.6f) * .65f
                    + Mathf.PerlinNoise(sx + 40f + p.x * 13f, sy + 40f + p.y * 7.5f) * .35f;
            float v = Mathf.Min(da, db) * .7f + n * .5f;
            field[(H - 1 - j) * W + i] = v;
            min = Mathf.Min(min, v); max = Mathf.Max(max, v);
        }
        for (int k = 0; k < field.Length; k++) field[k] = (field[k] - min) / Mathf.Max(.0001f, max - min);
        Paint();
    }

    public void Release()
    {
        if (mask != null) Object.Destroy(mask);
    }

    public void Tick(float dt)
    {
        t += dt;
        Paint();
        float p = Progress, sh = Screen.height;
        // 火線上冒出火星、燒過的地方飄紙灰
        if (p < 1.02f)
        {
            int sparks = Mathf.RoundToInt(dt * 90f), tries = 0;
            for (int made = 0; made < sparks && tries < 400; tries++)
            {
                int i = Random.Range(0, W), j = Random.Range(0, H);
                float e = field[j * W + i] - p;
                if (e < -.03f || e > .015f) continue;
                made++;
                bool ash = e < -.008f && Random.value < .45f;
                var pos = new Vector2(i / (W - 1f) * Screen.width, (1f - j / (H - 1f)) * sh);
                bits.Add(new Bit
                {
                    pos = pos,
                    vel = new Vector2(Random.Range(-25f, 25f), -Random.Range(ash ? 30f : 60f, ash ? 80f : 170f)) * (sh / 900f),
                    life = Random.Range(ash ? 1.4f : .6f, ash ? 2.6f : 1.5f),
                    size = Random.Range(ash ? 3f : 1.6f, ash ? 7f : 4f) * (sh / 900f),
                    ash = ash,
                });
            }
        }
        for (int k = bits.Count - 1; k >= 0; k--)
        {
            var b = bits[k];
            b.age += dt;
            if (b.age >= b.life) { bits.RemoveAt(k); continue; }
            b.pos += b.vel * dt;
            b.vel.x += Mathf.Sin((b.age + k) * 3.1f) * 30f * dt;   // 被熱氣吹得左右飄
            if (!b.ash) b.vel.y *= 1f - .6f * dt;
            bits[k] = b;
        }
    }

    void Paint()
    {
        float p = Progress, time = Time.unscaledTime;
        for (int j = 0; j < H; j++)
        for (int i = 0; i < W; i++)
        {
            int k = j * W + i;
            float e = field[k] - p;
            Color32 c;
            if (e < -.045f) c = new Color32(6, 4, 3, 255);                              // 燒完：焦黑
            else if (e < 0f)                                                             // 剛燒過：還有暗紅的餘燼
            {
                float glow = (e + .045f) / .045f * (.55f + .45f * Mathf.PerlinNoise(i * .3f, time * 3f + j * .3f));
                c = Color32.Lerp(new Color32(6, 4, 3, 255), new Color32(150, 38, 10, 255), glow);
            }
            else if (e < .016f)                                                          // 火線：發亮的橘黃
            {
                float f = .75f + .25f * Mathf.PerlinNoise(i * .25f + time * 5f, j * .25f);
                c = Color32.Lerp(new Color32(255, 214, 120, 255), new Color32(235, 92, 22, 255), e / .016f);
                c.r = (byte)(c.r * f); c.g = (byte)(c.g * f); c.b = (byte)(c.b * f);
            }
            else if (e < .075f)                                                          // 焦痕：咖啡色、往外變淡
            {
                float a = 1f - (e - .016f) / .059f;
                c = new Color32(62, 30, 10, (byte)(235 * a * a));
            }
            else c = new Color32(0, 0, 0, 0);
            pixels[k] = c;
        }
        mask.SetPixels32(pixels);
        mask.Apply(false);
    }

    /// <summary>在名單上面畫（alpha = 名單黑底的不透明度）</summary>
    public void Draw(float alpha)
    {
        if (alpha <= 0f) return;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), mask, ScaleMode.StretchToFill, true);
        if (dot == null)
        {
            dot = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            dot.SetPixel(0, 0, Color.white);
            dot.Apply();
        }
        foreach (var b in bits)
        {
            float k = b.age / b.life;
            GUI.color = b.ash
                ? new Color(.16f, .13f, .11f, alpha * .85f * (1f - k))
                : new Color(1f, Mathf.Lerp(.82f, .3f, k), Mathf.Lerp(.4f, .08f, k), alpha * (1f - k * k));
            float s = b.size * (b.ash ? 1f : 1f - .5f * k);
            GUI.DrawTexture(new Rect(b.pos.x - s * .5f, b.pos.y - s * .5f, s, s), dot);
        }
        GUI.color = Color.white;
    }
}
