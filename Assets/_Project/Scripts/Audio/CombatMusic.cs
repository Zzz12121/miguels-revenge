using UnityEngine;

/// <summary>
/// 一般戰鬥的音樂（不用在場景裡放東西，自動執行，每一關都有）：
///   - 跟敵人打起來（CombatLog.InFight：打中敵人或被敵人打到）就換成緊湊的戰鬥曲（Music/bgm_battle_clock；
///     道場、霧海孤島、畫中河鎮換成那一關的日式戰鬥曲，WafuBattleMusic），
///     打完（對手都倒下，或 7 秒沒再交手）過 1.5 秒換回這一關的背景音樂
///   - 練習（木人、跟僧侶過招）不換；Boss 戰自己有音樂，已經在播別的戰鬥曲 / Boss 曲時不搶
///   - 強敵的血條亮起來（BossHealth.ShowBar，80 m 內、還沒倒下）或一般敵人追過來（EnemyHealth.ForceShowBar，40 m 內）就算開打：不用等到打中或被打，自己不放音樂的 Boss（畫中河鎮的老者、書法戰…）也有戰鬥曲
/// </summary>
public sealed class CombatMusic : MonoBehaviour
{
    public const string TrackPath = "Music/bgm_battle_clock";
    const float Volume = 0.55f, EndDelay = 1.5f;

    static CombatMusic host;
    bool ours;
    float quietSince = -1f;
    AudioClip track;
    PlayerHealth player;
    float nextBossScan;
    bool bossEngaged;

    /// <summary>附近有亮著血條、還沒倒下的強敵（練習用的不算；萬劍歸宗、片尾、僧侶修行的過場不算）</summary>
    bool BossEngaged(PlayerHealth hp)
    {
        if (Time.unscaledTime < nextBossScan) return bossEngaged;
        nextBossScan = Time.unscaledTime + .5f;
        bossEngaged = false;
        if (hp == null || TutorialDirector.Active || InkboundFinale.InSequence || MonkLessonCutscene.Running) return false;
        Vector3 at = hp.transform.position;
        foreach (var b in FindObjectsByType<BossHealth>(FindObjectsSortMode.None))
        {
            if (b == null || !b.ShowBar || b.IsDead || (b.transform.position - at).sqrMagnitude > 80f * 80f) continue;
            if (b.GetComponent("TrainingDummy") || b.GetComponent("MonkSparring") || b.GetComponent("CalligraphyPracticeTarget")) continue;
            bossEngaged = true;
            break;
        }
        // 一般敵人追過來（EnemyAI 交戰中，頭上的血條亮起來）也算開打
        if (!bossEngaged)
            foreach (var e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
                if (e != null && e.ForceShowBar && !e.IsDead && (e.transform.position - at).sqrMagnitude < 40f * 40f) { bossEngaged = true; break; }
        return bossEngaged;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => host = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (host != null) return;
        var go = new GameObject("CombatMusic");
        DontDestroyOnLoad(go);
        host = go.AddComponent<CombatMusic>();
        go.AddComponent<LowHealthHeartbeat>();
    }

    void Update()
    {
        if (player == null && Time.frameCount % 30 == 0) player = PlayerHealth.Find();
        var hp = player;
        bool fighting = hp != null && !hp.IsDead && (CombatLog.InFight || BossEngaged(hp));
        var current = GameAudio.CurrentMusic;

        if (ours)
        {
            // 別人（Boss）換了音樂：交給他，不再管
            if (current != null && track != null && current != track) { ours = false; return; }
            if (fighting) { quietSince = -1f; return; }
            if (quietSince < 0f) quietSince = Time.unscaledTime;
            if (Time.unscaledTime - quietSince < EndDelay) return;
            ours = false;
            quietSince = -1f;
            BattleMusic.End();
            return;
        }

        // 海邊最後一戰（開場、打完的對話也算）有自己的音樂（WafuBattleMusic）
        if (!fighting || BattleMusic.Playing || FinalGathering.Running) return;
        // 已經在播戰鬥曲 / Boss 曲（名字有 battle、boss、fight）：不搶
        if (current != null)
        {
            string n = current.name.ToLowerInvariant();
            if (n.Contains("battle") || n.Contains("boss") || n.Contains("fight")) return;
        }
        // 每一場開打時重新決定（換了場景，曲子可能不一樣）
        track = WafuBattleMusic.Resolve(GameAudio.Clip(TrackPath));
        if (track == null) return;
        BattleMusic.Begin(track, Volume, 1f, TrackPath);
        ours = true;
        quietSince = -1f;
    }
}

/// <summary>
/// 血量低於一半時聽得到自己的心跳（不用在場景裡放東西）：血越少越大聲、跳得稍微快一點；補血到一半以上或倒下就淡出停掉。
/// 心跳聲用錄音（Resources/Audio/SFX/heartbeat_fast_loop，freesound 254366 by poyekhali，剪成可以無縫循環），
/// 最大聲也比受擊聲小（約小 5 dB），不干擾操作。找不到錄音時退回原本程式合成的「咚、咚」（低於 20% 才跳）。
/// </summary>
public sealed class LowHealthHeartbeat : MonoBehaviour
{
    public const float Threshold = 0.2f;
    /// <summary>錄音版從血量低於這個比例開始</summary>
    public const float LoopThreshold = 0.5f;
    const string LoopClip = "SFX/heartbeat_fast_loop";
    const float LoopMinVolume = 0.15f, LoopMaxVolume = 0.72f;
    static AudioClip beat;
    float nextBeat;
    PlayerHealth player;
    AudioSource loop;
    bool loopChecked;
    float loopLevel;

    void Update()
    {
        if (player == null && Time.frameCount % 30 == 0) player = PlayerHealth.Find(); // 換場景後重新找（不要每幀找）
        var hp = player;
        if (UpdateLoop(hp) || InkboundFinale.InSequence) return;
        if (hp == null || hp.IsDead || hp.maxHealth <= 0f || GameUI.OverlayOpen) return;
        float ratio = hp.Health / hp.maxHealth;
        if (ratio >= Threshold || ratio <= 0f) { nextBeat = 0f; return; }
        if (Time.unscaledTime < nextBeat) return;
        float danger = 1f - ratio / Threshold; // 0 = 剛好 20%、1 = 快沒血了
        beat ??= MakeBeat();
        GameAudio.PlayAt(beat, hp.transform.position, Mathf.Lerp(0.55f, 0.9f, danger), 1f, 0f, 50f);
        nextBeat = Time.unscaledTime + Mathf.Lerp(0.95f, 0.55f, danger);
    }

    /// <summary>錄音版心跳。回傳 true = 有錄音、由這裡處理（就不播合成的）</summary>
    bool UpdateLoop(PlayerHealth hp)
    {
        if (!loopChecked)
        {
            loopChecked = true;
            var clip = GameAudio.Clip(LoopClip);
            if (clip != null)
            {
                loop = gameObject.AddComponent<AudioSource>();
                loop.clip = clip; loop.loop = true; loop.playOnAwake = false;
                loop.spatialBlend = 0f; // 自己的心跳：不分方向
                loop.ignoreListenerPause = false;
            }
        }
        if (loop == null) return false;

        float target = 0f, pitch = 1f;
        if (hp != null && !hp.IsDead && hp.maxHealth > 0f && !GameUI.OverlayOpen && !InkboundFinale.InSequence)
        {
            float ratio = hp.Health / hp.maxHealth;
            if (ratio > 0f && ratio < LoopThreshold)
            {
                float danger = 1f - ratio / LoopThreshold; // 0 = 剛好一半、1 = 快沒血了
                target = Mathf.Lerp(LoopMinVolume, LoopMaxVolume, Mathf.Pow(danger, 1.3f));
                pitch = Mathf.Lerp(1f, 1.12f, danger);
            }
        }
        // 慢慢跟上目標音量（補血 / 被打時不會突然跳），停的時候淡出
        loopLevel = Mathf.MoveTowards(loopLevel, target, Time.unscaledDeltaTime * 0.6f);
        if (loopLevel <= 0.001f) { if (loop.isPlaying) loop.Stop(); return true; }
        if (!loop.isPlaying) loop.Play();
        loop.volume = loopLevel * GameAudio.SfxVolume;
        loop.pitch = Mathf.MoveTowards(loop.pitch, pitch, Time.unscaledDeltaTime * 0.2f);
        return true;
    }

    /// <summary>心跳：「咚」（55 Hz）、0.16 秒後一下比較輕的「咚」（48 Hz），都很快衰減，加一點點悶悶的雜音</summary>
    static AudioClip MakeBeat()
    {
        const int rate = 22050;
        int n = (int)(rate * 0.5f);
        var data = new float[n];
        var rng = new System.Random(3);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, v = 0f;
            foreach (var (t0, f, a) in new[] { (0f, 55f, 1f), (0.16f, 48f, 0.7f) })
            {
                float bt = t - t0;
                if (bt < 0f || bt > 0.25f) continue;
                float env = Mathf.Min(1f, bt / 0.008f) * Mathf.Exp(-bt * 22f);
                float pitch = f * (1f + 0.6f * Mathf.Exp(-bt * 40f)); // 一開始音高高一點，像「咚」
                v += Mathf.Sin(2f * Mathf.PI * pitch * bt) * env * a;
            }
            lp += ((float)(rng.NextDouble() * 2.0 - 1.0) - lp) * 0.05f;
            data[i] = Mathf.Clamp(v * 0.9f + lp * 0.15f * Mathf.Exp(-t * 6f), -1f, 1f);
        }
        var clip = AudioClip.Create("Heartbeat", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
