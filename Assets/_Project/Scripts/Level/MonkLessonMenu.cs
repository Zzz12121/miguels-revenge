using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 跟僧侶修行最後選的能力（MonkLessonCutscene 打開）：破紙上三張布卡，數字鍵 1 ~ 3、手把十字鍵或滑鼠點選。
///   - 還沒選過能力路線（沒撿過沙漠的第一株能力植物）：跑速 / 攻擊力 / 最大生命三選一，選了就是路線（跟植物一樣）
///   - 選過路線：從這條路線的 6 個進階能力裡抽；另外有一半的機會混進一張「另外兩種基礎能力」之一
///     （沒選的那兩條路線的基礎提升，每種只能學一次，記在 StoryProgress 的 lesson.basic.Speed / Power / Health）。
///     進階能力都拿完了就只剩基礎能力可以選
/// 效果跟能力植物一樣（數值都在 PlayerPerks.Basic*）：直接加在玩家身上（PlayerState 存檔時一起存），右上角的能力清單多一行「修行　跑速 +12%」。
/// </summary>
public sealed class MonkLessonMenu : MonoBehaviour
{
    public const float SpeedBonus = PlayerPerks.BasicSpeedBonus, AttackBonus = PlayerPerks.BasicAttackBonus, HealthBonus = PlayerPerks.BasicHealthBonus;
    /// <summary>選過路線之後，每次修行混進一張「另外兩種基礎能力」的機會</summary>
    public const float ExtraBasicChance = 0.5f;

    struct Card
    {
        public string title, detail;
        public PlayerPerks.Perk perk;
        /// <summary>None = 進階能力；其他 = 這條路線的基礎提升</summary>
        public PlayerPerks.Path basic;
    }

    readonly List<Card> cards = new List<Card>();
    PlayerHealth health;
    PlayerPerks perks;
    ThirdPersonController controller;
    ThirdPersonCamera cam;
    float prevTimeScale = 1f;
    bool open;
    [System.NonSerialized] GUIStyle detailStyle, nameStyle;

    public static string BasicFlag(PlayerPerks.Path p) => "lesson.basic." + p;
    public static string PathTitle(PlayerPerks.Path p) => p == PlayerPerks.Path.Speed ? "跑速" : p == PlayerPerks.Path.Power ? "攻擊力" : "最大生命";
    public static string BasicText(PlayerPerks.Path p) =>
        p == PlayerPerks.Path.Speed ? $"跑速 +{SpeedBonus * 100f:0}%" : p == PlayerPerks.Path.Power ? $"攻擊力 +{AttackBonus * 100f:0}%" : $"最大生命 +{HealthBonus:0}";

    static readonly PlayerPerks.Path[] Paths = { PlayerPerks.Path.Speed, PlayerPerks.Path.Power, PlayerPerks.Path.Health };

    /// <summary>修行學過的「另外兩種基礎能力」（右上角的能力清單用）</summary>
    public static IEnumerable<PlayerPerks.Path> LearnedBasics()
    {
        foreach (var p in Paths) if (StoryProgress.Has(BasicFlag(p))) yield return p;
    }

    /// <summary>還能學的基礎能力：不是自己的路線、也還沒在修行學過</summary>
    static List<PlayerPerks.Path> OtherBasics(PlayerPerks perks)
    {
        var list = new List<PlayerPerks.Path>();
        if (perks == null || perks.UpgradePath == PlayerPerks.Path.None) return list;
        foreach (var p in Paths)
            if (p != perks.UpgradePath && !StoryProgress.Has(BasicFlag(p))) list.Add(p);
        return list;
    }

    /// <summary>還有東西可以學（還沒選路線、這條路線的進階能力還沒拿完，或另外兩種基礎能力還沒學完）</summary>
    public static bool CanLearn(PlayerPerks perks)
    {
        if (perks == null) return false;
        if (perks.UpgradePath == PlayerPerks.Path.None) return true;
        return perks.RollOptions(perks.UpgradePath, 6).Length > 0 || OtherBasics(perks).Count > 0;
    }

    /// <summary>打開選單（遊戲暫停）；選完這個物件會自己刪掉。沒東西可學回傳 null</summary>
    public static GameObject Open()
    {
        var hp = PlayerHealth.Find();
        if (hp == null) return null;
        var perks = PlayerPerks.For(hp.gameObject);
        if (!CanLearn(perks)) return null;
        var go = new GameObject("修行（MonkLessonMenu）");
        var menu = go.AddComponent<MonkLessonMenu>();
        menu.health = hp;
        menu.perks = perks;
        menu.controller = hp.GetComponent<ThirdPersonController>();
        menu.Build();
        if (menu.cards.Count == 0) { Destroy(go); return null; }
        menu.Show();
        return go;
    }

    void Build()
    {
        cards.Clear();
        if (perks.UpgradePath == PlayerPerks.Path.None)
        {
            foreach (var p in Paths) cards.Add(BasicCard(p));
            return;
        }
        foreach (var o in perks.RollOptions(perks.UpgradePath, 3))
            cards.Add(new Card { title = o.title, detail = o.detail, perk = o.perk, basic = PlayerPerks.Path.None });
        var others = OtherBasics(perks);
        if (others.Count == 0) return;
        if (cards.Count == 0)
        {
            foreach (var p in others) cards.Add(BasicCard(p));
            return;
        }
        if (cards.Count >= 3 && Random.value > ExtraBasicChance) return;
        var pick = BasicCard(others[Random.Range(0, others.Count)]);
        if (cards.Count >= 3) cards[cards.Count - 1] = pick;
        else cards.Add(pick);
    }

    static Card BasicCard(PlayerPerks.Path p)
    {
        string amount = p == PlayerPerks.Path.Speed ? $"+{SpeedBonus * 100f:0}%" : p == PlayerPerks.Path.Power ? $"+{AttackBonus * 100f:0}%" : $"+{HealthBonus:0}";
        return new Card { title = PathTitle(p), detail = amount + "\n（基礎能力）", basic = p };
    }

    void Show()
    {
        open = true;
        VictoryBanner.HideCurrent();
        prevTimeScale = CombatHitStop.CaptureTimeScale();
        Time.timeScale = 0f;
        if (controller != null) controller.inputEnabled = false;
        cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.enabled = false;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        GameAudio.Play("SFX/RPG/metalClick", health.transform.position, 0.9f, 1.2f, 0f, 0.3f);
    }

    void Update()
    {
        if (!open) return;
        var kb = Keyboard.current;
        int pad = PadInput.NumberPressed;
        if (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) || pad == 1) Choose(0);
        else if (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) || pad == 2) Choose(1);
        else if (kb != null && (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) || pad == 3) Choose(2);
    }

    void Choose(int index)
    {
        if (!open || index < 0 || index >= cards.Count) return;
        var c = cards[index];
        string result;
        bool basic = c.basic != PlayerPerks.Path.None;
        if (basic)
        {
            result = ApplyBasic(c.basic);
            if (perks.UpgradePath == PlayerPerks.Path.None)
            {
                perks.UpgradePath = c.basic;
                perks.BasicUpgrade = result;
            }
            else StoryProgress.Set(BasicFlag(c.basic));
        }
        else result = perks.Grant(c.perk);

        open = false;
        InputBindings.SuppressActionsThisFrame();
        Time.timeScale = prevTimeScale;
        if (controller != null) controller.inputEnabled = true;
        if (cam != null) cam.enabled = true;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        GameAudio.Play("SFX/RPG/handleCoins", health.transform.position, 1f, 1f);
        VictoryBanner.ShowSmall(basic ? "修行・基礎能力" : "修行・進階能力", result, new Color(0.5f, 1f, 0.6f));
        Destroy(gameObject);
    }

    string ApplyBasic(PlayerPerks.Path p)
    {
        switch (p)
        {
            case PlayerPerks.Path.Speed:
                if (controller != null) { controller.walkSpeed *= 1f + SpeedBonus; controller.sprintSpeed *= 1f + SpeedBonus; }
                break;
            case PlayerPerks.Path.Power:
                var combat = health.GetComponent<PlayerCombat>();
                if (combat != null) combat.damageMultiplier += AttackBonus;
                break;
            default:
                health.IncreaseMaxHealth(HealthBonus);
                break;
        }
        return BasicText(p);
    }

    void OnDestroy()
    {
        if (!open) return;
        // 選到一半換場景：還原
        Time.timeScale = prevTimeScale;
        if (controller != null) controller.inputEnabled = true;
        if (cam != null) cam.enabled = true;
    }

    void OnGUI()
    {
        if (!open) return;
        GUI.depth = -1500;
        detailStyle ??= new GUIStyle(GameUI.Body) { fontSize = 18, alignment = TextAnchor.UpperCenter, wordWrap = true };
        nameStyle ??= new GUIStyle(GameUI.Title) { fontSize = 24 };

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        const float w = 240f, h = 220f, gap = 24f;
        int n = cards.Count;
        float panelW = Mathf.Max(3, n) * w + (Mathf.Max(3, n) - 1) * gap + 60f, panelH = h + 150f;
        var panel = new Rect((Screen.width - panelW) * 0.5f, (Screen.height - panelH) * 0.5f, panelW, panelH);
        int chosen = -1;
        using (GameUI.PaperPanel(panel))
        {
            GUI.color = GameUI.Accent;
            GUI.Label(new Rect(panel.x, panel.y + 18f, panel.width, 44f), "修行　選擇一項能力", GameUI.Title);
            GUI.color = GameUI.MutedColor;
            GUI.Label(new Rect(panel.x, panel.y + 58f, panel.width, 24f),
                perks.UpgradePath == PlayerPerks.Path.None ? "（選了就是你的能力路線）" : "（進階能力；有時也會悟出另外兩種基礎能力）", GameUI.Center);
            GUI.color = Color.white;

            float x0 = panel.x + (panel.width - (n * w + (n - 1) * gap)) * 0.5f, y0 = panel.y + 92f;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (w + gap), y0, w, h);
                bool hover = r.Contains(Event.current.mousePosition);
                bool clicked;
                if (GameUI.OnPaperNow)
                {
                    GameUI.Paper(r, hover);
                    clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
                }
                else clicked = GameUI.Option(r);
                if (clicked) chosen = i;
                GameUI.Key(new Rect(r.x + (w - 26f) * 0.5f, r.y + 12f, 26f, 26f), (i + 1).ToString());
                GUI.color = cards[i].basic != PlayerPerks.Path.None ? GameUI.Good : GameUI.Accent;
                GUI.Label(new Rect(r.x, r.y + 48f, r.width, 36f), cards[i].title, nameStyle);
                GUI.color = GameUI.TextColor;
                GUI.Label(new Rect(r.x + 10f, r.y + 94f, r.width - 20f, r.height - 100f), cards[i].detail, detailStyle);
                GUI.color = Color.white;
            }
        }
        if (chosen >= 0) Choose(chosen);
    }
}
