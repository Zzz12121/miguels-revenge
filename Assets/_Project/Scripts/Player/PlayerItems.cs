using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家的消耗品（在商人那裡用草藥買）：
///   - 治癒藥水：按 Q 喝，花 1.8 秒喝完（期間可以走動但比較慢，不能攻擊、放技能、翻滾、跳），喝完回復 30% 最大生命
///     動作（PotionSip）：武器收起來，右手從腰間拿出小藥瓶舉到嘴邊仰頭喝，喝完放回去再拿出武器
///   - 精力藥水：按 G 喝，一樣花 1.8 秒喝完，喝完精力全滿
/// 數量存在 PlayerInventory（跟草藥一樣），所以會跟著換關卡 / 存檔。
/// 藥水像原素瓶：倒下就補回「拿到過的總數」（治癒、精力藥水都是），喝掉的會回來。
/// 倒下的那一刻就補（不是重生時才補）：被抬回村子、孤島重來這種換場景的倒下不會觸發重生，背包照樣跟著帶過去。
/// 身上有消耗品時，畫面右下角顯示數量和按鍵。PlayerHealth 會自動加上這個元件。
/// </summary>
public class PlayerItems : MonoBehaviour
{
    public const string HealingPotion = "HealingPotion";
    /// <summary>買過幾瓶治癒藥水（重生時補到這個數量）</summary>
    public const string HealingPotionMax = "HealingPotionMax";
    public const string StaminaPotion = "StaminaPotion";
    /// <summary>拿到過幾瓶精力藥水（倒下時補到這個數量）</summary>
    public const string StaminaPotionMax = "StaminaPotionMax";
    public static readonly Color StaminaColor = new Color(0.96f, 0.92f, 0.82f);

    public Key potionKey = Key.Q;
    public Key staminaPotionKey = Key.G;
    [Tooltip("治癒藥水回復最大生命的比例")]
    public float potionHealRatio = 0.3f;
    [Tooltip("喝藥水要花多久 (秒)")]
    public float drinkTime = PotionSip.Base; // 拿出來 0.3 秒、在嘴前喝 1.2 秒、收回去 0.3 秒
    [Tooltip("喝藥水時的移動速度倍率")]
    [Range(0f, 1f)] public float drinkMoveMultiplier = 0.6f;
    [Tooltip("兩次使用之間的冷卻 (秒)")]
    public float useCooldown = 0.6f;

    /// <summary>正在喝藥水</summary>
    public bool IsDrinking { get; private set; }
    float drinkStart;
    bool drinkingStamina;
    Coroutine drinkRoutine;

    PlayerHealth health;
    ThirdPersonController controller;
    PlayerCombat combat;
    float nextUseTime;
    const string DormantScroll = "卷軸毫無反應。";
    float scrollBufferUntil = float.NegativeInfinity;
    Texture2D scrollIcon;
    float messageTime = float.NegativeInfinity;
    string message;

    [Header("動畫（Animator 裡的狀態名稱）")]
    public string drinkAnimation = "agree";
    public string doubleJumpAnimation = "Jump";

    PlayerVisualAnimator visual;

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<ThirdPersonController>();
        combat = GetComponent<PlayerCombat>();
        visual = GetComponent<PlayerVisualAnimator>();
    }

    void OnEnable()
    {
        if (health != null)
        {
            health.OnRespawned += RefillPotions;
            health.OnDied += CancelDrink;
            health.OnDied += RefillOnDeath;
        }
        if (controller != null) controller.OnDoubleJump += PlayDoubleJump;
    }

    void OnDisable()
    {
        HudTop = -1f;   // 換場景 / 沒有道具格了：弓箭那一格回到原本的位置
        if (health != null)
        {
            health.OnRespawned -= RefillPotions;
            health.OnDied -= CancelDrink;
            health.OnDied -= RefillOnDeath;
        }
        if (controller != null) controller.OnDoubleJump -= PlayDoubleJump;
        CancelDrink();
    }

    void PlayDoubleJump()
    {
        if (visual != null) visual.PlayGesture(doubleJumpAnimation, 0.6f);
    }

    bool refilledOnDeath;

    /// <summary>倒下的那一刻：兩種藥水都補回拿到過的總數（重生時再說一聲）</summary>
    void RefillOnDeath()
    {
        refilledOnDeath = Refill(HealingPotion, HealingPotionMax) | Refill(StaminaPotion, StaminaPotionMax) || refilledOnDeath;
    }

    /// <summary>重生時：還沒補的補滿，提示「藥水已補滿」</summary>
    void RefillPotions()
    {
        bool any = Refill(HealingPotion, HealingPotionMax) | Refill(StaminaPotion, StaminaPotionMax) || refilledOnDeath;
        refilledOnDeath = false;
        if (any) Say("藥水已補滿");
    }

    /// <summary>
    /// 倒下後整個場景重新載入（孤島從吊橋重來）時呼叫：重新載入套用的是進場景時的狀態，倒下那一刻補的藥水不算，
    /// 這裡再補一次（兩種藥水都補回拿到過的總數），有補就提示「藥水已補滿」
    /// </summary>
    public void RefillAll() => RefillPotions();

    // 以持有上限判斷已領取的數量。換場景、讀檔都不會把喝掉的藥補回來。
    internal void EnsureQuickSupplies()
    {
        EnsureCapacity(HealingPotion, HealingPotionMax);
        EnsureCapacity(StaminaPotion, StaminaPotionMax);

        void EnsureCapacity(string item, string maxKey)
        {
            int stock = Count(item), capacity = Count(maxKey);
            if (stock > capacity) Inventory.AddResource(maxKey, stock - capacity);
            int missing = 2 - Mathf.Max(stock, capacity);
            if (missing > 0) Add(item, missing);
        }
    }

    /// <summary>把 item 補到 maxKey 記的數量；舊存檔沒記總數（手上比總數多）就把總數補上。回傳有沒有補</summary>
    bool Refill(string item, string maxKey)
    {
        var inv = Inventory;
        if (inv == null) return false;
        int max = inv.GetResource(maxKey), now = inv.GetResource(item);
        if (now > max) { inv.AddResource(maxKey, now - max); return false; }
        if (now == max) return false;
        inv.AddResource(item, max - now);
        return true;
    }

    PlayerInventory Inventory => GetComponent<PlayerInventory>();

    public int Count(string item)
    {
        var inv = Inventory;
        return inv != null ? inv.GetResource(item) : 0;
    }

    public void Add(string item, int amount)
    {
        var inv = Inventory;
        if (inv == null) inv = gameObject.AddComponent<PlayerInventory>();
        inv.AddResource(item, amount);
        if (item == HealingPotion) inv.AddResource(HealingPotionMax, amount);
        else if (item == StaminaPotion) inv.AddResource(StaminaPotionMax, amount);
    }

    /// <summary>現在能不能使用道具（死亡、對話、選單、暫停、喝藥中、翻滾中都不行）</summary>
    bool CanUse()
    {
        if (IsDrinking || (health != null && health.IsDead)) return false;
        if (controller != null && (!controller.inputEnabled || controller.ActionsLocked || controller.IsRolling)) return false;
        if (combat != null && (combat.IsAttacking || combat.IsShieldBashing)) return false;
        if (Time.timeScale <= 0f || Cursor.lockState != CursorLockMode.Locked) return false;
        return !GameUI.OverlayOpen;
    }

    void Update()
    {
        ScrollInput();
        var kb = Keyboard.current;
        if (kb == null || Time.time < nextUseTime || !CanUse()) return;
        if (InputBindings.Pressed(GameAction.HealPotion)) DrinkPotion();                 // 預設 Q / 手把 R3
        else if (InputBindings.Pressed(GameAction.StaminaPotion)) DrinkStaminaPotion();  // 預設 G / 手把 L3
        else if (InputBindings.Pressed(GameAction.BatPowder) && !PowderKeyIsInteract()) ThrowPowder();   // 預設 F / 手把 ○
    }

    /// <summary>撒石粉和互動 / 取消綁在同一顆手把鍵（預設 ○）時：旁邊有可以互動的東西就先互動、瞄準中就是取消，都不撒石粉</summary>
    static bool PowderKeyIsInteract()
    {
        if (!InputBindings.PadPressed(GameAction.BatPowder)) return false;
        // ○ 也是「取消瞄準」：技能 / 牽引瞄準中、或選了技能 1 時按 ○ 是取消，不撒石粉
        if (SkillAimCancellation.IsAiming || InputBindings.PadShouldersReserved) return true;
        return InteractPrompt.HasFocus && InputBindings.PadPath(GameAction.BatPowder) == InputBindings.PadPath(GameAction.Interact);
    }

    /// <summary>撒石粉：BatPowder.Duration 秒內蝙蝠打不到玩家（不用花時間，馬上撒出去）</summary>
    void ThrowPowder()
    {
        if (BatPowder.Active) { Say($"石粉還有效（{BatPowder.Remaining:0} 秒）"); return; }
        if (!BatPowder.Use(health)) { Say("沒有石粉（撿地上發著微光的石頭）"); return; }
        nextUseTime = Time.time + useCooldown;
        Say($"撒出石粉！{BatPowder.Duration:0} 秒內蝙蝠找不到你");
    }

    void DrinkPotion()
    {
        if (Count(HealingPotion) <= 0) { Say("沒有治癒藥水"); return; }
        if (health.Health >= health.maxHealth) { Say("血量已滿"); return; }
        Inventory.ConsumeResource(HealingPotion, 1);
        drinkRoutine = StartCoroutine(Drink(false));
    }

    void DrinkStaminaPotion()
    {
        var stamina = GetComponent<PlayerStamina>();
        if (Count(StaminaPotion) <= 0) { Say("沒有精力藥水"); return; }
        if (stamina == null || stamina.Stamina01 >= 0.999f) { Say("精力已滿"); return; }
        Inventory.ConsumeResource(StaminaPotion, 1);
        drinkRoutine = StartCoroutine(Drink(true));
    }

    /// <summary>喝藥水：drinkTime 秒內移動變慢、不能做其他動作，喝完才生效（治癒：回血；精力：精力全滿）</summary>
    IEnumerator Drink(bool staminaPotion)
    {
        IsDrinking = true;
        drinkingStamina = staminaPotion;
        drinkStart = Time.time;
        if (controller != null)
        {
            controller.LockActions();
            controller.ApplyTemporarySpeedMultiplier(drinkMoveMultiplier, drinkTime);
        }
        GameAudio.Play("SFX/RPG/beltHandle1", transform.position, 0.7f, 1.2f, 0.05f, 0.3f);
        // 拿起藥瓶喝的動作（邊走邊喝也可以；攻擊、技能被上面的 LockActions 擋住）
        var sip = GetComponent<PotionSip>();
        if (sip == null) sip = gameObject.AddComponent<PotionSip>();
        sip.Begin(drinkTime, staminaPotion ? StaminaColor : GameUI.Good);

        yield return new WaitForSeconds(drinkTime);

        if (staminaPotion)
        {
            var stamina = GetComponent<PlayerStamina>();
            if (stamina != null) stamina.Refill();
            Say("精力全滿");
        }
        else
        {
            float amount = health.maxHealth * potionHealRatio;
            health.Heal(amount);
            CombatVFX.Heal(transform);
            Say($"回復 {amount:0} 點生命");
        }
        GameAudio.Play("SFX/RPG/bookPlace1", transform.position, 0.8f, 1.4f, 0.05f, 0.3f);
        EndDrink();
    }

    void EndDrink()
    {
        if (!IsDrinking) return;
        IsDrinking = false;
        drinkRoutine = null;
        nextUseTime = Time.time + useCooldown;
        if (controller != null) controller.UnlockActions();
    }

    /// <summary>死掉時中斷（藥水已經喝掉了，倒下時會補回來）</summary>
    void CancelDrink()
    {
        if (drinkRoutine != null) StopCoroutine(drinkRoutine);
        var sip = GetComponent<PotionSip>();
        if (sip != null) sip.Stop();
        EndDrink();
    }

    // The tutorial previews the same responsive slot without granting or consuming an item.
    internal bool PractisingScroll { get; set; }

    // Never carry an input across a pause, pickup, death or the awakening edge.
    void ScrollInput()
    {
        if (PractisingScroll || Count(UnknownScrollPickup.Item) == 0 || !health || health.IsDead ||
            SkillAimCancellation.IsAiming || BowVolleyCinematic.Active ||
            !controller || !controller.inputEnabled || Time.timeScale <= 0 || GameUI.OverlayOpen ||
            StoryDialogue.Active || (GameManager.Instance && GameManager.Instance.IsLoading))
        {
            scrollBufferUntil = float.NegativeInfinity;
            return;
        }
        var finale = InkboundFinale.Current;
        bool shared = InputBindings.PadPressed(GameAction.UseScroll) &&
                      InputBindings.PadPath(GameAction.Interact) == InputBindings.PadPath(GameAction.UseScroll);
        if (InputBindings.Pressed(GameAction.UseScroll) && (!shared || !InteractPrompt.HasFocus))
        {
            if (!finale || !finale.Awakened)
            {
                if (CanUse()) Say(DormantScroll);
                return;
            }
            scrollBufferUntil = Time.unscaledTime + .15f;
        }
        if (Time.unscaledTime > scrollBufferUntil || !CanUse() || !finale) return;
        if (finale.TryActivate(health)) scrollBufferUntil = float.NegativeInfinity;
    }

    void Say(string text)
    {
        message = text;
        messageTime = Time.time;
    }

    // ---------- 右下角：身上的消耗品；喝藥水時畫面下方顯示進度 ----------
    // 跟選單、拿到物品的提示同一塊布（GameUI.PaperPanel），墨色的字；名字底下一筆淡淡的藥水顏色（跟血條、精力條同一套）

    /// <summary>布上的藥水顏色：治癒 = 血條液面的暗朱紅、精力 = 精力條的白綠霧（布上要深一點才看得到）、石粉 = 灰</summary>
    static readonly Color HealInk = new Color(0.56f, 0.14f, 0.12f);
    static readonly Color StaminaInk = new Color(0.24f, 0.5f, 0.44f);
    static readonly Color PowderInk = new Color(0.42f, 0.39f, 0.34f);

    /// <summary>右下角這一疊道具格最上面的 y（HUD 座標，GameUI.Hud）：弓箭那一格疊在它上面，不會互相蓋住。還沒畫過 = -1</summary>
    public static float HudTop { get; private set; } = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetHudTop() => HudTop = -1f;

    void OnGUI()
    {
        if (GameUI.OverlayOpen || VitalsHud.Hidden) return;

        // 跟其他角落的 HUD 一起照螢幕大小放大（GameUI.Hud）：下面都是放大前的像素，靠右下用 HudW / HudH
        using var hud = GameUI.Hud();
        const float w = 220f, h = 40f, gap = 12f, margin = 24f;   // 布的毛邊會往外多一點：格子之間留寬一點
        float x = GameUI.HudW - w - margin;
        float y = GameUI.HudH - margin - h;
        int potions = Count(HealingPotion), potionMax = Count(HealingPotionMax), staminaPotions = Count(StaminaPotion), staminaMax = Count(StaminaPotionMax);
        int powder = BatPowder.Stock;
        if (powder > 0 || BatPowder.Active)
        {
            string label = BatPowder.Active ? $"石粉 {BatPowder.Remaining:0}s" : "石粉";
            Slot(new Rect(x, y, w, h), InputBindings.DisplayName(GameAction.BatPowder), label, $"×{powder}", PowderInk, powder > 0 && !BatPowder.Active);
            y -= h + gap;
        }
        // 蝙蝠群來了：提醒撒石粉
        if (powder > 0 && !BatPowder.Active && BatPowder.SwarmWarning && Mathf.Repeat(Time.time, 0.8f) < 0.55f)
            GameUI.Banner($"蝙蝠來了！按【{InputBindings.DisplayName(GameAction.BatPowder)}】撒石粉", new Color(1f, 0.9f, 0.6f));
        // 喝光了也繼續顯示（0 / 3），提醒倒下後會補回來
        if (staminaPotions > 0 || staminaMax > 0)
        {
            string count = staminaMax > 0 ? $"{staminaPotions}/{staminaMax}" : $"×{staminaPotions}";
            Slot(new Rect(x, y, w, h), InputBindings.DisplayName(GameAction.StaminaPotion), "精力藥水", count, StaminaInk, staminaPotions > 0);
            y -= h + gap;
        }
        if (potions > 0 || potionMax > 0)
        {
            string count = potionMax > 0 ? $"{potions}/{potionMax}" : $"×{potions}";
            Slot(new Rect(x, y, w, h), InputBindings.DisplayName(GameAction.HealPotion), "治癒藥水", count, HealInk, potions > 0);
            y -= h + gap;
        }
        bool responding = PractisingScroll || InkboundFinale.Current && InkboundFinale.Current.Awakened;
        if (PractisingScroll || Count(UnknownScrollPickup.Item) > 0)
        {
            // Two quiet beats lift the scroll. The bound key and message stay readable between beats.
            float phase = Mathf.Repeat(Time.time, 1.82f);
            float beat = Mathf.Max(0, 1 - Mathf.Abs(phase - .24f) / .24f);
            float echo = Mathf.Max(0, 1 - Mathf.Abs(phase - .61f) / .18f);
            float pulse = responding ? Mathf.SmoothStep(0, 1, Mathf.Max(beat, .72f * echo)) : 0;
            var ink = responding ? Color.Lerp(new Color(1f,.74f,.31f),new Color(1f,.97f,.82f),pulse) : StaminaColor;
            string key = InputBindings.DisplayName(GameAction.UseScroll);
            if ((key == "—" || string.IsNullOrEmpty(key)) && InputBindings.KeyboardEnabled)
                key = InputBindings.DisplayName(GameAction.UseScroll, false);
            float keyWidth = Mathf.Max(26f,GameUI.KeyCap.CalcSize(new GUIContent(key)).x + 10f);
            float boxWidth = Mathf.Max(w, keyWidth + 160f);
            var r = new Rect(x+w-boxWidth,y,boxWidth,h);
            // 跟上面的藥水格、技能 2~4 同一套破紙：按鍵框 + 卷軸圖 + 墨色的字；有感應時名字底下一筆金色的墨跟著心跳亮起來、圖輕顫
            if (!scrollIcon) scrollIcon = Resources.Load<Texture2D>("FinalChapter/ScrollIcon");
            float jolt = pulse * Mathf.Sin(phase * 56f) * 2.2f;
            using (GameUI.PaperPanel(r))
            {
                bool paper = GameUI.OnPaperNow;
                if (paper) GUI.contentColor = Color.white;   // 顏色自己給
                var brush = MenuSkin.BrushStroke;
                if (paper && responding && brush != null)
                {
                    GUI.color = new Color(.86f,.55f,.12f,.3f + .45f * pulse);
                    GUI.DrawTexture(new Rect(r.x + keyWidth + 50f,y + h * .5f,r.width - keyWidth - 62f,13f),brush,ScaleMode.StretchToFill);
                }
                GameUI.Key(new Rect(r.x + 10f - pulse,y + 8f - pulse,keyWidth + 2*pulse,24f + 2*pulse),key);
                GUI.color = paper ? Color.white : ink;
                if (scrollIcon) GUI.DrawTexture(new Rect(r.x + keyWidth + 14f + jolt - 2*pulse,y + 2f - 4*pulse,
                    36 + 4*pulse,36 + 4*pulse),scrollIcon,ScaleMode.ScaleToFit);
                Color word = paper ? (responding ? MenuSkin.Cinnabar : MenuSkin.Ink) : ink;
                GUI.color = word;
                GameUI.HudLabel(new Rect(r.x + keyWidth + 54f,y,r.width - keyWidth - 60f,h),responding ? "展開卷軸" : UnknownScrollPickup.Title,GameUI.Small);
            }
            GUI.color = Color.white;
            y -= h + gap;
            if (responding)
            {
                string call = key == "—" ? "請到設定綁定「使用卷軸」" :
                    PractisingScroll ? $"卷軸有了感應，按【{key}】試著展卷" : $"卷軸感應到一縷劍意，按【{key}】展卷";
                float span = Mathf.Max(boxWidth,GameUI.SmallRight.CalcSize(new GUIContent(call)).x + 30f);
                var messageBox = new Rect(x+w-span,y+3,span,h-6);
                using (GameUI.PaperPanel(messageBox))
                {
                    bool paper = GameUI.OnPaperNow;
                    if (paper) GUI.contentColor = Color.white;
                    messageBox.width -= 14f;
                    GameUI.Shadowed(messageBox,call,GameUI.SmallRight,paper ? MenuSkin.Cinnabar : ink);
                }
                y -= h + gap;
            }
        }
        // 整疊（藥水、石粉、卷軸和它的提示）的最上面：弓箭那一格疊在這上面
        HudTop = y + h + gap;

        float since = Time.time - messageTime;
        if (PlayerLoadout.Current == WeaponLoadout.BowKnife) y = Mathf.Min(GameUI.HudH - 160f, HudTop - 70f) - h;   // 訊息讓開弓箭那一格
        if (since < 1.5f && !(responding && message == DormantScroll))
            GameUI.Shadowed(new Rect(GameUI.HudW - 420f - margin, y, 420f, h), message, GameUI.SmallRight,
                            new Color(1f, 1f, 1f, 1f - since / 1.5f));

        if (IsDrinking) DrinkBar(Mathf.Clamp01((Time.time - drinkStart) / drinkTime), drinkingStamina);
    }

    /// <summary>一格道具：布 + 按鍵 + 墨色的名字（底下一筆藥水顏色）+ 右邊的數量（用完了是朱紅）。用不了的時候整格淡掉</summary>
    void Slot(Rect r, string key, string label, string count, Color color, bool available)
    {
        float a = available ? 1f : 0.45f;
        float keyW = Mathf.Max(24f, key.Length * 9f + 8f);
        using (GameUI.PaperPanel(r))
        {
            bool paper = GameUI.OnPaperNow;
            if (paper) GUI.contentColor = Color.white;   // 顏色自己給（PaperTint 會把藥水的顏色壓成一樣的墨色）
            var brush = MenuSkin.BrushStroke;
            if (paper && brush != null)
            {
                GUI.color = new Color(color.r, color.g, color.b, 0.4f * a);
                GUI.DrawTexture(new Rect(r.x + keyW + 12f, r.y + r.height * 0.5f, 96f, 13f), brush, ScaleMode.StretchToFill);
            }
            GameUI.Key(new Rect(r.x + 10f, r.y + 8f, keyW, 24f), key, a);
            Color ink = paper ? MenuSkin.Ink : Color.Lerp(color, Color.white, 0.55f);
            GUI.color = new Color(ink.r, ink.g, ink.b, a);
            GameUI.HudLabel(new Rect(r.x + keyW + 18f, r.y, r.width - keyW - 26f, r.height), label, GameUI.Small);
            Color num = paper ? (available ? MenuSkin.Ink : MenuSkin.Cinnabar) : ink;
            GUI.color = new Color(num.r, num.g, num.b, paper ? 1f : a);
            GameUI.HudLabel(new Rect(r.x, r.y, r.width - 14f, r.height), count, GameUI.SmallRight);
            GUI.color = Color.white;
        }
    }

    /// <summary>喝藥水的進度：一小塊布寫「飲用…中」，底下一筆藥水顏色的墨照進度慢慢刷過去（刷完 = 喝完）</summary>
    void DrinkBar(float t, bool stamina)
    {
        string text = stamina ? "飲用精力藥水中……" : "飲用治癒藥水中……";
        Color c = stamina ? StaminaInk : HealInk;
        var r = new Rect((GameUI.HudW - 280f) * 0.5f, GameUI.HudH * 0.64f - 32f, 280f, 60f);
        var brush = MenuSkin.BrushStroke;
        using (GameUI.PaperPanel(r))
        {
            if (!GameUI.OnPaperNow || brush == null)
            {
                // 選單的圖載不到：原本的進度條
                var bar0 = new Rect(r.x + 10f, r.y + 38f, r.width - 20f, 10f);
                Color c0 = stamina ? StaminaColor : GameUI.Good;
                GameUI.Shadowed(new Rect(r.x, r.y + 8f, r.width, 24f), text, GameUI.Center, c0);
                GameUI.ProgressBar(bar0, t, c0);
                return;
            }
            GUI.contentColor = Color.white;
            GUI.color = MenuSkin.Ink;
            GameUI.HudLabel(new Rect(r.x, r.y + 5f, r.width, 26f), text, drinkStyle ??= new GUIStyle(GameUI.Small) { alignment = TextAnchor.MiddleCenter, fontSize = 17 });
            var bar = new Rect(r.x + 26f, r.y + 33f, r.width - 52f, 15f);
            GUI.color = new Color(MenuSkin.Ink.r, MenuSkin.Ink.g, MenuSkin.Ink.b, 0.13f);   // 還沒刷到的地方：淡淡的一筆
            GUI.DrawTexture(bar, brush, ScaleMode.StretchToFill);
            GUI.BeginGroup(new Rect(bar.x, bar.y - 2f, bar.width * t, bar.height + 4f));   // 同一筆墨，裁到進度
            GUI.color = new Color(c.r, c.g, c.b, 0.92f);
            GUI.DrawTexture(new Rect(0f, 2f, bar.width, bar.height), brush, ScaleMode.StretchToFill);
            GUI.EndGroup();
            GUI.color = Color.white;
        }
    }

    GUIStyle drinkStyle;
}
