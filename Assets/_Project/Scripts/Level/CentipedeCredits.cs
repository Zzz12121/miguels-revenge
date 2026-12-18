using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 百足入地後保留原符陣。河鎮的死亡事件等待畫散，再於漁村播放原勝利畫面及名單。
/// 跨場景只攜帶一個存檔旗標，重新載入也不需要再次擊殺。
/// 名單捲了 2 秒以後按 Space / Enter / 手把 A 可以直接跳到最後。百足是隊友的 Boss，這裡只訂閱它的事件，不改它。
/// </summary>
public class CentipedeCredits : MonoBehaviour
{
    public const string Scene = "ForestIsland";
    public const string ReturnFlag="ink.farewell.pending";
    public static bool Returning {get;private set;}
    public static bool CreditsVisible {get;private set;}
    public static bool HandlesEndingFor(BossHealth health)
    {
        if(!health)return false;
        if(health.gameObject.scene.name==Scene&&health.TryGetComponent<SkeletonCentipedeBossAI>(out var centipede))return !centipede.IsClone;
        if(health.gameObject.scene.name==InkboundTownJourney.Scene)
        {
            var encounter=FindAnyObjectByType<InkboundTownEncounter>();
            return encounter&&encounter.Health==health;
        }
        return false;
    }

    /// <summary>製作團隊：負責項目 → GitHub repo（Zzz12121/miguels-revenge）的成員帳號</summary>
    const string Lyc = "LinLeo109", Zeki = "Zzz12121", Iscole = "isc777", Kevin = "kevin2-111110";
    static readonly (string role, string[] names)[] Team =
    {
        ("戰鬥操作", new[] { Iscole, Kevin }),
        ("劇情設計", new[] { Lyc, Zeki }),
        ("敵人設計", new[] { Iscole, Zeki }),
        ("玩家設計", new[] { Zeki, Kevin }),
        ("NPC 設計", new[] { Lyc }),
        ("技能與特效", new[] { Iscole, Zeki, Kevin }),
        ("UI / UX", new[] { Lyc }),
    };
    const string Repo = "github.com/Zzz12121/miguels-revenge";

    const float AfterDefeat = 6f;      // 河鎮老者死亡演出結束後再進片尾
    const float ScrollSeconds = 22f;   // 名單從下面捲到停住（加上負責項目後變長，捲慢一點）
    const float HoldSeconds = 5f;      // 完整片尾與通關資訊留足閱讀時間

    static bool hooked;
    /// <summary>河鎮的老者倒下之後、片尾之前要先演的（BossRematch：打完第 3 輪，道士決定帶大家出海）。用一次就清掉</summary>
    public static System.Func<IEnumerator> BeforeTownCredits;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { hooked = Returning = CreditsVisible = false; BeforeTownCredits = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded -= OnLoad;
            SceneManager.sceneLoaded += OnLoad;
        }
        Attach(SceneManager.GetActiveScene());
    }

    static void OnLoad(Scene s, LoadSceneMode mode)
    {
        if (mode==LoadSceneMode.Single) Attach(s);
    }

    static void Attach(Scene s)
    {
        bool village=s.name==VillageReturn.VillageScene && StoryProgress.Has(ReturnFlag);
        if ((!village && s.name != Scene && s.name != InkboundTownJourney.Scene) || FindAnyObjectByType<CentipedeCredits>() != null) return;
        if (s.name==InkboundTownJourney.Scene) BeforeTownCredits=null;
        var go = new GameObject("CentipedeCredits");
        SceneManager.MoveGameObjectToScene(go, s);
        var driver=go.AddComponent<CentipedeCredits>();
        if (village)
        {
            Returning=true;
            if (!BossRematch.WakeAtResidence)
            {
                BossRematch.WakeAtResidence=true;
                BossRematch.WakeCycleCounted=BossRematch.Step==0 && BossRematch.Cycles>0;
            }
            driver.StartReturn();
        }
    }

    SkeletonCentipedeBossAI boss;
    BossHealth townHealth;
    bool lockedInput, ownsReturn;
    PlayerHealth protectedPlayer;
    ThirdPersonCamera orbit;
    bool orbitActive;
    AudioClip previousMusic;
    float paperCover;
    bool started, rolling, leaving;
    bool skipReady;
    float black, scroll, textAlpha, rollStart;
    /// <summary>第一次看片尾：名單捲到一半就燒掉（CreditsBurn.cs）</summary>
    CreditsBurn burn;
    public const string SeenFlag = "ink.farewell.seen";
    ThirdPersonController lockedCtrl;
    GUIStyle titleStyle, headStyle, roleStyle, nameStyle, smallStyle;
    static Texture2D pixel;

    void OnEnable()
    {
        if (!hooked) Bootstrap();
        if (boss)
        {
            boss.OnDefeated -= OnDefeated;
            boss.OnDefeated += OnDefeated;
        }
        if (townHealth)
        {
            townHealth.OnDied -= OnTownDefeated;
            townHealth.OnDied += OnTownDefeated;
        }
    }

    void Update()
    {
        if (!started && gameObject.scene.name == InkboundTownJourney.Scene && townHealth == null)
        {
            var encounter=FindAnyObjectByType<InkboundTownEncounter>();
            if(encounter && encounter.Health)
            {
                townHealth=encounter.Health;townHealth.OnDied+=OnTownDefeated;
                if(townHealth.IsDead)OnTownDefeated();
            }
        }
        if (!started && gameObject.scene.name == Scene && boss == null)
        {
            foreach (var b in FindObjectsByType<SkeletonCentipedeBossAI>(FindObjectsInactive.Exclude))
                if (!b.IsClone) { boss = b; boss.OnDefeated += OnDefeated; break; }
        }
        if (rolling && !leaving && Time.unscaledTime - rollStart > 2f && Time.timeScale > 0f && !GameUI.OverlayOpen)
        {
            var kb = Keyboard.current;
            bool held=(kb!=null&&(kb.spaceKey.isPressed||kb.enterKey.isPressed))||PadInput.Pad?.buttonSouth.isPressed==true;
            // Release the battle's jump/confirm first; carrying a button across the fade
            // must not discard the whole recovered team/thanks sequence.
            if(!held)skipReady=true;
            if (skipReady&&((kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) || PadInput.ConfirmPressed))
                scroll = Mathf.Max(scroll, ScrollSeconds);
        }
    }

    void OnDestroy()
    {
        if (boss != null) boss.OnDefeated -= OnDefeated;
        if(townHealth)townHealth.OnDied-=OnTownDefeated;
        burn?.Release();
        if (ownsReturn)
        {
            if(lockedCtrl){lockedCtrl.UnlockActions();lockedCtrl.inputEnabled=lockedInput;lockedCtrl.SuppressJump(.3f);}
            if(protectedPlayer)protectedPlayer.SetSkillInvulnerability(this,false);
            if(orbit)orbit.enabled=orbitActive;
            VitalsHud.Hidden=false;
            InteractPrompt.Unblock(this);
            Returning=CreditsVisible=false;
        }
    }

    void OnDefeated()
    {
        if (started) return;
        started = true;
        StartCoroutine(BurrowThenPortal());
    }

    /// <summary>百足鑽進地底、散成灰（CentipedeBurrow），之後地上才浮出道士的符印（ForestInkboundPortal）</summary>
    IEnumerator BurrowThenPortal()
    {
        yield return CentipedeBurrow.Run(boss);
        ForestInkboundPortal.BeginAfterDefeat(boss);
    }

    void OnTownDefeated()
    {
        if(started)return;
        started=true;
        StartCoroutine(Depart());
    }

    IEnumerator Depart()
    {
        // The rematch listener on the same death signal may have one last story to tell.
        yield return null;
        var ending=InkboundFinale.Current;
        if(ending && ending.Playing)
        {
            while (ending && !ending.ReadyForVillage) yield return null;
        }
        else yield return new WaitForSeconds(AfterDefeat);
        var before = BeforeTownCredits;
        BeforeTownCredits = null;
        if (before != null) { var e=before(); if(e!=null) yield return e; }
        while(GameUI.OverlayOpen || (GameManager.Instance && GameManager.Instance.IsLoading)) yield return null;
        if (!StoryProgress.Has(ReturnFlag)) StoryProgress.Set(ReturnFlag);
        GameManager.NextArrivalEvent = "擊敗畫中河鎮的老者，回到漁村";
        VillageOpening.Pending=false;
        var gm=GameManager.Instance;
        if (gm)
        {
            gm.HoldSceneActivation=()=>true;
            gm.LoadLevel(VillageReturn.VillageScene);
        }
        else SceneManager.LoadSceneAsync(VillageReturn.VillageScene);
    }

    void StartReturn()
    {
        started=ownsReturn=true;
        paperCover=1;
        VitalsHud.Hidden=true;
        InteractPrompt.Block(this);
        StartCoroutine(Roll());
    }

    IEnumerator Roll()
    {
        yield return null;

        // 玩家停下來、HUD 收起來，畫面暗下來
        var hp = PlayerHealth.Find();
        lockedCtrl = hp != null ? hp.GetComponent<ThirdPersonController>() : null;
        if (lockedCtrl != null)
        {
            lockedInput=lockedCtrl.inputEnabled;
            lockedCtrl.LockActions();
            lockedCtrl.inputEnabled = false;
            lockedCtrl.StopHorizontalMotion();
        }
        protectedPlayer=hp;
        if(hp)hp.SetSkillInvulnerability(this,true);
        while (GameManager.Instance && GameManager.Instance.IsLoading) yield return null;
        if (Camera.main && Camera.main.TryGetComponent(out orbit))
        {
            orbitActive=orbit.enabled;
            orbit.enabled=false;
        }
        previousMusic=GameAudio.CurrentMusic;
        bool firstTime = !StoryProgress.Has(SeenFlag);
        for(float t=0;t<5.25f;t+=Time.deltaTime)
        {
            paperCover=1-Mathf.SmoothStep(0,1,t/1.45f);
            yield return null;
        }
        paperCover=0;
        VictoryCongratulations.Show("遊墨行者",3.5f);
        while(VictoryCongratulations.Showing)yield return null;
        rolling = CreditsVisible = true;
        var music = GameAudio.Clip("Music/bgm_menu");
        if (music != null) GameAudio.PlayMusic(music, 0.4f, 2.5f);
        for (float t = 0f; t < 1.6f; t += Time.deltaTime) { black = t / 1.6f; yield return null; }
        black = 1f;

        // 名單：舊宣紙上由下往上捲
        rollStart = Time.unscaledTime;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { textAlpha = t / 0.8f; yield return null; }
        textAlpha = 1f;
        if (firstTime)
        {
            // 第一次：捲到一半（或按了跳過）名單紙就從右下角燒起來，燒成一片黑，直接回到暫居地
            while (scroll < ScrollSeconds * .5f) { scroll += Time.deltaTime; yield return null; }
            burn = new CreditsBurn();
            GameAudio.StopMusic(3f);
            while (!burn.Done)
            {
                if (scroll < ScrollSeconds) scroll = Mathf.Min(ScrollSeconds, scroll + Time.deltaTime * .5f);
                burn.Tick(Time.deltaTime);
                yield return null;
            }
            textAlpha = 0f;
        }
        else
        {
            while (scroll < ScrollSeconds) { scroll += Time.deltaTime; yield return null; }
            scroll = ScrollSeconds;
            for (float t = 0f; t < HoldSeconds; t += Time.deltaTime) yield return null;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { textAlpha = 1f - t / 1.2f; yield return null; }
            textAlpha = 0f;
        }

        leaving=true;
        StoryProgress.Current.flags?.Remove(ReturnFlag);
        StoryProgress.Set(SeenFlag);
        if (previousMusic) GameAudio.PlayMusic(previousMusic,.45f,1.6f);
        else GameAudio.StopMusic(1.6f);
        if (GameManager.Instance) GameManager.Instance.SaveGame("擊敗畫中河鎮的老者，回到漁村");
        // Restore the residence sequence under cover of the existing paper.
        Returning=CreditsVisible=false;
        yield return null;
        for (float t=0;t<.7f;t+=Time.deltaTime) {black=1-Mathf.SmoothStep(0,1,t/.7f);yield return null;}
        black=0;
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- 畫面

    void OnGUI()
    {
        if (paperCover>0 && !GameUI.OverlayOpen) InkboundFinale.DrawPaper(paperCover);
        if (black <= 0f || GameUI.OverlayOpen) return;
        GUI.depth = -999; // GameManager 換場景的淡出（-1000）蓋在上面
        if (pixel == null) { pixel = new Texture2D(1, 1); pixel.SetPixel(0, 0, Color.white); pixel.Apply(); }
        float w = Screen.width, h = Screen.height;

        // 底：舊宣紙（主畫面那張），沒有的話是黑的
        GUI.color = new Color(0f, 0f, 0f, black);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), pixel);
        var paper = MenuSkin.Paper;
        bool onPaper = paper != null;
        if (onPaper)
        {
            GUI.color = new Color(0.92f, 0.88f, 0.8f, black);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), paper, ScaleMode.ScaleAndCrop);
        }
        if (textAlpha <= 0f) { burn?.Draw(black); GUI.color = Color.white; return; }

        EnsureStyles(h);
        Color ink = onPaper ? new Color(0.17f, 0.11f, 0.065f, textAlpha) : new Color(1f, 0.96f, 0.88f, textAlpha);
        Color red = onPaper ? new Color(0.6f, 0.14f, 0.08f, textAlpha) : new Color(1f, 0.55f, 0.45f, textAlpha);
        Color soft = new Color(ink.r, ink.g, ink.b, 0.65f * textAlpha);

        // 一行一行排：(文字, 樣式, 顏色, 這一行佔多高（畫面高的比例）)
        var lines = new System.Collections.Generic.List<(string text, GUIStyle style, Color color, float height)>
        {
            ("Miguel's Revenge", titleStyle, ink, 0.1f),
            ("神使之復仇", headStyle, red, 0.12f),
            ("製作團隊", headStyle, red, 0.08f),
        };
        foreach (var (role, names) in Team)
        {
            lines.Add((role, roleStyle, red, 0.055f));
            lines.Add((string.Join("　　", names), nameStyle, ink, 0.07f));
        }
        lines.Add(("", nameStyle, ink, 0.06f));
        lines.Add((Repo, smallStyle, soft, 0.12f));
        if(GameManager.Instance)
        {
            int seconds=Mathf.FloorToInt(GameManager.Instance.PlayTime);
            lines.Add(($"通關時間 {seconds/60:00}:{seconds%60:00}　剩餘生命 {GameManager.Instance.Lives}",smallStyle,soft,.08f));
        }
        lines.Add(("感謝遊玩", titleStyle, ink, 0.1f));

        float total = 0f;
        foreach (var l in lines) total += l.height * h;
        // 從畫面下緣外面開始往上捲，捲完時最後一行（感謝遊玩）停在畫面中間
        float lastCenter = total - lines[lines.Count - 1].height * h * 0.5f;
        float startY = h + h * 0.05f, endY = h * 0.5f - lastCenter;
        float u = Mathf.Clamp01(scroll / ScrollSeconds);
        float y = Mathf.Lerp(startY, endY, u);
        foreach (var l in lines)
        {
            float lh = l.height * h;
            if (!string.IsNullOrEmpty(l.text) && y + lh > 0f && y < h)
            {
                l.style.normal.textColor = l.color;
                GUI.color = Color.white;
                GUI.Label(new Rect(0f, y, w, lh), l.text, l.style);
            }
            y += lh;
        }

        if (burn != null) { burn.Draw(black); GUI.color = Color.white; return; }
        if (rolling && !leaving && Time.unscaledTime - rollStart > 2f && scroll < ScrollSeconds)
        {
            const string action = "跳過";
            var style = GameUI.SmallRight;
            float tw = style.CalcSize(new GUIContent(action)).x;
            float x = w - 32f - tw, yy = h - 44f;
            GUI.color = new Color(1f, 1f, 1f, 0.6f * textAlpha);
            GUI.Label(new Rect(x, yy, tw, 24f), action, style);
            GameUI.Key(new Rect(x - 64f, yy, 58f, 24f), "Space", 0.6f * textAlpha);
        }
        GUI.color = Color.white;
    }

    void EnsureStyles(float h)
    {
        if (titleStyle == null)
        {
            GUIStyle Make(FontStyle fs)
            {
                var s = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = fs, richText = false, wordWrap = false };
                if (MenuSkin.Font != null) s.font = MenuSkin.Font;
                return s;
            }
            titleStyle = Make(FontStyle.Bold);
            headStyle = Make(FontStyle.Bold);
            roleStyle = Make(FontStyle.Bold);
            nameStyle = Make(FontStyle.Normal);
            smallStyle = Make(FontStyle.Normal);
        }
        titleStyle.fontSize = Mathf.RoundToInt(h * 0.065f);
        headStyle.fontSize = Mathf.RoundToInt(h * 0.042f);
        roleStyle.fontSize = Mathf.RoundToInt(h * 0.03f);
        nameStyle.fontSize = Mathf.RoundToInt(h * 0.04f);
        smallStyle.fontSize = Mathf.RoundToInt(h * 0.024f);
    }
}
