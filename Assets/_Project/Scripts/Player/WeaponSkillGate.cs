using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 每種武器只能用自己的招（自動掛到每個場景的玩家身上）：
///   大刀：盾滑（翻滾 攻擊 翻滾）、跳劈（衝刺 + 跳 攻擊）、幻影突進、技能 1 虛空連斬、技能 2~4（PlayerInkArts）
///   長槍：破陣突刺、釘槍亂拳、大招燃槍處刑（SpearArts 自己只在拿長槍時作用）
///   弓：前衝翻身、後翻三連射（BowStunts 自己只在拿弓時作用）、大招五連爆裂箭
///   小刀（弓的箭射完了）：只有普攻，沒有大招、技能 2~4 和幻影突進（拿弓這一組不會用到別的武器的招）
/// 牽引、石粉、藥水、卷軸不是武器的招，拿什麼都能用。
/// 做法：換了武器就把別人的招關掉、換回來再打開。只打開自己關掉的，別的系統（過場、傳送門）關的不動。
/// 大刀的招在出招的地方也會問 SwordArtsAllowed 再擋一次（不只靠這裡開關元件）。
/// 加新招時：在這裡登記它屬於哪種武器。靶場（特效測試場景）不限制。
/// </summary>
[DefaultExecutionOrder(-320)]   // 比全部的招式早：換武器的同一幀，別人的招就不會接到按鍵
public sealed class WeaponSkillGate : MonoBehaviour
{
    public enum Weapon { Greatsword, Spear, Bow, Knife }

    /// <summary>玩家現在手上的武器（弓的箭射完 = 小刀）</summary>
    public static Weapon Holding => PlayerLoadout.Current switch
    {
        WeaponLoadout.Spear => Weapon.Spear,
        WeaponLoadout.BowKnife => PlayerLoadout.UsingKnife ? Weapon.Knife : Weapon.Bow,
        _ => Weapon.Greatsword,
    };

    /// <summary>手上的武器有沒有技能條的大招（SkillGauge.TryBegin 會問）</summary>
    public static bool HasUltimate => Holding != Weapon.Knife;

    /// <summary>現在可以放大刀的招嗎（技能 1~4、跳劈、盾滑、幻影突進）：手上要真的是大刀。靶場不限制</summary>
    public static bool SwordArtsAllowed(PlayerCombat combat) =>
        combat == null || RangeInputSettings.IsRange(combat) || (!combat.bowMode && Holding == Weapon.Greatsword);

    PlayerCombat combat;
    PhantomStrike phantom;
    readonly HashSet<Behaviour> closed = new HashSet<Behaviour>();   // 自己關掉的
    bool phantomClosed;

    static bool hooked;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => hooked = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
        Attach();
    }

    static void Attach()
    {
        foreach (var c in FindObjectsByType<PlayerCombat>(FindObjectsInactive.Exclude))
            if (c.GetComponent<PlayerHealth>() != null && c.GetComponent<WeaponSkillGate>() == null && !RangeInputSettings.IsRange(c))
                c.gameObject.AddComponent<WeaponSkillGate>();
    }

    void Awake() => combat = GetComponent<PlayerCombat>();

    void Update()
    {
        // 船上的弓（VikingBoat 直接開 bowMode，不經過 PlayerLoadout）也算弓
        var held = combat != null && combat.bowMode ? Weapon.Bow : Holding;
        bool sword = held == Weapon.Greatsword;

        var leap = GetComponent<LeapCleaveStrike>();
        var slide = GetComponent<ShieldSlideStrike>();
        var ink = GetComponent<PlayerInkArts>();
        Allow(leap, sword, leap != null && leap.Playing);
        Allow(slide, sword, slide != null && slide.Playing);
        Allow(ink, sword, ink != null && ink.Playing);

        if (phantom == null) phantom = GetComponent<PhantomStrike>();
        if (phantom == null) return;
        if (!sword && phantom.phantomEnabled && !phantom.Busy) { phantom.phantomEnabled = false; phantomClosed = true; }
        else if (sword && phantomClosed) { phantom.phantomEnabled = true; phantomClosed = false; }
    }

    void Allow(Behaviour move, bool allowed, bool playing)
    {
        if (move == null) return;
        if (!allowed && move.enabled && !playing) { move.enabled = false; closed.Add(move); }   // 正在出的讓它做完
        else if (allowed && closed.Remove(move)) move.enabled = true;
    }

    /// <summary>正在出招、蓄力或瞄準：這時候不能切換武器（PlayerLoadout）</summary>
    public static bool Busy(GameObject player)
    {
        if (SkillAimCancellation.IsAiming || BowVolleyCinematic.Active != null) return true;
        if (player.TryGetComponent<SpearArts>(out var spear) && spear.Playing) return true;
        if (player.TryGetComponent<LeapCleaveStrike>(out var leap) && leap.Playing) return true;
        if (player.TryGetComponent<ShieldSlideStrike>(out var slide) && slide.Playing) return true;
        if (player.TryGetComponent<BowStunts>(out var bow) && bow.Playing) return true;
        if (player.TryGetComponent<PhantomStrike>(out var split) && split.Busy) return true;
        if (player.TryGetComponent<PlayerInkArts>(out var ink) && ink.Playing) return true;
        foreach (var s in FindObjectsByType<VoidRendSkillDemo>(FindObjectsSortMode.None))
            if (s.caster == player.transform && s.IsPlaying) return true;
        return false;
    }
}
