using UnityEngine;

/// <summary>
/// 中毒（弓的大招五連爆裂箭命中時掛上）：持續 seconds 秒，每 0.5 秒扣一點血，敵人身上冒紅紫色的毒霧泡泡。
/// 再中一次會重新計時（不會疊好幾層）。
///   - EnemyHealth：TakeQuietDamage（不擊退、不打斷、不閃白）
///   - BossHealth：SetHealth（Boss 不會因為每跳一次毒就僵直）；無敵中不扣
///   - 其他敵人：每 1 秒用一般的 TakeDamage
/// </summary>
public sealed class ArrowPoison : MonoBehaviour
{
    IDamageable target;
    float until, dps, nextTick, nextFallbackTick;
    ParticleSystem mist;

    public static void Apply(IDamageable target, float dps, float seconds)
    {
        if (target == null || target.IsDead || dps <= 0f || !(target is Component c) || c == null) return;
        var p = c.GetComponent<ArrowPoison>();
        if (p == null) { p = c.gameObject.AddComponent<ArrowPoison>(); p.target = target; p.nextTick = Time.time + .5f; p.CreateMist(c.transform); }
        p.until = Time.time + seconds;
        p.dps = Mathf.Max(p.dps, dps);
        if (p.mist != null && !p.mist.isEmitting) p.mist.Play();
    }

    void Update()
    {
        if (target == null || !(target is Component c) || c == null || target.IsDead) { End(); return; }
        if (Time.time >= until) { End(); return; }
        if (Time.time < nextTick) return;
        nextTick += .5f;
        float amount = dps * .5f;
        if (target is EnemyHealth eh) eh.TakeQuietDamage(amount);
        else if (target is BossHealth bh) { if (!bh.Invulnerable && !bh.Untouchable) bh.SetHealth(bh.Health - amount * bh.DamageTakenMultiplier * bh.ArrowDamageMultiplier); }
        else if (Time.time >= nextFallbackTick)
        {
            nextFallbackTick = Time.time + 1f;
            target.TakeDamage(amount * 2f, c.transform.position + Vector3.up);
        }
    }

    void End()
    {
        if (mist != null)
        {
            mist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            mist.transform.SetParent(null, true);
            Destroy(mist.gameObject, 1.5f);
            mist = null;
        }
        Destroy(this);
    }

    void OnDestroy()
    {
        if (mist != null) Destroy(mist.gameObject);
    }

    static Material mistMat;

    /// <summary>身上一直冒出紅紫色的小毒泡、毒霧，往上飄、慢慢淡掉</summary>
    void CreateMist(Transform owner)
    {
        Bounds b = new Bounds(owner.position + Vector3.up, new Vector3(.8f, 1.8f, .8f));
        bool has = false;
        foreach (var col in owner.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger) continue;
            if (!has) { b = col.bounds; has = true; } else b.Encapsulate(col.bounds);
        }
        var go = new GameObject("VFX_PoisonMist");
        go.transform.SetParent(owner, false);
        go.transform.position = new Vector3(b.center.x, b.center.y, b.center.z);
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        mist = go.AddComponent<ParticleSystem>();
        mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = mist.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.3f, .9f);
        main.startSize = new ParticleSystem.MinMaxCurve(.12f, .32f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -.05f;
        main.maxParticles = 80;
        var g = new Gradient();
        g.mode = GradientMode.Fixed;
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, .25f, .55f), 0f), new GradientColorKey(new Color(.7f, .2f, 1f), .5f), new GradientColorKey(new Color(.85f, .1f, .35f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        var em = mist.emission; em.rateOverTime = 16f;
        var sh = mist.shape; sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(Mathf.Max(.4f, b.size.x * .8f), Mathf.Max(.4f, b.size.z * .8f), Mathf.Max(.6f, b.size.y * .8f));
        var col2 = mist.colorOverLifetime; col2.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.6f, .5f, .7f), 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.75f, .15f), new GradientAlphaKey(.45f, .6f), new GradientAlphaKey(0f, 1f) });
        col2.color = fade;
        var sz = mist.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .5f), new Keyframe(.4f, 1f), new Keyframe(1f, 1.6f)));
        var noise = mist.noise; noise.enabled = true; noise.strength = .3f; noise.frequency = .8f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        if (mistMat == null) mistMat = BossRageEffect.CreateParticleMaterial(BossRageEffect.SoftDot(), true);
        r.sharedMaterial = mistMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mist.Play();
    }
}
