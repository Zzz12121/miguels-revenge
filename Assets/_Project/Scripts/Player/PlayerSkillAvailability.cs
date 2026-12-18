using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Shared player skill boundary and feedback; movement/ordinary attacks are unaffected.</summary>
[DefaultExecutionOrder(-11000)]
public sealed class PlayerSkillAvailability : MonoBehaviour
{
    public const string PaintingMessage="畫中世界無法使用技能";
    static PlayerSkillAvailability instance;
    float noticeUntil;
    public bool NoticeVisible=>CalligraphyPaintingWorld.BlocksTether && Time.unscaledTime<noticeUntil;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics()=>instance=null;
    void Awake(){instance=this;}
    void Start()
    {
        if(RangeInputSettings.IsRange(this)&&!GetComponent<RangeInputSettings>())gameObject.AddComponent<RangeInputSettings>();
        if(GetComponent<PlayerHealth>()&&TryGetComponent<ThirdPersonController>(out var motor)&&!motor.aiControlled&&!GetComponent<PlayerInkArts>())
            gameObject.AddComponent<PlayerInkArts>();
    }
    public static bool TryUse()
    {
        if(RangeInputSettings.InputBlocked)return false;
        if(!CalligraphyPaintingWorld.BlocksTether)return true;
        if(instance)instance.noticeUntil=Time.unscaledTime+2;
        return false;
    }
    // Weapon combos temporarily disable the character controller and the roll animator.
    // Never capture another move's disabled state as the state to restore on cleanup.
    internal static bool CanStartWeaponMove(ThirdPersonController motor,PlayerVisualAnimator driver)
    {
        return motor && motor.isActiveAndEnabled && motor.inputEnabled && !motor.ActionsLocked &&
               !motor.IsStunned && !SkillAimCancellation.IsAiming && (!driver || driver.enabled);
    }
    /// <summary>
    /// 中斷玩家所有正在放的技能 / 大招 / 招式（被擊倒、進入畫中世界等）：
    /// 瞄準 / 蓄力、虛空連斬、弓大招（含慢動作運鏡）、牽引、跳劈、繞背斬、弓的兩個連擊技
    /// </summary>
    public static void CancelActive(PlayerHealth player)
    {
        SkillAimCancellation.Cancel();
        player.GetComponent<PlayerInkArts>()?.Interrupt();
        foreach(var skill in FindObjectsByType<VoidRendSkillDemo>())
        {
            if(skill.caster!=player.transform)continue;
            if(skill.IsPlaying)skill.CancelSkill();
            skill.InterruptBowVolley();
        }
        BowVolleyCinematic.Stop();
        player.GetComponent<EnergyTetherSkill>()?.CancelForExternalTransition();
        player.GetComponent<LeapCleaveStrike>()?.Interrupt();
        player.GetComponent<ShieldSlideStrike>()?.Interrupt();
        player.GetComponent<BowStunts>()?.Interrupt();
    }
    void Update()
    {
        if(!CalligraphyPaintingWorld.BlocksTether || RangeInputSettings.InputBlocked || GameUI.OverlayOpen || Time.timeScale<=0)return;
        if(InputBindings.Pressed(GameAction.Skill1) || InputBindings.Pressed(GameAction.Skill2) || InputBindings.Pressed(GameAction.Skill3) ||
            InputBindings.Pressed(GameAction.Skill4) || InputBindings.Pressed(GameAction.Tether))TryUse();
    }
    void OnGUI()
    {
        if(!NoticeVisible)return;
        int depth=GUI.depth;GUI.depth=-1400;
        float width=Mathf.Min(560,Screen.width-24);var rect=new Rect((Screen.width-width)*.5f,Screen.height*.23f,width,56);
        using(GameUI.PaperPanel(rect))GUI.Label(rect,PaintingMessage,GameUI.Center);GUI.depth=depth;
    }
    void OnDestroy(){if(instance==this)instance=null;}
}
