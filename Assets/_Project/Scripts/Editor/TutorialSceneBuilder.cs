#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 選單：GeminiGrowUp > 建立新手教學場景
/// 一塊平地：玩家、一隻骷髏騎士、互動石碑、跳台、牽引木樁、TutorialDirector（教學流程）。
/// 存在 Assets/_Project/Scenes/Tutorial.unity，並加進 Build Settings 最後面。可以重複執行（會覆蓋場景）。
/// </summary>
public static class TutorialSceneBuilder
{
    const string Root = "Assets/_Project";
    public const string ScenePath = Root + "/Scenes/Tutorial.unity";

    [MenuItem("GeminiGrowUp/建立新手教學場景 (Build Tutorial Scene)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/PlayerRig.prefab");
        var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Enemy_SkeletonKnight.prefab");
        if (rigPrefab == null || enemyPrefab == null) { Debug.LogError("[Tutorial] 找不到 PlayerRig 或 Enemy_SkeletonKnight"); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Material floor = Mat("M_Floor"), wall = Mat("M_Wall"), block = Mat("M_Block"), wood = Mat("M_TorchWood"), glow = Mat("M_CheckpointGlow");

        // ---------- 光 ----------
        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft;
        sun.color = new Color(1f, .95f, .86f);
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.55f, .62f, .72f);
        RenderSettings.ambientEquatorColor = new Color(.42f, .43f, .45f);
        RenderSettings.ambientGroundColor = new Color(.22f, .22f, .22f);

        // ---------- 場地（地板上表面 y = 0） ----------
        var level = new GameObject("Level").transform;
        const float size = 60f, half = size * .5f, h = 5f;
        Box("Floor", level, new Vector3(0f, -.5f, 0f), new Vector3(size, 1f, size), floor);
        Box("Wall_N", level, new Vector3(0f, h * .5f, half), new Vector3(size, h, 1f), wall);
        Box("Wall_S", level, new Vector3(0f, h * .5f, -half), new Vector3(size, h, 1f), wall);
        Box("Wall_E", level, new Vector3(half, h * .5f, 0f), new Vector3(1f, h, size), wall);
        Box("Wall_W", level, new Vector3(-half, h * .5f, 0f), new Vector3(1f, h, size), wall);
        Box("JumpBlock_Low", level, new Vector3(-13f, .5f, -8f), new Vector3(4f, 1f, 4f), block);
        Box("JumpBlock_High", level, new Vector3(-18f, 1f, -8f), new Vector3(4f, 2f, 4f), block);

        // 牽引練習用的木樁（不會被拖走）
        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "TetherPost";
        post.transform.SetParent(level, false);
        post.transform.position = new Vector3(16f, 2f, 6f);
        post.transform.localScale = new Vector3(.7f, 2f, .7f);
        post.GetComponent<MeshRenderer>().sharedMaterial = wood;
        post.AddComponent<TetherInteractable>().mode = TetherInteractable.TetherMode.StaticAnchor;

        // 互動練習的石碑
        var stele = new GameObject("Stele").transform;
        stele.SetParent(level, false);
        stele.position = new Vector3(9f, 0f, -8f);
        Box("Base", stele, new Vector3(9f, .15f, -8f), new Vector3(1.8f, .3f, 1.1f), wall);
        Box("Slab", stele, new Vector3(9f, 1.25f, -8f), new Vector3(1.2f, 1.9f, .3f), wall);
        var rune = Box("Rune", stele, new Vector3(9f, 1.35f, -8.17f), new Vector3(.5f, 1.1f, .06f), glow);
        Object.DestroyImmediate(rune.GetComponent<Collider>());
        rune.isStatic = false;

        // ---------- 玩家、敵人 ----------
        // 玩家的膠囊中心在 transform，腳底在下面 1 公尺左右：放高一點讓它落地
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
        rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, -8f), Quaternion.identity);
        var body = rig.GetComponentInChildren<CharacterController>();
        LiftToFloor(rig.transform, body);

        var enemyGo = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
        enemyGo.transform.SetPositionAndRotation(new Vector3(0f, 0f, 8f), Quaternion.Euler(0f, 180f, 0f));
        LiftToFloor(enemyGo.transform, enemyGo.GetComponent<CharacterController>());

        new GameObject("PlayerHitFeedback").AddComponent<PlayerHitFeedback>();
        var director = new GameObject("TutorialDirector").AddComponent<TutorialDirector>();
        director.enemy = enemyGo.GetComponent<EnemyAI>();
        director.stele = stele;

        EditorSceneManager.SaveScene(scene, ScenePath);
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == ScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));   // 加在最後面：不改變原本的順序
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        Debug.Log($"[Tutorial] 已建立新手教學場景：{ScenePath}");
    }

    static void LiftToFloor(Transform root, CharacterController cc)
    {
        if (cc == null) return;
        Vector3 center = cc.transform.TransformPoint(cc.center);
        float bottom = center.y - cc.height * .5f * cc.transform.lossyScale.y;
        root.position += Vector3.up * (.06f - bottom);
    }

    static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }
}
#endif
