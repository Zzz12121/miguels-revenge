using UnityEngine;

/// <summary>
/// 仙力模式（SpiritPower）開著時，左上角血條右邊的龍頭圓章（Resources/UI/Spirit_Dragon，Art/MainMenu/make_spirit_icon.py 產生）。
/// 跟血條一起出現、一起藏（VitalsHud.Showing：選單開著、過場演出時不畫），血條變長時跟著往右挪。
/// 剛打開時從小彈出來、往外擴一圈金光，之後外圈的金光慢慢呼吸；關掉就不畫。
/// 不用在場景裡放東西：遊戲開始自動建立，換場景不會消失。
/// </summary>
public sealed class SpiritPowerHud : MonoBehaviour
{
    // 上下剛好跨過血條、精力條、技能條（y 18 ~ 60），不碰到下面那排招式的圓（y = 62 起）
    const float R = 21f, CenterY = 38f, Gap = 12f, PopTime = 0.35f;
    static readonly Color Gold = new Color(1f, 0.84f, 0.48f);

    static SpiritPowerHud instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null || Application.isBatchMode) return;
        var go = new GameObject("SpiritPowerHud");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SpiritPowerHud>();
    }

    Texture2D icon, glow;
    bool shown;
    float shownAt;

    void Start()
    {
        icon = Resources.Load<Texture2D>("UI/Spirit_Dragon");
        glow = MakeGlow();
    }

    void OnDestroy() { if (glow != null) Destroy(glow); }

    void OnGUI()
    {
        if (GameUI.OverlayOpen) return;
        if (!SpiritPower.On) { shown = false; return; }
        if (icon == null || !VitalsHud.Showing || Event.current.type != EventType.Repaint) return;
        float t = Time.unscaledTime;
        if (!shown) { shown = true; shownAt = t; }

        float since = t - shownAt, u = Mathf.Clamp01(since / PopTime);
        // 彈出來：先超過一點再縮回原本的大小
        float size = R * (1f + 2.2f * Mathf.Pow(u - 1f, 3f) + 1.2f * Mathf.Pow(u - 1f, 2f));
        var center = new Vector2(VitalsHud.BarsRight + Gap + R, CenterY);
        Color old = GUI.color;
        using (GameUI.Hud())
        {
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 1.8f);
            Draw(glow, center, size * 1.35f, new Color(Gold.r, Gold.g, Gold.b, 0.22f + 0.2f * breathe));
            float ring = Mathf.Clamp01(since / 0.7f);
            if (ring < 1f) Draw(glow, center, R * (1.35f + ring * 0.9f), new Color(Gold.r, Gold.g, Gold.b, 0.8f * (1f - ring)));
            Draw(icon, center, size, Color.white);
        }
        GUI.color = old;
    }

    static void Draw(Texture2D tex, Vector2 c, float r, Color color)
    {
        if (tex == null || r <= 0f) return;
        GUI.color = color;
        GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), tex, ScaleMode.StretchToFill, true);
    }

    /// <summary>一圈柔邊的光：最亮的地方在圓章的邊上（半徑的 1 / 1.35），往外淡掉</summary>
    static Texture2D MakeGlow()
    {
        const int n = 96;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - 47.5f) * (x - 47.5f) + (y - 47.5f) * (y - 47.5f)) / 48f, edge = 1f / 1.35f;
                float a = d < edge ? Mathf.Clamp01(1f - (edge - d) * 8f) : Mathf.Pow(Mathf.Clamp01((1f - d) / (1f - edge)), 2f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
