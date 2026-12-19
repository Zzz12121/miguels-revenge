using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// 最後一戰（FinalGathering）從海裡爬上岸的殭屍漁夫：
///   - 從淺水裡慢慢冒出來（一邊吼一邊站起來，水花），接著朝玩家走過來，近了改用跑的
///   - 走到面前揮手上的魚叉（兩種揮法輪流），揮到一半那一下打中面前的玩家；被打中會頓一下（打斷出招）
///   - 被打倒：往後倒、躺一會兒，再沉進沙裡消失
///   - 追最近的人：玩家，或在地上跟殭屍纏鬥的村民（Decoys，FinalGathering 設定）；打村民只是做做樣子（村民不會倒）
/// 動畫用 Playable 直接播素材包的人形動畫（不用 Animator Controller），交叉淡入淡出；
/// 素材包的材質是內建管線的 Specular / 自訂 shader（URP 會變粉紅），所以換成 URP Lit、貼圖照名字對上。
///
/// 模型是 Asset Store 的付費素材（Knife - Zombie Fisherman），repo 是公開的所以不放進 git：
/// 放在 Resources/Creatures/ZombieFisherman（.gitignore 有寫）。沒有匯入就生不出來（Available = false）。
/// </summary>
public sealed class ZombieFisherman : MonoBehaviour, IDamageable, ISwordArtTarget
{
    const string Root = "Creatures/ZombieFisherman/";
    const string PrefabPath = Root + "Prefabs/ZombieFisherman TwoHanded";
    const string AnimPrefix = Root + "Animations/TwoHanded/ZombieFisherman_TwoHanded_";

    public static bool Available => Resources.Load<GameObject>(PrefabPath) != null;
    public static readonly List<ZombieFisherman> All = new List<ZombieFisherman>();
    /// <summary>也會被殭屍追的村民（在地上纏鬥的人）：打他們不扣血，只是演出</summary>
    public static readonly List<Transform> Decoys = new List<Transform>();
    public static int AliveCount { get { int n = 0; foreach (var z in All) if (z != null && !z.IsDead) n++; return n; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); Decoys.Clear(); clips = null; materials = null; }

    public float maxHealth = 55f;
    public float height = 1.85f;
    public float walkSpeed = 1.3f, runSpeed = 3.1f, runWithin = 11f;
    public float attackRange = 1.9f, damage = 12f, attackCooldown = 1.1f;
    public float riseTime = 1.8f;

    public float Health { get; private set; }
    public bool IsDead { get; private set; }
    /// <summary>可以被瞄準（已經冒出水面、還沒倒下）</summary>
    public bool Targetable => state != State.Rise && !IsDead;

    enum State { Rise, Chase, Attack, Hurt, Idle, Dead }
    enum Clip { Idle, Walk, Run, Attack1, Attack2, Damage, Death, Scream, Count }
    static readonly string[] ClipNames = { "Idle", "Walk", "Run", "Attack_1", "Attack_2", "Damage", "Death", "Scream" };
    static readonly bool[] Loops = { true, true, true, false, false, false, false, false };
    static AnimationClip[] clips;
    static Material[] materials;   // 0 = 皮膚、1 = 衣服、2 = 武器

    State state = State.Rise;
    float stateTime, cooldown, lastHitAt = -10f, hitFlash, verticalVel, sinkFrom, stunFor;
    bool struck;
    int attackClip;
    Vector3 riseTo, knock;
    CharacterController body;
    PlayerHealth player;
    Transform target;
    float retargetAt;
    Transform model;

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] players;
    readonly float[] weights = new float[(int)Clip.Count];
    Clip current = Clip.Idle;
    float fade = 0.15f;

    /// <summary>在 point（淺水底下）生一隻，面向 face；healthScale = 生命倍率</summary>
    public static ZombieFisherman Spawn(Vector3 point, Vector3 face, float healthScale = 1f)
    {
        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null) return null;
        LoadShared();
        var go = new GameObject("ZombieFisherman");
        face.y = 0f;
        go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward));
        var z = go.AddComponent<ZombieFisherman>();
        z.maxHealth *= healthScale;
        z.Build(prefab, point);
        return z;
    }

    bool meal;

    /// <summary>黑龍變大之前吃的殭屍：只是演出（打不到、不打人、不算在場上的數量），時間由 MealTick 推（畫面暫停中也會動）</summary>
    public static ZombieFisherman SpawnMeal(Vector3 point, Vector3 face)
    {
        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null) return null;
        LoadShared();
        var go = new GameObject("ZombieFisherman（黑龍的點心）");
        face.y = 0f;
        go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward));
        var z = go.AddComponent<ZombieFisherman>();
        z.meal = true;
        z.Build(prefab, point);
        z.IsDead = true;   // 誰都不會拿牠當目標
        All.Remove(z);
        z.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        return z;
    }

    /// <summary>從沙裡冒出來（rise 0~1）、吼，接著站著；held = 被咬在嘴裡掙扎，位置由黑龍擺</summary>
    public void MealTick(float dt, float rise, bool held)
    {
        if (held) Play(Clip.Damage, 0.06f, false);
        else
        {
            if (rise >= 1f && ClipTime(Clip.Scream) > ClipLength(Clip.Scream) * 0.9f) Play(Clip.Idle, 0.25f, false);
            transform.position = Vector3.Lerp(riseTo - Vector3.up * (height + 0.2f), riseTo, 1f - (1f - rise) * (1f - rise));
            if (rise < 1f && Random.value < dt * 10f) CombatVFX.Puff(riseTo + Random.insideUnitSphere * 0.5f, Vector3.up, new Color(0.72f, 0.66f, 0.55f));
        }
        if (dt <= 0f) return;
        Animate(dt);
        graph.Evaluate(dt);
    }

    static void LoadShared()
    {
        if (clips == null)
        {
            clips = new AnimationClip[(int)Clip.Count];
            for (int i = 0; i < clips.Length; i++)
                foreach (var c in Resources.LoadAll<AnimationClip>(AnimPrefix + ClipNames[i]))
                    if (c != null && !c.name.StartsWith("__preview__")) { clips[i] = c; break; }
        }
        if (materials == null)
        {
            materials = new[]
            {
                // 素材包的衣服貼圖很暗（原本的 shader 靠高光、邊緣光撐亮度），換成 URP Lit 要把底色調亮
                Lit("ZombieFisherman_Skin_Albedo", "ZombieFisherman_Skin_Normal", false, new Color(1.25f, 1.4f, 1.32f)),
                Lit("ZombieFisherman_Clothes_Albedo", "ZombieFisherman_Clothes_Normal", true, new Color(2.6f, 2.8f, 2.75f)),
                Lit("Weapon_Albedo", "Weapon_Normal", false, Color.white),
            };
        }
    }

    /// <summary>URP Lit：底色貼圖 + 法線貼圖；衣服是破布（雙面、透明的地方挖掉）。顏色稍微泛青，像泡過海水</summary>
    static Material Lit(string albedo, string normal, bool cloth, Color tint)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { name = "ZombieFisherman_" + albedo };
        var a = Resources.Load<Texture2D>(Root + "Textures/" + albedo);
        var n = Resources.Load<Texture2D>(Root + "Textures/" + normal);
        if (a != null) { m.SetTexture("_BaseMap", a); m.mainTexture = a; }
        m.SetColor("_BaseColor", tint);
        m.color = tint;
        if (n != null)
        {
            m.SetTexture("_BumpMap", n);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Smoothness", 0.45f);   // 剛從海裡爬上來，濕濕亮亮的
        m.SetFloat("_Metallic", 0f);
        if (cloth)
        {
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.4f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2450;
        }
        return m;
    }

    void Build(GameObject prefab, Vector3 point)
    {
        Health = maxHealth;
        player = PlayerHealth.Find();
        model = Instantiate(prefab, transform).transform;
        model.name = "Model";
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;

        // 換材質（照原本材質的名字）、量身高縮放
        var rends = model.GetComponentsInChildren<Renderer>(true);
        Bounds b = default;
        bool any = false;
        foreach (var r in rends)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string nm = mats[i] != null ? mats[i].name : r.name;
                mats[i] = nm.Contains("Clothes") ? materials[1] : nm.Contains("Weapon") || r.name.Contains("Spear") ? materials[2] : materials[0];
            }
            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = false;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any && b.size.y > 0.1f)
        {
            float k = height / b.size.y;
            model.localScale = Vector3.one * k;
            model.localPosition = new Vector3(0f, -(b.min.y - point.y) * k, 0f);
        }

        body = gameObject.AddComponent<CharacterController>();
        body.height = height * 0.95f;
        body.radius = 0.36f;
        body.center = new Vector3(0f, body.height * 0.5f + 0.02f, 0f);
        body.slopeLimit = 50f;
        body.stepOffset = 0.4f;
        body.enabled = false;   // 冒出來的時候不撞東西

        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("ZombieFisherman");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, (int)Clip.Count);
        players = new AnimationClipPlayable[(int)Clip.Count];
        for (int i = 0; i < (int)Clip.Count; i++)
        {
            if (clips[i] == null) continue;
            players[i] = AnimationClipPlayable.Create(graph, clips[i]);
            graph.Connect(players[i], 0, mixer, i);
        }
        var output = AnimationPlayableOutput.Create(graph, "Zombie", animator);
        output.SetSourcePlayable(mixer);
        graph.Play();

        // 從水底冒出來：先藏在地面下
        riseTo = point;
        transform.position = point - Vector3.up * (height + 0.2f);
        Play(Clip.Scream, 0f, true);
        All.Add(this);
        GameAudio.Play("SFX/Ink/ink_splash_s", point, 0.8f, Random.Range(0.6f, 0.75f), 0.05f, 0.8f, 60f);
    }

    // ---------------------------------------------------------------- 動畫

    void Play(Clip c, float fadeTime, bool restart)
    {
        int i = (int)c;
        if (players == null || !players[i].IsValid()) return;
        if (restart || current != c) players[i].SetTime(0f);
        current = c;
        fade = fadeTime;
        if (fadeTime <= 0f)
            for (int k = 0; k < weights.Length; k++) weights[k] = k == i ? 1f : 0f;
    }

    float ClipLength(Clip c) => clips != null && clips[(int)c] != null ? clips[(int)c].length : 1f;
    float ClipTime(Clip c) => players != null && players[(int)c].IsValid() ? (float)players[(int)c].GetTime() : 0f;

    void Animate(float dt)
    {
        if (!mixer.IsValid()) return;
        int cur = (int)current;
        float step = fade > 0f ? dt / fade : 1f;
        float sum = 0f;
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = Mathf.MoveTowards(weights[i], i == cur ? 1f : 0f, step);
            sum += weights[i];
        }
        for (int i = 0; i < weights.Length; i++)
        {
            mixer.SetInputWeight(i, sum > 0f ? weights[i] / sum : 0f);
            // 素材包的走路、跑步沒有勾循環：自己繞回開頭
            if (Loops[i] && players[i].IsValid() && clips[i] != null)
            {
                double t = players[i].GetTime();
                if (t > clips[i].length) players[i].SetTime(t % clips[i].length);
            }
        }
    }

    // ---------------------------------------------------------------- 行為

    void Update()
    {
        if (meal) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        stateTime += dt;
        cooldown -= dt;
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 3f);
        if (player == null) player = PlayerHealth.Find();
        // 每隔一陣子挑最近的對手：玩家或纏鬥中的村民
        if (Time.time >= retargetAt || target == null)
        {
            retargetAt = Time.time + 0.8f;
            target = player != null && !player.IsDead ? player.transform : null;
            float best = target != null ? (target.position - transform.position).sqrMagnitude : float.MaxValue;
            foreach (var d in Decoys)
            {
                if (d == null) continue;
                float dd = (d.position - transform.position).sqrMagnitude;
                if (dd < best * 0.8f) { best = dd; target = d; }
            }
        }
        bool onPlayer = player != null && target == player.transform;
        Vector3 to = target != null ? target.position - transform.position : Vector3.forward;
        to.y = 0f;
        float dist = to.magnitude;
        bool playerOk = target != null && (!onPlayer || !player.IsDead);

        switch (state)
        {
            case State.Rise:
            {
                float k = Mathf.Clamp01(stateTime / riseTime);
                transform.position = Vector3.Lerp(riseTo - Vector3.up * (height + 0.2f), riseTo, 1f - (1f - k) * (1f - k));
                if (Random.value < dt * 8f) CombatVFX.Puff(riseTo + Random.insideUnitSphere * 0.5f, Vector3.up, new Color(0.7f, 0.8f, 0.85f));
                if (k >= 1f)
                {
                    body.enabled = true;
                    SetState(State.Chase);
                }
                break;
            }
            case State.Chase:
                if (!playerOk) { SetState(State.Idle); break; }
                Face(to, 200f, dt);
                if (dist <= attackRange && cooldown <= 0f)
                {
                    StartAttack();
                    break;
                }
                bool run = dist < runWithin;
                Play(dist <= attackRange ? Clip.Idle : run ? Clip.Run : Clip.Walk, 0.2f, false);
                if (dist > attackRange * 0.85f) Move(transform.forward * (run ? runSpeed : walkSpeed), dt);
                else Move(Vector3.zero, dt);
                break;
            case State.Attack:
            {
                float len = ClipLength(attackClip == 0 ? Clip.Attack1 : Clip.Attack2);
                if (stateTime < len * 0.35f) Face(to, 240f, dt);
                Move(Vector3.zero, dt);
                // 揮到一半那一下：面前的玩家被打中
                if (!struck && stateTime >= len * 0.42f)
                {
                    struck = true;
                    GameAudio.Play("SFX/Gen/swing_whoosh_" + Random.Range(1, 4), transform.position, 0.6f, 0.8f, 0.08f, 0.8f, 30f);
                    if (playerOk && onPlayer && dist <= attackRange + 0.6f && Vector3.Angle(transform.forward, to) < 75f)
                        player.TakeDamage(damage, transform.forward * 5f + Vector3.up * 1.5f, false, "被殭屍漁夫打倒了");
                }
                if (stateTime >= len * 0.92f)
                {
                    cooldown = attackCooldown * Random.Range(0.8f, 1.3f);
                    SetState(playerOk ? State.Chase : State.Idle);
                }
                break;
            }
            case State.Hurt:
                if (swordRecoil.Active && dt > 0f)
                {
                    Vector3 travel = swordRecoil.Advance(dt);
                    Move(travel / dt, dt);
                }
                else Move(knock, dt);
                knock = Vector3.MoveTowards(knock, Vector3.zero, dt * 14f);
                if (swordRecoil.Active) break;
                if (stateTime >= (stunFor > 0f ? stunFor : Mathf.Min(0.55f, ClipLength(Clip.Damage) * 0.6f)))
                {
                    stunFor = 0f;
                    SetState(playerOk ? State.Chase : State.Idle);
                }
                break;
            case State.Idle:
                Play(Clip.Idle, 0.3f, false);
                Move(Vector3.zero, dt);
                if (playerOk) SetState(State.Chase);
                break;
            case State.Dead:
            {
                if (swordRecoil.Active)
                {
                    transform.position += swordRecoil.AdvanceWithLift(dt);
                    if (!swordRecoil.Active) transform.position = CalligraphyGeometry.Ground(transform.position, transform);
                }
                float lie = ClipLength(Clip.Death) + 1.2f;
                if (stateTime > lie)
                {
                    // 沉進沙裡
                    float k = (stateTime - lie) / 2f;
                    transform.position = new Vector3(transform.position.x, sinkFrom - k * (height * 0.9f), transform.position.z);
                    if (k >= 1f) Destroy(gameObject);
                }
                else sinkFrom = transform.position.y;
                break;
            }
        }
        Animate(dt);
    }

    void SetState(State s)
    {
        state = s;
        stateTime = 0f;
        struck = false;
    }

    void StartAttack()
    {
        attackClip = Random.value < 0.5f ? 0 : 1;
        Play(attackClip == 0 ? Clip.Attack1 : Clip.Attack2, 0.12f, true);
        SetState(State.Attack);
    }

    void Face(Vector3 dir, float degPerSec, float dt)
    {
        if (dir.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * dt);
    }

    void Move(Vector3 horizontal, float dt)
    {
        if (body == null || !body.enabled) return;
        // 跟其他殭屍分開一點，不要疊在一起
        foreach (var o in All)
        {
            if (o == null || o == this || o.IsDead) continue;
            Vector3 d = transform.position - o.transform.position;
            d.y = 0f;
            float m = d.magnitude;
            if (m < 1.1f && m > 0.001f) horizontal += d / m * (1.1f - m) * 3f;
        }
        verticalVel = body.isGrounded && verticalVel <= 0f ? -2f : verticalVel - 20f * dt;
        body.Move((horizontal + Vector3.up * verticalVel) * dt);
    }

    // ---------------------------------------------------------------- 被打

    SwordArtRecoil swordRecoil;
    void ISwordArtTarget.ReceiveSwordArt(Vector3 delta, float lift)
    {
        if (state != State.Hurt || stunFor > 0f) return;
        knock = Vector3.zero;
        swordRecoil.Begin(delta, lift);
        if (lift > 0f) verticalVel = Mathf.Sqrt(40f * lift);
    }

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (IsDead || amount <= 0f || state == State.Rise || Time.time - lastHitAt < 0.08f) return;
        lastHitAt = Time.time;
        Health -= amount;
        hitFlash = 1f;
        CombatVFX.Impact(hitPoint, new Color(0.55f, 0.75f, 0.6f));
        GameAudio.Play("SFX/Gen/hit_impact_" + Random.Range(1, 5), hitPoint, 0.7f, Random.Range(0.8f, 0.95f), 0.05f, 0.8f, 30f);
        if (Health <= 0f) { Die(); return; }
        if (state == State.Hurt && stunFor > 0f && stateTime < stunFor) return;   // 被點穴定住：只扣血，不打斷
        Vector3 away = transform.position - (player != null ? player.transform.position : hitPoint);
        away.y = 0f;
        knock = (away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward) * 3.5f;
        Play(Clip.Damage, 0.08f, true);
        SetState(State.Hurt);
    }

    void Die()
    {
        IsDead = true;
        Health = 0f;
        Play(Clip.Death, 0.1f, true);
        SetState(State.Dead);
        swordRecoil = PlayerInkArts.DefeatRecoil(this);
        if (body != null) body.enabled = false;
        GameAudio.Play("SFX/dragon_roar", transform.position, 0.35f, 1.9f, 0.1f, 0.8f, 40f);
    }

    void OnDestroy()
    {
        All.Remove(this);
        if (graph.IsValid()) graph.Destroy();
    }

    /// <summary>被打過之後頭上一條小血條（幾秒後消失）</summary>
    void OnGUI()
    {
        if (GameUI.OverlayOpen || VitalsHud.Hidden) return;   // 暫停 / 設定開著：OnGUI 會蓋在選單上面，不畫
        if (IsDead || state == State.Rise || Time.time - lastHitAt > 4f) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * (height + 0.35f));
        if (sp.z <= 0f) return;
        float w = 56f, h = 6f;
        var r = new Rect(sp.x - w * 0.5f, Screen.height - sp.y, w, h);
        var prev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, w + 2f, h + 2f), Texture2D.whiteTexture);
        GUI.color = Color.Lerp(new Color(0.55f, 0.8f, 0.45f), Color.white, hitFlash * 0.6f);
        GUI.DrawTexture(new Rect(r.x, r.y, w * Mathf.Clamp01(Health / maxHealth), h), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    /// <summary>被武僧點穴：定在原地 seconds 秒（不能走、不能出招）</summary>
    public void Stun(float seconds)
    {
        if (IsDead || state == State.Rise) return;
        stunFor = seconds;
        knock = Vector3.zero;
        Play(Clip.Idle, 0.1f, false);
        SetState(State.Hurt);
    }

    /// <summary>一起作戰的村民（遠程）打中：跟玩家打的一樣算</summary>
    public void AllyHit(float amount, Vector3 at) => TakeDamage(amount, at);

    /// <summary>戰鬥中斷（玩家倒下）：直接沉回海裡</summary>
    public void Retreat()
    {
        if (IsDead) return;
        swordRecoil = default;
        IsDead = true;
        if (body != null) body.enabled = false;
        Play(Clip.Death, 0.2f, true);
        SetState(State.Dead);
        stateTime = ClipLength(Clip.Death) + 1.2f;
        sinkFrom = transform.position.y;
    }
}
