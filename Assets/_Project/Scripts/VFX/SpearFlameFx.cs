using UnityEngine;

/// <summary>
/// 長槍著火（長槍大招「燃槍處刑」最後蓄力、刺下去那一段）：整支槍桿冒出往上竄的火舌、飛濺的火星，槍旁邊一盞閃爍的橘色點光。
/// 每幀跟著手上那支長槍（PlayerLoadout.SpearTip：槍尖的位置和方向）；Intensity 0~1 控制火的大小。
/// Stop() 停止冒火，已經冒出來的火燒完再自己刪掉。Burst() 在一個點炸開一團火（刺中的時候）。
/// 用程式產生的粒子（材質跟 AttackPotionBuff 的火一樣用 BossRageEffect 的柔邊圓點，這裡是疊加發光），不需要素材。
/// </summary>
[DefaultExecutionOrder(32060)]   // PlayerLoadout（32000）把槍放好之後才跟過去
public sealed class SpearFlameFx : MonoBehaviour
{
    public float Intensity;

    ParticleSystem fire, sparks;
    Light glow;
    bool stopping, burst;
    static Material additive;

    public static SpearFlameFx Create()
    {
        var go = new GameObject("SpearFlame");
        return go.AddComponent<SpearFlameFx>();
    }

    void Awake()
    {
        fire = Make("Fire", false);
        sparks = Make("Sparks", true);
        var lightGo = new GameObject("FlameLight");
        lightGo.transform.SetParent(transform, false);
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, .45f, .15f);
        glow.range = 4.5f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
    }

    void LateUpdate()
    {
        if (burst) return;   // 刺中炸開的那一團：不跟著槍、燈光自己淡掉
        float k = stopping ? 0f : Mathf.Clamp01(Intensity);
        if (!stopping && PlayerLoadout.SpearTip(out var tip, out var dir) && dir.sqrMagnitude > 1e-6f)
            // 箱子沿著槍桿（z = 槍指的方向）：從槍尖往後 2.2 m
            transform.SetPositionAndRotation(tip - dir * 1.1f, Quaternion.LookRotation(dir));
        var e1 = fire.emission; e1.rateOverTime = 320f * k;
        var e2 = sparks.emission; e2.rateOverTime = 45f * k;
        if (glow != null) glow.intensity = k <= 0f ? 0f : k * (2.2f + Mathf.PerlinNoise(Time.time * 11f, 0.3f) * 1.4f);
    }

    public void Stop()
    {
        if (stopping) return;
        stopping = true;
        fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(gameObject, 1.2f);
    }

    /// <summary>在 point 炸開一團火（往外噴、往上竄），燒完自己刪掉</summary>
    public static void Burst(Vector3 point, Vector3 dir, float radius)
    {
        var go = new GameObject("SpearFlameBurst");
        go.transform.SetPositionAndRotation(point, dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity);
        var holder = go.AddComponent<SpearFlameFx>();
        holder.stopping = holder.burst = true;   // 不跟著槍
        foreach (var ps in new[] { holder.fire, holder.sparks })
        {
            var main = ps.main;
            main.startSpeed = ps == holder.sparks ? new ParticleSystem.MinMaxCurve(4f, 9f) : new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = ps == holder.sparks ? new ParticleSystem.MinMaxCurve(.04f, .09f) : new ParticleSystem.MinMaxCurve(.35f, .8f);
            main.startLifetime = ps == holder.sparks ? new ParticleSystem.MinMaxCurve(.4f, .9f) : new ParticleSystem.MinMaxCurve(.35f, .7f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * .3f;
            shape.scale = Vector3.one;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(ps == holder.sparks ? 70 : 140)) });
            ps.Play();
        }
        holder.glow.intensity = 6f;
        holder.glow.range = radius * 3f;
        holder.StartCoroutine(holder.FadeLight(.45f));
        Destroy(go, 1.6f);
    }

    System.Collections.IEnumerator FadeLight(float seconds)
    {
        float from = glow.intensity;
        for (float t = 0f; t < seconds && glow != null; t += Time.deltaTime)
        {
            glow.intensity = from * (1f - t / seconds);
            yield return null;
        }
        if (glow != null) glow.intensity = 0f;
    }

    ParticleSystem Make(string name, bool isSparks)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // 槍揮動時火留在後面
        main.startLifetime = isSparks ? new ParticleSystem.MinMaxCurve(.3f, .7f) : new ParticleSystem.MinMaxCurve(.18f, .4f);
        main.startSpeed = isSparks ? new ParticleSystem.MinMaxCurve(1f, 3f) : new ParticleSystem.MinMaxCurve(.2f, .7f);
        main.startSize = isSparks ? new ParticleSystem.MinMaxCurve(.025f, .06f) : new ParticleSystem.MinMaxCurve(.12f, .3f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = isSparks ? -.15f : -.6f;   // 火往上竄
        main.maxParticles = isSparks ? 200 : 600;
        main.startColor = Color.white;

        var em = ps.emission;
        em.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(.09f, .09f, 2.2f);   // 細長，沿著槍桿

        // 火：白黃 → 橘 → 紅 → 消失；火星：亮橘 → 暗紅
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        if (isSparks)
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .8f, .4f), 0f), new GradientColorKey(new Color(1f, .35f, .08f), .5f), new GradientColorKey(new Color(.5f, .05f, .02f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.9f, .6f), new GradientAlphaKey(0f, 1f) });
        else
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .92f, .6f), 0f), new GradientColorKey(new Color(1f, .5f, .12f), .3f), new GradientColorKey(new Color(.85f, .12f, .04f), .7f), new GradientColorKey(new Color(.25f, .03f, .02f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .12f), new GradientAlphaKey(.5f, .6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, isSparks ? AnimationCurve.Linear(0f, 1f, 1f, .3f)
            : new AnimationCurve(new Keyframe(0f, .5f), new Keyframe(.25f, 1f), new Keyframe(1f, .15f)));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = isSparks ? .8f : .5f;
        noise.frequency = 1.6f;
        noise.scrollSpeed = 1.2f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;   // 火舌、火星拉長
        r.lengthScale = isSparks ? 3f : 1.8f;
        r.velocityScale = isSparks ? .05f : .12f;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        additive ??= BossRageEffect.CreateParticleMaterial(BossRageEffect.SoftDot(), true);
        r.sharedMaterial = additive;
        ps.Play();
        return ps;
    }
}
