using UnityEngine;

/// <summary>
/// 玩家的戰鬥墨特效（普攻、格擋、各種招式、技能 1、弓箭）。跟技能 2~4（InkPlayerPaint）同一套配色：
/// 焦黑墨為主，青玉墨（jade）當暗色重點，薄薄一層青灰霧（mist），發亮的地方用 HDR 霜白（frost）。
/// 用法：PlayerInkSpatter.For(玩家身上的任何元件)。只負責畫面，不做傷害判定。
/// 全域開關 PlayerInkSpatter.Enabled：關掉後各招式回到原本的特效。
/// </summary>
public sealed class PlayerInkSpatter : InkSpatter
{
    /// <summary>玩家所有攻擊特效改用墨風格（關掉就回到原本的特效）</summary>
    public static bool Enabled = true;

    /// <summary>取得玩家的墨筆；Enabled 關掉時回傳 null（呼叫端就走原本的特效）</summary>
    public static PlayerInkSpatter For(Component owner)
    {
        if (!Enabled || !owner) return null;
        var hero = owner.GetComponentInParent<PlayerHealth>();
        return For<PlayerInkSpatter>(hero ? hero : owner);
    }

    /// <summary>找場上的玩家（給沒有玩家參照的地方用，例如箭、技能 1 的特效）</summary>
    public static PlayerInkSpatter Hero()
    {
        if (!Enabled) return null;
        var hero = PlayerHealth.Find();
        return hero ? For<PlayerInkSpatter>(hero) : null;
    }

    protected override int WashCapacity => 30000;   // 技能 1 的斬擊殘留很多

    protected override void Tint()
    {
        ash = new Color(.184f, .492f, .479f);            // mist：青灰霧
        crimson = new Color(.026f, .154f, .148f);        // jade：青玉墨
        ember = new Color(.743f, 1.587f, 1.715f);        // frost：霜白高光（HDR）
        boneChip = new Color(.12f, .14f, .14f);          // 碎墨片：深墨灰
        bladeCore = new Color(.55f, 1.15f, 1.25f, .9f);  // 刀芯：淡霜白
        BodyScale = 1f;
        keepClear = .45f;
    }

    // ───────── 對照 CombatVFX / AfterimageGhost 的替換用 API ─────────
    // 墨風格開著就畫墨，關掉就呼叫原本的 CombatVFX（顏色參數只在原本的特效用得到）。
    // who = 發招的元件（找它所屬的玩家）；傳 null 就用場上的玩家。

    static PlayerInkSpatter Pick(Component who) => who ? For(who) : Hero();

    /// <summary>命中 / 撞擊：一團往外炸的焦墨、青玉墨點和霜白火星</summary>
    public static void Impact(Component who, Vector3 point, Color color, float size = .45f)
    {
        var ink = Pick(who);
        if (ink) ink.Burst(point, size);
        else CombatVFX.Impact(point, color);
    }

    /// <summary>刀氣：順著方向甩出去的一束墨</summary>
    public static void Slash(Component who, Vector3 origin, Vector3 forward, Color color, float size = .6f)
    {
        var ink = Pick(who);
        if (ink) ink.Slash(origin, forward, forward, size, false);
        else CombatVFX.Slash(origin, forward, color);
    }

    /// <summary>地面的圈（落地、蹬地）：地上留一圈破碎墨環，墨點往外推開</summary>
    public static void Ring(Component who, Vector3 center, Color color, float radius)
    {
        var ink = Pick(who);
        if (!ink) { CombatVFX.Ring(center, color, radius); return; }
        ink.Mark(center, radius * .8f, 1.1f);
        ink.Shock(center + Vector3.up * .1f, radius, Mathf.Clamp(radius * .35f, .3f, .8f));
    }

    /// <summary>揚塵 / 一小團煙：一小團墨霧和墨點</summary>
    public static void Puff(Component who, Vector3 origin, Vector3 forward, Color color, bool glow = false)
    {
        var ink = Pick(who);
        if (ink) ink.Puff(origin + forward.normalized * .1f, glow ? .45f : .35f);
        else CombatVFX.Puff(origin, forward, color, glow);
    }

    /// <summary>
    /// 跟著某個點拖一條光（手、槍尖）：墨風格 = 霜白細絲＋沿路甩墨點，回傳 Edge（ParticleSystem 為 null）；
    /// 原本的風格 = CombatVFX.Trail（Edge 為 null）。收尾用 EndTrail 把兩個都傳回來。
    /// </summary>
    public static ParticleSystem Trail(Component who, Transform target, Color color, float size, out Edge edge)
    {
        edge = null;
        var ink = Pick(who);
        if (!ink) return CombatVFX.Trail(target, color, size);
        edge = ink.Track(target, target, Mathf.Max(.35f, size * 3f), silk: true);
        ink.Emit(edge, float.MaxValue);
        return null;
    }
    public static void EndTrail(ParticleSystem trail, Edge edge)
    {
        if (trail) CombatVFX.EndTrail(trail);
        if (edge != null) foreach (var ink in FindObjectsByType<PlayerInkSpatter>()) ink.Release(edge);
    }

    /// <summary>殘影：墨風格 = 跟技能 2~4 同一種乾筆殘影（輪廓慢慢被筆觸蝕開）</summary>
    public static void Ghost(Component who, SkinnedMeshRenderer[] skins, Color color, float life)
    {
        var ink = Pick(who);
        if (ink) AfterimageGhost.Spawn(skins, color, life, ink);
        else AfterimageGhost.Spawn(skins, color, life);
    }

    /// <summary>殘影的乾筆色調（HDR 青白）</summary>
    public static readonly Color GhostTone = new Color(.5f, 1.2f, 1.25f);
}
