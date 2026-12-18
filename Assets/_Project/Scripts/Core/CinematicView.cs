using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 正在播動畫（過場、對話、特寫、大招運鏡、倒下的畫面）：弓的準心、箭數這些戰鬥用的 HUD 先藏起來。
/// 過場自己的鏡頭都是優先權 1000 以上的 CinemachineCamera，所以新的過場不用另外登記；不用這種鏡頭的動畫各自列在下面。
/// </summary>
public static class CinematicView
{
    const int CutscenePriority = 1000;
    static int checkedFrame = -1;
    static bool playing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { checkedFrame = -1; playing = false; }

    public static bool Playing
    {
        get
        {
            if (checkedFrame == Time.frameCount) return playing;   // OnGUI 一幀會叫好幾次
            checkedFrame = Time.frameCount;
            return playing = Check();
        }
    }

    static bool Check()
    {
        if (VitalsHud.Hidden || StoryDialogue.Active || InkboundFinale.InSequence || BossFocusCamera.Active || BowVolleyCinematic.Active != null
            || MonkLessonCutscene.Running || VillageOpening.Active || PaintingSlideshow.Active || ScholarTale.Active || DeathScreen.Playing) return true;
        var cam = Camera.main;
        if (cam == null || !cam.TryGetComponent<CinemachineBrain>(out var brain)) return false;
        return brain.ActiveVirtualCamera is CinemachineCamera live && live != null && live.Priority.Value >= CutscenePriority;
    }
}
