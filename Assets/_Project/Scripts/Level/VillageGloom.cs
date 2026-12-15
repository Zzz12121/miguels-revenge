using UnityEngine;

/// <summary>
/// 每打倒一次道士，村子的天就更暗一層（像三十年前黑龍來之前）：
///   - 打倒道士的次數 = 打完幾輪 × 2（道場、畫中各一次）＋ 這一輪在道場打倒了沒；打到第 3 輪最暗
///   - 太陽光、環境光、天空（複製一份天空材質，不改資產）、霧都往灰暗調
///   - 在海邊打倒黑龍之後：等雨停（VillageStorm 收掉）再慢慢亮回原本的樣子
/// 只動場景的光線設定（換場景就恢復）。BossRematchScene.SetupVillage 呼叫 Apply。
/// </summary>
public sealed class VillageGloom : MonoBehaviour
{
    /// <summary>最暗的時候暗幾成</summary>
    const float MaxGloom = 0.5f;
    const int MaxDefeats = BossRematch.FinalCycles * 2;

    /// <summary>現在該多暗（0 = 平常；打倒黑龍之後 = 0）</summary>
    public static float Level
    {
        get
        {
            if (FinalGathering.Won) return 0f;
            int defeats = BossRematch.Cycles * 2 + (BossRematch.Step >= 1 ? 1 : 0);
            return MaxGloom * Mathf.Clamp01(defeats / (float)MaxDefeats);
        }
    }

    public static void Apply()
    {
        float k = Level;
        if (k <= 0f || FindAnyObjectByType<VillageGloom>() != null) return;
        var g = new GameObject("VillageGloom").AddComponent<VillageGloom>();
        g.Capture();
        g.Set(k);
    }

    Light sun;
    float sunBase, ambientBase, fogDensityBase, exposureBase = 1f, k;
    Color sunColorBase, ambientBaseColor, skyBase, equatorBase, groundBase, fogColorBase, tintBase;
    Material skyOriginal, skyCopy;
    bool lifting;

    void Capture()
    {
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { sunBase = sun.intensity; sunColorBase = sun.color; }
        ambientBase = RenderSettings.ambientIntensity;
        ambientBaseColor = RenderSettings.ambientLight;
        skyBase = RenderSettings.ambientSkyColor;
        equatorBase = RenderSettings.ambientEquatorColor;
        groundBase = RenderSettings.ambientGroundColor;
        fogColorBase = RenderSettings.fogColor;
        fogDensityBase = RenderSettings.fogDensity;
        skyOriginal = RenderSettings.skybox;
        if (skyOriginal != null)
        {
            skyCopy = new Material(skyOriginal) { name = skyOriginal.name + " (gloom)" };
            if (skyCopy.HasProperty("_Exposure")) exposureBase = skyCopy.GetFloat("_Exposure");
            if (skyCopy.HasProperty("_SkyTint")) tintBase = skyCopy.GetColor("_SkyTint");
            else if (skyCopy.HasProperty("_Tint")) tintBase = skyCopy.GetColor("_Tint");
            RenderSettings.skybox = skyCopy;
        }
    }

    void Set(float v)
    {
        k = v;
        Color grey = new Color(0.55f, 0.58f, 0.64f);
        if (sun != null)
        {
            sun.intensity = sunBase * (1f - k);
            sun.color = Color.Lerp(sunColorBase, sunColorBase * grey, k * 1.4f);
        }
        float amb = 1f - k * 0.75f;
        RenderSettings.ambientIntensity = ambientBase * amb;
        RenderSettings.ambientLight = ambientBaseColor * amb;
        RenderSettings.ambientSkyColor = skyBase * amb;
        RenderSettings.ambientEquatorColor = equatorBase * amb;
        RenderSettings.ambientGroundColor = groundBase * amb;
        // 霧：變成鉛灰色、濃一點
        RenderSettings.fogColor = Color.Lerp(fogColorBase, new Color(0.36f, 0.39f, 0.43f), k * 1.5f);
        RenderSettings.fogDensity = fogDensityBase * (1f + k * 0.9f);
        if (skyCopy != null)
        {
            if (skyCopy.HasProperty("_Exposure")) skyCopy.SetFloat("_Exposure", exposureBase * (1f - k * 0.85f));
            Color tint = Color.Lerp(tintBase, tintBase * new Color(0.6f, 0.62f, 0.66f), k * 1.5f);
            if (skyCopy.HasProperty("_SkyTint")) skyCopy.SetColor("_SkyTint", tint);
            else if (skyCopy.HasProperty("_Tint")) skyCopy.SetColor("_Tint", tint);
        }
    }

    void Update()
    {
        // 打倒黑龍、雨停了：天慢慢亮回來
        if (!lifting && FinalGathering.Won && VillageStorm.Instance == null) lifting = true;
        if (!lifting) return;
        Set(Mathf.MoveTowards(k, 0f, Time.unscaledDeltaTime * 0.15f));
        if (k <= 0f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        // 換場景（村子正在卸載）：光線設定跟著新場景走，不要蓋掉；只收掉複製的天空
        if (!gameObject.scene.isLoaded)
        {
            if (skyCopy != null) Destroy(skyCopy);
            return;
        }
        // 天亮回來
        if (sun != null) { sun.intensity = sunBase; sun.color = sunColorBase; }
        RenderSettings.ambientIntensity = ambientBase;
        RenderSettings.ambientLight = ambientBaseColor;
        RenderSettings.ambientSkyColor = skyBase;
        RenderSettings.ambientEquatorColor = equatorBase;
        RenderSettings.ambientGroundColor = groundBase;
        RenderSettings.fogColor = fogColorBase;
        RenderSettings.fogDensity = fogDensityBase;
        if (skyCopy != null)
        {
            if (RenderSettings.skybox == skyCopy) RenderSettings.skybox = skyOriginal;
            Destroy(skyCopy);
        }
    }
}
