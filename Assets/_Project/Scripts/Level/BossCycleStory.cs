using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 跟道士（玄清道人＝遊墨行者）一次次對決時，他一段一段講出海上黑龍的往事（BossRematch 照「打完幾輪」挑台詞）：
///   第 1 輪：道場 — 第一次見面，自稱看門的老頭子，順口問起海上的雨（伏筆）；畫中 — 根本沒有黑衣人，他只是不想待在村子（InkboundStoryBeats 原本那段）
///   第 2 輪：道場 — 黑龍一開始只是偶爾降暴雨，後來整年下雨，村民求他出手，龍負傷潛進海裡；
///                   米格爾問為什麼不現在就出海，他說還不夠格：修行、武器精熟度（WeaponMastery）都要加強
///            畫中 — 龍走後，地底竄出百足，田裡連年欠收
///   第 3 輪：道場 — 百足快打倒了，龍在最後一刻回來襲擊村子，他發現龍是衝著他來的
///            畫中 — 他把百足趕到孤島、自己躲進畫裡，龍才不再來；在道場培育新人是希望有人一起打倒龍，
///                   女書生、藥師、武僧、老漁夫、女鐵匠都跟他切磋過，卻總差一根稻草
///   打完第 3 輪：他決定帶大家去打最後一戰（Decision，河鎮打倒他之後、片尾之前）
///   之後在村子：五個人都找過一遍，到海邊集合（FinalGathering 的台詞在 Gather）
///   之後再打：短短的一兩句
/// 同一輪死掉重來時講短的（不用每次都聽完一整段）。
/// </summary>
public static class BossCycleStory
{
    public const string Elder = "玄清道人", TownElder = "遊墨行者", Me = "米格爾";
    public static readonly Color ElderColor = new Color(0.78f, 0.8f, 0.86f);

    public struct Say
    {
        public bool player;
        public string text;
        /// <summary>誰說的（null = 道人 / 這段對話指定的人）：海邊集合時村民的台詞用</summary>
        public string who;
        public Say(bool player, string text) { this.player = player; this.text = text; who = null; }
        public Say(string who, string text) { player = false; this.text = text; this.who = who; }
    }

    static Say H(string t) => new Say(false, t);
    static Say P(string t) => new Say(true, t);
    static Say N(string who, string t) => new Say(who, t);

    /// <summary>道場（第 cycles + 1 輪）開打前的對話（換掉開場動畫裡的對話）。retry = 這一輪已經聽過了</summary>
    public static Say[] Dojo(int cycles, bool retry)
    {
        if (cycles <= 0)
            return retry
                ? new[] { H("回來了？"), H("刀磨好了嗎？那就再來。") }
                : new[]
                {
                    H("……門外的風，帶著海的鹹味。"),
                    H("年輕人，你是從山下的漁村，穿過村長家後院那扇門上來的吧？"),
                    P("你是誰？村裡的人說，這座道場早就沒有人了。"),
                    H("老夫不過是個在這裡喝酒、看門的老頭子。這座道場，確實很久沒有客人了。"),
                    H("村子還好嗎？……海上的雨，這幾年都沒再下了吧。"),
                    P("雨？……你在說什麼？"),
                    H("沒什麼，老頭子的胡話。"),
                    H("你的眼神很急——是在找回去的路？還是在找打倒某個人的力量？"),
                    P("……兩個都是。"),
                    H("呵呵，好。那就先讓老夫看看，你手上的刀有幾分斤兩。"),
                };
        if (cycles >= BossRematch.FinalCycles)
            return new[] { H("又是你。出海之前，多練一回也好。"), H("來吧，讓老夫看看你的刀有沒有生鏽。") };
        if (retry)
            return new[] { H("還不服氣？"), H("好，再來。這一次可別又倒在半路上。") };
        if (cycles == 1)
            return new[]
            {
                H("你又來了。……也好，老夫就跟你說說，那條龍的事。"),
                P("龍？你在畫裡說的「更大的東西」？"),
                H("海上住著一條黑龍。最一開始，牠不過偶爾降下幾場暴雨，村裡的人還當是老天爺脾氣不好。"),
                H("可是雨一年比一年凶。到後來，整整一年，雨就沒停過。"),
                H("稻子泡爛在田裡，屋子一間一間塌了。村民實在受不了，只好上山來，求老夫把牠除掉。"),
                H("那一戰打了三天三夜。老夫斬傷了牠，牠才帶著傷，潛進海底，再也沒浮上來。"),
                P("所以村裡的人說你「斬了海龍」……"),
                H("是斬傷，不是斬死。這中間差的，可多了。"),
                P("那為什麼不現在就出海，把牠了結？"),
                H("就憑現在的你？……你還不夠格。"),
                H("修行還淺，手上的兵器也還沒練到精熟。這樣出海，不過是多送牠一條命。"),
                P("……那我該怎麼做？"),
                H("修行，去找山上的僧侶。兵器的精熟，就去問鐵匠鋪那個丫頭。"),
                H("兩樣都練紮實了，再來跟老夫談出海。"),
                H("想聽下去，就先贏過老夫。"),
            };
        return new[]
        {
            H("上回說到百足。那一戰，老夫本來是要贏的。"),
            H("百足被老夫逼得只剩一口氣，最後一刀正要落下——海上忽然起了狂風。"),
            H("那條黑龍回來了。傷早就好了，比當年更大、更凶，直直朝村子撲過來。"),
            H("老夫擋在村子前面，跟牠對上眼的那一刻才明白……"),
            H("牠根本不是衝著村子來的。"),
            P("那是衝著誰？"),
            H("衝著老夫。當年那一刀的仇，牠一直記著。"),
            H("……剩下的，贏了老夫再說。"),
        };
    }

    /// <summary>畫中河鎮（第 cycles + 1 輪）開打前；cycles = 0 用 InkboundStoryBeats 原本那段，回傳 null</summary>
    public static Say[] Town(int cycles, bool retry)
    {
        if (cycles <= 0) return null;
        if (cycles >= BossRematch.FinalCycles)
            return new[] { H("龍還在海底等著呢。"), H("……再陪老夫活動活動筋骨吧。") };
        if (retry)
            return new[] { H("又追進來了啊。"), H("那就再接老夫一筆。") };
        if (cycles == 1)
            return new[]
            {
                H("追進畫裡來了啊。……好，接著說。"),
                H("龍潛進海裡之後，雨停了，村子安穩了好幾年。"),
                H("可是好景不常。地底下，竄出一隻更古怪的東西——百足駭骨。"),
                H("牠在地底鑽來鑽去，把田裡的地氣吸得一乾二淨。連著好幾年，田裡什麼也長不出來。"),
                P("所以你才去跟百足打，打到天亮……"),
                H("那一戰的結局，等你下回再贏老夫，老夫再告訴你。"),
            };
        return new[]
        {
            H("老夫明白了：只要老夫還待在村子裡，那條龍就會一次又一次地回來。"),
            H("所以老夫把百足趕到霧海孤島上，用符陣封住，再自己躲進畫裡。龍找不到老夫，就不會再去襲擊村子。"),
            P("那道場呢？你一直在道場教人練武……"),
            H("老夫一個人，打不贏那條龍。"),
            H("在道場培育新人，就是盼著有一天，有人能跟老夫一起，再把牠打倒一次。"),
            H("女書生、藥師、山上的武僧、棧橋邊的老漁夫、鐵匠鋪那個丫頭……他們年輕的時候，都跟老夫切磋過。"),
            H("每一個都很好。可是每一個，都差那麼一根稻草。"),
            P("……那我呢？"),
            H("就看你這一回，能不能再贏老夫一次了。"),
        };
    }

    /// <summary>打完第 3 輪（河鎮打倒他之後、片尾之前）：決定帶大家去打最後一戰</summary>
    public static Say[] Decision() => new[]
    {
        H("……又輸了。一次比一次輸得乾脆。"),
        H("老夫在道場等了這麼多年，等的，就是你這樣的人。"),
        H("女書生、藥師、武僧、老漁夫、打鐵的丫頭……他們每一個都只差一根稻草。"),
        H("可是加上你——這根稻草，夠了。"),
        P("你是說……"),
        H("回村子去，把他們都叫上。等老夫把畫裡的墨收拾好，就帶大家出海。"),
        H("這一次，要把那條龍徹底了結。"),
        P("好。我們等你。"),
    };

    /// <summary>打倒道士、回到村子在暫居地醒來時，米格爾自言自語（cycles = 打完幾輪）</summary>
    public static string[] Wake(int cycles, bool cycleCounted)
    {
        if (!cycleCounted) return new[] { "……回到暫居地了。", "不先去霧海孤島，好像不算數……下次照順序來吧。" };
        switch (cycles)
        {
            case 1: return new[] { "……回到暫居地了。", "道人說，外面有比百足更大的東西正在醒過來……到底是什麼？" };
            case 2: return new[] { "海上的黑龍、地底的百足……", "道人一直一個人扛著這些嗎？再去道場一次，聽他把話說完。" };
            case 3: return new[] { "道人終於答應要帶大家出海了。", "女書生、藥師、僧侶、老漁夫、女鐵匠……先去跟他們每個人說一聲。" };
            default: return new[] { "又回到暫居地了。", "等道人的消息吧。在那之前，能多練一點是一點。" };
        }
    }

    /// <summary>道場的道士逃進畫裡、畫也捲起來不見之後，米格爾的一句提示</summary>
    public static readonly string[] AfterEscape =
    {
        "……畫捲起來，不見了。",
        "他逃走之前留下的墨跡，往山路那頭去了——是霧海孤島的方向。先去那裡看看。",
    };

    /// <summary>百足鑽進地底、地上浮出道士的符印</summary>
    public static readonly string[] CentipedeGone = { "……鑽進地底下了？", "整隻都散掉了……連骨頭都沒留下。" };
    public static readonly string[] EmblemSeen = { "地上那是……道士的符印？", "他在畫裡等著吧。進去看看。" };

    /// <summary>打完第 3 輪之後回到村子：曾經跟道士切磋過的五個人（還有村長）準備好了</summary>
    public static string[] Final(string name)
    {
        switch (name)
        {
            case "女書生":
                return new[] { "道人終於肯帶大家去了？……年輕的時候我也跟他過過招，輸得一塌糊塗。", "這次換我拿筆以外的東西了。出海那天，算我一份。" };
            case "藥師":
                return new[] { "那個老頭子，當年就差我一帖藥的工夫……", "這回藥箱都備齊了。要出海，叫上我。" };
            case "僧侶":
                return new[] { "阿彌陀佛。貧僧當年與道人切磋，總是差了那一步。", "這一次，貧僧的棍子跟施主一起去。" };
            case "老漁夫":
                return new[] { "嘿，那條黑龍啊……當年我在海上跟牠打過照面，差點連船帶人被吞下去。", "要出海？我的船借你們，掌舵的也是我。" };
            case "女鐵匠":
                return new[] { "那個老頭子終於開口了？……年輕時我跟他過過招，被他用一根筷子撥掉了錘子。", "這回我不只打兵器，我也去。刀磨好了，人也磨好了。" };
            case "村長":
                return new[] { "道人要帶大家去打那條龍了？……", "村裡的老老小小，我會全叫到我家來躲著，你們不用擔心後頭。", "村子就拜託你們了。回來的時候，我請大家喝酒。" };
            default:
                return null;
        }
    }

    /// <summary>五個人都找過一遍：米格爾自言自語，接著去海邊集合</summary>
    public static readonly string[] AllGathered = { "大家都答應了。", "說好在海邊沙灘、道人的那幅畫前面集合……走吧。" };

    /// <summary>海邊集合、屍潮一戰（FinalGathering）的台詞</summary>
    public static class Gather
    {
        public static readonly Say[] lookUp = { P("……就是那條龍。"), P("在海上繞了這麼久，牠一直在等。") };

        /// <summary>五個人一個一個走到米格爾身旁時說的話</summary>
        public static Say[] Arrive(string name)
        {
            switch (name)
            {
                case "老漁夫": return new[] { N(name, "五十年了。我在這片海上躲了牠五十年……"), N(name, "今天，不躲了。") };
                case "女鐵匠": return new[] { N(name, "刀都磨好了。這些年打的每一塊鐵，就是在等今天。") };
                case "藥師": return new[] { N(name, "藥箱備齊了。"), N(name, "這一仗打完，村子裡的人就能睡個好覺了吧。") };
                case "女書生": return new[] { N(name, "《漁村誌》的最後一頁，我想寫上：「這一年，雨停了。」") };
                case "僧侶": return new[] { N(name, "阿彌陀佛。長年的爭鬥，就在今日了結。") };
                default: return new[] { N(name, "我來了。") };
            }
        }

        public static readonly Say[] taoist =
        {
            H("……人都到齊了。"),
            H("三十年。老夫躲了三十年，讓你們替老夫扛了三十年的雨。"),
            H("今天，就把這筆帳算清楚。"),
            P("嗯。這次，大家一起。"),
        };
        public static readonly Say[] dragonComing = { N("老漁夫", "來了！牠朝這邊來了！") };
        public static readonly Say[] dragonRoared = { H("牠聞到老夫的味道了。"), H("……海裡還有別的東西，跟著牠一起醒了。") };
        public static readonly Say[] zombies =
        {
            N("老漁夫", "那、那是……！當年沉在海裡的兄弟們……"),
            H("是龍的怨氣把他們拖了起來。別手軟——那已經不是他們了。"),
            P("大家，上！"),
        };
        /// <summary>黑龍剩不到一半：殭屍退走，大家全力進攻</summary>
        public static readonly Say[] allIn =
        {
            H("牠傷了一半了！海裡的東西也退了——"),
            N("老漁夫", "大夥兒，全力上！"),
        };
        /// <summary>最後一擊之前，畫面分成一格一格、大家的臉一起出現時的字幕</summary>
        public const string Revenge = "這就是我們的復仇！";
        /// <summary>打倒黑龍</summary>
        public static readonly Say[] dragonSlain =
        {
            H("……看，雲散開了。"),
            N("老漁夫", "是太陽……好多年沒看過這麼亮的海了。"),
            N("藥師", "總算……重見天日了。"),
            N("女鐵匠", "哈，這下爐火可以燒得旺一點了。"),
            N("女書生", "《漁村誌》的最後一頁，我要寫：「這一天，村子重見天日。」"),
            N("僧侶", "阿彌陀佛。雲開了，心也晴了。"),
            H("三十年了。老夫躲在畫裡，看不到太陽，也看不到你們。"),
            P("以後不用躲了。天亮了，大家都在。"),
            H("回村子吧。重見天日的第一個晚上，老夫請大家喝酒。"),
        };

        /// <summary>最後一擊之前，每個人對著倒下的黑龍喊的一句（鏡頭拍他們的臉）</summary>
        public static string FinalShout(string name)
        {
            switch (name)
            {
                case "老漁夫": return "這一叉，替海裡的兄弟們！";
                case "女鐵匠": return "嘗嘗我親手打的箭！";
                case "藥師": return "最後一帖藥——送你上路！";
                case "女書生": return "這一拳，寫下故事的結局！";
                case "僧侶": return "阿彌陀佛……定！";
                case Elder: return "三十年的帳，今天了結！";
                case Me: return "結束了——讓天亮起來吧！";
                default: return "上！";
            }
        }
        public static readonly Say[] retry = { H("再來一次。"), H("這一次，一個也別讓牠們上岸！") };
        public static readonly Say[] zombiesAgain = { P("又來了……這次不會再輸了！") };
        public static readonly Say[] victory =
        {
            H("……屍潮退了。"),
            N("老漁夫", "安息吧，兄弟們。"),
            H("龍也退回海裡了。可是只要牠還在，這場雨就不會停。"),
            H("等天一放晴，就照老漁夫說的——坐他的船出海，到牠的巢穴去。"),
            P("這一次，要把一切都了結。"),
        };
    }

    public static List<StoryDialogue.Line> Lines(Say[] says, Transform player, Transform elder, string elderName)
    {
        var list = new List<StoryDialogue.Line>();
        if (says == null) return list;
        foreach (var s in says)
            list.Add(s.player
                ? StoryDialogue.L(Me, player, false, s.text, PlanetStory.PlayerColor)
                : StoryDialogue.L(elderName, elder, true, s.text, ElderColor));
        return list;
    }

    public static List<StoryDialogue.Line> Monologue(string[] lines, Transform player)
    {
        var list = new List<StoryDialogue.Line>();
        foreach (var l in lines) list.Add(StoryDialogue.L(Me, player, false, l, PlanetStory.PlayerColor));
        return list;
    }
}
