using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>講完台詞後要玩家回答的問題（任務村民用）。onPick 收到選了第幾個（從 0 開始），回傳接著要講的台詞，null = 直接結束對話</summary>
public sealed class DialogueChoice
{
    public string question;
    public string[] options;
    public System.Func<int, string[]> onPick;
}

/// <summary>對話框商店的一個選項：左邊是名稱、右邊是價錢或狀態（「30 文」「裝備中」）</summary>
public struct ShopEntry
{
    public string label, detail;
    /// <summary>買得起 / 可以選（false = 畫成淡的、價錢變紅，仍然可以點，由商店決定怎麼回）</summary>
    public bool enabled;
    public ShopEntry(string label, string detail, bool enabled) { this.label = label; this.detail = detail; this.enabled = enabled; }
}

/// <summary>
/// 在對話框裡開的商店（取代 MerchantNPC 原本的「草藥換藥水」）：漁村的賣魚、茶屋甜點、行商的造型都用這個。
/// 台詞講完後打開；數字鍵 1 ~ Count 選商品，最後一個選項（或互動鍵 / 手把 B）是離開或返回上一頁。
/// </summary>
public interface IDialogueShop
{
    /// <summary>台詞講完時右下角的提示（「看看商品」「賣魚」）</summary>
    string HintLabel { get; }
    /// <summary>打開商店時老闆說的話</summary>
    string Open();
    /// <summary>身上有多少錢：畫面右上角的金幣旁邊顯示（-1 = 不顯示）</summary>
    int Wallet { get; }
    /// <summary>這一頁有幾個選項（不含最後的離開 / 返回）</summary>
    int Count { get; }
    ShopEntry Entry(int index);
    /// <summary>選了第 index 個：回傳老闆接著說的話（null = 不變）</summary>
    string Select(int index);
    /// <summary>最後一個選項的文字（「離開」「返回」）</summary>
    string LeaveLabel { get; }
    /// <summary>按了離開 / 返回：回傳老闆說的話 = 回到上一頁，null = 結束對話</summary>
    string Back();
}

/// <summary>
/// 商人：玩家走近時顯示「[E] 與流浪商人對話」，按下後開始引導式對話（畫面下方的對話框，文字逐字出現），
/// 每按一次空白鍵繼續下一句（文字還沒跑完時先直接顯示整句）。
/// 講完之後直接在對話框裡購買：
///   1. 治癒藥水：回復 30% 血量，草藥 ×4（之後按 Q 使用）
///   2. 精力藥水：喝下後精力全滿，草藥 ×3（之後按 G 使用）
///   3. 離開（或按 E）
/// 用數字鍵或滑鼠點選；用手把時十字鍵 ↑ ↓ 或左搖桿上下移動游標（亮起來的那一格）、A 選、B / Y 離開。
/// 第一次對話是完整的新手引導，之後再來只講幾句招呼。
/// 對話期間角色不能移動、跳躍、攻擊；關掉對話框的那一下空白鍵也不會跳起來。
/// </summary>
public class MerchantNPC : MonoBehaviour
{
    [Header("互動設定（按鍵統一用 InteractPrompt.InteractKey = E）")]
    [Tooltip("玩家離商人多近才可以對話 (公尺)")]
    public float interactRange = 3.0f;
    [Tooltip("舊的商店 UI Panel（已改成在對話中購買，這裡只會在開始時把它關掉）")]
    public GameObject shopCanvasUI;

    [Tooltip("對話框右邊半身像要拍的模型（留空 = 拍商人自己的模型）")]
    public GameObject portraitPrefab;

    [Header("對話行為（村民用，預設值 = 原本的商人）")]
    [Tooltip("講完之後打開商店；關掉就只是一般對話的村民")]
    public bool sellsGoods = true;
    [Tooltip("開始對話時轉身面向玩家（例如釣魚中的漁夫可以關掉）")]
    public bool facePlayerOnTalk = true;

    [Header("商品")]
    public string resourceName = "Herb";
    public string resourceDisplayName = "草藥";
    public int potionCost = 4;
    public int staminaPotionCost = 3;

    [Header("對話")]
    public string speakerName = "流浪商人";

    [Tooltip("台詞開頭是 @ 的那句是玩家說的：名字顯示這個、左邊的玩家半身像亮起來")]
    public string playerSpeakerName = "米格爾";
    [Tooltip("選了選項之後，玩家先把選的那句話說出來，再接 NPC 的回答")]
    public bool playerSaysChoice = true;
    [Tooltip("第一次對話：新手引導")]
    [TextArea(2, 4)]
    public string[] guideLines =
    {
        "喲，旅人！在這片沙漠還能遇到活人，真是稀奇。",
        "這顆星球被「時間吞噬者」佔據了。想離開這裡，就得打倒牠。",
        "四處長著的草藥別放過——靠近按 E 就能採集。拿來找我，我用草藥跟你換好東西。",
        "附近有個蜘蛛巢穴。小心那些卵，靠近就會孵化；蜘蛛被打痛了會鑽進沙裡，看到腳下冒紅光就快閃開！",
        "巢裡長著一株奇特的能力植物。你在那裡選擇的道路……跑速、力量、還是血量，會決定你之後的成長方向。",
        "營火靠近按 E 可以回復 40% 的血量。不過每座營火只能用一次，死了也不會再燒起來，省著點用。",
        "跟著地上流動的沙子走，就能找到時間吞噬者的廣場。入口立著一塊古老的石碑，碰過它之後，倒下時會在石碑旁重新站起來。",
        "對了，Boss 廣場的營火旁長著第二株能力植物。它會呼應你在蜘蛛巢穴的選擇，給你更強的力量。",
        "好啦，看看我的貨吧！",
    };
    [Tooltip("之後再來對話")]
    [TextArea(2, 4)]
    public string[] repeatLines =
    {
        "又見面了，旅人。草藥帶夠了嗎？",
    };
    [Tooltip("每秒顯示幾個字")]
    public float charsPerSecond = 40f;

    const Key ContinueKey = Key.Space;

    enum Mode { Idle, Talking, Shopping, Choosing, CustomShop }

    /// <summary>有設定的話，台詞講完打開這個商店（取代草藥換藥水；sellsGoods 不用打開）</summary>
    [System.NonSerialized] public IDialogueShop customShop;

    /// <summary>有設定的話，每次開始對話時用它決定台詞（取代 guideLines / repeatLines，任務進度用）</summary>
    [System.NonSerialized] public System.Func<string[]> linesProvider;
    /// <summary>有設定的話，每次開始對話時問它：講完台詞後要不要問玩家問題（回傳 null = 不問）</summary>
    [System.NonSerialized] public System.Func<DialogueChoice> choiceProvider;
    /// <summary>
    /// 所有 NPC 共用：開始對話時先問它，回傳台詞就改講這些（不問選項、不呼叫 linesProvider），回傳 null 照平常。
    /// 倒下被抬回村子後，村民的鼓勵（VillageReturn）用這個。
    /// </summary>
    public static System.Func<MerchantNPC, string[]> LinesOverride;
    DialogueChoice choice;
    bool pointerUnlocked;
    // 手把的游標：選項 / 商店裡亮起來的那一格（A 選它）
    int cursor, navDir;
    float navRepeat;

    /// <summary>手把上下移動游標（count = 一共幾格，含最後的離開），回傳 true = 這一幀按了 A</summary>
    bool PadCursor(int count)
    {
        if (count <= 0) return false;
        int d = PadInput.NavigatePressed(ref navDir, ref navRepeat);
        if (d != 0)
        {
            cursor = (cursor + d + count) % count;
            GameAudio.Play("SFX/RPG/bookFlip2", transform.position, 0.3f, 1.3f, 0.05f, 0.3f);
        }
        cursor = Mathf.Clamp(cursor, 0, count - 1);
        return PadInput.ConfirmPressed;
    }

    /// <summary>這一格要不要畫成被選到（最近用的是手把，游標停在這裡）</summary>
    bool PadSelected(int i) => PadInput.UsingPadRecently && cursor == i;

    Transform player;
    PlayerHealth playerHealth;
    PlayerInventory inventory;
    PlayerItems items;
    ThirdPersonController controller;
    ThirdPersonCamera cam;
    Mode mode = Mode.Idle;
    bool hasTalked;

    /// <summary>
    /// 跟這個人講過話了（記在存檔的旗標 talk.met.名字）：第一次的介紹 / 說明只講一次，重新進場景、讀檔也不會重講。
    /// VillageChatter、ShrineTrial、跑腿這些自己決定台詞的，也看同一個旗標
    /// </summary>
    public static string MetFlag(string speaker) => "talk.met." + speaker;
    public bool HasMet => hasTalked || (!string.IsNullOrEmpty(speakerName) && StoryProgress.Has(MetFlag(speakerName)));
    /// <summary>VillageChatter 已經裝過了（村民的對話庫只裝一次）</summary>
    [System.NonSerialized] public bool chatterInstalled;
    string[] lines;
    int lineIndex;
    float lineStartTime;
    string shopLine;
    // 開場劇情之後：商人頭上顯示指引標記，直到玩家第一次跟他說話
    bool guiding;
    // 按鍵離開商店時等下一幀才解除動作鎖：同一顆鍵（例如 3）這一幀不會再觸發技能
    bool leaveNextFrame;

    /// <summary>正在對話或購物中（例如會走路的村民要停下來）</summary>
    public bool InConversation => mode != Mode.Idle;

    /// <summary>開始在商人頭上顯示指引標記（第一次對話後消失）</summary>
    public void StartGuide() => guiding = !HasMet;

    /// <summary>不管有沒有講過話都顯示指引標記，下一次對話時消失（任務進度用）</summary>
    public void ShowGuideMarker() => guiding = true;

    void Start()
    {
        playerHealth = PlayerHealth.Find();
        if (playerHealth != null)
        {
            player = playerHealth.transform;
            controller = playerHealth.GetComponent<ThirdPersonController>();
        }
        else
        {
            Debug.LogError("[MerchantNPC] 場景裡找不到玩家（PlayerHealth）！");
        }

        if (shopCanvasUI != null) shopCanvasUI.SetActive(false);
        if (portraitPrefab != null) DialoguePortraits.UsePrefab(transform, portraitPrefab);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || player == null || GameUI.OverlayOpen) return; // 暫停選單開著時不處理

        if (leaveNextFrame)
        {
            leaveNextFrame = false;
            EndAll();
            return;
        }

        if (mode != Mode.Idle && playerHealth != null && playerHealth.IsDead)
        {
            EndAll();
            return;
        }

        switch (mode)
        {
            case Mode.Idle:
                if (playerHealth != null && playerHealth.IsDead) break;
                float dist = Vector3.Distance(transform.position, player.position);
                if (dist > interactRange) break;
                InteractPrompt.Offer(this, dist, $"與{speakerName}對話");
                if (InteractPrompt.Pressed(this)) StartTalk();
                break;

            case Mode.Talking:
                if (kb[ContinueKey].wasPressedThisFrame || PadInput.ConfirmPressed) Advance();
                break;

            case Mode.Shopping:
                // 手把：十字鍵 ↑ ↓ / 左搖桿移動游標、A 選，B / Y 離開
                int pad = PadCursor(3) ? cursor + 1 : 0;
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame || pad == 1) Buy(PlayerItems.HealingPotion);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame || pad == 2) Buy(PlayerItems.StaminaPotion);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame || pad == 3
                         || InputBindings.Pressed(GameAction.Interact) || PadInput.CancelPressed) leaveNextFrame = true;
                break;

            case Mode.Choosing:
                int padChoice = PadCursor(choice.options.Length) ? cursor + 1 : 0;
                for (int i = 0; i < choice.options.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame || padChoice == i + 1)
                    {
                        Pick(i);
                        return;
                    }
                // 互動鍵 / 手把 B = 選最後一個（「先不用」這類的選項）
                if (InputBindings.Pressed(GameAction.Interact) || PadInput.CancelPressed) Pick(choice.options.Length - 1);
                break;

            case Mode.CustomShop:
                int count = customShop.Count;
                int padShop = PadCursor(count + 1) ? cursor + 1 : 0;
                for (int i = 0; i <= count && i < 9; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame || padShop == i + 1)
                    {
                        if (i < count) ShopSelect(i);
                        else ShopBack();
                        return;
                    }
                if (InputBindings.Pressed(GameAction.Interact) || PadInput.CancelPressed) ShopBack();
                break;
        }
    }

    void StartTalk()
    {
        inventory = player.GetComponent<PlayerInventory>();
        items = player.GetComponent<PlayerItems>();
        var overrideLines = LinesOverride?.Invoke(this);
        lines = overrideLines ?? (linesProvider != null ? linesProvider() : HasMet || guideLines.Length == 0 ? repeatLines : guideLines);
        choice = overrideLines != null ? null : choiceProvider != null ? choiceProvider() : null;
        hasTalked = true;
        if (overrideLines == null && !string.IsNullOrEmpty(speakerName)) StoryProgress.Set(MetFlag(speakerName));
        guiding = false;
        lineIndex = 0;
        lineStartTime = Time.unscaledTime;
        mode = Mode.Talking;
        SetPlayerInput(false);
        if (facePlayerOnTalk) FacePlayer();
        GameAudio.Play("SFX/RPG/bookOpen", transform.position, 0.7f, 1.1f, 0f, 0.3f);
        if (lines == null || lines.Length == 0) FinishLines();
        else SpeakLine();
    }

    /// <summary>台詞開頭是 @：玩家說的</summary>
    static bool IsPlayerLine(string line) => !string.IsNullOrEmpty(line) && line[0] == '@';
    static string LineText(string line) => IsPlayerLine(line) ? line.Substring(1) : line;

    /// <summary>村民共用的台詞依當前說話者選擇日文聲線。</summary>
    void SpeakLine()
    {
        if (lines == null || lineIndex >= lines.Length) return;
        bool p = IsPlayerLine(lines[lineIndex]);
        DialogueVoice.Speak(lines[lineIndex], p && player != null ? player.position : transform.position,
                            p ? playerSpeakerName : speakerName);
    }

    /// <summary>選項變成玩家說的話：去掉括號裡的說明（「弓與小刀（箭 6 支）」→「弓與小刀」）</summary>
    static string SpokenOption(string option)
    {
        if (string.IsNullOrEmpty(option)) return option;
        int k = option.IndexOf('（');
        if (k < 0) k = option.IndexOf('(');
        return (k > 0 ? option.Substring(0, k) : option).Trim();
    }

    /// <summary>台詞講完：商人打開商店，村民直接結束對話</summary>
    void FinishLines()
    {
        if (choice != null) OpenChoice();
        else if (customShop != null) OpenCustomShop();
        else if (sellsGoods) OpenShop();
        else EndAll();
    }

    void OpenCustomShop()
    {
        cursor = 0;
        mode = Mode.CustomShop;
        SetShopLine(customShop.Open());
        UnlockPointer();
    }

    void SetShopLine(string line)
    {
        if (line == null) return;
        shopLine = line;
        lineStartTime = Time.unscaledTime;
        DialogueVoice.Speak(shopLine, transform.position, speakerName);
    }

    void ShopSelect(int index)
    {
        if (customShop == null) return;
        string leaveBefore = customShop.LeaveLabel;
        SetShopLine(customShop.Select(index));
        if (customShop.LeaveLabel != leaveBefore) cursor = 0; // 換了一頁（例如選了「帽子」）
    }

    void ShopBack()
    {
        if (customShop == null) { leaveNextFrame = true; return; }
        string line = customShop.Back();
        if (line == null) leaveNextFrame = true; // 等下一幀才解除動作鎖：同一顆鍵這一幀不會再觸發技能
        else
        {
            GameAudio.Play("SFX/RPG/bookFlip1", transform.position, 0.5f, 1f, 0.1f, 0.3f);
            SetShopLine(line);
            cursor = 0;
        }
    }

    void Advance()
    {
        // 文字還在逐字出現：先整句顯示
        if (VisibleChars() < lines[lineIndex].Length)
        {
            lineStartTime = -9999f;
            return;
        }
        lineIndex++;
        lineStartTime = Time.unscaledTime;
        GameAudio.Play("SFX/RPG/bookFlip1", transform.position, 0.5f, 1f, 0.1f, 0.3f);
        if (lineIndex >= lines.Length) FinishLines();
        else SpeakLine();
    }

    int VisibleChars() => Mathf.FloorToInt((Time.unscaledTime - lineStartTime) * charsPerSecond);

    void OpenShop()
    {
        cursor = 0;
        mode = Mode.Shopping;
        shopLine = "想要什麼？";
        DialogueVoice.Speak(shopLine, transform.position, speakerName);
        lineStartTime = Time.unscaledTime;
        UnlockPointer();
    }

    void OpenChoice()
    {
        cursor = 0;
        mode = Mode.Choosing;
        lineStartTime = Time.unscaledTime;
        if (choice != null) DialogueVoice.Speak(choice.question, transform.position, speakerName);
        UnlockPointer();
    }

    /// <summary>選了第 index 個選項：講回覆的台詞，沒有台詞就結束對話</summary>
    void Pick(int index)
    {
        var picked = choice;
        choice = null;
        string[] reply = picked.onPick?.Invoke(index);
        RestorePointer();
        GameAudio.Play("SFX/RPG/bookFlip1", transform.position, 0.5f, 1f, 0.1f, 0.3f);
        if (reply == null || reply.Length == 0)
        {
            leaveNextFrame = true; // 等下一幀才解除動作鎖：同一顆鍵這一幀不會再觸發技能
            return;
        }
        lines = reply;
        // 玩家先把選的話說出來
        if (playerSaysChoice && index >= 0 && index < picked.options.Length && !string.IsNullOrEmpty(picked.options[index]))
        {
            var withPlayer = new string[reply.Length + 1];
            withPlayer[0] = "@" + SpokenOption(picked.options[index]);
            System.Array.Copy(reply, 0, withPlayer, 1, reply.Length);
            lines = withPlayer;
        }
        lineIndex = 0;
        lineStartTime = Time.unscaledTime;
        mode = Mode.Talking;
        SpeakLine();
    }

    /// <summary>鏡頭在滑鼠沒鎖定時點左鍵會重新鎖定，要點選項時先關掉，選項才點得到</summary>
    void UnlockPointer()
    {
        cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.enabled = false;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        pointerUnlocked = true;
    }

    void RestorePointer()
    {
        if (!pointerUnlocked) return;
        pointerUnlocked = false;
        if (cam != null) cam.enabled = true;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    int Herbs => inventory != null ? inventory.GetResource(resourceName) : 0;

    void Buy(string item)
    {
        bool potion = item == PlayerItems.HealingPotion;
        int cost = potion ? potionCost : staminaPotionCost;
        string itemName = potion ? "治癒藥水" : "精力藥水";
        if (inventory == null || items == null || !inventory.ConsumeResource(resourceName, cost))
        {
            shopLine = $"{resourceDisplayName}不夠喔，{itemName}要 {cost} 株{resourceDisplayName}。";
            GameAudio.Play("SFX/RPG/metalClick", transform.position, 0.6f, 0.7f, 0f, 0.3f);
        }
        else
        {
            items.Add(item, 1);
            ItemToast.Show(itemName, 1, $"持有 {items.Count(item)}　按 {(potion ? items.potionKey : items.staminaPotionKey)} 喝");
            shopLine = potion
                ? $"成交！治癒藥水一瓶。受傷時按 {items.potionKey} 喝下去，喝的時候會走得比較慢。倒下之後藥水會補回來。"
                : $"成交！精力藥水一瓶。跑不動的時候按 {items.staminaPotionKey} 喝下去，精力馬上全滿。";
            GameAudio.Play("SFX/RPG/handleCoins", transform.position, 0.9f, 1f, 0.05f, 0.3f);
        }
        DialogueVoice.Speak(shopLine, transform.position, speakerName);
        lineStartTime = Time.unscaledTime;
    }

    void EndAll()
    {
        if (mode == Mode.Shopping || mode == Mode.CustomShop) GameAudio.Play("SFX/RPG/bookClose", transform.position, 0.6f, 1.1f, 0f, 0.3f);
        RestorePointer();
        bool wasTalking = mode != Mode.Idle;
        if (wasTalking) DialogueVoice.Stop();
        mode = Mode.Idle;
        choice = null;
        if (wasTalking) SetPlayerInput(true);
    }

    /// <summary>對話中：不能移動、跳躍、翻滾、攻擊；結束時這一下空白鍵也不會跳</summary>
    void SetPlayerInput(bool on)
    {
        if (controller == null) return;
        if (on)
        {
            controller.UnlockActions();
            controller.SuppressJump(0.3f);
            if (playerHealth == null || !playerHealth.IsDead) controller.inputEnabled = true;
        }
        else
        {
            controller.LockActions();
            controller.inputEnabled = false;
        }
    }

    void FacePlayer()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }

    void OnDisable()
    {
        if (mode != Mode.Idle) EndAll();
    }

    // ---------------- UI ----------------

    void OnGUI()
    {
        if(!CalligraphyWorldIsolation.Allows(transform))return;
        if (GameUI.OverlayOpen) return;
        // 對話框蓋在畫面下方的操作說明（-1100）上面，選項才不會被擋住；劇情對話（-1200）仍在最上層
        GUI.depth = mode == Mode.Idle ? 0 : -1150;
        if (guiding && mode == Mode.Idle && !StoryDialogue.Active) DrawGuideMarker();
        switch (mode)
        {
            case Mode.Talking:
                if (lines != null && lineIndex < lines.Length)
                {
                    bool last = lineIndex == lines.Length - 1;
                    bool playerLine = IsPlayerLine(lines[lineIndex]);
                    string text = LineText(lines[lineIndex]);
                    var box = DrawBox(170f, text, playerLine);
                    bool done = VisibleChars() >= text.Length;
                    float a = done ? 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f) : 0.4f;
                    Hint(box, $"{lineIndex + 1}/{lines.Length}", "Space", !last ? "繼續" : choice != null ? "回答"
                         : customShop != null ? customShop.HintLabel : sellsGoods ? "看看商品" : "結束", a);
                }
                break;

            case Mode.Shopping:
                DrawShop();
                break;

            case Mode.Choosing:
                if (choice != null) DrawChoice();
                break;

            case Mode.CustomShop:
                if (customShop != null) DrawCustomShop();
                break;
        }
        GUI.color = Color.white;
    }

    /// <summary>對話框商店：老闆的話、右上角的錢、一排商品（數字鍵），最後一個是離開 / 返回</summary>
    void DrawCustomShop()
    {
        int count = customShop.Count;
        float oh = count > 4 ? 38f : 42f, gap = count > 4 ? 6f : 8f;
        var box = DrawBox(104f + (count + 1) * (oh + gap) + 12f, shopLine ?? "");
        if (customShop.Wallet >= 0) CoinHud.Draw(customShop.Wallet); // 畫面右上角：小判金幣 + 錢
        float ox = box.x + 24f, ow = box.width - 48f, oy = box.y + 104f;
        int clicked = -1;
        for (int i = 0; i <= count; i++)
        {
            var r = new Rect(ox, oy, ow, oh);
            bool leave = i == count;
            var e = leave ? new ShopEntry($"{customShop.LeaveLabel}（或按 {InteractPrompt.KeyName}）", null, true) : customShop.Entry(i);
            if (GameUI.Option(r, e.enabled, true, PadSelected(i))) clicked = i;
            GameUI.Key(new Rect(r.x + 10f, r.y + (oh - 24f) * 0.5f, 24f, 24f), (i + 1).ToString(), e.enabled ? 1f : 0.55f, true);
            GUI.color = e.enabled ? GameUI.Ink : GameUI.InkMuted;
            GUI.Label(new Rect(r.x + 44f, r.y, r.width - 52f, r.height), e.label, OptionText);
            if (!string.IsNullOrEmpty(e.detail))
            {
                GUI.color = e.enabled ? GameUI.InkGood : GameUI.InkBad;
                GUI.Label(new Rect(r.x, r.y, r.width - 14f, r.height), e.detail, new GUIStyle(GameUI.SmallRight) { fontStyle = FontStyle.Bold });
            }
            GUI.color = Color.white;
            oy += oh + gap;
        }
        if (clicked >= 0 && clicked < count) ShopSelect(clicked);
        else if (clicked == count) ShopBack();
    }

    /// <summary>對話框：名字 + 逐字出現的文字，回傳框的位置</summary>
    Rect DrawBox(float h, string line, bool playerSpeaks = false)
    {
        float w = Mathf.Min(900f, Screen.width - 80f);
        var box = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 40f, w, h);
        // 左邊玩家、右邊商人的半身像（商人在說話）
        StoryDialogue.DrawPortraits(box, player, transform, playerSpeaks, !playerSpeaks);
        GameUI.ScrollPanel(box); // 卷軸的上半截（下半截在畫面外）
        GUI.color = GameUI.OnPaper(playerSpeaks ? PlanetStory.PlayerColor : GameUI.Accent); // 紙是淺色的：名字、字都用深色
        GUI.Label(new Rect(box.x + 24f, box.y + 12f, box.width - 48f, 30f), playerSpeaks ? playerSpeakerName : speakerName, new GUIStyle(GameUI.Body) { fontStyle = FontStyle.Bold });

        int n = Mathf.Clamp(VisibleChars(), 0, line.Length);
        GUI.color = GameUI.Ink;
        GUI.Label(new Rect(box.x + 24f, box.y + 46f, box.width - 48f, 60f), line.Substring(0, n), GameUI.Body);
        GUI.color = Color.white;
        return box;
    }

    /// <summary>框右下角的操作提示：「1/9　[Space] 繼續」</summary>
    void Hint(Rect box, string left, string key, string action, float alpha)
    {
        float y = box.yMax - 34f;
        var right = GameUI.SmallRight;
        float actionW = right.CalcSize(new GUIContent(action)).x;
        float keyW = 58f;
        float x = box.xMax - 24f - actionW;
        GUI.color = new Color(GameUI.Ink.r, GameUI.Ink.g, GameUI.Ink.b, alpha);
        GUI.Label(new Rect(x, y, actionW, 24f), action, right);
        GameUI.Key(new Rect(x - keyW - 6f, y, keyW, 24f), key, alpha, true);
        GUI.color = new Color(GameUI.InkMuted.r, GameUI.InkMuted.g, GameUI.InkMuted.b, alpha);
        GUI.Label(new Rect(x - keyW - 120f, y, 100f, 24f), left, right);
        GUI.color = Color.white;
    }

    void DrawChoice()
    {
        const float optionH = 42f, gap = 8f, top = 92f;
        var box = DrawBox(top + choice.options.Length * (optionH + gap) + 8f, choice.question);
        float oy = box.y + top;
        int clicked = -1;
        for (int i = 0; i < choice.options.Length; i++)
        {
            var r = new Rect(box.x + 24f, oy, box.width - 48f, optionH);
            if (GameUI.Option(r, true, true, PadSelected(i))) clicked = i;
            GameUI.Key(new Rect(r.x + 10f, r.y + 9f, 24f, 24f), (i + 1).ToString(), 1f, true);
            GUI.color = GameUI.Ink;
            GUI.Label(new Rect(r.x + 44f, r.y, r.width - 52f, r.height), choice.options[i], OptionText);
            GUI.color = Color.white;
            oy += optionH + gap;
        }
        if (clicked >= 0) Pick(clicked);
    }

    void DrawShop()
    {
        var box = DrawBox(290f, shopLine);

        // 右上角：身上的草藥
        GUI.color = GameUI.InkGood;
        GUI.Label(new Rect(box.x, box.y + 12f, box.width - 24f, 30f), $"{resourceDisplayName}：{Herbs}",
                  new GUIStyle(GameUI.SmallRight) { fontSize = 18, fontStyle = FontStyle.Bold });

        float ox = box.x + 24f, ow = box.width - 48f, oh = 42f;
        float oy = box.y + 104f;
        if (Option(new Rect(ox, oy, ow, oh), "1", "治癒藥水　回復 30% 血量",
                   potionCost, items != null ? items.Count(PlayerItems.HealingPotion) : 0, PadSelected(0)))
            Buy(PlayerItems.HealingPotion);
        oy += oh + 8f;
        if (Option(new Rect(ox, oy, ow, oh), "2", "精力藥水　喝下後精力全滿",
                   staminaPotionCost, items != null ? items.Count(PlayerItems.StaminaPotion) : 0, PadSelected(1)))
            Buy(PlayerItems.StaminaPotion);
        oy += oh + 8f;
        GUI.color = Color.white;
        var leave = new Rect(ox, oy, ow, oh);
        bool leaveClicked = GameUI.Option(leave, true, true, PadSelected(2));
        GameUI.Key(new Rect(leave.x + 10f, leave.y + 9f, 24f, 24f), "3", 1f, true);
        GUI.color = GameUI.Ink;
        GUI.Label(new Rect(leave.x + 44f, leave.y, leave.width - 52f, leave.height), $"離開（或按 {InteractPrompt.KeyName}）", OptionText);
        GUI.color = Color.white;
        if (leaveClicked) EndAll();
    }

    static GUIStyle OptionText => new GUIStyle(GameUI.Small) { fontSize = 18 };

    [System.NonSerialized] GUIStyle markerStyle;

    /// <summary>商人頭上跳動的「!」和距離；商人在畫面外時貼在畫面邊緣指出方向</summary>
    void DrawGuideMarker()
    {
        var cam = Camera.main;
        if (cam == null || player == null) return;
        Vector3 head = transform.position + Vector3.up * 2.6f;
        Vector3 sp = cam.WorldToScreenPoint(head);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; } // 在背後：上下左右顛倒
        float x = sp.x, y = Screen.height - sp.y;
        const float m = 48f;
        bool offscreen = behind || x < m || x > Screen.width - m || y < m || y > Screen.height - m;
        if (offscreen)
        {
            // 從畫面中央往商人的方向，貼到畫面邊緣
            Vector2 c = new Vector2(Screen.width, Screen.height) * 0.5f;
            Vector2 d = new Vector2(x, y) - c;
            if (d.sqrMagnitude < 1f) d = Vector2.up;
            float k = Mathf.Min((c.x - m) / Mathf.Max(0.01f, Mathf.Abs(d.x)), (c.y - m) / Mathf.Max(0.01f, Mathf.Abs(d.y)));
            x = c.x + d.x * k;
            y = c.y + d.y * k;
        }
        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 6f;
        markerStyle ??= new GUIStyle(GameUI.Title) { fontSize = 40, alignment = TextAnchor.MiddleCenter };
        GameUI.Shadowed(new Rect(x - 30f, y - 40f + bob, 60f, 50f), "!", markerStyle, PlanetStory.MerchantColor);
        float dist = Vector3.Distance(player.position, transform.position);
        GameUI.Shadowed(new Rect(x - 60f, y + 10f + bob, 120f, 22f), $"{dist:0} m", GameUI.Center, PlanetStory.MerchantColor);
    }

    bool Option(Rect r, string key, string text, int cost, int owned, bool selected)
    {
        bool afford = Herbs >= cost;
        bool clicked = GameUI.Option(r, afford, true, selected);
        GameUI.Key(new Rect(r.x + 10f, r.y + 9f, 24f, 24f), key, afford ? 1f : 0.55f, true);
        GUI.color = afford ? GameUI.Ink : GameUI.InkMuted;
        GUI.Label(new Rect(r.x + 44f, r.y, r.width - 52f, r.height), text, OptionText);
        GUI.color = afford ? GameUI.InkGood : GameUI.InkBad;
        GUI.Label(new Rect(r.x, r.y, r.width - 14f, r.height), $"持有 {owned}　{resourceDisplayName} ×{cost}",
                  new GUIStyle(GameUI.SmallRight) { fontStyle = FontStyle.Bold });
        return clicked;
    }
}
