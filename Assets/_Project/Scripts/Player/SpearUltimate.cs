using System.Collections;
using UnityEngine;

/// <summary>
/// 長槍大招「燃槍處刑」：拿長槍時，技能條的大招（按住 1 蓄力、左鍵點敵人；虛空連斬）換成這招（VoidRendSpearHandoff.cs 接過來），
/// 只要 7 成技能條（SkillGauge.SpearCost）。
///   1. 架槍：蓄力放開，原地退半步、槍舉過右肩、左手指著敵人；再往後拉滿（身體往後仰、往右扭、腿往下沉）
///   2. 擲槍：踏步、轉身、甩手奮力丟出去，插進敵人（ultThrowDamage）→ 敵人暈眩 ultStunSeconds 秒（借虛空連斬的 HoldVictim 定住、頭上冒紅電）
///   3. 飛踢：微蹲、跳過去，空中右腳從右邊往左橫掃踢在槍尾上（ultKickDamage），插著的槍被踢得左右晃
///   4. 取槍：反彈回來抓住槍尾，落地時順著原路拔出來（噴紅色）
///   5. 燃槍：右手單手把槍舉高、往後拉蓄力，整支槍燒起來（SpearFlameFx）
///   6. 處刑：往前踏一步，往下全力刺進敵人的中心（ultFinishDamage），火團炸開；拔出來、火熄掉，收回架式
/// 傷害經過虛空連斬（SkillDamageCap 的強敵上限、書法戰的閃避判定），整段無敵；特效的基底色是紅色。
/// </summary>
public sealed partial class SpearArts
{
    [Header("長槍大招「燃槍處刑」（技能條 7 成）")]
    [Tooltip("架槍瞄準")]
    public float aimSeconds = .22f;
    [Tooltip("往後拉滿（蓄力）")]
    public float drawSeconds = .16f;
    [Tooltip("出手（踏步、甩手往前丟）")]
    public float releaseSeconds = .09f;
    [Tooltip("槍飛出去的速度（m/s）：飛行時間照距離算，最短 0.08、最長 0.3 秒")]
    public float throwSpeed = 42f;
    public float ultThrowDamage = 1100f;
    public float ultKickDamage = 700f;
    [Tooltip("插中的敵人暈眩幾秒（從插中算起）")]
    public float ultStunSeconds = 3f;
    [Tooltip("微蹲、跳過去、橫掃、反彈抓槍、拔槍")]
    public float crouchSeconds = .1f, leapSeconds = .26f, kickSeconds = .1f, reboundSeconds = .18f, yankSeconds = .26f, recoverSeconds = .22f;
    [Tooltip("單手把槍舉高、往後拉；蓄力（槍燒起來）；往下刺；刺著停一下；拔出來")]
    public float raiseSeconds = .26f, burnSeconds = .4f, stabSeconds = .1f, impaleSeconds = .22f, retractSeconds = .26f;
    [Tooltip("最後往下刺進中心")]
    public float ultFinishDamage = 1800f;

    // 擲槍：右手握在離槍尖多遠（槍的重心附近）；反彈抓槍：右 / 左手離槍尖多遠（槍長 2.79 m）
    const float JavelinGrip = 1.45f, GrabRight = 2.45f, GrabLeft = 1.98f;
    // 槍被踢進去多深；被踢得左右晃幾度
    const float KickPush = .3f, KickWobble = 16f;
    // 單手舉槍：右手握在離槍尖多遠
    const float RaiseGrip = 1.75f;

    SpearFlameFx flame;   // 燒起來的槍（招式中斷時 Cleanup 熄掉）

    void StopFlame()
    {
        if (flame != null) flame.Stop();
        flame = null;
    }

    VoidRendSkillDemo ultSkill;   // 誰放的：傷害、定住敵人都交給它（技能條它已經扣了）
    System.Action finisherHit;    // 最後一戰的最後一擊（PlayFinisher）：最後往下刺的那一下呼叫它，前面幾下不算傷害

    /// <summary>擲出去的槍插中敵人的那一下（FinalGathering：黑龍飛在天上時只有箭、擲槍打得到）</summary>
    public static bool ThrownHit { get; private set; }

    /// <summary>
    /// 最後一戰的最後一擊（FinalGathering.Finisher）：對 target（龍頭前的記號）放燃槍處刑——不用技能條、不定住，
    /// 最後往下刺的那一下呼叫 onFinish（龍倒下）。現在放不了回傳 false
    /// </summary>
    public bool PlayFinisher(Transform target, IDamageable mark, System.Action onFinish)
    {
        if (!isActiveAndEnabled || !Active || Playing || motor == null || health == null || health.IsDead || target == null || mark == null) return false;
        finisherHit = onFinish;   // 招式中斷（Cleanup）會清掉
        StartCoroutine(Ultimate(target, mark, null));
        return true;
    }

    /// <summary>現在可以放長槍大招嗎（拿長槍、沒在出別的招、目標活著）</summary>
    public bool CanUltimate(Transform target)
    {
        if (!isActiveAndEnabled || !Active || Playing || motor == null || health == null || health.IsDead) return false;
        var d = target != null ? target.GetComponentInParent<IDamageable>() : null;
        return d != null && !d.IsDead && !BossHealth.IsUntouchable(d) && d is Component c && c != null;
    }

    /// <summary>VoidRendSkillDemo 出招時呼叫（技能條已經扣了、傷害上限已經開始算）</summary>
    public void StartUltimate(Transform target, VoidRendSkillDemo skill)
    {
        var d = target.GetComponentInParent<IDamageable>();
        StartCoroutine(Ultimate(((Component)d).transform, d, skill));
    }

    float UltDamage(Transform enemy, IDamageable d, float amount, Vector3 point) =>
        ultSkill != null && !TargetGone(enemy, d) ? ultSkill.SpearUltimateDamage(d, amount, point) : 0f;

    IEnumerator Ultimate(Transform target, IDamageable damageable, VoidRendSkillDemo skill)
    {
        Begin(Move.Ultimate);
        ultSkill = skill;
        try
        {
            Vector3 dir = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            dir.Normalize();
            float enemyRadius = Radius(target, out float enemyTop);
            float ground = GroundY(transform.position, out float gy) ? gy : transform.position.y - groundOffset;
            float feet = LandingGround(target.position, target, ground);
            float height = Mathf.Clamp(enemyTop - feet, .6f, 4f);
            var dragon = target.GetComponentInParent<VillageBlackDragon>();
            // 飛在天上的黑龍：瞄準牠的背（一般敵人：腳下往上一點）
            Vector3 Aim() => dragon != null && !dragon.Grounded ? dragon.AimPoint : AimPoint(target, feet, height);
            Vector3 aim = Aim();
            Transform tip = Tip;

            // ── 1. 架槍：原地退半步、槍舉過右肩（標槍的架式）、左手指著敵人 ──
            Play("Idle", .05f);
            GameAudio.Play("SFX/Magic/power_up", transform.position, .7f, 1.1f, .05f, 1f, 30f);
            GameAudio.Play("SFX/RPG/clothBelt2", transform.position, .8f, .9f, .05f, 1f, 20f);
            CombatVFX.Ring(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, Red, 1.3f);
            Vector3 from = transform.position, step = from - dir * .3f;
            Vector3 throwDir = dir, grip = ShoulderR;
            for (float t = 0f; t < aimSeconds; t += Time.deltaTime)
            {
                if (TargetGone(target, damageable)) yield break;
                float u = Mathf.Clamp01(t / aimSeconds);
                MoveOnGround(Vector3.Lerp(from, step, 1f - (1f - u) * (1f - u)));
                FaceTo(target.position);
                aim = Aim();
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f));
                throwDir = (aim - ShoulderR).normalized;
                Vector3 carry = (throwDir + Vector3.up * .18f).normalized;   // 舉著的時候槍尖稍微朝上
                grip = ShoulderR + Vector3.up * .16f - transform.forward * .3f * k + transform.right * .06f;
                Loose(k, grip + carry * JavelinGrip, carry, rightGrab: 1f, rightAt: JavelinGrip);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose
                {
                    leftW = .9f * k, left = ShoulderL + throwDir * .5f + Vector3.up * .04f,
                    twist = 16f * k, lean = -5f * k,
                };
                if (pose != null) { pose.arch = .35f * k; pose.strike = 0f; }
                if (model != null) model.localPosition = modelPos + Vector3.down * (.08f * k);
                if (tip != null && Time.frameCount % 2 == 0) CombatVFX.Puff(tip.position, Random.onUnitSphere, new Color(1f, .3f, .2f, .7f), true);
                if (tip != null && Time.frameCount % 5 == 0) ElectricFx.Play(ElectricFx.Branch, tip.position, 1.1f, Red, 40f, tip, throwDir);
                PadRumble.Pulse(.2f + .4f * u, .1f + .3f * u, .06f);
                yield return null;
            }

            // ── 2. 往後拉滿：槍再往後、往下收，槍尖朝上，身體往後仰、胸口往右扭，腿往下沉（紅光往槍尖聚） ──
            GameAudio.Play("SFX/RPG/clothBelt2", transform.position, .9f, .8f, .05f, 1f, 20f);
            Vector3 drawFrom = transform.position, drawTo = from - dir * .5f;
            for (float t = 0f; t < drawSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / drawSeconds);
                float e = Mathf.SmoothStep(0f, 1f, u);
                MoveOnGround(Vector3.Lerp(drawFrom, drawTo, e));
                FaceTo(target.position);
                aim = Aim();
                throwDir = (aim - ShoulderR).normalized;
                Vector3 carry = (throwDir + Vector3.up * (.18f + .14f * e)).normalized;
                grip = ShoulderR + Vector3.up * (.16f - .06f * e) - transform.forward * (.3f + .32f * e) + transform.right * (.06f + .1f * e);
                Loose(1f, grip + carry * JavelinGrip, carry, rightGrab: 1f, rightAt: JavelinGrip);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose
                {
                    leftW = .9f, left = ShoulderL + throwDir * (.5f + .12f * e) + Vector3.up * (.04f + .06f * e),
                    twist = Mathf.Lerp(16f, 34f, e), lean = Mathf.Lerp(-5f, -15f, e),
                };
                if (pose != null) { pose.arch = Mathf.Lerp(.35f, .6f, e); pose.strike = 0f; }
                if (model != null) model.localPosition = modelPos + Vector3.down * Mathf.Lerp(.08f, .15f, e);
                if (tip != null)
                {
                    var o = Random.onUnitSphere * .6f;
                    CombatVFX.Puff(tip.position + o, -o, new Color(1f, .25f, .15f, .8f), true);
                    if (Time.frameCount % 3 == 0) ElectricFx.Play(ElectricFx.Branch, tip.position, 1.2f, Red, 44f, tip, throwDir);
                }
                PadRumble.Pulse(.5f + .4f * u, .4f + .3f * u, .06f);
                yield return null;
            }

            // ── 3. 出手：往前踏一大步、胸口從右甩到左、上身往前壓，右手從後面整個甩到前面放開 ──
            GameAudio.Play("SFX/Gen/swing_whoosh_3", transform.position, 1f, 1.05f, .05f, 1f, 25f);
            GameAudio.Play("SFX/Gen/swing_whoosh_2", transform.position, .8f, .8f, .05f, 1f, 25f);
            Vector3 back = grip, stepFrom = transform.position, stepTo = from + dir * .25f;
            for (float t = 0f; t < releaseSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / releaseSeconds);
                float e = u * u;   // 越甩越快
                MoveOnGround(Vector3.Lerp(stepFrom, stepTo, 1f - (1f - u) * (1f - u)));
                aim = Aim();
                throwDir = (aim - ShoulderR).normalized;
                Vector3 front = ShoulderR + throwDir * .55f + Vector3.up * .02f;
                grip = Vector3.Lerp(back, front, e) + Vector3.up * (.18f * Mathf.Sin(u * Mathf.PI));   // 從肩膀上方甩過去
                Vector3 d = Vector3.Slerp((throwDir + Vector3.up * .32f).normalized, throwDir, e);
                Loose(1f, grip + d * JavelinGrip, d, rightGrab: 1f, rightAt: JavelinGrip);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose
                {
                    leftW = .9f * (1f - u), left = ShoulderL - transform.forward * .25f - Vector3.up * .3f,
                    twist = Mathf.Lerp(34f, -28f, e), lean = Mathf.Lerp(-15f, 16f, e),
                };
                if (pose != null) { pose.arch = .6f * (1f - e); pose.strike = .5f * e; }
                if (model != null) model.localPosition = modelPos + Vector3.down * (.15f * (1f - u));
                Ghosts(.18f);
                PadRumble.Pulse(.9f, .7f, .05f);
                yield return null;
            }
            ThirdPersonCamera.ShakeMain(.12f, .12f);

            // ── 4. 槍飛出去，插進敵人（穿過去一點） ──
            Vector3 start = grip + throwDir * JavelinGrip;
            float flight = Mathf.Clamp(Vector3.Distance(start, aim) / Mathf.Max(5f, throwSpeed), .08f, .3f);
            if (tip != null) tipTrail = CombatVFX.Trail(tip, RedHot, .2f);
            Vector3 tipNow = start, dirNow = throwDir;
            float nextStreak = 0f;
            for (float t = 0f; t < flight; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / flight);
                if (!TargetGone(target, damageable)) aim = Aim();
                Vector3 end = aim + (aim - start).normalized * (enemyRadius * .5f + .35f);
                Vector3 mid = Vector3.Lerp(start, end, .5f) + Vector3.up * Vector3.Distance(start, end) * .04f;
                tipNow = Bezier(start, mid, end, u);
                dirNow = BezierTangent(start, mid, end, u).normalized;
                Loose(1f, tipNow, dirNow);
                // 右手甩到底慢慢放下
                PlayerLoadout.Fists = new PlayerLoadout.FistPose { rightW = 1f - u, right = ShoulderR + throwDir * .55f - Vector3.up * .25f, curl = .6f, twist = -28f * (1f - u), lean = 16f * (1f - u) };
                if (t >= nextStreak) { nextStreak = t + .035f; ElectricFx.Play(ElectricFx.Streak, tipNow - dirNow * .9f, 2.4f, Red, 44f, null, dirNow); }
                yield return null;
            }
            {
                Vector3 end = aim + (aim - start).normalized * (enemyRadius * .5f + .35f);
                dirNow = (end - start).normalized;
                tipNow = end;
                Loose(1f, tipNow, dirNow);
            }
            CombatVFX.EndTrail(tipTrail); tipTrail = null;

            // 插中：傷害、暈眩（從這一刻算 ultStunSeconds 秒）
            bool alive = !TargetGone(target, damageable);
            Vector3 tipOffset = alive ? tipNow - target.position : Vector3.zero;
            if (alive)
            {
                ThrownHit = true;
                try { UltDamage(target, damageable, ultThrowDamage, aim); }
                finally { ThrownHit = false; }
                if (!TargetGone(target, damageable) && finisherHit == null) Hold(skill, target, damageable, ultStunSeconds);
            }
            ThrowBurst(aim, dirNow, feet);

            // 黑龍在天上被插中：暈眩、摔下來（槍插在身上跟著掉），落地之後才跳過去飛踢；槍改插在牠身體下半（跟地上的敵人一樣高）
            if (dragon != null && alive && !dragon.Grounded)
            {
                Play("Idle", .1f);
                for (float t = 0f; t < 3f && !dragon.Grounded && !TargetGone(target, damageable); t += Time.deltaTime)
                {
                    Loose(1f, target.position + tipOffset, dirNow);
                    FaceTo(target.position);
                    PlayerLoadout.Fists = default;
                    yield return null;
                }
                feet = LandingGround(target.position, target, ground);
                aim = AimPoint(target, feet, height);
                dirNow = FlatOr(aim - transform.position, dir);
                tipNow = aim + dirNow * (enemyRadius * .5f + .35f);
                tipOffset = tipNow - target.position;
                Loose(1f, tipNow, dirNow);
            }

            // 插著的槍跟著敵人（暈眩中不會動；敵人倒了 / 不見了：停在最後的地方）；被橫掃踢中後繞著插進去的地方左右晃
            Vector3 lastTip = tipNow, lastDir = dirNow;
            float wobbleAt = float.NegativeInfinity;
            void Stuck(out Vector3 tp, out Vector3 dr)
            {
                if (alive && !TargetGone(target, damageable)) lastTip = target.position + tipOffset;
                tp = lastTip;
                float wt = Time.time - wobbleAt;
                dr = wt >= 0f && wt < .7f ? Quaternion.AngleAxis(KickWobble * Mathf.Exp(-wt * 6f) * Mathf.Sin(wt * 42f), Vector3.up) * lastDir : lastDir;
            }

            // ── 5. 微蹲：腿往下沉、手收在胸前 ──
            Play("Land", .05f);
            {
                Stuck(out var tp0, out var dr0);
                Vector3 look = FlatOr(dr0, dir);
                for (float t = 0f; t < crouchSeconds; t += Time.deltaTime)
                {
                    float u = Mathf.Clamp01(t / crouchSeconds);
                    float k = Mathf.SmoothStep(0f, 1f, u);
                    FaceDir(look);
                    PlayerLoadout.Fists = new PlayerLoadout.FistPose { rightW = k, leftW = k, curl = k, right = Guard(true), left = Guard(false), lean = 10f * k };
                    if (model != null) model.localPosition = modelPos + Vector3.down * (.2f * k);
                    yield return null;
                }
            }

            // ── 6. 跳過去：落到槍尾的右後方，身體往右扭、右腳往右邊收起來（膝蓋朝外） ──
            Play("Jump", .05f);
            GameAudio.Play("SFX/Gen/jump_whoosh_1", transform.position, .9f, 1.05f, .05f, 1f, 25f);
            CombatVFX.Ring(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, Red, 1f);
            for (int i = 0; i < 4; i++) CombatVFX.Puff(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward + Vector3.up * .5f, RedDust);
            Vector3 leapFrom = transform.position;
            float nextGhost = 0f;
            for (float t = 0f; t < leapSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / leapSeconds);
                Stuck(out var tp, out var dr);
                Vector3 flatD = FlatOr(dr, dir);
                transform.position = Vector3.Lerp(leapFrom, SweepRoot(tp, dr, flatD, ground), Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * .7f);
                float k = Mathf.SmoothStep(0f, 1f, u);
                FaceDir(Quaternion.AngleAxis(30f * k, Vector3.up) * flatD);   // 往右轉過去，等一下橫掃時轉回來
                PlayerLoadout.Fists = new PlayerLoadout.FistPose
                {
                    kickW = k, kick = SweepFoot(tp, dr, flatD, 0f), kickKnee = Hip() + transform.right * .6f + Vector3.up * .5f,
                    rightW = .7f * k + (1f - k), right = Vector3.Lerp(Guard(true), ShoulderR + transform.right * .3f - Vector3.up * .25f, k),
                    leftW = .7f * k + (1f - k), left = Vector3.Lerp(Guard(false), ShoulderL + transform.forward * .2f - transform.right * .15f, k),
                    curl = 1f, twist = 20f * k, lean = 10f * (1f - k),
                };
                if (pose != null) { pose.arch = .3f * k; pose.strike = 0f; }
                if (model != null) model.localPosition = modelPos + Vector3.down * (.2f * (1f - Mathf.Clamp01(u * 4f)));
                if (t >= nextGhost) { nextGhost = t + .06f; Ghosts(.2f); }
                yield return null;
            }

            // ── 7. 橫掃：右腳從右邊繞一大圈往左掃，掃在槍尾上；身體跟著從右轉到左 ──
            GameAudio.Play("SFX/Gen/swing_whoosh_1", transform.position, 1f, .8f, .05f, 1f, 25f);
            Vector3 sweepFrom = transform.position;
            for (float t = 0f; t < kickSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / kickSeconds);
                float e = u * u;   // 越掃越快
                Stuck(out var tp, out var dr);
                Vector3 flatD = FlatOr(dr, dir);
                transform.position = Vector3.Lerp(sweepFrom, SweepRoot(tp, dr, flatD, ground), u);
                FaceDir(Quaternion.AngleAxis(Mathf.Lerp(30f, -15f, e), Vector3.up) * flatD);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose
                {
                    kickW = 1f, kick = SweepFoot(tp, dr, flatD, e), kickKnee = Hip() + transform.right * .5f + Vector3.up * .6f,
                    rightW = .7f, right = ShoulderR + transform.right * .3f - Vector3.up * .25f,
                    leftW = .7f, left = ShoulderL + transform.forward * .2f - transform.right * .15f,
                    curl = 1f, twist = Mathf.Lerp(20f, -25f, e), lean = -8f * e,
                };
                Ghosts(.2f);
                yield return null;
            }
            Stuck(out var hitTip, out var hitDir);
            {
                Vector3 butt = hitTip - hitDir * PlayerLoadout.SpearLength;
                // 槍被踢進去一點，整支繞著插進去的地方往旁邊晃
                lastTip = hitTip + hitDir * KickPush;
                tipOffset += hitDir * KickPush;
                wobbleAt = Time.time;
                Loose(1f, lastTip, hitDir);
                UltDamage(target, damageable, ultKickDamage, aim);
                KickBurst(butt, hitDir, aim);
                CombatVFX.Slash(butt, -transform.right, RedHot);   // 腳掃過去的那一道
            }

            // ── 8. 掃過去之後收腿、身體轉回來，雙手抓住槍尾 ──
            Vector3 reboundFrom = transform.position;
            for (float t = 0f; t < reboundSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / reboundSeconds);
                Stuck(out var tp, out var dr);
                Vector3 flatD = FlatOr(dr, dir);
                Vector3 grabRoot = GrabRoot(tp, dr, flatD, ground);
                transform.position = Vector3.Lerp(reboundFrom, grabRoot, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * .2f);
                FaceDir(Quaternion.AngleAxis(-15f * (1f - Mathf.SmoothStep(0f, 1f, u)), Vector3.up) * flatD);
                float g = Mathf.SmoothStep(0f, 1f, (u - .3f) / .7f);
                Loose(1f, tp, dr, g, GrabRight, g, GrabLeft);
                float leg = 1f - Mathf.SmoothStep(0f, 1f, u);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose
                {
                    // 腳順勢再往左掃一點，然後放下
                    kickW = leg, kick = SweepFoot(tp, dr, flatD, 1f + .25f * Mathf.Clamp01(u * 3f)), kickKnee = Hip() + transform.right * .5f + Vector3.up * .6f,
                    twist = -25f * leg, lean = -8f * leg,
                };
                if (pose != null) pose.arch = .3f * leg;
                yield return null;
            }
            PlayerLoadout.Fists = default;

            // ── 9. 落地、順著原路拔出來（右手握著，左手後半段放開） ──
            Play("Fall", .05f);
            GameAudio.Play("SFX/RPG/drawKnife3", transform.position, 1f, .85f, .05f, 1f, 25f);
            Stuck(out var yankTip, out var yankDir);
            Vector3 center = TargetGone(target, damageable) ? aim : AimPoint(target, feet, height);
            float depth = Mathf.Max(0f, Vector3.Dot(yankTip - center, yankDir));   // 槍尖穿過敵人中心多遠
            float pullOut = Mathf.Max(.6f, depth + enemyRadius) + .3f;
            Vector3 yankFrom = transform.position;
            Vector3 flatY = FlatOr(yankDir, dir);
            Vector3 yankTo = yankFrom - flatY * .6f;
            yankTo.y = (GroundY(yankTo, out float gYank) ? gYank : ground) + groundOffset;
            yankTo = ClearBack(yankTo, -flatY);
            bool sprayed = false;
            Vector3 heldTip = yankTip, heldDir = yankDir;
            for (float t = 0f; t < yankSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / yankSeconds);
                float o = 1f - (1f - u) * (1f - u);
                transform.position = Vector3.Lerp(yankFrom, yankTo, Mathf.SmoothStep(0f, 1f, u));
                FaceDir(flatY);
                heldTip = yankTip - yankDir * pullOut * o;
                float left = 1f - Mathf.SmoothStep(0f, 1f, (u - .55f) / .45f);
                Loose(1f, heldTip, yankDir, 1f, GrabRight, left, GrabLeft);
                if (!sprayed && pullOut * o > depth + enemyRadius * .5f)
                {
                    sprayed = true;
                    Vector3 exit = yankTip - yankDir * (depth + enemyRadius);
                    CombatVFX.Impact(exit, RedDeep);
                    for (int i = 0; i < 5; i++) CombatVFX.Puff(exit, (-yankDir + Random.insideUnitSphere * .6f).normalized, new Color(.85f, .1f, .08f, .75f), true);
                    GameAudio.Play("SFX/RPG/knifeSlice2", exit, .9f, 1.1f, .05f, 1f, 30f);
                }
                yield return null;
            }
            transform.position = yankTo;
            Play("Land", .05f);
            GameAudio.Play("SFX/Gen/jump_land_2", transform.position, .8f, 1f, .05f, 1f, 20f);

            // 單手舉高的姿勢：右手在右肩上方、往後拉（back 0~1 拉多遠），槍從手往敵人的中心指（槍尖朝前下方）
            Vector3 RaisedGrip(float back) => ShoulderR + Vector3.up * (.42f + .1f * back) - transform.forward * (.15f + .3f * back) + transform.right * .06f;
            Vector3 LeftPoint() => ShoulderL + (center - ShoulderL).normalized * .5f + Vector3.up * .02f;

            // ── 10. 右手單手把槍舉高：槍從手上的位置轉過去，手滑到槍桿中段；槍開始燒起來 ──
            flame = SpearFlameFx.Create();
            GameAudio.Play("SFX/Magic/power_up", transform.position, .9f, .75f, .05f, 1f, 30f);
            GameAudio.Play("SFX/Gen/swing_whoosh_1", transform.position, .7f, .7f, .05f, 1f, 25f);
            Vector3 raiseFromTip = heldTip, raiseFromDir = heldDir;
            for (float t = 0f; t < raiseSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / raiseSeconds);
                float e = Mathf.SmoothStep(0f, 1f, u);
                FaceTo(center);
                Vector3 hold = RaisedGrip(0f);
                Vector3 d = (center - hold).normalized;
                Vector3 tp = Vector3.Lerp(raiseFromTip, hold + d * RaiseGrip, e);
                Vector3 dr = Vector3.Slerp(raiseFromDir, d, e);
                Loose(1f, tp, dr, 1f, Mathf.Lerp(GrabRight, RaiseGrip, e));
                PlayerLoadout.Fists = new PlayerLoadout.FistPose { leftW = .85f * e, left = LeftPoint(), twist = 14f * e, lean = -6f * e };
                if (pose != null) { pose.arch = .3f * e; pose.strike = 0f; }
                flame.Intensity = .55f * e;
                yield return null;
            }

            // ── 11. 蓄力：再往後拉滿，身體往後仰、往右扭、腿往下沉，火越燒越旺 ──
            float nextCrackle = 0f;
            for (float t = 0f; t < burnSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / burnSeconds);
                float e = Mathf.SmoothStep(0f, 1f, u);
                FaceTo(center);
                Vector3 hold = RaisedGrip(e) + Random.insideUnitSphere * (.012f * e);   // 握得發抖
                Vector3 d = (center - hold).normalized;
                Loose(1f, hold + d * RaiseGrip, d, 1f, RaiseGrip);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose { leftW = .85f, left = LeftPoint(), twist = Mathf.Lerp(14f, 28f, e), lean = Mathf.Lerp(-6f, -14f, e) };
                if (pose != null) pose.arch = Mathf.Lerp(.3f, .55f, e);
                if (model != null) model.localPosition = modelPos + Vector3.down * (.12f * e);
                flame.Intensity = Mathf.Lerp(.55f, 1f, e);
                if (t >= nextCrackle)
                {
                    nextCrackle = t + .09f;
                    Vector3 along = hold + d * Random.Range(.3f, RaiseGrip);
                    CombatVFX.Puff(along, Vector3.up + Random.insideUnitSphere * .4f, new Color(1f, .45f, .12f, .8f), true);
                    if (Random.value < .4f) ElectricFx.Play(ElectricFx.Branch, along, 1f, RedHot, 40f, null, d);
                }
                PadRumble.Pulse(.4f + .5f * u, .3f + .5f * u, .06f);
                yield return null;
            }

            // ── 12. 處刑：往前踏一步，往下全力刺進敵人的中心 ──
            GameAudio.Play("SFX/Gen/swing_whoosh_3", transform.position, 1f, .8f, .05f, 1f, 25f);
            Vector3 centerFlat = new Vector3(center.x, transform.position.y, center.z);
            Vector3 lungeFrom = transform.position;
            Vector3 lungeTo = centerFlat - dir * Mathf.Max(enemyRadius + .45f, 1.7f);
            if (Vector3.Dot(lungeTo - lungeFrom, dir) < 0f) lungeTo = lungeFrom;   // 已經夠近：不往後退
            lungeTo = ClearBack(lungeTo, -dir);
            Vector3 stabFromTip = Vector3.zero, stabFromDir = dir;
            {
                Vector3 hold = RaisedGrip(1f), d = (center - hold).normalized;
                stabFromTip = hold + d * RaiseGrip; stabFromDir = d;
            }
            Vector3 stabDir = stabFromDir, stabTip = center;
            for (float t = 0f; t < stabSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / stabSeconds);
                float e = u * u;   // 越刺越快
                MoveOnGround(Vector3.Lerp(lungeFrom, lungeTo, 1f - (1f - u) * (1f - u)));
                FaceTo(center);
                // 槍尖最後在中心再往裡 enemyRadius * 0.5 + 0.3 m；方向從肩膀往下指過去
                stabDir = (center - (ShoulderR + Vector3.up * .2f)).normalized;
                stabTip = center + stabDir * (enemyRadius * .5f + .3f);
                Loose(1f, Vector3.Lerp(stabFromTip, stabTip, e), Vector3.Slerp(stabFromDir, stabDir, e).normalized, 1f, RaiseGrip);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose { leftW = .85f * (1f - u), left = ShoulderL - transform.forward * .25f - Vector3.up * .3f, twist = Mathf.Lerp(28f, -22f, e), lean = Mathf.Lerp(-14f, 20f, e) };
                if (pose != null) { pose.arch = .55f * (1f - e); pose.strike = .6f * e; }
                if (model != null) model.localPosition = modelPos + Vector3.down * (.12f * (1f - u));
                Ghosts(.2f);
                yield return null;
            }
            Loose(1f, stabTip, stabDir, 1f, RaiseGrip);
            if (finisherHit != null) { var hit = finisherHit; finisherHit = null; hit(); }
            else UltDamage(target, damageable, ultFinishDamage, center);
            BurnBurst(center, stabDir);

            // ── 13. 刺著停一下（火燒著敵人） ──
            for (float t = 0f; t < impaleSeconds; t += Time.deltaTime)
            {
                Loose(1f, stabTip, stabDir, 1f, RaiseGrip);
                if (Time.frameCount % 3 == 0) CombatVFX.Puff(center + Random.insideUnitSphere * .3f, Vector3.up, new Color(1f, .4f, .1f, .8f), true);
                yield return null;
            }

            // ── 14. 拔出來，火熄掉，槍收回雙手的架式 ──
            StopFlame();
            GameAudio.Play("SFX/RPG/knifeSlice2", center, .8f, .9f, .05f, 1f, 30f);
            Vector3 ready = (dir - Vector3.up * .05f).normalized;
            Vector3 backFrom = transform.position, backTo = backFrom - dir * .35f;
            for (float t = 0f; t < retractSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / retractSeconds);
                float o = 1f - (1f - u) * (1f - u);
                MoveOnGround(Vector3.Lerp(backFrom, backTo, o));
                FaceDir(dir);
                float blend = 1f - Mathf.SmoothStep(0f, 1f, (u - .35f) / .65f);   // 後半段：槍回到雙手上
                Loose(blend, stabTip - stabDir * (1f * o), stabDir, 1f, RaiseGrip);
                Art(1f, .6f, 0f, 0f, ready);
                if (pose != null) pose.strike = .6f * (1f - u);
                yield return null;
            }
            PlayerLoadout.Loose = default;

            // ── 15. 收回架式 ──
            for (float t = 0f; t < recoverSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / recoverSeconds);
                float k = 1f - Mathf.SmoothStep(0f, 1f, u);
                Art(k, .6f * k, 0f, 0f, ready);
                if (pose != null) { pose.strike = 0f; pose.arch = 0f; }
                yield return null;
            }
        }
        finally { Cleanup(); }
    }

    /// <summary>右腳的髖關節大概在哪（角色原點 = 膠囊中心，髖關節在它下面一點、右邊一點）</summary>
    Vector3 Hip() => transform.position - Vector3.up * .05f + transform.right * .1f;

    /// <summary>橫掃時身體放哪：槍尾在身體的左前方、跟髖關節差不多高（不會鑽到地底）</summary>
    Vector3 SweepRoot(Vector3 tip, Vector3 dir, Vector3 flatD, float ground)
    {
        Vector3 butt = tip - dir * PlayerLoadout.SpearLength;
        Vector3 side = Vector3.Cross(Vector3.up, flatD);   // 槍的右手邊
        Vector3 root = butt - flatD * .72f + side * .25f + Vector3.up * .15f;
        if (GroundY(root, out float g)) ground = g;
        root.y = Mathf.Max(root.y, ground + groundOffset);
        return ClearBack(root, -flatD, 3f);   // 大型敵人（百足）的身體比槍尾還外面：往後退到碰不到
    }

    /// <summary>
    /// 橫掃的腳踝位置：u = 0 在右邊（收起來）、1 = 掃到槍尾，之後繼續往左。
    /// 繞著髖關節在水平面上畫弧，半徑 = 髖關節到槍尾的距離，高度從髖關節慢慢降到槍尾
    /// </summary>
    Vector3 SweepFoot(Vector3 tip, Vector3 dir, Vector3 flatD, float u)
    {
        Vector3 butt = tip - dir * PlayerLoadout.SpearLength;
        Vector3 hip = Hip();
        Vector3 to = butt - hip; to.y = 0f;
        float r = Mathf.Clamp(to.magnitude, .55f, .9f);
        float end = to.sqrMagnitude > .0001f ? Vector3.SignedAngle(flatD, to, Vector3.up) : 0f;
        float angle = Mathf.LerpUnclamped(end + 115f, end, u);
        Vector3 along = Quaternion.AngleAxis(angle, Vector3.up) * flatD;
        float y = Mathf.LerpUnclamped(hip.y + .2f, butt.y, Mathf.Min(u, 1f));
        return new Vector3(hip.x, y, hip.z) + along * r;
    }

    /// <summary>雙手抓著插住的槍尾時身體放哪（握的地方太高：吊在半空）</summary>
    Vector3 GrabRoot(Vector3 tip, Vector3 dir, Vector3 flatD, float ground)
    {
        Vector3 grip = tip - dir * (.5f * (GrabRight + GrabLeft));
        Vector3 root = RootForGrip(grip, flatD);
        if (GroundY(root, out float g)) ground = g;
        root.y = Mathf.Max(root.y, ground + groundOffset);
        return ClearBack(root, -flatD, 3f);   // 大型敵人（百足）的身體比槍尾還外面：往後退到碰不到
    }

    /// <summary>槍插中：紅電炸開、敵人腳下一圈紅色震波、頓一下</summary>
    void ThrowBurst(Vector3 point, Vector3 dir, float feet)
    {
        CombatVFX.Slash(point - dir * .4f, dir, RedHot);
        CombatVFX.Impact(point, RedDeep);
        ElectricFx.Play(ElectricFx.Burst, point, 2.2f, Red, 32f);
        ElectricFx.Play(ElectricFx.Bolt, point + Vector3.up * 1.4f, 3.2f, Red, 30f);
        Vector3 floor = new Vector3(point.x, feet, point.z);
        CombatVFX.Ring(floor + Vector3.up * .05f, Red, shockRadius);
        ShockwaveFx.Spawn(point, 2.6f, .3f, .3f);
        CombatHitStop.Request(.07f, .05f);
        GameAudio.Play("SFX/RPG/knifeSlice", point, 1f, .8f, .05f, 1f, 35f);
        GameAudio.Play("SFX/Gen/hit_heavy_2", point, .9f, .9f, .05f, 1f, 35f);
        ThirdPersonCamera.ShakeMain(.3f, .2f);
        PadRumble.Pulse(.9f, .7f, .15f);
    }

    /// <summary>燃槍刺中：火團炸開、紅電、震波、頓幀</summary>
    void BurnBurst(Vector3 center, Vector3 dir)
    {
        CombatHitStop.Request(.1f, .04f);
        SpearFlameFx.Burst(center, dir, 1.6f);
        ElectricFx.Play(ElectricFx.Burst, center, 3f, RedHot, 30f);
        ElectricFx.Play(ElectricFx.Bolt, center + Vector3.up * 1.3f, 3.4f, Red, 30f);
        CombatVFX.Impact(center, RedDeep);
        CombatVFX.Slash(center, dir, new Color(1f, .55f, .2f));
        for (int i = 0; i < 12; i++)
            CombatVFX.Puff(center, (Vector3.up * .6f + Random.insideUnitSphere).normalized, new Color(1f, .45f, .12f, .85f), true);
        Vector3 floor = center; floor.y -= Mathf.Min(1.05f, center.y - (transform.position.y - groundOffset));
        CombatVFX.Ring(floor + Vector3.up * .05f, new Color(1f, .4f, .1f), 3.2f);
        ShockwaveFx.Spawn(center, 3.2f, .4f, .4f);
        ThirdPersonCamera.ShakeMain(.6f, .4f);
        PadRumble.Pulse(1f, 1f, .35f);
        GameAudio.Play("SFX/Gen/hit_heavy_1", center, 1f, .7f, .05f, 1f, 40f);
        GameAudio.Play("SFX/RPG/knifeSlice", center, 1f, .6f, .05f, 1f, 40f);
    }

    /// <summary>飛踢踢中槍尾：槍尾一團紅光、敵人身上紅電炸開、頓幀</summary>
    void KickBurst(Vector3 butt, Vector3 dir, Vector3 center)
    {
        CombatVFX.Impact(butt, RedHot);
        ElectricFx.Play(ElectricFx.Burst, butt, 1.4f, RedHot, 36f);
        ElectricFx.Play(ElectricFx.Burst, center, 2.8f, Red, 30f);
        for (int i = 0; i < 2; i++) ElectricFx.Play(ElectricFx.Streak, center + dir * (.9f + i * 1.2f), 2.8f, Red, 36f, null, dir);
        CombatVFX.Slash(center, dir, RedHot);
        for (int i = 0; i < 8; i++)
            CombatVFX.Puff(center + dir * .4f, (dir + Random.insideUnitSphere * .8f).normalized, new Color(.9f, .12f, .08f, .8f), true);
        ShockwaveFx.Spawn(center, 3f, .35f, .35f);
        CombatHitStop.Request(.09f, .04f);
        ThirdPersonCamera.ShakeMain(.5f, .3f);
        PadRumble.Pulse(1f, 1f, .25f);
        GameAudio.Play("SFX/Gen/hit_heavy_1", center, 1f, .75f, .05f, 1f, 40f);
        GameAudio.Play("SFX/Gen/hit_impact_3", butt, 1f, .8f, .05f, 1f, 30f);
    }
}
