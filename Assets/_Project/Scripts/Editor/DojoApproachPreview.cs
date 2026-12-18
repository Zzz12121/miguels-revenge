using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Draws the outdoor dressing in edit mode without adding objects to the saved scene.</summary>
[InitializeOnLoad]
internal static class DojoApproachPreview
{
    const string FocusMenu = "Tools/Inkbound Town/Focus Dojo Entrance";
    static Draw[] draws;
    static Material[] materials;

    readonly struct Draw
    {
        public readonly Mesh mesh;
        public readonly Matrix4x4 transform;
        public readonly RenderParams render;

        public Draw(DojoApproachScenery.Piece piece, Material material)
        {
            mesh = piece.mesh;
            transform = Matrix4x4.TRS(piece.position, Quaternion.Euler(0, piece.yaw, 0), piece.scale);
            bool cast = piece.surface < 2 && mesh.name is not ("Sedge" or "Shale" or "Apron");
            render = new RenderParams(material)
            {
                shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.Camera
            };
        }
    }

    static DojoApproachPreview()
    {
        SceneView.beforeSceneGui += Render;
        EditorSceneManager.sceneClosed += OnSceneClosed;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.projectChanged += ResetPreview;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.quitting += Clear;
    }

    static bool InDojo()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
            return false;
        var scene = SceneManager.GetSceneByPath(DojoApproachScenery.ScenePath);
        return scene.IsValid() && scene.isLoaded;
    }

    static void Render(SceneView view)
    {
        if (Event.current.type != EventType.Repaint || !view.camera || !InDojo()) return;
        draws ??= Build();
        foreach (var draw in draws)
        {
            if (!draw.mesh) continue;
            var render = draw.render;
            render.camera = view.camera;
            Graphics.RenderMesh(in render, draw.mesh, 0, draw.transform);
        }
    }

    static Draw[] Build()
    {
        var shader = Resources.Load<Shader>(DojoApproachScenery.Ink + "Weathered");
        var stone = Resources.Load<Texture2D>(DojoApproachScenery.Ink + "Porphyry");
        var timber = Resources.Load<Texture2D>(DojoApproachScenery.Ink + "Cypress");
        if (!shader || !shader.isSupported || !stone || !timber) return Array.Empty<Draw>();

        var layout = DojoApproachScenery.Layout(InkFolio.Read("Courtyard"));
        if (layout.Count == 0) return Array.Empty<Draw>();
        materials = new Material[5];
        for (int i = 0; i < materials.Length; i++)
        {
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
            material.SetTexture("_Masonry", stone);
            material.SetTexture("_Lumber", timber);
            material.SetFloat("_Kind", i == 0 ? 0 : i == 1 ? 3 : 6);
            if (i >= 2)
            {
                material.SetColor("_Sun", DojoApproachScenery.RidgeSky);
                material.SetFloat("_Far", DojoApproachScenery.RidgeHaze(i - 2));
            }
            materials[i] = material;
        }

        var result = new Draw[layout.Count];
        for (int i = 0; i < result.Length; i++) result[i] = new Draw(layout[i], materials[layout[i].surface]);
        return result;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change is PlayModeStateChange.ExitingEditMode or PlayModeStateChange.EnteredEditMode)
            ResetPreview();
    }

    static void OnSceneClosed(Scene scene)
    {
        if (scene.path == DojoApproachScenery.ScenePath || !InDojo()) Clear();
    }

    static void ResetPreview()
    {
        if (draws == null) return;
        Clear();
        SceneView.RepaintAll();
    }

    static void Clear()
    {
        draws = null;
        if (materials == null) return;
        foreach (var material in materials)
            if (material) UnityEngine.Object.DestroyImmediate(material);
        materials = null;
    }

    [MenuItem(FocusMenu, true)]
    static bool CanFocusEntrance() => InDojo();

    [MenuItem(FocusMenu)]
    static void FocusEntrance()
    {
        var view = SceneView.lastActiveSceneView;
        if (!view) view = EditorWindow.GetWindow<SceneView>();
        view.LookAt(new Vector3(0, 2, -12), Quaternion.Euler(17, -14, 0), 24, false, false);
        view.Focus();
    }
}
