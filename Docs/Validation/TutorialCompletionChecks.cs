using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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
    static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    static string Label(Button button) => button.GetComponentInChildren<Text>().text;
    static Button[] Choices() => GameManager.Instance.transform.Find("GameFlowOverlay").GetComponentsInChildren<Button>();
    static string[] CompletionLabels(bool resume) => new[] { "返回主畫面", "正式開始遊戲", "快速遊戲模式", resume ? "回到新手訓練" : "再次新手訓練" };
    static void Submit(int choice)
    {
        var button = Choices()[choice];
        EventSystem.current.SetSelectedGameObject(button.gameObject);
        ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
    }
    static async Task Finish(bool early = false)
    {
        var gm = GameManager.Instance;
        if (!TutorialDirector.Active) gm.StartTutorial();
        await Until(() => TutorialDirector.Active && !gm.IsLoading && TutorialDirector.Instance.StepCount > 0);
        var tutorial = TutorialDirector.Instance;
        if (early) tutorial.FinishTutorial();
        else { tutorial.JumpTo(tutorial.StepCount - 1); tutorial.Complete(); }
        await Until(() => tutorial.Finished && gm.IsOverlayOpen, 5);
        var buttons = Choices();
        Check(buttons.Select(Label).SequenceEqual(CompletionLabels(early)), "Completion exposes the four requested choices");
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
        await Finish(early: true);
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

    public static async Task<string> NavigationAndEarlyFinish()
    {
        var tutorial = TutorialDirector.Instance;
        var gm = GameManager.Instance;
        await Until(() => tutorial != null && tutorial.StepCount > 0 && !gm.IsLoading);
        var previousKeyboard = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        async Task Press(Key key)
        {
            int frame = Time.frameCount;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await Until(() => Time.frameCount >= frame + 2, 5);
            frame = Time.frameCount;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Until(() => Time.frameCount >= frame + 2, 5);
        }
        try
        {
            tutorial.JumpTo(0);
            float begun = (float)Get(tutorial, "begunAt");
            await Press(Key.UpArrow);
            Check(tutorial.StepIndex == 0 && (float)Get(tutorial, "begunAt") == begun, "Up at the first training does nothing and does not restart it");
            for (int i = 1; i < tutorial.StepCount; i++)
            {
                tutorial.JumpTo(i);
                await Press(Key.UpArrow);
                Check(tutorial.StepIndex == i - 1, "Keyboard Up returns from training " + i + " to " + (i - 1));
                await Press(Key.DownArrow);
                Check(tutorial.StepIndex == i, "Keyboard Down advances from training " + (i - 1) + " to " + i);
            }
            await Press(Key.UpArrow);
            Check(!tutorial.enemy.enabled && !tutorial.enemy.GetComponent<EnemyHealth>().IsDead, "Returning from final combat restores the passive practice enemy");
            tutorial.JumpTo(tutorial.StepCount - 1);
            tutorial.enemy.GetComponent<EnemyHealth>().Kill();
            tutorial.Complete();
            await Press(Key.UpArrow);
            Check(tutorial.StepIndex == tutorial.StepCount - 2 && !tutorial.enemy.GetComponent<EnemyHealth>().IsDead && !tutorial.enemy.enabled,
                  "Returning after the final kill revives the enemy for further practice");
            tutorial.JumpTo(2);
            tutorial.Complete();
            await Press(Key.UpArrow);
            Check(tutorial.StepIndex == 1 && !(bool)Get(tutorial, "completed"), "Up during completion delay cancels auto-advance and resets the previous training");
            tutorial.JumpTo(3);
            await Press(Key.Enter);
            Check(tutorial.Finished && gm.IsOverlayOpen && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == TutorialDirector.SceneName,
                  "Enter ends the entire tutorial without also activating the first completion choice");
            Check(Choices().Select(Label).SequenceEqual(CompletionLabels(true)) && Choices().All(b => b.interactable),
                  "Enter completion stays on the four-choice menu and accepts a fresh input after release");
            Capture("enter-completion");
            Submit(0);
            await Arrive(gm.mainMenuScene);
            gm.StartTutorial();
            await Until(() => TutorialDirector.Active && !gm.IsLoading && TutorialDirector.Instance.StepCount > 0);
            tutorial = TutorialDirector.Instance;
            tutorial.JumpTo(2);
            await Task.Delay(100);
            Capture("navigation-hint");
            gm.Pause();
            await Task.Delay(100);
            var end = Choices().Single(b => Label(b) == "結束新手教學");
            Check(Choices().Length == 5 && Label(Choices()[3]) == "設定", "Pause adds End Tutorial and preserves the settings button position");
            await Press(Key.UpArrow);
            Check(tutorial.StepIndex == 2 && gm.IsPaused, "Menu navigation does not change the underlying training");
            Capture("pause-end-tutorial");
            EventSystem.current.SetSelectedGameObject(end.gameObject);
            ExecuteEvents.Execute(end.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            await Task.Delay(100);
            Check(tutorial.Finished && !gm.IsPaused && gm.IsOverlayOpen && Time.timeScale == 0,
                  "End Tutorial replaces pause with the paused completion screen");
            Check(Choices().Select(Label).SequenceEqual(CompletionLabels(true)), "Early completion exposes the four choices including resume");
            Capture("early-completion");
            Submit(0);
            await Arrive(gm.mainMenuScene);
            Check(Time.timeScale == 1 && !gm.IsOverlayOpen, "Leaving early completion restores normal time and closes the modal");
            return "Navigation and early-completion checks passed";
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null) previousKeyboard.MakeCurrent();
        }
    }

    public static async Task<string> CompletionReturnAndRestart()
    {
        var gm = GameManager.Instance;
        if (!TutorialDirector.Active) gm.StartTutorial();
        await Until(() => TutorialDirector.Active && !gm.IsLoading && TutorialDirector.Instance.StepCount > 0);
        var tutorial = TutorialDirector.Instance;
        var previousKeyboard = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        async Task Press(Key key)
        {
            int frame = Time.frameCount;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await Until(() => Time.frameCount >= frame + 2, 5);
            frame = Time.frameCount;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Until(() => Time.frameCount >= frame + 2, 5);
        }
        try
        {
            tutorial.JumpTo(14); // Spear training: resuming must preserve the equipped weapon as well as counters.
            Set(tutorial, "progress", .42f);
            Set(tutorial, "hits", 2);
            var weapon = PlayerLoadout.Current;
            await Press(Key.Enter);
            Check(tutorial.CanResume && tutorial.StepIndex == 14 && Choices().Select(Label).SequenceEqual(CompletionLabels(true)),
                  "Enter suspends the current training with a Resume choice");
            Capture("completion-resume");
            await Task.Delay(1300);
            Submit(3);
            await Task.Delay(100);
            Check(TutorialDirector.Instance == tutorial && !tutorial.Finished && tutorial.StepIndex == 14 &&
                  (float)Get(tutorial, "progress") == .42f && (int)Get(tutorial, "hits") == 2 && PlayerLoadout.Current == weapon &&
                  !gm.IsOverlayOpen && Time.timeScale == 1,
                  "Resume preserves training index, counters, weapon and normal time without a scene reload");

            tutorial.JumpTo(2);
            tutorial.Complete();
            await Press(Key.Enter);
            await Task.Delay(1300);
            Submit(3);
            Check(tutorial.StepIndex == 2 && (bool)Get(tutorial, "completed") &&
                  Time.unscaledTime - (float)Get(tutorial, "completedAt") < tutorial.completeDelay,
                  "Time spent in the completion menu does not consume the saved auto-advance delay");

            tutorial.JumpTo(tutorial.StepCount - 1);
            await Press(Key.Enter);
            Check(tutorial.CanResume && Label(Choices()[3]) == "回到新手訓練", "Enter during unfinished final combat still offers resume");
            Submit(3);
            await Task.Delay(100);
            Check(tutorial.StepIndex == tutorial.StepCount - 1 && tutorial.enemy.enabled, "Final combat resumes in place");
            tutorial.enemy.GetComponent<EnemyHealth>().Kill();
            await Until(() => tutorial.Finished && gm.IsOverlayOpen, 5);
            Check(!tutorial.CanResume && Choices().Select(Label).SequenceEqual(CompletionLabels(false)), "Natural final victory offers Restart instead of Resume");
            Capture("completion-restart");
            Submit(3);
            await Until(() => TutorialDirector.Active && TutorialDirector.Instance != tutorial && !gm.IsLoading);
            tutorial = TutorialDirector.Instance;
            Check(tutorial.StepIndex == 0 && !tutorial.Finished && SaveSystem.ActiveSlot == -1 && Time.timeScale == 1,
                  "Restart reloads a fresh tutorial at the first training");

            tutorial.JumpTo(tutorial.StepCount - 1);
            await Press(Key.DownArrow);
            Check(tutorial.Finished && !tutorial.CanResume && Label(Choices()[3]) == "再次新手訓練", "Down on the final training counts as normal completion");
            Submit(3);
            await Until(() => TutorialDirector.Active && TutorialDirector.Instance != tutorial && !gm.IsLoading);
            tutorial = TutorialDirector.Instance;
            Check(tutorial.StepIndex == 0, "Restart after skipping the last training also starts at the first training");
            tutorial.JumpTo(tutorial.StepCount - 1);
            tutorial.Complete();
            await Press(Key.Enter);
            Check(!tutorial.CanResume && Label(Choices()[3]) == "再次新手訓練", "Enter during the final completion delay still counts as normal completion");
            Submit(0);
            await Arrive(gm.mainMenuScene);
            return "Resume and restart checks passed";
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null) previousKeyboard.MakeCurrent();
        }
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
