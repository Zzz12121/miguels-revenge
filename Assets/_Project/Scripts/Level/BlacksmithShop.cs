using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 鐵匠鋪門口的女鐵匠（掛在她的 MerchantNPC 上）：第一次對話教玩家怎麼換武器、說明每種武器的特性；
/// 每次對話（包括第一次）都可以選要帶哪一組（PlayerLoadout.Equip），選弓的時候箭補滿（PlayerLoadout.MaxArrows，50 支）。
/// 說明只講一次（記在存檔：見過面、每種兵器講過用法），之後換兵器只交貨；想再聽可以選「問問兵器的用法」。
/// 帶著打跑雙尾虎掉的虎皮、虎牙來，可以請她升級武器（WeaponForge）：每種武器的傷害多 15%，武器微微發橘光（只能升級一次）。
/// 「磨練武器精熟度」（WeaponMastery）：用過哪組武器在畫中河鎮打倒老者，那組就能磨練一級，傷害 ×1.1（普攻、技能都算，一直疊上去）。
/// </summary>
[RequireComponent(typeof(MerchantNPC))]
public class BlacksmithShop : MonoBehaviour
{
    MerchantNPC npc;
    bool met;

    static string TraitsFlag(WeaponLoadout w) => "smith.traits." + (int)w;

    static string Name(WeaponLoadout w) => WeaponMastery.Name(w);

    static readonly string[] Intro =
    {
        "喲，外地來的劍客？我是這間鐵匠鋪的鐵匠，村裡的刀、槍、弓，全都出自我這雙手。", "@全部都是你一個人打的？",
        "身上的傢伙不合用，就來找我換。門口架子上擺的，就是你現在沒帶在身上的。",
    };

    static string[] Traits(WeaponLoadout w)
    {
        switch (w)
        {
            case WeaponLoadout.BowKnife:
                return new[]
                {
                    $"弓與小刀：按住右鍵瞄準、左鍵放箭，對手還沒走近就打得到他。弓拉得越久，箭射得越重、越準。不過箭只有 {PlayerLoadout.MaxArrows} 支，射完就只剩腰上的小刀。",
                    "小刀搆不遠，得貼到對手面前，可是出手比大刀快得多。箭用完了回來找我，再幫你補滿。拿著弓的時候沒辦法舉盾，小心點。",
                };
            case WeaponLoadout.Spear:
                return new[]
                {
                    "長槍：用戳的，打得最遠，可以站在對手搆不到你的地方出手。",
                    "只是槍頭窄，左右掃不到，要正對著目標；對手貼得太近反而不好使。",
                    "教你兩招槍法：衝刺的時候出槍，整個人連槍帶身衝過去，一排人一起刺穿；出一槍、架一下、再出槍，就能把對手釘在地上，貼上去一頓亂拳。",
                };
            default:
                return new[]
                {
                    "大刀：一刀橫掃一大片，被好幾個人圍住的時候最好用，右鍵還能舉盾擋招。我幫你把刀身又加長了一截，掃得比以前更遠。",
                };
        }
    }

    void Start()
    {
        npc = GetComponent<MerchantNPC>();
        npc.linesProvider = Lines;
        npc.choiceProvider = Choice;
    }

    string[] Lines()
    {
        var lines = new List<string>();
        if (!met && !npc.HasMet)
        {
            met = true;
            lines.AddRange(Intro);
            foreach (var w in new[] { WeaponLoadout.Greatsword, WeaponLoadout.BowKnife, WeaponLoadout.Spear })
            {
                lines.AddRange(Traits(w));
                StoryProgress.Set(TraitsFlag(w));
            }
            lines.Add("想換哪一把，現在就跟我說。");
            return lines.ToArray();
        }
        met = true;
        lines.Add($"你現在帶的是{Name(PlayerLoadout.Current)}。" + (PlayerLoadout.Current == WeaponLoadout.BowKnife
            ? (PlayerLoadout.Arrows > 0 ? $"箭還剩 {PlayerLoadout.Arrows} 支。" : "箭都射完了吧？")
            : ""));
        if (!WeaponForge.Forged && WeaponForge.HasMaterials)
            lines.Add("……等等，你背包裡那是虎皮跟虎牙？竹林那頭雙尾虎的？拿來給我，我幫你把兵器重新鍛一遍。");
        else if (!WeaponForge.Forged && (VillageWallet.Get(TigerLoot.PeltKey) > 0 || VillageWallet.Get(TigerLoot.FangKey) > 0))
            lines.Add($"虎皮、虎牙湊齊了（虎皮 {WeaponForge.PeltCost} 張、虎牙 {WeaponForge.FangCost} 顆）再來，我幫你把兵器重新鍛一遍。");
        if (WeaponMastery.PendingTotal > 0)
            lines.Add("你打贏了一場硬仗？刃口都磨出你的手勢了。來，我幫你順著它磨，會更稱手。");
        lines.Add("要換傢伙嗎？");
        return lines.ToArray();
    }

    DialogueChoice Choice()
    {
        bool refill = PlayerLoadout.Current == WeaponLoadout.BowKnife && PlayerLoadout.Arrows < PlayerLoadout.MaxArrows;
        bool canForge = !WeaponForge.Forged && WeaponForge.HasMaterials;
        int pending = WeaponMastery.PendingTotal;
        var options = new List<string>
        {
            "大刀",
            refill ? $"弓與小刀（補滿 {PlayerLoadout.MaxArrows} 支箭）" : $"弓與小刀（箭 {PlayerLoadout.MaxArrows} 支）",
            "長槍",
        };
        // 有些選項不一定會出現：記下各自的位置，-1 = 這次沒有
        int forge = -1;
        if (canForge) { forge = options.Count; options.Add($"升級兵器（虎皮 {WeaponForge.PeltCost}、虎牙 {WeaponForge.FangCost}）"); }
        int mastery = options.Count;
        options.Add(pending > 0 ? $"磨練武器精熟度（可以磨練 {pending} 次）" : "看看武器精熟度");
        int ask = options.Count;
        options.Add("問問兵器的用法");
        options.Add("先不換");
        return new DialogueChoice
        {
            question = canForge ? "要帶哪一組兵器？還是要升級？" : pending > 0 ? "要帶哪一組兵器？還是先磨練？" : "要帶哪一組兵器？",
            options = options.ToArray(),
            onPick = i =>
            {
                if (i == forge) return Forge();
                if (i == mastery) return Mastery();
                if (i == ask) return Traits(PlayerLoadout.Current);   // 想再聽一次：講手上這把
                if (i > ask) return new[] { "好，需要的時候再來。" };
                var w = i == 0 ? WeaponLoadout.Greatsword : i == 1 ? WeaponLoadout.BowKnife : WeaponLoadout.Spear;
                bool same = w == PlayerLoadout.Current;
                PlayerLoadout.Equip(w);
                GameAudio.Play("SFX/RPG/metalLatch", transform.position, 0.9f, 1.1f, 0f, 1f, 30f);
                var reply = new List<string>();
                if (same && w == WeaponLoadout.BowKnife) reply.Add($"箭幫你補滿了，{PlayerLoadout.MaxArrows} 支。");
                else if (same) reply.Add($"你手上本來就是{Name(w)}。我幫你重新磨了一下。");
                else reply.Add($"拿去，{Name(w)}。換下來的我先擺回架上。");
                // 用法只講第一次（第一次見面已經全部講過；之後想聽再選「問問兵器的用法」）
                if (!StoryProgress.Has(TraitsFlag(w)))
                {
                    StoryProgress.Set(TraitsFlag(w));
                    reply.AddRange(Traits(w));
                }
                if (WeaponForge.Forged) reply.Add("鍛過的火氣還在刃上，這把一樣比一般的利。");
                return reply.ToArray();
            },
        };
    }

    /// <summary>每組武器現在的精熟度：「大刀 2 級（傷害 ×1.21）」</summary>
    static string MasteryLine() => string.Join("、", System.Array.ConvertAll(WeaponMastery.All,
        w => WeaponMastery.Level(w) > 0 ? $"{Name(w)} {WeaponMastery.Level(w)} 級（×{WeaponMastery.Scale(w):0.0#}）" : $"{Name(w)} 0 級")) + "。";

    /// <summary>磨練：把過關累積的次數全部換成等級；沒有可以磨的就報現在的精熟度、說怎麼練</summary>
    string[] Mastery()
    {
        var up = new List<string>();
        foreach (var w in WeaponMastery.All)
            if (WeaponMastery.Train(w) > 0) up.Add($"{Name(w)} {WeaponMastery.Level(w)} 級");
        if (up.Count == 0)
            return new[]
            {
                "你現在的精熟度：" + MasteryLine(),
                "兵器不是擺著就會熟的。帶著它走進畫裡，把那個老頭子打倒，再回來找我。",
                "用過哪一把，我就替你磨哪一把。每磨一次，普攻跟技能的傷害都會再多一成。",
            };
        GameAudio.Play("SFX/RPG/metalLatch", transform.position, 1f, 0.9f, 0f, 1f, 30f);
        VictoryBanner.ShowSmall("武器精熟", string.Join("　", up), new Color(1f, 0.6f, 0.25f));
        return new[]
        {
            "……嗯，這一下砍得夠深，這一下收得夠快。你的習慣，刃口都替你記著。",
            "@連這個都看得出來？",
            "順著你的手勢磨，當然更稱手。現在是：" + MasteryLine(),
        };
    }

    string[] Forge()
    {
        if (!WeaponForge.Upgrade()) return new[] { "材料好像不太夠……虎皮、虎牙湊齊了再來。" };
        GameAudio.Play("SFX/RPG/metalLatch", transform.position, 1f, 0.8f, 0f, 1f, 30f);
        VictoryBanner.ShowSmall("兵器升級", $"所有武器傷害 +{Mathf.RoundToInt(WeaponForge.DamageBonus * 100f)}%", new Color(1f, 0.6f, 0.25f));
        return new[]
        {
            "虎皮剪成條纏在握把上，虎牙磨成粉混進淬火的水裡——好了，你看。",
            "刃口透著一點橘光，那是雙尾虎的火氣。刀、槍、弓我都一起鍛過了，下手會比以前重一些。",
            "@……真的在發光。",
            "別小看那點光，砍下去的時候就知道了。",
        };
    }
}
