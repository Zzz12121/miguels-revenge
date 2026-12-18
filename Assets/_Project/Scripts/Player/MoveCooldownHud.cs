using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 兩個一般招式的冷卻顯示（自動執行，不用在場景裡放東西），畫在技能條下面：
///   × □ ×（ShieldSlideStrike，「盾」）、R2 + △ □（LeapCleaveStrike，「劈」）
/// 每招一個圓形圖示（Resources/UI/Move_ShieldSlide、Move_LeapCleave）：
/// 冷卻中還沒冷卻完的部分蓋一層墨，墨從 12 點鐘方向順時針被掃掉，中間顯示剩幾秒；
/// 轉完一圈 = 可以用了，外圈亮成金色、往外擴一圈金光、飄出幾顆金色的光點。
/// 圓的右邊一塊斜的漆板寫目前配置的按鍵（手把 / 鍵盤自動切換）。
/// 風格跟血條、精力條、技能條同一套：咖啡色外框、深咖啡內側、墨藍的冷卻、好了是金色；字用選單的字型。
/// 圖示載不到的話退回原本的純色圓 +「盾」「劈」字。
/// 拿弓時（BowStunts，兩招各自冷卻）：換成弓的兩招——前衝翻身（「翻」）、後翻（「退」），一樣轉圈 + 中間倒數秒數，
/// 圖示 Resources/UI/Move_BowVault、Move_BowRetreat。
/// 拿長槍時（SpearArts，一個武器兩招）：「盾」「劈」換成長槍的兩招——R2 + □（破陣突刺，「刺」）、□ 格擋 □（釘槍亂拳，「釘」），圖示 Move_SpearCharge / Move_SpearPlunge。
/// 主線場景（InChapter）的按鍵名稱用 InkKeyGuide.Short 縮短。
/// </summary>
public sealed class MoveCooldownHud : MonoBehaviour
{
    // 版面：SkillGauge 在 (20, 54, 156 x 6)，這排放在它下面
    const float Top = 66f, R = 18f, Left = 20f, Spacing = 140f;   // 外框比較粗：往下挪 2 px，不碰到技能條

    // 跟 VitalsHud（血條、精力條）、SkillGauge 同一套顏色
    static readonly Color Frame = new Color(0.45f, 0.29f, 0.16f, 0.95f);       // 外框：咖啡色
    static readonly Color FrameInner = new Color(0.2f, 0.12f, 0.07f, 0.95f);   // 外框內側：深咖啡
    static readonly Color Gold = new Color(1f, 0.84f, 0.48f);                  // 好了（技能條集滿也是這個金色）
    static readonly Color InkWash = new Color(0.04f, 0.07f, 0.16f, 0.76f);     // 冷卻中蓋在圖示上的墨
    static readonly Color InkBright = new Color(0.2f, 0.33f, 0.56f);           // 外框上冷卻進度的那一段
    static readonly Color InkSheen = new Color(0.55f, 0.68f, 0.86f);           // 墨的前緣（指針）
    static readonly Color Plate = new Color(0.09f, 0.06f, 0.04f, 0.8f);        // 按鍵那塊斜的漆板
    static readonly Color TextWarm = new Color(1f, 0.95f, 0.86f);
    const float PlateSlant = 5f, PlateH = 18f;   // 漆板跟血條一樣往右斜

    static readonly string[] IconPaths = { "UI/Move_ShieldSlide", "UI/Move_LeapCleave", "UI/Move_SpearCharge", "UI/Move_SpearPlunge", "UI/Move_BowVault", "UI/Move_BowRetreat" };
    // 每一格用哪張圖示：平常（盾、劈）/ 拿長槍（刺、釘）/ 拿弓（翻、退）
    static readonly int[] NormalIcons = { 0, 1 }, SpearIcons = { 2, 3 }, BowIcons = { 4, 5 };

    static MoveCooldownHud instance;

    /// <summary>
    /// 這排圓（含外框）最下面在螢幕上的 y（像素，已經乘上 HUD 放大倍率）；這一兩幀沒畫的話是 0。
    /// 技能 2 / 3 / 4 那排（PlayerInkArts.Hud）照這個往下排，才不會疊在圓上。
    /// </summary>
    public static float ScreenBottom =>
        instance != null && Time.frameCount - instance.drawnFrame <= 2 ? (Top + R * 2f + 4f) * GameUI.HudScale : 0f;
    int drawnFrame = -10;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null || Application.isBatchMode) return;
        var go = new GameObject("MoveCooldownHud");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MoveCooldownHud>();
    }

    PlayerHealth health;
    ShieldSlideStrike slide;
    LeapCleaveStrike leap;
    SpearArts arts;
    bool SpearMode => arts != null && arts.Active;
    BowStunts bow;
    PlayerCombat combat;
    bool BowMode => bow != null && combat != null && combat.bowMode;
    float nextFind;
    Material mat;
    readonly float[] readyAt = { float.NegativeInfinity, float.NegativeInfinity };
    readonly bool[] wasCooling = new bool[2];
    readonly float[] plateW = new float[2];
    readonly int[] labelSize = { 13, 13 };

    float TextWidth(string text, int size)
    {
        label.fontSize = size;
        return label.CalcSize(new GUIContent(text)).x;
    }
    GUIStyle center, label;
    Texture2D[] icons;
    readonly (bool present, float remaining, float total, string glyph, string chord)[] moves = new (bool,float,float,string,string)[2];
    float nextBindingRead;
    bool wasSpear, wasPad, wasBow;
    float interval = Spacing;
    bool InChapter => health.gameObject.scene.name is "JapaneseVillage" or "DojoArena_ArchitecturePreview" or "ForestIsland" or "InkboundTown_Exploration";

    /// <summary>冷卻好的那一刻往外飄的金色光點</summary>
    struct Mote { public Vector2 pos, vel; public float age, life, r; }
    readonly List<Mote> motes = new List<Mote>();

    void Awake()
    {
        mat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    void Start()
    {
        icons = new Texture2D[IconPaths.Length];
        for (int i = 0; i < IconPaths.Length; i++) icons[i] = Resources.Load<Texture2D>(IconPaths[i]);
    }

    void OnDestroy() { if (mat != null) Destroy(mat); }

    Texture2D Icon(int i) => icons != null && i < icons.Length ? icons[i] : null;

    void Update()
    {
        if ((health == null || slide == null || leap == null) && Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 1f;
            health = PlayerHealth.Find();
            if (health != null)
            {
                slide = health.GetComponentInChildren<ShieldSlideStrike>();
                leap = health.GetComponentInChildren<LeapCleaveStrike>();
            }
        }
        if (health != null && arts == null) arts = health.GetComponentInChildren<SpearArts>();
        if (health != null && (bow == null || combat == null))
        {
            bow = health.GetComponentInChildren<BowStunts>();
            combat = health.GetComponentInChildren<PlayerCombat>();
        }
        if (BowMode)
        {
            Track(0, bow.CooldownRemainingFor(BowStunts.Stunt.Vault));
            Track(1, bow.CooldownRemainingFor(BowStunts.Stunt.Retreat));
        }
        else if (SpearMode)
        {
            Track(0, arts.ChargeRemaining);
            Track(1, arts.PinRemaining);
        }
        else
        {
            Track(0, slide != null ? slide.CooldownRemaining : 0f);
            Track(1, leap != null ? leap.CooldownRemaining : 0f);
        }
        UpdateMotes(Time.unscaledDeltaTime);
    }

    /// <summary>冷卻剛轉完一圈的那一刻記下來（外圈閃一下、飄出光點）</summary>
    void Track(int i, float remaining)
    {
        bool cooling = remaining > 0f;
        if (wasCooling[i] && !cooling)
        {
            readyAt[i] = Time.unscaledTime;
            SpawnMotes(Center(i));
        }
        wasCooling[i] = cooling;
    }

    void SpawnMotes(Vector2 c)
    {
        for (int k = 0; k < 9; k++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            motes.Add(new Mote
            {
                pos = c + dir * (R + 3f),
                vel = dir * Random.Range(16f, 36f) + new Vector2(0f, -10f),
                life = Random.Range(0.5f, 0.9f), r = Random.Range(1f, 1.9f),
            });
        }
    }

    void UpdateMotes(float dt)
    {
        for (int k = motes.Count - 1; k >= 0; k--)
        {
            var m = motes[k];
            m.age += dt;
            if (m.age >= m.life) { motes.RemoveAt(k); continue; }
            m.pos += m.vel * dt;
            m.vel *= 1f - Mathf.Min(1f, 2.2f * dt);
            m.vel.y -= 14f * dt;   // 慢慢往上飄
            motes[k] = m;
        }
    }

    void OnGUI()
    {
        if (health == null || health.IsDead || GameUI.OverlayOpen || VitalsHud.Hidden) return;
        if (slide == null && leap == null && !BowMode) return;
        if (RangeInputSettings.IsRange(health)) return;   // 靶場不顯示（跟技能條一樣）

        if (Event.current.type != EventType.Repaint) return;
        if (WeaponSkillGate.Holding == WeaponSkillGate.Weapon.Knife) return;   // 小刀沒有這兩格的招
        bool bowMode = BowMode, spear = !bowMode && SpearMode, chapter = InChapter;
        int[] iconIdx = bowMode ? BowIcons : spear ? SpearIcons : NormalIcons;
        bool pad = PadInput.UsingPadRecently;
        if (Time.unscaledTime >= nextBindingRead || wasSpear != spear || wasBow != bowMode || pad != wasPad || moves[0].chord == null)
        {
            string N(GameAction a)
            {
                string name = InputBindings.DisplayName(a);
                return chapter ? InkKeyGuide.Short(name) : name;
            }
            string hit = N(GameAction.Attack), roll = N(GameAction.Roll);
            string run = N(GameAction.Sprint), jump = N(GameAction.Jump);
            moves[0].chord = bowMode ? $"{run} + {jump} {hit}" : spear ? $"{run} + {hit}" : $"{roll} {hit} {roll}";
            moves[1].chord = bowMode ? $"{roll} {hit} {roll}" : spear ? $"{hit} {N(GameAction.Block)} {hit}" : $"{run} + {jump} {hit}";
            wasPad = pad;
            wasSpear = spear;
            wasBow = bowMode;
            nextBindingRead = Time.unscaledTime + .42f;
        }
        moves[0] = bowMode
            ? (true, bow.CooldownRemainingFor(BowStunts.Stunt.Vault), bow.cooldown, "翻", moves[0].chord)
            : spear
            ? (true, arts.ChargeRemaining, arts.chargeCooldown, "刺", moves[0].chord)
            : (slide, slide ? slide.CooldownRemaining : 0f, slide ? slide.cooldown : 1f, "盾", moves[0].chord);
        moves[1] = bowMode
            ? (true, bow.CooldownRemainingFor(BowStunts.Stunt.Retreat), bow.cooldown, "退", moves[1].chord)
            : spear
            ? (true, arts.PinRemaining, arts.pinCooldown, "釘", moves[1].chord)
            : (leap, leap ? leap.CooldownRemaining : 0f, leap ? leap.cooldown : 1f, "劈", moves[1].chord);

        drawnFrame = Time.frameCount;
        using var hud = GameUI.Hud();   // 跟血條一起照螢幕大小放大（下面的座標都是放大前的像素）

        // 字：選單的字型（標楷體 / Bookman），沒有的話維持預設
        center ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
        label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        center.font = label.font = MenuSkin.Font;
        // 漆板的寬度照按鍵字的寬度：前面那格最多到下一個圓前面（字太長就縮小字），最後一格可以長一點
        for (int i = 0; i < moves.Length; i++)
        {
            float cap = i < moves.Length - 1 ? Spacing - R * 2f - 8f : 230f;
            int size = 13;
            float w = TextWidth(moves[i].Item5, size);
            while (w + 18f > cap && size > 10) { size--; w = TextWidth(moves[i].Item5, size); }
            labelSize[i] = size;
            plateW[i] = Mathf.Min(w + 18f, cap);
        }

        float t = Time.unscaledTime;
        {
            // 1. 按鍵的漆板、外框（+ 沒有圖示時的純色底）
            BeginGL();
            for (int i = 0; i < moves.Length; i++)
            {
                var (has, remaining, total, _, _) = moves[i];
                if (!has) continue;
                bool cooling = remaining > 0f;
                float since = t - readyAt[i];
                float flash = cooling ? 0f : Mathf.Clamp01(1f - since / 0.4f);
                Vector2 c = Center(i);

                // 漆板：塞在圓的右邊（左端藏在外框底下），咖啡色細框 + 深色底，跟血條一樣往右斜
                float px = c.x + R - 2f, py = c.y - PlateH * 0.5f, pw = plateW[i] + 8f;
                Para(px, py, pw, PlateH, PlateSlant, 1.5f, cooling ? new Color(Frame.r, Frame.g, Frame.b, 0.6f) : Frame);
                Para(px, py, pw, PlateH, PlateSlant, 0f, Plate);

                // 外框：咖啡色一圈 + 深咖啡內圈；好了的時候外圈染成金色，剛好的那一刻更亮
                Color rim = cooling ? Frame : Color.Lerp(Color.Lerp(Frame, Gold, 0.65f), Color.white, flash * 0.6f);
                Ring(c, R + 1f, R + 4f, rim);
                Ring(c, R - 0.5f, R + 1.5f, FrameInner);
                // 冷卻中：外框上一段墨藍，從 12 點鐘順時針長到現在的進度
                if (cooling) ArcRing(c, R + 1.5f, R + 3.5f, 0f, Progress(remaining, total), InkBright);
                // 剛好的那一刻：一圈金光往外擴
                if (!cooling && since < 0.6f)
                {
                    float k = since / 0.6f;
                    float rr = R + 4f + k * 13f;
                    Ring(c, rr, rr + 1.8f * (1f - k) + 0.4f, new Color(Gold.r, Gold.g, Gold.b, 0.85f * (1f - k)));
                }
                if (Icon(iconIdx[i]) == null) DrawDial(c, Progress(remaining, total), cooling, since);
            }
            EndGL();

            // 2. 圖示（冷卻中稍微暗一點）
            for (int i = 0; i < moves.Length; i++)
            {
                if (!moves[i].Item1 || Icon(iconIdx[i]) == null) continue;
                Vector2 c = Center(i);
                Color old = GUI.color;
                GUI.color = moves[i].Item2 > 0f ? new Color(0.7f, 0.7f, 0.76f, 1f) : Color.white;
                GUI.DrawTexture(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), Icon(iconIdx[i]), ScaleMode.StretchToFill, true);
                GUI.color = old;
            }

            // 3. 冷卻中：還沒冷卻完的部分蓋一層墨（從指針順時針到 12 點鐘）＋墨的前緣；剛好的那一刻整顆閃金色；金色光點
            BeginGL();
            for (int i = 0; i < moves.Length; i++)
            {
                var (has, remaining, total, _, _) = moves[i];
                if (!has || Icon(iconIdx[i]) == null) continue;
                Vector2 c = Center(i);
                if (remaining > 0f)
                {
                    float p = Progress(remaining, total);
                    if (p < 0.999f) Sector(c, R, p, 1f, InkWash);
                    float a = -Mathf.PI * 0.5f + p * Mathf.PI * 2f;
                    Line(c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R, 1.1f, new Color(InkSheen.r, InkSheen.g, InkSheen.b, 0.9f));
                }
                else
                {
                    float flash = Mathf.Clamp01(1f - (t - readyAt[i]) / 0.4f);
                    if (flash > 0f) Sector(c, R, 0f, 1f, new Color(Gold.r, Gold.g, Gold.b, 0.5f * flash));
                }
            }
            foreach (var m in motes)
            {
                float k = m.age / m.life;
                Dot(m.pos, m.r * (1f - 0.4f * k), new Color(Gold.r, Gold.g, Gold.b, 0.9f * (1f - k)));
            }
            EndGL();
        }

        for (int i = 0; i < moves.Length; i++)
        {
            var (has, remaining, _, glyph, keys) = moves[i];
            if (!has) continue;
            Vector2 c = Center(i);
            bool cooling = remaining > 0f;
            center.normal.textColor = cooling ? TextWarm : Gold;
            string mid = cooling ? remaining.ToString("0.0") : Icon(iconIdx[i]) == null ? glyph : null;   // 有圖示：好了就不寫字
            if (mid != null) Shadowed(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), mid, center);
            label.normal.textColor = new Color(TextWarm.r, TextWarm.g, TextWarm.b, cooling ? 0.5f : 0.95f);
            label.fontSize = labelSize[i];
            Shadowed(new Rect(c.x + R + 8f, c.y - 10f, plateW[i], 20f), keys, label);
        }
    }

    static float Progress(float remaining, float total) => Mathf.Clamp01(1f - remaining / Mathf.Max(0.01f, total));

    void BeginGL()
    {
        mat.SetPass(0);
        GL.PushMatrix();
        GameUI.HudPixelMatrix();
        GL.Begin(GL.TRIANGLES);
    }

    static void EndGL()
    {
        GL.End();
        GL.PopMatrix();
    }

    readonly GUIContent content = new();
    Vector2 Center(int i) => new Vector2(Left + R + i * interval, Top + R);

    static void Shadowed(Rect r, string text, GUIStyle style)
    {
        Color c = style.normal.textColor;
        style.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.8f);
        GameUI.HudLabel(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
        style.normal.textColor = c;
        GameUI.HudLabel(r, text, style);
    }

    /// <summary>沒有圖示時：progress 0 = 剛開始冷卻，1 = 好了。墨藍的扇形從 12 點鐘順時針長到 progress，好了是金色</summary>
    static void DrawDial(Vector2 c, float progress, bool cooling, float sinceReady)
    {
        float flash = cooling ? 0f : Mathf.Clamp01(1f - sinceReady / 0.4f);
        // 外圈在 OnGUI 裡畫（有沒有圖示都一樣）
        // 底
        Sector(c, R, 0f, 1f, new Color(0.09f, 0.06f, 0.04f, 0.9f));
        if (cooling)
        {
            // 已經過去的部分：墨藍的扇形，順時針轉
            if (progress > 0.001f) Sector(c, R, 0f, progress, new Color(InkBright.r, InkBright.g, InkBright.b, 0.75f));
            // 扇形前緣的指針線
            float a = -Mathf.PI * 0.5f + progress * Mathf.PI * 2f;
            Line(c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R, 1.1f, new Color(InkSheen.r, InkSheen.g, InkSheen.b, 0.9f));
        }
        else
        {
            Sector(c, R, 0f, 1f, Color.Lerp(new Color(Gold.r * 0.6f, Gold.g * 0.5f, Gold.b * 0.3f, 0.75f), new Color(Gold.r, Gold.g, Gold.b, 0.9f), flash));
        }
    }

    /// <summary>從 12 點鐘方向順時針，畫 from ~ to（0~1 圈）的扇形（螢幕座標 y 往下，角度增加 = 順時針）</summary>
    static void Sector(Vector2 c, float r, float from, float to, Color col)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt((to - from) * 48f));
        GL.Color(col);
        for (int i = 0; i < n; i++)
        {
            float a0 = -Mathf.PI * 0.5f + Mathf.Lerp(from, to, (float)i / n) * Mathf.PI * 2f;
            float a1 = -Mathf.PI * 0.5f + Mathf.Lerp(from, to, (float)(i + 1) / n) * Mathf.PI * 2f;
            GL.Vertex3(c.x, c.y, 0f);
            GL.Vertex3(c.x + Mathf.Cos(a0) * r, c.y + Mathf.Sin(a0) * r, 0f);
            GL.Vertex3(c.x + Mathf.Cos(a1) * r, c.y + Mathf.Sin(a1) * r, 0f);
        }
    }

    static void Ring(Vector2 c, float r0, float r1, Color col) => ArcRing(c, r0, r1, 0f, 1f, col);

    /// <summary>一段圓環：從 12 點鐘順時針 from ~ to（0~1 圈）</summary>
    static void ArcRing(Vector2 c, float r0, float r1, float from, float to, Color col)
    {
        if (to - from < 0.001f) return;
        int n = Mathf.Max(2, Mathf.CeilToInt((to - from) * 48f));
        GL.Color(col);
        for (int i = 0; i < n; i++)
        {
            float a0 = -Mathf.PI * 0.5f + Mathf.Lerp(from, to, (float)i / n) * Mathf.PI * 2f;
            float a1 = -Mathf.PI * 0.5f + Mathf.Lerp(from, to, (float)(i + 1) / n) * Mathf.PI * 2f;
            Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            Vector2 i0 = c + d0 * r0, i1 = c + d1 * r0, o0 = c + d0 * r1, o1 = c + d1 * r1;
            GL.Vertex3(i0.x, i0.y, 0f); GL.Vertex3(o0.x, o0.y, 0f); GL.Vertex3(o1.x, o1.y, 0f);
            GL.Vertex3(i0.x, i0.y, 0f); GL.Vertex3(o1.x, o1.y, 0f); GL.Vertex3(i1.x, i1.y, 0f);
        }
    }

    /// <summary>平行四邊形（跟 VitalsHud 的血條同一種）：左上 (x + slant, y)、右上 (x + slant + w, y)、右下 (x + w, y + h)、左下 (x, y + h)，往外擴 grow</summary>
    static void Para(float x, float y, float w, float h, float slant, float grow, Color col)
    {
        float k = slant / Mathf.Max(0.01f, h), g = grow;
        Vector2 tl = new Vector2(x + k * (h + g) - g, y - g), tr = new Vector2(x + w + k * (h + g) + g, y - g);
        Vector2 br = new Vector2(x + w - k * g + g, y + h + g), bl = new Vector2(x - k * g - g, y + h + g);
        GL.Color(col);
        GL.Vertex3(tl.x, tl.y, 0f); GL.Vertex3(tr.x, tr.y, 0f); GL.Vertex3(br.x, br.y, 0f);
        GL.Vertex3(tl.x, tl.y, 0f); GL.Vertex3(br.x, br.y, 0f); GL.Vertex3(bl.x, bl.y, 0f);
    }

    static void Dot(Vector2 c, float r, Color col)
    {
        const int n = 10;
        GL.Color(col);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            GL.Vertex3(c.x, c.y, 0f);
            GL.Vertex3(c.x + Mathf.Cos(a0) * r, c.y + Mathf.Sin(a0) * r, 0f);
            GL.Vertex3(c.x + Mathf.Cos(a1) * r, c.y + Mathf.Sin(a1) * r, 0f);
        }
    }

    static void Line(Vector2 a, Vector2 b, float w, Color col)
    {
        Vector2 n = (b - a).normalized;
        n = new Vector2(-n.y, n.x) * w;
        GL.Color(col);
        GL.Vertex3(a.x + n.x, a.y + n.y, 0f); GL.Vertex3(b.x + n.x, b.y + n.y, 0f); GL.Vertex3(b.x - n.x, b.y - n.y, 0f);
        GL.Vertex3(a.x + n.x, a.y + n.y, 0f); GL.Vertex3(b.x - n.x, b.y - n.y, 0f); GL.Vertex3(a.x - n.x, a.y - n.y, 0f);
    }
}
