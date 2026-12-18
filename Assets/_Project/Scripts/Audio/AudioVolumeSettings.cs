using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 玩家在「設定」裡調的音量：音效、背景音樂、對話，各 0～100%，每次 10%，三個互不影響。
/// 存在 PlayerPrefs（跟存檔欄無關），開遊戲時套到 GameAudio.SfxVolume / MusicVolume 和 DialogueVoice.Volume。
/// 各關卡、Boss 自己設定的音量照舊，這裡是再乘上去的總音量。
/// 用 GameAudio 播的音效本來就會乘 SfxVolume；場景裡自己播的 AudioSource（河水、瀑布、黑貓…）在場景載入時自動納入，
/// 之後才用程式加的要自己呼叫 FollowSfx。
/// </summary>
public static class AudioVolumeSettings
{
    const string SfxKey = "audio.sfx", MusicKey = "audio.music", VoiceKey = "audio.voice";
    const int Steps = 10;

    // 試聽：調音效時揮一刀；調對話時如果沒有人在說話就播這一句
    const string SampleSound = "SFX/Blade/katana_swing_1";
    const string SampleLine = "歡迎光臨！走累了就在紅傘下坐坐吧。";
    static bool sampling;

    static readonly List<(AudioSource source, float volume)> followers = new List<(AudioSource, float)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        sampling = false;
        followers.Clear();
        GameAudio.SfxVolume = Snap(PlayerPrefs.GetFloat(SfxKey, 1f));
        GameAudio.MusicVolume = Snap(PlayerPrefs.GetFloat(MusicKey, 1f));
        DialogueVoice.Volume = Snap(PlayerPrefs.GetFloat(VoiceKey, 1f));
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static string SfxText => Percent(GameAudio.SfxVolume);
    public static string MusicText => Percent(GameAudio.MusicVolume);
    public static string VoiceText => Percent(DialogueVoice.Volume);

    /// <summary>音效加減幾格（一格 10%），播一聲揮刀試聽</summary>
    public static void StepSfx(int steps)
    {
        GameAudio.SfxVolume = Save(SfxKey, GameAudio.SfxVolume, steps);
        for (int i = followers.Count - 1; i >= 0; i--)
        {
            if (followers[i].source == null) followers.RemoveAt(i);
            else followers[i].source.volume = followers[i].volume * GameAudio.SfxVolume;
        }
        GameAudio.Play(SampleSound, Listener, 0.8f, 1f, 0f, 0f);
    }

    /// <summary>背景音樂加減幾格，正在播的音樂立刻跟著變</summary>
    public static void StepMusic(int steps) => GameAudio.MusicVolume = Save(MusicKey, GameAudio.MusicVolume, steps);

    /// <summary>對話加減幾格；正在說的那一句立刻跟著變，沒有人在說話就播一句試聽</summary>
    public static void StepVoice(int steps)
    {
        DialogueVoice.Volume = Save(VoiceKey, DialogueVoice.Volume, steps);
        DialogueVoice.ApplyVolume();
        if (DialogueVoice.Speaking || DialogueVoice.Volume <= 0f) return;
        sampling = DialogueVoice.Speak(SampleLine, Listener);
    }

    /// <summary>離開設定畫面：試聽的那一句不要繼續唸（原本就在說的對話不受影響）</summary>
    public static void StopSample()
    {
        if (sampling) DialogueVoice.Stop();
        sampling = false;
    }

    /// <summary>自己播的環境音：現在的音量當成 100%，之後跟著「音效」音量變（之後不要再自己改 volume）</summary>
    public static void FollowSfx(AudioSource source)
    {
        if (source == null) return;
        foreach (var f in followers) if (f.source == source) return;
        followers.Add((source, source.volume));
        source.volume *= GameAudio.SfxVolume;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        followers.RemoveAll(f => f.source == null);
        foreach (var root in scene.GetRootGameObjects())
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true)) FollowSfx(source);
    }

    static Vector3 Listener => Camera.main != null ? Camera.main.transform.position : Vector3.zero;

    static float Save(string key, float current, int steps)
    {
        float value = Snap(current + steps / (float)Steps);
        PlayerPrefs.SetFloat(key, value);
        PlayerPrefs.Save();
        return value;
    }

    static float Snap(float value) => Mathf.Round(Mathf.Clamp01(value) * Steps) / Steps;
    static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
}
