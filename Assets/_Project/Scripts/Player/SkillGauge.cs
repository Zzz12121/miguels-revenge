using System.Collections.Generic;
using UnityEngine;
using Form = PlayerInkArts.Form;

/// <summary>
/// 技能條（遊戲平衡）：技能要靠普攻累積，不能一直放。
///   - 普攻打中就累積，打得越重累積越多（GainFor，每種武器各有「加一格要多少傷害」）：刀劍大約 20 下集滿（大刀三段連擊平均一下半格），
///     弓箭拉到一半的箭一支一格（沒拉弓半格、拉滿一格半），長槍大約 10 下集滿（戳兩下各半格多，第三下單手戳兩格）；一刀砍中好幾隻每隻都算。技能自己造成的傷害不算。
///   - 大招與踏風、墨蓮、斷嶽各自最多存 10 格，同時累積，施放只扣該招。踏風 3 格（含回斬）、墨蓮 6 格、斷嶽 10 格。
///   - 大招使用精力條下方的長條，長槍大招只用 7 格，其餘大招用 10 格。
///     × □ × 的滑剷繞背斬、R2 + △ □ 的跳躍劈擊是一般招式：不需要技能條，打中也跟普攻一樣累積；
///     格數不足時按技能：技能條外框閃紅、輕震一下，技能不會出來。蓄力 / 瞄準到一半取消不會扣。
///   - 牽引（拉索）不受限制：它也是過關卡用的移動手段。靶場（VFX_VoidRend_Bocchi）也不受限制，方便測特效。
/// 畫在白色精力條正下方，跟 VitalsHud 的血條、精力條同一個風格：同一套日式斜角外框，
/// 裡面是一管暗靛藍的墨（像血條的液體：液面是波浪、有緩緩往右流的光澤，打中一下液面晃一下、濺出小墨點），
/// 九道淡淡的刻線（竹節，十格集滿）；集滿時外框和墨面泛起淡金色（跟茶屋甜點的護盾同一個金色），
/// 右端飄出金色的煙（像精力條的霧），剛滿的那一下整條亮一下金光，
/// 畫面下方出現一行字幕「感受到力量……已經準備好了。」（跟開場的字幕同一種：米白偏金的字、一圈淡淡的深色邊，一個字一個字出來，三秒後淡掉；放掉技能就收起來）。
/// 不用在場景裡放東西：遊戲開始自動建立，換場景不會消失，技能條的值也會保留。
/// </summary>
public sealed class SkillGauge : MonoBehaviour
{
    public const int HitsToFill = 10;

    // 玩家的基本攻擊力是 10 倍（PlayerRig 的 PlayerCombat.damageMultiplier），下面都是乘過之後、畫面上實際打出的傷害。
    // 鍛造、精熟度、壯力藥讓傷害變高，累積也跟著變快
    /// <summary>刀劍（大刀、小刀）打出多少傷害加一格：大刀三段連擊平均一下 123 = 半格，大約 20 下集滿</summary>
    public static float SwordDamagePerPip = 246f;
    /// <summary>弓箭打出多少傷害加一格：拉到一半的普通箭一支 160，大約 10 支集滿</summary>
    public static float BowDamagePerPip = 160f;
    /// <summary>長槍打出多少傷害加一格：前兩下各 90 = 0.6 格，第三下 359 到 MaxGain，大約 10 下集滿</summary>
    public static float SpearDamagePerPip = 150f;
    /// <summary>一下最多加幾格（刀劍的跳劈、繞背斬很重，上限低一點）</summary>
    public static float MaxGain = 2f, SwordMaxGain = 1f;
    /// <summary>沒有傷害數字的命中（船戰的箭一箭射倒一個人）加幾格</summary>
    const float PlainHitGain = .5f;

    /// <summary>現在手上的武器打出這麼多傷害，累積幾格</summary>
    static float GainFor(float damage)
    {
        if (PlayerLoadout.Current == WeaponLoadout.Spear) return Mathf.Min(MaxGain, damage / SpearDamagePerPip);
        if (PlayerLoadout.Current == WeaponLoadout.BowKnife && !PlayerLoadout.UsingKnife) return Mathf.Min(MaxGain, damage / BowDamagePerPip);
        return Mathf.Min(SwordMaxGain, damage / SwordDamagePerPip);
    }

    /// <summary>技能 1 的大招條，0 ~ 1。戰技 2～4 各自記錄（有小數，滿一格才算一格）。</summary>
    public static float Value { get; private set; }
    public static bool Ready => Value >= Cost - .001f;
    /// <summary>放一次大招要用掉多少（0 ~ 1）：拿長槍時的長槍大招只要 7 成（SpearCost），其他整條</summary>
    public static float Cost => PlayerLoadout.Current == WeaponLoadout.Spear ? SpearCost : 1f;
    public const float SpearCost = .7f;
    static readonly float[] artPips = new float[3];
    static int Slot(Form form) => form switch
    {
        Form.Dash or Form.Return => 0,
        Form.Lotus => 1,
        Form.Cascade => 2,
        _ => throw new System.ArgumentOutOfRangeException(nameof(form))
    };
    internal static int Pips(Form form) => Mathf.FloorToInt(artPips[Slot(form)] + .001f);
    internal static bool CanAfford(Form form) => Pips(form) >= PlayerInkArts.Forms[(int)form].cost;
    internal static bool AllFull => Value >= .999f && Pips(Form.Dash) == HitsToFill &&
        Pips(Form.Lotus) == HitsToFill && Pips(Form.Cascade) == HitsToFill;

    static SkillGauge instance;
    static float deniedAt = float.NegativeInfinity, filledAt = float.NegativeInfinity, gainedAt = float.NegativeInfinity;

    // 版面：VitalsHud 的精力條是 (20, 38, 176 x 8)，這條放在它下面
    const float X = 20f, Y = 54f, W = 156f, H = 6f, Slant = 3f;

    static readonly Color Frame = new Color(0.45f, 0.29f, 0.16f, 0.95f);
    static readonly Color FrameInner = new Color(0.2f, 0.12f, 0.07f, 0.95f);
    static readonly Color Empty = new Color(0.05f, 0.07f, 0.12f, 0.92f);
    static readonly Color InkDeep = new Color(0.07f, 0.12f, 0.27f);       // 墨的底部：深靛藍
    static readonly Color InkBright = new Color(0.2f, 0.33f, 0.56f);      // 墨面：暗藍（亮度、對比都壓低，跟血條一樣）
    static readonly Color InkSheen = new Color(0.55f, 0.68f, 0.86f);      // 往右流的光澤
    static readonly Color Notch = new Color(0.04f, 0.06f, 0.13f, 0.85f);  // 竹節刻線
    static readonly Color Gold = new Color(1f, 0.84f, 0.48f);             // 集滿：跟護盾（SweetShield）同一個金色

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; Clear(); }

    internal static void Clear()
    {
        Value = 0f;
        System.Array.Clear(artPips, 0, artPips.Length);
        deniedAt = filledAt = gainedAt = float.NegativeInfinity;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null || Application.isBatchMode) return;
        var go = new GameObject("SkillGauge");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SkillGauge>();
    }

    // ---------------- 給技能用 ----------------

    /// <summary>這個技能現在能不能放（不受限制的場景永遠可以）。不行的話順便提示玩家（外框閃紅、輕震）</summary>
    public static bool TryBegin(Component caster)
    {
        if (Exempt(caster) || (Ready && WeaponSkillGate.HasUltimate)) return true;   // 小刀沒有大招
        Deny();
        return false;
    }

    /// <summary>技能真的放出去了：用掉 Cost（一般整條；長槍大招 7 成，多的留著）</summary>
    public static void Consume(Component caster)
    {
        if (Exempt(caster)) return;
        Value = Mathf.Max(0f, Value - Cost);
        if (Value < .001f) Value = 0f;
    }

    internal static bool SpendPips(Component caster, Form form)
    {
        if (Exempt(caster)) return true;
        if (!CanAfford(form)) return false;
        artPips[Slot(form)] = Mathf.Max(0f, artPips[Slot(form)] - PlayerInkArts.Forms[(int)form].cost);
        return true;
    }

    /// <summary>扣了技能條卻沒放出去（拿長槍時目標打不到）：把剛剛扣掉的 Cost 還回去</summary>
    public static void Refund(Component caster)
    {
        if (Exempt(caster)) return;
        Value = Mathf.Clamp01(Value + Cost);
    }

    /// <summary>直接補滿（新手教學用）</summary>
    public static void Fill() => Gain(HitsToFill);

    public static void Deny()
    {
        if (Time.unscaledTime - deniedAt > .25f) PadRumble.Pulse(.15f, .25f, .08f);
        deniedAt = Time.unscaledTime;
    }

    /// <summary>靶場（特效測試場景）不受技能條限制</summary>
    static bool Exempt(Component caster) => caster != null && RangeInputSettings.IsRange(caster);

    static void Gain(float pips)
    {
        if (pips <= 0f) return;
        // 即使大招已滿，其他戰技也要繼續蓄能。
        for (int i = 0; i < artPips.Length; i++)
            artPips[i] = Mathf.Min(HitsToFill, artPips[i] + pips);
        if (Value >= .999f) return;
        bool was = Ready;
        Value = Mathf.Clamp01(Value + pips / HitsToFill);
        gainedAt = Time.unscaledTime;
        if (!was && Ready) { filledAt = Time.unscaledTime; PadRumble.Pulse(.3f, .5f, .18f); }
    }

    // ---------------- 普攻累積 ----------------

    PlayerHealth health;
    PlayerCombat combat;
    float nextFind;
    Material mat;
    float shown, wave, lastValue;

    struct Mote
    {
        public Vector2 pos, vel;
        public float age, life, r0, r1;
        public Color color;
        public bool gas;   // true = 金色的煙（變大、變淡、往上飄），false = 濺出來的小墨點（受重力）
    }
    readonly List<Mote> motes = new List<Mote>();
    float wispTimer;

    void Awake()
    {
        mat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    void OnEnable()
    {
        instance = this;
        Hook();
    }

    void OnDisable() => Unhook();
    void OnDestroy() { if (mat != null) Destroy(mat); }

    void Update()
    {
        if (health == null && Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 1f; Hook(); }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), t = Time.unscaledTime;
        shown = Mathf.MoveTowards(shown, Value, dt * (Value < shown ? 3f : 1.6f));
        // 打中一下：液面晃一下、濺出兩三滴小墨點；用掉：整條晃
        if (Mathf.Abs(Value - lastValue) > 0.001f)
        {
            wave = Mathf.Min(1f, wave + (Value > lastValue ? 0.45f : 0.8f));
            if (Value > lastValue && health != null && !health.IsDead)
            {
                float edge = X + Slant * 0.5f + W * Value;
                int n = Random.Range(2, 4);
                for (int i = 0; i < n; i++)
                    motes.Add(new Mote
                    {
                        pos = new Vector2(edge + Random.Range(-2f, 2f), Y + Random.Range(1f, H - 1f)),
                        vel = new Vector2(Random.Range(-20f, 50f), Random.Range(-90f, -40f)),
                        life = Random.Range(0.4f, 0.65f), r0 = Random.Range(1f, 1.7f), r1 = 0.5f,
                        color = Color.Lerp(InkDeep, InkBright, Random.value),
                    });
            }
            lastValue = Value;
        }
        wave = Mathf.MoveTowards(wave, 0f, dt * 0.9f) * Mathf.Exp(-dt * 1.2f);
        // 集滿：右端偶爾冒出金色的煙
        if (Ready)
        {
            wispTimer -= dt;
            if (wispTimer <= 0f)
            {
                wispTimer = Random.Range(0.12f, 0.3f);
                motes.Add(new Mote
                {
                    pos = new Vector2(X + Slant * 0.5f + W * Random.Range(0.55f, 1f), Y + Random.Range(0f, 2f)),
                    vel = new Vector2(Random.Range(4f, 14f), Random.Range(-18f, -9f)),
                    life = Random.Range(0.8f, 1.4f), r0 = 1.2f, r1 = Random.Range(3f, 5f),
                    color = new Color(Gold.r, Gold.g, Gold.b, 0.3f), gas = true,
                });
            }
        }
        for (int i = motes.Count - 1; i >= 0; i--)
        {
            var m = motes[i];
            m.age += dt;
            if (m.age >= m.life) { motes.RemoveAt(i); continue; }
            if (m.gas)
            {
                m.vel *= Mathf.Exp(-dt * 1.2f);
                m.vel.y -= 6f * dt;
                m.vel.x += Mathf.Sin(t * 2f + m.pos.y * 0.2f) * 10f * dt;
            }
            else m.vel.y += 380f * dt;
            m.pos += m.vel * dt;
            motes[i] = m;
        }
    }

    void Hook()
    {
        Unhook();
        health = PlayerHealth.Find();
        if (health == null) return;
        combat = health.GetComponent<PlayerCombat>();
        if (combat != null) combat.OnDealtHit += OnDealtHit;
    }

    void Unhook()
    {
        if (combat != null) combat.OnDealtHit -= OnDealtHit;
        combat = null; health = null;
    }

    void OnDealtHit(float damage, IDamageable target)
    {
        if (PlayerCombat.ReportingSkillHit) return;   // 技能打中的不算
        if (PlayerCombat.ReportingNoGauge) return;    // 一般招式超過這次可以累積的格數（繞背斬、弓的連擊技最多兩格）
        if (target != null && (target.IsDead && damage <= 0f)) return;
        Gain(damage <= 0f && target == null ? PlainHitGain : GainFor(damage));
    }

    // ---------------- 畫面 ----------------

    void OnGUI()
    {
        if (health == null || health.IsDead || GameUI.OverlayOpen || VitalsHud.Hidden) return;
        if (Event.current.type != EventType.Repaint) return;
        if (RangeInputSettings.IsRange(health)) return;   // 靶場不顯示
        mat.SetPass(0);
        GL.PushMatrix();
        GameUI.HudPixelMatrix();   // 跟血條一起照螢幕大小放大
        GL.Begin(GL.TRIANGLES);
        Draw(Time.unscaledTime);
        GL.End();
        GL.PopMatrix();
        DrawReadyLine(Time.unscaledTime);
    }

    // 集滿的那一刻：畫面下方一行字幕
    const string ReadyLine = "感受到力量……已經準備好了。";
    const float ReadyLineTime = 3.2f, ReadyRevealTime = 0.7f, ReadyFadeTime = 0.6f;
    GUIStyle readyStyle;

    void DrawReadyLine(float t)
    {
        float since = t - filledAt;
        if (!Ready || since < 0f || since > ReadyLineTime) return;
        float alpha = Mathf.Clamp01(since / 0.25f) * Mathf.Clamp01((ReadyLineTime - since) / ReadyFadeTime);
        int n = Mathf.Clamp(Mathf.CeilToInt(ReadyLine.Length * Mathf.Clamp01(since / ReadyRevealTime)), 0, ReadyLine.Length);
        if (n == 0 || alpha <= 0f) return;
        string shown = ReadyLine.Substring(0, n);
        float w = Screen.width, h = Screen.height;
        readyStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = false };
        readyStyle.font = MenuSkin.Font;   // 選單 / 開場字幕的字型（沒有的話維持預設）
        readyStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * 0.034f, 18f, 40f));
        // 放在畫面下方、操作說明和拉索提示的上面
        var r = new Rect(0f, h * 0.78f, w, h * 0.07f);
        var prev = GUI.color;
        GUI.color = Color.white;
        readyStyle.normal.textColor = new Color(0.08f, 0.05f, 0.03f, 0.55f * alpha);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * 2f, r.y + dy * 2f, r.width, r.height), shown, readyStyle);
        readyStyle.normal.textColor = new Color(1f, 0.93f, 0.74f, alpha);   // 米白偏一點金（跟集滿的金色同一系）
        GUI.Label(r, shown, readyStyle);
        GUI.color = prev;
    }

    void Draw(float t)
    {
        float denied = Mathf.Clamp01(1f - (t - deniedAt) / .6f);
        float flashRed = denied * Mathf.Abs(Mathf.Sin(t * 25f));
        bool ready = Ready;
        float pulse = ready ? .5f + .5f * Mathf.Sin(t * 3.2f) : 0f;   // 集滿：慢慢地一明一暗（不刺眼）
        Color frame = Color.Lerp(Frame, new Color(1f, .25f, .2f, 1f), flashRed);
        if (ready) frame = Color.Lerp(frame, new Color(Gold.r * .8f, Gold.g * .7f, Gold.b * .45f, 1f), .35f + .3f * pulse);
        Para(X, Y, W, H, Slant, 2.5f, frame);
        Para(X, Y, W, H, Slant, 1.2f, FrameInner);
        Para(X, Y, W, H, Slant, 0f, Empty);

        // 墨：橫的切成幾列、直的切成小段；右端（液面）是波浪，顏色上亮下暗、光澤往右流
        float level = Mathf.Clamp01(shown);
        if (level > .002f) InkFill(level, t, ready, pulse);

        // 竹節：九道淡淡的刻線（十格集滿）
        for (int i = 1; i < HitsToFill; i++)
        {
            float x = W * i / HitsToFill;
            Quad(new Vector2(X + Slant + x, Y), new Vector2(X + Slant + x + 1f, Y), new Vector2(X + x + 1f, Y + H), new Vector2(X + x, Y + H), Notch);
        }
        // 拿長槍：大招只要 7 成，在 7 成的地方畫一道金色的刻線
        if (Cost < .999f)
        {
            float x = W * Cost;
            var mark = new Color(Gold.r, Gold.g, Gold.b, ready ? .95f : .7f);
            Quad(new Vector2(X + Slant + x - .5f, Y - 1.5f), new Vector2(X + Slant + x + 1.5f, Y - 1.5f), new Vector2(X + x + 1.5f, Y + H + 1.5f), new Vector2(X + x - .5f, Y + H + 1.5f), mark);
        }
        // 外框內側的細線（玻璃管的反光，跟血條一樣）
        float hs = Slant * 1f / H;
        Para(X + Slant - hs, Y, W, 1f, hs, 0f, new Color(1f, .9f, .75f, .07f));

        if (ready)
        {
            // 剛集滿的那一下：整條亮一下金光
            float flash = Mathf.Clamp01(1f - (t - filledAt) / .5f);
            if (flash > 0f) Para(X, Y, W, H, Slant, 1f, new Color(Gold.r, Gold.g, Gold.b, .55f * flash));
        }
        DrawMotes();
    }

    void InkFill(float level, float t, bool ready, float pulse)
    {
        const int rows = 4;
        for (int r = 0; r < rows; r++)
        {
            float v0 = (float)r / rows, v1 = (float)(r + 1) / rows;
            float y0 = Y + v0 * H, y1 = Y + v1 * H;
            float sl0 = Slant * (1f - v0), sl1 = Slant * (1f - v1);
            float xa0 = X + sl0, xa1 = X + sl1;
            float xb0 = X + sl0 + W * level + Edge(y0, t, wave, level), xb1 = X + sl1 + W * level + Edge(y1, t, wave, level);
            if (level >= .999f) { xb0 = X + sl0 + W; xb1 = X + sl1 + W; }
            xb0 = Mathf.Max(xb0, xa0); xb1 = Mathf.Max(xb1, xa1);
            int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(xb0 - xa0, xb1 - xa1) / 6f));
            for (int c = 0; c < cols; c++)
            {
                float u0 = (float)c / cols, u1 = (float)(c + 1) / cols;
                Vector2 p00 = new Vector2(Mathf.Lerp(xa0, xb0, u0), y0), p10 = new Vector2(Mathf.Lerp(xa0, xb0, u1), y0);
                Vector2 p01 = new Vector2(Mathf.Lerp(xa1, xb1, u0), y1), p11 = new Vector2(Mathf.Lerp(xa1, xb1, u1), y1);
                Quad4(p00, p10, p11, p01, InkColor(p00, v0, t, ready, pulse), InkColor(p10, v0, t, ready, pulse),
                      InkColor(p11, v1, t, ready, pulse), InkColor(p01, v1, t, ready, pulse));
            }
            // 液面一條亮線
            if (level < .999f)
                Quad(new Vector2(xb0 - 1.2f, y0), new Vector2(xb0, y0), new Vector2(xb1, y1), new Vector2(xb1 - 1.2f, y1), new Color(.6f, .72f, .9f, .25f + .25f * wave));
        }
    }

    /// <summary>液面邊緣的位移（跟血條同一條公式，幅度小一點：這條比較細）</summary>
    static float Edge(float y, float t, float wave, float level)
    {
        float big = wave * 3.5f * Mathf.Sin(y * .7f + t * 15f) * (.6f + .4f * Mathf.Sin(t * 5.3f + level * 9f));
        float idle = .6f * Mathf.Sin(y * .5f + t * 3.1f) + .35f * Mathf.Sin(y * 1.1f - t * 4.7f);
        return big + idle;
    }

    static Color InkColor(Vector2 p, float v, float t, bool ready, float pulse)
    {
        Color c = Color.Lerp(InkBright, InkDeep, Mathf.SmoothStep(0f, 1f, v));
        float flow = Mathf.Sin(p.x * .05f - t * 2.1f + p.y * .3f) * .5f + .5f;
        c = Color.Lerp(c, InkSheen, Mathf.Pow(flow, 6f) * (1f - v) * .22f);
        if (ready) c = Color.Lerp(c, Gold, (.12f + .12f * pulse) * (1f - v * .6f));   // 集滿：墨面泛起淡金色
        c.a = 1f;
        return c;
    }

    void DrawMotes()
    {
        foreach (var m in motes)
        {
            float k = m.age / m.life;
            Color c = m.color;
            if (m.gas)
            {
                c.a *= Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 6f)) * (1f - k);
                Blob(m.pos, Mathf.Lerp(m.r0, m.r1, Mathf.Sqrt(k)), c);
            }
            else
            {
                c.a = 1f - k * k;
                Blob(m.pos, Mathf.Lerp(m.r0, m.r1, k) * 1.4f, c, true);
            }
        }
    }

    static void Para(float x, float y, float w, float h, float slant, float grow, Color c)
    {
        float k = slant / Mathf.Max(0.01f, h), g = grow;
        Vector2 tl = new Vector2(x + k * (h + g) - g, y - g), tr = new Vector2(x + w + k * (h + g) + g, y - g);
        Vector2 br = new Vector2(x + w - k * g + g, y + h + g), bl = new Vector2(x - k * g - g, y + h + g);
        Quad(tl, tr, br, bl, c);
    }

    static void Blob(Vector2 c, float r, Color col, bool solid = false)
    {
        const int n = 12;
        Color edge = new Color(col.r, col.g, col.b, solid ? col.a : 0f);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            GL.Color(col); GL.Vertex3(c.x, c.y, 0f);
            GL.Color(edge); GL.Vertex3(c.x + Mathf.Cos(a0) * r, c.y + Mathf.Sin(a0) * r, 0f);
            GL.Color(edge); GL.Vertex3(c.x + Mathf.Cos(a1) * r, c.y + Mathf.Sin(a1) * r, 0f);
        }
    }

    static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
    {
        GL.Color(col);
        GL.Vertex3(a.x, a.y, 0f); GL.Vertex3(b.x, b.y, 0f); GL.Vertex3(c.x, c.y, 0f);
        GL.Vertex3(a.x, a.y, 0f); GL.Vertex3(c.x, c.y, 0f); GL.Vertex3(d.x, d.y, 0f);
    }

    static void Quad4(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        GL.Color(ca); GL.Vertex3(a.x, a.y, 0f); GL.Color(cb); GL.Vertex3(b.x, b.y, 0f); GL.Color(cc); GL.Vertex3(c.x, c.y, 0f);
        GL.Color(ca); GL.Vertex3(a.x, a.y, 0f); GL.Color(cc); GL.Vertex3(c.x, c.y, 0f); GL.Color(cd); GL.Vertex3(d.x, d.y, 0f);
    }
}

/// <summary>
/// 技能對特定強敵的傷害上限：一次技能（一次施放）對百足駭骨最多打掉牠 MaxFraction（30%）的最大血量，
/// 剩下的要靠普攻。技能每次對敵人造成傷害都經過 Deal()；普攻不經過這裡。
/// </summary>
public static class SkillDamageCap
{
    /// <summary>一次技能最多打掉最大血量的多少</summary>
    public const float MaxFraction = .3f;

    static readonly Dictionary<Object, Dictionary<BossHealth, float>> dealt = new Dictionary<Object, Dictionary<BossHealth, float>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => dealt.Clear();

    /// <summary>新的一次施放開始（caster = 放技能的元件）：重新計算這次打掉多少</summary>
    public static void BeginCast(Object caster)
    {
        if (caster != null) dealt[caster] = new Dictionary<BossHealth, float>();
    }

    public static void EndCast(Object caster) => dealt.Remove(caster);

    /// <summary>
    /// 技能造成傷害：對有上限的強敵，這次施放累計不能超過最大血量的 30%（超過的部分不算，打滿了就完全不扣）。
    /// 回傳真正造成的傷害（0 = 沒打）。
    /// </summary>
    public static float Deal(Object caster, IDamageable target, float amount, Vector3 point)
    {
        if (target == null || amount <= 0f || target.IsDead || BossHealth.IsUntouchable(target)) return 0f;
        amount *= WeaponMastery.CurrentScale;   // 武器精熟度：技能也吃（傳進來的都是還沒乘過武器倍率的傷害）；強敵 30% 上限照舊
        var boss = Capped(target);
        if (boss != null && caster != null)
        {
            if (!dealt.TryGetValue(caster, out var perBoss)) dealt[caster] = perBoss = new Dictionary<BossHealth, float>();
            perBoss.TryGetValue(boss, out float done);
            float room = boss.maxHealth * MaxFraction - done;
            if (room <= .01f) { StunIfCentipede(target); return 0f; }   // 打滿 30% 不扣血，但還是會僵持
            amount = Mathf.Min(amount, room);
            perBoss[boss] = done + amount;
        }
        target.TakeDamage(amount, point);
        StunIfCentipede(target);
        return amount;
    }

    /// <summary>大招打中百足駭骨（本體或分身）：僵持 StunSeconds 秒，期間不能動、不能放技能，蝙蝠也不攻擊</summary>
    public const float StunSeconds = 1f;

    static void StunIfCentipede(IDamageable target)
    {
        if (!(target is Component c) || c == null) return;
        var ai = c.GetComponentInParent<SkeletonCentipedeBossAI>();
        if (ai != null) ai.SkillStun(StunSeconds);
    }

    /// <summary>這個目標是不是有技能傷害上限的強敵（目前：百足駭骨本體；分身不算）</summary>
    static BossHealth Capped(IDamageable target)
    {
        if (!(target is Component c) || c == null) return null;
        var boss = c as BossHealth ?? c.GetComponentInParent<BossHealth>();
        if (boss == null) return null;
        // 三階段的分身不設上限（技能可以整條打掉），只有本體有 30% 上限
        return boss.TryGetComponent(out SkeletonCentipedeBossAI ai) && !ai.IsClone ? boss : null;
    }
}

/// <summary>一次招式最多累積幾格技能條（同一招射出去的好幾支箭共用一個）</summary>
public sealed class GaugeBudget
{
    public int Left;
    public GaugeBudget(int hits) { Left = hits; }
    /// <summary>這一下還可以累積嗎（可以的話用掉一格）</summary>
    public bool Take() { if (Left <= 0) return false; Left--; return true; }
}
