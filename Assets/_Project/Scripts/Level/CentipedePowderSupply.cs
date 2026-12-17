using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 跟百足駭骨（百骨駭足）打的地方一定有石粉可以補（自動執行，不用在場景裡放東西）：
///   場景裡只要有活著的百足駭骨，就在牠的戰鬥區裡維持至少 MinStones 顆石頭（PowderStone，撿一顆 = 一份石粉，頭上有黃色菱形提示）。
///   石頭被撿走 → RefillDelay 秒後在戰鬥區另一個位置補一顆；Boss 死了就不再補。
///   戰鬥區中心：場景有「GameplayMarkers/ArenaCenter」標記就用它（霧海孤島），沒有就用 Boss 一開始的位置（修羅場等）。
/// 已經在地上的石頭（例如 ForestRetry 重來時撒在樹林邊緣的）也算在數量裡，只補不夠的。
/// 不改 Boss AI、石粉本身的規則（BatPowder）。
/// </summary>
public class CentipedePowderSupply : MonoBehaviour
{
    /// <summary>戰鬥區裡至少要有幾顆石頭</summary>
    public static int MinStones = 6;
    /// <summary>石頭被撿走後過幾秒補一顆</summary>
    public static float RefillDelay = 8f;
    /// <summary>新石頭放在離戰鬥區中心多遠（戰鬥中走幾步就拿得到）</summary>
    public static Vector2 PlaceRing = new Vector2(9f, 20f);
    /// <summary>離中心多遠以內的石頭算「這個戰鬥區的」</summary>
    public static float CountRadius = 34f;

    static CentipedePowderSupply host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => host = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (host != null) return;
        host = new GameObject("CentipedePowderSupply").AddComponent<CentipedePowderSupply>();
        DontDestroyOnLoad(host.gameObject);
    }

    SkeletonCentipedeBossAI boss;
    BossHealth bossHealth;
    Vector3 center;
    float nextCheck, refillAt = -1f;
    readonly System.Random rnd = new System.Random(System.Environment.TickCount);

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene s, LoadSceneMode mode) { boss = null; bossHealth = null; refillAt = -1f; nextCheck = Time.unscaledTime + 1f; }

    void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 1f;

        if (boss == null && !FindBoss()) return;
        if (bossHealth != null && bossHealth.IsDead) return;

        int have = 0;
        foreach (var st in FindObjectsByType<PowderStone>())
        {
            Vector3 d = st.transform.position - center; d.y = 0f;
            if (d.magnitude <= CountRadius) have++;
        }
        if (have >= MinStones) { refillAt = -1f; return; }

        // 第一次（場景剛載入）直接補滿；之後是被撿走了，等一下再補一顆
        if (refillAt < 0f) refillAt = have == 0 ? Time.time : Time.time + RefillDelay;
        if (Time.time < refillAt) return;
        int want = have == 0 ? MinStones : 1;
        for (int i = 0; i < want; i++) PowderStone.TryPlace(center, PlaceRing.x, PlaceRing.y, rnd);
        refillAt = -1f;
    }

    bool FindBoss()
    {
        foreach (var ai in FindObjectsByType<SkeletonCentipedeBossAI>())
        {
            var h = ai.GetComponent<BossHealth>();
            if (h == null || h.IsDead) continue;
            if (ai.IsClone) continue;   // 分身不算
            boss = ai; bossHealth = h;
            var marker = GameObject.Find("GameplayMarkers/ArenaCenter (r=24m)");
            center = marker != null ? marker.transform.position : ai.transform.position;
            return true;
        }
        return false;
    }
}
