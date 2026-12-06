using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 漁村西北角的一塊農田（進漁村時自動蓋，不用重建場景）：
///   - 位置：在西北邊（x -95 ~ -50、z 52 ~ 80）找一塊比較平、沒有房子和樹的空地（18 × 13 m）
///   - 翻過的土：一條條隆起的田壟（跟著地形起伏），壟上一排排作物——稻苗（細長的葉子一叢叢）和菜（幾片寬葉子攤開）輪流
///   - 四周一圈竹籬笆（朝村子那一邊留一個口），田中間一個稻草人（斗笠、藍衣服、張開雙手）、田邊一個水桶
/// 都是程式做的網格（每一類合成一個網格），沒有碰撞（籬笆、稻草人有簡單的碰撞，走不過去）。
/// </summary>
public sealed class VillageFarm : MonoBehaviour
{
    const float SizeX = 18f, SizeZ = 13f;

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

    Terrain terrain;

    void Start()
    {
        terrain = Terrain.activeTerrain;
        if (terrain == null) return;
        Vector3 c = PickSpot();
        transform.position = new Vector3(c.x, Height(c.x, c.z), c.z);
        Build(c);
    }

    float Height(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;

    /// <summary>西北邊找一塊地：起伏小、沒有東西擋著、樹少</summary>
    Vector3 PickSpot()
    {
        var data = terrain.terrainData;
        var trees = data.treeInstances;
        Vector3 tpos = terrain.transform.position, tsize = data.size;
        Vector3 best = new Vector3(-75f, 0f, 60f);
        float bestScore = float.MaxValue;
        for (float x = -100f; x <= -45f; x += 2.5f)
            for (float z = 52f; z <= 84f; z += 2f)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (float u = -0.5f; u <= 0.5f; u += 0.25f)
                    for (float v = -0.5f; v <= 0.5f; v += 0.25f)
                    {
                        float h = Height(x + u * SizeX, z + v * SizeZ);
                        lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                    }
                float y = Height(x, z);
                // 範圍外再留 5 m（屋簷、樹冠不要蓋到田上），高度到 8 m
                int blocked = 0;
                foreach (var col in Physics.OverlapBox(new Vector3(x, y + 4f, z), new Vector3(SizeX * 0.5f + 5f, 4f, SizeZ * 0.5f + 5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (!(col is TerrainCollider)) blocked++;
                int treeCount = 0;
                foreach (var t in trees)
                {
                    float wx = tpos.x + t.position.x * tsize.x, wz = tpos.z + t.position.z * tsize.z;
                    if (Mathf.Abs(wx - x) < SizeX * 0.5f + 3f && Mathf.Abs(wz - z) < SizeZ * 0.5f + 3f) treeCount++;
                }
                // 田裡不能有樹（地形上的樹沒辦法移走）
                float score = blocked * 6f + treeCount * 25f + (hi - lo) * 4f + new Vector2(x + 72f, z - 60f).magnitude * 0.05f;
                if (score < bestScore) { bestScore = score; best = new Vector3(x, y, z); }
            }
        return best;
    }

    // ---------------------------------------------------------------- 蓋

    static Material Lit(Color c, float smooth = 0.1f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = c };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }

    sealed class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool twoSided)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            if (twoSided) { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }
        public void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 1);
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
                Quad(a + p, b + p, b + q, a + q, false);
            }
        }
        public Mesh Build(string name, bool upNormals = false)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            if (upNormals)
            {
                // 葉子兩面共用頂點，算出來的法線會互相抵銷（整片變黑）：直接朝上，跟地面一樣受光
                var n = new Vector3[v.Count];
                for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
                m.normals = n;
            }
            else m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    GameObject Part(string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = Vector3.zero;   // 網格用世界座標
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    void Build(Vector3 c)
    {
        float x0 = c.x - SizeX * 0.5f, z0 = c.z - SizeZ * 0.5f;
        const float ridge = 1.1f;   // 田壟的間距（沿 z）
        var rnd = new System.Random(42);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // 1. 土：跟著地形、一條條田壟
        var soil = new MeshBuilder();
        int nx = 48, nz = 52;
        var grid = new Vector3[(nx + 1) * (nz + 1)];
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = x0 + SizeX * i / nx, z = z0 + SizeZ * j / nz;
                float phase = (z - z0) / ridge * Mathf.PI;
                float bump = Mathf.Pow(Mathf.Abs(Mathf.Sin(phase)), 1.5f) * 0.16f;
                float edge = Mathf.Min(Mathf.Min(i, nx - i), Mathf.Min(j, nz - j)) < 1 ? 0f : 1f;
                grid[j * (nx + 1) + i] = new Vector3(x, Height(x, z) + 0.04f + bump * edge, z);
            }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i;
                soil.Quad(grid[a], grid[a + nx + 1], grid[a + nx + 2], grid[a + 1], false);
            }
        Part("Soil", soil.Build("FarmSoil"), Lit(new Color(0.33f, 0.23f, 0.15f), 0.05f));

        // 2. 作物：壟上一排排，稻苗和菜輪流
        var rice = new MeshBuilder();
        var veg = new MeshBuilder();
        int row = 0;
        for (float z = z0 + ridge * 0.5f; z < z0 + SizeZ - 0.4f; z += ridge, row++)
        {
            bool isRice = row % 2 == 0;
            for (float x = x0 + 0.8f; x < x0 + SizeX - 0.6f; x += isRice ? 0.55f : 0.8f)
            {
                float px = x + R(-0.08f, 0.08f), pz = z + R(-0.06f, 0.06f);
                Vector3 b = new Vector3(px, Height(px, pz) + 0.18f, pz);
                if (isRice)
                {
                    int blades = 6;
                    for (int k = 0; k < blades; k++)
                    {
                        float ang = k * Mathf.PI * 2f / blades + R(0f, 0.5f);
                        Vector3 lean = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * R(0.08f, 0.18f);
                        Vector3 tip = b + Vector3.up * R(0.45f, 0.65f) + lean;
                        Vector3 side = Vector3.Cross(Vector3.up, lean).normalized * 0.018f;
                        rice.Tri(b - side, b + side, tip);
                    }
                }
                else
                {
                    for (int k = 0; k < 5; k++)
                    {
                        float ang = k * Mathf.PI * 2f / 5f + R(0f, 0.4f);
                        Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector3 side = Vector3.Cross(Vector3.up, dir) * 0.09f;
                        Vector3 mid = b + dir * 0.16f + Vector3.up * 0.1f, tip = b + dir * 0.3f + Vector3.up * 0.04f;
                        veg.Quad(b - side * 0.3f, mid - side, tip, mid + side, true);
                    }
                }
            }
        }
        Part("Rice", rice.Build("FarmRice", true), Lit(new Color(0.42f, 0.62f, 0.24f), 0.2f));
        Part("Vegetables", veg.Build("FarmVegetables", true), Lit(new Color(0.3f, 0.52f, 0.2f), 0.25f));

        // 3. 竹籬笆：四周一圈，朝南（村子那邊）中間留一個口
        var fence = new MeshBuilder();
        float m = 0.6f;
        Vector3[] corners =
        {
            new Vector3(x0 - m, 0f, z0 - m), new Vector3(x0 + SizeX + m, 0f, z0 - m),
            new Vector3(x0 + SizeX + m, 0f, z0 + SizeZ + m), new Vector3(x0 - m, 0f, z0 + SizeZ + m),
        };
        for (int s = 0; s < 4; s++)
        {
            Vector3 a = corners[s], b = corners[(s + 1) % 4];
            float len = Vector3.Distance(a, b);
            int posts = Mathf.CeilToInt(len / 1.8f);
            for (int k = 0; k < posts; k++)
            {
                float t0 = k / (float)posts, t1 = (k + 1) / (float)posts;
                if (s == 0 && t0 > 0.42f && t1 < 0.62f) continue;   // 入口
                Vector3 p0 = Vector3.Lerp(a, b, t0), p1 = Vector3.Lerp(a, b, t1);
                float h0 = Height(p0.x, p0.z), h1 = Height(p1.x, p1.z);
                p0.y = h0; p1.y = h1;
                fence.Stick(p0 - Vector3.up * 0.2f, p0 + Vector3.up * 1.05f, 0.045f);
                if (s == 0 && t1 > 0.42f && t0 < 0.62f) continue;
                fence.Stick(p0 + Vector3.up * 0.45f, p1 + Vector3.up * 0.45f, 0.025f);
                fence.Stick(p0 + Vector3.up * 0.85f, p1 + Vector3.up * 0.85f, 0.025f);
            }
        }
        var fenceGo = Part("BambooFence", fence.Build("FarmFence"), Lit(new Color(0.62f, 0.55f, 0.32f), 0.25f));
        // 籬笆的碰撞：四邊各一塊細長的盒子（入口那邊分兩段）
        void Wall(Vector3 a, Vector3 b)
        {
            var w = new GameObject("FenceCollider").AddComponent<BoxCollider>();
            w.transform.SetParent(fenceGo.transform, false);
            Vector3 mid = (a + b) * 0.5f;
            mid.y = Height(mid.x, mid.z) + 0.55f;
            w.transform.SetPositionAndRotation(mid, Quaternion.LookRotation((b - a).normalized));
            w.size = new Vector3(0.12f, 1.1f, Vector3.Distance(a, b));
        }
        Wall(corners[0], Vector3.Lerp(corners[0], corners[1], 0.42f));
        Wall(Vector3.Lerp(corners[0], corners[1], 0.62f), corners[1]);
        Wall(corners[1], corners[2]);
        Wall(corners[2], corners[3]);
        Wall(corners[3], corners[0]);

        // 4. 稻草人（田中間偏北）：木樁、橫桿、稻草頭、斗笠、藍衣服
        Vector3 sc = new Vector3(c.x + R(-2f, 2f), 0f, c.z + SizeZ * 0.2f);
        sc.y = Height(sc.x, sc.z);
        var wood = new MeshBuilder();
        wood.Stick(sc - Vector3.up * 0.3f, sc + Vector3.up * 1.9f, 0.05f);
        wood.Stick(sc + Vector3.up * 1.45f - Vector3.right * 0.75f, sc + Vector3.up * 1.45f + Vector3.right * 0.75f, 0.035f);
        Part("Scarecrow_Wood", wood.Build("ScarecrowWood"), Lit(new Color(0.42f, 0.3f, 0.18f)));
        Prim(PrimitiveType.Sphere, sc + Vector3.up * 1.95f, new Vector3(0.32f, 0.36f, 0.3f), Quaternion.identity, Lit(new Color(0.85f, 0.75f, 0.45f)));
        Prim(PrimitiveType.Cylinder, sc + Vector3.up * 2.12f, new Vector3(0.75f, 0.03f, 0.75f), Quaternion.identity, Lit(new Color(0.78f, 0.66f, 0.38f)));
        Prim(PrimitiveType.Capsule, sc + Vector3.up * 2.2f, new Vector3(0.22f, 0.1f, 0.22f), Quaternion.identity, Lit(new Color(0.78f, 0.66f, 0.38f)));
        Prim(PrimitiveType.Cube, sc + Vector3.up * 1.25f, new Vector3(0.55f, 0.6f, 0.22f), Quaternion.identity, Lit(new Color(0.22f, 0.32f, 0.52f)));
        Prim(PrimitiveType.Cube, sc + Vector3.up * 1.42f, new Vector3(1.3f, 0.16f, 0.18f), Quaternion.identity, Lit(new Color(0.22f, 0.32f, 0.52f)));
        var post = new GameObject("ScarecrowCollider").AddComponent<CapsuleCollider>();
        post.transform.SetParent(transform, false);
        post.transform.position = sc + Vector3.up * 1f;
        post.radius = 0.25f;
        post.height = 2.2f;

        // 5. 田邊（入口旁）一個木水桶
        Vector3 bk = new Vector3(c.x + SizeX * 0.5f * 0.28f, 0f, z0 - 1.2f);
        bk.y = Height(bk.x, bk.z);
        Prim(PrimitiveType.Cylinder, bk + Vector3.up * 0.25f, new Vector3(0.5f, 0.25f, 0.5f), Quaternion.identity, Lit(new Color(0.45f, 0.32f, 0.2f)), true);
        Prim(PrimitiveType.Cylinder, bk + Vector3.up * 0.49f, new Vector3(0.44f, 0.01f, 0.44f), Quaternion.identity, Lit(new Color(0.25f, 0.35f, 0.42f), 0.8f));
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
}
