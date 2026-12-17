using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>One physical pickup per journey. The checkpoint flag survives a reload of the level-entry inventory.</summary>
public sealed class UnknownScrollPickup : MonoBehaviour
{
    public const string Item = "UnknownScroll";
    public const string Title = "無名卷軸";
    public const string Description = "該用的時候你就知道了。";
    const string Picked = "ink.scroll.carried";
    static UnknownScrollPickup current;
    public static UnknownScrollPickup Current => current;
    PlayerHealth owner;
    Transform model;
    Vector3 rest;
    float born;
    bool collected;
    Quaternion rotation;
    Camera view;
    InkStripBatch wash;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() => current = null;

    public static bool Has(PlayerHealth p) => p && p.TryGetComponent<PlayerInventory>(out var bag) && bag.GetResource(Item) > 0;

    public static void RestoreCheckpoint(GameObject player)
    {
        if (!player || !StoryProgress.Has(Picked)) return;
        if (!player.TryGetComponent<PlayerInventory>(out var inv)) inv = player.AddComponent<PlayerInventory>();
        int count = inv.GetResource(Item);
        if (count != 1) inv.AddResource(Item, 1-count);
    }

    internal static bool Spend(PlayerHealth p)
    {
        if (!Has(p) || !p.GetComponent<PlayerInventory>().ConsumeResource(Item,1)) return false;
        StoryProgress.Current.flags?.Remove(Picked);
        return true;
    }

    // Offer a physical return at the entrance. On awakening, move a missed pickup into reach.
    public static void OfferAtFeet(PlayerHealth p, bool recall)
    {
        if (!p || p.IsDead || Has(p)) return;
        if (current && current.gameObject.scene == p.gameObject.scene)
        {
            if (recall && (current.rest-p.transform.position).sqrMagnitude > 2.25f) current.Place(p);
            return;
        }
        var go = new GameObject(Title);
        SceneManager.MoveGameObjectToScene(go,p.gameObject.scene);
        current=go.AddComponent<UnknownScrollPickup>();
        current.owner=p;
        var asset=Resources.Load<GameObject>("FinalChapter/BoundScroll");
        if (asset) current.model=Instantiate(asset,go.transform,false).transform;
        current.Place(p);
    }

    void Place(PlayerHealth p)
    {
        born=Time.time;
        var feet=p.transform.position;
        feet.y=p.FeetY;
        rest=feet;
        var aim=Camera.main?Camera.main.transform.forward:p.transform.forward;
        aim=Vector3.ProjectOnPlane(aim,Vector3.up).normalized;
        if (aim.sqrMagnitude < .1f) aim=Vector3.forward;
        rotation=Quaternion.LookRotation(aim)*Quaternion.Euler(0,-25,0);
        bool town=p.gameObject.scene.name==InkboundTownJourney.Scene;
        for (int i=0;i<12;i++)
        {
            var d=Quaternion.Euler(0,22+i*137.5f,0)*aim;
            var test=feet+d*(i<6?1.28f:.65f);
            if (!Physics.Raycast(test+Vector3.up*.8f,Vector3.down,out var surface,1.5f,~0,QueryTriggerInteraction.Ignore)
                || surface.normal.y<.7f || surface.transform.IsChildOf(p.transform)) continue;
            if (town && !NavMesh.SamplePosition(surface.point,out _,.45f,NavMesh.AllAreas)) continue;
            if (Physics.Linecast(feet+Vector3.up*.75f,surface.point+Vector3.up*.22f,out var hit,~0,QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(p.transform)) continue;
            rest=surface.point;
            break;
        }
        transform.position=rest;
        view=Camera.main;
        wash??=new InkStripBatch(transform,"無名卷軸 • 松煙",1388,1);
        Animate();
        GameAudio.Play("SFX/RPG/cloth2",rest,.35f,.95f,.06f,.65f);
    }

    void Animate()
    {
        if (!model) return;
        float t=Time.time-born;
        float a=Mathf.Clamp01(t/.85f);
        float arc=.78f*(1-a*a)+.36f*Mathf.Sin(Mathf.PI*a);
        model.localPosition=Vector3.up*(.048f+arc+Mathf.Max(0,Mathf.Sin((t-.85f)*14))*Mathf.Clamp01(1-(t-.85f)*4)*.09f);
        model.localRotation=rotation*Quaternion.Euler(0,260*(1-a)*(1-a),-9*(1-a));
        if(t>2.1f){wash?.Hide();return;}
        if(!view)view=Camera.main;
        if(!view||wash==null)return;
        wash.Begin(view);
        var root=rest+Vector3.up*.027f;
        float u=InkGesture.Gate(t,.66f,1.71f);
        float strength=InkGesture.Pulse(t,.411f,.921f,1.119f,1.978f);
        for(int j=0;j<3;j++)
        {
            InkGesture.Arc(wash,root,Vector3.forward,Vector3.right,j*120-37*u,112,.13f+.361f*u,
                .056f,InkGesture.Soot(strength*.42f),.39f*j,.018f,0,InkStripBatch.Stroke,36);
            float f=Mathf.Clamp01((t-.38f-j*.148f)*.826f);
            Vector3 drift=Quaternion.Euler(0,j*124f-t*90,0)*Vector3.forward;
            wash.Billow(root+Vector3.up*(.091f+.213f*f)+drift*.193f,.234f,.153f,t+j,
                InkGesture.Soot(.467f*Mathf.Sin(Mathf.PI*f)),new Vector4(InkStripBatch.Cloud,j*.243f,f,t));
        }
        wash.Submit();
    }

    void Update()
    {
        if (!owner || collected || Has(owner)) { Destroy(gameObject); return; }
        Animate();
        if (owner.IsDead || Time.time-born < .55f || GameUI.OverlayOpen || Time.timeScale<=0) return;
        Vector3 delta=rest-owner.transform.position;
        delta.y=0;
        if (delta.sqrMagnitude>5.76f || Mathf.Abs(rest.y-owner.FeetY)>1.15f) return;
        InteractPrompt.Offer(this,delta.magnitude,"撿起　"+Title);
        if (!InteractPrompt.Pressed(this)) return;
        if (!owner.TryGetComponent<PlayerItems>(out var items)) return;
        collected=true;
        items.Add(Item,1);
        StoryProgress.Set(Picked);
        InputBindings.SuppressActionsThisFrame();
        ItemToast.Show(Title,0,Description);
        GameAudio.Play("SFX/RPG/bookOpen",owner.transform.position,.58f,1.08f,.03f,0);
        if (GameManager.Instance && !GameManager.Instance.IsLoading) GameManager.Instance.SaveGame("拾得"+Title);
        Destroy(gameObject);
    }

    void OnDestroy() { wash?.Dispose(); if (current==this) current=null; }
}
