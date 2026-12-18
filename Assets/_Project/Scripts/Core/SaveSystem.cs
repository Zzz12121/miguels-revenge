using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>存檔內容：在哪一關、剩幾條命、遊玩時間、玩家狀態（血量 / 升級 / 背包）、劇情進度</summary>
[System.Serializable]
public class SaveData
{
    public int version = 2;
    public string sceneName;
    public int lives;
    public float playTime;
    public string savedAt;
    public PlayerState player;
    /// <summary>漁村這條主線的進度（後院的門、武器、看過開場了沒、倒下幾次）；舊版存檔沒有這一段（null）</summary>
    public StoryProgress story;
    /// <summary>這次為什麼存檔（「來到漁村」「和村長說完話」「打倒了雙尾虎」「手動存檔」……），主畫面選存檔時顯示</summary>
    public string lastEvent;
    /// <summary>存檔時玩家站在哪裡（最後一次站穩在地上的位置、面向）：讀檔時回到這裡；舊存檔沒有（false）就從那一關的起點開始</summary>
    public bool hasPosition;
    public Vector3 position;
    public float yaw;
}

/// <summary>
/// 記下玩家最後一次站穩在地上的位置和面向（存檔用）：跳到一半、掉下去、被擊飛的時候存檔，記的是最後站穩的那個地方，
/// 讀檔時不會出現在半空中。換場景時清掉（剛進場景、還沒落地就存的檔，讀檔時從那一關的起點開始）。
/// </summary>
public sealed class SaveSpot : MonoBehaviour
{
    public static bool Has { get; private set; }
    public static Vector3 Position { get; private set; }
    public static float Yaw { get; private set; }
    static SaveSpot host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { host = null; Has = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (host != null) return;
        host = new GameObject("SaveSpot").AddComponent<SaveSpot>();
        host.gameObject.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(host.gameObject);
    }

    void OnEnable()
    {
        host = this;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) Has = false;
    }

    void Update()
    {
        var p = PlayerHealth.Find();
        if (p == null || p.IsDead) return;
        var cc = p.GetComponent<CharacterController>();
        if (cc == null || !cc.enabled) return;   // 演出中（被搬動、沉進符印）不算
        var motor = p.GetComponent<ThirdPersonController>();
        if (motor != null && !motor.IsGrounded) return;
        Remember(p.transform.position, p.transform.eulerAngles.y);
    }

    // 讀檔、重生會先瞬移再自動存檔，不能等下一次 Update 才換掉出生點座標。
    internal static void Remember(Vector3 position, float yaw)
    {
        Position = position;
        Yaw = yaw;
        Has = true;
    }
}

/// <summary>
/// 漁村主線跨場景的進度（平常放在各自的 static 欄位裡，存檔時收集、讀檔時放回去）。
/// 背包裡的東西（錢、地圖、虎皮、鍛造過的武器、造型）已經在 PlayerState 的背包裡，不用另外存。
/// </summary>
[System.Serializable]
public class StoryProgress
{
    /// <summary>村長家後院通往道場的大門已經解鎖（VillageProgress.GateUnlocked）</summary>
    public bool gateUnlocked;
    /// <summary>開場（漁村的景、回憶、醒來）已經播過了</summary>
    public bool openingSeen;
    /// <summary>打倒霧海孤島的百足（看過工作人員名單）</summary>
    public bool centipedeDefeated;
    /// <summary>打倒遊墨行者（玄清道人，河鎮）、百足駭骨（霧海孤島）幾次；在村裡修行過幾次（BossRematch）</summary>
    public int elderWins, centipedeWins, lessonsLearned;
    /// <summary>
    /// 一輪 = 道場的道士（打到他逃走）→ 霧海孤島的百足 → 畫中河鎮的道士，照順序打完才算（BossRematch）。
    /// cycles = 打完幾輪；cycleStep = 這一輪打到哪裡（0 = 該去道場、1 = 道士逃了，該去孤島、2 = 百足倒了，該進畫裡）
    /// </summary>
    public int cycles, cycleStep;
    /// <summary>武器精熟度（WeaponMastery，照 WeaponLoadout 的順序）：磨練到幾級、過關累積還沒磨練的次數。舊存檔沒有 = 0</summary>
    public int[] masteryLevel, masteryPending;
    /// <summary>武器（PlayerLoadout）：手上的、切到弓之前的近戰武器、有沒有弓、剩幾支箭</summary>
    public int weapon;
    public int lastMelee;
    public bool bowUnlocked;
    public int arrows = -1;
    /// <summary>這個存檔總共倒下幾次（GameManager.OnPlayerDied 每倒下一次加一）</summary>
    public int defeats;
    /// <summary>支線任務、只發生一次的事（賣花姑娘送的草藥「flowerGift」、跑腿「errand.accepted / errand.parcel / errand.done」……）</summary>
    public List<string> flags = new List<string>();

    /// <summary>這次遊戲有沒有這個旗標</summary>
    public static bool Has(string flag) => Current.flags != null && Current.flags.Contains(flag);

    /// <summary>記下一個旗標（下一次存檔時寫進去）</summary>
    public static void Set(string flag)
    {
        if (Current.flags == null) Current.flags = new List<string>();
        if (!Current.flags.Contains(flag)) Current.flags.Add(flag);
    }

    /// <summary>這次遊戲的進度（記憶體裡的）：開新遊戲時清掉，讀檔時換成存檔的</summary>
    public static StoryProgress Current = new StoryProgress();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Current = new StoryProgress();

    /// <summary>收集現在的進度（存檔用）</summary>
    public static StoryProgress Capture()
    {
        var s = new StoryProgress
        {
            gateUnlocked = VillageProgress.GateUnlocked,
            openingSeen = Current.openingSeen,
            centipedeDefeated = Current.centipedeDefeated,
            elderWins = Current.elderWins, centipedeWins = Current.centipedeWins, lessonsLearned = Current.lessonsLearned,
            cycles = Current.cycles, cycleStep = Current.cycleStep,
            masteryLevel = (int[])Current.masteryLevel?.Clone(), masteryPending = (int[])Current.masteryPending?.Clone(),
            weapon = (int)PlayerLoadout.Current,
            lastMelee = (int)PlayerLoadout.LastMelee,
            bowUnlocked = PlayerLoadout.BowUnlocked,
            arrows = PlayerLoadout.Arrows,
            defeats = Current.defeats,
            flags = Current.flags != null ? new List<string>(Current.flags) : new List<string>(),
        };
        return s;
    }

    /// <summary>放回去（讀檔）；null = 舊版存檔，當成新的進度</summary>
    public static void Apply(StoryProgress s)
    {
        if (s == null) { ResetForNewGame(); Current.openingSeen = true; return; }   // 舊版存檔：已經在玩了，不再播開場
        Current = new StoryProgress
        {
            openingSeen = s.openingSeen, centipedeDefeated = s.centipedeDefeated, defeats = s.defeats,
            elderWins = s.elderWins, centipedeWins = s.centipedeWins, lessonsLearned = s.lessonsLearned,
            // 舊存檔沒有「輪」：道士、百足都打倒過的，當成打完那麼多輪
            cycles = s.cycles > 0 ? s.cycles : Mathf.Min(s.elderWins, Mathf.Max(s.centipedeWins, s.centipedeDefeated ? 1 : 0)),
            cycleStep = Mathf.Clamp(s.cycleStep, 0, 2),
            masteryLevel = (int[])s.masteryLevel?.Clone(), masteryPending = (int[])s.masteryPending?.Clone(),
            flags = s.flags != null ? new List<string>(s.flags) : new List<string>(),
        };
        VillageProgress.GateUnlocked = s.gateUnlocked;
        PlayerLoadout.RestoreSaved((WeaponLoadout)s.weapon, (WeaponLoadout)s.lastMelee, s.bowUnlocked, s.arrows);
    }

    /// <summary>開新遊戲：進度全部歸零</summary>
    public static void ResetForNewGame()
    {
        Current = new StoryProgress();
        VillageProgress.GateUnlocked = false;
        PlayerLoadout.ResetForNewGame();
    }
}

/// <summary>
/// 存檔讀寫（JSON 檔，放在 Application.persistentDataPath）。有三個存檔欄位（save_1.json ~ save_3.json）：
/// 主畫面左上選一個欄位才能開始遊戲（ActiveSlot），之後自動存檔、暫停選單的存檔 / 讀檔都是這個欄位。
/// 讀檔時回到存檔時站的地方（SaveSpot；舊存檔沒有位置的從那一關的起點開始），帶著存檔時的血量、能力、背包和劇情進度。
/// 舊版只有一個 save.json：第一次用到時搬進存檔一。
/// </summary>
public static class SaveSystem
{
    public const int SlotCount = 3;
    /// <summary>
    /// 新手教學完成選單的「快速遊戲模式」自己的存檔（save_quick.json、戰鬥紀錄 combat_history_quick.json）：
    /// 不佔主畫面的三個存檔欄，主畫面也不會列出它；快速遊戲裡的自動存檔、暫停選單的存檔 / 讀檔都存在這裡
    /// </summary>
    public const int QuickSlot = SlotCount;
    // 負數沒有存檔路徑。關卡模式不佔用正式欄位，也不覆蓋快速遊戲。
    internal const int StageSlot = -2;
    public static bool IsQuickGame => ActiveSlot == QuickSlot;
    public static bool IsStageMode => ActiveSlot == StageSlot;
    public static bool FullLoadout => IsQuickGame || IsStageMode;
    const string LegacyFileName = "save.json";

    /// <summary>一般欄位、快速遊戲專用欄，或不寫檔的 -1（未選擇）、StageSlot（關卡模式）。</summary>
    public static int ActiveSlot { get; set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { ActiveSlot = -1; migrated = false; }

    static bool migrated;

    internal static string DirectoryPath
    {
        get
        {
#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
            if (FinalChapterProbe.Isolated) return FinalChapterProbe.SaveDirectory;
#endif
            return Application.persistentDataPath;
        }
    }
    public static string SlotPath(int slot) => Path.Combine(DirectoryPath, slot == QuickSlot ? "save_quick.json" : $"save_{slot + 1}.json");
    public static string FilePath => ActiveSlot >= 0 ? SlotPath(ActiveSlot) : null;
    public static bool HasSave => FilePath != null && File.Exists(FilePath);
    public static bool HasSlot(int slot) { Migrate(); return File.Exists(SlotPath(slot)); }

    /// <summary>舊版的 save.json 搬進存檔一（存檔一是空的才搬）</summary>
    static void Migrate()
    {
        if (migrated) return;
        migrated = true;
        try
        {
            string legacy = Path.Combine(DirectoryPath, LegacyFileName);
            if (File.Exists(legacy) && !File.Exists(SlotPath(0))) File.Move(legacy, SlotPath(0));
        }
        catch (System.Exception e) { Debug.LogWarning($"[SaveSystem] 舊存檔搬移失敗：{e.Message}"); }
    }

    public static bool Save(SaveData data)
    {
        if (ActiveSlot < 0) return false;
        Migrate();
        try
        {
            data.savedAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[SaveSystem] 存檔失敗：{e.Message}");
            return false;
        }
    }

    /// <summary>讀取現在這個欄位的存檔；沒有存檔或檔案壞掉回傳 null</summary>
    public static SaveData Load() => ActiveSlot >= 0 ? Peek(ActiveSlot) : null;

    /// <summary>讀某一個欄位（主畫面的存檔欄顯示用）；沒有或壞掉回傳 null</summary>
    public static SaveData Peek(int slot)
    {
        if (!HasSlot(slot)) return null;
        try
        {
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SlotPath(slot)));
            return data != null && !string.IsNullOrEmpty(data.sceneName) ? data : null;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SaveSystem] 存檔 {slot + 1} 讀取失敗：{e.Message}");
            return null;
        }
    }

    public static void Delete() { if (ActiveSlot >= 0) DeleteSlot(ActiveSlot); }

    public static void DeleteSlot(int slot)
    {
        try { if (HasSlot(slot)) File.Delete(SlotPath(slot)); }
        catch (System.Exception e) { Debug.LogWarning($"[SaveSystem] 刪除存檔 {slot + 1} 失敗：{e.Message}"); }
        // 這一欄的戰鬥紀錄也一起刪掉（每個存檔各一份）
        try { string log = CombatLog.PathFor(slot); if (File.Exists(log)) File.Delete(log); }
        catch (System.Exception e) { Debug.LogWarning($"[SaveSystem] 刪除存檔 {slot + 1} 的戰鬥紀錄失敗：{e.Message}"); }
    }
}
