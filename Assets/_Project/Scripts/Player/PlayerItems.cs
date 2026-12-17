using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家的消耗品（在商人那裡用草藥買）：
///   - 治癒藥水：按 Q 喝，花 1.8 秒喝完（期間可以走動但比較慢，不能攻擊、放技能、翻滾、跳），喝完回復 30% 最大生命
///     動作（PotionSip）：武器收起來，右手從腰間拿出小藥瓶舉到嘴邊仰頭喝，喝完放回去再拿出武器
///   - 精力藥水：按 G 喝，一樣花 1.8 秒喝完，喝完精力全滿
/// 數量存在 PlayerInventory（跟草藥一樣），所以會跟著換關卡 / 存檔。
/// 治癒藥水像原素瓶：死亡重生後補回「買過的總數」，喝掉的會回來；精力藥水用掉就沒了。
/// 身上有消耗品時，畫面右下角顯示數量和按鍵。PlayerHealth 會自動加上這個元件。
/// </summary>
public class PlayerItems : MonoBehaviour
{
    public const string HealingPotion = "HealingPotion";
    /// <summary>買過幾瓶治癒藥水（重生時補到這個數量）</summary>
    public const string HealingPotionMax = "HealingPotionMax";
    public const string StaminaPotion = "StaminaPotion";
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
        }
        if (controller != null) controller.OnDoubleJump += PlayDoubleJump;
    }

    void OnDisable()
    {
        if (health != null)
        {
            health.OnRespawned -= RefillPotions;
            health.OnDied -= CancelDrink;
        }
        if (controller != null) controller.OnDoubleJump -= PlayDoubleJump;
        CancelDrink();
    }

    void PlayDoubleJump()
    {
        if (visual != null) visual.PlayGesture(doubleJumpAnimation, 0.6f);
    }

    /// <summary>重生時：治癒藥水補回買過的總數</summary>
    void RefillPotions()
    {
        int max = Count(HealingPotionMax), now = Count(HealingPotion);
        if (max <= now) return;
        Inventory.AddResource(HealingPotion, max - now);
        Say($"治癒藥水已補滿（{max}）");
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

    /// <summary>死掉時中斷（藥水已經喝掉了，重生時會補回來）</summary>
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
    void OnGUI()
    {
        if (GameUI.OverlayOpen || VitalsHud.Hidden) return;

        const float w = 220f, h = 40f, gap = 8f, margin = 24f;
        float x = Screen.width - w - margin;
        float y = Screen.height - margin - h;
        int potions = Count(HealingPotion), potionMax = Count(HealingPotionMax), staminaPotions = Count(StaminaPotion);
        int powder = BatPowder.Stock;
        if (powder > 0 || BatPowder.Active)
        {
            string label = BatPowder.Active ? $"石粉 {BatPowder.Remaining:0}s" : "石粉";
            Slot(new Rect(x, y, w, h), InputBindings.DisplayName(GameAction.BatPowder), label, $"×{powder}", new Color(0.86f, 0.84f, 0.78f), powder > 0 && !BatPowder.Active);
            y -= h + gap;
        }
        // 蝙蝠群來了：提醒撒石粉
        if (powder > 0 && !BatPowder.Active && BatPowder.SwarmWarning && Mathf.Repeat(Time.time, 0.8f) < 0.55f)
            GameUI.Banner($"蝙蝠來了！按【{InputBindings.DisplayName(GameAction.BatPowder)}】撒石粉", new Color(1f, 0.9f, 0.6f));
        if (staminaPotions > 0)
        {
            Slot(new Rect(x, y, w, h), InputBindings.DisplayName(GameAction.StaminaPotion), "精力藥水", $"×{staminaPotions}", StaminaColor, true);
            y -= h + gap;
        }
        // 喝光了也繼續顯示（0 / 3），提醒重生後會補回來
        if (potions > 0 || potionMax > 0)
        {
            string count = potionMax > 0 ? $"{potions}/{potionMax}" : $"×{potions}";
            Slot(new Rect(x, y, w, h), InputBindings.DisplayName(GameAction.HealPotion), "治癒藥水", count, GameUI.Good, potions > 0);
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
            if (responding)
            {
                GUI.color = new Color(1f,.72f,.24f,.09f + .24f * pulse);
                GUI.DrawTexture(new Rect(r.x-3f,y-3f,r.width+6f,h+6f),Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            GameUI.Panel(r,ink);
            GameUI.Key(new Rect(r.x + 8 - pulse,y + 8 - pulse,keyWidth + 2*pulse,24f + 2*pulse),key);
            if (!scrollIcon) scrollIcon = Resources.Load<Texture2D>("FinalChapter/ScrollIcon");
            GUI.color = ink;
            float jolt = pulse * Mathf.Sin(phase * 56f) * 2.2f;
            if (scrollIcon) GUI.DrawTexture(new Rect(r.x + keyWidth + 14f + jolt - 2*pulse,y + 2f - 4*pulse,
                36 + 4*pulse,36 + 4*pulse),scrollIcon,ScaleMode.ScaleToFit);
            GUI.Label(new Rect(r.x + keyWidth + 54f,y,r.width - keyWidth - 54f,h),responding ? "展開卷軸" : UnknownScrollPickup.Title,GameUI.Small);
            GUI.color = Color.white;
            y -= h + gap;
            if (responding)
            {
                string call = key == "—" ? "請到設定綁定「使用卷軸」" :
                    PractisingScroll ? $"卷軸有了感應，按【{key}】試著展卷" : $"卷軸感應到一縷劍意，按【{key}】展卷";
                float span = Mathf.Max(boxWidth,GameUI.SmallRight.CalcSize(new GUIContent(call)).x + 22f);
                var messageBox = new Rect(x+w-span,y+3,span,h-6);
                GameUI.Panel(messageBox,ink);
                messageBox.width -= 11f;
                GameUI.Shadowed(messageBox,call,GameUI.SmallRight,ink);
                y -= h + gap;
            }
        }

        float since = Time.time - messageTime;
        if (since < 1.5f && !(responding && message == DormantScroll))
            GameUI.Shadowed(new Rect(Screen.width - 420f - margin, y, 420f, h), message, GameUI.SmallRight,
                            new Color(1f, 1f, 1f, 1f - since / 1.5f));

        if (IsDrinking)
        {
            float t = (Time.time - drinkStart) / drinkTime;
            var bar = new Rect((Screen.width - 260f) * 0.5f, Screen.height * 0.64f, 260f, 10f);
            Color c = drinkingStamina ? StaminaColor : GameUI.Good;
            GameUI.Shadowed(new Rect(bar.x, bar.y - 28f, bar.width, 24f), drinkingStamina ? "飲用精力藥水中……" : "飲用治癒藥水中……", GameUI.Center, c);
            GameUI.ProgressBar(bar, t, c);
        }
    }

    void Slot(Rect r, string key, string label, string count, Color color, bool available)
    {
        GameUI.Panel(r, color);
        float a = available ? 1f : 0.45f;
        GameUI.Key(new Rect(r.x + 10f, r.y + 8f, Mathf.Max(24f, key.Length * 9f + 8f), 24f), key, a);
        GUI.color = new Color(color.r, color.g, color.b, a);
        GUI.Label(new Rect(r.x + 44f, r.y, r.width - 52f, r.height), label, GameUI.Small);
        GUI.Label(new Rect(r.x, r.y, r.width - 12f, r.height), count, GameUI.SmallRight);
        GUI.color = Color.white;
    }
}
