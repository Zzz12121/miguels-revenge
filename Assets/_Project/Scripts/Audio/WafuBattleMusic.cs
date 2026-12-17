using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 日式戰鬥曲（預告片那幾首的循環版：都節五聲音階的篠笛 / 尺八 + 古箏 + 太鼓，Art/Audio/make_wafu_battle_music.py 產生）。
/// 不用在場景裡放東西，遊戲開始自動建立：
///   - 道場（玄清道人）、霧海孤島（百足駭骨）、畫中河鎮（遊墨行者）：那一關的 Boss 曲、一般戰鬥曲都換成那一關的日式戰鬥曲
///     （GameAudio.BattleMusicOverride；一關比一關快、調一關比一關高：150 → 156 → 162 bpm）
///   - 漁村海邊的最後一戰（FinalGathering.Fighting）：開打就播龍戰的曲子，一直播到龍倒下 / 屍潮退走（中間沒交手也不停），
///     結束後過一下才換回漁村的音樂；玩家倒下也一樣停
///   - 其他關卡、漁村平常的戰鬥、自己指定曲子的 Boss（沙蟲、時鐘怪）照舊
/// </summary>
public sealed class WafuBattleMusic : MonoBehaviour
{
    public const string Dojo = "Music/wafu_battle_dojo";
    public const string Island = "Music/wafu_battle_island";
    public const string Ink = "Music/wafu_battle_ink";
    public const string Dragon = "Music/wafu_battle_dragon";

    const float DragonVolume = 0.6f, DragonFadeIn = 1.2f, DragonEndDelay = 2.5f;

    static WafuBattleMusic host;
    bool dragonOn;
    float stopAt = -1f;
    AudioClip dragonClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { host = null; GameAudio.BattleMusicOverride = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        GameAudio.BattleMusicOverride = Resolve;
        if (host != null) return;
        var go = new GameObject("WafuBattleMusic");
        DontDestroyOnLoad(go);
        host = go.AddComponent<WafuBattleMusic>();
    }

    /// <summary>這個場景的日式戰鬥曲（Resources/Audio 底下的路徑）；沒有 = null</summary>
    public static string TrackFor(string scene) => scene switch
    {
        "DojoArena_ArchitecturePreview" => Dojo,
        "ForestIsland" => Island,
        "InkboundTown_Exploration" => Ink,
        _ => null,
    };

    /// <summary>預設的 Boss 曲 / 戰鬥曲換成這一關的日式戰鬥曲；別的曲子（某個 Boss 自己指定的）不換</summary>
    public static AudioClip Resolve(AudioClip requested)
    {
        if (requested == null) return null;
        if (requested.name != "boss_fight_music" && requested.name != "bgm_battle_clock") return requested;
        string path = FinalGathering.Fighting ? Dragon : TrackFor(SceneManager.GetActiveScene().name);
        var clip = path != null ? GameAudio.Clip(path) : null;
        return clip != null ? clip : requested;
    }

    void Update()
    {
        if (FinalGathering.Fighting)
        {
            stopAt = -1f;
            if (dragonOn) return;
            if (dragonClip == null) dragonClip = GameAudio.Clip(Dragon);
            if (dragonClip == null) return;
            BattleMusic.Begin(dragonClip, DragonVolume, DragonFadeIn, Dragon);
            dragonOn = true;
            return;
        }
        if (!dragonOn) return;
        // 打完（龍倒下、屍潮退走、玩家倒下）：過一下才換回漁村的音樂，不要在最後一刀的那一下就切掉
        if (stopAt < 0f) stopAt = Time.unscaledTime + DragonEndDelay;
        if (Time.unscaledTime < stopAt) return;
        dragonOn = false;
        stopAt = -1f;
        if (GameAudio.CurrentMusic == dragonClip) BattleMusic.End();
    }
}
