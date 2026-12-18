using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 日式村莊的主線：祠堂 → 習武場 → 和僧侶過招 → 古畫與詩 → 村長家後院通往道場的門。
/// 1. 跟祠堂裡的師父對話，選擇進入習武場，後門就會打開
/// 2. 打過所有木樁人偶（打一下就會變成木頭人推人）、用拉索盪過深溝碰到所有木條（習武場裡不會被打倒，掉進溝裡回起點）
/// 3. 習武場完成後，僧侶從祠堂後門走進習武場；跟他對話開始過招（MonkSparring），來回 5 回合
/// 4. 看完祠堂地上的四幅古畫和一首詩（順序不限，也可以先看；混在裡面的村民的書不算）
/// 5. 全部完成後跟僧侶對話，選擇開門，村長家後院的門就會變成傳送門
/// 進度記在存檔的旗標裡（StoryProgress）：習武場打開過就一直開著（之後每次進村子後門都是開的）、
/// 打過的木樁人偶、盪完的深溝、和僧侶過完招、看過的古畫和詩都算數，跟祠堂的師父、村長講過的開場白也不會重講。
/// 「大門已經解鎖」照舊跨場景記住（VillageProgress），從道場被抬回村子時大門直接是開的。
/// 打過的木樁人偶可以請師父重新啟動（變回木樁，打一下又會活過來）；進度不會因此倒退。
/// </summary>
public class ShrineTrial : MonoBehaviour
{
    [Header("人物")]
    public MerchantNPC master;
    public MerchantNPC monk;
    [Tooltip("村長：第一次對話講村子的往事和玩家能做的事，之後依進度提示下一步")]
    public MerchantNPC elder;
    [Tooltip("僧侶的過招（習武場完成後出現）")]
    public MonkSparring monkSpar;

    [Header("機關")]
    public SlidingDoor backDoor;
    [Tooltip("村長家後院通往道場的大門（僧侶開鎖之後要玩家自己推開）")]
    public DojoGate finalGate;
    public TrainingDummy[] dummies;
    public TetherTrainingBeam[] beams;
    public TetherCourse course;
    [Tooltip("要看完的古畫和詩")]
    public SteleInscription[] readings;

    [Tooltip("習武場的範圍（x, z）：玩家在裡面時血量最低留 1，不會被木樁人偶打倒")]
    public Rect yardArea;

    public bool Accepted { get; private set; }
    public bool PortalOpened { get; private set; }

    // 存檔的旗標
    public const string YardFlag = "shrine.yardOpen", CourseFlag = "shrine.course", SparFlag = "shrine.sparDone", SparToldFlag = "shrine.sparTold";
    static string DummyFlag(int i) => "shrine.dummy." + i;
    static string ReadFlag(int i) => "shrine.read." + i;
    string MasterMetFlag => "talk.met." + master.speakerName;
    string ElderMetFlag => "talk.met." + (elder != null ? elder.speakerName : "村長");

    public int DummiesCleared { get { int n = 0; for (int i = 0; i < dummies.Length; i++) if (dummies[i].Cleared || (dummyDone != null && dummyDone[i])) n++; return n; } }
    /// <summary>深溝要一口氣盪完（掉下去燈籠全熄）：盪完過一次就全部算數</summary>
    public int BeamsTouched { get { if (courseDone) return beams.Length; int n = 0; foreach (var b in beams) if (b.Touched) n++; return n; } }
    public int ReadingsDone { get { int n = 0; for (int i = 0; i < readings.Length; i++) if (readings[i].HasRead || (readDone != null && readDone[i])) n++; return n; } }

    public bool TrainingDone => DummiesCleared >= dummies.Length && BeamsTouched >= beams.Length;
    public bool SparDone => monkSpar == null || monkSpar.Done || sparDone;
    public int SparRounds => monkSpar == null ? 0 : sparDone ? monkSpar.roundsRequired : monkSpar.Rounds;
    public int SparTotal => monkSpar != null ? monkSpar.roundsRequired : 0;
    public bool ReadingDone => ReadingsDone >= readings.Length;
    public bool AllDone => TrainingDone && SparDone && ReadingDone;

    PlayerHealth player;
    bool metMaster, metElder, elderJustTold, protectionOn, announcedTraining, announcedReading, announcedSpar, announcedAll, sparPending;
    // 存檔裡記著的進度（Start 讀進來，之後每完成一項就記一次）
    bool[] dummyDone, readDone;
    bool courseDone, sparDone, restored;
    GUIStyle titleStyle, lineStyle, hintStyle;

    void Start()
    {
        player = PlayerHealth.Find();
        master.linesProvider = MasterLines;
        master.choiceProvider = MasterChoice;
        monk.linesProvider = MonkLines;
        monk.choiceProvider = MonkChoice;
        if (elder != null)
        {
            elder.linesProvider = ElderLines;
            elder.choiceProvider = ElderChoice;
        }
        if (course != null) course.markersAllowed = () => Accepted;

        dummyDone = new bool[dummies.Length];
        readDone = new bool[readings.Length];
        for (int i = 0; i < dummies.Length; i++) dummyDone[i] = StoryProgress.Has(DummyFlag(i));
        for (int i = 0; i < readings.Length; i++) readDone[i] = StoryProgress.Has(ReadFlag(i));
        courseDone = StoryProgress.Has(CourseFlag);
        sparDone = StoryProgress.Has(SparFlag);
        metMaster = StoryProgress.Has(MasterMetFlag);
        metElder = StoryProgress.Has(ElderMetFlag);

        // 之前已經打開過後院的大門（例如在道場倒下、被抬回村子）：不用重新試煉，門直接是解鎖的
        if (VillageProgress.GateUnlocked && finalGate != null)
        {
            Accepted = PortalOpened = gateWasOpen = true;
            metMaster = metElder = true;
            finalGate.Unlock(true);
        }
        // 習武場打開過一次就一直開著：後門直接是開的（以前大門解鎖時 Accepted 設了、後門卻沒開，進不去）
        if (Accepted || StoryProgress.Has(YardFlag))
        {
            Accepted = true;
            StoryProgress.Set(YardFlag);
            if (backDoor != null) backDoor.OpenInstant();
        }

        // 隱形牆放在 Ignore Raycast 層。鏡頭退到圍牆外時，拉索的瞄準線不能先打到牆，否則會鎖到空氣
        var tether = player != null ? player.GetComponent<EnergyTetherSkill>() : null;
        if (tether != null) tether.aimMask &= ~(1 << 2);
    }

    void OnDisable()
    {
        if (player != null) player.SetPracticeProtection(this, false);
    }

    /// <summary>
    /// 第一幀（所有 Start 都跑完了）：存檔裡打過的木樁人偶直接是過關的樣子（鞠躬、頭綁紅布），
    /// 已經完成的階段不再播完成的音效；習武場練完、還沒過招的話僧侶直接在習武場裡等
    /// </summary>
    void RestoreProgress()
    {
        for (int i = 0; i < dummies.Length; i++)
            if (dummyDone[i] && dummies[i] != null) dummies[i].RestoreCleared();
        announcedTraining = TrainingDone;
        announcedSpar = SparDone && monkSpar != null;
        announcedReading = ReadingDone;
        announcedAll = AllDone;
        if (TrainingDone && !SparDone && monkSpar != null) monkSpar.Appear();
    }

    /// <summary>完成的項目記進存檔（每項只記一次）</summary>
    void RecordProgress()
    {
        for (int i = 0; i < dummies.Length; i++)
            if (!dummyDone[i] && dummies[i] != null && dummies[i].Cleared) { dummyDone[i] = true; StoryProgress.Set(DummyFlag(i)); }
        for (int i = 0; i < readings.Length; i++)
            if (!readDone[i] && readings[i] != null && readings[i].HasRead) { readDone[i] = true; StoryProgress.Set(ReadFlag(i)); }
        if (!courseDone && beams.Length > 0)
        {
            bool all = true;
            foreach (var b in beams) if (b == null || !b.Touched) { all = false; break; }
            if (all) { courseDone = true; StoryProgress.Set(CourseFlag); }
        }
        if (!sparDone && monkSpar != null && monkSpar.Done) { sparDone = true; StoryProgress.Set(SparFlag); }
    }

    void Update()
    {
        if (!restored) { restored = true; RestoreProgress(); }
        RecordProgress();
        if (player == null) return;

        // 習武場裡不會被打倒（離開就恢復）
        var p = player.transform.position;
        bool inside = yardArea.Contains(new Vector2(p.x, p.z));
        if (inside != protectionOn)
        {
            protectionOn = inside;
            player.SetPracticeProtection(this, inside);
        }

        if (TrainingDone && !announcedTraining)
        {
            announcedTraining = true;
            if (monkSpar != null) monkSpar.Appear(); // 僧侶從祠堂後門走進習武場
            Announce();
        }
        // 對話選了「過招」：等對話框關掉再開始
        if (sparPending && !monk.InConversation)
        {
            sparPending = false;
            monkSpar.BeginSpar();
        }
        if (monkSpar != null && monkSpar.Done && !announcedSpar)
        {
            announcedSpar = true;
            Announce();
        }
        if (ReadingDone && !announcedReading)
        {
            announcedReading = true;
            Announce();
        }
        if (AllDone && !announcedAll)
        {
            announcedAll = true;
            Announce();
        }
    }

    /// <summary>完成一個階段：只播音效（不在畫面中間跳大字），進度看左邊的面板</summary>
    void Announce()
    {
        GameAudio.Play("SFX/RPG/metalLatch", Vector3.zero, 0.8f, 0.8f, 0f, 0f);
    }

    /// <summary>還差什麼（對話裡用）</summary>
    string Remaining()
    {
        var parts = new List<string>();
        if (DummiesCleared < dummies.Length) parts.Add($"木樁人偶還差 {dummies.Length - DummiesCleared} 個");
        if (BeamsTouched < beams.Length) parts.Add($"懸空木條還差 {beams.Length - BeamsTouched} 根");
        if (!SparDone) parts.Add("還沒跟僧侶過招");
        if (!ReadingDone) parts.Add($"古畫和詩還有 {readings.Length - ReadingsDone} 份沒看");
        return string.Join("、", parts);
    }

    // ---------------- 村長 ----------------

    /// <summary>村子的往事（玄清道人的故事）</summary>
    static readonly string[] ElderStory =
    {
        "四十年前，村子外海住著一條海龍。每到秋天就掀起大浪，出海的船一艘接一艘沉下去，沒有人敢再出港。",
        "那年來了一位雲遊的道人，叫做玄清。他一個人站上浪頭，跟海龍鬥了一整夜，一劍把牠逼回了深海。", "@一個人鬥了一整夜……好厲害的人。",
        "村人擺酒謝他，他喝得大醉，笑說這裡的魚好吃、酒也好喝，乾脆在此終老。從那以後，村子過了好多年太平日子。",
        "直到有一夜，後山的地裂開了，一條百足巨蟲破土而出。道人跟牠鬥到天快亮，終究……還是倒下了。",
        "更怪的是，天還沒亮，一群穿黑衣的人趁亂闖進村子，抬走了道人的遺體，往東邊去了。從此再也沒有人見過他們。", "@黑衣人……他們是什麼人？",
        "我們在山上蓋了祠堂供奉道人。他留下的四幅畫和一首詩，就收在祠堂裡；想知道得更清楚，就上去看看吧。",
    };

    /// <summary>玩家在村裡能做的事</summary>
    string[] ElderTodo() => new[]
    {
        "你在村裡能做的事不少：後山竹林石階兩旁長著草藥，靠近就能採，拿去給藥師煎成藥水。他的藥鋪在主街東邊第一排，門口擺著藥缽。",
        "沿著主街往北，穿過鳥居、爬上石階，就是山上的祠堂。守祠的師父會帶你進後山的習武場——用拉索盪過深溝，跟會動的木樁人偶過招。",
        "石階上那位僧侶，身手可不簡單。等你把習武場走完，他自然會來試試你。",
        "還有我這宅院後面那扇老門，從我爺爺那一代就鎖著了，鑰匙在僧侶身上。聽說門的另一邊……就是那群黑衣人的道場。", "@我會去看看的。",
    };

    string[] ElderLines()
    {
        if (!metElder)
        {
            metElder = true;
            StoryProgress.Set(ElderMetFlag);
            elderJustTold = true; // 這次對話已經講完整段往事，結尾不用再問要不要重聽
            var lines = new List<string> { "歡迎來到寒舍，我是這座漁村的村長。看你的樣子，是從海的那邊來的吧？先坐，聽我這老頭子說說村子的往事。" };
            lines.AddRange(ElderStory);
            lines.AddRange(ElderTodo());
            lines.Add("想再聽一次往事，隨時來找我。");
            return lines.ToArray();
        }
        // 之後：依進度告訴玩家下一步
        if (PortalOpened)
            return new[] { "後院的門鎖已經開了。門很重，用力推開它。", "……替我們把道人帶回家吧。", "@我答應你。" };
        if (AllDone)
            return new[] { "畫看完了、僧侶也認可你了？那就去習武場找他，請他打開我家後院的那扇門。" };
        if (!Accepted)
            return new[]
            {
                "還沒上山的話，就沿著主街往北，穿過鳥居爬上石階，去祠堂找守祠的師父。",
                "路上累了，就採點草藥去找藥師換藥水。",
            };
        if (!TrainingDone)
        {
            var left = new List<string>();
            if (DummiesCleared < dummies.Length) left.Add($"木樁人偶還差 {dummies.Length - DummiesCleared} 個");
            if (BeamsTouched < beams.Length) left.Add($"懸空木條還差 {beams.Length - BeamsTouched} 根");
            return new[] { $"習武場練得怎麼樣了？{string.Join("、", left)}。", "掉進溝裡也別灰心，道人當年也是這樣練過來的。" };
        }
        if (!SparDone)
            return new[] { "僧侶在習武場等你過招。他會輕功，還會點穴，被點中了可是一陣子動不了，小心點。" };
        return new[] { $"祠堂裡道人的畫和詩，還有 {readings.Length - ReadingsDone} 份沒看。看完再去找僧侶吧。" };
    }

    DialogueChoice ElderChoice()
    {
        // MerchantNPC 先拿台詞再拿選項：第一次對話講完往事就不問了
        if (!metElder || elderJustTold) { elderJustTold = false; return null; }
        return new DialogueChoice
        {
            question = "要再聽一次村子的往事嗎？",
            options = new[] { "請村長再說一次", "不用了" },
            onPick = i => i == 0 ? ElderStory : new[] { "好，有事再來找我。" },
        };
    }

    // ---------------- 祠堂的師父 ----------------

    string[] MasterLines()
    {
        if (!Accepted)
        {
            if (metMaster) return new[] { "想好了嗎？後門隨時可以為你打開。" };
            metMaster = true;
            StoryProgress.Set(MasterMetFlag);
            return new[]
            {
                "這座祠堂供奉的是玄清道人。地上散著他留下的四幅古畫和一首詩，混在村民寄放的書裡，你可以撿起來看看。",
                "我身後的門通往後山的習武場，是道人當年親手開闢的：東邊有一道深溝，只能靠拉索抓著懸空的木條盪過去；西邊的木樁人偶，打一下就會活過來跟你過招。", "@會動的木頭人？聽起來很有意思。",
            };
        }
        if (AllDone)
            return new[]
            {
                "木人、橫木、古畫，你都看過了，連僧侶都認可了你。",
                "去找僧侶吧，他就在習武場裡。村長家後院那扇門通往黑衣人的道場，鑰匙在他那裡。",
            };
        if (TrainingDone && !SparDone)
            return new[] { "僧侶在習武場裡等你。他可不像木頭人那樣只會推人，小心點。" };
        if (PortalOpened)
            return new[] { "後院的門已經開了。習武場還是開著，想練就進去練。" };
        return new[] { $"{Remaining()}。別急，慢慢來。" };
    }

    DialogueChoice MasterChoice()
    {
        if (Accepted) return ResetChoice();
        return new DialogueChoice
        {
            question = "要進入習武場嗎？",
            options = new[] { "進入習武場", "先不用" },
            onPick = i =>
            {
                if (i != 0) return new[] { "也好。想好了再來找我。" };
                Accepted = true;
                StoryProgress.Set(YardFlag);
                backDoor.Open();
                return new[]
                {
                    $"後門開了。練拉索：按 {InputBindings.DisplayName(GameAction.Tether)} 瞄準，點左鍵鎖定木條，再把滾輪往上滾，就會丟出鉤爪、把自己拉過去。每拉一次都要花精力，拉得越遠花越多，站在木板上可以喘口氣。掉進溝裡就從起點重來。",
                    "木頭人會用雙手推你，看到它把雙手往後收，就是要推了，趕快舉盾或翻滾。在院子裡你不會被打倒，儘管放手練。",
                };
            },
        };
    }

    /// <summary>習武場開著、有木樁人偶活過來了（打過、或打到一半）：可以請師父重新啟動，變回木樁站回原位</summary>
    DialogueChoice ResetChoice()
    {
        int awake = 0;
        foreach (var d in dummies) if (d != null && d.IsAwake) awake++;
        if (awake == 0) return null;
        return new DialogueChoice
        {
            question = $"要請師父重新啟動木樁人偶嗎？（活過來的有 {awake} 個）",
            options = new[] { "請師父重新啟動木樁人偶", "不用了" },
            onPick = i =>
            {
                if (i != 0) return new[] { "好，想再練的時候跟我說一聲。" };
                foreach (var d in dummies) if (d != null && d.IsAwake) d.ResetDummy();
                GameAudio.Play("SFX/RPG/creak2", master.transform.position, 0.8f, 0.9f, 0.05f, 1f, 30f);
                return new[] { "木人的機關我都重新上好了，它們又變回木樁，站回原來的位置。", "打一下就會再活過來陪你練。已經過的關，不會因此不算。" };
            },
        };
    }

    // ---------------- 石階上的僧侶 ----------------

    string[] MonkLines()
    {
        if (PortalOpened) return new[] { "門鎖已經解開了，就在村長家的後院，推開它就能過去。此去保重，阿彌陀佛。" };
        if (monkSpar != null && monkSpar.Appeared && !monkSpar.Done)
        {
            // 過招的要領只講第一次，之後直接問要不要開始
            if (StoryProgress.Has(SparToldFlag)) return new[] { "準備好了嗎？貧僧隨時奉陪。" };
            StoryProgress.Set(SparToldFlag);
            return new[]
            {
                "木人、橫木都難不倒你。不過木頭人不會還手——讓貧僧親自試試你的身手。", "@請大師手下留情。",
                "看到我抬手就舉盾或翻滾，等我出完招露出空檔再還手。沒有空檔就打過來，我可是會擋的。",
                "還有，小心我的點穴：被點中了，可是會有一陣子動彈不得。",
            };
        }
        if (monkSpar != null && monkSpar.Done && !ReadingDone)
            return new[]
            {
                "好身手。不過光有身手還不夠，你得知道自己要面對的是什麼。", "@我要面對的是什麼？",
                $"祠堂地上的古畫和詩還有 {readings.Length - ReadingsDone} 份沒看，看完再來找我。",
            };
        if (AllDone)
            return new[]
            {
                "身手過了貧僧這關，畫和詩也都看過了。你知道道人最後怎麼了吧。",
                "那群黑衣人把道人的遺骨帶進了他們的道場。村長家後院有一扇老門通往那裡，鑰匙一直在我身上。", "@那就請大師把門打開吧。",
            };
        if (!Accepted && ReadingsDone == 0)
            return new[]
            {
                "石階一共九十多階，每走一階，心就靜一分。",
                "山頂的祠堂供奉著玄清道人，裡面的師父會告訴你該做什麼。",
            };
        return new[] { $"村長家後院那扇門由我看管，不過現在還不能為你打開：{Remaining()}。" };
    }

    DialogueChoice MonkChoice()
    {
        if (monkSpar != null && monkSpar.Appeared && !monkSpar.Done && !monkSpar.Fighting)
            return new DialogueChoice
            {
                question = "要跟僧侶過招嗎？",
                options = new[] { "請大師指教", "再等等" },
                onPick = i =>
                {
                    if (i != 0) return new[] { "不急，準備好了再來。" };
                    sparPending = true;
                    return new[] { $"好，來回 {monkSpar.roundsRequired} 招。出招吧！" };
                },
            };
        if (!AllDone || PortalOpened) return null;
        return new DialogueChoice
        {
            question = "要打開村長家後院通往道場的門嗎？",
            options = new[] { "請大師開門", "再等等" },
            onPick = i =>
            {
                if (i != 0) return new[] { "準備好了再來，貧僧就在這裡等你。" };
                PortalOpened = true;
                finalGate.Unlock();
                return new[] { "門鎖已經解開了，就在村長家的後院。門很重，用力推開它，去把道人的遺骨帶回來吧。阿彌陀佛。" };
            },
        };
    }

    // ---------------- 進度 ----------------

    /// <summary>借用左上這一格的任務（標題、每項一行、最下面一行提示）</summary>
    public sealed class Quest
    {
        public string title, hint;
        public string[] lines;
        public bool[] done;
        public float Height => 25f + (lines?.Length ?? 0) * 17f + (string.IsNullOrEmpty(hint) ? 4f : 34f);
    }

    /// <summary>有更要緊的任務（最後一戰「出海之前」）時回傳它：這一格改畫那個任務，祠堂的試煉先不畫</summary>
    public static System.Func<Quest> Override;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOverride() => Override = null;

    /// <summary>
    /// 祠堂的試煉已經過去了，左上不再顯示：後院的大門之前就打開過（進村子時已經是開的），
    /// 或故事已經往後走（去過道場、搭船回來、海邊一戰、打贏黑龍之後）
    /// </summary>
    bool Retired => gateWasOpen || FinalGathering.Running || FinalGathering.Won || BossRematch.BothDown || BossRematch.Step > 0;
    bool gateWasOpen;

    /// <summary>左上這一格現在畫多高（沒在畫 = 0）：跑腿的任務框排在它下面</summary>
    public float SlotHeight
    {
        get
        {
            var q = Override?.Invoke();
            if (q != null) return q.Height;
            if (Retired) return 0f;
            return Accepted || ReadingsDone > 0 ? (PortalOpened ? 50f : 132f) : 0f;
        }
    }

    void OnGUI()
    {
        if (GameUI.OverlayOpen) return;
        var quest = Override?.Invoke();
        if (quest == null && (Retired || (!Accepted && ReadingsDone == 0))) return;

        // GUI 的文字顏色是全域的：別的腳本改了沒改回來（文字整個變黑）也不受影響，畫完再還原
        Color prevContent = GUI.contentColor, prevBackground = GUI.backgroundColor;
        GUI.contentColor = Color.white;
        GUI.backgroundColor = Color.white;
        using (GameUI.Hud())   // 跟血條一起照螢幕大小放大
        {
            if (quest != null) DrawQuest(quest);
            else DrawProgress();
        }
        GUI.contentColor = prevContent;
        GUI.backgroundColor = prevBackground;
        GUI.color = Color.white;
    }

    void DrawQuest(Quest q)
    {
        titleStyle ??= new GUIStyle(GameUI.Body) { fontStyle = FontStyle.Bold, fontSize = 14 };
        lineStyle ??= new GUIStyle(GameUI.Small) { fontSize = 13 };
        hintStyle ??= new GUIStyle(GameUI.Small) { fontSize = 12, wordWrap = true };
        titleStyle.normal.textColor = lineStyle.normal.textColor = hintStyle.normal.textColor = Color.white;

        var box = new Rect(16f, 150f, 230f, q.Height);
        using var paper = GameUI.PaperPanel(box);
        GUI.color = GameUI.Accent;
        GameUI.HudLabel(new Rect(box.x + 10f, box.y + 4f, box.width - 20f, 20f), q.title, titleStyle);
        float y = box.y + 25f;
        for (int i = 0; q.lines != null && i < q.lines.Length; i++)
        {
            bool done = q.done != null && i < q.done.Length && q.done[i];
            GUI.color = done ? GameUI.Accent : GameUI.TextColor;
            GameUI.HudLabel(new Rect(box.x + 10f, y, box.width - 20f, 18f), (done ? "✓ " : "・") + q.lines[i], lineStyle);
            y += 17f;
        }
        if (!string.IsNullOrEmpty(q.hint))
        {
            GUI.color = GameUI.MutedColor;
            GameUI.HudLabel(new Rect(box.x + 10f, y + 1f, box.width - 20f, 34f), q.hint, hintStyle);
        }
        GUI.color = Color.white;
    }

    void DrawProgress()
    {
        // 小小的一塊：標題、每項一行、最下面一行提示
        titleStyle ??= new GUIStyle(GameUI.Body) { fontStyle = FontStyle.Bold, fontSize = 14 };
        lineStyle ??= new GUIStyle(GameUI.Small) { fontSize = 13 };
        hintStyle ??= new GUIStyle(GameUI.Small) { fontSize = 12, wordWrap = true };
        // 字的顏色一律白色，實際顏色用 GUI.color 控制（樣式被改過也拉回來）
        titleStyle.normal.textColor = lineStyle.normal.textColor = hintStyle.normal.textColor = Color.white;

        var box = new Rect(16f, 150f, 230f, PortalOpened ? 50f : 132f);
        using var paper = GameUI.PaperPanel(box);   // 破紙提示框（字自動變墨色）
        GUI.color = GameUI.Accent;
        GameUI.HudLabel(new Rect(box.x + 10f, box.y + 4f, box.width - 20f, 20f), "祠堂的試煉", titleStyle);

        if (PortalOpened)
        {
            GUI.color = GameUI.TextColor;
            GameUI.HudLabel(new Rect(box.x + 10f, box.y + 25f, box.width - 20f, 20f), "推開村長家後院的大門", lineStyle);
            GUI.color = Color.white;
            return;
        }

        float y = box.y + 25f;
        void Line(string text, int done, int total)
        {
            GUI.color = done >= total ? GameUI.Accent : GameUI.TextColor;
            GameUI.HudLabel(new Rect(box.x + 10f, y, box.width - 20f, 18f), $"{text}　{done} / {total}", lineStyle);
            y += 17f;
        }
        Line("木樁人偶", DummiesCleared, dummies.Length);
        Line("懸空木條", BeamsTouched, beams.Length);
        if (monkSpar != null) Line("與僧侶過招", SparRounds, SparTotal);
        Line("古畫與詩", ReadingsDone, readings.Length);

        string hint = AllDone ? "跟習武場裡的僧侶對話"
            : !Accepted ? "跟祠堂裡的師父對話，才能進入習武場"
            : monkSpar != null && monkSpar.Fighting ? "僧侶抬手就舉盾或翻滾，等他出完招的空檔再還手"
            : TrainingDone && !SparDone ? "僧侶在習武場裡等你，跟他對話開始過招"
            : TrainingDone ? "看完祠堂地上的古畫和詩"
            : $"拉索：{InputBindings.DisplayName(GameAction.Tether)} 瞄準 → 左鍵鎖定 → 滾輪往上，一路盪過深溝";
        GUI.color = AllDone ? GameUI.Accent : GameUI.MutedColor;
        GameUI.HudLabel(new Rect(box.x + 10f, y + 1f, box.width - 20f, 34f), hint, hintStyle);
        GUI.color = Color.white;
    }
}
