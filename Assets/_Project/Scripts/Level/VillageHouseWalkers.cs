using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 空屋前面走動的村民（進漁村時自動生，不用重建場景）：三排房子、主街兩側各一個人（共 6 個），
/// 沿著房子正面和街道中間的那條線，一間一間走到空屋（沒有開門進得去的、不是跑腿任務那兩間）的門口，
/// 站一下、擦擦門前、蹦蹦跳跳，再走去下一間；走到最遠那間再走回來。
/// 那一邊空屋不到兩間的（第一排、中間那排的東邊只有茶屋、藥鋪、跑腿任務那間和一間空屋），
/// 改成沿著同一條線走到房子之間的空地站一站（掃地、看看街上），一樣走到最遠再走回來。
/// 模型複製村裡的村民（VillagerLooks.Spawn），衣服換顏色、高矮胖瘦也不一樣，對話照身分接上 VillageChatter 的話題。
/// 門口、路線上有東西擋著（攤子、桌子、別的村民站的位置）的房子跳過。
/// </summary>
public sealed class VillageHouseWalkers : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) Install(s); };
        Install(SceneManager.GetActiveScene());
    }

    static void Install(Scene s)
    {
        if (s.name != VillageReturn.VillageScene) return;
        foreach (var root in s.GetRootGameObjects()) if (root.GetComponent<VillageHouseWalkers>() != null) return;
        var go = new GameObject("VillageHouseWalkers");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<VillageHouseWalkers>();
    }

    struct Walker
    {
        public string name, speaker, row;
        public string[] sources;
        public int side;                 // 主街的西邊（-1）/ 東邊（+1）
        public Color clothes;
        public float height, width, speed;
        public NpcRoutine.Act doorAct;   // 在門口做什麼
        public float doorTime;
        public string[] guide, repeat;
    }

    static readonly string[] Woman = { "Walker_WaterCarrier", "Walker_Girl" };
    static readonly string[] Man = { "Walker_Fisher", "Walker_FishSeller", "Walker_Servant" };
    static readonly string[] Kid = { "Walker_Boy" };

    // 顏色避開跑腿任務的兩個人（第一排最西邊穿綠色、中間那排最東邊穿藍色），免得玩家認錯人
    static readonly Walker[] Walkers =
    {
        new Walker
        {
            name = "HouseWalker_Basket", speaker = "提菜籃的婦人", row = "Row_A", side = -1, sources = Woman,
            clothes = new Color(0.52f, 0.42f, 0.22f), height = 0.97f, width = 1.06f, speed = 1.05f, doorAct = NpcRoutine.Act.Stand, doorTime = 6f,
            guide = new[] { "剛從市場回來，今天的蘿蔔便宜。", "@籃子裡裝了什麼？", "蘿蔔、魚乾，還有一把蔥。晚上煮一鍋湯，給上工回來的人暖暖身子。" },
            repeat = new[] { "這排房子好幾間都空了，年輕人都搬去城裡了。" },
        },
        new Walker
        {
            name = "HouseWalker_Idle", speaker = "休漁的漁夫", row = "Row_B", side = 1, sources = Man,
            clothes = new Color(0.40f, 0.34f, 0.28f), height = 1.05f, width = 1f, speed = 1.15f, doorAct = NpcRoutine.Act.Stand, doorTime = 7f,
            guide = new[] { "這幾天浪大，船都拉上岸了。", "@不出海的時候做什麼？", "補補屋頂、劈點柴，到處走走。閒下來反而渾身不自在。" },
            repeat = new[] { "等風一停，我第一個出海。" },
        },
        new Walker
        {
            name = "HouseWalker_Visitor", speaker = "串門子的阿伯", row = "Row_B", side = -1, sources = Man,
            clothes = new Color(0.24f, 0.23f, 0.24f), height = 0.94f, width = 1.12f, speed = 0.85f, doorAct = NpcRoutine.Act.Stand, doorTime = 9f,
            guide = new[] { "我啊，每天就是東家坐坐、西家聊聊。", "@不用出海嗎？", "腰不行了，船交給兒子。現在換我顧家——顧別人的家，哈哈。" },
            repeat = new[] { "這間的主人去年搬走了，我還常來看看，免得屋頂漏水。" },
        },
        new Walker
        {
            name = "HouseWalker_Sweeper", speaker = "掃門口的大嬸", row = "Row_A", side = 1, sources = Woman,
            clothes = new Color(0.48f, 0.20f, 0.18f), height = 0.95f, width = 1.1f, speed = 1f, doorAct = NpcRoutine.Act.Wipe, doorTime = 8f,
            guide = new[] { "門口的落葉一天不掃，就堆得跟小山一樣。", "@這幾間房子沒人住嗎？", "主人家出遠門了，託我照看。房子空著也要掃，人回來的時候才住得下去。" },
            repeat = new[] { "掃把呢？……哎，又被孩子拿去當刀玩了，只好用手擦。" },
        },
        new Walker
        {
            name = "HouseWalker_Kid", speaker = "跑來跑去的孩子", row = "Row_C", side = -1, sources = Kid,
            clothes = new Color(0.58f, 0.42f, 0.20f), height = 0.92f, width = 1f, speed = 2.3f, doorAct = NpcRoutine.Act.Hop, doorTime = 4f,
            guide = new[] { "抓不到我！抓不到我！", "@你在跟誰玩？", "跟風玩！……其他人都被叫回去背書了，只剩我一個。" },
            repeat = new[] { "這間空房子裡有鬼喔！……騙你的，嘿嘿。" },
        },
        new Walker
        {
            name = "HouseWalker_Daughter", speaker = "回娘家的姑娘", row = "Row_C", side = 1, sources = Woman,
            clothes = new Color(0.62f, 0.34f, 0.42f), height = 1.02f, width = 0.94f, speed = 1.1f, doorAct = NpcRoutine.Act.Stand, doorTime = 7f,
            guide = new[] { "我嫁到山另一頭的鎮上，難得回來一趟。", "@村子變了嗎？", "房子還是那幾間，人倒是少了。小時候這條路上全是孩子跑來跑去的。" },
            repeat = new[] { "娘說我瘦了，硬要我多住幾天。" },
        },
    };

    const int MaxHouses = 4;
    /// <summary>門口站的位置：踏石外面（往街上）多少</summary>
    const float StandOut = 1.05f;
    /// <summary>走的那條線：門口站的位置再往街上多少</summary>
    const float LineOut = 1.6f;
    /// <summary>房子之間的空地多寬才在中間站一站（超過 SpotGap × 1.75 站兩個地方）</summary>
    const float SpotGap = 20f;

    Terrain terrain;
    /// <summary>這一個人的路線排不出來的原因（哪一間、被什麼擋住），寫進警告</summary>
    readonly List<string> why = new List<string>();
    Collider lastBlocker;
    /// <summary>站著不動的村民（攤販、跑腿任務的人）：空地上站的位置離他們遠一點</summary>
    readonly List<Vector3> standing = new List<Vector3>();

    struct Door
    {
        public Transform house;   // 空地：null
        public Vector3 stand, line;
        public float yaw;   // 面向房子（空地：面向街上）
    }

    void Start()
    {
        terrain = Terrain.activeTerrain;
        var skip = new HashSet<Transform>();
        // 跑腿任務的兩間（VillageErrands：第一排最西邊、中間那排最東邊）門口有人站著等
        var west = Farthest("Row_A", -1f);
        var east = Farthest("Row_B", 1f);
        if (west != null) skip.Add(west);
        if (east != null) skip.Add(east);
        var entries = FindObjectsByType<HouseEntryDoor>(FindObjectsInactive.Include);
        foreach (var npc in FindObjectsByType<MerchantNPC>())
            if (npc.GetComponent<NpcRoutine>() == null && npc.GetComponent<VillagerWalker>() == null) standing.Add(npc.transform.position);
        foreach (var w in Walkers)
        {
            why.Clear();
            var houseXs = new List<float>();
            var doors = Doors(w.row, w.side, skip, entries, houseXs, out float lineZ, out Vector3 front);
            var stops = Route(doors, w, houseXs, lineZ, front);
            if (stops == null)
            {
                Debug.LogWarning($"[VillageHouseWalkers] {w.row} {(w.side < 0 ? "西" : "東")}邊排不出兩個以上走得到的地方（門口站得下的空屋 {doors.Count} 間），{w.speaker} 不出現：{string.Join("；", why)}");
                continue;
            }
            VillagerLooks.Spawn(gameObject.scene, w.name, w.sources, w.speaker, stops, w.speed, w.clothes, w.height, w.width, w.guide, w.repeat);
        }
    }

    static Transform Farthest(string row, float sign)
    {
        var r = GameObject.Find(row);
        if (r == null) return null;
        Transform best = null;
        float bestX = float.NegativeInfinity;
        foreach (Transform c in r.transform)
        {
            if (!c.name.StartsWith("House_")) continue;
            float x = c.position.x * sign;
            if (x > bestX) { bestX = x; best = c; }
        }
        return best;
    }

    /// <summary>
    /// 這一排、主街這一邊的空屋門口（由主街往外排），站的位置被擋住的不算。
    /// houseXs 收這一邊每一間房子（含茶屋、跑腿任務那間）的 x，lineZ 是走的那條線（空屋一間都沒有時照全部房子的正面估）
    /// </summary>
    List<Door> Doors(string row, int side, HashSet<Transform> skip, HouseEntryDoor[] entries, List<float> houseXs, out float lineZ, out Vector3 rowFront)
    {
        var list = new List<Door>();
        lineZ = float.NaN;
        rowFront = Vector3.back;
        var r = GameObject.Find(row);
        if (r == null) return list;
        var guess = new List<float>();
        foreach (Transform h in r.transform)
        {
            if (!h.name.StartsWith("House_") || h.position.x * side < 0f) continue;
            Vector3 front = h.forward;   // 房子朝南：正面往街上
            front.y = 0f;
            front.Normalize();
            rowFront = front;
            Vector3 at = DoorStep(h);
            houseXs.Add(h.position.x);
            guess.Add((at + front * (StandOut + LineOut)).z);
            if (skip.Contains(h)) continue;
            // 開門進得去的（茶屋、藥鋪）門口擺著桌子、陶爐，有人進出：不去
            bool shop = false;
            foreach (var e in entries)
            {
                Vector3 d = e.transform.position - h.position;
                if (e.transform.IsChildOf(h) || Mathf.Abs(d.x) < 8f && Mathf.Abs(d.z) < 9f) { shop = true; break; }
            }
            if (shop) continue;
            Vector3 stand = at + front * StandOut;
            bool clear = false;
            for (int k = 0; k < 5 && !clear; k++)
            {
                stand.y = Ground(stand);
                clear = SpotClear(stand);
                if (!clear) stand += front * 0.3f;
            }
            if (!clear) { why.Add($"{h.name} 門口被 {Name(lastBlocker)} 擋住"); continue; }
            list.Add(new Door
            {
                house = h,
                stand = stand,
                line = stand + front * LineOut,
                yaw = Quaternion.LookRotation(-front).eulerAngles.y,
            });
        }
        list.Sort((a, b) => Mathf.Abs(a.stand.x).CompareTo(Mathf.Abs(b.stand.x)));
        guess.Sort();
        if (guess.Count > 0) lineZ = guess[guess.Count / 2];
        if (list.Count == 0) return list;
        // 走的線拉成一直線（同一排的正面在同一條線上；取中間值，個別踏石凸出來的不影響）
        var zs = new List<float>();
        foreach (var d in list) zs.Add(d.line.z);
        zs.Sort();
        lineZ = zs[zs.Count / 2];
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            d.line = new Vector3(d.line.x, 0f, lineZ);
            d.line.y = Ground(d.line);
            list[i] = d;
        }
        return list;
    }

    /// <summary>門口的踏石；沒有踏石就用門簾的位置、房子正面往外 7.6 m</summary>
    static Vector3 DoorStep(Transform h)
    {
        var step = h.Find("StoneStep_01");
        if (step != null) return step.position;
        var noren = h.Find("Noren");
        return h.TransformPoint(new Vector3(noren != null ? h.InverseTransformPoint(noren.position).x : 0f, 0f, 7.6f));
    }

    /// <summary>
    /// 房子之間的空地（線上）：寬過 SpotGap 的站中間，很寬的分成三等份站兩個地方。
    /// 被擋住的往旁邊挪 1.5 m、3 m 試試；離站著不動的村民 1.6 m 以內的不要
    /// </summary>
    List<Door> Spots(List<float> houseXs, float lineZ, Vector3 front)
    {
        var list = new List<Door>();
        if (float.IsNaN(lineZ) || houseXs.Count < 2) return list;
        houseXs.Sort((a, b) => Mathf.Abs(a).CompareTo(Mathf.Abs(b)));
        float yaw = Quaternion.LookRotation(front).eulerAngles.y;
        for (int i = 0; i + 1 < houseXs.Count; i++)
        {
            float a = houseXs[i], b = houseXs[i + 1], gap = Mathf.Abs(b - a);
            if (gap < SpotGap) continue;
            var at = gap < SpotGap * 1.75f ? new[] { 0.5f } : new[] { 1f / 3f, 2f / 3f };
            foreach (float f in at)
            {
                float x = Mathf.Lerp(a, b, f);
                bool ok = false;
                Vector3 p = default;
                foreach (float dx in new[] { 0f, 1.5f, -1.5f, 3f, -3f })
                {
                    p = new Vector3(x + dx, 0f, lineZ);
                    p.y = Ground(p);
                    if (SpotClear(p) && !NearStanding(p)) { ok = true; break; }
                }
                if (!ok) { why.Add($"x {x:0} 的空地被 {Name(lastBlocker)} 擋住"); continue; }
                list.Add(new Door { house = null, stand = p, line = p, yaw = yaw });
            }
        }
        return list;
    }

    bool NearStanding(Vector3 p)
    {
        foreach (var s in standing)
            if (new Vector2(s.x - p.x, s.z - p.z).sqrMagnitude < 1.6f * 1.6f) { lastBlocker = null; return true; }
        return false;
    }

    /// <summary>
    /// 路線：門口 → 走到線上 → 沿著線走到下一間 → 門口 → ……最遠那間之後沿著線走回第一間。
    /// 最多 MaxHouses 間，平均挑（第一間、最遠那間、中間的）；門口到街上走不通的（牆、攤子）就不去那間。
    /// 空屋不到兩間時加上房子之間的空地（站一站、掃一掃）。沿著線走過去走不通的那一個不去
    /// </summary>
    NpcRoutine.Stop[] Route(List<Door> doors, Walker w, List<float> houseXs, float lineZ, Vector3 front)
    {
        var cand = new List<Door>();
        int n = doors.Count;
        int want = Mathf.Min(MaxHouses, n);
        var idx = new List<int>();
        for (int i = 0; i < want; i++)
        {
            int k = want == 1 ? 0 : Mathf.RoundToInt(i * (n - 1f) / (want - 1f));
            if (!idx.Contains(k)) idx.Add(k);
        }
        foreach (int k in idx)
        {
            var d = doors[k];
            if (!PathClear(d.stand, d.line)) { why.Add($"{d.house.name} 門口到街上被 {Name(lastBlocker)} 擋住"); continue; }
            cand.Add(d);
        }
        if (cand.Count < 2)
        {
            cand.AddRange(Spots(houseXs, lineZ, front));
            cand.Sort((a, b) => Mathf.Abs(a.line.x).CompareTo(Mathf.Abs(b.line.x)));
        }
        var picked = new List<Door>();
        foreach (var d in cand)
        {
            if (picked.Count > 0 && !PathClear(picked[picked.Count - 1].line, d.line)) { why.Add($"{Label(picked[picked.Count - 1])} → {Label(d)} 的路上被 {Name(lastBlocker)} 擋住"); continue; }
            picked.Add(d);
        }
        if (picked.Count < 2) return null;
        var stops = new List<NpcRoutine.Stop>();
        for (int i = 0; i < picked.Count; i++)
        {
            var d = picked[i];
            bool door = d.house != null;
            if (i > 0 && door) stops.Add(Pass(d.line));
            // 每一間待的時間不一樣（看起來才不像照表走）
            float t = w.doorTime * (0.8f + 0.2f * ((i * 7 + w.name.Length) % 3));
            stops.Add(new NpcRoutine.Stop { position = d.stand, yaw = d.yaw, duration = t, act = w.doorAct });
            if (door) stops.Add(Pass(d.line));
        }
        // 最遠那間之後沿著線走回第一間的線上（不要從最遠那間斜斜地切回第一間的門口）
        stops.Add(Pass(picked[0].line));
        return stops.ToArray();
    }

    static string Label(Door d) => d.house != null ? d.house.name : $"x {d.line.x:0} 的空地";

    static NpcRoutine.Stop Pass(Vector3 at) => new NpcRoutine.Stop { position = at, yaw = 0f, duration = 0f, act = NpcRoutine.Act.Pass };

    /// <summary>地面：地形的高度；上面有路面、石板（不高過 0.4 m）就站在上面</summary>
    float Ground(Vector3 p)
    {
        float y = terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : p.y;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, y + 1.2f, p.z), Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            if (!Ignored(h.collider) && h.point.y <= y + 0.4f && h.point.y > y) y = h.point.y;
        return y;
    }

    static bool Ignored(Collider c) =>
        c == null || c.isTrigger || c is TerrainCollider || c is CharacterController
        || c.GetComponentInParent<MerchantNPC>() != null || c.GetComponentInParent<PlayerHealth>() != null;

    static string Name(Collider c) => c == null ? "?" : c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;

    /// <summary>
    /// 站在這裡會不會跟東西疊在一起：腰到頭（半徑 0.3 m），和腳邊（半徑 0.5 m、從腳底上面 3 cm 起：
    /// 房子的石基座、踏石、薄石板這種矮的東西，走到門口轉身、站開腳的時候腳才不會踩進去）。
    /// 腳底下踩著的那一層（頂面不高過腳底 4 cm）不算
    /// </summary>
    bool SpotClear(Vector3 p)
    {
        foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
            if (!Ignored(c)) { lastBlocker = c; return false; }
        foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.53f, p + Vector3.up * 0.6f, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            if (!Ignored(c) && c.bounds.max.y > p.y + 0.04f) { lastBlocker = c; return false; }
        return true;
    }

    /// <summary>a → b 走過去（半徑 0.28 m、膝蓋以上）會不會撞到東西</summary>
    bool PathClear(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        d.y = 0f;
        float len = d.magnitude;
        if (len < 0.05f) return true;
        Vector3 lo = a + Vector3.up * 0.55f, hi = a + Vector3.up * 1.5f;
        lo.y = hi.y - 0.95f;
        foreach (var h in Physics.CapsuleCastAll(lo, hi, 0.28f, d / len, len, ~0, QueryTriggerInteraction.Ignore))
        {
            if (Ignored(h.collider)) continue;
            // 起點就疊到的（distance 0）：照 OverlapCapsule 的結果，SpotClear 已經擋過
            if (h.distance <= 0f) continue;
            // 地面的起伏、低矮的石頭（膝蓋以下）NpcRoutine 自己會繞、會踏上去
            if (h.point.y < Mathf.Lerp(a.y, b.y, h.distance / len) + 0.45f) continue;
            lastBlocker = h.collider;
            return false;
        }
        return true;
    }
}
