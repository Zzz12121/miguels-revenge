using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 以原本的繁中字幕查找日文配音。共有台詞可以指定說話者，避免村民互換聲線。
///
/// 語音檔放在 Resources/Audio/Voice/，對照表是 Resources/Audio/Voice/voice_index.txt，
/// 一行一句：「[說話者|]中文台詞的 key ⇥ 語音檔名 ⇥ 日文台本」。
/// key = 台詞去掉空白、開頭的 @（玩家說的話），數字換成 #（「還差 3 個」和「還差 2 個」用同一段語音）。
/// key 裡的 * 代表「這裡的字會變」（例如兵器名稱、按鍵名稱），比對時 * 可以對到任何字。
/// 對照表裡沒有的台詞就不出聲（例如之後新加、還沒產生語音的台詞）。
/// </summary>
public static class DialogueVoice
{
    /// <summary>語音音量（設定裡的「對話」，跟音效音量互不影響）</summary>
    public static float Volume = 1f;

    static Dictionary<string, string> index;
    static List<KeyValuePair<string[], string>> patterns; // 有 * 的 key：拆成幾段
    static AudioSource current;
    static AudioClip currentClip;
    static AudioSource cue;   // 最近一句過場台詞的聲源

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { index = null; patterns = null; current = null; currentClip = null; cue = null; }

    /// <summary>台詞 → 對照表的 key</summary>
    public static string Key(string line)
    {
        if (string.IsNullOrEmpty(line)) return "";
        var sb = new StringBuilder(line.Length);
        bool lastDigit = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (i == 0 && c == '@') continue;
            if (char.IsWhiteSpace(c)) continue;
            bool digit = c >= '0' && c <= '9';
            if (digit) { if (!lastDigit) sb.Append('#'); }
            else sb.Append(c);
            lastDigit = digit;
        }
        return sb.ToString();
    }

    static void Load()
    {
        if (index != null) return;
        index = new Dictionary<string, string>();
        patterns = new List<KeyValuePair<string[], string>>();
        var text = Resources.Load<TextAsset>("Audio/Voice/voice_index");
        if (text == null) return;
        foreach (var raw in text.text.Split('\n'))
        {
            var row = raw.TrimEnd('\r');
            if (row.Length == 0 || row[0] == '#') continue;
            var cols = row.Split('\t');
            if (cols.Length < 2) continue;
            if (cols[0].IndexOf('*') >= 0) patterns.Add(new KeyValuePair<string[], string>(cols[0].Split('*'), cols[1]));
            else index[cols[0]] = cols[1];
        }
        // 例如「草藥不夠」的特定藥品提示，優先於可代入任意資源及藥品的通用句。
        patterns.Sort((a, b) => LiteralLength(b.Key).CompareTo(LiteralLength(a.Key)));
    }

    static int LiteralLength(string[] parts)
    {
        int n = 0;
        foreach (string part in parts) n += part.Length;
        return n;
    }

    /// <summary>這句台詞有沒有配音</summary>
    public static bool Has(string line) => Find(line) != null;

    /// <summary>找語音檔名：先找完全一樣的，再找有 * 的</summary>
    static string Find(string line, string speaker = null)
    {
        Load();
        string key = Key(line);
        if (key.Length == 0) return null;
        if (!string.IsNullOrEmpty(speaker) && index.TryGetValue(speaker + "|" + key, out var specific)) return specific;
        if (index.TryGetValue(key, out var name)) return name;
        foreach (var p in patterns)
            if (Matches(key, p.Key)) return p.Value;
        return null;
    }

    static bool Matches(string key, string[] parts)
    {
        const System.StringComparison O = System.StringComparison.Ordinal;
        if (!key.StartsWith(parts[0], O) || !key.EndsWith(parts[parts.Length - 1], O)) return false;
        int at = parts[0].Length, end = key.Length - parts[parts.Length - 1].Length;
        if (end < at) return false;
        for (int i = 1; i < parts.Length - 1; i++)
        {
            int k = key.IndexOf(parts[i], at, end - at, O);
            if (k < 0) return false;
            at = k + parts[i].Length;
        }
        return true;
    }

    // 避免讓 GameAudio 的常駐快取保留整趟遊戲播過的每句對白。
    static AudioClip Clip(string line, string speaker = null)
    {
        string name = Find(line, speaker);
        return name == null ? null : Resources.Load<AudioClip>("Audio/Voice/" + name);
    }

    /// <summary>
    /// 播放日文配音（先停掉上一句）。沒有配音回傳 false。
    /// 位置只用來做一點點左右聲道（大部分是 2D），讓對話不會因為鏡頭遠近忽大忽小。
    /// </summary>
    public static bool Speak(string line, Vector3 at, string speaker = null)
    {
        Stop();
        if (Volume <= 0f) return false;
        var clip = Clip(line, speaker);
        if (!clip) return false;
        current = GameAudio.PlayAt(clip, at, Volume, 1f, 0.15f, 60f);
        currentClip = clip;
        if (current != null) current.volume = Volume;   // PlayAt 會乘上音效音量，對話不要
        return current != null;
    }

    /// <summary>固定運鏡用獨立聲源，隨過場物件清理，避免大量戰鬥音效搶掉台詞。</summary>
    public static void PlayCue(GameObject owner, ref AudioSource source, string line)
    {
        if (source) source.Stop();
        var clip = Clip(line);
        if (!clip) return;
        if (!source)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 24;
        }
        source.clip = clip;
        source.volume = Volume;
        source.Play();
        cue = source;
    }

    /// <summary>停掉正在唸的配音（對話結束、跳到下一句時）</summary>
    public static void Stop()
    {
        if (current != null && current.clip == currentClip)
        {
            current.Stop();
            current.clip = null;
        }
        current = null;
        currentClip = null;
    }

    /// <summary>設定裡改了語音音量：正在唸的這一句也跟著變</summary>
    public static void ApplyVolume()
    {
        if (Speaking) current.volume = Volume;
        if (cue) cue.volume = Volume;
    }

    /// <summary>還在唸</summary>
    public static bool Speaking => current != null && current.clip == currentClip && current.isPlaying;
}
