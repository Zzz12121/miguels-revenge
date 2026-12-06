using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run via unity command run_script, in a disposable Play session. Does not select or write a save slot.
public static class TutorialCompletionChecks
{
    const string Folder = "output/tutorial-completion";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static async Task Until(Func<bool> ready, float seconds = 60)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (!ready() && Time.realtimeSinceStartup < until) await Task.Delay(40);
        if (!ready()) throw new Exception("Timed out: " + SceneManager.GetActiveScene().name);
    }
    static void Check(bool pass, string message)
    {
        File.AppendAllText(Folder + "/checks.txt", (pass ? "PASS " : "FAIL ") + message + "\n");
        if (!pass) throw new Exception(message);
    }
    static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
    static string Label(Button button) => button.GetComponentInChildren<Text>().text;
    static Button[] Choices() => GameManager.Instance.transform.Find("GameFlowOverlay").GetComponentsInChildren<Button>();
    static void Submit(int choice)
    {
        var button = Choices()[choice];
        EventSystem.current.SetSelectedGameObject(button.gameObject);
        ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
    }
    static async Task Finish()
    {
        var gm = GameManager.Instance;
        if (!TutorialDirector.Active) gm.StartTutorial();
        await Until(() => TutorialDirector.Active && !gm.IsLoading && TutorialDirector.Instance.StepCount > 0);
        var tutorial = TutorialDirector.Instance;
        tutorial.JumpTo(tutorial.StepCount - 1);
        tutorial.Complete();
        await Until(() => tutorial.Finished && gm.IsOverlayOpen, 5);
        var buttons = Choices();
        Check(buttons.Select(Label).SequenceEqual(new[] { "返回主畫面", "正式開始遊戲", "快速遊戲模式" }), "Completion exposes exactly three requested choices");
        Check(Time.timeScale == 0 && Cursor.visible && buttons.All(b => b.interactable && b.navigation.mode != Navigation.Mode.None), "Completion pauses gameplay and supports UI navigation");
        Check(SaveSystem.ActiveSlot == -1, "Tutorial has no active save slot");
    }
    static async Task Arrive(string scene)
    {
        await Until(() => SceneManager.GetActiveScene().name == scene && !GameManager.Instance.IsLoading);
        await Task.Delay(300);
    }
    public static string Prepare()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + "/checks.txt", "");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Tutorial.unity");
        var type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        var view = EditorWindow.GetWindow(type);
        view.position = new Rect(100, 100, 1280, 720);
        return "Prepared tutorial and Game View";
    }
    public static async Task<string> ReturnToMenu()
    {
        await Finish();
        await Task.Delay(400);
        Capture("completion");
        Submit(0);
        await Arrive(GameManager.Instance.mainMenuScene);
        Check(!((bool)Get(Object.FindAnyObjectByType<MainMenu>(), "panelOpen")) && !MainMenu.SelectSaveOnArrival, "Return opens the ordinary main menu");
        Check(Time.timeScale == 1 && Cursor.visible, "Main menu restores normal time and cursor");
        return "Return route passed";
    }
    public static async Task<string> FormalGame()
    {
        await Finish();
        Submit(1);
        await Arrive(GameManager.Instance.mainMenuScene);
        var menu = Object.FindAnyObjectByType<MainMenu>();
        Check((bool)Get(menu, "panelOpen") && !MainMenu.SelectSaveOnArrival && SaveSystem.ActiveSlot == -1, "Formal game opens save selection without choosing or modifying a slot");
        Capture("save-selection");
        GameManager.Instance.GoToMainMenu();
        await Arrive(GameManager.Instance.mainMenuScene);
        Check(!(bool)Get(Object.FindAnyObjectByType<MainMenu>(), "panelOpen"), "Direct save-selection request is consumed only once");
        return "Formal route passed";
    }
    public static async Task<string> QuickGame()
    {
        // Tutorial restores this old bow unlock at completion; unloading it must not overwrite fresh quick-game defaults.
        PlayerLoadout.RestoreSaved(WeaponLoadout.Greatsword, WeaponLoadout.Greatsword, true, 3);
        await Finish();
        StoryProgress.Current.cycles = 5;
        StoryProgress.Current.cycleStep = 2;
        Submit(2);
        Check(SaveSystem.ActiveSlot == -1 && StoryProgress.Current.cycles == 0 && StoryProgress.Current.cycleStep == 0 &&
              VillageProgress.GateUnlocked && StoryProgress.Current.openingSeen && DojoGateArrival.Pending, "Quick mode starts a fresh unsaved journey via the village back-door arrival");
        Check(Get(GameManager.Instance, "levelEntryState") == null && !PlayerLoadout.BowUnlocked, "Quick mode discards tutorial player state and loadout");
        await Arrive(DojoGateArrival.DojoScene);
        await Task.Delay(1200); // 超過原先自動推門的延遲，確認沒有延後啟動演出。
        var gate = Object.FindAnyObjectByType<DojoCourtyardGate>();
        var opening = Object.FindAnyObjectByType<DojoOpeningCutscene>();
        Check(!DojoGateArrival.Pending && !TutorialDirector.Active && !PlayerLoadout.BowUnlocked && SaveSystem.ActiveSlot == -1,
              "Dojo arrival consumes its request without leaking tutorial state or selecting a save");
        Check(!gate.IsOpen && !opening.IsPlaying && gate.CanInteract() && PlayerHealth.Find().GetComponent<ThirdPersonController>().inputEnabled,
              "Quick arrival leaves the gate closed, opening idle and player in control within interaction range");
        Capture("quick-dojo");
        Check(gate.TryToggle(), "Player can manually push the gate after quick arrival");
        await Until(() => opening.IsPlaying, 5);
        Check(opening.IsPlaying, "Manual push starts the normal opening");
        return "Quick route passed";
    }
    static void Capture(string name)
    {
        var type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        var view = Resources.FindObjectsOfTypeAll(type).First();
        var rt = (RenderTexture)type.GetField("m_RenderTexture", Private).GetValue(view);
        if (rt == null) throw new Exception("Game View did not render");
        var old = RenderTexture.active;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            if (SystemInfo.graphicsUVStartsAtTop)
            {
                var pixels = image.GetPixels();
                for (int y = 0; y < rt.height / 2; y++)
                    for (int x = 0; x < rt.width; x++)
                    {
                        int a = y * rt.width + x, b = (rt.height - 1 - y) * rt.width + x;
                        (pixels[a], pixels[b]) = (pixels[b], pixels[a]);
                    }
                image.SetPixels(pixels);
                image.Apply();
            }
            File.WriteAllBytes(Folder + "/" + name + ".png", image.EncodeToPNG());
        }
        finally { RenderTexture.active = old; Object.DestroyImmediate(image); }
    }
}
