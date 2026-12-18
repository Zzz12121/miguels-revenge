using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 打倒黑龍之後找女書生：對話選項多一個「把整個故事說給我聽」，她配著六幅水墨畫從頭講一遍。
///   其一～其四 = 祠堂牆上的四幅古畫（村長家後院大門 DojoGate.slides 用的那四張）
///   其五、其六 = Resources/StoryPaintings 的「道場論劍」「眾志斬龍」（generate_paintings.py --story 做的）
/// 講的時候遊戲暫停、玩家不能動；空白鍵 / Enter / 左鍵 / E / 手把 A 下一句（字還在跑就先整句顯示），右鍵 / 手把 B 收起來。
/// 不用 Esc：Esc 會打開暫停選單，選單開著時這裡什麼都不做，關掉之後接著講。
/// </summary>
public class ScholarTale : MonoBehaviour
{
    public const string Speaker = "女書生";
    const string HeardFlag = "scholarTale.heard";

    struct Page
    {
        public string title;
        public string[] lines;
        public Page(string title, params string[] lines) { this.title = title; this.lines = lines; }
    }

    // 祠堂的畫上寫的是傳說（道人不敵、黑衣人搶走遺體），女書生講的是真正發生的事
    static readonly Page[] Pages =
    {
        new Page("其一　海上鬥龍",
            "這是祠堂裡的第一幅畫。很多年前，海上來了一條黑龍。",
            "一開始只是偶爾一場暴雨；後來雨整年都沒停過，田淹了，船也出不了海。",
            "村裡的人去求一位路過的道人——玄清道人。他站上浪頭，一劍把黑龍逼進了海底。"),
        new Page("其二　與民同醉",
            "村子擺了好幾天的酒謝他。他喝醉了，笑著說要在這裡終老。",
            "可是龍走了沒多久，地底竄出了百足。田裡一年接著一年欠收，大家又開始挨餓。"),
        new Page("其三　百足現世",
            "畫上寫著：道人力戰百足，終究不敵。——那不是真的。",
            "百足其實快被他打倒了。就在最後一刻，黑龍回來了，直直撲向村子。",
            "他這才明白：那條龍，是衝著他來的。"),
        new Page("其四　黑衣奪骸",
            "所以他把百足趕到孤島，自己躲進一幅畫裡。龍找不到他，就再也沒來過。",
            "至於黑衣人……根本沒有什麼黑衣人。他只是不想再待在村子裡，怕把龍引回來。",
            "後來他在道場收徒，盼著有人能陪他打倒那條龍。我、藥師、武僧、老漁夫、鐵匠家的丫頭都跟他過過招——每個人，都只差一根稻草。"),
        new Page("其五　道場論劍",
            "直到你來了，米格爾。",
            "道場、孤島、畫裡——你一次又一次跟他過招。每打倒他一次，天就暗一點，大家都怕又回到從前。",
            "可是他終於點頭了：這一次，帶大家一起出海。"),
        new Page("其六　眾志斬龍",
            "那天我們全到了海邊。老漁夫的魚叉、鐵匠的箭、藥師的藥、武僧的棍，還有道人的掌。",
            "黑龍只剩一口氣的時候，又怒吼著站了起來。可是沒有一個人往後退。",
            "然後你跳了起來，一刀——",
            "《漁村誌》的最後一頁，我是這樣寫的：「這一天，村子重見天日。」"),
    };

    public static bool Active { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Active = false;

    // ---------------------------------------------------------------- 對話選項（BossRematch.SetupVillage 在 VillageChatter.Install 之後呼叫）

    public static void Install()
    {
        foreach (var npc in Object.FindObjectsByType<MerchantNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (npc == null || npc.speakerName != Speaker) continue;
            var n = npc;
            var original = n.choiceProvider;
            n.choiceProvider = () =>
            {
                var inner = original?.Invoke();
                if (!FinalGathering.Won) return inner;
                bool heard = StoryProgress.Has(HeardFlag);
                var options = new System.Collections.Generic.List<string> { heard ? "再說一次那個故事" : "把整個故事說給我聽" };
                if (inner != null && inner.options != null) options.AddRange(inner.options);
                else options.Add("沒事了");
                return new DialogueChoice
                {
                    question = inner?.question ?? "還想聊點什麼？",
                    options = options.ToArray(),
                    onPick = i =>
                    {
                        if (i == 0)
                        {
                            Begin(n);
                            return new[] { heard ? "好，再說一次。這次你可要記牢了。" : "好。坐下吧——這個故事，要從那場下不停的雨說起。" };
                        }
                        return inner != null ? inner.onPick?.Invoke(i - 1) : null;
                    },
                };
            };
        }
    }

    /// <summary>等女書生把這句講完（對話結束）再翻開畫卷</summary>
    static void Begin(MerchantNPC npc)
    {
        if (Active) return;
        var go = new GameObject("ScholarTale");
        var t = go.AddComponent<ScholarTale>();
        t.npc = npc;
        Active = true;
    }

    // ---------------------------------------------------------------- 畫卷

    const float FadeIn = 0.7f, FadeOut = 0.7f, Cross = 0.9f, CharsPerSecond = 26f, InputDelay = 0.45f;

    MerchantNPC npc;
    Texture2D[] paintings;
    ThirdPersonController controller;
    PlayerHealth playerHealth;
    bool open;
    float openTime, closeTime = -1f, prevTimeScale = 1f, slideTime, lineTime;
    int page, line, prevPage = -1;
    GUIStyle titleStyle, nameStyle, textStyle, hintStyle;

    void Start() => playerHealth = PlayerHealth.Find();

    void Update()
    {
        if (!open)
        {
            // 對話還沒結束：等她把這句講完（人不見了 / 玩家倒下就不翻開）
            if (npc == null || (playerHealth != null && playerHealth.IsDead)) { Finish(); return; }
            if (npc.InConversation) return;
            Open();
            return;
        }
        if (GameUI.OverlayOpen) return;
        Time.timeScale = 0f;
        if (closeTime >= 0f)
        {
            if (Time.unscaledTime - closeTime >= FadeOut) Finish();
            return;
        }
        if (Time.unscaledTime - openTime < InputDelay) return;

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool next = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                 || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                 || InputBindings.Pressed(GameAction.Interact) || PadInput.ConfirmPressed;
        bool skip = (mouse != null && mouse.rightButton.wasPressedThisFrame) || PadInput.CancelPressed;
        if (skip) { BeginClose(); return; }
        if (next) Next();
    }

    void Open()
    {
        open = true;
        openTime = slideTime = lineTime = Time.unscaledTime;
        page = line = 0;
        prevPage = -1;
        playerHealth = PlayerHealth.Find();
        controller = playerHealth != null ? playerHealth.GetComponent<ThirdPersonController>() : null;
        prevTimeScale = CombatHitStop.CaptureTimeScale();
        Time.timeScale = 0f;
        if (controller != null)
        {
            controller.LockActions();
            controller.inputEnabled = false;
        }
        paintings = LoadPaintings();
        StoryProgress.Set(HeardFlag);
        GameAudio.Play("SFX/RPG/bookOpen", Vector3.zero, 0.7f, 0.85f, 0f, 0f);
        Narrate();
    }

    void Narrate() => DialogueVoice.Speak(Pages[page].lines[line], npc ? npc.transform.position : Vector3.zero);

    static Texture2D[] LoadPaintings()
    {
        var result = new Texture2D[Pages.Length];
        var gate = Object.FindAnyObjectByType<DojoGate>(FindObjectsInactive.Include);
        if (gate != null && gate.slides != null)
            for (int i = 0; i < 4 && i < gate.slides.Length; i++) result[i] = gate.slides[i];
        result[4] = Resources.Load<Texture2D>("StoryPaintings/P5_Duel");
        result[5] = Resources.Load<Texture2D>("StoryPaintings/P6_DragonSlain");
        return result;
    }

    void Next()
    {
        string text = Pages[page].lines[line];
        if (Revealed(text) < text.Length) { lineTime = -999f; return; } // 字還在跑：先整句顯示
        if (line + 1 < Pages[page].lines.Length)
        {
            line++;
            lineTime = Time.unscaledTime;
            GameAudio.Play("SFX/RPG/bookFlip1", Vector3.zero, 0.25f, 1.2f, 0.1f, 0f);
            Narrate();
            return;
        }
        if (page + 1 < Pages.Length)
        {
            prevPage = page;
            page++;
            line = 0;
            slideTime = lineTime = Time.unscaledTime;
            GameAudio.Play("SFX/RPG/bookFlip1", Vector3.zero, 0.55f, 0.9f, 0.1f, 0f);
            Narrate();
            return;
        }
        BeginClose();
    }

    int Revealed(string text) => Mathf.Min(text.Length, Mathf.FloorToInt((Time.unscaledTime - lineTime) * CharsPerSecond));

    void BeginClose()
    {
        if (closeTime >= 0f) return;
        closeTime = Time.unscaledTime;
        DialogueVoice.Stop();
        GameAudio.Play("SFX/RPG/bookClose", Vector3.zero, 0.6f, 0.95f, 0f, 0f);
    }

    /// <summary>還原時間、讓玩家能動，刪掉自己</summary>
    void Finish()
    {
        if (open)
        {
            open = false;
            InputBindings.SuppressActionsThisFrame();
            Time.timeScale = prevTimeScale;
            if (controller != null)
            {
                controller.UnlockActions();
                controller.SuppressJump(0.3f);
                if (playerHealth == null || !playerHealth.IsDead) controller.inputEnabled = true;
            }
        }
        Active = false;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (open && closeTime < 0f) DialogueVoice.Stop();
        if (open) { open = false; Time.timeScale = prevTimeScale; if (controller != null) { controller.UnlockActions(); controller.inputEnabled = true; } }
        Active = false;
    }

    // ---------------------------------------------------------------- 畫面：深色的底、畫慢慢放大、底下女書生的旁白（一個字一個字出來）

    static readonly Color Cream = new Color(0.96f, 0.92f, 0.82f);

    void OnGUI()
    {
        if (!open || GameUI.OverlayOpen) return;
        GUI.depth = -1160;
        float s = Mathf.Max(0.6f, Screen.height / 1080f);
        var font = MenuSkin.Font;
        titleStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        nameStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
        textStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
        hintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight };
        foreach (var st in new[] { titleStyle, nameStyle, textStyle, hintStyle })
        {
            if (font != null) st.font = font;
            st.normal.textColor = Color.white;
        }
        titleStyle.fontSize = Mathf.RoundToInt(34 * s);
        nameStyle.fontSize = Mathf.RoundToInt(26 * s);
        textStyle.fontSize = Mathf.RoundToInt(30 * s);
        hintStyle.fontSize = Mathf.RoundToInt(18 * s);

        float now = Time.unscaledTime;
        float a = closeTime >= 0f ? 1f - Mathf.Clamp01((now - closeTime) / FadeOut) : Mathf.Clamp01((now - openTime) / FadeIn);
        var prev = GUI.color;

        // 底：墨色，鋪一層淡淡的紙紋
        GUI.color = new Color(0.05f, 0.035f, 0.02f, 0.97f * a);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        var paper = MenuSkin.Paper;
        if (paper != null)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.07f * a);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), paper, ScaleMode.ScaleAndCrop);
        }

        // 畫：換頁時跟上一張交疊
        float k = Mathf.Clamp01((now - slideTime) / Cross);
        var area = new Rect(Screen.width * 0.08f, Screen.height * 0.1f, Screen.width * 0.84f, Screen.height * 0.6f);
        if (prevPage >= 0 && k < 1f) DrawPainting(prevPage, area, a * (1f - k), now - slideTime + 8f);
        DrawPainting(page, area, a * (prevPage >= 0 ? k : 1f), now - slideTime);

        // 標題（其一　海上鬥龍）：底下刷一筆朱紅
        var brush = MenuSkin.BrushStroke;
        var titleRect = new Rect(0f, Screen.height * 0.025f, Screen.width, 48f * s);
        if (brush != null)
        {
            GUI.color = new Color(MenuSkin.Cinnabar.r, MenuSkin.Cinnabar.g, MenuSkin.Cinnabar.b, 0.55f * a * k);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 150f * s, titleRect.yMax - 18f * s, 300f * s, 20f * s), brush, ScaleMode.StretchToFill);
        }
        Outlined(titleRect, Pages[page].title, titleStyle, new Color(Cream.r, Cream.g, Cream.b, a * k), s);

        // 旁白
        float boxW = Mathf.Min(Screen.width * 0.78f, 1400f * s);
        var box = new Rect((Screen.width - boxW) * 0.5f, Screen.height * 0.74f, boxW, Screen.height * 0.2f);
        GUI.color = new Color(MenuSkin.Cinnabar.r, MenuSkin.Cinnabar.g, MenuSkin.Cinnabar.b, 0.9f * a);
        GUI.DrawTexture(new Rect(box.x, box.y + 8f * s, 4f * s, 30f * s), Texture2D.whiteTexture);
        Outlined(new Rect(box.x + 14f * s, box.y, box.width, 44f * s), Speaker, nameStyle, new Color(0.93f, 0.62f, 0.5f, a), s);
        string text = Pages[page].lines[line];
        Outlined(new Rect(box.x + 14f * s, box.y + 46f * s, box.width - 14f * s, box.height - 46f * s),
            text.Substring(0, Revealed(text)), textStyle, new Color(Cream.r, Cream.g, Cream.b, a), s);

        // 右下：第幾幅、按鍵
        string keys = PadInput.UsingPadRecently ? "Ⓐ 繼續　Ⓑ 收起" : $"空白鍵 / [{InputBindings.DisplayName(GameAction.Interact)}] 繼續　右鍵 收起";
        GUI.color = new Color(1f, 1f, 1f, 0.55f * a);
        GUI.Label(new Rect(0f, 0f, Screen.width - 28f * s, Screen.height - 20f * s), $"{page + 1} / {Pages.Length}　　{keys}", hintStyle);
        GUI.color = prev;
    }

    void DrawPainting(int i, Rect area, float alpha, float age)
    {
        var tex = paintings != null && i < paintings.Length ? paintings[i] : null;
        if (tex == null || alpha <= 0f) return;
        float aspect = tex.width / (float)Mathf.Max(1, tex.height);
        float w = Mathf.Min(area.width, area.height * aspect), h = w / aspect;
        float zoom = 1f + 0.06f * (1f - Mathf.Exp(-Mathf.Max(0f, age) / 14f)); // 慢慢放大一點點
        w *= zoom;
        h *= zoom;
        var r = new Rect(area.center.x - w * 0.5f, area.center.y - h * 0.5f, w, h);
        // 一圈墨色的細框
        GUI.color = new Color(0f, 0f, 0f, 0.6f * alpha);
        GUI.DrawTexture(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
    }

    /// <summary>奶油色的字、黑色描邊（跟開場字幕一樣）</summary>
    static void Outlined(Rect r, string text, GUIStyle style, Color color, float s)
    {
        if (string.IsNullOrEmpty(text) || color.a <= 0f) return;
        float o = Mathf.Max(1f, 2f * s);
        GUI.color = new Color(0f, 0f, 0f, 0.85f * color.a);
        GUI.Label(new Rect(r.x - o, r.y, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x + o, r.y, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x, r.y - o, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x, r.y + o, r.width, r.height), text, style);
        GUI.color = color;
        GUI.Label(r, text, style);
    }
}
