using UnityEngine;

/// <summary>
/// 拿長槍時，技能條的大招（虛空連斬）換成長槍大招（SpearArts 的 SpearUltimate.cs「燃槍處刑」：擲槍 → 暈眩 → 飛踢取槍 → 燃槍往下刺）。
/// 出招的地方（蓄力放開 LaunchFromCharge、舊的時間暫停選目標）各加一行 TrySpearUltimate()：
/// 技能條、強敵傷害上限、書法戰的出招編號都已經照虛空連斬設好了，這裡只是把出招交給長槍。
/// 長槍大招借這裡的 HoldVictim（定住敵人）和傷害（SkillDamageCap、書法戰的閃避）。
/// </summary>
public sealed partial class VoidRendSkillDemo
{
    /// <summary>
    /// 拿長槍：放長槍大招（回傳 true = 虛空連斬不用放了）。
    /// 拿長槍時一定不會變成虛空連斬（刀）：目標現在打不到（例如百足繞圈移動時無敵、目標已經倒了），
    /// 就不放，剛扣的技能條還回去、技能條閃紅提示。
    /// </summary>
    bool TrySpearUltimate()
    {
        if (PlayerLoadout.Current != WeaponLoadout.Spear || caster == null) return false;
        var arts = caster.GetComponentInParent<SpearArts>() ?? caster.GetComponentInChildren<SpearArts>();
        if (arts == null) return false;
        // 舊的選目標流程已經先把玩家的操作停掉了：還回去，長槍大招自己管
        if (practiceControlsSuspended) RestorePracticeControlsAfterSkill();
        if (weaponPresenter) weaponPresenter.EndSkillDraw(false);   // 蓄力時拔出來的刀：長槍一直拿在手上，不用收
        Stage = "Ready";
        if (target == null || !arts.CanUltimate(target))
        {
            SkillDamageCap.EndCast(this);
            SkillGauge.Refund(this);
            SkillGauge.Deny();
            return true;
        }
        arts.StartUltimate(target, this);
        return true;
    }

    /// <summary>蓄力時準心底下寫的招式名稱：拿長槍是「燃槍處刑」</summary>
    string UltName => PlayerLoadout.Current == WeaponLoadout.Spear ? "燃槍處刑" : "虛空連斬";

    /// <summary>長槍大招：定住敵人（跟虛空連斬挑起來的一樣：AI、移動、攻擊都停）</summary>
    public void HoldSpearVictim(Transform root) => HoldVictim(root);

    /// <summary>長槍大招結束 / 中斷：放開被定住的敵人</summary>
    public void ReleaseSpearVictim() => ReleaseLiftedVictims(false);

    /// <summary>長槍大招打到敵人：照虛空連斬的規則算（強敵 30% 上限、書法戰的閃避），回傳真正造成的傷害</summary>
    public float SpearUltimateDamage(IDamageable damageable, float amount, Vector3 point)
    {
        if (damageable == null || amount <= 0f || damageable.IsDead || !(damageable is Component owner) || owner == null) return 0f;
        if (!CalligraphyWorldIsolation.Allows(owner.transform)) return 0f;
        if (CalligraphyAttackContext.Evades(owner.transform, calligraphyCast, calligraphySkill)) return 0f;
        float dealt;
        using (CalligraphyAttackContext.Enter(calligraphyCast, calligraphySkill, ++calligraphyHit))
            dealt = SkillDamageCap.Deal(this, damageable, amount * WeaponSkillBalance.SpearUltimate, point);
        if (dealt > 0f) PadRumble.Hit(.8f);
        return dealt;
    }
}
