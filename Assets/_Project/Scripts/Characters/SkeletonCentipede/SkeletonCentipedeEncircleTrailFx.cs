using UnityEngine;

/// <summary>
/// 百足駭骨「殘影圍殺」繞圈時腳下的煙（取代原本每 0.12 秒噴一團 50 顆大煙、把畫面蓋滿的 TailDust）：
///   - 路徑煙：跟原本同一張煙霧材質、同樣的白～深褐色，但只沿著跑過的路線貼地冒出來，
///     不往外炸、單顆大小有上限，所以只會在地上留下一圈煙，不會蓋住畫面
///   - 紅色火星：小顆、加亮，往上飄一點，跟紅色殘影同色系
///   - 塵霧（haze，繞圈才開）：很淡、很大、飄得比較高、停留比較久的半透明塵埃，繞幾圈之後圈內稍微霧濛濛的，
///     會干擾一點視線，但每顆只有 1～2 成不透明、數量上限 45，看得到 Boss 和自己
/// 兩個都是「跑多遠噴多少」（rateOverDistance），停下就不噴；世界座標模擬，所以會在身後拉出一條線。
/// 用法：Create(boss, 煙霧材質) → Emit(true/false, 腳下位置)。整個效果只有兩個 ParticleSystem，粒子上限合計約 180。
/// </summary>
public class SkeletonCentipedeEncircleTrailFx : MonoBehaviour
{
    ParticleSystem dust, embers, haze;
    bool withHaze;
    static Material dustMat, emberMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { dustMat = null; emberMat = null; }

    Material smokeMat;

    /// <param name="smokeMaterial">煙霧材質（沿用原本 TailDust 的那張）；null 就用內建的柔邊圓點</param>
    /// <param name="haze">要不要加塵霧（繞圈攻擊用；衝刺不用）</param>
    public static SkeletonCentipedeEncircleTrailFx Create(Transform owner, Material smokeMaterial = null, bool haze = false)
    {
        var go = new GameObject("SkeletonCentipede_EncircleTrail");
        go.transform.SetParent(owner, false);
        var fx = go.AddComponent<SkeletonCentipedeEncircleTrailFx>();
        fx.smokeMat = smokeMaterial;
        fx.withHaze = haze;
        fx.Build();
        return fx;
    }

    void Build()
    {
        var dot = BossRageEffect.SoftDot();
        if (dustMat == null) dustMat = BossRageEffect.CreateParticleMaterial(dot, false);
        if (emberMat == null) emberMat = BossRageEffect.CreateParticleMaterial(dot, true);

        dust = MakeSystem("PathSmoke", smokeMat != null ? smokeMat : dustMat, 120);
        {
            var m = dust.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .8f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // 跟原本 TailDust 一樣：白 ～ 深褐色之間隨機，只是淡一點
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, .55f), new Color(.255f, .143f, .106f, .5f));
            m.gravityModifier = -.03f;   // 慢慢往上飄一點點
            var e = dust.emission; e.rateOverDistance = 1.4f;
            var s = dust.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = .9f; s.rotation = new Vector3(-90f, 0f, 0f);
            var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .55f, 1f, 1.5f));
            var rot = dust.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);
            Fade(dust, new Color(.8f, .75f, .7f));
            dust.GetComponent<ParticleSystemRenderer>().maxParticleSize = .3f;   // 鏡頭靠近時單顆最多佔畫面三成高
        }

        embers = MakeSystem("Embers", emberMat, 60);
        {
            var m = embers.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .7f);
            m.startSize = new ParticleSystem.MinMaxCurve(.05f, .13f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(2.4f, .35f, .12f, 1f), new Color(2.6f, .9f, .25f, 1f));
            m.gravityModifier = .4f;
            var e = embers.emission; e.rateOverDistance = 1.6f;
            var s = embers.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 35f; s.radius = .5f; s.rotation = new Vector3(-90f, 0f, 0f);
            Fade(embers, new Color(1f, .5f, .3f));
            var r = embers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .06f; r.lengthScale = 1.5f;
        }
        if (withHaze)
        {
            haze = MakeSystem("Haze", smokeMat != null ? smokeMat : dustMat, 45);
            var m = haze.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(4f, 7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(.3f, 1f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(.82f, .78f, .72f, .16f), new Color(.5f, .42f, .36f, .12f));
            m.gravityModifier = -.02f;
            var e = haze.emission; e.rateOverDistance = .35f;
            var s = haze.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = 1.5f; s.rotation = new Vector3(-90f, 0f, 0f);
            s.position = new Vector3(0f, 1.2f, 0f);   // 從比較高的地方冒，飄在腰到頭的高度
            var sz = haze.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1.4f));
            var rot = haze.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.25f, .25f);
            Fade(haze, new Color(.9f, .88f, .85f));
            haze.GetComponent<ParticleSystemRenderer>().maxParticleSize = .7f;   // 很淡，可以大一點
        }
        Emit(false, transform.position);
    }

    ParticleSystem MakeSystem(string name, Material mat, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.loop = true; m.playOnAwake = false; m.maxParticles = max;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = ps.emission; e.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = .25f;   // 鏡頭貼很近也不會一顆蓋掉半個畫面
        return ps;
    }

    static void Fade(ParticleSystem ps, Color endTint)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(endTint, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(.6f, .5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    /// <summary>開 / 關噴粒子；ground = 腳下地面的位置（每幀更新）。關掉後已經噴出的會自然淡完</summary>
    public void Emit(bool on, Vector3 ground)
    {
        transform.position = ground + Vector3.up * .05f;
        transform.rotation = Quaternion.identity;
        foreach (var ps in new[] { dust, embers, haze })
        {
            if (ps == null) continue;
            if (on && !ps.isEmitting) ps.Play(true);
            else if (!on && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
