using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 百足駭骨技能「蝠群襲擊」：吼叫（Roar 動畫）→ 身後地面竄出一大群骷髏蝙蝠，先在頭頂盤旋
/// → 一隻接一隻俯衝撲向玩家，碰到玩家造成傷害後散開。
///
/// 傷害走 PlayerHealth.TakeDamage（有受傷無敵時間，所以一整群撞上去不會瞬間秒殺；翻滾可以全部躲掉）。
/// 玩家撒了石粉（BatPowder.Active）：撞過來的蝙蝠被擾亂、亂飛散開，不造成傷害。
/// 手感調整：
///   - 一波一波衝（每波 batsPerWave 隻，波與波之間隔 waveInterval 秒），玩家看得出節奏、可以一波一波閃
///   - 所有蝙蝠（蝠群襲擊、蝠群護體）共用傷害冷卻 BatHitCooldown：咬到一下之後這段時間其他蝙蝠撞到不扣血
///   - 蝙蝠只扣血、輕推一下：不打出受擊硬直、不播受擊動畫，隨時可以翻滾
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SkeletonCentipedeAnimationDriver))]
public class SkeletonCentipedeBatSwarmSkill : MonoBehaviour
{
    [Header("時間")]
    [Tooltip("Roar 動畫開始到蝙蝠竄出的時間，要和動畫的 OnRoar 事件一致")]
    public float summonDelay = 0.55f;
    [Tooltip("蝙蝠在頭頂盤旋多久才開始俯衝")]
    public float circleTime = 1.2f;
    [Tooltip("同一波裡每隻蝙蝠俯衝的間隔")]
    public float diveInterval = 0.09f;
    [Tooltip("每一波幾隻蝙蝠")]
    [Min(1)] public int batsPerWave = 4;
    [Tooltip("波與波之間隔幾秒（玩家閃避的節奏）")]
    public float waveInterval = 0.7f;

    [Header("蝙蝠")]
    public GameObject batPrefab;
    public int batCount = 24;
    public float batScale = 1.6f;
    public float circleRadius = 7f;
    public float circleHeight = 7f;
    public float diveSpeed = 24f;
    public float damagePerBat = 6f;
    public float hitDistance = 1.3f;

    [Header("特效")]
    public GameObject summonEffectPrefab;
    public float summonEffectScale = 3.5f;
    public GameObject batHitEffectPrefab;
    [Tooltip("開：骨灰墨（地面竄出一柱墨、蝙蝠拖墨跡、咬到時噴墨）；關：原本的 Hovl 特效")]
    public bool inkStyle = true;
    [Tooltip("蝙蝠墨跡大小")]
    public float batInkSize = .55f;
    SkeletonCentipedeAshInk ink;
    SkeletonCentipedeAshInk Ink => inkStyle ? ink ??= SkeletonCentipedeAshInk.For(this) : null;
    public float batHitEffectScale = 1.2f;

    /// <summary>
    /// 所有蝙蝠傷害的倍率（蝠群襲擊、蝠群護體都套用）。0.7 = 比 Prefab 上設定的數值低三成。
    /// 用程式統一調整，不用改 Prefab（PF_SkeletonCentipede_Animated 上 damagePerBat 6、contactDamage 4）。
    /// </summary>
    public static float BatDamageScale = 0.7f;

    /// <summary>所有蝙蝠共用的傷害冷卻（秒）：咬到玩家一下之後，這段時間內其他蝙蝠撞到不扣血（不會被一整群連續咬到定住）</summary>
    public static float BatHitCooldown = 0.7f;
    static float nextBatHitAt = float.NegativeInfinity;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetBatHit() => nextBatHitAt = float.NegativeInfinity;

    /// <summary>蝙蝠咬玩家（蝠群襲擊、蝠群護體共用）：共用冷卻、不打出受擊硬直 / 受擊動畫。回傳有沒有真的扣到血</summary>
    public static bool BiteDamage(PlayerHealth player, float damage, Vector3 push, string reason)
    {
        if (player == null || player.IsDead || Time.time < nextBatHitAt) return false;
        bool hurt = player.TakeDamage(damage, push, false, reason, false, PlayerHitReaction.Auto, false);
        if (hurt) nextBatHitAt = Time.time + BatHitCooldown;
        return hurt;
    }

    public bool IsRunning { get; private set; }
    public event Action Started;
    /// <summary>有蝙蝠打中玩家（參數：打中的位置、這下有沒有真的扣到血）。</summary>
    public event Action<Vector3, bool> BatHit;
    public event Action Finished;

    SkeletonCentipedeAnimationDriver driver;
    readonly List<SkeletonBat> bats = new();
    Transform circleAnchor;

    void Awake()
    {
        driver = GetComponent<SkeletonCentipedeAnimationDriver>();
        circleAnchor = new GameObject("BatSwarmAnchor").transform;
        circleAnchor.SetParent(transform, false);
    }

    void OnDisable()
    {
        StopAllCoroutines();
        foreach (var bat in bats) if (bat != null) bat.Disperse(transform.position);
        bats.Clear();
        IsRunning = false;
    }

    public bool TryStart()
    {
        if (IsRunning || driver.IsDead) return false;
        StartCoroutine(Run());
        return true;
    }

    IEnumerator Run()
    {
        IsRunning = true;
        Started?.Invoke();
        BatPowder.WarnSwarm(summonDelay + circleTime + 3f);   // 畫面提示：可以撒石粉
        driver.PlayRoar();
        yield return new WaitForSeconds(summonDelay);
        if (driver.IsDead) { Finish(); yield break; }

        // 從身後的地面竄出來，往頭頂盤旋
        Vector3 behind = transform.position - transform.forward * circleRadius * 0.6f;
        if (Ink != null) Ink.Erupt(behind, circleRadius * .45f, Ink.BodyScale * .8f);
        else Spawn(summonEffectPrefab, behind, summonEffectScale);
        circleAnchor.position = transform.position;
        for (int i = 0; i < batCount; i++)
        {
            float angle = i * 360f / batCount + UnityEngine.Random.Range(-8f, 8f);
            Vector3 from = behind + UnityEngine.Random.insideUnitSphere * 1.5f;
            from.y = transform.position.y + 0.5f;
            var bat = SkeletonBat.Spawn(batPrefab, from, Quaternion.LookRotation(Vector3.up + transform.forward * 0.3f),
                batScale * UnityEngine.Random.Range(0.8f, 1.2f));
            if (bat == null) break;
            bat.UseInk(Ink, batInkSize);
            bat.StartOrbit(circleAnchor, circleRadius * UnityEngine.Random.Range(0.6f, 1.1f), circleHeight * UnityEngine.Random.Range(0.75f, 1.2f),
                UnityEngine.Random.Range(150f, 220f) * (i % 3 == 0 ? -1f : 1f), angle);
            bats.Add(bat);
            if (i % 4 == 3) yield return null; // 分幾格生，避免一格卡頓
        }

        yield return new WaitForSeconds(circleTime);

        // 一波一波俯衝：每波 batsPerWave 隻，波與波之間停 waveInterval 秒
        var player = PlayerHealth.Find();
        for (int i = 0; i < bats.Count; i++)
        {
            if (i > 0 && i % Mathf.Max(1, batsPerWave) == 0) yield return new WaitForSeconds(waveInterval);
            if (driver.IsDead) break;
            var bat = bats[i];
            if (bat == null) continue;
            if (player == null || player.IsDead)
            {
                bat.Disperse(transform.position);
                continue;
            }
            Vector3 aim = new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.6f, 1.4f), UnityEngine.Random.Range(-0.6f, 0.6f));
            bat.StartDive(player.transform, aim, diveSpeed * UnityEngine.Random.Range(0.9f, 1.15f), hitDistance, b => OnBatReached(b, player));
            yield return new WaitForSeconds(diveInterval);
        }

        // 等最後一批飛完；追不到的（玩家一直跑）時間到就散開
        yield return new WaitForSeconds(2.5f);
        Finish();
    }

    void OnBatReached(SkeletonBat bat, PlayerHealth player)
    {
        if (player == null || player.IsDead) return;
        if (BatPowder.Active) { BatPowder.Confuse(bat, player.transform.position); return; }   // 石粉：找不到玩家
        if (SkeletonCentipedeBossAI.AnyStunned) { BatPowder.Confuse(bat, player.transform.position); return; }   // 百足駭骨被大招打到僵持：蝙蝠也亂了，不攻擊
        Vector3 at = bat.transform.position;
        Vector3 push = player.transform.position - transform.position;
        push.y = 0f;
        bool hurt = BiteDamage(player, damagePerBat * BatDamageScale, push.normalized * 3f + Vector3.up * 1.5f, "被骷髏蝙蝠群吞噬");
        if (!hurt) { BatHit?.Invoke(at, false); return; }   // 共用冷卻中 / 翻滾躲掉：直接穿過去，不噴命中特效
        if (Ink != null) Ink.Slash(at, bat.transform.forward, bat.transform.forward, batInkSize * 1.3f, false);
        else Spawn(batHitEffectPrefab, at, batHitEffectScale);
        BatHit?.Invoke(at, hurt);
    }

    void LateUpdate()
    {
        if (circleAnchor != null) circleAnchor.position = transform.position;
    }

    void Finish()
    {
        foreach (var bat in bats) if (bat != null) bat.Disperse(transform.position);
        bats.Clear();
        IsRunning = false;
        Finished?.Invoke();
    }

    void Spawn(GameObject prefab, Vector3 position, float scale)
    {
        if (prefab == null) return;
        var fx = Instantiate(prefab, position, Quaternion.identity);
        fx.transform.localScale = Vector3.one * scale;
        Destroy(fx, 4f);
    }
}
