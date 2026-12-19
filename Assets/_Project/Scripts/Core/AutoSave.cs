using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 自動存檔（不用在場景裡放東西，自動建立、跨場景存在）。只有兩種時候會存：
/// 一、打過一個階段，由那一關的程式呼叫 Request：
///   - 村子的試煉通過、道場的門開了（DojoGate.Unlock）
///   - 道場：玄清道人逃進畫裡（BossRematch.ElderFled）
///   - 霧海孤島：打倒百足駭骨（BossRematch.CentipedeBeaten）
///   - 畫中河鎮：打倒老者（InkboundFinale / CentipedeCredits 自己直接存，順序要跟片尾配合）
///   - 海邊決戰：打倒黑龍 / 擊退屍潮（FinalGathering）
/// 二、在漁村跟人說完話（村民 / 商人的對話、商店關掉、劇情對話播完）→「和村長說完話」，由這裡自己看。
/// 其他都不存：進場景、漁村以外的對話、支線做完、放技能、一場架打完但階段還沒過、倒下；想隨時存用暫停選單的「存檔」。
/// 存到主畫面選的那一個存檔欄（GameManager.SaveGame，記下這次存檔的原因，主畫面選存檔時顯示「上次存檔」）。
/// 等到可以安全存的時候才存：沒在載入、沒開選單、沒在對話 / 戰鬥 / 過場、玩家活著。
/// 還沒存到就換了場景：到了新場景再存，過關的進度才不會漏掉（回主選單就算了）。存好時右下角淡淡顯示「已自動存檔」。
/// </summary>
public class AutoSave : MonoBehaviour
{
    const float Delay = 0.6f;        // 觸發後等一下再存（過關的結果，例如進度、開門，先做完）

    static AutoSave host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => host = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (host != null) return;
        host = new GameObject("AutoSave").AddComponent<AutoSave>();
        DontDestroyOnLoad(host.gameObject);
    }

    readonly List<MerchantNPC> npcs = new List<MerchantNPC>();
    float npcsRefreshedAt = -10f;
    MerchantNPC talking;             // 漁村裡正在跟玩家說話的人
    bool storyWas;
    string storyOther;

    string pending;
    bool pendingTalk;                // 等著存的是「說完話」（過關的比較重要，不會被它蓋掉）
    float pendingAt;
    string shownReason;
    float shownAt = -100f;
    GUIStyle style;

    void OnEnable()
    {
        if (!host) host = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        npcs.Clear();
        npcsRefreshedAt = -10f;
        talking = null;
        storyWas = false;
        storyOther = null;
        if (pendingTalk) { pending = null; pendingTalk = false; }   // 說完話就離開漁村：不在別的場景存
        if (pending == null) return;
        var gm = GameManager.Instance;
        if (gm == null || gm.FindLevel(s.name) == null) pending = null;   // 回主選單：這個存檔欄已經離開了
        else pendingAt = Time.unscaledTime + Delay;
    }

    /// <summary>打過一個階段了：要求存檔（等到可以安全存的時候）；連續要求的話用最後一個原因</summary>
    public static void Request(string reason)
    {
        if (host == null || string.IsNullOrEmpty(reason)) return;
        host.pending = reason;
        host.pendingTalk = false;
        host.pendingAt = Time.unscaledTime + Delay;
    }

    /// <summary>在漁村說完話了：已經有過關的存檔在等，就讓它存（進度是同一份）</summary>
    void RequestTalk(string who)
    {
        if (pending != null && !pendingTalk) return;
        pending = !string.IsNullOrEmpty(who) ? $"和{who}說完話" : "劇情對話結束";
        pendingTalk = true;
        pendingAt = Time.unscaledTime + Delay;
    }

    /// <summary>漁村的對話：對話（含商店、選項）結束的那一刻要求存檔</summary>
    void WatchVillageTalk()
    {
        if (SceneManager.GetActiveScene().name != VillageReturn.VillageScene) return;
        if (Time.unscaledTime - npcsRefreshedAt > 1f)
        {
            npcsRefreshedAt = Time.unscaledTime;
            npcs.Clear();
            npcs.AddRange(FindObjectsByType<MerchantNPC>(FindObjectsInactive.Exclude));
        }
        MerchantNPC now = null;
        foreach (var n in npcs)
            if (n != null && n.InConversation) { now = n; break; }
        if (talking != null && now == null) RequestTalk(!string.IsNullOrEmpty(talking.speakerName) ? talking.speakerName : talking.name);
        talking = now;

        // 劇情對話：記下對方是誰（右邊的人），播完的那一刻
        bool story = StoryDialogue.Active;
        if (story)
        {
            var (name, right) = StoryDialogue.CurrentLine;
            if (right && !string.IsNullOrEmpty(name)) storyOther = name;
        }
        else if (storyWas)
        {
            RequestTalk(storyOther);
            storyOther = null;
        }
        storyWas = story;
    }

    void Update()
    {
        WatchVillageTalk();
        if (pending != null && Time.unscaledTime >= pendingAt) TrySave();
    }

    void TrySave()
    {
        var gm = GameManager.Instance;
        // 沒選存檔欄、不是可以存檔的關卡
        if (gm == null || SaveSystem.ActiveSlot < 0 || gm.FindLevel(SceneManager.GetActiveScene().name) == null) { pending = null; return; }
        // 還不能存：等一下再試
        pendingAt = Time.unscaledTime + 0.3f;
        if (gm.IsLoading || gm.IsOverlayOpen || gm.IsGameWon || Time.timeScale <= 0f) return;
        if (StoryDialogue.Active || VillageOpening.Active || PaintingSlideshow.Active || CombatLog.InFight) return;
        foreach (var n in FindObjectsByType<MerchantNPC>(FindObjectsSortMode.None)) if (n.InConversation) return;
        var hp = PlayerHealth.Find();
        if (hp == null || hp.IsDead) return;

        string reason = pending;
        pending = null;
        pendingTalk = false;
        if (gm.SaveGame(reason))
        {
            shownReason = reason;
            shownAt = Time.unscaledTime;
        }
    }

    /// <summary>右下角淡淡的「已自動存檔　打倒了百足駭骨」</summary>
    void OnGUI()
    {
        float since = Time.unscaledTime - shownAt;
        if (since > 2.6f || string.IsNullOrEmpty(shownReason) || GameUI.OverlayOpen || VitalsHud.Hidden || InkboundFinale.InSequence) return;
        GUI.depth = -900;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 18 };
            if (MenuSkin.Font != null) style.font = MenuSkin.Font;
        }
        float a = Mathf.Clamp01(since / 0.25f) * Mathf.Clamp01((2.6f - since) / 0.6f);
        string text = $"已自動存檔　{shownReason}";
        using var hud = GameUI.Hud();   // 右下角：跟道具格一起照螢幕大小放大
        bool hasScroll = UnknownScrollPickup.Has(PlayerHealth.Find());   // 身上有無名卷軸：右下角顯示卷軸提示，存檔字樣移到上面
        var r = new Rect(0f, hasScroll ? 42f : GameUI.HudH - 64f, GameUI.HudW - 36f, 26f);
        if (MenuSkin.Cloth != null)
        {
            // 一小塊破紙，上面墨色的字（跟其他提示同一個風格）
            float tw = style.CalcSize(new GUIContent(text)).x;
            GameUI.Paper(new Rect(r.xMax - tw - 22f, r.y - 8f, tw + 40f, r.height + 16f), false, a);
            style.normal.textColor = new Color(MenuSkin.Ink.r, MenuSkin.Ink.g, MenuSkin.Ink.b, 0.95f * a);
            GameUI.HudLabel(r, text, style);
            return;
        }
        style.normal.textColor = new Color(0f, 0f, 0f, 0.6f * a);
        GameUI.HudLabel(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
        style.normal.textColor = new Color(1f, 0.94f, 0.82f, 0.9f * a);
        GameUI.HudLabel(r, text, style);
    }
}
