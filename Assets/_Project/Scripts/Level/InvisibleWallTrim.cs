using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 漁村的空氣牆改成跟看得到的東西一樣高（場景載入時自動改，不用重建場景；Builder 也改了，重建之後一樣）：
///
///   習武場（祠堂後面，TrainingYard）：四面的看不見的牆（Yard_North / East / West / SouthEast / SouthWest）原本 90 m 高，
///     跳不過、拉索也飛不進去；改成只到圍牆屋瓦的頂端（量圍牆模型的高度）：走路照樣被圍牆擋住，跳得過去、拉索飛得過去。
///     祠堂屋頂上方那一道（Yard_OverShrine）整個拿掉。
///
///   棧橋：兩側、盡頭的看不見的高牆（Pier_East / Pier_West / Pier_End）拿掉，棧橋邊緣沒有欄杆，走出去就掉進海裡。
///     掉進深水（比橋面低 2.2 m，還沒到摔死的高度 PlayerHealth.killY）就把人放回棧橋上離掉下去最近的地方（PierFallRescue）。
///
///   岸邊（Bounds/Shore_0～59，離海岸線 12 m、150 m 高）：還是擋著人，但箭、準心、鎖定、鏡頭都穿得過去（ArrowPassThrough），
///     不然海上的黑龍射不到。箭落在牆外的海裡會被沖回岸邊（BeyondShore，ArrowPickup 用），撿得回來。
/// </summary>
public static class InvisibleWallTrim
{
    static readonly string[] YardWalls = { "Yard_North", "Yard_East", "Yard_West", "Yard_SouthEast", "Yard_SouthWest" };
    static readonly string[] PierWalls = { "Pier_East", "Pier_West", "Pier_End" };
    const float FenceFallbackHeight = 1.9f;   // 量不到圍牆模型時：屋瓦大約在地面上 1.82 m

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Apply();
    }

    static void OnLoaded(Scene s, LoadSceneMode m) => Apply();

    static void Apply()
    {
        OpenShore();
        TrimYard();
        TrimPier();
    }

    // ---------------- 岸邊 ----------------

    const float ShoreWallOut = 12f;   // JapaneseVillageBuilder.WadingDepth：牆在海岸線外 12 m
    static Transform shoreRoot;

    /// <summary>岸邊的隱形牆：只擋人</summary>
    static void OpenShore()
    {
        var bounds = GameObject.Find("Bounds");
        if (bounds == null) return;
        foreach (Transform t in bounds.transform)
        {
            if (!t.name.StartsWith("Shore_") || t.GetComponent<Collider>() == null) continue;
            shoreRoot = bounds.transform;
            var pass = t.GetComponent<ArrowPassThrough>();
            if (pass == null) pass = t.gameObject.AddComponent<ArrowPassThrough>();
            pass.mapEdge = true;
        }
    }

    /// <summary>海岸線（跟 JapaneseVillageBuilder.ShoreZ 一樣）：z 小於這個值就是海</summary>
    static float ShoreZ(float x) => -70f + 9f * Mathf.Sin(x * 0.018f + 0.6f) + 4f * Mathf.Sin(x * 0.05f + 1.1f);

    /// <summary>at 在岸邊隱形牆外面的海裡（人走不到）：washed = 同一段海岸、水邊走得到的位置上方</summary>
    public static bool BeyondShore(Vector3 at, out Vector3 washed)
    {
        washed = at;
        if (shoreRoot == null || at.y > 0.3f) return false;   // 海面是 y = 0；棧橋、船上的不算
        if (at.z > ShoreZ(at.x) - ShoreWallOut + 1f) return false;
        float x = Mathf.Clamp(at.x, -165f, 165f);
        washed = new Vector3(x, 1f, ShoreZ(x) - Random.Range(0.5f, 3f));
        return true;
    }

    // ---------------- 習武場 ----------------

    static void TrimYard()
    {
        var yardGo = GameObject.Find("TrainingYard");
        if (yardGo == null) return;
        var yard = yardGo.transform;

        // 圍牆的頂端（屋瓦最高的地方）
        float top = float.NegativeInfinity;
        var wall = yard.Find("Wall");
        if (wall != null)
            foreach (var r in wall.GetComponentsInChildren<Renderer>())   // Wall 底下只有圍牆
                top = Mathf.Max(top, r.bounds.max.y);

        foreach (var name in YardWalls)
        {
            var t = FindDeep(yard, name);
            var box = t != null ? t.GetComponent<BoxCollider>() : null;
            if (box == null) continue;
            // 牆的底（世界座標）：維持原本的底，只把頂降下來
            Vector3 lossy = t.lossyScale;
            float sy = Mathf.Abs(lossy.y) > 1e-4f ? lossy.y : 1f;
            float bottom = t.TransformPoint(box.center - Vector3.up * box.size.y * 0.5f).y;
            float wantTop = float.IsNegativeInfinity(top) ? bottom + 2f + FenceFallbackHeight : top + 0.05f;
            float currentTop = t.TransformPoint(box.center + Vector3.up * box.size.y * 0.5f).y;
            if (currentTop <= wantTop + 0.01f) continue;   // 已經改過 / Builder 已經做成這個高度
            float height = Mathf.Max(0.5f, wantTop - bottom);
            Vector3 size = box.size, center = box.center;
            size.y = height / sy;
            // center 是本地座標：底不動
            float bottomLocal = center.y - box.size.y * 0.5f;
            center.y = bottomLocal + size.y * 0.5f;
            box.size = size;
            box.center = center;
        }

        var over = FindDeep(yard, "Yard_OverShrine");
        if (over != null) foreach (var c in over.GetComponents<Collider>()) c.enabled = false;
    }

    // ---------------- 棧橋 ----------------

    static void TrimPier()
    {
        var pier = GameObject.Find("Pier");   // 棧橋的根物件：靠岸那一頭、橋面的高度，往南（-z）伸進海裡
        if (pier == null) return;
        foreach (var name in PierWalls)
        {
            var go = GameObject.Find(name);
            if (go != null) foreach (var c in go.GetComponents<Collider>()) c.enabled = false;
        }
        var deck = pier.GetComponent<BoxCollider>();
        if (deck != null && pier.GetComponent<PierFallRescue>() == null)
            pier.AddComponent<PierFallRescue>().deck = deck;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var f = FindDeep(c, name);
            if (f != null) return f;
        }
        return null;
    }
}

/// <summary>
/// 從棧橋掉進海裡（棧橋附近、比橋面低 2.2 m）：放回棧橋上離掉下去最近的地方（橋面中間那條線上），
/// 水花、落水聲，鏡頭跟著拉回來。比摔死的高度（PlayerHealth.killY = -8）早很多，不會被當成掉下去摔死。
/// </summary>
public class PierFallRescue : MonoBehaviour
{
    public BoxCollider deck;
    const float Below = 2.2f;     // 比橋面低這麼多就算掉進海裡（岸邊涉水不算：淺水區的人比這個高）
    const float Margin = 10f;     // 棧橋左右、盡頭外面多遠以內掉下去的都算
    PlayerHealth player;
    float nextFind;

    void Update()
    {
        if (deck == null) return;
        if (player == null)
        {
            if (Time.unscaledTime < nextFind) return;
            nextFind = Time.unscaledTime + 1f;
            player = PlayerHealth.Find();
            if (player == null) return;
        }
        if (player.IsDead) return;
        Bounds b = deck.bounds;
        Vector3 p = player.transform.position;
        if (p.y > b.max.y - Below) return;
        if (p.x < b.min.x - Margin || p.x > b.max.x + Margin || p.z < b.min.z - Margin || p.z > b.max.z) return;
        if (p.y < player.killY) return;   // 已經掉到摔死的高度（PlayerHealth 會處理）

        Vector3 at = new Vector3(b.center.x, b.max.y + 1.05f, Mathf.Clamp(p.z, b.min.z + 1.5f, b.max.z - 1f));
        CombatVFX.Puff(new Vector3(p.x, b.max.y - 1.4f, p.z), Vector3.up, new Color(.85f, .92f, 1f, .7f), true);
        GameAudio.Play("SFX/Gen/jump_land_heavy", p, .7f, .8f, .05f, 1f, 25f);
        var marker = new GameObject("PierRescue").transform;
        Vector3 face = player.transform.forward; face.y = 0f;
        marker.SetPositionAndRotation(at, face.sqrMagnitude > .01f ? Quaternion.LookRotation(face.normalized) : player.transform.rotation);
        Residence.MovePlayer(player, marker);
        Destroy(marker.gameObject);
    }
}
