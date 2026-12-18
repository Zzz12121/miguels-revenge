using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 共用的 OnGUI 外觀：顏色、字型大小、面板、按鍵框。所有關卡 UI（互動提示、對話框、選單、HUD）都用這裡的樣式，
/// 看起來才會一致。只能在 OnGUI 裡呼叫（GUIStyle 需要 GUI.skin）。
/// </summary>
public static class GameUI
{
    public static readonly Color Accent = new Color(1f, 0.8f, 0.4f);        // 金色：標題、框線
    public static readonly Color PanelColor = new Color(0.04f, 0.035f, 0.03f, 0.82f);
    public static readonly Color TextColor = new Color(0.96f, 0.94f, 0.9f);
    public static readonly Color MutedColor = new Color(0.75f, 0.72f, 0.66f);
    public static readonly Color Good = new Color(0.55f, 1f, 0.6f);
    public static readonly Color Bad = new Color(1f, 0.5f, 0.45f);
    public static readonly Color Danger = new Color(1f, 0.25f, 0.2f);

    static GUIStyle title, body, small, keyCap, button, rightSmall, center;

    /// <summary>
    /// 專案關掉了「進入 Play 時重新載入腳本」（Enter Play Mode Options），static 變數會留到下一次 Play。
    /// 上一次 Play 建立的 GUIStyle 指向已經不存在的字型 / 按鈕圖，第二次 Play 開始文字和按鈕就會變成看不見（只剩黑底）。
    /// 每次進 Play 都清掉，讓它們重新建立。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        title = body = small = keyCap = button = rightSmall = center = null;
    }

    /// <summary>大標題（選單標題）</summary>
    public static GUIStyle Title => title ?? (title = new GUIStyle(GUI.skin.label)
        { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } });
    /// <summary>內文（對話、提示）</summary>
    public static GUIStyle Body => body ?? (body = new GUIStyle(GUI.skin.label)
        { fontSize = 20, wordWrap = true, alignment = TextAnchor.UpperLeft, normal = { textColor = Color.white } });
    /// <summary>小字（HUD、說明）</summary>
    public static GUIStyle Small => small ?? (small = new GUIStyle(GUI.skin.label)
        { fontSize = 16, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } });
    public static GUIStyle SmallRight => rightSmall ?? (rightSmall = new GUIStyle(Small) { alignment = TextAnchor.MiddleRight });
    public static GUIStyle Center => center ?? (center = new GUIStyle(GUI.skin.label)
        { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } });
    /// <summary>按鍵框裡的字（F、Q…）</summary>
    public static GUIStyle KeyCap => keyCap ?? (keyCap = new GUIStyle(GUI.skin.label)
        { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.black } });
    /// <summary>選項按鈕</summary>
    public static GUIStyle Button => button ?? (button = new GUIStyle(GUI.skin.button)
        { fontSize = 18, alignment = TextAnchor.MiddleLeft, wordWrap = true, padding = new RectOffset(14, 10, 6, 6) });

    /// <summary>深色半透明面板，上緣一條金線</summary>
    public static void Panel(Rect r, Color? line = null)
    {
        var prev = GUI.color;
        GUI.color = PanelColor;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = line ?? Accent;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    // ---------------------------------------------------------------- 破紙（遊戲裡跳出來的提示）

    static GUIStyle paperBox;
    static bool paperActive;
    /// <summary>破紙上的字：原本的亮色字（TextColor、Accent…）乘上這個顏色就變成墨色（GUI.contentColor）</summary>
    public static readonly Color PaperTint = new Color(0.19f, 0.12f, 0.075f);
    /// <summary>現在是不是畫在破紙上（PaperPanel 的範圍裡）：Shadowed 不畫黑影、Key 多一圈墨框</summary>
    public static bool OnPaperNow => paperActive;

    /// <summary>
    /// 一塊破布（跟選單、拿到物品的提示同一套 MenuSkin 的布：九宮格，毛邊不拉長）。
    /// 框比較矮時整塊縮小畫，毛邊才不會比框還粗。chosen = 染成朱紅的布（完成、重要）。
    /// 選單的圖載不到時退回原本的深色面板，回傳 false。
    /// </summary>
    public static bool Paper(Rect r, bool chosen = false, float alpha = 1f)
    {
        var cloth = MenuSkin.Cloth;
        if (cloth == null) { Panel(r); return false; }
        paperBox ??= new GUIStyle { border = new RectOffset(56, 56, 40, 40) };
        paperBox.normal.background = cloth.texture;
        float k = Mathf.Clamp(r.height / 120f, 0.35f, 1f);
        var matrix = GUI.matrix;
        var prev = GUI.color;
        GUIUtility.ScaleAroundPivot(new Vector2(k, k), r.position);
        // 布的毛邊是透明的：往外多畫一圈，字才不會壓在毛邊上
        var big = new Rect(r.x - 20f, r.y - 16f, r.width / k + 40f, r.height / k + 32f);
        GUI.color = new Color(0f, 0f, 0f, 0.28f * alpha);
        GUI.Box(new Rect(big.x + 4f, big.y + 5f, big.width, big.height), GUIContent.none, paperBox);
        var tint = chosen ? MenuSkin.ClothChosen : MenuSkin.ClothNormal;
        GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * alpha);
        GUI.Box(big, GUIContent.none, paperBox);
        GUI.matrix = matrix;
        GUI.color = prev;
        return true;
    }

    /// <summary>畫面中間一行提示（沒有用 InteractPrompt 的舊提示）：破紙條＋墨色的字；圖載不到時是原本的白字加陰影</summary>
    public static void PaperLine(float y, string text, Color color, int fontSize = 22)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = fontSize, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        float lineH = Mathf.Max(40f, fontSize * 1.6f);
        var line = new Rect(0f, y, Screen.width, lineH);
        if (MenuSkin.Cloth == null) { Shadowed(line, text, style, color); return; }
        if (MenuSkin.Font != null) style.font = MenuSkin.Font;
        float w = style.CalcSize(new GUIContent(text)).x;
        Paper(new Rect((Screen.width - w) * 0.5f - lineH * 0.75f, y - 4f, w + lineH * 1.5f, lineH + 8f));
        var prev = GUI.color;
        GUI.color = color.r + color.g + color.b > 2.7f ? Ink : OnPaper(color);   // 白字 → 墨色，有顏色的 → 同色系的深色
        GUI.Label(line, text, style);
        GUI.color = prev;
    }

    /// <summary>
    /// 原本畫深色面板、上面寫亮色字的提示框，換成破紙＋墨色的標楷體：把 GameUI.Panel(r) 換成
    /// <c>using var paper = GameUI.PaperPanel(r);</c>，後面寫字的程式不用改——
    /// 範圍裡的字會乘上 PaperTint（GUI.contentColor）變成墨色、字型換成選單的標楷體，離開範圍時還原。
    /// </summary>
    public static PaperScope PaperPanel(Rect r, bool chosen = false, float alpha = 1f) => new PaperScope(r, chosen, alpha);

    public readonly struct PaperScope : System.IDisposable
    {
        readonly bool active, wasActive;
        readonly Color content;
        readonly Font font;

        public PaperScope(Rect r, bool chosen, float alpha)
        {
            active = Paper(r, chosen, alpha);
            wasActive = paperActive;
            content = GUI.contentColor;
            font = GUI.skin.font;
            if (!active) return;
            GUI.contentColor = PaperTint;
            if (MenuSkin.Font != null) GUI.skin.font = MenuSkin.Font;
            paperActive = true;
        }

        public void Dispose()
        {
            if (!active) return;
            GUI.contentColor = content;
            GUI.skin.font = font;
            paperActive = wasActive;
        }
    }

    // ---------------------------------------------------------------- 卷軸（對話框）

    /// <summary>卷軸紙上的字：深墨色（紙是淺色的牛皮紙，白字看不清楚）</summary>
    public static readonly Color Ink = new Color(0.17f, 0.11f, 0.065f);
    public static readonly Color InkMuted = new Color(0.42f, 0.31f, 0.2f);
    /// <summary>朱紅：卷軸上預設的名字顏色、滑鼠移到選項上的框線</summary>
    public static readonly Color Cinnabar = new Color(0.6f, 0.14f, 0.08f);
    public static readonly Color InkGood = new Color(0.13f, 0.36f, 0.13f);
    public static readonly Color InkBad = new Color(0.62f, 0.15f, 0.09f);

    /// <summary>把亮色（例如名字的顏色）換成在牛皮紙上看得清楚的深色：色相不變，飽和度提高、明度壓低</summary>
    public static Color OnPaper(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        var o = Color.HSVToRGB(h, Mathf.Max(s, 0.7f), 0.36f);
        o.a = c.a;
        return o;
    }

    static Texture2D scrollPaper, scrollBrocade, scrollRod, scrollKnob, scrollShade, scrollShadeV;

    /// <summary>
    /// 對話框的背景：一幅卷軸的上半截，下半截在畫面外（紙一直延伸到畫面最下面）。
    /// 最上面一根橫的木軸、兩端圓圓的軸頭，下面一條素面的裱布（天）夾兩道金線，紙的左右兩邊也是窄窄的裱布；
    /// 紙是素面的舊牛皮紙（像古畫的底：黃褐色、深淺不太均勻、細細的纖維，沒有任何圖案），
    /// 邊緣微微發暗。紙是淺色的，上面的字要用 Ink / Cinnabar / OnPaper 這些深色。
    /// r = 原本對話框的範圍（字照原本的位置排）。
    /// </summary>
    public static void ScrollPanel(Rect r)
    {
        EnsureScrollTextures();
        var prev = GUI.color;
        const float side = 9f, band = 13f, rodH = 13f, knob = 21f;
        float bottom = Screen.height + 2f;
        var paper = new Rect(r.x, r.y, r.width, bottom - r.y);

        // 左右的裱布
        GUI.color = Color.white;
        foreach (float x in new[] { paper.x - side, paper.xMax })
            GUI.DrawTextureWithTexCoords(new Rect(x, paper.y, side, paper.height), scrollBrocade, new Rect(0f, 0f, side / 32f, paper.height / 32f));
        // 紙：素面的舊牛皮紙（撐滿、裁掉多的部分）
        GUI.DrawTexture(paper, scrollPaper, ScaleMode.ScaleAndCrop);
        // 紙的左右邊緣、上緣暗一點（年代久的紙邊、微微捲起來的弧度、裱布的陰影）
        GUI.color = new Color(0.28f, 0.16f, 0.06f, 0.4f);
        GUI.DrawTexture(new Rect(paper.x, paper.y, 34f, paper.height), scrollShade);
        GUI.DrawTextureWithTexCoords(new Rect(paper.xMax - 34f, paper.y, 34f, paper.height), scrollShade, new Rect(1f, 0f, -1f, 1f));
        GUI.color = new Color(0.28f, 0.16f, 0.06f, 0.35f);
        GUI.DrawTexture(new Rect(paper.x, paper.y, paper.width, 16f), scrollShadeV);
        // 金色的細線：紙和裱布的交界
        GUI.color = new Color(Accent.r, Accent.g, Accent.b, 0.55f);
        GUI.DrawTexture(new Rect(paper.x - 1f, paper.y, 1f, paper.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(paper.xMax, paper.y, 1f, paper.height), Texture2D.whiteTexture);

        // 上面的裱布（天）：素面 + 上下兩道金線
        var top = new Rect(r.x - side, r.y - band, r.width + side * 2f, band);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(top, scrollBrocade, new Rect(0f, 0f, top.width / 32f, top.height / 32f));
        GUI.color = new Color(Accent.r, Accent.g, Accent.b, 0.85f);
        GUI.DrawTexture(new Rect(top.x, top.yMax - 1.5f, top.width, 1.5f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(top.x, top.y + 2f, top.width, 1f), Texture2D.whiteTexture);

        // 木軸：比紙寬一點、圓柱的明暗；兩端的軸頭
        var rod = new Rect(top.x - 12f, top.y - rodH + 4f, top.width + 24f, rodH);
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(rod.x + 2f, rod.y + 3f, rod.width, rod.height), scrollRod); // 影子
        GUI.color = Color.white;
        GUI.DrawTexture(rod, scrollRod);
        foreach (float x in new[] { rod.x - knob * 0.6f, rod.xMax - knob * 0.4f })
            GUI.DrawTexture(new Rect(x, rod.center.y - knob * 0.5f, knob, knob), scrollKnob);
        GUI.color = prev;
    }

    /// <summary>卷軸的貼圖（對話框用的那一套），uGUI 的漁村風格選單也用（UIKit.Washi）</summary>
    public static Texture2D KraftPaper { get { EnsureScrollTextures(); return scrollPaper; } }
    public static Texture2D ScrollSilk { get { EnsureScrollTextures(); return scrollBrocade; } }
    public static Texture2D ScrollRod { get { EnsureScrollTextures(); return scrollRod; } }
    public static Texture2D ScrollKnob { get { EnsureScrollTextures(); return scrollKnob; } }

    static void EnsureScrollTextures()
    {
        if (scrollPaper != null && scrollBrocade != null && scrollRod != null && scrollKnob != null && scrollShade != null && scrollShadeV != null) return;
        scrollPaper = PaintKraft(512, 160);
        // 裱布：素面的深紅褐色絹，只有很淡的織紋（不畫花紋）
        scrollBrocade = NewTex(32, 32, TextureWrapMode.Repeat);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float weave = 0.93f + 0.05f * ((x + y) % 2) + 0.04f * Mathf.PerlinNoise(x * 0.2f, y * 0.2f);
                Color c = new Color(0.32f, 0.11f, 0.08f, 1f) * weave;
                c.a = 1f;
                scrollBrocade.SetPixel(x, y, c);
            }
        scrollBrocade.Apply();
        // 木軸：上下方向的圓柱明暗（中間偏上最亮）
        scrollRod = NewTex(4, 16, TextureWrapMode.Clamp);
        for (int y = 0; y < 16; y++)
        {
            float v = y / 15f; // 0 = 下, 1 = 上
            float light = Mathf.Sin(Mathf.Clamp01(v * 1.05f) * Mathf.PI);
            float hi = Mathf.Exp(-Mathf.Pow((v - 0.68f) / 0.1f, 2f));
            Color c = Color.Lerp(new Color(0.16f, 0.09f, 0.05f), new Color(0.42f, 0.26f, 0.14f), light) + new Color(0.18f, 0.14f, 0.1f) * hi;
            c.a = 1f;
            for (int x = 0; x < 4; x++) scrollRod.SetPixel(x, y, c);
        }
        scrollRod.Apply();
        // 軸頭：圓的、有一點立體感（左上亮、右下暗），邊緣柔和
        scrollKnob = NewTex(32, 32, TextureWrapMode.Clamp);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                Vector2 d = new Vector2(x - 15.5f, y - 15.5f) / 15.5f;
                float r = d.magnitude;
                float a = Mathf.Clamp01((1f - r) * 12f);
                float shade = Mathf.Clamp01(0.55f + 0.45f * Vector2.Dot(-d, new Vector2(0.6f, -0.8f)) * (1f - r * 0.3f));
                Color c = Color.Lerp(new Color(0.18f, 0.1f, 0.06f), new Color(0.55f, 0.36f, 0.18f), shade);
                if (r > 0.78f) c = Color.Lerp(c, new Color(0.75f, 0.58f, 0.3f), Mathf.Clamp01((r - 0.78f) * 8f) * (1f - Mathf.Clamp01((r - 0.9f) * 10f))); // 金色的環
                c.a = a;
                scrollKnob.SetPixel(x, 31 - y, c);
            }
        scrollKnob.Apply();
        // 陰影：從左（不透明）到右（透明）的漸層
        scrollShade = NewTex(32, 1, TextureWrapMode.Clamp);
        for (int x = 0; x < 32; x++) scrollShade.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.Pow(1f - x / 31f, 2f)));
        scrollShade.Apply();
        // 上緣的陰影：上（不透明）到下（透明）
        scrollShadeV = NewTex(1, 32, TextureWrapMode.Clamp);
        for (int y = 0; y < 32; y++) scrollShadeV.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Pow(y / 31f, 2f)));
        scrollShadeV.Apply();
    }

    /// <summary>
    /// 素面的舊牛皮紙（程式畫的，沒有任何圖案）：黃褐色，大片淡淡的深淺不均（放久了顏色不均勻），
    /// 細細的橫向纖維，零星幾個小斑點。
    /// </summary>
    static Texture2D PaintKraft(int w, int h)
    {
        var tex = NewTex(w, h, TextureWrapMode.Clamp);
        var px = new Color[w * h];
        var rnd = new System.Random(7);
        Color dark = new Color(0.63f, 0.48f, 0.31f), light = new Color(0.8f, 0.66f, 0.46f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float mottle = Mathf.PerlinNoise(x * 0.007f + 3f, y * 0.011f + 1f) * 0.65f + Mathf.PerlinNoise(x * 0.024f + 11f, y * 0.03f + 5f) * 0.35f;
                Color c = Color.Lerp(dark, light, 0.3f + 0.55f * mottle);
                float fiber = 0.965f + 0.045f * Mathf.PerlinNoise(x * 0.015f, y * 0.45f) + 0.025f * Mathf.PerlinNoise(x * 0.11f + 9f, y * 1.3f);
                c *= fiber;
                if (rnd.NextDouble() < 0.0012) c *= 0.88f; // 小斑點
                c.a = 1f;
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D NewTex(int w, int h, TextureWrapMode wrap) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };

    /// <summary>
    /// 選項卡片（取代 GUI.Button）：背景、滑鼠移上去的高亮、文字顏色全部自己畫，點擊用透明按鈕判斷。
    /// 不用 GUI.skin.button 的外觀：它的背景圖有時候還沒載入，第一次打開選單時按鈕會變成透明、字變暗。
    /// 回傳 true = 這一下被點到了。enabled = false 時畫成半透明（仍然可以點，由呼叫的人決定要不要理）。
    /// onPaper = 畫在卷軸的牛皮紙上：底和框改用墨色，滑鼠移上去變朱紅。
    /// </summary>
    public static bool Option(Rect r, bool enabled = true, bool onPaper = false, bool selected = false)
    {
        var prev = GUI.color;
        bool hover = selected || r.Contains(Event.current.mousePosition); // selected = 手把的游標停在這一格
        float a = enabled ? 1f : 0.5f;
        Color tint = onPaper ? Ink : Color.white, hi = onPaper ? Cinnabar : Accent;
        GUI.color = new Color(tint.r, tint.g, tint.b, (onPaper ? (hover ? 0.13f : 0.05f) : (hover ? 0.16f : 0.07f)) * a);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        // 外框：平常淡淡的，滑鼠移上去變金色（紙上：朱紅）
        GUI.color = hover ? new Color(hi.r, hi.g, hi.b, a) : new Color(tint.r, tint.g, tint.b, (onPaper ? 0.3f : 0.18f) * a);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, 1f, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - 1f, r.y, 1f, r.height), Texture2D.whiteTexture);
        GUI.color = prev;
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    /// <summary>按鍵框：金底黑字的小方塊。onPaper = 畫在卷軸的牛皮紙上，外面多一圈墨色的細框才看得清楚</summary>
    public static void Key(Rect r, string key, float alpha = 1f, bool onPaper = false)
    {
        var prev = GUI.color;
        if (onPaper || paperActive)
        {
            GUI.color = new Color(Ink.r, Ink.g, Ink.b, 0.8f * alpha);
            GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Texture2D.whiteTexture);
        }
        GUI.color = new Color(Accent.r, Accent.g, Accent.b, alpha);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        HudLabel(r, key, KeyCap);
        GUI.color = prev;
    }

    /// <summary>有陰影的文字（直接畫在場景上，沒有面板時用）</summary>
    public static void Shadowed(Rect r, string text, GUIStyle style, Color color)
    {
        var prev = GUI.color;
        if (!paperActive)   // 破紙上不畫黑影
        {
            GUI.color = new Color(0f, 0f, 0f, 0.8f * color.a);
            HudLabel(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
        }
        GUI.color = color;
        HudLabel(r, text, style);
        GUI.color = prev;
    }

    // ---------------------------------------------------------------- 四個角落的 HUD：跟著螢幕大小放大

    /// <summary>角落的 HUD 在 900p 的畫面上整體放大多少</summary>
    public const float HudSize = 1.2f;

    /// <summary>
    /// 角落 HUD（左上：血條、精力條、技能條、招式冷卻、任務框；左下：F1 操作說明、地圖；右上：小地圖、能力；右下：道具格、弓箭、自動存檔）的縮放：
    /// 跟著畫面高度（900p = 1）再乘上 HudSize。小視窗最小 0.8 倍，字才不會小到看不清楚
    /// </summary>
    public static float HudScale => Mathf.Clamp(Screen.height / 900f, 0.8f, 4f) * HudSize;
    /// <summary>HUD 座標裡的畫面寬、高：在 Hud() 範圍裡用這個代替 Screen.width / Screen.height（靠右、靠下的東西才會貼著邊）</summary>
    public static float HudW => Screen.width / HudScale;
    public static float HudH => Screen.height / HudScale;

    /// <summary>
    /// using (GameUI.Hud()) { … }：範圍裡的 GUI 座標放大 HudScale 倍（以畫面左上角為原點），原本的像素數字照用。
    /// 位置照 HudW / HudH 算；字用 HudLabel 畫（換成放大後的字型大小，不會糊）；在 OnGUI 裡用 GL 畫的東西用 HudPixelMatrix()
    /// </summary>
    public static HudScope Hud() => new HudScope(HudScale);

    public readonly struct HudScope : System.IDisposable
    {
        readonly Matrix4x4 prev;

        public HudScope(float scale)
        {
            prev = GUI.matrix;
            GUI.matrix = prev * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        }

        public void Dispose() => GUI.matrix = prev;
    }

    /// <summary>GL 的像素座標，跟 Hud() 一樣：左上角原點、y 往下、放大 HudScale 倍（在 GL.PushMatrix 之後呼叫）</summary>
    public static void HudPixelMatrix() => GL.LoadPixelMatrix(0f, HudW, HudH, 0f);

    /// <summary>
    /// 放大的範圍裡畫字：GUI.matrix 直接放大的字是把小字的點陣拉大（會糊），
    /// 這裡把矩形換回螢幕座標、字型大小和內距一起放大，用原本的矩陣畫。沒有放大（或有旋轉）時就是 GUI.Label。
    /// BeginGroup / BeginClip 裡面不要用（座標是相對的）
    /// </summary>
    public static void HudLabel(Rect r, string text, GUIStyle style)
    {
        var m = GUI.matrix;
        float s = m.m00;
        if (Mathf.Abs(s - 1f) < 0.001f || Mathf.Abs(m.m01) > 1e-4f || Mathf.Abs(m.m10) > 1e-4f || Mathf.Abs(m.m11 - s) > 1e-4f)
        {
            GUI.Label(r, text, style);
            return;
        }
        Vector3 p = m.MultiplyPoint3x4(new Vector3(r.x, r.y, 0f));
        int size = style.fontSize;
        var font = style.font != null ? style.font : GUI.skin.font;
        int baseSize = size > 0 ? size : font != null && font.fontSize > 0 ? font.fontSize : 13;
        var pad = style.padding;
        int pl = pad.left, pr = pad.right, pt = pad.top, pb = pad.bottom;
        style.fontSize = Mathf.Max(1, Mathf.RoundToInt(baseSize * s));
        pad.left = Mathf.RoundToInt(pl * s); pad.right = Mathf.RoundToInt(pr * s);
        pad.top = Mathf.RoundToInt(pt * s); pad.bottom = Mathf.RoundToInt(pb * s);
        GUI.matrix = Matrix4x4.identity;
        GUI.Label(new Rect(p.x, p.y, r.width * s, r.height * s), text, style);
        GUI.matrix = m;
        style.fontSize = size;
        pad.left = pl; pad.right = pr; pad.top = pt; pad.bottom = pb;
    }

    /// <summary>進度條（喝藥水等）</summary>
    public static void ProgressBar(Rect r, float t, Color fill)
    {
        var prev = GUI.color;
        GUI.color = PanelColor;
        GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Texture2D.whiteTexture);
        GUI.color = fill;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    /// <summary>畫面中間偏上的大訊息（檢查點、能力提升…）</summary>
    public static void Banner(string text, Color color, float alpha = 1f)
    {
        // 畫面中間的橫幅：不跟著角落 HUD 放大（在 Hud() 範圍裡被呼叫也一樣）
        var matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        try { DrawBanner(text, color, alpha); }
        finally { GUI.matrix = matrix; }
    }

    static void DrawBanner(string text, Color color, float alpha)
    {
        var style = new GUIStyle(Title) { fontSize = 28 };
        if (MenuSkin.Cloth != null)
        {
            // 破紙條：一塊布，上面墨色的字（原本的顏色換成紙上看得清楚的深色）
            if (MenuSkin.Font != null) style.font = MenuSkin.Font;
            var size = style.CalcSize(new GUIContent(text));
            float y = Screen.height * 0.32f;
            Paper(new Rect((Screen.width - size.x) * 0.5f - 44f, y - 10f, size.x + 88f, 64f), false, alpha);
            var ink = OnPaper(color);
            var prevColor = GUI.color;
            GUI.color = new Color(ink.r, ink.g, ink.b, alpha);
            GUI.Label(new Rect(0f, y, Screen.width, 44f), text, style);
            GUI.color = prevColor;
            return;
        }
        Shadowed(new Rect(0f, Screen.height * 0.32f, Screen.width, 44f), text, style, new Color(color.r, color.g, color.b, alpha));
    }

    /// <summary>有沒有任何全螢幕選單（暫停 / 通關）開著</summary>
    public static bool OverlayOpen
    {
        get
        {
            var gm = GameManager.Instance;
            return RangeInputSettings.InputBlocked || (gm != null && gm.IsOverlayOpen) || VictoryCongratulations.Showing;
        }
    }
}

/// <summary>
/// 統一的互動提示「[E] 撿起能力植物」。所有可以互動的東西（能力植物、草藥、營火、商人）都用這個：
///   - 在 Update 裡玩家在範圍內就呼叫 Offer(this, 距離, 文字)
///   - 只有最近的那一個會顯示提示，也只有它的 Pressed(this) 會是 true，
///     所以同一下 E 不會同時觸發兩個東西（例如草藥長在營火旁邊）
/// 提示固定畫在畫面下方中央。
/// </summary>
public class InteractPrompt : MonoBehaviour
{
    /// <summary>第一關所有互動的按鍵</summary>
    public const Key InteractKey = Key.E;
    /// <summary>互動鍵在畫面上顯示的名稱（照設定裡的按鍵；用手把時顯示手把按鍵）</summary>
    public static string KeyName => InputBindings.DisplayName(GameAction.Interact);

    static InteractPrompt host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { host = null; blockers.Clear(); player = null; } // 沒有重新載入腳本時，上一次 Play 的物件已經不在了

    // 演出、動畫進行中（過場鏡頭、劇情對話、玩家被鎖住不能操作的時候）：不顯示任何互動提示，按 E 也不會觸發
    static readonly System.Collections.Generic.HashSet<object> blockers = new System.Collections.Generic.HashSet<object>();
    static ThirdPersonController player;

    /// <summary>開始演出：owner 結束前（Unblock）所有互動提示都不出現</summary>
    public static void Block(object owner) { if (owner != null) blockers.Add(owner); }
    public static void Unblock(object owner) { if (owner != null) blockers.Remove(owner); }

    /// <summary>現在不能互動：有演出擋著、劇情對話中、在畫中世界裡，或玩家被演出鎖住（不能移動）</summary>
    public static bool Blocked
    {
        get
        {
            blockers.RemoveWhere(o => o == null || (o is Object uo && uo == null));
            if (blockers.Count > 0 || StoryDialogue.Active || CalligraphyPaintingWorld.BlocksTether) return true;   // 畫中世界裡：外面的東西看不到，也不能互動
            if (player == null) player = FindAnyObjectByType<ThirdPersonController>();
            return player != null && player.isActiveAndEnabled && !player.inputEnabled;
        }
    }
    // 這一幀收集中的候選 / 上一幀選出來的
    object pendingOwner, focusedOwner;
    float pendingDistance;
    string pendingText, focusedText;
    bool pendingEnabled, focusedEnabled;
    int pendingFrame = -1;

    /// <summary>現在畫面上有可以按的互動提示（同一顆鍵綁了別的動作時，用來讓互動優先）</summary>
    public static bool HasFocus => host != null && host.focusedOwner != null && host.focusedEnabled && !Blocked;

    static InteractPrompt Host
    {
        get
        {
            if (host == null)
            {
                host = FindAnyObjectByType<InteractPrompt>();
                if (host == null) host = new GameObject("InteractPrompt").AddComponent<InteractPrompt>();
            }
            return host;
        }
    }

    /// <summary>
    /// 玩家在範圍內時每幀呼叫。distance 用來決定多個互動物件重疊時顯示誰。
    /// enabled = false 時仍顯示提示（灰色），但按 E 不會有反應（例如「植物沒有反應」）
    /// </summary>
    public static void Offer(object owner, float distance, string text, bool enabled = true)
    {
        if (Blocked) return;
        var h = Host;
        if (h.pendingFrame != Time.frameCount || distance < h.pendingDistance)
        {
            h.pendingFrame = Time.frameCount;
            h.pendingOwner = owner;
            h.pendingDistance = distance;
            h.pendingText = text;
            h.pendingEnabled = enabled;
        }
    }

    /// <summary>這一幀 owner 是不是被選中的互動對象，而且剛按下 E</summary>
    public static bool Pressed(object owner)
    {
        if (!InputBindings.Pressed(GameAction.Interact) || GameUI.OverlayOpen || Blocked) return false; // 預設 E / 手把 Y
        var h = Host;
        return h.focusedOwner == owner && h.focusedEnabled;
    }

    void LateUpdate()
    {
        // 這一幀收集到的最近候選，成為下一幀的焦點
        bool fresh = pendingFrame == Time.frameCount;
        focusedOwner = fresh ? pendingOwner : null;
        focusedText = fresh ? pendingText : null;
        focusedEnabled = fresh && pendingEnabled;
    }

    void OnGUI()
    {
        if (focusedOwner == null || string.IsNullOrEmpty(focusedText) || GameUI.OverlayOpen) return;
        var style = new GUIStyle(GameUI.Center) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
        if (MenuSkin.Font != null) style.font = MenuSkin.Font;   // 破紙上的標楷體（先換好字型，寬度才量得準）
        var size = style.CalcSize(new GUIContent(focusedText));
        string keyName = KeyName;
        float keyBoxW = Mathf.Max(26f, GameUI.Small.CalcSize(new GUIContent(keyName)).x + 12f);
        float keyW = focusedEnabled ? keyBoxW + 4f : 0f;
        float w = size.x + keyW + 40f, h = 44f;
        var r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.72f, w, h);

        using var paper = GameUI.PaperPanel(r);
        float x = r.x + 16f;
        if (focusedEnabled)
        {
            GameUI.Key(new Rect(x, r.y + 9f, keyBoxW, 26f), keyName);
            x += keyW + 4f;
        }
        GUI.color = focusedEnabled ? GameUI.TextColor : new Color(GameUI.TextColor.r, GameUI.TextColor.g, GameUI.TextColor.b, 0.5f);
        GUI.Label(new Rect(x, r.y, size.x + 8f, h), focusedText, style);
        GUI.color = Color.white;
    }
}
