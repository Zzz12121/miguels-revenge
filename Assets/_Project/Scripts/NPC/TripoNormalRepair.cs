using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 修 Tripo 模型裡「一半的面朝內」的網格（老漁夫、女書生、藥師。老漁夫：臉、手、斗笠、蓑衣的法線朝裡面，長袍是對的）。
/// 材質是兩面都畫（_Cull = 0），所以看得到，但打光時法線朝內 → 整片變暗、只剩天空的藍色反光，看起來像半透明。
///
/// 做法（只在遊戲裡複製一份網格來改，原始的 FBX 不動）：
///   每個頂點找最近的一根骨頭，「骨頭 → 頂點」就是往外的方向；法線跟它相反就算朝內。
///   每個點的判斷跟相鄰的點平均兩次（避免腋下、衣服摺痕這種凹的地方被翻錯），平均下來朝內的就把法線翻過來
///   （切線的 w 也一起反過來，法線貼圖的凹凸才不會跟著反）。頭以上（斗笠）往外的方向偏向上面。
///   接著每個三角形做成正反兩片、材質改成只畫正面（複製一份材質）：兩層的衣服、很薄的布，
///   不管從哪邊看，看到的那一片法線都朝著鏡頭，不會再有一塊塊發白的地方。
/// 進場景時找用到這些網格的 SkinnedMeshRenderer，裝上這個元件；在 StripMeshParts（-100）換好網格之後才改。
/// </summary>
[DefaultExecutionOrder(50)]
public sealed class TripoNormalRepair : MonoBehaviour
{
    /// <summary>要修的網格（名字開頭）</summary>
    static readonly string[] Targets =
    {
        "tripo_node_68ae7a6f",   // 老漁夫（Models/JapaneseVillage/Fisherman）
        "tripo_node_ca16320b",   // 女書生
        "tripo_node_b8f17cfa",   // 藥師（StripMeshParts 拿掉一部分之後叫 ..._Stripped）
    };

    static readonly Dictionary<Mesh, Mesh> cache = new Dictionary<Mesh, Mesh>();
    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); cullBack.Clear(); hooked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => Scan();
        }
        Scan();
    }

    static void Scan()
    {
        foreach (var smr in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (smr.sharedMesh != null && IsTarget(smr.sharedMesh) && smr.GetComponent<TripoNormalRepair>() == null)
                smr.gameObject.AddComponent<TripoNormalRepair>();
    }

    static bool IsTarget(Mesh m)
    {
        foreach (var t in Targets) if (m.name.StartsWith(t)) return true;
        return false;
    }

    void Start()
    {
        var smr = GetComponent<SkinnedMeshRenderer>();
        if (smr == null || smr.sharedMesh == null) return;
        var src = smr.sharedMesh;
        if (cache.ContainsValue(src)) return;   // 已經是修過的
        if (!cache.TryGetValue(src, out var fixedMesh))
        {
            fixedMesh = Build(smr, src);
            cache[src] = fixedMesh;
        }
        if (fixedMesh == null) return;
        smr.sharedMesh = fixedMesh;
        if (fixedMesh.vertexCount == src.vertexCount * 2) UseCullBack(smr);
    }

    static Mesh Build(SkinnedMeshRenderer smr, Mesh src)
    {
        if (!src.isReadable) { Debug.LogWarning($"[TripoNormalRepair] {src.name} 沒開 Read/Write，修不了"); return null; }
        var normals = src.normals;
        var tangents = src.tangents;
        int n = normals.Length;
        if (n == 0) return null;

        // 目前的姿勢：頂點和法線轉到世界座標（BakeMesh 含縮放，再轉位置和旋轉）
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        var bv = baked.vertices;
        var bn = baked.normals;
        Destroy(baked);
        if (bv.Length != n || bn.Length != n) return null;
        var tr = smr.transform;

        // 骨架：每根骨頭跟它的父骨頭連成一段
        var segs = new List<(Vector3 a, Vector3 b)>();
        var boneSet = new HashSet<Transform>(smr.bones);
        float headY = float.NegativeInfinity;
        foreach (var b in smr.bones)
        {
            if (b == null) continue;
            if (b.parent != null && boneSet.Contains(b.parent)) segs.Add((b.parent.position, b.position));
            string bn0 = b.name.ToLowerInvariant();
            if (bn0.EndsWith("head")) headY = Mathf.Max(headY, b.position.y);
        }
        if (segs.Count == 0) return null;

        // 每個頂點：法線跟「最近的骨頭 → 頂點」同向 = +1，反向 = -1
        var sign = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 w = tr.position + tr.rotation * bv[i];
            Vector3 nw = tr.rotation * bn[i];
            float best = float.MaxValue;
            Vector3 q = w;
            foreach (var s in segs)
            {
                Vector3 d = s.b - s.a;
                float t = Mathf.Clamp01(Vector3.Dot(w - s.a, d) / Mathf.Max(d.sqrMagnitude, 1e-8f));
                Vector3 p = s.a + d * t;
                float dist = (w - p).sqrMagnitude;
                if (dist < best) { best = dist; q = p; }
            }
            Vector3 outward = (w - q).normalized;
            if (w.y > headY + 0.02f) outward += Vector3.up;   // 斗笠：往外偏向上
            sign[i] = Vector3.Dot(nw, outward) >= 0f ? 1f : -1f;
        }

        // 相鄰的點平均兩次（同一個位置但不同 UV 的點也算相鄰：用三角形連起來的）
        var tris = src.triangles;
        var neighbors = new List<int>[n];
        for (int i = 0; i < tris.Length; i += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = tris[i + k], b = tris[i + (k + 1) % 3];
                (neighbors[a] ??= new List<int>(6)).Add(b);
                (neighbors[b] ??= new List<int>(6)).Add(a);
            }
        for (int pass = 0; pass < 2; pass++)
        {
            var next = new float[n];
            for (int i = 0; i < n; i++)
            {
                float sum = sign[i];
                int cnt = 1;
                if (neighbors[i] != null) foreach (int j in neighbors[i]) { sum += sign[j]; cnt++; }
                next[i] = sum / cnt;
            }
            sign = next;
        }

        int flipped = 0;
        bool hasTangents = tangents != null && tangents.Length == n;
        for (int i = 0; i < n; i++)
        {
            if (sign[i] >= 0f) continue;
            normals[i] = -normals[i];
            if (hasTangents) tangents[i].w = -tangents[i].w;
            flipped++;
        }
        Debug.Log($"[TripoNormalRepair] {src.name}: 翻了 {flipped} / {n} 個頂點的法線");
        return DoubleSided(src, normals, hasTangents ? tangents : null);
    }

    /// <summary>
    /// 每個三角形做成正反兩片（只畫正面的材質）：正面的法線照上面修好的，反面的法線反過來。
    /// 這樣不管從哪一邊看，看得到的那一片法線都朝著鏡頭（兩層的衣服、很薄的布也不會打錯光）。
    /// </summary>
    static Mesh DoubleSided(Mesh src, Vector3[] normals, Vector4[] tangents)
    {
        int n = src.vertexCount;
        if (src.blendShapeCount > 0) { var c = Instantiate(src); c.normals = normals; if (tangents != null) c.tangents = tangents; return c; }
        float front = FrontSign();
        var v = src.vertices;
        var verts = new Vector3[n * 2];
        var nrm = new Vector3[n * 2];
        Vector4[] tan = tangents != null ? new Vector4[n * 2] : null;
        for (int i = 0; i < n; i++)
        {
            verts[i] = verts[i + n] = v[i];
            nrm[i] = normals[i]; nrm[i + n] = -normals[i];
            if (tan != null) { tan[i] = tangents[i]; tan[i + n] = new Vector4(tangents[i].x, tangents[i].y, tangents[i].z, -tangents[i].w); }
        }
        var mesh = new Mesh { name = src.name + " (fixed, two sided)", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.normals = nrm;
        if (tan != null) mesh.tangents = tan;
        var uvs = new List<Vector2>();
        for (int ch = 0; ch < 4; ch++)
        {
            src.GetUVs(ch, uvs);
            if (uvs.Count != n) continue;
            uvs.AddRange(uvs.ToArray());
            mesh.SetUVs(ch, uvs);
        }
        var colors = src.colors;
        if (colors != null && colors.Length == n) { var cc = new Color[n * 2]; colors.CopyTo(cc, 0); colors.CopyTo(cc, n); mesh.colors = cc; }
        var bw = src.boneWeights;
        if (bw != null && bw.Length == n) { var b2 = new BoneWeight[n * 2]; bw.CopyTo(b2, 0); bw.CopyTo(b2, n); mesh.boneWeights = b2; }
        mesh.bindposes = src.bindposes;
        mesh.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var t = src.GetTriangles(s);
            var outT = new int[t.Length * 2];
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                // 正面那片的繞行方向要跟法線同一邊
                Vector3 g = Vector3.Cross(v[b] - v[a], v[c] - v[a]) * front;
                if (Vector3.Dot(g, normals[a] + normals[b] + normals[c]) < 0f) { int x = b; b = c; c = x; }
                outT[i * 2] = a; outT[i * 2 + 1] = b; outT[i * 2 + 2] = c;
                outT[i * 2 + 3] = a + n; outT[i * 2 + 4] = c + n; outT[i * 2 + 5] = b + n;
            }
            mesh.SetTriangles(outT, s, false);
        }
        mesh.bounds = src.bounds;
        return mesh;
    }

    /// <summary>Unity 的正面：三角形 (a, b, c) 的 Cross(b - a, c - a) 跟正面的法線同向是 +1，反向是 -1（量一次）</summary>
    static float FrontSign()
    {
        var m = new Mesh { vertices = new[] { Vector3.zero, Vector3.up, Vector3.right }, triangles = new[] { 0, 1, 2 } };
        m.RecalculateNormals();
        float s = Vector3.Dot(Vector3.Cross(Vector3.up, Vector3.right), m.normals[0]) >= 0f ? 1f : -1f;
        Destroy(m);
        return s;
    }

    static readonly Dictionary<Material, Material> cullBack = new Dictionary<Material, Material>();

    /// <summary>正反兩片都做好了：材質改成只畫正面（複製一份，原本的材質資產不動）</summary>
    static void UseCullBack(SkinnedMeshRenderer smr)
    {
        var mats = smr.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            var m = mats[i];
            if (m == null || !m.HasProperty("_Cull")) continue;
            if (!cullBack.TryGetValue(m, out var c))
            {
                c = new Material(m) { name = m.name + " (cull back)" };
                c.SetFloat("_Cull", 2f);
                c.doubleSidedGI = false;
                cullBack[m] = c;
            }
            mats[i] = c;
        }
        smr.sharedMaterials = mats;
    }
}
