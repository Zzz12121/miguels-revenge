using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Opt-in continuation after the existing escape performance. Does not replace phase one.</summary>
public static class InkboundTownJourney
{
    public const string Scene="InkboundTown_Exploration";
    public static bool Pending {get;private set;}
    public static float MaximumHealth {get;private set;}
    public static float RemainingHealth {get;private set;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset(){Pending=false;SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        if(scene.name==Scene){Register();return;}
        Pending=false;
        if(!Application.CanStreamedLevelBeLoaded(Scene))return;
        foreach(var escape in Object.FindObjectsByType<DojoElderEscape>(FindObjectsInactive.Exclude))
            if(!escape.GetComponent<InkboundTownEntranceBridge>())escape.gameObject.AddComponent<InkboundTownEntranceBridge>();
    }
    public static void Carry(BossHealth health)
    {Register();Pending=true;MaximumHealth=health.maxHealth;RemainingHealth=Mathf.Max(1,health.Health);}
    internal static void ClearCarry() => Pending=false;
    public static void Register()
    {
        var manager=GameManager.Instance;if(!manager||manager.FindLevel(Scene)!=null)return;
        manager.storyLevels=(manager.storyLevels??System.Array.Empty<GameManager.Level>()).Concat(new[]{new GameManager.Level{sceneName=Scene,title="河鎮",music=""}}).ToArray();
    }
}

/// <summary>
/// 道士逃走後路上展開的那幅畫（走進去就是畫中河鎮）。照「一輪」的順序（BossRematch）要先去孤島打百足，
/// 所以道士逃進畫裡之後，畫先攤在地上，等玩家走近（VanishRadius 公尺內）才捲起來藏好；
/// 在畫那一帶（RevealRadius 公尺內）連按兩下 L 才會再出現（測試、捷徑用）。
/// </summary>
public sealed class InkboundTownEntranceBridge:MonoBehaviour
{
    const float RevealRadius=14f,DoubleTap=.45f,VanishRadius=7f;
    /// <summary>有沒有人用連按兩下 L 叫出畫</summary>
    public static bool AnyRevealed {get;private set;}
    /// <summary>道士逃走後那幅畫已經捲起來藏好了（玩家走近過）</summary>
    public static bool RolledUp {get;private set;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic(){AnyRevealed=false;RolledUp=false;}
    DojoElderEscape escape;Transform portal;bool loading,revealed;float unfurledAt,lastL=-10,rolledAt=-1;
    void Start(){escape=GetComponent<DojoElderEscape>();AnyRevealed=false;RolledUp=false;}
    void Update()
    {
        if(!escape||loading)return;
        if(!portal&&escape.Started&&escape.flightPath!=null&&escape.ReachedWaypoint>=escape.flightPath.Length-1)CreatePortal();
        float open=Mathf.SmoothStep(0,1,(Time.time-unfurledAt)/1.4f);
        // 道士逃進畫裡之後，畫捲起來（0.8 秒）藏好
        if(portal&&escape.Completed&&!revealed)
        {
            // 玩家走近了才捲起來
            if(rolledAt<0&&PlayerNear(VanishRadius)){rolledAt=Time.time;GameAudio.Play("SFX/RPG/cloth2",portal.position+Vector3.up*2,.8f,.7f,.05f,.8f,30f);}
            if(rolledAt<0){if(portal)portal.localScale=new Vector3(1,Mathf.Lerp(.015f,1,open),1);return;}
            float k=Mathf.Clamp01((Time.time-rolledAt)/.8f);
            open=Mathf.Min(open,1-Mathf.SmoothStep(0,1,k));
            if(k>=1&&portal.gameObject.activeSelf){portal.gameObject.SetActive(false);RolledUp=true;}
            WatchForReveal();
        }
        if(portal)portal.localScale=new Vector3(1,Mathf.Lerp(.015f,1,open),1);
        if(!escape.Completed||!portal||!revealed)return;
        var player=PlayerHealth.Find();
        float distance=player?Vector3.Distance(player.transform.position,portal.position):float.MaxValue;
        if(!player||player.IsDead||distance>3.4f)return;
        // 跟其他互動（對話、撿東西）同一個提示框：E / 手把 Y
        InteractPrompt.Offer(this,distance,"走入畫中的河鎮");
        if(InteractPrompt.Pressed(this))
        {
            loading=true;InkboundTownJourney.Carry(GetComponent<BossHealth>());
            if(GameManager.Instance)GameManager.Instance.LoadLevel(InkboundTownJourney.Scene);
            else SceneManager.LoadSceneAsync(InkboundTownJourney.Scene);
        }
    }
    bool PlayerNear(float radius)
    {
        var player=PlayerHealth.Find();
        if(!player||player.IsDead)return false;
        Vector3 d=player.transform.position-portal.position;d.y=0;
        return d.magnitude<=radius;
    }
    void WatchForReveal()
    {
        var kb=UnityEngine.InputSystem.Keyboard.current;
        if(kb==null||!kb.lKey.wasPressedThisFrame||GameUI.OverlayOpen||StoryDialogue.Active)return;
        var player=PlayerHealth.Find();
        if(!player||player.IsDead)return;
        Vector3 d=player.transform.position-portal.position;d.y=0;
        if(d.magnitude>RevealRadius)return;
        if(Time.unscaledTime-lastL>DoubleTap){lastL=Time.unscaledTime;return;}
        // 連按兩下：畫重新展開
        revealed=AnyRevealed=true;portal.gameObject.SetActive(true);unfurledAt=Time.time;
        GameAudio.Play("SFX/RPG/cloth2",portal.position+Vector3.up*2,.8f,.8f,.05f,.8f,30f);
    }
    void CreatePortal()
    {
        portal=new GameObject("Unrolled painting - voluntary town entry").transform;
        var waypoint=escape.flightPath?.LastOrDefault(t=>t);
        Vector3 p=waypoint?waypoint.position:transform.position+transform.forward*6;
        var ground=Physics.RaycastAll(p+Vector3.up*.15f,Vector3.down,8,~0,QueryTriggerInteraction.Ignore).Where(h=>h.normal.y>.65f&&!h.collider.GetComponentInParent<PlayerHealth>()&&!h.transform.IsChildOf(transform)).OrderBy(h=>h.distance).FirstOrDefault();
        if(ground.collider)p=ground.point;
        Vector3 facing=PlayerHealth.Find()?PlayerHealth.Find().transform.position-p:-Vector3.forward;facing.y=0;if(facing.sqrMagnitude<.01f)facing=Vector3.back;
        portal.position=p;portal.rotation=Quaternion.LookRotation(facing);unfurledAt=Time.time;
        var material=Resources.Load<Material>("InkboundTown/M_IT_EntryScroll");
        for(int side=-1;side<=1;side+=2)
        {
            var pole=GameObject.CreatePrimitive(PrimitiveType.Cylinder);pole.name="Scroll roller";pole.transform.SetParent(portal,false);
            pole.transform.localPosition=new Vector3(0,side<0?.2f:3.8f,0);pole.transform.localRotation=Quaternion.Euler(0,0,90);pole.transform.localScale=new Vector3(.13f,1.55f,.13f);
            Object.Destroy(pole.GetComponent<Collider>());var roller=Resources.Load<Material>("InkboundTown/M_IT_EntryRoller");if(roller)pole.GetComponent<Renderer>().sharedMaterial=roller;
        }
        var sheet=GameObject.CreatePrimitive(PrimitiveType.Quad);sheet.name="Suspended ink painting";sheet.transform.SetParent(portal,false);sheet.transform.localPosition=Vector3.up*2;sheet.transform.localScale=new Vector3(2.8f,3.6f,1);Object.Destroy(sheet.GetComponent<Collider>());
        if(material)sheet.GetComponent<Renderer>().sharedMaterial=material;
    }
    void OnDestroy(){if(portal)Object.Destroy(portal.gameObject);}
}
