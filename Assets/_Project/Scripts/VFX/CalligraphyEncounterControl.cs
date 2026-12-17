using UnityEngine;

// Opt-in production encounter control. The original range/manual playback keeps its scheduling.
public sealed partial class CalligraphyBossCombat
{
    [HideInInspector] public bool externallySequenced;
    [HideInInspector] public BossHealth encounterHealth;
    public event System.Action<float,Vector3,Vector3> EncounterMeleeContact;
    public int CompletedEncounterCasts {get;private set;}
    public int EncounterClonesRemaining
    {get{clones.RemoveAll(c=>!c);return clones.FindAll(c=>c.combatClone).Count;}}
    [System.NonSerialized] public InkboundBrushArts TownArts;
    internal void EndTownStroke(){if(casting&&TownArts)FinishCast();}
    Vector3 recoil;
    float recoilTime;
    internal bool SwordReeling=>recoilTime>0;
    internal int SwordInterrupts {get;private set;}
    bool CanBreakStroke()
    {
        if(!casting)return false;
        if(TownArts)return TownArts.Winding;
        return SelectedSkill switch
        {
            0 or 1=>released<=(int)(elapsed/Mathf.Max(.1f,inkProjectile.strokeSeconds))&&
                released<(SelectedSkill==0?inkProjectile.singleCount:inkProjectile.comboCount),
            2=>encounterBasicMelee?elapsed<.399f:elapsed<.7f,
            4=>elapsed<inkDragon.releaseSeconds,
            5=>released==0||!beamFired,
            6=>elapsed<.2f*leapSlam.castSeconds,
            7=>released==0,
            8=>released<=(int)(elapsed/Mathf.Max(.1f,runeAttack.strokeSeconds))&&released<runeAttack.count,
            _=>false
        };
    }
    internal void ReceiveSwordArt(Vector3 displacement)
    {
        if(!Active||IsDead||!enabled||evadeClock>=0||(casting&&SelectedSkill is 3 or 9)||
            (TownArts&&TownArts.Crossing)||InkboundFinale.InSequence)return;
        if(CanBreakStroke())
        {
            // End just the current windup. Already released projectiles stay in play
            // until a real collision, including interception by a flower.
            if(TownArts)TownArts.Abort();
            else
            {
                if(SelectedSkill==4&&descendingDragon){Destroy(descendingDragon.gameObject);descendingDragon=null;}
                if(SelectedSkill==5&&skillEffect){skillEffect.FadeOut(.12f);skillEffect=null;}
                leaping=false;
                runePoints.Clear();
            }
            FinishCast();
            SwordInterrupts++;
        }
        if(leaping||displacement.sqrMagnitude<.0001f)return;
        recoil=displacement;
        recoilTime=.18f;
        SetWalking(false);
    }
    void ApplyRecoil()
    {
        const float span=.18f;
        float remaining=Mathf.Max(0,recoilTime-Time.deltaTime);
        var step=recoil*((recoilTime*recoilTime-remaining*remaining)/(span*span));
        recoilTime=remaining;
        if(TownArts)TownArts.Reel(step);
        else Move(step);
    }
    bool encounterBasicMelee;
    int encounterStrikeStyle;
    [HideInInspector] public GameObject encounterShockwave;
    public bool EncounterMeleeInRange=>player && Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).magnitude<=meleeDistance && Mathf.Abs(player.transform.position.y-transform.position.y)<1.6f;
    public bool EncounterMeleeLostRange {get;private set;}

    public void BeginEncounter(PlayerHealth target,BossHealth health)
    {
        externallySequenced=true;encounterHealth=health;maxHealth=health.maxHealth;
        StartBattle(target);dodgeChance=0;cycleDemonstration=false;
        CompletedEncounterCasts=0;SetWalking(false);
    }
    public bool CastEncounterSkill(int index,bool basicMelee=false)
    {
        if(!externallySequenced || !Active || IsDead || IsCasting || !player || player.IsDead)return false;
        if(index==2 && basicMelee && !EncounterMeleeInRange)return false;
        EncounterMeleeLostRange=false;
        SetWalking(false);
        if(TownArts && index!=9 && !TownArts.StartStroke(index,basicMelee))return false;
        SelectedSkill=Mathf.Clamp(index,0,TownArts?InkboundBrushArts.Library.Length-1:9);
        encounterBasicMelee=basicMelee;
        casting=true;elapsed=0;released=0;impactDone=false;aim=player.transform.position;
        slashVfx=-1;skillEffect=null;WaitingForPreview=false;previousTip=brush.brushTip.position;
        return true;
    }
    public void MoveInEncounter(Vector3 delta)
    {
        if(!Active || casting || SwordReeling)return;
        SetWalking(delta.sqrMagnitude>.00001f);Move(delta);
    }
    // The caller has already swept body clearance and sampled the actual street/bridge deck.
    internal void FollowStreet(Vector3 foot)
    {
        if(!Active||casting)return;
        SetWalking((foot-transform.position).sqrMagnitude>.000001f);
        transform.position=foot;
    }
    public void HoldForFinale()
    {
        Active=false;
        WaitingForPreview=false;
        CancelCast();
        SetWalking(false);
        brush.showcase=false;
    }
    public void EndEncounterDefeated(){if(!dying)BeginDeath();}
    void EncounterBrushStrike()
    {
        if(!EncounterMeleeInRange){EncounterMeleeLostRange=true;brush.ClearCombatPose();FinishCast();return;}
        const float segment=1.05f;float phase=elapsed/segment;int style=encounterStrikeStyle%5;
        brush.SetCombatPose(4+style,phase);
        if(phase>=.38f && slashVfx<0){slashVfx=0;CalligraphyMeleeEffects.Play(brush,style,inkMelee.vfxScale);}
        if(phase>=.38f && phase<.78f && released==0 &&
           CalligraphyPlayerHitGate.Touches(player,previousTip,brush.brushTip.position,inkMelee.hitRadius))
        {
            released=1;Vector3 d=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).normalized;
            EncounterMeleeContact?.Invoke(inkMelee.damage,d,brush.brushTip.position);
            ink.Burst(brush.brushTip.position,.7f,8);
        }
        if(phase>=1){encounterStrikeStyle++;FinishCast();}
    }
}
