using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 漁村每間房子牆腳下那一圈石基座（StoneSlab_01，JapaneseVillageHouses.Skirt 沿著牆擺）：Garden 的石板模型本身沒有碰撞，
/// 房子的碰撞只蓋到靠牆的一小段（約 13%），石板往外伸出去的 1 m 多是空心的——走過去腳會陷進石頭裡。
/// 場景載入時每一塊加一個照石板外框的 BoxCollider（頂面往下收一點，天然石頭的頂不平），
/// 石板只高出地面十幾公分，角色的 stepOffset 跨得上去，走起來就是踩在石頭上。
/// 原本的碰撞不動，不用重建場景。
/// </summary>
public static class HouseStoneColliders
{
    // StoneSlab_01 的外框（Prefab 自己的座標，量自模型）：長 2 m（-X）、高 0.22 m、深 1.24 m（+Z）
    static readonly Vector3 SlabMin = new Vector3(-2f, 0f, 0f), SlabMax = new Vector3(0f, 0.22f, 1.24f);
    const float TopInset = 0.03f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Fix();
    }

    static void OnLoaded(Scene s, LoadSceneMode m) => Fix();

    static void Fix()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // 只有房子牆上的那一圈（Walls 底下）；已經有碰撞的不動
            if (!t.name.StartsWith("StoneSlab_01") || t.parent == null || t.parent.name != "Walls") continue;
            if (t.GetComponent<Collider>() != null) continue;
            var box = t.gameObject.AddComponent<BoxCollider>();
            Vector3 max = new Vector3(SlabMax.x, SlabMax.y - TopInset, SlabMax.z);
            box.center = (SlabMin + max) * 0.5f;
            box.size = max - SlabMin;
        }
    }
}
