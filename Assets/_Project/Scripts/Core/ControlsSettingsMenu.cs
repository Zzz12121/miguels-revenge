using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 暫停選單的「設定」畫面：選操作方式（自動 / 鍵盤滑鼠 / 手把）、鏡頭靈敏度、上下反轉、
/// 音效、背景音樂、對話的音量（AudioVolumeSettings，調的時候馬上聽得到）、仙力模式（SpiritPower），
/// 以及每個動作的按鍵（鍵盤滑鼠、手把各一份，點一下再按新的鍵）。設定存在 PlayerPrefs，下次開遊戲還在。
/// 滑鼠點、鍵盤方向鍵 + Enter、手把十字鍵 / 左搖桿 + A 都能操作；Esc / 手把 B 返回。
/// 外觀跟主畫面同一套（Resources/MainMenu 的圖，Art/MainMenu/make_settings_art.py 產生）：整個畫面寫在一張撕得破破爛爛的皮紙上，
/// 每個按鈕是一塊破布，選到 / 滑鼠移上去時像被微風吹（ClothFlutter）；字用主畫面的字（Bookman Old Style + 標楷體）。
/// 圖不在的話退回原本的樣子。
/// 用法：ControlsSettingsMenu.Open(parent, onClose)
/// </summary>
public sealed class ControlsSettingsMenu : MonoBehaviour
{
    public static bool IsOpen => instance != null;
    /// <summary>這一幀剛關掉（同一下 Esc 不要再被暫停選單當成「繼續遊戲」）</summary>
    public static bool ClosedThisFrame => closedFrame == Time.frameCount;
    static ControlsSettingsMenu instance;
    static int closedFrame = -1;

    Action onClose;
    bool padTab;
    Canvas canvas;
    Transform root;

    // 等待改鍵
    bool listening;
    GameAction listenAction;
    float listenStarted;
    const float ListenIgnore = .2f, ListenTimeout = 6f;

    readonly Dictionary<GameAction, Text> bindingTexts = new Dictionary<GameAction, Text>();
    readonly Dictionary<GameAction, Button> bindingButtons = new Dictionary<GameAction, Button>();
    readonly List<(InputScheme scheme, Button button)> schemeButtons = new List<(InputScheme, Button)>();
    Button keyboardTab, padTabButton, invertButton, rumbleButton, layoutButton, spiritButton;
    Text lookValue, sfxValue, musicValue, voiceValue, statusText;

    static Color Selected => styled ? MenuSkin.ClothChosen : UIKit.TabOn;
    static Color Normal => styled ? MenuSkin.ClothNormal : UIKit.TabOff;
    // 主畫面風格（皮紙、破布，MenuSkin）
    static bool styled;

    public static void Open(Transform parent, Action onClose)
    {
        if (instance != null) return;
        var go = new GameObject("ControlsSettingsMenu");
        if (parent != null) go.transform.SetParent(parent, false);
        instance = go.AddComponent<ControlsSettingsMenu>();
        instance.onClose = onClose;
        instance.padTab = PadInput.UsingPadRecently;
        instance.Build();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Close()
    {
        closedFrame = Time.frameCount;
        AudioVolumeSettings.StopSample();
        Destroy(gameObject);
        instance = null;
        onClose?.Invoke();
    }

    // ---------------- 介面 ----------------

    void Build()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        bindingTexts.Clear();
        bindingButtons.Clear();
        schemeButtons.Clear();

        canvas = UIKit.CreateCanvas("ControlsSettingsCanvas", 110, transform);
        root = canvas.transform;
        styled = MenuSkin.Available;
        UIKit.Panel("Dim", root, styled ? MenuSkin.Dim
                                 : UIKit.Washi ? new Color(0.05f, 0.03f, 0.02f, 0.65f) : new Color(0f, 0f, 0f, 0.82f)).raycastTarget = true;
        if (styled)
        {
            // 整個設定寫在一張撕得破破爛爛的皮紙上；標題「設定」底下刷一筆朱紅（跟主畫面選到的選項同一筆）
            MenuSkin.WideParchment(root, new Vector2(0f, 25f), 1720f);
            MenuSkin.TitleStroke(root, new Vector2(0f, 420f), new Vector2(440f, 96f));
        }
        else if (UIKit.Washi) UIKit.HangingScroll(root, new Vector2(0f, 25f), new Vector2(1640f, 930f)); // 漁村風格：整個設定寫在一大幅掛軸上
        UIKit.Label("Title", root, "設定", 64, new Color(0.85f, 0.9f, 1f), new Vector2(0f, 425f), new Vector2(800f, 90f),
                    TextAnchor.MiddleCenter, FontStyle.Bold);

        // 操作方式
        UIKit.Label("SchemeLabel", root, "操作方式", 30, Color.white, new Vector2(-560f, 345f), new Vector2(240f, 60f), TextAnchor.MiddleRight);
        AddScheme(InputScheme.Auto, "自動（兩種都能用）", new Vector2(-250f, 345f), 340f);
        AddScheme(InputScheme.KeyboardMouse, "只用鍵盤滑鼠", new Vector2(80f, 345f), 280f);
        AddScheme(InputScheme.Gamepad, "只用手把", new Vector2(360f, 345f), 240f);

        // 鏡頭
        UIKit.Label("LookLabel", root, "鏡頭靈敏度", 30, Color.white, new Vector2(-560f, 283f), new Vector2(240f, 60f), TextAnchor.MiddleRight);
        UIKit.Button("LookDown", root, "－", new Vector2(-380f, 283f), new Vector2(70f, 56f), () => ChangeLook(-.1f), 34);
        lookValue = UIKit.Label("LookValue", root, "", 30, Color.white, new Vector2(-280f, 283f), new Vector2(120f, 56f));
        UIKit.Button("LookUp", root, "＋", new Vector2(-180f, 283f), new Vector2(70f, 56f), () => ChangeLook(.1f), 34);
        invertButton = UIKit.Button("Invert", root, "", new Vector2(120f, 283f), new Vector2(360f, 56f), ToggleInvert, 28);
        rumbleButton = UIKit.Button("Rumble", root, "", new Vector2(480f, 283f), new Vector2(320f, 56f), ToggleRumble, 28);

        // 音量
        sfxValue = AddVolume("Sfx", "音效", -440f, AudioVolumeSettings.StepSfx);
        musicValue = AddVolume("Music", "背景音樂", -5f, AudioVolumeSettings.StepMusic);
        voiceValue = AddVolume("Voice", "對話", 365f, AudioVolumeSettings.StepVoice);

        // 分頁
        keyboardTab = UIKit.Button("TabKeyboard", root, "鍵盤滑鼠按鍵", new Vector2(-160f, 155f), new Vector2(300f, 56f), () => SetTab(false), 30);
        padTabButton = UIKit.Button("TabPad", root, "手把按鍵", new Vector2(160f, 155f), new Vector2(300f, 56f), () => SetTab(true), 30);
        // 仙力模式：受到的傷害變少、攻擊變強（SpiritPower）
        spiritButton = UIKit.Button("Spirit", root, "", new Vector2(-520f, 155f), new Vector2(330f, 56f), ToggleSpirit, 28);
        // 手把配置：PS4 / Xbox 兩套預設按鍵（各自記住改過的鍵）
        layoutButton = UIKit.Button("PadLayout", root, "", new Vector2(520f, 155f), new Vector2(330f, 56f), ToggleLayout, 28);

        // 按鍵列表：兩欄
        var actions = InputBindings.Visible;
        int perColumn = Mathf.CeilToInt(actions.Length / 2f);
        for (int i = 0; i < actions.Length; i++)
        {
            var a = actions[i];
            int col = i / perColumn, row = i % perColumn;
            // 動作變多時把行距縮小，最後一行不要壓到下面的狀態文字（y = -283）
            float step = Mathf.Min(58f, 348f / Mathf.Max(1, perColumn - 1)), h = Mathf.Min(50f, step - 4f);
            float x = col == 0 ? -430f : 430f, y = 95f - row * step;
            UIKit.Label("Label_" + a, root, InputBindings.Label(a), 26, new Color(0.9f, 0.92f, 1f), new Vector2(x - 150f, y),
                        new Vector2(320f, h), TextAnchor.MiddleRight);
            var b = UIKit.Button("Bind_" + a, root, "", new Vector2(x + 140f, y), new Vector2(240f, h), () => BeginListen(a), 26);
            bindingButtons[a] = b;
            bindingTexts[a] = b.GetComponentInChildren<Text>();
        }

        statusText = UIKit.Label("Status", root, "", 26, new Color(1f, 0.85f, 0.5f), new Vector2(0f, -283f), new Vector2(1400f, 44f));
        UIKit.Label("Hint", root, "點一下按鍵後按下新的鍵即可更換；按到別的動作已經在用的鍵，兩個會互換。移動、轉鏡頭、暫停（Esc / Start）固定不能改",
                    20, new Color(1f, 1f, 1f, 0.6f), new Vector2(0f, -320f), new Vector2(1500f, 36f));
        UIKit.Button("Reset", root, "恢復預設按鍵", new Vector2(-180f, -375f), new Vector2(320f, 62f), ResetCurrent, 30);
        var back = UIKit.Button("Back", root, "返回", new Vector2(180f, -375f), new Vector2(320f, 62f), Close, 30);

        if (styled)
        {
            MenuSkin.Apply(root);   // 按鈕換成破布、字換成墨色和主畫面的字
            root.Find("Title").GetComponent<Text>().fontSize = 72;
        }
        else if (MenuSkin.Font != null)
            foreach (var t in root.GetComponentsInChildren<Text>(true)) t.font = MenuSkin.Font;   // 字體跟主畫面一樣

        Refresh();
        EventSystem.current?.SetSelectedGameObject(back.gameObject);
    }

    /// <summary>一組音量：名稱、－、百分比、＋（x = 名稱的右緣；第一組對齊鏡頭靈敏度）</summary>
    Text AddVolume(string id, string label, float x, Action<int> step)
    {
        const float y = 221f;
        UIKit.Label(id + "Label", root, label, 30, Color.white, new Vector2(x - 80f, y), new Vector2(160f, 60f), TextAnchor.MiddleRight);
        UIKit.Button(id + "Down", root, "－", new Vector2(x + 60f, y), new Vector2(70f, 56f), () => { step(-1); Refresh(); }, 34);
        var value = UIKit.Label(id + "Value", root, "", 30, Color.white, new Vector2(x + 150f, y), new Vector2(110f, 56f));
        UIKit.Button(id + "Up", root, "＋", new Vector2(x + 240f, y), new Vector2(70f, 56f), () => { step(1); Refresh(); }, 34);
        return value;
    }

    void AddScheme(InputScheme scheme, string label, Vector2 pos, float width)
    {
        var b = UIKit.Button("Scheme_" + scheme, root, label, pos, new Vector2(width, 56f), () =>
        {
            InputBindings.Scheme = scheme;
            if (scheme == InputScheme.Gamepad) padTab = true;
            else if (scheme == InputScheme.KeyboardMouse) padTab = false;
            Refresh();
            if (scheme == InputScheme.Gamepad && Gamepad.current == null)
                statusText.text = "沒有偵測到手把：插上手把之前，只有 Esc 可以用（回到這裡改回「自動」）";
        }, 26);
        schemeButtons.Add((scheme, b));
    }

    void Refresh()
    {
        foreach (var (scheme, button) in schemeButtons) Tint(button, InputBindings.Scheme == scheme);
        Tint(keyboardTab, !padTab);
        Tint(padTabButton, padTab);
        lookValue.text = $"{InputBindings.LookSensitivity:0.0}x";
        sfxValue.text = AudioVolumeSettings.SfxText;
        musicValue.text = AudioVolumeSettings.MusicText;
        voiceValue.text = AudioVolumeSettings.VoiceText;
        invertButton.GetComponentInChildren<Text>().text = "鏡頭上下反轉：" + (InputBindings.InvertY ? "開" : "關");
        rumbleButton.GetComponentInChildren<Text>().text = "手把震動：" + (InputBindings.RumbleEnabled ? "開" : "關");
        layoutButton.GetComponentInChildren<Text>().text = "手把配置：" + (InputBindings.Layout == PadLayout.Xbox ? "Xbox" : "PS4");
        spiritButton.GetComponentInChildren<Text>().text = "仙力模式：" + (SpiritPower.On ? "開" : "關");
        Tint(spiritButton, SpiritPower.On);
        foreach (var a in InputBindings.Visible)
            bindingTexts[a].text = listening && a == listenAction ? "按下新按鍵…" : InputBindings.DisplayName(a, padTab);
        if (!listening && statusText != null && !statusText.text.StartsWith("沒有偵測到"))
            statusText.text = padTab && Gamepad.current == null ? "目前沒有偵測到手把（還是可以先設定）" : "";
    }

    static void Tint(Button b, bool on)
    {
        var c = b.colors;
        c.normalColor = on ? Selected : Normal;
        if (styled) c.highlightedColor = c.selectedColor = on ? MenuSkin.ClothChosenHover : MenuSkin.ClothHover;   // 選了的那塊布被選到時還是紅的
        b.colors = c;
    }

    void SetTab(bool pad)
    {
        padTab = pad;
        listening = false;
        Refresh();
    }

    void ChangeLook(float delta)
    {
        InputBindings.LookSensitivity = Mathf.Round((InputBindings.LookSensitivity + delta) * 10f) / 10f;
        Refresh();
    }

    void ToggleInvert()
    {
        InputBindings.InvertY = !InputBindings.InvertY;
        Refresh();
    }

    void ToggleRumble()
    {
        InputBindings.RumbleEnabled = !InputBindings.RumbleEnabled;
        if (InputBindings.RumbleEnabled) PadRumble.Pulse(.4f, .4f, .25f);   // 打開時震一下讓玩家知道
        Refresh();
    }

    void ToggleSpirit()
    {
        SpiritPower.On = !SpiritPower.On;
        listening = false;
        Refresh();
        statusText.text = SpiritPower.On ? $"仙力模式開啟：受到的傷害只剩 {SpiritPower.IncomingScale:0.0#} 倍，攻擊力 {SpiritPower.AttackBonus:0.0#} 倍" : "仙力模式關閉：傷害恢復正常";
    }

    void ToggleLayout()
    {
        InputBindings.Layout = InputBindings.Layout == PadLayout.Xbox ? PadLayout.PS4 : PadLayout.Xbox;
        listening = false;
        padTab = true;
        Refresh();
        statusText.text = InputBindings.Layout == PadLayout.Xbox
            ? "換成 Xbox 配置：A 跳躍、B 翻滾、X 攻擊、Y 互動、LB 衝刺、RB 牽引、LT 格擋 / 拉弓、RT 切換武器"
            : "換成 PS4 配置：△ 跳躍、× 翻滾、□ 攻擊、○ 互動 / 撒石粉、L1 盾反、R1 牽引、L2 拉弓、R2 衝刺 / 確認";
    }

    void ResetCurrent()
    {
        InputBindings.ResetDefaults(padTab);
        listening = false;
        statusText.text = padTab ? "手把按鍵已恢復預設" : "鍵盤滑鼠按鍵已恢復預設";
        Refresh();
    }

    void BeginListen(GameAction a)
    {
        listening = true;
        listenAction = a;
        listenStarted = Time.unscaledTime;
        statusText.text = $"「{InputBindings.Label(a)}」：請按下新的{(padTab ? "手把按鍵" : "鍵盤按鍵或滑鼠鍵")}（Esc 取消）";
        // 等待中不要讓 UI 導覽把按鍵吃掉（例如手把 A / 方向鍵）
        EventSystem.current?.SetSelectedGameObject(null);
        Refresh();
    }

    void EndListen(string message)
    {
        listening = false;
        statusText.text = message;
        Refresh();
        if (bindingButtons.TryGetValue(listenAction, out var b)) EventSystem.current?.SetSelectedGameObject(b.gameObject);
    }

    // ---------------- 輸入 ----------------

    void Update()
    {
        var kb = Keyboard.current;
        bool escape = kb != null && kb.escapeKey.wasPressedThisFrame;

        if (listening)
        {
            if (escape) { EndListen("已取消"); return; }
            if (Time.unscaledTime - listenStarted > ListenTimeout) { EndListen("太久沒有按鍵，已取消"); return; }
            if (Time.unscaledTime - listenStarted < ListenIgnore) return; // 不要把點下按鈕的那一下當成新按鍵
            string path = InputBindings.ListenForPress(padTab);
            if (path != null)
            {
                InputBindings.Rebind(listenAction, padTab, path);
                EndListen($"「{InputBindings.Label(listenAction)}」改成 {InputBindings.PathName(path)}");
            }
            return;
        }

        // 返回：Esc / 手把 B / Start
        var pad = Gamepad.current;
        if (escape || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)))
        {
            Close();
            return;
        }

        // 手把 LB / RB 切換分頁
        if (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame))
            SetTab(!padTab);

        // 選取的東西被點掉了（例如點了空白處）：用手把 / 方向鍵時自動選回「返回」
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            (PadInput.AnyPressed || (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))))
        {
            var back = root.Find("Back");
            if (back != null) EventSystem.current.SetSelectedGameObject(back.gameObject);
        }
    }
}
