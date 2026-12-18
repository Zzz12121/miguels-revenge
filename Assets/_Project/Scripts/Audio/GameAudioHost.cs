using System.Collections.Generic;
using UnityEngine;

/// <summary>實際播放音效的物件（自動建立，不用手動放）</summary>
public class GameAudioHost : MonoBehaviour
{
    readonly List<AudioSource> pool = new List<AudioSource>();
    int next;
    AudioSource music;
    float musicTarget, musicFadeSpeed;
    bool stopWhenSilent;
    float appliedVolume = 1f;   // 上一幀的 GameAudio.MusicVolume

    public void Init(int size)
    {
        for (int i = 0; i < size; i++)
        {
            var go = new GameObject("Sfx_" + i);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            pool.Add(s);
        }
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.loop = true;
        music.spatialBlend = 0f;
        music.volume = 0f;
        music.priority = 0;
    }

    /// <summary>找一個空著的 AudioSource；都在用就搶最舊的那個</summary>
    public AudioSource GetSource()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            int k = (next + i) % pool.Count;
            if (pool[k] != null && !pool[k].isPlaying)
            {
                next = (k + 1) % pool.Count;
                return pool[k];
            }
        }
        var s = pool[next];
        next = (next + 1) % pool.Count;
        s.Stop();
        return s;
    }

    /// <summary>現在在播的背景音樂（淡出中也算；沒在播 = null）</summary>
    public AudioClip CurrentMusic => music != null && music.isPlaying && !stopWhenSilent ? music.clip : null;

    public void PlayMusic(AudioClip clip, float volume, float fadeIn)
    {
        if (music.clip != clip || !music.isPlaying)
        {
            music.clip = clip;
            music.volume = 0f;
            music.Play();
        }
        musicTarget = volume;
        musicFadeSpeed = volume / Mathf.Max(fadeIn, 0.01f);
        stopWhenSilent = false;
    }

    public void StopMusic(float fadeOut)
    {
        if (!music.isPlaying) return;
        musicTarget = 0f;
        musicFadeSpeed = Mathf.Max(music.volume, 0.01f) / Mathf.Max(fadeOut, 0.01f);
        stopWhenSilent = true;
    }

    void Update()
    {
        if (music == null || !music.isPlaying) return;
        // 在設定裡調音樂音量：馬上變，不要照這首曲子的淡入速度慢慢變
        if (appliedVolume != GameAudio.MusicVolume)
        {
            music.volume = appliedVolume > 0f ? music.volume * GameAudio.MusicVolume / appliedVolume
                         : stopWhenSilent ? 0f : musicTarget * GameAudio.MusicVolume * InkboundFinale.SceneMusic * PlayerInkArts.Ambience;
            appliedVolume = GameAudio.MusicVolume;
        }
        float target = musicTarget * GameAudio.MusicVolume * InkboundFinale.SceneMusic * PlayerInkArts.Ambience;
        music.volume = Mathf.MoveTowards(music.volume, target, (InkboundFinale.Current && InkboundFinale.Current.Playing ? 2f : musicFadeSpeed) * Time.unscaledDeltaTime);
        if (stopWhenSilent && music.volume <= 0.0001f)
        {
            music.Stop();
            stopWhenSilent = false;
        }
    }
}
