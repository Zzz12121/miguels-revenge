using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// 霧海孤島（ForestIsland）在「一輪」裡要做的事（BossRematchScene 在載入場景時掛上，不改場景）：
///   - 百足變強（打完幾輪）、倒下時這一輪往下走（BossRematch.CentipedeBeaten）
///   - 一輪打到一半（道士已經逃進畫裡）：吊橋靠島的那一頭有一座檢查點石碑、旁邊停著一艘船
///       · 摸過檢查點之後，在島上倒下重來、或從村長家後院的門過來，都從檢查點開始（不用再過一次吊橋）
///       · 坐船可以先回漁村整頓（在棧橋上岸），之後從後院的門回到檢查點
///   - 百足已經倒了（這一輪該進畫裡）又回到島上：百足不在了，地上直接浮出道士的符印
///   - 地上浮出符印時，米格爾說一句
/// </summary>
public sealed class IslandCycle : MonoBehaviour
{
    const string SpawnMarker = "PlayerSpawn (Bridge)", ArenaMarker = "ArenaCenter (r=24m)";
    const float CheckpointInland = 11f;

    int cycles;
    bool centipedeGone, emblemLine, arrivalPrepared;
    SkeletonCentipedeBossAI centipede;
    Transform arrival, boat;
    Checkpoint checkpoint;

    public void Setup(int cycles)
    {
        this.cycles = cycles;
        foreach (var b in FindObjectsByType<SkeletonCentipedeBossAI>(FindObjectsInactive.Include))
            if (!b.IsClone) { centipede = b; break; }
        if (centipede == null) return;
        if (BossRematch.Step == 2)
        {
            // 這一輪已經打倒了（坐船回村子又回來）：百足不在，等一下直接浮出符印
            centipede.gameObject.SetActive(false);
            centipedeGone = true;
            return;
        }
        BindCentipede();
        PlayerHealth.IncomingDamageScale = BossRematch.DamageScale(cycles);
        if (cycles > 0)
        {
            var hp = centipede.GetComponent<BossHealth>();
            if (hp != null) { hp.maxHealth *= BossRematch.HealthScale(cycles); hp.ResetHealth(); }
            BossRematchScene.Announce("百足駭骨", cycles);
        }
    }

    void OnEnable() => BindCentipede();

    void BindCentipede()
    {
        if (!centipede || centipedeGone) return;
        centipede.OnDefeated -= Defeated;
        centipede.OnDefeated += Defeated;
    }

    void OnDisable()
    {
        if (centipede) centipede.OnDefeated -= Defeated;
    }

    void Defeated() => BossRematch.CentipedeBeaten();

    internal void PrepareArrival(bool hasSavedPosition)
    {
        if (arrivalPrepared || BossRematch.Step < 1) return;
        arrivalPrepared = true;
        Build();
        bool reached = StoryProgress.Has(BossRematch.IslandCheckpointFlag);
        bool fromVillage = BossRematch.PreviousScene == VillageReturn.VillageScene;
        var p = PlayerHealth.Find();
        if (!hasSavedPosition && arrival && p && (fromVillage || reached))
        {
            Residence.MovePlayer(p, arrival);
            SaveSpot.Remember(arrival.position, arrival.eulerAngles.y);
        }
        if (checkpoint && reached) checkpoint.MarkReached();
    }

    IEnumerator Start()
    {
        yield return null;
        yield return null;
        // 從編輯器直接進場時沒有 GameManager 的載入流程。
        while (!arrivalPrepared && GameManager.Instance && GameManager.Instance.IsLoading) yield return null;
        PrepareArrival(false);

        if (centipedeGone)
        {
            while (GameManager.Instance != null && GameManager.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(0.5f);
            ForestInkboundPortal.BeginAfterDefeat(null);
        }
    }

    // ---------------------------------------------------------------- 檢查點、船

    void Build()
    {
        var spawn = GameObject.Find(SpawnMarker);
        var arena = GameObject.Find(ArenaMarker);
        if (spawn == null || arena == null) return;
        Vector3 dir = arena.transform.position - spawn.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1f) return;
        dir.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, dir);

        // 從出生點沿著吊橋往島走，找到第一塊地（地形）= 島的邊緣（橋頭）
        // 地形（IslandTerrain）從 y = -80 開始，吊橋底下就是谷底：只算跟橋面差不多高的地，
        // 不然第一步就會打到橋下的谷底，檢查點、抵達點、船全部被放到 -80，從村子進島會直接摔死
        Vector3 rim = Vector3.zero;
        bool found = false;
        float deck = spawn.transform.position.y;
        for (float s = 20f; s < 160f && !found; s += 1f)
        {
            Vector3 q = spawn.transform.position + dir * s;
            if (Ground(q, out var g) && g.y > deck - 6f) { rim = g; found = true; }
        }
        if (!found) { Debug.LogWarning("[IslandCycle] 找不到吊橋的橋頭，不放檢查點和船"); return; }

        // 檢查點：橋頭往島裡走一段，石碑放在路的右邊，重生的位置在路中間
        if (Ground(rim + dir * CheckpointInland + right * 3.5f, out var stele))
        {
            var go = new GameObject("IslandCheckpoint (BossRematch)");
            go.transform.SetPositionAndRotation(stele, Quaternion.LookRotation(-right));
            checkpoint = go.AddComponent<Checkpoint>();
            checkpoint.buildStoneStele = true;
            checkpoint.snapToGround = true;
            checkpoint.activateRadius = Checkpoint.RestRadius;
            checkpoint.healOnTouch = true;
            checkpoint.triggerOnce = true;
        }
        if (Ground(rim + dir * (CheckpointInland + 1f), out var stand))
        {
            arrival = new GameObject("IslandCheckpoint Arrival").transform;
            arrival.SetPositionAndRotation(stand + Vector3.up * 1.1f, Quaternion.LookRotation(dir));
            if (checkpoint) checkpoint.respawnPoint = arrival;
        }

        // 船：橋頭左邊，停在島的邊緣（船身跟島的邊緣平行）
        var prefab = Resources.Load<GameObject>("Prefabs/pf_build_boat_01");
        if (prefab != null && Ground(rim + dir * 3f - right * 9f, out var shore) && shore.y > rim.y - 6f)
        {
            boat = Instantiate(prefab).transform;
            boat.name = "IslandBoat (坐船回漁村)";
            boat.position = shore;
            boat.rotation = Quaternion.LookRotation(right);
            FitBoat(boat, 6.5f);
        }
    }

    /// <summary>船的大小：最長的一邊縮放到 length 公尺，船身轉成順著 forward，底部貼地</summary>
    static void FitBoat(Transform b, float length)
    {
        var rs = b.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds bounds = rs[0].bounds;
        foreach (var r in rs) bounds.Encapsulate(r.bounds);
        // 模型最長的那一邊如果是左右向，轉 90 度讓它順著 forward
        Vector3 local = Quaternion.Inverse(b.rotation) * bounds.size;
        if (Mathf.Abs(local.x) > Mathf.Abs(local.z)) b.rotation *= Quaternion.Euler(0f, 90f, 0f);
        float longest = Mathf.Max(bounds.size.x, bounds.size.z);
        if (longest > 0.01f) b.localScale *= length / longest;
        bounds = rs[0].bounds;
        foreach (var r in rs) bounds.Encapsulate(r.bounds);
        b.position += Vector3.up * (b.position.y - bounds.min.y - 0.15f);
    }

    static bool Ground(Vector3 at, out Vector3 point)
    {
        var hits = Physics.RaycastAll(at + Vector3.up * 60f, Vector3.down, 160f, ~0, QueryTriggerInteraction.Ignore);
        var t = hits.Where(h => h.collider is TerrainCollider && h.normal.y > 0.75f).OrderBy(h => h.distance).FirstOrDefault();
        point = t.collider != null ? t.point : at;
        return t.collider != null;
    }

    void Update()
    {
        var p = PlayerHealth.Find();
        if (p == null || p.IsDead || Time.timeScale <= 0f) return;

        if (checkpoint != null && checkpoint.Activated && !StoryProgress.Has(BossRematch.IslandCheckpointFlag))
        {
            StoryProgress.Set(BossRematch.IslandCheckpointFlag);
            AutoSave.Request("抵達霧海孤島石碑");
        }

        // 坐船回漁村：打百足的時候不行
        bool fighting = centipede != null && centipede.isActiveAndEnabled && centipede.FightActive;
        if (boat != null && !fighting && !(GameManager.Instance != null && GameManager.Instance.IsLoading))
        {
            float d = Flat(p.transform.position - boat.position);
            if (d < 5.5f)
            {
                InteractPrompt.Offer(this, d, "坐船回漁村整頓");
                if (InteractPrompt.Pressed(this)) SailHome();
            }
        }

        // 地上浮出道士的符印
        var portal = ForestInkboundPortal.Current;
        if (!emblemLine && portal != null && portal.State == ForestInkboundPortal.Stage.Ready && !StoryDialogue.Active && !GameUI.OverlayOpen)
        {
            emblemLine = true;
            StoryDialogue.Play(BossCycleStory.Monologue(BossCycleStory.EmblemSeen, p.transform));
        }
    }

    void SailHome()
    {
        StoryProgress.Set(BossRematch.IslandCheckpointFlag);   // 回來時從檢查點開始
        BossRematch.ArriveAtPier = true;
        GameManager.NextArrivalEvent = "從霧海孤島坐船回到漁村";
        var gm = GameManager.Instance;
        if (gm != null) gm.LoadLevel(VillageReturn.VillageScene);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(VillageReturn.VillageScene);
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    void OnDestroy()
    {
        if (centipede != null) centipede.OnDefeated -= Defeated;
        if (arrival != null) Destroy(arrival.gameObject);
    }
}

/// <summary>
/// 百足倒下之後鑽進地底、散成塵土消失（CentipedeCredits 在開啟符印之前呼叫）：
/// 死亡動畫播完 → 地面震動、碎石聲，身體一邊扭一邊往地底沉，周圍一圈一圈揚起塵土 → 整隻沒入地下、看不見 →
/// 塵土落定，米格爾說一句。之後才浮出道士的符印。
/// </summary>
public static class CentipedeBurrow
{
    static readonly Color Dust = new Color(0.58f, 0.52f, 0.44f);

    public static IEnumerator Run(SkeletonCentipedeBossAI boss)
    {
        if (boss == null) yield break;
        yield return new WaitForSeconds(2.4f);   // 先讓死亡動畫播完
        if (boss == null) yield break;
        var root = boss.transform;
        var renderers = root.GetComponentsInChildren<Renderer>();
        Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(root.position, Vector3.one * 4f);
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        // 碰撞關掉：沉下去的時候不會把玩家頂起來
        foreach (var c in root.GetComponentsInChildren<Collider>()) c.enabled = false;

        float depth = Mathf.Clamp(b.max.y - root.position.y + 2f, 4f, 30f);
        float radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 3f, 14f);
        Vector3 start = root.position;
        Quaternion spin = root.rotation;
        const float Duration = 3.8f;
        GameAudio.Play("SFX/roar_rock_crumble", start, 1f, 0.7f, 0.05f, 0.6f, 90f);
        ThirdPersonCamera.ShakeMain(0.3f, Duration);
        // 百足的特效是骨灰墨風格時，鑽地也用骨灰墨（地上墨環、翻起的骨灰和骨片）
        var sweep = boss.GetComponent<SkeletonCentipedeSweepVfx>();
        var ink = sweep != null && sweep.inkStyle ? SkeletonCentipedeAshInk.For(boss) : null;
        float inkSize = ink != null ? ink.BodyScale : 1f;
        if (ink != null) ink.Slam(start, root.forward, inkSize, radius);
        else CombatVFX.Ring(start + Vector3.up * 0.2f, Dust, radius);
        float nextPuff = 0f, nextRock = 0.9f;
        for (float t = 0f; t < Duration; t += Time.deltaTime)
        {
            if (root == null) yield break;
            float k = t / Duration;
            float ease = k * k * (3f - 2f * k);
            root.position = start + Vector3.down * depth * ease + Random.insideUnitSphere * 0.06f * (1f - k);
            root.rotation = spin * Quaternion.Euler(0f, Mathf.Sin(t * 5f) * 6f * (1f - k), 0f);   // 扭著鑽下去
            if (t >= nextPuff)
            {
                nextPuff = t + 0.1f;
                Vector2 c = Random.insideUnitCircle * radius;
                Vector3 at = new Vector3(start.x + c.x, start.y + 0.3f, start.z + c.y);
                if (ink != null) ink.Erupt(at, radius * .15f, inkSize * .45f);
                else CombatVFX.Puff(at, Vector3.up, Dust);
            }
            if (t >= nextRock)
            {
                nextRock = t + Random.Range(0.6f, 1.1f);
                GameAudio.Play("SFX/rock_hit", start, 0.6f, Random.Range(0.6f, 0.8f), 0.05f, 0.6f, 60f);
            }
            yield return null;
        }
        // 整隻沒入地下：剩下露在外面的（很長的尾巴、特效）都藏起來
        if (root != null)
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
        if (ink != null) ink.Slam(start, Vector3.forward, inkSize * 1.2f, radius * 1.3f);
        else CombatVFX.Ring(start + Vector3.up * 0.2f, Dust, radius * 1.3f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 c = Random.insideUnitCircle * radius;
            if (ink != null) ink.Erupt(new Vector3(start.x + c.x, start.y, start.z + c.y), radius * .12f, inkSize * .4f);
            else CombatVFX.Puff(new Vector3(start.x + c.x, start.y + 0.3f, start.z + c.y), Vector3.up, Dust);
        }
        yield return new WaitForSeconds(1.2f);
        var p = PlayerHealth.Find();
        if (p != null && !p.IsDead) StoryDialogue.Play(BossCycleStory.Monologue(BossCycleStory.CentipedeGone, p.transform));
        while (StoryDialogue.Active) yield return null;
    }
}
