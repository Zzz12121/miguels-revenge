using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>可以在設定選單裡改按鍵的動作（移動、轉鏡頭、暫停、對話下一句固定不能改）</summary>
public enum GameAction
{
    Jump, Sprint, Roll, Attack, Block, Interact, Tether,
    Skill1, Skill2, Skill3, Skill4, HealPotion, StaminaPotion, Map,
    SwitchWeapon, BatPowder,
    BowAim, AimConfirm,   // 新的加在最後面：PlayerPrefs 用名字存，但預設表用順序對應
    VillageMap, LockOn, SwitchTarget, UseScroll // 漁村地圖（巡邏的村丁給的，VillageMapScreen）
}

/// <summary>手把配置：PS4（△ 跳、× 翻滾、R2 衝刺…）或 Xbox（原本的 A 跳、B 翻滾、LB 衝刺…）。兩套各自記住改過的按鍵</summary>
public enum PadLayout { PS4, Xbox }

/// <summary>操作方式：自動（鍵盤滑鼠和手把都能用）/ 只用鍵盤滑鼠 / 只用手把</summary>
public enum InputScheme { Auto, KeyboardMouse, Gamepad }

/// <summary>
/// 全部動作的按鍵表：每個動作有一個鍵盤滑鼠按鍵、一個手把按鍵，玩家可以在暫停選單的「設定」裡改，存在 PlayerPrefs。
/// 按鍵用 Input System 的路徑字串記，例如 &lt;Keyboard&gt;/space、&lt;Mouse&gt;/leftButton、&lt;Gamepad&gt;/buttonSouth。
/// 各系統讀按鍵一律問這裡：InputBindings.Pressed(GameAction.Jump)
/// </summary>
public static class InputBindings
{
    public static readonly GameAction[] All = (GameAction[])Enum.GetValues(typeof(GameAction));

    // 保留既有列舉、PlayerPrefs 索引與玩家設定。三招均使用原欄位。
    public static bool Retired(GameAction a) => false;
    /// <summary>設定選單要列出來的動作（All 扣掉 Retired）</summary>
    public static readonly GameAction[] Visible = Array.FindAll(All, a => !Retired(a));

    static readonly string[] DefaultKeyboard =
    {
        "<Keyboard>/space", "<Keyboard>/leftShift", "<Keyboard>/v", "<Mouse>/leftButton", "<Mouse>/rightButton",
        "<Keyboard>/e", "<Mouse>/middleButton",
        "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/q", "<Keyboard>/g", "<Keyboard>/m",
        "<Keyboard>/tab", "<Keyboard>/f",
        "<Mouse>/rightButton", "",   // 拉弓瞄準：跟格擋一樣是右鍵（拿弓時才有作用）；瞄準確認：鍵盤固定用滑鼠左鍵
        "<Keyboard>/n", "<Keyboard>/l", "<Keyboard>/j", "<Keyboard>/r",
    };
    // 手把預設（括號內是 PS4 的按鍵）：
    //   跳躍 Y（△）、衝刺 RT（R2 按住）、翻滾 A（×）、攻擊 X（□）、格擋 / 盾反 LB（L1）、互動 B（○）、牽引 RB（R1）
    //   技能 1 = 十字 ↑（先選技能 1，再按住 L1 蓄力、R1 發射）
    //   技能 2~4 = 按住 L2 ＋ □ / △ / ○（組合鍵，只在持刀時有效：左手不用離開搖桿，技能 2 的突進方向照樣能控制；× 翻滾不受影響）
    //   切換武器 十字 ↓、撒石粉 B（○，跟互動共用）、拉弓瞄準 LT（L2）、瞄準確認 / 射箭 RT（R2）
    static string[] DefaultPad => layout == PadLayout.Xbox ? DefaultPadXbox : DefaultPadPS4;

    // Xbox 配置（原本的手把預設）：A 跳躍、LB 衝刺、B 翻滾、X 攻擊、LT 格擋、Y 互動、RB 牽引、十字 ← ↑ → ↓ 技能 1~4、
    //   R3 治癒藥水、L3 精力藥水、Select 小地圖、RT 切換武器、撒石粉不綁、LT 拉弓瞄準（跟格擋同一顆）、X 瞄準確認 / 射箭（跟攻擊同一顆）
    static readonly string[] DefaultPadXbox =
    {
        "<Gamepad>/buttonSouth", "<Gamepad>/leftShoulder", "<Gamepad>/buttonEast", "<Gamepad>/buttonWest", "<Gamepad>/leftTrigger",
        "<Gamepad>/buttonNorth", "<Gamepad>/rightShoulder",
        "<Gamepad>/dpad/left", "<Gamepad>/dpad/up", "<Gamepad>/dpad/right", "<Gamepad>/dpad/down",
        "<Gamepad>/rightStickPress", "<Gamepad>/leftStickPress", "<Gamepad>/select",
        "<Gamepad>/rightTrigger", "",
        "<Gamepad>/leftTrigger", "<Gamepad>/buttonWest",
        "", "", "",   // 漁村地圖、鎖定、切換目標：保留現有手把配置
        "<Gamepad>/buttonNorth", // 背包卷軸，場景互動優先
    };

    static readonly string[] DefaultPadPS4 =
    {
        "<Gamepad>/buttonNorth", "<Gamepad>/rightTrigger", "<Gamepad>/buttonSouth", "<Gamepad>/buttonWest", "<Gamepad>/leftShoulder",
        "<Gamepad>/buttonEast", "<Gamepad>/rightShoulder",
        "<Gamepad>/dpad/up", Skill2Chord, Skill3Chord, Skill4Chord,
        "<Gamepad>/rightStickPress", "<Gamepad>/leftStickPress", "<Gamepad>/select",
        "<Gamepad>/dpad/down", "<Gamepad>/buttonEast",   // 撒石粉 = ○（跟互動同一顆：旁邊有能互動的東西時先互動）
        "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger",
        "", "", "",   // 漁村地圖、鎖定、切換目標：保留現有手把配置
        "<Gamepad>/dpad/right",
    };

    // PS4 配置的技能 2~4 組合鍵（修飾鍵＋按鍵，中間用 + 隔開）
    const string Skill2Chord = "<Gamepad>/leftTrigger+<Gamepad>/buttonWest";
    const string Skill3Chord = "<Gamepad>/leftTrigger+<Gamepad>/buttonNorth";
    const string Skill4Chord = "<Gamepad>/leftTrigger+<Gamepad>/buttonEast";

    public static string Label(GameAction a) => a switch
    {
        GameAction.Jump => "跳躍", GameAction.Sprint => "衝刺（按住）", GameAction.Roll => "翻滾",
        GameAction.Attack => "攻擊", GameAction.Block => "格擋 / 盾反", GameAction.Interact => "互動",
        GameAction.Tether => "牽引技能", GameAction.Skill1 => "技能 1 虛空連斬", GameAction.Skill2 => "技能 2 流影・踏風回斬",
        GameAction.Skill3 => "技能 3 墨蓮・回天劍環", GameAction.Skill4 => "技能 4 天瀑・斷嶽",
        GameAction.HealPotion => "治癒藥水", GameAction.StaminaPotion => "精力藥水", GameAction.Map => "小地圖",
        GameAction.SwitchWeapon => SaveSystem.FullLoadout ? "切換武器（刀 / 弓 / 槍）" : "切換武器（刀 / 弓）",
        GameAction.BatPowder => "撒石粉（擾亂蝙蝠）",
        GameAction.BowAim => "拉弓瞄準（按住）", GameAction.AimConfirm => "瞄準確認 / 射箭",
        GameAction.VillageMap => "漁村地圖", GameAction.UseScroll => "使用卷軸",
        GameAction.LockOn => "鎖定 / 解除目標", GameAction.SwitchTarget => "切換鎖定目標",
        _ => a.ToString()
    };

    static string[] keyboard, pad;
    static InputScheme scheme;
    static float lookSensitivity = 1f;
    static bool invertY;
    static bool rumble = true;
    static PadLayout layout = PadLayout.PS4;
    static bool loaded;
    static int suppressedActionFrame = -1;
    public static bool ActionsSuppressedThisFrame => Time.frameCount == suppressedActionFrame;
    public static void SuppressActionsThisFrame() => suppressedActionFrame = Time.frameCount;

    const string Prefs = "Controls.";

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        layout = (PadLayout)PlayerPrefs.GetInt(Prefs + "padLayout", (int)PadLayout.PS4);
        keyboard = (string[])DefaultKeyboard.Clone();
        pad = (string[])DefaultPad.Clone();
        for (int i = 0; i < All.Length; i++)
        {
            keyboard[i] = PlayerPrefs.GetString(Prefs + "kb." + All[i], keyboard[i]);
            pad[i] = PlayerPrefs.GetString(PadKey + All[i], pad[i]);
        }
        // 手把配置整個換過一次（第 3 版：△ 跳、× 翻滾、○ 互動、L1 盾反、L2 拉弓、R2 衝刺 / 確認…）：
        // 存檔裡的舊手把按鍵全部換成新預設（鍵盤的不動）
        if (PlayerPrefs.GetInt(Prefs + "padVersion", 1) < 3)
        {
            layout = PadLayout.PS4;
            PlayerPrefs.SetInt(Prefs + "padLayout", (int)layout);
            pad = (string[])DefaultPad.Clone();
            for (int i = 0; i < All.Length; i++) PlayerPrefs.SetString(Prefs + "pad." + All[i], pad[i]);
            PlayerPrefs.SetInt(Prefs + "padVersion", 4);
            PlayerPrefs.Save();
        }
        // 第 4 版：撒石粉預設改成 ○（原本手把沒綁）
        if (PlayerPrefs.GetInt(Prefs + "padVersion", 1) < 4)
        {
            int powder = (int)GameAction.BatPowder;
            if (string.IsNullOrEmpty(pad[powder])) { pad[powder] = DefaultPad[powder]; PlayerPrefs.SetString(Prefs + "pad." + GameAction.BatPowder, pad[powder]); }
            PlayerPrefs.SetInt(Prefs + "padVersion", 4);
            PlayerPrefs.Save();
        }
        // 第 5 版：PS4 配置的技能 2~4 原本不綁，補上 L2 組合鍵（玩家自己綁過的不動）
        if (PlayerPrefs.GetInt(Prefs + "padVersion", 1) < 5)
        {
            foreach (var skill in new[] { GameAction.Skill2, GameAction.Skill3, GameAction.Skill4 })
            {
                string key = Prefs + "pad." + skill;
                if (!string.IsNullOrEmpty(PlayerPrefs.GetString(key, ""))) continue;
                PlayerPrefs.SetString(key, DefaultPadPS4[(int)skill]);
                if (layout == PadLayout.PS4) pad[(int)skill] = DefaultPadPS4[(int)skill];
            }
            PlayerPrefs.SetInt(Prefs + "padVersion", 5);
            PlayerPrefs.Save();
        }
        scheme = (InputScheme)PlayerPrefs.GetInt(Prefs + "scheme", 0);
        lookSensitivity = PlayerPrefs.GetFloat(Prefs + "look", 1f);
        invertY = PlayerPrefs.GetInt(Prefs + "invertY", 0) == 1;
        rumble = PlayerPrefs.GetInt(Prefs + "rumble", 1) == 1;
    }

    static void Save()
    {
        for (int i = 0; i < All.Length; i++)
        {
            PlayerPrefs.SetString(Prefs + "kb." + All[i], keyboard[i]);
            PlayerPrefs.SetString(PadKey + All[i], pad[i]);
        }
        PlayerPrefs.SetInt(Prefs + "padLayout", (int)layout);
        PlayerPrefs.SetInt(Prefs + "scheme", (int)scheme);
        PlayerPrefs.SetFloat(Prefs + "look", lookSensitivity);
        PlayerPrefs.SetInt(Prefs + "invertY", invertY ? 1 : 0);
        PlayerPrefs.SetInt(Prefs + "rumble", rumble ? 1 : 0);
        PlayerPrefs.Save();
    }

    // ---------------- 設定 ----------------

    public static InputScheme Scheme { get { EnsureLoaded(); return scheme; } set { EnsureLoaded(); scheme = value; Save(); } }
    /// <summary>鏡頭靈敏度倍率（滑鼠和右搖桿都套用）</summary>
    public static float LookSensitivity { get { EnsureLoaded(); return lookSensitivity; } set { EnsureLoaded(); lookSensitivity = Mathf.Clamp(value, .25f, 3f); Save(); } }
    public static bool InvertY { get { EnsureLoaded(); return invertY; } set { EnsureLoaded(); invertY = value; Save(); } }
    /// <summary>手把震動（打中敵人、被打到時）</summary>
    public static bool RumbleEnabled { get { EnsureLoaded(); return rumble; } set { EnsureLoaded(); rumble = value; Save(); } }

    /// <summary>手把配置（PS4 / Xbox）。切換時換成那一套的按鍵（各自記住改過的鍵），按鍵名稱也跟著顯示 ×○□△ 或 ABXY</summary>
    public static PadLayout Layout
    {
        get { EnsureLoaded(); return layout; }
        set
        {
            EnsureLoaded();
            if (value == layout) return;
            Save();   // 先把目前這一套存起來
            layout = value;
            pad = (string[])DefaultPad.Clone();
            for (int i = 0; i < All.Length; i++) pad[i] = PlayerPrefs.GetString(PadKey + All[i], pad[i]);
            PadShouldersReserved = false;
            Save();
        }
    }

    /// <summary>PS4 的按鍵存在 "pad."（沿用原本的存檔），Xbox 存在 "padXbox."</summary>
    static string PadKey => Prefs + (layout == PadLayout.Xbox ? "padXbox." : "pad.");

    /// <summary>手把某顆鍵在目前配置下的名稱，例如 PadName("leftShoulder") = L1 / LB</summary>
    public static string PadName(string control) => PathName("<Gamepad>/" + control);

    public static bool KeyboardEnabled => Scheme != InputScheme.Gamepad;
    public static bool PadEnabled => Scheme != InputScheme.KeyboardMouse && Gamepad.current != null;

    public static string KeyboardPath(GameAction a) { EnsureLoaded(); return keyboard[(int)a]; }
    public static string PadPath(GameAction a) { EnsureLoaded(); return pad[(int)a]; }

    /// <summary>改按鍵；如果別的動作已經用了這顆鍵，兩個動作的按鍵互換</summary>
    public static void Rebind(GameAction a, bool forPad, string path)
    {
        EnsureLoaded();
        var table = forPad ? pad : keyboard;
        int i = (int)a;
        for (int j = 0; j < table.Length; j++)
            if (j != i && table[j] == path) table[j] = table[i];
        table[i] = path;
        Save();
    }

    public static void ResetDefaults(bool forPad)
    {
        EnsureLoaded();
        if (forPad) pad = (string[])DefaultPad.Clone();
        else keyboard = (string[])DefaultKeyboard.Clone();
        Save();
    }

    // ---------------- 讀按鍵 ----------------

    /// <summary>把路徑字串變成目前裝置上的按鍵（裝置沒插就是 null）</summary>
    static readonly System.Collections.Generic.Dictionary<string, ButtonControl> resolvedControls = new();
    static InputDevice cachedKeyboard, cachedMouse, cachedPad;

    public static ButtonControl Resolve(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (cachedKeyboard != Keyboard.current || cachedMouse != Mouse.current || cachedPad != Gamepad.current)
        {
            resolvedControls.Clear();
            cachedKeyboard = Keyboard.current;
            cachedMouse = Mouse.current;
            cachedPad = Gamepad.current;
        }
        if (resolvedControls.TryGetValue(path, out var cached)) return cached;
        int split = path.IndexOf('/');
        if (split < 0) return null;
        string device = path.Substring(0, split), control = path.Substring(split + 1);
        InputDevice d = device switch
        {
            "<Keyboard>" => Keyboard.current,
            "<Mouse>" => Mouse.current,
            "<Gamepad>" => Gamepad.current,
            _ => null
        };
        var result = d?.TryGetChildControl<ButtonControl>(control);
        resolvedControls[path] = result;
        return result;
    }

    /// <summary>
    /// 畫中世界（道士的墨龍領域）裡只能移動、衝刺、跳躍、翻滾：其他動作一律當成沒按
    /// （攻擊、格擋、技能、互動、喝藥、換武器、地圖、卷軸……）
    /// </summary>
    static bool Muted(GameAction a) => !probingMuted && a != GameAction.Jump && a != GameAction.Sprint && a != GameAction.Roll
        && CalligraphyPaintingWorld.BlocksTether;
    static bool probingMuted;

    /// <summary>這一幀按了在畫中世界裡不能用的動作（用來顯示提示）</summary>
    public static bool MutedActionPressed
    {
        get
        {
            if (!CalligraphyPaintingWorld.BlocksTether) return false;
            probingMuted = true;
            try
            {
                foreach (var a in All)
                    if (a != GameAction.Jump && a != GameAction.Sprint && a != GameAction.Roll && Pressed(a)) return true;
                return false;
            }
            finally { probingMuted = false; }
        }
    }

    // 暫時拿掉的動作（Retired）：當成沒有綁任何按鍵，Pressed / Held / Released 全部回報「沒按」
    static ButtonControl KeyboardControl(GameAction a) => KeyboardEnabled && !Retired(a) && !Muted(a) ? Resolve(KeyboardPath(a)) : null;
    static ButtonControl PadControl(GameAction a)
    {
        if (!PadEnabled || Retired(a) || Muted(a)) return null;
        string path = PadPath(a);
        if (IsChord(path)) return null;               // 組合鍵另外判斷（PadState）
        if (HeldAsChordButton(path)) return null;     // 修飾鍵按住時，這顆鍵算組合鍵的一部分（例如 L2 + □ 不會順便攻擊）
        // 技能 1 虛空連斬選好之後，L1 / R1 是它的蓄力 / 發射鍵：綁在 L1 / R1 上的其他動作（盾反、牽引…）暫時不算
        // L1 + R1 一起按住 = 選技能 1：這時候也不算盾反、牽引（不然先按的那顆會順便觸發）
        if ((PadShouldersReserved || PadShouldersChorded) && (path == "<Gamepad>/leftShoulder" || path == "<Gamepad>/rightShoulder")) return null;
        return Resolve(path);
    }

    /// <summary>手把的 L1 / R1 正被技能 1 拿去瞄準 / 發射（VoidRendSkillDemo 設定）</summary>
    public static bool PadShouldersReserved { get; set; }

    /// <summary>手把 L1 和 R1 同時按住（選技能 1 的組合鍵）</summary>
    public static bool PadShouldersChorded
    {
        get
        {
            var pad = PadEnabled ? Gamepad.current : null;
            return pad != null && pad.leftShoulder.isPressed && pad.rightShoulder.isPressed;
        }
    }

    // ---------------- 手把組合鍵（按住修飾鍵 ＋ 按另一顆，例如 L2 + □） ----------------

    /// <summary>
    /// 現在能不能用手把組合鍵（由會用到組合鍵的系統設定，目前是 PlayerInkArts：持刀時才開，拿弓時 L2 是拉弓、□ 是射箭）。
    /// 沒人設定 = 關閉：修飾鍵和按鍵各自照原本的動作
    /// </summary>
    public static Func<bool> PadChordsAllowed;
    static bool ChordsOn => PadChordsAllowed != null && PadChordsAllowed();

    static bool IsChord(string path) => !string.IsNullOrEmpty(path) && path.IndexOf('+') > 0;
    static void SplitChord(string path, out string modifier, out string button)
    {
        int i = path.IndexOf('+');
        modifier = path.Substring(0, i);
        button = path.Substring(i + 1);
    }

    /// <summary>path 這顆鍵正被當成組合鍵的後半（它的修飾鍵按住中）：單獨綁在這顆鍵上的動作暫時不算</summary>
    static bool HeldAsChordButton(string path)
    {
        if (string.IsNullOrEmpty(path) || !ChordsOn) return false;
        for (int i = 0; i < pad.Length; i++)
        {
            if (!IsChord(pad[i]) || Retired(All[i])) continue;
            SplitChord(pad[i], out var modifier, out var button);
            if (button == path && (Resolve(modifier)?.isPressed ?? false)) return true;
        }
        return false;
    }

    /// <summary>手把的狀態：0 = 剛按下、1 = 按住、2 = 剛放開（組合鍵 = 修飾鍵按住時的那顆鍵）</summary>
    static bool PadState(GameAction a, int kind)
    {
        if (!PadEnabled || Retired(a) || Muted(a)) return false;
        string path = PadPath(a);
        if (IsChord(path))
        {
            if (!ChordsOn) return false;
            SplitChord(path, out var m, out var b);
            var modifier = Resolve(m);
            var button = Resolve(b);
            if (modifier == null || button == null || !modifier.isPressed) return false;
            return kind == 0 ? button.wasPressedThisFrame : kind == 1 ? button.isPressed : button.wasReleasedThisFrame;
        }
        var c = PadControl(a);
        if (c == null) return false;
        return kind == 0 ? c.wasPressedThisFrame : kind == 1 ? c.isPressed : c.wasReleasedThisFrame;
    }

    /// <summary>這一幀剛按下（鍵盤滑鼠或手把任一個）</summary>
    public static bool Pressed(GameAction a) => KeyboardPressed(a) || PadPressed(a);
    public static bool Held(GameAction a) => (KeyboardControl(a)?.isPressed ?? false) || PadState(a, 1);
    public static bool Released(GameAction a) => (KeyboardControl(a)?.wasReleasedThisFrame ?? false) || PadState(a, 2);
    public static bool KeyboardPressed(GameAction a) => !ActionsSuppressedThisFrame && (KeyboardControl(a)?.wasPressedThisFrame ?? false);
    public static bool PadPressed(GameAction a) => !ActionsSuppressedThisFrame && PadState(a, 0);
    public static bool PadHeld(GameAction a) => PadState(a, 1);

    // ---------------- 顯示名稱 ----------------

    /// <summary>畫面上顯示的按鍵名稱（例如 Space、左鍵、A）。usePad = 顯示手把的</summary>
    public static string DisplayName(GameAction a, bool usePad) => PathName(usePad ? PadPath(a) : KeyboardPath(a));

    /// <summary>依照目前在用的裝置顯示（插著手把且沒有限定鍵盤 → 手把按鍵）</summary>
    public static string DisplayName(GameAction a) => DisplayName(a, PadEnabled && Scheme != InputScheme.KeyboardMouse && (Scheme == InputScheme.Gamepad || PadInput.UsingPadRecently));

    public static string PathName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "—";
        if (IsChord(path)) { SplitChord(path, out var m, out var b); return PathName(m) + "＋" + PathName(b); }
        int split = path.IndexOf('/');
        string device = split > 0 ? path.Substring(0, split) : "", c = split > 0 ? path.Substring(split + 1) : path;
        if (device == "<Mouse>")
            return c switch { "leftButton" => "滑鼠左鍵", "rightButton" => "滑鼠右鍵", "middleButton" => "滑鼠中鍵",
                              "backButton" => "滑鼠側鍵 1", "forwardButton" => "滑鼠側鍵 2", _ => c };
        if (device == "<Gamepad>" && Layout == PadLayout.PS4)
            return c switch
            {
                "buttonSouth" => "×", "buttonEast" => "○", "buttonWest" => "□", "buttonNorth" => "△",
                "leftShoulder" => "L1", "rightShoulder" => "R1", "leftTrigger" => "L2", "rightTrigger" => "R2",
                "leftStickPress" => "L3", "rightStickPress" => "R3", "start" => "OPTIONS", "select" => "SHARE",
                "dpad/up" => "十字 ↑", "dpad/down" => "十字 ↓", "dpad/left" => "十字 ←", "dpad/right" => "十字 →",
                _ => c
            };
        if (device == "<Gamepad>")
            return c switch
            {
                "buttonSouth" => "A", "buttonEast" => "B", "buttonWest" => "X", "buttonNorth" => "Y",
                "leftShoulder" => "LB", "rightShoulder" => "RB", "leftTrigger" => "LT", "rightTrigger" => "RT",
                "leftStickPress" => "L3", "rightStickPress" => "R3", "start" => "Start", "select" => "Select",
                "dpad/up" => "十字 ↑", "dpad/down" => "十字 ↓", "dpad/left" => "十字 ←", "dpad/right" => "十字 →",
                _ => c
            };
        // Use the printed key for single letters and digits, including on Zhuyin keyboards.
        if (device == "<Keyboard>" && c.Length == 1) return c.ToUpperInvariant();
        var key = Resolve(path) as KeyControl;
        if (key != null && !string.IsNullOrEmpty(key.displayName)) return key.displayName;
        return c.Length == 1 ? c.ToUpperInvariant() : char.ToUpperInvariant(c[0]) + c.Substring(1);
    }

    /// <summary>
    /// 等待改鍵時找「這一幀剛按下的鍵」，回傳通用路徑（找不到 = null）。
    /// forPad = 只找手把；否則只找鍵盤和滑鼠（Esc 保留給取消，不能綁）
    /// </summary>
    public static string ListenForPress(bool forPad)
    {
        if (forPad)
        {
            var p = Gamepad.current;
            if (p == null) return null;
            foreach (var c in p.allControls)
            {
                if (!(c is ButtonControl b) || b.synthetic || !b.wasPressedThisFrame) continue;
                if (b == p.startButton) continue; // Start 固定是暫停
                string rel = RelativePath(b, p);
                if (rel.StartsWith("leftStick/") || rel.StartsWith("rightStick/")) continue; // 搖桿推動不算按鍵
                return "<Gamepad>/" + rel;
            }
            return null;
        }
        var kb = Keyboard.current;
        if (kb != null)
            foreach (var k in kb.allKeys)
                if (k != null && k.wasPressedThisFrame && k.keyCode != Key.Escape) return "<Keyboard>/" + k.name;
        var m = Mouse.current;
        if (m != null)
            foreach (var b in new[] { m.leftButton, m.rightButton, m.middleButton, m.backButton, m.forwardButton })
                if (b != null && b.wasPressedThisFrame) return "<Mouse>/" + b.name;
        return null;
    }

    static string RelativePath(InputControl c, InputDevice device)
    {
        string full = c.path, prefix = device.path + "/";
        return full.StartsWith(prefix) ? full.Substring(prefix.Length) : c.name;
    }
}
