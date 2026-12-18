using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 關卡模式（主畫面的「選關」）：打完選的那一關就回到主畫面，不接著走主線的下一關（自動執行，不用改場景）。
///   - 道場：玄清道人逃進畫裡
///   - 霧海孤島：百足駭骨鑽進地底、散成灰
///   - 墨中故城：遊墨行者倒下、畫散開（CentipedeCredits 直接叫 Finish，不播片尾、不回漁村）
///   - 黑龍終戰：海邊打倒黑龍（FinalGathering.Won）、勝利的對話說完
/// 選單開著、對話中、載入中會先等；主線和快速遊戲不受影響。
/// </summary>
public sealed class StageClear : MonoBehaviour
{
    /// <summary>先讓關卡自己的收尾（倒下、討伐黑龍的標題）播完，再顯示「過關」</summary>
    const float SettleSeconds = 2.5f;
    const float BannerSeconds = 3.2f;
    static StageClear current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => current = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !SaveSystem.IsStageMode || GameManager.Instance == null || GameManager.Instance.SelectedStage != s.name) return;
        var go = new GameObject("StageClear");
        SceneManager.MoveGameObjectToScene(go, s);
        current = go.AddComponent<StageClear>();
    }

    DojoElderEscape escape;
    bool cleared;

    void Start() => escape = FindAnyObjectByType<DojoElderEscape>(FindObjectsInactive.Include);

    void Update()
    {
        if (!cleared && Beaten()) Clear(BannerSeconds);
    }

    bool Beaten() => gameObject.scene.name switch
    {
        DojoGateArrival.DojoScene => escape != null && escape.Completed,
        // 符印的物件在百足沉進地底之後才生出來
        BossRematch.IslandScene => ForestInkboundPortal.Current != null,
        VillageReturn.VillageScene => FinalGathering.Won && !FinalGathering.Running,
        _ => false
    };

    /// <summary>過場自己收尾的關卡（墨中故城）：畫面已經蓋住了，直接回主畫面。回傳 false = 不是關卡模式</summary>
    public static bool Finish()
    {
        if (!SaveSystem.IsStageMode || current == null) return false;
        current.Clear(0f);
        return true;
    }

    void Clear(float bannerSeconds)
    {
        if (cleared) return;
        cleared = true;
        StartCoroutine(Leave(bannerSeconds));
    }

    IEnumerator Leave(float bannerSeconds)
    {
        // 已經打贏了：離開之前不會再倒下
        var player = PlayerHealth.Find();
        if (player != null) player.SetSkillInvulnerability(this, true);
        if (bannerSeconds > 0f)
        {
            yield return new WaitForSeconds(SettleSeconds);
            while (StoryDialogue.Active) yield return null;
            VictoryBanner.Show("過關", "回到主畫面", new Color(1f, 0.85f, 0.45f));
            yield return new WaitForSeconds(bannerSeconds);
        }
        var gm = GameManager.Instance;
        while (gm != null && (gm.IsLoading || gm.IsOverlayOpen || GameUI.OverlayOpen)) yield return null;
        if (gm != null && SaveSystem.IsStageMode) gm.GoToMainMenu();
    }
}
