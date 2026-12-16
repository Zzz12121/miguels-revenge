using UnityEngine;

/// <summary>
/// 最後一戰的法術特效（程式產生的粒子，不用素材包）：
///   HealMist  藥師的藥瓶砸開：一團往外翻滾的藥霧 + 往上飄的亮綠光點 + 地上一圈光環
///   Sparks    藥瓶打中敵人：炸開的火花（亮點拖著尾巴往四周噴、受重力落下）+ 一小團煙
///   InkSplash 道士的墨汁打中：墨點往外噴濺、地上留下一灘慢慢淡掉的墨
///   InkTrail  墨汁飛的時候拖著的墨線（掛在飛行物上）
///   Flame     黑龍噴的火（持續發射，Stop 收掉）
/// 粒子貼圖是程式畫的柔邊圓；材質用 URP 的 Particles/Unlit（加亮 / 半透明兩種）。
/// </summary>
public static class MagicVFX
{
    static Texture2D soft;
    static Material additive, alpha;

    static Texture2D Soft()
    {
        if (soft != null) return soft;
        const int S = 64;
        soft = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = new Vector2(x - S * 0.5f + 0.5f, y - S * 0.5f + 0.5f).magnitude / (S * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * S + x] = new Color(1f, 1f, 1f, a);
            }
        soft.SetPixels32(px);
        soft.Apply();
        return soft;
    }

    static Material Mat(bool add)
    {
        ref Material m = ref add ? ref additive : ref alpha;
        if (m != null) return m;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
        m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        m.mainTexture = Soft();
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Soft());
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)(add ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        m.SetInt("_ZWrite", 0);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", add ? 2f : 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3100;
        return m;
    }

    /// <summary>一個粒子系統：先停住、設好再播（Burst 或持續）</summary>
    static ParticleSystem Make(string name, Vector3 at, bool add, float life)
    {
        var go = new GameObject(name);
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Mat(add);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (life > 0f) Object.Destroy(go, life);
        return ps;
    }

    static void Burst(ParticleSystem ps, int count)
    {
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ps.Play();
    }

    static ParticleSystem.MinMaxGradient Fade(Color a, Color b)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a.a, 0.12f), new GradientAlphaKey(a.a * 0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    /// <summary>藥瓶砸開的藥霧：翻滾的霧、往上飄的光點、地上一圈光環</summary>
    public static void HealMist(Vector3 at, Color color)
    {
        var mist = Make("VFX_HealMist", at, false, 3f);
        var m = mist.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = -0.05f;
        var sh = mist.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.4f;
        var col = mist.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(new Color(color.r * 0.8f + 0.2f, color.g * 0.8f + 0.2f, color.b * 0.8f + 0.2f, 0.55f), new Color(0.7f, 0.8f, 0.7f, 0f));
        var size = mist.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
        var rot = mist.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
        Burst(mist, 18);

        var motes = Make("VFX_HealMotes", at, true, 3f);
        var mm = motes.main;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
        mm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.6f);
        mm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        mm.gravityModifier = -0.25f;
        var ms = motes.shape;
        ms.shapeType = ParticleSystemShapeType.Sphere;
        ms.radius = 0.8f;
        var mc = motes.colorOverLifetime;
        mc.enabled = true;
        mc.color = Fade(new Color(Mathf.Min(1f, color.r + 0.4f), 1f, Mathf.Min(1f, color.b + 0.4f), 1f), color);
        Burst(motes, 40);

        CombatVFX.Ring(at - Vector3.up * 0.6f, color, 2.2f);
    }

    /// <summary>藥瓶打中敵人：火花往四周噴、拖著尾巴受重力落下，加一小團煙</summary>
    public static void Sparks(Vector3 at, Color color)
    {
        var sp = Make("VFX_Sparks", at, true, 2.5f);
        var m = sp.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        m.gravityModifier = 1.2f;
        var sh = sp.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.15f;
        var col = sp.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(new Color(1f, 1f, 0.85f, 1f), color);
        var r = sp.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 1.5f;
        Burst(sp, 36);

        var smoke = Make("VFX_SparkSmoke", at, false, 2.5f);
        var sm = smoke.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        sm.gravityModifier = -0.1f;
        var ss = smoke.shape;
        ss.shapeType = ParticleSystemShapeType.Sphere;
        ss.radius = 0.3f;
        var sc = smoke.colorOverLifetime;
        sc.enabled = true;
        sc.color = Fade(new Color(color.r * 0.5f + 0.3f, color.g * 0.5f + 0.3f, color.b * 0.5f + 0.3f, 0.45f), new Color(0.5f, 0.5f, 0.5f, 0f));
        Burst(smoke, 10);
    }

    /// <summary>墨汁打中：墨點往外噴濺（受重力落下），一團散開的墨霧，地上留下一灘墨</summary>
    public static void InkSplash(Vector3 at, float scale = 1f)
    {
        var drops = Make("VFX_InkDrops", at, false, 2.5f);
        var m = drops.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(4f * scale, 9f * scale);
        m.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.25f * scale);
        m.startColor = new Color(0.03f, 0.03f, 0.05f, 0.95f);
        m.gravityModifier = 1.4f;
        var sh = drops.shape;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.2f;
        drops.transform.rotation = Quaternion.LookRotation(Vector3.up);
        var r = drops.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.05f;
        r.lengthScale = 1.2f;
        Burst(drops, 40);

        var cloud = Make("VFX_InkCloud", at, false, 3f);
        var cm = cloud.main;
        cm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        cm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.5f);
        cm.startSize = new ParticleSystem.MinMaxCurve(0.7f * scale, 1.5f * scale);
        cm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var cs = cloud.shape;
        cs.shapeType = ParticleSystemShapeType.Sphere;
        cs.radius = 0.3f * scale;
        var cc = cloud.colorOverLifetime;
        cc.enabled = true;
        cc.color = Fade(new Color(0.05f, 0.05f, 0.08f, 0.75f), new Color(0.2f, 0.2f, 0.25f, 0f));
        var sz = cloud.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
        Burst(cloud, 14);

        // 地上一灘墨（往下找地面）
        if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            WarningRing.Show(hit.point, 1.2f * scale, 3f, new Color(0.02f, 0.02f, 0.04f, 0.55f), new Color(0.02f, 0.02f, 0.04f, 0.4f), true);
    }

    /// <summary>飛行中的墨汁拖著墨線（掛在 target 底下，跟著它一起被刪掉）</summary>
    public static ParticleSystem InkTrail(Transform target, float size = 0.3f)
    {
        var ps = Make("VFX_InkTrail", target.position, false, 0f);
        ps.transform.SetParent(target, true);
        var m = ps.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.1f);
        m.startColor = new Color(0.04f, 0.04f, 0.06f, 0.85f);
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = size * 0.3f;
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.rateOverDistance = 14f;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
        ps.Play();
        return ps;
    }

    /// <summary>
    /// 黑龍的火：一直噴（Stop 收掉）。粒子從白黃 → 橘 → 暗紅 → 灰煙，越飛越大。
    /// reach = 噴多遠的倍數（1 = 大約 17 m）：速度、壽命各拉長一部分，粒子數照比例多，火才不會變稀
    /// </summary>
    public static ParticleSystem Flame(Transform parent, float reach = 1f)
    {
        reach = Mathf.Max(0.3f, reach);
        float speedK = Mathf.Sqrt(reach), lifeK = reach / speedK;
        var ps = Make("VFX_DragonFlame", parent.position, true, 0f);
        ps.transform.SetParent(parent, true);
        var m = ps.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f * lifeK, 0.85f * lifeK);
        m.startSpeed = new ParticleSystem.MinMaxCurve(18f * speedK, 26f * speedK);
        m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.maxParticles = Mathf.RoundToInt(600 * Mathf.Max(1f, lifeK));
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 11f;
        sh.radius = 0.35f;
        var e = ps.emission;
        e.rateOverTime = 160f * Mathf.Max(1f, lifeK);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.3f),
                          new GradientColorKey(new Color(0.7f, 0.15f, 0.05f), 0.7f), new GradientColorKey(new Color(0.25f, 0.22f, 0.2f), 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0.3f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 3.2f));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
        ps.Play();
        return ps;
    }
}
