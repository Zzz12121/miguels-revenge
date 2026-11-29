using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 兩個 Boss（遊墨行者＝玄清道人：道場 → 畫中河鎮；百足駭骨：霧海孤島）打倒之後的村莊與再戰（自動執行，不用改場景）：
///   - 記下各打倒幾次（StoryProgress.elderWins / centipedeWins，跟著存檔）
///   - 只打倒其中一個回到村子：跟村長、女鐵匠、藥師、僧侶說話，他們會提醒還有事要做（每次回村每人講一次）
///   - 打倒道士之後，村長家後院的門直接通往霧海孤島（DojoGate 換目的地）
///   - 兩個都打倒過：大家說「好像一切都結束了，卻還是很不安」；後院的門照舊通往道場（道場的山路也通往孤島），可以一直再戰，
///     每多打倒一次，那個 Boss 下次生命 +30%、打到玩家的傷害 +15%（PlayerHealth.IncomingDamageScale，只在 Boss 的場景）
///   - 兩個都打倒過之後可以找僧侶修行：沙漠能力植物的同一套選項（UpgradePlant 的選單），
///     每打倒一次 Boss 多一次修行（兩個第一次打倒 = 2 次）
/// </summary>
public static class BossRematch
{
    public const string DojoScene = "DojoArena_ArchitecturePreview", IslandScene = "ForestIsland";
    public const float HealthPerWin = 0.3f, DamagePerWin = 0.15f;

    public static int ElderWins => StoryProgress.Current.elderWins;
    /// <summary>舊存檔只有 centipedeDefeated：當成打倒過一次</summary>
    public static int CentipedeWins => Mathf.Max(StoryProgress.Current.centipedeWins, StoryProgress.Current.centipedeDefeated ? 1 : 0);
    public static bool ElderDown => ElderWins > 0;
    public static bool CentipedeDown => CentipedeWins > 0;
    public static bool BothDown => ElderDown && CentipedeDown;
    public static int LessonsAvailable => BothDown ? Mathf.Max(0, ElderWins + CentipedeWins - StoryProgress.Current.lessonsLearned) : 0;
    public static float HealthScale(int wins) => 1f + HealthPerWin * wins;
    public static float DamageScale(int wins) => 1f + DamagePerWin * wins;

    static bool hooked;
    static readonly HashSet<string> spoken = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        hooked = false;
        spoken.Clear();
        PlayerHealth.IncomingDamageScale = 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) OnScene(s); };
        }
        OnScene(SceneManager.GetActiveScene());
    }

    static void OnScene(Scene s)
    {
        PlayerHealth.IncomingDamageScale = 1f;
        if (s.name == VillageReturn.VillageScene) spoken.Clear();
        if (s.name != VillageReturn.VillageScene && s.name != DojoScene && s.name != IslandScene && s.name != InkboundTownJourney.Scene) return;
        var go = new GameObject("BossRematch");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<BossRematchScene>().Setup(s.name);
    }

    // ---------------------------------------------------------------- 村民的台詞

    static readonly string[] ReminderNpcs = { "村長", "女鐵匠", "藥師", "僧侶" };

    /// <summary>VillageReturn.ComfortFor 沒有要安慰的時候問這裡：null = 照平常的台詞</summary>
    public static string[] VillageLines(MerchantNPC npc)
    {
        if (npc == null || SceneManager.GetActiveScene().name != VillageReturn.VillageScene) return null;
        int state = BothDown ? 3 : ElderDown ? 1 : CentipedeDown ? 2 : 0;
        if (state == 0) return null;
        string name = npc.speakerName;
        string key = state + ":" + name;
        if (spoken.Contains(key)) return null;
        var lines = state == 3 ? Uneasy(name) : System.Array.IndexOf(ReminderNpcs, name) >= 0 ? Reminder(state, name) : null;
        if (lines == null) return null;
        spoken.Add(key);
        return lines;
    }

    /// <summary>只打倒一個：1 = 道士倒了、百足還在；2 = 百足倒了、道士還在</summary>
    static string[] Reminder(int state, string name)
    {
        bool islandLeft = state == 1;
        switch (name)
        {
            case "村長":
                return islandLeft
                    ? new[] { "你從畫裡回來了……道人的事，總算有個交代。", "可是霧海孤島那頭的百足還沒除掉。後院那扇門，現在直接通往孤島了——去吧。" }
                    : new[] { "百足除掉了？了不起……", "可是那個躲起來的道人，事情還沒了結。從後院的門去道場吧，他的下落就在那裡。" };
            case "女鐵匠":
                return islandLeft
                    ? new[] { "聽說霧海孤島還有一隻百足駭骨，殼硬得跟鐵一樣。", "傢伙要是不合手，出發前來換一把。" }
                    : new[] { "百足的殼再硬也被你砍開了。", "可畫裡那個老頭還在，別鬆懈。刀要是鈍了，拿來給我磨。" };
            case "藥師":
                return islandLeft
                    ? new[] { "霧海孤島那頭還有一場硬仗……藥帶夠了嗎？", "別逞強，打不過就回來，我幫你配藥。" }
                    : new[] { "傷養好了就去吧，那位道人還在等你。", "藥帶夠了嗎？沒有的話拿草藥來換。" };
            default: // 僧侶
                return islandLeft
                    ? new[] { "阿彌陀佛。道人的心結雖然解開了，霧海孤島的百足還在作亂。", "施主，路還沒走完。" }
                    : new[] { "阿彌陀佛。百足已除，可道人還沒找到。", "施主，去道場吧，答案在那裡。" };
        }
    }

    /// <summary>兩個都打倒過：好像都結束了，卻還是不安</summary>
    static string[] Uneasy(string name)
    {
        switch (name)
        {
            case "村長":
                return new[]
                {
                    "百足除了，道人的真相也水落石出……按理說，一切都結束了。",
                    "可是我這幾晚總睡不安穩，總覺得海的那一頭，還有什麼東西在看著這個村子。",
                    "你要是還想試試身手，道場和孤島都還開著——後院的門通往道場，道場的山路通往孤島。只是……那些東西好像一次比一次凶了。",
                };
            case "女鐵匠":
                return new[] { "都解決了吧？……可我打鐵的時候，爐火總是莫名其妙地往一邊倒。", "說不上來，就是覺得不安。刀磨好了，隨時來拿。" };
            case "藥師":
                return new[] { "村裡的人都說沒事了。", "可是草藥最近枯得特別快……我心裡總是七上八下的。" };
            case "僧侶":
                return new[]
                {
                    "表面上風平浪靜，可是誦經的時候，總覺得有什麼在看著這座山。",
                    "施主，心裡若不踏實，就來修行吧——貧僧可以教你一些東西。打倒一次那些妖物，就能多修行一次。",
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

    /// <summary>還有東西可以學：還沒選路線（基礎三選一），或這條路線的進階能力還沒拿完</summary>
    public static bool CanLearn()
    {
        var hp = PlayerHealth.Find();
        var perks = hp != null ? PlayerPerks.For(hp.gameObject) : null;
        if (perks == null) return false;
        return perks.UpgradePath == PlayerPerks.Path.None || perks.RollOptions(perks.UpgradePath, 6).Length > 0;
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

/// <summary>BossRematch 在各場景要做的事：數打倒幾次、Boss 變強、村子裡換門的目的地和僧侶的修行</summary>
public sealed class BossRematchScene : MonoBehaviour
{
    string scene;
    int startElder, startCentipede;
    BossHealth townHealth;
    SkeletonCentipedeBossAI centipede;
    bool counted;
    MerchantNPC monk;

    static readonly Color BannerColor = new Color(1f, 0.55f, 0.4f);

    public void Setup(string sceneName)
    {
        scene = sceneName;
        startElder = BossRematch.ElderWins;
        startCentipede = BossRematch.CentipedeWins;
        // 在 sceneLoaded 裡（Boss 的 Start 之前）調好生命
        if (scene == BossRematch.DojoScene) ScaleDojoElder();
        else if (scene == InkboundTownJourney.Scene) ScaleTownElder();
        else if (scene == BossRematch.IslandScene) ScaleCentipede();
    }

    void ScaleDojoElder()
    {
        var boss = FindAnyObjectByType<DojoMasterBoss>();
        if (boss == null) return;
        PlayerHealth.IncomingDamageScale = BossRematch.DamageScale(startElder);
        if (startElder <= 0) return;
        boss.maxHealth *= BossRematch.HealthScale(startElder);
        var hp = boss.GetComponent<BossHealth>();
        if (hp != null) { hp.maxHealth = boss.maxHealth; hp.ResetHealth(); }
        Announce("玄清道人", startElder);
    }

    void ScaleTownElder()
    {
        var encounter = FindAnyObjectByType<InkboundTownEncounter>();
        if (encounter == null || encounter.elder == null) return;
        PlayerHealth.IncomingDamageScale = BossRematch.DamageScale(startElder);
        // 從道場的畫走進來：生命從道場帶過來（已經變強過）；從孤島的符陣掉進來：這裡才變強
        if (startElder <= 0 || InkboundTownJourney.Pending) return;
        encounter.elder.maxHealth *= BossRematch.HealthScale(startElder);
        Announce("遊墨行者", startElder);
    }

    void ScaleCentipede()
    {
        foreach (var b in FindObjectsByType<SkeletonCentipedeBossAI>(FindObjectsInactive.Include))
        {
            if (b.IsClone) continue;
            centipede = b;
            centipede.OnDefeated += CentipedeDefeated;
            PlayerHealth.IncomingDamageScale = BossRematch.DamageScale(startCentipede);
            if (startCentipede > 0)
            {
                var hp = b.GetComponent<BossHealth>();
                if (hp != null) { hp.maxHealth *= BossRematch.HealthScale(startCentipede); hp.ResetHealth(); }
                Announce("百足駭骨", startCentipede);
            }
            break;
        }
    }

    static void Announce(string boss, int wins) =>
        VictoryBanner.ShowSmall($"再戰　{boss}", $"第 {wins + 1} 次交手　生命 ×{BossRematch.HealthScale(wins):0.0#}　傷害 ×{BossRematch.DamageScale(wins):0.0#}", BannerColor);

    void CentipedeDefeated()
    {
        if (counted) return;
        counted = true;
        StoryProgress.Current.centipedeWins = startCentipede + 1;
    }

    void TownDefeated()
    {
        if (counted) return;
        counted = true;
        StoryProgress.Current.elderWins = startElder + 1;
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
        // 打倒道士、百足還在：後院的門直接通往霧海孤島
        if (BossRematch.ElderDown && !BossRematch.CentipedeDown)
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

        foreach (var npc in FindObjectsByType<MerchantNPC>(FindObjectsInactive.Include))
            if (npc.speakerName == "僧侶") { monk = npc; break; }
        if (monk == null) return;
        var original = monk.choiceProvider;
        monk.choiceProvider = () => original?.Invoke() ?? LessonChoice();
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
                return new[] { "閉上眼，靜下心……選一條路吧。" };
            },
        };
    }

    IEnumerator LessonAfterTalk()
    {
        while (monk != null && monk.InConversation) yield return null;
        yield return null;
        var lesson = BossRematch.OpenLesson();
        if (lesson == null) yield break;
        while (lesson != null) yield return null;   // 選完 UpgradePlant 會把自己刪掉
        StoryProgress.Current.lessonsLearned++;
        AutoSave.Request("跟僧侶修行");
    }

    void OnDestroy()
    {
        if (centipede != null) centipede.OnDefeated -= CentipedeDefeated;
        if (townHealth != null) townHealth.OnDied -= TownDefeated;
    }
}
