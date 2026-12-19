using UnityEngine;

/// <summary>
/// 武器精熟度：大刀、弓與小刀、長槍各算各的。
///   - 累積：在畫中河鎮打倒老者（遊墨行者）時，這一戰用來打傷他的每一組武器各多一次「可以磨練」（BossRematch.TownDefeated）
///   - 生效：到鐵匠鋪找女鐵匠磨練（BlacksmithShop），累積幾次就升幾級，沒有上限
///   - 效果：拿著那組武器時傷害 ×1.1，每級疊乘（2 級 = ×1.21）。普攻、招式、弓箭經過 WeaponForge.DamageScale，
///     技能 1～4、長槍和弓的大招經過 SkillDamageCap.Deal（弓大招的毒在 VoidRendBowVolley 另外乘）
///   - 跟著存檔（StoryProgress.masteryLevel / masteryPending）；舊存檔沒有這兩欄 = 全部 0 級
/// </summary>
public static class WeaponMastery
{
    /// <summary>每一級的傷害倍率（疊乘）</summary>
    public const float PerLevel = 1.1f;

    public static readonly WeaponLoadout[] All = { WeaponLoadout.Greatsword, WeaponLoadout.BowKnife, WeaponLoadout.Spear };

    public static string Name(WeaponLoadout w) => w == WeaponLoadout.BowKnife ? "弓與小刀" : w == WeaponLoadout.Spear ? "長槍" : "大刀";

    public static int Level(WeaponLoadout w) => Read(StoryProgress.Current.masteryLevel, w);
    /// <summary>已經用它過關、還沒到鐵匠鋪磨練的次數</summary>
    public static int Pending(WeaponLoadout w) => Read(StoryProgress.Current.masteryPending, w);
    public static int PendingTotal { get { int n = 0; foreach (var w in All) n += Pending(w); return n; } }

    public static float Scale(WeaponLoadout w) => Mathf.Pow(PerLevel, Level(w));
    /// <summary>現在手上這組武器的精熟倍率；仙力模式（SpiritPower）的攻擊加成也乘在這裡</summary>
    public static float CurrentScale => Scale(PlayerLoadout.Current) * SpiritPower.Attack;

    /// <summary>用這組武器過關：多一次可以磨練</summary>
    public static void AddClear(WeaponLoadout w) => Add(ref StoryProgress.Current.masteryPending, w, 1);

    /// <summary>把這組武器累積的次數全部磨成等級，回傳升了幾級</summary>
    public static int Train(WeaponLoadout w)
    {
        int n = Pending(w);
        if (n <= 0) return 0;
        Add(ref StoryProgress.Current.masteryPending, w, -n);
        Add(ref StoryProgress.Current.masteryLevel, w, n);
        PlayerLoadout.Refresh();   // 手上的武器馬上照新的倍率
        return n;
    }

    static int Read(int[] a, WeaponLoadout w) => a != null && (int)w < a.Length ? Mathf.Max(0, a[(int)w]) : 0;

    static void Add(ref int[] a, WeaponLoadout w, int n)
    {
        if (a == null) a = new int[All.Length];
        else if (a.Length < All.Length) System.Array.Resize(ref a, All.Length);
        a[(int)w] = Mathf.Max(0, a[(int)w] + n);
    }
}
