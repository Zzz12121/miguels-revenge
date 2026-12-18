using UnityEngine;

/// <summary>
/// 敵人 / Boss 的血條、蓄力條共用的樣子：跟玩家的血條（VitalsHud）同一套——頭尾斜切的平行四邊形、咖啡色外框、暗朱紅的血，
/// 剛失去的那段是偏亮的暗紅。名字用選單的標楷體。
/// 在 OnGUI 裡呼叫，座標是螢幕像素（不要放在 GameUI.Hud() 裡）；暫停 / 設定開著時由呼叫的人自己不畫（GameUI.OverlayOpen）。
/// </summary>
public static class EnemyBar
{
    static readonly Color Frame = new Color(0.45f, 0.29f, 0.16f, 0.95f);
    static readonly Color FrameInner = new Color(0.2f, 0.12f, 0.07f, 0.95f);
    static readonly Color Empty = new Color(0.16f, 0.05f, 0.05f, 0.95f);
    static readonly Color Trail = new Color(0.62f, 0.34f, 0.22f, 0.9f);
    static readonly Color Blood = new Color(0.6f, 0.13f, 0.11f);
    static readonly Color NameColor = new Color(1f, 0.94f, 0.82f);

    static Material mat;
    static GUIStyle nameStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => nameStyle = null;

    /// <summary>跟著螢幕高度放大多少（900p = 1）</summary>
    public static float Scale => Mathf.Clamp(Screen.height / 900f, 0.8f, 4f);

    /// <param name="value">現在剩多少 0 ~ 1</param>
    /// <param name="trail">剛失去的那段的右端 0 ~ 1（沒有就給跟 value 一樣）</param>
    /// <param name="fill">不給 = 血的暗朱紅</param>
    public static void Draw(Rect r, float value, float trail, float alpha = 1f, Color? fill = null)
    {
        if (Event.current.type != EventType.Repaint || alpha <= 0f) return;
        if (mat == null)
        {
            mat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }
        value = Mathf.Clamp01(value);
        trail = Mathf.Clamp(trail, value, 1f);
        float edge = Mathf.Clamp(r.height * 0.22f, 1.2f, 4f);
        Color main = fill ?? Blood;
        Color low = new Color(main.r * 0.58f, main.g * 0.58f, main.b * 0.62f);

        mat.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);   // 跟 GUI 一樣：左上角是原點、y 往下
        GL.Begin(GL.TRIANGLES);
        Para(r, 0f, 1f, edge, Frame, Frame, alpha);
        Para(r, 0f, 1f, edge * 0.5f, FrameInner, FrameInner, alpha);
        Para(r, 0f, 1f, 0f, Empty, Empty, alpha);
        if (trail > value + 0.001f) Para(r, value, trail, 0f, Trail, Trail * new Color(0.75f, 0.75f, 0.75f, 1f), alpha);
        if (value > 0.001f)
        {
            Para(r, 0f, value, 0f, main, low, alpha);
            // 上緣一道淡淡的反光、右端一條亮線（跟玩家血條的液面一樣）
            Para(new Rect(r.x + Slant(r) * 0.72f, r.y, r.width, r.height * 0.28f), 0f, value, 0f, new Color(1f, 0.9f, 0.75f, 0.16f), new Color(1f, 0.9f, 0.75f, 0.04f), alpha);
            float tip = Mathf.Min(value, 1.5f / Mathf.Max(1f, r.width));
            if (value < 0.999f) Para(r, value - tip, value, 0f, new Color(1f, 0.72f, 0.6f, 0.55f), new Color(1f, 0.72f, 0.6f, 0.3f), alpha);
        }
        // 長的條子：四分之一、一半、四分之三淡淡的刻線
        if (r.width > 200f)
            for (int i = 1; i < 4; i++)
                Para(r, i / 4f, i / 4f + 1f / r.width, 0f, new Color(0.12f, 0.04f, 0.03f, 0.6f), new Color(0.12f, 0.04f, 0.03f, 0.6f), alpha);
        GL.End();
        GL.PopMatrix();
    }

    /// <summary>血條上的名字：標楷體、米白色的字加陰影</summary>
    public static void Name(Rect r, string text, int fontSize, TextAnchor anchor = TextAnchor.LowerLeft, float alpha = 1f, Color? color = null)
    {
        if (alpha <= 0f || string.IsNullOrEmpty(text)) return;
        nameStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };
        nameStyle.font = MenuSkin.Font;
        nameStyle.fontSize = fontSize;
        nameStyle.alignment = anchor;
        nameStyle.normal.textColor = Color.white;
        Color c = color ?? NameColor;
        GameUI.Shadowed(r, text, nameStyle, new Color(c.r, c.g, c.b, c.a * alpha));
    }

    static float Slant(Rect r) => r.height * 0.45f;

    /// <summary>平行四邊形的一段（a ~ b，0 ~ 1），往外擴 grow；上下兩種顏色漸層</summary>
    static void Para(Rect r, float a, float b, float grow, Color top, Color bottom, float alpha)
    {
        const float k = 0.45f;   // 斜邊：每往上 1 px 往右幾 px
        float g = grow, x0 = r.x + r.width * a, x1 = r.x + r.width * b;
        top.a *= alpha; bottom.a *= alpha;
        Vector2 tl = new Vector2(x0 + k * (r.height + g) - g, r.y - g), tr = new Vector2(x1 + k * (r.height + g) + g, r.y - g);
        Vector2 br = new Vector2(x1 - k * g + g, r.yMax + g), bl = new Vector2(x0 - k * g - g, r.yMax + g);
        GL.Color(top); GL.Vertex3(tl.x, tl.y, 0f); GL.Vertex3(tr.x, tr.y, 0f); GL.Color(bottom); GL.Vertex3(br.x, br.y, 0f);
        GL.Color(top); GL.Vertex3(tl.x, tl.y, 0f); GL.Color(bottom); GL.Vertex3(br.x, br.y, 0f); GL.Vertex3(bl.x, bl.y, 0f);
    }
}
