using UnityEngine;

/// <summary>Uses existing damage/defence, only throttles ordinary stagger from this boss.</summary>
public sealed class CalligraphyPlayerHitGate : MonoBehaviour
{
    public static bool DeliveringPaintingDamage {get;private set;}
    public float minimumStunInterval=.35f;
    float nextStun;
    int hitSequence;
    static readonly Collider[] sweepHits=new Collider[32];
    public static bool Touches(PlayerHealth player,Vector3 from,Vector3 to,float radius)
    {
        int n=Physics.OverlapCapsuleNonAlloc(from,to,radius,sweepHits,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<n;i++)if(sweepHits[i].GetComponentInParent<PlayerHealth>()==player)return true;
        return false;
    }
    public static bool Hit(PlayerHealth player,float damage,Vector3 impulse,string reason,Vector3? contact=null,
        CalligraphyPlayerControl.Reaction reaction=CalligraphyPlayerControl.Reaction.None,float controlSeconds=1,Vector2? launch=null,Transform source=null,Transform feedbackParent=null,bool allowOrdinaryStun=true)
    {
        if(!player || player.IsDead)return false;
        if(CalligraphyPaintingWorld.BlocksTether && (!source || !CalligraphyWorldIsolation.Allows(source)))return false;
        var gate=player.GetComponent<CalligraphyPlayerHitGate>()??player.gameObject.AddComponent<CalligraphyPlayerHitGate>();
        var controller=player.GetComponent<ThirdPersonController>();
        bool controlled=(controller && (controller.ActionsLocked || controller.IsStunned || controller.IsBallistic)) || (player.GetComponent<TetherThrownMotion>()?.IsActive??false);
        bool stun=allowOrdinaryStun && reaction==CalligraphyPlayerControl.Reaction.None && !controlled && Time.time>=gate.nextStun;
        // 巨筆重砸（跳砸）的強力擊飛：改用玩家原本的「被打飛」受擊姿勢（空中蜷縮 → 仰躺 → 爬起來），
        // 整段都是被打到的樣子；原本的 CalligraphyPlayerControl 會切成 Idle 站姿，落地後站直僵住一段時間。
        bool knockFlying=reaction==CalligraphyPlayerControl.Reaction.StrongLaunch && !controlled && Time.time>=gate.nextStun;
        Vector2 knockSpeed=launch??new Vector2(9,7);
        Vector3 flat=Vector3.ProjectOnPlane(impulse,Vector3.up);
        Vector3 knockVector=(flat.sqrMagnitude>.0001f?flat.normalized:-player.transform.forward)*knockSpeed.x+Vector3.up*knockSpeed.y;
        float before=player.Health;
        bool actual=false;System.Action<float> receipt=a=>actual|=a>0;
        player.OnDamaged+=receipt;
        bool previousDelivery=DeliveringPaintingDamage;DeliveringPaintingDamage=true;
        try
        {
            if(knockFlying)player.TakeDamage(damage,knockVector,false,reason,true,PlayerHitReaction.KnockedFlying);
            else player.TakeDamage(damage,controlled?Vector3.zero:impulse,false,reason,stun);
        }
        finally{DeliveringPaintingDamage=previousDelivery;player.OnDamaged-=receipt;}
        actual|=player.Health<before;
        if(!actual)return false;
        if(actual && stun)gate.nextStun=Time.time+gate.minimumStunInterval;
        if(knockFlying)gate.nextStun=Time.time+controlSeconds+.45f;
        else if(reaction!=CalligraphyPlayerControl.Reaction.None && !controlled && Time.time>=gate.nextStun)
        {
            var control=player.GetComponent<CalligraphyPlayerControl>()??player.gameObject.AddComponent<CalligraphyPlayerControl>();
            if(control.Apply(reaction,controlSeconds,impulse,launch))gate.nextStun=Time.time+controlSeconds+.45f;
        }
        var bath=InkboundSumi.At(player);
        if(bath && !(player.TryGetComponent<PlayerCombat>(out var guard) && guard.LastHitGuarded))
        {
            // Preserve the actual hit receipt and stun. A small split of paper and dye
            // replaces three bright magic flashes in this scene.
            var point=contact??CalligraphyBossCombat.Abdomen(player);
            var direction=impulse.sqrMagnitude>.001f?impulse.normalized:-player.transform.forward;
            bath.Emit(point,direction*4+Vector3.up,.86f,.31f,true);
            bath.Emit(point,-direction*2+Vector3.up*2,.77f,.41f);
            bath.Emit(point,direction,.95f,.39f,false,true);
            InkFoley.Wet(point,Mathf.Clamp(damage*.059f,.53f,1.54f));
            return true;
        }
        var library=CalligraphyVfxLibrary.Current;
        if(library)
        {
            Vector3 direction=impulse.sqrMagnitude>.001f?impulse.normalized:-player.transform.forward;
            var cc=player.GetComponent<CharacterController>();
            Vector3 at=contact??(cc?cc.ClosestPoint(player.transform.position+Vector3.up-direction):player.transform.position+Vector3.up);
            if(cc)at=cc.ClosestPoint(at);
            Quaternion rotation=Quaternion.LookRotation(direction);
            Transform parent=feedbackParent?feedbackParent:CalligraphyPaintingWorld.BlocksTether && source?source.parent:null;
            CalligraphyVfxLibrary.Play((gate.hitSequence++%2==0)?library.novaLight:library.novaHeavy,at,rotation,.55f,1.5f,0,parent);
            CalligraphyVfxLibrary.Play(library.impact,at,rotation,.45f,1.5f,0,parent);
            CalligraphyVfxLibrary.Play(library.cone,at,rotation,.45f,1.5f,0,parent);
        }
        return true;
    }
}
