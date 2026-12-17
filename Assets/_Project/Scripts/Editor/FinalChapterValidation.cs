#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Runs an isolated Play Mode probe without changing the saved scene list or the user's save slots.</summary>
[InitializeOnLoad]
public static class FinalChapterValidation
{
    const string Prefix="ChapterQA.";
    static FinalChapterValidation()
    {
        EditorApplication.playModeStateChanged-=State;
        EditorApplication.playModeStateChanged+=State;
    }

    public static void Run(string scenario,string folder,int watchdog=450)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed)
            throw new InvalidOperationException("Wait for compilation and exit Play Mode before running a probe.");
        string scene=scenario.StartsWith("range",StringComparison.Ordinal)?RangeInputSettings.SceneName:"MainMenu";
        var menu=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/"+scene+".unity");
        if(!menu) throw new FileNotFoundException(scene+" is missing.");
        SessionState.SetString(Prefix+"prior",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)??"");
        SessionState.SetString(Prefix+"mode",scenario);
        SessionState.SetString(Prefix+"folder",Path.GetFullPath(folder));
        SessionState.SetString(Prefix+"watchdog",watchdog.ToString());
        EditorSceneManager.playModeStartScene=menu;
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (state!=PlayModeStateChange.EnteredEditMode || !FinalChapterProbe.Isolated) return;
        var prior=SessionState.GetString(Prefix+"prior","");
        EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(prior)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
        foreach (var k in new[]{"mode","folder","prior","watchdog","take","coverage"}) SessionState.EraseString(Prefix+k);
    }
}
#endif
