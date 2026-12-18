using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss 血量與畫面下方的 Boss 血條（類似艾爾登法環：名字 + 長條血條 + 受傷時的延遲白條）。
/// 被打時身體會閃白。
/// </summary>
public class BossHealth : MonoBehaviour, IDamageable
{
    public string bossName = "高塔守衛";
    public float maxHealth = 6000f; // 第三關 Boss（原本 600，調成 10 倍）
    [Tooltip("受傷時 Boss 身上播的聲音（Resources/Audio 底下的路徑）。空白 = 不播（人形的 Boss，砍中的聲音由玩家的打擊回饋播）")]
    public string hurtSound = "SFX/rock_hit";
    [Tooltip("被打時身體閃白的時間 (秒)")]
    public float flashTime = 0.08f;
    [Tooltip("不要閃白的物件（例如光束）")]
    public List<Renderer> excludeFromFlash = new List<Renderer>();

    public float Health { get; private set; }
    public bool IsDead { get; private set; }
    /// <summary>要不要顯示畫面下方的血條（戰鬥開始才顯示）</summary>
    public bool ShowBar { get; set; }
    // 戰鬥範圍是整張地圖。退到石碑旁、離開鏡頭或暫時打暈 Boss 都不算脫戰。
    static readonly HashSet<BossHealth> present = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPresent() => present.Clear();

    void OnEnable()
    {
        mpb ??= new MaterialPropertyBlock();
        present.Add(this);
    }

    void OnDisable() => present.Remove(this);

    internal static bool FightingIn(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var boss in present)
        {
            if (!boss || boss.gameObject.scene != scene || boss.IsDead) continue;
            if (boss.ShowBar) return true;
            // 演出可以暫時隱藏血條，仍須尊重實際交戰狀態。
            if (boss.TryGetComponent(out SkeletonCentipedeBossAI centipede) && centipede.FightActive) return true;
            if (boss.TryGetComponent(out DojoMasterBoss master) && master.FightActive) return true;
            if (boss.TryGetComponent(out VillageBlackDragon dragon) && dragon.InAssault) return true;
        }
        return false;
    }
    /// <summary>被打倒時在畫面上顯示「強敵已擊敗」的小標題。有過關大標題（VictoryBanner）時 BossController 會把它關掉，兩個才不會疊在一起</summary>
    public bool ShowDefeatLabel { get; set; } = true;
    /// <summary>無敵（例如進入二階段的怒吼時）</summary>
    public bool Invulnerable { get; set; }
    // Owned by a scripted encounter. Clamp before notifying listeners, including lethal overkill.
    public float SurvivalFloor { get; set; }
    /// <summary>
    /// 完全不能攻擊：不扣血，玩家的追擊招式也不會選牠當目標（例如百足駭骨繞圈時，追著牠跳會跳出地圖）。
    /// 跟 Invulnerable 分開：Invulnerable 由各個 Boss 的階段流程開關，兩邊不會互相蓋掉。
    /// </summary>
    public bool Untouchable { get; set; }
    /// <summary>受到的傷害倍率（1 = 原本）。例：墨中故城對戰老頭時設成 2，玩家的普攻、技能、箭、毒全部 2 倍</summary>
    public float DamageTakenMultiplier { get; set; } = 1f;
    /// <summary>玩家的箭（含爆裂箭、箭毒）額外再乘的倍率（1 = 原本），乘在 DamageTakenMultiplier 之上。例：墨中故城對戰老頭時 1.8</summary>
    public float ArrowDamageMultiplier { get; set; } = 1f;
    /// <summary>射向 target 的箭要乘的倍率：不是 Boss 就是 1</summary>
    public static float ArrowScale(IDamageable target) => target is BossHealth boss && boss != null ? boss.ArrowDamageMultiplier : 1f;
    /// <summary>這個目標現在是不是完全不能攻擊</summary>
    public static bool IsUntouchable(IDamageable target)
    {
        // 故城老者的碰撞器先找到戰鬥元件。牽引與追擊也須遵守同一份劇情保護。
        if (target is CalligraphyBossCombat elder && elder) target = elder.encounterHealth;
        return target is BossHealth boss && boss != null && boss.Untouchable;
    }
    public event System.Action OnDied;
    public event System.Action<float> OnDamaged;

    float trailingHealth;      // 延遲扣掉的白條
    float lastHitTime = float.NegativeInfinity;
    float deathTime;
    Renderer[] renderers;
    MaterialPropertyBlock mpb;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    void Awake()
    {
        Health = trailingHealth = maxHealth;
        mpb = new MaterialPropertyBlock();
        var list = new List<Renderer>(GetComponentsInChildren<Renderer>(true));
        list.RemoveAll(r => excludeFromFlash.Contains(r));
        renderers = list.ToArray();
    }

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if(!CalligraphyWorldIsolation.Allows(transform))return;
        if (IsDead || Invulnerable || Untouchable || amount <= 0f) return;
        if (Health <= SurvivalFloor) return;
        amount *= DamageTakenMultiplier;
        float before = Health;
        Health = Mathf.Max(SurvivalFloor, Health - amount);
        if (SurvivalFloor > 0f) amount = before - Health;
        lastHitTime = Time.time;
        // 受傷音效：低沉的碎石聲（石頭 / 骨頭類的 Boss）；人形的 Boss 把 hurtSound 清空，砍中的聲音交給玩家的打擊回饋
        if (!string.IsNullOrEmpty(hurtSound) && !CalligraphyAttackContext.Current.voiced)
            GameAudio.Play(hurtSound, transform.position + Vector3.up * 2f, 0.7f, Random.Range(0.55f, 0.7f), 0f, 1f, 60f);
        OnDamaged?.Invoke(amount);
        if (Health <= 0f) Die();
    }

    /// <summary>測試用：直接把血量設成某個值（會觸發二階段 / 死亡）</summary>
    public void SetHealth(float value)
    {
        if (IsDead) return;
        float before = Health;
        Health = Mathf.Clamp(value, SurvivalFloor, maxHealth);
        lastHitTime = Time.time;
        if (Health < before) OnDamaged?.Invoke(before - Health);
        if (Health <= 0f) Die();
    }

    void Die()
    {
        if (IsDead) return;
        IsDead = true;
        deathTime = Time.time;
        OnDied?.Invoke();
    }

    public void ExcludeFromFlash(Renderer r)
    {
        if (r == null) return;
        excludeFromFlash.Add(r);
        if (renderers != null) renderers = System.Array.FindAll(renderers, x => x != r);
    }

    public void ResetHealth()
    {
        Health = trailingHealth = maxHealth;
        IsDead = false;
        SetFlash(false);
    }

    void Update()
    {
        // 白條：受傷 0.6 秒後才開始慢慢追上紅條
        if (Time.time - lastHitTime > 0.6f)
            trailingHealth = Mathf.MoveTowards(trailingHealth, Health, maxHealth * 0.5f * Time.deltaTime);
        if (trailingHealth < Health) trailingHealth = Health;

        SetFlash(Time.time - lastHitTime < flashTime);
    }

    bool flashing;
    void SetFlash(bool on)
    {
        if (on == flashing || renderers == null) return;
        flashing = on;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            mpb.Clear();
            if (on)
            {
                mpb.SetColor(BaseColorId, Color.white);
                mpb.SetColor(ColorId, Color.white);
            }
            r.SetPropertyBlock(mpb);
        }
    }

    // ---------- Boss 血條 ----------
    void OnGUI()
    {
        if(InkboundFinale.InSequence)return;
        if(!CalligraphyWorldIsolation.Allows(transform))return;
        if (!ShowBar) return;
        if (IsDead && Time.time - deathTime > 5f) return; // 擊敗 5 秒後收起血條
        float w = Screen.width * 0.55f, h = 14f;
        float x = (Screen.width - w) * 0.5f, y = Screen.height - 70f;

        var nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y - 26f, w, 24f), bossName, nameStyle);

        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(new Rect(x - 2, y - 2, w + 4, h + 4), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.85f, 0.5f, 0.9f);
        GUI.DrawTexture(new Rect(x, y, w * (trailingHealth / maxHealth), h), Texture2D.whiteTexture);
        GUI.color = new Color(0.7f, 0.08f, 0.08f);
        GUI.DrawTexture(new Rect(x, y, w * (Health / maxHealth), h), Texture2D.whiteTexture);

        if (IsDead && ShowDefeatLabel && MenuSkin.Cloth != null)
            GameUI.PaperLine(Screen.height * 0.3f, "強敵已擊敗", new Color(1f, 0.85f, 0.4f), 52);   // 破紙條（跟其他提示同一個風格）
        else if (IsDead && ShowDefeatLabel)
        {
            GUI.color = new Color(1f, 0.85f, 0.4f);
            var style = new GUIStyle(GUI.skin.label) { fontSize = 52, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 80f), "強敵已擊敗", style);
        }
        GUI.color = Color.white;
    }
}
