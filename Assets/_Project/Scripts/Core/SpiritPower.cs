using UnityEngine;

/// <summary>
/// 仙力模式（設定畫面的開關，ControlsSettingsMenu）：開著時玩家受到的傷害只剩 IncomingScale（0.2 倍），攻擊力 ×AttackBonus（1.5 倍）。
///   - 受傷：PlayerHealth.TakeDamage 乘上 IncomingDamage（掉出地圖這種直接死亡照舊）
///   - 攻擊：乘在 WeaponMastery.CurrentScale，所以普攻、招式、弓箭、技能 1～4、大招、箭毒都吃到，各乘一次；
///     技能一次最多打掉強敵 30% 的上限照舊
/// 存在 PlayerPrefs（跟存檔欄無關，每個存檔都一樣），隨時可以開關、馬上生效，預設關。
/// </summary>
public static class SpiritPower
{
    public const float IncomingScale = 0.2f, AttackBonus = 1.5f;
    const string Key = "game.spiritPower";

    static bool loaded, on;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => loaded = false;

    public static bool On
    {
        get
        {
            if (!loaded) { on = PlayerPrefs.GetInt(Key, 0) != 0; loaded = true; }
            return on;
        }
        set
        {
            on = value;
            loaded = true;
            PlayerPrefs.SetInt(Key, value ? 1 : 0);
            PlayerPrefs.Save();
            PlayerLoadout.Refresh();   // 手上的武器馬上照新的倍率
        }
    }

    public static float IncomingDamage => On ? IncomingScale : 1f;
    public static float Attack => On ? AttackBonus : 1f;
}
