using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 整個遊戲的關卡流程（跨場景存在，不會因為換場景被刪掉）：
///   - 主選單（MainMenu）先在左上選一個存檔欄位，再按「開始遊戲」→ StartSlot()：空的欄位 = StartStoryGame()（從漁村開始、播開場），
///     有存檔 = LoadSavedGame()（接著存檔的進度）。StartNewGame() 從第一關沙漠開始，Game Over / 通關的重新開始用
///   - 記住關卡順序：星球 →（傳送門）→ 維京村莊 →（搭船）→ 地下城（Boss，最後一關）
///   - 另一條主線（storyLevels）：漁村 ↔ 道場。跟上面一樣可以暫停（存檔 / 讀檔 / 設定 / 重新開始本關）、
///     換場景時帶著玩家的狀態（血量、背包、錢、造型）、進場景時自動存檔；但不算進「下一關」的順序、沒有關卡標題和轉場動畫
///   - 傳送門 / 船抵達終點時呼叫 LoadNextLevel() 或 LoadLevel("場景名")
///   - 換場景時畫面淡出淡入，進入新關卡會顯示關卡名稱
///   - 換到下一關時玩家的血量、能力升級、背包會帶過去（PlayerState）；重新開始本關會回到進關時的狀態
///   - 存檔（SaveSystem，三個欄位）：進入每一關自動存檔到選的那一欄，暫停選單可以手動存檔 / 讀檔；劇情進度（StoryProgress）一起存
///   - 玩家有 maxLives 條命：倒下時扣一條命並在這一關最近碰過的檢查點復活；命用完 → Game Over 畫面幾秒後自動從第一關起點重來（命和時間重算）
///   - 打倒最後一關的 Boss（或在最後一關呼叫 LoadNextLevel）→ 通關畫面
///   - 通關畫面有「重新開始」「回主選單」按鈕；遊戲中按 Esc 開暫停選單
///
/// 不用手動放進場景：按 Play 時會自動建立。想改關卡順序或標題，
/// 可以在任一場景放一個掛著 GameManager 的物件，那個物件的設定會優先使用。
/// </summary>
public class GameManager : MonoBehaviour
{
    [System.Serializable]
    public class Level
    {
        [Tooltip("場景名稱（要加進 Build Settings，選單 GeminiGrowUp > 設定傳送門與關卡順序 會自動加）")]
        public string sceneName;
        [Tooltip("進入關卡時顯示的標題")]
        public string title;
        [Tooltip("這一關的背景音樂（Resources/Audio 底下的路徑，例如 Music/bgm_planet）。Boss 戰會換成 Boss 的音樂")]
        public string music;
    }

    public static GameManager Instance { get; private set; }

    [Tooltip("關卡順序，傳送門的「下一關」就是照這個順序")]
    public Level[] levels =
    {
        new Level { sceneName = "Planet",             title = "第一關　沙漠",     music = "Music/bgm_planet" },
        new Level { sceneName = "The_Viking_Village", title = "第二關　維京村莊", music = "Music/bgm_viking" },
        new Level { sceneName = "Floor02",            title = "第三關　地下城",   music = "Music/bgm_dungeon" },
    };

    [Tooltip("漁村這條主線的場景（不在上面的順序裡）：一樣可以暫停、存讀檔，換場景時帶著玩家的狀態")]
    public Level[] storyLevels =
    {
        new Level { sceneName = "JapaneseVillage",               title = "漁村" },
        new Level { sceneName = "DojoArena_ArchitecturePreview", title = "道場" },
        new Level { sceneName = "ForestIsland",                  title = "霧海孤島" },   // 百足駭骨：一樣可以按 Esc / Start 叫出暫停選單（設定、存讀檔）
    };

    [Header("背景音樂")]
    [Tooltip("主選單的背景音樂（Resources/Audio 底下的路徑）")]
    public string mainMenuMusic = "Music/bgm_menu";
    [Range(0f, 1f)] public float musicVolume = 0.35f;
    public float musicFadeIn = 1.5f;

    [Header("轉場")]
    public float fadeOutTime = 0.8f;
    public float fadeInTime = 0.8f;
    public Color fadeColor = Color.black;
    [Tooltip("往下一關前進時（第一關 → 第二關、第二關 → 第三關）播放轉場動畫，最少播幾秒")]
    public float transitionMinTime = 3.2f;
    LevelTransition transition;
    public bool showLevelTitle = true;

    [Header("主選單")]
    [Tooltip("主選單場景名稱（要放在 Build Settings 的第一個）")]
    public string mainMenuScene = "MainMenu";

    [Header("生命")]
    [Tooltip("玩家總共有幾條命，用完就 Game Over")]
    public int maxLives = 3;
    [Tooltip("命用完後 GAME OVER 畫面停留幾秒，然後自動從第一關起點重來")]
    public float gameOverRestartDelay = 3f;

    [Header("全破")]
    public string gameClearTitle = "ALL CLEAR";
    public string gameClearSubtitle = "感謝遊玩";

    [Header("存檔")]
    [Tooltip("進入每一關時自動存檔")]
    public bool autoSaveOnLevelStart = true;

    /// <summary>正在換場景（傳送門用來避免重複觸發）</summary>
    public bool IsLoading { get; private set; }
    /// <summary>換場景的載入進度 0~1（LoadSceneAsync 的 progress / 0.9）。主畫面「開始遊戲」的進度條（StoryLoadingScreen）用</summary>
    public float LoadProgress { get; private set; }
    /// <summary>
    /// 不是 null 時：下一次一般的換場景（不是傳送門轉場）先在背景載好，等它回傳 true 才切換到新場景，用完就清掉。
    /// 主畫面的進度條用它讓「開始遊戲」的進度條跑完才進漁村
    /// </summary>
    public System.Func<bool> HoldSceneActivation;
    /// <summary>目前場景在關卡順序中的位置，不在清單裡就是 -1</summary>
    public int CurrentLevelIndex => IndexOf(SceneManager.GetActiveScene().name);
    public Level CurrentLevel => CurrentLevelIndex >= 0 ? levels[CurrentLevelIndex] : null;
    /// <summary>目前場景是可以玩的關卡（上面的關卡順序，或漁村這條主線）：可以暫停、存讀檔</summary>
    public bool InPlayableLevel => FindLevel(SceneManager.GetActiveScene().name) != null;

    /// <summary>在兩條路線裡找這個場景（關卡順序先找，再找漁村主線）；都沒有回傳 null</summary>
    public Level FindLevel(string sceneName)
    {
        int i = IndexOf(sceneName);
        if (i >= 0) return levels[i];
        if (storyLevels != null)
            foreach (var l in storyLevels)
                if (l != null && l.sceneName == sceneName) return l;
        return null;
    }

    /// <summary>剩下幾條命（包含現在這條）</summary>
    public int Lives { get; private set; }
    /// <summary>這一輪遊戲經過的時間（暫停不算）</summary>
    public float PlayTime { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool IsGameWon { get; private set; }
    /// <summary>暫停 / Game Over / 通關畫面開著</summary>
    public bool IsOverlayOpen => overlay != null || stageMenu != null;
    public bool InMainMenu => SceneManager.GetActiveScene().name == mainMenuScene;

    /// <summary>新關卡載入完成（參數是場景名稱）</summary>
    public event System.Action<string> OnLevelLoaded;

    float fadeAlpha;
    /// <summary>進入目前這一關時玩家的狀態（換關卡時帶過去、重新開始本關時還原）</summary>
    PlayerState levelEntryState;
    Canvas overlay;
    Canvas stageMenu;
    GameObject previousSelection;
    int closedStageMenuAt = -1;
    internal bool StageMenuClosedThisFrame => closedStageMenuAt == Time.frameCount;
    string selectedStage;
    float overlayPrevTimeScale = 1f;
    ThirdPersonCamera disabledCamera;
    Coroutine pendingEnding;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance == null) new GameObject("GameManager").AddComponent<GameManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // Register before the menu validates a saved town checkpoint.
        if (Application.CanStreamedLevelBeLoaded(InkboundTownJourney.Scene)) InkboundTownJourney.Register();
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        Lives = maxLives;
    }

#if UNITY_EDITOR
    // Play 中編譯會清空靜態資料。把目前這一局暫存在仍存活的元件，不碰硬碟存檔。
    int reloadSlot;
    string reloadProgress;
    PlayerState reloadPlayer;
    void OnEnable()
    {
        if (!Instance) Instance = this;
        if (Instance != this) return;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        if (string.IsNullOrEmpty(reloadProgress)) return;
        SaveSystem.ActiveSlot = reloadSlot;
        StoryProgress.Apply(JsonUtility.FromJson<StoryProgress>(reloadProgress));
        reloadPlayer?.ApplyInventory(PlayerState.FindPlayer());
        reloadPlayer = null;
        reloadProgress = null;
    }

    void BeforeReload()
    {
        reloadSlot = SaveSystem.ActiveSlot;
        reloadProgress = JsonUtility.ToJson(StoryProgress.Capture());
        reloadPlayer = PlayerState.Capture(PlayerState.FindPlayer());
    }

    void OnDisable() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
#endif

    void Start()
    {
        // 直接從某一關按 Play 也顯示關卡標題、播音樂，並記下進關時的狀態（重新開始本關用）
        ShowTitle();
        PlaySceneMusic();
        if (InPlayableLevel) levelEntryState = PlayerState.Capture(PlayerState.FindPlayer());
        if (SceneManager.GetActiveScene().name == StoryStartScene) storyStartState = levelEntryState;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public int IndexOf(string sceneName)
    {
        for (int i = 0; i < levels.Length; i++)
            if (levels[i].sceneName == sceneName) return i;
        return -1;
    }

    // ================= 遊戲流程：開始 / 重新開始 / 主選單 =================

    // 新的一局或切換存檔才清除。一般換場照常保留四招各自的蓄能。
    void ResetRun()
    {
        Lives = maxLives;
        PlayTime = 0f;
        levelEntryState = storyStartState = null;
        savedSpotScene = NextArrivalEvent = null;
        VillageOpening.Pending = false;
        DojoGateArrival.Pending = false;
        ApothecaryPotionGift.Pending = false;
        VillageReturn.ResetRun();
        BossRematch.ResetRun();
        InkboundTownJourney.ClearCarry();
        selectedStage = null;
        SkillGauge.Clear();
    }

    /// <summary>開新遊戲（主選單的「開始遊戲」、Game Over / 通關的「重新開始」）：命和時間重設，從第一關開始</summary>
    public void StartNewGame()
    {
        if (IsLoading || levels.Length == 0) return;
        if (SaveSystem.FullLoadout) SaveSystem.ActiveSlot = -1;
        ResetRun();
        StoryProgress.ResetForNewGame();
        LoadScene(levels[0].sceneName, false);
    }

    // ================= 存檔 / 讀檔 =================

    /// <summary>
    /// 下一次進場景的自動存檔要記的原因（例如「打倒百足，回到漁村」「倒下後被抬回漁村」）；沒設的話是「來到漁村」這種。用一次就清掉
    /// </summary>
    public static string NextArrivalEvent;

    /// <summary>存檔：目前這一關 + 命 + 時間 + 玩家現在的狀態 + 劇情進度；reason = 這次為什麼存（主畫面選存檔時顯示「上次存檔」）</summary>
    public bool SaveGame(string reason = null)
    {
        if (SaveSystem.ActiveSlot < 0) return false;
        var level = FindLevel(SceneManager.GetActiveScene().name);
        if (level == null || InkboundFinale.TransactionOpen) return false;
        // Once the defeat is committed, a saved game must never spawn a second elder.
        bool returning = level.sceneName == InkboundTownJourney.Scene && StoryProgress.Has(CentipedeCredits.ReturnFlag);
        var state = PlayerState.Capture(PlayerState.FindPlayer()) ?? levelEntryState;
        return SaveSystem.Save(new SaveData
        {
            sceneName = returning ? VillageReturn.VillageScene : level.sceneName,
            lives = Mathf.Max(1, Lives),
            playTime = PlayTime,
            player = state,
            story = StoryProgress.Capture(),
            lastEvent = string.IsNullOrEmpty(reason) ? "存檔" : reason,
            hasPosition = !returning && SaveSpot.Has,
            position = SaveSpot.Position,
            yaw = SaveSpot.Yaw,
        });
    }

    // 讀檔：載入那一關之後把玩家放回存檔時站的地方
    string savedSpotScene;
    Vector3 savedSpot;
    float savedYaw;

    void PlaceAtSavedSpot()
    {
        var p = PlayerState.FindPlayer();
        if (p == null) return;
        var cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        p.transform.SetPositionAndRotation(savedSpot + Vector3.up * 0.05f, Quaternion.Euler(0f, savedYaw, 0f));
        SaveSpot.Remember(savedSpot, savedYaw);
        if (cc != null) cc.enabled = true;
        p.GetComponent<ThirdPersonController>()?.ResetMotion();
        var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.SnapToTarget();
    }

    /// <summary>
    /// 主選單選了一個存檔欄位、按「開始遊戲」：這一欄有存檔就接著玩，空的就開新遊戲（從漁村開始、播開場）。
    /// 之後自動存檔、暫停選單的存檔 / 讀檔都用這一欄
    /// </summary>
    public void StartSlot(int slot)
    {
        if (IsLoading || slot < 0 || slot >= SaveSystem.SlotCount) return;
        SaveSystem.ActiveSlot = slot;
        if (SaveSystem.HasSave && LoadSavedGame()) return;
        StartStoryGame();
    }

    /// <summary>這個欄位按「開始遊戲」會進哪個場景（載入畫面用）</summary>
    public string SlotTargetScene(int slot)
    {
        var data = SaveSystem.Peek(slot);
        return data != null && FindLevel(data.sceneName) != null ? data.sceneName : StoryStartScene;
    }

    /// <summary>讀檔：回到存檔那一關、存檔時站的地方（舊存檔：那一關的起點），帶著存檔時的命、時間和玩家狀態</summary>
    public bool LoadSavedGame()
    {
        if (IsLoading) return false;
        var data = SaveSystem.Load();
        if (data == null || FindLevel(data.sceneName) == null) return false;
        ResetRun();
        Lives = Mathf.Max(1, data.lives);
        PlayTime = data.playTime;
        levelEntryState = data.player;
        StoryProgress.Apply(data.story);
        savedSpotScene = data.hasPosition ? data.sceneName : null;
        savedSpot = data.position;
        savedYaw = data.yaw;
        LoadScene(data.sceneName, false);
        return true;
    }

    /// <summary>給主選單顯示用：「第二關　維京村莊　2026-10-17 20:30」；沒有存檔回傳 null</summary>
    public string DescribeSave()
    {
        var data = SaveSystem.Load();
        if (data == null) return null;
        var level = FindLevel(data.sceneName);
        string title = level != null ? level.title : data.sceneName;
        return $"{title}　{data.savedAt}";
    }

    /// <summary>Game Over 後重新挑戰目前這一關（命補滿）</summary>
    public void RetryLevel()
    {
        if (IsLoading) return;
        Lives = maxLives;
        ReloadLevel();
    }

    /// <summary>命補滿（不換場景）。漁村 → 道場這條主線倒下時用，不會 Game Over（VillageReturn）</summary>
    public void RestoreLives() => Lives = maxLives;
    /// <summary>直接設定剩幾條命（VillageReturn：最後一條命用完時先設成上限 + 1，扣完剛好補滿、不會 Game Over）</summary>
    public void SetLives(int n) => Lives = Mathf.Clamp(n, 0, maxLives + 1);

    public void GoToMainMenu()
    {
        if (IsLoading) return;
        MainMenu.SelectSaveOnArrival = false;
        LoadScene(mainMenuScene, false);
    }

    /// <summary>教學完成後正式開始：沿用主畫面的三個存檔欄，由玩家選擇新遊戲或繼續。</summary>
    public void GoToSaveSelection()
    {
        if (IsLoading || !Application.CanStreamedLevelBeLoaded(mainMenuScene)) return;
        MainMenu.SelectSaveOnArrival = true;
        LoadScene(mainMenuScene, false);
    }

    /// <summary>
    /// 玩家倒下時由 PlayerHealth 呼叫：扣一條命。
    /// 回傳 true = 還有命，可以復活；false = 命用完了，已經排好 Game Over 畫面
    /// </summary>
    public bool OnPlayerDied(string reason, float gameOverDelay)
    {
        if (IsGameOver || IsGameWon) return false;
        StoryProgress.Current.defeats++;   // 這個存檔總共倒下幾次（下一次存檔時寫進去）
        if (SaveSystem.IsStageMode) return true; // 選關可重試，不轉往舊關卡的 Game Over 流程。
        Lives = Mathf.Max(0, Lives - 1);
        if (Lives > 0) return true;
        IsGameOver = true;
        pendingEnding = StartCoroutine(EndingRoutine(gameOverDelay, () => ShowGameOver(reason)));
        return false;
    }

    /// <summary>通關（打倒最後一關的 Boss 時呼叫），delay 秒後顯示通關畫面</summary>
    public void TriggerGameWin(float delay = 0f)
    {
        if (IsGameOver || IsGameWon || IsLoading) return;
        IsGameWon = true;
        pendingEnding = StartCoroutine(EndingRoutine(delay, ShowGameWin));
    }

    /// <summary>目前是不是最後一關（BossController 用來判斷打倒 Boss 是不是通關）</summary>
    public bool IsFinalLevel => levels.Length > 0 && CurrentLevelIndex == levels.Length - 1;

    IEnumerator EndingRoutine(float delay, System.Action show)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        pendingEnding = null;
        show();
    }

    /// <summary>前往下一關；已經是最後一關就是通關</summary>
    public void LoadNextLevel()
    {
        if (IsLoading || levels.Length == 0) return;
        int next = CurrentLevelIndex + 1;
        if (next >= levels.Length) TriggerGameWin();
        else LoadLevel(levels[next].sceneName);
    }

    public void LoadLevel(int index)
    {
        if (index < 0 || index >= levels.Length) return;
        LoadLevel(levels[index].sceneName);
    }

    /// <summary>前往指定關卡，玩家的血量 / 能力 / 背包會帶過去（傳送門、船、測試快捷鍵用）</summary>
    public void LoadLevel(string sceneName) => LoadScene(sceneName, true);

    /// <summary>重新開始目前這一關（玩家回到進關時的狀態）</summary>
    public void ReloadLevel() => LoadScene(SceneManager.GetActiveScene().name, false);

    /// <param name="carryPlayer">true = 把現在玩家的狀態帶到新關卡；false = 沿用 levelEntryState</param>
    void LoadScene(string sceneName, bool carryPlayer)
    {
        if (IsLoading) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[GameManager] 場景「{sceneName}」不在 Build Settings 裡，請執行選單 GeminiGrowUp > 設定關卡流程");
            return;
        }
        // 換場景都用主畫面「開始遊戲」的載入畫面（舊宣紙＋破布進度條，StoryLoadingScreen）；
        // 主畫面已經自己開了的、回主畫面、往後面關卡走（有自己的轉場動畫）的不用
        bool travel = carryPlayer && CurrentLevelIndex >= 0 && IndexOf(sceneName) > CurrentLevelIndex;
        if (HoldSceneActivation == null && !travel && sceneName != mainMenuScene && !InMainMenu)
            StoryLoadingScreen.Begin(this, sceneName);
        StartCoroutine(LoadRoutine(sceneName, carryPlayer));
    }

    IEnumerator LoadRoutine(string sceneName, bool carryPlayer)
    {
        IsLoading = true;
        LoadProgress = 0f;
        if (pendingEnding != null) StopCoroutine(pendingEnding);
        pendingEnding = null;

        // 從一關走到另一關：記下玩家現在的血量 / 能力 / 背包，等一下套到新場景的玩家身上
        if (carryPlayer && InPlayableLevel && sceneName != SceneManager.GetActiveScene().name)
            levelEntryState = PlayerState.Capture(PlayerState.FindPlayer()) ?? levelEntryState;

        // 往後面的關卡前進（帶著玩家狀態）：載入時播轉場動畫，不是一片黑
        int targetIndex = IndexOf(sceneName);
        bool travel = carryPlayer && CurrentLevelIndex >= 0 && targetIndex > CurrentLevelIndex;

        float shownAt = Time.unscaledTime;
        if (travel)
        {
            // 一進傳送門就直接蓋上轉場畫面（不先黑一下），蓋滿之後底下再換成黑幕
            if (transition == null) transition = gameObject.AddComponent<LevelTransition>();
            int fromIndex = CurrentLevelIndex;
            transition.Begin(levels[fromIndex].title, levels[targetIndex].title, fromIndex, targetIndex);
            while (!transition.FullyShown) yield return null;
            fadeAlpha = 1f;
        }
        else yield return Fade(1f, fadeOutTime);

        CloseOverlay(false);
        IsGameOver = false;
        IsGameWon = false;
        Time.timeScale = 1f; // Boss 的慢動作之類的效果不要帶到下一關
        var op = SceneManager.LoadSceneAsync(sceneName);
        var hold = HoldSceneActivation;
        HoldSceneActivation = null;
        if (!travel && hold != null)
        {
            // 主畫面的進度條：背景載好，而且進度條跑完了才切換
            op.allowSceneActivation = false;
            while (op.progress < 0.9f || !hold())
            {
                LoadProgress = op.progress / 0.9f;
                yield return null;
            }
            LoadProgress = 1f;
            op.allowSceneActivation = true;
        }
        if (travel)
        {
            op.allowSceneActivation = false; // 先在背景載入，動畫至少播 transitionMinTime 秒
            while (op.progress < 0.9f || Time.unscaledTime - shownAt < transitionMinTime)
            {
                // 進度條跟著載入進度，但不會比最短播放時間跑得快
                transition.Progress = Mathf.Min(op.progress / 0.9f, (Time.unscaledTime - shownAt) / transitionMinTime);
                yield return null;
            }
            transition.Progress = 1f;
            op.allowSceneActivation = true;
        }
        while (!op.isDone)
        {
            LoadProgress = Mathf.Max(LoadProgress, Mathf.Min(1f, op.progress / 0.9f));
            yield return null;
        }
        LoadProgress = 1f;
        yield return null; // 等新場景的 Start 都跑完

        if (sceneName == mainMenuScene && SaveSystem.IsStageMode)
        {
            // 等上一場的戰鬥紀錄結算完才退出關卡模式，避免寫進其他欄位。
            SaveSystem.ActiveSlot = -1;
            ResetRun();
            StoryProgress.ResetForNewGame();
            CombatLog.Reload();
        }
        if (FindLevel(sceneName) != null)
        {
            var player = PlayerState.FindPlayer();
            if (levelEntryState != null) levelEntryState.Apply(player);
            // 新局先發起始裝備再拍下重試狀態。舊的快速存檔只補尚未解鎖的項目。
            if (SaveSystem.FullLoadout && player)
            {
                if (!PlayerLoadout.BowUnlocked)
                    PlayerLoadout.RestoreSaved(PlayerLoadout.Current, PlayerLoadout.LastMelee, true, PlayerLoadout.MaxArrows);
                player.GetComponent<PlayerItems>()?.EnsureQuickSupplies();
            }
            if (levelEntryState == null) levelEntryState = PlayerState.Capture(player);
            UnknownScrollPickup.RestoreCheckpoint(player);
            if (sceneName == StoryStartScene) storyStartState = PlayerState.Capture(player);
            // 先落在真正的重生點、補好死亡重試資源，再寫入這次進關的存檔。
            if (sceneName == BossRematch.IslandScene)
            {
                FindAnyObjectByType<IslandCycle>()?.PrepareArrival(savedSpotScene == sceneName);
                VillageReturn.RestoreIslandResources(PlayerHealth.Find());
            }
            // 讀檔：回到存檔時站的地方（只有這一次；之後重新挑戰、換場景照原本的出生點）
            if (savedSpotScene == sceneName) PlaceAtSavedSpot();
            savedSpotScene = null;
            if (autoSaveOnLevelStart)
            {
                var arrived = FindLevel(sceneName);
                SaveGame(!string.IsNullOrEmpty(NextArrivalEvent) ? NextArrivalEvent : $"來到{arrived.title}");
            }
            NextArrivalEvent = null;
        }

        if (travel && transition != null) yield return transition.End();

        OnLevelLoaded?.Invoke(sceneName);
        ShowTitle();
        PlaySceneMusic();
        yield return Fade(0f, fadeInTime);
        IsLoading = false;
    }

    /// <summary>播目前場景的背景音樂：主選單 / 各關卡各自一首（Boss 戰開始時 BossController 會換成 Boss 音樂）</summary>
    public void PlaySceneMusic()
    {
        string path = InMainMenu ? mainMenuMusic : CurrentLevel?.music;
        var clip = GameAudio.Clip(path);
        if (clip != null) GameAudio.PlayMusic(clip, musicVolume, musicFadeIn);
        else GameAudio.StopMusic(0.5f);
    }

    void ShowTitle()
    {
        var level = CurrentLevel;
        if (showLevelTitle && level != null && !string.IsNullOrEmpty(level.title))
            VictoryBanner.ShowSmall(level.title, "", new Color(0.85f, 0.9f, 1f));
    }

    IEnumerator Fade(float target, float duration)
    {
        float from = fadeAlpha, t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            fadeAlpha = Mathf.Lerp(from, target, t / duration);
            yield return null;
        }
        fadeAlpha = target;
    }

    void Update()
    {
        if (InPlayableLevel && !IsPaused && !IsGameOver && !IsGameWon) PlayTime += Time.deltaTime;
        if (IsLoading) return;
        var kb = Keyboard.current;
        bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || PadInput.PausePressed; // 手把 Start
        if (stageMenu)
        {
            if (pausePressed || PadInput.CancelPressed) CloseStageMenu();
            return;
        }
        if (StageMenuClosedThisFrame) return;

        // 設定畫面開著時 Esc / Start 由設定畫面自己處理（返回暫停選單）
        if (ControlsSettingsMenu.IsOpen || ControlsSettingsMenu.ClosedThisFrame) return;

        // Esc：暫停 / 繼續（別的選單把時間停住的時候不搶，例如能力植物三選一）
        if (pausePressed && InPlayableLevel && !IsGameOver && !IsGameWon)
        {
            if (SkillAimCancellation.CancelForEscape()) return;
            if (IsPaused) Resume();
            else if (Time.timeScale > 0f) Pause();
        }
    }

    // ================= 暫停 / Game Over / 通關畫面（uGUI） =================

    /// <summary>目前在漁村這條主線（漁村、道場）</summary>
    public bool InStoryLevel => IndexOf(SceneManager.GetActiveScene().name) < 0 && InPlayableLevel;
    /// <summary>漁村主線的起點（storyLevels 的第一個）</summary>
    public string StoryStartScene => storyLevels != null && storyLevels.Length > 0 ? storyLevels[0].sceneName : null;
    /// <summary>最近一次進漁村時玩家的狀態（漁村主線的「從漁村重新開始」用）</summary>
    PlayerState storyStartState;

    /// <summary>主選單的「開始遊戲」：命和時間重設，從漁村開始（用場景裡玩家原本的數值）</summary>
    public void StartStoryGame()
    {
        if (IsLoading || string.IsNullOrEmpty(StoryStartScene)) return;
        if (SaveSystem.FullLoadout) SaveSystem.ActiveSlot = -1;
        ResetRun();
        StoryProgress.ResetForNewGame();
        VillageOpening.Pending = true;   // 第一次進漁村：漁村的景 → 閃過以前的回憶 → 在行商面前醒來
        LoadScene(StoryStartScene, false);
    }

    /// <summary>主選單的「新手教學」：用場景裡玩家原本的數值，不屬於任何存檔</summary>
    public void StartTutorial()
    {
        if (IsLoading) return;
        SaveSystem.ActiveSlot = -1;
        ResetRun();
        StoryProgress.ResetForNewGame();
        LoadScene(TutorialDirector.SceneName, false);
    }

    /// <summary>
    /// 快速遊戲：全新的進度，抵達道場門前，由玩家自行推門。
    /// 存在快速遊戲自己的存檔（SaveSystem.QuickSlot，不佔主畫面的三個存檔欄）：重新開始時先清掉上一次的快速遊戲存檔和戰鬥紀錄
    /// </summary>
    public void StartQuickGame()
    {
        if (IsLoading || !Application.CanStreamedLevelBeLoaded(DojoGateArrival.DojoScene)) return;
        SaveSystem.DeleteSlot(SaveSystem.QuickSlot);
        CombatLog.Reload();
        SaveSystem.ActiveSlot = SaveSystem.QuickSlot;
        PrepareDirectEntry();
        DojoGateArrival.Prepare(openGate: false);
        LoadScene(DojoGateArrival.DojoScene, false);
    }

    void PrepareDirectEntry()
    {
        ResetRun();
        StoryProgress.ResetForNewGame();
        StoryProgress.Current.openingSeen = true;
        VillageProgress.GateUnlocked = true;
        PlayerLoadout.RestoreSaved(WeaponLoadout.Greatsword, WeaponLoadout.Greatsword, true, PlayerLoadout.MaxArrows);
    }

    static bool SelectableStage(string scene) => scene == DojoGateArrival.DojoScene ||
        scene == BossRematch.IslandScene || scene == InkboundTownJourney.Scene;

    string StageName(string scene) => scene switch
    {
        DojoGateArrival.DojoScene => "道場",
        BossRematch.IslandScene => "橋上　霧海孤島",
        InkboundTownJourney.Scene => "墨中故城",
        _ => FindLevel(scene)?.title ?? scene
    };

    internal void ShowStageSelection()
    {
        if (IsLoading || stageMenu || StageMenuClosedThisFrame) return;
        // 暫時收起上層選單，保留教學進度、暫停前的時間倍率和鏡頭。
        previousSelection = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
        if (overlay) overlay.gameObject.SetActive(false);
        stageMenu = CreateOverlay("StageSelection", "關卡模式", MenuSkin.Ink, "全武器　治癒、精力藥水各兩瓶　不存檔",
            (StageName(DojoGateArrival.DojoScene), () => StartStageGame(DojoGateArrival.DojoScene)),
            (StageName(BossRematch.IslandScene), () => StartStageGame(BossRematch.IslandScene)),
            (StageName(InkboundTownJourney.Scene), () => StartStageGame(InkboundTownJourney.Scene)),
            ("返回", CloseStageMenu));
        if (ConfirmHeld()) StartCoroutine(ArmMenu(stageMenu));
    }

    void CloseStageMenu()
    {
        if (!stageMenu || IsLoading) return;
        stageMenu.gameObject.SetActive(false);
        Destroy(stageMenu.gameObject);
        stageMenu = null;
        closedStageMenuAt = Time.frameCount;
        if (overlay) overlay.gameObject.SetActive(true);
        if (previousSelection && previousSelection.activeInHierarchy)
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(previousSelection);
        previousSelection = null;
    }

    public void StartStageGame(string scene)
    {
        if (IsLoading || !SelectableStage(scene) || !Application.CanStreamedLevelBeLoaded(scene)) return;
        TutorialDirector.Instance?.PrepareToLeave();
        SaveSystem.ActiveSlot = SaveSystem.StageSlot;
        CombatLog.Reload();
        PrepareDirectEntry();
        selectedStage = scene;
        if (scene == DojoGateArrival.DojoScene)
            DojoGateArrival.Prepare(openGate: false);
        else
        {
            // 從吊橋起點進島，石碑尚未啟用。直接進故城時，百足已經倒下。
            StoryProgress.Current.cycleStep = 1;
            if (scene == InkboundTownJourney.Scene)
            {
                BossRematch.CentipedeBeaten();
                StoryProgress.Current.centipedeDefeated = true;
                InkboundTownJourney.Register();
            }
        }
        if (InMainMenu) StoryLoadingScreen.Begin(this, scene);
        LoadScene(scene, false);
    }

    /// <summary>快速遊戲有存檔：接著上一次的快速遊戲玩（讀不到就開新的）</summary>
    public void ContinueQuickGame()
    {
        if (IsLoading) return;
        SaveSystem.ActiveSlot = SaveSystem.QuickSlot;
        CombatLog.Reload();
        if (!LoadSavedGame()) StartQuickGame();
    }

    /// <summary>教學完成後停止戰鬥，使用現有紙布選單與鍵盤／手把導覽。</summary>
    public void ShowTutorialCompletion(bool canResume = false)
    {
        if (IsLoading || IsOverlayOpen) return;
        UIKit.Washi = true;
        UnityEngine.Events.UnityAction fourth = canResume ? ResumeTutorial : () => LeaveTutorial(StartTutorial);
        var options = new System.Collections.Generic.List<(string, UnityEngine.Events.UnityAction)>
        {
            ("返回主畫面", () => LeaveTutorial(GoToMainMenu)),
            ("正式開始遊戲", () => LeaveTutorial(GoToSaveSelection)),
        };
        // 快速遊戲有自己的存檔：玩過的話可以接著玩，或重新開始
        if (SaveSystem.HasSlot(SaveSystem.QuickSlot))
        {
            options.Add(("繼續快速遊戲", () => LeaveTutorial(ContinueQuickGame)));
            options.Add(("重新開始快速遊戲", () => LeaveTutorial(StartQuickGame)));
        }
        else options.Add(("快速遊戲模式", () => LeaveTutorial(StartQuickGame)));
        options.Add(("關卡模式", ShowStageSelection));
        options.Add((canResume ? "回到新手訓練" : "再次新手訓練", fourth));
        OpenOverlay("教學完成", MenuSkin.Ink, "選擇接下來的旅程", options.ToArray());
        if (ConfirmHeld()) StartCoroutine(ArmMenu(overlay));
    }

    void LeaveTutorial(UnityEngine.Events.UnityAction next)
    {
        TutorialDirector.Instance?.PrepareToLeave();
        next();
    }

    void ResumeTutorial()
    {
        var tutorial = TutorialDirector.Instance;
        if (IsLoading || tutorial == null || !tutorial.CanResume) return;
        tutorial.ResumeTutorial();
        CloseOverlay(true);
    }

    // 同一次確認只進一層選單，包含鍵盤、手把和自訂的主畫面按鍵。
    static bool ConfirmHeld()
    {
        var keys = Keyboard.current;
        return (keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed || keys.spaceKey.isPressed))
            || PadInput.Pad?.buttonSouth.isPressed == true;
    }

    IEnumerator ArmMenu(Canvas menu)
    {
        var buttons = menu.GetComponentsInChildren<Button>();
        foreach (var button in buttons) button.interactable = false;
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        while (menu && ConfirmHeld()) yield return null;
        yield return null;
        if (!menu || (menu != overlay && menu != stageMenu)) yield break;
        foreach (var button in buttons) button.interactable = true;
        if (buttons.Length > 0) buttons[0].Select();
    }

    /// <summary>漁村主線的「重新開始」：不管在漁村還是道場，都回到漁村，帶著最近一次進漁村時的狀態</summary>
    public void RestartStory()
    {
        if (IsLoading || string.IsNullOrEmpty(StoryStartScene)) return;
        levelEntryState = storyStartState;
        LoadScene(StoryStartScene, false);
    }

    public void Pause()
    {
        if (IsOverlayOpen || IsLoading) return;
        if (TutorialDirector.Active)
        {
            // 新手教學：沒有存檔，也不能從這裡直接進漁村（那樣會沒有存檔欄）
            UIKit.Washi = true;
            OpenOverlay("暫　停", new Color(0.17f, 0.11f, 0.065f), "新手教學",
                ("繼續", Resume),
                ("重新開始教學", StartTutorial),
                ("回主選單", GoToMainMenu),
                ("設定", OpenSettings),   // 放第四個：關掉設定後的游標會回到 Button_3
                ("結束新手教學", EndTutorial));
            IsPaused = true;
            return;
        }
        if (SaveSystem.IsStageMode)
        {
            string scene = SceneManager.GetActiveScene().name;
            string retry = SelectableStage(scene) ? scene : selectedStage;
            UIKit.Washi = true;
            OpenOverlay("暫　停", MenuSkin.Ink, "關卡模式　" + StageName(scene),
                ("繼續遊戲", Resume),
                ("重新挑戰", () => StartStageGame(retry)),
                ("重新選關", ShowStageSelection),
                ("設定", OpenSettings),
                ("回主選單", GoToMainMenu));
            IsPaused = true;
            return;
        }
        if (InStoryLevel)
        {
            // 漁村主線：掛軸風格的暫停選單；重新開始 = 回到漁村
            UIKit.Washi = true;
            OpenOverlay("暫　停", new Color(0.17f, 0.11f, 0.065f), (FindLevel(SceneManager.GetActiveScene().name)?.title ?? "") + SlotLabel,
                ("繼續遊戲", Resume),
                ("存檔", OnSaveClicked),
                ("讀取存檔", OnLoadClicked),
                ("設定", OpenSettings),
                ("從漁村重新開始", RestartStory),
                ("回主選單", GoToMainMenu));
            IsPaused = true;
            return;
        }
        UIKit.Washi = false;
        OpenOverlay("PAUSED", new Color(0.85f, 0.9f, 1f), "遊戲暫停",
            ("繼續遊戲", Resume),
            ("存檔", OnSaveClicked),
            ("讀取存檔", OnLoadClicked),
            ("設定", OpenSettings),
            ("重新開始本關", ReloadLevel),
            ("回主選單", GoToMainMenu));
        IsPaused = true; // OpenOverlay 會先把舊的狀態清掉，所以放在後面
    }

    void EndTutorial()
    {
        var tutorial = TutorialDirector.Instance;
        if (IsLoading || tutorial == null) return;
        CloseOverlay(true);
        tutorial.FinishTutorial();
    }

    void OnSaveClicked()
    {
        if (SaveSystem.ActiveSlot < 0)
        {
            VictoryBanner.ShowSmall("沒有選擇存檔", "從主畫面左上選一個存檔再開始遊戲", new Color(1f, 0.5f, 0.45f));
            return;
        }
        bool ok = SaveGame("手動存檔");
        VictoryBanner.ShowSmall(ok ? $"已存檔（{SlotName(SaveSystem.ActiveSlot)}）" : "存檔失敗", ok ? "讀檔時會從這一關的起點開始" : "",
                                ok ? new Color(0.6f, 1f, 0.7f) : new Color(1f, 0.5f, 0.45f));
    }

    /// <summary>主畫面「讀取存檔」用的存檔欄名稱：「存檔一」「存檔二」「存檔三」</summary>
    public static string SlotName(int slot) => slot == SaveSystem.QuickSlot ? "快速遊戲存檔"
        : "存檔" + (slot switch { 0 => "一", 1 => "二", 2 => "三", _ => (slot + 1).ToString() });
    /// <summary>暫停選單副標後面接的「　存檔一」（沒選欄位時是空的）</summary>
    static string SlotLabel => SaveSystem.ActiveSlot >= 0 ? "　" + SlotName(SaveSystem.ActiveSlot) : "";

    /// <summary>暫停選單的「設定」：操作方式、鏡頭靈敏度、自訂按鍵。開著的時候先把暫停選單藏起來，返回時再顯示</summary>
    void OpenSettings()
    {
        if (overlay == null || ControlsSettingsMenu.IsOpen) return;
        var pauseMenu = overlay;
        pauseMenu.gameObject.SetActive(false);
        ControlsSettingsMenu.Open(transform, () =>
        {
            if (pauseMenu == null || overlay != pauseMenu) return;
            pauseMenu.gameObject.SetActive(true);
            var settingsButton = pauseMenu.transform.Find("Button_3");
            if (settingsButton != null) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(settingsButton.gameObject);
        });
    }

    void OnLoadClicked()
    {
        if (!LoadSavedGame())
            VictoryBanner.ShowSmall("沒有存檔", "", new Color(1f, 0.5f, 0.45f));
    }

    public void Resume()
    {
        if (!IsPaused || IsLoading) return;
        CloseOverlay(true);
    }

    /// <summary>命用完：顯示 GAME OVER 幾秒，接著自動回到最初的出生點（第一關起點）重來，命和遊玩時間都重算</summary>
    void ShowGameOver(string reason)
    {
        string sub = (string.IsNullOrEmpty(reason) ? "生命已經用完了" : $"生命已經用完了（{reason}）") + "\n即將回到最初的出生點重新開始";
        OpenOverlay("GAME OVER", new Color(1f, 0.35f, 0.3f), sub);
        GameAudio.StopMusic(1.5f);
        pendingEnding = StartCoroutine(EndingRoutine(gameOverRestartDelay, StartNewGame));
    }

    void ShowGameWin()
    {
        int t = Mathf.FloorToInt(PlayTime);
        string sub = $"{gameClearSubtitle}\n通關時間 {t / 60:00}:{t % 60:00}　剩餘生命 {Lives}";
        OpenOverlay(gameClearTitle, new Color(1f, 0.82f, 0.42f), sub,
            ("重新開始", StartNewGame),
            ("回主選單", GoToMainMenu));
    }

    void OpenOverlay(string title, Color titleColor, string subtitle,
                     params (string label, UnityEngine.Events.UnityAction action)[] buttons)
    {
        CloseOverlay(false);
        SkillAimCancellation.Cancel(); // Restore targeting's clock BEFORE pause captures it.
        overlayPrevTimeScale = CombatHitStop.CaptureTimeScale();
        Time.timeScale = 0f;

        // 鏡頭在游標沒鎖住時按左鍵會重新鎖住游標，選單開著時先停用（跟能力植物的做法一樣）
        var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null && cam.enabled)
        {
            cam.enabled = false;
            disabledCamera = cam;
        }
        UIKit.ShowCursor();

        overlay = CreateOverlay("GameFlowOverlay", title, titleColor, subtitle, buttons);
    }

    Canvas CreateOverlay(string canvasName, string title, Color titleColor, string subtitle,
                         params (string label, UnityEngine.Events.UnityAction action)[] buttons)
    {
        var menu = UIKit.CreateCanvas(canvasName, 100, transform);
        var root = menu.transform;
        // 主畫面風格（MenuSkin）：所有選單（暫停、Game Over、通關）都寫在一張直的破皮紙上，按鈕是破布（選到時被風吹）
        bool skin = MenuSkin.Available;
        UIKit.Panel("Dim", root, skin ? MenuSkin.Dim : UIKit.Washi ? new Color(0.05f, 0.03f, 0.02f, 0.6f) : new Color(0f, 0f, 0f, 0.7f)).raycastTarget = true;
        Text skinTitle = null;
        // 皮紙風格的排法：排得緊一點，整張紙（6 個按鈕時約 710 高）在比較扁的畫面（看得到的高度約 950）也放得下
        const float SkinTitleY = 300f, SkinStartY = 150f, SkinStep = 74f, SkinButtonH = 62f;
        if (skin)
        {
            float top = SkinTitleY + 90f;
            float bottom = buttons.Length == 0 ? 40f : SkinStartY - (buttons.Length - 1) * SkinStep - SkinButtonH * 0.5f - 70f;
            MenuSkin.TallParchment(root, new Vector2(0f, (top + bottom) * 0.5f), new Vector2(660f, top - bottom));
            MenuSkin.TitleStroke(root, new Vector2(0f, SkinTitleY - 2f), new Vector2(400f, 100f));
            skinTitle = UIKit.Label("Title", root, title, 80, titleColor, new Vector2(0f, SkinTitleY), new Vector2(600f, 104f), TextAnchor.MiddleCenter, FontStyle.Bold);
            if (UIKit.Washi) UIKit.Seal(root, "休", new Vector2(180f, SkinTitleY + 20f), 42f);
            UIKit.Label("Subtitle", root, subtitle, 26, Color.white, new Vector2(0f, buttons.Length == 0 ? 170f : SkinTitleY - 70f),
                        new Vector2(580f, buttons.Length == 0 ? 120f : 40f));
        }
        else if (UIKit.Washi)
        {
            // 漁村風格：一幅掛軸，標題是墨色的大字、旁邊蓋一個朱印，下面寫在哪裡
            float bottom = -((buttons.Length > 3 ? 0f : -40f) - (buttons.Length - 1) * (buttons.Length > 5 ? 88f : buttons.Length > 3 ? 98f : 110f)) + 70f;
            float top = 330f;
            UIKit.HangingScroll(root, new Vector2(0f, (top - bottom) * 0.5f), new Vector2(620f, top + bottom));
            UIKit.Label("Title", root, title, 88, titleColor, new Vector2(0f, 192f), new Vector2(600f, 110f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Seal(root, "休", new Vector2(172f, 210f), 44f);
            UIKit.Label("Subtitle", root, subtitle, 30, new Color(0.42f, 0.31f, 0.2f), new Vector2(0f, 112f), new Vector2(560f, 46f));
        }
        else
        {
            UIKit.Label("Title", root, title, 110, titleColor, new Vector2(0f, 220f), new Vector2(1600f, 150f),
                        TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Label("Subtitle", root, subtitle, 36, Color.white, new Vector2(0f, 90f), new Vector2(1400f, 120f));
        }

        Button first = null;
        // 按鈕多的時候（暫停選單）往上挪、間距縮小，才不會超出畫面
        float startY = skin ? SkinStartY : buttons.Length > 3 ? 0f : -40f;
        float step = skin ? SkinStep : buttons.Length > 5 ? 88f : buttons.Length > 3 ? 98f : 110f;
        for (int i = 0; i < buttons.Length; i++)
        {
            var b = UIKit.Button("Button_" + i, root, buttons[i].label, new Vector2(0f, startY - i * step),
                                 skin ? new Vector2(400f, SkinButtonH) : UIKit.Washi ? new Vector2(420f, 72f) : new Vector2(440f, 84f), buttons[i].action,
                                 skin ? 30 : UIKit.Washi ? 32 : 36);
            if (first == null) first = b;
        }
        if (skin)
        {
            MenuSkin.Apply(root);
            // 標題：Game Over 這種紅色的標題寫成朱紅，其他都是墨色
            if (skinTitle != null && titleColor.r > titleColor.g * 1.8f) skinTitle.color = MenuSkin.Cinnabar;
            var sub = root.Find("Subtitle")?.GetComponent<Text>();
            if (sub != null) sub.color = new Color(0.42f, 0.31f, 0.2f);
        }
        if (first != null) first.Select(); // 可以直接按 Enter
        return menu;
    }

    void CloseOverlay(bool restoreGameplay)
    {
        if (stageMenu) Destroy(stageMenu.gameObject);
        stageMenu = null;
        previousSelection = null;
        if (overlay != null) Destroy(overlay.gameObject);
        overlay = null;
        IsPaused = false;
        UIKit.Washi = false;
        if (restoreGameplay)
        {
            InputBindings.SuppressActionsThisFrame();
            Time.timeScale = overlayPrevTimeScale;
            if (disabledCamera != null) disabledCamera.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        disabledCamera = null; // 換場景時舊的鏡頭會跟著場景一起被刪掉
    }

    void OnGUI()
    {
        if (fadeAlpha <= 0f) return;
        GUI.depth = -1000; // 蓋在所有 HUD 上面
        GUI.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, fadeAlpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
