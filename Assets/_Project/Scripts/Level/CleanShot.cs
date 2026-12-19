using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 畫面停住的特寫（黑龍暴怒）：把停在半空中的東西先藏起來，畫面上只留主角。
///   - people：玩家、同伴、還沒沉回海裡的殭屍……整個人連武器一起藏
///   - 附近（radius 內）的粒子、拖尾、線條特效，還在飛的箭：時間停著會定格在半空中
///   - keep（龍自己）和雨（VillageStorm）不藏；之後才產生的東西（龍噴的火、震出來的殭屍）不受影響
/// 每幀再藏一次：武器的腳本每幀會自己把網格打開。Destroy 這個元件 = 全部照原本的樣子放回來。
/// </summary>
[DefaultExecutionOrder(32640)]   // PlayerWeaponPresenter、PlayerLoadout 之後，WeaponForgeGlow（看得到武器才畫光）之前
public sealed class CleanShot : MonoBehaviour
{
    readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();

    public static CleanShot Begin(GameObject host, Transform keep, Vector3 center, float radius, IEnumerable<Transform> people)
    {
        var shot = host.AddComponent<CleanShot>();
        foreach (var p in people)
            if (p != null) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) shot.Add(r, keep);
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if ((r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                && (r.transform.position - center).sqrMagnitude < radius * radius && r.GetComponentInParent<VillageStorm>() == null) shot.Add(r, keep);
        foreach (var arrow in FindObjectsByType<PlayerArrow>(FindObjectsSortMode.None))
            foreach (var r in arrow.GetComponentsInChildren<Renderer>(true)) shot.Add(r, keep);
        shot.LateUpdate();
        return shot;
    }

    void Add(Renderer r, Transform keep)
    {
        if (r == null || hidden.ContainsKey(r) || (keep != null && r.transform.IsChildOf(keep))) return;
        hidden.Add(r, r.forceRenderingOff);
    }

    void LateUpdate()
    {
        foreach (var r in hidden.Keys) if (r != null) r.forceRenderingOff = true;
    }

    void OnDisable()
    {
        foreach (var p in hidden) if (p.Key != null) p.Key.forceRenderingOff = p.Value;
        hidden.Clear();
    }
}
