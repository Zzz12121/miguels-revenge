using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 祠堂後面習武場的南牆（從祠堂兩個後牆角往東西接出去的圍牆，JapaneseVillageBuilder.BuildTrainingYard）：
/// 圍牆模型（Fence_200 / Fence_400）從擺放的那條線往村子那一側（-Z）有 1.09 m 厚，屋瓦再往外伸到 1.82 m，
/// 但碰撞只有一道看不見的高牆（Yard_SouthEast / Yard_SouthWest）立在那條線上（習武場那一面）。
/// 從祠堂旁邊走過去會先走進圍牆模型裡將近 1 m 才被擋住：身體陷進牆裡，鏡頭鑽進屋瓦。
///
/// 場景載入時沿著每一片南牆加碰撞（FenceColliders），擋在圍牆模型外面：
/// 牆身（地面到屋瓦下緣）照牆身的厚度，屋瓦那一段照屋瓦伸出去的寬度（鏡頭不會鑽進屋瓦）。
/// 原本的碰撞不動，不用重建場景。
///
/// 村長家的宅院（ChiefCompound，BuildChiefWall）是同一套圍牆，四面的牆身都往宅院外面伸，
/// 原本只有一道 0.5 m 的牆立在牆線上：從街上貼著牆走，身體一樣會陷進牆裡。四面都照同樣的方式加碰撞。
/// </summary>
public static class TrainingYardFenceFix
{
    // 量自 Fence_200_01 / Fence_400_01 的模型（擺放點往 -Z 是牆身；高度從擺放點算）
    const float BodyFront = 1.09f;   // 牆身往 -Z 多厚
    const float CapFront = 1.82f;    // 屋瓦往 -Z 伸多遠
    const float CapBack = 0.71f;     // 屋瓦往 +Z（習武場那一側）伸多遠
    const float CapBottom = 2.6f;    // 屋瓦下緣
    const float Top = 3.7f;          // 屋脊
    const float Skin = 0.04f;        // 碰撞比模型多一點點，模型的表面不會跟身體貼在一起閃
    const float CornerArmX = 2f;     // 轉角那片 L 形的另一段：牆線在擺放點 -X 多遠
    const float CornerArmLength = 2f; // 那一段往 +Z 伸多長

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
        // 習武場：只有南牆（祠堂兩側、村子那一邊）走得到；其他三面的牆身伸到習武場外面，碰不到
        FixWall("TrainingYard", southOnly: true);
        // 村長家的宅院：四面的牆身都往宅院外面（街上）伸，四面都要
        FixWall("ChiefCompound", southOnly: false);
        // 村長家前後兩座大門（Gate_400_01）：模型完全沒有碰撞，人和鏡頭都會穿過門柱、門邊的格子牆
        FixGates("ChiefCompound");
    }

    /// <summary>
    /// 大門的柱子和兩側的格子牆加碰撞（量自 Gate_400_01 的模型，座標是門的模型座標，地面在 y = -0.42）：
    /// 左右各一組主柱（前柱 + 門扇的框）、一根後柱、前後柱之間的格子牆。門洞（x -4.88 ~ -0.96）留空，
    /// 門檻那幾根橫木只有 0.3 m 高（離地 0.22 ~ 0.52 m），擋住的話走不過去，不加；屋頂太高碰不到，也不加。
    /// </summary>
    static void FixGates(string ownerName)
    {
        var ownerGo = GameObject.Find(ownerName);
        if (ownerGo == null) return;
        var wall = ownerGo.transform.Find("Wall");
        if (wall == null) return;
        foreach (Transform piece in wall)
        {
            if (!piece.name.StartsWith("Gate_400_01") || piece.Find("GateColliders") != null) continue;
            var holder = new GameObject("GateColliders");
            holder.layer = ownerGo.layer;
            holder.isStatic = true;
            holder.transform.SetParent(piece, false);   // 跟門同一個座標（縮放也跟著門）
            const float y0 = -0.6f, y1 = 4.2f;
            // 左邊：主柱、後柱、中間的格子牆
            Box(holder, -6.32f - Skin, -4.88f + Skin, y0, y1, -1.76f - Skin, -0.80f + Skin);
            Box(holder, -6.32f - Skin, -5.76f + Skin, y0, y1, -3.04f - Skin, -2.56f + Skin);
            Box(holder, -6.14f, -5.86f, y0, y1, -2.60f, -1.72f);
            // 右邊
            Box(holder, -0.96f - Skin, 0.56f + Skin, y0, y1, -1.76f - Skin, -0.88f + Skin);
            Box(holder, -0.08f - Skin, 0.56f + Skin, y0, y1, -3.04f - Skin, -2.56f + Skin);
            Box(holder, 0.10f, 0.38f, y0, y1, -2.60f, -1.72f);
        }
    }

    static void FixWall(string ownerName, bool southOnly)
    {
        var ownerGo = GameObject.Find(ownerName);   // 只有漁村有
        if (ownerGo == null) return;
        var owner = ownerGo.transform;
        var wall = owner.Find("Wall");
        if (wall == null || owner.Find("FenceColliders") != null) return;

        var root = new GameObject("FenceColliders");
        root.transform.SetParent(owner, false);
        root.layer = ownerGo.layer;
        root.isStatic = true;
        int count = 0;
        foreach (Transform piece in wall)
        {
            if (!piece.name.StartsWith("Fence_")) continue;
            if (southOnly)
            {
                // 沒轉向的那幾片：牆身往 -Z
                Quaternion rel = Quaternion.Inverse(owner.rotation) * piece.rotation;
                if (Mathf.Abs(Mathf.DeltaAngle(rel.eulerAngles.y, 0f)) > 1f) continue;
            }
            count += AddPiece(root.transform, piece);
        }
        if (count == 0) Object.Destroy(root);
    }

    /// <summary>
    /// 一片圍牆的碰撞：放在跟這片牆同方向的子物件上（擺放點往 -Z 是牆身）。
    /// 轉角那片（Fence_400_02）是 L 形：沿著牆的那一段之外，另一頭（-X 那一端）還有一段 2 m 沿著隔壁那一面往 +Z 伸，牆身一樣往外 1.09 m。
    /// </summary>
    static int AddPiece(Transform root, Transform piece)
    {
        var renderers = piece.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0;
        var holder = new GameObject(piece.name);
        holder.layer = root.gameObject.layer;
        holder.isStatic = true;
        var t = holder.transform;
        t.SetParent(root, false);
        t.SetPositionAndRotation(piece.position, piece.rotation);

        // 牆的左右兩端：模型的外框（轉到這片牆的座標）
        float xMin = float.MaxValue, xMax = float.MinValue;
        foreach (var r in renderers)
        {
            var b = r.bounds;
            foreach (float x in new[] { b.min.x, b.max.x })
                foreach (float z in new[] { b.min.z, b.max.z })
                {
                    float lx = t.InverseTransformPoint(new Vector3(x, b.center.y, z)).x;
                    xMin = Mathf.Min(xMin, lx);
                    xMax = Mathf.Max(xMax, lx);
                }
        }
        Vector3 s = piece.lossyScale, hs = t.lossyScale;
        float sx = s.x / hs.x, sy = s.y / hs.y, sz = s.z / hs.z;
        // 牆身：從地面下一點到屋瓦下緣
        Box(holder, xMin, xMax, -1f, CapBottom * sy, -BodyFront * sz - Skin, Skin);
        // 屋瓦：前後伸出去的那一段
        Box(holder, xMin, xMax, CapBottom * sy, Top * sy, -CapFront * sz - Skin, CapBack * sz + Skin);
        int count = 2;
        if (piece.name.StartsWith("Fence_400_02"))
        {
            // L 形的另一段：牆線在 x = -2，牆身往 -X 伸 1.09 m，從 z = 0 往 +Z 伸 2 m
            float line = -CornerArmX * sx;
            Box(holder, line - BodyFront * sx - Skin, line + Skin, -1f, CapBottom * sy, 0f, CornerArmLength * sz + Skin);
            Box(holder, line - CapFront * sx - Skin, line + CapBack * sx + Skin, CapBottom * sy, Top * sy, 0f, CornerArmLength * sz + Skin);
            count += 2;
        }
        return count;
    }

    static void Box(GameObject holder, float x0, float x1, float y0, float y1, float z0, float z1)
    {
        var c = holder.AddComponent<BoxCollider>();
        c.center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
        c.size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
    }
}
