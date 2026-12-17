using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 漁村西邊的農地（進漁村時自動蓋，不用重建場景）：
///   - 位置：三排房子的西側、西邊松林的東側那一塊平地（30 × 22 m，`PickSpot`），長邊南北向；四周一圈竹籬笆，
///     東邊（村子那一邊）留入口，正對著村子中間那條東西向街道的西端
///   - 田裡的座標：u 由南往北（0 ~ 30）、v 由東往西（0 ~ 22，入口那一邊是 0）；`FarmYaw` 把它轉到世界座標
///   - 南半邊是兩塊水田（田埂圍起來、底下是泥、上面一層水）：靠入口那塊插滿了秧，西邊那塊只插了西半邊（農婦正在插）。
///     地是南低北高，水田的田底一樣平，低的那一邊田埂比較高、外面斜斜地堆成土坡（有碰撞，走得上去）
///   - 中間一條東西向的小路從入口通到西邊；北半邊是旱田：一條條南北向的田壟，由東（入口）往西是高麗菜、剛翻好的空壟、紅蘿蔔、甜菜、南瓜、玉米
///   - 水田西邊一座曬稻的竹架（稻束倒掛在橫竿上），旁邊兩堆稻草；入口旁一個水桶
///   - 作物、稻束是 Quaternius 的 Lowpoly Crops Pack（CC0），泥土貼圖是 ambientCG 的 Ground048 / Ground036（CC0），
///     放在 Resources/Farm（來源寫在 Resources/Farm/CREDITS_farm.txt）。找不到 CC0 的稻草人，所以不放稻草人
///   - 四個農夫（複製村民的模型、換了衣服的顏色和高矮胖瘦，NpcRoutine 照表做事）：老農夫和種菜的阿伯在空壟上鋤地、蹲著看菜，插秧的農婦在西邊的水田插秧，
///     拔草的農家少年蹲在田溝裡拔草。站的位置都在田溝 / 空壟 / 小路上，走的路線沿著田溝和小路，不會穿過作物
///   - 可以幫忙：老農夫「幫忙收菜」（插著小紅旗的六顆高麗菜，走過去按互動鍵割下來，收完給錢）、
///     插秧的農婦「幫忙插秧」（小路邊插著竹籤的六個位置，按互動鍵插下秧苗，插完送草藥）。每次進村子各能幫一次；
///     第一次對話就問要不要幫忙，做法只在第一次答應時講（記在存檔）
/// 籬笆、田埂、水田的地面、曬稻架有碰撞；作物沒有。
/// </summary>
public sealed class VillageFarm : MonoBehaviour
{
    const float SizeX = 30f, SizeZ = 22f;
    // 田裡的配置（公尺）：u = 從南邊算起（往北）、v = 從東邊的入口那一面算起（往西）。FarmYaw 轉成世界座標
    const float PaddyU0 = 0.6f, PaddyU1 = 13.4f;      // 水田（南半邊）
    const float PathU0 = 13.4f, PathU1 = 15.6f;       // 中間東西向的小路（入口在東邊）
    const float PathU = 15f;                          // 農夫在小路上走的那一條線
    const float VegU0 = 15.6f, VegU1 = 29.4f;         // 旱田（北半邊）
    const float FieldV0 = 0.6f, FieldV1 = 21.4f;
    const float RidgeGap = 1.3f, RidgeHeight = 0.17f; // 田壟的間距、高度
    const float Bund = 0.45f, BundHeight = 0.2f;      // 田埂的寬度、比田底高多少
    const float WaterDepth = 0.07f;
    const float FenceMargin = 0.6f;
    const float PlantedFromV = 15.4f;                 // 西邊的水田（PaddyNorth）：這裡以西插好了秧
    const float RackV = 20.1f;                        // 曬稻架
    // Rect 的 x = u、y = v。名字照 v 的方向取：PaddySouth = v 小（靠入口、東邊）、PaddyNorth = v 大（西邊）
    static readonly Rect PaddySouth = Rect.MinMaxRect(PaddyU0, FieldV0, PaddyU1, 10.4f);
    static readonly Rect PaddyNorth = Rect.MinMaxRect(PaddyU0, 11.0f, PaddyU1, 18.4f);

    /// <summary>每條田壟種什麼（v 由小到大 = 由東邊的入口往西；每條壟南北向）：L 高麗菜、- 剛翻好的空壟、C 紅蘿蔔、B 甜菜、P 南瓜、K 玉米</summary>
    const string Rows = "LLL--CCCBBPPPKKK";

    public const string HarvestToldFlag = "farm.harvest.told", PlantToldFlag = "farm.plant.told";
    const int HarvestReward = 60, PlantReward = 2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) Install(s); };
        Install(SceneManager.GetActiveScene());
    }

    static void Install(Scene s)
    {
        if (s.name != VillageReturn.VillageScene) return;
        foreach (var root in s.GetRootGameObjects()) if (root.GetComponent<VillageFarm>() != null) return;
        var go = new GameObject("VillageFarm");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<VillageFarm>();
    }

    /// <summary>田的方向：-90° = u 軸朝北、v 軸朝西（入口在東邊）</summary>
    const float FarmYaw = -90f;
    /// <summary>最想放的位置（u = 0、v = 0 那個角的世界 x、z）：入口正對村子中間那條街（z ≈ 20）的西端，東邊離房子 2.5 m、西邊離松樹 2.5 m</summary>
    static readonly Vector2 PreferredOrigin = new Vector2(-93.5f, 5.5f);
    const float EntranceStreetZ = 20f;

    Terrain terrain;
    Vector3 origin, axU, axV;
    Quaternion farmRot;
    Transform cropRoot;

    void Start()
    {
        terrain = Terrain.activeTerrain;
        if (terrain == null) return;
        farmRot = Quaternion.Euler(0f, FarmYaw, 0f);
        axU = farmRot * Vector3.right;
        axV = farmRot * Vector3.forward;
        origin = PickSpot();
        Vector3 c = Flat(SizeX * 0.5f, SizeZ * 0.5f);
        transform.position = new Vector3(c.x, Height(c.x, c.z), c.z);
        cropRoot = new GameObject("Crops").transform;
        cropRoot.SetParent(transform, false);
        Build();
        MakeFarmers();
    }

    float Height(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
    /// <summary>田裡的座標（u, v）→ 世界座標（高度 0 / 地形 / 指定）</summary>
    Vector3 Flat(float u, float v) => origin + axU * u + axV * v;
    Vector3 W(float u, float v) { var p = Flat(u, v); p.y = Height(p.x, p.z); return p; }
    Vector3 W(float u, float v, float y) { var p = Flat(u, v); p.y = y; return p; }
    /// <summary>田裡的方向（u, v）→ 世界方向</summary>
    Vector3 Dir(float u, float v) => axU * u + axV * v;

    /// <summary>
    /// 村子西邊找一塊地（回傳 u = 0、v = 0 那個角，y = 0）：起伏小、沒有東西擋著、四周 2 m 內沒有樹、不要超出地形，
    /// 入口最好正對村子中間那條街。在最想放的位置附近找（村子的房子、街道是 Builder 固定蓋的）
    /// </summary>
    Vector3 PickSpot()
    {
        var data = terrain.terrainData;
        var trees = data.treeInstances;
        Vector3 tpos = terrain.transform.position, tsize = data.size;
        Vector3 best = new Vector3(PreferredOrigin.x, 0f, PreferredOrigin.y);
        float bestScore = float.MaxValue;
        float m = FenceMargin;
        for (float ox = PreferredOrigin.x - 6f; ox <= PreferredOrigin.x + 3f; ox += 0.5f)
            for (float oz = PreferredOrigin.y - 8f; oz <= PreferredOrigin.y + 8f; oz += 0.5f)
            {
                var o = new Vector3(ox, 0f, oz);
                Vector3 c0 = o + Dir(-m, -m), c1 = o + Dir(SizeX + m, SizeZ + m);
                Vector3 lo = Vector3.Min(c0, c1), hi = Vector3.Max(c0, c1);
                if (lo.x < tpos.x + 2f || hi.x > tpos.x + tsize.x - 2f || lo.z < tpos.z + 2f || hi.z > tpos.z + tsize.z - 2f) continue;
                float hMin = float.MaxValue, hMax = float.MinValue;
                for (float u = 0f; u <= SizeX + 0.01f; u += SizeX / 12f)
                    for (float v = 0f; v <= SizeZ + 0.01f; v += SizeZ / 8f)
                    {
                        var p = o + Dir(u, v);
                        float h = Height(p.x, p.z);
                        hMin = Mathf.Min(hMin, h); hMax = Mathf.Max(hMax, h);
                    }
                Vector3 mid = (lo + hi) * 0.5f;
                float y = Height(mid.x, mid.z);
                // 籬笆外再留 1.5 m，高度到 8 m（房子的牆、石頭、別人蓋的東西）
                int blocked = 0;
                foreach (var col in Physics.OverlapBox(new Vector3(mid.x, y + 4f, mid.z), new Vector3((hi.x - lo.x) * 0.5f + 1.5f, 4f, (hi.z - lo.z) * 0.5f + 1.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (!(col is TerrainCollider)) blocked++;
                // 地形上的樹沒辦法移走：田裡和籬笆外 2 m 內都不要有
                int treeCount = 0;
                foreach (var t in trees)
                {
                    float wx = tpos.x + t.position.x * tsize.x, wz = tpos.z + t.position.z * tsize.z;
                    if (wx > lo.x - 2f && wx < hi.x + 2f && wz > lo.z - 2f && wz < hi.z + 2f) treeCount++;
                }
                Vector3 gate = o + Dir((PathU0 + PathU1) * 0.5f, 0f);
                float score = blocked * 6f + treeCount * 25f + (hMax - hMin) * 8f + Mathf.Abs(gate.z - EntranceStreetZ) * 0.4f
                            + new Vector2(ox - PreferredOrigin.x, oz - PreferredOrigin.y).magnitude * 0.05f;
                if (score < bestScore) { bestScore = score; best = o; }
            }
        return best;
    }

    // ---------------------------------------------------------------- 材質

    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => materials.Clear();

    static Material Lit(Color c, float smooth = 0.1f, Texture tex = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = c, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
        }
        return m;
    }

    /// <summary>水面：半透明、很光滑（URP Lit 改成 Transparent）</summary>
    static Material Water()
    {
        var m = Lit(new Color(0.34f, 0.43f, 0.36f, 0.55f), 0.93f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }

    /// <summary>作物模型原本的材質名稱 → 換成配合村子的顏色（名字越長的優先：DarkGreen2 不會被當成 Green）</summary>
    static readonly (string name, Color color)[] CropColors =
    {
        ("DarkGreen2", new Color(0.17f, 0.32f, 0.12f)), ("DarkGreen", new Color(0.2f, 0.37f, 0.15f)), ("LightGreen", new Color(0.56f, 0.7f, 0.27f)),
        ("Green", new Color(0.36f, 0.55f, 0.2f)), ("LightOrange", new Color(0.92f, 0.56f, 0.2f)), ("Orange", new Color(0.86f, 0.46f, 0.12f)),
        ("Yellow", new Color(0.82f, 0.7f, 0.38f)), ("DarkRed", new Color(0.46f, 0.11f, 0.16f)), ("Red", new Color(0.72f, 0.16f, 0.1f)),
    };

    static Material CropMaterial(Material original)
    {
        string n = original != null ? original.name : "";
        foreach (var (name, color) in CropColors)
        {
            if (n.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!materials.TryGetValue(name, out var m)) materials[name] = m = Lit(color, 0.18f);
            return m;
        }
        if (original != null) return original;
        if (!materials.TryGetValue("Green", out var g)) materials["Green"] = g = Lit(CropColors[3].color, 0.18f);
        return g;
    }

    // ---------------------------------------------------------------- 作物模型

    sealed class Crop
    {
        public readonly List<(Mesh mesh, Matrix4x4 local, Material[] mats)> parts = new List<(Mesh, Matrix4x4, Material[])>();
    }

    readonly Dictionary<string, Crop> crops = new Dictionary<string, Crop>();

    /// <summary>Resources/Farm 裡的作物模型：拆成網格 + 相對模型原點的位置（FBX 匯入時的轉軸、單位都算進去）+ 換過顏色的材質</summary>
    Crop LoadCrop(string name)
    {
        if (crops.TryGetValue(name, out var c)) return c;
        c = new Crop();
        crops[name] = c;
        var prefab = Resources.Load<GameObject>("Farm/" + name);
        if (prefab == null) { Debug.LogWarning($"[VillageFarm] 找不到作物模型 Resources/Farm/{name}"); return c; }
        // 只拿掉根物件的位置：這些 FBX 是 Blender 匯出的單一網格，Z 朝上的轉軸（-90° X）和縮放就放在根物件上，
        // 用 root.worldToLocalMatrix 會連轉軸一起抵銷掉，作物會整株躺在地上
        var unplace = Matrix4x4.Translate(-prefab.transform.position);
        foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            var src = mr != null ? mr.sharedMaterials : new Material[0];
            var mats = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
            for (int i = 0; i < mats.Length; i++) mats[i] = CropMaterial(i < src.Length ? src[i] : null);
            c.parts.Add((mf.sharedMesh, unplace * mf.transform.localToWorldMatrix, mats));
        }
        // 單位保險：模型高度跟預期差太多（例如公分當成公尺）就照預期的高度縮放
        float top = 0f;
        foreach (var p in c.parts)
        {
            var b = p.mesh.bounds;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                top = Mathf.Max(top, p.local.MultiplyPoint3x4(corner).y);
            }
        }
        float expect = ExpectedHeight(name);
        if (top > 0.001f && (top > expect * 3f || top < expect / 3f))
        {
            var fix = Matrix4x4.Scale(Vector3.one * (expect / top));
            for (int i = 0; i < c.parts.Count; i++) c.parts[i] = (c.parts[i].mesh, fix * c.parts[i].local, c.parts[i].mats);
        }
        return c;
    }

    /// <summary>量自 FBX 的高度（公尺）</summary>
    static float ExpectedHeight(string name)
    {
        switch (name)
        {
            case "Rice_2": return 0.55f;
            case "Rice_3": return 0.75f;
            case "Lettuce_3": return 0.31f;
            case "Lettuce_4": return 0.41f;
            case "Carrot_3": return 0.28f;
            case "Carrot_4": return 0.67f;
            case "Beet_3": return 0.6f;
            case "Beet_4": return 0.78f;
            case "Pumpkin_3": return 0.36f;
            case "Pumpkin_4": return 0.55f;
            case "Corn_3": return 1.25f;
            case "Corn_4": return 1.97f;
            case "Wheat_4": return 0.95f;
            default: return 0.05f;   // Wheat_Crop：攤在地上的一堆稻草
        }
    }

    /// <summary>種一株：每個網格一個物件（沒有碰撞）。回傳最上層的物件（收菜時整株藏起來）</summary>
    GameObject Spawn(string crop, Vector3 at, Quaternion rot, float scale, bool shadows)
    {
        var c = LoadCrop(crop);
        if (c.parts.Count == 0) return null;
        var trs = Matrix4x4.TRS(at, rot, Vector3.one * scale);
        GameObject first = null;
        foreach (var (mesh, local, mats) in c.parts)
        {
            var m = trs * local;
            var go = new GameObject(crop);
            go.transform.SetParent(first != null ? first.transform : cropRoot, true);
            go.transform.SetPositionAndRotation(m.GetPosition(), m.rotation);
            go.transform.localScale = Vector3.one;
            var ls = m.lossyScale;
            var ps = go.transform.parent.lossyScale;
            go.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (first == null) first = go;
        }
        return first;
    }

    static Quaternion Yaw(float deg) => Quaternion.Euler(0f, deg, 0f);

    // ---------------------------------------------------------------- 網格

    sealed class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool twoSided = false)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            if (twoSided) { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }
        /// <summary>沿 a→b 的一根棍子（四邊形截面）</summary>
        public void Stick(Vector3 a, Vector3 b, float r)
        {
            Vector3 d = (b - a).normalized;
            Vector3 s1 = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized * r;
            Vector3 s2 = Vector3.Cross(d, s1).normalized * r;
            Vector3[] o = { s1, s2, -s1, -s2 };
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = o[k], q = o[(k + 1) % 4];
                Quad(a + p, a + q, b + q, b + p);
            }
            Quad(b + o[0], b + o[1], b + o[2], b + o[3]);
        }
        /// <summary>方塊（中心、半邊長；軸對齊）</summary>
        public void Box(Vector3 c, Vector3 h)
        {
            Vector3 P(float x, float y, float z) => c + new Vector3(h.x * x, h.y * y, h.z * z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
        }
        /// <summary>uvTile &gt; 0：UV 用世界座標的 xz（每 uvTile 公尺重複一次貼圖）</summary>
        public Mesh Build(string name, float uvTile = 0f, bool upNormals = false)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            if (uvTile > 0f)
            {
                var uv = new Vector2[v.Count];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(v[i].x / uvTile, v[i].z / uvTile);
                m.uv = uv;
            }
            if (upNormals)
            {
                var n = new Vector3[v.Count];
                for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
                m.normals = n;
            }
            else m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>跟著地形的一片網格（頂點共用，法線平滑）：u0~u1、v0~v1，每格 du × dv，高度 = height(u, v)</summary>
    Mesh Grid(string name, float u0, float u1, float v0, float v1, float du, float dv, System.Func<float, float, float> height, float uvTile)
    {
        int nu = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / du)), nv = Mathf.Max(1, Mathf.CeilToInt((v1 - v0) / dv));
        var verts = new Vector3[(nu + 1) * (nv + 1)];
        var uv = new Vector2[verts.Length];
        for (int j = 0; j <= nv; j++)
            for (int i = 0; i <= nu; i++)
            {
                float u = Mathf.Lerp(u0, u1, i / (float)nu), v = Mathf.Lerp(v0, v1, j / (float)nv);
                var p = W(u, v, height(u, v));
                verts[j * (nu + 1) + i] = p;
                uv[j * (nu + 1) + i] = new Vector2(p.x / uvTile, p.z / uvTile);
            }
        var tris = new int[nu * nv * 6];
        int k = 0;
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int a = j * (nu + 1) + i;
                tris[k++] = a; tris[k++] = a + nu + 1; tris[k++] = a + nu + 2;
                tris[k++] = a; tris[k++] = a + nu + 2; tris[k++] = a + 1;
            }
        var m = new Mesh { name = name, indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.vertices = verts;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    GameObject Part(string name, Mesh mesh, Material mat, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // 網格用世界座標
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    /// <summary>a、b 是盒子兩個對角（世界座標，用 W 算的）；盒子跟著田的方向轉</summary>
    void SolidBox(string name, Vector3 a, Vector3 b)
    {
        var c = new GameObject(name).AddComponent<BoxCollider>();
        c.transform.SetParent(transform, false);
        c.transform.SetPositionAndRotation((a + b) * 0.5f, farmRot);
        Vector3 d = Quaternion.Inverse(farmRot) * (b - a);
        c.size = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
    }

    // ---------------------------------------------------------------- 蓋

    /// <summary>田壟的起伏（v 方向）：壟的中間最高，田邊收平</summary>
    float RidgeBump(float u, float v)
    {
        if (v <= FieldV0 || v >= FieldV1 || u <= VegU0 || u >= VegU1) return 0f;
        float phase = (v - FieldV0 - RidgeGap * 0.5f) / RidgeGap * Mathf.PI * 2f;
        float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u - VegU0, VegU1 - u), Mathf.Min(v - FieldV0, FieldV1 - v)) / 0.35f);
        return RidgeHeight * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(phase), 1.4f) * edge;
    }

    float RidgeCenter(int i) => FieldV0 + RidgeGap * (i + 0.5f);
    float Furrow(int k) => FieldV0 + RidgeGap * k;   // 第 k-1 條壟和第 k 條壟中間的田溝

    float paddyFloorSouth, paddyFloorNorth;
    readonly List<Target> harvest = new List<Target>(), planting = new List<Target>();

    void Build()
    {
        var rnd = new System.Random(42);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        var soilTex = Resources.Load<Texture2D>("Farm/FarmSoil");
        var mudTex = Resources.Load<Texture2D>("Farm/PaddyMud");
        var soil = Lit(new Color(0.78f, 0.7f, 0.62f), 0.05f, soilTex);
        var pathMat = Lit(new Color(0.92f, 0.84f, 0.7f), 0.04f, soilTex);
        var bundMat = Lit(new Color(0.62f, 0.66f, 0.48f), 0.05f, soilTex);
        var mud = Lit(new Color(0.62f, 0.56f, 0.5f), 0.35f, mudTex);
        var water = Water();

        // 1. 旱田：一條條田壟（跟著地形）
        Part("Soil", Grid("FarmSoil", VegU0, VegU1, FieldV0, FieldV1, 0.5f, RidgeGap / 8f,
            (u, v) => W(u, v).y + 0.03f + RidgeBump(u, v), 2.5f), soil, false);
        // 2. 小路：從入口外面（東邊）一路到西邊
        Part("Path", Grid("FarmPath", PathU0, PathU1, -4.6f, FieldV1, 0.55f, 0.5f, (u, v) => W(u, v).y + 0.025f, 3f), pathMat, false);

        // 3. 水田
        paddyFloorSouth = BuildPaddy("PaddySouth", PaddySouth, mud, water, bundMat);
        paddyFloorNorth = BuildPaddy("PaddyNorth", PaddyNorth, mud, water, bundMat);
        PlantRice(PaddySouth, paddyFloorSouth, PaddySouth.yMin, rnd);
        PlantRice(PaddyNorth, paddyFloorNorth, PlantedFromV, rnd);

        // 4. 旱田的作物
        for (int i = 0; i < Rows.Length; i++)
        {
            char kind = Rows[i];
            if (kind == '-') continue;
            float v = RidgeCenter(i);
            float gap = kind == 'L' ? 0.9f : kind == 'C' ? 0.45f : kind == 'B' ? 0.55f : kind == 'P' ? 1.5f : 0.75f;
            int k = 0;
            for (float u = VegU0 + 0.55f; u < VegU1 - 0.4f; u += gap, k++)
            {
                float pu = u + R(-0.05f, 0.05f), pv = v + R(-0.04f, 0.04f);
                Vector3 at = W(pu, pv);
                at.y += 0.03f + RidgeBump(pu, v) - 0.02f;
                var rot = Yaw(R(0f, 360f));
                switch (kind)
                {
                    case 'L':
                        if (i <= 1 && k < 3)
                        {
                            // 靠小路那兩壟的頭三顆：熟了、比較大的高麗菜（老農夫要人幫忙收的）
                            var crop = Spawn("Lettuce_4", at, rot, 0.72f, false);
                            if (crop != null) harvest.Add(new Target { at = at, crop = crop });
                        }
                        else Spawn("Lettuce_3", at, rot, R(0.85f, 0.95f), false);
                        break;
                    case 'C': Spawn(rnd.NextDouble() < 0.5 ? "Carrot_3" : "Carrot_4", at, rot, R(0.8f, 0.95f), false); break;
                    case 'B': Spawn(rnd.NextDouble() < 0.6 ? "Beet_3" : "Beet_4", at, rot, R(0.8f, 0.9f), false); break;
                    case 'P':
                        bool big = rnd.NextDouble() < 0.2;
                        Spawn(big ? "Pumpkin_4" : "Pumpkin_3", at, rot, big ? 0.75f : R(0.9f, 1f), true);
                        break;
                    default: Spawn(rnd.NextDouble() < 0.6 ? "Corn_4" : "Corn_3", at, rot, R(0.9f, 1.05f), true); break;
                }
            }
        }

        // 5. 曬稻的竹架、稻草堆
        BuildRack(rnd);

        // 6. 竹籬笆：四周一圈，東邊小路那裡留入口
        BuildFence();

        // 7. 入口旁的水桶（有碰撞）
        Vector3 bk = W(16.4f, -0.05f);
        var wood = Lit(new Color(0.45f, 0.32f, 0.2f));
        Prim(PrimitiveType.Cylinder, bk + Vector3.up * 0.25f, new Vector3(0.5f, 0.25f, 0.5f), Quaternion.identity, wood, true);
        Prim(PrimitiveType.Cylinder, bk + Vector3.up * 0.49f, new Vector3(0.44f, 0.01f, 0.44f), Quaternion.identity, Lit(new Color(0.25f, 0.35f, 0.42f), 0.8f));

        // 8. 要幫忙的地方：收菜插小紅旗、插秧插竹籤（答應之後才出現）
        var flagCloth = Lit(new Color(0.78f, 0.16f, 0.12f), 0.2f);
        var bamboo = Lit(new Color(0.66f, 0.6f, 0.36f), 0.25f);
        var paper = Lit(new Color(0.93f, 0.9f, 0.82f), 0.1f);
        foreach (var t in harvest)
        {
            var m = new MeshBuilder();
            Vector3 b = t.at + Dir(0.32f, -0.2f);
            m.Stick(b - Vector3.up * 0.15f, b + Vector3.up * 0.75f, 0.012f);
            var pole = Part("HarvestFlagPole", m.Build("FlagPole"), bamboo, false);
            var f = new MeshBuilder();
            Vector3 fl = Dir(0.22f, 0f);
            f.Quad(b + Vector3.up * 0.61f, b + Vector3.up * 0.75f, b + fl + Vector3.up * 0.74f, b + fl + Vector3.up * 0.62f, true);
            Part("HarvestFlag", f.Build("Flag", 0f, true), flagCloth, false).transform.SetParent(pole.transform, true);
            t.marker = pole;
            pole.SetActive(false);
        }
        // 竹籤兩排，貼著小路那一邊的田埂（u 大的那一邊）：站在小路上（田埂外面）伸手搆得到
        float pu0 = PaddyNorth.xMax - Bund - 0.5f;
        for (int i = 0; i < 6; i++)
        {
            float u = i < 3 ? pu0 : pu0 - 0.6f, v = PaddyNorth.yMin + Bund + 0.65f + (i % 3) * 0.8f;
            var at = W(u, v, paddyFloorNorth);
            var m = new MeshBuilder();
            m.Stick(at - Vector3.up * 0.1f, at + Vector3.up * 0.45f, 0.01f);
            var stake = Part("PlantStake", m.Build("PlantStake"), bamboo, false);
            var tag = new MeshBuilder();
            tag.Box(at + Vector3.up * 0.4f + Dir(0.03f, 0f), new Vector3(0.025f, 0.05f, 0.025f));
            Part("PlantTag", tag.Build("PlantTag"), paper, false).transform.SetParent(stake.transform, true);
            stake.SetActive(false);
            planting.Add(new Target { at = at, marker = stake });
        }
    }

    /// <summary>一塊水田：田埂圍一圈（比田底高 BundHeight、外面斜斜地接到地上），田底是平的泥、上面一層水。回傳田底的高度</summary>
    float BuildPaddy(string name, Rect r, Material mud, Material water, Material bundMat)
    {
        // 田底比範圍裡最高的地形再高一點：地形不會從水裡冒出來
        float top = float.MinValue, low = float.MaxValue;
        for (float u = r.xMin - 0.3f; u <= r.xMax + 0.3f; u += 0.5f)
            for (float v = r.yMin - 0.3f; v <= r.yMax + 0.3f; v += 0.5f)
            {
                float h = W(u, v).y;
                if (r.Contains(new Vector2(u, v))) top = Mathf.Max(top, h);
                low = Mathf.Min(low, h);
            }
        float floor = top + 0.03f, bundTop = floor + BundHeight;
        var inner = Rect.MinMaxRect(r.xMin + Bund, r.yMin + Bund, r.xMax - Bund, r.yMax - Bund);
        // 外側的土坡：地越低坡越長（不要變成一道牆），但不能伸進小路、隔壁的田、籬笆、曬稻架
        float Drop(Vector2 a, Vector2 b)
        {
            float d = 0f;
            for (int i = 0; i <= 20; i++) { var q = Vector2.Lerp(a, b, i / 20f); d = Mathf.Max(d, bundTop - W(q.x, q.y).y); }
            return d;
        }
        float Pad(float drop, float cap) => Mathf.Clamp(0.3f + drop * 1.3f, 0.3f, cap);
        float uLowCap = r.xMin + FenceMargin - 0.25f;                       // 往籬笆
        float uHighCap = r.xMax < PathU0 - 0.01f ? 0.6f : 0.3f;             // 往小路
        float vLowCap = r.yMin <= FieldV0 + 0.01f ? r.yMin + FenceMargin - 0.25f : 0.3f;   // 往籬笆 / 隔壁的田
        float vHighCap = r.yMax >= PaddyNorth.yMax - 0.01f ? RackV - 0.6f - r.yMax : 0.3f; // 往曬稻架 / 隔壁的田
        var outer = Rect.MinMaxRect(
            r.xMin - Pad(Drop(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax)), uLowCap),
            r.yMin - Pad(Drop(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin)), vLowCap),
            r.xMax + Pad(Drop(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax)), uHighCap),
            r.yMax + Pad(Drop(new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax)), vHighCap));

        // 田底的泥、水面
        var mudMesh = new MeshBuilder();
        mudMesh.Quad(W(inner.xMin, inner.yMin, floor), W(inner.xMin, inner.yMax, floor), W(inner.xMax, inner.yMax, floor), W(inner.xMax, inner.yMin, floor));
        Part(name + "_Mud", mudMesh.Build(name + "Mud", 3f, true), mud, false);
        float wy = floor + WaterDepth;
        var waterMesh = new MeshBuilder();
        waterMesh.Quad(W(inner.xMin, inner.yMin, wy), W(inner.xMin, inner.yMax, wy), W(inner.xMax, inner.yMax, wy), W(inner.xMax, inner.yMin, wy));
        Part(name + "_Water", waterMesh.Build(name + "Water", 3f, true), water, false);

        // 田埂：沿著四邊走一圈（三個長方形同一個參數，轉角對得起來），內側垂直面、頂面、外側斜面到地上
        var bund = new MeshBuilder();
        // 從上面看順時針（面朝外 / 朝上才不會被背面剔除）
        Vector2[] Corners(Rect q) => new[] { new Vector2(q.xMin, q.yMin), new Vector2(q.xMin, q.yMax), new Vector2(q.xMax, q.yMax), new Vector2(q.xMax, q.yMin) };
        var ci = Corners(inner); var cr = Corners(r); var co = Corners(outer);
        for (int s = 0; s < 4; s++)
        {
            int e = (s + 1) % 4;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(cr[s], cr[e]) / 0.5f));
            for (int k = 0; k < steps; k++)
            {
                float t0 = k / (float)steps, t1 = (k + 1) / (float)steps;
                Vector2 i0 = Vector2.Lerp(ci[s], ci[e], t0), i1 = Vector2.Lerp(ci[s], ci[e], t1);
                Vector2 r0 = Vector2.Lerp(cr[s], cr[e], t0), r1 = Vector2.Lerp(cr[s], cr[e], t1);
                Vector2 o0 = Vector2.Lerp(co[s], co[e], t0), o1 = Vector2.Lerp(co[s], co[e], t1);
                // 內側（朝水那一面）
                bund.Quad(W(i0.x, i0.y, floor - 0.02f), W(i0.x, i0.y, bundTop), W(i1.x, i1.y, bundTop), W(i1.x, i1.y, floor - 0.02f));
                // 頂面
                bund.Quad(W(i0.x, i0.y, bundTop), W(r0.x, r0.y, bundTop), W(r1.x, r1.y, bundTop), W(i1.x, i1.y, bundTop));
                // 外側斜面：接到地上（埋進去一點）
                bund.Quad(W(r0.x, r0.y, bundTop), W(o0.x, o0.y, W(o0.x, o0.y).y - 0.05f), W(o1.x, o1.y, W(o1.x, o1.y).y - 0.05f), W(r1.x, r1.y, bundTop));
            }
        }
        var bundGo = Part(name + "_Bund", bund.Build(name + "Bund", 2.5f), bundMat, true);
        // 碰撞：田埂用它自己的網格（土坡走得上去），田底一塊盒子（站在泥上、腳泡在水裡）
        bundGo.AddComponent<MeshCollider>().sharedMesh = bundGo.GetComponent<MeshFilter>().sharedMesh;
        float bottom = low - 0.4f;
        SolidBox(name + "_FloorCollider", W(inner.xMin, inner.yMin, bottom), W(inner.xMax, inner.yMax, floor));
        return floor;
    }

    /// <summary>水田裡一叢叢的稻子（從 fromV 往西種滿）</summary>
    void PlantRice(Rect r, float floor, float fromV, System.Random rnd)
    {
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        float u0 = r.xMin + Bund + 0.35f, u1 = r.xMax - Bund - 0.3f;
        float v0 = Mathf.Max(fromV, r.yMin + Bund + 0.35f), v1 = r.yMax - Bund - 0.3f;
        for (float v = v0; v <= v1; v += 0.66f)
            for (float u = u0; u <= u1; u += 0.72f)
            {
                var at = W(u + R(-0.06f, 0.06f), v + R(-0.05f, 0.05f), floor - 0.02f);
                Spawn(rnd.NextDouble() < 0.75 ? "Rice_3" : "Rice_2", at, Yaw(R(0f, 360f)), R(0.9f, 1.1f), false);
            }
    }

    /// <summary>曬稻架（稲架）：三組交叉的竹腳撐一根橫竿，稻束對折倒掛在竿上；旁邊兩堆稻草</summary>
    void BuildRack(System.Random rnd)
    {
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        const float ua = 3f, ub = 10f, bar = 1.55f;
        var m = new MeshBuilder();
        foreach (float u in new[] { ua, (ua + ub) * 0.5f, ub })
        {
            float g = W(u, RackV).y;
            m.Stick(W(u, RackV - 0.5f, g - 0.1f), W(u, RackV + 0.12f, g + bar + 0.25f), 0.03f);
            m.Stick(W(u, RackV + 0.5f, g - 0.1f), W(u, RackV - 0.12f, g + bar + 0.25f), 0.03f);
        }
        float ga = W(ua, RackV).y, gb = W(ub, RackV).y;
        m.Stick(W(ua - 0.3f, RackV, ga + bar), W(ub + 0.3f, RackV, gb + bar), 0.035f);
        Part("DryingRack", m.Build("DryingRack"), Lit(new Color(0.6f, 0.53f, 0.32f), 0.25f), true);
        // 稻束：每 0.32 m 一束，竿子兩邊各垂下幾根（根部在竿上、穗朝下，往外張開一點）
        for (float u = ua + 0.2f; u <= ub - 0.1f; u += 0.32f)
        {
            float y = Mathf.Lerp(ga, gb, (u - ua) / (ub - ua)) + bar + 0.03f;
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 4; k++)
                {
                    var at = W(u + R(-0.08f, 0.08f), RackV + side * R(0.03f, 0.07f), y);
                    var rot = Quaternion.AngleAxis(side * R(8f, 22f), axU) * Quaternion.AngleAxis(180f, axU) * Yaw(R(0f, 360f));
                    Spawn("Wheat_4", at, rot, R(0.75f, 0.9f), true);
                }
        }
        Spawn("Wheat_Crop", W(1.9f, RackV + 0.3f), Yaw(R(0f, 360f)), 1.3f, true);
        Spawn("Wheat_Crop", W(11.3f, RackV + 0.5f), Yaw(R(0f, 360f)), 1.15f, true);
        SolidBox("DryingRack_Collider", W(ua - 0.35f, RackV - 0.55f, Mathf.Min(ga, gb) - 0.2f), W(ub + 0.35f, RackV + 0.55f, Mathf.Max(ga, gb) + bar + 0.3f));
    }

    void BuildFence()
    {
        var fence = new MeshBuilder();
        float m = FenceMargin;
        Vector2[] corners = { new Vector2(-m, -m), new Vector2(SizeX + m, -m), new Vector2(SizeX + m, SizeZ + m), new Vector2(-m, SizeZ + m) };
        float gate0 = (PathU0 - 0.1f + m) / (SizeX + 2f * m), gate1 = (PathU1 + 0.1f + m) / (SizeX + 2f * m);   // v = -m 那一面（東邊）的入口（0~1）
        for (int s = 0; s < 4; s++)
        {
            Vector2 a = corners[s], b = corners[(s + 1) % 4];
            float len = Vector2.Distance(a, b);
            int posts = Mathf.CeilToInt(len / 1.8f);
            for (int k = 0; k <= posts; k++)
            {
                float t0 = k / (float)posts, t1 = (k + 1) / (float)posts;
                // 入口裡面、或貼著入口柱子（0.3 m 內）的那根柱子不插；橫竿照樣接到入口柱子
                bool skipPost = s == 0 && t0 > (gate0 * len - 0.3f) / len && t0 < (gate1 * len + 0.3f) / len;
                Vector2 q0 = Vector2.Lerp(a, b, t0);
                Vector3 p0 = W(q0.x, q0.y);
                if (!skipPost) fence.Stick(p0 - Vector3.up * 0.2f, p0 + Vector3.up * 1.05f, 0.045f);
                if (k == posts) break;
                // 橫竿：入口那一段不接
                float r0 = t0, r1 = t1;
                if (s == 0 && t1 > gate0 && t0 < gate1)
                {
                    if (t0 < gate0) r1 = gate0; else if (t1 > gate1) r0 = gate1; else continue;
                }
                Vector2 c0 = Vector2.Lerp(a, b, r0), c1 = Vector2.Lerp(a, b, r1);
                Vector3 e0 = W(c0.x, c0.y), e1 = W(c1.x, c1.y);
                fence.Stick(e0 + Vector3.up * 0.45f, e1 + Vector3.up * 0.45f, 0.025f);
                fence.Stick(e0 + Vector3.up * 0.85f, e1 + Vector3.up * 0.85f, 0.025f);
            }
            if (s == 0)
            {
                // 入口兩邊的柱子
                foreach (float g in new[] { gate0, gate1 })
                {
                    Vector2 q = Vector2.Lerp(a, b, g);
                    Vector3 p = W(q.x, q.y);
                    fence.Stick(p - Vector3.up * 0.2f, p + Vector3.up * 1.15f, 0.05f);
                }
            }
        }
        var fenceGo = Part("BambooFence", fence.Build("FarmFence"), Lit(new Color(0.62f, 0.55f, 0.32f), 0.25f), true);
        // 籬笆的碰撞：四邊各一塊細長的盒子（入口那邊分兩段）
        void Wall(Vector2 a, Vector2 b)
        {
            Vector3 pa = W(a.x, a.y), pb = W(b.x, b.y);
            var w = new GameObject("FenceCollider").AddComponent<BoxCollider>();
            w.transform.SetParent(fenceGo.transform, false);
            Vector3 mid = (pa + pb) * 0.5f;
            float h = 1.1f + Mathf.Abs(pa.y - pb.y);
            mid.y = Mathf.Min(pa.y, pb.y) + h * 0.5f;
            w.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(new Vector3(pb.x - pa.x, 0f, pb.z - pa.z).normalized));
            w.size = new Vector3(0.12f, h, Vector2.Distance(a, b));
        }
        Wall(corners[0], Vector2.Lerp(corners[0], corners[1], gate0));
        Wall(Vector2.Lerp(corners[0], corners[1], gate1), corners[1]);
        Wall(corners[1], corners[2]);
        Wall(corners[2], corners[3]);
        Wall(corners[3], corners[0]);
    }

    GameObject Prim(PrimitiveType type, Vector3 at, Vector3 scale, Quaternion rot, Material mat, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(at, rot);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // ---------------------------------------------------------------- 農夫

    MerchantNPC oldFarmer, planter;

    /// <summary>站的位置：旱田的田溝 / 小路（地形 + 土的厚度）</summary>
    Vector3 Ground(float u, float v) { var p = W(u, v); p.y += 0.03f + RidgeBump(u, v); return p; }

    /// <summary>yaw 是田裡的方向：0 = 朝 +v（西）、90 = 朝 +u（北）、180 = 朝 -v（入口）、270 = 朝 -u（南）</summary>
    NpcRoutine.Stop Stop(Vector3 at, float yaw, float seconds, NpcRoutine.Act act) =>
        new NpcRoutine.Stop { position = at, yaw = yaw + FarmYaw, duration = seconds, act = act };

    void MakeFarmers()
    {
        var hoeA = MakeHoe();
        var hoeB = MakeHoe();
        // 老農夫：在剛翻好的空壟上鋤地 → 走到入口看看 → 蹲在高麗菜旁邊看菜（路線都走田溝和小路）
        float fHoe = RidgeCenter(3) - 0.6f, fCabbage = Furrow(2);
        oldFarmer = MakeFarmer("Farmer_Old", new[] { "Walker_FishSeller", "Walker_Fisher" }, "老農夫", new Look(0.20f, 0.26f, 0.40f, 0.96f, 1.06f), new[]
        {
            Stop(Ground(19.5f, fHoe), 0f, 10f, NpcRoutine.Act.Hoe),
            Stop(Ground(22f, fHoe), 0f, 10f, NpcRoutine.Act.Hoe),
            Stop(Ground(PathU, fHoe), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(14.5f, 1.6f), 180f, 6f, NpcRoutine.Act.Stand),
            Stop(Ground(PathU, fCabbage), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(16.6f, fCabbage), 180f, 8f, NpcRoutine.Act.Crouch),
            Stop(Ground(PathU, fCabbage), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(PathU, fHoe), 0f, 0f, NpcRoutine.Act.Pass),
        }, hoeA, 0.85f, null, null, OldFarmerLines, OldFarmerChoice);

        // 種菜的阿伯：在空壟西側面向入口鋤 → 沿小路繞到紅蘿蔔的田溝蹲著拔草
        float aHoe = RidgeCenter(4) + 0.6f, aCarrot = Furrow(6);
        MakeFarmer("Farmer_Veg", new[] { "Walker_Servant", "Walker_Fisher" }, "種菜的阿伯", new Look(0.46f, 0.26f, 0.16f, 1.04f, 1.1f), new[]
        {
            Stop(Ground(25f, aHoe), 180f, 10f, NpcRoutine.Act.Hoe),
            Stop(Ground(27f, aHoe), 180f, 10f, NpcRoutine.Act.Hoe),
            Stop(Ground(PathU, aHoe), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(PathU, aCarrot), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(20.3f, aCarrot), 0f, 8f, NpcRoutine.Act.Crouch),
            Stop(Ground(PathU, aCarrot), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(PathU, aHoe), 0f, 0f, NpcRoutine.Act.Pass),
        }, hoeB, 0.9f,
            new[] { "翻土要翻得深，菜根才扎得穩。", "@你在種什麼？", "那兩壟是剛翻好的，下個月種蘿蔔。旁邊那幾壟紅蘿蔔，再半個月就能拔了。" },
            new[] { "這把鍬跟了我三十年，比我兒子還聽話。" });

        // 拔草的農家少年：紅蘿蔔和甜菜中間的田溝蹲著拔草 → 到小路上站著看水田
        float bWeed = Furrow(8);
        MakeFarmer("Farmer_Boy", new[] { "Walker_Boy", "Walker_Girl" }, "拔草的農家少年", new Look(0.22f, 0.36f, 0.33f, 0.94f, 0.95f), new[]
        {
            Stop(Ground(19f, bWeed), 180f, 9f, NpcRoutine.Act.Crouch),
            Stop(Ground(23f, bWeed), 180f, 9f, NpcRoutine.Act.Crouch),
            Stop(Ground(PathU, bWeed), 0f, 0f, NpcRoutine.Act.Pass),
            Stop(Ground(14.3f, 9f), 270f, 5f, NpcRoutine.Act.Stand),
            Stop(Ground(PathU, bWeed), 0f, 0f, NpcRoutine.Act.Pass),
        }, null, 1.2f,
            new[] { "我在拔草！雜草不拔掉，菜就長不大。", "@你一個人拔得完嗎？", "拔不完！所以爺爺說，拔完這一壟才可以去海邊玩……" },
            new[] { "草怎麼越拔越多啊……" });

        // 插秧的農婦：西邊的水田，面向插好的那一片（西），一路往北插（站在還沒插的泥裡）
        // 村民模型的鞋底比站的位置高 10 cm 左右（在路上看不出來，在水裡就像浮在水面上）：站低一點，腳踩進泥、泡在水裡
        float pv = PlantedFromV - 1.1f, py = paddyFloorNorth - 0.12f;
        planter = MakeFarmer("Farmer_Planter", new[] { "Walker_WaterCarrier", "Walker_Girl" }, "插秧的農婦", new Look(0.36f, 0.24f, 0.34f, 0.97f, 1.05f), new[]
        {
            Stop(W(4f, pv, py), 0f, 9f, NpcRoutine.Act.Plant),
            Stop(W(5.2f, pv, py), 0f, 9f, NpcRoutine.Act.Plant),
            Stop(W(6.4f, pv, py), 0f, 9f, NpcRoutine.Act.Plant),
            Stop(W(7.4f, pv - 1.2f, py), 90f, 5f, NpcRoutine.Act.Stand),
        }, null, 0.8f, null, null, PlanterLines, PlanterChoice);
    }

    /// <summary>
    /// 複製村民的模型生一個農夫（sources 依序找，第一個找得到的；衣服換成 look 的顏色、身材照 look 的高矮胖瘦，才不會跟村裡那個人一模一樣），
    /// 加上碰撞、對話、日常（VillagerLooks.Spawn）。guide / repeat 是沒有自己台詞的人的介紹和招呼（VillageChatter 接手：介紹講一次、之後一個一個話題）；
    /// lines / choice 是有事要玩家幫忙的人自己的台詞和選項
    /// </summary>
    MerchantNPC MakeFarmer(string name, string[] sources, string speaker, Look look, NpcRoutine.Stop[] stops, Transform tool, float walkSpeed, string[] guide, string[] repeat,
        System.Func<string[]> lines = null, System.Func<DialogueChoice> choice = null) =>
        VillagerLooks.Spawn(gameObject.scene, name, sources, speaker, stops, walkSpeed, look.clothes, look.height, look.width, guide, repeat, lines, choice, tool);

    /// <summary>農夫的樣子：衣服的顏色（整件衣服的平均顏色）、高（1 = 跟原本的村民一樣）、胖瘦</summary>
    struct Look
    {
        public Color clothes;
        public float height, width;
        public Look(float r, float g, float b, float height, float width) { clothes = new Color(r, g, b); this.height = height; this.width = width; }
    }

    /// <summary>鍬：木柄（+Y 從握的地方往鍬頭）、鐵的鍬刃往 +Z 伸（鋤地時插進土裡）</summary>
    Transform MakeHoe()
    {
        var wood = new MeshBuilder();
        wood.Stick(new Vector3(0f, -0.3f, 0f), new Vector3(0f, 1.12f, 0f), 0.02f);
        var blade = new MeshBuilder();
        blade.Box(new Vector3(0f, 1.1f, 0.11f), new Vector3(0.09f, 0.012f, 0.12f));
        var root = new GameObject("Hoe");
        root.transform.SetParent(transform, false);
        var a = new GameObject("Handle");
        a.transform.SetParent(root.transform, false);
        a.AddComponent<MeshFilter>().sharedMesh = wood.Build("HoeHandle");
        a.AddComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.5f, 0.36f, 0.22f), 0.2f);
        var b = new GameObject("Blade");
        b.transform.SetParent(root.transform, false);
        b.AddComponent<MeshFilter>().sharedMesh = blade.Build("HoeBlade");
        var steel = Lit(new Color(0.3f, 0.3f, 0.32f), 0.5f);
        if (steel.HasProperty("_Metallic")) steel.SetFloat("_Metallic", 0.6f);
        b.AddComponent<MeshRenderer>().sharedMaterial = steel;
        return root.transform;
    }

    // ---------------------------------------------------------------- 幫忙：收菜、插秧

    sealed class Target
    {
        public Vector3 at;
        public GameObject crop, marker;
        public bool done;
    }

    bool harvestActive, harvestDone, plantActive, plantDone;
    Transform player;

    static int Left(List<Target> list) { int n = 0; foreach (var t in list) if (!t.done) n++; return n; }

    string[] OldFarmerLines()
    {
        if (!oldFarmer.HasMet)
            return new[]
            {
                "喲，年輕人，來看田的？這塊地荒了好些年，今年總算又長出東西來了。", "@田裡種了好多東西。",
                "南邊是水田，北邊種菜。只是我這把老腰不中用，菜熟了都來不及收……",
            };
        if (harvestActive) return new[] { $"插著小紅旗的高麗菜還有 {Left(harvest)} 顆，割下來就行。" };
        if (harvestDone) return new[] { "多虧了你，今天的菜都收好了。晚上我老伴要醃一大缸。" };
        return new[] { "今天天氣好，正適合翻土。" };
    }

    DialogueChoice OldFarmerChoice()
    {
        if (harvestActive || harvestDone || harvest.Count == 0) return null;
        return new DialogueChoice
        {
            question = "要幫老農夫收菜嗎？",
            options = new[] { "幫忙收菜", "下次吧" },
            onPick = i =>
            {
                if (i != 0) return new[] { "好、好，不勉強。" };
                harvestActive = true;
                foreach (var t in harvest) if (t.marker != null) t.marker.SetActive(true);
                // 做法只講第一次
                if (StoryProgress.Has(HarvestToldFlag)) return new[] { "老樣子，插著小紅旗的那六顆，麻煩你了。" };
                StoryProgress.Set(HarvestToldFlag);
                return new[]
                {
                    "太好了！靠小路那兩壟、插著小紅旗的六顆高麗菜已經熟了。",
                    $"走到菜旁邊按 {InteractPrompt.KeyName} 就能割下來。收完了，我包點錢給你當謝禮。",
                };
            },
        };
    }

    string[] PlanterLines()
    {
        if (!planter.HasMet)
            return new[]
            {
                "哎呀，別踩進田裡喔，泥巴可深了。", "@你在做什麼？",
                "插秧呀。這塊田晚了一個月才整好，得趕在雨季前插完……一個人插，腰都快斷了。",
            };
        if (plantActive) return new[] { $"插著竹籤的地方還有 {Left(planting)} 個，站在小路上伸手就搆得到。" };
        if (plantDone) return new[] { "插得真整齊！你是不是以前種過田呀？" };
        return new[] { "一把秧苗分成三四根，一次插一叢，間隔要一樣。" };
    }

    DialogueChoice PlanterChoice()
    {
        if (plantActive || plantDone || planting.Count == 0) return null;
        return new DialogueChoice
        {
            question = "要幫農婦插秧嗎？",
            options = new[] { "幫忙插秧", "下次吧" },
            onPick = i =>
            {
                if (i != 0) return new[] { "沒關係，我慢慢插。" };
                plantActive = true;
                foreach (var t in planting) if (t.marker != null) t.marker.SetActive(true);
                if (StoryProgress.Has(PlantToldFlag)) return new[] { "竹籤那幾個位置，一樣麻煩你了。" };
                StoryProgress.Set(PlantToldFlag);
                return new[]
                {
                    "真的嗎？太好了！靠小路那邊，我插了六根竹籤做記號。",
                    $"站在小路上伸手就搆得到，按 {InteractPrompt.KeyName} 把秧苗插下去。插歪了也沒關係，秧苗自己會站直的。",
                };
            },
        };
    }

    void Update()
    {
        if (!harvestActive && !plantActive) return;
        if (player == null) { var hp = PlayerHealth.Find(); if (hp == null) return; player = hp.transform; }
        if (harvestActive) Offer(harvest, "割下高麗菜", Harvest, 2.3f);
        if (plantActive) Offer(planting, "插秧", Plant, PlantReach);
    }

    /// <summary>插秧搆得到的距離：竹籤在田埂裡面，人站在田埂外面的小路上（身體被田埂的碰撞擋在 0.5 m 外）</summary>
    const float PlantReach = 2.6f;

    void Offer(List<Target> list, string label, System.Action<Target> act, float reach)
    {
        Target best = null;
        float bestD = reach;
        Vector3 p = player.position;
        foreach (var t in list)
        {
            if (t.done) continue;
            float d = new Vector2(t.at.x - p.x, t.at.z - p.z).magnitude;
            if (d < bestD && Mathf.Abs(t.at.y - p.y) < 2.5f) { bestD = d; best = t; }
        }
        if (best == null) return;
        InteractPrompt.Offer(best, bestD, label);
        if (InteractPrompt.Pressed(best)) act(best);
    }

    void Harvest(Target t)
    {
        t.done = true;
        if (t.crop != null) t.crop.SetActive(false);
        if (t.marker != null) t.marker.SetActive(false);
        CombatVFX.Puff(t.at + Vector3.up * 0.25f, Vector3.up, new Color(0.45f, 0.62f, 0.3f, 0.8f));
        GameAudio.Play("SFX/RPG/cloth2", t.at, 0.7f, 1.1f, 0.05f, 1f, 20f);
        int left = Left(harvest);
        if (left > 0) { ItemToast.Show("高麗菜", 1, $"還差 {left} 顆"); return; }
        harvestActive = false;
        harvestDone = true;
        VillageWallet.Add(VillageWallet.CoinKey, HarvestReward);
        GameAudio.Play("SFX/RPG/handleCoins", t.at, 0.8f, 1f, 0.05f, 0.5f);
        ItemToast.Show("錢", HarvestReward, $"老農夫的謝禮　持有 {VillageWallet.Coins} 文", "文");
        AutoSave.Request("幫老農夫收完了菜");
    }

    void Plant(Target t)
    {
        t.done = true;
        if (t.marker != null) t.marker.SetActive(false);
        Spawn("Rice_2", t.at - Vector3.up * 0.01f, Yaw(Random.Range(0f, 360f)), 0.55f, false);
        CombatVFX.Puff(t.at + Vector3.up * 0.1f, Vector3.up, new Color(0.55f, 0.6f, 0.55f, 0.6f));
        GameAudio.Play("SFX/RPG/cloth1", t.at, 0.6f, 1.2f, 0.05f, 1f, 20f);
        int left = Left(planting);
        if (left > 0) { ItemToast.Show("秧苗", 1, $"還差 {left} 叢"); return; }
        plantActive = false;
        plantDone = true;
        VillageWallet.Add(VillageWallet.HerbKey, PlantReward);
        ItemToast.Show("草藥", PlantReward, $"農婦在田埂邊摘的艾草　持有 {VillageWallet.Get(VillageWallet.HerbKey)}");
        AutoSave.Request("幫農婦插完了秧");
    }
}
