using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 打倒 Boss 的「輪」與再戰（自動執行，不用改場景）：
///   - 一輪 = 道場的道士（打到他逃進畫裡）→ 霧海孤島的百足 → 畫中河鎮的道士，照這個順序打完才算一輪
///     （StoryProgress.cycles / cycleStep，跟著存檔）。道場那幅畫會藏起來（InkboundTownEntranceBridge），
///     要先去孤島打百足，百足鑽進地底後地上浮出道士的符印，從那裡進畫裡
///   - 每次跟道士對決，他多講一段海上黑龍的往事（BossCycleStory）；打完第 3 輪，他決定帶大家去打最後一戰
///   - 打倒畫中的道士、片尾之後回到村子：在暫居地醒來
///   - 一輪打到一半：孤島上有檢查點和一艘船（IslandCycle），可以先坐船回村子整頓；
///     這時村長家後院的門直接通往孤島的檢查點
///   - 還沒打完第一輪就回到村子：村長、女鐵匠、藥師、僧侶提醒下一步；打完過一輪：大家說好像都結束了卻還是不安；
///     打完第 3 輪：女書生、藥師、僧侶、老漁夫、女鐵匠、村長說準備好出海了（這幾句每一輪只講一次，跟著存檔）；
///     五個人都找過一遍就到海邊集合，打最後一戰的第一場（FinalGathering）
///   - 村民的閒聊、分享道人往事的對話庫（VillageChatter）
///   - 每打完一輪，三場 Boss 下次生命 +30%、打到玩家的傷害 +15%（PlayerHealth.IncomingDamageScale，只在 Boss 的場景）
///   - 打倒畫中的道士時，這一戰用過的武器各多一次磨練，回村找女鐵匠提升精熟度（WeaponMastery）
///   - 打完過一輪之後可以找僧侶修行：沙漠能力植物的同一套選項（UpgradePlant 的選單），每打完一輪多兩次修行
/// </summary>
public static class BossRematch
{
    public const string DojoScene = "DojoArena_ArchitecturePreview", IslandScene = "ForestIsland";
    public const float HealthPerWin = 0.3f, DamagePerWin = 0.15f;
    /// <summary>
    /// 道士（玄清道人 / 遊墨行者）的血量比例，照當輪最大血量計算（之後調最大血量，門檻會跟著等比例變）：
    ///   ElderEscapeFraction：道場打到剩這麼多就逃進畫裡；畫中河鎮也從這個比例開始打（從符印進城時）。
    ///   ElderAwakenFraction：畫中河鎮打到剩這麼多就停住、覺醒，等玩家展卷斬殺。
    /// </summary>
    public const float ElderEscapeFraction = 0.8f, ElderAwakenFraction = 0.05f;
    /// <summary>打完這麼多輪，道士決定帶大家去打最後一戰</summary>
    public const int FinalCycles = 3;
    /// <summary>這一輪摸過孤島的檢查點：死掉重來、從村子過去都從那裡開始（換下一輪時清掉）</summary>
    public const string IslandCheckpointFlag = "island.checkpoint";

    /// <summary>打完幾輪</summary>
    public static int Cycles => StoryProgress.Current.cycles;
    /// <summary>這一輪打到哪裡：0 = 該去道場、1 = 道士逃了，該去孤島、2 = 百足倒了，該進畫裡</summary>
    public static int Step => StoryProgress.Current.cycleStep;
    public static int ElderWins => StoryProgress.Current.elderWins;
    public static int CentipedeWins => Mathf.Max(StoryProgress.Current.centipedeWins, StoryProgress.Current.centipedeDefeated ? 1 : 0);
    /// <summary>打完過一輪（道士、百足都打倒過）</summary>
    public static bool BothDown => Cycles > 0;
    public static bool ReadyForFinal => Cycles >= FinalCycles;
    public static int LessonsAvailable => BothDown ? Mathf.Max(0, Cycles * 2 - StoryProgress.Current.lessonsLearned) : 0;
    public static float HealthScale(int cycles) => 1f + HealthPerWin * cycles;
    public static float DamageScale(int cycles) => 1f + DamagePerWin * cycles;

    /// <summary>上一個場景（從村子進孤島、在孤島重新載入：都從檢查點開始）</summary>
    public static string PreviousScene { get; private set; }
    /// <summary>打倒畫中的道士：回到村子時在暫居地醒來；這次有沒有算一輪（沒照順序打不算）</summary>
    public static bool WakeAtResidence, WakeCycleCounted;
    /// <summary>從孤島坐船回來：在棧橋上岸</summary>
    public static bool ArriveAtPier;

    static bool hooked;
    static string currentScene;
    static readonly HashSet<string> spoken = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        hooked = false;
        ResetRun();
        PlayerHealth.IncomingDamageScale = 1f;
        // 「居然是用毛筆嗎？」只在第一次看到道士拿毛筆時說（看過就記在存檔；舊存檔打過道士也算看過）
        DojoOpeningCutscene.SkipBrushReaction = () =>
        {
            bool seen = StoryProgress.Has(BrushSeenFlag) || ElderWins > 0 || Cycles > 0 || Step >= 1;
            StoryProgress.Set(BrushSeenFlag);
            return seen;
        };
    }

    const string BrushSeenFlag = "dojo.brush.seen";

    internal static void ResetRun()
    {
        spoken.Clear();
        WakeAtResidence = WakeCycleCounted = ArriveAtPier = false;
        // 從暫停選單讀另一個存檔，不應當成從目前所在的村子坐船過來。
        PreviousScene = currentScene = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // 用具名方法先 -= 再 +=：編輯器關掉「進入 Play 時重新載入腳本」時，靜態事件會跨 Play 保留，
        // 原本的匿名函式每按一次 Play 就多掛一個 → 每個場景生出好幾個 BossRematchScene，劇情台詞跟著重複好幾次
        hooked = true;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnScene(SceneManager.GetActiveScene());
    }

    internal static void ResumeScene(string scene)
    {
        if (hooked) return;
        currentScene = scene;
        Bootstrap();
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) OnScene(s); }

    static void OnScene(Scene s)
    {
        // 同一個場景只處理一次（保險：Bootstrap 自己呼叫的那次跟 sceneLoaded 不會重複生出兩份）
        foreach (var root in s.GetRootGameObjects())
            if (root.GetComponent<BossRematchScene>() != null) return;
        PreviousScene = currentScene;
        currentScene = s.name;
        PlayerHealth.IncomingDamageScale = 1f;
        if (s.name == VillageReturn.VillageScene) spoken.Clear();
        if (s.name != VillageReturn.VillageScene && s.name != DojoScene && s.name != IslandScene && s.name != InkboundTownJourney.Scene) return;
        var go = new GameObject("BossRematch");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<BossRematchScene>().Setup(s.name);
    }

    /// <summary>道士逃進畫裡（道場）：這一輪往下走</summary>
    public static void ElderFled()
    {
        if (Step != 0) return;
        StoryProgress.Current.cycleStep = 1;
        AutoSave.Request("玄清道人逃進畫裡");
    }

    /// <summary>百足倒下（孤島）</summary>
    public static void CentipedeBeaten()
    {
        StoryProgress.Current.centipedeWins = CentipedeWins + 1;
        if (Step == 1) StoryProgress.Current.cycleStep = 2;
        AutoSave.Request("打倒了百足駭骨");
    }

    /// <summary>畫中的道士倒下：照順序打過來的話算一輪。回傳有沒有算</summary>
    public static bool TownElderBeaten()
    {
        StoryProgress.Current.elderWins++;
        bool counted = Step == 2;
        if (counted)
        {
            StoryProgress.Current.cycles++;
            StoryProgress.Current.cycleStep = 0;
            StoryProgress.Current.flags?.Remove(IslandCheckpointFlag);
        }
        WakeAtResidence = true;
        WakeCycleCounted = counted;
        return counted;
    }

    // ---------------------------------------------------------------- 村民的台詞

    static readonly string[] ReminderNpcs = { "村長", "女鐵匠", "藥師", "僧侶" };

    /// <summary>VillageReturn.ComfortFor 沒有要安慰的時候問這裡：null = 照平常的台詞</summary>
    public static string[] VillageLines(MerchantNPC npc)
    {
        if (npc == null || SceneManager.GetActiveScene().name != VillageReturn.VillageScene) return null;
        string name = npc.speakerName;
        // 打倒黑龍之後：每個人先說那一戰、說戰後的日子（只講一次）
        if (FinalGathering.Won)
        {
            string afterKey = "after." + name;
            var after = StoryProgress.Has(afterKey) ? null : VillageChatter.AfterBattle(name);
            if (after != null) StoryProgress.Set(afterKey);
            return after;
        }
        int state = ReadyForFinal ? 4 : BothDown ? 3 : Step;
        if (state == 0) return null;
        string key = state + ":" + name;
        if (spoken.Contains(key)) return null;
        // 打完過一輪之後的這幾句：每一輪只講一次（記在存檔裡，下次進村子不會重講）
        string savedKey = "vl." + Cycles + "." + state + "." + name;
        if (state >= 3 && StoryProgress.Has(savedKey)) return null;
        if (state == 4 && FinalGathering.Won) return null;
        string[] lines = state == 4 ? BossCycleStory.Final(name) ?? Uneasy(name)
                       : state == 3 ? Uneasy(name)
                       : System.Array.IndexOf(ReminderNpcs, name) >= 0 ? Reminder(state, name) : null;
        if (lines == null) return null;
        spoken.Add(key);
        if (state >= 3) StoryProgress.Set(savedKey);
        // 跟道人切磋過的五個人：記下來，都找過一遍就去海邊集合
        if (state == 4 && System.Array.IndexOf(FinalGathering.Partners, name) >= 0) StoryProgress.Set(FinalGathering.MetFlag(name));
        return lines;
    }

    /// <summary>第一輪打到一半回到村子：1 = 道士逃進畫裡、該去孤島；2 = 百足倒了、該進畫裡找道士</summary>
    static string[] Reminder(int state, string name)
    {
        bool islandLeft = state == 1;
        switch (name)
        {
            case "村長":
                return islandLeft
                    ? new[] { "道人逃進畫裡，連畫都不見了？……", "他留下的墨跡往霧海孤島去了。後院那扇門，現在直接通往孤島——去吧。" }
                    : new[] { "百足鑽進地底下，地上浮出道人的符印？", "那就是他躲著的地方了。後院的門通往孤島，從符印進去找他吧。" };
            case "女鐵匠":
                return islandLeft
                    ? new[] { "聽說霧海孤島有一隻百足駭骨，殼硬得跟鐵一樣。", "傢伙要是不合手，出發前來換一把。" }
                    : new[] { "百足的殼再硬也被你砍開了。", "可畫裡那個老頭還在，別鬆懈。刀要是鈍了，拿來給我磨。" };
            case "藥師":
                return islandLeft
                    ? new[] { "霧海孤島那頭還有一場硬仗……藥帶夠了嗎？", "別逞強，打不過就坐船回來，我幫你配藥。" }
                    : new[] { "傷養好了就去吧，那位道人還在畫裡等你。", "藥帶夠了嗎？沒有的話拿草藥來換。" };
            default: // 僧侶
                return islandLeft
                    ? new[] { "阿彌陀佛。道人躲進畫裡，畫卻收起來了……", "施主，先去孤島吧。他留下的路，就在那裡。" }
                    : new[] { "阿彌陀佛。百足已除，道人的符印也現了。", "施主，去吧，答案在畫裡。" };
        }
    }

    /// <summary>兩個都打倒過：好像都結束了，卻還是不安。每打倒一次道士天就更暗（VillageGloom），大家先說天色</summary>
    static string[] Uneasy(string name)
    {
        var basic = UneasyLines(name);
        var weather = name == "村長" ? null : VillageChatter.Weather(name, Cycles);
        if (weather == null) return basic;
        if (basic == null) return weather;
        var all = new string[weather.Length + basic.Length];
        weather.CopyTo(all, 0);
        basic.CopyTo(all, weather.Length);
        return all;
    }

    static string[] UneasyLines(string name)
    {
        switch (name)
        {
            case "村長":
                // 村長：託米格爾去找道人想辦法，村子這邊由他安排避難
                return new[]
                {
                    "百足除了，道人的真相也水落石出……按理說，一切都該結束了。",
                    "可是你看這天色——你每跟道人打一次，天就暗一層，跟三十年前那條龍來之前一模一樣。",
                    "米格爾，拜託你去找道人問問，他一定知道該怎麼辦。後院的門通往道場，道場的山路通往孤島。",
                    "村子這邊交給我。真有個萬一，我就把大家都叫到我家來避難。",
                };
            case "女鐵匠":
                return new[] { "都解決了吧？……可我打鐵的時候，爐火總是莫名其妙地往一邊倒。", "說不上來，就是覺得不安。刀磨好了，隨時來拿。" };
            case "藥師":
                return new[] { "村裡的人都說沒事了。", "可是草藥最近枯得特別快……我心裡總是七上八下的。" };
            case "僧侶":
                return new[]
                {
                    "表面上風平浪靜，可是誦經的時候，總覺得有什麼在看著這座山。",
                    "施主，心裡若不踏實，就來修行吧——貧僧可以教你一些東西。每把道人、百足、道人打過一輪，就能多修行兩次。",
                };
            case "守祠的師父":
                return new[] { "道人的事了結了，祠堂的香火卻燒得特別急。", "……天地之間，好像還有什麼沒安定下來。" };
            case "女書生":
                return new[] { "道人的故事，我終於可以把結局寫完了。", "可是寫到最後一頁，筆就是落不下去……總覺得故事還沒結束。" };
            case "茶屋老闆娘":
                return new[] { "大家都說沒事了，可是這幾天茶怎麼泡都是苦的。", "你也多保重。" };
            case "行商":
                return new[] { "外頭的路上也不太平靜，商隊都說海上起了怪霧。", "一切都結束了？……我看未必。" };
            case "村裡的小孩":
                return new[] { "大人們都說沒事了，可是晚上我還是聽到海那邊有奇怪的聲音……" };
            default:
                return null;
        }
    }

    // ---------------------------------------------------------------- 僧侶的修行

    static readonly MethodInfo PlantInit = typeof(UpgradePlant).GetMethod("InitPlayerReferences", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo PlantOpen = typeof(UpgradePlant).GetMethod("OpenMenu", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>還有東西可以學：還沒選路線（基礎三選一）、這條路線的進階能力還沒拿完，或另外兩種基礎能力還沒學完（MonkLessonMenu）</summary>
    public static bool CanLearn()
    {
        var hp = PlayerHealth.Find();
        return hp != null && MonkLessonMenu.CanLearn(PlayerPerks.For(hp.gameObject));
    }

    /// <summary>打開沙漠能力植物的同一個選單（第一次是基礎三選一、之後從路線裡抽進階能力）；選完那個物件會自己刪掉</summary>
    public static GameObject OpenLesson()
    {
        var hp = PlayerHealth.Find();
        if (hp == null || PlantInit == null || PlantOpen == null) return null;
        var perks = PlayerPerks.For(hp.gameObject);
        var go = new GameObject("修行（UpgradePlant）");
        go.transform.position = hp.transform.position;
        var plant = go.AddComponent<UpgradePlant>();
        plant.advanced = perks != null && perks.UpgradePath != PlayerPerks.Path.None;
        PlantInit.Invoke(plant, null);
        PlantOpen.Invoke(plant, null);
        return go;
    }
}

/// <summary>BossRematch 在各場景要做的事：這一輪往下走、Boss 變強、道士講的故事、村子裡換門的目的地、醒來的位置和僧侶的修行</summary>
public sealed class BossRematchScene : MonoBehaviour
{
    void OnEnable() => BossRematch.ResumeScene(gameObject.scene.name);

    string scene;
    int cycles;
    BossHealth townHealth;
    bool counted;
    MerchantNPC monk;
    MonkLetter letter;
    DojoElderEscape escape;
    DojoMasterBoss dojoBoss;
    bool escapeHinted;
    float escapeDoneAt = -1f;

    static readonly Color BannerColor = new Color(1f, 0.55f, 0.4f);
    string DojoStoryFlag => "dojo.story." + cycles;

    public void Setup(string sceneName)
    {
        scene = sceneName;
        cycles = BossRematch.Cycles;
        // 在 sceneLoaded 裡（Boss、開場動畫的 Start 之前）調好生命、換好台詞
        if (scene == BossRematch.DojoScene) SetupDojo();
        else if (scene == InkboundTownJourney.Scene) ScaleTownElder();
        else if (scene == BossRematch.IslandScene) gameObject.AddComponent<IslandCycle>().Setup(cycles);
    }

    // ---------------------------------------------------------------- 道場

    void SetupDojo()
    {
        dojoBoss = FindAnyObjectByType<DojoMasterBoss>();
        escape = FindAnyObjectByType<DojoElderEscape>();
        if (dojoBoss == null) return;
        PlayerHealth.IncomingDamageScale = BossRematch.DamageScale(cycles);
        dojoBoss.OnFightStarted += DojoFightStarted;
        if (cycles > 0)
        {
            dojoBoss.maxHealth *= BossRematch.HealthScale(cycles);
            var hp = dojoBoss.GetComponent<BossHealth>();
            if (hp != null) { hp.maxHealth = dojoBoss.maxHealth; hp.ResetHealth(); }
            Announce(BossCycleStory.Elder, cycles);
        }

        // 開場動畫的對話：第 1 輪是第一次見面，第 2 輪起換成道士講黑龍的往事
        var says = BossCycleStory.Dojo(cycles, StoryProgress.Has(DojoStoryFlag));
        var cut = FindAnyObjectByType<DojoOpeningCutscene>();
        if (cut != null && says != null)
        {
            var lines = new DojoOpeningCutscene.DialogueLine[says.Length];
            for (int i = 0; i < says.Length; i++) lines[i] = new DojoOpeningCutscene.DialogueLine(says[i].player, says[i].text);
            cut.lines = lines;
            cut.placeholderDialogue = false;
            // 第一次見面還不知道他是誰：名字照開場動畫的（老師父）；之後是玄清道人
            if (cycles > 0)
            {
                cut.masterName = BossCycleStory.Elder;
                cut.masterColor = BossCycleStory.ElderColor;
            }
        }
    }

    void DojoFightStarted() => StoryProgress.Set(DojoStoryFlag);

    void Update()
    {
        if (scene != BossRematch.DojoScene || escape == null) return;
        // 打到一半道士逃進畫裡：這一輪往下走（畫捲起來藏好，要去孤島）
        if (escape.Started) BossRematch.ElderFled();
        // 畫等玩家走近才捲起來（InkboundTownEntranceBridge）：捲好了才說「畫捲起來，不見了」
        if (escape.Completed && InkboundTownEntranceBridge.RolledUp && escapeDoneAt < 0f) escapeDoneAt = Time.time;
        if (!escapeHinted && escapeDoneAt >= 0f && Time.time - escapeDoneAt > 0.6f && !StoryDialogue.Active && !GameUI.OverlayOpen
            && !InkboundTownEntranceBridge.AnyRevealed)
        {
            var p = PlayerHealth.Find();
            if (p == null || p.IsDead) return;
            var motor = p.GetComponent<ThirdPersonController>();
            if (motor != null && !motor.inputEnabled) return;
            escapeHinted = true;
            StoryDialogue.Play(BossCycleStory.Monologue(BossCycleStory.AfterEscape, p.transform));
        }
    }

    // ---------------------------------------------------------------- 畫中河鎮

    void ScaleTownElder()
    {
        var encounter = FindAnyObjectByType<InkboundTownEncounter>();
        if (encounter == null || encounter.elder == null) return;
        PlayerHealth.IncomingDamageScale = BossRematch.DamageScale(cycles);
        // 從道場的畫走進來：生命從道場帶過來（已經變強過）；從孤島的符印進來：這裡才變強
        if (cycles <= 0 || InkboundTownJourney.Pending) return;
        encounter.elder.maxHealth *= BossRematch.HealthScale(cycles);
        Announce(BossCycleStory.TownElder, cycles);
    }

    public static void Announce(string boss, int cycles) =>
        VictoryBanner.ShowSmall($"再戰　{boss}", $"第 {cycles + 1} 輪　生命 ×{BossRematch.HealthScale(cycles):0.0#}　傷害 ×{BossRematch.DamageScale(cycles):0.0#}", BannerColor);

    /// <summary>這一戰打傷過老者的武器：過關時各多一次磨練（WeaponMastery）</summary>
    readonly HashSet<WeaponLoadout> usedWeapons = new HashSet<WeaponLoadout>();
    void MarkWeaponUsed(float damage) { if (damage > 0f) usedWeapons.Add(PlayerLoadout.Current); }

    void TownDefeated()
    {
        if (counted) return;
        counted = true;
        foreach (var w in usedWeapons) WeaponMastery.AddClear(w);
        bool cycle = BossRematch.TownElderBeaten();
        // 剛打完第 3 輪：片尾之前，道士決定帶大家去打最後一戰
        if (cycle && BossRematch.Cycles == BossRematch.FinalCycles) CentipedeCredits.BeforeTownCredits = Decision;
    }

    IEnumerator Decision()
    {
        var p = PlayerHealth.Find();
        var encounter = FindAnyObjectByType<InkboundTownEncounter>();
        Transform elder = encounter != null && encounter.elder != null ? encounter.elder.transform : null;
        bool done = false;
        StoryDialogue.Play(BossCycleStory.Lines(BossCycleStory.Decision(), p != null ? p.transform : null, elder, BossCycleStory.TownElder), () => done = true, autoplay:true);
        while (!done) yield return null;
    }

    IEnumerator Start()
    {
        if (scene == InkboundTownJourney.Scene)
        {
            // 河鎮的 BossHealth 在 InkboundTownEncounter.Start 才建立
            InkboundTownEncounter encounter = null;
            for (int i = 0; i < 300 && (encounter == null || encounter.Health == null); i++)
            {
                encounter = FindAnyObjectByType<InkboundTownEncounter>();
                yield return null;
            }
            if (encounter != null && encounter.Health != null)
            {
                townHealth = encounter.Health;
                townHealth.OnDamaged += MarkWeaponUsed;   // 要在 OnDied 之前記
                townHealth.OnDied += TownDefeated;
                if (townHealth.IsDead) TownDefeated();
            }
        }
        else if (scene == VillageReturn.VillageScene)
        {
            yield return null;   // 等村民的 Start（ShrineTrial 之類先設好自己的對話）
            SetupVillage();
        }
    }

    // ---------------------------------------------------------------- 村子

    void SetupVillage()
    {
        // 打完過一輪：海上有一條黑龍在盤旋（沒有匯入模型就沒有）
        // （在海邊打倒黑龍之後就沒有了）
        if (BossRematch.BothDown && !FinalGathering.Won) VillageBlackDragon.Spawn();
        // 每打倒一次道士，天就更暗一層（打倒黑龍之後亮回來）
        VillageGloom.Apply();

        // 一輪打到一半、而且這一輪到過孤島（摸過檢查點、或坐船回來）：後院的門直接通往孤島的檢查點
        // （IslandCycle 看上一個場景是村子，就把玩家放到檢查點）。還沒到過島上（例如在山路上倒下）就照常去道場
        if (BossRematch.Step >= 1 && StoryProgress.Has(BossRematch.IslandCheckpointFlag))
        {
            var gate = FindAnyObjectByType<DojoGate>();
            if (gate != null)
            {
                gate.sceneName = BossRematch.IslandScene;
                gate.destinationTitle = "霧海孤島";
                VillageProgress.GateUnlocked = true;
                if (!gate.IsUnlocked) gate.Unlock(true);
            }
        }

        // 打完一輪回到村子：暫居地桌上有僧侶的信，邀去習武場修行（讀過就不再放）
        letter = MonkLetter.Place();

        if (BossRematch.WakeAtResidence) StartCoroutine(WakeAtResidence());
        else if (BossRematch.ArriveAtPier) StartCoroutine(ArriveAtPier());

        foreach (var npc in FindObjectsByType<MerchantNPC>(FindObjectsInactive.Include))
            if (npc.speakerName == "僧侶") { monk = npc; break; }
        if (monk != null)
        {
            var original = monk.choiceProvider;
            monk.choiceProvider = () => original?.Invoke() ?? LessonChoice();
        }

        // 村民的閒聊 / 分享道人往事（接在修行的選項後面）、最後一戰前的海邊集合
        VillageChatter.Install();
        ScholarTale.Install();
        FinalGathering.Install();
    }

    /// <summary>打倒畫中的道士、片尾之後回到村子：在暫居地醒來，自言自語一兩句</summary>
    IEnumerator WakeAtResidence()
    {
        bool autoWake = CentipedeCredits.Returning;
        while (CentipedeCredits.Returning) yield return null;
        bool cycle = BossRematch.WakeCycleCounted;
        BossRematch.WakeAtResidence = BossRematch.WakeCycleCounted = false;
        var p = PlayerHealth.Find();
        var home = FindFirstObjectByType<Residence>();
        if (p != null && home != null && home.wakePoint != null) Residence.MovePlayer(p, home.wakePoint);
        while (GameManager.Instance != null && GameManager.Instance.IsLoading) yield return null;
        yield return new WaitForSeconds(0.8f);
        while (StoryDialogue.Active) yield return null;
        p = PlayerHealth.Find();
        if (p != null)
        {
            var lines = new List<string>(BossCycleStory.Wake(BossRematch.Cycles, cycle));
            if (letter != null) lines.AddRange(MonkLetter.Noticed);
            StoryDialogue.Play(BossCycleStory.Monologue(lines.ToArray(), p.transform), autoplay:autoWake);
        }
    }

    /// <summary>
    /// 從孤島坐船回來：直接站在棧橋靠岸的那一頭（沙灘上），面向村子。
    /// 以前放在棧橋末端的擋牆（Pier_End，看不見的高牆，中心在半空）上方 3 m 往下找地面，射線碰不到橋面就停在半空，人從空中掉下來
    /// </summary>
    IEnumerator ArriveAtPier()
    {
        BossRematch.ArriveAtPier = false;
        var p = PlayerHealth.Find();
        if (p == null || !PierShore(out Vector3 at)) yield break;
        var marker = new GameObject("PierArrival").transform;
        marker.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.forward));
        Residence.MovePlayer(p, marker);
        while (GameManager.Instance != null && GameManager.Instance.IsLoading) yield return null;
        // 載入完套用帶過來的狀態時可能又把人放回別的地方：不在岸邊就再放一次
        p = PlayerHealth.Find();
        if (p != null && (p.transform.position - at).sqrMagnitude > 1f) Residence.MovePlayer(p, marker);
        Destroy(marker.gameObject);
        yield return new WaitForSeconds(0.6f);
        p = PlayerHealth.Find();
        if (p != null && !StoryDialogue.Active)
            StoryDialogue.Play(BossCycleStory.Monologue(new[] { "回到漁村了。", "整頓好了，就從村長家後院的門回孤島吧。" }, p.transform));
    }

    /// <summary>棧橋靠岸那一頭再往岸上（北邊）2.5 m 的地面，回傳角色的位置（角色原點在膠囊中心：地面往上 1.05 m）</summary>
    static bool PierShore(out Vector3 at)
    {
        at = Vector3.zero;
        var pier = GameObject.Find("Pier");   // 棧橋的根物件：放在靠岸那一頭、橋面的高度，往南（-z）伸進海裡
        if (pier == null) return false;
        Vector3 p = pier.transform.position + Vector3.forward * 2.5f;
        // 往下找地面：只算朝上的面，選最接近橋面高度的那一個（擋牆的頂、海底都不算）
        float best = float.MaxValue, y = p.y;
        foreach (var h in Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.normal.y < 0.5f || h.collider.GetComponentInParent<PlayerHealth>() != null) continue;
            float d = Mathf.Abs(h.point.y - p.y);
            if (d < best) { best = d; y = h.point.y; }
        }
        at = new Vector3(p.x, y + 1.05f, p.z);
        return true;
    }

    DialogueChoice LessonChoice()
    {
        int left = BossRematch.LessonsAvailable;
        if (left <= 0 || !BossRematch.CanLearn()) return null;   // 沒有修行次數，或能學的都學完了
        return new DialogueChoice
        {
            question = $"要跟僧侶修行嗎？（還可以修行 {left} 次）",
            options = new[] { "修行", "下次再說" },
            onPick = i =>
            {
                if (i != 0) return new[] { "也好。心裡準備好了，再來找貧僧。" };
                StartCoroutine(LessonAfterTalk());
                return new[] { "隨貧僧到祠堂來。靜坐、對樁、讀經——心、手、眼都要練。" };
            },
        };
    }

    /// <summary>修行：帶進祠堂演一段靜坐、對樁、讀經（MonkLessonCutscene），最後選一項能力</summary>
    IEnumerator LessonAfterTalk()
    {
        while (monk != null && monk.InConversation) yield return null;
        yield return null;
        bool done = false, chose = false;
        MonkLessonCutscene.Play(ok => { chose = ok; done = true; });
        while (!done) yield return null;
        if (!chose) yield break;
        StoryProgress.Current.lessonsLearned++;
    }

    void OnDestroy()
    {
        if (dojoBoss != null) dojoBoss.OnFightStarted -= DojoFightStarted;
        if (townHealth != null) { townHealth.OnDied -= TownDefeated; townHealth.OnDamaged -= MarkWeaponUsed; }
    }
}
