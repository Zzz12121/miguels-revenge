using UnityEngine;

/// <summary>
/// 下雨（最後一戰黑龍飛到村子上空時，FinalGathering 叫 Begin；打完叫End）：
///   - 雨絲：跟著鏡頭的一大片粒子（世界座標，拉長成一條條往下掉）
///   - 天色變暗：太陽光、環境光、天空的亮度慢慢降到幾成（換場景自然恢復；End 時慢慢調回來）
///   - 雨聲：程式產生的低通白噪音（不用音檔），一直循環
///   - 偶爾打雷：天空一閃，遠遠一聲悶響
/// </summary>
public sealed class VillageStorm : MonoBehaviour
{
    public static VillageStorm Instance { get; private set; }

    const float Darken = 0.38f;
    float k, target;
    ParticleSystem rain;
    AudioSource hiss;
    Light sun;
    float sunBase, ambientBase, flash, nextThunder;
    Color ambientColorBase, skyBase, equatorBase, groundBase;
    Material skyCopy, skyOriginal;
    float skyExposureBase = 1f;

    public static void Begin()
    {
        if (Instance == null) Instance = new GameObject("VillageStorm").AddComponent<VillageStorm>();
        Instance.target = 1f;
    }

    public static void End()
    {
        if (Instance != null) Instance.target = 0f;
    }

    /// <summary>雲散開、陽光照下來：雨很快停掉（不受暫停影響），太陽亮一下</summary>
    public static void Clear()
    {
        if (Instance == null) return;
        Instance.target = 0f;
        Instance.fast = true;
        Instance.flash = 0.6f;
    }

    bool fast;

    void Awake()
    {
        Instance = this;
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) sunBase = sun.intensity;
        ambientBase = RenderSettings.ambientIntensity;
        ambientColorBase = RenderSettings.ambientLight;
        skyBase = RenderSettings.ambientSkyColor;
        equatorBase = RenderSettings.ambientEquatorColor;
        groundBase = RenderSettings.ambientGroundColor;
        skyOriginal = RenderSettings.skybox;
        if (skyOriginal != null && skyOriginal.HasProperty("_Exposure"))
        {
            skyCopy = new Material(skyOriginal);
            skyExposureBase = skyOriginal.GetFloat("_Exposure");
            RenderSettings.skybox = skyCopy;
        }
        BuildRain();
        BuildSound();
        nextThunder = Time.time + Random.Range(6f, 12f);
    }

    void BuildRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.loop = true;
        main.startLifetime = 1.4f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.018f);
        main.startColor = new Color(0.78f, 0.82f, 0.9f, 0.22f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 9000;
        main.gravityModifier = 0f;
        var emission = rain.emission;
        emission.rateOverTime = 0f;
        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(56f, 1f, 56f);
        var vel = rain.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-2.2f, -1.4f);
        vel.y = new ParticleSystem.MinMaxCurve(-26f, -22f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.03f;
        r.maxParticleSize = 0.02f;   // 貼著鏡頭的雨滴不要變成一大條
        r.lengthScale = 1f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        if (shader != null)
        {
            var m = new Material(shader);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            r.sharedMaterial = m;
        }
        rain.Play();
    }

    /// <summary>雨聲：兩秒的白噪音，低通濾過（越下面越悶），首尾接得起來</summary>
    void BuildSound()
    {
        const int rate = 22050;
        int n = rate * 2;
        var data = new float[n];
        float lp = 0f, lp2 = 0f;
        var rng = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float white = (float)rng.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.35f;
            lp2 += (lp - lp2) * 0.5f;
            data[i] = lp2 * 0.6f;
        }
        // 頭尾交叉淡化，循環時不會喀一聲
        int x = rate / 10;
        for (int i = 0; i < x; i++)
        {
            float a = i / (float)x;
            data[i] = data[i] * a + data[n - x + i] * (1f - a);
        }
        var clip = AudioClip.Create("RainHiss", n - x, 1, rate, false);
        var trimmed = new float[n - x];
        System.Array.Copy(data, trimmed, n - x);
        clip.SetData(trimmed, 0);
        hiss = gameObject.AddComponent<AudioSource>();
        hiss.clip = clip;
        hiss.loop = true;
        hiss.spatialBlend = 0f;
        hiss.volume = 0f;
        hiss.Play();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (fast) k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime / 2.2f);
        else k = Mathf.MoveTowards(k, target, dt / (target > k ? 6f : 9f));
        var cam = Camera.main;
        if (rain != null && cam != null)
        {
            Vector3 f = cam.transform.forward;
            f.y = 0f;
            rain.transform.position = cam.transform.position + Vector3.up * 16f + f.normalized * 12f;
            var e = rain.emission;
            e.rateOverTime = 4200f * k;
        }
        if (hiss != null) hiss.volume = 0.32f * k * GameAudio.SfxVolume;

        // 打雷：天空一閃，一兩秒後遠遠一聲悶響
        if (target > 0.5f && k > 0.6f && Time.time >= nextThunder)
        {
            nextThunder = Time.time + Random.Range(12f, 24f);
            flash = 1f;
            Vector3 at = (cam != null ? cam.transform.position : Vector3.zero) + new Vector3(Random.Range(-80f, 80f), 60f, -120f);
            StartCoroutine(Thunder(at, Random.Range(0.6f, 1.6f)));
        }
        flash = Mathf.MoveTowards(flash, 0f, dt * 4f);

        float dark = Mathf.Lerp(1f, Darken, k) + flash * 0.9f;
        if (sun != null) sun.intensity = sunBase * dark;
        RenderSettings.ambientIntensity = ambientBase * Mathf.Lerp(1f, 0.55f, k);
        RenderSettings.ambientLight = ambientColorBase * Mathf.Lerp(1f, 0.55f, k);
        RenderSettings.ambientSkyColor = skyBase * Mathf.Lerp(1f, 0.5f, k);
        RenderSettings.ambientEquatorColor = equatorBase * Mathf.Lerp(1f, 0.55f, k);
        RenderSettings.ambientGroundColor = groundBase * Mathf.Lerp(1f, 0.6f, k);
        if (skyCopy != null) skyCopy.SetFloat("_Exposure", skyExposureBase * (Mathf.Lerp(1f, 0.35f, k) + flash * 0.6f));

        if (target <= 0f && k <= 0f) Destroy(gameObject);
    }

    System.Collections.IEnumerator Thunder(Vector3 at, float delay)
    {
        yield return new WaitForSeconds(delay);
        GameAudio.Play("SFX/roar_rock_crumble", at, 0.55f, Random.Range(0.45f, 0.6f), 0.05f, 0f, 1000f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        // 還原光線（場景還在的話）
        if (sun != null) sun.intensity = sunBase;
        RenderSettings.ambientIntensity = ambientBase;
        RenderSettings.ambientLight = ambientColorBase;
        RenderSettings.ambientSkyColor = skyBase;
        RenderSettings.ambientEquatorColor = equatorBase;
        RenderSettings.ambientGroundColor = groundBase;
        if (skyCopy != null)
        {
            if (RenderSettings.skybox == skyCopy) RenderSettings.skybox = skyOriginal;
            Destroy(skyCopy);
        }
    }
}
