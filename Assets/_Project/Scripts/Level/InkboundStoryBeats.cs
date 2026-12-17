using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 畫中河鎮（InkboundTown_Exploration）的劇情，進場景時自動掛上（不改場景、不改 InkboundTownEncounter 的戰鬥）：
///   1. 落地站穩之後，米格爾說「這是那個……就是那個道士逃離的地方嗎？」
///   2. 走近遊墨行者（道場逃走的那個道士）時，戰鬥先停一下，他講出過去的真相：
///      那晚根本沒有什麼黑衣人，全是他的畫變出來的假象，「遺體」也只是一幅畫——他不過是不想再待在村子罷了；
///      可是畫裡的墨最近不聽使喚，外面似乎有更大的危機。講完接著開打（InkboundTownEncounter.BeginFight）。
/// 兩段都只播一次（StoryProgress 的旗標，跟著存檔）；死掉重來不會再播。
/// 第 2 輪起（BossRematch.Cycles ≥ 1）每次走近他都會講話：這一輪第一次講黑龍往事的下一段（BossCycleStory.Town），
/// 同一輪死掉重來講短的兩句。
/// </summary>
public sealed class InkboundStoryBeats : MonoBehaviour
{
    public const string ArrivalFlag = "inkbound.arrivalLine", ElderFlag = "inkbound.elderStory";
    [Tooltip("離遊墨行者多近就開始對話（比 InkboundTownEncounter.discoveryRadius 遠一點，才會在他出手之前講完）")]
    public float talkExtraDistance = 3f;

    static readonly Color ElderColor = new Color(0.78f, 0.8f, 0.86f);
    static bool hooked;
    InkboundTownEncounter encounter;
    bool talking, toldThisVisit;
    int cycles;
    /// <summary>這一輪的故事聽過了沒（第 1 輪就是原本的 ElderFlag）</summary>
    string StoryFlag => cycles == 0 ? ElderFlag : ElderFlag + "." + cycles;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => hooked = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => Attach(s);
        }
        Attach(SceneManager.GetActiveScene());
    }

    static void Attach(Scene s)
    {
        if (s.name != InkboundTownJourney.Scene || FindAnyObjectByType<InkboundStoryBeats>() != null) return;
        var go = new GameObject("InkboundStoryBeats");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<InkboundStoryBeats>();
    }

    IEnumerator Start()
    {
        encounter = FindAnyObjectByType<InkboundTownEncounter>();
        cycles = BossRematch.Cycles;
        if (!StoryProgress.Has(ArrivalFlag)) yield return Arrival();
    }

    /// <summary>落地站穩（森林的符陣掉下來、或從道場的畫走進來）、載入畫面收起來之後才說</summary>
    IEnumerator Arrival()
    {
        float calm = 0f;
        while (calm < 0.8f)
        {
            yield return null;
            var p = PlayerHealth.Find();
            var motor = p != null ? p.GetComponent<ThirdPersonController>() : null;
            bool ready = motor != null && !p.IsDead && motor.IsGrounded && motor.inputEnabled
                         && ForestInkboundPortal.Current == null && !(GameManager.Instance && GameManager.Instance.IsLoading)
                         && !StoryDialogue.Active && !GameUI.OverlayOpen && !talking;
            calm = ready ? calm + Time.unscaledDeltaTime : 0f;
        }
        if (StoryProgress.Has(ArrivalFlag)) yield break;
        StoryProgress.Set(ArrivalFlag);
        var player = PlayerHealth.Find();
        StoryDialogue.Play(new[] { Me(player, "這是那個……就是那個道士逃離的地方嗎？") });
    }

    void Update()
    {
        if (talking || toldThisVisit || encounter == null || encounter.elder == null || InkboundFinale.InSequence) return;
        if (cycles == 0 && StoryProgress.Has(ElderFlag)) return;
        if (encounter.FightStarted) { StoryProgress.Set(StoryFlag); toldThisVisit = true; return; }   // 先動手打起來了：不打斷
        var player = PlayerHealth.Find();
        if (player == null || player.IsDead || StoryDialogue.Active || GameUI.OverlayOpen) return;
        if (!StoryProgress.Has(ArrivalFlag)) return;                              // 先讓到達的那句講完
        Vector3 d = player.transform.position - encounter.elder.transform.position;
        d.y = 0f;
        if (d.magnitude > encounter.discoveryRadius + talkExtraDistance) return;
        StartCoroutine(ElderStory(player));
    }

    IEnumerator ElderStory(PlayerHealth player)
    {
        talking = true;
        // 對話時戰鬥先停住（不會在講話時出手），講完再接著打
        encounter.enabled = false;
        var elder = encounter.elder.transform;
        Vector3 face = player.transform.position - elder.position;
        face.y = 0f;
        if (face.sqrMagnitude > 0.01f) elder.rotation = Quaternion.LookRotation(face);

        bool done = false;
        toldThisVisit = true;
        if (cycles > 0)
        {
            var says = BossCycleStory.Town(cycles, StoryProgress.Has(StoryFlag));
            StoryDialogue.Play(BossCycleStory.Lines(says, player.transform, elder, BossCycleStory.TownElder), () => done = true);
        }
        else StoryDialogue.Play(new[]
        {
            Him(elder, "……竟然追到畫裡來了。"),
            Me(player, "你就是玄清道人吧？村裡的人說，你跟百足鬥到天亮，遺體被一群黑衣人搶走了。"),
            Him(elder, "黑衣人？呵……哪有什麼黑衣人。"),
            Him(elder, "那晚趁亂衝進村子的黑影，全是我畫出來的。墨一化開，他們就散了，什麼也沒留下。"),
            Him(elder, "被抬走的「遺體」，也不過是一幅畫。"),
            Me(player, "為什麼要這麼做？村子的人到現在都還在祠堂替你上香。"),
            Him(elder, "斬了海龍，他們把我當神；鬥不過百足，我就只是一個沒用的老頭。"),
            Him(elder, "我只是……不想再待在那個村子罷了。"),
            Him(elder, "躲進畫裡，本來以為能清靜。可是這陣子，畫裡的墨越來越不聽使喚。"),
            Him(elder, "河鎮的人一個個變淡，墨從畫外滲進來——外面有比百足更大的東西，正在醒過來。"),
            Me(player, "更大的東西？那是什麼？"),
            Him(elder, "想知道，就先接住我這一筆吧。"),
        }, () => done = true);
        while (!done) yield return null;

        bool first = !StoryProgress.Has(StoryFlag);
        StoryProgress.Set(StoryFlag);
        if (first) AutoSave.Request(cycles == 0 ? "聽遊墨行者說出真相" : "聽遊墨行者說海上黑龍的往事");
        talking = false;
        if (encounter != null)
        {
            encounter.enabled = true;
            if (player != null && !player.IsDead) encounter.BeginFight();
        }
    }

    static StoryDialogue.Line Me(PlayerHealth p, string text) =>
        StoryDialogue.L("米格爾", p != null ? p.transform : null, false, text, PlanetStory.PlayerColor);

    static StoryDialogue.Line Him(Transform elder, string text) =>
        StoryDialogue.L("遊墨行者", elder, true, text, ElderColor);

    void OnDestroy()
    {
        // 對話中途離開場景：戰鬥元件不要留在關閉的狀態
        if (talking && encounter != null) encounter.enabled = true;
    }
}
