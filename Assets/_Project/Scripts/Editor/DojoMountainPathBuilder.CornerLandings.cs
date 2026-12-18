using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 山路急彎（之字形轉角）改成一整塊平的石台，避免玩家在轉角被交錯的石板、路緣石卡住：
///   1. 轉角半徑 LandingRadius 內的地形壓平到轉角路面的高度，往外 LandingBlend 公尺慢慢接回原本的坡
///   2. 石板（Mesh_DM_StoneSteps）在石台範圍內的整塊拿掉，範圍外的跟著新地形上下移
///   3. 石台範圍內的路緣石、路邊矮灌木拿掉；石燈籠往外推到石台邊；扶手、樹等其他擺設跟著新地形上下移
///   4. 放一塊圓形大石台（有碰撞），頂面比地形高一點點（小於角色的 stepOffset，走得上去）
/// Build() 重建時會自動做；已經建好的道場用選單「道場：山路轉角改成平台」直接套在 Prefab 上（只能套一次，重建後才能再套）。
/// </summary>
public static partial class DojoMountainPathBuilder
{
    const string LandingGroupName = "CornerLandings";
    const float LandingMinTurn = 40f;      // 轉彎超過幾度才算轉角（之字形的急彎）
    const float LandingRadius = 3.4f;      // 平台半徑（路寬 3.8m，急彎兩段路都蓋得到）
    const float LandingBlend = 4.5f;       // 平台外多少公尺內地形慢慢接回原本的坡
    const float LandingTopAbove = 0.12f;   // 平台頂面比壓平的地形高多少（< CharacterController.stepOffset 0.35）

    [MenuItem("GeminiGrowUp/道場：山路轉角改成平台")]
    static void ApplyCornerLandingsToPrefab()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root.transform.Find(LandingGroupName) != null)
            {
                Debug.LogWarning("[DojoMountain] 山路轉角已經是平台了（要重做請先重建後山）");
                return;
            }
            if (BuildCornerLandings(root.transform) > 0) PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    /// <summary>轉角改平台。回傳做了幾個轉角</summary>
    static int BuildCornerLandings(Transform root)
    {
        var terrain = root.GetComponentInChildren<Terrain>(true);
        if (terrain == null || terrain.terrainData == null) { Debug.LogError("[DojoMountain] 找不到山路地形"); return 0; }

        // ---- 找轉角 ----
        var corners = new List<Vector3>();
        for (int i = 1; i < PathPts.Length - 1; i++)
        {
            var a = PathPts[i - 1]; var c = PathPts[i]; var b = PathPts[i + 1];
            var d0 = new Vector3(c.x - a.x, 0f, c.z - a.z); var d1 = new Vector3(b.x - c.x, 0f, b.z - c.z);
            if (Vector3.Angle(d0, d1) < LandingMinTurn) continue;
            if (c.x < TrailStartX + LandingRadius) continue;
            if (Vector2.Distance(new Vector2(c.x, c.z), new Vector2(Plateau.x, Plateau.z)) < PlateauRadius + LandingRadius + LandingBlend) continue;
            corners.Add(c);
        }
        if (corners.Count == 0) return 0;

        var td = terrain.terrainData;
        Vector3 tPos = terrain.transform.position, tSize = td.size;
        float OrigHeight(float x, float z) => tPos.y + td.GetInterpolatedHeight((x - tPos.x) / tSize.x, (z - tPos.z) / tSize.z);

        // 這一點的地形要往平台高度拉多少（0 = 不動、1 = 完全壓平）
        float Weight(float x, float z, out float target)
        {
            float best = 0f; target = 0f;
            foreach (var c in corners)
            {
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z));
                if (d > LandingRadius + LandingBlend) continue;
                float disk = 1f - Smooth(LandingRadius, LandingRadius + 1.5f, d);
                // 路面上的坡度接回來的範圍長一點；路外（山坡）短一點，不要改太多山形
                float onPath = (1f - Smooth(LandingRadius, LandingRadius + LandingBlend, d)) * (1f - Smooth(PathHalfWidth + 0.5f, PathHalfWidth + 2.5f, DistToPath(x, z, out _)));
                float w = Mathf.Max(disk, onPath);
                if (w > best) { best = w; target = c.y; }
            }
            return best;
        }
        float Delta(Vector3 p) { float w = Weight(p.x, p.z, out var target); return w <= 0f ? 0f : w * (target - OrigHeight(p.x, p.z)); }
        bool InLanding(Vector3 p, float pad, out Vector3 corner)
        {
            foreach (var c in corners)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z)) < LandingRadius + pad) { corner = c; return true; }
            corner = default; return false;
        }

        // ---- 石板：平台內拿掉，附近跟著地形移（Delta 要在改地形之前算）----
        Material slabMat = null;
        var steps = root.Find("StoneSteps/StoneSteps");
        var stepsFilter = steps != null ? steps.GetComponent<MeshFilter>() : null;
        if (stepsFilter != null && stepsFilter.sharedMesh != null)
        {
            slabMat = steps.GetComponent<MeshRenderer>().sharedMaterial;
            var mesh = stepsFilter.sharedMesh;
            var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var tris = mesh.triangles;
            const int perBox = 24;   // 內建 Cube：24 個頂點、36 個索引，CombineMeshes 照順序接起來
            if (v.Length % perBox == 0 && tris.Length == v.Length / perBox * 36)
            {
                var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new List<int>();
                var m = steps.localToWorldMatrix; var inv = steps.worldToLocalMatrix;
                int removed = 0;
                for (int b = 0; b < v.Length / perBox; b++)
                {
                    Vector3 center = Vector3.zero;
                    for (int k = 0; k < perBox; k++) center += m.MultiplyPoint3x4(v[b * perBox + k]);
                    center /= perBox;
                    if (InLanding(center, 0.15f, out _)) { removed++; continue; }
                    float dy = Delta(center);
                    int baseIndex = nv.Count;
                    for (int k = 0; k < perBox; k++)
                    {
                        nv.Add(inv.MultiplyPoint3x4(m.MultiplyPoint3x4(v[b * perBox + k]) + Vector3.up * dy));
                        nn.Add(n[b * perBox + k]); nuv.Add(uv[b * perBox + k]);
                    }
                    for (int k = 0; k < 36; k++) nt.Add(tris[b * 36 + k] - b * perBox + baseIndex);
                }
                mesh.Clear();
                mesh.indexFormat = nv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(nv); mesh.SetNormals(nn); mesh.SetUVs(0, nuv); mesh.SetTriangles(nt, 0);
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                Debug.Log($"[DojoMountain] 轉角平台：拿掉 {removed} 塊石板");
            }
            else Debug.LogWarning("[DojoMountain] 石板 Mesh 不是一塊塊 Cube 接起來的，石板沒有調整");
        }

        // ---- 其他擺設：平台內的路緣石、矮灌木拿掉，石燈籠推到平台外，其餘跟著地形上下移 ----
        var kill = new List<GameObject>();
        foreach (Transform group in root)
        {
            if (group.GetComponent<Terrain>() != null || group.name == "StoneSteps") continue;
            foreach (Transform t in group)
            {
                var p = t.position;
                if ((t.name == "Curb" || t.name == "TrailUnderstory") && InLanding(p, 0.6f, out _)) { kill.Add(t.gameObject); continue; }
                if (t.name == "PathLantern" && InLanding(p, 0.7f, out var lc))
                {
                    var flat = new Vector3(p.x - lc.x, 0f, p.z - lc.z);
                    if (flat.sqrMagnitude < 1e-4f) flat = Vector3.right;
                    var np = new Vector3(lc.x, 0f, lc.z) + flat.normalized * (LandingRadius + 0.9f);
                    np.y = p.y + Delta(np) + (OrigHeight(np.x, np.z) - OrigHeight(p.x, p.z));
                    t.position = np;
                    continue;
                }
                if (t.name == "RailBar")
                {
                    // 扶手橫桿：兩端各自跟著地形移，重新接起來
                    float r = t.localScale.x * 0.5f, half = t.localScale.y - r;
                    var a = p - t.up * half; var b = p + t.up * half;
                    a.y += Delta(a); b.y += Delta(b);
                    var dir = b - a;
                    t.position = (a + b) * 0.5f;
                    t.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                    t.localScale = new Vector3(r * 2f, dir.magnitude * 0.5f + r, r * 2f);
                    continue;
                }
                float dy = Delta(p);
                if (Mathf.Abs(dy) > 1e-3f) t.position = p + Vector3.up * dy;
            }
        }
        foreach (var go in kill) Object.DestroyImmediate(go);

        // ---- 地形壓平 ----
        int res = td.heightmapResolution;
        var h = td.GetHeights(0, 0, res, res);
        for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = tPos.x + xi / (float)(res - 1) * tSize.x, z = tPos.z + zi / (float)(res - 1) * tSize.z;
                float w = Weight(x, z, out var target);
                if (w <= 0f) continue;
                float y = tPos.y + h[zi, xi] * tSize.y;
                h[zi, xi] = Mathf.Clamp01((Mathf.Lerp(y, target, w) - tPos.y) / tSize.y);
            }
        td.SetHeights(0, 0, h);
        EditorUtility.SetDirty(td);

        // ---- 石台 ----
        var g = Group(LandingGroupName, root);
        var mat = slabMat != null ? slabMat : mRock;
        for (int i = 0; i < corners.Count; i++)
        {
            var c = corners[i];
            float top = c.y + LandingTopAbove;
            const float thick = 0.6f;
            var slab = Prim(PrimitiveType.Cylinder, g, $"CornerLanding_{i}", new Vector3(c.x, top - thick * 0.5f, c.z), Vector3.zero, new Vector3(LandingRadius * 2f, thick * 0.5f, LandingRadius * 2f), mat);
            slab.AddComponent<MeshCollider>().sharedMesh = slab.GetComponent<MeshFilter>().sharedMesh;
            // 外圈矮一點的石緣：看起來是砌出來的台，不是一塊圓餅
            var rim = Prim(PrimitiveType.Cylinder, g, $"CornerLanding_{i}_Rim", new Vector3(c.x, top - 0.08f - thick * 0.5f, c.z), new Vector3(0f, 11f, 0f), new Vector3(LandingRadius * 2f + 0.45f, thick * 0.5f, LandingRadius * 2f + 0.45f), mat);
            rim.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        Debug.Log($"[DojoMountain] 山路 {corners.Count} 個急彎改成平台（半徑 {LandingRadius}m）");
        return corners.Count;
    }
}
