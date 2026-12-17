using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Standalone, model-agnostic showcase controller inspired by rapid spatial sword cuts.
/// It intentionally owns only preview choreography; production combat can call PlaySkill().
/// </summary>
[DefaultExecutionOrder(12000)]
public sealed partial class VoidRendSkillDemo : MonoBehaviour
{
    [Header("Scene References")]
    public Transform caster;
    public Transform target;
    public Camera skillCamera;

    [Header("Shared Player Integration")]
    [Tooltip("顯示所有場景共用的技能按鍵與鎖定提示。")]
    public bool showSkillHud = true;

    [Header("Reusable Materials")]
    public Material slashMaterial;
    public Material riftCoreMaterial;
    public Material afterimageMaterial;
    public Material particleMaterial;

    [Header("Preview")]
    public bool playOnStart = true;
    public bool loopPreview = true;
    [Min(0.5f)] public float loopDelay = 1.7f;
    [Min(2f)] public float teleportRadius = 3.4f;
    [Range(3, 10)] public int teleportCount = 6;

    [Tooltip("開：技能 1 的刀光、裂縫、光環、碎片全部改成技能 2~4 的墨風格（PlayerInkSpatter）；關：原本的青紫色發光線")]
    public bool inkStyle = true;
    /// <summary>墨風格時的筆（關掉、或 PlayerInkSpatter.Enabled 關掉時為 null）</summary>
    PlayerInkSpatter Ink => inkStyle ? caster ? PlayerInkSpatter.For(caster) : PlayerInkSpatter.Hero() : null;
    static float InkSize(float width) => Mathf.Clamp(width * 5f, .3f, .9f);
    [Tooltip("墨風格時技能 1 的霜白光線亮度（斬痕刀芯、裂縫邊緣；HDR 倍率，1 = 原本）")]
    public float inkGlow = 1f;
    [Tooltip("墨風格時斬擊冒出的墨煙份量（0 = 不冒煙）")]
    public float inkHaze = 1f;

    /// <summary>墨風格的斬痕：連斬（DashLattice）中留著等收招一起蝕開，其他時候照原本線條的時間留著</summary>
    void InkCut(PlayerInkSpatter ink, Vector3 from, Vector3 to, float width, float lifetime)
    {
        bool held = Stage == "DashLattice" && lifetime > .15f;
        var scar = ink.Cut(from, to, width, held ? float.MaxValue : Mathf.Clamp(lifetime, .25f, 2.5f), .05f, inkGlow);
        // 斬痕冒出墨煙（細的斬痕少一點）
        if (inkHaze > 0) ink.Haze(from, to, Mathf.Clamp(width * 3f, .35f, .9f), inkHaze * (width < .1f ? .25f : 1f));
        if (held) heldInkCuts.Add((ink, scar));
    }

    readonly Color cyan = new Color(0.18f, 0.82f, 1f, 1f);
    readonly Color pale = new Color(0.82f, 0.98f, 1f, 1f);
    readonly Color violet = new Color(0.52f, 0.28f, 1f, 1f);

    Transform effectsRoot;
    Vector3 casterStartPosition;
    Quaternion casterStartRotation;
    Vector3 cameraStartPosition;
    Quaternion cameraStartRotation;
    float cameraStartFov;
    float fixedDeltaStart;
    bool playing;
    float shakeStrength;
    float fovKick;
    float flashAlpha;
    Color flashColor = Color.white;
    float posePulse;
    float poseSide = 1f;
    VoidRendCinematicCameraDriver cinematicCameraDriver;
    Vector3 queuedCameraPosition;
    Quaternion queuedCameraRotation;
    float queuedCameraFov;
    // 收招結束時從技能鏡頭混回玩家鏡頭：0 = 完全是技能鏡頭、1 = 完全是玩家鏡頭（Cinemachine 算出來的位置）
    float cameraHandoffWeight;
    Vector3 cameraHandoffPivot;
    bool cameraHandedOff;
    bool hasQueuedCameraPose;

    Transform rightUpperArm;
    Transform rightForearm;
    Transform rightHand;
    Transform spine;
    Quaternion rightUpperBase;
    Quaternion rightForearmBase;
    Quaternion rightHandBase;
    Quaternion spineBase;

    void Awake()
    {
        // Keep the showcase deterministic while Codex/CLI captures the Game View in the background.
        Application.runInBackground = true;
        ResolveRuntimeReferences();
        if (skillCamera == null) skillCamera = Camera.main;
        if (caster != null)
        {
            casterStartPosition = caster.position;
            casterStartRotation = caster.rotation;
            CachePoseBones();
        }

        if (skillCamera != null)
        {
            cameraStartPosition = skillCamera.transform.position;
            cameraStartRotation = skillCamera.transform.rotation;
            cameraStartFov = skillCamera.fieldOfView;
            cinematicCameraDriver = skillCamera.GetComponent<VoidRendCinematicCameraDriver>();
            if (cinematicCameraDriver == null)
                cinematicCameraDriver = skillCamera.gameObject.AddComponent<VoidRendCinematicCameraDriver>();
        }

        fixedDeltaStart = Time.fixedDeltaTime;
        CreateEffectsRoot();
        InitializeFinisher();
        InitializeTargetingAndMovement();
    }

    void ResolveRuntimeReferences()
    {
        // 技能 Prefab 掛在共用 PlayerRig/Player 底下時，不需要每個場景重新指定角色。
        // 靶場、正式關卡與 Resources 動態生成的玩家因此都會走同一套控制與技能。
        if (caster == null)
        {
            ThirdPersonController owner = GetComponentInParent<ThirdPersonController>();
            if (owner != null) caster = owner.transform;
        }

        if (skillCamera == null) skillCamera = Camera.main;
    }

    IEnumerator Start()
    {
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool("VoidRend.Capture", false))
        {
            UnityEditor.SessionState.SetBool("VoidRend.Capture", false);
            loopPreview = false;
            yield return new WaitForSecondsRealtime(.8f);
            PlaySkill();
            yield return CaptureFinisher();
            yield break;
        }
#endif
        if (!playOnStart) yield break;
        yield return new WaitForSecondsRealtime(0.8f);
        PlaySkill();
    }

    void Update()
    {
        UpdateFinisherPauseClock();
        if (playing && Time.timeScale <= 0f) return;
        UpdatePreviewInputAndTargeting();
        UpdateChargeCameraRestore();

        flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime * 2.8f);
        posePulse = Mathf.MoveTowards(posePulse, 0f, Time.unscaledDeltaTime * 3.8f);
        if (playing && useLegacyProceduralPose) ApplyFinisherPose();
    }

    void LateUpdate()
    {
        if (playing && Time.timeScale <= 0f) return;
        // Humanoid 骨架必須在 Animator 更新之後才疊加技能姿勢，否則下一幀會被動畫蓋掉。
        if (playing) StabilizeCasterVisualRoot();
        if (playing && !useLegacyProceduralPose) ApplyHumanoidFinisherPose();
        else if (!playing) ApplyHandoffToAnimator();
        if (charging) ApplyChargeAim();
        UpdateDrawDashAfterimages();
        UpdateLiftedVictims();
        if (skillCamera == null) return;

        shakeStrength = Mathf.MoveTowards(shakeStrength, 0f, Time.unscaledDeltaTime * 3.5f);
        fovKick = Mathf.MoveTowards(fovKick, 0f, Time.unscaledDeltaTime * 36f);

        float t = Time.unscaledTime * 41f;
        Vector3 shake = new Vector3(
            Mathf.PerlinNoise(t, 1.7f) - 0.5f,
            Mathf.PerlinNoise(4.2f, t) - 0.5f,
            Mathf.PerlinNoise(t, 8.4f) - 0.5f) * (shakeStrength * 0.42f * ThirdPersonCamera.MainShakeIntensity);
        Vector3 rotShake = new Vector3(shake.y, -shake.x, shake.z) * 2.1f;

        UpdateFinisherCamera(shake, rotShake);
        UpdatePracticeCamera();
    }

    void OnGUI()
    {
        if (flashAlpha > 0.001f)
        {
            GUI.depth = -1000;
            Color old = GUI.color;
            GUI.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
        if (showSkillHud) DrawTargetingUI();
        DrawChargeUI(); // 蓄力的準心和蓄力條一定要顯示（瞄準要用）
        DrawPadVoidRendArmedHint();
        DrawBowVolleyUI();
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (IsTargeting) CancelTargeting();
        if (charging) CancelCharge();
        SetPadVoidRendArmed(false);
        VoidRendAimHighlight.Clear();
        if(playing) Time.fixedDeltaTime = fixedDeltaStart;
        RestorePose();
        RestoreCamera();
        CleanupFinisher();
        if(pipelineChanged){QualitySettings.renderPipeline=previousPipeline;pipelineChanged=false;}
        if(playing && caster){caster.position=casterStartPosition;caster.rotation=casterStartRotation;}
        if (practiceControlsSuspended) RestorePracticeControlsAfterSkill();
        ReleaseCinematicCamera();
        playing=false;cinematicCamera=false;
    }

    [ContextMenu("Play Void Rend")]
    public void PlaySkill()
    {
        if(!PlayerSkillAvailability.TryUse())return;
        if (!playing && isActiveAndEnabled && caster != null && target != null)
        {
            PrepareSkillOrigin();
            StartCoroutine(GuardedSequence(PlaySequence()));
        }
    }

#if UNITY_EDITOR
    /// <summary>Editor-only capture helper; excluded from player builds.</summary>
    public void PlayAndPauseAt(float unscaledSeconds)
    {
        PlaySkill();
        StartCoroutine(PauseForCapture(unscaledSeconds));
    }

    IEnumerator PauseForCapture(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        UnityEditor.EditorApplication.isPaused = true;
    }
#endif

    IEnumerator LegacySequence()
    {
        playing = true;
        ResetPreviewState();

        Vector3 center = target.position + Vector3.up * 0.35f;
        Flash(new Color(0.015f, 0.02f, 0.05f), 0.48f);
        SpawnRing(center, 0.55f, 3.2f, 0.055f, 0.75f, violet);
        SpawnParticles(center, 38, 1.2f, 3.8f, 0.05f, 0.16f, cyan);
        yield return Wait(0.26f);

        Vector3 previous = caster.position;
        for (int i = 0; i < teleportCount; i++)
        {
            float angle = (-145f + i * (290f / Mathf.Max(1, teleportCount - 1))) * Mathf.Deg2Rad;
            float radius = teleportRadius * (i % 2 == 0 ? 1f : 0.78f);
            Vector3 next = target.position + new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
            next.y = casterStartPosition.y;

            CreateAfterimage();
            SpawnTeleportCut(previous + Vector3.up * 1.15f, next + Vector3.up * 1.15f, i);
            caster.position = next;
            FaceTarget();
            poseSide = i % 2 == 0 ? 1f : -1f;
            posePulse = 1f;

            Quaternion arcRot = Quaternion.Euler(
                Random.Range(-18f, 30f),
                -angle * Mathf.Rad2Deg + 90f,
                Random.Range(-50f, 50f));
            SpawnArc(center, arcRot, 2.1f + i * 0.16f, -112f, 112f, 0.12f, 0.55f, i % 3 == 0 ? violet : cyan);
            SpawnSlashPair(center + Random.insideUnitSphere * 0.45f, arcRot * Vector3.right, 7.5f, 0.13f, 0.52f, pale);
            PunchCamera(0.15f, 1.3f);

            previous = next;
            yield return Wait(i < 2 ? 0.22f : 0.145f);
        }

        // Delayed judgement-cut lattice: thin lines first, bright cores a few frames later.
        for (int i = 0; i < 26; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-2.6f, 2.6f), Random.Range(-1.45f, 1.75f), Random.Range(-1.15f, 1.15f));
            Quaternion q = Quaternion.Euler(Random.Range(-70f, 70f), Random.Range(0f, 180f), Random.Range(-50f, 50f));
            Vector3 dir = q * Vector3.right;
            float width = i % 5 == 0 ? 0.105f : 0.045f;
            SpawnSlashPair(center + offset, dir, Random.Range(4.8f, 9.4f), width, Random.Range(0.58f, 1.0f), i % 4 == 0 ? violet : cyan);
            if (i % 4 == 0) PunchCamera(0.045f, 0.15f);
            yield return Wait(0.028f);
        }

        yield return Wait(0.15f);
        Flash(Color.white, 0.86f);
        PunchCamera(0.5f, 7f);
        Time.timeScale = 0.035f;
        Time.fixedDeltaTime = fixedDeltaStart * Time.timeScale;
        yield return Wait(0.12f);
        Time.timeScale = 1f;
        Time.fixedDeltaTime = fixedDeltaStart;

        SpawnSpaceRift(center);
        PunchCamera(0.28f, 4f);
        yield return Wait(0.11f);
        SpawnBurst(center);
        yield return Wait(0.18f);
        Flash(new Color(0.5f, 0.92f, 1f), 0.58f);
        PunchCamera(0.72f, 11f);

        yield return Wait(1.15f);
        CreateAfterimage();
        caster.position = casterStartPosition;
        caster.rotation = casterStartRotation;
        RestorePose();
        playing = false;

        if (loopPreview)
        {
            yield return Wait(loopDelay);
            PlaySkill();
        }
    }

    void SpawnTeleportCut(Vector3 from, Vector3 to, int index)
    {
        Vector3 midpoint = (from + to) * 0.5f;
        Vector3 direction = (to - from).normalized;
        float length = Vector3.Distance(from, to) + 1.4f;
        SpawnSlashPair(midpoint, direction, length, 0.14f, 0.42f, index % 2 == 0 ? cyan : violet);
        SpawnRing(to - Vector3.up * 0.95f, 0.2f, 1.05f, 0.04f, 0.4f, cyan);
        SpawnParticles(to, 16, 0.55f, 4.8f, 0.035f, 0.095f, pale);
    }

    void SpawnSpaceRift(Vector3 center)
    {
        if (Ink is { } ink)
        {
            // 墨風格的時空斬裂：三道交錯、鋸齒狀的空間裂縫，中間發黑、裂邊霜白，裂開撐住約 2 秒再從兩端合起來
            for (int layer = 0; layer < 3; layer++)
            {
                float angle = layer == 0 ? 18f : layer == 1 ? -48f : 82f;
                Vector3 cam = Camera.main ? Camera.main.transform.position : center - Vector3.forward * 8f;
                Quaternion face = Quaternion.LookRotation(center - cam, Vector3.up);
                Quaternion q = face * Quaternion.AngleAxis(angle, Vector3.forward);
                Vector3 axis = q * Vector3.right;
                Vector3 side = q * Vector3.up;
                var points = new Vector3[11];
                for (int i = 0; i < points.Length; i++)
                {
                    float u = i / (points.Length - 1f) - 0.5f;
                    float jag = (i == 0 || i == points.Length - 1) ? 0f : Random.Range(-0.32f, 0.32f);
                    points[i] = center + (axis * (u * (7.8f + layer)) + side * jag) * effectRangeMultiplier;
                }
                ink.Rift(points, .3f - layer * .05f, 2.2f + layer * .15f, .12f, inkGlow * 1.3f);
                if (inkHaze > 0) ink.Haze(points[0], points[points.Length - 1], .9f, inkHaze);
                ink.Streak(points[0], points[points.Length - 1], side, .7f);
            }
            // 裂縫周圍再補幾道細的斬痕
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = Random.onUnitSphere;
                float len = Random.Range(1.6f, 3.4f) * effectRangeMultiplier;
                Vector3 c = center + Random.insideUnitSphere * 1.2f;
                ink.Rift(new[] { c - d * len * .5f, c + d * len * .5f }, Random.Range(.12f, .22f), Random.Range(1f, 1.6f), .06f, inkGlow * 1.3f);
            }
            return;
        }
        for (int layer = 0; layer < 3; layer++)
        {
            // Keep the main tears close to the camera plane so their dark cores
            // read as actual holes in space instead of thin lines in perspective.
            float angle = layer == 0 ? 18f : layer == 1 ? -48f : 82f;
            Quaternion q = Quaternion.AngleAxis(angle, Vector3.forward);
            Vector3 axis = q * Vector3.right;
            Vector3 side = q * Vector3.up;
            var points = new Vector3[11];
            for (int i = 0; i < points.Length; i++)
            {
                float u = i / (points.Length - 1f) - 0.5f;
                float jag = (i == 0 || i == points.Length - 1) ? 0f : Random.Range(-0.32f, 0.32f);
                points[i] = center + (axis * (u * (7.8f + layer)) + side * jag) * effectRangeMultiplier + Vector3.back * (0.32f + layer * 0.035f);
            }

            SpawnRibbon(points, riftCoreMaterial, 0.78f - layer * 0.09f, 1.75f, Color.black);
            SpawnRibbon(points, slashMaterial, 0.19f - layer * 0.025f, 1.3f, layer == 1 ? violet : cyan);
            SpawnRibbon(points, slashMaterial, 0.045f, 1.1f, Color.white);
        }

        for (int i = 0; i < 14; i++)
        {
            Quaternion q = Random.rotation;
            SpawnArc(center + Random.insideUnitSphere * 0.35f, q, Random.Range(1.3f, 3.1f), -80f, 80f, 0.05f, Random.Range(0.7f, 1.25f), i % 3 == 0 ? violet : cyan);
        }
    }

    void SpawnBurst(Vector3 center)
    {
        if (Ink is { } ink)
        {
            // 墨風格的收招：筆墨霧氣炸開、翻湧、往上散去
            ink.InkBloom(center, 2f, 1.1f);
            return;
        }
        SpawnRing(center, 0.4f, 4.7f, 0.16f, 0.85f, Color.white);
        SpawnRing(center, 0.2f, 3.7f, 0.3f, 0.58f, cyan);
        SpawnParticles(center, 96, 1.2f, 11f, 0.035f, 0.22f, pale);

        for (int i = 0; i < 30; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y *= 0.65f;
            Vector3 start = center + dir.normalized * Random.Range(0.2f, 0.8f);
            SpawnSlashPair(start + dir * 2.3f, dir, Random.Range(3.5f, 8f), Random.Range(0.025f, 0.085f), Random.Range(0.35f, 0.72f), i % 5 == 0 ? violet : cyan);
        }
    }

    void SpawnSlashPair(Vector3 center, Vector3 direction, float length, float width, float lifetime, Color color)
    {
        if (Ink is { } ink)
        {
            // 墨風格：一道斬痕（斬擊殘留）＋沿線少量墨點
            // 細的（空間格子那種）畫短一點：原本是很細的發光線，換成墨筆太長會滿畫面都是
            Vector3 h = direction.normalized * length * (width < .05f ? .3f : .5f);
            InkCut(ink, center - h, center + h, Mathf.Clamp(width * 2.6f, .075f, .32f), lifetime);
            if (width > .05f) ink.Streak(center - h, center + h, Vector3.Cross(direction, Vector3.up), InkSize(width) * .6f);
            return;
        }
        Vector3 half = direction.normalized * length * 0.5f;
        Vector3 side = Vector3.Cross(direction.normalized, Vector3.up).normalized;
        if (side.sqrMagnitude < .01f) side = Vector3.right;
        Vector3[] points = new Vector3[7];
        for (int i = 0; i < points.Length; i++)
            points[i] = center + half * (i / 3f - 1f) + side * Random.Range(-.025f,.025f);
        float duration = Mathf.Min(lifetime, .45f);
        SpawnRibbon(points, slashMaterial, width * 1.2f, duration, new Color(color.r, color.g, color.b, 0.12f));
        SpawnRibbon(points, slashMaterial, width * .45f, duration * .8f, Color.Lerp(color, Color.white, .92f));
        // Small, almost parallel barbs rather than thick zigzags or sheets of blue.
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = Vector3.Lerp(points[1],points[5],Random.value);
            Vector3 d = direction.normalized * Random.Range(.25f,.65f);
            SpawnRibbon(new[] { p-d, p + side*Random.Range(-.10f,.10f), p+d }, slashMaterial,
                width*.18f, .12f, color);
        }
    }

    void SpawnArc(Vector3 center, Quaternion rotation, float radius, float startAngle, float endAngle, float width, float lifetime, Color color)
    {
        const int count = 28;
        if (Ink is { } ink)
        {
            // 墨風格：沿著弧甩一道墨刀氣（只取幾段，墨點才不會太多）
            Vector3 prev = default;
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                float a = Mathf.Lerp(startAngle, endAngle, t) * Mathf.Deg2Rad;
                Vector3 p = center + rotation * new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.72f, 0f);
                if (i > 0) ink.Streak(prev, p, rotation * Vector3.forward, InkSize(width) * Mathf.Lerp(.6f, 1f, Mathf.Sin(t * Mathf.PI)));
                prev = p;
            }
            return;
        }
        Vector3[] points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f);
            float a = Mathf.Lerp(startAngle, endAngle, t) * Mathf.Deg2Rad;
            float taper = Mathf.Sin(t * Mathf.PI);
            Vector3 local = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.72f, Mathf.Sin(a * 2f) * 0.08f * taper);
            points[i] = center + rotation * local;
        }

        var halo = SpawnRibbon(points, slashMaterial, width * 2.8f, lifetime, new Color(color.r, color.g, color.b, 0.24f));
        var core = SpawnRibbon(points, slashMaterial, width, lifetime * 0.8f, Color.Lerp(color, Color.white, 0.9f));
        var arcWidth = new AnimationCurve(new Keyframe(0,.01f),new Keyframe(.25f,.65f),new Keyframe(.65f,1),new Keyframe(1,.01f));
        halo.widthCurve=arcWidth; core.widthCurve=arcWidth;
    }

    void SpawnRing(Vector3 center, float startRadius, float endRadius, float width, float lifetime, Color color)
    {
        if (Ink is { } ink)
        {
            ink.Mark(center, endRadius * .85f, Mathf.Max(.8f, lifetime * 2f));
            ink.Shock(center + Vector3.up * .05f, endRadius, Mathf.Clamp(endRadius * .18f, .3f, .9f));
            return;
        }
        const int count = 49;
        Vector3[] points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float a = i / (count - 1f) * Mathf.PI * 2f;
            points[i] = center + new Vector3(Mathf.Cos(a) * startRadius, 0.035f, Mathf.Sin(a) * startRadius);
        }

        LineRenderer line = SpawnRibbon(points, slashMaterial, width, lifetime, color);
        var fx = line.GetComponent<VoidRendTransientLine>();
        if (fx != null) fx.SetRadialExpansion(center, startRadius, endRadius);
    }

    LineRenderer SpawnRibbon(IReadOnlyList<Vector3> points, Material material, float width, float lifetime, Color color)
    {
        if (Ink is { } ink)
        {
            // 墨風格：不產生發光線，沿著線甩墨（淡淡的光暈層略過；黑色的裂縫核心畫得又濃又粗）
            if (color.a < .3f) return null;
            float k = color.maxColorComponent < .05f ? .9f : InkSize(width);
            for (int i = 1; i < points.Count; i++) ink.Streak(points[i - 1], points[i], Vector3.up, k);
            return null;
        }
        width *= 1.4f;
        lifetime = Mathf.Min(lifetime, .65f);
        GameObject go = new GameObject("VoidRend_Ribbon");
        go.transform.SetParent(effectsRoot, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.numCornerVertices = 4;
        line.numCapVertices = 3;
        line.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) line.SetPosition(i, points[i]);
        line.sharedMaterial = material;
        line.widthMultiplier = width;
        line.widthCurve = new AnimationCurve(new Keyframe(0,0), new Keyframe(.14f,.55f),
            new Keyframe(.42f,1), new Keyframe(.72f,.65f), new Keyframe(1,0));
        // Two-vertex growing strokes have no interior samples for a tapered curve.
        if (points.Count == 2) line.widthCurve = AnimationCurve.Linear(0, .7f, 1, .15f);
        line.startColor = color;
        line.endColor = color;

        VoidRendTransientLine fx = go.AddComponent<VoidRendTransientLine>();
        fx.Initialize(line, lifetime, width, color);
        if (Stage == "DashLattice" && lifetime > .15f)
        {
            fx.Hold();
            heldDashLines.Add(fx);
        }
        if (color.a > .3f)
        {
            float spread = Mathf.Clamp(width*2.5f,.05f,.24f);
            // Keep skill 1's dash strands packed around each trajectory, not a wide cage.
            if (Stage == "DashLattice") spread *= .32f;
            go.AddComponent<LightningFilamentBundle>().Initialize(line, 7, spread);
        }
        return line;
    }

    void SpawnParticles(Vector3 position, int count, float lifetime, float speed, float minSize, float maxSize, Color color)
    {
        if (Ink is { } ink) { ink.Burst(position, Mathf.Clamp(speed * .07f + count * .004f, .3f, 1.4f)); return; }
        GameObject go = new GameObject("VoidRend_Shards");
        go.SetActive(false);
        go.transform.SetParent(effectsRoot, false);
        go.transform.position = position;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.duration = 0.05f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.55f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(128, count * 2);

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.32f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 0.18f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 3.2f;
        renderer.velocityScale = 0.18f;
        renderer.sharedMaterial = particleMaterial != null ? particleMaterial : slashMaterial;

        go.SetActive(true);
        ps.Play();
        Destroy(go, lifetime + 0.6f);
    }

    void CreateAfterimage(bool drawDash = false)
    {
        if (caster == null) return;
        if (Ink != null)
        {
            // 墨風格：跟技能 2~4 一樣的乾筆殘影
            PlayerInkSpatter.Ghost(caster, caster.GetComponentsInChildren<SkinnedMeshRenderer>(), new Color(1f, 1f, 1f, drawDash ? .4f : .5f), drawDash ? .32f : .48f);
            return;
        }
        if (afterimageMaterial == null) return;
        foreach (SkinnedMeshRenderer source in caster.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!source.enabled) continue;
            Mesh baked = new Mesh { name = "VoidRend_AfterimageMesh" };
            source.BakeMesh(baked, true);

            GameObject ghost = new GameObject("VoidRend_Afterimage");
            ghost.transform.SetParent(effectsRoot, false);
            ghost.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            ghost.transform.localScale = source.transform.lossyScale;
            ghost.AddComponent<MeshFilter>().sharedMesh = baked;
            MeshRenderer mr = ghost.AddComponent<MeshRenderer>();
            Material[] mats = new Material[Mathf.Max(1, source.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = afterimageMaterial;
            mr.sharedMaterials = mats;
            VoidRendAfterimage fade = ghost.AddComponent<VoidRendAfterimage>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            fade.Initialize(mr, baked, drawDash ? .32f : .48f, drawDash ? new Color(.83f, .94f, 1f) : cyan,
                drawDash ? caster.forward * 4.5f : Vector3.zero);
        }
    }

    void PunchCamera(float shake, float fov)
    {
        shakeStrength = Mathf.Max(shakeStrength, shake);
        fovKick = Mathf.Max(fovKick, fov);
    }

    void Flash(Color color, float alpha)
    {
        flashColor = color;
        flashAlpha = Mathf.Max(flashAlpha, alpha);
    }

    void FaceTarget()
    {
        Vector3 flat = VictimBody(target).position - caster.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) caster.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }

    void ResetPreviewState()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = fixedDeltaStart;
        caster.position = casterStartPosition;
        caster.rotation = casterStartRotation;
        RestoreCamera();
        RestorePose();
    }

    void RestoreCamera()
    {
        if (skillCamera == null) return;
        hasQueuedCameraPose = false;
        skillCamera.transform.position = cameraStartPosition;
        skillCamera.transform.rotation = cameraStartRotation;
        skillCamera.fieldOfView = cameraStartFov;
    }

    void AcquireCinematicCamera()
    {
        if (skillCamera == null) return;
        if (cinematicCameraDriver == null)
            cinematicCameraDriver = skillCamera.GetComponent<VoidRendCinematicCameraDriver>() ??
                                    skillCamera.gameObject.AddComponent<VoidRendCinematicCameraDriver>();
        cinematicCameraDriver.Claim(this);
    }

    void ReleaseCinematicCamera()
    {
        shakeStrength = 0f;
        fovKick = 0f;
        hasQueuedCameraPose = false;
        cameraHandoffWeight = 0f;
        RestoreSkillOccluders(true);   // 技能鏡頭隱藏的樹 / 石頭還原
        if (cinematicCameraDriver != null) cinematicCameraDriver.Release(this);
    }

    internal void QueueCinematicCameraPose(Vector3 position, Quaternion rotation, float fieldOfView)
    {
        queuedCameraPosition = position;
        queuedCameraRotation = rotation;
        queuedCameraFov = fieldOfView;
        hasQueuedCameraPose = true;
        ApplyQueuedCinematicCameraPose();
    }

    /// <param name="afterCameraBrain">true = 從 VoidRendCinematicCameraDriver 的 LateUpdate 呼叫（Cinemachine 已經把玩家鏡頭算好、放在相機上了）</param>
    internal void ApplyQueuedCinematicCameraPose(bool afterCameraBrain = false)
    {
        if (!hasQueuedCameraPose || skillCamera == null || (!cinematicCamera && !voidRendCinematicActive)) return;
        if (cameraHandoffWeight > 0f)
        {
            // 交接中：只在 Cinemachine 算完之後混，這時相機上放的就是玩家鏡頭的位置
            if (!afterCameraBrain) return;
            Transform cam = skillCamera.transform;
            float w = Mathf.Clamp01(cameraHandoffWeight);
            // 繞著角色轉過去（不是直線移動，不會穿過角色身體）
            Vector3 from = queuedCameraPosition - cameraHandoffPivot, to = cam.position - cameraHandoffPivot;
            cam.SetPositionAndRotation(cameraHandoffPivot + Vector3.Slerp(from, to, w),
                Quaternion.Slerp(queuedCameraRotation, cam.rotation, w));
            skillCamera.fieldOfView = Mathf.Lerp(queuedCameraFov, skillCamera.fieldOfView, w);
            return;
        }
        skillCamera.transform.SetPositionAndRotation(queuedCameraPosition, queuedCameraRotation);
        skillCamera.fieldOfView = queuedCameraFov;
    }

    void CreateEffectsRoot()
    {
        GameObject root = new GameObject("VoidRend_RuntimeFX");
        root.transform.SetParent(transform, false);
        effectsRoot = root.transform;
    }

    WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);

    void CachePoseBones()
    {
        rightUpperArm = FindDeepChild(caster, "Bip001 R UpperArm");
        rightForearm = FindDeepChild(caster, "Bip001 R Forearm");
        rightHand = FindDeepChild(caster, "Bip001 R Hand");
        spine = FindDeepChild(caster, "Bip001 Spine2");

        // 支援一般 Humanoid 模型（例如 Tripo/Mixamo），不再綁死 Bocchi 的 Bip001 骨骼命名。
        Animator humanoid = caster.GetComponentInChildren<Animator>();
        if (humanoid != null && humanoid.isHuman)
        {
            if (rightUpperArm == null) rightUpperArm = humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (rightForearm == null) rightForearm = humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (rightHand == null) rightHand = humanoid.GetBoneTransform(HumanBodyBones.RightHand);
            if (spine == null) spine = humanoid.GetBoneTransform(HumanBodyBones.UpperChest) ?? humanoid.GetBoneTransform(HumanBodyBones.Chest);
        }
        if (rightUpperArm != null) rightUpperBase = rightUpperArm.localRotation;
        if (rightForearm != null) rightForearmBase = rightForearm.localRotation;
        if (rightHand != null) rightHandBase = rightHand.localRotation;
        if (spine != null) spineBase = spine.localRotation;
    }

    void ApplyPreviewPose()
    {
        if (!playing) return;
        float eased = posePulse * posePulse;
        if (rightUpperArm != null) rightUpperArm.localRotation = rightUpperBase * Quaternion.Euler(0f, 0f, -48f * eased * poseSide);
        if (rightForearm != null) rightForearm.localRotation = rightForearmBase * Quaternion.Euler(0f, 0f, -62f * eased);
        if (rightHand != null) rightHand.localRotation = rightHandBase * Quaternion.Euler(22f * eased, 0f, 36f * eased * poseSide);
        if (spine != null) spine.localRotation = spineBase * Quaternion.Euler(0f, 20f * eased * poseSide, 7f * eased * poseSide);
    }

    void RestorePose()
    {
        if (rightUpperArm != null) rightUpperArm.localRotation = rightUpperBase;
        if (rightForearm != null) rightForearm.localRotation = rightForearmBase;
        if (rightHand != null) rightHand.localRotation = rightHandBase;
        if (spine != null) spine.localRotation = spineBase;
    }

    static Transform FindDeepChild(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName) return child;
            Transform result = FindDeepChild(child, childName);
            if (result != null) return result;
        }
        return null;
    }
}

public sealed class VoidRendTransientLine : MonoBehaviour
{
    bool held;
    bool released;
    public void Hold() { held = true; }
    public void Release(float seconds)
    {
        held = false;
        released = true;
        age = 0f;
        lifetime = Mathf.Max(.05f, seconds);
    }
    LineRenderer line;
    float lifetime;
    float age;
    float baseWidth;
    Color baseColor;
    bool expand;
    Vector3 center;
    float startRadius;
    float endRadius;
    Vector3[] directions;

    public void Initialize(LineRenderer target, float seconds, float width, Color color)
    {
        line = target;
        lifetime = Mathf.Max(0.05f, seconds);
        baseWidth = width;
        baseColor = color;
    }

    public void SetRadialExpansion(Vector3 expansionCenter, float from, float to)
    {
        expand = true;
        center = expansionCenter;
        startRadius = Mathf.Max(0.001f, from);
        endRadius = to;
        directions = new Vector3[line.positionCount];
        for (int i = 0; i < directions.Length; i++)
            directions[i] = (line.GetPosition(i) - center).normalized;
    }

    void Update()
    {
        if (line == null) return;
        if (!held) age += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(age / lifetime);
        float appear = held || released ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 8f));
        float fade = Mathf.Pow(1f - t, 1.35f);
        Color c = baseColor;
        c.a *= appear * fade;
        line.startColor = c;
        line.endColor = c;
        // startWidth/endWidth overwrite widthCurve and used to erase the pointed ends.
        line.widthMultiplier = baseWidth * Mathf.Lerp(1f, 0.12f, t);

        if (expand && directions != null)
        {
            float radius = Mathf.Lerp(startRadius, endRadius, 1f - Mathf.Pow(1f - t, 3f));
            for (int i = 0; i < directions.Length; i++)
                line.SetPosition(i, center + directions[i] * radius + Vector3.up * 0.02f);
        }

        if (age >= lifetime) Destroy(gameObject);
    }
}

public sealed class VoidRendAfterimage : MonoBehaviour
{
    MeshRenderer target;
    Mesh ownedMesh;
    float lifetime;
    float age;
    Color color;
    MaterialPropertyBlock block;
    Vector3 drift;

    public void Initialize(MeshRenderer renderer, Mesh mesh, float seconds, Color tint, Vector3 velocity = default)
    {
        target = renderer;
        ownedMesh = mesh;
        lifetime = seconds;
        color = tint;
        block = new MaterialPropertyBlock();
        drift = velocity;
        block.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, drift.sqrMagnitude > 0 ? .18f : .55f));
        block.SetFloat("_Intensity", drift.sqrMagnitude > 0 ? 1.1f : 2.8f);
        target.SetPropertyBlock(block);
    }

    void Update()
    {
        age += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(age / lifetime);
        transform.position += drift * ((1f - t * .65f) * Time.unscaledDeltaTime);
        Color c = color;
        c.a = Mathf.Pow(1f - t, 1.6f) * (drift.sqrMagnitude > 0 ? .18f : .55f);
        target.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        block.SetFloat("_Intensity", Mathf.Lerp(drift.sqrMagnitude > 0 ? 1.1f : 2.8f, 0.2f, t));
        target.SetPropertyBlock(block);
        transform.localScale *= 1f + Time.unscaledDeltaTime * 0.18f;

        if (age >= lifetime)
        {
            Destroy(gameObject);
        }
    }

    void OnDestroy() { if (ownedMesh != null) Destroy(ownedMesh); }
}
